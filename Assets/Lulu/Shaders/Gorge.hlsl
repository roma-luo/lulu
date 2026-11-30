// The gorge (chapter 4, 40_Gorge; Docs/GORGE_UNITY.md, PAINTERLY_RECIPE §10): what every Gorge shader shares.
// All the numbers are globals set every frame by GorgeDirector from gorge_scene.json (time.sampled, by t) and the
// -gorge-tune file. Colours arrive LINEAR. Directions are WORLD (the director turns the export's by the anchor).
// The functions are copied, not shared, from LuluRiverLight.hlsl (the shadow taps, the wrap) and Alpine.hlsl (the
// noise): no river or alpine global is read here, so the scenes cannot change each other.
// Include after Core.hlsl, in forward passes (it needs the shadow map's declarations).
#ifndef LULU_GORGE_INCLUDED
#define LULU_GORGE_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

// ---- the key light (the sun; after it has set, the moon): what the URP main light is turned to as well
float4 _GorgeSunDir;        // xyz: toward the light (unit, world)
float4 _GorgeSunCol;        // rgb: colour x strength / pi (a white face square to it = this), x master
float4 _GorgeFillDir, _GorgeFillCol;          // the fill light (FILL_*): no shadow
float4 _GorgeNightKeyDir, _GorgeNightKeyCol;  // the cold key on the walls only (SC_NIGHT_KEY), no shadow
// ---- the sky as light: a face looking up / sideways / down (colour x strength)
float4 _GorgeSkyUp, _GorgeSkySide, _GorgeSkyDown;
// ---- the shadow: x how much it counts (0 none .. 1), y metres the lookup moves off the surface along the normal,
//      z penumbra radius (m), w taps (1 = one hard lookup)
float4 _GorgeShadow;
// ---- the air (FORMAT §5.6 formulas): A x start (m), y reach (m), z amount, w low share | B x height (m), y sun sharpness,
//      z the height the low air starts (camera y - HAZE_LOW_BELOW), w night air weight (0 day haze .. 1 the night air)
float4 _GorgeHazeA, _GorgeHazeB, _GorgeHazeCool, _GorgeHazeWarm;
float4 _GorgeHazeSun;       // xz: the sun's horizontal direction (world) for the warm side of the haze; w master (x amount)
float4 _GorgeNightAir;      // x start, y dist, z brightness
// ---- the sky seen (and used by the night air): top / horizon (linear), the sun's glow, the night's extras
float4 _GorgeSkyTop, _GorgeSkyHor;
float4 _GorgeSkyGlow;       // rgb: sun glow colour, w: sharpness (SUN_GLOW_SHARP)
float4 _GorgeSkyGlowDir;    // xyz: the glow's horizontal direction (world), w: its height (SUN_GLOW_HEIGHT)
float4 _GorgeSkyNight;      // x nf (night share), y zenith dark, z left amount, w SKY_GRAD
float4 _GorgeSkyLeft;       // rgb: SKY_LEFT; w unused
float4 _GorgeSkyLeftDir;    // xyz: the sky's "left" (Blender -X), world
float4 _GorgeSkyLow;        // rgb x nf; w: SKY_LOW_HEIGHT
float4 _GorgeSkyNGlow;      // rgb: SKY_GLOW x nf (round the moon's side of the horizon); w sharpness
float4 _GorgeMoonDir;       // xyz: toward the moon (world); w: visibility (moon_vis)
float4 _GorgeMoonK;         // x radius (rad), y brightness, z cut offset, w cut size
float4 _GorgeMoonCol;
// ---- the layers by t: x day layers (far peaks, day clouds: 1 .. 0), y night layers (0 .. 1), z t, w clip s (anything
//      of the export with a smaller s is not drawn: it lies over the river's own stretch)
#ifndef GORGE_LAYERS_DECLARED
#define GORGE_LAYERS_DECLARED
float4 _GorgeLayers;
#endif
// ---- (2026-11-25, §8f) the night's weights by t (GorgeDirector; 0 at every day station, so pool / shallows / dry are
//      untouched): x the night sand (NightSand.hlsl on the floor; gorge.night_sand_t), y the walls at night (strata, lines,
//      the sand on the ledges and the turned-down faces; gorge.night_rock_t), z the night layers (night_layers_k:
//      moon glow, night clouds), w nf (the night share of the sky)
float4 _GorgeNight;
// ---- the soft glow round the moon (SC_MOON_GLOW, Blender's halo card): rgb colour x brightness x opacity x z above,
//      w its radius (rad; the glow is exp(-4 (angle / radius)^2) as the card's)
float4 _GorgeMoonGlow;
float4 _GorgeBounce;        // rgb: warm light bounced up off the sand and the lit walls, w: metres over the floor it fades in (63 %)
float4 _GorgeAmbientK;      // x: sky light master, y: sun master, z: bounce master, w: fill master

float GZsat(float x) { return saturate(x); }
float GZramp(float x, float a, float b) { return saturate((x - a) / (b - a)); }
float GZsmooth(float a, float b, float x) { float t = saturate((x - a) / (b - a)); return t * t * (3.0 - 2.0 * t); }
float GZlum(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

// value noise in 3D, 0..1 (as Alpine.hlsl ALnoise: Blender's Noise Texture stands in, only its scale matters)
float GZhash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float GZnoise(float3 x)
{
    float3 i = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(GZhash(i + float3(0, 0, 0)), GZhash(i + float3(1, 0, 0)), f.x),
                     lerp(GZhash(i + float3(0, 1, 0)), GZhash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(GZhash(i + float3(0, 0, 1)), GZhash(i + float3(1, 0, 1)), f.x),
                     lerp(GZhash(i + float3(0, 1, 1)), GZhash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}
// Blender's "detail" (octaves) approximated by 1..3 octaves; normalised to 0..1
float GZfbm(float3 x, float detail)
{
    float a = GZnoise(x), w = 1.0, sum = a;
    if (detail >= 1.0) { w = 0.5; sum += GZnoise(x * 2.03 + 11.7) * w; }
    if (detail >= 2.0) { sum += GZnoise(x * 4.11 + 3.1) * 0.25; w += 0.25; }
    return sum / (1.0 + w);
}

// (2026-11-25) Blender's own Noise Texture, as near as can be without its hash: Perlin GRADIENT noise (quintic fade,
// signed, x 0.982 as Blender's 3D perlin), fBm with roughness 0.5 and lacunarity 2, a fractional last octave mixed in
// as Blender does, mapped to 0..1. The value noise above (GZnoise) is blobbier and its 0..1 spread is wider, so a
// threshold like the strokes' 0.44 / 0.56 cut it into round soft spots instead of Blender's long streaks.
uint GZpcg(uint v) { uint s = v * 747796405u + 2891336453u; uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u; return (w >> 22u) ^ w; }
float3 GZgrad(int3 c)
{
    uint h = GZpcg(asuint(c.x) + GZpcg(asuint(c.y) + GZpcg(asuint(c.z))));
    // one of the 12 edge directions of a cube (Perlin's improved noise)
    uint k = h % 12u;
    float3 g = k < 4u ? float3((k & 1u) ? -1 : 1, (k & 2u) ? -1 : 1, 0) : (k < 8u ? float3((k & 1u) ? -1 : 1, 0, (k & 2u) ? -1 : 1) : float3(0, (k & 1u) ? -1 : 1, (k & 2u) ? -1 : 1));
    return g;
}
float GZperlin(float3 p)
{
    float3 fl = floor(p);
    int3 i = (int3)fl;
    float3 f = p - fl;
    float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float n000 = dot(GZgrad(i + int3(0, 0, 0)), f - float3(0, 0, 0)), n100 = dot(GZgrad(i + int3(1, 0, 0)), f - float3(1, 0, 0));
    float n010 = dot(GZgrad(i + int3(0, 1, 0)), f - float3(0, 1, 0)), n110 = dot(GZgrad(i + int3(1, 1, 0)), f - float3(1, 1, 0));
    float n001 = dot(GZgrad(i + int3(0, 0, 1)), f - float3(0, 0, 1)), n101 = dot(GZgrad(i + int3(1, 0, 1)), f - float3(1, 0, 1));
    float n011 = dot(GZgrad(i + int3(0, 1, 1)), f - float3(0, 1, 1)), n111 = dot(GZgrad(i + int3(1, 1, 1)), f - float3(1, 1, 1));
    float r = lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y), lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
    return r * 0.982;
}
// Blender noise_fbm (normalised), 0..1; detail up to 4
float GZfbmB(float3 p, float detail)
{
    float fscale = 1.0, amp = 1.0, maxamp = 0.0, sum = 0.0;
    int n = (int)floor(detail);
    [loop] for (int i = 0; i <= 4; i++)
    {
        if (i > n) break;
        sum += GZperlin(p * fscale) * amp;
        maxamp += amp; amp *= 0.5; fscale *= 2.0;
    }
    float rmd = detail - floor(detail);
    float a = 0.5 * sum / maxamp + 0.5;
    if (rmd > 0.0)
    {
        float sum2 = sum + GZperlin(p * fscale) * amp;
        a = lerp(a, 0.5 * sum2 / (maxamp + amp) + 0.5, rmd);
    }
    return a;
}

// ---------------------------------------------------------------- the sky (the export's sky_colour(), linear)
float3 GZSky(float3 d)
{
    float grad = max(_GorgeSkyNight.w, 0.05);
    float3 c = lerp(_GorgeSkyHor.rgb, _GorgeSkyTop.rgb, saturate(d.y / grad));
    // the night: a lighter left side, a glow on the moon's side of the horizon, a darker zenith, a low band
    float nf = _GorgeSkyNight.x;
    if (nf > 0.0)
    {
        float left = GZramp(dot(d, _GorgeSkyLeftDir.xyz), -0.15, 0.75) * _GorgeSkyNight.z;
        c = lerp(c, _GorgeSkyLeft.rgb, left);
        float3 mh = normalize(float3(_GorgeMoonDir.x, 0.0, _GorgeMoonDir.z) + 1e-5);
        float g = pow(max(dot(d, mh), 0.0), max(_GorgeSkyNGlow.w, 1.0)) * GZramp(d.y, 0.12, 0.0);
        c += _GorgeSkyNGlow.rgb * g;
        c *= lerp(1.0, 1.0 - _GorgeSkyNight.y, GZramp(d.y, 0.25, 1.0));
        c += _GorgeSkyLow.rgb * GZramp(d.y, max(_GorgeSkyLow.w, 0.01), 0.0);
    }
    // the sun's glow over its side of the horizon
    float g2 = pow(max(dot(d, _GorgeSkyGlowDir.xyz), 0.0), max(_GorgeSkyGlow.w, 1.0)) * GZramp(d.y, max(_GorgeSkyGlowDir.w, 0.01), -0.05);
    c += _GorgeSkyGlow.rgb * g2;
    return max(c, 0.0);
}

// (round 2) The light that does not come straight from the sun, on a face with normal n, in two parts:
//   the sky: _GorgeSkyUp on a face looking up (the cosine-weighted mean of the sky over the upper hemisphere),
//            _GorgeSkySide on a vertical face (it sees only the upper half of its hemisphere's sky), none looking down;
//            x skyK: how much of that sky the canyon's own walls leave open (GZCanyonWall / GZCanyonFloor);
//   the ground: _GorgeSkyDown = the lit floor's radiance seen from below (Cycles' bounce), on the lower half.
float4 _GorgeDebugId;          // (debug) x > 0.5: every gorge material shows a flat colour per kind
float3 GZSkyLightK(float3 n, float skyK)
{
    float3 sky = n.y >= 0.0 ? lerp(_GorgeSkySide.rgb, _GorgeSkyUp.rgb, n.y) : _GorgeSkySide.rgb * (1.0 + n.y);
    float3 ground = _GorgeSkyDown.rgb * (0.5 - 0.5 * n.y);
    return sky * skyK * _GorgeAmbientK.x + ground;
}
float3 GZSkyLight(float3 n) { return GZSkyLightK(n, 1.0); }

// How much of the open sky a point in the slot between the walls still sees (2D: the canyon is long), relative to open
// ground. h: metres over the floor's base line, H: the walls' height over it, W: the half width (profiles top / base / hw).
// A face looking up sees the sky between the two rims: (cos aL + cos aR) / 2 of its cosine-weighted sky; a vertical face
// looking across sees it only above the far rim: 1 - sin a. a: the rim's elevation from the point.
float GZCanyon(float3 n, float h, float H, float W, float u)
{
    float up = max(H - h, 0.0);
    float aL = atan(up / max(W - u, 3.0)), aR = atan(up / max(W + u, 3.0));
    float ku = 0.5 * (cos(aL) + cos(aR));
    float kv = 1.0 - sin(max(aL, aR) * 0.5 + min(aL, aR) * 0.5);
    return n.y >= 0.0 ? lerp(kv, ku, n.y) : kv;
}
// a point on a wall: it looks across the whole width at the other wall
float GZCanyonWall(float3 n, float h, float H, float W)
{
    float a = atan(max(H - h, 0.0) / max(2.0 * W, 6.0));
    float kv = 1.0 - sin(a), ku = cos(a);
    return n.y >= 0.0 ? lerp(kv, ku, n.y) : kv;
}

// ---------------------------------------------------------------- the air (haze(); after HAZE_NIGHT_T, air())
float3 GZHaze(float3 col, float3 posWS, float k)
{
    float3 v = posWS - _WorldSpaceCameraPos;
    float d = length(v);
    float3 vd = v / max(d, 1e-4);
    // the day haze
    float f = _GorgeHazeA.z * _GorgeHazeSun.w * (1.0 - exp(-max(d - _GorgeHazeA.x, 0.0) / max(_GorgeHazeA.y, 1.0)));
    float up = max(posWS.y - _GorgeHazeB.z, 0.0);
    f *= (1.0 - _GorgeHazeA.w) + _GorgeHazeA.w * exp(-up / max(_GorgeHazeB.x, 1.0));
    float2 hv = v.xz; float hl = length(hv); hv = hl > 1e-4 ? hv / hl : float2(0, 1);
    float sf = pow(max(dot(hv, _GorgeHazeSun.xy), 0.0), max(_GorgeHazeB.y, 0.1));
    float3 dayC = lerp(_GorgeHazeCool.rgb, _GorgeHazeWarm.rgb, sf);
    // the night air: towards the sky's colour in the direction looked
    float fn = 1.0 - exp(-max(d - _GorgeNightAir.x, 0.0) / max(_GorgeNightAir.y, 1.0));
    float3 nightC = GZSky(normalize(float3(vd.x, max(vd.y, 0.0), vd.z))) * _GorgeNightAir.z;
    float w = _GorgeHazeB.w;
    float ff = lerp(f, fn, w) * k;
    float3 hc = lerp(dayC, nightC, w);
    return lerp(col, hc, saturate(ff));
}
float3 GZHaze(float3 col, float3 posWS) { return GZHaze(col, posWS, 1.0); }
// the haze's own amount and colour at a point (for the far layers, which add to it)
float GZHazeAmount(float3 posWS, out float3 hc)
{
    float3 v = posWS - _WorldSpaceCameraPos;
    float d = length(v);
    float3 vd = v / max(d, 1e-4);
    float f = _GorgeHazeA.z * _GorgeHazeSun.w * (1.0 - exp(-max(d - _GorgeHazeA.x, 0.0) / max(_GorgeHazeA.y, 1.0)));
    float up = max(posWS.y - _GorgeHazeB.z, 0.0);
    f *= (1.0 - _GorgeHazeA.w) + _GorgeHazeA.w * exp(-up / max(_GorgeHazeB.x, 1.0));
    float2 hv = v.xz; float hl = length(hv); hv = hl > 1e-4 ? hv / hl : float2(0, 1);
    float sf = pow(max(dot(hv, _GorgeHazeSun.xy), 0.0), max(_GorgeHazeB.y, 0.1));
    float fn = 1.0 - exp(-max(d - _GorgeNightAir.x, 0.0) / max(_GorgeNightAir.y, 1.0));
    float w = _GorgeHazeB.w;
    hc = lerp(lerp(_GorgeHazeCool.rgb, _GorgeHazeWarm.rgb, sf), GZSky(normalize(float3(vd.x, max(vd.y, 0.0), vd.z))) * _GorgeNightAir.z, w);
    return saturate(lerp(f, fn, w));
}

// ---------------------------------------------------------------- the sun's shadow (as LuluRiverLight.hlsl LRShadowTap / LRShadowEx)
float GZShadowTap(float3 q)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    float4 sc = TransformWorldToShadowCoord(q);
    float s = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, sc.xyz);
    s = LerpWhiteTo(s, GetMainLightShadowParams().x);
    s = BEYOND_SHADOW_FAR(sc) ? 1.0 : s;
    return lerp(s, 1.0, GetMainLightShadowFade(q));
#else
    return 1.0;
#endif
}

// 1 lit .. 0 in shadow; n: the surface normal on the light's side
float GZShadow(float3 p, float3 n)
{
    float3 L = _GorgeSunDir.xyz;
    float3 q = p + n * _GorgeShadow.y;
    int taps = (int)round(_GorgeShadow.w);
    float r = _GorgeShadow.z;
    float s;
    if (taps <= 1 || r <= 1e-3) s = GZShadowTap(q);
    else
    {
        float3 t = normalize(cross(L, abs(L.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0)));
        float3 b = cross(L, t);
        float sum = 0.0;
        [loop] for (int i = 0; i < 16; i++)
        {
            if (i >= taps) break;
            float rr = sqrt((i + 0.5) / taps) * r;
            float a = i * 2.3999632;
            sum += GZShadowTap(q + (t * cos(a) + b * sin(a)) * rr);
        }
        s = sum / taps;
    }
    return lerp(1.0, s, _GorgeShadow.x);
}

float GZWrap(float x, float w) { return saturate((x + w) / (1.0 + w)); }

// the direct light on a solid face: the key (with its shadow), the fill; no ambient (the caller adds GZSkyLight x its AO)
// selfSh: an extra shadow on the key only (the strata's own ledges, GZStrataEval), 1 = none
float3 GZDirectS(float3 n, float3 p, float wrap, float shadowK, float selfSh)
{
    float ndl = dot(n, _GorgeSunDir.xyz);
    float lit = GZWrap(ndl, wrap);
    float sh = lit > 0.0 ? lerp(1.0, GZShadow(p, n), shadowK) * selfSh : 0.0;
    float3 c = _GorgeSunCol.rgb * _GorgeAmbientK.y * lit * sh;
    c += _GorgeFillCol.rgb * _GorgeAmbientK.w * saturate(dot(n, _GorgeFillDir.xyz));
    return c;
}
float3 GZDirect(float3 n, float3 p, float wrap, float shadowK) { return GZDirectS(n, p, wrap, shadowK, 1.0); }

// ---------------------------------------------------------------- the strata (2026-11-25)
// Chapter 1's near walls (Tools/blender/desert/wall_rock.py material(): the form AND the colour from one strata / gully
// function; Cycles displaced the mesh with it, then the light was baked). Here the same function runs per pixel on the
// gorge's flat-faceted rock without moving a vertex: its height is NOT displaced, it turns the light (a bump: the normal
// from finite differences of the height across the face), throws its own shadows (a short march toward the sun along
// the bedding, the ledges over the layers under them) and colours the layers. What it cannot do: change the silhouette
// or the planes' outlines (that needs the mesh; see GORGE_UNITY.md §8b).
//   t        = p . tilt + a slow wander (warp over warpSize): the tilted bedding coordinate, m
//   a layer  = floor(t / step); u 0 at its foot .. 1 at its top; a hash per layer: hard (stands out, a ledge: a rounded
//              rise from the foot, a crisp lip at the top) or soft (sinks in by softK x amp). Two scales: major, minor.
//   gullies  = ridged noise stretched down the face (p.y), cut in by depth; buttresses = broad ribs pushed out.
//   only on steep faces (n.y under steepNY.x fully; over steepNY.y only gentleK of it).
struct GZStrata
{
    float3 tilt; float warp, warpSize, thick;
    float2 step, amp;
    float hardShare, softK, rise, lip, lipMin;
    float4 gully;           // spacing, length (m), sharpness, depth (m)
    float3 buttress;        // spacing, length, height (m)
    float3 steep;           // n.y fully carved under x, gentle over y; z: the share a gentle slope keeps
};
// (the materials of LuluGorgeRock / LuluGorgeFar have the same _Strata* properties; this reads them)
#define GZ_STRATA_FROM_PROPS(S) GZStrata S; \
    S.tilt = normalize(_StrataTilt.xyz + float3(0, 1e-4, 0)); S.warp = _StrataWarp.x; S.warpSize = max(_StrataWarp.y, 1.0); S.thick = _StrataWarp.z; \
    S.step = max(_StrataStep.xy, 0.05); S.amp = _StrataAmp.xy; \
    S.hardShare = _StrataShape.x; S.softK = _StrataShape.y; S.rise = max(_StrataShape.z, 0.005); S.lip = max(_StrataShape.w, 0.005); S.lipMin = _StrataLipMin; \
    S.gully = _StrataGully; S.buttress = _StrataButtress.xyz; S.steep = _StrataSteep.xyz;

float GZhashI(float idx, float seed) { return (float)(GZpcg(asuint((int)idx) ^ GZpcg(asuint((int)seed) + 1013u)) & 0xFFFFFFu) / 16777215.0; }
float GZStrataT(float3 p, GZStrata S)
{
    float t = dot(p, S.tilt) + (GZfbm(p / S.warpSize, 1.0) - 0.5) * 2.0 * S.warp;
    // thick and thin layers: t stretched and squeezed along itself (never folding back: var under ~0.5)
    return t + S.thick * S.step.x * (GZnoise(float3(t / (S.step.x * 1.7), 3.1, 7.7)) - 0.5) * 2.0;
}
// a ledge: up from the layer's foot over `rise`, a crisp lip at its top over `lip` (shares; never under lipMin metres)
float GZLedge(float u, float step, GZStrata S)
{
    float r = max(S.rise, S.lipMin / step), l = max(S.lip, S.lipMin / step);
    return GZsmooth(0.0, r, u) * (1.0 - GZsmooth(1.0 - l, 1.0, u));
}
// the two scales of layers at t: the height out of the face (m); lay = (u1, hard1, h1, h2), lay2 = (u2, hard2)
float GZStrataH(float t, GZStrata S, out float4 lay, out float2 lay2)
{
    float q1 = t / S.step.x, i1 = floor(q1), u1 = q1 - i1, h1 = GZhashI(i1, 1.0);
    float q2 = t / S.step.y, i2 = floor(q2), u2 = q2 - i2, h2 = GZhashI(i2, 2.0);
    float hard1 = GZsmooth(1.0 - S.hardShare - 0.02, 1.0 - S.hardShare + 0.02, h1);
    float hard2 = GZsmooth(1.0 - S.hardShare - 0.02, 1.0 - S.hardShare + 0.02, h2);
    float b1 = GZLedge(u1, S.step.x, S), b2 = GZLedge(u2, S.step.y, S);
    lay = float4(u1, hard1, h1, h2); lay2 = float2(u2, hard2);
    return (b1 * hard1 - b1 * (1.0 - hard1) * S.softK) * S.amp.x + (b2 * hard2 - b2 * (1.0 - hard2) * S.softK) * S.amp.y;
}
float GZStrataHt(float t, GZStrata S) { float4 a; float2 b; return GZStrataH(t, S, a, b); }
// gullies: ridged Perlin (Blender noise, detail 0) stretched down the face; 0 .. 1 (1 in the groove)
float GZGully(float3 p, GZStrata S)
{
    float gw = max(S.gully.x, 0.5), gl = max(S.gully.y, 0.5);
    float gn = GZfbmB(p * float3(1.0 / gw, 1.0 / gl, 1.0 / gw), 0.0);
    float ridge = 1.0 - abs(gn * 2.0 - 1.0);
    return GZsmooth(S.gully.z, 1.0, ridge);
}
float GZButtress(float3 p, GZStrata S)
{
    float bw = max(S.buttress.x, 1.0), bl = max(S.buttress.y, 1.0);
    return (GZfbmB(p * float3(1.0 / bw, 1.0 / bl, 1.0 / bw) + 31.7, 0.5) - 0.5) * 2.0 * S.buttress.z;
}
// the whole carved height at p (m out of the face)
float GZStrataForm(float3 p, GZStrata S, float formK)
{
    return (GZStrataHt(GZStrataT(p, S), S) - GZGully(p, S) * S.gully.w + GZButtress(p, S)) * formK;
}

struct GZStrataOut
{
    float3 n;           // the normal turned by the carved form (same space as the inputs)
    float form;         // the carved height here (m)
    float shadow;       // the ledges' own shadow on the key: 1 lit .. 0
    float gully;        // 0 .. 1
    float4 lay; float2 lay2;
    float steep;        // the carving's share here (formK)
};
// p, n, L in ONE space (the export's own: the shaders pass positionOS and the normal / light turned into it).
// bump: how far the light turns with the form; pix: metres per pixel here (the finite difference never finer than it,
// so far away the bump averages out instead of flickering); shadowP: x on, y steps, z softness (m)
GZStrataOut GZStrataEval(float3 p, float3 n, float3 L, GZStrata S, float bump, float pix, float3 shadowP)
{
    GZStrataOut o;
    o.steep = S.steep.z + GZsmooth(S.steep.y, S.steep.x, n.y) * (1.0 - S.steep.z);
    float formK = o.steep;
    float t = GZStrataT(p, S);
    float Hs = GZStrataH(t, S, o.lay, o.lay2) * formK;
    o.gully = GZGully(p, S);
    o.form = Hs + (GZButtress(p, S) - o.gully * S.gully.w) * formK;
    o.n = n;
    o.shadow = 1.0;
    if (bump > 0.0)
    {
        float3 up = abs(n.y) < 0.98 ? float3(0, 1, 0) : float3(1, 0, 0);
        float3 T1 = normalize(cross(up, n));
        float3 T2 = cross(n, T1);
        float e = max(0.2, pix * 1.5);
        float g1 = (GZStrataForm(p + T1 * e, S, formK) - o.form) / e;
        float g2 = (GZStrataForm(p + T2 * e, S, formK) - o.form) / e;
        o.n = normalize(n - (g1 * T1 + g2 * T2) * bump);
    }
    float Ln = dot(L, n);
    if (shadowP.x > 0.0 && Ln > 0.02 && formK > 0.01)
    {
        // a ray from the carved point toward the sun: over the base plane it rises by Ln per metre, and the point of the
        // face under it moves along the bedding by dtdr; shadowed where a layer there stands higher than the ray
        float dtdr = dot(L, S.tilt) - Ln * dot(n, S.tilt);
        float hmax = (abs(S.amp.x) + abs(S.amp.y)) * formK;
        float R = clamp((hmax - Hs) / Ln, 0.0, 40.0);
        int steps = clamp((int)round(shadowP.y), 1, 12);
        float occ = 0.0;
        [loop] for (int i = 1; i <= 12; i++)
        {
            if (i > steps) break;
            float r = R * (i - 0.5) / steps;
            float hs = GZStrataHt(t + r * dtdr, S) * formK;
            occ = max(occ, saturate((hs - (Hs + r * Ln)) / max(shadowP.z, 0.01)));
        }
        o.shadow = 1.0 - occ * shadowP.x;
    }
    return o;
}

// the layers' colour as a multiplier on the rock's own (the gorge keeps its palette and its time keys): per major layer
// one of three tints (A, B, C by its hash), hard layers toward the pale band (hl.x; minor ones half), each minor layer
// +- hl.y, the gullies toward their tint; then a thin dark line along every minor layer's top (the shade under the lip),
// never narrower than a pixel and gone once the minor layers are under ~3 px
float3 GZStrataTint(GZStrataOut o, GZStrata S, float3 A, float3 B, float3 C, float3 lightBand, float2 hl, float3 gullyTint, float gullyDark,
                    float3 lineP, float3 lineTint, float pix)
{
    float h1 = o.lay.z, h2 = o.lay.w;
    float3 m = lerp(A, B, GZsmooth(0.0, 0.5, h1));
    m = lerp(m, C, GZsmooth(0.5, 1.0, h1));
    m = lerp(m, lightBand, o.lay.y * hl.x);
    m = lerp(m, lightBand, o.lay2.y * hl.x * 0.5);
    float minorK = GZramp(S.step.y / max(pix, 1e-4), 2.0, 6.0);
    m *= 1.0 + (h2 * 2.0 - 1.0) * hl.y * minorK;
    m = lerp(m, gullyTint, o.gully * gullyDark);
    // the lines: distance (m) to the nearest layer boundary, minor and major
    float w = max(lineP.y, pix * 0.8);
    float d2 = min(o.lay2.x, 1.0 - o.lay2.x) * S.step.y;
    float d1 = min(o.lay.x, 1.0 - o.lay.x) * S.step.x;
    float ln = max(GZramp(d2, w, w * 0.2) * minorK, GZramp(d1, w * lineP.z, w * lineP.z * 0.2));
    m = lerp(m, m * lineTint, saturate(ln * lineP.x) * o.steep);
    return lerp(float3(1, 1, 1), m, saturate(o.steep * 1.5));
}

// ---------------------------------------------------------------- the sandbar's grass (2026-11-25, GORGE_UNITY §8c)
// Lulu/GorgeBlade (the blades, GorgeGrass) and Lulu/GorgeGround (the floor under and beyond them) read the same globals,
// so a blade's lower part and the ground between the tufts are one colour field (TASTE "草的标准做法" 1-3). Set every
// frame by GorgeDirector from gorge.grass_* (colours linear).
float4 _GorgeGrassA;        // x translucent share, y the blade's lower share that IS the ground, z sun on the ground part without the shadow's dark (0 = all shadow), w tip fade amount
float4 _GorgeGrassB;        // x tip fade from (share of the blade), y foot length, z foot amount, w tip colour from
float4 _GorgeGrassC;        // x patch noise scale (per m), y patch lo, z patch hi, w patch amount
float4 _GorgeGrassD;        // x tip amount, y the sky share the grass sees (the canyon's walls), z the sun's share through a shadow, w brightness x
float4 _GorgeGrassE;        // x light patches lifted, y deep patches dropped (on the diffuse side), z tip colour on the diffuse side
float4 _GorgeGrassFade;     // x, y: the tufts sink into the ground between these distances (m); z wind (m at 1 m), w wind speed
float4 _GorgeGrassDryZ;     // x, y: the gorge's own z over which the grass dries (SC_GRASS_S straw), z most dryness, w 1 = blades on
float4 _GorgeGrassF;        // x: the tip fade 0 dithered on the screen (crawls when the camera moves) / 1 each blade cut at its own height;
                            // y..z: from y to z m the blades go over to the stand's seen-as-a-whole colour, by w (against the far shimmer)
float4 _GorgeGrassAvg;      // x: the floor's grass toward the blades' seen-as-a-whole colour by this, from y to z m (beyond: all of it)
float4 _GorgeGrassTrans, _GorgeGrassTrans2, _GorgeGrassBase, _GorgeGrassFoot, _GorgeGrassBaseFoot, _GorgeGrassPatchCol, _GorgeGrassTip;
float4 _GorgeGrassGround, _GorgeGrassGround2, _GorgeGrassDryTrans, _GorgeGrassDryGround;
float4x4 _GorgeWorldToLocal;   // world -> the export's own coordinates (the root's inverse)

float GZGrassPatch(float3 lp) { return GZsmooth(_GorgeGrassC.y, _GorgeGrassC.z, GZfbm(lp * _GorgeGrassC.x, 2.0)); }
float GZGrassDry(float3 lp) { return GZramp(lp.z, _GorgeGrassDryZ.x, _GorgeGrassDryZ.y) * _GorgeGrassDryZ.z; }
// the ground's colour under and between the tufts (= the blades' feet)
float3 GZGrassGround(float3 lp)
{
    float3 g = lerp(_GorgeGrassGround.rgb, _GorgeGrassGround2.rgb, GZGrassPatch(lp));
    return lerp(g, _GorgeGrassDryGround.rgb, GZGrassDry(lp));
}
// the sun at a point, its shadow kept by `keep` (1 = full shadow), a share passing tinted by the trans colour
float3 GZGrassSun(float3 p, float keep)
{
    float sh = GZShadow(p, float3(0, 1, 0));
    sh = lerp(1.0, sh, keep);
    return _GorgeSunCol.rgb * _GorgeAmbientK.y * lerp(_GorgeGrassD.z, 1.0, sh);
}
// the ground part: lit as a face looking up
float3 GZGrassGroundLight(float3 p)
{
    float3 up = float3(0, 1, 0);
    return GZGrassSun(p, 1.0 - _GorgeGrassA.z) * saturate(_GorgeSunDir.y) + GZSkyLightK(up, _GorgeGrassD.y)
         + _GorgeFillCol.rgb * _GorgeAmbientK.w * saturate(_GorgeFillDir.y);
}
// a thin blade (diffuse on the side facing the eye, translucent from behind; n faces the eye)
float3 GZGrassThin(float3 base, float3 trans, float mixT, float3 n, float3 sun)
{
    float3 L = _GorgeSunDir.xyz;
    float3 fill = _GorgeFillCol.rgb * _GorgeAmbientK.w;
    float3 front = sun * saturate(dot(n, L)) + GZSkyLightK(n, _GorgeGrassD.y) + fill * saturate(dot(n, _GorgeFillDir.xyz));
    float3 thru = sun * saturate(dot(-n, L)) + GZSkyLightK(-n, _GorgeGrassD.y) + fill * saturate(dot(-n, _GorgeFillDir.xyz));
    return base * front * (1.0 - mixT) + trans * thru * mixT;
}
// the stand seen as a whole (the floor beyond the tufts): a blade facing the eye, tilted up, at this spot's colours
float3 GZGrassAverage(float3 p, float3 lp)
{
    float pfr = GZGrassPatch(lp), dry = GZGrassDry(lp);
    float3 tr = lerp(lerp(_GorgeGrassTrans.rgb, _GorgeGrassTrans2.rgb, 0.5), _GorgeGrassPatchCol.rgb, pfr * _GorgeGrassC.w);
    tr = lerp(tr, _GorgeGrassTip.rgb, _GorgeGrassD.x * 0.4);
    tr = lerp(tr, _GorgeGrassDryTrans.rgb, dry);
    float3 base = _GorgeGrassBase.rgb * lerp(1.0 + _GorgeGrassE.x, 1.0 - _GorgeGrassE.y, pfr);
    base = lerp(base, _GorgeGrassDryGround.rgb, dry);
    float3 v = normalize(p - _WorldSpaceCameraPos);
    float2 h = -v.xz; float hl = length(h); h = hl > 1e-4 ? h / hl : float2(0, -1);
    float3 n = normalize(float3(h.x * 0.8, 0.6, h.y * 0.8));
    float3 blade = GZGrassThin(base, tr, _GorgeGrassA.x, n, GZGrassSun(p, 1.0));
    // half of what is seen of a stand is its feet, the ground
    return lerp(blade, GZGrassGround(lp) * GZGrassGroundLight(p), 0.5) * _GorgeGrassD.w;
}

// a hand-painted stroke field: three tones (-1, 0, +1) of noise stretched along `along` (len x wide m), on the plane
// (a, b) of the surface; lo / hi: where the noise turns to the dark / light tone; edge: how soft the turn
float GZStrokes(float a, float b, float len, float wide, float seed, float lo, float hi, float edge)
{
    float z = GZfbm(float3(a / max(len, 0.01), b / max(wide, 0.01), seed), 1.5);
    return GZramp(z, hi - edge, hi + edge) - GZramp(z, lo + edge, lo - edge);
}
// the same on Blender's noise (GZfbmB): BRUSH in rock_material() is noise(vec, 1, BRUSH_DETAIL 1.5); detail given
float GZStrokesB(float a, float b, float len, float wide, float seed, float lo, float hi, float edge, float detail)
{
    float z = GZfbmB(float3(a / max(len, 0.01), b / max(wide, 0.01), seed), detail);
    return GZramp(z, hi - edge, hi + edge) - GZramp(z, lo + edge, lo - edge);
}

#endif
