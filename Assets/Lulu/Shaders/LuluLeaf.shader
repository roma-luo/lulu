// A lotus leaf in flat paint: the Blender river's leaf_material() (flat branch) and wash(), ported
// (Tools/blender/river/scene_layers.py, LOOK block; Docs/RIVER_PORT_PLAN.md; Docs/art/PAINTERLY_RECIPE.md §7).
// Unlit: in the Blender scene the light is cut to one step (LIGHT_LO = LIGHT_HI = 1), so a leaf's colour on screen is
// the colour worked out here, then the air. Property names follow the LOOK block (LEAF_* -> grade, WASH_* -> wash,
// RIM_* -> pale rim); every colour is written as on screen (sRGB) and Unity hands it to the shader in linear.
//
// The mesh is one of the exported leaves (Tools/blender/river/export_river_assets.py): radius 1, its navel at the
// origin, its upper face +Y, UV0.y = navel (0) to rim (1). The angle round the navel is worked out from the object-
// space position, so the veins, fans and the main deep fan all share one convention.
// Per-leaf numbers (which own tone, the hashes h1..h3, where the main fan points) come from the instance's own matrix,
// worked out in the vertex stage and passed flat (nointerpolation): constant over a leaf, never through an
// interpolator, so none of the wood grain PROGRESS warns of.
// Drawn instanced (RiverLife, Graphics.RenderMeshInstanced): the materials in Resources/Materials/River have
// instancing on so the instanced variant is kept in a build (CLAUDE.md §4).
// (2026-11-22, §11 of the plan) The real light: while the global _LuluRiverLit is up (RiverLight), the colour above is
// taken as the albedo and lit as a thin sheet (LuluRiverLight.hlsl LRThin: diffuse + light through, the sun's cast
// shadows, the sky), then the Blender stream's air. At 0 everything is exactly the flat paint described above.
Shader "Lulu/Leaf"
{
    Properties
    {
        [Header(Own tone FLAT_TONES)]
        _Own0 ("Own tone 0", Color) = (0.27, 0.76, 0.56, 1)
        _Own1 ("Own tone 1", Color) = (0.21, 0.65, 0.54, 1)
        _Own2 ("Own tone 2", Color) = (0.30, 0.78, 0.50, 1)
        _Own3 ("Own tone 3", Color) = (0.24, 0.70, 0.58, 1)
        _OwnCount ("How many of them are used (1..4)", Range(1, 4)) = 4

        [Header(The grade deep to own to light LEAF)]
        _Grade ("LEAF_GRAD: how far the deep and light colours are reached (0 = one flat tone)", Range(0, 1)) = 0.9
        _Deep ("Deep colour round the navel (LEAF_TONES[0])", Color) = (0.14, 0.58, 0.48, 1)
        _Light ("Light colour at the rim and the light side (LEAF_TONES[1])", Color) = (0.46, 0.85, 0.44, 1)
        _Soft ("LEAF_SOFT: softness of the two edges", Range(0.001, 0.4)) = 0.11
        _Radial ("LEAF_RADIAL: weight of navel-to-rim", Range(0, 2)) = 1
        _Side ("LEAF_SIDE: weight of the side towards _LightDir", Range(0, 2)) = 0.55
        _SideVary ("LEAF_SIDE_VARY: how much that weight varies leaf to leaf", Range(0, 1)) = 0.7
        _LightDir ("LEAF_LIGHT_DIR (world, Unity axes: y up, z downstream)", Vector) = (-0.18, 0.9, 0.86, 0)
        _DirJitter ("LEAF_DIR_JITTER: each leaf's direction turned this much", Range(0, 1.5)) = 0.6
        _Noise ("LEAF_NOISE: weight of the lumpy noise", Range(0, 1)) = 0.33
        _NoiseScale ("LEAF_NOISE_SCALE: lumps per leaf radius", Float) = 1.6
        _Shift ("LEAF_SHIFT: per-leaf shift of the whole field", Range(0, 1)) = 0.3
        _DarkAt ("LEAF_DARK_AT", Range(-1, 2)) = 0.35
        _LightAt ("LEAF_LIGHT_AT", Range(-1, 2)) = 0.85

        [Header(The wash WASH)]
        _Wash ("WASH x WASH_LAYER: opacity of the patches (0 = off)", Range(0, 1)) = 0.9
        _Replace ("WASH_REPLACE x WASH_LAYER: the grade turned down under the patches", Range(0, 1)) = 0.2
        _Warp ("WASH_WARP: domain warp, in leaf radii", Range(0, 0.6)) = 0.18
        _WarpScale ("WASH_WARP_SCALE", Float) = 1.5
        _Hard ("WASH_HARD: the clear edge", Range(0.002, 0.3)) = 0.05
        _Bleed ("WASH_BLEED: the bled edge", Range(0.01, 1)) = 0.75
        _Fans ("WASH_FANS: slices round a leaf (this .. +3)", Float) = 7
        _FanFill ("WASH_FAN_FILL: share of slices painted", Range(0, 1)) = 0.35
        _FanReach ("WASH_FAN_REACH (x = from, y = to)", Vector) = (0.55, 1.0, 0, 0)
        _Ring ("WASH_RING: share of leaves with a ring round the navel", Range(0, 1)) = 0.8
        _RingR ("WASH_RING_R", Range(0, 1)) = 0.42
        _Stroke ("WASH_STROKE: share of leaves with a wide stroke", Range(0, 1)) = 0.6
        _StrokeW ("WASH_STROKE_W", Range(0, 1.5)) = 0.55
        _Ragged ("WASH_RAGGED", Range(0, 1)) = 0.5
        _Hue ("WASH_HUE: hue jitter of each patch", Range(0, 0.1)) = 0.02
        _HueGreen ("WASH_HUE_GREEN: the jitter only towards green", Range(0, 1)) = 1
        _Warm ("WASH_WARM: the warm ochre of a few strokes", Color) = (0.76, 0.64, 0.28, 1)
        _WarmShare ("WASH_WARM_SHARE", Range(0, 1)) = 0.07
        _PalCount ("Palette size (2..6)", Range(2, 6)) = 5
        _Pal0 ("Palette 0 (deepest; already pulled to WASH_DEEP_TEAL)", Color) = (0.12, 0.56, 0.55, 1)
        _Pal1 ("Palette 1", Color) = (0.18, 0.63, 0.56, 1)
        _Pal2 ("Palette 2", Color) = (0.24, 0.77, 0.58, 1)
        _Pal3 ("Palette 3", Color) = (0.36, 0.79, 0.47, 1)
        _Pal4 ("Palette 4", Color) = (0.52, 0.86, 0.38, 1)
        _Pal5 ("Palette 5", Color) = (0.52, 0.86, 0.38, 1)

        [Header(The main deep fan WASH_MAIN)]
        _Main ("WASH_MAIN (0 = none on this layer)", Range(0, 1)) = 0.9
        _MainShare ("WASH_MAIN_SHARE", Range(0, 1)) = 0.85
        _MainDir ("WASH_MAIN_DIR (world, Unity axes)", Vector) = (0, 1, 0.4, 0)
        _MainTurn ("WASH_MAIN_TURN, turns", Range(0, 0.3)) = 0.08
        _MainW ("WASH_MAIN_W, half width in turns", Range(0.02, 0.4)) = 0.13
        _MainHard ("WASH_MAIN_HARD", Range(0.002, 0.3)) = 0.04
        _MainBleed ("WASH_MAIN_BLEED", Range(0.01, 1)) = 0.7
        _MainReach ("WASH_MAIN_REACH", Range(0, 1.5)) = 0.75
        _MainFade ("WASH_MAIN_FADE", Range(0, 1)) = 0.3
        _MainDim ("WASH_MAIN_DIM: the other patches weaker on such a leaf", Range(0, 1)) = 0.45

        [Header(Inside the leaf)]
        _Texture ("WASH_TEXTURE x WASH_LAYER: the paint's unevenness", Range(0, 0.2)) = 0.05
        _TextureScale ("WASH_TEXTURE_SCALE (x round, y along the radius)", Vector) = (5, 1.2, 0, 0)
        _Vein ("Vein contrast (the layer's vein x VEIN)", Range(0, 1)) = 0.18
        _VeinFine ("VEIN_FINE", Range(0, 1)) = 0.2
        _UnderVein ("How dark the veins go on the underside", Range(0, 1)) = 0.21
        _Navel ("LEAF_NAVEL: <0 a dark dot, >0 a pale one", Range(-1, 1)) = -0.5
        _RimThin ("LEAF_RIM: the thin pale rim all round", Range(0, 1)) = 0.25

        [Header(The pale rim on the light side RIM_LIGHT and RIM_LAYERS)]
        _RimLight ("Strength (RIM_LIGHT x WASH_LAYER x the layer's strength, at most 1)", Range(0, 1)) = 0.6
        _RimW ("Width (RIM_LIGHT_W x the layer's width)", Range(0, 0.5)) = 0.105
        _RimFrom ("RIM_LAYERED_FROM: how far round the rim it reaches", Range(-1.5, 1)) = -0.3
        _RimGaps ("RIM_LAYERED_GAPS", Range(0, 1)) = 0.2
        _RimColour ("The layer's rim colour", Color) = (0.62, 0.92, 0.52, 1)
        _RimUnder ("RIM_UNDER: on the underside too", Range(0, 1)) = 0.8

        [Header(The darks under the leaves DARK_LAYER)]
        _DarkK ("This layer's share of the dark under the leaves above (DARK_LAYER; 0 = none)", Range(0, 1)) = 0
        [Toggle] _DarkLow ("Only the low leaves count, at any height (the pads)", Float) = 0
        [Toggle] _DarkReach ("Only a leaf close over it darkens it, unless it is low (DARK_REACH, DARK_LOW_Z)", Float) = 1

        [Header(Finish)]
        _AirMax ("The most the air can take of it", Range(0, 1)) = 1
        _NearFade ("Dissolves nearer than x metres to the eye, solid beyond y (only with the _NEARFADE_ON keyword: RiverLife's near copies)", Vector) = (0.8, 2.2, 0, 0)
        _Sway ("How far the leaf breathes, degrees (0 = still: the pads)", Float) = 1.5
        _ScreenMatch ("Undo the Neutral tonemapper here (0: PostFX switches it off on the river instead)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Own0, _Own1, _Own2, _Own3, _Deep, _Light, _LightDir, _Warm;
            float4 _Pal0, _Pal1, _Pal2, _Pal3, _Pal4, _Pal5, _FanReach, _MainDir, _TextureScale, _RimColour, _NearFade;
            float _OwnCount, _Grade, _Soft, _Radial, _Side, _SideVary, _DirJitter, _Noise, _NoiseScale, _Shift, _DarkAt, _LightAt;
            float _Wash, _Replace, _Warp, _WarpScale, _Hard, _Bleed, _Fans, _FanFill, _Ring, _RingR, _Stroke, _StrokeW, _Ragged;
            float _Hue, _HueGreen, _WarmShare, _PalCount;
            float _Main, _MainShare, _MainTurn, _MainW, _MainHard, _MainBleed, _MainReach, _MainFade, _MainDim;
            float _Texture, _Vein, _VeinFine, _UnderVein, _Navel, _RimThin;
            float _RimLight, _RimW, _RimFrom, _RimGaps, _RimUnder, _AirMax, _ScreenMatch, _Cull, _Sway;
            float _DarkK, _DarkLow, _DarkReach;
        CBUFFER_END
        float4 _LuluMist, _LuluAerial, _LuluAerialSun, _LuluSunDir;
        float _LuluReflPass;        // 1 while the river's reflection camera renders (RiverReflection): the cheap leaf
        float _LuluLeafCheapFrom;   // metres from the eye beyond which the leaf takes its cheap path (0 = never; RiverLife sets it)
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
            #include "LuluRiver.hlsl"
            #include "LuluRiverLight.hlsl"

            #define TAU 6.2831853

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                nointerpolation float4 leafA : TEXCOORD3;    // xyz origin (the navel, world), w radius
                nointerpolation float4 leafB : TEXCOORD4;    // h1, h2, h3, which own tone (0..1)
                nointerpolation float leafC : TEXCOORD5;     // where the main fan points, in turns round the leaf
                float fog : TEXCOORD6;
                float3 normalWS : TEXCOORD7;                 // (real light) the upper face's normal
                nointerpolation float3 leafUp : TEXCOORD8;   // (real light) the leaf's own up (its mean normal)
                nointerpolation float grooveGlow : TEXCOORD9; // (Sound Garden, fluid) the wake's crest passing: a faint lift (0 = none)
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                o.positionWS = LRSway(TransformObjectToWorld(v.positionOS.xyz), origin, _Sway);
                #if defined(_NEARFADE_ON)
                {
                    // (§11.7) the real light's near leaves shrink about the navel instead of dissolving
                    float3x3 mm = (float3x3)UNITY_MATRIX_M;
                    float rad = length(float3(mm[0][0], mm[1][0], mm[2][0]));
                    float sk = LRNearScale(max(distance(origin, _WorldSpaceCameraPos) - rad * _RiverNearB.z, 0.0), origin);
                    o.positionWS = origin + (o.positionWS - origin) * sk;
                }
                #endif
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = v.positionOS.xyz;
                o.uv = v.uv;
                float3x3 m = (float3x3)UNITY_MATRIX_M;
                float radius = max(length(float3(m[0][0], m[1][0], m[2][0])), 1e-3);
                float h1 = LRhash3(origin, 1u), h2 = LRhash3(origin, 2u);
                o.leafA = float4(origin, radius);
                o.leafB = float4(h1, h2, frac(h1 * 7.13 + h2 * 3.71), LRhash3(origin, 3u));
                // the main fan's direction in the leaf's own frame (rotation x uniform scale: the transpose undoes it)
                float3 ld = mul(normalize(_MainDir.xyz), m) / radius;
                o.leafC = frac(atan2(ld.z, ld.x) / TAU);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.leafUp = normalize(mul((float3x3)UNITY_MATRIX_M, float3(0, 1, 0)));
                o.grooveGlow = LRLeafGlow(origin);
                return o;
            }

            float Veins(float u, float count, float width) { return LRramp(abs(frac(u * count) - 0.5), 0.0, width, 1.0, 0.0); }

            float3 Pal(float key)
            {
                int m = (int)round(_PalCount);
                int i = min((int)floor(saturate(key) * m), m - 1);
                return i == 0 ? _Pal0.rgb : i == 1 ? _Pal1.rgb : i == 2 ? _Pal2.rgb : i == 3 ? _Pal3.rgb : i == 4 ? _Pal4.rgb : _Pal5.rgb;
            }

            // a palette colour by a key, its hue nudged by another hash of the key (scene_layers.wash().lookup)
            float3 Lookup(float key)
            {
                float hk = LRhsh(key, 3.1);
                float j = (hk - 0.5) * (1.0 - _HueGreen) - hk * _HueGreen;
                return LRhueShift(Pal(key), j * 2.0 * _Hue);
            }

            float Edge(float tt) { return LRramp(tt, 0.0, max(0.002, _Hard)) * LRramp(tt, 1.0, 1.0 - max(0.01, _Bleed)); }

            float3 Wash(float3 own, float px, float py, float h1, float h2, float h3, float phi)
            {
                float k = _Wash;
                float s = _WarpScale;
                float3 off = float3(h1 * 31.0, h2 * 17.0, h3 * 5.0);
                float qx = px + (LRnoise(float3(px * s, py * s, 0.0) + off, 1.0) - 0.5) * 2.0 * _Warp;
                float qy = py + (LRnoise(float3(px * s + 5.2, py * s + 1.3, 0.0) + off, 1.0) - 0.5) * 2.0 * _Warp;
                float rw = sqrt(qx * qx + qy * qy);
                float aw = frac(atan2(qy, qx) / TAU + h1);
                float flip = h3 > 0.5 ? 1.0 : 0.0;
                #define ORIENT(tt) ((tt) * (1.0 - flip * 2.0) + flip)
                float3 colour = own;
                float mainOn = (_Main > 0.0 && LRhsh(h2, 11.3) < _MainShare) ? 1.0 : 0.0;
                k *= 1.0 - mainOn * _MainDim;
                // the ring round the navel: clear on one side of the leaf, bled out on the other
                float ringOn = LRhsh(h2, 7.7) < _Ring ? 1.0 : 0.0;
                float rRing = _RingR * (0.7 + h2 * 0.6);
                float lean = 0.5 + 0.5 * cos((aw - h3) * TAU);
                float bleedW = rRing * _Bleed * 1.4 * (0.1 + lean * 0.9);
                float ringM = LRramp((rw - rRing) / max(bleedW, 0.005), 1.0, 0.0);
                colour = lerp(colour, Lookup(LRhsh(h1, 2.3) * 0.38), ringM * ringOn * k);
                // the fans: slices between veins, some painted, each from a clear edge to a bled one
                float nf = floor(_Fans + h2 * 3.999);
                float sx = aw * nf;
                float idx = floor(sx);
                float hs1 = LRhsh(idx + h1 * 101.0, 0.7), hs2 = LRhsh(idx + h2 * 57.0, 4.1);
                float fanOn = hs1 < _FanFill ? 1.0 : 0.0;
                float reach = _FanReach.x + hs2 * (_FanReach.y - _FanReach.x);
                float radial = LRramp(rw, 0.04, 0.16) * LRramp(rw - reach, _Bleed * 0.35, -0.02);
                float fanM = Edge(ORIENT(frac(sx))) * radial * fanOn;
                colour = lerp(colour, Lookup(LRramp(hs2, 0.2, 0.8)), fanM * k);
                // the wide stroke across: ragged sides (a noise along the stroke only), clear on one side
                float strokeOn = LRhsh(h3, 5.3) < _Stroke ? 1.0 : 0.0;
                float th = h2 * PI, ct = cos(th), st = sin(th);
                float across = qx * ct + qy * st, along = qy * ct - qx * st;
                float rag = LRnoise(float3(along * 1.6, h1 * 9.0, h2 * 3.0), 1.0);
                across += (rag - 0.5) * 0.3 * _Ragged;
                float width = _StrokeW * (0.7 + h1 * 0.6);
                float centre = (h3 - 0.5) * 1.1;
                float stT = (across - (centre - width * 0.5)) / width;
                float strokeM = Edge(ORIENT(stT)) * strokeOn;
                float3 strokeC = LRhsh(h1, 9.9) < _WarmShare ? _Warm.rgb : Lookup(LRhsh(h3, 6.6));
                colour = lerp(colour, strokeC, strokeM * k);
                // the main deep fan: where _MainDir points on this leaf, turned a little per leaf, solid from the navel out
                if (mainOn > 0.0)
                {
                    float aw0 = frac(atan2(qy, qx) / TAU);
                    float centreA = phi + (h3 - 0.5) * 2.0 * _MainTurn;
                    float aRel = frac(aw0 - centreA + 0.5) - 0.5;
                    float tt = ORIENT((aRel + _MainW) / (2.0 * _MainW));
                    float em = LRramp(tt, 0.0, max(0.002, _MainHard)) * LRramp(tt, 1.0, 1.0 - max(0.01, _MainBleed));
                    float rad = LRramp(rw, 0.02, 0.07) * LRramp(rw, _MainReach + _MainFade, _MainReach);
                    colour = lerp(colour, _Pal0.rgb, em * rad * min(1.0, _Main));
                }
                #undef ORIENT
                return colour;
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                #if defined(_NEARFADE_ON)
                    if (LRNearDissolve()) LRNearFade(i.positionWS, i.positionCS, _NearFade.x, _NearFade.y);
                #endif
                float3 origin = i.leafA.xyz; float radius = i.leafA.w;
                // far off the leaf takes the cheap path: the grade without its lumps, no wash, no paint texture, no pale
                // rim (the leaf is small there and half in the air; stage 3a, the frame rate)
                bool far = _LuluLeafCheapFrom > 0.0 && distance(i.positionWS, _WorldSpaceCameraPos) > _LuluLeafCheapFrom;
                float h1 = i.leafB.x, h2 = i.leafB.y, h3 = i.leafB.z;
                float v = saturate(i.uv.y);
                float ang = frac(atan2(i.positionOS.z, i.positionOS.x) / TAU);
                float ca = cos(ang * TAU), sa = sin(ang * TAU);

                // veins from the navel to the rim, forking half way out, fine ones near the rim
                float vmain = Veins(ang, 12.0, 0.035) * LRramp(v, 0.03, 0.14);
                float forks = Veins(ang, 24.0, 0.05) * LRramp(v, 0.5, 0.72);
                float fine = Veins(ang, 48.0, 0.07) * LRramp(v, 0.82, 0.95);
                float veinMask = max(max(vmain, forks * 0.7 * _VeinFine), fine * 0.45 * _VeinFine);
                float navel = LRramp(v, 0.0, 0.085, 1.0, 0.0);
                float rimThin = LRramp(v, 0.95, 1.0);

                // the leaf's own tone: one of the layer's, by its own hash
                int ti = min((int)floor(i.leafB.w * round(_OwnCount)), (int)round(_OwnCount) - 1);
                float3 base = ti == 0 ? _Own0.rgb : ti == 1 ? _Own1.rgb : ti == 2 ? _Own2.rgb : _Own3.rgb;

                float3 own = base, deep = base;
                float side = 0.0;
                bool cheap = _LuluReflPass > 0.5;       // the reflection is blurred to two tones: no wash, no lumps
                if (_Grade > 0.0 && cheap)
                {
                    deep = lerp(base, _Deep.rgb, _Grade);
                    own = lerp(base, deep, LRramp(saturate(i.uv.y), _DarkAt + 0.3, _DarkAt - 0.3) * 0.5);
                }
                else if (_Grade > 0.0)
                {
                    float3 d = (i.positionWS - origin) / radius;
                    float a1 = h1 * TAU;
                    float3 L = normalize(normalize(_LightDir.xyz) + float3(cos(a1) * _DirJitter, 0.0, sin(a1) * _DirJitter));
                    side = dot(d, L);
                    float kSide = (1.0 - h3 * _SideVary) * _Side;
                    float lump = far ? 0.0 : (LRnoise(d * _NoiseScale + float3(h1 * 37.0, h2 * 53.0, h1 * 19.0), 1.0) - 0.5) * 3.0 * _Noise;
                    float f = v * _Radial + side * kSide + lump + (h2 - 0.5) * _Shift;
                    deep = lerp(base, _Deep.rgb, _Grade);
                    float3 lite = lerp(base, _Light.rgb, _Grade);
                    own = lerp(base, deep, LRramp(f, _DarkAt - _Soft, _DarkAt + _Soft, 1.0, 0.0));
                    own = lerp(own, lite, LRramp(f, _LightAt - _Soft, _LightAt + _Soft));
                    float px = v * ca, py = v * sa;
                    if (_Wash > 0.0 && !far)
                    {
                        own = lerp(own, base, saturate(_Replace));
                        own = Wash(own, px, py, h1, h2, h3, i.leafC);
                    }
                    if (_Texture > 0.0 && !far)
                    {
                        float tex = LRnoise(float3(ca * _TextureScale.x, sa * _TextureScale.x, v * _TextureScale.y + h1 * 23.0), 2.0);
                        own *= 1.0 + (tex - 0.5) * 2.0 * _Texture;
                    }
                }

                float3 light = lerp(own, SRGBToLinear(float3(0.86, 1.0, 0.56)), 0.16);
                // the upper face: pale veins, the navel's dot, a faint pale rim, the pale stretch of rim on the light side
                float3 col = lerp(own, lerp(own, SRGBToLinear(float3(0.96, 1.0, 0.78)), 0.6), min(veinMask * _Vein, 1.0));
                float3 dotC = _Navel < 0.0 ? lerp(deep, SRGBToLinear(float3(0.02, 0.18, 0.20)), 0.5) : lerp(own, SRGBToLinear(float3(0.98, 1.0, 0.80)), 0.7);
                col = lerp(col, dotC, navel * abs(_Navel));
                col = lerp(col, light, rimThin * _RimThin);
                // the underside: the same colour, the veins a little darker
                float3 under = lerp(own, lerp(own, SRGBToLinear(float3(0.10, 0.16, 0.12)), 0.5), veinMask * _UnderVein);
                if (_RimLight > 0.0 && _Grade > 0.0 && !cheap && !far)
                {
                    float wob = LRnoise(float3(ca * 1.6, sa * 1.6, h1 * 13.0), 1.0);
                    float width = _RimW * (0.4 + LRramp(wob, 0.3, 0.7) * 1.2);
                    float band = LRramp(v - (1.0 - width), -0.02, 0.02);
                    float facing = LRramp(side, _RimFrom, _RimFrom + 0.35);
                    float gaps = LRnoise(float3(ca * 2.4, sa * 2.4, h2 * 17.0), 1.0);
                    float g0 = 0.5 - 0.35 * (_RimGaps - 0.5);
                    float keep = _RimGaps > 0.0 ? LRramp(gaps, g0 - 0.03, g0 + 0.03, 1.0, 0.0) : 1.0;
                    float rl = band * facing * keep;
                    col = lerp(col, _RimColour.rgb, rl * _RimLight);
                    under = lerp(under, _RimColour.rgb, rl * _RimLight * _RimUnder);
                }
                col = front ? col : under;
                if (i.grooveGlow > 0.0) col *= 1.0 + i.grooveGlow;     // (Sound Garden) the wake's crest passing
                float3 albedo = col;
                // the dark under the leaves above (§9; in the reflection too: the darks show in the water as in Blender's)
                float darkK = LRDarkAmount(i.positionWS, _DarkK, _DarkLow > 0.5, _DarkReach > 0.5);
                col = LRDark(col, darkK, _LuluDarkColour.rgb, false);
                // (§11) the real light: the painted colour above is the albedo (as the Blender stream takes scene_layers'
                // flat colour with its painted darks off), lit as a thin sheet; the darks stay only as far as RiverLight
                // leaves their strength (dark.keep)
                if (_LuluRiverLit > 0.001)
                {
                    float3 lit = LRThinSoft(albedo, i.normalWS, i.positionWS, _RiverLeafA, _RiverLeafTint.rgb, _RiverLeafPassTint.rgb, LRVeinLine(ang, v), _RiverOwn.x, _RiverWrap.x, _RiverFaceSoft.x, i.leafUp, _RiverFlatten.x);
                    lit = LRDark(lit, darkK, _LuluDarkColour.rgb, false);
                    col = lerp(col, lit, _LuluRiverLit);
                }
                // (§11.14) seen from under the water, from below: the light through the leaf (the Blender under-water picture's
                // bright yellow-green discs overhead), its veins a little darker, a little less under the dark of the leaves over it
                float padK = 0.0; float3 padC = 0.0;
                if (_RiverUnder > 0.001 && _WorldSpaceCameraPos.y < i.positionWS.y)
                {
                    float3 thru =lerp(albedo, SRGBToLinear(float3(0.78, 0.95, 0.38)), 0.4) * _RiverUnderF.z;
                    thru *= 1.0 - 0.35 * min(veinMask * 1.5, 1.0);
                    thru *= 1.0 - 0.5 * darkK;
                    // (§11.20, Roma 2026-11-23) a pad lying on the water is a dark olive disc against the bright top (the
                    // reference), not a lit-through one: only the leaves standing over the water glow
                    if (_RiverUnderG.w > 0.001)
                    {
                        padK = (1.0 - saturate((i.positionWS.y - _RiverUnderA.w - 0.15) / 0.4)) * _RiverUnder;
                        // (mostly a fixed dark olive: with the pads' own ochre the discs came out mustard against the teal)
                        padC = lerp(albedo, SRGBToLinear(float3(0.30, 0.46, 0.20)), 0.82) * _RiverUnderG.w;
                        padC *= 1.0 - 0.25 * min(veinMask * 1.5, 1.0);
                        thru = lerp(thru, padC, padK);
                    }
                    col = lerp(col, thru, _RiverUnder * _RiverUnderF.w);
                }
                col = LRFinish(col, i.positionWS, _AirMax, _ScreenMatch);
                // (the water's fog took a pad 8 m overhead most of the way to the bright colour of the water looking up: it
                // vanished into the opening. A pad keeps most of its dark, whatever the distance)
                col = lerp(col, padC, padK * 0.7);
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
            #include "LuluRiver.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = LRSway(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorld(float3(0, 0, 0)), _Sway);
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
            #include "LuluRiver.hlsl"
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(LRSway(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorld(float3(0, 0, 0)), _Sway));
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
