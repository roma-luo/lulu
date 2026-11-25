// (§11.28, the memory on the boat's bottom: Docs/source/Lulu_Final_Narrative.md 「船底的回忆」, Docs/RIVER_PORT_PLAN.md §11.28)
// The boat floats with its bottom 5 cm under the water's top: from under the water, almost all of it was seen THROUGH the water's
// underside (Lulu/Water), bent into streaks by the ripples and greyed by the fog on things over the water. During the memory this
// layer lies just under the top, over the boat's outline: the planks' underside as one readable warm-dark surface, lit by the
// orange fireflies themselves (near one: bright; further off: back to the dark), the water's fog over it as far as asked.
// Everything comes from Chapter3River.Memory (memory.boat_* in the tune file), per frame. Alpha-blended, after the water (queue
// 3005), before the fireflies' glows (3010); no depth written. Its own soft edge (UV radius 0..1).
Shader "Lulu/MemoryUnder"
{
    Properties
    {
        _Base ("Its own colour where no light reaches (linear)", Color) = (0.06, 0.035, 0.02, 1)
        _Wood ("The wood's colour the light shows (linear)", Color) = (0.55, 0.32, 0.16, 1)
        _LightCol ("The fireflies' light (linear) x strength", Color) = (1.0, 0.55, 0.2, 1)
        _LightR ("How far each one's light reaches (m)", Float) = 0.5
        _Planks ("x plank width (m), y seam darkness, z the planks' unevenness, w soft (0 sharp .. 1 melted: the defocus)", Vector) = (0.13, 0.5, 0.15, 0.5)
        _Fog ("x how much of the water's fog over it (0..1), y visibility (m)", Vector) = (0.3, 6, 0, 0)
        _Edge ("x how soft its outline (share of its radius), y how much shows (0..1: fades it in and out)", Vector) = (0.25, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Base, _Wood, _LightCol, _Planks, _Fog, _Edge;
                float _LightR;
            CBUFFER_END
            // the fireflies (xyz, w brightness 0..), the boat's right (xyz) and middle, the water's colour under it (linear)
            float4 _MemFlies[16];
            float _MemFlyCount;
            float4 _MemBoatR, _MemBoatC, _MemFogCol;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            float H1(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            half4 frag (Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float soft = saturate(_Planks.w);
                // the planks: along the boat, side by side across it; each a little lighter or darker; dark seams between, softer
                // the more out of focus
                float3 R = normalize(_MemBoatR.xyz);
                float lat = dot(p - _MemBoatC.xyz, R) / max(_Planks.x, 0.02);
                float k = floor(lat + 0.5);
                float edge = abs(frac(lat + 0.5) - 0.5);                 // 0 at a seam .. 0.5 mid-plank
                float sw = lerp(0.04, 0.22, soft);
                float seam = 1.0 - smoothstep(0.0, sw, edge);
                float uneven = (H1(k + 3.7) - 0.5) * 2.0 * _Planks.z * (1.0 - 0.5 * soft);
                // the fireflies' light: near one bright, falling off fast to the dark
                float L = 0.0;
                int n = (int)min(_MemFlyCount, 16.0);
                float r2 = max(_LightR * _LightR, 1e-4);
                for (int f = 0; f < 16; f++)
                {
                    if (f >= n) break;
                    float3 d = p - _MemFlies[f].xyz;
                    L += _MemFlies[f].w * exp(-dot(d, d) / r2);
                }
                L = 1.0 - exp(-L);                                        // (a dozen together do not burn it white)
                float3 wood = _Wood.rgb * (1.0 + uneven);
                float3 col = _Base.rgb * (1.0 + uneven) + wood * _LightCol.rgb * L;
                col *= 1.0 - saturate(_Planks.y) * seam * (0.4 + 0.6 * saturate(L));
                // the water between it and the eye
                float dist = distance(p, _WorldSpaceCameraPos);
                float fog = saturate(_Fog.x) * (1.0 - exp(-dist / max(_Fog.y, 0.1)));
                col = lerp(col, _MemFogCol.rgb, fog);
                // its outline: soft, and the whole of it faded in and out with the memory
                float rr = length(i.uv * 2.0 - 1.0);
                float a = (1.0 - smoothstep(1.0 - max(_Edge.x, 0.01), 1.0, rr)) * saturate(_Edge.y);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
