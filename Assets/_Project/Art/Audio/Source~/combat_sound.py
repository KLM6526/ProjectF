"""Render deterministic 48 kHz combat Foley and the release audition reel."""
from pathlib import Path
from functools import lru_cache
import hashlib
import json
import re
import shutil
import subprocess
import uuid
import wave
import zipfile

import numpy as np
from scipy.signal import butter, sosfilt


SOURCE = Path(__file__).resolve().parent
PROJECT = SOURCE.parents[4]
OUT = SOURCE.parent / 'Combat'
QA = PROJECT / 'Builds/ReleaseQA'
SR = 48000
EVENTS = ('OwlBolt', 'OwlVolley', 'OwlNock', 'OwlWard', 'WolfClaw', 'FoxBlade',
          'WolfDash', 'FoxDash', 'WardenWarn', 'WardenImpact', 'WardenExpose')
ARCHIVE = SOURCE / 'kenney_impact-sounds.zip'
FFMPEG = shutil.which('ffmpeg') or next((PROJECT/'Library/FilmTools/imageio_ffmpeg/binaries').glob('ffmpeg*.exe'),None)
TAU = 2*np.pi


def timeline(seconds):
    return np.arange(round(seconds*SR))/SR


def band(x,lo,hi):
    return sosfilt(butter(2,(lo,hi),'bandpass',fs=SR,output='sos'),x)


def unit(x):
    return x/max(.0001,np.max(np.abs(x)))


def place(out,at,x,gain=1.):
    i=round(at*SR)
    n=min(len(x),len(out)-i)
    if n>0:out[i:i+n]+=x[:n]*gain


@lru_cache(maxsize=None)
def recorded(name,variant):
    entry=f'Audio/{name}_{variant:03}.ogg'
    with zipfile.ZipFile(ARCHIVE) as archive:
        ogg=archive.read(entry)
    if not FFMPEG:raise RuntimeError('FFmpeg is needed to decode the included Kenney CC0 Foley archive.')
    decoded=subprocess.run([str(FFMPEG),'-nostdin','-loglevel','error','-i','pipe:0','-f','f32le',
                            '-ac','1','-ar',str(SR),'pipe:1'],input=ogg,capture_output=True,check=True)
    x=np.frombuffer(decoded.stdout,'<f4').astype(float)
    active=np.flatnonzero(np.abs(x)>max(np.max(np.abs(x))*.012,.0002))
    return unit(x[max(0,active[0]-140):active[-1]+300])


def ring(frequencies,decays,gains,length,pitch):
    t=timeline(length)
    y=np.zeros_like(t)
    for f,decay,gain in zip(frequencies,decays,gains):
        y+=gain*np.sin(TAU*(f*pitch*t+.028*np.sin(TAU*8*t)))*np.exp(-t/decay)
    return y*(1-np.exp(-t/.0015))


def sweep(rng,seconds,lo,hi,rise,fall,mod=0):
    t=timeline(seconds)
    air=unit(band(rng.standard_normal(len(t)),lo,hi))
    env=(1-np.exp(-t/rise))**2*np.exp(-t/fall)
    return unit(air*env*(1+mod*np.sin(TAU*(24*t+30*t*t))))


def whistle(seconds,low,high,decay,pitch):
    t=timeline(seconds)
    freq=pitch*np.geomspace(low,high,len(t))
    return np.sin(TAU*np.cumsum(freq)/SR)*(1-np.exp(-t/.018))*np.exp(-t/decay)


def string_release(p):
    f=137*p
    return ring(f*np.array([1,1.99,2.99,4.02,5.07,7.13,9.18]),
                [.079,.096,.060,.047,.030,.019,.013],[.42,.58,.28,.51,.34,.20,.12],.39,1)


def render(event,variant):
    rng=np.random.default_rng(39083+EVENTS.index(event)*281+variant*53)
    p=(.973,1.046)[variant-1]*rng.uniform(.978,1.024)
    durations=(.54,1.12,.38,1.38,.49,.65,.54,.68,1.18,1.30,1.65)
    y=np.zeros(round(durations[EVENTS.index(event)]*SR))
    credits=set()
    def foley(at,kind,gain,speed=1.,trim=1.):
        x=recorded(kind,variant)
        credits.add(f'Audio/{kind}_{variant:03}.ogg')
        i=np.arange(0,min(len(x),int(trim*SR)),speed)
        place(y,at,np.interp(i,np.arange(len(x)),x),gain)
    if event in ('OwlBolt','OwlVolley'):
        shots=(0.,) if event=='OwlBolt' else (0.,.080,.166)
        for n,on in enumerate(shots):
            foley(on,'impactWood_light',.45,.93+.09*n,.038)
            place(y,on+.004,string_release(p*(1+.09*n)),.8/(1+.2*n))
            place(y,on+.010,sweep(rng,.19,2100,10200,.007,.044),.52)
            place(y,on+.032,whistle(.28,2350,1050,.071,p),.115)
        if len(shots)>1:
            place(y,.20,ring([414,622,927,1490],[.21,.17,.15,.10],[.45,.28,.29,.15],.80,p),.45)
    elif event=='OwlNock':
        place(y,0,sweep(rng,.17,460,4000,.017,.051,.34),.35)
        foley(.068,'impactWood_light',.50,1.14,.058)
        foley(.137,'impactWood_medium',.77,1.53,.069)
        place(y,.142,ring([266,1250,2720],[.036,.025,.014],[.36,.27,.13],.18,p))
    elif event=='OwlWard':
        place(y,0,sweep(rng,.49,620,4800,.073,.104,.35),.54)
        for n,(on,hz) in enumerate(((.035,463),(.147,692),(.284,922))):
            place(y,on,ring([hz,hz*1.505,hz*2.72],[.23,.18,.12],[.42,.24,.12],.90,p),1-.07*n)
        foley(.23,'impactPlate_light',.18,1.48,.16)
    elif event=='WolfClaw':
        for n,on in enumerate((0,.031,.066)):
            place(y,on,sweep(rng,.19,460+n*225,3760+n*540,.009,.039,.18),.70-.08*n)
        foley(.089,'impactPunch_medium',.91,.88,.21)
        place(y,.090,ring([99,176,882],[.082,.040,.021],[.48,.28,.10],.32,p))
    elif event=='FoxBlade':
        place(y,0,sweep(rng,.20,1300,7580,.032,.053),.64)
        place(y,.002,whistle(.19,890,2210,.11,p),.22)
        foley(.095,'impactMetal_light',.89,1.22,.16)
        place(y,.094,ring([526,1377,2261,3527],[.131,.095,.062,.037],[.28,.30,.22,.11],.48,p))
    elif event=='WolfDash':
        foley(0,'footstep_concrete',.70,.84,.15)
        foley(.117,'footstep_grass',.46,.88,.17)
        place(y,.017,sweep(rng,.42,95,1760,.052,.101,.19),.91)
        place(y,.014,whistle(.24,113,47,.102,p),.42)
    elif event=='FoxDash':
        place(y,0,sweep(rng,.46,1150,8120,.021,.103,.44),.84)
        place(y,.002,whistle(.29,546,1190,.10,p),.34)
        for on in (.053,.098,.148):foley(on,'impactGlass_light',.12,1.55,.043)
        foley(.175,'footstep_grass',.29,1.27,.14)
    elif event=='WardenWarn':
        for on,hz in ((0,312),(.207,390),(.449,491)):
            foley(on,'impactTin_medium',.26,.76,.072)
            place(y,on,ring([hz,hz*1.49,hz*3.17],[.104,.079,.035],[.69,.31,.16],.49,p))
        place(y,0,whistle(.86,65,134,.62,p),.29)
    elif event=='WardenImpact':
        foley(0,'impactMining',.75,.75,.51)
        foley(.014,'impactMetal_heavy',.71,.70,.57)
        foley(.077,'impactPlank_medium',.33,.73,.39)
        place(y,0,whistle(.83,154,39,.218,p),.98)
        place(y,.012,ring([78,147,209,393,718],[.27,.23,.19,.15,.10],
                          [.61,.33,.26,.23,.12],1.19,p))
        place(y,.061,sweep(rng,.81,94,2130,.039,.19),.56)
    elif event=='WardenExpose':
        foley(0,'impactGlass_heavy',.69,.78,.34)
        foley(.049,'impactPlate_medium',.51,.90,.34)
        for on,hz in ((.07,294),(.21,440),(.36,660),(.54,880)):
            place(y,on,ring([hz,hz*2,hz*2.69],[.27,.19,.15],[.48,.16,.11],1.01,p))
        place(y,.14,sweep(rng,.83,340,5040,.08,.18),.32)
    # Short early reflections belong to the asset; the emitter supplies direction/distance.
    dry=y.copy()
    for delay,gain in ((.023,.095),(.047,.061),(.080,.034)):
        place(y,delay,band(dry,110,2600),gain)
    y=sosfilt(butter(2,31,'highpass',fs=SR,output='sos'),y)
    y=np.tanh(unit(y)*1.4)
    y[-1680:]*=np.linspace(1,0,1680)**2
    y[:34]*=np.linspace(0,1,34)
    y=unit(y)*10**(-3.7/20)
    return (y*32767).round().astype('<i2'),sorted(credits)


def wav(path,x):
    with wave.open(str(path),'wb') as fp:
        fp.setparams((2 if x.ndim==2 else 1,2,SR,0,'NONE','not compressed'))
        fp.writeframes(x.astype('<i2').tobytes())


def db(amp):
    return round(float(20*np.log10(max(amp,1e-7))),2)


def main():
    OUT.mkdir(exist_ok=True)
    QA.mkdir(parents=True,exist_ok=True)
    template=(SOURCE.parent/'SFX_Swing_Heavy_01.wav.meta').read_text()
    proof={'sample_rate':SR,'encoding':'PCM_S16LE mono','authoring':'ProjectF original procedural synthesis and arrangement',
           'source_license':'Kenney Impact Sounds (CC0 1.0 Universal), see Assets/_Project/Art/Audio/Source~/kenney_impact-sounds_LICENSE.txt',
           'clips':[],'showcase':[]}
    reel=[]
    cursor=0.
    for idx,event in enumerate(EVENTS):
        for variant in (1,2):
            data,credits=render(event,variant)
            stem=f'SFX_{event}_{variant:02}'
            path=OUT/(stem+'.wav')
            wav(path,data)
            meta=path.with_suffix('.wav.meta')
            if not meta.exists():
                guid=uuid.uuid5(uuid.NAMESPACE_URL,'org.projectf/combat/'+stem).hex
                meta.write_text(re.sub(r'guid: \w+','guid: '+guid,template))
            with wave.open(str(path)) as fp:
                assert (fp.getframerate(),fp.getnchannels(),fp.getsampwidth())==(48000,1,2)
                x=np.frombuffer(fp.readframes(fp.getnframes()),'<i2').astype(float)/32768
            peak=db(np.max(abs(x)));rms=db(np.sqrt(np.mean(x*x)));tail=db(np.sqrt(np.mean(x[-960:]**2)))
            assert -4.0<peak<-3.3 and -36<rms<-10 and tail<-49 and x[0]==x[-1]==0,(stem,peak,rms,tail)
            proof['clips'].append(dict(event=event,variant=variant,file=path.name,seconds=len(x)/SR,
                                       peak_dbfs=peak,rms_dbfs=rms,tail_20ms_dbfs=tail,source_layers=credits,
                                       sha256=hashlib.sha256(path.read_bytes()).hexdigest()))
            if variant==1:
                # Leave a gap between cues so quiet bowstring/footwork tails remain audible.
                proof['showcase'].append(dict(event=event,start_seconds=round(cursor,3)))
                reel.extend((x,np.zeros(round(.21*SR))))
                cursor+=len(x)/SR+.21
    wav(QA/'Combat-SFX-showcase.wav',np.rint(np.concatenate(reel)*32768))
    (QA/'combat-sound-validation.json').write_text(json.dumps(proof,indent=2)+'\n',encoding='utf-8')
    print(f'Combat sound: {len(proof["clips"])} decoded 48 kHz clips, eleven events, {cursor:.2f}s audition reel.')


if __name__=='__main__':main()
