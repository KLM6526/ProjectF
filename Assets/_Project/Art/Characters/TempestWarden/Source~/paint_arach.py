"""Bake Arach's six enamel, shell and metal finishes and its painted storm eye."""
from pathlib import Path
import math
import random

import numpy as np
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parent.parent
S = 512
rng = random.Random(70341)
paint_rng = np.random.default_rng(70341)
PAL = [
    ("123145", "15698b", "30aaa9", "96e2c5", "ffd379"),
    ("353752", "74919a", "c3d5b3", "f4e1a7", "58bbb8"),
    ("54233f", "a94e51", "e56b51", "ffa779", "ffcd79"),
    ("131a35", "2d3b55", "536278", "8a9c9d", "63a8ad"),
    ("492943", "905039", "d29755", "ffe6a0", "82d5c1"),
    ("291f4a", "414077", "635aa2", "a288bc", "fcac7a"),
]

def rgb(s):
    return np.array(tuple(bytes.fromhex(s)), float)

def stroke(draw, knots, width, color):
    """A tapered cubic brush; its bristles converge at lift-off."""
    p = np.array(knots, float)
    t = np.linspace(0, 1, 41)[:, None]
    path = (1-t)**3*p[0] + 3*t*(1-t)**2*p[1] + 3*t*t*(1-t)*p[2]+t**3*p[3]
    d = np.gradient(path, axis=0)
    side = np.stack([-d[:, 1], d[:, 0]], axis=1)
    side /= np.maximum(np.linalg.norm(side, axis=1, keepdims=True),1e-8)
    w = (0.025 + np.sin(t*math.pi)**.72) * width * .5
    polygon = np.vstack([path+side*w, (path-side*w)[::-1]]) * S
    draw.polygon([tuple(point) for point in polygon], fill=color)

def enamel_tile(colors, kind):
    low, mid, light, edge, gold = map(rgb, colors)
    y, x = np.mgrid[0:S,0:S] / (S-1)
    belly = np.cos((x-.5)*math.tau)*.5+.5
    wave = np.sin(22*y + 8*x + 2*np.sin(6*x)) * .022
    lum = np.clip(.12 + .43*belly + .22*(1-y) + wave + .07*np.sin(5*y-4*x),0,1)
    base = low + (mid-low)*np.clip(lum/.51,0,1)[:,:,None]
    base += (light-mid)*np.clip((lum-.37)/.61,0,1)[:,:,None]
    pil = Image.fromarray(np.uint8(np.clip(base,0,255))).convert("RGBA")
    # Dry pigment dragged along the sheet flow, with broad broken gouache layers underneath.
    for passes, length, width, alpha in [(205,.31,.07,21),(500,.13,.012,32),(580,.05,.004,30)]:
        layer=Image.new("RGBA", (S,S))
        layer_draw=ImageDraw.Draw(layer)
        for _ in range(passes):
            u,v=rng.uniform(-.12,1.12),rng.uniform(-.12,1.12)
            amt=rng.uniform(.3,1)*length
            sweep=(1 if u<.5 else -1)*amt*rng.uniform(.2,.7)
            pigment=light if rng.random()<.50 else (edge if rng.random()<.20 else low)
            rgba=tuple(map(int,pigment))+(rng.randint(alpha//2,alpha),)
            stroke(layer_draw,[(u,v),(u+sweep*.14,v-amt*.48),(u+sweep*.72,v-amt*.78),(u+sweep,v-amt)],rng.uniform(.15,1)*width,rgba)
        pil=Image.alpha_composite(pil,layer)
    # Paired swept flame accents are laid into the enamel around the convex ridge.
    motifs=[[(.05,.71),(.17,.73),(.30,.59),(.40,.37)],
            [(.15,.78),(.26,.76),(.32,.67),(.35,.60)],
            [(.17,.46),(.23,.48),(.34,.30),(.40,.22)],
            [(.29,.26),(.37,.27),(.43,.14),(.47,.07)]]
    if kind==1:  # Pale greaves carry a single kingfisher quill with splayed barbs.
        motifs=[[(.22,.84),(.31,.79),(.48,.22),(.49,.10)],
                [(.20,.68),(.29,.67),(.37,.50),(.40,.42)],
                [(.28,.51),(.35,.51),(.40,.39),(.43,.32)]]
    elif kind==2:  # Flame tongues on the crown flow up and then fold back.
        motifs=[[(.05,.39),(.26,.36),(.22,.83),(.43,.77)],
                [(.18,.23),(.34,.30),(.28,.67),(.45,.67)],
                [(.33,.14),(.41,.24),(.40,.49),(.47,.52)]]
    elif kind==3:  # Machine iron shows quiet hammer sweeps and fine rubbed edges.
        motifs=[[(.04,.77),(.16,.75),(.34,.81),(.43,.80)],
                [(.12,.81),(.18,.80),(.23,.81),(.29,.82)]]
    elif kind==4:  # The cast rims carry the builder's double wave.
        motifs=[[(.01,.26),(.15,.16),(.28,.36),(.48,.29)],
                [(.04,.30),(.14,.24),(.32,.39),(.42,.33)]]
    elif kind==5:  # Violet plates and the face veil carry a night-sky constellation.
        motifs=[[(.08,.43),(.19,.53),(.32,.16),(.45,.29)],
                [(.12,.48),(.24,.51),(.36,.22),(.47,.34)]]
    layer=Image.new("RGBA",(S,S))
    d=ImageDraw.Draw(layer)
    for n,path in enumerate(motifs):
        for mirror in range(2):
            path_m=[((1-u) if mirror else u,v) for u,v in path]
            under=[(u,v+.010) for u,v in path_m]
            f=1 if kind in (0,1,2) else .58
            stroke(d,under,(.039 if n==0 else .019)*f,tuple(map(int,low))+(110,))
            stroke(d,path_m,(.027 if n==0 else .013)*f,tuple(map(int,edge))+(157 if kind!=3 else 82,))
            if n in (0,2):
                tip=[(u,v-.003) for u,v in path_m]
                stroke(d,tip,.006*f,tuple(map(int,gold))+(201,))
    if kind==0:
        for side in (-1,1):
            p=[(.5+side*u,v) for u,v in ((.0,.31),(.022,.34),(.034,.39),(.0,.46))]
            stroke(d,p,.017,tuple(map(int,gold))+(174,))
    elif kind==5:
        for _ in range(39):
            u,v=rng.uniform(.10,.90),rng.uniform(.17,.73)
            if abs(v-(.28+abs(.50-u)*.78))<.15:
                w=rng.uniform(.002,.009)*S
                d.polygon([(u*S,v*S-w*1.8),(u*S+w*.60,v*S),(u*S,v*S+w*1.8),(u*S-w*.60,v*S)],
                          fill=tuple(map(int,gold))+(rng.randint(110,200),))
    pil=Image.alpha_composite(pil,layer)
    paper=paint_rng.normal(0,1.55,(S,S,1))
    return Image.fromarray(np.clip(np.asarray(pil.convert("RGB"))+paper,0,255).astype("uint8"))

atlas=Image.new("RGB",(3*S,2*S))
for n, colors in enumerate(PAL):
    # Unity texture UV starts at the bottom.
    atlas.paste(enamel_tile(colors,n),((n%3)*S,(1-n//3)*S))
atlas.save(OUT/"Arach_Enamel.png",optimize=True)

size=768
y,x=np.mgrid[0:size,0:size]/(size-1)
px,py=(x-.5)*2.00,(y-.49)*2.
r=np.sqrt(px*px+py*py); a=np.arctan2(py,px)
fibers = (.5+.5*np.sin(73*a+np.sin(a*17)*2.7+r*6 + np.sin(a*5+r*6)*5))
fld = .39+.29*np.cos(np.clip(r,0,1)*math.pi)+.15*fibers
colors=np.array([rgb("0e324f"),rgb("08798e"),rgb("28cee1"),rgb("abffe5")])
t=np.clip(fld*3,0,2.9999); seg=t.astype(int)
pix=colors[seg]*(1-(t-seg))[:,:,None]+colors[seg+1]*(t-seg)[:,:,None]
def overlay(col,alpha):
    global pix
    pix=pix*(1-alpha[:,:,None])+rgb(col)*alpha[:,:,None]
overlay("68f7db",np.clip(1-abs(r-.62)/.075,0,1)*(.29+fibers*.37))
overlay("143052",np.clip((r-.78)/.17,0,1)*.96)
overlay("87f3cd",np.clip(1-abs(r-.87)/.022,0,1)*(.25+.36*(1-y)))
overlay("25264d",np.clip((-py-.21+.10*px)*1.22,0,.65))
overlay("a7f3cb",np.clip(1-abs(r-.70)/.024,0,1)*np.clip((py-.30)*1.23,0,1))
pupil = .171*np.maximum(0,1-(abs(py)/.74)**1.26)**.87
overlay("052639",np.clip((pupil-np.abs(px+py*.023))*size*.60,0,1))
overlay("d9fff0",np.clip(1-abs(px+py*.026)/.023,0,1)*np.clip((.37-abs(py))*8,0,1))
overlay("eefff3",np.clip(1-((px+.19)/.095)**2-((py+.29)/.125)**2,0,1)**.38)
overlay("a8ffdf",np.clip(1-((px-.21)/.038)**2-((py-.36)/.043)**2,0,1)**.42)
Image.fromarray(np.uint8(np.clip(pix,0,255))).save(OUT/"Arach_StormEye.png",optimize=True)
