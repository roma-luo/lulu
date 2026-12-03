"""One-off for the presentation deck: how the collected sounds join the music, from the lotus river's real stems.

Writes into Logs/deck_assets:
  20_tracks.png        the five stems as waveform tracks, each from the moment it comes in (transparent, for a dark slide)
  21_qr_itch.png       QR code of the itch page
  00_cover_updated.jpg the cover, under the Figma upload limit
and, with --video, 05_deliverable/deck/lulu_sound_layers_lotus_river.mp4: the same tracks with a playhead and the
stems really coming in one by one (the way MusicDirector fades them: squared curve, all started on the same tick).

  C:/Users/romal/anaconda3/python.exe Tools/diag/deck_sound.py [--video]
"""
import os
import subprocess
import sys

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
W12 = os.path.dirname(os.path.dirname(ROOT))
OUT = os.path.join(ROOT, "Logs", "deck_assets")
MUSIC = os.path.join(ROOT, "Assets", "Lulu", "Resources", "Music")
FFMPEG = "C:/Users/romal/anaconda3/Library/bin/ffmpeg.exe"

OFF = 20.0     # seconds into the stems where the excerpt starts
T = 50.0       # length of the excerpt
FADE = 4.0     # seconds a layer takes to come in
# stem, label, sub label, second it comes in, colour
TRACKS = [
    ("garden_amb_s2", "Ambience", "The place, before anything is collected", 0.0, "#8C96B8"),
    ("s2_fish", "Leaping Fish", "Sound 1 collected", 8.0, "#FF9A73"),
    ("s2_waves", "Lapping Water", "Sound 2 collected", 18.0, "#73CCFF"),
    ("s2_frog", "Frogs in the Lotus", "Sound 3 collected", 28.0, "#99F080"),
    ("garden_full_s2", "Full theme", "All three: the rest of the song arrives", 38.0, "#F4F0E8"),
]
NIGHT = "#131A38"
SR = 8000


def gain(t, a):
    return np.where(t < a, 0.0, np.minimum(1.0, (t - a) / FADE) ** 2)


def envelope(stem, bins):
    # -stream_loop: the ambience is shorter than the song and loops in the game too
    r = subprocess.run([FFMPEG, "-v", "error", "-stream_loop", "-1", "-ss", str(OFF), "-t", str(T), "-i", os.path.join(MUSIC, stem + ".ogg"),
                        "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"], capture_output=True)
    x = np.abs(np.frombuffer(r.stdout, dtype=np.float32))
    if len(x) < bins:
        raise SystemExit(f"{stem}: decoded only {len(x)} samples ({r.stderr.decode('utf-8', 'replace')[:200]})")
    n = len(x) // bins
    e = x[: n * bins].reshape(bins, n).max(axis=1)
    print(f"{stem}: {len(x) / SR:.1f} s decoded, peak {e.max():.3f}")
    return e


def draw(fig, w, h, x0, y0, tw, rh, gap, envs):
    """The tracks into fig (pixel layout w x h, tracks from x0,y0, each tw x rh)."""
    for i, ((stem, _, _, a, col), e) in enumerate(zip(TRACKS, envs)):
        y = y0 + i * (rh + gap)
        ax = fig.add_axes([x0 / w, 1 - (y + rh) / h, tw / w, rh / h])
        t = np.linspace(0, T, len(e))
        v = e * gain(t, a)
        ax.plot([0, T], [0, 0], color=col, lw=1.0, alpha=0.30)
        ax.fill_between(t, -v, v, color=col, lw=0)
        if a > 0:
            ax.plot([a, a], [-0.9, 0.9], color=col, lw=1.6, alpha=0.8, dashes=(2, 2))
            ax.plot([a], [0], "o", color=col, ms=9)
        ax.set_xlim(0, T)
        ax.set_ylim(-1, 1)
        ax.axis("off")


LIGHT = ["#9AA0AE", "#FF6C18", "#00AEEF", "#009868", "#161616"]  # the same layers, for a white slide


def draw_mix(envs):
    """23_tracks_mix.png, for a white slide: the five stems as thin rows, and under them the one song you hear,
    every layer stacked into it from the moment it comes in."""
    w, h, rh, gap, my, mh = 1400, 760, 64, 20, 470, 290
    fig = plt.figure(figsize=(w / 100, h / 100), dpi=200)
    t = np.linspace(0, T, len(envs[0]))
    vs = [e * gain(t, tr[3]) for e, tr in zip(envs, TRACKS)]
    for i, (v, col) in enumerate(zip(vs, LIGHT)):
        y = i * (rh + gap)
        ax = fig.add_axes([0, 1 - (y + rh) / h, 1, rh / h])
        ax.plot([0, T], [0, 0], color=col, lw=0.8, alpha=0.35)
        ax.fill_between(t, -v, v, color=col, lw=0)
        ax.set_xlim(0, T)
        ax.set_ylim(-1, 1)
        ax.axis("off")
    cum = np.cumsum(np.array(vs), axis=0)
    top = cum[-1].max()
    ax = fig.add_axes([0, 1 - (my + mh) / h, 1, mh / h])
    for i in range(len(vs) - 1, -1, -1):
        ax.fill_between(t, -cum[i] / top, cum[i] / top, color=LIGHT[i], lw=0)
    ax.set_xlim(0, T)
    ax.set_ylim(-1.02, 1.02)
    ax.axis("off")
    # each layer's moment, from its own row down into the song
    ov = fig.add_axes([0, 0, 1, 1])
    for i, tr in enumerate(TRACKS):
        if tr[3] > 0:
            y0 = i * (rh + gap) + rh / 2
            ov.plot([tr[3], tr[3]], [y0, my + mh], color=LIGHT[i], lw=1.4, dashes=(3, 3))
            ov.plot([tr[3]], [y0], "o", color=LIGHT[i], ms=8)
    ov.set_xlim(0, T)
    ov.set_ylim(h, 0)
    ov.axis("off")
    fig.savefig(os.path.join(OUT, "23_tracks_mix.png"), transparent=True)
    plt.close(fig)
    print("23_tracks_mix.png")


def main():
    os.makedirs(OUT, exist_ok=True)
    envs = []
    for stem, *_ in TRACKS:
        e = envelope(stem, 1400)
        envs.append(e / max(1e-6, np.percentile(e, 99.5)) * 0.92)
    for e in envs:
        np.clip(e, 0, 1, out=e)

    # the slide's picture: tracks only, 1400 x 700 slide pixels at 2x
    w, h, rh, gap = 1400, 700, 110, 37.5
    fig = plt.figure(figsize=(w / 100, h / 100), dpi=200)
    draw(fig, w, h, 0, 0, w, rh, gap, envs)
    fig.savefig(os.path.join(OUT, "20_tracks.png"), transparent=True)
    plt.close(fig)
    print("20_tracks.png")
    draw_mix(envs)

    import qrcode
    qr = qrcode.QRCode(box_size=24, border=2, error_correction=qrcode.constants.ERROR_CORRECT_M)
    qr.add_data("https://roma-luo.itch.io/lulu")
    qr.make(fit=True)
    qr.make_image(fill_color="#2B3350", back_color="white").save(os.path.join(OUT, "21_qr_itch.png"))
    print("21_qr_itch.png")

    im = Image.open(os.path.join(W12, "05_deliverable", "itch_promo", "lulu-cover-updated.jpg")).convert("RGB")
    k = 2560 / max(im.size)
    if k < 1:
        im = im.resize((round(im.size[0] * k), round(im.size[1] * k)), Image.LANCZOS)
    im.save(os.path.join(OUT, "00_cover_updated.jpg"), quality=92)
    print("00_cover_updated.jpg", im.size)

    if "--video" not in sys.argv:
        return
    # the video's frame: title, labels, tracks; the playhead is laid over by ffmpeg
    W, H, X0, Y0, TW = 1920, 1080, 470, 250, 1370
    fig = plt.figure(figsize=(W / 100, H / 100), dpi=100, facecolor=NIGHT)
    draw(fig, W, H, X0, Y0, TW, 110, 40, envs)
    fig.text(80 / W, 1 - 110 / H, "Lotus River: the sounds you collect become the music", color="#F4F0E8", fontsize=30, weight="bold")
    fig.text(80 / W, 1 - 160 / H, "The real stems from the game. Every layer is cut from one song, so they always fit.", color="#8C96B8", fontsize=17)
    for i, (_, name, sub, a, col) in enumerate(TRACKS):
        yc = Y0 + i * 150 + 55
        fig.text(80 / W, 1 - (yc - 6) / H, name, color=col, fontsize=22, weight="bold", va="center")
        fig.text(80 / W, 1 - (yc + 30) / H, sub, color="#8C96B8", fontsize=12.5, va="center")
    frame = os.path.join(OUT, "22_video_frame.png")
    fig.savefig(frame, facecolor=NIGHT)
    plt.close(fig)

    dst_dir = os.path.join(W12, "05_deliverable", "deck")
    os.makedirs(dst_dir, exist_ok=True)
    dst = os.path.join(dst_dir, "lulu_sound_layers_lotus_river.mp4")
    if os.path.exists(dst) and "--force" not in sys.argv:
        raise SystemExit("exists, not overwriting (--force to replace this script's own output): " + dst)
    cmd = [FFMPEG, "-y", "-v", "error", "-loop", "1", "-framerate", "30", "-t", str(T), "-i", frame,
           "-f", "lavfi", "-t", str(T), "-i", f"color=c=white:s=3x{5 * 150 - 20}:r=30"]
    parts = [f"[0:v][1:v]overlay=x='{X0}+{TW}*t/{T}':y={Y0 - 10}[v]"]
    for i, (stem, _, _, a, _) in enumerate(TRACKS):
        cmd += ["-stream_loop", "-1", "-ss", str(OFF), "-t", str(T), "-i", os.path.join(MUSIC, stem + ".ogg")]
        parts.append(f"[{i + 2}:a]volume='if(lt(t,{a}),0,pow(min(1,(t-{a})/{FADE}),2))*0.8':eval=frame[a{i}]")
    parts.append("".join(f"[a{i}]" for i in range(len(TRACKS))) + f"amix=inputs={len(TRACKS)}:normalize=0,alimiter=limit=0.95,"
                 f"afade=t=out:st={T - 2}:d=2[a]")
    cmd += ["-filter_complex", ";".join(parts), "-map", "[v]", "-map", "[a]", "-c:v", "libx264", "-pix_fmt", "yuv420p",
            "-crf", "20", "-c:a", "aac", "-b:a", "192k", "-t", str(T), dst]
    r = subprocess.run(cmd, capture_output=True)
    print("video:", dst, f"{os.path.getsize(dst) / 1e6:.1f} MB" if r.returncode == 0 and os.path.exists(dst) else
          "FAILED " + r.stderr.decode("utf-8", "replace")[:600])


if __name__ == "__main__":
    main()
