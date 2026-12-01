// The Sound Garden's fluid motion (PAINTERLY_RECIPE §11, DECISIONS_LOG 85; C#: GrooveFluid.cs, numbers: Tuning.groove /
// -groovefx json). Every shader that moves with the music includes this and asks two things: "how awake am I" (the wake
// field of one element: its origin, the front's radius, its level) and "what is my phase" (a breath phase the CPU adds up,
// plus a field of travelling waves over the ground). Each kind of asset then makes its own travelling wave from them.
// Nothing is stored per instance: the instance's origin and the globals are all it needs (CLAUDE.md §4: the matrices and
// the instance buffers are untouched).
//
// _LuluGrooveFluid: 1 = this fluid motion, 0 = Eva's first version (_LuluGroove in AlpinePlant.hlsl / LuluRiver.hlsl),
// every new term then returns early, so the picture is exactly the old one.
//
// Slots: 0..2 = the current scene's three elements in RhythmBook.All order; 3 = the whole scene (its Energy).
//   scene  slot 0          slot 1          slot 2        what moves (this pass: s2 only; the others are for later)
//   s1     s1_grass        s1_wind         s1_geese      (later) meadow grass and flowers: AlpinePlant.hlsl
//   s2     s2_fish         s2_waves        s2_frog       fish tails (LuluRiverFishWag.hlsl, slot 0); lotus leaves and
//                                                        pads (LuluRiver.hlsl LRSway, slot 1); the water's swell and the
//                                                        wake's ring (LuluWaterPass.hlsl, slot 1); flower and bud petals
//                                                        (LuluFlat.shader, slot 2); flower stems and heads (RiverLife.cs,
//                                                        C#, slot 2); the frog (FrogMarker.cs, C#, slot 2); the other
//                                                        leaping fish (GrooveFluid.cs, slot 0)
//   s1     s1_grass        s1_wind         s1_geese      grass blades and flower stems: a lagged bend (AlpinePlant.hlsl
//                                                        ALWind, AlpineBlade / AlpinePetal, slot 0); petals opening and
//                                                        closing (AlpinePetal ALPetalBreath, slot 1); the gusts walking over
//                                                        the sea of flowers: more bend, a lean, a faint light band (ALWind,
//                                                        LGMeadowGlow in AlpineBlade / AlpinePetal / AlpineStatic's far grass,
//                                                        slot 1); the geese's V of soft shadows (Alpine.hlsl ALCloudShadow:
//                                                        plants and the far grass alike; C# GrooveGeese, slot 2)
//   s3     s3_sandwind     s3_tumbleweed   s3_footsteps  pale sand bands sliding over the floor (LuluGorgeGround, slot 0); the
//                                                        sandbar's grass (LuluGorgeBlade) and the bushes, reeds, trees
//                                                        (LuluGorgeProp) bending (slot 0); prop_tumbleweed rolling (C#
//                                                        GrooveTumble, slot 1); a soft ring round each step on the floor
//                                                        (LuluGorgeGround, C# GrooveSteps, slot 2)
//   s4     s4_ripples      s4_insects      s4_nightbird  the lake's swell and ring (LuluNightDesertWater, slot 0); the sand's
//                                                        glints in patches (LuluNightDesertGround, slot 1); the stars' wave
//                                                        and the clouds' moonlit side (LuluNightDesertSky / Cloud, slot 2)
// Which slot each kind of asset follows is a number in the json (leaves.slot, water.slot, meadow.grassSlot ...), not written here.
// Every group's amounts arrive already x its scene's fade (GrooveFluid.Amp), so outside its scene a group is 0.
#ifndef LULU_GROOVE_INCLUDED
#define LULU_GROOVE_INCLUDED

float _LuluGrooveFluid;
float4 _LuluGrooveT;          // x breath phase (cycles, 0..1), y beat phase (cycles, 0..1), z hold (share of the wind held back before collecting), w loudness envelope 0..1
float4 _LuluGrooveShape;      // x inhale (share of a breath rising), y peak lag (cycles: the breath's top a little after the beat), z envShare, w -
float4 _LuluGrooveField;      // x, y the travelling waves' direction (world x, z), z cycles per metre along it, w -
float4 _LuluWakeP[4];         // xyz the element's origin (where it was collected), w the wake front's radius (m)
float4 _LuluWakeK[4];         // x level 0..1 (its music coming in), y the front's soft band (m), z crest (extra strength in the band, fades as it goes far), w -

int LGSlot(float s) { return clamp((int)round(s), 0, 3); }

// how awake a thing at originWS is: level x a soft step that has passed it by the band's width
float LGAwake(int slot, float3 originWS)
{
    float4 K = _LuluWakeK[slot];
    if (K.x <= 0.0) return 0.0;
    float4 P = _LuluWakeP[slot];
    float d = distance(originWS.xz, P.xz);
    float t = saturate((P.w - d) / max(K.y, 0.01));
    return K.x * t * t * (3.0 - 2.0 * t);
}

// the crest: a soft peak in the band behind the front (0 outside it); for doubling the motion and a faint lift of colour
float LGCrest(int slot, float3 originWS)
{
    float4 K = _LuluWakeK[slot];
    if (K.x <= 0.0 || K.z <= 0.0) return 0.0;
    float4 P = _LuluWakeP[slot];
    float d = distance(originWS.xz, P.xz);
    float x = (P.w - 0.5 * max(K.y, 0.01) - d) / max(0.5 * K.y, 0.01);
    return K.z * K.x * exp(-x * x);
}

// one breath, -1 (out) .. 1 (in): rises over `inhale` of the cycle, falls over the rest, rounded at both ends (no kick),
// its top `peak lag` after the beat that starts it. lagCycles: this point's own delay (a travelling wave: subtract it).
float LGBreath(float phaseCycles)
{
    float p = frac(phaseCycles - _LuluGrooveShape.y);
    float a = clamp(_LuluGrooveShape.x, 0.05, 0.95);
    float q = p < a ? 0.5 * p / a : 0.5 + 0.5 * (p - a) / (1.0 - a);
    return -cos(6.2831853 * q);
}

// where in the travelling waves over the ground a point is (cycles): a slow wave going through the field, not a nod in unison
float LGFieldPhase(float2 xz) { return dot(xz, _LuluGrooveField.xy) * _LuluGrooveField.z; }

// ---- shape helpers (any asset)

// a bend along `dir` growing with height (h^p of the height h over the root, hn = h / height 0..1), each height a little
// later (lag cycles from root to tip): a follow-through, not a rigid swing. Keeps the length: the point drops as it bends.
float3 LGBendArc(float3 pos, float3 root, float3 up, float3 dir, float height, float amp, float p, float phase, float lag)
{
    float h = dot(pos - root, up);
    float hn = saturate(h / max(height, 1e-3));
    float d = amp * pow(hn, p) * LGBreath(phase - lag * hn);
    float drop = d * d / (2.0 * max(h, 1e-3));
    return pos + dir * d - up * min(drop, max(h, 0.0));
}

// a radial travelling wave over a disc (r 0..1 from the middle): displacement along up, r^2 x breath(phase - lag r)
float LGRadialWave(float r, float amp, float phase, float lag) { return amp * r * r * LGBreath(phase - lag * r); }

// keeps the volume: s along up, 1/sqrt(s) across
float3 LGSquash(float3 rel, float3 up, float s)
{
    float h = dot(rel, up);
    return up * (h * s) + (rel - up * h) * rsqrt(max(s, 1e-3));
}

// a soft value noise 0..1 (its own hash, so it is the same in every shader that includes this)
float LGHash2(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
float LGNoise2(float2 x)
{
    float2 i = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(LGHash2(i), LGHash2(i + float2(1, 0)), f.x), lerp(LGHash2(i + float2(0, 1)), LGHash2(i + float2(1, 1)), f.x), f.y);
}

// ======================================================================================================== s1 花海山
float4 _LuluGrooveMeadowA;   // x bend (m at bendHeight) x amp, y lag root -> tip (cycles), z tip detail (m) x amp, w grass slot
float4 _LuluGrooveMeadowB;   // x phase (cycles, CPU), y tip phase (cycles, CPU), z bendHeight (m), w windYield (0 = the wind stays)
float4 _LuluGrooveMeadowC;   // x petal x amp, y petal lag (cycles), z petal phase (cycles, CPU), w petal reach (m, object)
float4 _LuluGrooveMeadowD;   // x crest gain, y crest colour lift x gate, z -, w -
float4 _LuluGrooveGustA;     // x, y the gusts' direction (world x, z), z 1 / spacing (per m), w their phase (cycles, CPU)
float4 _LuluGrooveGustB;     // x the bend in a band x (1 + this), y the lean in a band (m) x amp, z the band's light x gate, w wind slot
float4 _LuluGrooveGustC;     // x the band's narrowness (power), y-w -
// the geese (GrooveGeese.cs): xy the leader's place (world x, z), zw its heading (unit)
float4 _LuluGeeseP;
float4 _LuluGeeseA;          // x count, y half span (m), z half length (m), w spacing (m)
float4 _LuluGeeseB;          // x sin, y cos of half the V's angle, z soft edge (share), w how dark x level x gate (0 = no geese)
float4 _LuluGeeseC;          // x flutter under a shadow (m) x amp, y wing beat (share of the span), z its phase (cycles), w the share of
                             // the whole colour (not only the sun) a shadow takes x level x gate (the meadow is mostly self-lit)

// the gust bands here: 0..1 (a band walking along the gust's direction, its crest wavering a little)
float LGGust(float2 xz)
{
    if (_LuluGrooveGustA.z <= 0.0) return 0.0;
    float2 dir = _LuluGrooveGustA.xy, perp = float2(-dir.y, dir.x);
    float u = dot(xz, dir) * _LuluGrooveGustA.z - _LuluGrooveGustA.w;
    u += 0.12 * sin(dot(xz, perp) * 0.045) + 0.06 * sin(dot(xz, perp) * 0.13 + 1.7);
    float b = 0.5 + 0.5 * cos(6.2831853 * u);
    return pow(b, max(_LuluGrooveGustC.x, 0.5));
}

// how much of the geese's shadows lies on xz: 0..1 (the cover, without its darkness)
float LGGeese(float2 xz)
{
    if (_LuluGrooveFluid < 0.5 || _LuluGeeseB.w <= 0.0) return 0.0;
    float2 dir = _LuluGeeseP.zw, perp = float2(-dir.y, dir.x);
    float2 rel = xz - _LuluGeeseP.xy;
    float n = _LuluGeeseA.x;
    float reach = _LuluGeeseA.w * (floor(n * 0.5) + 1.0) + 2.0 * _LuluGeeseA.y;
    if (dot(rel, rel) > reach * reach) return 0.0;
    float a = dot(rel, dir), c = dot(rel, perp);
    float soft = saturate(_LuluGeeseB.z);
    float cover = 0.0;
    [loop] for (int i = 0; i < 15; i++)
    {
        if (i >= (int)n) break;
        float rank = floor((i + 1) * 0.5);
        float side = i == 0 ? 0.0 : ((i & 1) ? -1.0 : 1.0);
        // this goose: rank x spacing back along its arm of the V
        float back = rank * _LuluGeeseA.w * _LuluGeeseB.y;
        float sd = side * rank * _LuluGeeseA.w * _LuluGeeseB.x;
        float flap = 1.0 + _LuluGeeseC.y * sin(6.2831853 * (_LuluGeeseC.z - rank * 0.13));
        float aa = a + back, cc = c - sd;
        // the wings: wide across, narrow along, a little behind the head; the body: long, narrow
        float2 qw = float2((aa + 0.15 * _LuluGeeseA.z) / (0.55 * _LuluGeeseA.z), cc / (_LuluGeeseA.y * flap));
        float2 qb = float2(aa / _LuluGeeseA.z, cc / (0.2 * _LuluGeeseA.y));
        float r = min(length(qw), length(qb));
        cover = max(cover, 1.0 - smoothstep(1.0 - soft, 1.0, r));
    }
    return cover;
}

// the meadow's light: the gust bands' faint light where the wind is awake, the wake's crest passing the grass
float LGMeadowGlow(float3 p)
{
    if (_LuluGrooveFluid < 0.5) return 0.0;
    float g = 0.0;
    if (_LuluGrooveGustB.z > 0.0)
    {
        float aw = LGAwake(LGSlot(_LuluGrooveGustB.w), p);
        if (aw > 0.0) g += _LuluGrooveGustB.z * LGGust(p.xz) * aw;
    }
    if (_LuluGrooveMeadowD.y > 0.0) g += _LuluGrooveMeadowD.y * LGCrest(LGSlot(_LuluGrooveMeadowA.w), p);
    // the geese's shadows also take a share of the light that is not the sun's
    if (_LuluGeeseC.w > 0.0 && _LuluGeeseB.w > 0.0) g -= _LuluGeeseC.w * LGGeese(p.xz);
    return g;
}

// ======================================================================================================== s3 岩壁日落
float4 _LuluGrooveSandA;     // x grass bend (m at bendHeight) x amp, y lag root -> tip (cycles), z bendHeight (m), w wind slot
float4 _LuluGrooveSandB;     // x phase (cycles, CPU), y windYield, z, w the wind's direction (world x, z)
float4 _LuluGrooveSandC;     // x prop bend (m at propHeight) x amp, y its power, z crest gain, w propHeight (m; higher parts bend as much)
float4 _LuluGrooveSandD;     // bands: x lighter by x amp, y length (m), z width (m), w how far they have slid (m, CPU)
float4 _LuluGrooveSandE;     // bands: x cover, y soft, z breath share, w -
float4 _LuluGrooveSandF;     // the bands' and rings' sand: rgb its pale colour (linear), w the least lift over the ground itself (x(1 + w))
float4 _LuluGrooveStepK;     // x ring's last radius (m), y width (m), z brighter by x amp, w normal x amp

// the sand wind's bands and the rings laid over a finished ground colour c: a pale sand colour lit as a face looking up is
// (lightUp: the sun on it and the sky), as far as k (the bands + the rings, 0..). A colour mass that reads in the dark
// too: a multiply on the dark sand of a dusk or a night (tens of /255) was a few levels, nothing to see. And always lighter
// than the ground under it by at least (1 + w) (under the moon the lit sand is already as pale as that colour)
float3 LGSandLay(float3 c, float k, float3 lightUp)
{
    if (k <= 0.0) return c;
    float3 target = max(_LuluGrooveSandF.rgb * lightUp, c * (1.0 + _LuluGrooveSandF.w));
    return lerp(c, target, saturate(k));
}
float4 _LuluGrooveStepL;     // x life (s), y its first radius (m), z -, w -
float4 _LuluGrooveStep[6];   // each step: x, z (world), its age (s), its strength 0..1 (0 = none)

// the sand wind's bend of a plant point: d metres at the top along the wind, growing as (h / H)^p, each height a little
// later; the length kept (the point drops as it bends). awake: already x crest.
float3 LGSandBend(float3 pos, float3 origin, float H, float topAmp, float p, float awake)
{
    if (awake <= 0.0 || topAmp <= 0.0) return pos;
    float h = pos.y - origin.y;
    if (h <= 0.0) return pos;
    float hn = saturate(h / max(H, 1e-3));
    float ph = _LuluGrooveSandB.x + LGFieldPhase(origin.xz);
    float d = topAmp * awake * pow(hn, p) * LGBreath(ph - _LuluGrooveSandA.y * hn);
    float drop = min(d * d / (2.0 * h), h);
    return pos + float3(_LuluGrooveSandB.z, 0.0, _LuluGrooveSandB.w) * d - float3(0.0, drop, 0.0);
}

// the gorge grass (LuluGorgeBlade): the bend, and how much of its old wind gives way (returned in yieldK)
float3 LGSandGrass(float3 pos, float3 origin, out float yieldK)
{
    yieldK = 1.0;
    if (_LuluGrooveFluid < 0.5 || _LuluGrooveSandA.x <= 0.0) return pos;
    int slot = LGSlot(_LuluGrooveSandA.w);
    float aw = LGAwake(slot, origin);
    if (aw <= 0.0) return pos;
    yieldK = 1.0 - aw * saturate(_LuluGrooveSandB.y);
    float crest = LGCrest(slot, origin);
    return LGSandBend(pos, origin, _LuluGrooveSandA.z, _LuluGrooveSandA.x, 2.0, aw * (1.0 + crest * _LuluGrooveSandC.z));
}

// the bushes, reeds, trees (LuluGorgeProp): H = the plant's height (m)
float3 LGSandProp(float3 pos, float3 origin, float H)
{
    if (_LuluGrooveFluid < 0.5 || _LuluGrooveSandC.x <= 0.0) return pos;
    int slot = LGSlot(_LuluGrooveSandA.w);
    float aw = LGAwake(slot, origin);
    if (aw <= 0.0) return pos;
    float crest = LGCrest(slot, origin);
    return LGSandBend(pos, origin, H, _LuluGrooveSandC.x, _LuluGrooveSandC.y, aw * (1.0 + crest * _LuluGrooveSandC.z));
}

// the pale bands of sand sliding over the floor: 0..(amount) to lighten the sand's colour by
float LGSandBands(float3 p)
{
    if (_LuluGrooveFluid < 0.5 || _LuluGrooveSandD.x <= 0.0) return 0.0;
    float aw = LGAwake(LGSlot(_LuluGrooveSandA.w), p);
    if (aw <= 0.0) return 0.0;
    float2 dir = _LuluGrooveSandB.zw, perp = float2(-dir.y, dir.x);
    float a = dot(p.xz, dir) - _LuluGrooveSandD.w;
    float c = dot(p.xz, perp);
    float L = max(_LuluGrooveSandD.y, 1.0), W = max(_LuluGrooveSandD.z, 0.2);
    // long soft streaks: a noise stretched along the wind, its lines wavering a little across
    float2 q = float2(a / L, c / W + 0.35 * sin(a / (0.8 * L)));
    float n = 0.65 * LGNoise2(q) + 0.35 * LGNoise2(q * float2(2.1, 1.7) + 5.3);
    float m = smoothstep(_LuluGrooveSandE.x - _LuluGrooveSandE.y, _LuluGrooveSandE.x + _LuluGrooveSandE.y, n);
    // the breath: thicker and thinner, a little later downwind
    float b = 0.5 + 0.5 * LGBreath(_LuluGrooveSandB.x + LGFieldPhase(p.xz) - a / (4.0 * L));
    return _LuluGrooveSandD.x * aw * m * lerp(1.0, b, saturate(_LuluGrooveSandE.z));
}

// the rings round the last footsteps: x how much lighter, yz the slope (dh/dx, dh/dz) of their low swell
float3 LGStepRings(float2 xz)
{
    if (_LuluGrooveFluid < 0.5 || (_LuluGrooveStepK.z <= 0.0 && _LuluGrooveStepK.w <= 0.0)) return 0;
    float3 r = 0;
    float life = max(_LuluGrooveStepL.x, 0.05), w = max(_LuluGrooveStepK.y, 0.02);
    [unroll] for (int i = 0; i < 6; i++)
    {
        float4 s = _LuluGrooveStep[i];
        if (s.w <= 0.0 || s.z >= life) continue;
        float x = saturate(s.z / life);
        // (GrooveMath.StepRing) out fast then slower; in softly, then fading
        float R = lerp(_LuluGrooveStepL.y, _LuluGrooveStepK.x, 1.0 - (1.0 - x) * (1.0 - x));
        float fade = (1.0 - x) * smoothstep(0.0, 0.08, x) * s.w;     // (linear: it is still seen once it has grown)
        float2 d = xz - s.xy;
        float dist = length(d);
        float q = (dist - R) / w;
        if (abs(q) > 3.0) continue;
        float g = exp(-q * q) * fade;
        r.x += g;
        float2 dir = dist > 1e-4 ? d / dist : float2(0, 0);
        r.yz += dir * (-2.0 * q / w * g);
    }
    return float3(r.x * _LuluGrooveStepK.z, r.yz * _LuluGrooveStepK.w * w);
}

// (test only: general.debug) what reaches a sand surface: r the bands (x4), g how awake the sand wind is, b the rings (x6)
// over a dark blue that says "this surface runs this code"
float _LuluGrooveDebug;
float3 LGSandDebug(float3 c, float3 p, float extra)
{
    if (_LuluGrooveDebug < 0.5) return c;
    float aw = LGAwake(LGSlot(_LuluGrooveSandA.w), p);
    float3 rg = LGStepRings(p.xz);
    return float3(saturate(LGSandBands(p) * 4.0 + extra), aw, saturate(0.15 + rg.x * 6.0));
}

// ======================================================================================================== s4 沙漠湖夜
float4 _LuluGrooveNightA;    // lake: x normal tilt x amp, y the moonlight path's brightness (share) x amp, z cycles per metre, w water slot
float4 _LuluGrooveNightB;    // lake: x phase (cycles, CPU), y the wake's ring x gate, z the reflection's push (px at 1080 rows) x amp, w -
float4 _LuluGrooveNightC;    // glints: x amount x amp, y phase (cycles, CPU), z 1 / patch size (per m), w insect slot
float4 _LuluGrooveNightD;    // glints: x spread (cycles), y-w -
float4 _LuluGrooveNightE;    // sky: x stars x amp, y phase (cycles, CPU), z bands round the sky, w bird slot
float4 _LuluGrooveNightF;    // sky: x tilt (cycles horizon -> top), y the clouds' moonlit side x amp, z breath phase (cycles, CPU), w -

// the lake's swell here: xy its slope (world x, z), z its height -1..1 x awake, w the ring
float4 LGNightSwell(float3 p)
{
    if (_LuluGrooveFluid < 0.5 || (_LuluGrooveNightA.x <= 0.0 && _LuluGrooveNightB.y <= 0.0 && _LuluGrooveNightA.y <= 0.0)) return 0;
    int slot = LGSlot(_LuluGrooveNightA.w);
    float aw = LGAwake(slot, p);
    float ring = LGCrest(slot, p) * _LuluGrooveNightB.y;
    if (aw <= 0.0 && ring <= 0.0) return 0;
    float2 d = p.xz - _LuluWakeP[slot].xz;
    float r = length(d);
    float2 dir = r > 1e-3 ? d / r : float2(0, 0);
    float k = _LuluGrooveNightA.z, e = 0.25;
    float h0 = LGBreath(_LuluGrooveNightB.x - r * k), h1 = LGBreath(_LuluGrooveNightB.x - (r + e) * k);
    return float4(dir * ((h1 - h0) / e * aw), h0 * aw, ring);
}

// the sand's glints going in patches: x their brightness (1 = as they were)
float LGInsectGlints(float3 p)
{
    if (_LuluGrooveFluid < 0.5 || _LuluGrooveNightC.x <= 0.0) return 1.0;
    float aw = LGAwake(LGSlot(_LuluGrooveNightC.w), p);
    if (aw <= 0.0) return 1.0;
    // each patch its own moment: a noise over the ground is its delay
    float2 q = p.xz * _LuluGrooveNightC.z;
    float delay = (0.6 * LGNoise2(q) + 0.4 * LGNoise2(q * 2.3 + 7.1)) * _LuluGrooveNightD.x;
    float b = LGBreath(_LuluGrooveNightC.y - delay);
    return max(0.0, 1.0 + _LuluGrooveNightC.x * aw * b);
}

// the stars' wave: x their brightness. dB: the direction in the desert's Blender frame (x right, y forward, z up)
float LGStarWave(float3 dB)
{
    if (_LuluGrooveFluid < 0.5 || _LuluGrooveNightE.x <= 0.0) return 1.0;
    float aw = LGAwake(LGSlot(_LuluGrooveNightE.w), _WorldSpaceCameraPos);
    if (aw <= 0.0) return 1.0;
    float az = atan2(dB.x, dB.y) / 6.2831853;            // -0.5 .. 0.5
    float el = saturate(dB.z);
    float u = az * max(_LuluGrooveNightE.z, 1.0) + el * _LuluGrooveNightF.x;
    return max(0.0, 1.0 + _LuluGrooveNightE.x * aw * LGBreath(_LuluGrooveNightE.y - u));
}

// the clouds' moonlit side: x the moon's light in them
float LGCloudLift()
{
    if (_LuluGrooveFluid < 0.5 || _LuluGrooveNightF.y <= 0.0) return 1.0;
    float aw = LGAwake(LGSlot(_LuluGrooveNightE.w), _WorldSpaceCameraPos);
    return 1.0 + _LuluGrooveNightF.y * aw * (0.5 + 0.5 * LGBreath(_LuluGrooveNightF.z));
}

#endif
