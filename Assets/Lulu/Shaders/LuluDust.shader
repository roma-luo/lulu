// Dust and blown sand: soft, alpha-blended, the colour of the air (so it is always in the scene's one colour
// family), brighter towards the sun. Fades out close to the eye and where it meets the ground's far haze.
// Vertex colour tints it and carries the particle's alpha.
Shader "Lulu/Dust"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Lift ("Lighter than the air by", Range(-0.5, 1)) = 0.25
        _NearFade ("Near fade start (m)", Float) = 2.0
        _FarFade ("Gone by (m)", Float) = 140
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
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
                float _Lift, _NearFade, _FarFade;
            CBUFFER_END
            float4 _LuluAerial, _LuluAerialSun, _LuluSunDir;

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float3 toSurface : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.color = v.color * _Color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.toSurface = ws - _WorldSpaceCameraPos;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float dist = length(i.toSurface);
                float towardsSun = saturate(dot(i.toSurface / max(dist, 1e-4), normalize(_LuluSunDir.xyz)));
                // the air's colour, lifted towards white, and towards the sun's glow where the eye looks into the light
                float3 air = lerp(_LuluAerial.rgb, _LuluAerialSun.rgb, pow(towardsSun, 3.0) * _LuluAerialSun.a);
                float3 col = lerp(air, float3(1, 1, 1), _Lift) * i.color.rgb;
                float fade = saturate((dist - _NearFade * 0.5) / max(_NearFade * 0.5, 0.001)) * saturate(1.0 - dist / _FarFade);
                return half4(col, t.a * i.color.a * fade);
            }
            ENDHLSL
        }
    }
}
