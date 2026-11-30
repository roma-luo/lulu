// The gorge's painting filter: an ANISOTROPIC Kuwahara over the finished frame, as the Blender gorge's compositor
// (scene_gorge.py PAINT_*: CompositorNodeKuwahara, variation anisotropic, size PAINT_SIZE 4 px at 960 wide, sharpness
// PAINT_SHARP, eccentricity PAINT_ECCENTRICITY, uniformity 4). This is what makes the Blender frame look crisp: the
// mesh's 1 m stairs along the rock's creases, the soft blobs of the stroke noise and the far peaks' jagged outlines are
// all averaged ALONG the local edge direction (an ellipse lying along the edge) and kept hard ACROSS it, so they come
// out as long straight strokes with clean edges (2026-11-25 check: Logs/previews/gorge/sk_nopaint_shallows.png, the
// same Blender frame without the filter, has the same stairs as the game). Lulu/Painterly (the isotropic square
// Kuwahara of the other chapters) cannot do that: it only rounds.
// After Kyprianidis, Kang, Döllner 2009 "Image and Video Abstraction by Anisotropic Kuwahara Filtering" with the
// polynomial sector weights of Kyprianidis 2011 (as Blender's implementation).
// Passes (GorgePaint.cs runs them, BeforeRenderingPostProcessing, the main camera only):
//   0 the structure tensor (Sobel on RGB) -> (E, F, G)   1 / 2 its Gaussian blur, horizontal / vertical
//   3 the filter (reads _BlitTexture = the frame, _GorgePaintTensor; mixed by _GorgePaintK.x)   4 copy back
Shader "Hidden/Lulu/GorgePaint"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        // x mix (0 off), y radius px, z sharpness q, w eccentricity
        float4 _GorgePaintK;
        // x 1/width, y 1/height, z tensor blur radius px, w the clamp on bright pixels (the sun)
        float4 _GorgePaintTexel;
        TEXTURE2D_X(_GorgePaintTensor);

        float3 Tap(float2 uv) { return min(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb, _GorgePaintTexel.w); }
        ENDHLSL

        Pass   // 0 the structure tensor
        {
            Name "Tensor"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord, d = _GorgePaintTexel.xy;
                // Sobel on each channel (the colour, not only the luminance: a hue edge is an edge)
                float3 a = Tap(uv + float2(-d.x, -d.y)), b = Tap(uv + float2(0, -d.y)), c = Tap(uv + float2(d.x, -d.y));
                float3 l = Tap(uv + float2(-d.x, 0)), r = Tap(uv + float2(d.x, 0));
                float3 e = Tap(uv + float2(-d.x, d.y)), f = Tap(uv + float2(0, d.y)), g = Tap(uv + float2(d.x, d.y));
                float3 gx = (-1.0 * a + -2.0 * l + -1.0 * e + 1.0 * c + 2.0 * r + 1.0 * g) / 4.0;
                float3 gy = (-1.0 * a + -2.0 * b + -1.0 * c + 1.0 * e + 2.0 * f + 1.0 * g) / 4.0;
                return half4(dot(gx, gx), dot(gx, gy), dot(gy, gy), 1);
            }
            ENDHLSL
        }

        Pass   // 1 blur horizontal
        {
            Name "BlurH"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                float R = max(_GorgePaintTexel.z, 0.5);
                int n = (int)ceil(R);
                float sigma = max(R / 2.0, 0.5);
                float4 sum = 0; float ws = 0;
                [loop] for (int k = -16; k <= 16; k++)
                {
                    if (abs(k) > n) continue;
                    float w = exp(-0.5 * k * k / (sigma * sigma));
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord + float2(k * _GorgePaintTexel.x, 0), 0) * w;
                    ws += w;
                }
                return half4(sum / ws);
            }
            ENDHLSL
        }

        Pass   // 2 blur vertical
        {
            Name "BlurV"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                float R = max(_GorgePaintTexel.z, 0.5);
                int n = (int)ceil(R);
                float sigma = max(R / 2.0, 0.5);
                float4 sum = 0; float ws = 0;
                [loop] for (int k = -16; k <= 16; k++)
                {
                    if (abs(k) > n) continue;
                    float w = exp(-0.5 * k * k / (sigma * sigma));
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord + float2(0, k * _GorgePaintTexel.y), 0) * w;
                    ws += w;
                }
                return half4(sum / ws);
            }
            ENDHLSL
        }

        Pass   // 3 the anisotropic Kuwahara
        {
            Name "Kuwahara"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float3 centre = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                float radius = max(_GorgePaintK.y, 1.0);
                float q = max(_GorgePaintK.z, 0.5);
                float ecc = max(_GorgePaintK.w, 0.01);
                // the local orientation and anisotropy from the smoothed tensor
                float3 T = SAMPLE_TEXTURE2D_X_LOD(_GorgePaintTensor, sampler_LinearClamp, uv, 0).xyz;
                float E = T.x, F = T.y, G = T.z;
                float rt = sqrt(max((E - G) * (E - G) + 4.0 * F * F, 0.0));
                float l1 = 0.5 * (E + G + rt), l2 = 0.5 * (E + G - rt);
                float2 t = float2(l1 - E, -F);           // along the edge (the direction of least change)
                float tl = length(t);
                t = tl > 1e-7 ? t / tl : float2(0, 1);
                float A = (l1 + l2) > 1e-7 ? (l1 - l2) / (l1 + l2) : 0.0;
                float phi = atan2(t.y, t.x);
                // the ellipse: long along the edge
                float a = radius * (ecc + A) / ecc;      // half axis along t
                float b = radius * ecc / (ecc + A);      // across
                float cp = cos(phi), sp = sin(phi);
                // pixel offset (x, y) -> the unit disk of radius 0.5: rotate into (along, across), scale by 0.5 / axis
                float2x2 SR = float2x2(0.5 / a * cp, 0.5 / a * sp, -0.5 / b * sp, 0.5 / b * cp);
                int mx = (int)ceil(sqrt(a * a * cp * cp + b * b * sp * sp));
                int my = (int)ceil(sqrt(a * a * sp * sp + b * b * cp * cp));
                mx = min(mx, 24); my = min(my, 24);
                const int N = 8;
                float zeta = 2.0 / radius;
                float zeroCross = 3.0 * PI / (2.0 * N);
                float eta = (zeta + cos(zeroCross)) / (sin(zeroCross) * sin(zeroCross));
                float4 m[8]; float3 s[8];
                [unroll] for (int k = 0; k < 8; k++) { m[k] = 0; s[k] = 0; }
                [loop] for (int y = -24; y <= 24; y++)
                {
                    if (abs(y) > my) continue;
                    [loop] for (int x = -24; x <= 24; x++)
                    {
                        if (abs(x) > mx) continue;
                        float2 v = mul(SR, float2(x, y));
                        if (dot(v, v) > 0.25) continue;
                        float3 c = Tap(uv + float2(x, y) * _GorgePaintTexel.xy);
                        float w[8]; float sum = 0, z, vxx, vyy;
                        vxx = zeta - eta * v.x * v.x; vyy = zeta - eta * v.y * v.y;
                        z = max(0, v.y + vxx);  w[0] = z * z; sum += w[0];
                        z = max(0, -v.x + vyy); w[2] = z * z; sum += w[2];
                        z = max(0, -v.y + vxx); w[4] = z * z; sum += w[4];
                        z = max(0, v.x + vyy);  w[6] = z * z; sum += w[6];
                        float2 v2 = 0.70710678 * float2(v.x - v.y, v.x + v.y);
                        vxx = zeta - eta * v2.x * v2.x; vyy = zeta - eta * v2.y * v2.y;
                        z = max(0, v2.y + vxx);  w[1] = z * z; sum += w[1];
                        z = max(0, -v2.x + vyy); w[3] = z * z; sum += w[3];
                        z = max(0, -v2.y + vxx); w[5] = z * z; sum += w[5];
                        z = max(0, v2.x + vyy);  w[7] = z * z; sum += w[7];
                        float g = exp(-3.125 * dot(v, v)) / max(sum, 1e-6);
                        [unroll] for (int k2 = 0; k2 < 8; k2++)
                        {
                            float wk = w[k2] * g;
                            m[k2] += float4(c * wk, wk);
                            s[k2] += c * c * wk;
                        }
                    }
                }
                float3 o = 0; float ow = 0;
                [unroll] for (int k3 = 0; k3 < 8; k3++)
                {
                    if (m[k3].w <= 1e-6) continue;
                    float3 mean = m[k3].rgb / m[k3].w;
                    float3 var = abs(s[k3] / m[k3].w - mean * mean);
                    float sd = sqrt(var.r) + sqrt(var.g) + sqrt(var.b);
                    float wt = 1.0 / pow(max(0.02, sd), q);
                    o += mean * wt; ow += wt;
                }
                float3 col = ow > 0 ? o / ow : centre;
                col += max(centre - _GorgePaintTexel.w, 0.0);       // (what the clamp cut off: the sun stays as bright)
                return half4(lerp(centre, col, saturate(_GorgePaintK.x)), 1);
            }
            ENDHLSL
        }

        Pass   // 4 back into the camera's colour (pass 3 already mixed it with what was there by _GorgePaintK.x)
        {
            Name "Copy"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                return half4(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, i.texcoord, 0).rgb, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
