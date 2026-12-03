"""Render Project F's arena and raid cues and the original eight-bar title loop."""
from pathlib import Path
import uuid
import wave
import sys
import numpy as np

ROOT = Path(__file__).resolve().parent.parent / "GuardianArena"
RATE = 48000
BEAT = 0.75
TAU = 2 * np.pi


def note(pitch, length, voice):
    t = np.arange(round(length * RATE)) / RATE
    f = 440 * 2 ** ((pitch - 69) / 12)
    if voice == "bell":
        x = (np.sin(TAU * f * t) + 0.33 * np.sin(TAU * f * 2.01 * t) * np.exp(-4 * t)
             + 0.15 * np.sin(TAU * f * 3.98 * t) * np.exp(-7 * t))
        attack, decay = 0.006, 2.8
    elif voice == "drum":
        x = np.sin(TAU * (f * t + 5.2 * (1 - np.exp(-10 * t))))
        attack, decay = 0.004, 5.6
    elif voice == "horn":
        x = (np.sin(TAU * f * t) + .47 * np.sin(TAU * f * 2 * t) + .28 * np.sin(TAU * f * 3 * t)
             + .14 * np.sin(TAU * f * 5 * t + .18 * np.sin(TAU * 3.1 * t)))
        attack, decay = .055, 2.9
    else:
        x = (np.sin(TAU * f * t) + 0.28 * np.sin(TAU * f * 1.001 * 2 * t)
             + 0.12 * np.sin(TAU * f * 3 * t + 0.3 * np.sin(TAU * 0.8 * t)))
        attack, decay = 0.28, 0.35
    return x * np.minimum(t / attack, 1) * np.exp(-decay * t) * np.minimum((length - t) / 0.13, 1)


def save(name, signal, peak, loop=False):
    signal *= peak / np.max(np.abs(signal))
    pcm = np.round(signal * 32767).astype("<i2")
    assert np.max(np.abs(pcm)) < 32767 and np.sqrt(np.mean(signal ** 2)) > 0.02
    if loop:
        assert np.max(np.abs(pcm[0].astype(int) - pcm[-1].astype(int))) < 110
    with wave.open(str(ROOT / (name + ".wav")), "wb") as out:
        out.setparams((signal.shape[1] if signal.ndim > 1 else 1, 2, RATE, 0, "NONE", ""))
        out.writeframes(pcm.tobytes())
    template = ROOT.parent / ("BGM_Boss_Loop_01.wav.meta" if loop else "SFX_Dash_01.wav.meta")
    path = ROOT / (name + ".wav.meta")
    if not path.exists():
        import re
        path.write_text(re.sub(r"(?m)^guid: [a-f0-9]+", "guid: " +
                             uuid.uuid5(uuid.NAMESPACE_URL, "project-f/audio/" + name).hex,
                             template.read_text()), encoding="utf-8")
    print(name, round(len(pcm) / RATE, 2), "s")


def score():
    length = round(32 * BEAT * RATE)
    music = np.zeros((length, 2))
    def play(beat, pitch, seconds, gain, pan, voice):
        event = note(pitch, seconds, voice) * gain
        first = round(beat * BEAT * RATE) % length
        stereo = event[:, None] * np.sqrt([[1 - pan, pan]])
        end = min(first + len(stereo), length)
        music[first:end] += stereo[:end - first]
        music[:len(stereo) - (end - first)] += stereo[end - first:]
    for bar, root in enumerate((50, 50, 46, 46, 53, 53, 48, 45)):
        play(bar * 4, root - 12, 3.48, .32, .43, "pad")
        play(bar * 4, root + 7, 3.54, .10, .69, "pad")
        play(bar * 4, root - 12, .66, .45, .5, "drum")
        play(bar * 4 + 2.5, root - 5, .41, .2, .54, "drum")
        for offset, pitch in enumerate((root + 12, root + 19, root + 15 if bar < 4 else root + 14)):
            start = bar * 4 + (.5, 1.75, 3.0)[offset]
            play(start, pitch, 1.7, .26, (.34, .64, .48)[offset], "bell")
            play(start + .39, pitch, 1.03, .06, .78, "bell")
    save("BGM_Three_Gates", music, .67, True)


def cue(name, pitches, step, voice):
    length = (len(pitches) - 1) * step + 1.14
    mix = np.zeros(round(length * RATE) + 2)
    for i, pitch in enumerate(pitches):
        sample = note(pitch, 1.14, voice)
        at = round(i * step * RATE)
        mix[at:at + len(sample)] += sample
        bass = note(pitch - 12, .60, "drum") * .34
        mix[at:at + len(bass)] += bass
    save("SFX_Arena_" + name, mix, .70)


def warden(name, seconds, pulses):
    t = np.arange(int(RATE * seconds)) / RATE
    rng = np.random.default_rng(3719)
    rumble = np.zeros_like(t)
    for at, pitch, fall, weight in pulses:
        local = t[t >= at] - at
        phase = TAU * (pitch * local + fall * .19 * (1 - np.exp(-local / .19)))
        env = np.minimum(local / .015, 1) * np.exp(-local * 3)
        metal = .17 * np.sin(phase * 3.73) + .10 * np.sin(phase * 5.36)
        burst = np.convolve(rng.normal(size=local.size), np.hanning(13) / 6, mode="same")
        voice = np.sin(phase) + .54 * np.sin(2 * phase) + .28 * np.sin(3 * phase)
        rumble[t >= at] += weight * env * (voice + metal + .48 * burst * np.exp(-local * 3.5))
    rumble *= np.minimum((seconds - t) / .3, 1)
    save("SFX_Arena_Warden" + name, rumble, .70)


def check():
    expected = {"BGM_Three_Gates"} | {"SFX_Arena_" + name for name in
        ("Capture", "Lost", "Assault", "Defend", "Victory", "Defeat", "Break", "WindLift",
         "WardenRise", "WardenQuake", "WardenFall", "Regroup", "RaidCall")}
    rendered = {p.stem for p in ROOT.glob("SFX_Arena_*.wav")}
    assert rendered | {"BGM_Three_Gates"} == expected
    for name in sorted(expected):
        path = ROOT / (name + ".wav")
        assert (ROOT / (name + ".wav.meta")).is_file()
        with wave.open(str(path)) as clip:
            stereo = name.startswith("BGM")
            assert (clip.getframerate(), clip.getsampwidth(), clip.getnchannels()) == (RATE, 2, 2 if stereo else 1)
            pcm = np.frombuffer(clip.readframes(clip.getnframes()), dtype="<i2").reshape(-1, clip.getnchannels()).astype(float)
        peak = np.max(np.abs(pcm)) / 32767
        rms = np.sqrt(np.mean((pcm / 32767) ** 2))
        assert .60 < peak < .74 and rms > .02
        if stereo:
            assert len(pcm) == 24 * RATE and np.max(np.abs(pcm[0] - pcm[-1])) < 110
        else:
            assert np.max(np.abs(pcm[[0, -1]])) <= 1
        print(f"{name}: {len(pcm)/RATE:.2f}s, {20*np.log10(peak):.2f} dBFS peak")


if __name__ == "__main__":
    if "--check" in sys.argv:
        check()
        raise SystemExit()
    ROOT.mkdir(exist_ok=True)
    score()
    for row in [
        ("Capture", [62, 69, 74], .115, "bell"), ("Lost", [67, 63, 55], .13, "bell"),
        ("Assault", [50, 57, 62, 69], .165, "bell"), ("Defend", [58, 51, 58, 51], .18, "drum"),
        ("Victory", [62, 65, 69, 74, 77], .21, "bell"), ("Defeat", [65, 60, 57, 50], .24, "bell"),
        ("Break", [73, 78, 85], .075, "bell"),
        ("Regroup", [57, 64], .145, "horn"), ("RaidCall", [55, 55, 62], .128, "horn"),
    ]:
        cue(*row)
    t = np.arange(int(RATE * .96)) / RATE
    rng = np.random.default_rng(6193)
    noise = rng.normal(0, 1, len(t))
    air = np.convolve(noise, np.hanning(23) / 11, mode="same")
    wind = (air + .11 * np.sin(TAU * (160 * t + 240 * t**2))) * np.sin(np.pi * t / .96) ** 1.8
    save("SFX_Arena_WindLift", wind, .71)
    warden("Rise", 2.45, [(0, 44, 10, .29), (.34, 48, 16, .45), (.71, 52, 24, .60), (1.12, 65, 37, .94)])
    warden("Quake", 1.60, [(0, 47, 74, 1), (.13, 57, 53, .57), (.32, 40, 13, .35)])
    warden("Fall", 2.68, [(0, 79, 53, .62), (.30, 61, 48, .70), (.62, 43, 90, 1),
                         (1.04, 52, 39, .46), (1.43, 45, 28, .26)])
    check()
