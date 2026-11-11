// Fireflies, palm shapes and light trails: additive, vertex colour, soft near-camera fade
// (fireflies within 0.6 m of the camera fade out, narrative 0.5).
Shader "Lulu/FireflyAdditive"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        // A tint for things drawn as ordinary meshes (her projection, her eyes), whose vertex colour is white.
        // It was missing: `material.color` on this shader did nothing and she was drawn pure white (run m3n).
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 1.6
        _NearFade ("Near fade start (m)", Float) = 0.6
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        ZTest [_ZTest]
        Cull Off

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Intensity;
                float _NearFade;
                float _ZTest;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float viewDist : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.color = v.color * _Color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.viewDist = distance(ws, _WorldSpaceCameraPos);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half fade = saturate((i.viewDist - _NearFade * 0.5) / max(_NearFade * 0.5, 0.001));
                half a = t.a * i.color.a * fade;
                return half4(i.color.rgb * t.rgb * a * _Intensity, 0);
            }
            ENDHLSL
        }
    }
}
