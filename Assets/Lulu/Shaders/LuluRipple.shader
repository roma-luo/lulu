// Ripples on the river's painted water (the Blender river's ripple() and wake_line(): scene_layers.py LOOK block RIPPLE*,
// WAKE*; Docs/RIVER_PORT_PLAN.md stage 3a). A flat quad lying a hair over the water, drawn after it.
//   · _Mode 0, rings: two or three thin concentric arcs, each broken into two or three strokes that swell and taper,
//     milky, fainter outwards, a narrow darker line just outside each. They grow, fade and start again; each instance
//     its own phase. The instance's y scale (the quad is flat, it means nothing else) carries the timing:
//       y < 500: a looping ripple, y is its phase offset in seconds;  y >= 500: a single ring born at time y - 1000.
//     The quad's x scale is its diameter in metres; the ring's first radius is _R0 metres.
//   · _Mode 1, the wake: the quad's local z runs back from the stern (0) to its end (1), x across (-1..1): two lines
//     opening at _WakeAngle, broken, fading towards the end.
Shader "Lulu/Ripple"
{
    Properties
    {
        _Mode ("0 = rings, 1 = wake", Float) = 0
        _Colour ("RIPPLE_COLOUR: the milky stroke (as on screen)", Color) = (0.93, 0.99, 0.97, 1)
        _Dark ("RIPPLE_DARK_COLOUR: the darker line beside it", Color) = (0.22, 0.46, 0.40, 1)
        _DarkAlpha ("RIPPLE_DARK: its strength relative to the stroke", Range(0, 1)) = 0.35
        _Alpha ("RIPPLE_ALPHA: the inner ring's strength", Range(0, 1)) = 0.8
        _Fade ("RIPPLE_FADE: each ring outwards keeps this share", Range(0, 1)) = 0.55
        _Width ("RIPPLE_WIDTH: a stroke at its fattest, metres", Float) = 0.016
        _Gap ("RIPPLE_GAP: each further ring is this share of the first's radius further out", Float) = 0.65
        _Rings ("RIPPLE_RINGS: the most rings (each ripple has this or one fewer)", Range(1, 3)) = 3
        _Break ("RIPPLE_BREAK: share of each ring left open", Range(0, 0.8)) = 0.3
        _Period ("Seconds from a ripple's start to its fading out", Float) = 3.2
        _Grow ("How far it grows over its life (x its first radius)", Float) = 1.3
        _WakeAngle ("WAKE_ANGLE, degrees", Float) = 17
        _WakeAlpha ("WAKE_ALPHA", Range(0, 1)) = 0.85
        _WakeSpeed ("How fast the wake's breaks run back, m/s", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-5" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Colour, _Dark;
                float _Mode, _DarkAlpha, _Alpha, _Fade, _Width, _Gap, _Rings, _Break, _Period, _Grow, _WakeAngle, _WakeAlpha, _WakeSpeed;
            CBUFFER_END
            float4 _LuluMist, _LuluAerial, _LuluAerialSun, _LuluSunDir;
            // (2026-12-01) WaterRipples: 1 - field.stemLineShare (0 unset = the lines at full strength). The real ripples are
            // in the water's own ripple field now; these lines are kept, fainter
            float _LuluRippleLineCut;
            #include "LuluRiver.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1;
                nointerpolation float4 inst : TEXCOORD2;     // x diameter (or wake width), y timing, z length, w hash
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                float3x3 m = (float3x3)UNITY_MATRIX_M;
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                o.inst = float4(length(float3(m[0][0], m[1][0], m[2][0])), length(float3(m[0][1], m[1][1], m[2][1])),
                                length(float3(m[0][2], m[1][2], m[2][2])), LRhash3(origin, 31u));
                return o;
            }

            float H(float seed, float k) { return frac(sin(seed * 91.7 + k * 17.13) * 43758.5453); }

            // A broken ring at radius rk, as Blender's ripple(): two or three strokes (2, 3, 3), each its own share of
            // the circle (weights 0.6..1.4), gaps of _Break / m between them, each stroke swelling from nothing and
            // tapering back to nothing (sin^0.6), its edge soft. ang01 runs 0..1 round the ring.
            float Stroke(float r, float rk, float w, float ang01, float seed, out float darkK)
            {
                float m = H(seed, 1.0) < 0.333 ? 2.0 : 3.0;
                float w0 = 0.6 + 0.8 * H(seed, 2.0), w1 = 0.6 + 0.8 * H(seed, 3.0), w2 = m > 2.5 ? 0.6 + 0.8 * H(seed, 4.0) : 0.0;
                float tot = w0 + w1 + w2;
                float gap = _Break / m;
                float a = frac(ang01 - H(seed, 5.0));          // from the first stroke's start
                float on = 0.0, a0 = 0.0;
                [unroll] for (int s = 0; s < 3; s++)
                {
                    float ws = s == 0 ? w0 : s == 1 ? w1 : w2;
                    float span = (1.0 - _Break) * ws / tot;
                    float u = (a - a0) / max(span, 1e-4);
                    if (ws > 0.0 && u >= 0.0 && u <= 1.0) on = pow(max(sin(PI * u), 0.0), 0.6);
                    a0 += span + gap;
                }
                float ww = w * on;
                float core = (1.0 - smoothstep(ww * 0.15, ww * 0.6, abs(r - rk))) * step(0.02, on);
                darkK = (1.0 - smoothstep(w * 0.2, w * 0.55, abs(r - (rk + ww * 0.5 + w * 0.9)))) * on;
                return core;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 col = _Colour.rgb; float a = 0.0;
                if (_Mode < 0.5)
                {
                    float diameter = i.inst.x, timing = i.inst.y, seed = i.inst.w;
                    float r = length(i.uv) * diameter * 0.5;
                    float age, r0 = diameter * 0.5 / (1.0 + _Gap * (_Rings - 1.0)) / (1.0 + _Grow);
                    if (timing < 500.0) age = frac((_LuluTime + timing) / max(_Period, 0.1));
                    else { age = (_LuluTime - (timing - 1000.0)) / max(_Period, 0.1); if (age > 1.0 || age < 0.0) discard; }
                    float life = smoothstep(0.0, 0.12, age) * pow(saturate(1.0 - age), 1.4);
                    float grow = 1.0 + _Grow * age;
                    float ang01 = atan2(i.uv.y, i.uv.x) / (2.0 * PI) + 0.5;
                    float dark = 0.0;
                    // RIPPLE_RINGS (2, 3): _Rings is the most; each ripple has that or one fewer
                    int rings = (int)round(_Rings) - (frac(seed * 13.0) < 0.5 ? 1 : 0);
                    // as Blender: a small ring's stroke is thinner (x min(1, 0.4 + 2 r0)), and each a little different
                    float wScale = min(1.0, 0.4 + min(r0, 0.5) * 2.0) * lerp(0.75, 1.25, frac(seed * 29.0));
                    [unroll] for (int k = 0; k < 3; k++)
                    {
                        if (k >= max(rings, 1)) break;
                        float rk = r0 * grow * (1.0 + _Gap * k);
                        float dk;
                        float s = Stroke(r, rk, _Width * wScale * (1.0 + 0.35 * k), ang01 + k * 0.37, frac(seed * 7.0 + k * 0.29), dk);
                        float ka = _Alpha * pow(_Fade, k) * life;
                        a = max(a, s * ka);
                        dark = max(dark, dk * ka * _DarkAlpha);
                    }
                    if (dark > a) { col = _Dark.rgb; a = dark; }
                }
                else
                {
                    // the wake: two arms opening from the stern, as Blender's wake_line(): dashes of 0.25..0.7 of a
                    // fifth of the length with gaps between, each swelling and tapering (sin^0.5), widening from 0.02 to
                    // 0.065 m and fading to nothing at the end. The dashes stay on the water (run back as the boat goes).
                    float halfW = i.inst.x * 0.5, len = max(i.inst.z, 0.1);
                    float x = i.uv.x * halfW, z = (i.uv.y * 0.5 + 0.5) * len;     // z: metres back from the stern
                    float off = z * tan(radians(_WakeAngle)) + 0.25;
                    float w = 0.02 + 0.045 * z / len;
                    float side = x < 0.0 ? 0.0 : 1.0;
                    float unit = len / 5.0;
                    float zz = (z + _LuluTime * _WakeSpeed) / (0.75 * unit);           // a dash and its gap per cell
                    float cell = floor(zz), u = zz - cell;
                    float dash = 0.45 + 0.45 * frac(sin(cell * 12.9898 + side * 78.233) * 43758.5453);
                    float on = u < dash ? pow(max(sin(PI * u / dash), 0.0), 0.5) : 0.0;
                    float line1 = 1.0 - smoothstep(w * 0.2, w * 0.6 * max(on, 0.2), abs(abs(x) - off));
                    float f = saturate(1.0 - z / len);
                    a = line1 * on * _WakeAlpha * f * f * smoothstep(0.0, 0.3, z);
                }
                a *= 1.0 - saturate(_LuluRippleLineCut);
                if (a < 0.003) discard;
                // (§11.14) from under the water: only faint bright lines on the top, inside the window (not hanging in the water)
                if (_RiverUnder > 0.5)
                {
                    float3 vw = normalize(i.positionWS - _WorldSpaceCameraPos);
                    a *= _RiverUnderF.x * LRramp(abs(vw.y), _RiverUnderC.x, _RiverUnderC.x + 0.12);
                    if (a < 0.003) discard;
                    return half4(_RiverUnderUp.rgb * 1.5, a);
                }
                col = LRFinish(col, i.positionWS, 1.0, 0.0);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
