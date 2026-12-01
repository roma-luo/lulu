// The alpine meadow lab (91_AlpineLab, Docs/ALPINE_UNITY.md): what every Alpine shader shares.
// All the numbers are globals set every frame by AlpineDirector from alpine_scene.json and the -alpine-tune file.
// Colours arrive LINEAR. Distances in metres; heights are Unity y (the export is already in Unity coordinates).
// Formulas: blender_desert/unity_export/FORMAT.md §4 (air, haze) and §7 (dawn grade, peak, shade, mist, fog).
#ifndef LULU_ALPINE_INCLUDED
#define LULU_ALPINE_INCLUDED

float  _AlpineDawn;              // 0 day .. 1 dawn
float4 _AlpineSunDir;            // xyz: toward the sun (unit, world)
float4 _AlpineSunCol;            // rgb: the sun's colour x strength now (linear; a white face toward it = this)
// the day air (FORMAT §4 AIR): warm / cool colour; x max, y ln near, z ln far
float4 _AlpineAirWarm, _AlpineAirCool, _AlpineAir;
// the dawn air: one colour (already graded); x max, y ln near, z ln far
float4 _AlpineDAirCol, _AlpineDAir;
// the day haze (FORMAT §4 HAZE): colour; x amt, y d0, z d1, w d2 | x d3, y sun_from, z elev0, w elev1
float4 _AlpineHazeCol, _AlpineHaze, _AlpineHaze2;
// dawn grade: x unlit_desat, y unlit_k, z painted_dawn, w peak_paint | tint
float4 _AlpineGrade, _AlpineGradeTint;
// dawn peak: x z0, y z1, z noise amplitude (m), w noise size (m) | warm_dir (xyz) | colour | x face0, y face1, z peak_k, w peak_add
float4 _AlpinePeak, _AlpinePeakDir, _AlpinePeakCol, _AlpinePeakK;
// dawn layers: x amount, y ln d0, z ln d1 | shade_out: x ln d0, y ln d1, z on
float4 _AlpineShade, _AlpineShadeCol, _AlpineShadeOut;
float4 _AlpineMist, _AlpineMistCol, _AlpineMistZ;     // MistZ: x y0, y y1
float4 _AlpineFog, _AlpineFogCol, _AlpineFogZ;
float4 _AlpineDawnK;             // x: master for the surface layers (peak add, shade, mist, fog), y: master for the grade

float ALsmooth(float a, float b, float x) { float t = saturate((x - a) / (b - a)); return t * t * (3.0 - 2.0 * t); }
float ALlum(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

// value noise in 3D, 0..1 (Blender's Noise Texture stands in: only its scale matters here)
float ALhash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float ALnoise(float3 x)
{
    float3 i = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(ALhash(i + float3(0, 0, 0)), ALhash(i + float3(1, 0, 0)), f.x),
                     lerp(ALhash(i + float3(0, 1, 0)), ALhash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(ALhash(i + float3(0, 0, 1)), ALhash(i + float3(1, 0, 1)), f.x),
                     lerp(ALhash(i + float3(0, 1, 1)), ALhash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}
float ALfbm(float3 x) { return 0.62 * ALnoise(x) + 0.38 * ALnoise(x * 2.03 + 11.7); }

float ALtoward(float3 v)
{
    float2 sh = _AlpineSunDir.xz; float shl = length(sh); sh = shl > 1e-4 ? sh / shl : float2(0, 1);
    return dot(v.xz, sh);
}

// the day air
float3 ALAirDay(float3 col, float3 posWS, float dist, float airK)
{
    float3 v = normalize(posWS - _WorldSpaceCameraPos);
    float3 air = lerp(_AlpineAirCool.rgb, _AlpineAirWarm.rgb, ALsmooth(-0.3, 0.9, ALtoward(v)));
    float fa = ALsmooth(_AlpineAir.y, _AlpineAir.z, log(max(dist, 1.0))) * _AlpineAir.x * airK;
    return lerp(col, air, fa);
}

// the dawn air
float3 ALAirDawn(float3 col, float dist, float airK)
{
    float fa = ALsmooth(_AlpineDAir.y, _AlpineDAir.z, log(max(dist, 1.0))) * _AlpineDAir.x * airK;
    return lerp(col, _AlpineDAirCol.rgb, fa);
}

// the day haze (after the air)
float3 ALHaze(float3 col, float3 posWS, float dist)
{
    if (_AlpineHaze.x <= 0.0) return col;
    float3 v = normalize(posWS - _WorldSpaceCameraPos);
    float fh = ALsmooth(_AlpineHaze.y, _AlpineHaze.z, dist) * (1.0 - ALsmooth(_AlpineHaze.w, _AlpineHaze2.x, dist));
    fh *= ALsmooth(_AlpineHaze2.y, 0.8, ALtoward(v));
    fh *= 1.0 - ALsmooth(_AlpineHaze2.z, _AlpineHaze2.w, abs(v.y));
    return lerp(col, _AlpineHazeCol.rgb, fh * _AlpineHaze.x);
}

// 0..1: high (above peak z, its line broken by noise) and turned to the warm light
float ALPeakMask(float3 posWS, float3 nWS)
{
    float nz = ALnoise(posWS / max(_AlpinePeak.w, 1.0));
    float yj = posWS.y + (nz - 0.5) * 2.0 * _AlpinePeak.z;
    return ALsmooth(_AlpinePeak.x, _AlpinePeak.y, yj) * ALsmooth(_AlpinePeakK.x, _AlpinePeakK.y, dot(nWS, _AlpinePeakDir.xyz));
}

// FORMAT §7 grade(): a self-lit colour at dawn
float3 ALGrade(float3 col, float3 posWS, float3 nWS)
{
    float3 c = lerp(col, ALlum(col).xxx, _AlpineGrade.x) * _AlpineGradeTint.rgb * _AlpineGrade.y;
    c = lerp(c, col * _AlpinePeakCol.rgb * _AlpinePeakK.z, ALPeakMask(posWS, nWS) * _AlpineGrade.w);
    return lerp(col, c, _AlpineDawnK.y);
}

// FORMAT §7 surface(): the warm add on high faces (x pk), then the shade, the low mist, the far fog
float3 ALSurface(float3 col, float3 posWS, float3 nWS, float dist, float pk)
{
    float k = _AlpineDawnK.x;
    col += _AlpinePeakCol.rgb * ALPeakMask(posWS, nWS) * _AlpinePeakK.w * pk * k;
    float ln = log(max(dist, 1.0));
    float sf = ALsmooth(_AlpineShade.y, _AlpineShade.z, ln) * _AlpineShade.x;
    if (_AlpineShadeOut.z > 0.5) sf *= 1.0 - ALsmooth(_AlpineShadeOut.x, _AlpineShadeOut.y, ln);
    col = lerp(col, _AlpineShadeCol.rgb, sf * k);
    float mf = ALsmooth(_AlpineMist.y, _AlpineMist.z, ln) * (1.0 - ALsmooth(_AlpineMistZ.x, _AlpineMistZ.y, posWS.y)) * _AlpineMist.x;
    col = lerp(col, _AlpineMistCol.rgb, mf * k);
    float ff = ALsmooth(_AlpineFog.y, _AlpineFog.z, ln) * (1.0 - ALsmooth(_AlpineFogZ.x, _AlpineFogZ.y, posWS.y)) * _AlpineFog.x;
    col = lerp(col, _AlpineFogCol.rgb, ff * k);
    return col;
}

// cloud shadows drifting over the meadow (scene_alpine CLOUD_SHADOW): 1 in sun .. (1 - amount) x tint under a cloud.
// _AlpineCloud: x 1/scale (per m), y cover (share of the ground under cloud), z softness, w amount (0 = off)
// _AlpineCloudTint: rgb tint of the shade; _AlpineCloudWind: xy drift (m/s)
float4 _AlpineCloud, _AlpineCloudTint, _AlpineCloudWind;
// (Sound Garden, fluid: the geese, s1_geese) a V of soft shadows gliding over the meadow, in the same place as the cloud
// shadows, so the plants and the far grass layer take them alike (LuluGroove.hlsl LGGeese; 0 = none)
#include "LuluGroove.hlsl"
float3 ALCloudShadow(float3 posWS)
{
    float3 s = float3(1, 1, 1);
    if (_AlpineCloud.w > 0.0)
    {
        float2 p = (posWS.xz - _AlpineCloudWind.xy * _Time.y) * _AlpineCloud.x;
        float n = ALfbm(float3(p, 0.37));
        float c = ALsmooth(1.0 - _AlpineCloud.y - _AlpineCloud.z, 1.0 - _AlpineCloud.y + _AlpineCloud.z, n);
        s = lerp(float3(1, 1, 1), (1.0 - _AlpineCloud.w) * _AlpineCloudTint.rgb, c);
    }
    if (_LuluGeeseB.w > 0.0)
    {
        float g = LGGeese(posWS.xz);
        if (g > 0.0) s *= lerp(float3(1, 1, 1), (1.0 - saturate(_LuluGeeseB.w)) * (_AlpineCloud.w > 0.0 ? _AlpineCloudTint.rgb : float3(1, 1, 1)), g);
    }
    return s;
}

// interleaved gradient noise, for dithered (alpha-clipped) fades
float ALdither(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))); }

#endif
