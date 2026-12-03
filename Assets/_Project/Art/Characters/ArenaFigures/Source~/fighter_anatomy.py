"""Articulated anatomy calibrated in front-view character-height units.

The original calibrated paintings still supply the pigment and outer garment. A separate
closed volume for each arm lets its cuff, palm and fingers move without stretching the flank.
"""
import numpy as np
from scipy import ndimage


# Coordinates are measurements from the aligned source drawing. Ordered crown-to-sole.
# Each arm ring is (height below crown, unsigned X, X radius, Z radius, Z center).
ARMS = {
    "wolf": ((.200,.116,.012,.016,-.008),(.223,.126,.037,.044,-.007),
             (.259,.131,.041,.047,-.004),(.299,.149,.034,.037,.001),
             (.351,.178,.030,.033,.009),(.366,.187,.027,.033,.012),
             (.395,.207,.044,.041,.018),(.426,.225,.043,.039,.024),
             (.464,.236,.034,.031,.031),(.481,.242,.030,.025,.034),
             (.503,.251,.037,.025,.039),(.526,.255,.034,.025,.039),
             (.549,.256,.024,.018,.038),(.565,.255,.003,.005,.037)),
    "fox": ((.219,.059,.009,.013,-.005),(.237,.067,.023,.031,-.003),
            (.266,.070,.027,.032,.000),(.304,.081,.021,.026,.004),
            (.360,.094,.016,.019,.012),(.379,.101,.017,.019,.014),
            (.408,.112,.022,.024,.019),(.439,.118,.020,.023,.023),
            (.469,.122,.016,.017,.028),(.488,.125,.014,.015,.032),
            (.510,.129,.019,.017,.033),(.528,.129,.018,.014,.033),
            (.541,.129,.012,.011,.032),(.550,.129,.003,.003,.031)),
    "owl": ((.216,.077,.013,.018,-.015),(.243,.092,.033,.042,-.006),
            (.276,.103,.039,.043,-.001),(.312,.121,.032,.035,.003),
            (.365,.136,.029,.030,.008),(.394,.146,.026,.027,.012),
            (.433,.158,.033,.036,.020),(.469,.167,.030,.033,.029),
            (.507,.174,.023,.024,.039),(.527,.177,.019,.019,.046),
            (.545,.179,.025,.021,.048),(.563,.180,.025,.020,.048),
            (.579,.180,.020,.015,.046),(.594,.179,.003,.005,.041)),
    # The bat's belled court sleeve flares around a slim vambrace. Its high ears
    # and folded wing membrane remain wholly on the original body and wing rig.
    "bat": ((.253,.053,.009,.012,-.012),(.272,.061,.022,.028,-.006),
            (.299,.068,.025,.028,-.001),(.332,.078,.021,.024,.001),
            (.375,.094,.019,.020,.009),(.393,.103,.019,.020,.012),
            (.428,.113,.031,.029,.015),(.446,.118,.037,.032,.017),
            (.456,.121,.033,.028,.021),(.467,.125,.017,.018,.023),
            (.503,.134,.014,.016,.028),(.525,.137,.015,.015,.030),
            (.548,.142,.018,.016,.033),(.564,.144,.016,.014,.034),
            (.578,.145,.006,.006,.033)),
    # The moonweaver has thin diaphanous sleeves and four long unarmoured ivory digits.
    "moth": ((.202,.046,.009,.013,-.009),(.223,.058,.019,.026,-.005),
             (.246,.070,.018,.020,-.002),(.279,.076,.014,.017,.001),
             (.327,.084,.013,.016,.004),(.362,.093,.016,.017,.009),
             (.389,.098,.017,.019,.012),(.416,.108,.014,.015,.016),
             (.457,.119,.014,.015,.020),(.482,.125,.012,.013,.024),
             (.499,.128,.012,.013,.027),(.512,.130,.015,.013,.028),
             (.525,.131,.011,.009,.029),(.537,.131,.004,.004,.028)),
}
# Bare/chest-wrap outer flank, with the independent sleeves and the spaces beneath them removed.
# Below the belt the contour opens back onto the original measurements of the coat/skirt and legs.
FLANK = {
    "wolf":((.18,.138),(.22,.134),(.255,.123),(.30,.108),(.36,.085),(.398,.085),
            (.45,.099),(.51,.122),(.58,.143),(.635,.157)),
    "fox":((.204,.083),(.237,.078),(.264,.070),(.301,.057),(.345,.044),(.382,.046),
           (.427,.064),(.480,.080),(.527,.091),(.575,.105)),
    "owl":((.19,.114),(.232,.110),(.272,.097),(.312,.091),(.358,.084),(.412,.077),
           (.459,.084),(.511,.087),(.571,.109),(.665,.128)),
    "bat":((.238,.082),(.274,.077),(.314,.067),(.358,.057),(.399,.066),
           (.446,.078),(.508,.090),(.548,.100),(.600,.119),(.627,.123)),
    "moth":((.200,.079),(.239,.071),(.284,.065),(.329,.055),(.375,.058),
            (.418,.075),(.463,.091),(.503,.102),(.553,.108),(.588,.113)),
}
HAND = {
    # finger emergence, width at the knuckles, longest fingertip, thumb opposition and fingertip curl.
    "wolf":(.524,.033,.614,.016,.026),
    "fox":(.521,.017,.574,.011,.017),
    "owl":(.562,.024,.642,.014,.025),
    "bat":(.547,.016,.607,.010,.018),
    "moth":(.509,.013,.552,.009,.013),
}


def ease(a,b,v):
    q=np.clip((v-a)/(b-a),0.,1.)
    return q*q*(3-2*q)


def radii(hero,t):
    rings=np.asarray(ARMS[hero])
    return tuple(np.interp(t,rings[:,0],rings[:,i]) for i in range(1,5))


def grips_and_pivots(hero,height,landmarks):
    t=(landmarks["shoulder"],landmarks["elbow"],HAND[hero][0]-.008)
    points=[]
    for s in (-1,1):
        side=[]
        for u in t:
            x,_,_,z=radii(hero,u)
            # Palm is on the anterior, cupped side of the metacarpal pad.
            side.append((s*x*height,(1-u)*height,(z+(.006 if u==t[-1] else 0))*height))
        points.append(side)
    return np.asarray(points,dtype=np.float32)


def clear_old_limbs(hero,field,axes,height):
    y,x,z=axes
    t=1-y/height
    bounds=np.asarray(FLANK[hero])
    radius=np.interp(t,bounds[:,0],bounds[:,1])*height
    # Anterior and posterior contours on the torso retain a convex section after
    # a sleeve is lifted. The original tail behind the pelvis has its own volume.
    weights=ease(bounds[0,0]-.019,bounds[0,0]+.025,t)*(1-ease(bounds[-1,0]-.018,bounds[-1,0]+.014,t))
    for j in np.flatnonzero(weights>0):
        front=z[None,:]
        rounded=.018*ease(.065,.19,abs(front))
        keep=radius[j]-abs(x[:,None])-rounded+.60*(1-weights[j])
        if hero in ("wolf","fox") and t[j]>.37:
            keep=keep+.46*(1-ease(-.155,-.074,front))*ease(.37,.475,t[j])
        # Intersection with the flank smooths the sulcus beneath the armpit.
        delta=np.maximum(.018-abs(keep-field[j]),0.)
        field[j]=np.minimum(field[j],keep)-delta*delta/.072


def clean_owl_mantle(mask,normalized,x,height):
    # The held crossbow in the turnaround extends past the real feather tips.
    # Follow the unarmed side of the mantle for those six centimetres of bronze.
    axis=np.abs(x)[None,:]/height
    t=np.asarray([.51,.56,.61,.65,.69,.74,.79,.855])
    outer=np.interp(normalized,t,[.207,.216,.224,.228,.225,.220,.210,.185])
    strength=ease(.52,.596,normalized)*(1-ease(.78,.852,normalized))
    return np.minimum(mask,(outer[:,None]-axis)*height+.55*(1-strength[:,None]))


def finger_field(xx,yy,zz,path,radius):
    """Tapered 3-D sweeps, including the slight forward curl at each fingertip."""
    out=np.full((len(yy),xx.shape[1],zz.shape[2]),-.5,np.float32)
    for a,b,r0,r1 in zip(path[:-1],path[1:],radius[:-1],radius[1:]):
        v=b-a
        u=np.clip(((xx-a[0])*v[0]+(yy-a[1])*v[1]+(zz-a[2])*v[2])/max(np.dot(v,v),1.e-6),0,1)
        distance=np.sqrt((xx-a[0]-u*v[0])**2+(yy-a[1]-u*v[1])**2+(zz-a[2]-u*v[2])**2)
        np.maximum(out,r0+u*(r1-r0)-distance,out=out)
    return out


def build_arm(hero,side,height,landmarks,surface,finish,limit):
    rings=np.asarray(ARMS[hero])
    emergence,palm_width,fingertip,thumb_spread,curl=HAND[hero]
    elbow=landmarks["elbow"]
    if hero=="owl" and side>0:fingertip-=.020   # gripping hand in the frontal painting
    pitch=.0053
    def axis(low,high):
        return np.arange(np.floor(low/pitch)-3,np.ceil(high/pitch)+4,dtype=np.float32)*pitch
    x=axis((rings[:,1]-rings[:,2]).min()*height-.020,(rings[:,1]+rings[:,2]).max()*height+.027)
    y=axis((1-fingertip-.012)*height,(1-rings[0,0])*height+.015)
    z=axis((rings[:,4]-rings[:,3]).min()*height-.017,(rings[:,4]+rings[:,3]).max()*height+.040)
    xx,yy,zz=x[None,:,None],y[:,None,None],z[None,None,:]
    t=1-y/height
    cx,rx,rz,cz=(a[:,None,None] for a in radii(hero,t))
    # Three half-profile measurements distinguish the brachialis, bracer and palm, preserving the
    # wolf's broad forearms and the fox's narrow wrists as actually painted in its front view.
    X=(xx/height-cx)/rx
    Z=(zz/height-cz)/rz
    power=2.05+.46*ease(elbow+.025,elbow+.06,t)[:,None,None]
    tube=(1-(abs(X)**power+abs(Z)**power)**(1/power))*np.minimum(rx,rz)*height
    cuff=ease(elbow+.018,elbow+.050,t)*(1-ease(landmarks["wrist"]-.025,landmarks["wrist"],t))
    ridge=.0055*cuff[:,None,None]*np.cos(7*np.arctan2(Z,X))
    tube+=ridge
    tube=np.minimum(tube,np.minimum((t-rings[0,0])*height,(rings[-1,0]-t)*height)[:,None,None])
    cx0,_,_,cz0=radii(hero,emergence)
    def point(x0,t0,z0):return np.asarray((x0*height,(1-t0)*height,z0*height),np.float32)
    # Digit bases form an arc around the gripping surface rather than four parallel rods.
    for i,s in enumerate((-.82,-.25,.31,.86)):
        start=point(cx0+s*palm_width,emergence+.003*s*s,cz0+.002-.004*s*s)
        length=(fingertip-emergence)*(.84,1,.94,.77)[i]
        mid=point(cx0+s*palm_width*1.10,emergence+length*.60,cz0+.011-.005*s*s)
        tip=point(cx0+s*palm_width*1.19-.003,emergence+length,cz0+curl)
        rad=palm_width*height*(.285 if i==3 else .32)
        finger=finger_field(xx,yy,zz,[start,mid,tip],[rad,rad*.82,.0019])
        tube=np.maximum(tube,finger)
    start=point(cx0-palm_width*.67,emergence-.016,cz0+.006)
    mid=point(cx0-palm_width-thumb_spread,emergence+.005,cz0+.018)
    end=point(cx0-palm_width-thumb_spread*1.12,emergence+.031,cz0+curl+.008)
    thumb_r=palm_width*height*.39
    tube=np.maximum(tube,finger_field(xx,yy,zz,[start,mid,end],[thumb_r,thumb_r*.77,.0025]))
    field=ndimage.gaussian_filter(tube.astype("f"),.48)
    field[[0,-1],:,:]=field[:,[0,-1],:]=field[:,:,[0,-1]]=-1
    p,f=surface(field,(y,x,z),pitch)
    p,f,n=finish(p,f,limit)
    if side<0:
        p[:,0]*=-1;n[:,0]*=-1;f=f[:,[0,2,1]].copy()
    height_t=1-p[:,1]/height
    fore=ease(elbow-.034,elbow+.049,height_t)
    shoulder=ease(rings[0,0]+.002,landmarks["shoulder"]+.042,height_t)
    # Shoulder cap remains half anchored below the clavicle, with a smooth proximal seam.
    skin=np.column_stack(((1-shoulder)*.66, (1-fore)*(1-(1-shoulder)*.66),fore))
    order=np.argsort(-skin,axis=1,kind="stable")
    ids=np.array([1,3 if side<0 else 5,4 if side<0 else 6],np.uint8)[order]
    weights=np.take_along_axis(skin,order,axis=1)
    ids=np.pad(ids,((0,0),(0,1)))
    weights=np.pad(weights,((0,0),(0,1))).astype("f")
    weights/=weights.sum(axis=1)[:,None]
    tags=(1+(side>0)+2*(height_t>=elbow)+2*(height_t>=landmarks["wrist"])).astype("u1")
    return p,f,n,ids,weights,tags
