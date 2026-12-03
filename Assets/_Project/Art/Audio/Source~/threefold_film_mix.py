"""Print the 30-second clash cut from CC0 orchestral music, recorded Foley and the arena's raid cues."""
from pathlib import Path
from functools import lru_cache
import shutil
import subprocess
import wave
import zipfile

import numpy as np
from scipy.signal import butter, sosfilt, resample_poly
from math import gcd


SOURCE = Path(__file__).resolve().parent
ARENA = SOURCE.parent / "GuardianArena"
PROJECT = SOURCE.parents[4]
DEST = PROJECT / "Builds" / "Cinematics" / "Threefold-clash-mix.wav"
FFMPEG = shutil.which("ffmpeg") or next((PROJECT/"Library/FilmTools/imageio_ffmpeg/binaries").glob("ffmpeg*.exe"),None)
HZ = 44100
SECONDS = 30
clock = np.arange(HZ * SECONDS) / HZ
rng = np.random.default_rng(19017)


def read(file):
    with wave.open(str(file)) as wav:
        data = np.frombuffer(wav.readframes(wav.getnframes()), "<i2").astype(np.float32) / 32768.
        data = data.reshape(-1, wav.getnchannels())
        rate = wav.getframerate()
    if rate != HZ:
        divisor = gcd(rate, HZ)
        data = resample_poly(data, HZ//divisor, rate//divisor, axis=0)
    return data


def pan(x, side):
    side=np.broadcast_to(np.asarray(side),x.shape)
    return x[:,None]*np.column_stack([np.cos(side*np.pi*.5),np.sin(side*np.pi*.5)])


orchestra = read(SOURCE / "determined_pursuit_loop.wav")
music = orchestra[32*HZ:62*HZ].copy()
wolf_hits=(5.15,5.62,6.07,6.51,7.00)
fox_hits=(9.88,10.23,10.56,10.90,11.26,11.65)
ward_hits=(13.88,14.21,14.60)
joint_hits=(23.62,23.94,24.22,24.55)
gain = np.interp(clock,[0,1.1,3.8,7.3,9.47,11.95,13.45,14.75,16.7,18.8,22,24.25,24.54,25.65,27.6,29.94],
                 [.12,.61,.61,.71,.61,.63,.46,.48,.58,.62,.78,.32,.16,.62,.51,0])
for onset in wolf_hits+fox_hits+ward_hits+joint_hits+(18.75,26.15):
    gain*=1-.37*np.exp(-((clock-onset+.012)/.102)**2)
music=sosfilt(butter(2,42,fs=HZ,btype="highpass",output="sos"),music,axis=0)
mix=music*gain[:,None]*.67


def place(t,stereo):
    start = round(t*HZ)
    if start >= len(mix):
        return
    count=min(len(stereo),len(mix)-start)
    mix[start:start+count]+=stereo[:count]


def event(t, mono, level, side=.5, echo=True):
    chunk=pan(mono,side)*level
    place(t,chunk)
    if echo:
        # Staggered, darker reflections give the forge depth while the direct transient stays local.
        reflected=sosfilt(butter(2,2900,fs=HZ,btype="lowpass",output="sos"),chunk,axis=0)
        start=round(t*HZ)
        for delay, amplitude in ((.049,.115),(.117,.075),(.201,.032)):
            index = start + round(delay*HZ)
            if index >= len(mix):
                continue
            count = min(len(chunk),len(mix)-index)
            mix[index:index+count] += reflected[:count,::-1]*amplitude


def cue(t, name, level, side=.5, speed=1):
    src=read(ARENA/("SFX_Arena_"+name+".wav")).mean(axis=1)
    src=np.interp(np.arange(0,len(src),speed),np.arange(len(src)),src)
    event(t,src,level,side)


@lru_cache(None)
def foley(pack,name):
    """Trim the recorded strike to its attack. Keep the natural clang following the transient."""
    if not FFMPEG:
        raise RuntimeError("FFmpeg is needed to decode the project's OGG Foley.")
    with zipfile.ZipFile(SOURCE/("kenney_"+pack+".zip")) as collection:
        ogg=collection.read("Audio/"+name+".ogg")
    run=subprocess.run([str(FFMPEG),"-hide_banner","-v","error","-i","pipe:0","-ac","1",
                        "-ar",str(HZ),"-f","f32le","pipe:1"],input=ogg,stdout=subprocess.PIPE,check=True)
    mono=np.frombuffer(run.stdout,dtype="<f4").astype(float)
    peak=np.max(np.abs(mono))
    onset=np.flatnonzero(np.abs(mono)>.08*peak)[0]
    mono=mono[max(0,onset-int(.0015*HZ)):]
    return mono/max(peak,1e-6)


def struck(t,pack,sample,level,side,rate=1.,length=.45):
    mono=foley(pack,sample)
    count=min(round(HZ*length),int(len(mono)/rate))
    signal=np.interp(np.arange(count)*rate,np.arange(len(mono)),mono)
    signal*=np.minimum(1,(count-np.arange(count))/(HZ*.028))
    event(t,signal,level,side)


def swish(t,length,start_side,end_side,brightness,strength):
    # Noise sweeps from a broad cloth body to a thin metallic edge, with the nearest pass just before contact.
    local=np.arange(round(length*HZ))/HZ
    u=local/length
    grain=rng.normal(size=len(local))
    lower=sosfilt(butter(2,[220,1950],fs=HZ,btype="bandpass",output="sos"),grain)
    upper=sosfilt(butter(2,[1700,7800],fs=HZ,btype="bandpass",output="sos"),grain)
    pitch=brightness*(.75+1.5*np.sin(np.pi*np.minimum(1,u*1.08))**2)
    whistle=np.sin(2*np.pi*np.cumsum(pitch)/HZ+.16*np.sin(2*np.pi*33*local))
    envelope=np.sin(np.pi*u)**1.35*(.33+.67*u)
    mono=(lower*(1-.68*u)+upper*(.13+.64*u)+.20*whistle)*envelope
    side=start_side+(end_side-start_side)*(u*u*(3-2*u))
    event(t-length,mono,strength,side)


def low_hit(t,freq,end,decay,level):
    local=np.arange(round(HZ*decay*5))/HZ
    phase=2*np.pi*(end*local+(freq-end)*.088*(1-np.exp(-local/.088)))
    env=np.minimum(1,local/.004)*np.exp(-local/decay)*np.minimum(1,(local[-1]-local)/.04)
    event(t,(np.sin(phase)+.19*np.sin(phase*2))*env,level,.5,False)


def barrier(t,pitch,level,side,sustain):
    local=np.arange(round(HZ*sustain))/HZ
    attack=1-np.exp(-local/.009)
    tone=np.zeros_like(local)
    for partial,weight,decay in [(1,.48,.52),(1.50,.23,.38),(2.02,.19,.29),(3.48,.14,.21),(5.63,.07,.12)]:
        tone+=weight*np.sin(2*np.pi*pitch*partial*local)*np.exp(-local/decay)
    event(t,tone*attack*np.minimum(1,(sustain-local)/.08),level,side)


def wingbeat(t, duration, level, entry, exit_side):
    local=np.arange(round(duration*HZ))/HZ
    u=local/duration
    noise=rng.normal(0,1,len(local))
    down=sosfilt(butter(2,[65,420],fs=HZ,btype="bandpass",output="sos"),noise)
    flight=sosfilt(butter(2,[830,4600],fs=HZ,btype="bandpass",output="sos"),noise)
    push=np.exp(-((u-.37)/.19)**2)
    flutter=(.56+.44*np.sin(u*29+u*u*41)**2)*np.exp(-((u-.60)/.29)**2)
    wave=(down*2.8*push+flight*.49*flutter)*np.sin(np.pi*u)**.57
    event(t,wave,level,entry+(exit_side-entry)*u)


cue(.68,"WardenRise",.53,.63,.82)
cue(3.65,"WindLift",.28,.26,.88)
swish(4.81,.58,.77,.33,390,.22)
for i,(t,side) in enumerate(zip(wolf_hits,(.28,.49,.23,.51,.34))):
    swish(t,.24 if i%2==0 else .18,1-side,side,520+61*i,.47)
    struck(t,"impact-sounds",f"impactMetal_{'heavy' if i in (0,4) else 'medium'}_00{i}",.74 if i in (0,4) else .54,side,.85+.05*i)
    struck(t+.012,"impact-sounds",f"impactPlate_light_00{(i+2)%5}",.28,.92*side,.94+.07*i,.23)
    low_hit(t,119 if i<4 else 106,57,.071 if i<4 else .14,.22 if i<4 else .37)
cue(5.15,"WardenQuake",.42,.34,.94)
cue(7.00,"Break",.42,.34,1.02)

swish(8.64,.48,.16,.80,870,.31)
for i,(t,side) in enumerate(zip(fox_hits,(.76,.45,.84,.37,.76,.59))):
    swish(t,.18+.025*(i%3),1-side,side,880+76*i,.56)
    struck(t-.023,"rpg-audio","knifeSlice2" if i%2 else "knifeSlice",.22+.015*i,side,1.36,.14)
    struck(t,"impact-sounds",f"impactMetal_light_00{i%5}",.48 if i<5 else .66,side,1.40-.05*i,.29)
    if i in (1,3,5):
        struck(t+.012,"impact-sounds",f"impactTin_medium_00{i%5}",.27,side,.99+.025*i,.24)
    low_hit(t,150,85,.047,.13 if i<5 else .29)
cue(11.65,"Break",.38,.64,1.09)

cue(13.15,"WardenQuake",.43,.61,.81)
for t,duration,level,entry,exit_side in (
    (12.80,.46,.76,.22,.57),(13.34,.39,.60,.50,.77),(13.85,.30,.49,.81,.63),
    (14.64,.44,.65,.76,.31),(15.35,.24,.46,.34,.57),(15.84,.42,.77,.49,.85),
    (16.45,.42,.55,.82,.32),(17.20,.34,.61,.32,.64),(18.00,.43,.54,.75,.49),
    (18.93,.36,.67,.31,.79),(19.40,.29,.69,.79,.34),(23.55,.36,.60,.80,.46),
    (27.60,.44,.68,.78,.51),(28.08,.31,.52,.46,.34)):
    wingbeat(t,duration,level,entry,exit_side)
for i,(t,pitch,side) in enumerate(zip(ward_hits,(311.13,466.16,622.25),(.34,.70,.5))):
    swish(t,.21,.5,side,440+i*130,.27)
    struck(t,"impact-sounds",f"impactGlass_light_00{i}",.31+.10*i,side,1.11-i*.12,.49)
    barrier(t,pitch,.42+i*.065,side,.91+i*.16)
cue(14.60,"Defend",.42,.5,.96)
low_hit(14.60,104,55,.155,.32)
cue(16.55,"WardenFall",.51,.55,.83)
swish(18.75,.29,.77,.26,1070,.48)
struck(18.75,"rpg-audio","metalClick",.50,.59,1.18,.24)
struck(23.86,"rpg-audio","metalClick",.36,.55,1.24,.17)
cue(19.20,"Capture",.34,.59,1.27)
for t,side,rate in ((20.22,.21,1.05),(20.55,.76,1.25),(22.95,.21,1.18)):
    cue(t,"WindLift",.25,side,rate)

swish(23.62,.24,.22,.43,520,.46)
struck(23.62,"impact-sounds","impactMetal_heavy_002",.65,.28,.83)
low_hit(23.62,130,63,.13,.29)
swish(23.94,.22,.94,.55,1130,.63)
struck(23.94,"impact-sounds","impactMetal_light_004",.57,.80,1.42,.30)
swish(24.22,.21,.30,.61,680,.47)
barrier(24.22,622.25,.51,.55,.59)
struck(24.22,"impact-sounds","impactGlass_medium_001",.48,.59,1.13,.32)

# Pull out the orchestra and reflections together for 118 ms. The following slam has a dry,
# central sub drop, a close strike and an answering plate on the far side of the chamber.
silence=np.interp(clock,[0,24.367,24.411,24.529,24.55,24.76,30],[1,1,.055,.055,.18,.91,1])
mix*=silence[:,None]
struck(24.55,"impact-sounds","impactMetal_heavy_004",.89,.48,.70,.71)
struck(24.570,"impact-sounds","impactPlate_heavy_002",.68,.72,.88,.60)
struck(24.619,"impact-sounds","impactMining_003",.43,.24,.71,.73)
low_hit(24.55,109,40,.34,.78)
cue(24.55,"WardenQuake",.69,.48,.68)
cue(24.606,"Break",.55,.61,.83)
barrier(24.687,415.30,.29,.70,1.0)
cue(25.88,"WardenFall",.80,.53,.82)
cue(27.58,"Victory",.38,.47,.93)
mix*=np.minimum(1,clock/.09)[:,None]*np.clip((SECONDS-clock)/.84,0,1)[:,None]
mix=np.tanh(mix*1.30)
true_peak=max(np.max(np.abs(resample_poly(mix[:,channel],4,1))) for channel in (0,1))
mix*=10**(-1.15/20)/true_peak
DEST.parent.mkdir(parents=True,exist_ok=True)
with wave.open(str(DEST),"wb") as out:
    out.setparams((2,2,HZ,0,"NONE","not compressed"))
    out.writeframes(np.round(mix*32767).astype("<i2").tobytes())
print(DEST, len(mix), "stereo frames",round(float(np.sqrt(np.mean(mix**2))),3),"RMS")
