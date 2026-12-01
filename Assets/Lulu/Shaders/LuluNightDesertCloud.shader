// The night desert's clouds (50_NightDesert; Blender cloud_material(), a Cycles volume over the whole desert): drawn on
// a box (the volume's own box) from inside (Cull Front), marched from the eye to the scene's depth.
// Where the clouds are and how high: baked from Blender's own node tree (export_nightdesert.py -> cloud_tops.exr, RGBA
// = the tops of the LOW banks, the SHORE band, the HEAPs (desert-local y, m; -1000 = none) and the STREAK envelope), so
// the heaps and the band stand exactly where the approved frames have them. Here: the vertical (each band is full under
// its top, soft over *_SOFT m), the sides bulging (a 3D noise on the top: CLOUD_PUFF), the lumps inside (CLOUD_INNER),
// and the light: single scattering of the moon with a short march towards it for the shading, forward scattering
// (CLOUD_ANISO), the fill, a little sky, the own glow (CLOUD_GLOW: the shade sides stay deep blue), absorption
// (CLOUD_DARK). Clear of the route by cloud_map.exr's alpha. Not Cycles: an approximation to tune by eye.
Shader "Lulu/NightDesertCloud"
{
    Properties
    {
        [NoScaleOffset] _Tops ("cloud_tops.exr", 2D) = "black" {}
        [NoScaleOffset] _Map ("cloud_map.exr (a = clear of the route)", 2D) = "white" {}
        _Rect ("the textures' rectangle: x0, z0 (desert-local), size (m)", Vector) = (-2600, -2600, 5200, 0)
        _Box ("x bottom, y top of the volume (desert-local y)", Vector) = (-6, 700, 0, 0)
        _Low ("LOW: density per m, soft (m), puff size (m), puff amplitude (m)", Vector) = (0.05, 6, 28, 7.2)
        _Shore ("SHORE: density, soft, puff size, puff amplitude", Vector) = (0.1, 4, 18, 6)
        _Heap ("HEAP: density, soft, puff size, puff amplitude", Vector) = (0.022, 30, 130, 46.8)
        _Streak ("STREAK: density, height (m), half thickness (m), unused", Vector) = (0.03, 200, 25, 0)
        _Inner ("CLOUD_INNER amount, CLOUD_INNER_SIZE (m), CLOUD_AMOUNT, unused", Vector) = (0.35, 45, 1, 0)
        _Lit ("CLOUD_LIT: the scattering colour (as on screen)", Color) = (0.55, 0.65, 1, 1)
        _Glow ("CLOUD_GLOW: own glow per unit density (as on screen)", Color) = (0.03, 0.045, 0.2, 1)
        _K ("x CLOUD_GLOW_K, y CLOUD_DARK (absorption), z CLOUD_ANISO, w x the sky's light in them", Vector) = (0.8, 0.45, 0.7, 0.5)
        _March ("x steps, y first step (m), z each step x this, w the farthest (m)", Vector) = (64, 4, 1.06, 4500)
        _LightMarch ("x steps towards the moon, y step (m), z x the moon in them, w x the glow", Vector) = (4, 30, 1, 1)
        _StepSoft ("a band top is never softer than this share of the step (no stair-stepped slices)", Range(0, 2)) = 0.7
        _Jitter ("how much each pixel's first step is jittered (0 = none: with _StepSoft the slices are already soft; jitter reads as a dotted pattern, and as streaks in the lake's mirror)", Range(0, 1)) = 0
        _On ("shown (NightDesertDirector: nd.clouds)", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Clouds"
            Tags { "LightMode"="UniversalForward" }
            Cull Front ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Gorge.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Rect, _Box, _Low, _Shore, _Heap, _Streak, _Inner, _Lit, _Glow, _K, _March, _LightMarch;
                float _On, _StepSoft, _Jitter;
            CBUFFER_END
            #include "NightSky.hlsl"
            #include "NightDesert.hlsl"
            #include "LuluGroove.hlsl"
            TEXTURE2D(_Tops); SAMPLER(sampler_Tops);
            TEXTURE2D(_Map); SAMPLER(sampler_Map);

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 screen : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            // the softness of a band's top is at least a share of the step (_StepSoft): a soft edge a step cannot resolve
            // turns into stair-stepped slices; widened by the step it stays a soft gradient
            static float gSoftByStep = 0.0;
            float Band(float top, float y, float4 b, float3 pb)
            {
                if (top < -900.0) return 0.0;
                float puff = (GZfbm(pb / max(b.z, 1.0), 1.0) - 0.5) * 2.0 * b.w;
                return NKr(top + puff - y, 0.0, max(max(b.y, 0.01), gSoftByStep)) * b.x;
            }

            // density (1/m) at a desert-local point (y up)
            float Density(float3 q)
            {
                float2 uv = (q.xz - _Rect.xy) / max(_Rect.z, 1.0);
                if (any(uv < 0.0) || any(uv > 1.0)) return 0.0;
                float4 t = SAMPLE_TEXTURE2D_LOD(_Tops, sampler_Tops, uv, 0);
                float3 pb = float3(q.x, q.z, q.y);
                float d = Band(t.r, q.y, _Low, pb);
                d = max(d, Band(t.g, q.y, _Shore, pb));
                d = max(d, Band(t.b, q.y, _Heap, pb));
                float sz = (q.y - _Streak.y) / max(_Streak.z, 1.0);
                d = max(d, t.a * exp(-sz * sz) * _Streak.x);
                if (d <= 0.0) return 0.0;
                float inner = lerp(1.0 - _Inner.x, 1.0 + _Inner.x, NKr(GZfbm(pb / max(_Inner.y, 1.0), 2.0), 0.3, 0.7));
                float clear = SAMPLE_TEXTURE2D_LOD(_Map, sampler_Map, uv, 0).a;
                return d * inner * clear * _Inner.z;
            }

            // the final ground's height (cloud_map.exr R; -100 behind the seam), outside the map: none
            float GroundH(float2 xz)
            {
                float2 uv = (xz - _Rect.xy) / max(_Rect.z, 1.0);
                if (any(uv < 0.0) || any(uv > 1.0)) return -1000.0;
                return SAMPLE_TEXTURE2D_LOD(_Map, sampler_Map, uv, 0).r;
            }

            float HG(float c, float g) { float g2 = g * g; return (1.0 - g2) / (12.566371 * pow(max(1.0 + g2 - 2.0 * g * c, 1e-4), 1.5)); }

            half4 frag(Varyings i) : SV_Target
            {
                if (_On < 0.5) return 0;
                float3 ro = _WorldSpaceCameraPos;
                float3 rdW = normalize(i.positionWS - ro);
                // the scene's depth along this ray
                float2 su = i.screen.xy / i.screen.w;
                float raw = SampleSceneDepth(su);
                float eye = LinearEyeDepth(raw, _ZBufferParams);
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float tScene = eye / max(dot(rdW, fwd), 1e-3);
                // (2026-11-25) the lake's mirror camera: its depth texture is not this view's (the reflection came out in
                // horizontal streaks cut along the main view's depth); it stops on the ground's height map instead (below)
                bool mirror = NDMirrorCamera();
                if (mirror) tScene = 1e7;
                // into desert-local (a rotation and a translation: lengths keep)
                float3 o = mul(_NDWorldToLocal, float4(ro, 1.0)).xyz;
                float3 rd = normalize(mul((float3x3)_NDWorldToLocal, rdW));
                // the slab the clouds can be in
                float t0 = 0.0, t1 = min(tScene, _March.w);
                if (abs(rd.y) > 1e-5)
                {
                    float ta = (_Box.x - o.y) / rd.y, tb = (_Box.y - o.y) / rd.y;
                    t0 = max(t0, min(ta, tb)); t1 = min(t1, max(ta, tb));
                }
                else if (o.y < _Box.x || o.y > _Box.y) return 0;
                // the mirror camera sits under the water: what it reflects starts where its ray comes up through the water
                if (mirror) { if (rd.y <= 1e-5) return 0; t0 = max(t0, (0.0 - o.y) / rd.y); }
                if (t1 <= t0) return 0;
                float3 L = normalize(mul((float3x3)_NDWorldToLocal, _GorgeSunDir.xyz));
                float3 Lf = normalize(mul((float3x3)_NDWorldToLocal, _GorgeFillDir.xyz));
                float cosT = dot(rd, L);
                // radiance scattered = sigma_s x phase (per sr) x irradiance; the lamps' irradiance = strength x colour = _Gorge*Col x pi
                float phase = HG(cosT, _K.z);
                // (Sound Garden, fluid: s4_nightbird) their moonlit side a touch brighter with the breath; x1 before waking
                float3 moon = _GorgeSunCol.rgb * PI * _LightMarch.z * LGCloudLift();
                float3 fill = _GorgeFillCol.rgb * PI / 12.566371;
                float3 skyL = _GorgeSkyUp.rgb * _K.w;
                float3 lit = _Lit.rgb, glow = _Glow.rgb * _K.x * _LightMarch.w;
                // steps growing with distance, the first one jittered
                float jit = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                int N = (int)clamp(_March.x, 4.0, 128.0);
                float dt = _March.y, t = t0;
                // (a far start: begin with a step in proportion)
                dt = max(dt, t0 * (_March.z - 1.0));
                t += dt * jit * _Jitter;
                float T = 1.0;
                float3 C = 0;
                [loop] for (int k = 0; k < 128; k++)
                {
                    if (k >= N || t > t1 || T < 0.01) break;
                    // the last step ends exactly where the scene (or the slab) does: a thin layer in front of the water (the shore
                    // band over the far water) is no longer cut a whole step short on one pixel row and not on the next
                    float seg = min(dt, t1 - t);
                    float3 q = o + rd * (t + 0.5 * seg);          // (the step's middle)
                    // the mirror: the ground hides what is behind it. The step is cut where the ray goes into the ground
                    // (the clearance interpolated between the step's two ends), so the edge does not jump a whole step
                    // from one pixel row to the next (that was the stair-steps in the reflection)
                    float w = 1.0;
                    if (mirror)
                    {
                        float3 q0 = o + rd * t;
                        float c0 = q0.y - GroundH(q0.xz) + 1.0;
                        if (c0 < 0.0) break;
                        float3 q1 = q0 + rd * seg;
                        float c1 = q1.y - GroundH(q1.xz) + 1.0;
                        if (c1 < 0.0) w = saturate(c0 / max(c0 - c1, 1e-4));
                    }
                    gSoftByStep = dt * _StepSoft;
                    float d = Density(q);
                    if (d > 1e-5)
                    {
                        float st = d * (1.0 + _K.y);
                        // the moon's light reaching here: a short march towards it
                        float tau = 0.0;
                        [loop] for (int j = 1; j <= 8; j++)
                        {
                            if (j > (int)_LightMarch.x) break;
                            tau += Density(q + L * (_LightMarch.y * (j - 0.5))) * (1.0 + _K.y) * _LightMarch.y;
                        }
                        float3 inS = lit * (moon * phase * exp(-tau) + fill + skyL) * d + glow * d;
                        float a = exp(-st * seg * w);
                        C += T * inS * (1.0 - a) / max(st, 1e-6);
                        T *= a;
                    }
                    if (w < 1.0 || seg < dt) break;
                    t += dt;
                    dt *= _March.z;
                }
                return half4(C, 1.0 - T);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
