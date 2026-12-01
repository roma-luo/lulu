"""The itch page's ten stills: copies the chosen 4K frames of a -film run to the deliverable folder under their final
names and makes the contact sheet. Never overwrites: an existing file is left alone and reported.

  C:/Users/romal/anaconda3/python.exe Tools/film/export_itch_photos.py <film dir of the stills run> <out dir> [--preview <dir>]

The choice is in Tools/film/itch_select.json: [["film name without .png", "final name without lulu_NN_ and .png"], ...] in order.
--preview: only writes 1600 px JPGs of the chosen frames there (to look at them before exporting), nothing to <out dir>.
The stills run: see Docs/FILM_TOOLS.md and Tools/film/stills_itch.json.
"""
import json
import os
import shutil
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    a = sys.argv[1:]
    src, out = os.path.abspath(a[0]), os.path.abspath(a[1])
    sel = json.load(open(os.path.join(HERE, "itch_select.json"), encoding="utf-8"))
    if "--preview" in a:
        pv = os.path.abspath(a[a.index("--preview") + 1])
        os.makedirs(pv, exist_ok=True)
        for i, (name, final) in enumerate(sel, 1):
            im = Image.open(os.path.join(src, name + ".png")).convert("RGB")
            print(name, im.size)
            im.resize((1600, 900), Image.LANCZOS).save(os.path.join(pv, f"{i:02d}_{final}.jpg"), quality=90)
        return
    os.makedirs(out, exist_ok=True)
    finals = []
    for i, (name, final) in enumerate(sel, 1):
        dst = os.path.join(out, f"lulu_{i:02d}_{final}.png")
        s = os.path.join(src, name + ".png")
        if os.path.exists(dst):
            print("exists, left alone:", dst)
        else:
            shutil.copyfile(s, dst)
            print("wrote", dst, Image.open(dst).size)
        finals.append(dst)
    cw, ch, cols = 768, 432, 5
    rows = (len(finals) + cols - 1) // cols
    sheet = Image.new("RGB", (cw * cols, (ch + 26) * rows), (16, 16, 16))
    d = ImageDraw.Draw(sheet)
    for k, f in enumerate(finals):
        x, y = (k % cols) * cw, (k // cols) * (ch + 26)
        sheet.paste(Image.open(f).convert("RGB").resize((cw, ch), Image.LANCZOS), (x, y))
        d.text((x + 6, y + ch + 6), os.path.basename(f), fill=(230, 230, 230))
    cs = os.path.join(out, "lulu_contact.jpg")
    if os.path.exists(cs):
        cs = os.path.join(out, "lulu_contact_new.jpg")
    sheet.save(cs, quality=90)
    print("contact", cs)


if __name__ == "__main__":
    main()
