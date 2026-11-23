"""The ending's night desert as a height field: pure Python (math + random only), no Blender.

    from desert_terrain import Desert
    d = Desert(cfg)          # cfg: a dict with the names below (scene_night_lake.py passes its LOOK block)
    z = d.height(x, y)       # metres; x sideways, y towards the lake, z up, the lake's water at z = 0

Used by scene_night_lake.py (the Blender scene) and desert_maps.py (top view and route profile, plain Python), and
meant to be ported to Unity as it is (see PORTING at the bottom).

height = GROUND_Z + over-dunes + (land in the lake's bowl and its hollow), where the land is

    floor  = trend + FLOOR_NOISE * fbm                         (the valley's bottom: flat, gently down to the lake)
    natural= trend + fbm + dunes + VALLEY_RISE                 (the open desert)
    land   = floor + (natural - floor) * k(d)                  k = 1 - exp(-(max(0, d - w(s)) / VALLEY_BANK)^2)

d = distance to the route (a spline from the start to the lake), w(s) = the valley floor's half width along it.
trend rises smoothly away from TREND_AT (TREND_DROP over ~TREND_R), so the walk goes slowly downhill.
fbm: 2D gradient noise, a few octaves, low frequency only. dunes: anisotropic gaussians (one side gentler).

2026-11-22, the big lake: the route ends at the water's edge and the lake (radius LAKE_R, a true circle) lies straight
ahead of its last leg. Round it, a basin is laid over the desert (basin()): the sand rises from the water to a rim of
dunes (RIM_*: 25 m on the arrival side, where the route crosses it and first sees the water; higher round the far side),
beyond the rim it gives way to the desert again; RING_DUNES stand on and behind the rim (one beyond another).
"""
import math
import random

CFG_KEYS = (
    "GROUND_Z", "TREND_DROP", "TREND_BEHIND", "TREND_R", "TREND_AT",
    "FBM_SEED", "FBM_SCALE", "FBM_AMP", "FBM_OCTAVES", "FBM_GAIN", "FBM_LACUNARITY",
    "DUNE_SEED", "DUNE_RINGS", "DUNE_ALIGN", "DUNE_ASYM", "DUNES_FIXED", "DUNES_OVER", "DUNE_BLEND_P",
    "DUNE_FRAME_ROUTE", "DUNE_CLEAR", "LAKE_VIEW",
    "VALLEY_DISH",
    "ROUTE", "ROUTE_STEP", "VALLEY_WIDTH", "VALLEY_BANK", "VALLEY_RISE", "FLOOR_NOISE",
    "LAKE_R", "LAKE_OFFSET", "LAKE_DEPTH", "SHORE_SLOPE",
    "RIM_H_NEAR", "RIM_H_FAR", "RIM_DIST_NEAR", "RIM_DIST_FAR", "RIM_TURN", "RIM_H_VAR", "RIM_DIST_VAR", "RIM_VAR_SEED",
    "RIM_POW", "RIM_ROUND", "RIM_BACK", "BASIN_UNDULATE", "RING_DUNES",
)


def sstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- noise (32-bit integer hash: port with uint math)
def ihash(ix, iy, seed):
    h = (ix * 374761393 + iy * 668265263 + seed * 1442695041) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return (h ^ (h >> 16)) & 0xFFFFFFFF


_GRAD = [(math.cos(2 * math.pi * i / 64.0), math.sin(2 * math.pi * i / 64.0)) for i in range(64)]


def perlin(x, y, seed):
    """2D gradient noise, about -1..1, smooth (quintic fade)."""
    ix, iy = math.floor(x), math.floor(y)
    fx, fy = x - ix, y - iy
    ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10)
    uy = fy * fy * fy * (fy * (fy * 6 - 15) + 10)
    g00 = _GRAD[ihash(ix, iy, seed) & 63]
    g10 = _GRAD[ihash(ix + 1, iy, seed) & 63]
    g01 = _GRAD[ihash(ix, iy + 1, seed) & 63]
    g11 = _GRAD[ihash(ix + 1, iy + 1, seed) & 63]
    n00 = g00[0] * fx + g00[1] * fy
    n10 = g10[0] * (fx - 1) + g10[1] * fy
    n01 = g01[0] * fx + g01[1] * (fy - 1)
    n11 = g11[0] * (fx - 1) + g11[1] * (fy - 1)
    a = n00 + (n10 - n00) * ux
    b = n01 + (n11 - n01) * ux
    return 1.41 * (a + (b - a) * uy)


# ---------------------------------------------------------------- route
def catmull_rom(pts, per_seg=40):
    """Uniform Catmull-Rom through the points (ends extended by reflection): a dense list of (x, y)."""
    P = [(2 * pts[0][0] - pts[1][0], 2 * pts[0][1] - pts[1][1])] + list(pts) + \
        [(2 * pts[-1][0] - pts[-2][0], 2 * pts[-1][1] - pts[-2][1])]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(per_seg):
            t = k / per_seg
            t2, t3 = t * t, t * t * t
            out.append(tuple(0.5 * (2 * p1[j] + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t2 +
                                    (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t3) for j in (0, 1)))
    out.append(tuple(pts[-1]))
    return out


def resample(dense, step):
    """Points every `step` metres along a polyline (the last one at its end), and the total length."""
    cum = [0.0]
    for a, b in zip(dense, dense[1:]):
        cum.append(cum[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    L = cum[-1]
    n = max(2, int(round(L / step)) + 1)
    out, j = [], 0
    for i in range(n):
        s = L * i / (n - 1)
        while j < len(cum) - 2 and cum[j + 1] < s:
            j += 1
        seg = max(1e-9, cum[j + 1] - cum[j])
        t = (s - cum[j]) / seg
        a, b = dense[j], dense[j + 1]
        out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out, L


def seg_dist(px, py, ax, ay, bx, by):
    """(distance from p to segment ab, t along it 0..1)."""
    dx, dy = bx - ax, by - ay
    ll = dx * dx + dy * dy
    t = 0.0 if ll <= 0 else max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / ll))
    qx, qy = ax + dx * t - px, ay + dy * t - py
    return math.sqrt(qx * qx + qy * qy), t


def keyed(keys, f):
    """Smooth interpolation through (fraction, value) keys."""
    if f <= keys[0][0]:
        return keys[0][1]
    for (f0, v0), (f1, v1) in zip(keys, keys[1:]):
        if f <= f1:
            return v0 + (v1 - v0) * sstep(f0, f1, f)
    return keys[-1][1]


# ---------------------------------------------------------------- the field
class Desert:
    RASTER = 2.0          # m, the cell of the precomputed distance-to-route raster (bilinear in between)
    W_SIGMA = 20.0        # m, how widely the valley width is averaged along the route (keeps it smooth in bends)

    def __init__(self, cfg):
        self.c = {k: cfg[k] for k in CFG_KEYS}
        c = self.c
        self.gz = c["GROUND_Z"]
        # route: spline through the control points, resampled every ROUTE_STEP metres
        self.route, self.length = resample(catmull_rom([tuple(p) for p in c["ROUTE"]]), c["ROUTE_STEP"])
        self.cum = [i * self.length / (len(self.route) - 1) for i in range(len(self.route))]
        self.wmax = max(v for _, v in c["VALLEY_WIDTH"]) * 0.5
        self.infl = self.wmax + 3.2 * c["VALLEY_BANK"]
        # the lake: the route ends at its water's edge; the lake lies straight ahead of the route's last leg (its middle
        # LAKE_R further on, moved sideways by LAKE_OFFSET). (ax, ay) = unit vector from the lake's middle back towards
        # the route's end: the "arrival" direction, angle 0 of the rim.
        (px, py), (qx, qy) = c["ROUTE"][-2], c["ROUTE"][-1]
        l = math.hypot(qx - px, qy - py) or 1.0
        fx, fy = (qx - px) / l, (qy - py) / l
        self.shore_pt = (qx, qy)
        off = max(-0.9 * c["LAKE_R"], min(0.9 * c["LAKE_R"], c["LAKE_OFFSET"]))
        ahead = math.sqrt(c["LAKE_R"] ** 2 - off * off)        # (so the route's end stays on the water's edge)
        self.lx = qx + fx * ahead + fy * off
        self.ly = qy + fy * ahead - fx * off
        ax, ay = qx - self.lx, qy - self.ly
        al = math.hypot(ax, ay) or 1.0
        self.ax, self.ay = ax / al, ay / al
        self.r_max = c["LAKE_R"] + max(c["RIM_DIST_NEAR"], c["RIM_DIST_FAR"]) + abs(c["RIM_DIST_VAR"]) + 3.5 * c["RIM_BACK"]
        self._build_raster()
        self._build_dunes()
        self._build_ring()

    # -- route helpers
    def point_at(self, s):
        """(x, y) on the route s metres from the start (s < 0: from the end)."""
        if s < 0:
            s += self.length
        s = max(0.0, min(self.length, s))
        f = s / self.length * (len(self.route) - 1)
        i = min(int(f), len(self.route) - 2)
        t = f - i
        a, b = self.route[i], self.route[i + 1]
        return a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t

    def heading_at(self, s, ahead=12.0):
        """Unit (dx, dy) of the route's direction at s, averaged over the next `ahead` metres."""
        if s < 0:
            s += self.length
        a = self.point_at(max(0.0, s - 2.0))
        b = self.point_at(min(self.length, s + ahead))
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy) or 1.0
        return dx / l, dy / l

    def half_width(self, s):
        return 0.5 * keyed(self.c["VALLEY_WIDTH"], s)          # (keys in metres from the start)

    def route_dist_exact(self, x, y, stride=1):
        best = (1e18, 0.0)
        R = self.route
        for i in range(0, len(R) - stride, stride):
            d, t = seg_dist(x, y, R[i][0], R[i][1], R[i + stride][0], R[i + stride][1])
            if d < best[0]:
                best = (d, self.cum[i] + t * (self.cum[i + stride] - self.cum[i]))
        return best

    def _build_raster(self):
        """Distance to the route and the (smoothly averaged) valley half width, on a RASTER grid round the route."""
        xs = [p[0] for p in self.route]
        ys = [p[1] for p in self.route]
        m = self.infl + 2 * self.RASTER
        self.rx0, self.ry0 = min(xs) - m, min(ys) - m
        self.nx = int((max(xs) + m - self.rx0) / self.RASTER) + 2
        self.ny = int((max(ys) + m - self.ry0) / self.RASTER) + 2
        N = self.nx * self.ny
        dmin = [1e9] * N
        sw = [0.0] * N
        swv = [0.0] * N
        stride = max(1, int(round(3.0 / self.c["ROUTE_STEP"])))       # ~3 m segments
        R, cum, cell = self.route, self.cum, self.RASTER
        reach = self.infl + cell
        sig2 = self.W_SIGMA * self.W_SIGMA
        for i in range(0, len(R) - 1, stride):
            j = min(i + stride, len(R) - 1)
            ax, ay = R[i]
            bx, by = R[j]
            hw = self.half_width(0.5 * (cum[i] + cum[j]))
            i0 = max(0, int((min(ax, bx) - reach - self.rx0) / cell))
            i1 = min(self.nx - 1, int((max(ax, bx) + reach - self.rx0) / cell) + 1)
            j0 = max(0, int((min(ay, by) - reach - self.ry0) / cell))
            j1 = min(self.ny - 1, int((max(ay, by) + reach - self.ry0) / cell) + 1)
            for jj in range(j0, j1 + 1):
                py = self.ry0 + jj * cell
                row = jj * self.nx
                for ii in range(i0, i1 + 1):
                    px = self.rx0 + ii * cell
                    d, _ = seg_dist(px, py, ax, ay, bx, by)
                    if d > reach:
                        continue
                    k = row + ii
                    if d < dmin[k]:
                        dmin[k] = d
                    w = math.exp(-d * d / sig2)
                    sw[k] += w
                    swv[k] += w * hw
        self.r_d = dmin
        self.r_w = [swv[k] / sw[k] if sw[k] > 1e-12 else self.wmax for k in range(N)]

    def route_lookup(self, x, y):
        """(distance to the route, valley half width there); (1e9, -) far from it."""
        fx = (x - self.rx0) / self.RASTER
        fy = (y - self.ry0) / self.RASTER
        ix, iy = int(math.floor(fx)), int(math.floor(fy))
        if ix < 0 or iy < 0 or ix >= self.nx - 1 or iy >= self.ny - 1:
            return 1e9, self.wmax
        tx, ty = fx - ix, fy - iy
        k = iy * self.nx + ix
        D, W = self.r_d, self.r_w
        d00, d10, d01, d11 = D[k], D[k + 1], D[k + self.nx], D[k + self.nx + 1]
        if max(d00, d10, d01, d11) > 1e8:
            return 1e9, self.wmax
        d = (d00 * (1 - tx) + d10 * tx) * (1 - ty) + (d01 * (1 - tx) + d11 * tx) * ty
        w = (W[k] * (1 - tx) + W[k + 1] * tx) * (1 - ty) + (W[k + self.nx] * (1 - tx) + W[k + self.nx + 1] * tx) * ty
        return d, w

    # -- dunes
    @staticmethod
    def _dune(d):
        x, y, h, a, b, rot, asym = d
        r = math.radians(rot)
        return [x, y, h, a, b * (1 + asym), b * max(0.05, 1 - asym), math.cos(r), math.sin(r)]

    def _build_dunes(self):
        c = self.c
        rnd = random.Random(c["DUNE_SEED"])
        dunes = [list(d) for d in c["DUNES_FIXED"]]
        # the scattered dunes are rolled against a fixed frame (the route and lake of 11-22's first desert), so that
        # moving the lake or lengthening the route does not re-roll every dune (the start and mid frames stay put)
        frame = resample(catmull_rom([tuple(p) for p in c["DUNE_FRAME_ROUTE"]]), c["ROUTE_STEP"])[0] \
            if c["DUNE_FRAME_ROUTE"] else self.route
        xs = [p[0] for p in frame]
        ys = [p[1] for p in frame]
        coarse = frame[::4]
        clear_x, clear_y, clear_r = c["DUNE_CLEAR"]
        for count, (d0, d1), (h0, h1), (a0, a1), (b0, b1) in c["DUNE_RINGS"]:
            made, tries = 0, 0
            while made < count and tries < count * 400:
                tries += 1
                x = rnd.uniform(min(xs) - d1, max(xs) + d1)
                y = rnd.uniform(min(ys) - d1, max(ys) + d1)
                dr = min(math.hypot(x - px, y - py) for px, py in coarse)
                if not (d0 <= dr <= d1):
                    continue
                if math.hypot(x - clear_x, y - clear_y) < clear_r:
                    continue
                u = rnd.random()
                rot = c["DUNE_ALIGN"][0] + rnd.uniform(-1, 1) * c["DUNE_ALIGN"][1]
                hh = h0 + (h1 - h0) * u
                lv = c["LAKE_VIEW"]
                if lv:
                    # keep the lake frame's horizon low: in front of the lake camera, no dune top above lv[3] deg
                    vx, vy, eye, max_el, half_fov = lv
                    dist = math.hypot(x - vx, y - vy)
                    az = math.degrees(math.atan2(x - vx, y - vy))
                    if abs(az) < half_fov:
                        base = self.trend(x, y) + c["VALLEY_RISE"] + 0.5 * c["FBM_AMP"]
                        hh = max(0.5, min(hh, eye + dist * math.tan(math.radians(max_el)) - base))
                dunes.append([x, y, hh, a0 + (a1 - a0) * rnd.random(), b0 + (b1 - b0) * rnd.random(),
                              rot, rnd.uniform(*c["DUNE_ASYM"])])
                made += 1
        self.dunes_raw = dunes
        self.dunes = [self._dune(d) for d in dunes]
        self.over = [self._dune(d) for d in c["DUNES_OVER"]]
        # bucket by reach so each point only looks at the dunes that can touch it
        self.dcell = 64.0
        self.dgrid = {}
        for k, d in enumerate(self.dunes):
            rr = 3.0 * max(d[3], d[4], d[5])
            for gx in range(int(math.floor((d[0] - rr) / self.dcell)), int(math.floor((d[0] + rr) / self.dcell)) + 1):
                for gy in range(int(math.floor((d[1] - rr) / self.dcell)), int(math.floor((d[1] + rr) / self.dcell)) + 1):
                    self.dgrid.setdefault((gx, gy), []).append(k)

    def _build_ring(self):
        """Big dunes standing on and behind the basin's rim (not in the arrival sector): RING_DUNES."""
        c = self.c
        rd = c["RING_DUNES"]
        self.ring = []
        if not rd:
            return
        rnd = random.Random(rd["seed"])
        base = math.atan2(self.ay, self.ax)
        for _ in range(rd["count"]):
            th = math.radians(rnd.uniform(rd["clear"], 360.0 - rd["clear"]))
            th = (th + math.pi) % (2.0 * math.pi) - math.pi
            rim = c["LAKE_R"] + self.rim_dist(th)
            r = rim + rnd.uniform(*rd["offset"])
            a = base + th
            x, y = self.lx + r * math.cos(a), self.ly + r * math.sin(a)
            # long axis roughly along the rim (tangent), give or take
            rot = math.degrees(a) + 90.0 + rnd.uniform(-25.0, 25.0)
            self.ring.append(self._dune([x, y, rnd.uniform(*rd["height"]), rnd.uniform(*rd["long"]),
                                         rnd.uniform(*rd["short"]), rot, rnd.uniform(*c["DUNE_ASYM"])]))

    @staticmethod
    def _dune_h(x, y, d):
        ux, uy = x - d[0], y - d[1]
        u = ux * d[6] + uy * d[7]                # along the long axis
        v = -ux * d[7] + uy * d[6]               # across: + side gentle (b * (1 + asym)), - side steeper
        bb = d[4] if v > 0 else d[5]
        q = (u / d[3]) ** 2 + (v / bb) ** 2
        return d[2] * math.exp(-q) if q < 9.0 else 0.0

    def dunes_at(self, x, y):
        ks = self.dgrid.get((int(math.floor(x / self.dcell)), int(math.floor(y / self.dcell))))
        if not ks:
            return 0.0
        D = self.dunes
        p = self.c["DUNE_BLEND_P"]
        if p == 1.0:
            return sum(self._dune_h(x, y, D[k]) for k in ks)
        s = sum(self._dune_h(x, y, D[k]) ** p for k in ks)
        return s ** (1.0 / p) if s > 0 else 0.0

    def over_at(self, x, y):
        return sum(self._dune_h(x, y, d) for d in self.over)

    # -- the parts
    def fbm(self, x, y):
        c = self.c
        f, a, tot, s = 1.0 / c["FBM_SCALE"], 1.0, 0.0, 0.0
        for o in range(int(c["FBM_OCTAVES"])):
            s += a * perlin(x * f + 17.3 * o, y * f - 9.1 * o, c["FBM_SEED"] + o)
            tot += a
            a *= c["FBM_GAIN"]
            f *= c["FBM_LACUNARITY"]
        return s / tot

    def trend(self, x, y):
        """The broad lie of the land: rising towards the start (TREND_DROP), falling away beyond TREND_AT
        (TREND_BEHIND, negative = down), both over ~TREND_R; the side is judged by direction from TREND_AT, softly.
        (TREND_AT is where the small lake was; the big lake's basin is laid over all this.)"""
        c = self.c
        dx, dy = x - c["TREND_AT"][0], y - c["TREND_AT"][1]
        r = math.hypot(dx, dy)
        if r < 1e-6:
            return 0.0
        g = 1.0 - math.exp(-(r / c["TREND_R"]) ** 2)
        front = sstep(-0.6, 0.6, -dy / r)          # 1 = towards the start (-y), 0 = beyond
        return g * (c["TREND_DROP"] * front + c["TREND_BEHIND"] * (1.0 - front))

    def lake_d(self, x, y):
        """Distance from the lake's middle as a share of its radius (< 1 is water: the edge is a true circle)."""
        return math.hypot(x - self.lx, y - self.ly) / self.c["LAKE_R"]

    def theta(self, x, y):
        """Angle (radians, -pi..pi) round the lake's middle from the arrival direction (0 = where the route comes in)."""
        dx, dy = x - self.lx, y - self.ly
        return math.atan2(dx * self.ay - dy * self.ax, dx * self.ax + dy * self.ay)

    def _rim_mix(self, th, near, far, var, seed):
        c = self.c
        a = abs(th) * 57.29578
        k = sstep(c["RIM_TURN"][0], c["RIM_TURN"][1], a)
        wob = perlin(1.7 * math.cos(th) + 5.0, 1.7 * math.sin(th) - 3.0, seed) * sstep(0.0, c["RIM_TURN"][0], a)
        return near + (far - near) * k + var * wob

    def rim_h(self, th):
        """The rim's height above the water at angle th (RIM_H_NEAR on the arrival side, RIM_H_FAR round the rest)."""
        c = self.c
        return max(2.0, self._rim_mix(th, c["RIM_H_NEAR"], c["RIM_H_FAR"], c["RIM_H_VAR"], c["RIM_VAR_SEED"]))

    def rim_dist(self, th):
        """How far the rim's crest stands back from the water's edge at angle th, m."""
        c = self.c
        return max(10.0, self._rim_mix(th, c["RIM_DIST_NEAR"], c["RIM_DIST_FAR"], c["RIM_DIST_VAR"], c["RIM_VAR_SEED"] + 7))

    def land(self, x, y):
        """The desert without the lake's basin and the over-dunes (relative to GROUND_Z)."""
        c = self.c
        tr = self.trend(x, y)
        f = c["FBM_AMP"] * self.fbm(x, y)
        d, w = self.route_lookup(x, y)
        floor = tr + c["FLOOR_NOISE"] * f + (c["VALLEY_DISH"] * (1.0 - math.exp(-(d / w) ** 2)) if d < 1e8 else c["VALLEY_DISH"])
        natural = tr + f + self.dunes_at(x, y) + c["VALLEY_RISE"]
        e = max(0.0, d - w) / c["VALLEY_BANK"]
        k = 1.0 - math.exp(-e * e) if e < 6 else 1.0
        return floor + (natural - floor) * k

    def basin(self, x, y):
        """(height of the lake's basin, its weight 0..1 over the desert). The water's edge is at r = LAKE_R exactly
        (crossing z 0 with slope SHORE_SLOPE, never tangent: a clean line); from it the sand rises to the rim's crest
        (RIM_H at RIM_DIST from the water), steepening towards the top (RIM_POW: a dune's slip face seen from below),
        the brink rounded by RIM_ROUND m; beyond the crest the basin gives way to the desert over RIM_BACK m."""
        c = self.c
        R = c["LAKE_R"]
        r = math.hypot(x - self.lx, y - self.ly)
        u = r - R
        s0 = c["SHORE_SLOPE"]
        if u <= 0.0:
            return -c["LAKE_DEPTH"] * (1.0 - math.exp(u * s0 / c["LAKE_DEPTH"])), 1.0
        th = self.theta(x, y)
        H, D = self.rim_h(th), self.rim_dist(th)
        a = min(0.9, s0 * D / H)
        p = c["RIM_POW"]
        t = u / D
        if t <= 1.0:
            z = H * (a * t + (1.0 - a) * t ** p)
        else:                                       # (the lake side carried on past the crest, for the rounding)
            z = H * (1.0 + (a + p * (1.0 - a)) * (t - 1.0))
        k = c["RIM_ROUND"]
        if k > 0:                                   # smooth minimum with the crest's height: a rounded brink
            z = 0.5 * (z + H - math.sqrt((z - H) ** 2 + k * k)) + 0.5 * (math.sqrt(H * H + k * k) - H) * (1.0 - min(1.0, t))
        if c["BASIN_UNDULATE"]:
            z += c["BASIN_UNDULATE"] * self.fbm(x * 2.3 + 311.0, y * 2.3 - 157.0) * sstep(0.0, 40.0, u)
        wgt = 1.0 if u <= D else math.exp(-((u - D) / c["RIM_BACK"]) ** 2)
        return z, wgt

    def ring_at(self, x, y):
        if not self.ring:
            return 0.0
        u = math.hypot(x - self.lx, y - self.ly) - self.c["LAKE_R"]
        if u <= 0.0:
            return 0.0
        s = sum(self._dune_h(x, y, d) ** 3 for d in self.ring)
        return (s ** (1.0 / 3.0) if s > 0 else 0.0) * sstep(0.0, 0.7 * self.c["RIM_DIST_FAR"], u)

    def height(self, x, y):
        c = self.c
        r = math.hypot(x - self.lx, y - self.ly)
        if r <= c["LAKE_R"]:                        # (under the water: the basin alone)
            return self.basin(x, y)[0]
        land = self.gz + self.over_at(x, y) + self.land(x, y)
        if r > self.r_max:
            return land + self.ring_at(x, y)
        z, w = self.basin(x, y)
        return land + (z - land) * w + self.ring_at(x, y)

    def normal(self, x, y, e=0.5):
        hx = (self.height(x + e, y) - self.height(x - e, y)) / (2 * e)
        hy = (self.height(x, y + e) - self.height(x, y - e)) / (2 * e)
        l = math.sqrt(hx * hx + hy * hy + 1)
        return -hx / l, -hy / l, 1 / l


# PORTING (to Unity, C#):
# - ihash uses 32-bit wrap-around: do it in `uint` with `unchecked`, mask nothing else; Python's `& 0xFFFFFFFF` after
#   each multiply is the same as uint overflow. Negative cell indices: cast int -> uint (two's complement), as Python's
#   masking does.
# - math.floor (not truncation) for the noise cells and the raster/bucket indices (negative coordinates).
# - The route spline, the resampling (ROUTE_STEP) and the distance raster (RASTER, ~3 m segments, W_SIGMA) must be
#   rebuilt the same way, or the valley edges move by up to a raster cell. Simplest: export the raster (r_d, r_w) or
#   the finished heightmap from here and load it in Unity.
# - random.Random(DUNE_SEED) (Mersenne Twister) is not System.Random: export dunes_raw (the dune list) to JSON rather
#   than re-rolling it in C#. desert_maps / the scene write it to desert_terrain.json.
# - Unity is y-up: Blender (x, y, z) -> Unity (x, z, y); facing +y here = +Z there.
