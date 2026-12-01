// (Eva 2026-12-01) Lulu's footprints in the gorge's sand (GorgeFootprints.cs): a soft print multiplied over the sand under it,
// so it darkens the sand by the same share by day and by night. Colour = lerp(1, map.rgb * _BaseColor.rgb, map.a * _BaseColor.a).
// Its own small shader: the built-in Sprites/Default and URP's Unlit (alpha or multiply) drew nothing on the gorge's floor.
Shader "Lulu/GorgeFootprint"
{
    Properties
    {
        [MainTexture] _BaseMap ("Print (rgb: how dark, a: where)", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour (rgb x the map; a: how much)", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+1" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half a = saturate(m.a * _BaseColor.a);
                half3 c = lerp(half3(1, 1, 1), m.rgb * _BaseColor.rgb, a);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
