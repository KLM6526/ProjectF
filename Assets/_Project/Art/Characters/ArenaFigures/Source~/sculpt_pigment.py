"""Registered source-paint corrections and linear material response for the sculpt baker."""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import convolve, distance_transform_edt
from scipy.sparse import coo_matrix
from fighter_anatomy import HAND, radii


GUIDES = Path(__file__).resolve().parent / "PaintGuides"
# Artist-marked location of the profile eye in each tightly cropped illustration.
# The original front is the single source of pupil/eyelid detail on the solid model.
# Width and height are expressed independently in normalized source image space.
EYES = {
    "bat":(.207,.189,.073,.023), "bear":(.331,.058,.054,.018),
    "deer":(.265,.148,.062,.021), "dragon":(.154,.113,.056,.021),
    "fox":(.252,.147,.071,.021), "hawk":(.253,.045,.075,.018),
    "lion":(.204,.092,.066,.019), "moth":(.252,.132,.078,.032),
    "owl":(.431,.135,.113,.033), "panda":(.402,.072,.064,.019),
    "rabbit":(.225,.190,.069,.019), "rhino":(.277,.127,.051,.018),
    "shark":(.124,.107,.054,.016), "tiger":(.265,.066,.070,.020),
    "turtle":(.210,.042,.065,.019), "wolf":(.229,.130,.068,.018),
}
# Profile bracers/hands cross the body in the source painting. Their center line
# runs through shoulder, elbow, cuff and fingertips. Values are fractional image x.
PROFILE_ARM = {
    "bat":(.34,.34,.30,.28), "bear":(.51,.49,.41,.37),
    "deer":(.53,.52,.48,.41), "dragon":(.36,.38,.34,.32),
    "fox":(.36,.35,.27,.24), "hawk":(.45,.44,.41,.37),
    "lion":(.45,.42,.34,.29), "moth":(.36,.35,.33,.29),
    "owl":(.58,.62,.55,.42), "panda":(.46,.44,.40,.37),
    "rabbit":(.43,.41,.38,.34), "rhino":(.56,.58,.51,.45),
    "shark":(.39,.40,.34,.28), "tiger":(.39,.38,.33,.29),
    "turtle":(.50,.48,.43,.34), "wolf":(.44,.45,.40,.36),
}
ARMOR = {"rhino","turtle","dragon","shark","hawk","lion","bear"}
OWL_SOCKETS=(.498,.613,.134,.023,.026,.435,.139,32)


def ramp(v, lo, hi):
    return np.clip((v-lo)/(hi-lo),0,1)


def side_without_second_eye(raw, key):
    h,w=raw.shape[:2]
    yy,xx=np.mgrid[:h,:w]
    cx,cy,rx,ry=EYES[key]
    ellipse=((xx/w-cx)/rx)**2+((yy/h-cy)/ry)**2
    # Preserve the muzzle and temple contours. Sample connected, painted cheek
    # pigment immediately below the old profile eye, never the mouth or page.
    near=distance_transform_edt(raw[:,:,3]<180,return_distances=False,return_indices=True)
    dx=np.clip(xx+int(.012*w),0,w-1)
    dy=np.clip(yy+round(1.98*ry*h),0,h-1)
    donor=raw[near[0][dy,dx],near[1][dy,dx],:3]
    mix=((1-ramp(ellipse,.57,1.47))*(raw[:,:,3]>0))[:,:,None]
    result=raw.copy()
    result[:,:,:3]=np.uint8(raw[:,:,:3]*(1-mix)+donor*mix+.5)
    return result


def owl_orbital_plumage(image,ex,ey,rx,ry,left):
    """Continue the facial-disc feathers through the iris, preserving the white brow."""
    h,w=image.shape[:2]
    x0=int(ex*w-1.58*rx*h)-2;x1=int(ex*w+1.58*rx*h)+3
    y0=int(ey*h-1.58*ry*h)-2;y1=int(ey*h+1.58*ry*h)+3
    yy,xx=np.mgrid[y0:y1,x0:x1]
    radius=((xx+.5-ex*w)/(rx*h))**2+((yy+.5-ey*h)/(ry*h))**2
    lid=ey*h-.001*h+(1 if left else -1)*.46*(xx-ex*w)
    hole=(radius<1.72)&(yy>lid-.009*h)
    field=image[y0:y1,x0:x1,:3].astype("f")
    field[hole]=np.median(field[(radius>=1.77)&(radius<2.15)],axis=0)
    kernel=np.array([[0,.25,0],[.25,0,.25],[0,.25,0]],dtype="f")[:,:,None]
    for _ in range(540):
        neighbours=convolve(field,kernel,mode="nearest")
        field[hole]=neighbours[hole]
    image[y0:y1,x0:x1,:3]=np.uint8(field+.5)


def prepare(key, view, raw, metadata):
    """Return visible unedited limb pigment and the underlying garment pigment."""
    body=raw.copy()
    h,w=raw.shape[:2]
    if view=="side":
        body=side_without_second_eye(raw,key)
    if view=="front" and key=="owl":
        left,right,ey,rx,ry,*_=OWL_SOCKETS
        for ex in (left,right):
            owl_orbital_plumage(body,ex,ey,rx,ry,ex==left)
    guide=GUIDES/key/(view+".png")
    if guide.exists():
        overlay=np.asarray(Image.open(guide).convert("RGBA"))
        if overlay.shape!=raw.shape:raise ValueError("Guide registration mismatch: "+str(guide))
        mask=overlay[:,:,3:4].astype("f")/255
        body[:,:,:3]=np.uint8(body[:,:,:3]*(1-mask)+overlay[:,:,:3]*mask+.5)
    elif view=="side":
        # An independent side plate remains a lower-confidence color source under the arm.
        # The front/rear views can then supply the actual garment even on a nearly lateral face.
        m=metadata["landmarks"]
        sy,ey,wy=m["shoulder"],m["elbow"],m["wrist"]
        yy,xx=np.mgrid[:h,:w]; yy=(yy+.5)/h; xx=(xx+.5)/w
        cx=np.interp(yy[:,0],(sy,ey,wy,wy+.108),PROFILE_ARM[key])[:,None]
        radius=np.interp(yy[:,0],(sy,ey,wy,wy+.108),(.16,.134,.13,.10))[:,None]
        band=(1-ramp(np.abs(xx-cx)/radius,.64,1.10))*ramp(yy,sy-.006,sy+.065)*(1-ramp(yy,wy+.075,wy+.127))
        body[:,:,3]=np.uint8(body[:,:,3]*(1-.993*band))
    return body


def eye_sockets(key,points,views,normals,metadata):
    if key!="owl":return []
    left,right,ey,rx,ry,sx,sy,degree=OWL_SOCKETS
    fw,fh=metadata["views"]["front"]["size"];sw,sh=metadata["views"]["side"]["size"]
    angle=np.radians(degree);result=[]
    for sign,ex in ((1,left),(-1,right)):
        normal=np.array([sign*np.sin(angle),0,np.cos(angle)])
        tangent=np.array([-np.cos(angle),0,sign*np.sin(angle)])
        profile=((views[:,1,0]-sx)*sw/sh/.018)**2+((1-views[:,1,1]-sy)/.009)**2
        outer=np.flatnonzero((profile<1.5)&(points[:,0]*sign>0))
        front=((views[:,0,0]-ex)*fw/fh/.016)**2+((1-views[:,0,1]-ey)/.008)**2
        front_candidates=np.flatnonzero((front<1.6)&(points[:,0]*sign>0))
        if not len(outer) or not len(front_candidates):continue
        xside=np.max(points[outer,0]*sign)
        xf=np.median(points[front_candidates,0]*sign)
        front_weight=.67
        want=front_weight*xf+(1-front_weight)*xside
        match=.46*front+.97*profile
        score=match+((points[:,0]*sign-want)/.014)**2
        score+=((points[:,0]*sign<=0)|(normals@normal<.18)|(normals[:,0]*sign<.18))*1000
        order=np.argsort(score)[:6]
        ww=np.exp(-(score[order]-score[order[0]])*.85)
        center=np.average(points[order],weights=ww,axis=0)
        result.append((ex,ey,rx,ry,center,tangent,normal,fw/fh))
    return result


def apply_eyes(col,P,N,sockets,height,source,bilinear):
    for ex,ey,rx,ry,center,tangent,normal,aspect in sockets:
        delta=(P-center)/height
        sx=(delta@tangent)*.87
        sy=delta[:,1]
        radius=(sx/rx)**2+(sy/ry)**2
        opacity=(1-ramp(radius,.70,1.62))*(1-ramp(np.abs(delta@normal),.016,.042))*ramp(N@normal,-.22,.38)
        use=opacity>.002
        if use.any():
            uv=np.column_stack([ex+sx[use]/aspect,1-ey+sy[use]])
            overlay=bilinear(source,uv)[:,:3]
            col[use]=col[use]*(1-opacity[use,None])+overlay*opacity[use,None]
    return col


def projection_normals(points,normals,faces,bones,weights):
    # Use an independent low-frequency direction field for pigment projection.
    # Small bumps in a cheek must not alternate between two full face paintings.
    a=faces.ravel();b=faces[:,[1,2,0]].ravel()
    adj=coo_matrix((np.ones(len(a),dtype="f"),(a,b)),shape=(len(points),len(points))).tocsr()
    adj=adj+adj.T
    inv=1/np.maximum(np.asarray(adj.sum(axis=1)),1)
    smooth=normals.copy()
    for _ in range(11):smooth=.25*smooth+.75*(adj@smooth)*inv
    head=(weights*(bones==2)).sum(axis=1)
    select=head>.55
    if np.any(select):
        pp=points[select]
        y=np.linspace(pp[:,1].min(),pp[:,1].max(),21)
        middle=[];spread=[]
        for level in y:
            ring=pp[np.abs(pp[:,1]-level)<.06]
            if not len(ring):ring=pp
            lo,hi=np.percentile(ring,[5,95],axis=0)
            middle.append((hi[2]+lo[2])*.5);spread.append(max(.055,(hi[2]-lo[2])*.5))
        size=np.interp(points[:,1],y,spread)
        radial=np.column_stack([points[:,0],smooth[:,1]*size,points[:,2]-np.interp(points[:,1],y,middle)])
        radial/=np.maximum(np.linalg.norm(radial,axis=1,keepdims=True),1e-5)
        mix=(ramp(head,.38,.82)*.79)[:,None]
        smooth=smooth*(1-mix)+radial*mix
    return smooth/np.maximum(np.linalg.norm(smooth,axis=1,keepdims=True),1e-5)


# Side-view pigment bands for a physical sleeve. Each row is (height from crown,
# source x, source half-width, source y). Samples stay inside the brush-painted fur
# and textile, away from the original outline and wrist hardware.
SLEEVES = {
    "wolf":((.20,.42,.044,.253),(.26,.43,.080,.279),(.32,.443,.065,.320),(.36,.43,.043,.352),
            (.394,.411,.050,.395),(.44,.411,.040,.435),(.481,.395,.035,.477)),
    "fox":((.219,.364,.036,.260),(.27,.367,.052,.275),(.31,.372,.050,.303),(.36,.362,.037,.351),
           (.398,.340,.037,.385),(.452,.303,.032,.443),(.492,.268,.029,.483)),
    "owl":((.216,.627,.060,.248),(.29,.671,.085,.282),(.36,.674,.065,.351),(.393,.594,.051,.390),
           (.435,.577,.051,.427),(.475,.566,.045,.472),(.530,.529,.041,.515)),
    "bat":((.253,.359,.037,.275),(.31,.367,.053,.306),(.37,.348,.044,.352),(.418,.343,.045,.403),
           (.459,.329,.052,.449),(.500,.320,.035,.478),(.530,.300,.033,.515)),
    "moth":((.202,.358,.026,.224),(.27,.353,.030,.259),(.338,.362,.031,.324),(.386,.366,.031,.378),
            (.434,.355,.033,.419),(.467,.338,.026,.448),(.499,.323,.021,.484)),
}
# Dorsal coat/scales, ventral paw pad, nail base and polished tip in painted sRGB.
PALMS = {
    "wolf":((95,99,121),(73,57,66),(104,101,107),(205,194,169)),
    "fox":((85,61,55),(61,45,48),(64,49,51),(123,101,95)),
    "owl":((164,142,114),(104,79,70),(91,78,71),(61,53,52)),
    "bat":((107,77,100),(76,48,75),(95,74,91),(167,140,154)),
    "moth":((205,189,165),(160,141,127),(175,159,147),(225,210,183)),
}


def sleeve_and_digits(key,P,N,height,source,landmarks,bilinear):
    records=np.asarray(SLEEVES[key]);t=1-P[:,1]/height
    armX,rx,rz,armZ=radii(key,t)
    lateral=(np.abs(P[:,0])/height-armX)/rx;forward=(P[:,2]/height-armZ)/rz
    angle=np.arctan2(forward,lateral)
    cx,width,sy=(np.interp(t,records[:,0],records[:,i]) for i in (1,2,3))
    tip=landmarks["wrist"]
    u=cx+width*(.77*np.sin(angle+.37)+.19*np.sin(2*angle-.42))
    sy=sy+.010*np.cos(angle-.63)+.003*np.sin(2*angle+.8)
    coat=bilinear(source,np.column_stack([u,1-sy]))[:,:3]
    # Interior curvature picks up the lighter lining. The same woven/painted
    # surface goes around the arm; even the back of the sleeve has its own paint.
    coat*=np.clip((.966+.041*np.cos(angle-.58)+.025*np.cos(angle*3+t*36))[:,None],.88,1.06)
    hand=ramp(t,tip-.009,tip+.018)
    if not hand.any():return coat
    m=hand>0;p=P[m].copy()/height;p[:,0]=np.abs(p[:,0]);tm=t[m];nn=N[m]
    sid=np.sign(P[m,0]);nn=nn.copy();nn[:,0]*=sid
    em,pw,end,thumb,curve=HAND[key]
    center,_,_,cz=radii(key,em)
    closest=np.full(len(p),100.); along=np.zeros(len(p))
    selected=np.zeros(len(p),dtype=int)
    for finger,s in enumerate((-.82,-.25,.31,.86,0.)):
        reach=(end-em)*(.84,1,.94,.77,1)[finger]
        if key=="owl":reach=reach-.020*(sid>0)*(.84,1,.94,.77,0)[finger]
        if finger<4:
            a=np.array([center+s*pw,1-em-.003*s*s,cz+.002-.004*s*s])
            b=np.column_stack([np.full(len(p),center+s*pw*1.10),np.broadcast_to(1-em-reach*.60,(len(p),)),np.full(len(p),cz+.011-.005*s*s)])
            c=np.column_stack([np.full(len(p),center+s*pw*1.19-.003),np.broadcast_to(1-em-reach,(len(p),)),np.full(len(p),cz+curve)])
        else:
            a=np.array([center-pw*.67,1-em+.016,cz+.006])
            b=np.array([center-pw-thumb,1-em-.005,cz+.018])
            c=np.array([center-pw-thumb*1.12,1-em-.031,cz+curve+.008])
        for first,last,u0,u1 in ((a,b,0,.60),(b,c,.60,1)):
            delta=last-first
            du=np.clip(np.sum((p-first)*delta,axis=1)/np.maximum(np.sum(delta*delta,axis=-1),1e-7),0,1)
            dist=np.sum((p-(first+delta*du[:,None]))**2,axis=1)
            closer=dist<closest
            along[closer]=u0+(u1-u0)*du[closer];selected[closer]=finger
            closest=np.minimum(closest,dist)
    dorsal,pad,nail,nailtip=np.asarray(PALMS[key],dtype="f")
    detail=np.sin(1060*(p[:,0]+.6*p[:,2])+.9*np.sin(590*p[:,1]))*.010+np.sin(355*p[:,1]+91*p[:,2])*.023
    plane=ramp(nn[:,2],.08,.89)
    knuckle=ramp(np.cos(np.pi*along*4),.50,1)*ramp(along,.06,.28)
    index=selected
    ink=np.clip(.93+.055*nn[:,1]+.046*nn[:,0]+detail-.05*knuckle+.016*np.sin(index*2),.75,1.13)
    belly=plane*(.33+.55*ramp(along,.12,.72))
    pig=(dorsal[None]*(1-belly[:,None])+pad[None]*belly[:,None])*ink[:,None]
    # Individually index each digit's distal section (including the shorter thumb).
    # Only the physical tip and its dorsal nail receive keratin, with a separate
    # soft crescent beneath it. No wrist illustration is projected onto a fingertip.
    cap=ramp(along,.67+.14*plane,.88+.07*plane)
    keratin=nail[None]+(nailtip-nail)[None]*ramp(along,.72,.995)[:,None]
    keratin*=((.92+.095*np.abs(nn[:,0])+.043*nn[:,1])[:,None])
    pig=pig*(1-cap[:,None])+keratin*cap[:,None]
    coat[m]=coat[m]*(1-hand[m,None])+pig*hand[m,None]
    return coat


def classes(key,col,P,h,arm,head,wing,tail,metal):
    r,g,b=col.T/255
    l=.28*r+.53*g+.19*b
    warm=r-b
    teal=ramp(g-r,.025,.13)*ramp(b-r,.009,.10)
    center=ramp(h,.20,.32)*(1-ramp(h,.72,.84))
    cloth=(ramp(l,.37,.68)*(1-ramp(abs(warm),.18,.33))*.95+teal*.87)*center
    cloth*=1-ramp(head,.12,.62)
    leather=(ramp(warm,.025,.128)*(1-ramp(l,.29,.52))+.23*(1-ramp(l,.20,.40))) * np.maximum.reduce([
        ramp(h,.43,.50)*(1-ramp(h,.61,.68)),arm*.90,(1-ramp(h,.17,.28))*.73])
    hidef={"wolf","fox","rabbit","deer","bear","tiger","lion","panda","bat","moth"}
    fur=(head*.98+tail*.93+arm*ramp(h,.49,.65)*.9) if key in hidef else np.zeros_like(h)
    fur+=((1-ramp(h,.07,.18))*.55) if key in hidef else 0
    feather=np.zeros_like(h)
    if key in {"owl","hawk"}:
        shoulder=ramp(abs(P[:,0]),.105,.23)*ramp(h,.60,.77)
        feather=np.maximum.reduce([wing*.99,shoulder*.98,head*.97,arm*ramp(h,.57,.69)*.89])
        cloth*=1-feather*.97;leather*=1-feather*.91
    # Vertex weights identify the paint on very dark pandas / light moths even when their
    # fur and clothing happen to have the same value. Membranes are neither cloth nor fur.
    if key in {"moth","bat","dragon"}:cloth*=1-wing*.96
    fur=np.clip(fur,0,.98)*(1-cloth*.90)*(1-leather*.82)
    v=np.clip(np.column_stack([fur,feather,cloth,leather]),0,1)
    return v/np.maximum(1,v.sum(axis=1,keepdims=True))*(1-metal[:,None]*.97)


def noise3(x,y,z):
    ix=np.floor(x).astype(np.int32);iy=np.floor(y).astype(np.int32);iz=np.floor(z).astype(np.int32)
    fx=x-ix;fy=y-iy;fz=z-iz
    fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);fz=fz*fz*(3-2*fz)
    def lattice(a,b,c):
        n=(a*73856093)^(b*19349663)^(c*83492791)
        n=(n^(n>>13))*1274126177
        return ((n^(n>>16))&65535)/65535.
    v=np.zeros_like(fx)
    for a,wa in ((0,1-fx),(1,fx)):
        for b,wb in ((0,1-fy),(1,fy)):
            for c,wc in ((0,1-fz),(1,fz)):v+=wa*wb*wc*lattice(ix+a,iy+b,iz+c)
    return v


def pigment_grain(key,col,p,n,cls,metal):
    """Band-limited brush detail in metre-space, independent of seams and part animation."""
    x,y,z=p.T
    var=noise3(x*13.3+2,y*15.7,z*11.1)*2-1
    bend=noise3(x*27.0,y*18.2+1,z*25.3)*1.6
    locks=noise3(x*94+17*y+bend,y*24-8*z,z*87+13*y+bend)
    hair=noise3(x*238+y*38+bend*2,y*58,z*192+y*34)
    fur=(locks-.49)*.21+(hair-.50)*.13+var*.026
    featheraxis=(abs(x)*.76+z*.57)*25+bend*.28
    vane=np.abs(np.mod(featheraxis+.5,1)-.5)
    spine=np.exp(-vane*vane/.0016)
    barb=noise3(x*113+y*66+vane*6,y*61-vane*9,z*126-y*47)
    feathers=(barb-.50)*.18+(spine-.14)*.036+(locks-.50)*.087
    warp=.8*x+.6*z
    weft=(np.sin(warp*980+bend*2)*.46+np.sin(y*1139+bend)*.34)
    fibre=noise3(x*132,y*32,z*149)
    linen=weft*.018+(fibre-.5)*.084+var*.016
    pore=noise3(x*174,y*165,z*160)
    leather=(pore-.5)*.130+(locks-.5)*.076+var*.026
    gloss=(hair-.50)*.070
    amount=cls[:,0]*fur+cls[:,1]*feathers+cls[:,2]*linen+cls[:,3]*leather+metal*gloss
    # Pigment deposition is a paint value shift, never a second lighting pass.
    # Light grain has a little more warmth in fur and vellum, dark marks stay local.
    out=col*(1+amount[:,None])
    warm=np.maximum(0,amount)*(cls[:,0]+cls[:,1])
    out+=warm[:,None]*np.array([14,6,-3])
    return np.clip(out,0,255)


def material(key, rgb, point, normal, height, arm):
    """glTF ORM, stored linear. Cloth and fur never inherit a metal response from hue alone."""
    r,g,b=rgb.T / 255.
    light=.255*r+.55*g+.195*b
    belt=ramp(height,.43,.48)*(1-ramp(height,.60,.66))
    shoulders=ramp(height,.56,.66)*(1-ramp(height,.79,.85))
    boots=(1-ramp(height,.18,.25))
    # Hardware only exists at anatomical / costume locations with fabricated fittings.
    fitting=np.maximum.reduce([belt*.93,arm,boots*.48,shoulders*(.85 if key in ARMOR else .18)])
    gold=ramp(r-b,.075,.225)*ramp(g-b,.015,.085)*ramp(r-g,.007,.066)
    gild=ramp(light,.27,.58)*fitting*gold
    if key in {"owl","hawk","lion","tiger","fox","deer","bear","rabbit","moth"}:
        # Warm plumage and fur are broad in these source paintings. Reserve metal for
        # the polished colour range on the actual cuff and the small waist fittings.
        gild*=np.maximum(belt*.80,arm*ramp(light,.27,.54))
    iron=np.zeros_like(light)
    if key in {"rhino","shark","dragon","turtle"}:
        plate=np.maximum(arm*.85,shoulders*.78)
        iron=plate*ramp(b-r,-.006,.083)*ramp(light,.21,.49)*.66
    metallic=np.maximum(gild*.92,iron)
    leather=fitting*ramp(r-b,.024,.16)*(1-ramp(light,.30,.53))
    jade=arm*ramp(g-r,.03,.16)*ramp(b-r,.01,.11)*ramp(light,.27,.56)
    rough=np.clip(.84-.10*light-.23*leather-.53*metallic-.15*jade,.19,.91)
    # Soft underside occlusion, limited so a dark brush mark does not become another baked shadow.
    underside=ramp(-normal[:,1],.13,.88)
    shade=.07*underside+.04*(1-light)*underside
    return np.uint8(np.clip(np.column_stack([1-shade,rough,metallic])*255+.5,0,255))
