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
float3 GZDirect(float3 n, float3 p, float wrap, float shadowK)
{
    float ndl = dot(n, _GorgeSunDir.xyz);
    float lit = GZWrap(ndl, wrap);
    float sh = lit > 0.0 ? lerp(1.0, GZShadow(p, n), shadowK) : 0.0;
    float3 c = _GorgeSunCol.rgb * _GorgeAmbientK.y * lit * sh;
    c += _GorgeFillCol.rgb * _GorgeAmbientK.w * saturate(dot(n, _GorgeFillDir.xyz));
    return c;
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
