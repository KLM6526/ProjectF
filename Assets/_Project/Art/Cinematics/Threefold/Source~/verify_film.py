"""Decode the delivered raid film and publish its contact sheet and media report."""
import argparse
from fractions import Fraction
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess

import numpy as np
from PIL import Image, ImageDraw, ImageFont


FRAMES = (33, 89, 153, 205, 265, 326, 405, 450, 575, 737, 747, 859)
DRAWN_FRAMES = (104, 210, 309, 362, 420, 528, 593, 654, 750, 804, 876, 945,
                1018, 1125, 1152, 1211, 1265, 1332, 1391, 1432, 1463, 1474, 1599, 1686, 1760)
ROOT = Path(__file__).resolve().parents[6]


def check_film(movie, ffmpeg, target, fps):
    drawn = fps == 60
    sample_frames = DRAWN_FRAMES if drawn else FRAMES
    def decode(*arguments):
        run = subprocess.run([str(ffmpeg), "-hide_banner", "-nostdin", "-xerror",
                              "-i", str(movie), *arguments], capture_output=True)
        if run.returncode:
            raise RuntimeError(run.stderr.decode(errors="replace"))
        return run

    metadata = decode("-map", "0:v:0", "-map", "0:a:0", "-progress", "pipe:1",
                      "-nostats", "-f", "null", "-")
    input_metadata = metadata.stderr.decode(errors="replace").split("Stream mapping:")[0]
    streams = re.findall(r"^\s*Stream #0:\d+.*$", input_metadata, re.MULTILINE)
    video, = (s.strip() for s in streams if "Video:" in s)
    audio, = (s.strip() for s in streams if "Audio:" in s)
    duration = re.search(r"Duration: (\d+):(\d+):([\d.]+)", input_metadata).groups()
    seconds = 3600*int(duration[0]) + 60*int(duration[1]) + float(duration[2])
    count = int(re.findall(r"(?m)^frame=(\d+)", metadata.stdout.decode())[-1])
    if (len(streams) != 2 or count != fps*30 or abs(seconds - 30) > 0.08
            or not all(s in video for s in ("h264", "1920x1080", f"{fps} fps"))
            or not all(s in audio for s in ("aac", "44100 Hz", "stereo"))):
        raise ValueError(f"Unexpected delivery specifications: {count} frames, {seconds}s, {streams}")

    # Preserve the source stream's clock through decoding, including possible VFR gaps.
    hash_run = decode("-v", "error", "-map", "0:v:0", "-fps_mode", "passthrough",
                      "-enc_time_base", "demux", "-f", "framehash", "-hash", "md5", "pipe:1")
    hashes = hash_run.stdout.decode("ascii")
    unit = Fraction(re.search(r"(?m)^#tb 0:\s*(\d+/\d+)", hashes)[1])
    rows = [[cell.strip() for cell in line.split(",")] for line in hashes.splitlines()
            if line and line[0].isdigit()]
    pts = [int(row[2]) for row in rows]
    step = Fraction(1, fps)/unit
    nonuniform = [i for i in range(1, len(pts)) if pts[i]-pts[i-1] != step]
    identical = [i for i in range(1, len(rows)) if rows[i][5] == rows[i-1][5]]
    duration_outliers = [i for i, row in enumerate(rows) if int(row[3]) != step]
    if len(pts) != count or pts[0] != 0 or nonuniform or duration_outliers:
        raise ValueError(f"Nonuniform presentation clock: {len(pts)} frames, start {pts[0]}, "
                         f"{len(nonuniform)} timestamp gaps, {len(duration_outliers)} duration outliers")

    pcm = np.frombuffer(decode("-v", "error", "-map", "0:a:0", "-f", "f32le",
                               "pipe:1").stdout, dtype="<f4").reshape(-1, 2)
    rms = np.sqrt(np.mean(pcm.astype(np.float64)**2, axis=0))
    if not np.isfinite(rms).all() or np.any(rms < .0001) or abs(len(pcm)/44100 - 30) > .08:
        raise ValueError(f"Silent, invalid or truncated PCM: {rms}, {len(pcm)} stereo samples")

    whole = decode("-v", "error", "-map", "0:v:0", "-vf", "scale=96:54",
                   "-pix_fmt", "rgb24", "-f", "rawvideo", "pipe:1").stdout
    rgb = np.frombuffer(whole, dtype=np.uint8).reshape(count, 54, 96, 3)
    luma = (rgb.astype(np.uint16) @ np.array([54, 183, 19], dtype=np.uint16)) >> 8
    levels = luma.mean((1, 2))
    spatial_contrast = luma.std((1, 2))
    blank = np.flatnonzero((levels < 2) | (levels > 251) | (spatial_contrast < 1.5)).tolist()
    change = np.abs(np.diff(luma.astype(np.int16), axis=0)).mean((1, 2))
    maximum = rgb.max(axis=-1)
    saturation = ((maximum-rgb.min(axis=-1)) / np.maximum(maximum, 1)).mean(axis=(1, 2))

    width, height, caption, columns = (384, 216, 24, 5) if drawn else (480, 270, 27, 4)
    select = "+".join(f"eq(n,{n})" for n in sample_frames)
    pixels = decode("-v", "error", "-map", "0:v:0", "-vf",
                    f"select='{select}',scale={width}:{height}", "-fps_mode", "passthrough",
                    "-pix_fmt", "rgb24", "-f", "rawvideo", "pipe:1").stdout
    frames = np.frombuffer(pixels, dtype=np.uint8).reshape(len(sample_frames), height, width, 3)
    sheet = Image.new("RGB", (width*columns, (height+caption)*((len(frames)+columns-1)//columns)), "#151e26")
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("consola.ttf", size=15)
    except OSError:
        font = ImageFont.load_default()
    for i, (frame, pixels) in enumerate(zip(sample_frames, frames)):
        x, y = width*(i % columns), (height+caption)*(i // columns)
        sheet.paste(Image.fromarray(pixels), (x, y))
        draw.text((x+12, y+height+3), f"{frame/fps:05.2f} s", font=font, fill="#d7c9ad")

    target.mkdir(exist_ok=True, parents=True)
    contact = target / "threefold-contact.jpg"
    sheet.save(contact, quality=92, subsampling=0)
    with movie.open("rb") as source:
        digest = hashlib.file_digest(source, "sha256").hexdigest()
    report = {
        "file": movie.name, "size_bytes": movie.stat().st_size,
        "sha256": digest,
        "duration_seconds": seconds, "decoded_video_frames": count, "fps": fps,
        "video_timebase": str(unit), "first_pts": pts[0], "last_pts": pts[-1],
        "pts_step": int(step), "nonuniform_pts_indices": nonuniform,
        "frame_duration_outliers": duration_outliers,
        "adjacent_identical_decoded_frames": identical,
        "unique_decoded_frames": len({row[5] for row in rows}),
        "video_stream": video, "audio_stream": audio, "decoded_stereo_samples": len(pcm),
        "audio_rms_per_channel": [round(v, 5) for v in rms],
        "audio_peak": round(float(np.abs(pcm).max()), 5),
        "frame_mean_luma_8bit_range": [round(float(levels.min()), 2), round(float(levels.max()), 2)],
        "blank_frame_indices": blank, "min_frame_spatial_luma_std": round(float(spatial_contrast.min()), 2),
        "adjacent_frame_mean_absolute_luma_change": round(float(change.mean()), 4),
        "largest_cut_frames": sorted((np.argsort(change)[-12:]+1).tolist()),
        "frame_average_saturation_range": [round(float(saturation.min()), 3), round(float(saturation.max()), 3)],
        "average_saturation": round(float(saturation.mean()), 3),
        "contact_sheet": contact.name, "contact_sheet_source_frames": sample_frames,
    }
    (target / "threefold-media.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(report, indent=2))
    if blank or identical:
        raise ValueError(f"Found {len(blank)} blank frames and {len(identical)} identical adjacent frame pairs. "
                         "The frame indices are in the media report.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("movie", nargs="?", type=Path,
                        default=ROOT/"Builds/Cinematics/ProjectF_Threefold_2D_60fps.mp4")
    parser.add_argument("--fps", type=int, choices=(30, 60), default=60)
    parser.add_argument("--ffmpeg", type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    ffmpeg = (args.ffmpeg or shutil.which("ffmpeg")
              or next((ROOT/"Library/FilmTools/imageio_ffmpeg/binaries").glob("ffmpeg*.exe"), None))
    if not ffmpeg:
        parser.error("Provide the path to the FFmpeg executable with --ffmpeg.")
    check_film(args.movie, ffmpeg, args.output or args.movie.parent/("Review2D" if args.fps==60 else "Review"), args.fps)
