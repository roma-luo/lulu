"""一次性排查：两帧的差分。用法：frame_diff.py <a.png> <b.png> <out.jpg> [gain]
输出：左 a、中 b、右 |a-b|×gain；并打印平均差和最大差、差最大的区域。"""
import sys
from PIL import Image, ImageChops

a = Image.open(sys.argv[1]).convert("RGB")
b = Image.open(sys.argv[2]).convert("RGB")
gain = float(sys.argv[4]) if len(sys.argv) > 4 else 8.0
d = ImageChops.difference(a, b)
g = d.convert("L")
hist = g.histogram()
n = a.width * a.height
mean = sum(i * c for i, c in enumerate(hist)) / n
mx = max(i for i, c in enumerate(hist) if c)
over4 = sum(hist[5:]) / n
print("mean %.3f max %d share>4: %.4f" % (mean, mx, over4))
# 3x3 分区的平均差
for ry in range(3):
    row = []
    for rx in range(3):
        box = (rx * a.width // 3, ry * a.height // 3, (rx + 1) * a.width // 3, (ry + 1) * a.height // 3)
        h = g.crop(box).histogram()
        m = sum(i * c for i, c in enumerate(h)) / max(1, sum(h))
        row.append("%.2f" % m)
    print(" ".join(row))
amp = d.point(lambda v: min(255, int(v * gain)))
out = Image.new("RGB", (a.width * 3, a.height))
out.paste(a, (0, 0))
out.paste(b, (a.width, 0))
out.paste(amp, (a.width * 2, 0))
out.save(sys.argv[3], quality=88)
