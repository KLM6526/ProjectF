"""Render the 30 second, all-drawn raid film from its registered four-key animation sheets."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
import hashlib
import json
from pathlib import Path
import subprocess
import sys

import numpy as np


ROOT = Path(__file__).resolve().parents[6]
SOURCE = Path(__file__).resolve().parent
ART = SOURCE.parent
TOOLS = ROOT / "Library/FilmTools"
sys.path.insert(0, str(TOOLS))
import cv2


FPS = 60
W, H = 960, 540
OUT = ROOT / "Builds/Cinematics"
CACHE = TOOLS / "DrawnRaid"
CACHE.mkdir(parents=True, exist_ok=True)
FFMPEG = next((TOOLS / "imageio_ffmpeg/binaries").glob("ffmpeg*.exe"))
MIX = OUT / "Threefold-clash-mix.wav"
CODE_SIGNATURE=Path(__file__).read_bytes()
X, Y = np.meshgrid(np.arange(W, dtype=np.float32), np.arange(H, dtype=np.float32))
cv2.setNumThreads(2)


@dataclass(frozen=True)
class Shot:
    name: str
    end: float
    keys: tuple
    # Focus in normalized shot coordinates, then signed horizontal / vertical camera travel.
    framing: tuple
    poses: tuple = (0, 1, 2, 3)


CUTS = [
    Shot("boss-wake", 2.18, (0,.73,1.36,2.04), (.52,.43,-.38,.73)),
    Shot("wing-formation", 4.42, (2.18,2.87,3.55,4.28), (.44,.55,1.,-.29)),
    Shot("Wolf closeup", 5.36, (4.42,4.82,5.15,5.31), (.39,.47,.45,-.15)),
    Shot("wolf-defense", 6.32, (5.36,5.62,6.07,6.25), (.48,.57,-.73,.35)),
    Shot("wolf-counter", 7.56, (6.32,6.51,7.,7.45), (.55,.48,1.,-.52)),
    Shot("fox-vault", 9.47, (7.56,8.18,8.82,9.36), (.54,.46,-.87,.78)),
    Shot("Fox closeup", 10.07, (9.47,9.68,9.88,10.), (.45,.52,-.61,.27)),
    Shot("twin-parry", 11.90, (10.07,10.56,10.90,11.65), (.54,.53,.86,.32)),
    Shot("boss-onslaught", 12.80, (11.90,12.16,12.49,12.74), (.52,.59,-.85,-.35)),
    Shot("owl-launch-scale", 13.78, (12.80,13.07,13.42,13.73), (.48,.52,1.,-.82)),
    Shot("owl-wingguard-scale", 14.99, (13.78,14.08,14.60,14.93), (.50,.48,.91,.48)),
    Shot("owl-thread-scale", 16.12, (14.99,15.29,15.73,16.06), (.51,.58,-.97,.67)),
    Shot("owl-spiral", 17.52, (16.12,16.51,16.96,17.45), (.53,.49,.90,-.84)),
    Shot("owl-airshot", 18.89, (17.52,18.17,18.75,18.87), (.52,.50,-.68,.22)),
    Shot("owl-boltchase", 19.68, (18.89,19.06,19.20,19.62), (.53,.45,.98,.73)),
    Shot("core-break", 20.40, (19.68,19.91,20.18,20.35), (.52,.54,-.50,.60)),
    Shot("leg-run", 21.48, (20.40,20.73,21.12,21.42), (.54,.50,-.85,.40)),
    Shot("rendezvous", 22.65, (21.48,21.82,22.22,22.61), (.50,.55,.94,-.54)),
    Shot("trinity-scale", 23.51, (22.65,23.08,23.49), (.51,.48,.67,-.45), (0,1,2)),
    Shot("owl-finisher-scale", 24.10, (23.51,23.71,23.86,24.07), (.50,.46,-.83,.62)),
    Shot("trinity-scale", 24.49, (24.10,24.22,24.47), (.51,.48,.89,-.32), (1,2,3)),
    Shot("impact", 25.46, (24.49,24.53,24.56,25.14), (.51,.50,-.56,.33)),
    Shot("collapse", 27.45, (25.46,26.13,26.75,27.38), (.51,.52,-.71,-.64)),
    Shot("landing-registered", 28.49, (27.45,27.79,28.10,28.45), (.52,.56,-.30,.14)),
    Shot("afterglow", 30., (28.49,28.79,29.33,29.92), (.49,.51,.38,.22)),
]
ACCENTS = np.array([5.15,5.62,6.07,6.51,7,9.88,10.23,10.56,10.90,11.26,11.65,
                    13.88,14.21,14.60,16.96,18.75,19.20,23.62,23.86,23.94,24.22,24.55,26.13])
AIR_BANK={"owl-launch":-2.1,"owl-wingguard":3.8,"owl-thread":-3.5,"owl-spiral":4.5,
          "owl-airshot":-1.8,"owl-boltchase":-3.4,"owl-finisher":3.1,"feather-land":-1.2}


def sheet_path(name):
    return (ART if "closeup" in name else SOURCE / "Cels") / (name + ".png")


def read_keys(shot):
    raw = cv2.imdecode(np.fromfile(sheet_path(shot.name), np.uint8), cv2.IMREAD_COLOR)
    h, w = raw.shape[:2]
    frames = []
    for pose in shot.poses:
        row, col = divmod(pose, 2)
        # Crop registration marks / panel borders before the camera is applied.
        px, py = max(3,w//410), max(3,h//255)
        cell = raw[row*h//2+py:(row+1)*h//2-py, col*w//2+px:(col+1)*w//2-px]
        ch,cw = cell.shape[:2]
        fit = min(cw/W,ch/H)
        fw,fh = round(W*fit),round(H*fit)
        ox,oy = (cw-fw)//2,(ch-fh)//2
        frames.append(cv2.resize(cell[oy:oy+fh,ox:ox+fw],(W,H),interpolation=cv2.INTER_CUBIC))
    return frames


def travel(a,b):
    # Bidirectional flow treats the drawn linework as a moving surface. Resolve overlap
    # with nearer source exposure rather than dissolving doubled eyes or weapon edges.
    sz = (576,324)
    ga = cv2.resize(cv2.cvtColor(a,cv2.COLOR_BGR2GRAY),sz,interpolation=cv2.INTER_AREA)
    gb = cv2.resize(cv2.cvtColor(b,cv2.COLOR_BGR2GRAY),sz,interpolation=cv2.INTER_AREA)
    flow = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
    flow.setFinestScale(1)
    flow.setVariationalRefinementIterations(3)
    def field(first,second):
        v = flow.calc(first,second,None)
        v = cv2.GaussianBlur(v,(0,0),1.1)
        v = cv2.resize(v,(W,H))*np.float32(W/sz[0])
        v[:,:,0] = np.clip(v[:,:,0],-W*.18,W*.18)
        v[:,:,1] = np.clip(v[:,:,1],-H*.21,H*.21)
        return v
    forward,backward=field(ga,gb),field(gb,ga)
    def consistent(f,b):
        inverse=cv2.remap(b,X+f[:,:,0],Y+f[:,:,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
        error=cv2.magnitude(f[:,:,0]+inverse[:,:,0], f[:,:,1]+inverse[:,:,1])
        confidence=1/(1+error*.071)
        return f*(.28+.72*confidence[:,:,None])
    return consistent(forward,backward),consistent(backward,forward)


def clamp(x):
    return max(0.,min(1.,x))


def overlay(frame,t,index,impact):
    # Two multiplane cinder exposures. Every spark is painted at its current position
    # and streak length in 2D screen space. No engine frames are used.
    for k in range(25):
        h=(k*1931+index*431)%1009/1009
        speed=9+22*(k%5)
        dx=t*speed
        x=((k*353+index*81+dx+10*np.sin(t*1.7+k))%(W+12))-6
        y=((k*193+index*117-t*(12+17*(k%4)))%(H+10))-5
        bright=.32+.65*(.5+.5*np.sin(t*2.2+k))**2
        if h>.67:
            c=(int(42*bright),int(140*bright),int(244*bright))
            cv2.line(frame,(round(x),round(y)),(round(x+2+k%6),round(y-2-k%4)),c,1,cv2.LINE_AA)
    if impact>.23:
        # A few thin peripheral scribes leave the actual impact and faces unobstructed.
        for k in range(10):
            a=k*2.39996+index*.37
            dx,dy=np.cos(a),np.sin(a)
            edge=1/max(abs(dx),abs(dy),.01)
            x=W*(.5+.51*dx*edge);y=H*(.5+.51*dy*edge)
            length=(.018+.049*((k*17)%29)/29)*impact
            c=(int(37+51*impact),int(66+72*impact),int(85+92*impact))
            cv2.line(frame,(round(x),round(y)),(round(x-dx*W*length),round(y-dy*H*length)),c,1,cv2.LINE_AA)


def render(index,proof=False):
    shot=CUTS[index]
    start=0 if index==0 else CUTS[index-1].end
    first,last=round(start*FPS),round(shot.end*FPS)
    path=CACHE/("cut-%02d.mp4"%index)
    stamp=path.with_suffix(".sha256")
    signature=hashlib.sha256(sheet_path(shot.name).read_bytes()+CODE_SIGNATURE+str(index).encode()).hexdigest()
    if not proof and path.is_file() and stamp.is_file() and stamp.read_text()==signature:
        return path
    keys=read_keys(shot)
    px,py,dx,dy=shot.framing
    # Camera multiplane: nearest forms move a little faster than the painted distance.
    feature=np.exp(-(((X/W-px)/.33)**2+((Y/H-py)/.48)**2)*1.25).astype(np.float32)
    plane=np.float32(.28)+np.float32(.32)*Y/H+np.float32(.40)*feature
    bank=AIR_BANK.get(shot.name.removesuffix("-scale"),0)
    flow_pairs=[travel(a,b) for a,b in zip(keys,keys[1:])]
    if proof:
        times=sorted({first,round((first+last)*.5),last-1,*(min(last-1,max(first,round(x*FPS))) for x in shot.keys)})
        proc=None
    else:
        times=range(first,last)
        cmd=[str(FFMPEG),"-hide_banner","-loglevel","error","-y","-f","rawvideo","-pix_fmt","bgr24",
             "-s",f"{W}x{H}","-r",str(FPS),"-i","pipe:0","-an","-vf","scale=1920:1080:flags=lanczos",
             "-c:v","libx264","-preset","veryfast","-crf","16","-threads","2","-pix_fmt","yuv420p",
             "-colorspace","bt709","-color_primaries","bt709","-color_trc","bt709",
             "-video_track_timescale","60000","-movie_timescale","60000","-g","120",str(path)]
        proc=subprocess.Popen(cmd,stdin=subprocess.PIPE)
    try:
        for n in times:
            t=n/FPS
            local=clamp((t-start)/(shot.end-start))
            dt=t-ACCENTS[np.argmin(abs(ACCENTS-t))]
            impulse=float(np.exp(-abs(dt)*21)) if -.055<dt<.225 else 0.
            u0=local*local*(3-2*local)
            pan=u0-.5
            zoom=.975-.036*u0-.012*impulse
            cx=np.float32(px*W);cy=np.float32(py*H)
            mx=(X-cx)*np.float32(zoom)+cx+np.float32(pan*dx*W*.033)*plane
            my=(Y-cy)*np.float32(zoom)+cy+np.float32(pan*dy*H*.041)*plane
            if bank:
                # Rotate the multiplane camera into the bank, then level off as the
                # outer primaries fan and the next tangent carries her forward.
                angle=np.deg2rad(bank*np.sin(np.pi*local))
                sc=np.float32(.94)
                ax=(mx-cx)*sc;ay=(my-cy)*sc
                mx=cx+np.float32(np.cos(angle))*ax-np.float32(np.sin(angle))*ay
                my=cy+np.float32(np.sin(angle))*ax+np.float32(np.cos(angle))*ay
            mx+=np.float32(2.4*impulse*np.sin(93*dt))
            my+=np.float32(1.35*impulse*np.cos(117*dt))
            j=int(np.clip(np.searchsorted(shot.keys,t,side="right")-1,0,len(keys)-2))
            f=clamp((t-shot.keys[j])/(shot.keys[j+1]-shot.keys[j]))
            f=float(.25*f+.75*f*f*(3-2*f))
            a,b=keys[j],keys[j+1]
            fw,bw=flow_pairs[j]
            if f<.002 or f>.998:
                frame=cv2.remap(b if f>.5 else a,mx,my,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
            else:
                left=cv2.remap(a,mx-fw[:,:,0]*f,my-fw[:,:,1]*f,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
                right=cv2.remap(b,mx-bw[:,:,0]*(1-f),my-bw[:,:,1]*(1-f),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
                # Poorly matched occlusions are exposed on alternating keys, with a
                # narrow hand-off. High-confidence, already aligned lines blend smoothly.
                v=clamp((f-.37)/.26)
                if v<=0 or v>=1:
                    frame=left if v==0 else right
                else:
                    delta=cv2.cvtColor(cv2.absdiff(left,right),cv2.COLOR_BGR2GRAY)
                    delta=cv2.GaussianBlur(cv2.dilate(delta,np.ones((5,5),np.uint8)),(0,0),2.6)
                    occlusion=np.clip((delta.astype(np.float32)-12)/36,0,1)
                    alpha=np.float32(v)+(float(f>=.5)-v)*occlusion
                    frame=cv2.blendLinear(left,right,1-alpha,alpha)
            overlay(frame,t,index,impulse)
            if proc:
                proc.stdin.write(memoryview(frame))
            else:
                cv2.imwrite(str(CACHE/f"proof-{n:04d}.jpg"),frame,[cv2.IMWRITE_JPEG_QUALITY,92])
    finally:
        if proc:
            proc.stdin.close()
            if proc.wait():raise RuntimeError("Encoder failed for "+shot.name)
    print(f"{index:02} {shot.name}: {last-first} frames",flush=True)
    if not proof:stamp.write_text(signature)
    return path


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--proof",action="store_true")
    parser.add_argument("--shots",type=int,nargs="*")
    args=parser.parse_args()
    selected=list(range(len(CUTS))) if args.shots is None else args.shots
    with ThreadPoolExecutor(max_workers=3) as pool:
        paths=list(pool.map(lambda i:render(i,args.proof),selected))
    if args.proof or args.shots is not None:return
    manifest=CACHE/"shots.txt"
    manifest.write_text("".join("file '"+p.name+"'\n" for p in paths),encoding="ascii")
    temp=OUT/"Threefold-cels-encoding.mp4"
    final=OUT/"ProjectF_Threefold_2D_60fps.mp4"
    subprocess.run([str(FFMPEG),"-hide_banner","-loglevel","error","-y","-f","concat","-safe","0",
                    "-i",str(manifest),"-i",str(MIX),"-map","0:v:0","-map","1:a:0","-c:v","copy",
                    "-c:a","aac","-b:a","256k","-t","30","-video_track_timescale","60000","-movie_timescale","60000",
                    "-movflags","+faststart",str(temp)],check=True)
    temp.replace(final)
    images={s.name:hashlib.sha256(sheet_path(s.name).read_bytes()).hexdigest() for s in CUTS}
    (CACHE/"sources.json").write_text(json.dumps({"frames":1800,"fps":FPS,"sheets":images},indent=2),encoding="utf-8")
    print(final,final.stat().st_size,flush=True)


if __name__=="__main__":
    main()
