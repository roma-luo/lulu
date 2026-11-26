// The ending's night sky (Tools/blender/ending/scene_night_lake.py world(), sky_colour(), star_layers(); the night desert,
// 50_NightDesert): the sky's colour, the uneven stars (four layers, a band, loose clumps, some warm), the warm cluster and
// the crescent moon. Reusable: it reads NO global. Everything comes in through NKSky / NKStars (fill them from material
// properties or globals: NK_STARS_FROM_PROPS below, NK_SKY_FROM_ND_GLOBALS for the desert's director's globals).
//
// Directions are in the ending's BLENDER frame: x right, y forward, z up (the desert-local Unity direction (x, y, z) is
// (x, z, y) here). Azimuth from +y towards +x, elevation over the horizon, both degrees, as in the script.
// Needs a noise: NK_NOISE(p, detail) defaults to Gorge.hlsl's GZfbmB (Blender's Noise Texture): include Gorge.hlsl first,
// or define NK_NOISE and NK_HASH3 (a uint3 -> uint hash) before including this.
#ifndef LULU_NIGHT_SKY_INCLUDED
#define LULU_NIGHT_SKY_INCLUDED

#ifndef NK_NOISE
#define NK_NOISE(p, d) GZfbmB(p, d)
#endif
#ifndef NK_HASH
#define NK_HASH(u) GZpcg(u)
#endif

// Blender's Map Range with SMOOTHSTEP and clamp (the script's n.ramp): x from a .. b -> 0 .. 1, smoothed
float NKr(float x, float a, float b) { float t = saturate((x - a) / (b - a)); return t * t * (3.0 - 2.0 * t); }
float3 NKDir(float azDeg, float elDeg)
{
    float a = radians(azDeg), e = radians(elDeg);
    return float3(cos(e) * sin(a), cos(e) * cos(a), sin(e));
}

struct NKSky
{
    float3 top, hor;            // SKY_TOP, SKY_HORIZON (linear)
    float4 left;                // SKY_LEFT (rgb), w SKY_LEFT_AMOUNT
    float4 glow;                // SKY_GLOW (rgb), w SKY_GLOW_SHARP
    float4 low;                 // SKY_LOW (rgb), w SKY_LOW_HEIGHT
    float4 band;                // SKY_BAND (rgb), w SKY_BAND_CLOUD
    float4 nebula;              // SKY_NEBULA (rgb), w SKY_NEBULA_SCALE
    float4 k;                   // x SKY_GLOW_HEIGHT, y SKY_ZENITH_DARK, z MOON_AZ, w MOON_EL
    float4 starBand;            // x STAR_BAND_AZ, y STAR_BAND_TILT, z STAR_BAND_WIDTH
};

struct NKStars
{
    float4 layA[4];             // STAR_LAYERS[i]: cells per unit, density, radius lo, radius hi (mrad)
    float4 layB[4];             // STAR_LAYERS[i]: size power, brightness, keep to the rich sky, warm share
    float4 colour;              // STAR_COLOUR (rgb), w STAR_BRIGHT
    float4 warmTint;            // STAR_WARM_TINT (rgb)
    float4 clumps;              // x STAR_CLUMPS, y STAR_CLUMP_SCALE, z..w STAR_LOW_FADE
    float4 warm;                // WARM_AZ, WARM_EL, WARM_RADIUS (deg), WARM_SOFT
    float4 warm2;               // WARM_SCALE, WARM_DENSITY, WARM_REPLACE, WARM_BRIGHT
    float4 warmSize;            // WARM_SIZE lo, hi (mrad), WARM_SIZE_POW
    float4 warmColour;          // WARM_COLOUR (rgb)
    float4 water;               // x WATER_STARS, y..z WATER_STAR_LOW_FADE
    float4 moon;                // MOON_RADIUS (deg), MOON_CUT_ANGLE (deg), MOON_CUT_OFFSET, MOON_CUT_SIZE
    float4 moon2;               // MOON_BRIGHT, MOON_HALO, MOON_AZ, MOON_EL
    float4 moonColour;          // MOON_COLOUR (rgb)
};

// 0 .. 1: how near d is to the band of stars' middle line
float NKStarBand(float3 d, float4 sb)
{
    float3 bn = NKDir(sb.x + 90.0, sb.y);
    float x = dot(d, bn) / max(sb.z, 1e-3);
    return exp(-x * x);
}

// sky_colour(d): horizon -> top, darker and more violet to the left, paler low under the moon, a darker zenith, the
// low band, the violet light along the band of stars, the wine-coloured patches
float3 NKSkyColour(float3 d, NKSky S)
{
    float3 c = lerp(S.hor, S.top, NKr(d.z, 0.0, 0.7));
    c = lerp(c, S.left.rgb, NKr(d.x, 0.15, -0.75) * S.left.w);
    float3 mh = NKDir(S.k.z, 0.0);
    c += S.glow.rgb * pow(max(dot(d, mh), 0.0), max(S.glow.w, 1.0)) * NKr(d.z, S.k.x, 0.0);
    if (S.k.y > 0.0) c *= lerp(1.0, 1.0 - S.k.y, NKr(d.z, 0.25, 1.0));
    c += S.low.rgb * NKr(d.z, max(S.low.w, 1e-3), 0.0);
    if (max(S.band.r, max(S.band.g, S.band.b)) > 0.0)
    {
        float b = NKStarBand(d, S.starBand);
        if (S.band.w > 0.0) b *= (1.0 - S.band.w) + NKr(NK_NOISE(d * 3.0, 4.0), 0.30, 0.72) * 1.6 * S.band.w;
        c += S.band.rgb * b;
    }
    if (max(S.nebula.r, max(S.nebula.g, S.nebula.b)) > 0.0)
        c += S.nebula.rgb * NKr(NK_NOISE((d + float3(4.1, 9.3, 2.7)) * S.nebula.w, 3.0), 0.52, 0.78) * NKr(d.z, 0.02, 0.3);
    return max(c, 0.0);
}

// The script's dots(): soft round dots from a 3D Voronoi field (F1). x = the dot 0..1, y = a per-dot random 0..1.
// scale: cells per unit; density: the share of cells with a dot; size: radius lo, hi (cell units) and its power.
float2 NKDots(float3 v, float scale, float density, float3 size, float seed)
{
    float3 q = (v + seed * float3(1.0, 0.7, 1.3)) * scale;
    float3 c = floor(q), f = q - c;
    float best = 9.0; float3 rnd = 0;
    [unroll] for (int k = -1; k <= 1; k++)
    [unroll] for (int j = -1; j <= 1; j++)
    [unroll] for (int i = -1; i <= 1; i++)
    {
        int3 cc = (int3)c + int3(i, j, k);
        uint h = NK_HASH(asuint(cc.x) + NK_HASH(asuint(cc.y) + NK_HASH(asuint(cc.z) + 7919u)));
        float3 pnt = float3(h & 1023u, (h >> 10) & 1023u, (h >> 20) & 1023u) / 1023.0;
        float3 fp = float3(i, j, k) + pnt - f;
        float dd = dot(fp, fp);
        if (dd < best)
        {
            best = dd;
            uint h2 = NK_HASH(h ^ 0x9E3779B9u);
            rnd = float3(h2 & 1023u, (h2 >> 10) & 1023u, (h2 >> 20) & 1023u) / 1023.0;
        }
    }
    float keep = rnd.x > 1.0 - density ? 1.0 : 0.0;
    float rad = size.x + pow(rnd.y, size.z) * (size.y - size.x);
    float dot1 = NKr(sqrt(best) / max(rad, 1e-4), 1.0, 0.25);
    return float2(dot1 * keep, rnd.z);
}

// The uneven stars and the warm cluster (world(): star_layers + the warm dots). mirror: the water's view (the stars come
// in much lower, WATER_STAR_LOW_FADE, x WATER_STARS). The moon is NKMoon.
float3 NKStarField(float3 d, NKSky S, NKStars T, bool mirror)
{
    float mr = 1e-3;
    float3 wd = NKDir(T.warm.x, T.warm.y);
    float cw = NKr(dot(d, wd), cos(radians(T.warm.z)), cos(radians(T.warm.z * (1.0 - T.warm.w))));
    float rich = NKStarBand(d, S.starBand);
    if (T.clumps.x > 0.0) rich = max(rich, NKr(NK_NOISE(d * T.clumps.y, 3.0), 0.50, 0.75) * T.clumps.x);
    rich *= lerp(0.25, 1.0, NKr(NK_NOISE(d * 9.0, 3.0), 0.30, 0.62));
    float3 lay = 0;
    [unroll] for (int li = 0; li < 4; li++)
    {
        float4 a = T.layA[li], b = T.layB[li];
        if (a.x <= 0.0) continue;
        float f = 1.0 - b.z + rich * b.z;
        float2 m = NKDots(d, a.x, f * a.y, float3(a.z * mr * a.x, a.w * mr * a.x, b.x), 31.0 + 7.0 * li);
        float mm = m.x * (0.35 + m.y * 0.65);
        float3 col = frac(m.y * 7.31) < b.w ? T.warmTint.rgb : T.colour.rgb;
        lay += col * mm * b.y * T.colour.w / 3.5;
    }
    lay *= 1.0 - cw * T.warm2.z * 0.5;
    float2 wm = NKDots(d, T.warm2.x, T.warm2.y, float3(T.warmSize.x * mr * T.warm2.x, T.warmSize.y * mr * T.warm2.x, T.warmSize.z), 5.0);
    float3 warmc = T.warmColour.rgb * (wm.x * cw * (0.4 + 0.6 * wm.y) * T.warm2.w);
    if (mirror) return (lay * NKr(d.z, T.water.y, T.water.z) + warmc) * T.water.x;
    return lay * NKr(d.z, T.clumps.z, T.clumps.w) + warmc;
}

// the crescent: a disc with a disc bitten out of it, and a faint halo (as on screen; camera rays only)
float3 NKMoon(float3 d, NKStars T)
{
    float3 md = NKDir(T.moon2.z, T.moon2.w);
    float3 right = normalize(cross(md, float3(0, 0, 1)));
    float3 up = cross(right, md);
    float R = radians(T.moon.x), ca = radians(T.moon.y);
    float3 m2 = normalize(md + (right * cos(ca) + up * sin(ca)) * tan(R * T.moon.z));
    float a1 = dot(d, md);
    float disc = NKr(a1, cos(R * 1.06), cos(R * 0.94));
    float Rc = R * T.moon.w;
    float bite = NKr(dot(d, m2), cos(Rc * 1.04), cos(Rc * 0.96));
    float halo = pow(max(a1, 0.0), 4000.0) * T.moon2.y;
    return T.moonColour.rgb * (disc * (1.0 - bite) * T.moon2.x + halo);
}

// ---- fills
// the stars' and moon's numbers from material properties named _NK* (LuluNightDesertSky.shader declares them)
#define NK_STARS_FROM_PROPS(T) NKStars T; \
    T.layA[0] = _NKLayerA0; T.layA[1] = _NKLayerA1; T.layA[2] = _NKLayerA2; T.layA[3] = _NKLayerA3; \
    T.layB[0] = _NKLayerB0; T.layB[1] = _NKLayerB1; T.layB[2] = _NKLayerB2; T.layB[3] = _NKLayerB3; \
    T.colour = float4(_NKStarColour.rgb, _NKStarBright); T.warmTint = _NKWarmTint; T.clumps = _NKClumps; \
    T.warm = _NKWarm; T.warm2 = _NKWarm2; T.warmSize = _NKWarmSize; T.warmColour = _NKWarmColour; T.water = _NKWater; \
    T.moon = _NKMoon; T.moon2 = _NKMoon2; T.moonColour = _NKMoonColour;

// the sky's colour from the night desert director's globals (NightDesertDirector.Apply: _NDSky*)
float4 _NDSkyTop, _NDSkyHor, _NDSkyLeft, _NDSkyGlow, _NDSkyLow, _NDSkyBand, _NDSkyNebula, _NDSkyK, _NDStarBand;
#define NK_SKY_FROM_ND_GLOBALS(S) NKSky S; \
    S.top = _NDSkyTop.rgb; S.hor = _NDSkyHor.rgb; S.left = _NDSkyLeft; S.glow = _NDSkyGlow; S.low = _NDSkyLow; \
    S.band = _NDSkyBand; S.nebula = _NDSkyNebula; S.k = _NDSkyK; S.starBand = _NDStarBand;

#endif
