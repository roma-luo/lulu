// The night desert (chapter 5, 50_NightDesert): what its shaders share. Globals set every frame by NightDesertDirector
// (always, also while the gorge is the chapter and the desert only streamed in). Include after Gorge.hlsl and NightSky.hlsl.
//   _NDWorldToLocal   world -> desert-local (the export's frame: the lake's water at y 0)
//   _NDAir            FOG_START (m), FOG_DIST (m), FOG_BRIGHT, FOG_LOW
//   _NDAir2           FOG_BASE (m over the water), FOG_HEIGHT (m), WATER_FOG, x the air (nd.air_k)
//   _NDWaterY         the lake's water, world y: a camera under it is the lake's mirror (GorgeReflection)
//   _NightReflTex, _NightReflOn   the lake's mirror (GorgeReflection.Configure)
#ifndef LULU_NIGHT_DESERT_INCLUDED
#define LULU_NIGHT_DESERT_INCLUDED

float4x4 _NDWorldToLocal;
float4 _NDAir, _NDAir2;
float _NDWaterY;
float _NightReflOn;

// a world direction -> the ending's Blender frame (x right, y forward, z up) of the desert
float3 NDToBlender(float3 dirWS)
{
    float3 l = mul((float3x3)_NDWorldToLocal, dirWS);
    return float3(l.x, l.z, l.y);
}

// is this camera the lake's mirror (it sits under the water)?
bool NDMirrorCamera() { return _NightReflOn > 0.0 && _WorldSpaceCameraPos.y < _NDWaterY - 0.01; }

// The ending's air (ground_material FOG_*): far ground fades into the sky's own colour in the direction looked along
// (below the horizon: the horizon's), x FOG_BRIGHT; thinner on ground standing over FOG_BASE (FOG_LOW, FOG_HEIGHT).
// localY: the point's height over the water (desert-local y). k: x (1 on the ground, WATER_FOG on the water).
float3 NDAir(float3 col, float3 posWS, float localY, NKSky S, float k)
{
    float3 v = posWS - _WorldSpaceCameraPos;
    float d = length(v);
    float3 vb = NDToBlender(v / max(d, 1e-4));
    vb = normalize(float3(vb.x, vb.y, max(vb.z, 0.0)) + float3(0, 1e-5, 0));
    float fd = max(d - _NDAir.x, 0.0) / max(_NDAir.y, 1.0);
    float up = max(localY - _NDAir2.x, 0.0);
    fd *= exp(-up / max(_NDAir2.y, 0.01)) * _NDAir.w + (1.0 - _NDAir.w);
    float ff = (1.0 - exp(-fd)) * k * _NDAir2.w;
    return lerp(col, NKSkyColour(vb, S) * _NDAir.z, saturate(ff));
}

#endif
