"""One-off (no PIL on this machine): cut boxes out of PNGs and lay them side by side, enlarged nearest-neighbour.

    python Tools/diag/png_crop.py <out.png> --box x0,y0,x1,y1 [--box ...] [--rel] [--zoom 3] <a.png> [<b.png> ...]

Pure standard library (zlib): 8-bit RGB / RGBA, non-interlaced PNGs only. Boxes in pixels of each picture, or with
--rel as fractions 0..1 (the same box on pictures of different sizes; each crop then scaled to the first's width).
Rows = pictures, columns = boxes.
"""
import argparse
import struct
import zlib


def read_png(path):
    with open(path, "rb") as f:
        data = f.read()
    assert data[:8] == b"\x89PNG\r\n\x1a\n", path
    pos = 8
    idat = b""
    w = h = ct = 0
    while pos < len(data):
        ln, typ = struct.unpack(">I4s", data[pos:pos + 8])
        chunk = data[pos + 8:pos + 8 + ln]
        pos += 12 + ln
        if typ == b"IHDR":
            w, h, bd, ct, _, _, il = struct.unpack(">IIBBBBB", chunk)
            assert bd == 8 and ct in (2, 6) and il == 0, (path, bd, ct, il)
        elif typ == b"IDAT":
            idat += chunk
        elif typ == b"IEND":
            break
    bpp = 3 if ct == 2 else 4
    raw = zlib.decompress(idat)
    stride = w * bpp
    rows = []
    prev = bytearray(stride)
    i = 0
    for _ in range(h):
        ft = raw[i]
        line = bytearray(raw[i + 1:i + 1 + stride])
        i += 1 + stride
        if ft == 1:
            for x in range(bpp, stride):
                line[x] = (line[x] + line[x - bpp]) & 255
        elif ft == 2:
            for x in range(stride):
                line[x] = (line[x] + prev[x]) & 255
        elif ft == 3:
            for x in range(stride):
                a = line[x - bpp] if x >= bpp else 0
                line[x] = (line[x] + ((a + prev[x]) >> 1)) & 255
        elif ft == 4:
            for x in range(stride):
                a = line[x - bpp] if x >= bpp else 0
                b = prev[x]
                c = prev[x - bpp] if x >= bpp else 0
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                pr = a if (pa <= pb and pa <= pc) else (b if pb <= pc else c)
                line[x] = (line[x] + pr) & 255
        rows.append(bytes(line[j * bpp:j * bpp + 3]) for j in range(w))
        rows[-1] = [bytes(line[j * bpp:j * bpp + 3]) for j in range(w)]
        prev = line
    return w, h, rows


def write_png(path, w, h, rows):
    raw = b"".join(b"\x00" + b"".join(r) for r in rows)

    def chunk(t, d):
        c = struct.pack(">I", len(d)) + t + d
        return c + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))


ap = argparse.ArgumentParser()
ap.add_argument("out")
ap.add_argument("images", nargs="+")
ap.add_argument("--box", action="append", required=True)
ap.add_argument("--zoom", type=float, default=3.0)
ap.add_argument("--rel", action="store_true")
a = ap.parse_args()
boxes = [tuple(float(v) for v in b.split(",")) for b in a.box]
tiles = []      # per image: list of (w, h, rows)
outw = None
for path in a.images:
    W, H, px = read_png(path)
    row_tiles = []
    for bi, b in enumerate(boxes):
        if a.rel:
            x0, y0, x1, y1 = int(b[0] * W), int(b[1] * H), int(b[2] * W), int(b[3] * H)
        else:
            x0, y0, x1, y1 = (int(v) for v in b)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, W), min(y1, H)
        cw, ch = x1 - x0, y1 - y0
        tw = int(round(cw * a.zoom))
        if a.rel:
            if outw is None:
                outw = {}
            tw = outw.setdefault(bi, tw)
        th = int(round(ch * tw / cw))
        out = []
        for yy in range(th):
            sy = y0 + min(int(yy * ch / th), ch - 1)
            src = px[sy]
            out.append([src[x0 + min(int(xx * cw / tw), cw - 1)] for xx in range(tw)])
        row_tiles.append((tw, th, out))
    tiles.append(row_tiles)
gap = 4
colw = [max(t[i][0] for t in tiles) for i in range(len(boxes))]
rowh = [max(x[1] for x in t) for t in tiles]
TW = sum(colw) + gap * (len(boxes) + 1)
TH = sum(rowh) + gap * (len(tiles) + 1)
bg = bytes((30, 30, 30))
canvas = [[bg] * TW for _ in range(TH)]
y = gap
for ri, t in enumerate(tiles):
    x = gap
    for ci, (tw, th, out) in enumerate(t):
        for yy in range(th):
            canvas[y + yy][x:x + tw] = out[yy]
        x += colw[ci] + gap
    y += rowh[ri] + gap
write_png(a.out, TW, TH, canvas)
print("[png_crop] wrote", a.out, TW, TH)
