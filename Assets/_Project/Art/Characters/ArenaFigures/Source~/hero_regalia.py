"""Bake hand-authored hero equipment in the neutral fighter rig's Unity-local metres."""
import math
from pathlib import Path
import struct

import numpy as np
from regalia_surfaces import bake as bake_surfaces


HERE = Path(__file__).resolve().parent
OUT = HERE / "Regalia"
TAU = 2 * math.pi
V = np.asarray

# Rows in the image run from its top edge. UV0 runs from its bottom edge.
# Each pigment has its own roughness and metalness, which are also exported to glTF.
FINISH = {
    "brass": ((125, 92, 66), .49, .77), "gold": ((174, 142, 106), .40, .82),
    "teal": ((35, 86, 89), .48, .39), "steel": ((81, 82, 86), .45, .73),
    "leather": ((63, 45, 42), .77, .01), "strap": ((101, 69, 48), .66, .02),
    "cloth": ((48, 103, 106), .84, 0), "ivory": ((237, 213, 171), .48, .02),
    "edge": ((214, 202, 176), .29, .91), "gunmetal": ((55, 60, 66), .49, .68),
    "patina": ((32, 64, 69), .57, .57), "copper": ((143, 96, 71), .46, .77),
    "walnut": ((100, 59, 42), .54, .01), "gem": ((91, 170, 163), .22, .49),
    "feather": ((154, 111, 76), .77, 0), "cream": ((208, 182, 142), .78, 0),
}


def unit(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1.e-12)


def bezier(a,b,c,d,count=18):
    t=np.linspace(0,1,count)[:,None]
    return (1-t)**3*V(a)+3*(1-t)**2*t*V(b)+3*(1-t)*t**2*V(c)+t**3*V(d)


def material_uv(name,u,v):
    if name in ("herb","blossom","feather","cream"):
        upper=name in ("herb","blossom")
        name={"herb":"feather","blossom":"cream"}.get(name,name)
        v=(.54 if upper else .035)+v*.40
    tile=list(FINISH).index(name)
    return np.stack(((tile%4 + .065+.87*u)/4, ((3-tile//4)+.065+.87*v)/4), -1)


class Mesh:
    def __init__(self):
        self.vertices=[]; self.triangles=[]; self.count=0; self.bone=4

    def patch(self,p,n,uv,tri):
        p=np.asarray(p,float).reshape(-1,3); n=unit(n).reshape(-1,3)
        tri=np.asarray(tri,np.int32).reshape(-1,3)
        f=np.cross(p[tri[:,1]]-p[tri[:,0]],p[tri[:,2]]-p[tri[:,0]])
        keep=np.linalg.norm(f,axis=1)>1e-10
        tri=tri[keep].copy();f=f[keep]
        reverse=(f*n[tri].sum(1)).sum(1)<0
        tri[reverse]=tri[reverse][:,[0,2,1]]
        self.triangles.append(tri+self.count)
        self.vertices.append((p,n,uv.reshape(-1,2),self.bone))
        self.count+=len(p)

    def loft(self, rings, finishes, hard=.2, caps=(True,True), planar=None):
        rings=np.asarray(rings, float)
        rows, sides = rings.shape[:2]
        center=rings.mean(1)
        around=np.roll(rings,-1,axis=1)-np.roll(rings,1,axis=1)
        length=np.gradient(rings,axis=0)
        normals=unit(np.cross(around,length))
        normals*=np.where((normals*(rings-center[:,None])).sum(-1,keepdims=True)<0,-1,1)
        if isinstance(finishes,str): finishes=[finishes]*sides
        perimeter=np.r_[0,np.cumsum(np.linalg.norm(np.roll(rings,-1,axis=1)-rings,axis=2).mean(0))]
        along=np.r_[0,np.cumsum(np.linalg.norm(np.diff(rings,axis=0),axis=2).mean(1))]
        span=max(.085,perimeter[-1],along[-1])
        a=np.arange(rows-1)*2
        faces=np.stack((np.column_stack([a,a+1,a+2]),np.column_stack([a+1,a+3,a+2])),axis=1)
        for i in range(sides):
            j=(i+1)%sides
            pp=rings[:,[i,j]]
            nn=normals[:,[i,j]]
            common=unit(nn.sum(1))[:,None]
            if planar:
                u,v=planar(pp)
            else:
                u,v=np.meshgrid(.5+(perimeter[i:i+2]-.5*perimeter[-1])/span,.5+(along-.5*along[-1])/span)
            self.patch(pp,nn*(1-hard)+common*hard,material_uv(finishes[i],u,v),faces)
        for (idx,adjacent),closed in zip(((0,1),(-1,-2)),caps):
            if not closed:continue
            cap=np.vstack([center[idx],rings[idx]])
            aim=unit(center[idx]-center[adjacent])
            if np.linalg.norm(aim)<.1: continue
            theta=np.arange(sides)*TAU/sides
            q=np.vstack([np.array([.5,.5]),.5+.40*np.column_stack((np.cos(theta),np.sin(theta)))])
            face=np.column_stack([np.zeros(sides),1+np.arange(sides),1+(np.arange(sides)+1)%sides])
            u,v=planar(cap) if planar else (q[:,0],q[:,1])
            self.patch(cap,np.tile(aim,(sides+1,1)),material_uv(finishes[0],u,v),face)

    def save(self,key):
        dtype=np.dtype([("p","<f4",3),("n","<f4",3),("uv","<f4",2),("b","u1",4),("w","<f4",4)])
        result=np.zeros(self.count,dtype=dtype)
        start=0
        for p,n,uv,b in self.vertices:
            part=result[start:start+len(p)]
            part["p"],part["n"],part["uv"]=p,n,uv
            if isinstance(b,tuple):
                from fighter_anatomy import ease
                side,shoulder,elbow=b
                h=1-p[:,1]/1.91
                chest=(1-ease(.218,shoulder+.042,h))*.66
                fore=ease(elbow-.034,elbow+.049,h)
                weights=np.stack((chest,(1-fore)*(1-chest),fore*(1-chest)),axis=1)
                order=np.argsort(-weights,axis=1)
                part["b"][:,:3]=np.array([1,3 if side<0 else 5,4 if side<0 else 6])[order]
                part["w"][:,:3]=np.take_along_axis(weights,order,axis=1)
            elif b=="shell":
                chest=np.clip((p[:,1]-.90)/.31,0,1)
                chest=chest**2*(3-2*chest)
                first=chest>=.5
                part["b"][:,0]=first
                part["b"][:,1]=~first
                part["w"][:,0]=np.where(first,chest,1-chest)
                part["w"][:,1]=1-part["w"][:,0]
            else:
                part["b"][:,0],part["w"][:,0]=b,1
            start+=len(p)
        tri=np.concatenate(self.triangles).astype("<u4")
        if not (dtype.itemsize==52 and np.all(np.isfinite(result["p"])) and
                np.max(abs(np.linalg.norm(result["n"],axis=1)-1))<.0002 and tri.max()<self.count
                and result["uv"].min()>0 and result["uv"].max()<1):
            raise ValueError(f"Invalid {key} regalia topology or UVs")
        temp=OUT/(key+".partial")
        with temp.open("wb") as f:
            f.write(struct.pack("<4sIII",b"PFRG",1,len(result),len(tri)))
            f.write(result.tobytes());f.write(tri.tobytes())
        temp.replace(OUT/(key+".bin"))
        print(key, len(result), "vertices,", len(tri), "triangles, bones",np.unique(result["b"][:,0]))


def frames(path,profile_direction):
    tangent=unit(np.gradient(path,axis=0))
    initial=np.broadcast_to(profile_direction,tangent.shape)
    side=unit(initial-(tangent*initial).sum(1,keepdims=True)*tangent)
    if np.any(np.linalg.norm(side,axis=1)<.05):
        raise ValueError("Cross section lost its orientation")
    return side,unit(np.cross(tangent,side))


def rod(m,path,radius,finish,profile_direction=(0,0,1),sides=8):
    path=V(path,float);side,up=frames(path,profile_direction)
    radius=np.broadcast_to(radius,(len(path),))
    a=np.arange(sides)*TAU/sides
    m.loft(path[:,None]+radius[:,None,None]*(np.cos(a)[None,:,None]*side[:,None]+np.sin(a)[None,:,None]*up[:,None]),finish,.16)


def blade(m,path,width,depth,plane,finishes):
    # Eight distinct faces describe the edge bevel, fullered shoulder and heavy back.
    path=V(path,float);side,up=frames(path,plane)
    wx=np.broadcast_to(width,(len(path),));th=np.broadcast_to(depth,(len(path),))
    section=np.array([[1,0],[.81,.44],[.22,1],[-.65,.44],[-1,0],[-.67,-.58],[.19,-.92],[.81,-.35]])
    rings=(path[:,None]+side[:,None]*(wx[:,None]*section[None,:,0])[:,:,None]+
           up[:,None]*(th[:,None]*section[None,:,1])[:,:,None])
    m.loft(rings,finishes,.82)


def track(n,knots):
    return np.interp(np.linspace(0,1,n),np.linspace(0,1,len(knots)),knots)


FIT_Y=(.045,.08,.12,.16,.20,.24,.28,.32)
# Measured cross-sections of the final hand/forearm mesh in its local frame.
# Every row is (centre across, centre out, across radius, out radius, shear).
FIT={
 "wolf":[(-.014,-.007,.101,.069,.356),(.012,.008,.077,.074,.047),(.019,.013,.085,.080,.037),
         (.021,.017,.099,.091,.117),(.022,.015,.105,.095,-.113),(.017,.011,.102,.090,-.127),
         (.010,.003,.103,.088,-.225),(.002,-.005,.080,.074,-.097)],
 "fox":[(.006,-.003,.041,.037,-.110),(.008,.003,.044,.044,-.103),(.009,.005,.052,.053,-.169),
        (.010,.005,.057,.056,-.181),(.010,.005,.057,.055,-.177),(.007,.003,.050,.048,-.164),
        (.001,0,.041,.040,-.203),(-.007,0,.040,.040,-.266)],
 "owl":[(.006,-.002,.049,.049,.058),(.010,.007,.054,.052,-.045),(.010,.007,.064,.060,-.079),
        (.012,.008,.075,.070,-.136),(.011,.006,.081,.077,-.200),(.010,.001,.078,.072,-.088),
        (.007,-.003,.069,.066,-.162),(.002,-.002,.058,.058,-.182)]
}


class Arm:
    def __init__(self,grip,elbow,sign,key):
        self.p=V(grip,float);self.up=unit(V(elbow)-self.p);self.sign=sign
        self.fit=np.array(FIT[key])
        self.guard_length=.88 if key=="fox" else 1.
        face=unit([sign*.72,.06,.94])
        self.face=unit(face-self.up*np.dot(face,self.up))
        self.side=unit(np.cross(self.up,self.face))*sign

    def on(self,xyz):
        xyz=V(xyz,float)
        return self.p+xyz[...,0,None]*self.side+xyz[...,1,None]*self.up+xyz[...,2,None]*self.face

    def surface(self,dx,y,clearance):
        y=y*self.guard_length
        cx,cz,rx,rz,rho=(np.interp(y,FIT_Y,q) for q in self.fit.T)
        u=np.clip(dx/rx,-.995,.995)
        z=cz+rz*(rho*u+np.sqrt((1-rho*rho)*(1-u*u)))+clearance
        return self.on(np.stack(np.broadcast_arrays(cx+dx,y,z),axis=-1))

    def around(self,theta,y,gap):
        y=y*self.guard_length
        cx,cz,rx,rz,rho=(np.interp(y,FIT_Y,q) for q in self.fit.T)
        sn=np.sin(theta);co=np.cos(theta)
        return self.on(np.stack((cx+(rx+gap)*sn,y,cz+(rz+gap)*(rho*sn+np.sqrt(1-rho*rho)*co)),axis=1))


def wrap(m,arm,levels,finishes):
    theta=np.arange(24)*TAU/24
    rings=[]
    for i,(y,rx,rz,roll) in enumerate(levels):
        gap=.0035 if i in (0,len(levels)-1) else .007 if i in (1,len(levels)-2) else .005
        rings.append(arm.around(theta,y+.010*np.cos(theta+roll),gap))
    # Distinct raised shoulders catch light on both borders rather than floating bands.
    for i,finish in enumerate(finishes):
        m.loft(rings[i:i+2],finish,.08,(i==0,i==len(finishes)-1))


def shield(m,arm,outline,yc,radius,bulge,finishes):
    outline=V(outline,float); center=np.array([0.,yc])
    rings=[]
    for factor,h in ((.94,-.010),(1.,0),(.92,.010),(.76,.017),(.68,.016),(.15,bulge)):
        xy=center+(outline-center)*factor
        rings.append(arm.surface(xy[:,0],xy[:,1],.008+h))
    hull=np.concatenate(rings)-arm.p
    a,b=hull@arm.side,hull@arm.up
    center_u,center_v=(a.max()+a.min())*.5,(b.max()+b.min())*.5
    span=max(np.ptp(a),np.ptp(b))/.96
    def planar(p):
        v=p-arm.p
        return .5+(v@arm.side-center_u)/span,.5+(v@arm.up-center_v)/span
    for i,finish in enumerate(finishes):
        m.loft(rings[i:i+2],finish,.70,(i==0,i==len(finishes)-1),planar)


def bracer(m,arm,slender):
    scale=.83 if slender else 1.
    levels=[(.060,.061,.060,0),(.071,.067,.064,.1),(.113,.067,.064,.2),
            (.121,.073,.069,.2),(.140,.071,.069,.4),(.213,.082,.079,.6),
            (.248,.087,.081,.8),(.260,.085,.080,1)]
    wrap(m,arm,[(y,rx*scale,rz*scale,r) for y,rx,rz,r in levels],
         ["brass","leather","gold","brass","cloth" if not slender else "leather","patina","brass"])
    for val in (.144,.172,.2):
        th=np.linspace(-2.25,1.94,21)
        path=arm.around(th,val+.021*th,.009)
        rod(m,path,.0038 if slender else .0048,"strap" if slender else "teal",arm.up)
    outline=[(-.012,.051),(-.053,.107),(-.040,.162),(-.078,.235),(-.048,.253),
             (.006,.320),(.030,.274),(.076,.251),(.052,.204),(.057,.161),(.028,.131)]
    pts=np.asarray(outline);pts[:,0]*=scale
    shield(m,arm,pts,.192,.080*scale,.028,["gunmetal","brass","gold","gunmetal","teal" if not slender else "steel"])
    # The cast chevron snakes independently over the domed enamel field.
    q=bezier((-.026,.133,.090),(.016,.165,.112),(-.033,.208,.112),(.014,.275,.097))
    q[:,0]*=scale
    rod(m,arm.surface(q[:,0],q[:,1],.016+(q[:,2]-.085)*.92),track(len(q),[.0008,.0043,.0047,.0010]),"gold",arm.side)
    for sx in (-1,1):
        y=.168 if sx<0 else .221
        q=bezier((sx*.047,y,.076),(sx*.052,y+.007,.092),(sx*.044,y+.012,.094),(sx*.038,y+.015,.089),7)
        q[:,0]*=scale
        rod(m,arm.surface(q[:,0],q[:,1],.019+(q[:,2]-.075)*.24),track(len(q),[.002,.005,.002]),"brass",arm.side)


def wolf(m,arm):
    bracer(m,arm,False)
    # Rigid metal finger-backs and nail beds share the authored digit centre lines.
    # A bent forearm otherwise makes three cuff-mounted blades appear beside its fingertips.
    from fighter_anatomy import HAND,radii
    emergence,width,last,_,curl=HAND["wolf"];cx,_,_,cz=radii("wolf",emergence)
    def digit(x,t,z):return np.array([arm.sign*x,1-t,z])*2.07
    finger_width=np.array([arm.sign,0,0])
    for i,s in enumerate((-.82,-.25,.31,.86)):
        length=(last-emergence)*(.84,1,.94,.77)[i]
        start=digit(cx+s*width,emergence+.003*s*s,cz+.002-.004*s*s)
        mid=digit(cx+s*width*1.10,emergence+length*.60,cz+.011-.005*s*s)
        tip=digit(cx+s*width*1.19-.003,emergence+length,cz+curl)
        lane=bezier(start+[0,.041,.032],start+[0,.009,.042],mid+[0,.017,.024],mid+[0,-.004,.014],13)
        blade(m,lane,track(13,[.016,.022,.017,.012]),track(13,[.006,.012,.008,.003]),
              finger_width,["brass","steel","gunmetal","steel","brass","gunmetal","steel","steel"])
        if i==3:continue
        root=.72*mid+.28*tip+np.array([0,0,.007])
        nail=bezier(root,mid*.30+tip*.70+[0,.005,.015],tip+[0,-.016,.014],
                    tip+[-.004*arm.sign,-.043,.032],18)
        blade(m,nail,track(18,[.013,.015,.009,.004,.0008]),
              track(18,[.012,.012,.008,.003,.0007]),finger_width,
              ["ivory","ivory","ivory","cream","ivory","cream","ivory","ivory"])
        # A dark steel ferrule and a flared bronze lip shroud the base of each separate talon.
        socket=nail[:6]
        blade(m,socket,track(len(socket),[.017,.019,.017]),track(len(socket),[.014,.016,.013]),
              finger_width,["brass","gunmetal","steel","gunmetal","brass","gunmetal","steel","gunmetal"])
        blade(m,nail[4:6],[.017,.016],[.014,.012],finger_width,["brass"]*8)


def fox(m,arm):
    bracer(m,arm,True)
    # Short swept duelling sabres pair with the narrow vambraces and leave the torso readable.
    handle=bezier((.008,.052,.021),(.013,.007,.021),(.016,-.05,.027),(.018,-.087,.035),11)
    rod(m,arm.on(handle),track(11,[.011,.019,.017,.014]),"leather",arm.side,12)
    for y in (.030,.006,-.017,-.040,-.063):
        q=bezier((.012,y+.005,.024),(.014,y+.002,.024),(.015,y-.001,.024),(.016,y-.005,.024),4)
        rod(m,arm.on(q),.019,"strap",arm.side,10)
    bow=bezier((-.069,-.042,.039),(-.083,-.098,.038),(.080,-.122,.045),(.091,-.068,.048),20)
    blade(m,arm.on(bow),track(20,[.001,.009,.014,.012,.002]),track(20,[.001,.007,.008,.005,.001]),
          arm.face,["gold","brass","gold","brass","copper","brass","brass","gold"])
    end=.46 if arm.sign>0 else .41
    q=bezier((.018,-.094,.037),(.013,-.217,.054),(.034,-.38,.134),(.119,-end,.188),34)
    centers=arm.on(q)
    blade(m,centers,track(34,[.018,.027,.028,.029,.019,.0008]),track(34,[.007,.008,.006,.005,.003,.0005]),
          arm.side,["edge","steel","steel","edge","edge","steel","gunmetal","edge"])
    q=bezier((.025,-.119,.047),(.024,-.175,.066),(.022,-.227,.077),(.032,-.283,.096),16)
    rod(m,arm.on(q),track(16,[.002,.003,.001,.0005]),"copper",arm.face,6)


class Bow:
    def __init__(self,grip):
        self.fwd=unit([-.40,-.70710678,.70710678])
        side=unit(np.cross([0,1,0],self.fwd))
        top=unit(np.cross(self.fwd,side))
        roll=math.radians(55)
        self.side=side*math.cos(roll)-top*math.sin(roll)
        self.top=side*math.sin(roll)+top*math.cos(roll)
        # The rail rests outside the forearm while the offset leather grip stays in the palm.
        self.p=V(grip,float)+.027*self.top

    def on(self,xyz):
        xyz=V(xyz,float)
        return self.p+xyz[...,0,None]*self.side+xyz[...,1,None]*self.fwd+xyz[...,2,None]*self.top


def quill(m,arm,x,y,z,length,cant):
    spine=bezier((x,y,z),(x+cant*.14,y+.34*length,z+.010),(x+cant*.75,y+.80*length,z+.020),
                 (x+cant,y+length,z+.037),22)
    points=arm.surface(spine[:,0],spine[:,1],spine[:,2]-.025)
    # Notched vanes vary on each side of an individual raised pale rachis.
    t=np.linspace(0,1,len(spine))
    widths=.014*np.sin(t*np.pi)**.72*(1-.40*t)
    barbs=(.72+.28*np.abs(np.cos(4*np.pi*t)))[:,None]
    left=points-arm.side*(widths[:,None]*(.61+.39*t[:,None])*barbs)-arm.face*.0009
    right=points+arm.side*widths[:,None]-arm.face*.0009
    rings=np.stack((left,points+arm.face*.002,right,points-arm.face*.002),axis=1)
    rings[0]+=np.array([-.00035*arm.side,arm.face*.0003,.00035*arm.side,-arm.face*.0003])
    rings[-1]+=np.array([-.00035*arm.side,arm.face*.0003,.00035*arm.side,-arm.face*.0003])
    m.loft(rings,["feather","cream","feather","feather"],.53)
    for i in (5,9,13,17):
        a=points[i]+arm.face*.002
        for s,dest in ((-1,left),(1,right)):
            b=dest[i+2]+arm.face*.0015
            rod(m,np.linspace(a,b,4),track(4,[.0015,.001,.0003]),"walnut",arm.face,5)


def owl(m,arms):
    arm=arms[1];m.bone=6
    bow=Bow(arm.p)
    # Inlaid stock with a carved dip under the thumb and an antique bronze end shoe.
    coords=[(-.158,.033,.020,.013),(-.145,.035,.027,.018),(-.101,.044,.027,.022),
            (-.042,.046,.020,.019),(.005,.038,.019,.018),(.047,.041,.023,.019),
            (.124,.045,.022,.017),(.213,.048,.018,.015),(.298,.051,.016,.013),
            (.321,.053,.013,.011)]
    section=np.array([[1,.42],[.68,1],[-.68,1],[-1,.43],[-1,-.57],[-.61,-1],[.59,-1],[1,-.52]])
    rings=[bow.on(np.column_stack((section[:,0]*width,np.full(8,long),h+section[:,1]*height)))
           for long,h,width,height in coords]
    m.loft(rings,["brass","walnut","brass","walnut","walnut","walnut","walnut","walnut"],.79)
    for j,k,finish in ((0,1,"brass"),(2,3,"strap"),(6,7,"patina"),(8,9,"gold")):
        # Short fittings wrap the stock without covering the textured walnut between them.
        a=coords[j];b=coords[k];long=a[0]
        collar=[]
        for l,w in ((long,.94),(long+.0025,1.05),(min(b[0],long+.011),1.05),(min(b[0]+.001,long+.014),.95)):
            collar.append(bow.on(np.column_stack((section[:,0]*a[2]*w,np.full(8,l),a[1]+section[:,1]*(a[3]+.002)*w))))
        m.loft(collar,finish,.72)
    # Two lips form a genuine channel over the rail, with a dark recess between them.
    for s in (-1,1):
        rail=bezier((s*.009,-.110,.066),(s*.012,.028,.072),(s*.010,.224,.066),(s*.008,.310,.067),16)
        blade(m,bow.on(rail),track(16,[.003,.004,.003,.002]),track(16,[.003,.0025,.0022]),bow.side,
              ["brass","gold","steel","brass","gunmetal","steel","brass","gold"])
        inlay=bezier((s*.027,-.139,.035),(s*.030,-.100,.039),(s*.021,-.068,.053),(s*.021,-.040,.043),12)
        rod(m,bow.on(inlay),track(12,[.0007,.0018,.0015,.0005]),"gold",bow.top,6)
    grip=bezier((0,-.014,.055),(0,-.024,.016),(0,-.004,-.025),(0,-.034,-.048),12)
    rod(m,bow.on(grip),track(12,[.014,.019,.017,.011]),"leather",bow.side,12)
    guard=bezier((0,.082,.032),(0,.097,-.008),(0,.034,-.032),(0,-.014,-.013),22)
    blade(m,bow.on(guard),track(22,[.006,.004,.004,.006]),track(22,[.004,.003,.003,.004]),bow.side,
          ["gold","brass","brass","gold","brass","brass","copper","brass"])
    for s in (-1,1):
        # The pierced recurves retain their open negative space around a second filigreed rib.
        pts=bezier((s*.010,.289,.056),(s*.089,.352,.105),(s*.212,.287,.094),(s*.226,.154,.058),27)
        width=track(27,[.017,.025,.019,.012,.006,.0023])
        blade(m,bow.on(pts),width,track(27,[.009,.012,.009,.005,.002]),bow.top,
              ["gold","brass","brass","gold","copper","walnut","patina","brass"])
        rib=bezier((s*.012,.250,.052),(s*.062,.247,.062),(s*.174,.306,.062),(s*.217,.187,.058),20)
        blade(m,bow.on(rib),track(20,[.009,.005,.004,.002]),track(20,[.004,.003,.002,.001]),bow.top,
              ["brass","gold","patina","brass","gunmetal","brass","copper","gold"])
        string=bezier((s*.224,.157,.058),(s*.145,.112,.060),(s*.072,.071,.060),(0,.048,.062),15)
        rod(m,bow.on(string),.0017,"cream",bow.top,7)
    gem=[]
    a=np.arange(20)*TAU/20
    for long,sc in ((.296,.79),(.307,1.),(.319,.87),(.325,.69),(.333,.21)):
        gem.append(bow.on(np.column_stack((np.cos(a)*.034*sc,np.full(20,long),.056+np.sin(a)*.029*sc))))
    for j,fin in enumerate(("brass","gold","patina","gem")):
        m.loft(gem[j:j+2],fin,.30,(j==0,j==3))
    for s in (-1,1):
        arm=arms[s];m.bone=4 if s<0 else 6
        wrap(m,arm,[(.074,.052,.054,0),(.082,.057,.058,.1),(.157,.059,.060,.3),
                    (.184,.065,.063,.5),(.195,.062,.061,.6)],["brass","leather","teal","gold"])
        pts=[(-.040,.083),(-.051,.149),(-.031,.164),(.001,.210),(.041,.165),(.048,.145),(.029,.084),(0,.069)]
        shield(m,arm,pts,.139,.060,.021,["brass","gold","brass","patina","teal"])
        for k,(x,c) in enumerate(((-.029,-.024),(-.005,-.010),(.017,.005))):
            quill(m,arm,x,.183,.035+k*.003,.087+.014*k,c)


# The wrists are in the same neutral space as PFSC, in metres. Areas of contact are
# measured against the palms rather than the legacy lower-arm animation pivot.
ATTACH = {
    "wolf": {s:((s*.52425,1.00188,.09315),(s*.3785885,1.3265492,.0220062)) for s in (-1,1)},
    "fox": {s:((s*.258,.974,.078),(s*.20180915,1.242518,.02794547)) for s in (-1,1)},
    "owl": {s:((s*.342845,.85186,.10314),(s*.27845824,1.1586251,.0227593)) for s in (-1,1)},
}


class BodySurface:
    """Raycast the production mesh in its registered front/back orthographic view."""
    def __init__(self,key,rear):
        data=(HERE/"Sculpts"/(key+".bin")).read_bytes()
        magic,version,n,f=struct.unpack_from("<4sIII",data)
        if (magic,version)!=(b"PFSC",1):raise ValueError("Unknown sculpt "+key)
        points=np.ndarray((n,3),dtype="<f4",buffer=data,offset=16,strides=(68,4))
        tri=np.frombuffer(data,dtype="<u4",count=f*3,offset=16+n*68).reshape(-1,3)
        self.p=points[tri].astype(float);self.rear=rear
        self.lo=self.p[:,:,:2].min(1);self.hi=self.p[:,:,:2].max(1)
        self.cache={}

    def z(self,x,y):
        key=(round(x,5),round(y,5))
        if key in self.cache:return self.cache[key]
        k=(self.lo[:,0]<=x)&(self.hi[:,0]>=x)&(self.lo[:,1]<=y)&(self.hi[:,1]>=y)
        t=self.p[k];ab=t[:,1]-t[:,0];ac=t[:,2]-t[:,0]
        dx=x-t[:,0,0];dy=y-t[:,0,1];det=ab[:,0]*ac[:,1]-ac[:,0]*ab[:,1]
        det=np.where(abs(det)>1e-12,det,np.nan)
        u=(dx*ac[:,1]-dy*ac[:,0])/det;v=(ab[:,0]*dy-ab[:,1]*dx)/det
        hit=(u>=-.00001)&(v>=-.00001)&(u+v<=1.00001)
        z=(t[:,0,2]+u*ab[:,2]+v*ac[:,2])[hit]
        if not len(z):
            if not self.rear and x>.025:
                # The outer side of the hanging purse projects past the edge of the hip.
                # Continue its cloth backing a few mm around the hip rather than collapsing its width.
                return self.z(x-.012,y)-.002
            raise ValueError(f"Fitting outside body silhouette at {x:.3f},{y:.3f}")
        self.cache[key]=float(z.min() if self.rear else z.max())
        return self.cache[key]

    def on(self,xy,offset):
        xy=np.asarray(xy)
        z=np.array([self.z(x,y) for x,y in xy])+(-1 if self.rear else 1)*offset
        return np.column_stack([xy,z])

    def inside_margin(self,p,center,width):
        # The ortho sculpt can be slightly slimmer than the drawn plate in the opposite view.
        radial=unit(p-center)
        for inward in np.arange(0,.17,.003):
            q=p-inward*radial
            try:
                for probe in (q,q+radial*width,q+radial*width+[-.004,0],q+radial*width+[.004,0]):
                    if self.z(*probe)>-.08:raise ValueError("Outside posterior shell")
                return q
            except ValueError:
                continue
        raise ValueError(f"Could not follow shell outline at {p}")


def turtle(m):
    skin=BodySurface("turtle",True)
    m.bone="shell"
    # Pixel tracing of the existing brass collar, in the calibrated 540 px back view.
    # The margin is set inside the illustrated shell: the relief adds no silhouette width.
    xy=np.array([(151,54),(177,59),(204,70),(224,86),(241,108),(253,133),
                 (263,157),(264,177),(254,199),(245,220),(231,242),(218,262),
                 (201,279),(179,294),(153,304),(128,295),(106,281),(88,265),
                 (72,245),(58,222),(49,201),(40,178),(41,156),(49,134),(61,110),
                 (78,88),(98,73),(123,59)],float)
    def project(px):return (np.asarray(px)-[149.78,537.07])*[1/295.25,-1/295.25]
    xy=project(xy)
    mid=np.array([.004,1.21])
    xy=np.array([skin.inside_margin(p,mid,.024) for p in xy])
    for i,a in enumerate(xy):
        b=xy[(i+1)%len(xy)]
        t=np.linspace(.025,.975,7)
        center=(1-t[:,None])*a+t[:,None]*b
        inward=unit(mid-center);width=.010+.007*np.sin(t*np.pi)
        # The segmented collar samples both sides of every bevel on the actual shell.
        rings=[]
        for j in range(len(center)):
            off=np.array([-1,-.70,.63,1,.62,-.74])
            h=np.array([.002,.010,.012,.003,.0004,.0004])
            rings.append(skin.on(center[j]+off[:,None]*inward[j]*width[j],h))
        m.loft(rings,["brass","gold" if i%3==1 else "brass","copper","patina","gunmetal","brass"],.78)
    # Raised seams follow the large centreline scutes already painted on the shell.
    for points in ([(112,89),(127,84),(150,80),(176,87),(192,96)],
                   [(109,133),(125,124),(151,116),(176,124),(192,135)],
                   [(110,158),(128,147),(153,139),(175,147),(191,158)],
                   [(111,179),(129,191),(151,196),(175,190),(191,178)],
                   [(114,262),(130,275),(152,281),(174,274),(191,261)]):
        p=project(points);segments=[]
        for a,b in zip(p,p[1:]):segments.extend(np.linspace(a,b,6,endpoint=False))
        segments.append(p[-1]);path=skin.on(segments,.0035)
        rod(m,path,track(len(path),[.001,.0031,.0033,.0012]),"brass",(0,0,1),7)


def deer(m):
    skin=BodySurface("deer",False)
    m.bone=0
    # Entire front of the existing hip purse: retain its original XY size; lift the
    # embroidered cloth and leather seams by millimetres over the reference painting.
    def sheet(px):return (np.asarray(px)-[490.0,537.3])*[-1/233.7,-1/233.7]
    outline=sheet([(453,251),(460,254),(462,261),(467,271),(468,281),
                   (466,288),(459,294),(450,295),(443,293),(438,289),(438,278),(443,264)])
    center=sheet([(453,278)])[0];rings=[]
    for shrink,relief in ((.97,.0008),(1.,.005),(.96,.011),(.84,.015),(.20,.027)):
        rings.append(skin.on(center+shrink*(outline-center),relief))
    for i,fin in enumerate(("strap","leather","cream","cream")):
        m.loft(rings[i:i+2],fin,.24,(i==0,i==3))
    for pxs in ([(440,282),(444,284),(445,273),(447,270)],
                [(445,256),(447,252),(460,253),(463,256)],
                [(442,261),(451,254),(460,264),(463,259)],
                [(457,259),(464,255),(470,250),(473,241)]):
        pts=bezier(*sheet(pxs),count=14)
        rod(m,skin.on(pts,.024),track(14,[.0025,.004,.004,.002]),"strap",(0,0,1),7)
    # Embroidered sage stem, three green stems and tiny lavender buds, as on the concept.
    for i,(xx,yy) in enumerate(((444,228),(453,218),(465,230))):
        sprig=bezier(*sheet([(453,252),(450,241),(xx,yy+5),(xx,yy)]),count=20)
        stroke=skin.on(sprig,.027)
        rod(m,stroke,track(20,[.0026,.002,.001,.0007]),"herb",(0,0,1),7)
        for j in (7,11,14,17):
            s=-1 if j%2 else 1
            q=bezier(stroke[j],stroke[j]+[s*.006,.004,.006],
                     stroke[j]+[s*.016,.016,.010],stroke[j]+[s*.019,.028,.008],9)
            blade(m,q,track(9,[.0007,.005,.006,.004,.0005]),track(9,[.0005,.002,.002,.0004]),
                  [0,0,1],"blossom" if i==1 and j>11 else "herb")
    vein=bezier(*sheet([(449,287),(453,284),(458,277),(461,268)]),count=15)
    rod(m,skin.on(vein,.029),track(15,[.0016,.0016,.0006]),"herb",(0,0,1),7)
    # The ring threads the opposite side of the sash and follows its painted circumference.
    a=np.linspace(0,TAU,37);rim=sheet(np.column_stack((509+6.4*np.cos(a),221+9.8*np.sin(a))))
    rod(m,skin.on(rim,.005),.0055,"brass",(0,0,1),10)


def main():
    import owl_mantle
    from hawk_rifle import rifle
    OUT.mkdir(exist_ok=True)
    bake_surfaces(FINISH,HERE/"Swatches.png",OUT)
    owl_mantle.paint_tiles(OUT,HERE.parents[5]/"Builds/FoundryQA/Painted/ModelSources/owl/front.png")
    for key,anchors in ATTACH.items():
        m=Mesh()
        arms={s:Arm(*anchors[s],s,key) for s in (-1,1)}
        if key=="owl":
            owl(m,arms)
            owl_mantle.fit(m,material_uv)
        else:
            for s,arm in arms.items():
                m.bone=4 if s<0 else 6
                (wolf if key=="wolf" else fox)(m,arm)
        m.save(key)
    for key,build in (("turtle",turtle),("deer",deer),("hawk",rifle)):
        m=Mesh();build(m);m.save(key)


if __name__=="__main__":
    main()
