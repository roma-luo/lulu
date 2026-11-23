// Lulu's sky (Docs/art/STYLE.md §3, §4): a clean gradient from the horizon colour to the zenith colour, one sun
// disc with a soft glow, nothing else. Below the horizon it is the horizon colour, the same colour as the fog, so
// distant ground melts into it. TimeOfDay sets the colours for the whole take, from dawn to night.
Shader "Lulu/Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.85, 0.8, 0.7, 1)
        _Zenith ("Zenith", Color) = (0.45, 0.6, 0.85, 1)
        _Curve ("How fast the horizon colour gives way", Range(0.2, 4)) = 1.2
        _SunColor ("Sun", Color) = (1, 0.9, 0.7, 1)
        _SunSize ("Sun disc size", Range(0, 0.2)) = 0.035
        _SunGlow ("Sun glow", Range(0, 2)) = 0.6
        _Clouds ("Cloud cover (0 none, 1 heaped)", Range(0, 1)) = 0.3
        _CloudSoft ("Cloud edge softness (0.04 crisp, 0.16 haze)", Range(0.01, 0.3)) = 0.04
        _Streaks ("Morning bands and wisps (0 none)", Range(0, 1)) = 0
        _SunBoost ("Sun disc brightness (above 1 it blooms)", Range(0, 12)) = 1.6
        _Halo ("Wide veil of light round a low sun", Range(0, 1)) = 0
        _Paint ("Painted cloud patches (0 none)", Range(0, 1)) = 0
        _Hills ("Far ranges of hills on the horizon (0 none)", Range(0, 1)) = 0
        _HillColor ("The nearest range", Color) = (0.2, 0.3, 0.4, 1)
        _CloudColor ("Cloud, lit", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud, shaded", Color) = (0.78, 0.84, 0.94, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Horizon, _Zenith, _SunColor, _CloudColor, _CloudShade, _HillColor;
                float _Curve, _SunSize, _SunGlow, _Clouds, _CloudSoft, _Streaks, _SunBoost, _Halo, _Paint, _Hills;
            CBUFFER_END

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }
            // heaped cloud: a few broad octaves, so the shapes are big brush marks and not fluff
            float heap(float2 p) { return noise2(p) * 0.55 + noise2(p * 2.1 + 7.3) * 0.3 + noise2(p * 4.3 + 19.1) * 0.15; }
            float4 _LuluSunDir;      // towards the sun, world space; w = 0 when the sun is under the horizon

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                float3 col = lerp(_Horizon.rgb, _Zenith.rgb, pow(up, 1.0 / _Curve) );
                // a band of extra light low over the horizon towards the sun (dawn, dusk)
                float3 s = normalize(_LuluSunDir.xyz);
                float toSun = saturate(dot(d, s));
                float low = pow(1.0 - up, 6.0);
                col += _SunColor.rgb * pow(toSun, 6.0) * low * 0.35 * _SunGlow;
                // clouds: great white heaps standing on the horizon all round, flat-bottomed, lit from the sun's side,
                // drifting very slowly one way (STYLE §4 chapter 4, §5). Painted as two tones with a soft edge.
                if (_Clouds > 0.01)
                {
                    // looked up as if on a high flat ceiling: no seam anywhere round the horizon, and the heaps get
                    // smaller and closer together towards it, as clouds do
                    float2 cp = d.xz * 2.4 / (0.3 + d.y) + float2(_Time.y * 0.004, 0.0);
                    float h = heap(cp);
                    // tall near the horizon, thinning out upwards; nothing below the horizon line
                    float tall = saturate(1.0 - d.y / lerp(0.16, 0.5, _Clouds));
                    float body = smoothstep(0.56 - _CloudSoft, 0.56 + _CloudSoft, h * 0.65 + tall * 0.5 * (0.35 + _Clouds)) * step(0.0, d.y) * smoothstep(0.0, 0.03, d.y);
                    float lit = smoothstep(0.42, 0.62, heap(cp + float2(0.12, 0.35)) + toSun * 0.25);
                    float3 cloud = lerp(_CloudShade.rgb, _CloudColor.rgb, lit);
                    col = lerp(col, cloud, body * saturate(_Clouds * 2.5));
                }
                float ang = acos(clamp(dot(d, s), -1.0, 1.0));
                // The morning sky over the wasteland (Roma, 2026-11-11: design the clouds; the sun dazzles).
                if (_Streaks > 0.01)
                {
                    float az = atan2(d.x, d.z);                                   // 0 towards the tower; the seam is behind him
                    float seam = 1.0 - smoothstep(2.6, 3.1, abs(az));
                    // long bands of thin cloud lying low over the horizon, drifting slowly sideways: each a little
                    // lighter than the sky on top where the sun catches it and a little deeper underneath
                    float2 p = float2(az * 2.4 + _Time.y * 0.006, d.y * 30.0);
                    float n = heap(p);
                    float under = heap(p + float2(0.07, -0.8));
                    float low = smoothstep(0.012, 0.07, d.y) * (1.0 - smoothstep(0.20, 0.36, d.y));
                    float band = smoothstep(0.50, 0.68, n) * low * seam;
                    float3 bandCol = lerp(_CloudShade.rgb, _CloudColor.rgb, saturate(0.55 + (n - under) * 3.5));
                    // towards the sun the bands burn out into the glare instead of crossing it
                    bandCol = lerp(bandCol, col + _SunColor.rgb * 0.25, exp(-ang * 4.0));
                    col = lerp(col, bandCol, band * 0.75 * _Streaks);
                    // and high up, a few long wisps, barely there
                    float2 q = float2(az * 1.2 + d.y * 0.9 - _Time.y * 0.003, d.y * 7.0);
                    float wisp = smoothstep(0.60, 0.82, noise2(q * float2(1.0, 3.5)) * 0.7 + noise2(q * float2(2.3, 9.0) + 4.0) * 0.3);
                    col = lerp(col, _CloudColor.rgb, wisp * smoothstep(0.22, 0.45, d.y) * (1.0 - smoothstep(0.75, 0.95, d.y)) * seam * 0.28 * _Streaks);
                }
                // Painted cloud (Roma's brief for scene 1, 2026-11-12: gouache, picture-book; reference dessert/1.jpg).
                // Not vapour: flat patches of three tones laid over the sky with a loaded brush. Big shapes from a
                // warped noise, cut into tones with nearly hard edges, and the edges broken by a fine streaky noise
                // so they look dragged, not sprayed. Lying in bands across the way to the tower, smaller and closer
                // together towards the horizon.
                if (_Paint > 0.01)
                {
                    float2 cp = d.xz * 1.5 / (0.2 + max(d.y, 0.0)) + float2(_Time.y * 0.0035, 0.0);
                    float2 w = cp + (float2(noise2(cp * 0.6 + 3.1), noise2(cp * 0.6 + 11.7)) - 0.5) * 1.6;
                    float v = heap(w * float2(0.5, 1.3));
                    float drag = (noise2(cp * float2(5.0, 24.0)) - 0.5) * 0.09 + (noise2(cp * float2(2.2, 8.0) + 5.0) - 0.5) * 0.07;
                    v += drag;
                    float deep = smoothstep(0.455, 0.44, v);                    // the slate masses
                    float pale = smoothstep(0.54, 0.555, v);                    // lighter than the sky
                    float white = smoothstep(0.63, 0.645, v);                   // the brightest bodies of cloud
                    float3 c = col;
                    c = lerp(c, _CloudShade.rgb, deep * 0.9);
                    c = lerp(c, lerp(col, _CloudColor.rgb, 0.55), pale);
                    c = lerp(c, _CloudColor.rgb, white);
                    col = lerp(col, c, smoothstep(0.0, 0.05, d.y) * _Paint);
                }
                // The far land (same brief: "远景要展现山丘"): three ranges of hills standing behind one another on the
                // horizon all round, each nearer one lower and deeper in colour, with mist lying at its foot. They
                // open towards the tower, so the tower stands in the gap. Painted here, in the sky, because they are
                // further than anything he can reach: they do not move as he walks.
                float hillMask = 0.0;
                if (_Hills > 0.01 && d.y > -0.02)
                {
                    float2 hd = normalize(d.xz + 1e-5);
                    float haz = atan2(d.x, d.z);
                    float gap = lerp(0.36, 1.0, smoothstep(0.06, 0.45, abs(haz)));
                    float jit = (noise2(hd * 70.0) - 0.5) * 0.005 + (noise2(hd * 23.0 + 4.0) - 0.5) * 0.008;
                    float3 hc = col;
                    for (int k = 0; k < 3; k++)
                    {
                        float fk = k * 0.5;
                        float n = noise2(hd * (2.2 + k * 1.7) + 17.0 * k + 3.0) * 0.65 + noise2(hd * (6.0 + k * 4.0) + 31.0 * k) * 0.35;
                        float top = (lerp(0.075, 0.03, fk) + lerp(0.11, 0.045, fk) * n) * gap;
                        float m = smoothstep(top + 0.002, top - 0.002, d.y + jit);
                        float3 c = lerp(_Horizon.rgb, _HillColor.rgb, lerp(0.32, 0.9, fk));
                        // two tones on each range: slopes turned to the light and slopes turned away, as flat patches
                        float tone = smoothstep(0.48, 0.52, noise2(float2(haz * (7.0 + k * 3.0) + d.y * 30.0, d.y * 60.0 + k * 9.0)));
                        c *= 1.0 + (tone - 0.5) * 0.10;
                        c = lerp(c, _Horizon.rgb, saturate(1.0 - d.y / max(top, 1e-3)) * 0.4);
                        hc = lerp(hc, c, m);
                        hillMask = max(hillMask, m);
                    }
                    col = lerp(col, hc, _Hills);
                    hillMask *= _Hills;
                }
                // the disc and its glow
                float disc = smoothstep(_SunSize, _SunSize * 0.82, ang) * (1.0 - hillMask);
                float glow = exp(-ang * 9.0) * _SunGlow * 0.55 + exp(-ang * 38.0) * _SunGlow;
                // a low sun looked at through dust: a very wide veil of light round it that bleaches a third of the sky
                glow += (exp(-ang * 2.4) * 0.30 + exp(-ang * 5.5) * 0.45) * _Halo;
                glow *= 1.0 - 0.5 * hillMask;
                col += _SunColor.rgb * (disc * _SunBoost + glow) * _LuluSunDir.w * step(-0.02, d.y);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
