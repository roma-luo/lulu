// The night desert's sand under the moon (2026-11-25, GORGE_UNITY §8f): the wind ripples, the grain, the sheen towards
// the moon, the glitter, the specks and the pale rim along the crests. A port of the ending's sand
// (Tools/blender/ending/scene_night_lake.py SAND_* / GLITTER* / SPARK* / GROUND_SHEEN / GROUND_RIM, used by the gorge's
// floor_material() in Tools/blender/gorge/scene_gorge.py sand_surface()): same parameters, same meaning, per pixel.
// Shared by the gorge's floor (Lulu/GorgeGround, sink and mouth) and meant for the night desert scene next: it reads
// NO global, everything comes in through the NSand struct (fill it from material properties with NS_FROM_PROPS).
//
// What it does NOT do: move a vertex. The ripples are a bump (a normal turned per pixel) on the mesh's own normal, so
// the light (the moon's N.L and the sky's) reads lit and shaded flanks on every ripple; Blender's Bump node does the same.
// The normal is turned with the surface gradient of the ripple phase from screen derivatives (Mikkelsen 2010): one
// evaluation per pixel, no finite differences, and it fades out where a ripple gets narrower than a few pixels (the
// screen's Kuwahara would smear it anyway, and a sine under ~3 px flickers as the camera moves).
//
// Coordinates: p is the position in a frame whose y is up and whose x, z are the ground plane (the gorge passes its
// export's own coordinates, positionOS). Blender's (X, Y, Z) = (p.x, p.z, p.y) here, so the directions in degrees mean
// what they mean in the Blender scripts (0 = +x, 90 = +z).
// Include after Core.hlsl. Needs a noise: NS_NOISE(p, detail) defaults to Gorge.hlsl's GZfbmB (Blender's Noise Texture).
#ifndef LULU_NIGHT_SAND_INCLUDED
#define LULU_NIGHT_SAND_INCLUDED

#ifndef NS_NOISE
#define NS_NOISE(p, d) GZfbmB(p, d)
#endif

struct NSand
{
    float4 rip;          // SAND_RIPPLE height (m), SAND_RIPPLE_LEN (m), SAND_RIPPLE_DIR (deg), SAND_RIPPLE_CONTOUR
    float4 ripWavy;      // SAND_RIPPLE_WAVY (m, over m), SAND_RIPPLE_FADE (full until, gone by; m from the camera)
    float4 rip2;         // SAND_RIPPLE2 height (m), _LEN (m), _DIR (deg), w: the patches' seed (moves where the bare patches lie)
    float4 rip2Wavy;     // SAND_RIPPLE2_WAVY (m, over m), unused
    float4 rip2Fade;     // SAND_RIPPLE2_FADE: in from, full by, full until, gone by (m)
    float4 irreg;        // SAND_RIPPLE_IRREG, SAND_RIPPLE_PATCH_SIZE (m), SAND_RIPPLE_PATCH_CUT (lo, hi)
    float4 ripK;         // x SAND_RIPPLE_PATCH, y x every ripple's height (the master), z the fewest pixels a ripple may span before it fades, w the grain's
    float4 grain;        // SAND_GRAIN height (m), SAND_GRAIN_SCALE (per m), SAND_GRAIN_FADE (full until, gone by)
    float4 shine;        // SAND_SHINE, SAND_SHINE_POW, GROUND_SHEEN, unused
    float3 shineCol;     // SAND_SHINE_COLOUR (linear)
    float4 glit;         // GLITTER, GLITTER_SPREAD, GLITTER_POW, GLITTER_SIZE
    float4 glitA;        // GLITTER_LAYERS[0..1]: (per m, brightness) (per m, brightness)
    float4 glitB;        // GLITTER_LAYERS[2]: (per m, brightness), unused
    float4 glitR0, glitR1, glitR2;   // each layer's m from the camera: in from, full by, full until, gone by
    float4 spark;        // SPARK_SCALE, SPARK_DENSITY, SPARK_SIZE, SPARK_BRIGHT
    float4 sparkK;       // SPARK_MOON, SPARK_FACING, SPARK_STRIP (m), the moon's elevation (deg; flat ground's facing)
    float4 sparkFade;    // SPARK_FADE (full until, gone by), unused
    float4 spark2;       // SPARK2_SCALE, _DENSITY, _SIZE, _BRIGHT
    float4 spark2R;      // SPARK2_RANGE (in from, full by, gone by), unused
    float3 sparkCol;     // SPARK_COLOUR (linear)
    float4 rim;          // GROUND_RIM, GROUND_RIM_WIDTH, GROUND_RIM_NEAR (none nearer than, full by; m)
    float3 rimCol;       // GROUND_RIM_COLOUR (linear)
    float4 master;       // x the glints (sheen + glitter) x, y the specks x, z the rim x, w the grazing sheen x
};

// (the properties every material using it declares; see LuluGorgeGround.shader)
#define NS_FROM_PROPS(S) NSand S; \
    S.rip = _NSRipple; S.ripWavy = _NSRippleWavy; S.rip2 = _NSRipple2; S.rip2Wavy = _NSRipple2Wavy; S.rip2Fade = _NSRipple2Fade; \
    S.irreg = _NSIrreg; S.ripK = _NSRippleK; S.grain = _NSGrain; S.shine = _NSShine; S.shineCol = _NSShineCol.rgb; \
    S.glit = _NSGlitter; S.glitA = _NSGlitA; S.glitB = _NSGlitB; S.glitR0 = _NSGlitR0; S.glitR1 = _NSGlitR1; S.glitR2 = _NSGlitR2; \
    S.spark = _NSSpark; S.sparkK = _NSSparkK; S.sparkFade = _NSSparkFade; S.spark2 = _NSSpark2; S.spark2R = _NSSpark2R; S.sparkCol = _NSSparkCol.rgb; \
    S.rim = _NSRim; S.rimCol = _NSRimCol.rgb; S.master = _NSMaster;

float NSramp(float x, float a, float b) { return saturate((x - a) / (b - a)); }
// p (y up) -> Blender's order (X, Y, Z) = (x, z, y): the noises are fed in Blender's order so a shape keeps its sense
float3 NSB(float3 p) { return float3(p.x, p.z, p.y); }

// the ripples' phase u (m) at p: across `dirDeg`, bent to the slopes' contours, wavy, irregular (the ending's sand_ripples)
float NSRippleU(float3 p, float len, float dirDeg, float contour, float2 wavy, float irreg)
{
    float a = radians(dirDeg);
    float3 b = NSB(p);
    float u = b.x * cos(a) + b.y * sin(a) + b.z * contour;
    u += (NS_NOISE(b / max(wavy.y, 0.01), 2.0) - 0.5) * 2.0 * wavy.x;
    if (irreg > 0.0) u += (NS_NOISE(b * (2.2 / max(len, 0.01)), 3.0) - 0.5) * 1.6 * len * irreg;
    return u;
}
// their breaks: 1 = unbroken .. less where lines run out (SAND_RIPPLE_IRREG)
float NSRippleBreak(float3 p, float len, float irreg)
{
    if (irreg <= 0.0) return 1.0;
    float br = NSramp(NS_NOISE(NSB(p) * (0.5 / max(len, 0.01)), 2.0), 0.5 - 0.12, 0.5 + 0.18);
    return 1.0 - br * min(1.0, irreg);
}

// the surface gradient (per metre, in p's frame) of a scalar field f given at this pixel, on the surface with normal n
// (Mikkelsen, "Bump Mapping Unparametrized Surfaces on the GPU"): from the screen derivatives of f and of p
float3 NSSurfGrad(float3 dpdx, float3 dpdy, float3 n, float dfx, float dfy)
{
    float3 r1 = cross(dpdy, n), r2 = cross(n, dpdx);
    float det = dot(dpdx, r1);
    if (abs(det) < 1e-12) return 0;
    return (dfx * r1 + dfy * r2) / det;
}

struct NSOut
{
    float3 n;            // the normal turned by the ripples and the grain (p's frame)
    float height;        // the ripples' height here (m; 0 .. ~0.15)
    float ripple;        // how much of the ripples shows here (0 .. 1: patches x distance x the weight)
};

// one set of ripples: adds its height and its slope (the surface gradient of its height) to h / g
void NSRippleSet(float3 p, float3 n, float3 dpdx, float3 dpdy, float len, float dirDeg, float contour, float2 wavy, float irreg,
                 float amp, float minPx, inout float h, inout float3 g, inout float shown)
{
    // (the phase and its screen derivatives before any per-pixel branch: a derivative inside one is undefined)
    float u = NSRippleU(p, len, dirDeg, contour, wavy, irreg);
    float dux = ddx(u), duy = ddy(u);
    if (amp <= 1e-5) return;
    // metres of phase per pixel: a ripple narrower than minPx pixels fades (it would flicker, and the filter smears it)
    float upx = max(sqrt(dux * dux + duy * duy), 1e-6);
    float aa = NSramp(len / upx, minPx * 0.5, minPx);
    amp *= aa;
    if (amp <= 1e-5) return;
    float m = NSRippleBreak(p, len, irreg);
    float w = 6.2831853 / max(len, 1e-3);
    float s = sin(u * w);
    h += amp * m * (0.5 + 0.5 * s);
    // d/du of amp * m * (0.5 + 0.5 sin(w u)) (the break and the weights vary slowly: their slope is left out)
    float dh = amp * m * 0.5 * w * cos(u * w);
    g += dh * NSSurfGrad(dpdx, dpdy, n, dux, duy);
    shown = max(shown, aa);
}

// The ripples and the grain as a turned normal. p, n: the surface (p's frame, n unit); dist: metres from the camera;
// weight: 0 .. 1 how much of the ripples there are here (the gorge: the export's ripk x the night's weight).
NSOut NSRipples(float3 p, float3 n, float dist, float weight, NSand S)
{
    NSOut o;
    o.n = n; o.height = 0.0; o.ripple = 0.0;
    if (weight <= 1e-4) return o;
    float3 dpdx = ddx(p), dpdy = ddy(p);
    // the big patches they come and go in
    float patch = 1.0;
    if (S.ripK.x > 0.0)
    {
        float pt = NSramp(NS_NOISE(NSB(p) / max(S.irreg.y, 0.01) + S.rip2.w * float3(1.0, 0.61, 0.37), 2.0), S.irreg.z, S.irreg.w);
        patch = 1.0 - S.ripK.x + pt * S.ripK.x;
    }
    patch *= weight * S.ripK.y;
    float h = 0.0, shown = 0.0;
    float3 g = 0;
    float minPx = max(S.ripK.z, 0.5);
    // the fine ripples, near
    float k1 = NSramp(dist, S.ripWavy.w, S.ripWavy.z) * S.rip.x * patch;
    NSRippleSet(p, n, dpdx, dpdy, S.rip.y, S.rip.z, S.rip.w, S.ripWavy.xy, S.irreg.x, k1, minPx, h, g, shown);
    // the broad ones, on into the distance
    float k2 = NSramp(dist, S.rip2Fade.x, S.rip2Fade.y) * NSramp(dist, S.rip2Fade.w, S.rip2Fade.z) * S.rip2.x * patch;
    NSRippleSet(p, n, dpdx, dpdy, S.rip2.y, S.rip2.z, S.rip.w, S.rip2Wavy.xy, S.irreg.x, k2, minPx, h, g, shown);
    // the grain (its slope from the screen derivatives of the grain itself: it is fine, so it fades out early)
    float kg = NSramp(dist, S.grain.w, S.grain.z) * S.grain.x * weight * S.ripK.w;
    if (S.grain.x * S.ripK.w > 0.0)
    {
        float gr = NS_NOISE(NSB(p) * S.grain.y, 1.0) * kg;
        float dgx = ddx(gr), dgy = ddy(gr);
        float fpx = length(fwidth(p)) * S.grain.y;           // grains per pixel
        float ga = NSramp(fpx, 0.5, 0.25);
        g += NSSurfGrad(dpdx, dpdy, n, dgx, dgy) * ga;
        h += gr * ga;
    }
    o.n = normalize(n - g);
    o.height = h;
    o.ripple = shown * saturate(patch);
    return o;
}

// soft round dots on the ground plane (the ending's dots(): Voronoi F1, a share of the cells kept, a random radius);
// x the dot 0..1, y a per-dot random. In 2D on (x, z): the night ground is near level and 2D is a third of the cost.
float2 NSDots(float3 p, float scale, float density, float2 size, float seed)
{
    float2 q = p.xz * scale + seed * float2(1.0, 0.7);
    float2 c = floor(q), f = q - c;
    float best = 9.0; float3 hb = 0;
    [unroll] for (int j = -1; j <= 1; j++)
    [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 cc = c + float2(i, j);
        uint hh = GZpcg(asuint((int)cc.x) + GZpcg(asuint((int)cc.y) + 7919u));
        float3 r = float3(hh & 1023u, (hh >> 10) & 1023u, (hh >> 20) & 1023u) / 1023.0;
        uint h2 = GZpcg(hh + 101u);
        float2 fp = float2(i, j) + float2(r.x, r.y) - f;
        float d = dot(fp, fp);
        if (d < best) { best = d; hb = float3((h2 & 1023u) / 1023.0, ((h2 >> 10) & 1023u) / 1023.0, r.z); }
    }
    float keep = hb.x > 1.0 - density ? 1.0 : 0.0;
    float rad = lerp(size.x, size.y, hb.y * hb.y);
    float d = sqrt(best) / max(rad, 1e-3);
    return float2(NSramp(d, 1.0, 0.25) * keep, hb.z);
}
// the same cells, for a glint: the nearest grain's distance (cells) and its random facing (-0.5 .. 0.5 each)
float4 NSGrain(float3 p, float scale, float seed)
{
    float2 q = p.xz * scale + seed * float2(17.3, 9.7);
    float2 c = floor(q), f = q - c;
    float best = 9.0; float3 face = 0;
    [unroll] for (int j = -1; j <= 1; j++)
    [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 cc = c + float2(i, j);
        uint hh = GZpcg(asuint((int)cc.x) * 3u + GZpcg(asuint((int)cc.y) + 15731u));
        uint h2 = GZpcg(hh ^ 0x9E3779B9u);
        float2 fp = float2(i, j) + float2(hh & 1023u, (hh >> 10) & 1023u) / 1023.0 - f;
        float d = dot(fp, fp);
        if (d < best) { best = d; face = float3(h2 & 1023u, (h2 >> 10) & 1023u, (h2 >> 20) & 1023u) / 1023.0 - 0.5; }
    }
    return float4(sqrt(best), face);
}

// What the moon adds on top of the lit sand (Blender's emission): the sheen glancing off towards the eye, the glitter,
// the specks on the slopes facing the moon (and along the bottom of the frame), the pale line along the crests.
// nb: the rippled normal, n: the mesh's own; V: towards the eye; L: towards the moon (all one frame, unit); dist: m;
// glint: 0..1 (the gorge: the export's glitk x the night's weight), night: 0..1 (the specks and the rim: nf x weight);
// pixM: metres per pixel here (the dots fade where a cell is under ~2 px instead of crawling).
float3 NSMoonGlints(float3 p, float3 nb, float3 n, float3 V, float3 L, float dist, float glint, float night, float pixM, NSand S)
{
    float3 em = 0;
    float3 H = normalize(V + L);
    float lit = NSramp(dot(n, L), 0.0, 0.12);
    // the sheen, broad: where the moonlight glances off the sand towards the eye
    float gl = lit * glint * S.master.x;
    if (gl > 0.0 && S.shine.x > 0.0)
        em += S.shineCol * pow(saturate(dot(nb, H)), max(S.shine.y, 1.0)) * gl * S.shine.x;
    // the glitter: grains that flash when they face just so; three sizes, near to far
    if (gl > 0.0 && S.glit.x > 0.0)
    {
        float4 lay[3] = { float4(S.glitA.xy, 0, 0), float4(S.glitA.zw, 0, 0), float4(S.glitB.xy, 0, 0) };
        float4 rng[3] = { S.glitR0, S.glitR1, S.glitR2 };
        [unroll] for (int li = 0; li < 3; li++)
        {
            float sc = lay[li].x, br = lay[li].y;
            float4 r = rng[li];
            float kd = NSramp(dist, r.w, r.z);
            if (r.y > r.x) kd *= NSramp(dist, r.x, r.y);
            kd *= NSramp(1.0 / max(sc * pixM, 1e-6), 1.2, 2.5);      // (a grain's cell under ~2 px: gone, not crawling)
            if (kd <= 0.0 || br <= 0.0) continue;
            float4 gr = NSGrain(p, sc, li * 3.1);
            float3 gn = normalize(nb + gr.yzw * 2.0 * S.glit.y);
            float gg = pow(saturate(dot(gn, H)), max(S.glit.z, 1.0)) * NSramp(gr.x / max(S.glit.w, 1e-3), 1.0, 0.3);
            em += S.sparkCol * gg * kd * gl * S.glit.x * br;
        }
    }
    // the specks: soft dots, on ground facing the moon more than flat ground does, and in a strip along the frame's bottom
    float nk = night * S.master.y;
    if (nk > 0.0)
    {
        float flat = sin(radians(S.sparkK.w));
        float facing = NSramp(dot(n, L) - flat, 0.0, max(0.005, S.sparkK.y));
        float strip = NSramp(dist, S.sparkK.z + 1.5, S.sparkK.z);
        float k = 1.0 - S.sparkK.x + max(facing, strip) * S.sparkK.x;
        if (S.spark.w > 0.0)
        {
            float a = NSramp(dist, S.sparkFade.y, S.sparkFade.x) * NSramp(1.0 / max(S.spark.x * pixM, 1e-6), 1.2, 2.5);
            if (a > 0.0)
            {
                float2 d = NSDots(p, S.spark.x, S.spark.y, float2(S.spark.z * 0.5, S.spark.z * 1.1), 0.0);
                em += S.sparkCol * d.x * k * a * (0.4 + 0.6 * d.y) * S.spark.w * nk;
            }
        }
        if (S.spark2.w > 0.0)
        {
            float a = NSramp(dist, S.spark2R.x, S.spark2R.y) * NSramp(dist, S.spark2R.z, S.spark2R.y) * facing
                    * NSramp(1.0 / max(S.spark2.x * pixM, 1e-6), 1.2, 2.5);
            if (a > 0.0)
            {
                float2 d = NSDots(p, S.spark2.x, S.spark2.y, float2(S.spark2.z * 0.5, S.spark2.z * 1.1), 23.0);
                em += S.sparkCol * d.x * a * (0.4 + 0.6 * d.y) * S.spark2.w * nk;
            }
        }
    }
    // the pale line along the crests' silhouettes
    float rk = night * S.master.z * S.rim.x;
    if (rk > 0.0)
    {
        float facing = 1.0 - abs(dot(n, V));
        float rim = NSramp(facing, 1.0 - S.rim.y, 1.0) * NSramp(n.y, 0.997, 0.975) * NSramp(dist, S.rim.z, S.rim.w);
        em += S.rimCol * rim * rk;
    }
    return em;
}

// ---------------------------------------------------------------- (2026-11-25, the night desert) the glints that do not vanish
// NSMoonGlints fades every grain / speck whose cell is under ~2 px to nothing: right for the gorge (its Kuwahara smears
// them), but on the open desert the middle distance then shows only the sheen, one smooth soft patch that reads as wet
// floor. Blender's 128 samples average those sub-pixel grains into a fine broken shimmer. NSMoonGlintsAgg (new; the
// gorge keeps calling NSMoonGlints, unchanged) keeps them:
//   · the grid of each glitter layer (and of the specks) is coarsened by powers of two where its cells would cover fewer
//     than agg.y^2 pixels (world-anchored, the two nearest levels blended: no crawl, no pop); a coarse cell stands for the
//     N = 4^level grains in it: its facing lobe is widened (POW / sqrt N) and its brightness lowered as much, so the mean
//     light stays as Blender's;
//   · each grain is drawn as a ROUND dot of at least agg.y / 2 pixels on the SCREEN (its offset to the pixel measured in
//     pixels through the inverse of the screen-to-ground Jacobian, jac): a dot on the ground seen at a grazing angle would
//     otherwise be a long horizontal dash; its brightness keeps the cell's mean (its share of the cell's pixels);
//   · the sheen is broken: its normal tipped per facet of the finest glitter grid (agg.z), mixed by agg.w.
//   agg: x 1 = on, y the smallest dot / cell size (px), z the sheen's tip per facet, w how broken the sheen is (0 .. 1)
//   jac: (ddx(p.x), ddx(p.z), ddy(p.x), ddy(p.z)) of the p passed in, taken by the caller outside any branch
float2x2 NSInvJac(float4 jac)
{
    float a = jac.x, b = jac.z, c = jac.y, d = jac.w;          // [x; z] = [[a, b], [c, d]] [sx; sy]
    float det = a * d - b * c;
    det = abs(det) < 1e-12 ? 1e-12 : det;
    return float2x2(d, -b, -c, a) / det;
}

// the nearest grain point's offset (cells, xz) and its facing (-0.5 .. 0.5 each): NSGrain's hash
void NSGrainOff(float3 p, float scale, float seed, out float2 off, out float3 face, out float rnd)
{
    float2 q = p.xz * scale + seed * float2(17.3, 9.7);
    float2 c = floor(q), f = q - c;
    float best = 9.0; off = 0; face = 0; rnd = 0;
    [unroll] for (int j = -1; j <= 1; j++)
    [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 cc = c + float2(i, j);
        uint hh = GZpcg(asuint((int)cc.x) * 3u + GZpcg(asuint((int)cc.y) + 15731u));
        uint h2 = GZpcg(hh ^ 0x9E3779B9u);
        float2 fp = float2(i, j) + float2(hh & 1023u, (hh >> 10) & 1023u) / 1023.0 - f;
        float d = dot(fp, fp);
        if (d < best) { best = d; off = fp; face = float3(h2 & 1023u, (h2 >> 10) & 1023u, (h2 >> 20) & 1023u) / 1023.0 - 0.5; rnd = ((hh >> 20) & 1023u) / 1023.0; }
    }
}

// the coarsening level (continuous) for a grid of sc cells per m: 0 while a cell covers >= minPx^2 pixels
float NSLevelJ(float sc, float2x2 inv, float minPx)
{
    float cellPx = abs(determinant(inv)) / max(sc * sc, 1e-12);
    return max(0.5 * log2(minPx * minPx / max(cellPx, 1e-12)), 0.0);
}

// one glitter layer at one level: the flash of the nearest grain as a round screen dot
float NSGlintDot(float3 p, float sc, float lvl, float seed, float3 nb, float3 H, NSand S, float2x2 inv, float rPx)
{
    float scl = sc / exp2(lvl);
    float m = exp2(lvl);
    float2 off; float3 face; float rnd;
    NSGrainOff(p, scl, seed + lvl * 7.13, off, face, rnd);
    float2 s = mul(inv, off / scl);                              // pixels
    float cellPx = abs(determinant(inv)) / (scl * scl);
    float rad = max(rPx, S.glit.w * sqrt(cellPx));
    // Blender's grain: a disc of GLITTER_SIZE cells (ramped 1 .. 0.3): about 0.5 x pi r^2 of the cell, kept on average
    float keep = (0.5 * 3.14159 * S.glit.w * S.glit.w * cellPx) / max(0.5 * 3.14159 * rad * rad, 1e-4);
    float3 gn = normalize(nb + face * 2.0 * S.glit.y);
    float pw = max(S.glit.z / m, 4.0);
    return pow(saturate(dot(gn, H)), pw) * (pw / max(S.glit.z, 1.0)) * NSramp(length(s) / rad, 1.0, 0.3) * min(keep, 40.0);
}

// one layer of specks at one level: a round screen dot where the cell has one (density), its random
float NSSpeckDot(float3 p, float sc, float lvl, float density, float size, float seed, float2x2 inv, float rPx, out float rnd)
{
    float scl = sc / exp2(lvl);
    float2 off; float3 face; float r;
    NSGrainOff(p, scl, seed + lvl * 3.7 + 51.0, off, face, r);
    rnd = r;
    float has = face.x + 0.5 > 1.0 - density ? 1.0 : 0.0;
    float2 s = mul(inv, off / scl);
    float cellPx = abs(determinant(inv)) / (scl * scl);
    float rs = size * lerp(0.5, 1.1, (face.y + 0.5) * (face.y + 0.5));
    float rad = max(rPx, rs * sqrt(cellPx));
    float keep = (rs * rs * cellPx) / max(rad * rad, 1e-4);
    return NSramp(length(s) / rad, 1.0, 0.25) * has * min(keep, 40.0);
}

float3 NSMoonGlintsAgg(float3 p, float3 nb, float3 n, float3 V, float3 L, float dist, float glint, float night, float pixM, NSand S, float4 agg, float4 jac)
{
    if (agg.x < 0.5) return NSMoonGlints(p, nb, n, V, L, dist, glint, night, pixM, S);
    float3 em = 0;
    float3 H = normalize(V + L);
    float lit = NSramp(dot(n, L), 0.0, 0.12);
    float minPx = max(agg.y, 0.5);
    float rPx = 0.5 * minPx;
    float2x2 inv = NSInvJac(jac);
    float gl = lit * glint * S.master.x;
    // the sheen, broken into facets on the finest glitter grid (coarsened as it is)
    if (gl > 0.0 && S.shine.x > 0.0)
    {
        float smooth_ = pow(saturate(dot(nb, H)), max(S.shine.y, 1.0));
        float sc0 = S.glitA.x;
        float lv = NSLevelJ(sc0, inv, minPx);
        float l0 = floor(lv), f = lv - l0;
        float4 g0 = NSGrain(p, sc0 / exp2(l0), 91.7 + l0), g1 = NSGrain(p, sc0 / exp2(l0 + 1.0), 91.7 + l0 + 1.0);
        float b0 = pow(saturate(dot(normalize(nb + g0.yzw * 2.0 * agg.z), H)), max(S.shine.y, 1.0));
        float b1 = pow(saturate(dot(normalize(nb + g1.yzw * 2.0 * agg.z), H)), max(S.shine.y, 1.0));
        em += S.shineCol * lerp(smooth_, lerp(b0, b1, f), saturate(agg.w)) * gl * S.shine.x;
    }
    // the glitter: three sizes
    if (gl > 0.0 && S.glit.x > 0.0)
    {
        float4 lay[3] = { float4(S.glitA.xy, 0, 0), float4(S.glitA.zw, 0, 0), float4(S.glitB.xy, 0, 0) };
        float4 rng[3] = { S.glitR0, S.glitR1, S.glitR2 };
        [unroll] for (int li = 0; li < 3; li++)
        {
            float sc = lay[li].x, br = lay[li].y;
            float4 r = rng[li];
            float kd = NSramp(dist, r.w, r.z);
            if (r.y > r.x) kd *= NSramp(dist, r.x, r.y);
            if (kd <= 0.0 || br <= 0.0) continue;
            float lv = NSLevelJ(sc, inv, minPx);
            float l0 = floor(lv), f = lv - l0;
            float g = lerp(NSGlintDot(p, sc, l0, li * 3.1, nb, H, S, inv, rPx), NSGlintDot(p, sc, l0 + 1.0, li * 3.1, nb, H, S, inv, rPx), f);
            em += S.sparkCol * g * kd * gl * S.glit.x * br;
        }
    }
    // the specks
    float nk = night * S.master.y;
    if (nk > 0.0)
    {
        float flat = sin(radians(S.sparkK.w));
        float facing = NSramp(dot(n, L) - flat, 0.0, max(0.005, S.sparkK.y));
        float strip = NSramp(dist, S.sparkK.z + 1.5, S.sparkK.z);
        float k = 1.0 - S.sparkK.x + max(facing, strip) * S.sparkK.x;
        if (S.spark.w > 0.0)
        {
            float a = NSramp(dist, S.sparkFade.y, S.sparkFade.x);
            if (a > 0.0)
            {
                float lv = NSLevelJ(S.spark.x, inv, minPx), l0 = floor(lv), f = lv - l0, r0, r1;
                float d = lerp(NSSpeckDot(p, S.spark.x, l0, S.spark.y, S.spark.z, 0.0, inv, rPx, r0), NSSpeckDot(p, S.spark.x, l0 + 1.0, S.spark.y, S.spark.z, 0.0, inv, rPx, r1), f);
                em += S.sparkCol * d * k * a * (0.4 + 0.6 * lerp(r0, r1, f)) * S.spark.w * nk;
            }
        }
        if (S.spark2.w > 0.0)
        {
            float a = NSramp(dist, S.spark2R.x, S.spark2R.y) * NSramp(dist, S.spark2R.z, S.spark2R.y) * facing;
            if (a > 0.0)
            {
                float lv = NSLevelJ(S.spark2.x, inv, minPx), l0 = floor(lv), f = lv - l0, r0, r1;
                float d = lerp(NSSpeckDot(p, S.spark2.x, l0, S.spark2.y, S.spark2.z, 23.0, inv, rPx, r0), NSSpeckDot(p, S.spark2.x, l0 + 1.0, S.spark2.y, S.spark2.z, 23.0, inv, rPx, r1), f);
                em += S.sparkCol * d * a * (0.4 + 0.6 * lerp(r0, r1, f)) * S.spark2.w * nk;
            }
        }
    }
    float rk = night * S.master.z * S.rim.x;
    if (rk > 0.0)
    {
        float facing = 1.0 - abs(dot(n, V));
        float rim = NSramp(facing, 1.0 - S.rim.y, 1.0) * NSramp(n.y, 0.997, 0.975) * NSramp(dist, S.rim.z, S.rim.w);
        em += S.rimCol * rim * rk;
    }
    return em;
}

// GROUND_SHEEN: Blender's Principled sheen (x nf), a soft brightening of the lit sand towards grazing views; x the light
float NSGrazing(float3 nb, float3 V, float night, NSand S)
{
    float f = 1.0 - saturate(dot(nb, V));
    return S.shine.z * S.master.w * night * f * f * f * f;
}

// ======================================================================================================================
// (2026-11-25, the night desert) The sand answers the walk, and the wind moves over it. Two functions a ground shader may
// call; nothing above calls them, so a material that does not (the gorge's floor) is unchanged. Each has its own
// switch in its parameters (off = returns "nothing here").
//
// NSTrail: the trodden marks. A trail texture (NightSandTrail.cs) covers a square window round Lulu in the same frame as
// p (x, z): R the dents (0..1, a footprint's pit), G the rims (0..1, the sand pushed up round it), B where the sand was
// trodden flat (0..1: a broader patch round each print and the streak a slide leaves), all filling back in slowly
// (the texture loses fill/s each second). The marks are a HEIGHT: h = (rim x G - R) x depth; returned as its slope
// (dh/dx, dh/dz; the shader turns the normal with it, so the moon lights the far wall of a print and the near wall is in
// shade: real light, no painted dark) and how trodden the sand is here (to smooth the ripples and dull the glints there).
//   rect:  x0, z0 of the window (p's frame), its size (m), 1 / its texel count
//   trail: x 1 = on, y the dents' depth (m), z the rims' height (share of the depth), w how far the marks still show (m)
// returns float4(dh/dx, dh/dz, h, trodden 0..1)
float4 NSTrail(TEXTURE2D_PARAM(tex, smp), float3 p, float dist, float4 rect, float4 trail)
{
    if (trail.x < 0.5) return 0;
    float2 uv = (p.xz - rect.xy) / max(rect.z, 1e-3);
    if (any(uv < 0.0) || any(uv > 1.0)) return 0;
    float fade = saturate((trail.w - dist) / max(trail.w * 0.3, 1e-3));
    if (fade <= 0.0) return 0;
    float e = rect.w;                      // one texel, in uv
    float4 c  = SAMPLE_TEXTURE2D_LOD(tex, smp, uv, 0);
    float4 px = SAMPLE_TEXTURE2D_LOD(tex, smp, uv + float2(e, 0), 0);
    float4 nx = SAMPLE_TEXTURE2D_LOD(tex, smp, uv - float2(e, 0), 0);
    float4 pz = SAMPLE_TEXTURE2D_LOD(tex, smp, uv + float2(0, e), 0);
    float4 nz = SAMPLE_TEXTURE2D_LOD(tex, smp, uv - float2(0, e), 0);
    float k = trail.y * fade;
    float hc = (trail.z * c.g - c.r) * k;
    float hpx = (trail.z * px.g - px.r) * k, hnx = (trail.z * nx.g - nx.r) * k;
    float hpz = (trail.z * pz.g - pz.r) * k, hnz = (trail.z * nz.g - nz.r) * k;
    float m2 = 2.0 * rect.z * e;           // metres between the two taps
    return float4((hpx - hnx) / m2, (hpz - hnz) / m2, hc, saturate(max(c.b, c.r)) * fade);
}

// a normal n (p's frame, y up) turned by a height field's slope (dh/dx, dh/dz) laid over it (the marks are small: the
// field's frame is taken as level, which is near enough on a dune's flank for a bump)
float3 NSTurn(float3 n, float2 dh)
{
    return normalize(n - float3(dh.x, 0.0, dh.y));
}

// NSSlides: the sand a step lets go on a steep face, sliding a little way down: up to 8 soft patches (x, z, radius m,
// strength 0..1) each with its direction of travel and its length along it (dx, dz, stretch, 0). A patch is a colour
// mass: lighter at its head (loose sand turned up to the moon), the rest only softening the ripples under it.
// returns float2(light, smooth): light -1..1 (x the caller's amount), smooth 0..1
float2 NSSlides(float3 p, float4 slide[8], float4 slideDir[8], int count)
{
    float light = 0.0, smooth = 0.0;
    [loop] for (int i = 0; i < 8; i++)
    {
        if (i >= count) break;
        float4 s = slide[i];
        if (s.w <= 1e-3 || s.z <= 1e-3) continue;
        float2 d = p.xz - s.xy, f = slideDir[i].xy;
        float along = dot(d, f), across = dot(d, float2(-f.y, f.x));
        float stretch = max(slideDir[i].z, 1.0);
        float2 q = float2(along / (s.z * stretch), across / s.z);
        float r2 = dot(q, q);
        float body = exp(-2.2 * r2);
        float head = body * smoothstep(-0.2, 0.7, q.x);        // the front half: the loose sand catching the moon
        light += head * s.w;
        smooth = max(smooth, body * s.w);
    }
    return float2(saturate(light), saturate(smooth));
}

// NSWindDrift: a very faint, very broad light and dark that the wind carries across the dunes (the sand's own colour
// breathing; no grain, no streak). Multiplies the sand's colour.
//   wind:  x 1 = on, y direction (deg, NSB order as the ripples: 0 = +x, 90 = +z), z speed (m/s), w size (m)
//   drift: x amount (0.05 = +-5%), y how fast it changes shape as it goes (1/s), z how much it also softens the ripples,
//          w how much it veils the glints (the blown sand over them)
// t: seconds. returns float3(colour multiplier, ripple softening 0..1, glints x)
float3 NSWindDrift(float3 p, float t, float4 wind, float4 drift)
{
    if (wind.x < 0.5 || drift.x <= 0.0) return float3(1.0, 0.0, 1.0);
    float a = radians(wind.y);
    float2 dir = float2(cos(a), sin(a));
    float2 q = (p.xz - dir * wind.z * t) / max(wind.w, 0.1);
    float n = NS_NOISE(float3(q.x, q.y, t * drift.y), 2.0);              // ~0.5 +- 0.2
    float m = saturate((n - 0.3) / 0.4);
    m = m * m * (3.0 - 2.0 * m);
    return float3(1.0 + drift.x * (2.0 * m - 1.0), drift.z * m, 1.0 - saturate(drift.w) * m);
}

#endif
