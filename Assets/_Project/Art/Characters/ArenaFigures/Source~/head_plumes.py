"""Fit cheek locks and layered neck feathers to their original painted skins."""
import math
from pathlib import Path
import struct

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

ROOT=Path(__file__).resolve().parent
SCULPT=np.dtype([("p","<f4",3),("n","<f4",3),("views","<f4",6),("j","u1",4),("w","<f4",4)])
VERTEX=np.dtype([("p","<f4",3),("n","<f4",3),("uv","<f4",2),("j","u1",4),("w","<f4",4)])
REMAP=np.dtype([("i","<u4"),("uv","<f4",2)])

# Each silhouette is authored separately. Angle travels from the muzzle towards
# the nape; length, swept angle, width and projection control one tapered lock.
DESIGN={
    "wolf":(-.055,[
        (1.806,57,.089,19,.036,.038),(1.777,76,.124,22,.041,.060),
        (1.768,103,.142,18,.049,.056),(1.759,133,.124,14,.048,.043),
        (1.724,67,.082,18,.036,.043),(1.712,89,.104,21,.041,.051),
        (1.700,115,.102,18,.043,.040),(1.702,145,.111,13,.046,.039),
        (1.710,165,.102,7,.031,.030)]),
    "fox":(-.065,[
        (1.733,53,.053,25,.023,.036),(1.721,74,.073,28,.032,.052),
        (1.720,100,.101,17,.033,.047),(1.716,132,.114,13,.034,.035),
        (1.677,60,.051,16,.024,.032),(1.672,86,.068,21,.027,.044),
        (1.658,114,.081,16,.031,.035),(1.650,150,.083,11,.030,.030)]),
    "owl":(-.043,[
        (1.693,82,.052,11,.027,.024),(1.688,106,.064,10,.031,.028),
        (1.675,136,.065,8,.033,.026),(1.622,88,.049,9,.023,.019),
        (1.621,117,.061,11,.028,.025),(1.610,151,.059,7,.030,.022)]),
    "hawk":(-.015,[
        (1.814,74,.081,19,.022,.031),(1.806,99,.100,18,.026,.042),
        (1.805,128,.113,14,.029,.048),(1.805,157,.101,10,.032,.037),
        (1.757,81,.077,17,.024,.029),(1.751,106,.104,17,.029,.038),
        (1.755,134,.108,14,.032,.041),(1.753,159,.102,8,.027,.031)])}


def unit(x):
    return x/np.maximum(1.e-12,np.linalg.norm(x,axis=-1,keepdims=True))


class Skin:
    def __init__(self,key):
        raw=(ROOT/"Sculpts"/(key+".bin")).read_bytes()
        _,_,n,_=struct.unpack_from("<4sIII",raw)
        data=np.frombuffer(raw,SCULPT,n,16)
        seam=(ROOT/"Sculpts"/(key+".pfuv")).read_bytes()
        _,_,_,n,faces=struct.unpack_from("<4sIIII",seam)
        remap=np.frombuffer(seam,REMAP,n,52)
        tri=np.frombuffer(seam,"<u4",faces*3,52+12*n).reshape(-1,3)
        edges=coo_matrix((np.ones(faces*3,dtype=np.uint8),(tri.ravel(),tri[:,[1,2,0]].ravel())),shape=(n,n))
        _,chart=connected_components(edges,directed=False)
        tri=tri[np.all(data["p"][remap["i"][tri],1]>1.42,axis=1)]
        self.chart=chart[tri[:,0]]
        self.uv=remap["uv"][tri].astype(float)
        self.source=data[remap["i"][tri]]
        self.p=self.source["p"].astype(float)
        self.low=self.p[:,:,1].min(1)
        self.high=self.p[:,:,1].max(1)

    def sample(self,y,angle,center_z):
        outward=np.array([math.sin(angle),0,math.cos(angle)])
        side=np.array([math.cos(angle),0,-math.sin(angle)])
        centre=np.array([0,y,center_z])
        ids=np.flatnonzero((self.low<=y)&(self.high>=y))
        p=self.p[ids]-centre
        plane=np.stack((p@side,p[:,:,1]),axis=2)
        a=plane[:,0]-plane[:,2];b=plane[:,1]-plane[:,2];c=-plane[:,2]
        cross=lambda l,r:l[:,0]*r[:,1]-l[:,1]*r[:,0]
        den=cross(a,b);den=np.where(abs(den)>1e-10,den,np.nan)
        u=cross(c,b)/den;v=cross(a,c)/den;w=1.-u-v
        bary=np.stack((u,v,w),axis=1)
        dist=(bary*(p@outward)).sum(1)
        good=(bary.min(1)>=-1e-6)&(dist>.012)
        if not good.any():raise ValueError(f"Missing local neck surface at {y:.3f}/{math.degrees(angle):.1f}")
        best=np.argmin(np.where(good,dist,np.inf))
        i=ids[best]
        weights=np.zeros(14)
        np.add.at(weights,self.source["j"][i].ravel(),(self.source["w"][i]*bary[best,:,None]).ravel())
        return centre+dist[best]*outward,bary[best]@self.uv[i],weights,i

    def projected_uv(self,tri,positions):
        p=self.p[tri]
        basis=np.stack((p[1]-p[0],p[2]-p[0]))
        t=(positions-p[0])@np.linalg.pinv(basis)
        bary=np.column_stack((1.-t.sum(1),t)).clip(.008,None)
        bary/=bary.sum(1,keepdims=True)
        # A tiny footprint stays wholly inside one painted triangle, including
        # on a chart boundary where two projected corners would otherwise coincide.
        return (.97*bary+.03*np.eye(3))@self.uv[tri]


def plume(skin,key,center_z,sign,settings):
    y0,angle,length,sweep,width,lift=settings
    rings,sides=11,12
    t,section=np.meshgrid(np.linspace(0,1,rings),np.arange(sides)*2*math.pi/sides,indexing="ij")
    cross=np.cos(section)
    # The wolf's locks bunch in the middle, fox tips flick backwards, while
    # the hawk retains the fuller outer vane and the raised central shaft.
    feather=key in ("hawk","owl")
    shape=(.075+.925*np.sin(math.pi*(.14+.854*t))**(.76 if feather else .95))
    shape*=1.-.20*t
    arc=angle+sweep*t**1.38
    hh=y0-length*t+.007*cross*t
    if key=="fox":hh+=.032*t**3
    angle_rad=np.radians(arc)
    mid=np.array([skin.sample(y,sign*a,center_z)[0] for y,a in zip(hh[:,0],angle_rad[:,0])])
    radial=np.maximum(.075,np.linalg.norm(mid[:,[0,2]]-np.array([0,center_z]),axis=1))
    yaw=sign*(angle_rad+cross*width*shape/radial[:,None])
    points=np.empty((rings,sides,3));backing=points.copy()
    coords=np.empty((rings,sides,2));source=np.empty((rings,sides),int)
    root_weight=skin.sample(y0,sign*np.radians(angle),center_z)[2]
    for i,j in np.ndindex(rings,sides):
        base,uv,_,idx=skin.sample(hh[i,j],yaw[i,j],center_z)
        backing[i,j]=base;coords[i,j]=uv;source[i,j]=idx
        # Sink the broad roots into the skin, then lift and sweep the distal half.
        gr=t[i,j]
        depth=(.006 if feather else .013)*shape[i,j]*np.sin(section[i,j])
        ridge=np.maximum(0,np.sin(section[i,j]))**7*(.0038 if feather else .002)*shape[i,j]
        reach=-.0075*(1-gr)**3+lift*(gr**1.22)+depth+ridge
        points[i,j]=base+np.array([np.sin(yaw[i,j]),0,np.cos(yaw[i,j])])*reach
    tangent=np.roll(points,-1,axis=1)-np.roll(points,1,axis=1)
    n=unit(np.cross(tangent,np.gradient(points,axis=0)))
    centroid=points.mean(1,keepdims=True)
    if np.sum(n*(points-centroid))<0:n=-n
    joints=np.argsort(root_weight)[-4:][::-1]
    weights=root_weight[joints].clip(0,1);weights/=weights.sum()
    # Each grid face inherits pigment from the same spot on the original skin.
    # At an unwrap seam, continue the nearest chart across this small face.
    # Separate UVs per face preserve chart borders without visible colour streaks.
    pieces=[]
    for i in range(rings-1):
        for j in range(sides):
            k=(j+1)%sides
            for face in (((i,j),(i+1,j),(i,k)),((i,k),(i+1,j),(i+1,k))):
                a,b=np.array(face).T
                pos=points[a,b];norm=n[a,b];uv=coords[a,b].copy()
                # The underside shares the same paint as the face. Its paired
                # vertices are close in UV at the leading edge and may flatten.
                uv_edge=uv[1:]-uv[0]
                determinant=uv_edge[0,0]*uv_edge[1,1]-uv_edge[1,0]*uv_edge[0,1]
                if np.ptp(skin.chart[source[a,b]]) or np.ptp(uv,axis=0).max()>.065 or abs(determinant)<1.e-9:
                    uv=skin.projected_uv(source[a[0],b[0]],backing[a,b])
                uv=np.clip(uv,.0001,.9999)
                edge=uv[1:]-uv[0]
                if abs(edge[0,0]*edge[1,1]-edge[1,0]*edge[0,1])<1.e-9:
                    original=skin.uv[source[a[0],b[0]]]
                    uv=.74*original.mean(0)+.26*original
                face_area=np.cross(pos[1]-pos[0],pos[2]-pos[0])
                if np.linalg.norm(face_area)<1e-10:continue
                row=np.zeros(3,dtype=VERTEX)
                row["p"]=pos;row["n"]=norm;row["uv"]=uv;row["j"]=joints;row["w"]=weights
                pieces.append(row if face_area@norm.mean(0)>0 else row[[0,2,1]])
    return np.concatenate(pieces)


def bake(key):
    center_z,settings=DESIGN[key]
    skin=Skin(key)
    result=np.concatenate([plume(skin,key,center_z,sign,s) for s in settings for sign in (-1,1)])
    # Reuse exact smooth vertices within each UV chart.
    verts,indices=np.unique(result,return_inverse=True)
    tris=indices.astype("<u4").reshape(-1,3)
    assert np.isfinite(verts["p"]).all() and np.allclose(np.linalg.norm(verts["n"],axis=1),1,atol=.001)
    assert np.allclose(verts["w"].sum(1),1,atol=1.e-5) and np.unique(verts["j"]).max()<14
    folder=ROOT/"Ruffs";folder.mkdir(exist_ok=True)
    path=folder/(key+".bin");temp=path.with_suffix(".partial")
    temp.write_bytes(struct.pack("<4sIII",b"PFRG",1,len(verts),len(tris))+verts.tobytes()+tris.tobytes())
    temp.replace(path)
    print(key,len(verts),"vertices",len(tris),"faces",flush=True)


if __name__=="__main__":
    for hero in DESIGN:bake(hero)
