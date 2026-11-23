// The whole picture repainted with a flat brush (Roma's brief, 2026-11-12: "绘本式的数字厚涂，接近水粉和不透明水彩").
// A Kuwahara filter: round every pixel there are four overlapping squares; the pixel takes the average colour of
// the calmest one. Smooth gradients break into flat dabs, edges stay crisp, and fine detail is dropped, which is
// what opaque paint does. Run as a full-screen pass after the sky and before the transparent things (URP's
// FullScreenPassRendererFeature, added to the renderer by ProjectSetup), so the land, the buildings, the figures
// and the sky are painted, and the fireflies, the water's surface and the dust are laid over the painting untouched:
// a firefly is a point of light a few pixels wide and this filter would wipe it out.
// _LuluPainterly (global, set by TimeOfDay): 0 off, 1 full.
Shader "Lulu/Painterly"
{
    Properties
    {
        _Radius ("Brush size (pixels at 1080p)", Range(1, 10)) = 4.5
        _Sharp ("How decisively the calmest square wins", Range(1, 16)) = 8
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "Painterly"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Radius, _Sharp;
            float _LuluPainterly;
            float _LuluPainterlyRadius;      // set by TimeOfDay per place (the river's brush is smaller); 0 = _Radius

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                float3 centre = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                if (_LuluPainterly < 0.01) return half4(centre, 1);

                // the brush is the same size on the picture whatever the resolution
                float radius = _LuluPainterlyRadius > 0.01 ? _LuluPainterlyRadius : _Radius;
                float2 px = (_ScreenParams.zw - 1.0) * (_ScreenParams.y / 1080.0) * (radius / 3.0);

                float3 mean[4]; float var[4];
                static const float2 dirs[4] = { float2(-1, -1), float2(1, -1), float2(-1, 1), float2(1, 1) };
                for (int q = 0; q < 4; q++)
                {
                    float3 sum = 0; float3 sq = 0;
                    for (int y = 0; y < 4; y++)
                        for (int x = 0; x < 4; x++)
                        {
                            float2 o = float2(x, y) * dirs[q] * px;
                            // the sun's disc is far above 1: clamp, or one bright pixel decides every square near it
                            float3 c = min(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + o, 0).rgb, 4.0);
                            sum += c; sq += c * c;
                        }
                    mean[q] = sum / 16.0;
                    float3 v = abs(sq / 16.0 - mean[q] * mean[q]);
                    var[q] = v.r + v.g + v.b;
                }
                // not the single calmest square (that gives blocky steps on soft gradients) but all four, weighted
                // steeply towards the calm ones
                // (weights are relative to the calmest square: with absolute ones, where all four squares were busy
                // every weight underflowed and the pixel went black: dark dashes along cloud edges, a ring round the sun)
                float calm = min(min(var[0], var[1]), min(var[2], var[3]));
                float3 col = 0; float wsum = 0;
                for (int k = 0; k < 4; k++)
                {
                    float w = pow((calm + 1e-6) / (var[k] + 1e-6), _Sharp * 0.5);
                    col += mean[k] * w; wsum += w;
                }
                col /= max(wsum, 1e-5);
                // keep what the clamp cut off (the sun stays as bright as it was)
                col += max(centre - 4.0, 0.0);
                return half4(lerp(centre, col, _LuluPainterly), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
