// The water's ripples as the water shaders read them (Lulu/Water: LuluWaterPass.hlsl; Lulu/GorgeWater).
// Two sources, one way of showing them:
//   · the ripple field (WaterRipples.cs, Hidden/Lulu/WaterRippleSim): a real, travelling height field in a square window
//     round the boat; oars, the bow, stems, fish press into it;
//   · the ambient swell: a weak, always-there, large-scale slow wave over all the water (analytic noise), so the water
//     breathes when nothing touches it.
// Their slope (dh/dx, dh/dz) is used to (1) push the reflection's and the refraction's look-ups about, (2) lay a soft light
// band on the side of a wave that faces the light and a deep, pure dark band on the side turned away (wide soft colour
// bands, not lines), (3) tilt the normal of the clear water and the gorge's water. All the numbers are globals set every
// frame by WaterRipples from BoatFxParams.field (-boatfx json); unset (0) they do nothing.
#ifndef LULU_WATER_RIPPLE_INCLUDED
#define LULU_WATER_RIPPLE_INCLUDED

TEXTURE2D(_LuluRippleTex); SAMPLER(sampler_LuluRippleTex);
float4 _LuluRippleRect;     // x, y: world x, z of the window's corner; z: 1 / its side (1/m); w: one texel (m)
float4 _LuluRippleA;        // x: the field on (0..1), y: x its slope (slopeGain), z: the slope's sampling step (texels), w: debug view (1 = height as grey)
float4 _LuluRippleB;        // x: distort (px of 1080 rows per unit of slope), y: light, z: dark, w: soft (slope for a full band)
float4 _LuluRippleC;        // x: ambient (slope), y: ambient scale (waves per m), z: ambient speed (m/s), w: debug gain (grey per m)
float4 _LuluRippleD;        // x, y: the field fades out from x to y metres from the eye; z, w: the ambient swell, the same
float4 _LuluRippleE;        // x: normal tilt per unit of slope, y: share of the distort in the refraction, z: the view's share in the light's way, w: -
float4 _LuluRippleLight;    // rgb: the light band's own colour (linear; x the light's colour), a: tint (0 = what the water mirrors, 1 = this)
float4 _LuluRippleDark;     // rgb: the dark band multiplies the water by this (linear: deep and pure, not grey), a: -

float LWRramp01(float x, float a, float b) { return b > a ? saturate((x - a) / (b - a)) : 1.0 - step(a, x); }

// the field's height here (m); 0 outside the window or with the field off
float LuluRippleHeight(float2 xz)
{
    float2 uv = (xz - _LuluRippleRect.xy) * _LuluRippleRect.z;
    if (uv.x <= 0.0 || uv.y <= 0.0 || uv.x >= 1.0 || uv.y >= 1.0) return 0.0;
    return SAMPLE_TEXTURE2D_LOD(_LuluRippleTex, sampler_LuluRippleTex, uv, 0).r;
}

float LWRhash(float2 p)
{
    p = frac(p * float2(233.34, 851.73));
    p += dot(p, p + 23.45);
    return frac(p.x * p.y);
}
float LWRnoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float a = LWRhash(i), b = LWRhash(i + float2(1, 0)), c = LWRhash(i + float2(0, 1)), d = LWRhash(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}
// the ambient swell's height (about -0.5..0.5): two slow layers drifting across each other
float LWRambient(float2 xz)
{
    float t = _Time.y * _LuluRippleC.z;
    float2 p = xz * _LuluRippleC.y;
    return (LWRnoise(p + float2(t * 0.8, t * 0.45)) - 0.5) * 0.65
         + (LWRnoise(p * float2(1.9, 1.6) + float2(-t * 0.6, t * 0.9) + 17.3) - 0.5) * 0.35;
}

// The slope (dh/dx, dh/dz) of the field and the ambient swell at a world point `dist` metres from the eye; h: the
// field's height there (m, for the debug view).
float2 LuluRippleSlope(float3 positionWS, float dist, out float h)
{
    h = 0.0;
    float2 s = 0.0;
    if (_LuluRippleA.x > 0.0)
    {
        float fade = 1.0 - LWRramp01(dist, _LuluRippleD.x, _LuluRippleD.y);
        float2 xz = positionWS.xz;
        h = LuluRippleHeight(xz);
        if (fade > 0.0)
        {
            float e = max(_LuluRippleA.z, 0.5) * _LuluRippleRect.w;
            float gx = LuluRippleHeight(xz + float2(e, 0)) - LuluRippleHeight(xz - float2(e, 0));
            float gz = LuluRippleHeight(xz + float2(0, e)) - LuluRippleHeight(xz - float2(0, e));
            s += float2(gx, gz) / (2.0 * e) * _LuluRippleA.y * _LuluRippleA.x * fade;
        }
    }
    if (_LuluRippleC.x > 0.0 && _LuluRippleC.y > 0.0)
    {
        float fade = 1.0 - LWRramp01(dist, _LuluRippleD.z, _LuluRippleD.w);
        if (fade > 0.0)
        {
            float e = 0.15 / _LuluRippleC.y;               // a small share of one wave
            float a0 = LWRambient(positionWS.xz);
            float2 g = float2(LWRambient(positionWS.xz + float2(e, 0)) - a0, LWRambient(positionWS.xz + float2(0, e)) - a0) / e;
            // normalised so `ambient` is roughly the steepest slope it reaches
            s += g / (_LuluRippleC.y * 4.0) * _LuluRippleC.x * fade;
        }
    }
    return s;
}

// the slope's push on the screen (in units of slope, x along the screen's x, y along its y as the water recedes)
float2 LuluRippleScreen(float2 slope)
{
    float3 r = UNITY_MATRIX_V[0].xyz, f = -UNITY_MATRIX_V[2].xyz;
    float2 rr = r.xz, ff = f.xz;
    rr = dot(rr, rr) > 1e-6 ? normalize(rr) : float2(1, 0);
    ff = dot(ff, ff) > 1e-6 ? normalize(ff) : float2(0, 1);
    return float2(dot(slope, rr), dot(slope, ff));
}

// the push as a uv offset (px of a 1920 x 1080 picture), x `share` (1 for the reflection, _LuluRippleE.y for the refraction)
float2 LuluRippleUV(float2 slope, float share)
{
    return LuluRippleScreen(slope) * _LuluRippleB.x * share * float2(1.0 / 1920.0, 1.0 / 1080.0);
}

// The bands: `lightXZ` the light's way (towards it, world x z), `toEye` unit (surface to eye), `mirrorCol` what the water
// mirrors (the light band goes towards it), `keyCol` the light's colour (x the band's own colour).
float3 LuluRippleShade(float3 col, float2 slope, float2 lightXZ, float3 toEye, float3 mirrorCol, float3 keyCol)
{
    if (_LuluRippleB.y <= 0.0 && _LuluRippleB.z <= 0.0) return col;
    if (dot(slope, slope) < 1e-10) return col;
    float2 L = dot(lightXZ, lightXZ) > 1e-6 ? normalize(lightXZ) : float2(0, 1);
    float2 E = dot(toEye.xz, toEye.xz) > 1e-6 ? normalize(toEye.xz) : L;
    L = lerp(L, E, saturate(_LuluRippleE.z));
    L = dot(L, L) > 1e-6 ? normalize(L) : float2(0, 1);
    // a face whose normal (-dh/dx, 1, -dh/dz) leans towards the light
    float s = dot(-slope, L) / max(_LuluRippleB.w, 1e-4);
    float lit = smoothstep(0.0, 1.0, saturate(s)), shade = smoothstep(0.0, 1.0, saturate(-s));
    float3 band = lerp(mirrorCol, _LuluRippleLight.rgb * keyCol, saturate(_LuluRippleLight.a));
    col = lerp(col, band, lit * saturate(_LuluRippleB.y));
    col *= lerp(float3(1, 1, 1), _LuluRippleDark.rgb, shade * saturate(_LuluRippleB.z));
    return col;
}

// the debug view: the field's height as grey inside the window (mid grey = still), the rest darkened
float3 LuluRippleDebug(float3 col, float3 positionWS, float h)
{
    if (_LuluRippleA.w < 0.5) return col;
    float2 uv = (positionWS.xz - _LuluRippleRect.xy) * _LuluRippleRect.z;
    if (_LuluRippleA.x <= 0.0 || uv.x <= 0.0 || uv.y <= 0.0 || uv.x >= 1.0 || uv.y >= 1.0) return col * 0.35;
    float g = saturate(0.5 + h * _LuluRippleC.w);
    return float3(g, g, g);
}

#endif
