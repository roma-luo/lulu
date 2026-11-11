"""Pulls still frames out of a video so they can be looked at: one every N seconds, plus contact sheets.

    python Tools/video_frames.py <video> <out folder> [--every 2.0] [--width 960] [--cols 5] [--per-sheet 20]

Reads the video only. Writes frame_<seconds>.jpg and sheet_<n>.jpg (each cell labelled with its time) into the out
folder. Needs OpenCV (cv2) or imageio with ffmpeg in the Python that runs it; says so if neither is there.
"""
import argparse
import pathlib
import sys


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("video")
    ap.add_argument("out")
    ap.add_argument("--every", type=float, default=2.0)
    ap.add_argument("--width", type=int, default=960)
    ap.add_argument("--cols", type=int, default=5)
    ap.add_argument("--per-sheet", type=int, default=20)
    ap.add_argument("--start", type=float, default=0.0)
    ap.add_argument("--end", type=float, default=1e9)
    a = ap.parse_args()
    out = pathlib.Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    try:
        import cv2
    except ImportError:
        print("no cv2 in this Python")
        return 2
    from PIL import Image, ImageDraw
    cap = cv2.VideoCapture(a.video)
    fps = cap.get(cv2.CAP_PROP_FPS) or 30.0
    n = int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
    w, h = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH)), int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
    dur = n / fps
    print(f"{a.video}: {w}x{h}, {fps:.2f} fps, {n} frames, {dur:.1f} s")
    frames = []
    t = a.start
    while t < min(dur, a.end):
        cap.set(cv2.CAP_PROP_POS_MSEC, t * 1000.0)
        ok, img = cap.read()
        if not ok:
            break
        img = cv2.cvtColor(img, cv2.COLOR_BGR2RGB)
        im = Image.fromarray(img)
        im = im.resize((a.width, int(a.width * h / w)), Image.LANCZOS)
        name = out / f"frame_{t:07.1f}.jpg"
        im.save(name, quality=88)
        frames.append((t, im))
        t += a.every
    print(f"{len(frames)} frames written to {out}")
    cw = 480
    ch = int(cw * h / w)
    for s in range(0, len(frames), a.per_sheet):
        part = frames[s:s + a.per_sheet]
        rows = (len(part) + a.cols - 1) // a.cols
        sheet = Image.new("RGB", (a.cols * cw, rows * ch), (20, 20, 20))
        d = ImageDraw.Draw(sheet)
        for k, (ts, im) in enumerate(part):
            x, y = (k % a.cols) * cw, (k // a.cols) * ch
            sheet.paste(im.resize((cw, ch), Image.LANCZOS), (x, y))
            d.rectangle((x, y, x + 62, y + 16), fill=(0, 0, 0))
            d.text((x + 4, y + 2), f"{int(ts // 60)}:{ts % 60:04.1f}", fill=(255, 255, 255))
        p = out / f"sheet_{s // a.per_sheet:02d}.jpg"
        sheet.save(p, quality=85)
        print("sheet", p)
    return 0


if __name__ == "__main__":
    sys.exit(main())
