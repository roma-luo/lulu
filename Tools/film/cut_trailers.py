"""Cuts the trailers from the recorded clips (Tools/film/trailers.json): dissolves between shots, a fade in from black,
the title card LULU at the end, a fade out. H.264, 1920x1080, 30 fps, no sound.

  C:/Users/romal/anaconda3/python.exe Tools/film/cut_trailers.py <sources dir> <out dir> [--only v1] [--overwrite]

<sources dir>: the folder of the clips' mp4s (Logs/trailer_src, or the deliverable's src/). Writes
<out dir>/<name>_silent.mp4 for each version (an existing file is left alone unless --overwrite), a sheet of one frame a
second to <out dir>/check/<name>_sheet.jpg, and the sources each version used to <out dir>/src/ (copied, never overwritten).
The title card is drawn with the game's own font (Assets/Lulu/Resources/Fonts/Quicksand.ttf).
"""
import json
import os
import shutil
import subprocess
import sys

from PIL import Image, ImageDraw, ImageFont

FFMPEG = "C:/Users/romal/anaconda3/Library/bin/ffmpeg.exe"
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
FONT = os.path.join(ROOT, "Assets", "Lulu", "Resources", "Fonts", "Quicksand.ttf")
W, H, FPS = 1920, 1080, 30


def title_card(path):
    im = Image.new("RGB", (W, H), (0, 0, 0))
    d = ImageDraw.Draw(im)
    f = ImageFont.truetype(FONT, 150)
    letters, gap = "LULU", 46
    widths = [d.textbbox((0, 0), c, font=f)[2] for c in letters]
    total = sum(widths) + gap * (len(letters) - 1)
    x = (W - total) // 2
    for c, w in zip(letters, widths):
        d.text((x, H // 2 - 95), c, font=f, fill=(244, 240, 232))
        x += w + gap
    im.save(path)


def main():
    a = sys.argv[1:]
    src, out = os.path.abspath(a[0]), os.path.abspath(a[1])
    only = a[a.index("--only") + 1] if "--only" in a else None
    overwrite = "--overwrite" in a
    cfg = json.load(open(os.path.join(HERE, "trailers.json"), encoding="utf-8"))
    X, fin, fout, tsec = cfg["cross"], cfg["fadeIn"], cfg["fadeOut"], cfg["titleSeconds"]
    os.makedirs(os.path.join(out, "check"), exist_ok=True)
    os.makedirs(os.path.join(out, "src"), exist_ok=True)
    card = os.path.join(out, "check", "title_card.png")
    title_card(card)
    for v in cfg["versions"]:
        if only and only not in v["name"]:
            continue
        dst = os.path.join(out, v["name"] + "_silent.mp4")
        if os.path.exists(dst) and not overwrite:
            print("exists, left alone:", dst)
            continue
        shots = v["shots"]
        cmd = [FFMPEG, "-y", "-loglevel", "error"]
        for s in shots:
            cmd += ["-ss", f"{s['start']:.3f}", "-t", f"{s['dur']:.3f}", "-i", os.path.join(src, s["src"] + ".mp4")]
        cmd += ["-loop", "1", "-t", f"{tsec:.3f}", "-framerate", str(FPS), "-i", card]
        n = len(shots) + 1
        durs = [s["dur"] for s in shots] + [tsec]
        fc = []
        for i in range(n):
            fc.append(f"[{i}:v]fps={FPS},scale={W}:{H},setsar=1,format=yuv420p,setpts=PTS-STARTPTS[v{i}]")
        cur, t = "v0", durs[0]
        for i in range(1, n):
            off = t - X
            fc.append(f"[{cur}][v{i}]xfade=transition=fade:duration={X}:offset={off:.3f}[x{i}]")
            cur, t = f"x{i}", off + durs[i]
        total = t
        fc.append(f"[{cur}]fade=t=in:st=0:d={fin},fade=t=out:st={total - fout:.3f}:d={fout}[o]")
        cmd += ["-filter_complex", ";".join(fc), "-map", "[o]", "-an", "-c:v", "libx264", "-preset", "slow", "-crf", "17",
                "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-r", str(FPS), dst]
        r = subprocess.run(cmd)
        print(f"{v['name']}: {total:.1f} s, {len(shots)} shots -> {dst} ({os.path.getsize(dst) / 1e6:.1f} MB)" if r.returncode == 0 else f"{v['name']}: ffmpeg failed")
        cuts, tt = [], 0.0
        for i, dd in enumerate(durs[:-1]):
            tt += dd - X
            cuts.append(round(tt + X / 2, 2))
        print("  dissolves centred at (s):", ", ".join(f"{c:.2f}" for c in cuts))
        subprocess.run([sys.executable, os.path.join(HERE, "video_sheet.py"), dst, os.path.join(out, "check", v["name"] + "_sheet.jpg"),
                        "--every", "1", "--cols", "10", "--width", "256"])
        for s in shots:
            keep = os.path.join(out, "src", s["src"] + ".mp4")
            if not os.path.exists(keep):
                shutil.copyfile(os.path.join(src, s["src"] + ".mp4"), keep)


if __name__ == "__main__":
    main()
