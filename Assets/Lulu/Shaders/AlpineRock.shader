// The meadow's boulders and stones (91_AlpineLab; AlpineDirector places them; Docs/ALPINE_UNITY.md unity.rocks.*).
// Not lit, like the walls' paint: a warm grey (scene_alpine BL_BOULDER col .. col2 by a slow noise), cooled toward
// the shade tint where the surface turns down, a little lift on the side toward the sun; then the air, the haze, and
// at dawn the grade and the dawn layers (Alpine.hlsl), as every painted thing.
Shader "Lulu/AlpineRock"
{
    Properties
    {
        _Col ("Colour (sRGB)", Color) = (0.74, 0.62, 0.52, 1)
        _Col2 ("Colour 2", Color) = (0.70, 0.66, 0.64, 1)
        _ShadeTint ("Facing down: x this", Color) = (0.55, 0.60, 0.95, 1)
        _NoiseScale ("Colour noise (per m)", Float) = 0.6
        _SunLift ("Facing the sun: + this share", Range(0, 1)) = 0.15
        _Bright ("Brightness x", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Col, _Col2, _ShadeTint;
            float _NoiseScale, _SunLift, _Bright;
        CBUFFER_END
        #include "Alpine.hlsl"
        ENDHLSL

        Pass
        {
            Name "AlpineRock"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float dist = distance(i.positionWS, _WorldSpaceCameraPos);
                float3 c = lerp(_Col.rgb, _Col2.rgb, ALfbm(i.positionWS * _NoiseScale));
                c *= lerp(_ShadeTint.rgb, float3(1, 1, 1), ALsmooth(-0.4, 0.7, n.y));
                c *= 1.0 + _SunLift * saturate(dot(n, _AlpineSunDir.xyz));
                c *= _Bright;
                float3 day = ALHaze(ALAirDay(c, i.positionWS, dist, 1.0), i.positionWS, dist);
                float3 col = day;
                if (_AlpineDawn > 0.001)
                {
                    float3 dc = ALSurface(ALAirDawn(ALGrade(c, i.positionWS, n), dist, 1.0), i.positionWS, n, dist, 1.0);
                    col = lerp(day, dc, _AlpineDawn);
                }
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, _LightDirection));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
