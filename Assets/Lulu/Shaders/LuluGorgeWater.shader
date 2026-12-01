// The gorge's water (Blender water_shader() + scenery_kit.open_water(); PAINTERLY_RECIPE 10.4 "映天的浅水"): the
// lotus zone's sheet (the builder's mesh), the open water (s > 100) and the dry bed's thread. Not Lulu/Water (the river's,
// session D's): a small one of its own.
//   · what is under it: the camera's opaque texture, tinted, going to the water's own colour with depth (the depth is in
//     the mesh, UV1.y, as in Blender: no depth texture needed);
//   · the sky in it by Fresnel (SC_WATER_REFL low .. high), and a simple stand-in for the walls in it: below an elevation
//     the reflected ray meets "the walls" (_ReflWall) instead of the sky;
//   · along s: the stream's old water (s < LOTUS_WATER_S) to the gorge's (LOTUS_WATER_S) to the sky mirror (SC_WATER_S);
//   · the sun's glint, the cast shadow darkening it, then the air.
// (2026-11-25, 10.4 option 1) The mirror: GorgeReflection's planar camera renders into _GorgeReflTex (_GorgeReflOn > 0
// while it does); _ReflTexOn x that replaces the sky / march where s is under _ReflTexS (the planar camera mirrors in the
// open water's plane, y water_y: the dry bed's thread lies higher, so it keeps the march).
// Vertex data: UV0 (x, z), UV1 (s, depth m: > 0 under water, < 0 the ground is over the water), UV2 (u, 0).
Shader "Lulu/GorgeWater"
{
    Properties
    {
        [Header(The stream water s under LOTUS_WATER_S)]
        _StreamTint ("WATER_TINT: what is seen through it", Color) = (0.8, 0.95, 0.9, 1)
        _StreamDeep ("WATER_DEEP", Color) = (0.2, 0.64, 0.52, 1)
        _StreamClear ("WATER_CLEAR_DEPTH (m to 63 %)", Float) = 3
        _StreamOpaque ("WATER_OPAQUE", Range(0, 1)) = 0.8
        _StreamGloss ("WATER_GLOSS (reflection, the old water)", Range(0, 1)) = 0.3
        [Header(The open water mirror SC_WATER)]
        _OpenTint ("SC_WATER_TINT", Color) = (0.95, 0.97, 0.9, 1)
        _OpenDeep ("SC_WATER_DEEP", Color) = (0.34, 0.62, 0.62, 1)
        _OpenClear ("SC_WATER_CLEAR (m)", Float) = 1.4
        _OpenOpaque ("SC_WATER_OPAQUE", Range(0, 1)) = 0.6
        _OpenRefl ("SC_WATER_REFL: x straight down, y grazing", Vector) = (0.3, 1, 0, 0)
        _Fresnel ("SC_WATER_FRESNEL: the Layer Weight blend", Range(0, 1)) = 0.55
        _LotusS ("LOTUS_WATER_S: old water to the gorge's from x to y", Vector) = (55, 110, 0, 0)
        _OpenS ("SC_WATER_S: to the mirror from x to y", Vector) = (150, 175, 0, 0)
        [Header(The night)]
        _NightDeep ("WATER_NIGHT_DEEP", Color) = (0.016, 0.018, 0.09, 1)
        _NightRefl ("night reflection (NIGHT WATER_REFLECT)", Range(0, 1)) = 0.38
        [Header(Reflection)]
        _SSR ("screen-space reflection of what is on screen (walls, banks, Lulu): 0 = sky only", Range(0, 1)) = 1
        _SSRSteps ("its march: steps", Range(4, 48)) = 28
        _SSRStart ("first step (m)", Float) = 1.5
        _SSRGrow ("each step x this", Range(1.05, 2)) = 1.28
        _SSRThick ("a hit counts if the ray is behind the surface by under this share of the step's distance", Range(0.05, 2)) = 0.6
        _SSREdge ("fade to the sky this close to the screen's edges (share)", Range(0.001, 0.3)) = 0.08
        _ReflTint ("x what the reflection shows (the water's own colour on it)", Vector) = (0.92, 0.96, 0.98, 1)
        _ReflWall ("off by default: the old stand-in, walls below an elevation (sRGB x the light)", Color) = (0.45, 0.38, 0.36, 1)
        _ReflWallOn ("the old stand-in on where the march finds nothing (0 = sky)", Range(0, 1)) = 0
        _ReflWallEl ("the walls fill the reflection below this elevation (sin)", Range(0, 1)) = 0.35
        _ReflWallSoft ("how soft their top edge", Range(0.001, 0.5)) = 0.12
        _ReflK ("x the reflection", Range(0, 2)) = 1
        _ReflTexOn ("the planar mirror (GorgeReflection's _GorgeReflTex) instead of the sky / march: 0 off .. 1", Range(0, 1)) = 1
        _ReflTexS ("where: full while s < x, gone by s y (the thread of the dry bed lies above the mirror's plane)", Vector) = (270, 290, 0, 0)
        _ReflTexBend ("how far the ripples bend the mirror (screen share per unit of the tipped normal)", Range(0, 0.1)) = 0.01
        [Header(Surface)]
        _Glint ("sun glint", Range(0, 4)) = 1
        _GlintPow ("glint sharpness", Float) = 400
        _Ripple ("small ripples on the normal", Range(0, 0.3)) = 0.04
        _RippleScale ("ripples per m", Float) = 0.6
        _ShadowDark ("in a cast shadow: x", Range(0, 1)) = 0.55
        _EdgeFade ("depth (m) over which the water fades in at its edge", Float) = 0.08
        _Haze ("the air on it (x)", Range(0, 2)) = 1
        _ClipOn ("discard where s < the clip s", Float) = 1
        [Header(The hand over from the river s 0 to 30)]
        _VeilS ("the water's own body hides the bed over the hand over (the river's bed and the gorge's floor meet there at different heights and colours): none before s x, full y .. z, none after w", Vector) = (-1000, -999, -998, -997)
        _VeilK ("how much of the bed it hides there (the body's share at least this)", Range(0, 1)) = 0
        _FadeInS ("the lotus sheet over the river's own water (it is drawn after it): see-through (alpha 0) at s x, whole at s y; the river's water ends at s 30 (z 1000) under it. Off: x = y = -1000", Vector) = (-1000, -999, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Gorge.hlsl"
            // (2026-12-01) the travelling ripple field and the ambient swell (WaterRipples.cs), as on the river's water
            #include "LuluWaterRipple.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _StreamTint, _StreamDeep, _OpenTint, _OpenDeep, _OpenRefl, _LotusS, _OpenS, _NightDeep, _ReflWall, _ReflTint;
                float _StreamClear, _StreamOpaque, _StreamGloss, _OpenClear, _OpenOpaque, _Fresnel, _NightRefl;
                float _SSR, _SSRSteps, _SSRStart, _SSRGrow, _SSRThick, _SSREdge, _ReflWallOn;
                float4 _ReflTexS; float _ReflTexBend; float4 _FadeInS, _VeilS; float _VeilK;
                float _ReflWallEl, _ReflWallSoft, _ReflK, _ReflTexOn, _Glint, _GlintPow, _Ripple, _RippleScale, _ShadowDark, _EdgeFade, _Haze, _ClipOn;
            CBUFFER_END

            // march the reflected ray through the depth texture; on a hit, what the opaque picture has there
            float3 MarchReflection(float3 p, float3 R, out float hit)
            {
                hit = 0.0;
                float3 col = 0.0;
                float dist = _SSRStart;
                int steps = (int)_SSRSteps;
                [loop] for (int i = 0; i < 48; i++)
                {
                    if (i >= steps) break;
                    float3 q = p + R * dist;
                    float4 cs = TransformWorldToHClip(q);
                    if (cs.w <= 0.0) break;
                    float4 sp = ComputeScreenPos(cs);
                    float2 uv = sp.xy / sp.w;
                    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) break;
                    float sceneZ = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float rayZ = cs.w;
                    if (rayZ > sceneZ + 0.05)
                    {
                        if (rayZ - sceneZ < max(dist * _SSRThick, 1.0))
                        {
                            float2 e = min(uv, 1.0 - uv);
                            hit = saturate(min(e.x, e.y) / _SSREdge);
                            col = SampleSceneColor(uv);
                        }
                        break;
                    }
                    dist *= _SSRGrow;
                }
                return col;
            }
            float4 _GorgeNightWater;    // x: the night's share for the water (nf)
            TEXTURE2D(_GorgeReflTex); SAMPLER(sampler_GorgeReflTex);
            float _GorgeReflOn;         // GorgeReflection: its strength while it renders, else 0

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 screen : TEXCOORD2; float2 sd : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.screen = ComputeScreenPos(o.positionCS);
                o.sd = v.uv1;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float s = i.sd.x, depth = i.sd.y;
                if (_ClipOn > 0.5 && s < _GorgeLayers.w) discard;
                if (depth < -0.05) discard;                  // the ground stands over the water here (it hides it anyway)
                float3 p = i.positionWS;
                float3 V = normalize(_WorldSpaceCameraPos - p);
                float3 n = normalize(i.normalWS);
                // a few slow ripples tip the normal
                float2 q = p.xz * _RippleScale;
                float t = _Time.y * 0.15;
                float2 g = float2(GZnoise(float3(q, t)) - GZnoise(float3(q + float2(0.37, 0), t)), GZnoise(float3(q, t + 5.0)) - GZnoise(float3(q + float2(0, 0.37), t + 5.0)));
                n = normalize(n + float3(g.x, 0, g.y) * _Ripple * 8.0);
                float rippleH;
                float2 rSlope = LuluRippleSlope(p, length(_WorldSpaceCameraPos - p), rippleH);
                bool rippleAny = rSlope.x != 0.0 || rSlope.y != 0.0;
                if (rippleAny) n = normalize(n + float3(-rSlope.x, 0, -rSlope.y) * _LuluRippleE.x);
                float nf = _GorgeNightWater.x;
                // along s: the stream's water, the gorge's, the mirror
                float kOpen = GZsmooth(_OpenS.x, _OpenS.y, s) * (1.0 - nf);
                float3 tint = lerp(_StreamTint.rgb, _OpenTint.rgb, kOpen);
                float3 deep = lerp(_StreamDeep.rgb, _OpenDeep.rgb, kOpen);
                tint = lerp(tint, _NightDeep.rgb, nf); deep = lerp(deep, _NightDeep.rgb, nf);
                float clear = lerp(_StreamClear, _OpenClear, kOpen), opaque = lerp(_StreamOpaque, _OpenOpaque, kOpen);
                float dk = (1.0 - exp(-max(depth, 0.0) / max(clear, 0.05))) * opaque;
                if (_VeilK > 0.0)
                {
                    float veil = GZsmooth(_VeilS.x, max(_VeilS.y, _VeilS.x + 0.01), s) * (1.0 - GZsmooth(_VeilS.z, max(_VeilS.w, _VeilS.z + 0.01), s));
                    dk = max(dk, veil * _VeilK);
                }
                // what is under it
                float2 uv = i.screen.xy / i.screen.w + n.xz * 0.01;
                if (rippleAny) uv += LuluRippleUV(rSlope, _LuluRippleE.y) * saturate(depth * 2.0);
                float3 under = SampleSceneColor(uv);
                // the light on the water's own body (its deep colour is lit by the sun and the sky)
                float sh = GZShadow(p, float3(0, 1, 0));
                float3 bodyLight = _GorgeSunCol.rgb * saturate(_GorgeSunDir.y) * lerp(_ShadowDark, 1.0, sh) + GZSkyLight(float3(0, 1, 0));
                float3 body = lerp(under * tint * lerp(_ShadowDark, 1.0, sh * 0.5 + 0.5), deep * bodyLight, dk);
                // the reflection: the sky, below an elevation the walls
                float3 R = reflect(-V, n);
                R.y = abs(R.y);
                float3 sky = GZSky(R);
                float wallK = GZramp(R.y, _ReflWallEl + _ReflWallSoft, _ReflWallEl - _ReflWallSoft) * _ReflWallOn;
                float3 wallC = _ReflWall.rgb * (_GorgeSunCol.rgb * 0.6 + GZSkyLight(float3(0, 0, 1)));
                float3 refl = lerp(sky, wallC, wallK);
                if (_SSR > 0.0)
                {
                    float hit;
                    float3 seen = MarchReflection(p + float3(0, 0.02, 0), R, hit);
                    refl = lerp(refl, seen, hit * _SSR);
                }
                float kPlanar = _ReflTexOn * saturate(_GorgeReflOn) * GZramp(s, _ReflTexS.y, _ReflTexS.x);
                if (kPlanar > 0.0)
                {
                    float2 su = i.screen.xy / i.screen.w;
                    float2 ruv = float2(1.0 - su.x, su.y) + float2(-n.x, n.z) * _ReflTexBend;
                    if (rippleAny) ruv += LuluRippleUV(rSlope, 1.0) * float2(-1.0, 1.0);
                    float3 mirror = SAMPLE_TEXTURE2D_LOD(_GorgeReflTex, sampler_GorgeReflTex, ruv, 0).rgb;
                    refl = lerp(refl, mirror, kPlanar);
                }
                refl *= _ReflTint.rgb;
                float facing = saturate(dot(n, V));
                // Blender's Layer Weight Fresnel (blend b): 1 - (dot)^(2b)-ish; between SC_WATER_REFL x and y
                float fr = pow(1.0 - facing, lerp(5.0, 1.0, _Fresnel));
                float reflAmt = lerp(lerp(_StreamGloss * fr, lerp(_OpenRefl.x, _OpenRefl.y, fr), kOpen), _NightRefl * fr, nf) * _ReflK;
                float3 c = lerp(body, refl, saturate(reflAmt));
                // the sun's glint
                float3 H = normalize(_GorgeSunDir.xyz + V);
                c += _GorgeSunCol.rgb * pow(saturate(dot(n, H)), _GlintPow) * _Glint * sh * step(0.0, _GorgeSunDir.y);
                // (2026-12-01) the ripples' light and dark bands (towards what the water mirrors / deeper and purer)
                if (rippleAny) c = LuluRippleShade(c, rSlope, _GorgeSunDir.xz, V, refl, _GorgeSunCol.rgb * lerp(_ShadowDark, 1.0, sh));
                c = GZHaze(c, p, _Haze);
                c = LuluRippleDebug(c, p, rippleH);
                float a = saturate(max(depth, 0.0) / max(_EdgeFade, 0.001));
                a *= GZsmooth(_FadeInS.x, max(_FadeInS.y, _FadeInS.x + 0.01), s);
                if (_GorgeDebugId.x > 0.5) c = float3(1, 1, 1);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
