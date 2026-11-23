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
        _Sand ("Bed: sand", Color) = (0.96, 0.84, 0.66, 1)
        _Coral ("Bed: warm drifts", Color) = (0.94, 0.56, 0.42, 1)
        _StoneLight ("Stone, light", Color) = (0.80, 0.82, 0.84, 1)
        _StoneDark ("Stone, dark", Color) = (0.44, 0.54, 0.66, 1)
        _Gap ("Gaps between stones", Color) = (0.15, 0.26, 0.36, 1)
        _MossLight ("Moss, light", Color) = (0.40, 0.66, 0.30, 1)
        _MossDark ("Moss, dark", Color) = (0.10, 0.40, 0.36, 1)
        _Earth ("Bank: bare earth", Color) = (0.58, 0.34, 0.24, 1)
        _Grass ("Bank: grass", Color) = (0.30, 0.58, 0.24, 1)
        _GrassLow ("Bank: low grass by the water", Color) = (0.62, 0.74, 0.24, 1)
        _MossAmount ("How much of the bed is moss", Range(0, 1)) = 0.5
        _ShadeTint ("Shadow tint (multiplies the sky's shade colour)", Color) = (1.7, 1.7, 1.45, 1)
        _AirMax ("Most the air can take of it", Range(0, 1)) = 0.6

        // ---- the Blender river's bank (scene_layers.py, ground_material() flat branch; Docs/RIVER_PORT_PLAN.md): blocks
        // of wet mud, ochre earth and two mosses by distance from the shore line (UV1.x, metres past it, written by
        // SceneBuilder.BuildRiver), pushed about by noise so the edges are ragged and bite into one another; moss here
        // and there reaching over the mud to the water. Unlit. Under the water the bed is painted the water's colour,
        // so nothing of it shows through the painted water.
        [Header(Painted bank of the Blender river)]
        _Painted ("Painted: 0 = the layers above, 1 = the Blender bank", Range(0, 1)) = 0
        _BankMud ("BANK_MUD", Color) = (0.33, 0.24, 0.18, 1)
        _BankEarth ("BANK_EARTH", Color) = (0.76, 0.60, 0.30, 1)
        _BankMossA ("BANK_MOSS_A", Color) = (0.23, 0.42, 0.33, 1)
        _BankMossB ("BANK_MOSS_B", Color) = (0.56, 0.72, 0.41, 1)
        _MudW ("BANK_MUD_W: the wet mud ends this far past the shore, metres", Float) = 0.9
        _EarthW ("BANK_EARTH_W: the earth ends and the moss begins, metres", Float) = 1.7
        _Fray ("BANK_FRAY: how ragged the edges are, metres", Float) = 1.4
        _Block ("BANK_BLOCK: scale of the bites (per metre)", Float) = 0.55
        _MossScale ("BANK_MOSS_SCALE", Float) = 0.32
        _EarthPatch ("BANK_EARTH_PATCH: earth through the moss (down = more)", Range(0, 1)) = 0.72
        _Tongue ("BANK_TONGUE: moss over the mud to the water (down = more)", Range(0, 1)) = 0.5
        _UnderColour ("The bed under the water (the painted water's own colour)", Color) = (0.78, 0.93, 0.89, 1)
        _Unlit ("Unlit (the Blender river has no light steps)", Range(0, 1)) = 1
        _ScreenMatch ("Undo the Neutral tonemapper on the painted bank (0: PostFX switches it off on the river instead)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Sand, _Coral, _GrassLow, _StoneLight, _StoneDark, _Gap, _MossLight, _MossDark, _Earth, _Grass, _ShadeTint;
            float _WaterY, _MossAmount, _AirMax;
            float4 _BankMud, _BankEarth, _BankMossA, _BankMossB, _UnderColour;
            float _Painted, _MudW, _EarthW, _Fray, _Block, _MossScale, _EarthPatch, _Tongue, _Unlit, _ScreenMatch;
        CBUFFER_END
        float4 _LuluMist, _LuluAerial, _LuluAerialSun, _LuluSunDir, _LuluShadeColor;
        #include "LuluRiver.hlsl"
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
            #include "LuluRiverLight.hlsl"
            float4 _RiverUnderBed;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float fog : TEXCOORD2; float shore : TEXCOORD3; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                LRBankRollVertex(o.positionWS, o.normalWS, v.uv2.x);        // (§11.7) the banks' humps
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.shore = v.uv2.x;
                return o;
            }

            // the Blender river's bank (ground_material(), flat branch): `d` metres past the shore line
            float3 PaintedBank(float3 pos, float d)
            {
                float key = d + (LRnoise(pos * _Block, 3.0) - 0.5) * 2.0 * _Fray + (LRnoise(pos * _Block * 3.3, 2.0) - 0.5) * 2.0 * _Fray * 0.35;
                const float e = 0.012;      // the edges are hard in the Blender scene; a hair of softness keeps them from crawling
                float tongue = LRramp(LRnoise(pos * _Block * 0.7, 2.0), _Tongue - e, _Tongue + e);
                float wet = LRramp(key, _MudW + 0.03, _MudW - 0.03);
                float mud = wet * (1.0 - tongue);
                float earth = LRramp(key, _EarthW + 0.03, _EarthW - 0.03) * (1.0 - wet * tongue);
                float bare = LRramp(LRnoise(pos * _MossScale * 1.7, 2.0), _EarthPatch - e, _EarthPatch + e);
                float mossB = LRramp(LRnoise(pos * _MossScale, 2.0), 0.5 - e, 0.5 + e);
                float3 c = lerp(_BankMossA.rgb, _BankMossB.rgb, mossB);
                c = lerp(c, _BankEarth.rgb, max(earth, bare));
                return lerp(c, _BankMud.rgb, mud);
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

                // warm drifts on the bed: coral sand in broad patches, mostly in the shallows (the target's red-orange
                // ground under the blue and green)
                float coralN = noise2(w * 0.06 + 140.0) * 0.6 + noise2(w * 0.19 + 61.0) * 0.4;
                bed = lerp(bed, _Coral.rgb * (0.92 + 0.16 * steps3(noise2(w * 0.7 + 19.0), 0.4, 0.6)), smoothstep(0.52, 0.56, coralN) * smoothstep(-2.2, -0.5, h) * 0.7 * (1.0 - mossA));

                // ---- the shore (Roma's brief for scene 3, 2026-11-12: "岸边应当很自然的过渡，不要有明显的 trim 割裂，而是
                // 非常有层次感的过渡") ----
                // There is no bank colour that meets a bed colour. From the bed up to the grass the ground goes through
                // six layers, each laid over the one below with its own ragged, dragged edge, and each edge wanders
                // up and down the slope by more than the layer is deep: on a shelving shore the layers run into one
                // another over metres, tongues of each reaching into the next, above and below the waterline alike.
                // The water's surface is nowhere one of the edges.
                //   bed  →  pale shallows  →  wet margin  →  damp earth and moss  →  low yellow grass  →  grass
                float dab = noise2(w * 3.1 + 2.0) * 0.6 + noise2(w * 7.3 + 11.0) * 0.4;              // the brush's drag at an edge
                float hA = h + (noise2(w * 0.31 + 4.0) - 0.5) * 0.70 + (dab - 0.5) * 0.16;
                float hB = h + (noise2(w * 0.27 + 44.0) - 0.5) * 0.60 + (dab - 0.5) * 0.14;
                float hC = h + (noise2(w * 0.23 + 84.0) - 0.5) * 0.80 + (dab - 0.5) * 0.18;
                float hD = h + (noise2(w * 0.19 + 124.0) - 0.5) * 1.00 + (dab - 0.5) * 0.22;
                float hE = h + (noise2(w * 0.15 + 164.0) - 0.5) * 1.40 + (dab - 0.5) * 0.30;

                float3 grass = _Grass.rgb * (0.86 + 0.28 * steps3(noise2(w * 0.3 + 31.0) * 0.6 + noise2(w * 0.8) * 0.4, 0.42, 0.60));
                float3 lowGrass = _GrassLow.rgb * (0.90 + 0.22 * steps3(noise2(w * 0.45 + 51.0), 0.40, 0.62));
                float3 earth = _Earth.rgb * (0.82 + 0.34 * steps3(noise2(w * 0.5 + 77.0), 0.40, 0.62));
                float3 rock = stones(w, 0.55, 0.45) * 0.74;       // in the open sun the stone bank was the whitest thing in the frame
                // what this stretch of shore is made of: grass to the water, bare earth, or stone
                // (bare earth comes in blotches, not as one strip along the water: as a strip it was a trim again,
                // run riv2a)
                earthBank *= smoothstep(0.38, 0.62, noise2(w * 0.42 + 200.0) * 0.65 + noise2(w * 1.3 + 90.0) * 0.35);
                float3 pale = lerp(bed, _Sand.rgb * 1.06, 0.55);
                float3 wetCol = lerp(lerp(_MossDark.rgb * 1.1, _Earth.rgb * 0.62, earthBank), _Gap.rgb * 1.5, stoneBank);
                float3 damp = lerp(lerp(_MossLight.rgb, earth, earthBank), rock, stoneBank);
                // moss in blotches on the damp ground, whatever it is
                damp = lerp(damp, _MossLight.rgb * 0.9, smoothstep(0.56, 0.58, noise2(w * 0.8 + 70.0)) * 0.8);

                float3 albedo = bed;
                albedo = lerp(albedo, pale, smoothstep(-0.55, -0.40, hA) * 0.8);
                albedo = lerp(albedo, wetCol, smoothstep(-0.20, -0.02, hB) * 0.8);
                albedo = lerp(albedo, damp, smoothstep(0.04, 0.26, hC));
                albedo = lerp(albedo, lowGrass, smoothstep(0.36, 0.62, hD - stoneBank * 0.5));
                albedo = lerp(albedo, grass, smoothstep(1.00, 1.25, hE - stoneBank * 0.6));
                // flecks of the layer above lie on the layer below: pebbles on the wet margin, tufts on the earth
                float fleck = step(0.70, hash21(floor(w * 2.6))) * (1.0 - smoothstep(0.18, 0.22, length(frac(w * 2.6) - 0.5)));
                albedo = lerp(albedo, lerp(_StoneLight.rgb, _StoneDark.rgb, hash21(floor(w * 2.6) + 7.0)) * 0.9, fleck * smoothstep(-0.5, -0.2, hA) * (1.0 - smoothstep(0.2, 0.5, hC)) * 0.8);
                albedo = lerp(albedo, lowGrass * 1.08, fleck * smoothstep(0.15, 0.3, hC) * (1.0 - smoothstep(0.5, 0.7, hD)) * 0.7);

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

                if (_Painted > 0.001)
                {
                    // the Blender bank; under the water the bed takes the water's own colour (h below the surface)
                    float3 bank = PaintedBank(i.positionWS, i.shore);
                    bank = lerp(bank, lerp(_UnderColour.rgb, _RiverUnderBed.rgb, _RiverUnder), LRramp(h, -0.02, -0.18));   // (§11.13: from under the water, the bed's own colour)
                    float3 painted = lerp(bank * max(lightCol, shade) * lerp(1.0, lit, 0.5), bank, _Unlit);
                    // the dark under the leaves above (§9, DARK_GROUND)
                    float darkG = LRDarkAmount(i.positionWS, _LuluDarkD.x, false, false);
                    painted = LRDark(painted, darkG, _LuluDarkColour.rgb, false);
                    // (§11) the real light: the painted bank is the albedo of a diffuse ground (cycles_kit.solid())
                    if (_LuluRiverLit > 0.001)
                    {
                        float3 real = LRSolid(bank * _RiverSolidA.x, n, i.positionWS, _RiverOwn.w);
                        real = LRDark(real, darkG, _LuluDarkColour.rgb, false);
                        painted = lerp(painted, real, _LuluRiverLit);
                    }
                    col = lerp(col, painted, _Painted);
                }

                float3 toSurface = i.positionWS - _WorldSpaceCameraPos;
                float dist = length(toSurface);
                float amount = min(1.0 - exp(-max(dist - _LuluMist.w, 0.0) * _LuluAerial.a), _AirMax);
                float towardsSun = saturate(dot(toSurface / max(dist, 1e-4), normalize(_LuluSunDir.xyz)));
                float3 air = lerp(_LuluAerial.rgb, _LuluAerialSun.rgb, pow(towardsSun, 5.0) * _LuluAerialSun.a);
                float3 preAir = col;
                col = lerp(col, air, amount);
                col = lerp(col, LRDepth(col, dist), _Painted);
                col = lerp(col, LRNeutralInverse(col), _ScreenMatch * _Painted);
                // (§11) real light: the Blender stream's air instead (LRFinish's rule)
                if (_LuluRiverLit > 0.001 && _Painted > 0.001)
                {
                    float3 r = lerp(preAir, air, amount * _RiverAirB.x);
                    r = LRAir(LRDepth(r, dist), i.positionWS, 1.0);
                    col = lerp(col, r, _LuluRiverLit * _Painted);
                }
                col = LRUnderBed(col, i.positionWS);    // (§11.13; §11.15: whatever _Painted is, or the unpainted ground stayed bare under the water)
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                LRBankRollVertex(ws, nws, v.uv2.x);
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                LRBankRollVertex(ws, nws, v.uv2.x);
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
