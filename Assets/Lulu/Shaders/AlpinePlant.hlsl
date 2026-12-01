// The alpine meadow's grass and flowers (AlpineBlade, AlpinePetal): Blender's thin "Diffuse + Translucent" mix
// (Tools/blender/desert/backlit_kit.py thin_mix; FORMAT.md §5) lit here by hand, not by URP's lights:
//   the side facing the eye takes the sun and the sky as a diffuse surface (base colour), the light coming through
//   from the other side as a translucent one (trans colour); mix = the translucent share.
// Lights (globals from AlpineDirector, linear, "as Cycles": strength 1 on a white face toward it = 1):
//   _AlpineSunDir / _AlpineSunCol (sun x strength), the sky (low / top by the normal's height) x its strength,
//   and the bright band of horizon toward the sun (_AlpineBackCol from _AlpineBackDir) that lights petals in shade.
// Shadow rays: a shadowed point keeps _AlpineShadowPass of the sun, tinted (the material's shadow tint).
// Then: day = the valley haze; dawn = the surface layers (Alpine.hlsl). The plants take no AIR (as in Blender).
#ifndef LULU_ALPINE_PLANT_INCLUDED
#define LULU_ALPINE_PLANT_INCLUDED

#include "Alpine.hlsl"

float4 _AlpineSkyLow, _AlpineSkyTop;      // the sky's light on the plants (colour x strength)
float4 _AlpineBackCol, _AlpineBackDir;    // the glow from the horizon toward the sun (colour x strength), its direction
float4 _AlpineWind;                        // x amplitude (m at 1 m height), y speed, z spatial scale, w gust
// the Sound Garden (SoundGarden.cs): x groove sway (m at 1 m height), y its phase (rad, on the beat), z share of the
// wind held back before the scene's sounds are collected, w the leaves' groove (LuluRiver.hlsl). 0,0,0,0 = no effect
#ifndef LULU_GROOVE_DECLARED
#define LULU_GROOVE_DECLARED
float4 _LuluGroove;
#endif
float4 _AlpinePlantK;                      // x sun x, y sky x, z back x, w shadow strength (0 none .. 1 full)
float4 _AlpineDistFade;                    // x: start (m), y: end (m) of the far fade-out (dithered); 0,0 = never

float3 ALSky(float3 n)
{
    return lerp(_AlpineSkyLow.rgb, _AlpineSkyTop.rgb, saturate(0.5 + 0.5 * n.y));
}

// the sun reaching a point: shadow 0..1 (1 = lit); in shadow a share passes, tinted
float3 ALSunAt(float shadow, float passK, float3 tint, float3 posWS)
{
    float s = lerp(1.0, shadow, _AlpinePlantK.w);
    return _AlpineSunCol.rgb * _AlpinePlantK.x * lerp(passK * tint, float3(1, 1, 1), s) * ALCloudShadow(posWS);
}

// near the eye: a light gradient along the blade / petal and a faint midrib, so a big near leaf is not one flat colour.
// _AlpineNearDetail: x amount, y distance (m) where it is gone, z midrib width (share of the half width), w midrib lift
float4 _AlpineNearDetail;
float3 ALNearDetail(float3 col, float u, float v, float3 posWS)
{
    if (_AlpineNearDetail.x <= 0.0) return col;
    float k = _AlpineNearDetail.x * (1.0 - ALsmooth(_AlpineNearDetail.y * 0.5, _AlpineNearDetail.y, distance(posWS, _WorldSpaceCameraPos)));
    if (k <= 0.0) return col;
    float along = lerp(0.8, 1.15, u);
    float rib = 1.0 - ALsmooth(0.0, max(_AlpineNearDetail.z, 1e-3), abs(v * 2.0 - 1.0));
    return col * lerp(1.0, along * (1.0 + rib * _AlpineNearDetail.w), k);
}

// the thin surface: n faces the eye
float3 ALThin(float3 base, float3 trans, float mixT, float3 n, float3 sun)
{
    float3 L = _AlpineSunDir.xyz;
    float3 back = _AlpineBackCol.rgb * _AlpinePlantK.z;
    float3 front = sun * saturate(dot(n, L)) + ALSky(n) * _AlpinePlantK.y + back * saturate(dot(n, _AlpineBackDir.xyz));
    float3 thru = sun * saturate(dot(-n, L)) + ALSky(-n) * _AlpinePlantK.y + back * saturate(dot(-n, _AlpineBackDir.xyz));
    return base * front * (1.0 - mixT) + trans * thru * mixT;
}

// the grass seen as a whole (the floor's far grass layer): one thin blade facing the eye, tilted up, at the stand's
// colours at this spot (patches and tips already in)
float3 ALGrassAverage(float3 base, float3 trans, float mixT, float3 posWS, float shadowK)
{
    float3 v = normalize(posWS - _WorldSpaceCameraPos);
    float2 h = -v.xz; float hl = length(h); h = hl > 1e-4 ? h / hl : float2(0, -1);
    float3 n = normalize(float3(h.x * 0.8, 0.6, h.y * 0.8));
    return ALThin(base, trans, mixT, n, ALSunAt(shadowK, 0.0, float3(1, 1, 1), posWS));
}

// everything after the light: day = haze; dawn = surface layers
float3 ALPlantFinish(float3 col, float3 posWS, float3 n)
{
    float dist = distance(posWS, _WorldSpaceCameraPos);
    float3 d = ALHaze(col, posWS, dist);
    if (_AlpineDawn > 0.001) d = lerp(d, ALSurface(col, posWS, n, dist, 1.0), _AlpineDawn);
    return d;
}

// the wind: the plant sways about its foot, more the higher the vertex (metres above the origin)
// (Eva's first version, and the whole of it with the groove's general.fluid 0: unchanged)
float3 ALWindEva(float3 posWS, float3 originWS, float hObj)
{
    float amp = _AlpineWind.x * (1.0 - saturate(_LuluGroove.z));
    if (amp <= 0.0 && _LuluGroove.x <= 0.0) return posWS;
    float t = _Time.y * _AlpineWind.y;
    float ph = dot(originWS.xz, float2(0.13, 0.17)) * _AlpineWind.z * 10.0;
    float gust = 1.0 + _AlpineWind.w * (ALnoise(float3(originWS.xz * 0.05 + t * 0.2, 0)) - 0.5) * 2.0;
    float h = max(hObj, 0.0);
    float2 sway = float2(sin(t + ph), cos(t * 0.83 + ph * 1.3)) * amp * h * h * gust;
    // dancing on the beat: across the wind, a wave going through the field
    float gp = dot(originWS.xz, float2(0.11, 0.07)) * 0.35;
    sway += float2(0.94, 0.34) * sin(_LuluGroove.y + gp * 6.2832) * _LuluGroove.x * h * h;
    return posWS + float3(sway.x, 0, sway.y);
}

// (Sound Garden, fluid: GrooveFluid.cs, PAINTERLY_RECIPE §11) the same wind, held back before collecting by the json's
// general.hold, giving way as the grass or the wind wakes; then, woken: s1_grass = a bend along the travelling waves,
// growing with height and later toward the tip (the length kept), with a smaller quicker detail at the tips; s1_wind = the
// gust bands walking over the field (more bend in a band and a lean along it); s1_geese = a little tremble under their
// shadows. Nothing woken: exactly the wind as it was (Eva's dance on the beat is not added: the fluid one replaces it).
float3 ALWindFluid(float3 posWS, float3 originWS, float hObj)
{
    int gs = LGSlot(_LuluGrooveMeadowA.w), wsl = LGSlot(_LuluGrooveGustB.w);
    float awG = LGAwake(gs, originWS), awW = LGAwake(wsl, originWS);
    float h = max(hObj, 0.0);
    float amp = _AlpineWind.x * (1.0 - saturate(_LuluGrooveT.z)) * (1.0 - max(awG, awW) * saturate(_LuluGrooveMeadowB.w));
    float3 p = posWS;
    if (amp > 0.0)
    {
        float t = _Time.y * _AlpineWind.y;
        float ph = dot(originWS.xz, float2(0.13, 0.17)) * _AlpineWind.z * 10.0;
        float gust = 1.0 + _AlpineWind.w * (ALnoise(float3(originWS.xz * 0.05 + t * 0.2, 0)) - 0.5) * 2.0;
        float2 sway = float2(sin(t + ph), cos(t * 0.83 + ph * 1.3)) * amp * h * h * gust;
        p += float3(sway.x, 0, sway.y);
    }
    float geese = _LuluGeeseC.x > 0.0 ? LGGeese(originWS.xz) : 0.0;
    if ((awG <= 0.0 && awW <= 0.0 && geese <= 0.0) || h <= 0.0) return p;
    float hn = saturate(h / max(_LuluGrooveMeadowB.z, 1e-3));
    float2 fd = _LuluGrooveField.xy, fp = float2(-fd.y, fd.x);
    float band = awW > 0.0 ? LGGust(originWS.xz) * awW : 0.0;
    float crest = LGCrest(gs, originWS);
    float ph = _LuluGrooveMeadowB.x + LGFieldPhase(originWS.xz);
    float2 D = 0;
    // the breathing bend (s1_grass), bigger in a gust band and while the wake's crest passes
    D += fd * (_LuluGrooveMeadowA.x * awG * (1.0 + crest * _LuluGrooveMeadowD.x) * (1.0 + band * _LuluGrooveGustB.x)
               * hn * hn * LGBreath(ph - _LuluGrooveMeadowA.y * hn));
    // the tips' detail, across it, quicker and smaller (each plant a little apart)
    float rnd = LGHash2(originWS.xz * 0.37);
    D += fp * (_LuluGrooveMeadowA.z * awG * hn * hn * hn * sin(6.2831853 * (_LuluGrooveMeadowB.y + rnd - 0.5 * hn)));
    // the gust's lean (s1_wind)
    D += _LuluGrooveGustA.xy * (_LuluGrooveGustB.y * band * hn * hn);
    // under a goose's shadow, a tremble
    D += fp * (_LuluGeeseC.x * geese * hn * hn * sin(6.2831853 * (_LuluGrooveMeadowB.y * 2.0 + rnd)));
    float dl = length(D);
    float drop = min(dl * dl / (2.0 * max(h, 1e-3)), h);
    return p + float3(D.x, -drop, D.y);
}

float3 ALWind(float3 posWS, float3 originWS, float hObj)
{
    float3 r = posWS;
    [branch] if (_LuluGrooveFluid < 0.5) r = ALWindEva(posWS, originWS, hObj);
    else r = ALWindFluid(posWS, originWS, hObj);
    return r;
}

// (Sound Garden, fluid: s1_wind) the petals open and close like a jellyfish: each point turns about the head's centre, up
// as the breath comes in, more and later the farther out it lies (the length kept: the tip comes in as it rises). Object
// space, after the bud / the road's size (a closed bud does not move: x open).
float3 ALPetalBreath(float3 posOS, float3 headC, float open, float3 originWS)
{
    if (_LuluGrooveFluid < 0.5 || _LuluGrooveMeadowC.x <= 0.0 || open <= 0.01) return posOS;
    float aw = LGAwake(LGSlot(_LuluGrooveGustB.w), originWS);
    if (aw <= 0.0) return posOS;
    float3 o = posOS - headC;
    float len = length(o);
    if (len < 1e-5) return posOS;
    float rn = saturate(len / max(_LuluGrooveMeadowC.w, 1e-3));
    float ph = _LuluGrooveMeadowC.z + LGFieldPhase(originWS.xz);
    float lift = _LuluGrooveMeadowC.x * len * rn * LGBreath(ph - _LuluGrooveMeadowC.y * rn) * aw * saturate(open);
    float3 q = o + float3(0.0, lift, 0.0);
    return headC + q * (len / max(length(q), 1e-5));
}

// round Lulu's feet (Blender's lulu_clear): the grass short; the flowers gone in the lab (as in the approved shots)
// but kept in chapter 1, where they are the flower road. _AlpineLuluClear: xyz where she stands, w radius (0 = off);
// _AlpineLuluClearK.x: the grass's height there, .y: the flowers' size there (0 = gone, 1 = kept)
float4 _AlpineLuluClear, _AlpineLuluClearK;
float3 ALClear(float3 ws, float3 origin, float isFlower)
{
    if (_AlpineLuluClear.w <= 0.0) return ws;
    if (distance(origin.xz, _AlpineLuluClear.xz) >= _AlpineLuluClear.w) return ws;
    float k = isFlower > 0.5 ? _AlpineLuluClearK.y : _AlpineLuluClearK.x;
    return origin + (ws - origin) * k;
}

// chapter 1's flower road (AlpineBloom): per texel of _AlpineBloomTex, the time the flowers there began to open.
// _AlpineBloomOn 0 (the lab): everything open. _AlpineBloomK: x seconds to open, y overshoot, z..w the world z over
// which the sea of flowers is open by itself. Returns x: how open (0 bud .. 1 open, a little past 1 while it swings),
// y: the road alone (0..1, for the grass on it)
TEXTURE2D(_AlpineBloomTex); SAMPLER(sampler_alpinebloom_point_clamp);
float _AlpineBloomOn, _AlpineBloomNow;
float4 _AlpineBloomRect, _AlpineBloomK, _AlpineBloomShape, _AlpineBloomGrass;
float4 _AlpineBudK;     // x: a bud's petals lifted into a point (share of their spread), y: a road flower's size, z: brighter, w: more saturated
float2 ALBloom(float3 origin)
{
    if (_AlpineBloomOn < 0.5) return float2(1.0, 0.0);
    float2 uv = (origin.xz - _AlpineBloomRect.xy) * _AlpineBloomRect.zw;
    float road = 0.0;
    if (uv.x > 0.0 && uv.y > 0.0 && uv.x < 1.0 && uv.y < 1.0)
    {
        // r: the time they began to open; g: how far out in the brush's soft rim (0 inside .. 1 its outer edge):
        // there only some of the plants open, fewer the further out, so the road's edge is soft, not a line
        float2 tg = SAMPLE_TEXTURE2D_LOD(_AlpineBloomTex, sampler_alpinebloom_point_clamp, uv, 0).rg;
        road = saturate((_AlpineBloomNow - tg.x) / max(_AlpineBloomK.x, 0.05));
        road *= step(tg.y, ALhash(origin * 3.71 + 0.5) * 0.999);
    }
    // the swing: past open and back (an ease-out-back), sized by the overshoot share
    float s = 1.70158 * (_AlpineBloomK.y / 0.1);
    float c = road - 1.0;
    float swing = road > 0.0 ? 1.0 + (s + 1.0) * c * c * c + s * c * c : 0.0;
    float sea = ALsmooth(_AlpineBloomK.z, _AlpineBloomK.w, origin.z);
    return float2(max(sea, swing), road);
}

// a closed bud: the petals drawn in about the head's centre and folded up into an upright point (each lifted by
// its own spread: the tips rise most), not the whole flower made small (object space)
float3 ALBud(float3 posOS, float3 headCentre, float open, float2 shape)
{
    if (open >= 0.999) return posOS;
    float3 o = posOS - headCentre;
    float spread = length(o.xz);
    float3 shut = float3(o.x * shape.x, o.y * shape.y + spread * _AlpineBudK.x, o.z * shape.x);
    return headCentre + lerp(shut, o, open);
}

// on the flower road the open flowers are a little bigger
float3 ALRoadHead(float3 posOS, float3 headCentre, float road)
{
    if (road <= 0.0 || _AlpineBudK.y <= 0.0) return posOS;
    return headCentre + (posOS - headCentre) * lerp(1.0, _AlpineBudK.y, road);
}

// while a calibration close-up is on (LuluCamera.FocusWeight), the plants between Lulu and the camera within ~1.2 m
// are pressed low, so no flower stands in front of his chest. _AlpineFocus: xyz Lulu's feet, w the focus weight
float4 _AlpineFocus;
float3 ALFocus(float3 ws, float3 origin)
{
    if (_AlpineFocus.w <= 0.0) return ws;
    float2 d = origin.xz - _AlpineFocus.xz;
    float r = length(d);
    if (r > 1.2) return ws;
    float2 toCam = _WorldSpaceCameraPos.xz - _AlpineFocus.xz;
    if (dot(d, toCam) <= 0.0) return ws;
    float k = lerp(1.0, 0.2, _AlpineFocus.w * (1.0 - ALsmooth(0.8, 1.2, r)));
    return origin + (ws - origin) * k;
}

// the far edge of the scatter fades out (dithered) instead of stopping at a line
// (only when _AlpineDistFade.z = 1: the far edge dithered; by default the plants shrink instead, ALShrink)
void ALDistClip(float3 posWS, float4 positionCS)
{
    if (_AlpineDistFade.y <= 0.0 || _AlpineDistFade.z < 0.5) return;
    float d = distance(posWS, _WorldSpaceCameraPos);
    float keep = 1.0 - ALsmooth(_AlpineDistFade.x, _AlpineDistFade.y, d);
    if (keep < 1.0) clip(keep - ALdither(positionCS.xy) - 1e-4);
}

// whole plants, by the distance of their origin: right at the lens they shrink to nothing about their foot
// (_AlpineNearFade: x gone nearer than this, y full size beyond; 0,0 = never); at the far edge they sink to nothing in
// height (_AlpineDistFade x..y, unless its z asks for the dither)
float4 _AlpineNearFade;
float3 ALShrink(float3 ws, float3 origin)
{
    float d = distance(origin, _WorldSpaceCameraPos);
    float3 o = ws - origin;
    if (_AlpineNearFade.y > 0.0) o *= ALsmooth(_AlpineNearFade.x, _AlpineNearFade.y, d);
    if (_AlpineDistFade.y > 0.0 && _AlpineDistFade.z < 0.5) o.y *= 1.0 - ALsmooth(_AlpineDistFade.x, _AlpineDistFade.y, d);
    return origin + o;
}

#endif
