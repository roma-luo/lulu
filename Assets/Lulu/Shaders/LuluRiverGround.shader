// The river's ground, painted: its bed under the water and its banks (chapter 3).
//
// Roma, 2026-11-11, on the river with stones, weed and moss as models on a plain bed: "下面应该是有个 texture … 你可能
// 有时候不用全部都 3D 模型，因为你是不会进去的嘛"; and on the banks: "有些旁边可能是石头，有些旁边可能是泥土或者草，总之你
// 要把草和陆地的那种边界感弄得很模糊". Targets: Docs/art/reference/target_river_4_clear_water.png (a bed that is a
// mosaic of pale stones, dark gaps and moss, seen through the water) and target_river_5_bank.png (mud, stone, grass
// and water running into each other in flat painted shapes).
//
// One picture painted in world space over the whole valley floor, by height against the water's surface:
//   · under the water: pale sand; fields of flat stones (cells, each its own tone, dark gaps between); loose
//     pebbles on the sand; moss over all of it in two hard-edged greens, more of it the deeper it is;
//   · at the waterline: no line. What the bank is made of goes on under the shallows, a wet dark band wanders
//     up and down the shore;
//   · above it: a slow noise decides what the bank is here (stone, bare earth, or grass down to the water);
//     higher up grass takes over everything, in ragged tongues.
// Everything is cut into flat steps with crisp wandering edges, like the rest of Lulu's painting (LOOK_STUDY).
// Lit like Lulu/Toon (the same shade colour, the same air), without bands: the roof's shadow does the banding.
Shader "Lulu/RiverGround"
{
    Properties
    {
        _WaterY ("Height of the water's surface", Float) = 4.95
        _Sand ("Bed: sand", Color) = (0.90, 0.88, 0.66, 1)
        _StoneLight ("Stone, light", Color) = (0.84, 0.85, 0.74, 1)
        _StoneDark ("Stone, dark", Color) = (0.50, 0.60, 0.56, 1)
        _Gap ("Gaps between stones", Color) = (0.17, 0.30, 0.30, 1)
        _MossLight ("Moss, light", Color) = (0.40, 0.62, 0.28, 1)
        _MossDark ("Moss, dark", Color) = (0.13, 0.40, 0.28, 1)
        _Earth ("Bank: bare earth", Color) = (0.42, 0.31, 0.19, 1)
        _Grass ("Bank: grass", Color) = (0.36, 0.58, 0.20, 1)
        _MossAmount ("How much of the bed is moss", Range(0, 1)) = 0.5
        _ShadeTint ("Shadow tint (multiplies the sky's shade colour)", Color) = (1.7, 1.7, 1.45, 1)
        _AirMax ("Most the air can take of it", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Sand, _StoneLight, _StoneDark, _Gap, _MossLight, _MossDark, _Earth, _Grass, _ShadeTint;
            float _WaterY, _MossAmount, _AirMax;
        CBUFFER_END
        float4 _LuluMist, _LuluAerial, _LuluAerialSun, _LuluSunDir, _LuluShadeColor;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float2 hash22(float2 p) { float n = hash21(p); return float2(n, hash21(p + n + 17.3)); }
            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            // cells: x = distance to the nearest cell's middle, y = distance to the border with the next cell,
            // z = a random number for the cell
            float3 cells(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float d1 = 8.0, d2 = 8.0, id = 0.0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 o = hash22(i + g) * 0.8 + 0.1;
                        float d = length(g + o - f);
                        if (d < d1) { d2 = d1; d1 = d; id = hash21(i + g + 3.7); }
                        else if (d < d2) d2 = d;
                    }
                return float3(d1, d2 - d1, id);
            }

            // a noise cut into flat levels with crisp edges: 0, 0.5 or 1
            float steps3(float n, float a, float b) { return (smoothstep(a, a + 0.02, n) + smoothstep(b, b + 0.02, n)) * 0.5; }

            // a field of flat stones: every cell a stone of its own tone, dark gaps between, moss on some
            float3 stones(float2 p, float scale, float mossy)
            {
                float3 c = cells(p * scale);
                float3 tone = lerp(_StoneDark.rgb, _StoneLight.rgb, smoothstep(0.15, 0.85, c.z));
                tone *= 0.94 + 0.12 * steps3(noise2(p * scale * 2.3 + c.z * 40.0), 0.42, 0.62);      // a plane or two on each
                if (frac(c.z * 7.31) < mossy) tone = lerp(_MossDark.rgb, _MossLight.rgb, frac(c.z * 13.7));
                // (thin gaps, part-way to the stone's own tone: at 0.04–0.09 in the plain gap colour the bed read as
                // crazy paving, run river10)
                return lerp(lerp(_Gap.rgb, tone, 0.3), tone, smoothstep(0.02, 0.05, c.y));
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float2 p = i.positionWS.xz;
                // every edge wanders: the picture is read through a slow warp
                float2 w = p + (float2(noise2(p * 0.23 + 3.0), noise2(p * 0.23 + 71.0)) - 0.5) * 2.4
                             + (float2(noise2(p * 1.1 + 9.0), noise2(p * 1.1 + 41.0)) - 0.5) * 0.5;
                float h = i.positionWS.y - _WaterY;

                // what the ground is made of here: 0 stone, 0.5 bare earth, 1 grass (in broad wandering regions)
                float kindN = noise2(w * 0.05 + 50.0) * 0.7 + noise2(w * 0.13 + 20.0) * 0.3;
                float stoneBank = 1.0 - smoothstep(0.40, 0.42, kindN);
                float earthBank = (1.0 - smoothstep(0.55, 0.57, kindN)) * (1.0 - stoneBank);

                // ---- the bed ----
                float3 bed = _Sand.rgb * (0.95 + 0.10 * steps3(noise2(w * 0.4 + 12.0), 0.45, 0.6));
                // loose pebbles on the sand
                float3 pc = cells(w * 2.4);
                float pebble = step(0.62, pc.z) * (1.0 - smoothstep(0.20, 0.24, pc.x / (0.6 + pc.z * 0.5)));
                bed = lerp(bed, lerp(_StoneDark.rgb, _StoneLight.rgb, frac(pc.z * 9.1)) * 0.92, pebble);
                // fields of flat stones, big ones and smaller ones
                float fieldN = noise2(w * 0.08 + 7.0) * 0.65 + noise2(w * 0.21 + 33.0) * 0.35;
                float field = smoothstep(0.47, 0.49, fieldN);
                float small = smoothstep(0.60, 0.62, noise2(w * 0.17 + 88.0));
                float3 stoneBed = lerp(stones(w, 0.85, 0.22), stones(w, 1.9, 0.30), small);
                bed = lerp(bed, stoneBed, max(field, stoneBank * smoothstep(-1.2, -0.3, h)));
                // moss over it all, in two greens with hard edges; more where it is deep, none on the driest shallows
                float mossN = noise2(w * 0.33 + 5.0) * 0.6 + noise2(w * 0.9 + 60.0) * 0.4 + saturate(-h * 0.18) * _MossAmount * 0.5;
                float lo = 0.78 - _MossAmount * 0.36;
                float mossA = smoothstep(lo, lo + 0.015, mossN), mossB = smoothstep(lo + 0.10, lo + 0.115, mossN);
                bed = lerp(bed, _MossLight.rgb, mossA * 0.9);
                bed = lerp(bed, _MossDark.rgb, mossB * 0.9);
                // the bank's earth runs on under the shallows
                bed = lerp(bed, _Earth.rgb * 1.15, earthBank * smoothstep(-0.7, -0.1, h) * 0.75);

                // ---- the bank ----
                float3 grass = _Grass.rgb * (0.86 + 0.28 * steps3(noise2(w * 0.3 + 31.0) * 0.6 + noise2(w * 0.8) * 0.4, 0.42, 0.60));
                float3 earth = _Earth.rgb * (0.82 + 0.34 * steps3(noise2(w * 0.5 + 77.0), 0.40, 0.62));
                float3 rock = stones(w, 0.55, 0.35) * 0.84;       // in the open sun the stone bank was the whitest thing in the frame
                float3 low = lerp(grass, earth, earthBank);
                low = lerp(low, rock, stoneBank);
                // higher up the grass takes everything over, in tongues
                float climb = h - (noise2(w * 0.22 + 14.0) * 1.3 + noise2(w * 0.7 + 3.0) * 0.5) - stoneBank * 0.9;
                float3 bank = lerp(low, grass, smoothstep(0.0, 0.06, climb));
                // wet ground just above the water: a darker band that wanders
                float wet = 1.0 - smoothstep(0.0, 0.04, h - 0.05 - noise2(w * 0.6 + 8.0) * 0.28);
                bank *= lerp(1.0, 0.72, wet);

                // no line at the water: the two run into each other over a few centimetres of height, raggedly
                float above = smoothstep(-0.04, 0.02, h + (noise2(w * 0.9 + 4.0) - 0.5) * 0.10);
                float3 albedo = lerp(bed, bank, above);

                // light: the cast shadow of the roof and the shore's own turn from the sun, soft
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                float lit = saturate(dot(n, light.direction) * 1.6 + 0.35);
                lit = min(lit, light.shadowAttenuation);
                lit = smoothstep(0.25, 0.6, lit);
                float3 shade = _LuluShadeColor.rgb * _ShadeTint.rgb * lerp(0.8, 1.0, light.shadowAttenuation);
                float3 lightCol = light.color.rgb * light.distanceAttenuation;
                float shadeLum = dot(shade, float3(0.2126, 0.7152, 0.0722));
                float3 shadeHalf = lerp(float3(shadeLum, shadeLum, shadeLum), shade, 0.5);
                float3 col = lerp(albedo * shadeHalf, albedo * max(lightCol, shade), lit);

                float3 toSurface = i.positionWS - _WorldSpaceCameraPos;
                float dist = length(toSurface);
                float amount = min(1.0 - exp(-max(dist - _LuluMist.w, 0.0) * _LuluAerial.a), _AirMax);
                float towardsSun = saturate(dot(toSurface / max(dist, 1e-4), normalize(_LuluSunDir.xyz)));
                float3 air = lerp(_LuluAerial.rgb, _LuluAerialSun.rgb, pow(towardsSun, 5.0) * _LuluAerialSun.a);
                col = lerp(col, air, amount);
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

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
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

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
