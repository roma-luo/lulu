// Helpers shared by the river's flat-paint shaders (Lulu/Leaf, Lulu/Flat, and the painted modes of Lulu/Water and
// Lulu/RiverGround). Docs/RIVER_PORT_PLAN.md: the Blender river (Tools/blender/river/scene_layers.py) is unlit flat
// paint, so these shaders write the colour itself, then the same air as every other Lulu shader, then (optionally)
// undo the game's tonemapper so what is written is what is on screen.
// Everything is prefixed LR so it cannot clash with the helpers each shader has of its own.
#ifndef LULU_RIVER_INCLUDED
#define LULU_RIVER_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"     // SRGBToLinear

// Blender's Map Range in SMOOTHSTEP mode (scene_layers.Nodes.ramp): 0 at lo, 1 at hi, either way round.
float LRramp(float x, float lo, float hi)
{
    float t = saturate((x - lo) / (hi - lo));
    return t * t * (3.0 - 2.0 * t);
}
float LRramp(float x, float lo, float hi, float outLo, float outHi) { return lerp(outLo, outHi, LRramp(x, lo, hi)); }

// An integer hash (PCG). Used for per-instance numbers from an instance's origin: constant over the whole instance,
// never through an interpolator (PROGRESS: fract(sin(x)*43758) on interpolated values made wood grain).
uint LRpcg(uint v)
{
    uint state = v * 747796405u + 2891336453u;
    uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
    return (word >> 22u) ^ word;
}
float LRhash3(float3 p, uint salt)
{
    int3 q = int3(floor(p * 64.0));
    uint h = LRpcg(asuint(q.x) ^ LRpcg(asuint(q.y) ^ LRpcg(asuint(q.z) + salt)));
    return (h & 0x00FFFFFFu) / 16777215.0;
}

// The gentle hash of scene_layers.wash(): a number of a number (per leaf or per slice). Its inputs here are exact
// (per instance), so it is only kept to make the same choices the Blender scene makes from the same kind of number.
float LRhsh(float x, float salt) { return frac(x * 37.719 + salt * 0.6180339887); }

// 3D gradient noise, 0..1 around 0.5, like Blender's Noise Fac. `detail` octaves on top of the first (roughness 0.5).
float3 LRgrad(float3 c)
{
    uint h = LRpcg(asuint(int(c.x)) ^ LRpcg(asuint(int(c.y)) ^ LRpcg(asuint(int(c.z)))));
    float a = (h & 0xFFFFu) / 65535.0 * 6.2831853, z = ((h >> 16) & 0xFFFFu) / 65535.0 * 2.0 - 1.0;
    float r = sqrt(saturate(1.0 - z * z));
    return float3(r * cos(a), r * sin(a), z);
}
float LRperlin(float3 p)
{
    float3 i = floor(p), f = p - i;
    float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float n000 = dot(LRgrad(i + float3(0, 0, 0)), f - float3(0, 0, 0)), n100 = dot(LRgrad(i + float3(1, 0, 0)), f - float3(1, 0, 0));
    float n010 = dot(LRgrad(i + float3(0, 1, 0)), f - float3(0, 1, 0)), n110 = dot(LRgrad(i + float3(1, 1, 0)), f - float3(1, 1, 0));
    float n001 = dot(LRgrad(i + float3(0, 0, 1)), f - float3(0, 0, 1)), n101 = dot(LRgrad(i + float3(1, 0, 1)), f - float3(1, 0, 1));
    float n011 = dot(LRgrad(i + float3(0, 1, 1)), f - float3(0, 1, 1)), n111 = dot(LRgrad(i + float3(1, 1, 1)), f - float3(1, 1, 1));
    return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y), lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
}
float LRnoise(float3 p, float detail)
{
    if (detail < 0.5) return saturate(0.5 + 0.75 * LRperlin(p));
    float sum = 0.0, amp = 1.0, norm = 0.0;
    int oct = (int)detail + 1;
    for (int k = 0; k < 4; k++)
    {
        if (k >= oct) break;
        sum += LRperlin(p) * amp; norm += amp;
        amp *= 0.5; p *= 2.0;
    }
    return saturate(0.5 + 0.75 * sum / norm);
}

// hue shift of a linear colour by `dh` turns (Blender's Hue/Saturation node, hue only)
float3 LRhueShift(float3 c, float dh)
{
    float4 K = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
    float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
    float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
    float d = q.x - min(q.w, q.y);
    float e = 1.0e-10;
    float3 hsv = float3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
    hsv.x = frac(hsv.x + dh);
    float3 rgb = saturate(abs(frac(hsv.x + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
    return hsv.z * lerp(float3(1, 1, 1), rgb, hsv.y);
}

// The inverse of URP's Neutral tonemapper (PostFX uses Neutral; the Blender river is rendered with Standard, no
// curve). A linear colour put through this and then through the tonemapper comes out as it went in, up to ~0.97.
float3 LRNeutralInverse(float3 y)
{
    const float a = 0.2, b = 0.29, c = 0.24, d = 0.272, e = 0.02, f = 0.3;
    const float ws = 1.31338;                          // 1 / curve(5.3), the white level
    y = min(max(y, 0.0), 0.97) / ws;
    float3 s = y + e / f;
    float3 A = a * (s - 1.0), B = b * (s - c), Cc = d * (f * s - e);
    float3 disc = max(B * B - 4.0 * A * Cc, 0.0);
    float3 u = (-B - sqrt(disc)) / (2.0 * A);
    return max(u, 0.0) / ws;
}

// The leaves breathe (STYLE §5) and bend with the wind (J05), worked out here so the C# side can keep every leaf's
// matrix fixed (RiverLife's static buckets, 2026-11-14 stage 3a). A small turn of the vertex about the leaf's own origin:
// about world x by the sway, and 0.4 of it about world z. _LuluLeafSway (global) is 0 on the old per-frame path.
float _LuluLeafSway, _LuluWindBend, _LuluTime;
float3 LRSway(float3 positionWS, float3 originWS, float swayDeg)
{
    float k = swayDeg * _LuluLeafSway;
    if (k <= 0.0) return positionWS;
    float a = (sin(_LuluTime * 0.6 + originWS.z * 0.11 + originWS.x * 0.07) * k + _LuluWindBend * 10.0 * _LuluLeafSway) * 0.0174533;
    float3 r = positionWS - originWS;
    r = float3(r.x, r.y - a * r.z, r.z + a * r.y);                // about x
    r = float3(r.x - 0.4 * a * r.y, r.y + 0.4 * a * r.x, r.z);    // about z
    return originWS + r;
}

// Near the eye a leaf or a flower dissolves (an ordered dither, clip()), so the camera riding behind the boat through
// the narrow stream looks past what it passes through instead of into a wall of green (2026-11-14). `a`..`b` metres.
void LRNearFade(float3 positionWS, float4 positionCS, float a, float b)
{
    if (b <= 0.0) return;
    float d = distance(positionWS, _WorldSpaceCameraPos);
    float k = saturate((d - a) / max(b - a, 1e-3));
    if (k >= 1.0) return;
    // (stage 3b) a hash of the pixel, not the 4x4 Bayer matrix: at 1:1 the ordered dither was a fine regular net over
    // the leaf; this is an unordered grain that the painterly pass and the eye take as a dissolve
    uint2 p = uint2(positionCS.xy);
    float h = (LRpcg(p.x * 1973u + LRpcg(p.y + 7919u)) & 0xFFFFu) / 65535.0;
    clip(k - h);
}

// The air (same as LuluToon's LuluAerial) and the screen match, as the last two steps of every river shader.
// Globals set by TimeOfDay: _LuluAerial, _LuluAerialSun, _LuluSunDir, _LuluMist (declared by the including shader).
float3 LRFinish(float3 col, float3 positionWS, float airMax, float screenMatch)
{
    float3 toSurface = positionWS - _WorldSpaceCameraPos;
    float dist = length(toSurface);
    float amount = min(1.0 - exp(-max(dist - _LuluMist.w, 0.0) * _LuluAerial.a), airMax);
    float towardsSun = saturate(dot(toSurface / max(dist, 1e-4), normalize(_LuluSunDir.xyz)));
    float3 air = lerp(_LuluAerial.rgb, _LuluAerialSun.rgb, pow(towardsSun, 5.0) * _LuluAerialSun.a);
    col = lerp(col, air, amount);
    return lerp(col, LRNeutralInverse(col), screenMatch);
}

#endif
