"""Build the original three-shot Foundry camera cue, stereo PCM, no samples."""
from array import array
from math import exp, pi, sin, tanh
from pathlib import Path
from random import Random
import wave

RATE = 44100
LENGTH = 7.4
frames = int(RATE * LENGTH)
left = array("f", [0]) * frames
right = array("f", [0]) * frames


def tone(start, duration, hz, gain, kind, pan):
    lo = int(start * RATE)
    for i in range(min(int(duration * RATE), frames - lo)):
        t = i / RATE
        decay = min(1, (duration - t) / 0.16)
        p = 2 * pi * hz * t
        if kind == "brass":
            env = (1 - exp(-t * 5)) * exp(-t * 0.62)
            signal = sin(p + .022 * sin(2*pi*4*t)) + .28*sin(2*p) + .15*sin(3*p)
        elif kind == "bell":
            env = (1 - exp(-t * 190)) * exp(-t * 2.5)
            signal = sin(p) + .33*sin(2.71*p)*exp(-t*2) + .14*sin(5.43*p)*exp(-t*5)
        else:
            env = (1 - exp(-t * 125)) * exp(-t * 3.7)
            signal = sin(p + 3*(1-exp(-t*15))) + .16*sin(1.52*p)
        sample = signal * gain * env * decay
        left[lo+i] += sample * (1-pan)**.5
        right[lo+i] += sample * pan**.5


# D minor open fifths. The ostinato hands off from the flight to the two
# grounding coils, then resolves on the mechanical titan's first full-height pose.
for sec, pitch, dur, amplitude in [
    (.02,73.416,2.65,.24),(.25,110,2.25,.17),(1.25,146.83,1.35,.14),
    (2.45,58.27,2.0,.29),(2.63,87.31,1.8,.20),(3.1,130.81,1.6,.14),
    (4.48,73.416,2.8,.30),(4.56,110,2.75,.22),(4.79,146.83,2.45,.20),
    (5.02,174.61,1.98,.11),(5.55,220,1.35,.13)]:
    tone(sec,dur,pitch,amplitude,"brass",.47)
for idx,(sec, pitch) in enumerate([(.3,440),(.82,587.33),(1.43,659.26),
        (2.45,293.66),(3.15,349.23),(3.78,440),(4.50,587.33),(5.58,880),(6.03,587.33)]):
    tone(sec,1.55,pitch,.095,"bell",.26 if idx%2 else .74)
for sec,pitch,loud in [(1.96,55,.22),(2.45,48,.34),(3.68,65,.17),(4.20,55,.19),(4.51,46,.41),(5.6,55,.20)]:
    tone(sec,.85,pitch,loud,"drum",.5)
rng=Random(191)
n=0
samples=array("h")
for i in range(frames):
    t=i/RATE
    n=.972*n+.028*rng.uniform(-1,1)
    air=(.10+.54*exp(-((t-2.24)/.31)**2)+.82*exp(-((t-4.37)/.29)**2))*n
    tail=min(1,t/.14,(LENGTH-t)/.44)
    for channel in (left,right):
        delay=i-7351
        echo=channel[delay]*.17 if delay>=0 else 0
        samples.append(round(32700*tanh((channel[i]+echo+air)*1.39)*tail))
path=Path(__file__).resolve().parents[1]/"GuardianArena"/"BGM_Foundry_Overture.wav"
with wave.open(str(path),"wb") as output:
    output.setparams((2,2,RATE,0,"NONE","not compressed"))
    output.writeframes(samples.tobytes())
print(f"{path.name} | {frames} stereo frames | peak {max(abs(x) for x in samples)/32768:.3f}")
