"""Overlapping shoulder plumage, registered to the owl turnaround and its articulated upper arm."""
import numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates
from fighter_anatomy import radii


def paint_tiles(directory, reference):
    original=np.asarray(Image.open(reference).convert("RGB"),float)
    y,x=np.mgrid[:256,:256]
    across=np.clip(((x+.5)/256-.065)/.87,0,1)*2-1
    along=np.clip(1-((1-(y+.5)/256-.065)/.87-.035)/.40,0,1)
    # Two overlapping, intact vanes from the original front of the mantle.
    for index,(root,tip,width) in enumerate([((200,240),(184,272),6.2),((175,268),(151,302),7.4)]):
        root,tip=np.array(root),np.array(tip)
        axis=tip-root;side=np.array([-axis[1],axis[0]])/np.linalg.norm(axis)
        half=width*(.18+.82*np.sin(np.pi*np.clip(along*.85+.085,0,1))**.67)
        p=root+along[:,:,None]*axis+(across*half)[:,:,None]*side
        rgb=np.stack([map_coordinates(original[:,:,i],(p[:,:,1],p[:,:,0]),order=1) for i in range(3)],axis=-1)
        spine=np.exp(-(across/.046)**2)*(1-along*.84)
        barbs=np.sin(2*np.pi*(19*along-2.3*abs(across)+.17*np.sin(along*10)))
        rgb*=((.91+.09*(1-across**2))+.033*barbs)[:,:,None]
        rgb+=spine[:,:,None]*np.array([28,23,15])
        height=1.55*spine+.30*barbs*np.sin(np.pi*along)+.22*(1-across**2)
        dy,dx=np.gradient(height)
        norm=np.stack([-dx,dy,np.ones_like(dx)],axis=-1);norm/=np.linalg.norm(norm,axis=-1,keepdims=True)
        orm=np.stack([.88+.10*(1-abs(across)),.78-.11*spine+.025*barbs,np.zeros_like(dx)],axis=-1)
        for name,tile in (("pigment",rgb),("surface",orm*255),("normal",(norm*.5+.5)*255)):
            target=directory/(name+".png")
            atlas=np.array(Image.open(target).convert("RGB"))
            origin=(2+index)*256
            atlas[896:,origin:origin+256]=np.uint8(np.clip(tile[128:]+.5,0,255))
            Image.fromarray(atlas).save(target,optimize=True)


def fit(mesh, material_uv):
    h=1.91
    a=np.linspace(-1,1,7);v=np.linspace(0,1,12)
    cols=len(a)
    tris=[]
    for j in range(len(v)-1):
        for i in range(cols-1):
            k=j*cols+i;tris.extend(((k,k+cols,k+cols+1),(k,k+cols+1,k+1)))
    aa,vv=np.meshgrid(a,v)
    for side in (-1,1):
        mesh.bone=(side,.259062,.39339)
        for tier,(start,length,count) in enumerate(((.224,.061,6),(.256,.073,7),(.289,.076,7),(.322,.076,6))):
            for n,center in enumerate(np.linspace(-1.82,1.72,count)):
                angle=center+(.15 if tier%2 else -.05)
                t=start+.0035*np.cos(center*2.7+tier)+vv*length
                cx,rx,rz,cz=radii("owl",t)
                # The lowest tier extends over the sleeve, with a narrower asymmetric tip.
                width=(.004+.034*np.sin(np.pi*(.08+.91*vv))**.73)*(.94+.08*np.sin(n+tier))
                theta=angle+.16*vv*np.sin(center+.50)+aa*width/np.maximum(.038,h*(rx+rz)*.5)
                ridge=.0062*(1-aa**2)*np.sin(np.pi*(.13+.83*vv))
                offset=.003+.005*vv+ridge+.0028*(3-tier)
                px=side*(cx*h+(rx*h+offset)*np.cos(theta))
                pz=cz*h+(rz*h+offset)*np.sin(theta)
                py=(1-t)*h+.0048*aa*aa*vv
                points=np.stack((px,py,pz),axis=-1)
                norm=np.cross(np.gradient(points,axis=1),np.gradient(points,axis=0))
                outward=np.stack((side*np.cos(theta),np.zeros_like(theta),np.sin(theta)),axis=-1)
                norm*=np.where((norm*outward).sum(-1,keepdims=True)>=0,1,-1)
                finish="cream" if (n+2*tier)%5==0 else "feather"
                uv=material_uv(finish,(aa+1)*.5,1-vv)
                mesh.patch(points,norm,uv,tris)
                # A thin reverse vane stays visible when the shoulder lifts during a shot.
                thickness=(.0007+.0015*(1-aa**2)*(1-vv))[:,:,None]
                back=points-thickness*outward
                mesh.patch(back,-norm,uv,tris)
