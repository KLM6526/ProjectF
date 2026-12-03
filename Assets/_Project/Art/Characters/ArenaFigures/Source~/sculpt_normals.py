"""Bake an object-space sculpt/material relief into Unity +Y tangent normal textures.

Run after paint_sculpts.py, which produces each body's conventional PFUV unwrap, ORM
and 4-channel material guide. No light, highlights or painted luminance are used.
"""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import uuid

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt
from scipy.sparse import coo_matrix

from paint_sculpts import DESTINATION, ROOT, SOURCE, pixels, read_mesh


GUIDES=ROOT/"Builds/CharacterReview/MaterialGuides"
QA=ROOT/"Builds/CharacterReview/NormalMaps"
TAU=np.float32(2*np.pi)
EPS=np.float32(1.e-8)


def unit(v):
    return v/np.maximum(np.sqrt(np.einsum("ij,ij->i",v,v))[:,None],EPS)


def dot(a,b):
    return np.einsum("ij,ij->i",a,b)


def load_body(key):
    raw=(SOURCE/(key+".bin")).read_bytes()
    vertices,faces=read_mesh(SOURCE/(key+".bin"),raw)
    data=(SOURCE/(key+".pfuv")).read_bytes()
    magic,version,nv,mapped,nf=struct.unpack_from("<4sIIII",data)
    if (magic!=b"PFUV" or version!=2 or nv!=len(vertices) or nf!=len(faces)
            or data[20:52]!=hashlib.sha256(raw).digest()):
        raise ValueError(key+" must have a matching PFSC and PFUV")
    mapping=np.frombuffer(data,dtype=[("i","<u4"),("uv","<f4",2)],count=mapped,offset=52)
    triangles=np.frombuffer(data,dtype="<u4",offset=52+12*mapped).reshape(-1,3)
    v=vertices["p"];normals=unit(vertices["n"])
    # Use three rings of the original welded sculpt, before chart duplication, to
    # isolate local relief (bevels, beak edges, lip and cuff ridges) from the broad form.
    ends=faces[:,[0,1,1,2,2,0]].reshape(-1,2)
    ds=1/np.maximum(np.linalg.norm(v[ends[:,0]]-v[ends[:,1]],axis=1),.002)
    graph=coo_matrix((ds,(ends[:,0],ends[:,1])),shape=(nv,nv)).tocsr()
    graph=graph+graph.T
    total=np.asarray(graph.sum(axis=1)).reshape(-1,1)
    coarse=normals.copy()
    for _ in range(3):
        coarse=unit(.34*coarse+.66*(graph@coarse)/np.maximum(total,EPS))
    i=mapping["i"]
    return v[i],normals[i],(normals-coarse)[i],mapping["uv"].copy(),triangles,i


def tangent_frames(p,n,uv,tri):
    # Mikk's projected, angle-weighted tangent directions, accumulated on individual
    # PFUV chart vertices. Separate mirrored chart corners keep separate parity.
    positions=p[tri];tex=uv[tri]
    u=tex[:,1]-tex[:,0];v=tex[:,2]-tex[:,0]
    e=positions[:,1]-positions[:,0];f=positions[:,2]-positions[:,0]
    det=u[:,0]*v[:,1]-v[:,0]*u[:,1]
    safe=np.where(abs(det)>1.e-13,det,1)
    du=(e*v[:,1,None]-f*u[:,1,None])/safe[:,None]
    dv=(f*u[:,0,None]-e*v[:,0,None])/safe[:,None]
    tx=np.zeros_like(p);ty=np.zeros_like(p)
    for k in range(3):
        a=unit(positions[:,(k+1)%3]-positions[:,k])
        b=unit(positions[:,(k+2)%3]-positions[:,k])
        theta=np.arccos(np.clip(dot(a,b),-1,1))[:,None]
        ni=n[tri[:,k]]
        np.add.at(tx,tri[:,k],theta*unit(du-ni*dot(du,ni)[:,None]))
        np.add.at(ty,tri[:,k],theta*unit(dv-ni*dot(dv,ni)[:,None]))
    tx=unit(tx-n*dot(tx,n)[:,None])
    bad=np.linalg.norm(tx,axis=1)<.75
    if bad.any():
        axis=np.where((abs(n[bad,0])<.87)[:,None],[1.,0.,0.],[0.,1.,0.]).astype("f")
        tx[bad]=unit(np.cross(axis,n[bad]))
    sign=np.where(dot(np.cross(n,tx),ty)<0,-1,1).astype("f")
    # Geometric mean metres per atlas UV; used for footprint-filtered high frequencies.
    areas=np.linalg.norm(np.cross(e,f),axis=1)
    footprint=np.sqrt(areas/np.maximum(abs(det),1.e-12))
    return tx,sign,footprint


def relief(key,P,N,coarse_residual,weights,metal,footprint):
    """Continuous height derivatives in model metres, pulled back through each chart.

    A shared object-space parameterization survives mirrored/disjoint atlas islands.
    Front, sides, back and undersides are defined throughout the solid volume.
    """
    x,y,z=P.T
    seed=(sum(map(ord,key))%47)*.17
    phase=np.sin(9*x+5*z+4*y+seed)
    smooth_abs=np.sqrt(x*x+.003**2)
    handed=x/smooth_abs
    wide=np.clip(1-(footprint-.0045)/.009,0,1)
    fine=np.clip(1-(footprint-.0017)/.0055,0,1)
    cloth=weights[:,2];leather=weights[:,3];fur=weights[:,0];feather=weights[:,1]
    unpainted=np.clip(1-weights.sum(1)-metal,0,1)
    # Slope of local high-pass geometry is retained at silhouette folds and shafts,
    # while the originally smooth parts of a brow/eye get no invented deep bump.
    G=-.23*coarse_residual
    def slope(weight,amp,axis,uvshape):
        s=weight*amp*uvshape
        for i in range(3):
            G[:,i]+=s*axis[i]
    def wave(axis,width,bend=0.):
        return TAU/width*(x*axis[0]+y*axis[1]+z*axis[2])+bend*phase+seed
    # Short, tapered hair clumps at a few different widths and directions. Mild
    # phase warp bends the fibers as they descend the cheek and curve around limbs.
    for axis,w,a,bias in (((.89,.19,.46),.018,.135,1.94),((-.43,.10,.94),.026,.102,2.81),
                          ((.82,-.16,-.60),.046,.101,1.61),((.74,.18,.66),.008,.056,2.32)):
        q=wave(axis,w,bias)
        envelope=.56+.44*np.sin(22*y+15*z+9*x+q*.16+seed)**2
        slope(fur, a,axis,(fine if w<.012 else wide)*envelope*np.sin(q)*(.44+.56*np.cos(q*.5)**2))
    # Feather rows have a scalloped overlapping lip, staggered rachis, and swept
    # paired vanes. Bilateral coordinates give both wings a matching outward flow.
    a=TAU*(12.6*smooth_abs+4.2*z+1.1*y)+1.28*np.sin(7*y+3*z+seed)
    row=TAU*(18.8*y-4.3*smooth_abs+2.7*z)+1.55*np.cos(a)
    edge=np.exp(-4.0*(1-np.cos(row)))
    dr=-.37*edge*np.sin(row)
    slope(feather,1,(handed*(-.23-.95*np.sin(a)),1-.083*np.sin(a),.15-.32*np.sin(a)),dr)
    for sign in (-1.,1.):
        vane=TAU*(51*smooth_abs+sign*30*y+18*z)+1.2*np.cos(a)
        slope(feather,.074,(handed*.86,sign*.50,.30),np.sin(vane)*fine)
    # Woven cloth has a soft, irregular lengthwise drape under its crossing fibres.
    for axis,w,a in (((.93,.09,.42),.077,.129),((-.31,.21,.92),.061,.086),
                     ((.91,.11,.44),.0084,.077),((-.12,.96,.22),.0097,.092)):
        q=wave(axis,w,1.3 if w>.02 else .36)
        slope(cloth,a,axis,np.sin(q)*(wide if w>.02 else fine))
    seam=TAU*(5.6*smooth_abs+3.5*z+.60*y)+.46*np.sin(8*y+seed)
    thread=np.exp(-13*(1-np.cos(seam)))*(.50+.50*np.cos(TAU*(y*49+z*4)))
    slope(cloth,.20,(handed*.86,.13,.48),thread*np.sin(seam)*wide)
    # Soft tanned hide: sparse pebbled depressions and elongated stressed grain.
    for axis,w,a in (((.79,.27,.56),.0125,.066),((-.55,.76,.42),.016,.078),
                      ((.13,.40,.91),.036,.079)):
        q=wave(axis,w,2.8);patch=.38+.62*np.sin(q*.49+phase)**2
        slope(leather,a,axis,np.sin(q)*patch*wide)
    # Traces on burnished trim run with the surface, leaving polished enamel calm.
    for axis,w,a in (((.88,.17,.44),.023,.042),((.42,-.08,-.90),.010,.035)):
        slope(metal,a,axis,np.sin(wave(axis,w,.52))*(wide if w>.015 else fine))
    slope(unpainted,.030,(.71,.21,.64),np.sin(wave((.71,.21,.64),.038,1.2))*wide)
    G-=N*dot(G,N)[:,None]
    G*=1.42
    length=np.linalg.norm(G,axis=1)
    return G*np.minimum(1,.65/np.maximum(length,EPS))[:,None]


def texture_meta(path,key):
    meta=Path(str(path)+".meta")
    if meta.exists():return
    source=(DESTINATION/(key+"_Albedo.png.meta")).read_text(encoding="utf-8-sig")
    import re
    changes={"guid":uuid.uuid5(uuid.NAMESPACE_URL,"projectf/body-normals/"+key).hex,
        "sRGBTexture":"0","textureType":"1","convertToNormalMap":"0","flipGreenChannel":"0",
        "enableMipMap":"1","filterMode":"2","aniso":"4","alphaUsage":"0","alphaIsTransparency":"0"}
    for prop,value in changes.items():
        source=re.sub(r"(?m)^(\s*"+prop+r":) .*$",r"\g<1> "+value,source)
    meta.write_text(source,encoding="utf-8")


def linear_texture(path,size,mode):
    with Image.open(path) as im:
        # The fourth channel is leather membership, not opacity: Pillow normally
        # premultiplies RGBA when resizing and would erase pure fur/feather/linen.
        channels=im.convert(mode).split()
        return np.stack([np.asarray(c.resize((size,size),Image.Resampling.BILINEAR)) for c in channels],axis=2)


def seam_angles(uv,tri,original,n,tangents,sign,atlas):
    """Decode adjacent chart-edge texels back to the original welded surface."""
    edges=tri[:,[0,1,1,2,2,0]].reshape(-1,2)
    opposite=tri[:,[2,0,1]].reshape(-1)
    ids=original[edges]
    sorted_edges=np.sort(ids,axis=1)
    key=sorted_edges[:,0].astype("u8")*np.uint64(original.max()+1)+sorted_edges[:,1]
    order=np.argsort(key,kind="stable");sorted_key=key[order]
    eq=np.flatnonzero(sorted_key[:-1]==sorted_key[1:])
    a,b=order[eq],order[eq+1]
    separated=np.any(np.sort(edges[a],axis=1)!=np.sort(edges[b],axis=1),axis=1)
    a,b=a[separated],b[separated]
    if not len(a):return np.zeros(1)
    stride=max(1,len(a)//2048)
    size=atlas.shape[0]
    def decode(q):
        ends=edges[q];mid=uv[ends].mean(1)
        inside=uv[opposite[q]]-mid
        inside*=np.minimum(.23,.65/np.maximum(np.linalg.norm(inside,axis=1)*size,EPS))[:,None]
        check=mid+inside
        x=np.clip((check[:,0]*size).astype(int),0,size-1)
        y=np.clip(((1-check[:,1])*size).astype(int),0,size-1)
        sample=unit(atlas[y,x].astype("f")/127.5-1)
        N=unit(n[ends].mean(1));T=tangents[ends].mean(1)
        T=unit(T-N*dot(T,N)[:,None])
        B=np.cross(N,T)*sign[ends[:,0],None]
        return unit(T*sample[:,0,None]+B*sample[:,1,None]+N*sample[:,2,None])
    ours,theirs=decode(a[::stride]),decode(b[::stride])
    return np.degrees(np.arccos(np.clip(dot(ours,theirs),-1,1)))


def check_frame_convention():
    p=np.array([[0,0,0],[1,0,0],[0,1,0]],dtype="f")
    n=np.tile(np.array([0,0,1],"f"),(3,1))
    tri=np.array([[0,1,2]])
    for mirror in (1,-1):
        uv=p[:,:2]*[mirror,1]
        T,sign,_=tangent_frames(p,n,uv.astype("f"),tri)
        B=np.cross(n,T)*sign[:,None]
        desired=unit(np.tile(np.array([.24,-.33,1],"f"),(3,1)))
        local=np.stack((dot(desired,T),dot(desired,B),dot(desired,n)),1)
        restored=T*local[:,0,None]+B*local[:,1,None]+n*local[:,2,None]
        if not (np.allclose(restored,desired,atol=1.e-5) and np.all(B[:,1]>.999)):
            raise ValueError("Tangent parity or texture +V axis is inverted")
        identity=T*0+B*0+n
        if not np.array_equal(identity,n):raise ValueError("non-neutral tangent origin")


def bake(key,size,dest=DESTINATION):
    check_frame_convention()
    digest=hashlib.sha256()
    for source in (Path(__file__), SOURCE/(key+".pfuv"), GUIDES/(key+"_Classes.png"),
                   DESTINATION/(key+"_Surface.png")):
        digest.update(source.read_bytes())
    checksum=digest.hexdigest()
    report=QA/(f"{key}-{size}.json")
    path=dest/(key+"_Normal.png")
    if dest==DESTINATION and path.is_file() and Path(str(path)+".meta").is_file() and report.is_file():
        cached=json.loads(report.read_text(encoding="utf-8"))
        if cached.get("input_sha256")==checksum and cached.get("size_bytes")==path.stat().st_size:
            return path
    p,n,residual,uv,tri,original=load_body(key)
    tv,sign,footprint=tangent_frames(p,n,uv,tri)
    cls=linear_texture(GUIDES/(key+"_Classes.png"),size,"RGBA")
    orm=linear_texture(DESTINATION/(key+"_Surface.png"),size,"RGB")
    morton=uv.copy();morton[:,1]=1-morton[:,1]
    atlas=np.empty((size,size,3),np.uint8);atlas[:]=[128,128,255]
    covered=np.zeros((size,size),bool)
    def at(data,bary,index):
        return np.einsum("ij,ijk->ik",bary,data[index])
    for face,x,y,bary in pixels(morton[tri]*size,size,size):
        if not len(face):continue
        ids=tri[face]
        pos=at(p,bary,ids);normal=unit(at(n,bary,ids))
        tangent=at(tv,bary,ids);tangent=unit(tangent-normal*dot(tangent,normal)[:,None])
        parity=np.where((bary*sign[ids]).sum(1)>=0,1.,-1.).astype("f")
        bitangent=np.cross(normal,tangent)*parity[:,None]
        guides=cls[y,x].astype("f")/255
        metallic=orm[y,x,2].astype("f")/255.
        guides*=((1-metallic)/np.maximum(1.,guides.sum(1)))[:,None]
        slope=relief(key,pos,normal,at(residual,bary,ids),guides,metallic,footprint[face]/size)
        encoded=unit(np.stack((-dot(slope,tangent),-dot(slope,bitangent),np.ones(len(x),"f")),axis=1))
        atlas[y,x]=np.uint8(np.clip(np.rint(encoded*127.5+127.5),0,255))
        covered[y,x]=True
    if covered.mean()<.10:raise ValueError(key+" lacks atlas coverage")
    # Duplicate normals are evaluated in each island's own tangent frame. Fill its
    # surrounding gutter from that same chart's nearest covered texel before the mip chain.
    nearest=distance_transform_edt(~covered,return_distances=False,return_indices=True)
    atlas=atlas[nearest[0],nearest[1]]
    dest.mkdir(parents=True,exist_ok=True)
    temp=path.with_suffix(".partial")
    Image.fromarray(atlas).save(temp,format="PNG",compress_level=4);temp.replace(path)
    if dest==DESTINATION:texture_meta(path,key)
    sample=atlas[covered][::3].astype("f")/127.5-1
    length=np.linalg.norm(sample,axis=1)
    degrees=np.degrees(np.arccos(np.clip(sample[:,2]/length,-1,1)))
    if abs(length-1).max()>.0071 or degrees.max()>35 or np.any(sample[:,2]<=0):
        raise ValueError(key+" has invalid unit normals or excessive slope")
    if degrees.mean()<.65:raise ValueError(key+" has an ineffective flat normal map")
    seams=seam_angles(uv,tri,original,n,tv,sign,atlas)
    stats={"key":key,"resolution":size,"coverage":round(float(covered.mean()),4),"input_sha256":checksum,
           "mean_degrees":round(float(degrees.mean()),3),"p95_degrees":round(float(np.percentile(degrees,95)),3),
           "max_length_error":round(float(abs(length-1).max()),6),"size_bytes":path.stat().st_size,
           "seam_samples":len(seams),"seam_median_degrees":round(float(np.median(seams)),3),
           "seam_p95_degrees":round(float(np.percentile(seams,95)),3),
           "median_surface_mm_per_texel":round(float(np.median(footprint)*1000/size),3)}
    QA.mkdir(parents=True,exist_ok=True)
    report.write_text(json.dumps(stats,indent=2),encoding="utf-8")
    print(json.dumps(stats),flush=True)
    return path


if __name__=="__main__":
    arg=argparse.ArgumentParser(description=__doc__)
    arg.add_argument("heroes",nargs="*")
    arg.add_argument("--size",type=int,choices=(1024,2048),default=2048)
    arg.add_argument("--output",type=Path,default=DESTINATION)
    args=arg.parse_args()
    for hero in args.heroes or sorted(p.stem for p in SOURCE.glob("*.bin")):
        bake(hero,args.size,args.output)
