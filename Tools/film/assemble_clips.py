"""Turns the clips a -film run recorded (folders of frames, Docs/FILM_TOOLS.md) into mp4 sources and clears the frames.

  C:/Users/romal/anaconda3/python.exe Tools/film/assemble_clips.py <film dir of the run> [--keep-frames] [--out <dir>]

Each <film dir>/<clip>/f_00000.jpg|png ... becomes <out>/<clip>.mp4 (default out: Logs/trailer_src; H.264 crf 14, the
clip's own fps from its clip.txt, no sound). When the mp4 has as many frames as the folder had, the frames are deleted
(only ever inside this project's Logs/; --keep-frames leaves them). Prints one line a clip.
"""
import glob
import os
import re
import subprocess
import sys

FFMPEG = "C:/Users/romal/anaconda3/Library/bin/ffmpeg.exe"
FFPROBE = "C:/Users/romal/anaconda3/Library/bin/ffprobe.exe"
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LOGS = os.path.join(ROOT, "Logs")


def frames_in(mp4):
    r = subprocess.run([FFPROBE, "-v", "error", "-select_streams", "v:0", "-count_packets", "-show_entries",
                        "stream=nb_read_packets", "-of", "csv=p=0", mp4], capture_output=True, text=True)
    try:
        return int(r.stdout.strip())
    except ValueError:
        return -1


def main():
    a = sys.argv[1:]
    film = os.path.abspath(a[0])
    out = os.path.abspath(a[a.index("--out") + 1]) if "--out" in a else os.path.join(LOGS, "trailer_src")
    keep = "--keep-frames" in a
    os.makedirs(out, exist_ok=True)
    for d in sorted(glob.glob(os.path.join(film, "*"))):
        if not os.path.isdir(d):
            continue
        fr = sorted(glob.glob(os.path.join(d, "f_*.jpg"))) or sorted(glob.glob(os.path.join(d, "f_*.png")))
        if not fr:
            continue
        ext = os.path.splitext(fr[0])[1]
        fps = 30
        ct = os.path.join(d, "clip.txt")
        if os.path.exists(ct):
            m = re.search(r"fps\D+(\d+)", open(ct, encoding="utf-8", errors="ignore").read())
            if m:
                fps = int(m.group(1))
        name = os.path.basename(d)
        mp4 = os.path.join(out, name + ".mp4")
        subprocess.run([FFMPEG, "-y", "-loglevel", "error", "-framerate", str(fps), "-i", os.path.join(d, "f_%05d" + ext),
                        "-c:v", "libx264", "-preset", "slow", "-crf", "14", "-pix_fmt", "yuv420p", "-r", str(fps), mp4])
        n = frames_in(mp4)
        ok = n == len(fr)
        note = ""
        if ok and not keep:
            if os.path.commonpath([os.path.abspath(d), LOGS]) == LOGS:
                for f in fr:
                    os.remove(f)
                note = ", frames cleared"
            else:
                note = ", frames kept (not under Logs)"
        print(f"{name}: {len(fr)} frames at {fps} fps -> {mp4} ({n} frames, {os.path.getsize(mp4) / 1e6:.1f} MB){note}{'' if ok else '  MISMATCH: frames kept'}")


if __name__ == "__main__":
    main()
