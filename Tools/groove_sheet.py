"""Lays one Sound Garden element's groove frames (GrooveShots: <id>_<before|wake|after>_<NNN>.png) out as one contact sheet:
one band per run (before, wake, after), its name at the left, its frames in time order, `--per` of them picked evenly
(the first and last always in). The wake run gets `--wake-rows` rows (it is the long one).

Needs Pillow, which the python on PATH does not have here: run it with
    C:/Users/romal/anaconda3/python.exe Tools/groove_sheet.py ...
(no pip install).

Usage:
  groove_sheet.py <folder> <element id> <out.jpg> [--per 8] [--wake-rows 2] [--width 300] [--diff] [--gain 6]
  groove_sheet.py <folder> <element id> <out.jpg> --compare <other run's folder> [--per 8] [--gain 6]
  groove_sheet.py <folder> <element id> <out.mp4> --clip [--compare <other folder>] [--crf 26] [--ffmpeg PATH]

--diff     under each row, a row of differences: |frame k - frame k+2| of the same run (k+2 in the run's own frames,
           not of the ones shown), x --gain. With the camera held still (-grooveshots-hold) it shows what moves.
--compare  the 'after' runs of the same element in two runs one above the other, each with its difference row; each is
           labelled before(Eva) / after(fluid) from its grooveshots.log ("fluid 0" / "fluid 1").
--clip     an mp4 (H.264, crf --crf) of the element's before + wake + after frames at their real pace (each frame shown for
           its run's 'every', read from grooveshots.log); with --compare the two runs side by side (each 960 wide as shot), the
           fluid one on the right. ffmpeg: --ffmpeg, else on PATH (here: C:/Users/romal/anaconda3/Library/bin/ffmpeg.exe).

Example:
  C:/Users/romal/anaconda3/python.exe Tools/groove_sheet.py "D:/.../Logs/run_20261130_groove4" s2_frog "D:/.../Logs/run_20261130_groove4/sheet_s2_frog.jpg" --diff
"""
import argparse
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile

try:
    from PIL import Image, ImageChops, ImageDraw
except ImportError:
    sys.exit("Pillow (PIL) is missing: run this with C:/Users/romal/anaconda3/python.exe Tools/groove_sheet.py ... (the python on PATH has no PIL; do not pip install)")

RUNS = ("before", "wake", "after")


def frames_of(folder, element, run):
    pat = re.compile(re.escape(element) + "_" + run + r"_(\d+)\.png$")
    return sorted((p for p in pathlib.Path(folder).iterdir() if pat.search(p.name)), key=lambda p: int(pat.search(p.name).group(1)))


def pick_idx(n_files, n):
    """indices of n frames evenly spread over n_files, first and last included."""
    if n <= 0 or n_files <= n:
        return list(range(n_files))
    if n == 1:
        return [0]
    return sorted({round(i * (n_files - 1) / (n - 1)) for i in range(n)})


def run_label(folder):
    log = pathlib.Path(folder) / "grooveshots.log"
    if log.is_file():
        head = log.read_text(encoding="utf-8", errors="replace")[:600]
        if "fluid 0" in head:
            return "before(Eva)"
        if "fluid 1" in head:
            return "after(fluid)"
    return pathlib.Path(folder).name


def run_every(folder, element, run, default=0.25):
    log = pathlib.Path(folder) / "grooveshots.log"
    if log.is_file():
        m = re.search(r"--- " + re.escape(element) + " " + run + r": \d+ frames every ([0-9.]+) s", log.read_text(encoding="utf-8", errors="replace"))
        if m:
            return float(m.group(1))
    return default


def thumb(path, w, h):
    with Image.open(path) as im:
        return im.convert("RGB").resize((w, h), Image.LANCZOS)


def diff_thumb(files, i, w, h, gain):
    """|frame i - frame i+2| x gain (black where nothing moves); None at the end of the run."""
    j = i + 2
    if j >= len(files):
        return None
    a, b = thumb(files[i], w, h), thumb(files[j], w, h)
    d = ImageChops.difference(a, b)
    return d.point(lambda v: min(255, int(v * gain)))


def band_rows(files, per, rows, diff):
    """rows of (frame index list) and whether each row is a picture row or its difference row."""
    idx = pick_idx(len(files), per * rows)
    out = []
    for r in range(0, len(idx), per):
        chunk = idx[r:r + per]
        out.append(("pic", chunk))
        if diff:
            out.append(("diff", chunk))
    return out or [("pic", [])]


def draw_sheet(bands, per, w, gain, out):
    """bands: list of (label, sublabel, files, rows) with rows from band_rows."""
    h = round(w * 9 / 16)
    label_w, cap = 110, 16
    n_rows = sum(len(rows) for _, _, _, rows in bands)
    sheet = Image.new("RGB", (label_w + per * w, n_rows * (h + cap)), (20, 20, 20))
    draw = ImageDraw.Draw(sheet)
    y = 0
    for label, sub, files, rows in bands:
        draw.text((6, y + 4), label, fill=(240, 220, 160))
        draw.text((6, y + 20), sub, fill=(170, 170, 170))
        for kind, chunk in rows:
            if kind == "diff":
                draw.text((6, y + 4), f"diff k,k+2 x{gain:g}", fill=(140, 200, 240))
            for c, i in enumerate(chunk):
                x = label_w + c * w
                im = thumb(files[i], w, h) if kind == "pic" else diff_thumb(files, i, w, h, gain)
                if im is not None:
                    sheet.paste(im, (x, y))
                name = files[i].stem.split("_")[-1]
                draw.text((x + 4, y + h + 1), (name if kind == "pic" else f"{name}-{int(name) + 2:03d}"), fill=(210, 210, 210))
            y += h + cap
    out = pathlib.Path(out)
    out.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out, quality=88)
    print(f"-> {out} ({sheet.width}x{sheet.height})")


def find_ffmpeg(given):
    if given:
        return given
    p = shutil.which("ffmpeg")
    if p:
        return p
    fallback = pathlib.Path("C:/Users/romal/anaconda3/Library/bin/ffmpeg.exe")
    return str(fallback) if fallback.is_file() else None


def concat_list(folder, element, path):
    """an ffmpeg concat list: every frame of before, wake, after, each for its run's 'every' seconds. Returns seconds."""
    lines, total, last = ["ffconcat version 1.0"], 0.0, None
    for run in RUNS:
        every = run_every(folder, element, run)
        for f in frames_of(folder, element, run):
            lines.append("file '" + f.resolve().as_posix().replace("'", "'\\''") + "'")
            lines.append(f"duration {every:.5f}")
            total += every
            last = f
    if last is None:
        return 0.0
    lines.append("file '" + last.resolve().as_posix().replace("'", "'\\''") + "'")       # (the concat demuxer's last duration)
    pathlib.Path(path).write_text("\n".join(lines) + "\n", encoding="utf-8")
    return total


def make_clip(a):
    ff = find_ffmpeg(a.ffmpeg)
    if not ff:
        print("no ffmpeg found (give --ffmpeg)")
        return 1
    tmp = pathlib.Path(tempfile.mkdtemp(prefix="groove_clip_"))
    try:
        main_list = tmp / "main.txt"
        secs = concat_list(a.folder, a.element, main_list)
        if secs <= 0:
            print(f"no frames of {a.element} in {a.folder}")
            return 1
        cmd = [ff, "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", str(main_list)]
        if a.compare:
            other_list = tmp / "other.txt"
            if concat_list(a.compare, a.element, other_list) <= 0:
                print(f"no frames of {a.element} in {a.compare}")
                return 1
            # the Eva (legacy) run on the left, the fluid one on the right
            left, right = (1, 0) if run_label(a.folder) == "after(fluid)" else (0, 1)
            cmd += ["-f", "concat", "-safe", "0", "-i", str(other_list),
                    "-filter_complex", f"[{left}:v]scale=960:-2,fps=24[l];[{right}:v]scale=960:-2,fps=24[r];[l][r]hstack=inputs=2:shortest=1,format=yuv420p[v]",
                    "-map", "[v]"]
        else:
            cmd += ["-vf", "scale=960:-2,fps=24,format=yuv420p"]
        cmd += ["-c:v", "libx264", "-crf", str(a.crf), "-preset", "medium", "-movflags", "+faststart", str(a.out)]
        pathlib.Path(a.out).parent.mkdir(parents=True, exist_ok=True)
        r = subprocess.run(cmd)
        if r.returncode != 0:
            print("ffmpeg failed")
            return 1
        print(f"{a.element}: {secs:.1f} s clip -> {a.out}")
        return 0
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("folder")
    ap.add_argument("element")
    ap.add_argument("out")
    ap.add_argument("--per", type=int, default=8, help="frames per row")
    ap.add_argument("--wake-rows", type=int, default=2, help="rows for the wake run")
    ap.add_argument("--width", type=int, default=300, help="width of one frame (px)")
    ap.add_argument("--diff", action="store_true", help="a difference row under each row")
    ap.add_argument("--gain", type=float, default=6.0, help="the difference rows' gain")
    ap.add_argument("--compare", default="", help="another run's folder: the two 'after' runs one above the other")
    ap.add_argument("--clip", action="store_true", help="an mp4 instead of a sheet")
    ap.add_argument("--crf", type=int, default=26)
    ap.add_argument("--ffmpeg", default="")
    a = ap.parse_args()

    if a.clip:
        return make_clip(a)

    if a.compare:
        bands = []
        runs = [(a.compare, run_label(a.compare)), (a.folder, run_label(a.folder))]
        runs.sort(key=lambda r: 0 if r[1] == "before(Eva)" else 1)
        for folder, label in runs:
            files = frames_of(folder, a.element, "after")
            if not files:
                print(f"no 'after' frames of {a.element} in {folder}")
                return 1
            bands.append((label, f"after, {len(files)} fr", files, band_rows(files, a.per, 1, True)))
        draw_sheet(bands, a.per, a.width, a.gain, a.out)
        return 0

    bands = []
    for run in RUNS:
        files = frames_of(a.folder, a.element, run)
        rows = a.wake_rows if run == "wake" else 1
        bands.append((run, f"{len(files)} frames", files, band_rows(files, a.per, rows, a.diff) if files else [("pic", [])]))
    if not any(files for _, _, files, _ in bands):
        print(f"no frames of {a.element} in {a.folder}")
        return 1
    draw_sheet(bands, a.per, a.width, a.gain, a.out)
    return 0


if __name__ == "__main__":
    sys.exit(main())
