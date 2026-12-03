"""Unwrap a PFSC sculpt and bake three registered gouache views into one ordinary UV0 texture.

Requires NumPy, SciPy, Pillow and xatlas. Run from the Unity project root after sculpt_turnarounds.py.
The exported UV remap and PNG are sufficient for Unity imports; shipped players do no texture baking.
"""
import argparse
from contextlib import contextmanager
import hashlib
import json
import os
from pathlib import Path
import struct
import sys
import time
import uuid

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter, maximum_filter

ROOT = Path(__file__).resolve().parents[6]
CACHE_TOOLS = ROOT / "Library/HeroPainterTools"
if CACHE_TOOLS.exists():
    sys.path.insert(0,str(CACHE_TOOLS))
import xatlas
from sculpt_pigment import EYES, GUIDES, SLEEVES, apply_eyes, classes, eye_sockets, material, pigment_grain, prepare, projection_normals, ramp, sleeve_and_digits
from sculpt_turnarounds import HEIGHT
from fighter_anatomy import FLANK

SOURCE = Path(__file__).resolve().parent / "Sculpts"
REFERENCES = ROOT / "Builds/FoundryQA/Painted/ModelSources"
DESTINATION = SOURCE.parent.parent / "PortraitSculpts"
METAS = ROOT / "Assets/_Project/Art/Characters"
VIEW_NAMES = ("front","side","back")
SIZE = 2048
VERTEX = np.dtype([("p","<f4",3),("n","<f4",3),("views","<f4",(3,2)),("j","u1",4),("w","<f4",4)])

def read_mesh(path,raw=None):
    if raw is None:raw=path.read_bytes()
    magic,version,n,f=struct.unpack_from("<4sIII",raw)
    if magic!=b"PFSC" or version!=1 or len(raw)!=16+n*VERTEX.itemsize+f*12:
        raise ValueError(f"{path}: unrecognized PFSC buffer")
    verts=np.frombuffer(raw,dtype=VERTEX,count=n,offset=16)
    faces=np.frombuffer(raw,dtype="<u4",offset=16+n*VERTEX.itemsize).reshape(-1,3)
    return verts,faces

def pixels(triangles,width,height):
    """Covered texels with barycentric coordinates. Batch variable-size bounding rectangles."""
    for offset in range(0,len(triangles),192):
        q=triangles[offset:offset+192]
        low=np.clip(np.ceil(q.min(axis=1)-.5).astype(np.int32),[0,0],[width,height])
        high=np.clip(np.floor(q.max(axis=1)-.5).astype(np.int32),[-1,-1],[width-1,height-1])
        extent=np.maximum(high-low+1,0)
        counts=extent[:,0]*extent[:,1]
        if not counts.any():continue
        local=np.repeat(np.arange(len(q)),counts)
        index=np.arange(len(local))-np.repeat(np.cumsum(counts)-counts,counts)
        x=low[local,0]+index%extent[local,0]
        y=low[local,1]+index//extent[local,0]
        d=q[:,0]-q[:,2];e=q[:,1]-q[:,2]
        den=d[:,0]*e[:,1]-d[:,1]*e[:,0]
        safe=np.where(np.abs(den)>1e-8,den,1)
        dx=x.astype("f")+np.float32(.5)-q[local,2,0]
        dy=y.astype("f")+np.float32(.5)-q[local,2,1]
        a=(dx*e[local,1]-dy*e[local,0])/safe[local]
        b=(dy*d[local,0]-dx*d[local,1])/safe[local]
        c=1-a-b
        inside=(a>=-1e-5)&(b>=-1e-5)&(c>=-1e-5)&(np.abs(den[local])>1e-8)
        yield (local[inside]+offset,x[inside],y[inside],np.column_stack([a[inside],b[inside],c[inside]]).astype("f"))

def bilinear(image,uv):
    h,w=image.shape[:2]
    px=np.clip(uv[:,0]*w-.5,0,w-1)
    py=np.clip((1-uv[:,1])*h-.5,0,h-1)
    x=px.astype(np.int32);y=py.astype(np.int32)
    xn=np.minimum(x+1,w-1);yn=np.minimum(y+1,h-1)
    a=(px-x).astype("f")[:,None];b=(py-y).astype("f")[:,None]
    upper=image[y,x]*(1-a)+image[y,xn]*a
    lower=image[yn,x]*(1-a)+image[yn,xn]*a
    return upper*(1-b)+lower*b

def reference(image, key):
    # Recover full-opacity pigment at cutout edges; page white must never bleed into the coat's mips.
    solid=image[:,:,3]>200
    if not solid.any():raise ValueError(f"No figure in {key}")
    distance,near=distance_transform_edt(~solid,return_indices=True)
    extended=image[near[0],near[1]].copy()
    extended[:,:,3]=np.uint8(np.clip(1-distance/17.,0,1)*255)
    return extended

def brush_detail(image):
    # Keep the linework registered to each view. The fifth channel is signed
    # luminance at the scale of the illustrator's fur groups and cloth seams.
    rgb=image[:,:,:3].astype(np.float32)
    luma=rgb[:,:,0]*.213+rgb[:,:,1]*.715+rgb[:,:,2]*.072
    clean=gaussian_filter(luma,.65)
    broad=gaussian_filter(clean,max(2.,image.shape[0]*.006))
    return np.dstack((image,np.clip(clean-broad,-42,42))).astype(np.float32)

def front_depth(uv,depth,faces,arm,res=384):
    dimensions=np.array([res,res],dtype="f")
    raw=uv.copy();raw[:,1]=1-raw[:,1]
    buffer=np.full((res,res),-50,dtype="f")
    for f,x,y,bc in pixels(raw[faces]*dimensions,res,res):
        dz=(depth[faces[f]]*bc).sum(axis=1)
        np.maximum.at(buffer,(y,x),dz)
    owners=np.zeros_like(buffer)
    for f,x,y,bc in pixels(raw[faces]*dimensions,res,res):
        indices=faces[f]
        visible=(depth[indices]*bc).sum(axis=1)>=buffer[y,x]-.012
        weight=(arm[indices]*bc).sum(axis=1)
        np.maximum.at(owners,(y[visible],x[visible]),weight[visible])
    return maximum_filter(buffer,size=3),maximum_filter(owners,size=3)

def unwrap_mesh(file,raw,positions,faces,normals):
    if file.exists():
        data=file.read_bytes()
        magic,ver,n,v,t=struct.unpack_from("<4sIIII",data)
        if magic==b"PFUV" and ver==2 and n==len(positions) and data[20:52]==hashlib.sha256(raw).digest():
            remap=np.frombuffer(data,count=v,offset=52,dtype=[("index","<u4"),("uv","<f4",2)])
            tris=np.frombuffer(data,dtype="<u4",count=t*3,offset=52+v*12).reshape(-1,3)
            return remap["index"],tris,remap["uv"]
    unwrap=xatlas.Atlas()
    unwrap.add_mesh(positions,faces,normals)
    pack=xatlas.PackOptions();pack.resolution=SIZE;pack.padding=4
    charts=xatlas.ChartOptions();charts.max_iterations=1
    unwrap.generate(charts,pack)
    if unwrap.atlas_count!=1:raise ValueError("Expected a single sculpt UV atlas")
    mapping,tris,coords=unwrap[0]
    return mapping,np.asarray(tris,dtype="<u4").reshape(-1,3),np.clip(coords,.5/SIZE,1-.5/SIZE).astype("<f4")

@contextmanager
def writer(key):
    folder=ROOT/"Library/HeroPainterTools"
    folder.mkdir(parents=True,exist_ok=True)
    with (folder/(key+".lock")).open("a+b") as lock:
        if os.name=="nt":
            import errno
            import msvcrt
            if lock.tell()==0:lock.write(b"\x00");lock.flush()
            lock.seek(0)
            while True:
                try:
                    msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
                    break
                except OSError as error:
                    if error.errno not in (errno.EACCES,errno.EAGAIN):raise
                    time.sleep(.25)
        else:
            import fcntl
            fcntl.flock(lock,fcntl.LOCK_EX)
        yield

def paint(key,force=False):
    # An interrupted baker releases its OS lock; simultaneous requests for a hero reuse the completed bake.
    with writer(key):
        paint_locked(key,force)

def paint_locked(key,force=False):
    mesh_path=SOURCE/(key+".bin")
    paths=[REFERENCES/key/(view+".png") for view in VIEW_NAMES]
    mesh_uv=SOURCE/(key+".pfuv")
    image_path=DESTINATION/(key+"_Albedo.png")
    mask_path=DESTINATION/(key+"_Sash.png")
    surface_path=DESTINATION/(key+"_Surface.png")
    class_path=ROOT/"Builds/CharacterReview/MaterialGuides"/(key+"_Classes.png")
    parts=SOURCE/(key+".parts.npz")
    manifest=REFERENCES/"manifest.json"
    signature=hashlib.sha256()
    raw_mesh=mesh_path.read_bytes()
    signature.update(raw_mesh)
    dependencies=[Path(__file__),Path(__file__).with_name("sculpt_pigment.py"),
                  Path(__file__).with_name("fighter_anatomy.py"),manifest]+paths
    if parts.exists():dependencies.append(parts)
    dependencies.extend(sorted((GUIDES/key).glob("*.png")))
    for p in dependencies:signature.update(p.read_bytes())
    cache=ROOT/"Library/HeroPainterTools"/(key+".sha256")
    if not force and all(p.exists() for p in (mesh_uv,image_path,mask_path,surface_path,class_path,cache)) and cache.read_text()==signature.hexdigest():
        print(f"{key}: unchanged",flush=True);return
    begin=time.monotonic()
    verts,faces=read_mesh(mesh_path,raw_mesh)
    normals=verts["n"].copy()
    positions=verts["p"].copy()
    projected=projection_normals(positions,normals,faces,verts["j"],verts["w"])
    floor=float(positions[:,1].min())
    body_height=max(.1,float(np.ptp(positions[:,1])))
    vectors=verts["views"].copy()
    mapping,tris,coords=unwrap_mesh(mesh_uv,raw_mesh,positions,faces,normals)
    raw_ids=mapping[tris]
    metadata=json.loads(manifest.read_text(encoding="utf-8-sig"))["heroes"][key]
    sockets=eye_sockets(key,positions,vectors,normals,metadata)
    under_path=GUIDES/key/("lining.png" if key=="owl" else "side.png")
    lining=np.asarray(Image.open(under_path).convert("RGBA")) if under_path.exists() else None
    raw=[np.array(Image.open(p).convert("RGBA")) for p in paths]
    refs=[reference(a,key) for a in raw]
    arm_refs=[brush_detail(a) for a in refs]
    body=[]
    for j,view in enumerate(VIEW_NAMES):
        prepared=prepare(key,view,raw[j],metadata)
        # Extend pigment at the silhouette using the unchanged source alpha; a protected
        # sleeve inside that silhouette is low confidence, not a hole to fill from its edge.
        extended=prepared.copy();extended[:,:,3]=raw[j][:,:,3]
        extended=reference(extended,key)
        inside=raw[j][:,:,3]>200
        extended[:,:,3][inside]=prepared[:,:,3][inside]
        body.append(brush_detail(extended))
    if parts.exists():
        with np.load(parts) as labels:part=labels["vertex"].copy()
        if len(part)!=len(verts):raise ValueError(key+" invalid sculpt part registration")
        arm=(part>0).astype("f")
    else:
        part=np.zeros(len(verts),dtype="u1")
        arm=(verts["w"]*((verts["j"]>=3)&(verts["j"]<=6))).sum(axis=1)
    # A projecting arm or weapon must not paint the side of the torso behind it. The side
    # illustration serves both flanks, and each has its own visibility buffer.
    directions=np.column_stack([positions[:,2],positions[:,0],-positions[:,0],-positions[:,2]])
    visibility=[front_depth(vectors[:,k],directions[:,i],faces,arm) for i,k in enumerate((0,1,1,2))]
    atlas=np.zeros((SIZE,SIZE,4),dtype="u1")
    response=np.zeros((SIZE,SIZE,3),dtype="u1")
    classification=np.zeros((SIZE,SIZE,4),dtype="u1")
    group=np.column_stack([(verts["w"]*(verts["j"]==2)).sum(axis=1),
                          (verts["w"]*(verts["j"]>=12)).sum(axis=1),
                          (verts["w"]*(verts["j"]==11)).sum(axis=1)])
    filled=np.zeros((SIZE,SIZE),bool)
    texcoords=coords.copy();texcoords[:,1]=1-texcoords[:,1]
    for f,x,y,bc in pixels(texcoords[tris]*SIZE,SIZE,SIZE):
        if not len(f):continue
        idx=raw_ids[f]
        P=np.einsum("ij,ijk->ik",bc,positions[idx])
        N=np.einsum("ij,ijk->ik",bc,normals[idx])
        paintN=np.einsum("ij,ijk->ik",bc,projected[idx])
        head,wings,tail=np.einsum("ij,ijk->ik",bc,group[idx]).T
        U=np.einsum("ij,ijkm->ikm",bc,vectors[idx])
        nZ,nX=paintN[:,2],paintN[:,0]
        # Narrow transition zones protect the painted eyes and line work on forward-facing cheeks.
        width=np.abs(nX)
        forward=np.maximum(nZ,0)
        back=np.maximum(-nZ,0)
        upward=np.abs(paintN[:,1])*.23
        front_half=P[:,2]>=0
        forward+=upward*front_half
        back+=upward*(~front_half)
        weights=np.column_stack([forward*1.23,width,back*1.17])**4+.006
        limb=(arm[idx]*bc).sum(axis=1)
        limbMix=ramp(limb,.19,.72)
        isArm=limbMix>.001
        sampled=[]
        faceEye=EYES[key][1]
        front_v=1-U[:,0,1]
        frontmeta=metadata["views"]["front"]
        faceWidth=np.abs(U[:,0,0]-frontmeta["axis_x01"])*frontmeta["size"][0]/frontmeta["size"][1]
        headBand=(1-ramp(np.abs(front_v-faceEye),.013,.035))*(1-ramp(faceWidth,.032,.063))
        frontPaintUV=U[:,0]
        if key in ("wolf","fox"):
            # Follow the original connected stroke from eyebrow to cheek. Widen the
            # eyes slightly around the muzzle, easing back to profile fur at the temple.
            orbital=ramp(front_v,faceEye-.065,faceEye-.028)*(1-ramp(front_v,faceEye+.027,faceEye+.063))
            z=P[:,2]+.030
            anterior=ramp(z/np.maximum(np.hypot(P[:,0],z),.001),.31,.68)
            band=orbital*anterior*(1-limbMix)
            axis=frontmeta["axis_x01"]
            frontPaintUV=frontPaintUV.copy()
            frontPaintUV[:,0]=axis+(frontPaintUV[:,0]-axis)/(1+.21*band)
            headBand=np.maximum(headBand*anterior,band*(1-ramp(faceWidth,.036,.063))*2.15)
        # Keep the painted pupils on ONE camera projection, through its true front skin.
        # The registered side paint still supplies cheek, ear, fur and muzzle modelling.
        faceVisibility=np.zeros(len(f),dtype="f")
        for j,k in enumerate((0,1,2)):
            uv=U[:,k]
            colour=bilinear(body[j],frontPaintUV if j==0 else uv)
            if isArm.any():
                sourceUV=uv[isArm].copy()
                if key=="owl" and j==0:
                    hand=(part[idx[isArm,0]]>=5)&(sourceUV[:,0]<metadata["views"]["front"]["axis_x01"])
                    sourceUV[hand,0]=2*metadata["views"]["front"]["axis_x01"]-sourceUV[hand,0]
                l=limbMix[isArm,None]
                colour[isArm]=colour[isArm]*(1-l)+bilinear(arm_refs[j],sourceUV)*l
            sampled.append(colour)
            sx=np.clip((uv[:,0]*384).astype(int),0,383);sy=np.clip(((1-uv[:,1])*384).astype(int),0,383)
            if j==1:
                near=np.where(nX>=0,visibility[1][0][sy,sx],visibility[2][0][sy,sx])
                owner=np.where(nX>=0,visibility[1][1][sy,sx],visibility[2][1][sy,sx])
                candidate=np.where(nX>=0,P[:,0],-P[:,0])
            else:
                depth,ownership=visibility[0 if j==0 else 3]
                near=depth[sy,sx];owner=ownership[sy,sx]
                candidate=P[:,2]*(1 if j==0 else -1)
            gap=near-candidate
            occlusion=ramp(gap,.022,.110)
            confidence=colour[:,3]/255.
            mismatch=np.abs(owner-limb)*ramp(gap,.012,.075)
            weights[:,j]*=(.004+.996*confidence*confidence)*(1-.995*occlusion)*(1-.993*mismatch)
            if j==0:faceVisibility=(1-ramp(gap,.027,.103))*ramp(nZ,-.30,.22)
        weights[:,0]+=headBand*faceVisibility*2.15
        # New articulated arms carry their registered costume from the matching front
        # arm. The silhouette of a crossbow or opposite cheek may never override them.
        if parts.exists():
            weights[:,0]+=limbMix*(.75+.9*np.maximum(nZ,0))
            weights[:,1]*=1-.89*limbMix
            weights[:,2]*=1-.71*limbMix
        weights/=weights.sum(axis=1,keepdims=True)
        # Transition the broad pigment continuously. Select a much narrower
        # overlap for the drawing itself so a side cheek cannot double a brow.
        pigment_weights=weights**1.45
        pigment_weights/=pigment_weights.sum(axis=1,keepdims=True)
        line_weights=weights**3.4
        line_weights/=line_weights.sum(axis=1,keepdims=True)
        col=sum((sampled[j][:,:3]-sampled[j][:,4:5])*pigment_weights[:,j:j+1]
                +sampled[j][:,4:5]*1.24*line_weights[:,j:j+1] for j in range(3))
        if lining is not None:
            t=1-P[:,1]/HEIGHT[key]
            strength=ramp(np.abs(nX),.36,.76)*ramp(t,.18,.27)*(1-ramp(t,.55,.68))
            strength*=(1-limbMix)*(1-ramp(wings,.12,.55))*(1-ramp(tail,.10,.55))
            if key in FLANK:
                ext=np.asarray(FLANK[key])
                local=np.interp(t,ext[:,0],ext[:,1])
                strength*=1-ramp(np.abs(P[:,0])/HEIGHT[key]-local,.002,.020)
            use=strength>.001
            if use.any():
                uv=U[use,1].copy()
                center={"wolf":.285,"fox":.260,"owl":.390}.get(key,.33)
                uv[:,0]=center+.15*np.tanh((uv[:,0]-center)/.15)
                replacement=bilinear(lining,uv)[:,:3]
                col[use]=col[use]*(1-strength[use,None])+replacement*strength[use,None]
        if parts.exists() and key in SLEEVES and isArm.any():
            col[isArm]=sleeve_and_digits(key,P[isArm],N[isArm],HEIGHT[key],refs[1],metadata["landmarks"],bilinear)
        if sockets:
            col=apply_eyes(col,P,N,sockets,HEIGHT[key],refs[0],bilinear)
        # Dye only the turquoise team cloth across the waist. Jade eyes, fur, plate and
        # the moth's upper wings retain the illustrator's paint on the opposing team.
        r,g,b=(col[:,i]/255. for i in range(3))
        teal=np.clip((g-r-.045)/.15,0,1)*np.clip((b-r-.018)/.095,0,1)*np.clip((g-b+.21)/.20,0,1)
        h=(P[:,1]-floor)/body_height
        waist=np.clip((h-.28)/.09,0,1)*np.clip((.64-h)/.10,0,1)
        waist*=np.clip((.55-np.abs(P[:,0]))/.16,0,1)
        response[y,x]=material(key,col,P,N,h,limb)
        metal=response[y,x,2].astype("f")/255
        cl=classes(key,col,P,h,limb,head,wings,tail,metal)
        classification[y,x]=np.uint8(cl*255+.5)
        col=pigment_grain(key,col,P,N,cl,metal)
        atlas[y,x,:3]=np.uint8(np.clip(col+.5,0,255))
        atlas[y,x,3]=np.uint8(255*teal*waist)
        filled[y,x]=True
    if filled.sum()<SIZE*SIZE*.10:raise ValueError(f"{key}: atlas coverage too low")
    # Extend each island through its gutter by nearest color, including the separate dye mask.
    # No black line appears when a trilinear sample straddles an island border.
    near=distance_transform_edt(~filled,return_distances=False,return_indices=True)
    atlas=atlas[near[0],near[1]]
    response=response[near[0],near[1]]
    classification=classification[near[0],near[1]]
    DESTINATION.mkdir(parents=True,exist_ok=True)
    scratch=image_path.with_suffix(f".{os.getpid()}.writing~")
    Image.fromarray(atlas[:,:,:3]).save(scratch,format="PNG",compress_level=4)
    scratch.replace(image_path)
    scratch=mask_path.with_suffix(f".{os.getpid()}.writing~")
    mask=Image.fromarray(atlas[:,:,3]).resize((512,512),Image.Resampling.BOX)
    mask.save(scratch,format="PNG",compress_level=5)
    scratch.replace(mask_path)
    scratch=surface_path.with_suffix(f".{os.getpid()}.writing~")
    Image.fromarray(response).resize((1024,1024),Image.Resampling.BOX).save(scratch,format="PNG",compress_level=4)
    scratch.replace(surface_path)
    class_path.parent.mkdir(parents=True,exist_ok=True)
    scratch=class_path.with_suffix(f".{os.getpid()}.writing~")
    # RGBA here means four independent scalar channels. PIL's RGBA resampling
    # premultiplies RGB by A, which would erase fur/feathers wherever leather=0.
    channels=[Image.fromarray(classification[:,:,i]).resize((1024,1024),Image.Resampling.BOX) for i in range(4)]
    Image.merge("RGBA",channels).save(scratch,format="PNG",compress_level=4)
    scratch.replace(class_path)
    uvdata=np.empty(len(mapping),dtype=[("i","<u4"),("uv","<f4",2)])
    uvdata["i"]=mapping;uvdata["uv"]=coords
    scratch=mesh_uv.with_suffix(f".{os.getpid()}.writing~")
    with scratch.open("wb") as out:
        out.write(struct.pack("<4sIIII",b"PFUV",2,len(verts),len(mapping),len(tris)))
        out.write(hashlib.sha256(raw_mesh).digest())
        out.write(uvdata.tobytes());out.write(tris.tobytes())
    scratch.replace(mesh_uv)
    for asset in (image_path,mask_path,surface_path):
        asset_meta=Path(str(asset)+".meta")
        if asset_meta.exists():continue
        meta=(METAS/"Wolf/CON_Wolf_Turnaround.png.meta").read_text(encoding="utf-8-sig")
        import re
        meta=re.sub(r"(?m)^guid: .*$","guid: "+uuid.uuid4().hex,meta)
        meta=meta.replace("enableMipMap: 0","enableMipMap: 1").replace("filterMode: 1","filterMode: 2").replace("aniso: 1","aniso: 4")
        if asset!=image_path:meta=meta.replace("sRGBTexture: 1","sRGBTexture: 0")
        if asset==surface_path:meta=meta.replace("maxTextureSize: 2048","maxTextureSize: 1024")
        asset_meta.write_text(meta,encoding="utf-8")
    cache.parent.mkdir(parents=True,exist_ok=True);cache.write_text(signature.hexdigest())
    print(f"{key}: {len(verts)} -> {len(mapping)} UV vertices, {len(tris)} triangles, {filled.mean():.1%} coverage, {time.monotonic()-begin:.1f}s",flush=True)

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("keys",nargs="*")
    parser.add_argument("--force",action="store_true")
    opts=parser.parse_args()
    for hero in opts.keys or sorted(p.stem for p in SOURCE.glob("*.bin")):paint(hero.lower(),opts.force)
