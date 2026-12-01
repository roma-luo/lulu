"""A contact sheet of a video: one frame every N seconds (to look a clip or a trailer through without playing it).

  C:/Users/romal/anaconda3/python.exe Tools/film/video_sheet.py <video> <out.jpg> [--every 1.0] [--cols 8] [--width 320] [--at 12.3,12.5,...]

--at: these times (s) instead of a regular grid (to look at the frames round a cut). Each cell is labelled with its time.
Also prints the mean brightness of each sampled frame (0..255), so a black frame shows up as a number.
"""
import os
import subprocess
import sys

import numpy as np
from PIL import Image, ImageDraw

FFMPEG = "C:/Users/romal/anaconda3/Library/bin/ffmpeg.exe"
FFPROBE = "C:/Users/romal/anaconda3/Library/bin/ffprobe.exe"


def duration(v):
    r = subprocess.run([FFPROBE, "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", v], capture_output=True, text=True)
    return float(r.stdout.strip())


def frame(v, t, w):
    h = w * 9 // 16
    r = subprocess.run([FFMPEG, "-loglevel", "error", "-ss", f"{t:.3f}", "-i", v, "-frames:v", "1", "-vf", f"scale={w}:{h}",
                        "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True)
    if len(r.stdout) != w * h * 3:
        return None
    return Image.frombytes("RGB", (w, h), r.stdout)


def main():
    a = sys.argv[1:]
    v, out = a[0], a[1]
    every = float(a[a.index("--every") + 1]) if "--every" in a else 1.0
    cols = int(a[a.index("--cols") + 1]) if "--cols" in a else 8
    w = int(a[a.index("--width") + 1]) if "--width" in a else 320
    dur = duration(v)
    if "--at" in a:
        times = [float(x) for x in a[a.index("--at") + 1].split(",")]
    else:
        times = [i * every for i in range(int(dur / every) + 1) if i * every < dur - 0.02]
    h = w * 9 // 16
    rows = (len(times) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * w, rows * (h + 16)), (16, 16, 16))
    d = ImageDraw.Draw(sheet)
    lum = []
    for k, t in enumerate(times):
        im = frame(v, t, w)
        x, y = (k % cols) * w, (k // cols) * (h + 16)
        if im is not None:
            sheet.paste(im, (x, y))
            lum.append(float(np.asarray(im.convert("L")).mean()))
        else:
            lum.append(-1)
        d.text((x + 4, y + h + 2), f"{t:.2f}s", fill=(220, 220, 220))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    sheet.save(out, quality=88)
    print(f"{os.path.basename(v)}: {dur:.2f} s, {len(times)} frames -> {out}")
    print("brightness:", " ".join(f"{x:.0f}" for x in lum))


if __name__ == "__main__":
    main()
