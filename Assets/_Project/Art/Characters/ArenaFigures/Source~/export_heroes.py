"""Export the saved Unity cast, including its rest rig, albedo and sampled clips, as GLB 2.0."""
from __future__ import annotations

import argparse
import io
import json
from pathlib import Path
import struct
from zipfile import ZIP_DEFLATED, ZipFile

import numpy as np
from PIL import Image, ImageOps


VERTEX = np.dtype([
    ("p", "<f4", 3), ("n", "<f4", 3), ("uv", "<f4", 2),
    ("j", "u1", 4), ("w", "<f4", 4),
])
GL_FLOAT, GL_BYTE, GL_UINT = 5126, 5121, 5125


class Glb:
    def __init__(self):
        self.data = bytearray()
        self.views = []
        self.accessors = []

    def view(self, raw, target=None):
        self.data.extend(b"\x00" * (-len(self.data) % 4))
        node = {"buffer": 0, "byteOffset": len(self.data), "byteLength": len(raw)}
        if target is not None:
            node["target"] = target
        self.data.extend(raw)
        self.views.append(node)
        return len(self.views) - 1

    def accessor(self, array, kind, gltype=GL_FLOAT, target=None, bounds=False):
        dtype = {GL_FLOAT:"<f4", GL_BYTE:"u1", GL_UINT:"<u4"}[gltype]
        array = np.ascontiguousarray(array, dtype=dtype)
        if not np.isfinite(array).all():
            raise ValueError("Non-finite component in " + kind)
        node = {"bufferView": self.view(array.tobytes(), target), "componentType": gltype,
                "count": len(array), "type": kind}
        if bounds:
            cols = array.reshape(len(array), -1)
            node.update(min=cols.min(axis=0).tolist(), max=cols.max(axis=0).tolist())
        self.accessors.append(node)
        return len(self.accessors) - 1

    def write(self, path, doc):
        self.data.extend(b"\x00" * (-len(self.data) % 4))
        doc.update(buffers=[{"byteLength":len(self.data)}], bufferViews=self.views, accessors=self.accessors)
        js = json.dumps(doc, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
        js += b" " * (-len(js) % 4)
        with path.open("wb") as file:
            file.write(struct.pack("<4sIII4s", b"glTF", 2, 28+len(js)+len(self.data), len(js), b"JSON"))
            file.write(js)
            file.write(struct.pack("<I4s", len(self.data), b"BIN\x00"))
            file.write(self.data)


def clips(directory, rig, glb):
    payload = (directory / "motions.bin").read_bytes()
    offset = 0
    result = []
    bones = len(rig["names"])
    for name in rig["clips"]:
        count, = struct.unpack_from("<I", payload, offset)
        offset += 4
        values = np.frombuffer(payload, "<f4", count*(4+bones*4), offset).reshape(count, -1)
        offset += values.nbytes
        times = values[:, 0]
        if count < 2 or (np.diff(times) <= 0).any():
            raise ValueError(name + " has invalid key times")
        time = glb.accessor(times, "SCALAR", bounds=True)
        samplers, channels = [], []

        def track(joint, prop, data, kind):
            index = len(samplers)
            samplers.append({"input":time, "output":glb.accessor(data, kind), "interpolation":"LINEAR"})
            channels.append({"sampler":index, "target":{"node":joint+1, "path":prop}})

        track(0, "translation", values[:,1:4] * [-1,1,1], "VEC3")
        rotations = values[:,4:].reshape(count,bones,4) * [1,-1,-1,1]
        for joint in range(bones):
            quat = rotations[:,joint,:].copy()
            quat /= np.maximum(np.linalg.norm(quat,axis=1,keepdims=True),1e-8)
            for i in range(1,count):
                if np.dot(quat[i-1],quat[i]) < 0:
                    quat[i] *= -1
            track(joint,"rotation",quat,"VEC4")
        result.append({"name":name,"samplers":samplers,"channels":channels})
    if offset != len(payload):
        raise ValueError("Unexpected animation bytes")
    return result


def export(directory, destination, image_path):
    hero = directory.name
    raw = (directory/"mesh.bin").read_bytes()
    count, index_count = struct.unpack_from("<II", raw)
    v = np.frombuffer(raw, VERTEX, count, 8)
    tris = np.frombuffer(raw, "<u4", index_count, 8+v.nbytes).reshape(-1,3)
    if len(raw) != 8+v.nbytes+tris.nbytes or tris.max() >= count:
        raise ValueError(hero+" invalid mesh layout")
    rig = json.loads((directory/"rig.json").read_text(encoding="utf-8-sig"))
    bones = len(rig["names"])
    if v["j"].max() >= bones or not np.allclose(v["w"].sum(axis=1),1,atol=.002):
        raise ValueError(hero + " invalid skin")
    glb = Glb()
    pos = v["p"]*[-1,1,1]
    normal = v["n"]*[-1,1,1]
    normal /= np.maximum(np.linalg.norm(normal,axis=1,keepdims=True),1e-9)
    tangent=np.fromfile(directory/"tangents.bin",dtype="<f4").reshape(count,4).copy()
    tangent[:,0]*=-1
    if not np.allclose(np.linalg.norm(tangent[:,:3],axis=1),1,atol=.002) or not np.all(np.abs(tangent[:,3])==1):
        raise ValueError(hero+" invalid tangent frame")
    weights = v["w"] / v["w"].sum(axis=1,keepdims=True)
    joints = np.where(weights > 0, v["j"], 0)
    uv = v["uv"].copy()
    uv[:,1] = 1 - uv[:,1]
    body_count=rig.get("bodyVertices",count)
    if not 0<body_count<=count:
        raise ValueError(hero+" invalid surface boundary")
    buckets=[(0,body_count)]
    if body_count<count:
        if np.any((tris.min(axis=1)<body_count)&(tris.max(axis=1)>=body_count)):
            raise ValueError(hero+" mixes equipment and costume on one face")
        buckets.append((body_count,count))
    primitives=[]
    for material,(lo,hi) in enumerate(buckets):
        sel=slice(lo,hi)
        indices=tris[(tris[:,0]>=lo)&(tris[:,0]<hi)][:,[2,1,0]]-lo
        attrs={"POSITION":glb.accessor(pos[sel],"VEC3",target=34962,bounds=True),
               "NORMAL":glb.accessor(normal[sel],"VEC3",target=34962),
               "TANGENT":glb.accessor(tangent[sel],"VEC4",target=34962),
               "TEXCOORD_0":glb.accessor(uv[sel],"VEC2",target=34962),
               "JOINTS_0":glb.accessor(joints[sel],"VEC4",GL_BYTE,34962),
               "WEIGHTS_0":glb.accessor(weights[sel],"VEC4",target=34962)}
        primitives.append({"attributes":attrs,"indices":glb.accessor(indices.flatten(),"SCALAR",GL_UINT,34963),"material":material})
    pivots = np.array([[p["x"],p["y"],p["z"]] for p in rig["pivots"]])*[-1,1,1]
    nodes = [{"name":hero, "mesh":0, "skin":0}]
    matrices = np.tile(np.eye(4),(bones,1,1))
    for i,parent in enumerate(rig["parents"]):
        translation = pivots[i]-(pivots[parent] if parent>=0 else 0)
        node = {"name":rig["names"][i],"translation":translation.tolist()}
        children = [j+1 for j,p in enumerate(rig["parents"]) if p==i]
        if children:
            node["children"] = children
        nodes.append(node)
        matrices[i,3,:3] = -pivots[i]  # Stored column-major in the binary.
    skin = {"name":hero+" rig","inverseBindMatrices":glb.accessor(matrices,"MAT4"),
            "joints":list(range(1,bones+1)),"skeleton":1}
    images=[]
    materials=[]
    def image(path,normal_map=False):
        data=path.read_bytes()
        if normal_map:
            with Image.open(path) as picture:
                stream=io.BytesIO()
                # Mirroring world X and flipping texture V retain the tangent sign.
                # The glTF bitangent points opposite the reflected Unity bitangent.
                red,green,blue=picture.convert("RGB").split()
                Image.merge("RGB",(red,ImageOps.invert(green),blue)).save(stream,format="PNG",compress_level=4)
                data=stream.getvalue()
        images.append({"bufferView":glb.view(data),"mimeType":"image/png","name":path.stem})
        return len(images)-1
    finishes=[(hero+" painted costume",image_path,image_path.with_name(hero+"_Surface.png"),image_path.with_name(hero+"_Normal.png"))]
    if body_count<count:
        finishes.append((hero+" fitted equipment",image_path.with_name("Equipment_Pigment.png"),
                         image_path.with_name("Equipment_Surface.png"),image_path.with_name("Equipment_Normal.png")))
    for name,albedo,surface,relief in finishes:
        color=image(albedo)
        packed=image(surface)
        pbr={"baseColorTexture":{"index":color},"metallicRoughnessTexture":{"index":packed},"metallicFactor":1,"roughnessFactor":1}
        material={"name":name,"pbrMetallicRoughness":pbr,"occlusionTexture":{"index":packed},
                  "normalTexture":{"index":image(relief,normal_map=True)}}
        materials.append(material)
    doc = {"asset":{"version":"2.0","generator":"Project F model exchange"},"scene":0,
           "scenes":[{"nodes":[0,1]}],"nodes":nodes,"meshes":[{"name":hero,"primitives":primitives}],
           "skins":[skin],"animations":clips(directory,rig,glb),"images":images,
           "textures":[{"sampler":0,"source":i} for i in range(len(images))],
           "samplers":[{"magFilter":9729,"minFilter":9987,"wrapS":33071,"wrapT":33071}],
           "materials":materials}
    path=destination/(hero+".glb")
    glb.write(path,doc)
    return path,count,len(tris),len(rig["clips"])


def main():
    ap=argparse.ArgumentParser()
    ap.add_argument("--exchange",type=Path,default=Path("Builds/FoundryQA/Painted/Exchange"))
    ap.add_argument("--output",type=Path,default=Path("Builds/CharacterModels"))
    ap.add_argument("--textures",default="Assets/_Project/Art/Characters/ArenaFigures/PortraitSculpts/{hero}_Albedo.png",
                    help="Project-local path template containing {hero} for the final UV0 atlas")
    args=ap.parse_args()
    args.output.mkdir(parents=True,exist_ok=True)
    files = sorted(d for d in args.exchange.iterdir() if (d/"rig.json").is_file())
    if len(files)!=16:
        raise ValueError(f"Expected 16 saved hero rigs, found {len(files)}")
    models=[]
    for directory in files:
        result=export(directory,args.output,Path(args.textures.format(hero=directory.name)))
        models.append(result[0])
        print(directory.name,*result[1:])
    archive=args.output.parent/"ProjectF-Heroes-GLB.zip"
    partial=archive.with_suffix(".partial")
    with ZipFile(partial,"w",ZIP_DEFLATED,compresslevel=4) as packed:
        for model in models:
            packed.write(model,arcname=model.name)
    with ZipFile(partial,"r") as check:
        if check.testzip() or len(check.namelist())!=16:
            raise ValueError("Invalid model archive")
    partial.replace(archive)
    texture_archive=args.output.parent/"ProjectF-Hero-Textures.zip"
    partial=texture_archive.with_suffix(".partial")
    catalog={"albedo":"sRGB", "normal":"linear tangent space, Unity +V", "surface":"linear RGB = occlusion, roughness, metallic",
             "sash":"linear team-dye mask", "heroes":[item.name for item in files]}
    with ZipFile(partial,"w",ZIP_DEFLATED,compresslevel=2) as packed:
        for folder in files:
            pigment=Path(args.textures.format(hero=folder.name))
            for suffix in ("Albedo","Normal","Surface","Sash"):
                path=pigment.with_name(folder.name+"_"+suffix+".png")
                packed.write(path,arcname=folder.name+"/"+path.name)
        shared=Path(args.textures.format(hero=files[0].name)).parent
        for suffix in ("Pigment","Normal","Surface"):
            path=shared/("Equipment_"+suffix+".png")
            packed.write(path,arcname="Equipment/"+path.name)
        packed.writestr("maps.json",json.dumps(catalog,indent=2))
    with ZipFile(partial,"r") as check:
        if check.testzip() or len(check.namelist())!=len(files)*4+4:
            raise ValueError("Invalid texture archive")
    partial.replace(texture_archive)


if __name__=="__main__":
    main()
