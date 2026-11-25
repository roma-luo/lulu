// The boat's marks on the water (BoatWater.cs): where an oar goes in, the water line it draws while it pulls, where it
// comes out and drips, the bow's and the stern's waves, a bump, the hull resting. Drawn the same way as the river's
// standing ripples (LuluRipple.shader _Mode 0, which Roma passed): broken thin strokes that swell and taper, milky, a
// narrower darker line just outside. No particles, no splash, no normal-map waves.
// Every mark is a flat quad lying a hair over the water, drawn instanced; BoatWater works out each mark's state on the
// CPU every frame (radius, length, alpha, width: all from its age and the -boatfx parameters) and hands it over per
// instance, so the shader only draws the shape it is told. Its local frame: x across, z = the mark's "forward"
// (for an arc, the way it bulges; for a ring, the boat's heading when aspect != 1).
//   _StA: x shape (0 rings, 1 arc), y radius now (ring: the first ring's; arc: unused), z alpha now, w seed (0..1)
//   _StB: x stroke width now (m), y rings (ring) / pieces (arc), z ring gap (share of the radius) / arc length now (m),
//         w share of each ring / arc left open
//   _StC: x each further ring keeps this share (ring) / curvature 1/m (arc), y aspect (z stretched by it), z the dark
//         line's strength (x alpha), w -
//   _StD: rgb the stroke (linear), _StE: rgb the dark line (linear)
// Two finishes (_Space): 0 the river (LuluRiver.hlsl LRFinish: its air, its depth, its under-water view, as LuluRipple);
// 1 the gorge (Gorge.hlsl: the stroke's colour is lit by the gorge's sun / moon, sky and cast shadow, a share of the
// sky's reflection, then the gorge's air; it darkens with the night, it never glows). Between: both, mixed.
Shader "Lulu/BoatRipple"
{
    Properties
    {
        _Space ("0 = the river's finish, 1 = the gorge's (BoatWater blends it when the boat changes water)", Range(0, 1)) = 0
        _RAir ("river: the most air on the strokes (LRFinish airMax)", Range(0, 1)) = 1
        _GLight ("gorge: x the light on the strokes", Float) = 1
        _GSky ("gorge: share of the sky (as reflected) in the strokes' colour", Range(0, 1)) = 0.3
        _GShadow ("gorge: in a cast shadow the sun's share kept", Range(0, 1)) = 0.5
        _GHaze ("gorge: x the air", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-4" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Space, _RAir, _GLight, _GSky, _GShadow, _GHaze;
            CBUFFER_END
            float4 _LuluMist, _LuluAerial, _LuluAerialSun, _LuluSunDir;
            #include "LuluRiver.hlsl"
            #include "Gorge.hlsl"

            UNITY_INSTANCING_BUFFER_START(BoatRippleProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _StA)
                UNITY_DEFINE_INSTANCED_PROP(float4, _StB)
                UNITY_DEFINE_INSTANCED_PROP(float4, _StC)
                UNITY_DEFINE_INSTANCED_PROP(float4, _StD)
                UNITY_DEFINE_INSTANCED_PROP(float4, _StE)
            UNITY_INSTANCING_BUFFER_END(BoatRippleProps)

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 local : TEXCOORD1;
                nointerpolation float4 a : TEXCOORD2; nointerpolation float4 b : TEXCOORD3; nointerpolation float4 c : TEXCOORD4;
                nointerpolation float3 d : TEXCOORD5; nointerpolation float3 e : TEXCOORD6;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                // the quad runs -0.5..0.5 in x and z: its scale is its size in metres
                float3x3 m = (float3x3)UNITY_MATRIX_M;
                float sx = length(float3(m[0][0], m[1][0], m[2][0])), sz = length(float3(m[0][2], m[1][2], m[2][2]));
                o.local = v.positionOS.xz * float2(sx, sz);
                o.a = UNITY_ACCESS_INSTANCED_PROP(BoatRippleProps, _StA);
                o.b = UNITY_ACCESS_INSTANCED_PROP(BoatRippleProps, _StB);
                o.c = UNITY_ACCESS_INSTANCED_PROP(BoatRippleProps, _StC);
                o.d = UNITY_ACCESS_INSTANCED_PROP(BoatRippleProps, _StD).rgb;
                o.e = UNITY_ACCESS_INSTANCED_PROP(BoatRippleProps, _StE).rgb;
                return o;
            }

            float H(float seed, float k) { return frac(sin(seed * 91.7 + k * 17.13) * 43758.5453); }

            // LuluRipple's Stroke() (copied, its _Break a parameter here): a broken ring at radius rk, two or three strokes
            // each its own share of the circle, gaps of brk / m between them, each swelling from nothing and tapering back
            // to nothing (sin^0.6), its edge soft. ang01 runs 0..1 round the ring.
            float Stroke(float r, float rk, float w, float ang01, float seed, float brk, out float darkK)
            {
                float m = H(seed, 1.0) < 0.333 ? 2.0 : 3.0;
                float w0 = 0.6 + 0.8 * H(seed, 2.0), w1 = 0.6 + 0.8 * H(seed, 3.0), w2 = m > 2.5 ? 0.6 + 0.8 * H(seed, 4.0) : 0.0;
                float tot = w0 + w1 + w2;
                float gap = brk / m;
                float a = frac(ang01 - H(seed, 5.0));
                float on = 0.0, a0 = 0.0;
                [unroll] for (int s = 0; s < 3; s++)
                {
                    float ws = s == 0 ? w0 : s == 1 ? w1 : w2;
                    float span = (1.0 - brk) * ws / tot;
                    float u = (a - a0) / max(span, 1e-4);
                    if (ws > 0.0 && u >= 0.0 && u <= 1.0) on = pow(max(sin(PI * u), 0.0), 0.6);
                    a0 += span + gap;
                }
                float ww = w * on;
                float core = (1.0 - smoothstep(ww * 0.15, ww * 0.6, abs(r - rk))) * step(0.02, on);
                darkK = (1.0 - smoothstep(w * 0.2, w * 0.55, abs(r - (rk + ww * 0.5 + w * 0.9)))) * on;
                return core;
            }

            // one arc: a piece of a circle of curvature k (1/m) whose apex is at the origin and which bulges towards +z,
            // `len` metres long, broken into `pieces` strokes with `brk` of it open, each swelling and tapering; the dark
            // line runs along its outer (+z) side
            float Arc(float2 q, float len, float k, float w, float pieces, float brk, float seed, out float darkK)
            {
                float dist, s;
                if (k < 1e-3) { dist = q.y; s = q.x; }
                else
                {
                    float R = 1.0 / k;
                    float2 v = q - float2(0.0, -R);
                    dist = length(v) - R;
                    s = atan2(v.x, v.y) * R;                // arc length from the apex
                }
                float u = s / max(len, 1e-3) + 0.5;         // 0..1 along the arc
                darkK = 0.0;
                if (u < 0.0 || u > 1.0) return 0.0;
                int n = clamp((int)round(pieces), 1, 3);
                float open = n > 1 ? brk : 0.0;
                float on = 0.0, a0 = 0.0;
                float ws[3];
                float tot = 0.0;
                [unroll] for (int j = 0; j < 3; j++) { ws[j] = j < n ? 0.7 + 0.6 * H(seed, 2.0 + j) : 0.0; tot += ws[j]; }
                float gap = n > 1 ? open / (float)(n - 1) : 0.0;
                [unroll] for (int p = 0; p < 3; p++)
                {
                    float span = (1.0 - open) * ws[p] / max(tot, 1e-4);
                    float uu = (u - a0) / max(span, 1e-4);
                    if (ws[p] > 0.0 && uu >= 0.0 && uu <= 1.0) on = pow(max(sin(PI * uu), 0.0), 0.6);
                    a0 += span + gap;
                }
                float ww = w * on;
                float core = (1.0 - smoothstep(ww * 0.15, ww * 0.6, abs(dist))) * step(0.02, on);
                darkK = (1.0 - smoothstep(w * 0.2, w * 0.55, abs(dist - (ww * 0.5 + w * 0.9)))) * on;
                return core;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float seed = i.a.w, alpha = i.a.z, w = i.b.x, brk = i.b.w, darkA = i.c.z;
                float2 q = i.local;
                q.y /= max(i.c.y, 0.05);                    // aspect: a ring stretched along the boat
                float a = 0.0, dark = 0.0;
                if (i.a.x < 0.5)
                {
                    float r = length(q);
                    float ang01 = atan2(q.y, q.x) / (2.0 * PI) + 0.5;
                    int rings = clamp((int)round(i.b.y), 1, 3);
                    [unroll] for (int k = 0; k < 3; k++)
                    {
                        if (k >= rings) break;
                        float rk = i.a.y * (1.0 + i.b.z * k);
                        float dk;
                        float s = Stroke(r, rk, w * (1.0 + 0.35 * k), ang01 + k * 0.37, frac(seed * 7.0 + k * 0.29), brk, dk);
                        float ka = alpha * pow(max(i.c.x, 0.0), k);
                        a = max(a, s * ka);
                        dark = max(dark, dk * ka * darkA);
                    }
                }
                else
                {
                    float dk;
                    float s = Arc(q, i.b.z, i.c.x, w, i.b.y, brk, seed, dk);
                    a = s * alpha;
                    dark = dk * alpha * darkA;
                }
                float3 col = i.d;
                if (dark > a) { col = i.e; a = dark; }
                if (a < 0.003) discard;
                float3 p = i.positionWS;

                float3 colR = col, colG = col;
                float aR = a;
                if (_Space < 0.999)
                {
                    // the river, as LuluRipple: from under the water only faint bright lines inside the window
                    if (_RiverUnder > 0.5)
                    {
                        float3 vw = normalize(p - _WorldSpaceCameraPos);
                        aR *= _RiverUnderF.x * LRramp(abs(vw.y), _RiverUnderC.x, _RiverUnderC.x + 0.12);
                        colR = _RiverUnderUp.rgb * 1.5;
                    }
                    else colR = LRFinish(col, p, _RAir, 0.0);
                }
                if (_Space > 0.001)
                {
                    // the gorge: the stroke is paint on the water, lit as a face looking up by the key (sun, after dusk
                    // the moon) with its cast shadow, the fill and the sky; a share of the sky's reflection; the air
                    float3 up = float3(0, 1, 0);
                    float sh = GZShadow(p, up);
                    float3 light = _GorgeSunCol.rgb * _GorgeAmbientK.y * saturate(_GorgeSunDir.y) * lerp(_GShadow, 1.0, sh)
                                 + _GorgeFillCol.rgb * _GorgeAmbientK.w * saturate(_GorgeFillDir.y) + GZSkyLight(up);
                    float3 V = normalize(_WorldSpaceCameraPos - p);
                    float3 R = reflect(-V, up); R.y = abs(R.y);
                    colG = lerp(col * light * _GLight, GZSky(R), _GSky);
                    colG = GZHaze(colG, p, _GHaze);
                }
                float3 c = lerp(colR, colG, _Space);
                float aa = lerp(aR, a, _Space);
                if (aa < 0.003) discard;
                return half4(c, aa);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
