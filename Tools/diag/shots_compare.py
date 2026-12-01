"""Before / after of two runs of continuous frames (-camshots, -lightshots ...): a side-by-side mp4, a strip of
frames, and for -camshots a plot of the turn rate and of how much the picture changes from frame to frame.

  C:/Users/romal/anaconda3/python.exe Tools/diag/shots_compare.py <old dir> <new dir> <prefix> <out base (abs, no ext)>
        [--fps 30] [--strip 6] [--csv] [--crop x0,y0,x1,y1] [--labels old,new]

<prefix>: pan, col, near, far, close, flies ... (frames <prefix>_0000.png ...). Writes <out>.mp4 (left old, right new),
<out>.jpg (two rows of --strip frames, evenly spaced) and with --csv <out>_plot.jpg from camshots.csv in both dirs.
Prints the mean absolute difference between consecutive frames (0..255) for both runs.
"""
import csv
import glob
import os
import subprocess
import sys

import numpy as np
from PIL import Image, ImageDraw

FFMPEG = "C:/Users/romal/anaconda3/Library/bin/ffmpeg.exe"


def frames(d, prefix):
    return sorted(glob.glob(os.path.join(d, prefix + "_[0-9]*.png")))


def diffs(files, crop):
    out, prev = [], None
    for f in files:
        im = Image.open(f).convert("L")
        if crop:
            im = im.crop(crop)
        a = np.asarray(im.resize((im.width // 2, im.height // 2)), dtype=np.float32)
        if prev is not None:
            out.append(float(np.abs(a - prev).mean()))
        prev = a
    return out


def main():
    a = sys.argv[1:]
    old, new, prefix, out = a[0], a[1], a[2], a[3]
    fps = int(a[a.index("--fps") + 1]) if "--fps" in a else 30
    nstrip = int(a[a.index("--strip") + 1]) if "--strip" in a else 6
    crop = tuple(int(v) for v in a[a.index("--crop") + 1].split(",")) if "--crop" in a else None
    labels = a[a.index("--labels") + 1].split(",") if "--labels" in a else ["before", "after"]
    fo, fn = frames(old, prefix), frames(new, prefix)
    n = min(len(fo), len(fn))
    print(f"{prefix}: {len(fo)} old, {len(fn)} new frames")
    if n == 0:
        return
    os.makedirs(os.path.dirname(out), exist_ok=True)

    # the strip
    idx = [int(round(i * (n - 1) / max(1, nstrip - 1))) for i in range(nstrip)]
    w, h = Image.open(fo[0]).size
    if crop:
        w, h = crop[2] - crop[0], crop[3] - crop[1]
    cw = 480
    ch = int(h * cw / w)
    sheet = Image.new("RGB", (cw * nstrip, ch * 2 + 44), (18, 18, 18))
    dr = ImageDraw.Draw(sheet)
    for r, (fs, lab) in enumerate(((fo, labels[0]), (fn, labels[1]))):
        for c, i in enumerate(idx):
            im = Image.open(fs[i]).convert("RGB")
            if crop:
                im = im.crop(crop)
            sheet.paste(im.resize((cw, ch), Image.LANCZOS), (c * cw, r * (ch + 22) + 22))
            dr.text((c * cw + 6, r * (ch + 22) + 4), f"{lab}  frame {i}", fill=(230, 230, 230))
    sheet.save(out + ".jpg", quality=90)

    # the clip
    vf = "[0:v][1:v]hstack=inputs=2"
    if crop:
        c = f"crop={crop[2]-crop[0]}:{crop[3]-crop[1]}:{crop[0]}:{crop[1]}"
        vf = f"[0:v]{c}[a];[1:v]{c}[b];[a][b]hstack=inputs=2"
    cmd = [FFMPEG, "-y", "-loglevel", "error", "-framerate", str(fps), "-i", os.path.join(old, prefix + "_%04d.png"),
           "-framerate", str(fps), "-i", os.path.join(new, prefix + "_%04d.png"), "-filter_complex", vf,
           "-frames:v", str(n), "-c:v", "libx264", "-crf", "24", "-pix_fmt", "yuv420p", out + ".mp4"]
    subprocess.run(cmd)

    do, dn = diffs(fo[:n], crop), diffs(fn[:n], crop)
    print(f"frame-to-frame change (0..255): {labels[0]} mean {np.mean(do):.2f} max {np.max(do):.2f}; {labels[1]} mean {np.mean(dn):.2f} max {np.max(dn):.2f}")

    if "--csv" in a:
        import matplotlib
        matplotlib.use("Agg")
        import matplotlib.pyplot as plt

        def col(d, name):
            rows = list(csv.DictReader(open(os.path.join(d, "camshots.csv"), encoding="utf-8")))
            rows = [r for r in rows if r.get("phase", "") != "" ]
            return [float(r[name]) for r in rows if name in r and r[name] != ""]
        fig, ax = plt.subplots(3, 1, figsize=(12, 9), sharex=False)
        for d, lab, colr in ((old, labels[0], "#c0504d"), (new, labels[1], "#2e75b6")):
            try:
                ax[0].plot(col(d, "turn_dps"), label=lab, color=colr, lw=1.2)
                ax[1].plot(col(d, "lulu_sx"), label=lab, color=colr, lw=1.2)
            except Exception as e:      # noqa
                print("csv:", e)
        ax[0].set_title("camera turn rate (deg/s) per frame: the same scripted mouse, with per-frame noise")
        ax[1].set_title("where Lulu is across the screen (0..1)")
        ax[2].plot(do, label=labels[0], color="#c0504d", lw=1.2)
        ax[2].plot(dn, label=labels[1], color="#2e75b6", lw=1.2)
        ax[2].set_title("how much the picture changes from one frame to the next (mean abs difference, 0..255)")
        for x in ax:
            x.legend(); x.grid(alpha=0.3)
        fig.tight_layout()
        fig.savefig(out + "_plot.jpg", dpi=90)
        to, tn = np.array(col(old, "turn_dps")), np.array(col(new, "turn_dps"))
        print(f"turn rate jerk (mean |change| per frame, deg/s): {labels[0]} {np.abs(np.diff(to)).mean():.1f}, {labels[1]} {np.abs(np.diff(tn)).mean():.1f}")


if __name__ == "__main__":
    main()
