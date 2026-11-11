"""Pulls still frames out of a video with Blender's sequencer (Blender carries its own ffmpeg; this Python has no cv2).

    bash Tools/cli/blender.sh --python Tools/blender/video_frames.py -- --video <file> --out <absolute folder> [--every 2.0] [--width 960] [--start 0] [--end 0]

Reads the video only. Writes f_<frame number>.jpg into the out folder, one every `--every` seconds, and prints the
video's size, frame rate and length. Use an absolute --out (Blender resolves relative paths its own way).
"""
import argparse
import sys

import bpy


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--video", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--every", type=float, default=2.0)
    ap.add_argument("--width", type=int, default=960)
    ap.add_argument("--start", type=float, default=0.0)
    ap.add_argument("--end", type=float, default=0.0)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.sequence_editor_create()
    seqs = scene.sequence_editor
    strips = seqs.strips if hasattr(seqs, "strips") else seqs.sequences
    strip = strips.new_movie("ref", a.video, channel=1, frame_start=1)
    el = strip.elements[0]
    w, h = el.orig_width, el.orig_height
    fps = strip.fps if hasattr(strip, "fps") else 30.0
    n = strip.frame_final_duration
    print(f"[video] {w}x{h}, {fps:.3f} fps, {n} frames, {n / fps:.1f} s")
    scene.render.fps = max(1, round(fps))
    scene.render.fps_base = scene.render.fps / fps
    scene.render.resolution_x = a.width
    scene.render.resolution_y = int(a.width * h / w / 2) * 2
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "JPEG"
    scene.render.image_settings.quality = 88
    scene.view_settings.view_transform = "Standard"
    scene.render.use_sequencer = True
    step = max(1, round(a.every * fps))
    first = 1 + round(a.start * fps)
    last = n if a.end <= 0 else min(n, round(a.end * fps))
    count = 0
    for f in range(first, last + 1, step):
        scene.frame_set(f)
        scene.render.filepath = f"{a.out}/f_{f:06d}.jpg"
        bpy.ops.render.render(write_still=True)
        count += 1
    print(f"[video] wrote {count} frames, one every {step} frames ({step / fps:.2f} s), to {a.out}")


if __name__ == "__main__":
    main()
