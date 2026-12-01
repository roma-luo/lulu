// (Roma 2026-12-01: the sounds' lights were flat; make them immersive and alive) The light of a sound waiting to be collected,
// as a body of light, not a picture of one: drawn on the back faces of a sphere round it, each pixel follows its own ray through
// the sphere (from the camera, or from where the camera is inside it) up to the first surface in the depth buffer, and adds up
//   - a soft core: a gaussian, integrated exactly (erf), so it is round and soft from every side;
//   - a halo: (1 - r)^p, marched (14 steps), thickened and thinned by a slow 3D noise that drifts (light moving in water),
//     the thick parts a little towards _FlowColor;
//   - a faint shell inside it (limb brightening) and up to four waves going out through it as spherical shells (_PulseR/_PulseA).
// All the timing (breath, flicker, the waves' radii) is done on the CPU (SoundLight.cs) and arrives as uniforms.
// Additive. Under Resources (loaded with Resources.Load<Shader>("Shaders/LuluSoundLight")) so the build keeps it.
Shader "Lulu/SoundLight"
{
    Properties
    {
        _CoreColor ("Core colour (linear)", Color) = (1, 1, 1, 1)
        _Color ("Halo colour (linear)", Color) = (0.92, 0.95, 1, 1)
        _FlowColor ("Flowing masses' colour (linear)", Color) = (0.8, 0.9, 1, 1)
        _Center ("Centre (world xyz), w radius (m)", Vector) = (0, 0, 0, 1)
        _Shape ("x core radius (share of the radius), y halo power, z core gain, w halo gain", Vector) = (0.17, 2.2, 1.1, 0.9)
        _Level ("x visibility 0..1, y brightness, z intensity, w near fade (m)", Vector) = (0, 1, 1, 0.4)
        _Flow ("x noise scale (cycles per radius), y strength, z time, w flow colour share", Vector) = (1.5, 0.45, 0, 0.5)
        _Shell ("x wave gain, y wave width (share of the radius), z rim gain, w rim radius (share)", Vector) = (0.9, 0.14, 0.25, 0.72)
        _PulseR ("Each wave's radius (share of the radius; < 0 = none)", Vector) = (-1, -1, -1, -1)
        _PulseA ("Each wave's strength", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        ZTest Always
        Cull Front

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor, _Color, _FlowColor;
                float4 _Center, _Shape, _Level, _Flow, _Shell, _PulseR, _PulseA;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // erf, Winitzki's approximation (max error about 1e-4)
            float ErfApprox(float x)
            {
                float x2 = x * x;
                const float a = 0.147;
                return sign(x) * sqrt(1.0 - exp(-x2 * (1.2732395 + a * x2) / (1.0 + a * x2)));
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float VNoise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash3(i + float3(0, 0, 0)), Hash3(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 ro = _WorldSpaceCameraPos;
                float3 rd = normalize(i.positionWS - ro);
                float3 c = _Center.xyz;
                float R = max(_Center.w, 1e-3);
                float3 oc = ro - c;
                float bq = dot(oc, rd);
                float cq = dot(oc, oc) - R * R;
                float h = bq * bq - cq;
                if (h <= 0.0) return 0;
                h = sqrt(h);
                float t0 = max(-bq - h, 0.0);
                float t1 = -bq + h;

                // up to the first surface: what stands in front of the light hides it, what stands in it cuts it softly
                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
                float eye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float tScene = eye / max(dot(rd, fwd), 1e-4);
                t1 = min(t1, tScene);
                if (t1 <= t0) return 0;

                // the core, exactly: the integral of exp(-|p|^2 / s^2) along the ray, divided by s * sqrt(pi) (1 through the middle)
                float s = max(_Shape.x * R, 1e-3);
                float tc = -bq;
                float b2 = max(dot(oc, oc) - bq * bq, 0.0);
                float core = exp(-b2 / (s * s)) * 0.5 * (ErfApprox((t1 - tc) / s) - ErfApprox((t0 - tc) / s));

                // the halo, the flowing masses, the shell and the waves: marched
                const int N = 14;
                float dt = (t1 - t0) / N;
                float halo = 0.0, flow = 0.0, shell = 0.0;
                float4 valid = step(0.0, _PulseR);
                float ww = max(_Shell.y, 1e-3);
                float3 drift = float3(0.0, _Flow.z, _Flow.z * 0.7);
                [unroll]
                for (int k = 0; k < N; k++)
                {
                    float t = t0 + (k + 0.5) * dt;
                    float3 p = (ro + rd * t - c) / R;
                    float r = length(p);
                    float hd = pow(saturate(1.0 - r), _Shape.y);
                    float3 q = p * _Flow.x + drift;
                    float n = 0.65 * VNoise(q) + 0.35 * VNoise(q * 2.03 + 5.2 - drift * 0.5);
                    float nn = (n - 0.5) * 2.0 * _Flow.y;
                    halo += hd * max(0.0, 1.0 + nn);
                    flow += hd * saturate(nn);
                    float edge = saturate((1.0 - r) * 4.0);
                    float4 d = (r - _PulseR) / ww;
                    float wv = dot(_PulseA * valid, exp(-d * d));
                    float rm = (r - _Shell.w) / 0.14;
                    shell += (wv * _Shell.x + exp(-rm * rm) * _Shell.z) * edge;
                }
                float k1 = dt / R;
                halo *= k1; flow *= k1; shell *= k1;

                float3 col = _CoreColor.rgb * core * _Shape.z
                           + _Color.rgb * (halo * _Shape.w + shell)
                           + (_FlowColor.rgb - _Color.rgb) * flow * _Shape.w * _Flow.w;
                float nearFade = saturate(length(oc) / max(_Level.w, 1e-3));
                col *= _Level.x * _Level.y * _Level.z * nearFade;
                return half4(max(col, 0.0), 0);
            }
            ENDHLSL
        }
    }
}
