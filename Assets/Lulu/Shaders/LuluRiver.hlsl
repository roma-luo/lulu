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
// the Sound Garden (SoundGarden.cs): z = share of the breathing held back before the scene's sounds are collected,
// w = degrees of the dance on the beat, y = its phase. Declared in AlpinePlant.hlsl too: guard against a double declaration
#ifndef LULU_GROOVE_DECLARED
#define LULU_GROOVE_DECLARED
float4 _LuluGroove;
#endif
#include "LuluGroove.hlsl"

// the breathing and the wind (and Eva's dance, eva = true), the wind's two terms scaled by `windK` (1 = as they always were)
float3 LRSwayCore(float3 positionWS, float3 originWS, float swayDeg, float windK, bool eva)
{
    // (the share held back before collecting: Eva's in her version, the json's general.hold in the fluid one; equal by default)
    float k = swayDeg * _LuluLeafSway * (1.0 - saturate(eva ? _LuluGroove.z : _LuluGrooveT.z)) * windK;
    float groove = (eva && swayDeg > 0.0) ? _LuluGroove.w * sin(_LuluGroove.y + (originWS.z * 0.11 + originWS.x * 0.07) * 2.2) : 0.0;
    if (k <= 0.0 && groove == 0.0) return positionWS;
    float a = (sin(_LuluTime * 0.6 + originWS.z * 0.11 + originWS.x * 0.07) * k + _LuluWindBend * 10.0 * _LuluLeafSway * windK + groove) * 0.0174533;
    float3 r = positionWS - originWS;
    r = float3(r.x, r.y - a * r.z, r.z + a * r.y);                // about x
    r = float3(r.x - 0.4 * a * r.y, r.y + 0.4 * a * r.x, r.z);    // about z
    return originWS + r;
}

// (Sound Garden, fluid: GrooveFluid.cs; PAINTERLY_RECIPE §11) the leaves woken by the lapping water (leaves.slot):
//   A x radial wave (share of the radius, at the rim), y the two-lobe wave round the rim (share), z tilt (degrees), w slot
//   B x phase (cycles, CPU), y lag navel -> rim (cycles), z the rim's lobes' turn (cycles, CPU), w a pad's rim wave (m)
//   C x how much of the wind gives way as it wakes, y crest gain (motion x (1 + crest y)), z crest colour lift, w -
float4 _LuluGrooveLeafA, _LuluGrooveLeafB, _LuluGrooveLeafC;
// the vertical movement of one point of a woken leaf; keeps the reach (the edge rising pulls in a little)
float3 LRLeafFluid(float3 p, float3 origin, float swayDeg, float awake, float crest)
{
    float3x3 m = (float3x3)UNITY_MATRIX_M;
    float3 cx = float3(m[0][0], m[1][0], m[2][0]), cy = float3(m[0][1], m[1][1], m[2][1]), cz = float3(m[0][2], m[1][2], m[2][2]);
    float R = max(length(cx), 1e-3);
    float3 up = normalize(cy), ax = cx / R, az = normalize(cz);
    float3 rel = p - origin;
    float h = dot(rel, up);
    float3 pl = rel - up * h;
    float pr = length(pl);
    float rn = saturate(pr / R);
    float ang = atan2(dot(pl, az), dot(pl, ax));
    float ph = _LuluGrooveLeafB.x + LGFieldPhase(origin.xz);
    float b = LGBreath(ph - _LuluGrooveLeafB.y * rn);
    float lobes = sin(2.0 * ang + 6.2831853 * _LuluGrooveLeafB.z) * (0.6 + 0.4 * b);
    float dy;
    if (swayDeg > 0.0)
    {
        float tiltDir = LRhash3(origin, 5u) * 6.2831853;
        dy = _LuluGrooveLeafA.x * R * rn * rn * b
           + _LuluGrooveLeafA.y * R * rn * rn * rn * lobes
           + tan(radians(_LuluGrooveLeafA.z)) * pr * cos(ang - tiltDir) * LGBreath(ph + 0.25);
    }
    else dy = _LuluGrooveLeafB.w * rn * rn * rn * lobes;
    dy *= awake * (1.0 + crest * _LuluGrooveLeafC.y);
    float keep = pr > 1e-5 ? sqrt(max(pr * pr - dy * dy, 0.0)) / pr : 1.0;
    return origin + up * (h + dy) + pl * keep;
}

float3 LRSway(float3 positionWS, float3 originWS, float swayDeg)
{
    if (_LuluGrooveFluid < 0.5) return LRSwayCore(positionWS, originWS, swayDeg, 1.0, true);
    int slot = LGSlot(_LuluGrooveLeafA.w);
    float awake = LGAwake(slot, originWS);
    float3 p = LRSwayCore(positionWS, originWS, swayDeg, 1.0 - awake * saturate(_LuluGrooveLeafC.x), false);
    if (awake <= 0.0) return p;
    return LRLeafFluid(p, originWS, swayDeg, awake, LGCrest(slot, originWS));
}
// the faint lift of a woken leaf's colour while the wake's crest passes it (0 = none)
float LRLeafGlow(float3 originWS)
{
    if (_LuluGrooveFluid < 0.5 || _LuluGrooveLeafC.z <= 0.0) return 0.0;
    return LGCrest(LGSlot(_LuluGrooveLeafA.w), originWS) * _LuluGrooveLeafC.z;
}

// Near the eye a leaf or a flower dissolves (an ordered dither, clip()), so the camera riding behind the boat through
// the narrow stream looks past what it passes through instead of into a wall of green (2026-11-14). `a`..`b` metres.
// (§10) In the middle of the picture, where the boat and Lulu are, a leaf dissolves from further off: _LuluNearCentre
// (x a, y b metres there; z, w the middle's centre on screen, 0..1 from the bottom left), _LuluNearShape (x, y its half
// width and height, z how soft its edge, w 1 = on). At the edges the material's own a..b stays: a leaf there is a frame.
float4 _LuluNearCentre, _LuluNearShape, _LuluNearGrain;
void LRNearFade(float3 positionWS, float4 positionCS, float a, float b)
{
    if (b <= 0.0) return;
    if (_LuluNearShape.w > 0.5)
    {
        float2 uv = positionCS.xy / _ScreenParams.xy;
        uv.y = 1.0 - uv.y;                                   // (pixel rows count from the top)
        float2 e = (uv - _LuluNearCentre.zw) / max(_LuluNearShape.xy, 1e-3);
        float m = 1.0 - smoothstep(1.0 - _LuluNearShape.z, 1.0, length(e));
        a = lerp(a, _LuluNearCentre.x, m); b = lerp(b, _LuluNearCentre.y, m);
    }
    float d = distance(positionWS, _WorldSpaceCameraPos);
    float k = saturate((d - a) / max(b - a, 1e-3));
    if (k >= 1.0) return;
    // (stage 3b) a hash of the pixel, not the 4x4 Bayer matrix: at 1:1 the ordered dither was a fine regular net over
    // the leaf; this is an unordered grain that the painterly pass and the eye take as a dissolve
    uint2 p = uint2(positionCS.xy);
    float h = (LRpcg(p.x * 1973u + LRpcg(p.y + 7919u)) & 0xFFFFu) / 65535.0;
    // (§10) on the river (_LuluNearShape.w), soft blobs _LuluNearGrain.x pixels across instead of single pixels: the wider
    // dissolve in the middle as single pixels was a patch of sand on the leaf (run river21); as blobs it is a ragged
    // painted-out edge. _LuluNearGrain.y: how much of the pixel grain stays.
    if (_LuluNearShape.w > 0.5 && _LuluNearGrain.x > 0.5)
    {
        // two octaves of value noise on a turned lattice (one octave on the pixel grid gave square steps, run river22);
        // narrowed round 0.5 by _LuluNearGrain.z, so the cut follows the distance (a curve across the leaf) and only wavers
        float2 q = positionCS.xy / _LuluNearGrain.x;
        float n = 0.0, w = 0.0, amp = 1.0;
        [unroll] for (int o = 0; o < 2; o++)
        {
            float2 r = float2(q.x * 0.866 - q.y * 0.5, q.x * 0.5 + q.y * 0.866) + o * 17.3;
            uint2 i0 = uint2(floor(r) + 4096.0);
            float2 f = frac(r); f = f * f * (3.0 - 2.0 * f);
            #define LRN(dx, dy) ((LRpcg((i0.x + dx) * 1973u + LRpcg(i0.y + dy + 7919u)) & 0xFFFFu) / 65535.0)
            n += amp * lerp(lerp(LRN(0u, 0u), LRN(1u, 0u), f.x), lerp(LRN(0u, 1u), LRN(1u, 1u), f.x), f.y);
            #undef LRN
            w += amp; amp *= 0.5; q *= 2.13;
        }
        n = 0.5 + (n / w - 0.5) * _LuluNearGrain.z;
        h = lerp(n, h, _LuluNearGrain.y);
    }
    clip(k - h);
}

// (§11.7, A) In the real light the near leaves do not dissolve (the grain of holes read as eaten-away patches on the dark
// leaves): a whole leaf (or flower head) shrinks smoothly about its own navel / origin as its nearest edge comes close to
// the eye, and a stem thins to its axis, so every edge stays a clean painted edge. Same two tiers as LRNearFade: further
// off in the middle of the picture (where the boat is), close at the edges (a leaf there stays a frame).
//   _RiverNear: x on (0 = the old dissolve; RiverLight sets on x the light's weight), y / z the middle's a..b (m), w the
//   smallest it shrinks to (share); _RiverNearB: x / y the edges' a..b (m), z how much of the radius counts for the nearest
//   edge, w how soft (power on the ease: 1 = smoothstep, up = it stays fuller longer then goes faster)
float4 _RiverNear, _RiverNearB;
float LRNearMask(float3 positionWS)
{
    if (_LuluNearShape.w < 0.5) return 0.0;
    float4 cs = TransformWorldToHClip(positionWS);
    if (cs.w <= 1e-3) return 0.0;
    float2 uv = cs.xy / cs.w * 0.5 + 0.5;
    if (_ProjectionParams.x < 0.0) uv.y = 1.0 - uv.y;
    float2 e = (uv - _LuluNearCentre.zw) / max(_LuluNearShape.xy, 1e-3);
    return 1.0 - smoothstep(1.0 - _LuluNearShape.z, 1.0, length(e));
}
// the scale (1 = whole) for something whose nearest part is dNear metres from the eye, its middle at `at`
// (§11.24) under the water the near thinning and the near dissolve are off (RiverLight: _RiverUnder x under.near_off): a stem passing
// close to the look-up camera thinned to nothing where it was nearest and was left as two pieces, its lower end hanging in the water
float _RiverNearOff;
float LRNearScale(float dNear, float3 at)
{
    if (_RiverNear.x <= 1e-3 || _RiverNearOff > 0.5) return 1.0;
    float m = LRNearMask(at);
    float a = lerp(_RiverNearB.x, _RiverNear.y, m), b = lerp(_RiverNearB.y, _RiverNear.z, m);
    float k = saturate((dNear - a) / max(b - a, 1e-3));
    k = 1.0 - pow(max(1.0 - k * k * (3.0 - 2.0 * k), 0.0), max(_RiverNearB.w, 0.1));
    return lerp(1.0, lerp(_RiverNear.w, 1.0, k), saturate(_RiverNear.x));
}
bool LRNearDissolve() { return _RiverNear.x < 0.5 && _RiverNearOff <= 0.5; }

// (§11.7, U2) the banks' humps: RiverCourse.BankRollAt, the same numbers (RiverLight hands over RiverCourse.Roll*):
// _RiverRollA x height (m, 0 = flat), y size (m), z metres past the shore line where they begin; _RiverRollZ: Wild's z ramps
float4 _RiverRollA, _RiverRollZ;
float LRBankRoll(float x, float z, float d)
{
    if (_RiverRollA.x <= 0.0 || d <= _RiverRollA.z) return 0.0;
    float s = max(_RiverRollA.y, 0.1);
    float n = sin(x / s + 0.7 * sin(z / (s * 1.3))) * sin(z / (s * 0.8) + 1.9) + 0.5 * sin(x / (s * 0.45) + z / (s * 0.6) + 0.4);
    float hump = max(-0.2, n / 1.5);
    float wild = LRramp(z, _RiverRollZ.x, _RiverRollZ.y) * (1.0 - LRramp(z, _RiverRollZ.z, _RiverRollZ.w));
    return _RiverRollA.x * hump * LRramp(d, _RiverRollA.z, _RiverRollA.z + 2.5) * (1.0 + 0.04 * min(d, 12.0)) * wild;
}
// lifts a valley vertex (world) and turns its normal to the humps' slope
void LRBankRollVertex(inout float3 positionWS, inout float3 normalWS, float d)
{
    if (_RiverRollA.x <= 0.0) return;
    float h = LRBankRoll(positionWS.x, positionWS.z, d);
    if (h == 0.0 && d <= _RiverRollA.z) return;
    const float e = 0.25;
    float gx = (LRBankRoll(positionWS.x + e, positionWS.z, d) - LRBankRoll(positionWS.x - e, positionWS.z, d)) / (2.0 * e);
    float gz = (LRBankRoll(positionWS.x, positionWS.z + e, d) - LRBankRoll(positionWS.x, positionWS.z - e, d)) / (2.0 * e);
    positionWS.y += h;
    float3 n = normalize(normalWS);
    float ny = max(n.y, 0.2);
    normalWS = normalize(float3(n.x / ny - gx, 1.0, n.z / ny - gz));
}

// ---- the darks under the leaves (Docs/RIVER_PORT_PLAN.md §9; the Blender river's build_dark_map() / dark_apply())
// RiverLife draws a map straight down over the river: R = the height (above the water) of the highest leaf plane over a
// spot, G = the same for the leaves whose navel is lower than DARK_LOW_CUT (empty: -2 m). A surface lower than that by
// more than the margin goes towards the dark colour, with the clear curved edge of the leaf above. Globals (RiverLife,
// from Resources/River/dark_look.asset, written by RiverLook):
//   _LuluDarkBox (x0, z0, 1 / width, 1 / depth: world metres), _LuluDarkA (strength (0 = off, also when not on the
//   river), margin, soft, reach), _LuluDarkB (low z from, low z to, z fade from, z fade to), _LuluDarkC (high, keep,
//   the water's height, -), _LuluDarkD (the bank's share, the water's share), _LuluDarkColour, _LuluDarkWaterColour,
//   _LuluDarkStemLit.
TEXTURE2D(_LuluDarkMap); SAMPLER(sampler_LuluDarkMap);
float4 _LuluDarkBox, _LuluDarkA, _LuluDarkB, _LuluDarkC, _LuluDarkD, _LuluDarkColour, _LuluDarkWaterColour, _LuluDarkStemLit;
// the dark cool depth (LIGHT_DEPTH*): x amount (0 = off), y from, z to (metres from the eye)
float4 _LuluRiverDepth, _LuluRiverDepthColour;

// how far a surface at positionWS is pushed into the dark, for a material whose own share is k. low: by the low leaves
// only (the water, the pads); reach: a leaf, darkened only by a leaf close over it (or anything when it is low down)
float LRDarkAmount(float3 positionWS, float k, bool low, bool reach)
{
    if (_LuluDarkA.x <= 0.0 || k <= 0.0) return 0.0;
    float2 uv = (positionWS.xz - _LuluDarkBox.xy) * _LuluDarkBox.zw;
    if (any(uv < 0.0) || any(uv > 1.0)) return 0.0;
    float2 hh = SAMPLE_TEXTURE2D_LOD(_LuluDarkMap, sampler_LuluDarkMap, uv, 0).rg;
    float z = positionWS.y - _LuluDarkC.z;
    float over = (low ? hh.y : hh.x) - z;
    float cover = LRramp(over, _LuluDarkA.y, _LuluDarkA.y + _LuluDarkA.z);
    if (reach)
    {
        float nearR = LRramp(over, _LuluDarkA.w + _LuluDarkA.z, _LuluDarkA.w);
        float lowZ = LRramp(z, _LuluDarkB.y, _LuluDarkB.x);
        cover *= max(nearR, lowZ);
    }
    float zk = LRramp(z, _LuluDarkB.z, _LuluDarkB.w, 1.0, _LuluDarkC.x);
    return cover * zk * min(1.0, _LuluDarkA.x * k);
}

// col pushed `amount` of the way to the dark (a little of its own colour kept); stem: an ochre stem becomes the lit line
float3 LRDark(float3 col, float amount, float3 darkC, bool stem)
{
    if (amount <= 0.0) return col;
    float3 target = lerp(darkC, col, _LuluDarkC.y);
    if (stem)
    {
        float vv = max(col.r, max(col.g, col.b));
        target = lerp(target, lerp(_LuluDarkStemLit.rgb, col, 0.35), LRramp(vv, 0.42, 0.55));
    }
    return lerp(col, target, amount);
}

// the dark cool depth: after the air, everything goes towards the depth colour with distance (linear, as the compositor's)
float3 LRDepth(float3 col, float dist)
{
    if (_LuluRiverDepth.x <= 0.0) return col;
    float k = saturate((dist - _LuluRiverDepth.y) / max(_LuluRiverDepth.z - _LuluRiverDepth.y, 1e-3)) * _LuluRiverDepth.x;
    return lerp(col, _LuluRiverDepthColour.rgb, k);
}

// ---- the real light (Docs/RIVER_PORT_PLAN.md §11, 2026-11-22). Every global here is set by RiverLight (C#) from its
// defaults (the Blender stream, Tools/blender/river/scene_underwater.py STREAM) and the -river-tune file; all linear.
// _LuluRiverLit is the switch: 0 = the flat paint above, exactly as before (and everywhere outside the river chapter),
// 1 = lit for real; between, the two are mixed (the 1.5 s fade in and out of the chapter). It is a global number, not a
// shader keyword, so no variant can be stripped from a build. The parts that need the shadow map are in
// LuluRiverLight.hlsl (forward passes only).
float _LuluRiverLit;
float4 _RiverSunDir;                              // xyz: towards the sun
float4 _RiverSunCol;                              // the sun on a white face square to it (Cycles: strength / pi x colour)
float4 _RiverSkyUp, _RiverSkySide, _RiverSkyDown; // the sky's light on a face looking up / sideways / down (colour x strength)
float4 _RiverSkyCover;                            // x: share of the sky's light left under a leaf, y: margin (m), z: soft (m), w: 1 = on
float4 _RiverSkyCoverTint;                        // the colour of what is left (sky through leaves: blue-green)
float4 _RiverAirA;                                // x: AIR, y: AIR_START (m), z: AIR_DIST (m), w: AIR_LOW_TOP (m over the water)
float4 _RiverAirCol, _RiverAirLow;                // AIR_COLOUR (high), AIR_LOW (at the water)
float4 _RiverAirB;                                // x: how much the old canopy air is kept in real light (0 = none), y: the water's share of the air

// the sky's light on a face whose normal is n
float3 LRSkyAt(float3 n)
{
    return n.y >= 0.0 ? lerp(_RiverSkySide.rgb, _RiverSkyUp.rgb, n.y) : lerp(_RiverSkySide.rgb, _RiverSkyDown.rgb, -n.y);
}

// how far a point is under the leaves (0 open .. 1 covered), from the darks' map (the highest leaf over each spot);
// it takes away the sky's light there, as the roof does in Cycles. Independent of the darks' own strength.
// how far (m) the highest leaf over a point is above it (from the darks' map; 0 outside it or with nothing over it)
float LRCoverOver(float3 positionWS)
{
    float2 uv = (positionWS.xz - _LuluDarkBox.xy) * _LuluDarkBox.zw;
    if (any(uv < 0.0) || any(uv > 1.0) || _LuluDarkBox.z <= 0.0) return 0.0;
    float hh = SAMPLE_TEXTURE2D_LOD(_LuluDarkMap, sampler_LuluDarkMap, uv, 0).r;
    return max(hh - (positionWS.y - _LuluDarkC.z), 0.0);
}
// (2nd pass) a continuous cover, not on / off: it comes in softly past the margin and keeps deepening the further under
// the roof a point is (_RiverSkyDepth.x m for ~63 %), so the dark under the leaves goes deeper towards the stems and the bank
float4 _RiverSkyDepth;                            // x: metres under the roof for ~63 % of the cover (0 = all at once, as the first pass)
float LRSkyCover(float3 positionWS)
{
    if (_RiverSkyCover.w < 0.5) return 0.0;
    float over = LRCoverOver(positionWS);
    float c = LRramp(over, _RiverSkyCover.y, _RiverSkyCover.y + max(_RiverSkyCover.z, 1e-3));
    if (_RiverSkyDepth.x > 0.0) c *= 1.0 - exp(-max(over - _RiverSkyCover.y, 0.0) / _RiverSkyDepth.x) * 0.999;
    return c;
}
float3 LRSkyK(float3 positionWS)
{
    return lerp(float3(1, 1, 1), _RiverSkyCoverTint.rgb * _RiverSkyCover.x, LRSkyCover(positionWS));
}

// the Blender stream's air (cycles_kit.fog(), over the water): by the distance from the eye past AIR_START, AIR of the
// way to the air's colour, deep blue-green low among the stems going to the warm yellow-green higher up
float3 LRAir(float3 col, float3 positionWS, float k)
{
    float dist = distance(positionWS, _WorldSpaceCameraPos);
    float far = max(dist - _RiverAirA.y, 0.0);
    float a = (1.0 - exp(-far / max(_RiverAirA.z, 0.1))) * _RiverAirA.x * k;
    float3 air = lerp(_RiverAirLow.rgb, _RiverAirCol.rgb, LRramp(positionWS.y - _LuluDarkC.z, 0.0, max(_RiverAirA.w, 0.1)));
    return lerp(col, air, saturate(a));
}

// ---- (§11.13) under the water: the camera below the surface (_RiverUnder, set by RiverLight from the camera's height).
// The Blender under-water picture (Tools/blender/river/scene_underwater.py LOOK block, cycles_kit.fog / fog_colour): along
// the stretch of the eye's ray that is in the water, things go into the water's own colour (WATER_SHALLOW near the top ..
// WATER_DEEP down, looking flat along the water counts as deep), with a glow towards the sun; things deep down are darker
// (DEPTH_DARKEN). The shafts: a few points along the ray each look up the sun's line to the top; where no leaf is over
// that spot (the darks' map, soft) the light comes down and is scattered back: wide soft shafts from the gap, no grain.
float _RiverUnder;
float4 _RiverUnderShallow, _RiverUnderDeep;   // rgb (linear)
float4 _RiverUnderA;                          // x VISIBILITY (m), y FOG_DEPTH (m), z DEPTH_DARKEN, w the water's top (world y)
float4 _RiverUnderGlow;                       // rgb x GLOW, w GLOW_WIDTH
float4 _RiverUnderSun;                        // xyz towards the sun under the water, w -
float4 _RiverUnderShaft;                      // rgb x strength
float4 _RiverUnderB;                          // x shaft reach (m along the ray), y shaft fall-off (m down), z how open a spot must be (m of leaf over it for none), w the beams' noise scale (per m)

float4 _RiverUnderUp;                         // rgb looking up into the water (linear)
float4 _RiverUnderD;                          // x things under the water: their own light kept (the rest is the water's), y toon: light all round, z toon: light from above, w toon: rim against the top
float4 _RiverUnderE;                          // x the bed's fog (x VISIBILITY's rate), y toon: light through thin parts (x _Translucency), z the gap's glow width (x its radius), w the gap's glow on the top
float4 _RiverUnderGap;                        // xyz the gap's middle on the top, w its radius (m)
float4 _RiverUnderF;                          // (§11.14) x ripples / wake seen from below, y fog on things over the water (x), z leaves seen from below: light through, w how much
// the top seen from under the water: x window edge (|cos|), y what is above x, z blur (px), w ripple bending; opening rgb, a how much
float4 _RiverUnderC, _RiverUnderOpen;
// (§11.15) warm light under the water, set by Chapter3River while the fall runs (w 0 = none):
// A the oranges gathered under the boat (xyz middle, w radius; colour rgb, w plank width), R the boat's right (xyz), w the seams' darkness
// B the flower's heart lit from inside (xyz, w radius; colour rgb)
float4 _RiverUnderSpotA, _RiverUnderSpotAC, _RiverUnderBoatR, _RiverUnderSpotB, _RiverUnderSpotBC;
// (§11.19) the water's top seen from below breaks into ripples: painted crescents, not a caustic net.
// A x scale (per m), y how drawn out along the wave (x), z the main direction (deg), w drift (m/s)
// B x threshold (0..1: up = fewer, smaller), y edge softness, z the crescent's bite (m), w how far the ripples bend what is seen (screen)
// C x the opening's edge: dark crescents, y inside the opening: faint dark marks, z on the dark water outside: bright marks, w the ring (x gap radius)
// D x the ring's width (x gap radius), y nothing at the very middle (x gap radius), z gone by this far out (x gap radius), w a second layer's turn (deg)
float4 _RiverUnderRipA, _RiverUnderRipB, _RiverUnderRipC, _RiverUnderRipD;

// one layer: blobs drawn out along the direction, and the crescent each one leaves (the blob minus itself pushed along by the bite)
void LRRipLayer(float2 xz, float ang, inout float blob, inout float cres)
{
    float2 d = float2(cos(ang), sin(ang)), n = float2(-d.y, d.x);
    float sc = max(_RiverUnderRipA.x, 0.01), st = max(_RiverUnderRipA.y, 0.1);
    float t = _LuluTime * _RiverUnderRipA.w;
    float u = dot(xz, d), v = dot(xz, n);
    float3 q = float3((u + t) * sc / st, v * sc, _LuluTime * 0.07);
    float th = _RiverUnderRipB.x, sf = max(_RiverUnderRipB.y, 0.005);
    float a = LRramp(LRnoise(q, 0.0), th - sf, th + sf);
    float b = LRramp(LRnoise(q + float3(_RiverUnderRipB.z * sc / st, 0.0, 0.0), 0.0), th - sf, th + sf);
    blob = max(blob, a);
    cres = max(cres, a * (1.0 - b));
}

// the ripples at a point of the top: blob (0..1) and crescent (0..1)
void LRRipples(float2 xz, out float blob, out float cres)
{
    blob = 0.0; cres = 0.0;
    float a0 = radians(_RiverUnderRipA.z);
    LRRipLayer(xz, a0, blob, cres);
    LRRipLayer(xz * 1.37 + 11.3, a0 + radians(_RiverUnderRipD.w), blob, cres);
}

float4 _RiverUnderG;                          // (§11.15) x stems and reeds out of the water seen from below: their brightness kept, y the most light a thing under the water keeps (luminance), z a petal's root: its share of light

// the water's own colour along a ray: bright looking up, deep teal looking along, deep blue-black looking down; a glow towards the gap
float3 LRUnderColour(float3 dir, float z)
{
    // (the bright only near straight up; the deep already a little below level)
    float up = LRramp(dir.y, 0.3, 1.0);
    float down = LRramp(-dir.y, -0.15, 0.55);
    float3 wc = lerp(_RiverUnderShallow.rgb, _RiverUnderUp.rgb, up * up);
    wc = lerp(wc, _RiverUnderDeep.rgb, down);
    float3 toGap = _RiverUnderGap.w > 0.0 ? normalize(_RiverUnderGap.xyz - _WorldSpaceCameraPos) : _RiverUnderSun.xyz;
    float g = LRramp(dot(dir, toGap), 1.0 - 1.6 * max(0.02, _RiverUnderGlow.w), 1.0);
    return wc + _RiverUnderGlow.rgb * g * g;
}

// objK: how much of a thing's own colour is kept under the water (it is lit by the water, not by the sun); fogK: x the fog's rate
// (§11.23) the glide flower under the water (Lulu/Toon with _PetalHead): its own colour, light through its thin edges, how much
// water it lets over it and how bright it may stay. Col: rgb petal colour (linear), a how much of it instead of the texture's;
// Thru: rgb light through (linear), a strength; E: x fog (x the water's), y the brightness cap under water (luminance), z the heart's
// light on the petals' inner side (x), w how bright the water's light makes them (x its luminance)
float4 _RiverPetalCol, _RiverPetalThru, _RiverPetalE;

float3 LRUnderCoreCap(float3 col, float3 positionWS, float objK, float fogK, float cap);
float3 LRUnderCore(float3 col, float3 positionWS, float objK, float fogK) { return LRUnderCoreCap(col, positionWS, objK, fogK, _RiverUnderG.y); }

float3 LRUnderCoreCap(float3 col, float3 positionWS, float objK, float fogK, float cap)
{
    float3 cam = _WorldSpaceCameraPos;
    float3 v = positionWS - cam;
    float dist = length(v);
    float3 dir = v / max(dist, 1e-4);
    float top = _RiverUnderA.w;
    float under = LRramp(top - positionWS.y, -0.02, 0.12);          // the point itself is under the water
    // only the part of the ray under the water counts (a leaf over the water is seen through the surface)
    float distW = positionWS.y > top ? dist * saturate((top - cam.y) / max(positionWS.y - cam.y, 1e-4)) : dist;
    float3 c = col * lerp(1.0, objK, under);
    // (§11.15) under the water nothing is lit by the sun above as brightly as over it: a thing's light is capped (under.obj_cap),
    // softly (the foot of a sunlit reed just under the top read as a white needle)
    float cl = dot(c, float3(0.3, 0.59, 0.11));
    c *= lerp(1.0, min(1.0, cap / max(cl, 1e-4)), under);
    c *= lerp(1.0, 1.0 - _RiverUnderA.z, saturate((top - min(positionWS.y, top)) / max(_RiverUnderA.y, 0.1)));
    // things over the water (the leaves, the sky through the top) keep more of their own colour (§11.14: their light through)
    float f = 1.0 - exp(-distW * fogK * lerp(1.0, _RiverUnderF.y, 1.0 - under) / max(_RiverUnderA.x, 0.1));
    c = lerp(c, LRUnderColour(dir, min(positionWS.y, top) - top), f);
    // the shafts
    if (dot(_RiverUnderShaft.rgb, float3(1, 1, 1)) > 0.0)
    {
        float reach = min(distW, max(_RiverUnderB.x, 0.1));
        float3 L = _RiverUnderSun.xyz;
        float sh = 0.0;
        [unroll] for (int k = 0; k < 2; k++)
        {
            float3 q = cam + dir * (reach * (k + 0.5) / 2.0);
            float down = max(top - q.y, 0.0);
            float3 s = q + L * (down / max(L.y, 0.2));
            s.y = top;
            float open = 1.0 - LRramp(LRCoverOver(s), 0.2, max(_RiverUnderB.z, 0.3));
            // beams, not a sheet: the light comes through in wide soft bands (a slow noise on the top)
            // (two cheap crossing waves, not noise: two taps of it cost ~25 fps under the water)
            float2 bw = s.xz * _RiverUnderB.w;
            float beam = LRramp(sin(bw.x * 2.1 + bw.y * 0.7 + _LuluTime * 0.08) * sin(bw.x * 0.6 - bw.y * 1.7 + 1.3 - _LuluTime * 0.05), 0.3, 0.75);
            sh += open * beam * exp(-down / max(_RiverUnderB.y, 0.1));
        }
        sh *= 0.5;
        c += _RiverUnderShaft.rgb * sh * (1.0 - exp(-reach / max(_RiverUnderB.x * 0.5, 0.1)));
    }
    return c;
}

float3 LRUnder(float3 col, float3 positionWS)
{
    if (_RiverUnder <= 0.001) return col;
    return lerp(col, LRUnderCore(col, positionWS, _RiverUnderD.x, 1.0), _RiverUnder);
}
// the bed and the banks: thicker water (they melt into it a few metres off)
// (§11.25) the bed and the pool's sides seen from under the water: they took the water's colour for the eye's direction alone, so a
// near side wall was one flat dark block. H: x the least of the water's colour on them, y lift near the top (x the up colour), z how far
// under the top the lift reaches (m), w extra dark with depth; I: x unevenness (a slow mottle on the lift and the dark), y its size (per m)
float4 _RiverUnderH, _RiverUnderI;
float3 LRUnderBed(float3 col, float3 positionWS)
{
    if (_RiverUnder <= 0.001) return col;
    float3 c = LRUnderCore(col, positionWS, _RiverUnderD.x, max(_RiverUnderE.x, 0.1));
    if (_RiverUnderH.x + _RiverUnderH.y + _RiverUnderH.w > 0.0001)
    {
        float3 dir = normalize(positionWS - _WorldSpaceCameraPos);
        float top = _RiverUnderA.w, depth = max(top - positionWS.y, 0.0);
        float mott = _RiverUnderI.x > 0.0 ? (LRnoise(float3(positionWS.xz * _RiverUnderI.y, positionWS.y * _RiverUnderI.y * 0.7), 1.0) - 0.5) * 2.0 * _RiverUnderI.x : 0.0;
        c = lerp(c, LRUnderColour(dir, -depth), _RiverUnderH.x);                                       // at least this much water
        float lift = saturate(1.0 - depth / max(_RiverUnderH.z, 0.1) + mott);                          // brighter near the top (ragged)
        c += _RiverUnderUp.rgb * _RiverUnderH.y * lift * lift;
        c *= 1.0 - _RiverUnderH.w * saturate(depth / max(_RiverUnderA.y, 0.1) - mott * 0.5);           // down into the dark
    }
    return lerp(col, c, _RiverUnder);
}


// The air (same as LuluToon's LuluAerial), the dark depth, and the screen match, as the last steps of every river shader.
// Globals set by TimeOfDay: _LuluAerial, _LuluAerialSun, _LuluSunDir, _LuluMist (declared by the including shader).
// In real light (_LuluRiverLit) the Blender stream's air takes over (LRAir), and only _RiverAirB.x of the old air stays.
float3 LRFinish(float3 col, float3 positionWS, float airMax, float screenMatch)
{
    float3 lit = col;
    float3 toSurface = positionWS - _WorldSpaceCameraPos;
    float dist = length(toSurface);
    float amount = min(1.0 - exp(-max(dist - _LuluMist.w, 0.0) * _LuluAerial.a), airMax);
    float towardsSun = saturate(dot(toSurface / max(dist, 1e-4), normalize(_LuluSunDir.xyz)));
    float3 air = lerp(_LuluAerial.rgb, _LuluAerialSun.rgb, pow(towardsSun, 5.0) * _LuluAerialSun.a);
    col = lerp(col, air, amount);
    col = LRDepth(col, dist);
    col = lerp(col, LRNeutralInverse(col), screenMatch);
    if (_LuluRiverLit > 0.001)
    {
        float3 r = lerp(lit, air, amount * _RiverAirB.x);
        r = LRDepth(r, dist);                     // (RiverLife scales the depth down in real light)
        r = LRAir(r, positionWS, 1.0);
        col = lerp(col, r, _LuluRiverLit);
    }
    return LRUnder(col, positionWS);       // (§11.13) the camera under the water
}

#endif
