// (Roma 2026-12-01: the fireflies' light more moving, a slight flicker) A firefly as a soft core and a halo drawn in the same
// quad (no second particle, so the count on screen does not grow): core = a gaussian, halo = (1 - d)^p over the whole quad.
// The particle's colour (rgb) is its colour x brightness (FireflySwarm does the blinking per firefly on the CPU); its alpha is
// how much core it has (1 = core and halo, 0 = halo only: the river's orange halos round a white core).
// Otherwise as Lulu/FireflyAdditive: additive, the same near-camera fade and _Soft, _ZTest. Under Resources
// (Resources.Load<Shader>("Shaders/LuluFireflyGlow")) so the build keeps it.
Shader "Lulu/FireflyGlow"
{
    Properties
    {
        _MainTex ("Texture (unused: the shape is drawn)", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 1.7
        _NearFade ("Near fade start (m)", Float) = 0.6
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        _Soft ("Fade out within this many metres in front of what is behind it (0 = off)", Float) = 0
        _Profile ("x core radius (share of the half quad), y halo power, z halo gain, w core whiteness", Vector) = (0.2, 2.4, 0.5, 0.45)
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float4 _Profile;
                float _Intensity;
                float _NearFade;
                float _ZTest;
                float _Soft;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float viewDist : TEXCOORD1; float eyeDepth : TEXCOORD2; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.color = v.color;
                o.uv = v.uv;
                o.viewDist = distance(ws, _WorldSpaceCameraPos);
                o.eyeDepth = -TransformWorldToView(ws).z;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 q = i.uv * 2.0 - 1.0;
                float d = length(q);
                float cr = max(_Profile.x, 1e-3);
                float core = exp(-(d * d) / (cr * cr)) * i.color.a;
                float halo = pow(saturate(1.0 - d), _Profile.y) * _Profile.z;
                float3 col = i.color.rgb * _Color.rgb;
                float m = max(col.r, max(col.g, col.b));
                float3 coreCol = lerp(col, float3(m, m, m), _Profile.w);
                half fade = saturate((i.viewDist - _NearFade * 0.5) / max(_NearFade * 0.5, 0.001));
                if (_Soft > 0.0)
                {
                    float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
                    float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    fade *= saturate((scene - i.eyeDepth) / _Soft);
                }
                float3 c = (coreCol * core + col * halo) * fade * _Intensity;
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
}
