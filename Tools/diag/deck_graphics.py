"""One-off for the presentation deck: the flat, riso-style picture tiles (few shapes, few inks, checker and dot screens).

Writes g_*.png and g_sheet.png into Logs/deck_assets, at twice the size they have on the slide.

  C:/Users/romal/anaconda3/python.exe Tools/diag/deck_graphics.py
"""
import math
import os

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Logs", "deck_assets")
K = 4  # drawn at 4x, saved at 2x
C = dict(cy=(0, 174, 239), gr=(0, 152, 104), pu=(126, 82, 214), og=(255, 108, 24), oc=(178, 138, 62), bk=(22, 22, 22),
         wh=(255, 255, 255))


class Tile:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.im = Image.new("RGB", (w * K, h * K), C["wh"])
        self.d = ImageDraw.Draw(self.im)

    def rect(self, x, y, w, h, c):
        self.d.rectangle([x * K, y * K, (x + w) * K - 1, (y + h) * K - 1], fill=C[c])

    def rrect(self, x, y, w, h, r, c):
        self.d.rounded_rectangle([x * K, y * K, (x + w) * K - 1, (y + h) * K - 1], radius=r * K, fill=C[c])

    def circ(self, cx, cy, r, c):
        self.d.ellipse([(cx - r) * K, (cy - r) * K, (cx + r) * K, (cy + r) * K], fill=C[c])

    def poly(self, pts, c):
        self.d.polygon([(x * K, y * K) for x, y in pts], fill=C[c])

    def checker(self, x, y, w, h, cell, c):
        for j in range(round(h / cell)):
            for i in range(round(w / cell)):
                if (i + j) % 2 == 0:
                    self.rect(x + i * cell, y + j * cell, cell, cell, c)

    def dots(self, x, y, w, h, pitch, r, c):
        lay = Image.new("RGB", self.im.size, C["wh"])
        m = Image.new("L", self.im.size, 0)
        d = ImageDraw.Draw(m)
        j = 0
        yy = y
        while yy < y + h + pitch:
            xx = x + (pitch / 2 if j % 2 else 0)
            while xx < x + w + pitch:
                d.ellipse([(xx - r) * K, (yy - r) * K, (xx + r) * K, (yy + r) * K], fill=255)
                xx += pitch
            yy += pitch * 0.5
            j += 1
        box = (x * K, y * K, (x + w) * K, (y + h) * K)
        lay.paste(C[c], box)
        self.im.paste(lay.crop(box), box, m.crop(box))

    def star(self, cx, cy, r, n, inner, c):
        pts = []
        for i in range(n * 2):
            a = math.pi * i / n - math.pi / 2
            rr = r if i % 2 == 0 else r * inner
            pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
        self.poly(pts, c)

    def mouse(self, cx, cy, w, h, button, c):
        """A white mouse; button 'L' or 'R' filled with c."""
        x, y = cx - w / 2, cy - h / 2
        self.rrect(x, y, w, h, w / 2, "wh")
        lay = Image.new("RGB", self.im.size, C["wh"])
        m = Image.new("L", self.im.size, 0)
        ImageDraw.Draw(m).rounded_rectangle([x * K, y * K, (x + w) * K - 1, (y + h) * K - 1], radius=w / 2 * K, fill=255)
        lay.paste(C[c], (0, 0, lay.size[0], lay.size[1]))
        bx = (int((x if button == "L" else cx + 5) * K), int(y * K), int((cx - 5 if button == "L" else x + w) * K), int((y + h * 0.42) * K))
        self.im.paste(lay.crop(bx), bx, m.crop(bx))

    def save(self, name):
        im = self.im.resize((self.w * 2, self.h * 2), Image.LANCZOS)
        im.save(os.path.join(OUT, name + ".png"))
        return name, im


def robot():
    t = Tile(480, 640)
    t.dots(0, 0, 480, 470, 11, 3.4, "bk")
    t.rect(74, 210, 22, 70, "bk")
    t.rect(384, 210, 22, 70, "bk")
    t.rrect(96, 130, 288, 230, 70, "wh")
    for cx in (182, 298):
        t.circ(cx, 245, 50, "og")
        t.circ(cx, 245, 22, "bk")
    t.rect(0, 470, 480, 170, "bk")
    for i in range(3):
        cx = 80 + i * 160
        t.poly([(cx - 80, 470), (cx, 555), (cx - 80, 640)], "og")
        t.poly([(cx + 80, 470), (cx, 555), (cx + 80, 640)], "og")
    return t.save("g_robot")


def shift_feel():
    t = Tile(520, 300)
    t.checker(0, 0, 260, 300, 20, "pu")
    t.rect(260, 0, 260, 300, "gr")
    for dx, dy in ((0, -44), (44, 0), (0, 44), (-44, 0)):
        t.circ(390 + dx, 150 + dy, 46, "wh")
    t.circ(390, 150, 30, "wh")
    return t.save("g_shift_feel")


def shift_light():
    t = Tile(520, 300)
    t.rect(0, 0, 260, 300, "oc")
    t.star(130, 150, 92, 16, 0.55, "wh")
    t.rect(260, 0, 260, 300, "bk")
    t.circ(390, 150, 70, "wh")
    t.circ(420, 128, 62, "bk")
    for x, y, r in ((300, 60, 16), (470, 240, 20), (310, 250, 11)):
        t.star(x, y, r, 4, 0.32, "og")
    return t.save("g_shift_light")


def shift_music():
    t = Tile(520, 300)
    t.dots(0, 0, 260, 300, 12, 2.6, "bk")
    t.rect(30, 145, 200, 10, "bk")
    t.rect(260, 0, 260, 300, "og")
    for i, hh in enumerate((60, 150, 230, 120, 190, 90, 210, 70)):
        t.rect(279 + i * 29, 150 - hh / 2, 16, hh, "bk")
    return t.save("g_shift_music")


def play_light():
    t = Tile(360, 360)
    t.rect(0, 0, 360, 300, "bk")
    t.circ(180, 150, 92, "og")
    t.star(180, 150, 64, 4, 0.30, "wh")
    t.checker(0, 300, 360, 60, 20, "og")
    return t.save("g_play_light")


def play_listen():
    t = Tile(360, 360)
    t.rect(0, 0, 360, 300, "cy")
    t.mouse(180, 150, 130, 210, "R", "bk")
    t.checker(0, 300, 360, 60, 20, "cy")
    return t.save("g_play_listen")


def play_tap():
    t = Tile(360, 360)
    t.rect(0, 0, 360, 300, "gr")
    t.mouse(180, 150, 130, 210, "L", "bk")
    t.checker(0, 300, 360, 60, 20, "gr")
    return t.save("g_play_tap")


def main():
    os.makedirs(OUT, exist_ok=True)
    tiles = [f() for f in (robot, shift_feel, shift_light, shift_music, play_light, play_listen, play_tap)]
    sheet = Image.new("RGB", (2200, 1400), (235, 235, 235))
    x = y = 40
    row = 0
    for name, im in tiles:
        im = im.resize((im.size[0] // 2, im.size[1] // 2), Image.LANCZOS)
        if x + im.size[0] > 2160:
            x, y, row = 40, y + row + 40, 0
        sheet.paste(im, (x, y))
        x += im.size[0] + 40
        row = max(row, im.size[1])
        print(name, im.size)
    sheet.save(os.path.join(OUT, "g_sheet.png"))


if __name__ == "__main__":
    main()
