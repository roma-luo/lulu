// The river's real light (Docs/RIVER_PORT_PLAN.md §11, 2026-11-22): the Blender stream's Cycles materials
// (Tools/blender/river/cycles_kit.py thin() and solid(); numbers from scene_underwater.py STREAM) worked out by hand,
// the way chapter 1 does its plants (AlpinePlant.hlsl ALThin; PAINTERLY_RECIPE 9.2): not URP's lighting.
//   thin sheet (leaves, pads, stems, petals): (1 - trans) x albedo x (sun on the side we see + sky)
//                                            + trans x (albedo -> tint by mix) x gain x (sun from behind + sky behind)
//   solid (the bank): albedo x (sun + sky)
// The sun's cast shadow is URP's shadow map of the one sun (RiverLight steers TimeOfDay's sun; nothing added to Boot).
// In a shadow a share `pass` of the sun still comes through, tinted (Cycles' see-through on shadow rays).
// Include after LuluRiver.hlsl, in forward passes only (it needs the shadow map's declarations).
#ifndef LULU_RIVER_LIGHT_INCLUDED
#define LULU_RIVER_LIGHT_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"      // (LerpWhiteTo, for Shadows.hlsl)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float4 _RiverShadowK;                     // x: how much the cast shadows count (0 none .. 1), y: m the lookup moves out of the sheet
                                          //    towards the sun (a thin sheet must not shadow itself), z: m along the sun's direction
float4 _RiverShadowSoft;                  // (2nd pass) x: penumbra radius (m) at the occluder, y: + m per m of leaf over the point,
                                          //    z: taps (1 = one hard lookup), w: the most it can be (m)
float4 _RiverLeafA, _RiverLeafTint, _RiverLeafPassTint;      // A: trans, mix, gain, shadow pass (LEAF_*)
float4 _RiverStemA;                                          // the stems (STEM_TRANS; the leaves' tint; half the pass)
float4 _RiverFlowerA, _RiverFlowerTint, _RiverFlowerPassTint;// FLOWER_*
float4 _RiverVeins;                                          // x: LEAF_VEINS, y: LEAF_VEIN_DARK, z: LEAF_VEIN_WIDTH
float4 _RiverOwn;                                            // x: leaves', y: stems', z: petals', w: the bank's unlit own-colour share
float4 _RiverSolidA;                                         // x: the bank's albedo x, y: the seed heads' albedo x
float4 _RiverWrap;                                           // (2nd pass) how soft the turn from lit to unlit is: x leaves, y stems, z petals, w solids
float4 _RiverBounceLeaf, _RiverBounceWater;                  // (2nd pass) light bounced down from the lit leaves above / up off the water (colour x strength)
float4 _RiverFlatten;                                        // (2nd pass) x: leaves' normals pulled to the leaf's own up, y: petals' to the head's up
float4 _RiverFlowerKeySoft;                                  // (2nd pass) x: how softly the petals' key colours blend (0 = hard, as the flat paint)
float4 _RiverFaceSoft;                                       // (2nd pass) x: leaves', y: stems', z: petals' band (in cos) over which the seen side turns softly
float4 _RiverBounceB;                                        // x: metres over the water over which the water's bounce fades (63 %)

// a sheet's normal turned to the side the eye is on (whatever way the mesh's winding and normals run)
float3 LRFaceEye(float3 normalWS, float3 p)
{
    float3 n = normalize(normalWS);
    return dot(n, _WorldSpaceCameraPos - p) < 0.0 ? -n : n;
}

// (2nd pass) the smooth normal on the side of the face the eye sees: the side is decided by the FACE (its geometric
// normal, from the screen derivatives), not by the smooth normal, so a cupped or waved sheet seen at a slant does not flip
// its light at the line where the smooth normal turns away from the eye (that line was a hard edge across the leaf).
// flatTo / flatten: pulled that far towards one normal for the whole sheet (the leaf's own up), for one soft gradient.
float3 LRSheetNormal(float3 normalWS, float3 p, float3 flatTo, float flatten)
{
    float3 ng = normalize(cross(ddy(p), ddx(p)));
    float3 v = _WorldSpaceCameraPos - p;
    if (dot(ng, v) < 0.0) ng = -ng;
    float3 n = normalize(normalWS);
    if (dot(n, ng) < 0.0) n = -n;
    if (flatten > 0.0)
    {
        float3 f = dot(flatTo, ng) < 0.0 ? -flatTo : flatTo;
        n = normalize(lerp(n, f, flatten));
    }
    return n;
}

// one lookup of the sun's shadow map (as MainLightRealtimeShadow, hard: the softness is the taps' disc; written out so the
// loop does not pull in URP's soft-shadow path, which warned of a division by zero in a loop)
float LRShadowTap(float3 q)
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

// the sun reaching p (1 lit .. 0 in shadow); nSun: the sheet's normal on the sun's side. (2nd pass) soft: a disc of taps
// across the sun's direction, its radius growing with how far the leaf over the point is (from the darks' map): a leaf just
// over a pad throws a crisp shadow, the roof 4 m up a wide soft one (Cycles: the sun's 2 degrees plus the light through and
// bounced off the leaves). radiusK: x the radius here (the water's own, water.shadow_soft).
// (4th pass) taps and jitter given: Lulu/Toon's banded light turned the jittered grain into white specks, so it asks for more
// taps in a fixed pattern (jitter 0)
float LRShadowEx(float3 p, float3 nSun, float radiusK, float tapsF, float jitter)
{
    float3 L = _RiverSunDir.xyz;
    float3 q = p + nSun * _RiverShadowK.y + L * _RiverShadowK.z;
    int taps = (int)round(tapsF);
    float r = min(_RiverShadowSoft.x + LRCoverOver(p) * _RiverShadowSoft.y, _RiverShadowSoft.w) * radiusK;
    float s;
    if (taps <= 1 || r <= 1e-3) s = LRShadowTap(q);
    else
    {
        float3 t = normalize(cross(L, abs(L.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0)));
        float3 b = cross(L, t);
        // turned per spot (a fine world-space hash, so it does not crawl with the camera); the painterly pass melts the grain
        float rot = LRhash3(p * 3.1, 77u) * 6.2831853 * jitter;
        float sum = 0.0;
        [loop] for (int i = 0; i < 16; i++)
        {
            if (i >= taps) break;
            float rr = sqrt((i + 0.5) / taps) * r;
            float a = i * 2.3999632 + rot;
            sum += LRShadowTap(q + (t * cos(a) + b * sin(a)) * rr);
        }
        s = sum / taps;
    }
    return lerp(1.0, s, _RiverShadowK.x);
}
float LRShadow(float3 p, float3 nSun, float radiusK) { return LRShadowEx(p, nSun, radiusK, _RiverShadowSoft.z, 1.0); }
float LRShadow(float3 p, float3 nSun) { return LRShadow(p, nSun, 1.0); }

// the light that does not come straight from the sun, on a face with normal n: the sky (taken away under the roof), the
// lit leaves' yellow-green bounced down under the roof, and the water's blue-green bounced up near it
float3 LRAmbient(float3 n, float3 p)
{
    float cover = LRSkyCover(p);
    float3 skyK = lerp(float3(1, 1, 1), _RiverSkyCoverTint.rgb * _RiverSkyCover.x, cover);
    float3 c = LRSkyAt(n) * skyK;
    c += _RiverBounceLeaf.rgb * cover * (0.5 + 0.5 * n.y);
    float h = max(p.y - _LuluDarkC.z, 0.0);
    c += _RiverBounceWater.rgb * exp(-h / max(_RiverBounceB.x, 0.05)) * (0.5 - 0.5 * n.y);
    return c;
}

// a soft turn from lit to unlit (wrap 0 = Lambert; up = the light reaches round further, the terminator melts)
float LRWrap(float x, float w) { return saturate((x + w) / (1.0 + w)); }

// a thin sheet seen from the side n faces (n points at the eye); A = (trans, mix, gain, pass)
float3 LRThin(float3 albedo, float3 n, float3 p, float4 A, float3 tint, float3 passTint, float veinLine, float own, float wrap)
{
    float3 L = _RiverSunDir.xyz;
    float ndl = dot(n, L);
    float sh = LRShadow(p, ndl >= 0.0 ? n : -n, 1.0);
    float3 sun = _RiverSunCol.rgb * lerp(A.w * passTint, float3(1, 1, 1), sh);
    float3 front = sun * LRWrap(ndl, wrap) + LRAmbient(n, p);
    float3 thru = sun * LRWrap(-ndl, wrap) + LRAmbient(-n, p);
    float3 tcol = lerp(albedo, tint, A.y) * A.z * (1.0 - veinLine * _RiverVeins.y);
    float3 c = albedo * front * (1.0 - A.x) + tcol * thru * A.x;
    return lerp(c, albedo, own);
}
float3 LRThin(float3 albedo, float3 n, float3 p, float4 A, float3 tint, float3 passTint, float veinLine, float own)
{
    return LRThin(albedo, n, p, A, tint, passTint, veinLine, own, 0.0);
}

// (2nd pass) the thin sheet without any hard switch of side: N is the smooth normal as the mesh has it (not turned to the
// eye). The light for "seeing the N side" and for "seeing the other side" is worked out once each (the same two terms,
// swapped) and blended by how the smooth normal faces the eye, over a band faceSoft wide. Turning the normal to the eye per
// triangle (LRSheetNormal) made a stair-stepped hard edge wherever a cupped leaf or a curled petal turns its other side to
// the eye (the per-triangle face decides); here that turn is a soft gradient. flatTo / flatten: as LRSheetNormal.
float3 LRThinSoft(float3 albedo, float3 normalWS, float3 p, float4 A, float3 tint, float3 passTint, float veinLine, float own,
                  float wrap, float faceSoft, float3 flatTo, float flatten)
{
    float3 N = normalize(normalWS);
    if (flatten > 0.0) N = normalize(lerp(N, dot(flatTo, N) < 0.0 ? -flatTo : flatTo, flatten));
    float3 L = _RiverSunDir.xyz;
    float ndl = dot(N, L);
    float sh = LRShadow(p, ndl >= 0.0 ? N : -N, 1.0);
    float3 sun = _RiverSunCol.rgb * lerp(A.w * passTint, float3(1, 1, 1), sh);
    float3 a = sun * LRWrap(ndl, wrap) + LRAmbient(N, p);        // light arriving on the N side
    float3 b = sun * LRWrap(-ndl, wrap) + LRAmbient(-N, p);      // ... on the other side
    float3 tcol = lerp(albedo, tint, A.y) * A.z * (1.0 - veinLine * _RiverVeins.y);
    float3 seeN = albedo * a * (1.0 - A.x) + tcol * b * A.x;
    float3 seeO = albedo * b * (1.0 - A.x) + tcol * a * A.x;
    float f = smoothstep(-faceSoft, faceSoft, dot(N, normalize(_WorldSpaceCameraPos - p)));
    return lerp(lerp(seeO, seeN, f), albedo, own);
}

// a solid surface (diffuse); own: share of its own colour shown unlit
float3 LRSolid(float3 albedo, float3 n, float3 p, float own)
{
    float ndl = dot(n, _RiverSunDir.xyz);
    float lit = LRWrap(ndl, _RiverWrap.w);
    float sh = lit > 0.0 ? LRShadow(p, n, 1.0) : 0.0;
    float3 c = albedo * (_RiverSunCol.rgb * lit * sh + LRAmbient(n, p));
    return lerp(c, albedo, own);
}

// LEAF_VEINS: the dark veins fanning round a leaf, seen in the light through it (cycles_kit.thin(veins=True)):
// ang = the turn round the navel (0..1), v = navel (0) to rim (1). 1 on a vein.
float LRVeinLine(float ang, float v)
{
    if (_RiverVeins.y <= 0.0) return 0.0;
    float fr = frac(ang * _RiverVeins.x);
    float d = min(fr, 1.0 - fr);
    float w = _RiverVeins.z * 0.5;
    return LRramp(d, w, w * 0.4) * LRramp(v, 0.04, 0.12);
}

#endif
