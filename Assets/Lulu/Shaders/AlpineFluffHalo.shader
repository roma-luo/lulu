// The fluff ball's soft outside (prop_fluffball, round the core of Lulu/AlpineFluff): not strands (clipped shells read as
// speckles and paper chips, runs fluff1/fluff2) but a soft veil, thin where it faces the eye and fuller toward the
// silhouette, so the ball's edge is a soft, pale halo; with the sun behind the ball it glows white (backlit fluff).
// Transparent, no depth write; lit by the meadow's globals like the plants (AlpinePlant.hlsl), the dawn's grade and air.
Shader "Lulu/AlpineFluffHalo"
{
    Properties
    {
        _Col ("Colour", Color) = (0.97, 0.94, 0.86, 1)
        _Amount ("Opacity at the edge", Range(0, 1)) = 0.55
        _Face ("Opacity facing the eye", Range(0, 1)) = 0.05
        _EdgePow ("Edge width (power)", Float) = 1.6
        _Back ("Backlight glow", Float) = 1.4
        _Fade ("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "AlpineFluffHalo"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Col;
                float _Amount, _Face, _EdgePow, _Back, _Fade;
            CBUFFER_END
            #include "AlpinePlant.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 dirOS : TEXCOORD2; };

            V vert (A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.dirOS = normalize(v.positionOS.xyz + 1e-5);
                return o;
            }

            half4 frag (V i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                float f = 1.0 - saturate(dot(n, v));
                float edge = pow(f, _EdgePow);
                // fullest a little inside the outline and gone at the outline itself, so the halo has no hard edge
                // (fullest at the outline it read as a glass bubble, run fluff3)
                float outline = 1.0 - ALsmooth(0.82, 1.0, f);
                // a soft, uneven fringe (large soft masses, not grains)
                float tuft = lerp(0.45, 1.0, ALnoise(i.dirOS * 3.0 + 1.7));
                float a = saturate(lerp(_Face, _Amount, edge) * outline * tuft) * _Fade;
                float behind = saturate(dot(-v, _AlpineSunDir.xyz));
                float3 light = _AlpineSunCol.rgb * _AlpinePlantK.x * (0.35 + _Back * behind * behind * edge) + ALSky(n) * _AlpinePlantK.y;
                float3 col = _Col.rgb * light;
                col = ALPlantFinish(col, i.positionWS, n);
                return half4(col * a, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
