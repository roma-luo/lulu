// Flat paint for the river's small things: stems, the generated lotus heads (flower, bud, seed head), grass, fish
// (Docs/RIVER_PORT_PLAN.md). Unlit, like everything in the Blender river (scene_layers.py: LIGHT_LO = LIGHT_HI = 1).
//   · colour = the vertex colour (as on screen) x _BaseColor, or one of up to four flat tones picked per instance;
//   · _Remap: the vertex colour is one of three key colours the asset was painted with (the flower's inner face,
//     outer face, heart: prep_lotus_flower.py), each replaced by the colour the Blender scene uses for it (LOOK block
//     FLOWER_*), the inner face going to _TipColour towards the petal tips (FLOWER_TIP_OUTER). Root-to-tip is the
//     distance from the head's origin / _TipLen (the asset's own Tip layer does not reach Unity: its FBX importer
//     reads only the first colour layer);
//   · _Bow: a stem. The mesh is a straight unit tube (plant_lotus_stem, UV0.y = 0 at the foot .. 1 at the top); here
//     it is bent into the Blender stem's S, one long bow and a smaller one against it (scene_layers.stem()), sized by
//     the instance's length so the thin x/z scale does not squash it; its foot and top do not move;
//   · _Toward: pulled towards a colour (fish under the water's surface).
// Instanced (RiverLife, Thicket): the materials in Resources/Materials/River have instancing on.
Shader "Lulu/Flat"
{
    Properties
    {
        _BaseColor ("Colour (multiplies the vertex colour)", Color) = (1, 1, 1, 1)
        _VColour ("How much of the vertex colour is used (0 = white)", Range(0, 1)) = 1
        _ToneCount ("Per-instance tones used (0 = none, 1..4)", Range(0, 4)) = 0
        _Tone0 ("Tone 0", Color) = (0.57, 0.68, 0.31, 1)
        _Tone1 ("Tone 1", Color) = (0.15, 0.37, 0.27, 1)
        _Tone2 ("Tone 2", Color) = (0.10, 0.30, 0.22, 1)
        _Tone3 ("Tone 3", Color) = (0.62, 0.72, 0.34, 1)
        [Toggle] _Remap ("Replace the three key colours", Float) = 0
        _KeyA ("Key A (the asset's colour)", Color) = (1.0, 0.95, 0.82, 1)
        _KeyB ("Key B", Color) = (0.96, 0.60, 0.48, 1)
        _KeyC ("Key C", Color) = (0.98, 0.84, 0.36, 1)
        _OutA ("A becomes", Color) = (1.0, 0.95, 0.82, 1)
        _OutB ("B becomes", Color) = (0.98, 0.70, 0.58, 1)
        _OutC ("C becomes", Color) = (0.98, 0.84, 0.36, 1)
        _TipColour ("A goes to this towards the tips", Color) = (0.98, 0.70, 0.58, 1)
        _TipAmount ("How far (FLOWER_TIP_OUTER)", Range(0, 1)) = 0.5
        _TipFrom ("Root-to-tip where it starts", Range(0, 1)) = 0.35
        _TipTo ("Root-to-tip where it is full", Range(0, 1.5)) = 1
        _TipLen ("Distance from the origin that counts as the tip (object units)", Float) = 0.6
        _Bow ("Stem: the long bow, x its length (0 = straight)", Range(0, 0.3)) = 0
        _Bow2 ("Stem: the small bow against it", Range(0, 0.2)) = 0
        _Toward ("Pulled towards this colour", Color) = (0.78, 0.93, 0.89, 1)
        _TowardAmount ("How far", Range(0, 1)) = 0
        _DarkK ("Share of the dark under the leaves above (DARK_MAT; 0 = none)", Range(0, 1)) = 0
        [Toggle] _DarkStem ("A stem: an ochre one becomes a lit yellow-green line in the dark (DARK_STEM_LIT)", Float) = 0
        _AirMax ("The most the air can take of it", Range(0, 1)) = 1
        _NearFade ("Dissolves nearer than x metres to the eye, solid beyond y (0, 0 = never)", Vector) = (0.8, 2.2, 0, 0)
        _ScreenMatch ("Undo the Neutral tonemapper here (0: PostFX switches it off on the river instead)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        _ClipUnder ("(§11.28) Camera under the water: nothing of this below the water's top is drawn (the bank cattails' sunlit feet)", Float) = 0
        _LitKind ("Real light (§11): 0 = stays flat (the fish), 1 = a thin stem / blade (stem numbers), 2 = a petal (flower numbers), 3 = solid (the seed heads)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Tone0, _Tone1, _Tone2, _Tone3, _KeyA, _KeyB, _KeyC, _OutA, _OutB, _OutC, _TipColour, _Toward, _NearFade;
            float _VColour, _ToneCount, _Remap, _TipAmount, _TipFrom, _TipTo, _TipLen, _Bow, _Bow2, _TowardAmount, _AirMax, _ScreenMatch, _Cull;
            float _DarkK, _DarkStem, _LitKind, _ClipUnder;
        CBUFFER_END
        float4 _LuluMist, _LuluAerial, _LuluAerialSun, _LuluSunDir;
        #include "LuluRiver.hlsl"

        // the stem's S, in world space, from the instance's own axes (shared by every pass so shadows and depth match)
        float3 BendStem(float3 positionWS, float t)
        {
            if (_Bow <= 0.0 && _Bow2 <= 0.0) return positionWS;
            float3x3 m = (float3x3)UNITY_MATRIX_M;
            float3 ax = normalize(float3(m[0][0], m[1][0], m[2][0]));
            float3 az = normalize(float3(m[0][2], m[1][2], m[2][2]));
            float len = length(float3(m[0][1], m[1][1], m[2][1]));
            float3 origin = TransformObjectToWorld(float3(0, 0, 0));
            float a1 = LRhash3(origin, 11u) * 6.2831853, a2 = LRhash3(origin, 12u) * 6.2831853;
            float k1 = (0.35 + 0.65 * LRhash3(origin, 13u)) * _Bow, k2 = (0.35 + 0.65 * LRhash3(origin, 14u)) * _Bow2;
            t = saturate(t);
            return positionWS + (ax * cos(a1) + az * sin(a1)) * (k1 * len * sin(PI * t))
                              + (ax * cos(a2) + az * sin(a2)) * (k2 * len * sin(2.0 * PI * t));
        }

        // (Sound Garden, fluid: GrooveFluid.cs) a flower's or a bud's petals (_LitKind 2, no _Bow) woken by the frog
        // (plants.slot) open and close slowly like a jellyfish: the further from the head's axis and the higher, the more and
        // the later. _LuluGroovePetalA: x opening (share of the head's radius), y lag (cycles, base -> tip), z phase (cycles,
        // CPU), w slot; _LuluGroovePetalB: xyz the head's axis in its mesh's own space, w its radius there (RiverLife sets it)
        float4 _LuluGroovePetalA, _LuluGroovePetalB;
        float3 GroovePetal(float3 positionWS)
        {
            if (_LuluGrooveFluid < 0.5 || _LuluGroovePetalA.x == 0.0 || _Bow > 0.0 || _Bow2 > 0.0 || _LitKind < 1.5 || _LitKind > 2.5) return positionWS;
            float3 o = TransformObjectToWorld(float3(0, 0, 0));
            float aw = LGAwake(LGSlot(_LuluGroovePetalA.w), o);
            if (aw <= 0.0) return positionWS;
            float3 axW = mul((float3x3)UNITY_MATRIX_M, _LuluGroovePetalB.xyz);
            float sc = max(length(axW), 1e-5);
            axW /= sc;
            float R = max(_LuluGroovePetalB.w * sc, 1e-3);
            float3 rel = positionWS - o;
            float h = dot(rel, axW);
            float3 pl = rel - axW * h;
            float pr = length(pl);
            if (pr < 1e-5) return positionWS;
            float rn = saturate(pr / R), hn = saturate(h / R);
            float b = LGBreath(_LuluGroovePetalA.z + LGFieldPhase(o.xz) - _LuluGroovePetalA.y * 0.5 * (rn + hn));
            float d = _LuluGroovePetalA.x * aw * R * rn * (0.35 + 0.65 * hn) * b;
            return positionWS + pl / pr * d;
        }

        // (§11.28) under the water (RiverLight: _RiverStemNear z 1 only while the camera is under): a stem whose nearest point (its
        // straight line, less half its bow) is nearer the lens than y metres thins to its axis, WHOLE, gone by x metres; so a stem
        // brushing the free camera goes away as one thing, never as two pieces with a hole where it is nearest. Stems only (_Bow)
        float4 _RiverStemNear;
        float3 StemNearThin(float3 positionWS, float3 positionOS)
        {
            if (_RiverStemNear.z < 0.5 || (_Bow <= 0.0 && _Bow2 <= 0.0)) return positionWS;
            float3 o = TransformObjectToWorld(float3(0, 0, 0));
            float3 ab = TransformObjectToWorld(float3(0, 1, 0)) - o;
            float L2 = max(dot(ab, ab), 1e-6);
            float u = saturate(dot(_WorldSpaceCameraPos - o, ab) / L2);
            float d = distance(_WorldSpaceCameraPos, o + ab * u) - (_Bow + _Bow2) * sqrt(L2) * 0.5;
            float k = smoothstep(_RiverStemNear.x, max(_RiverStemNear.y, _RiverStemNear.x + 1e-3), d);
            float3 axis = TransformObjectToWorld(float3(0, positionOS.y, 0));
            return axis + (positionWS - axis) * k;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile_local _ _NEARFADE_ON
            // (the real light, §11: the sun's cast shadows; the flat paint ignores them)
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "LuluRiverLight.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 color : COLOR; float tip : TEXCOORD1;
                nointerpolation float tone : TEXCOORD2; float fog : TEXCOORD3; float3 normalWS : TEXCOORD4; nointerpolation float3 upWS : TEXCOORD5;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 wsRaw = GroovePetal(TransformObjectToWorld(v.positionOS.xyz));
                #if defined(_NEARFADE_ON)
                {
                    // (§11.7) the real light: a stem thins to its axis near the eye, a head shrinks about its origin
                    if (_Bow > 0.0 || _Bow2 > 0.0)
                    {
                        float3 axis = TransformObjectToWorld(float3(0, v.positionOS.y, 0));
                        wsRaw = axis + (wsRaw - axis) * LRNearScale(distance(axis, _WorldSpaceCameraPos), axis);
                    }
                    else
                    {
                        float3 org = TransformObjectToWorld(float3(0, 0, 0));
                        float3x3 mm = (float3x3)UNITY_MATRIX_M;
                        float rad = length(float3(mm[0][0], mm[1][0], mm[2][0])) * 0.5;
                        wsRaw = org + (wsRaw - org) * LRNearScale(max(distance(org, _WorldSpaceCameraPos) - rad, 0.0), org);
                    }
                }
                #endif
                wsRaw = StemNearThin(wsRaw, v.positionOS.xyz);
                o.positionWS = BendStem(wsRaw, v.uv.y);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = v.color;
                o.tip = length(v.positionOS.xyz) / max(_TipLen, 1e-3);
                o.tone = LRhash3(TransformObjectToWorld(float3(0, 0, 0)), 21u);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.upWS = normalize(mul((float3x3)UNITY_MATRIX_M, float3(0, 1, 0)));
                return o;
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                // (§11.28) the bank cattails' feet stand 0.35 m in the water in their sunlit ochre: from under it, a yellow curl floating
                // by the bank (the "C" in the look-up pictures). Under the water only their part over the top is drawn
                if (_ClipUnder > 0.5 && _RiverUnder > 0.5 && i.positionWS.y < _RiverUnderA.w - 0.01) clip(-1);
                #if defined(_NEARFADE_ON)
                    if (LRNearDissolve()) LRNearFade(i.positionWS, i.positionCS, _NearFade.x, _NearFade.y);
                #endif
                float3 vc = SRGBToLinear(i.color.rgb);
                float3 col;
                if (_Remap > 0.5)
                {
                    float dA = distance(vc, _KeyA.rgb), dB = distance(vc, _KeyB.rgb), dC = distance(vc, _KeyC.rgb);
                    float3 a = lerp(_OutA.rgb, _TipColour.rgb, _TipAmount * LRramp(i.tip, _TipFrom, _TipTo));
                    col = dA <= dB && dA <= dC ? a : (dB <= dC ? _OutB.rgb : _OutC.rgb);
                    // (§11, 2nd pass) in real light the petals' three key colours blend by how near each is (softness
                    // _RiverFlowerKeySoft.x, in colour distance), not nearest-wins: the hard cream / coral blocks across a petal
                    // melt into a gradient (the asset's root-to-tip layer does not reach Unity)
                    float ks = _RiverFlowerKeySoft.x * _LuluRiverLit * step(1.5, _LitKind) * step(_LitKind, 2.5);
                    if (ks > 1e-3)
                    {
                        float3 w = exp(-float3(dA, dB, dC) * float3(dA, dB, dC) / (ks * ks));
                        col = lerp(col, (a * w.x + _OutB.rgb * w.y + _OutC.rgb * w.z) / max(w.x + w.y + w.z, 1e-4), saturate(_LuluRiverLit));
                    }
                    col *= _BaseColor.rgb;
                }
                else
                {
                    col = lerp(float3(1, 1, 1), vc, _VColour) * _BaseColor.rgb;
                    if (_ToneCount >= 1.0)
                    {
                        int n = (int)round(_ToneCount);
                        int ti = min((int)floor(i.tone * n), n - 1);
                        float3 tone = ti == 0 ? _Tone0.rgb : ti == 1 ? _Tone1.rgb : ti == 2 ? _Tone2.rgb : _Tone3.rgb;
                        col *= tone;
                    }
                }
                col = lerp(col, _Toward.rgb, _TowardAmount);
                float3 albedo = col;
                float darkK = LRDarkAmount(i.positionWS, _DarkK, false, false);
                col = LRDark(col, darkK, _LuluDarkColour.rgb, _DarkStem > 0.5);
                // (§11) the real light: the colour above is the albedo; stems and blades and petals are thin sheets
                // (cycles_kit.thin()), the seed heads solid; the fish (_LitKind 0) stay as they are
                if (_LuluRiverLit > 0.001 && _LitKind > 0.5)
                {
                    float3 n = LRSheetNormal(i.normalWS, i.positionWS, i.upWS, _LitKind > 1.5 && _LitKind < 2.5 ? _RiverFlatten.y : 0.0);
                    float3 lit;
                    if (_LitKind > 2.5) lit = LRSolid(albedo * _RiverSolidA.y, n, i.positionWS, _RiverOwn.w);
                    else if (_LitKind > 1.5) lit = LRThinSoft(albedo, i.normalWS, i.positionWS, _RiverFlowerA, _RiverFlowerTint.rgb, _RiverFlowerPassTint.rgb, 0.0, _RiverOwn.z, _RiverWrap.z, _RiverFaceSoft.z, i.upWS, _RiverFlatten.y);
                    else lit = LRThinSoft(albedo, i.normalWS, i.positionWS, _RiverStemA, _RiverLeafTint.rgb, _RiverLeafPassTint.rgb, 0.0, _RiverOwn.y, _RiverWrap.y, _RiverFaceSoft.y, i.upWS, 0.0);
                    lit = LRDark(lit, darkK, _LuluDarkColour.rgb, _DarkStem > 0.5);
                    col = lerp(col, lit, _LuluRiverLit);
                }
                // (§11.15) seen from under the water, a stem or reed standing up out of it is against the bright top: a dark
                // shape, not its sunlit colour (it showed as a white needle through the top)
                if (_RiverUnder > 0.001 && i.positionWS.y > _RiverUnderA.w - 0.05)
                    col = lerp(col, col * _RiverUnderG.x, _RiverUnder);
                col = LRFinish(col, i.positionWS, _AirMax, _ScreenMatch);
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = BendStem(StemNearThin(GroovePetal(TransformObjectToWorld(v.positionOS.xyz)), v.positionOS.xyz), v.uv.y);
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(BendStem(StemNearThin(GroovePetal(TransformObjectToWorld(v.positionOS.xyz)), v.positionOS.xyz), v.uv.y));
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
