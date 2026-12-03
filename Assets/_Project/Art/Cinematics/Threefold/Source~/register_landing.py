"""Register the four transparent owl drawings on the other fighters' ground plane."""
from pathlib import Path
import json
import struct
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

BASE=Path(__file__).resolve().parent
CELS=BASE/"Cels"
PROJECT=BASE.parents[5]
SCULPTS=PROJECT/"Assets/_Project/Art/Characters/ArenaFigures/Source~/Sculpts"


def hero_height(name):
    raw=(SCULPTS/(name+".bin")).read_bytes()
    count=struct.unpack_from("<I",raw,8)[0]
    points=np.ndarray((count,3),dtype="<f4",buffer=raw,offset=16,strides=(68,4))
    return float(np.ptp(points[:,1]))


def main():
    court=Image.open(CELS/"landing-court.png").convert("RGBA")
    owl=Image.open(CELS/"landing-owl-layer.png").convert("RGBA")
    w,h=court.size
    cw,ch=owl.width//2,owl.height//2
    cells=[owl.crop(((i%2)*cw,(i//2)*ch,(i%2+1)*cw,(i//2+1)*ch)) for i in range(4)]
    bounds=[c.getchannel("A").point(lambda p:255 if p>95 else 0).getbbox() for c in cells]
    # Ear to sole on the unwarped background, measured on the left-hand wolf.
    floor=.905*h
    wolf_pixels=(.905-.263)*h
    owl_ratio=hero_height("owl")/hero_height("wolf")
    scale=wolf_pixels*owl_ratio/(bounds[-1][3]-bounds[-1][1])
    output=Image.new("RGB",(w*2,h*2))
    for i,(layer,box,root_x,foot_height) in enumerate(zip(cells,bounds,(.79,.69,.59,.57),(.60,.765,.905,.905))):
        frame=court.copy()
        shadow=Image.new("RGBA",court.size)
        brush=ImageDraw.Draw(shadow)
        center=root_x*w
        radius=(.061+.016*i)*w
        brush.ellipse((center-radius,floor-4,center+radius,floor+10),fill=(34,22,47,32+28*i))
        frame=Image.alpha_composite(frame,shadow.filter(ImageFilter.GaussianBlur(6-i)))
        # The same scalar is applied to all poses including the outstretched wings.
        # Only the horizontal root and height above the shared floor change.
        body_axis=(.50,.49,.49,.47)[i]*cw
        at=(round(center-body_axis*scale),round(foot_height*h-box[3]*scale))
        scaled=layer.resize((round(cw*scale),round(ch*scale)),Image.Resampling.LANCZOS)
        frame.alpha_composite(scaled,at)
        output.paste(frame.convert("RGB"),(i%2*w,i//2*h))
    output.save(CELS/"landing-registered.png",optimize=True)
    report={"stage_meters":{"wolf":hero_height("wolf"),"owl":hero_height("owl")},
        "wolf_ear_to_sole_px":wolf_pixels,"owl_ear_to_sole_px":wolf_pixels*owl_ratio,
        "relative_height":owl_ratio,"scales_for_four_poses":[scale]*4}
    dest=PROJECT/"Builds/Cinematics/Review2D"
    dest.mkdir(parents=True,exist_ok=True)
    (dest/"character-scale.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(report)


if __name__=="__main__":
    main()
