"""Material studies for the 4x4 1K equipment palette. UV V follows each component length."""
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree


def tile(name,index,finish,source):
    size=256
    base,rough,metal=finish
    rng=np.random.default_rng(881+index*73)
    yy,xx=np.mgrid[:size,:size].astype(float)
    u=(xx+.5)/size;v=(yy+.5)/size
    def noise(nx,ny):
        raw=rng.uniform(-1,1,(ny,nx)).astype("float32")
        return np.asarray(Image.fromarray(raw).resize((size,size),Image.Resampling.BICUBIC))
    cloud=noise(9,8);small=noise(48,48);fiber=noise(110,8)
    coarse=noise(4,4);micron=rng.normal(0,.18,(size,size))
    qx,qy=((0,1) if name in {"leather","strap","walnut"} else (1,1) if metal>.2 else (1,0))
    hw,hh=source.width//2,source.height//2
    crop=source.crop((qx*hw,qy*hh,(qx+1)*hw,(qy+1)*hh)).resize((size,size),Image.Resampling.LANCZOS)
    painted=np.asarray(crop.convert("L"),float)
    painted=(painted-painted.mean())/max(painted.std(),9)
    broad=np.exp(-((v-.91)/.18)**2)+.30*np.exp(-((u-.07)/.12)**2)
    wear=np.exp(-((v-.105)/.095)**2)*np.clip(.5+cloud*.72+small*.34,0,1)
    pigment=np.broadcast_to(np.array(base,float),(size,size,3)).copy()
    value=1+painted*.107+cloud*.035-broad*.135
    ao=1-broad*.045
    roughness=rough+painted*.017+small*.015;metalness=np.full((size,size),float(metal))
    height=cloud*.60+small*.08;strength=.92
    def tint(rgb,alpha):
        nonlocal pigment
        opacity=np.clip(alpha,0,1)[:,:,None]
        pigment=pigment*(1-opacity)+np.array(rgb)*opacity
    if name in {"brass","gold","copper","patina","teal","steel","gunmetal","edge"}:
        bronze=name in {"brass","gold","copper","patina"}
        grinding=name in {"edge","steel","gunmetal"}
        # Broken grind marks and small pitted patches leave room for the original brushwork.
        ink=Image.new("L",(size,size));pen=ImageDraw.Draw(ink)
        for i in range(73 if grinding else 44):
            x,y=rng.integers(-12,size+12,2);length=rng.uniform(4,56)
            dx,dy=((length*.16,length) if grinding else (length*.69,-length*.30))
            dx+=rng.uniform(-4,4);dy+=rng.uniform(-4,4)
            pen.line([(x,y),(x+dx*.47,y+dy*.49+.7),(x+dx,y+dy)],fill=int(rng.integers(72,214)),
                     width=2 if i%11==0 else 1)
        cut=gaussian_filter(np.asarray(ink,float)/255,.48)
        pits=np.zeros((size,size))
        for j in range(82 if bronze else 30):
            cx,cy=rng.uniform(0,size,2);rx=rng.uniform(.7,3.6);ry=rx*rng.uniform(.44,1.27)
            pits+=np.exp(-((xx-cx)/rx)**2-((yy-cy)/ry)**2)*rng.uniform(.15,.68)
        pits=np.clip(pits,0,1)
        grind=(np.sin(xx*1.68+.075*yy+fiber*1.6)*.10+fiber*.18) if grinding else small*.10
        tarnish=np.clip((-.11-painted*.26-cloud*.37+small*.18)*(1.2 if bronze else .4),0,.47)
        enamel=name=="teal"
        tint((34,66,66) if bronze or enamel else (46,53,61),tarnish)
        tint((195,173,133) if bronze else (147,151,150),wear*(.23 if enamel else .19))
        value+=grind*.23-pits*.26+cut*.18+wear*.12
        ao-=pits*.27+tarnish*.09;roughness+=tarnish*.22+pits*.09-wear*.12-cut*.08
        metalness-=tarnish*(.52 if bronze else .18)
        height+=painted*.32+grind*.76-cut*1.75-pits*2.35
        strength=.92 if enamel else 1.19
    elif name in {"leather","strap"}:
        # Pressed hide has shallow valley networks and twisted saddle stitches with pierced ends.
        grid=np.mgrid[-1:26,-1:26].T.reshape(-1,2)
        seed=(grid+rng.uniform(-.35,.35,grid.shape))*10.5
        dist=cKDTree(seed).query(np.stack((xx+.8*cloud,yy+small),-1),k=2)[0]
        groove=np.exp(-((dist[:,:,1]-dist[:,:,0])/.91)**2)
        pore=np.clip(-small*.7-micron-.45,0,.55)
        value+=painted*.08-groove*.18-pore*.15;ao-=groove*.14+pore*.19
        height+=small*.35-groove*.85-pore*.90;roughness+=groove*.11+cloud*.04
        course=np.zeros_like(u);holes=np.zeros_like(u)
        for seam,phase in ((.17,0),(.83,8)):
            phase_y=(yy+phase)%21-10;offset=xx-(seam*size+.13*phase_y+cloud*.8)
            thread=np.exp(-(offset/1.6)**2-(phase_y/6.1)**6)
            hole=np.exp(-(offset/2.7)**2-((abs(phase_y)-7.5)/1.9)**2)
            course+=thread*(.79+.21*np.cos(2.5*phase_y));holes+=hole
        tint((159,123,83),course*(.71 if name=="strap" else .48))
        value-=holes*.24;ao-=holes*.32;roughness-=course*.07
        height+=course*1.35-holes*1.20
    elif name=="walnut":
        knot=np.exp(-((u-.39)/.21)**2-((v-.53)/.24)**2)
        phase=xx*.155+2*np.sin(yy*.027)+2.9*cloud+7.3*knot
        vein=(.5+.5*np.cos(phase))**7;growth=np.sin(phase*.51)*.27+fiber*.40
        # Keep the lay of the rail readable through its varnish, even beside the leather grip.
        tint((58,34,29),vein*.47)
        value=1+.025*painted+.055*coarse+growth*.34+.042*np.cos(phase)-broad*.11
        ao-=vein*.095
        height+=growth*.68-vein*.74;roughness+=vein*.07-fiber*.03
    elif name in {"ivory","gem"}:
        grain=np.sin(xx*.20+4.2*np.sin(v*2.8)+cloud*1.8)
        growth=(.5+.5*np.cos(yy*.095+np.sin(u*7)*1.8+coarse*1.9))**8
        if name=="ivory":
            tint((173,139,104),growth*(.072+.16*v))
            value=1+.025*cloud+.022*painted+grain*.047+fiber*.057-.075*v
            height+=grain*.19+fiber*.23-growth*.48;roughness+=growth*.045
        else:
            mineral=np.clip((.30-abs(cloud+small*.25))*3.3,0,1)
            tint((133,193,177),mineral*.32);value=1+.025*painted+.12*coarse+.025*small
            height=.28*cloud+.12*small;strength=.48
    else:
        if name in {"cloth","cream"}:
            warp=np.cos((xx+1.2*cloud+.8*np.sin(yy*.06))*1.53)
            weft=np.cos((yy+1.4*small+.5*np.cos(xx*.043))*1.43)
            parity=np.sign(np.sin(xx*.765)*np.sin(yy*.715))
            weave=np.where(parity>0,warp*.64+weft*.17,weft*.64+warp*.17)
            value+=weave*.098+fiber*.04;ao-=np.maximum(0,-weave)*.12
            height+=weave*.47;roughness+=weave*.028
        else:
            shaft=np.exp(-((u-.52)/.016)**2)
            barb=np.sin(yy*.34-np.abs(xx-.52*size)*.41+cloud*.65)
            value+=barb*.078+shaft*.16; height+=shaft*1.05+barb*.28
        if name in {"feather","cream"}:
            herb=v<.5
            vein=np.exp(-((u-.5)/.021)**2)+.4*(.5+.5*np.cos(yy*.25-np.abs(xx-128)*.28))**8
            pigment[herb]=[80,102,61] if name=="feather" else [136,120,148]
            value[herb]=1+cloud[herb]*.13+vein[herb]*.10;height[herb]=vein[herb]*.71+small[herb]*.08
    # UV V points up while PNG rows point down; positive dH/d(row) encodes normal Y.
    dy,dx=np.gradient(gaussian_filter(height,.46))
    tangent=np.stack((-dx*strength,dy*strength,np.ones_like(dx)),axis=-1)
    tangent/=np.linalg.norm(tangent,axis=-1,keepdims=True)
    normal=np.uint8(np.round(np.clip(tangent*.5+.5,0,1)*255))
    color=np.uint8(np.clip(pigment*value[:,:,None],0,255))
    orm=np.uint8(np.round(255*np.clip(np.stack((ao,roughness,metalness),-1),0,1)))
    return color,orm,normal


def bake(definitions,source_path,directory):
    sheets=[np.zeros((1024,1024,3),dtype=np.uint8) for _ in range(3)]
    with Image.open(source_path) as original:
        source=original.convert("RGB")
        for i,(name,finish) in enumerate(definitions.items()):
            x=(i%4)*256;y=(i//4)*256
            for sheet,piece in zip(sheets,tile(name,i,finish,source)):
                sheet[y:y+256,x:x+256]=piece
    for name,sheet in zip(("pigment","surface","normal"),sheets):
        destination=directory/(name+".png")
        temporary=destination.with_suffix(".partial")
        Image.fromarray(sheet).save(temporary,format="PNG",optimize=True)
        temporary.replace(destination)
