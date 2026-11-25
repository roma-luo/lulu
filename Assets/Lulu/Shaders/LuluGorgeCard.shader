// The gorge's cloud and mist cards (JSON cards, Blender SC_CLOUDS / SC_GORGE_MIST / SC_NIGHT_MIST): a quad that turns to
// the camera about the vertical only (GorgeDirector turns it), pivot at its bottom middle; a soft lumpy shape with a lit
// top and a cooler belly, then a share of the air. The simplest version (10.5 says the day clouds want Blender volume
// plates instead): it can be switched off (cards.on 0 in the -gorge-tune file).
// Property block (GorgeDirector): _CardA x opacity x fade, y seed, z kind (0 bank, 1 wisp, 2 sky, 3 gbank, 4 nbank, 5 halo),
// w the card's aspect (width / height).
Shader "Lulu/GorgeCard"
{
    Properties
    {
        _Lit ("the lit top x the key light (+ sky)", Vector) = (1, 0.97, 0.92, 1)
        _Shade ("the belly (x the sky light)", Vector) = (0.62, 0.66, 0.86, 1)
        _Soft ("edge softness", Range(0.01, 0.6)) = 0.22
        _Lump ("lumps on the edge", Range(0, 1)) = 0.45
        _Air ("x the scene's air on it", Range(0, 1)) = 0.6
        _Alpha ("x the opacity", Range(0, 2)) = 1
        _Core ("(round 2) how the opacity falls from the middle to the edge: 0 = flat inside, 1 = a soft gradient all the way", Range(0, 1)) = 0.8
        _CoreHeight ("how much of that is upward (the base stays denser) vs out from the middle", Range(0, 1)) = 0.5
        _SoftDepth ("metres over which a card fades where it meets what is behind it (the ground, the walls)", Float) = 18
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Gorge.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Lit, _Shade; float _Soft, _Lump, _Air, _Alpha, _Core, _CoreHeight, _SoftDepth;
            CBUFFER_END
            float4 _CardA;
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; float4 screen : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float seed = _CardA.y;
                float kind = _CardA.z;
                float asp = max(_CardA.w, 0.1);
                // a flat-bottomed heap: wider at the base, a lumpy top
                float2 q = float2((uv.x - 0.5) * 2.0, uv.y);
                float lumps = GZfbm(float3(uv.x * asp * 0.6, seed * 3.1, seed), 2.0);
                float top = 0.55 + (lumps - 0.5) * 2.0 * _Lump;
                float edgeX = 1.0 - q.x * q.x;
                float shape = (top * edgeX) - q.y;
                float a = GZramp(shape, 0.0, _Soft) * GZramp(q.y, 0.0, 0.06 + (kind > 2.5 ? 0.25 : 0.0));
                // (round 2) not a solid white heap: thinner towards its edges and its top
                float inside = saturate(shape / max(top * edgeX, 0.05));
                float rad = 1.0 - saturate(length(float2(q.x, (q.y / max(top, 0.05)) * _CoreHeight)));
                a *= lerp(1.0, saturate(inside * 0.6 + rad * 0.6), _Core);
                // soft where it meets the ground or a wall behind it
                float sceneZ = LinearEyeDepth(SampleSceneDepth(i.screen.xy / i.screen.w), _ZBufferParams);
                a *= saturate((sceneZ - i.screen.w) / max(_SoftDepth, 0.01));
                a *= saturate(_CardA.x) * _Alpha;
                if (a <= 0.003) discard;
                float3 lit = _Lit.rgb * (_GorgeSunCol.rgb + GZSkyLight(float3(0, 1, 0)));
                float3 sh = _Shade.rgb * GZSkyLight(float3(0, 0, 1)) * 1.4;
                float3 c = lerp(sh, lit, GZramp(q.y, 0.0, max(top * edgeX, 0.05)));
                c = GZHaze(c, i.positionWS, _Air);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
