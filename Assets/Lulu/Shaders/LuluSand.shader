// Sand (chapter 1 and the epilogue). The target is Docs/art/reference/target_desert.png: one pale gold from the
// ground to the sky, a soft light, grains that glitter, dunes that go to haze layer by layer.
//
// Not the toon shader with other numbers: sand is not banded. What it does instead:
//   · light with the normal flattened towards the horizontal and the result steepened (the "diffuse contrast" the
//     Journey team described at GDC 2013): a gentle dune under a low sun still has a lit face and a shaded face,
//     with a smooth turn between them;
//   · the shaded face is not dark: it is the same sand a step deeper and warmer. The whole frame stays high in value;
//   · wind ripples: a fine procedural wave across the wind, bent by a slow noise, only near the eye;
//   · a broad soft sheen towards the sun at grazing angles (the long bright sweep on the dune ahead), and single
//     grains that flash as the eye moves;
//   · towards the horizon the sand lightens (grazing angles see only the lit tips of the grains);
//   · the same air as every other Lulu shader.
// Vertex colour multiplies the colour (the far dune models carry theirs).
Shader "Lulu/Sand"
{
    Properties
    {
        _BaseColor ("Sand in the light", Color) = (0.98, 0.93, 0.80, 1)
        _ShadeColor ("Sand in shade (multiplies)", Color) = (0.84, 0.70, 0.50, 1)
        _Contrast ("Diffuse contrast (how hard the lit face turns to the shaded one)", Range(1, 6)) = 3
        _Flatten ("Normal flattened towards the horizontal", Range(0.1, 1)) = 0.3
        _RippleScale ("Ripples per metre", Float) = 5.5
        _RippleStrength ("Ripple strength", Range(0, 1)) = 0.35
        _RippleFar ("Ripples fade out by (m)", Float) = 45
        _Sheen ("Sheen towards the sun", Range(0, 1.5)) = 0.45
        _Glint ("Grain glitter", Range(0, 3)) = 1.2
        _GlintScale ("Grains per metre", Float) = 70
        _Graze ("Lightens at grazing angles", Range(0, 1)) = 0.35
        _VertexColor ("Vertex colour tints the sand (0 = ignored)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _ShadeColor;
            float _Contrast, _Flatten, _RippleScale, _RippleStrength, _RippleFar, _Sheen, _Glint, _GlintScale, _Graze, _Cull, _VertexColor;
        CBUFFER_END
        float4 _LuluMist, _LuluAerial, _LuluAerialSun, _LuluSunDir;

        float3 LuluAerial(float3 col, float3 positionWS)
        {
            float3 toSurface = positionWS - _WorldSpaceCameraPos;
            float dist = length(toSurface);
            float amount = 1.0 - exp(-max(dist - _LuluMist.w, 0.0) * _LuluAerial.a);
            float towardsSun = saturate(dot(toSurface / max(dist, 1e-4), normalize(_LuluSunDir.xyz)));
            float3 air = lerp(_LuluAerial.rgb, _LuluAerialSun.rgb, pow(towardsSun, 5.0) * _LuluAerialSun.a);
            return lerp(col, air, amount);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float4 color : COLOR; float fog : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            // the height of the wind ripples at a point on the ground: long crests across the wind, wandering
            float ripple(float2 p)
            {
                // (first try: one sine bent by a slow noise. It read as ruled stripes across the whole foreground.
                // Now the crests wander more, break up, and die out in patches, as wind ripples do.)
                float bend = noise2(p * 0.05) * 9.0 + noise2(p * 0.19 + 3.1) * 3.0 + noise2(p * 0.9 + 8.7) * 0.8;
                float w = sin((p.x * 0.34 + p.y) * _RippleScale + bend);
                float patches = smoothstep(0.25, 0.7, noise2(p * 0.11 + 21.0));
                return (w * 0.5 + 0.5) * patches;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 toEye = _WorldSpaceCameraPos - i.positionWS;
                float dist = length(toEye);
                float3 view = toEye / max(dist, 1e-4);

                // wind ripples tip the normal a little, near the eye only (further off they would only shimmer)
                float near = saturate(1.0 - dist / _RippleFar);
                if (_RippleStrength > 0.001 && near > 0.001)
                {
                    float2 p = i.positionWS.xz;
                    float e = 0.04;
                    float h0 = ripple(p), hx = ripple(p + float2(e, 0)), hz = ripple(p + float2(0, e));
                    float3 tip = float3(h0 - hx, 0.0, h0 - hz) / e * 0.06;
                    n = normalize(n + tip * _RippleStrength * near * saturate(n.y));
                }

                float3 albedo = _BaseColor.rgb * lerp(float3(1, 1, 1), SRGBToLinear(i.color.rgb), _VertexColor);
                // a slow drift of lighter and deeper sand, so no slope is one flat tint
                albedo *= 1.0 + (noise2(i.positionWS.xz * 0.045) - 0.5) * 0.06;

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                float3 nl = normalize(n * float3(1.0, _Flatten, 1.0));
                float lit = saturate(dot(nl, light.direction) * _Contrast * 0.5 + 0.5);
                lit = smoothstep(0.0, 1.0, lit);
                lit *= lerp(0.0, 1.0, light.shadowAttenuation);

                float3 lightCol = light.color.rgb * light.distanceAttenuation;
                float3 col = albedo * lerp(_ShadeColor.rgb, lightCol, lit);

                // the sheen: a broad soft brightening where the surface throws the low sun towards the eye
                float3 h = normalize(light.direction + view);
                float sheen = pow(saturate(dot(n, h)), 14.0);
                col += lightCol * sheen * _Sheen * lit * 0.5;

                // grains: single sparks, only in the light, only near
                if (_Glint > 0.001)
                {
                    float2 g = i.positionWS.xz * _GlintScale;
                    float2 cell = floor(g);
                    float r = hash21(cell);
                    float3 gn = normalize(n + (float3(hash21(cell + 3.1), 0.0, hash21(cell + 7.7)) - 0.5) * 1.6);
                    float spark = pow(saturate(dot(gn, h)), 220.0) * step(0.82, r);
                    col += lightCol * spark * _Glint * lit * saturate(1.0 - dist / 55.0);
                }

                // at grazing angles sand goes pale: towards the horizon the ground lifts into the haze's own value
                float graze = pow(1.0 - saturate(dot(n, view)), 4.0);
                col = lerp(col, max(col, _LuluAerial.rgb), graze * _Graze);

                // dust lies in the hollows: ground below the eye, some way off, sinks into the air's colour sooner
                // than ground level with it, so the valleys between the dunes are pools of haze and the crests
                // stand out of them
                float sink = saturate((_WorldSpaceCameraPos.y - i.positionWS.y) * 0.04) * saturate((dist - 25.0) / 110.0);
                col = lerp(col, _LuluAerial.rgb, sink * 0.55);
                col = LuluAerial(col, i.positionWS);
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, _LightDirection));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
