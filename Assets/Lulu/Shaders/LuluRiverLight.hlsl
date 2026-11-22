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
float4 _RiverLeafA, _RiverLeafTint, _RiverLeafPassTint;      // A: trans, mix, gain, shadow pass (LEAF_*)
float4 _RiverStemA;                                          // the stems (STEM_TRANS; the leaves' tint; half the pass)
float4 _RiverFlowerA, _RiverFlowerTint, _RiverFlowerPassTint;// FLOWER_*
float4 _RiverVeins;                                          // x: LEAF_VEINS, y: LEAF_VEIN_DARK, z: LEAF_VEIN_WIDTH
float4 _RiverOwn;                                            // x: leaves', y: stems', z: petals', w: the bank's unlit own-colour share
float4 _RiverSolidA;                                         // x: the bank's albedo x, y: the seed heads' albedo x

// a sheet's normal turned to the side the eye is on (whatever way the mesh's winding and normals run)
float3 LRFaceEye(float3 normalWS, float3 p)
{
    float3 n = normalize(normalWS);
    return dot(n, _WorldSpaceCameraPos - p) < 0.0 ? -n : n;
}

// the sun reaching p (1 lit .. 0 in shadow); nSun: the sheet's normal on the sun's side
float LRShadow(float3 p, float3 nSun)
{
    float3 q = p + nSun * _RiverShadowK.y + _RiverSunDir.xyz * _RiverShadowK.z;
    float s = MainLightRealtimeShadow(TransformWorldToShadowCoord(q));
    s = lerp(s, 1.0, GetMainLightShadowFade(q));
    return lerp(1.0, s, _RiverShadowK.x);
}

// a thin sheet seen from the side n faces (n points at the eye); A = (trans, mix, gain, pass)
float3 LRThin(float3 albedo, float3 n, float3 p, float4 A, float3 tint, float3 passTint, float veinLine, float own)
{
    float3 L = _RiverSunDir.xyz;
    float ndl = dot(n, L);
    float sh = LRShadow(p, ndl >= 0.0 ? n : -n);
    float3 sun = _RiverSunCol.rgb * lerp(A.w * passTint, float3(1, 1, 1), sh);
    float3 skyK = LRSkyK(p);
    float3 front = sun * saturate(ndl) + LRSkyAt(n) * skyK;
    float3 thru = sun * saturate(-ndl) + LRSkyAt(-n) * skyK;
    float3 tcol = lerp(albedo, tint, A.y) * A.z * (1.0 - veinLine * _RiverVeins.y);
    float3 c = albedo * front * (1.0 - A.x) + tcol * thru * A.x;
    return lerp(c, albedo, own);
}

// a solid surface (diffuse); own: share of its own colour shown unlit
float3 LRSolid(float3 albedo, float3 n, float3 p, float own)
{
    float ndl = dot(n, _RiverSunDir.xyz);
    float sh = ndl > 0.0 ? LRShadow(p, n) : 0.0;
    float3 c = albedo * (_RiverSunCol.rgb * saturate(ndl) * sh + LRSkyAt(n) * LRSkyK(p));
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
