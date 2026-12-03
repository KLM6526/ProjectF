"""Build Phase 1 audio from preserved CC0 sources; python build_audio.py --check validates only.

Requires NumPy; Ogg decoding uses the existing Unity Vorbis library on Windows.
No runtime game code or additional installed packages are required.
"""
from pathlib import Path
import ctypes
import hashlib
import json
import os
import sys
import tempfile
import wave
import zipfile

import numpy as np

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / "Source~"
RATE = 48000
FILES = {}


def read_wave(path):
    with wave.open(str(path), "rb") as wav:
        assert wav.getsampwidth() == 2, "Expected 16-bit PCM source"
        return np.frombuffer(wav.readframes(wav.getnframes()), "<i2").reshape(-1, wav.getnchannels()).astype(float) / 32768, wav.getframerate()


def resample(x, count):
    """Fourier resampling; preserves the periodic BGM seam and sample duration."""
    if len(x) == count:
        return x.copy()
    spectrum = np.fft.rfft(x, axis=0)
    if len(x) % 2 == 0 and count > len(x):
        spectrum[-1] *= 0.5
    elif count % 2 == 0 and count < len(x):
        spectrum[count // 2] *= 2
    return np.fft.irfft(spectrum, n=count, axis=0) * count / len(x)


def decode_ogg(pack, filename):
    dll_paths = sorted(Path("C:/Program Files/Unity/Hub/Editor").glob("*/Editor/Data/Tools/FSBTool/x64/libvorbisfile64.dll"))
    assert dll_paths, "Install Unity Editor, or provide the same Vorbis decoder in this path"
    with os.add_dll_directory(str(dll_paths[-1].parent)):
        lib = ctypes.CDLL(str(dll_paths[-1]))
    lib.ov_fopen.argtypes = [ctypes.c_char_p, ctypes.c_void_p]
    lib.ov_fopen.restype = ctypes.c_int
    lib.ov_info.argtypes = [ctypes.c_void_p, ctypes.c_int]
    lib.ov_info.restype = ctypes.POINTER(ctypes.c_int32)
    lib.ov_read.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.POINTER(ctypes.c_int)]
    lib.ov_read.restype = ctypes.c_long
    lib.ov_clear.argtypes = [ctypes.c_void_p]
    lib.ov_clear.restype = ctypes.c_int
    with zipfile.ZipFile(SOURCE / f"kenney_{pack}.zip") as archive:
        data = archive.read(f"Audio/{filename}.ogg")
    fd, name = tempfile.mkstemp(suffix=".ogg", dir=SOURCE)
    try:
        with os.fdopen(fd, "wb") as tmp:
            tmp.write(data)
        # The bundled Windows x64 decoder's opaque state is < 2 KiB; use an
        # aligned 64 KiB arena to avoid importing its internal struct layout.
        state = (ctypes.c_int64 * 8192)()
        assert lib.ov_fopen(os.fsencode(name), state) == 0, filename
        try:
            info = lib.ov_info(state, -1)
            channels, rate = int(info[1]), int(info[2])
            assert channels in (1, 2) and rate in (22050, 44100, 48000)
            chunks, buf, section = [], ctypes.create_string_buffer(8192), ctypes.c_int()
            while True:
                size = lib.ov_read(state, buf, len(buf), 0, 2, 1, ctypes.byref(section))
                assert size >= 0 and section.value == 0, "Invalid or chained Vorbis source"
                if size == 0:
                    break
                chunks.append(buf.raw[:size])
            signal = np.frombuffer(b"".join(chunks), "<i2").reshape(-1, channels).mean(axis=1) / 32768
        finally:
            lib.ov_clear(state)
    finally:
        Path(name).unlink(missing_ok=True)
    active = np.flatnonzero(abs(signal) > 0.002)
    if len(active):
        signal = signal[max(0, active[0] - int(rate * 0.001)):min(len(signal), active[-1] + int(rate * 0.018))]
    signal = resample(signal, round(len(signal) * RATE / rate))
    return signal / max(abs(signal).max(), 1e-8)


def pitch(signal, speed):
    return resample(signal, round(len(signal) / speed))


def tone(seconds, start, end, decay=5):
    t = np.arange(round(seconds * RATE)) / RATE
    phase = 2 * np.pi * (start * t + (end - start) * t * t / (2 * seconds))
    return np.sin(phase) * np.exp(-decay * t / seconds) * np.minimum(t / 0.003, 1)


def mix(seconds, layers):
    signal = np.zeros(round(seconds * RATE))
    for clip, offset, gain in layers:
        at = round(offset * RATE)
        length = min(len(clip), len(signal) - at)
        signal[at:at + length] += gain * clip[:length]
    return signal


def save(name, signal, sources, treatment, peak=0.83, loop=False):
    signal = np.asarray(signal)
    signal -= signal.mean(axis=0)
    if not loop:
        signal[:96] *= np.linspace(0, 1, 96)
        signal[-960:] *= np.linspace(1, 0, 960)
    signal *= peak / max(abs(signal).max(), 1e-8)
    pcm = np.rint(signal * 32767).astype("<i2")
    with wave.open(str(ROOT / f"{name}.wav"), "wb") as wav:
        wav.setnchannels(1 if signal.ndim == 1 else signal.shape[1])
        wav.setsampwidth(2)
        wav.setframerate(RATE)
        wav.writeframes(pcm.tobytes())
    FILES[f"{name}.wav"] = {"sources": sources, "treatment": treatment, "seconds": round(len(signal) / RATE, 6), "license": "CC0 source; project DSP edits" if sources else "Original project DSP; no third-party samples", "commercial_use": True}


def build():
    impact = lambda name: decode_ogg("impact-sounds", name)
    rpg = lambda name: decode_ogg("rpg-audio", name)
    for idx in range(3):
        knife_name = ["knifeSlice", "knifeSlice2", "knifeSlice"][idx]
        knife = rpg(knife_name)
        light = pitch(knife, [1.18, 1.32, 1.08][idx])
        save(f"SFX_Swing_Light_{idx+1:02}", mix(.24, [(light, 0, 1)]), [f"RPG Audio/Audio/{knife_name}.ogg"], "Trim, speed variation; quick gauntlet swish", peak=.67)
        cloth_name = f"cloth{idx+1}"
        save(f"SFX_Swing_Heavy_{idx+1:02}", mix(.40, [(pitch(knife, .72 + idx * .07), 0, .8), (pitch(rpg(cloth_name), 1.2), .015, .3)]), [f"RPG Audio/Audio/{knife_name}.ogg", f"RPG Audio/Audio/{cloth_name}.ogg"], "Lower pitch and cloth layer; finisher swing", peak=.75)
        punch, mine = f"impactPunch_medium_{idx:03}", f"impactMining_{idx:03}"
        save(f"SFX_Hit_Light_{idx+1:02}", mix(.32, [(impact(punch), 0, 1), (impact(mine), .006, .30)]), [f"Impact Sounds/Audio/{punch}.ogg", f"Impact Sounds/Audio/{mine}.ogg"], "Punch plus short stone attack; zero playback pre-roll")
        heavy = f"impactPunch_heavy_{idx:03}"
        save(f"SFX_Hit_Heavy_{idx+1:02}", mix(.52, [(impact(heavy), 0, 1), (pitch(impact(mine), .8), .008, .55), (tone(.3, 100 + idx * 8, 46), 0, .28)]), [f"Impact Sounds/Audio/{heavy}.ogg", f"Impact Sounds/Audio/{mine}.ogg"], "Heavy punch and stone layers plus synthesized low impact", peak=.88)
    for idx in range(2):
        cloth, knife = f"cloth{idx+3}", ["knifeSlice", "knifeSlice2"][idx]
        save(f"SFX_Dash_{idx+1:02}", mix(.26, [(pitch(rpg(cloth), 1.4), 0, .55), (pitch(rpg(knife), 1.4), .008, .7)]), [f"RPG Audio/Audio/{cloth}.ogg", f"RPG Audio/Audio/{knife}.ogg"], "Fast layered air/cloth swish; 0.2-second dash cue", peak=.65)
    save("SFX_PerfectDodge_01", mix(.48, [(tone(.40, 1050, 1720, 6), 0, .45), (tone(.30, 1580, 2360, 6), .018, .28), (tone(.18, 620, 880, 7), 0, .17)]), [], "Synthesized rising bright chime; distinct success cue", peak=.70)
    bell = "impactBell_heavy_001"
    save("SFX_Boss_Telegraph_01", mix(.72, [(pitch(impact(bell), .72), 0, .60), (tone(.56, 340, 425, 2.6), 0, .25), (tone(.40, 680, 850, 4), .08, .12)]), [f"Impact Sounds/Audio/{bell}.ogg"], "Bell plus synthesized rising warning; replay once at telegraph start", peak=.72)
    for idx in range(2):
        metal, mine = f"impactMetal_heavy_{idx+1:03}", f"impactMining_{idx+2:03}"
        save(f"SFX_Boss_Slam_{idx+1:02}", mix(1.15, [(pitch(impact(metal), .56 + .04 * idx), 0, .72), (pitch(impact(mine), .68), .022, .55), (tone(.85, 74 + idx * 5, 28, 5), 0, .65), (pitch(impact(mine), .94), .14, .18)]), [f"Impact Sounds/Audio/{metal}.ogg", f"Impact Sounds/Audio/{mine}.ogg"], "Low stone/metal impact with sub drop and settling debris", peak=.89)
        save(f"SFX_Boss_Stomp_{idx+1:02}", mix(.78, [(pitch(impact(mine), .82), 0, .75), (pitch(impact(metal), .78), .005, .32), (tone(.55, 108 + idx * 5, 43), 0, .6)]), [f"Impact Sounds/Audio/{mine}.ogg", f"Impact Sounds/Audio/{metal}.ogg"], "Shorter, higher stone impact than Slam", peak=.85)
        chunks = []
        source_names = []
        for j, delay in enumerate([0, .042, .092, .167, .29, .46, .65]):
            part = f"impactMining_{(idx+j)%5:03}"
            chunks.append((pitch(impact(part), .7 + .1*j), delay, .70 * np.exp(-j * .24)))
            source_names.append(f"Impact Sounds/Audio/{part}.ogg")
        save(f"SFX_PartBreak_{idx+1:02}", mix(1.12, chunks + [(tone(.45, 82, 39), 0, .30)]), sorted(set(source_names)), "Staggered stone fragments plus synthesized low crack", peak=.88)
        hurt = f"impactSoft_heavy_{idx:03}"
        save(f"SFX_Player_Hurt_{idx+1:02}", mix(.38, [(impact(hurt), 0, .75), (tone(.24, 188 + idx*18, 74, 5), 0, .4)]), [f"Impact Sounds/Audio/{hurt}.ogg"], "Non-vocal hit confirmation: soft body impact plus falling tone; no character voice", peak=.76)
    bgm, sr = read_wave(SOURCE / "determined_pursuit_loop.wav")
    bgm = resample(bgm, round(len(bgm) * RATE / sr))
    # Keep the musical bar length. Repair only the tiny original endpoint
    # discontinuity with a 2 ms smooth correction, not a timing-altering crossfade.
    correction = bgm[-1] - bgm[0]
    bgm[-96:] -= np.linspace(0, 1, 96)[:, None] * correction
    save("BGM_Boss_Loop_01", bgm, ["Emma_MA/determined_pursuit_loop.wav"], "Original 108-second stereo loop, Fourier 44.1-to-48 kHz resample; 2 ms seam correction; peak -4.44 dBFS", peak=.60, loop=True)
    for pack in ("impact-sounds", "rpg-audio"):
        with zipfile.ZipFile(SOURCE / f"kenney_{pack}.zip") as archive:
            (SOURCE / f"kenney_{pack}_LICENSE.txt").write_bytes(archive.read("License.txt"))
    (ROOT / "audio_manifest.json").write_text(json.dumps(FILES, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def check():
    manifest = json.loads((ROOT / "audio_manifest.json").read_text(encoding="utf-8"))
    expected = {f"SFX_{prefix}_{i:02}.wav" for prefix, count in {"Swing_Light": 3, "Swing_Heavy": 3, "Hit_Light": 3, "Hit_Heavy": 3, "Dash": 2, "PerfectDodge": 1, "Boss_Telegraph": 1, "Boss_Slam": 2, "Boss_Stomp": 2, "PartBreak": 2, "Player_Hurt": 2}.items() for i in range(1, count + 1)} | {"BGM_Boss_Loop_01.wav"}
    assert set(manifest) == expected == {p.name for p in ROOT.glob("*.wav")}
    report = []
    for filename in sorted(expected):
        path = ROOT / filename
        audio, rate = read_wave(path)
        assert rate == RATE and np.isfinite(audio).all()
        assert abs(audio).max() < .95 and np.sqrt(np.mean(audio**2)) > .01
        is_bgm = filename.startswith("BGM_")
        assert audio.shape[1] == (2 if is_bgm else 1)
        assert len(audio) / rate == manifest[filename]["seconds"] or abs(len(audio)/rate-manifest[filename]["seconds"]) < 1e-6
        if is_bgm:
            assert 60 <= len(audio) / rate <= 120
            assert np.max(abs(audio[0] - audio[-1])) <= 1 / 32768
        else:
            assert np.max(abs(audio[0])) <= 1 / 32768 and np.max(abs(audio[-1])) <= 1 / 32768
        report.append({"file": filename, "sample_rate": rate, "channels": audio.shape[1], "duration_seconds": len(audio)/rate, "peak_dbfs": round(20*np.log10(abs(audio).max()), 3), "rms_dbfs": round(20*np.log10(np.sqrt(np.mean(audio**2))), 3), "sha256": hashlib.sha256(path.read_bytes()).hexdigest()})
    assert len(report) == 25
    (ROOT / "audio_validation.json").write_text(json.dumps({"status": "PASS", "files": report, "bgm_loop_seconds": 108, "audition": "Not auditioned in game; numerical format, signal, and seam checks only"}, indent=2) + "\n", encoding="utf-8")
    print("PASS: 25 WAV files; 48 kHz PCM16; 24 mono SFX; stereo BGM 108 s; no clipped samples; seamless endpoint")


if __name__ == "__main__":
    if "--check" not in sys.argv:
        build()
    check()
