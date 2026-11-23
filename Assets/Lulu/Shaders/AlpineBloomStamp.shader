// The flower road of chapter 1 (AlpineBloom): a float texture over the meadow holding, per texel, the time (s) the
// flowers there began to open (1e9 = never). Pass 0 stamps a soft-edged capsule from _StampA to _StampB (world x, z)
// with Min blending (the earliest time wins; the rim of the brush is a little later, so the opening runs outward);
// pass 1 fills the whole texture with _Fill (a new game: nothing has opened).
Shader "Hidden/Lulu/AlpineBloomStamp"
{
    Properties { _MainTex ("unused", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 _StampRect;       // x0, z0, width, depth (m)
        float4 _StampA, _StampB; // xz in .xy
        float4 _StampK;          // x radius (m), y the time now, z extra delay at the rim (s), w softness share
        float _Fill;
        struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
        struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        V vert (A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
        ENDHLSL

        Pass
        {
            Name "Stamp"
            BlendOp Min
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag (V i) : SV_Target
            {
                float2 w = _StampRect.xy + i.uv * _StampRect.zw;
                float2 a = _StampA.xy, b = _StampB.xy, ab = b - a;
                float u = saturate(dot(w - a, ab) / max(dot(ab, ab), 1e-6));
                float d = length(a + ab * u - w);
                // r the full radius, then a soft rim of _StampK.w metres where only some plants open (g: 0 .. 1 out);
                // the opening runs out from his path like a ripple: _StampK.z seconds to the rim's outer edge
                float r = _StampK.x, soft = max(_StampK.w, 1e-3);
                if (d > r + soft) return float4(1e9, 1e9, 1e9, 1e9);
                float edge = saturate((d - r) / soft);
                float t = _StampK.y + d / (r + soft) * _StampK.z;
                return float4(t, edge, 1e9, 1e9);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Fill"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag (V i) : SV_Target { return float4(_Fill, 1.0, _Fill, _Fill); }
            ENDHLSL
        }
    }
    Fallback Off
}
