"""One-off for the presentation deck: stills out of the recorded gameplay clips (05_deliverable/itch_video/src).

  C:/Users/romal/anaconda3/python.exe Tools/diag/deck_frames.py sheet <clip> [seconds between frames]
      -> Logs/deck_assets/frames_<clip>_sheet.jpg, 5 columns, to pick a moment from
  C:/Users/romal/anaconda3/python.exe Tools/diag/deck_frames.py grab <clip> <second> <name>
      -> Logs/deck_assets/<name>.jpg, 1920 wide
"""
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
W12 = os.path.dirname(os.path.dirname(ROOT))
SRC = os.path.join(W12, "05_deliverable", "itch_video", "src")
OUT = os.path.join(ROOT, "Logs", "deck_assets")
FFMPEG = "C:/Users/romal/anaconda3/Library/bin/ffmpeg.exe"


def main():
    mode, clip = sys.argv[1], sys.argv[2]
    src = os.path.join(SRC, clip + ".mp4")
    os.makedirs(OUT, exist_ok=True)
    if mode == "sheet":
        step = float(sys.argv[3]) if len(sys.argv) > 3 else 1.0
        dst = os.path.join(OUT, f"frames_{clip}_sheet.jpg")
        # this ffmpeg has no drawtext: frame n (row by row, from 0) is at about n * step seconds
        vf = f"fps=1/{step},scale=400:-1,tile=5x8"
        cmd = [FFMPEG, "-y", "-v", "error", "-i", src, "-vf", vf, "-frames:v", "1", "-q:v", "3", dst]
    else:
        dst = os.path.join(OUT, sys.argv[4] + ".jpg")
        cmd = [FFMPEG, "-y", "-v", "error", "-ss", sys.argv[3], "-i", src, "-vf", "scale=1920:-1", "-frames:v", "1", "-q:v", "2", dst]
    r = subprocess.run(cmd, capture_output=True)
    print(dst if r.returncode == 0 else "FAILED " + r.stderr.decode("utf-8", "replace")[:500])


if __name__ == "__main__":
    main()
