"""Extract the painted orthographic plates for the character sculpt and albedo bakers.

Run from the project root with Python, Pillow, NumPy and SciPy. Pass one or
more roster keys to update those views and their entries in an existing manifest.
The originals are opened read-only. Coordinates in the manifest use top-left origin.
"""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont, PngImagePlugin
from scipy import ndimage as ndi


ROOT=Path(__file__).resolve().parents[6]
ART=ROOT/"Assets/_Project/Art/Characters"
OUT=ROOT/"Builds/FoundryQA/Painted/ModelSources"
POINTS=("skull_top","eye","shoulder","elbow","wrist","belt","crotch","knee","ankle")
VIEWS=("front","side","back")
# Artist-reviewed centerlines at the waist of each source drawing. The side
# centerline passes through the pelvis, independent of wing/tail/weapon extent.
# Heights are drawn on the front sheet in original source pixels.
GUIDES={
 "wolf": ((410,1008,1634),(62,130,246,362,475,391,600,720,891)),
 "hawk": ((309,752,1231),(29,61,186,327,471,347,556,686,861)),
 "bear": ((303,758,1238),(82,112,244,361,498,411,592,705,857)),
 "rhino": ((292,751,1256),(66,132,234,360,506,420,600,720,874)),
 "turtle": ((287,759,1264),(50,80,225,357,498,399,593,699,852)),
 "dragon": ((268,704,1267),(70,116,228,352,491,392,575,693,851)),
 "fox": ((313,728,1244),(100,147,259,375,479,371,565,693,875)),
 "tiger": ((303,744,1231),(35,80,214,335,471,367,566,694,846)),
 "shark": ((318,737,1275),(97,121,224,356,489,390,580,707,857)),
 "deer": ((301,754,1257),(114,151,303,394,507,407,577,710,899)),
 "rabbit": ((308,731,1230),(158,193,308,422,507,408,582,701,877)),
 "owl": ((305,781,1248),(93,144,263,389,511,405,574,703,862)),
 "panda": ((307,771,1249),(44,98,244,376,500,398,601,725,891)),
 "bat": ((287,731,1250),(145,189,301,392,527,386,581,712,893)),
 "lion": ((302,727,1247),(58,105,245,353,506,394,591,713,866)),
 "moth": ((323,729,1218),(109,143,249,359,481,338,532,645,839)),
}


def background(rgb):
    """Fit the studio's actual vignette and neutral hue, including the white wolf sheet."""
    height,width,_=rgb.shape
    edge=np.median(rgb[:6,:,:].reshape(-1,3),axis=0)
    small=rgb[::16,::16].astype(np.float32)
    yy,xx=np.mgrid[:small.shape[0],:small.shape[1]].astype(np.float32)
    xx=xx*16/width-.5;yy=yy*16/height-.5
    def basis(x,y):
        return np.stack(np.broadcast_arrays(1+np.zeros_like(x+y),x,y,x*x,x*y,y*y,x*x*y,x*y*y),axis=-1)
    probe=basis(xx,yy)
    good=np.max(np.abs(small-edge),axis=2)<13
    for _ in range(3):
        coeff=np.linalg.lstsq(probe[good],small[good],rcond=None)[0]
        residual=np.max(np.abs(small-probe@coeff),axis=2)
        good=residual<7
    y,x=np.ogrid[:height,:width]
    return (basis(x.astype(np.float32)/width-.5,y.astype(np.float32)/height-.5)@coeff).astype(np.float32)


def fill_painted_interiors(mask,value,chroma):
    # A grey rhinoceros plate can be close to the studio in value but still
    # has distinctly cooler pigment. Real gaps between the arms, antlers or
    # crossbow string have the same very low chroma as the local background.
    holes=ndi.binary_fill_holes(mask)&~mask
    labels,_=ndi.label(holes)
    sizes=np.bincount(labels.ravel())
    accept=np.zeros(len(sizes),dtype=bool)
    for k,box in enumerate(ndi.find_objects(labels),1):
        if box is None or sizes[k]>20000:continue
        candidate=labels[box]==k
        hue=chroma[box][candidate]
        difference=value[box][candidate]
        accept[k]=sizes[k]<18 or np.median(hue)>2.85 or (np.median(difference)>8.4 and np.std(difference)>2.2)
    return mask|accept[labels]


def ownership(rgb,centers):
    bg=background(rgb)
    delta=rgb.astype(np.float32)-bg
    value=np.max(abs(delta),axis=2)
    chroma=np.max(delta,axis=2)-np.min(delta,axis=2)
    strong=(value>18)|(chroma>11)
    weak=(value>6)|(chroma>4)
    # Desaturate only the *matte decision* for soft shadows under the soles.
    # The subject's colored, inked toes remain, with their native pigmentation.
    y=np.arange(rgb.shape[0])[:,None]
    luminance=np.mean(delta,axis=2)
    dull=(y>.88*rgb.shape[0])&(chroma<5)&(luminance<0)&(luminance>-39)
    strong&=~dull
    weak&=~dull
    # Interiors with the studio hue are surrounded by the subject's continuous
    # ink outline. Retain true openings between a wrist, coat hem, wing or bow string.
    mask=ndi.binary_closing(strong,iterations=1)
    mask|=ndi.binary_dilation(mask,iterations=2)&weak
    mask=fill_painted_interiors(mask,value,chroma)
    labels,count=ndi.label(mask)
    sizes=np.bincount(labels.ravel())
    sizes[0]=0
    large=np.argsort(sizes)[-3:]
    large=sorted(large,key=lambda i:ndi.center_of_mass(mask,labels,int(i))[1])
    if any(sizes[i]<25000 for i in large): raise ValueError("Three intact figures were not found")
    owner=np.zeros_like(labels,dtype=np.uint8)
    mapping=np.zeros(count+1,dtype=np.uint8)
    for i,k in enumerate(large,1):mapping[k]=i
    owner[:]=mapping[labels]
    # Keep tiny detached ribbon tails and isolated finger/feather shapes with
    # their own view. A rectangular split would truncate the shark's profile tail.
    dist,nearest=ndi.distance_transform_edt(owner==0,return_indices=True)
    pieces=ndi.find_objects(labels)
    for k,box in enumerate(pieces,1):
        if box is None or mapping[k] or sizes[k]<7:continue
        local=(labels[box]==k)
        distance=dist[box][local]
        if distance.min()>(70 if sizes[k]>=100 else 12):continue
        y,x=np.unravel_index(np.argmin(np.where(local,dist[box],np.inf)),local.shape)
        sy,sx=box[0].start+y,box[1].start+x
        mapping[k]=owner[nearest[0,sy,sx],nearest[1,sy,sx]]
    return mapping[labels],bg


def plates(key):
    src=ART/key.title()/f"CON_{key.title()}_Turnaround.png"
    image=np.asarray(Image.open(src).convert("RGB"))
    centers,landmarks=GUIDES[key]
    ids,bg=ownership(image,centers)
    dest=OUT/key
    dest.mkdir(parents=True,exist_ok=True)
    record={"source":src.relative_to(ROOT).as_posix(),"source_size":[image.shape[1],image.shape[0]],
            "side_facing":"left","views":{}}
    for index,view in enumerate(VIEWS,1):
        chosen=(ids==index)
        all_y,all_x=np.where(chosen)
        top,bottom=int(all_y.min()),int(all_y.max())
        x0=max(0,int(all_x.min())-4);x1=min(image.shape[1],int(all_x.max())+5)
        y0=max(0,top-4);y1=min(image.shape[0],bottom+5)
        region=np.s_[y0:y1,x0:x1]
        shape=chosen[region]; original=image[region].astype(np.float32)
        studio=bg[region]
        # Decontaminate the one-pixel antialiased edge against the sampled
        # studio grey. Only the contour receives coverage, preserving paint inside.
        solid=ndi.binary_erosion(shape,iterations=1)
        support=ndi.binary_dilation(shape,iterations=1)
        _,nearest=ndi.distance_transform_edt(~solid,return_indices=True)
        fg=original[nearest[0],nearest[1]]
        ray=fg-studio
        weight=np.clip(np.sum((original-studio)*ray,axis=2)/np.maximum(4,np.sum(ray*ray,axis=2)),0,1)
        alpha=np.where(solid,1,np.where(support,weight,0)).astype(np.float32)
        alpha[alpha<.06]=0
        color=np.clip((original-studio*(1-alpha[:,:,None]))/np.maximum(.08,alpha[:,:,None]),0,255)
        color[alpha==0]=0
        rgba=np.dstack((color.astype('uint8'),np.round(alpha*255).astype('uint8')))
        info=PngImagePlugin.PngInfo()
        info.add_text("Source",src.name)
        info.add_text("View",view)
        file=dest/(view+".png")
        Image.fromarray(rgba).save(file,pnginfo=info,compress_level=4)
        w,h=x1-x0,y1-y0
        xaxis=centers[index-1]-x0
        record["views"][view]={"file":file.relative_to(OUT).as_posix(),"source_rect":[x0,y0,x1,y1],
            "size":[w,h],"axis_x":xaxis,"top_y":top-y0,"foot_y":bottom-y0,
            "axis_x01":round(xaxis/w,6),"top_y01":round((top-y0)/h,6),"foot_y01":round((bottom-y0)/h,6)}
        if view=="front":
            record["landmarks"]={name:round((y-top)/(bottom-top),6) for name,y in zip(POINTS,landmarks)}
    return record


def contact(data):
    """A checkerboard exposes leftover studio pixels and clipped extremities."""
    width,height=256,325
    keys=list(GUIDES)
    review=Image.new("RGB",(width*12,4*(height+26)),(28,37,41))
    draw=ImageDraw.Draw(review)
    font=ImageFont.load_default(size=17)
    for j,key in enumerate(keys):
        record=data["heroes"].get(key)
        if not record:continue
        for i,view in enumerate(VIEWS):
            x=((j%4)*3+i)*width;y=(j//4)*(height+26)
            yy,xx=np.ogrid[:height,:width]
            check=((xx//15+yy//15)%2).astype(np.uint8)
            base=np.array([47,67,75],dtype=np.uint8)+check[:,:,None]*np.array([18,17,16],dtype=np.uint8)
            cell=Image.fromarray(base)
            with Image.open(OUT/record["views"][view]["file"]) as figure:
                figure.thumbnail((width-8,height-4),Image.Resampling.LANCZOS)
                cell.paste(figure,((width-figure.width)//2,height-2-figure.height),figure)
            review.paste(cell,(x,y))
            draw.text((x+8,y+height+3),key.upper()+"  /  "+view,fill=(247,241,218),font=font)
    review.save(OUT/"source-views.png",optimize=True)


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("keys",nargs="*",choices=None)
    p.add_argument("--contact-only",action="store_true",help="Validate an existing complete run visually")
    args=p.parse_args()
    OUT.mkdir(parents=True,exist_ok=True)
    path=OUT/"manifest.json"
    data=json.loads(path.read_text("utf-8")) if path.exists() else {"version":1,"heroes":{}}
    data["coordinates"]="Image pixel origin is upper-left. Rectangles exclude right and bottom. Landmarks are fractions of silhouette height from crown of silhouette (0) to sole (1). Character faces Unity +Z. Front image-right is -X, rear image-right is +X, profile image-left is +Z."
    for key in ([] if args.contact_only else args.keys or GUIDES):
        data["heroes"][key]=plates(key)
        temporary=path.with_suffix(".tmp")
        temporary.write_text(json.dumps(data,indent=2,ensure_ascii=False)+"\n","utf-8")
        temporary.replace(path)
        print(f"{key}: front, side, back",flush=True)
    if len(data["heroes"])==len(GUIDES):
        contact(data)


if __name__=="__main__":main()
