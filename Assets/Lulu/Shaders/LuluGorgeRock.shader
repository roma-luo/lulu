// The gorge's rock (walls, fallen boulders, its own back walls, the upland, the peak ranks): PAINTERLY_RECIPE §10.1, the
// Blender rock_material() (Tools/blender/gorge/scene_gorge.py) layer by layer, on REAL light (§9.1: a lit face and a
// shaded face, cast shadows from URP's shadow map of the one sun; no banding, no self-lit paint).
// The export carries (Docs/GORGE_UNITY.md §3.1): colour RGB = the slab's colour / 2, A = the cavity occlusion;
// UV0 (w, y), UV1 (w, hf), UV2 (s, edge), UV3 (recess, dip in radians). Every layer has its own strength: 0 = off, so
// the lead can look at them one by one (the -gorge-tune file sets any of them: mat.gorge_rock._BrushValue 0).
// Light, sky, air: Gorge.hlsl globals (GorgeDirector).
Shader "Lulu/GorgeRock"
{
    Properties
    {
        [Header(Own colour along s)]
        [NoScaleOffset] _RockRamp ("ROCK_KEYS: the rock's own colour along s (1 x N, linear; u = (s - s0) / (ds x N))", 2D) = "white" {}
        [NoScaleOffset] _SandRamp ("SAND_KEYS: the sand's (the ledges' fallen sand)", 2D) = "white" {}
        _RampS ("x: s of the ramp's first texel, y: metres per texel, z: texels", Vector) = (-330, 2, 1166, 0)
        _Tint ("x the own colour (PEAK_TINT on the peak ranks)", Vector) = (1, 1, 1, 1)
        [Header(1 Big patches and streaks)]
        _PatchSize ("ROCK_PATCH (m)", Float) = 70
        _PatchVar ("ROCK_VAR (0 = off)", Range(0, 1)) = 0.7
        _PatchDark ("ROCK_DARK", Range(0, 1)) = 0.78
        _Streak ("ROCK_STREAK (0 = off)", Range(0, 1)) = 0.35
        _StreakSize ("ROCK_STREAK_SIZE (m)", Float) = 18
        _StreakDark ("ROCK_STREAK_DARK", Range(0, 1)) = 0.85
        [Header(2 Slabs vertex colour x2)]
        _Slab ("SLAB: the slab colours' strength (0 = every slab alike)", Range(0, 2)) = 1
        [Header(3 Strokes along each slab dip)]
        _Brush ("BRUSH (0 = off)", Range(0, 2)) = 1
        _BrushLen ("BRUSH_LEN (m)", Float) = 16
        _BrushW ("BRUSH_W (m)", Float) = 2.2
        _BrushLo ("noise under this: the dark tone", Range(0, 1)) = 0.44
        _BrushHi ("noise over this: the light tone", Range(0, 1)) = 0.56
        _BrushEdge ("BRUSH_EDGE (how soft the tones' edges)", Range(0, 0.1)) = 0.008
        _BrushValue ("BRUSH_VALUE (each tone, +- of the colour)", Range(0, 1)) = 0.22
        _BrushHue ("BRUSH_HUE (light warmer, dark cooler)", Range(0, 1)) = 0.6
        _BrushWarm ("BRUSH_WARM (x)", Vector) = (1.06, 0.98, 0.9, 1)
        _BrushCool ("BRUSH_COOL (x)", Vector) = (0.92, 0.94, 1.06, 1)
        _BrushFade ("BRUSH_FADE: full nearer than x m, none past y m", Vector) = (60, 260, 0, 0)
        _BrushNoise ("the strokes' noise: 0 the old value noise (round soft spots), 1 Blender's Perlin fBm (long streaks; Gorge.hlsl GZfbmB)", Range(0, 1)) = 1
        _BrushDetail ("BRUSH_DETAIL (octaves of that noise; Blender 1.5)", Range(0, 4)) = 1.5
        [Header(4 Recess cool and deep)]
        _Recess ("RECESS (0 = off)", Range(0, 1)) = 0.65
        _RecessRange ("RECESS_RANGE (m stood back into the rock: none .. all)", Vector) = (0, 7, 0, 0)
        _RecessTint ("RECESS_TINT (x)", Vector) = (0.8, 0.82, 0.95, 1)
        _RecessUnder ("RECESS_UNDER: faces turned down count as this much recess", Range(0, 1)) = 0.5
        [Header(5 Joints cracks)]
        _Joint ("joints (0 = off)", Range(0, 2)) = 1
        _Joint0 ("JOINTS[0]: angle (deg), spacing (m), weight", Vector) = (58, 46, 1, 0)
        _Joint1 ("JOINTS[1]", Vector) = (-70, 70, 0.6, 0)
        _Joint2 ("JOINTS[2]", Vector) = (8, 60, 0.3, 0)
        _JointWidth ("JOINT_WIDTH (m)", Float) = 0.6
        _JointDark ("JOINT_DARK", Range(0, 1)) = 0.38
        _JointTint ("JOINT_TINT (x 0.35 at the crack's middle)", Vector) = (0.86, 0.88, 1, 1)
        _JointWarp ("JOINT_WARP", Float) = 0.05
        _JointSeg ("x JOINT_SEG_LEN (m), y JOINT_SEG_CUT", Vector) = (45, 0.42, 0, 0)
        _JointSteep ("JOINT_STEEP: |n.y| full at x, none at y", Vector) = (0.7, 0.4, 0, 0)
        _JointFade ("JOINT_FADE: full nearer than x m, none past y", Vector) = (80, 450, 0, 0)
        _JointS ("JOINT_S: s full at x, at y down to z", Vector) = (300, 600, 0.6, 0)
        _JointFree ("JOINT_FREE: share away from slab edges and clefts", Range(0, 1)) = 0.3
        _JointSeed ("JOINT_SEED", Float) = 3
        [Header(6 Moss)]
        _Moss ("moss (0 = off)", Range(0, 1)) = 1
        _MossCover ("MOSS_COVER (down = more moss)", Range(-0.5, 1)) = 0.1
        _MossEdgeSoft ("MOSS_EDGE_SOFT", Range(0.001, 0.3)) = 0.03
        _MossEdge ("MOSS_EDGE: ledges kept to slab edges", Range(0, 1)) = 0.6
        _MossNZ ("MOSS_NZ: n.y none at x, full at y", Vector) = (0.12, 0.45, 0, 0)
        _MossH ("MOSS_H: hf full under x m, none over y m", Vector) = (45, 105, 0, 0)
        _MossS ("MOSS_S: s full before x, none past y", Vector) = (285, 338, 0, 0)
        _MossCleft ("MOSS_CLEFT", Range(0, 1)) = 0.9
        _MossCleftRange ("MOSS_CLEFT_RANGE (recess m)", Vector) = (2.5, 6, 0, 0)
        _MossMass ("x MOSS_MASS_SIZE (m), y MOSS_MASS_STRETCH (up), z MOSS_CUT", Vector) = (15, 0.45, 0.42, 0)
        _MossRag ("x MOSS_RAG, y MOSS_RAG_SIZE (m)", Vector) = (0.2, 2.5, 0, 0)
        _MossTone ("MOSS_TONE_SIZE (m)", Float) = 4
        _MossColour ("MOSS_COLOUR", Color) = (0.56, 0.6, 0.14, 1)
        _MossDark ("MOSS_DARK", Color) = (0.3, 0.46, 0.18, 1)
        [Header(7 Sand on ledges)]
        _Sand ("sand on ledges (0 = off)", Range(0, 1)) = 1
        _SandNZ ("SAND_NZ: n.y none at x, full at y", Vector) = (0.55, 0.85, 0, 0)
        _SandS ("SAND_LEDGE_S: s none at x, full at y", Vector) = (280, 480, 0, 0)
        [Header(8 Strata chapter 1 wall_rock.py layers ledges gullies on the faces Gorge.hlsl GZStrataEval)]
        _Strata ("strata (0 = off: the rock as before)", Range(0, 1)) = 1
        _StrataTilt ("the bedding plane's normal, the export's own coordinates (y up; normalised): x / z tilt the layers", Vector) = (0.07, 1, 0.03, 0)
        _StrataWarp ("x: metres the layers wander up and down, y: over this size (m), z: thick and thin layers (0 = all one thickness; under 0.5)", Vector) = (4, 70, 0.35, 0)
        _StrataStep ("x: major layer thickness, y: minor (m) (chapter 1: 34, 9 on 170-380 m walls)", Vector) = (13, 3.2, 0, 0)
        _StrataAmp ("x: how far a hard major layer stands out, y: a minor one (m) (chapter 1: 7, 1.8)", Vector) = (2.6, 0.7, 0, 0)
        _StrataShape ("x: share of hard layers, y: soft ones sink by this x amp, z: a ledge rises over this share of its layer, w: its lip (share)", Vector) = (0.45, 0.35, 0.12, 0.03)
        _StrataLipMin ("no rise or lip narrower than this (m)", Float) = 0.5
        _StrataGully ("gullies: x spacing, y length down the face (m), z sharpness (up = narrower), w depth (m)", Vector) = (24, 220, 0.86, 1.8)
        _StrataButtress ("broad ribs: x spacing, y length (m), z height (m)", Vector) = (70, 260, 2.5, 0)
        _StrataSteep ("x: faces with n.y under this fully carved, y: over this gentle, z: the share a gentle face keeps", Vector) = (0.6, 0.88, 0.2, 0)
        _StrataBump ("the light turns with the carved form: lit tops, dark undersides (0 = paint only)", Range(0, 3)) = 1
        _StrataShadow ("the ledges' own shadow on the layers under them: x amount (0 off), y march steps, z softness (m)", Vector) = (1, 6, 0.25, 0)
        _StrataCav ("the sunk layers and gullies: their sky light x _StrataCavTint by this", Range(0, 1)) = 0.6
        _StrataCavTint ("(x) the deep cool there", Vector) = (0.55, 0.58, 0.9, 1)
        _StrataColour ("the layers' colour bands (0 = off)", Range(0, 1.5)) = 1
        _StrataTintA ("major layer tint 1 (x the rock's own, linear): warm ochre", Vector) = (1.08, 1.0, 0.88, 1)
        _StrataTintB ("major layer tint 2: rust, darker", Vector) = (0.92, 0.76, 0.7, 1)
        _StrataTintC ("major layer tint 3: cool pale", Vector) = (0.97, 0.98, 1.08, 1)
        _StrataLight ("the hard layers' pale band (x)", Vector) = (1.3, 1.18, 1.0, 1)
        _StrataHard ("x: hard layers toward the pale band, y: +- brightness per minor layer", Vector) = (0.45, 0.12, 0, 0)
        _StrataGullyTint ("the gullies' darker, cooler rock (x)", Vector) = (0.68, 0.68, 0.84, 1)
        _StrataGullyDark ("how far the gullies go to it", Range(0, 1)) = 0.35
        _StrataLine ("the thin lines along each layer's top: x amount, y width (m), z major lines x wider", Vector) = (0.45, 0.12, 2, 0)
        _StrataLineTint ("their colour (x)", Vector) = (0.55, 0.55, 0.78, 1)
        _StrataLead ("how far the slab colours and the strokes give way to the strata (0 = not at all, 1 = slab x 0.35, strokes x 0.4)", Range(0, 1)) = 0.7
        [Header(Night the walls as big deep blue violet planes by the night weight)]
        _NightStrata ("at full night, what is kept of: x the layers' colour bands, y the lines along their tops, z the carved bump (lit lips), w the sand on the ledges (1 = as by day)", Vector) = (0.4, 0.1, 0.35, 0.1)
        _NightLift ("at full night: x the faces turned down see the sky as a vertical face does (0 = as by day: black under the overhangs and past the shoulder), y the smoothed band along the creases kept (1 = as by day)", Vector) = (0.8, 0.3, 0, 0)
        [Header(Light)]
        _Wrap ("light wrap (0 = Lambert)", Range(0, 1)) = 0.02
        _AO ("the cavity occlusion (colour A) on the sky light", Range(0, 1)) = 1
        _AOPow ("its curve (up = darker clefts)", Range(0.25, 4)) = 1.5
        _Bounce ("the warm bounce up from the floor and the lit walls", Range(0, 3)) = 1
        _NightKey ("SC_NIGHT_KEY on these faces", Range(0, 2)) = 1
        _ShadowK ("cast shadows received (0 = none)", Range(0, 1)) = 1
        _Bright ("x all", Range(0, 3)) = 1
        _Haze ("the air on it (x)", Range(0, 2)) = 1
        _Kind ("0 wall, 1 back wall / upland (no moss or joints, broad strokes), 2 peak rank", Float) = 0
        _ClipOn ("discard where s < the clip s (_GorgeLayers.w)", Float) = 1
        [Header(Creases and the canyon)]
        _Crease ("x: the export's edge field (0 mid-plane .. 0.5 on the crease) over which the light turns with the smoothed normal (UV4) instead of the triangles' own; y: softness; z: amount (0 = the plain hard edges, 1 = the smoothed band)", Vector) = (0.42, 0.03, 1, 0)
        [NoScaleOffset] _CanyonRamp ("profiles along s: R top, G base, B half width (m)", 2D) = "black" {}
        _Canyon ("the canyon's own walls hide part of the sky: 0 = open sky everywhere, 1 = the slot's share (see Gorge.hlsl GZCanyon)", Range(0, 1)) = 1
        _Debug ("debug: 0 off, 1 slab RGB, 2 occlusion, 3 s, 4 hf, 5 recess, 6 strokes, 7 joints, 8 moss, 9 normal (as used), 10 light only (white), 11 sun's shadow, 12 the crease band, 13 the triangles' own normal, 14 canyon sky share, 15 strata height, 16 strata ledge shadow, 17 strata colour, 18 light only x the strata shadow, 19 gullies", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _RampS, _Tint;
            float _PatchSize, _PatchVar, _PatchDark, _Streak, _StreakSize, _StreakDark, _Slab;
            float _Brush, _BrushLen, _BrushW, _BrushLo, _BrushHi, _BrushEdge, _BrushValue, _BrushHue;
            float4 _BrushWarm, _BrushCool, _BrushFade; float _BrushNoise, _BrushDetail;
            float _Recess, _RecessUnder; float4 _RecessRange, _RecessTint;
            float _Joint; float4 _Joint0, _Joint1, _Joint2; float _JointWidth, _JointDark, _JointWarp, _JointFree, _JointSeed;
            float4 _JointTint, _JointSeg, _JointSteep, _JointFade, _JointS;
            float _Moss, _MossCover, _MossEdgeSoft, _MossEdge, _MossCleft, _MossTone;
            float4 _MossNZ, _MossH, _MossS, _MossCleftRange, _MossMass, _MossRag, _MossColour, _MossDark;
            float _Sand; float4 _SandNZ, _SandS;
            float _Wrap, _AO, _AOPow, _Bounce, _NightKey, _ShadowK, _Bright, _Haze, _Kind, _ClipOn, _Debug, _Cull;
            float4 _Crease; float _Canyon;
            float _Strata, _StrataLipMin, _StrataBump, _StrataCav, _StrataColour, _StrataGullyDark, _StrataLead;
            float4 _StrataTilt, _StrataWarp, _StrataStep, _StrataAmp, _StrataShape, _StrataGully, _StrataButtress, _StrataSteep, _StrataShadow;
            float4 _StrataCavTint, _StrataTintA, _StrataTintB, _StrataTintC, _StrataLight, _StrataHard, _StrataGullyTint, _StrataLine, _StrataLineTint;
            float4 _NightStrata, _NightLift;
        CBUFFER_END
        #define GORGE_LAYERS_DECLARED
        float4 _GorgeLayers;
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
            #pragma multi_compile_instancing
            #include "Gorge.hlsl"

            TEXTURE2D(_RockRamp); SAMPLER(sampler_RockRamp);
            TEXTURE2D(_SandRamp); SAMPLER(sampler_SandRamp);
            TEXTURE2D(_CanyonRamp); SAMPLER(sampler_CanyonRamp);

            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR;
                float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; float2 uv3 : TEXCOORD3; float3 uv4 : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float4 color : COLOR; float4 a : TEXCOORD2; float4 b : TEXCOORD3; float3 ns : TEXCOORD4; float3 pOS : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.a = float4(v.uv0, v.uv1);         // w, y, w, hf
                o.b = float4(v.uv2, v.uv3);         // s, edge, recess, dip
                o.ns = TransformObjectToWorldNormal(v.uv4);
                o.pOS = v.positionOS.xyz;
                return o;
            }

            float3 Ramp(TEXTURE2D_PARAM(t, smp), float s)
            {
                float u = ((s - _RampS.x) / max(_RampS.y, 1e-3) + 0.5) / max(_RampS.z, 1.0);
                return SAMPLE_TEXTURE2D_LOD(t, smp, float2(saturate(u), 0.5), 0).rgb;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float w = i.a.x, y = i.a.y, hf = i.a.w, s = i.b.x, edge = i.b.y, recess = i.b.z, dip = i.b.w;
                if (_ClipOn > 0.5 && s < _GorgeLayers.w) discard;
                float3 n0 = normalize(i.normalWS);
                if (!front) n0 = -n0;
                // the crease: near the true crease (edge -> 0.5) the light turns with the smoothed normal, so the turn from
                // one plane to the next follows the edge field's straight iso-line, not the triangles' 1 m stairs
                // (2026-11-25, §8f) the night's weight on the walls (0 by day): nt = what is kept of each night-thinned layer
                float nw = _GorgeNight.y;
                float4 nt = lerp(float4(1, 1, 1, 1), _NightStrata, nw);
                float3 nsm = i.ns;
                float creaseK = 0.0;
                if (dot(nsm, nsm) > 0.25 && _Crease.z > 0.0)
                {
                    nsm = normalize(nsm);
                    if (dot(nsm, n0) < 0.0) nsm = -nsm;
                    creaseK = GZsmooth(_Crease.x - _Crease.y, _Crease.x + _Crease.y, edge) * _Crease.z * lerp(1.0, _NightLift.y, nw);
                }
                float3 n = normalize(lerp(n0, nsm, creaseK));
                float3 p = i.positionWS;
                float dist = length(p - _WorldSpaceCameraPos);
                bool wall = _Kind < 0.5;
                bool peak = _Kind > 1.5;

                // 8 · the strata (worked out first: they turn the normal the light and the sand use, and colour the layers).
                // In the export's own coordinates (positionOS), so the layers stay put whatever the anchor's pose.
                GZ_STRATA_FROM_PROPS(S)
                GZStrataOut so = (GZStrataOut)0;
                so.n = n; so.shadow = 1.0; so.steep = 0.0;
                float3 nb = n;
                float lead = 0.0;
                if (_Strata > 0.0)
                {
                    float3 nOS = normalize(TransformWorldToObjectDir(n, false));
                    float3 lOS = normalize(TransformWorldToObjectDir(_GorgeSunDir.xyz, false));
                    float pix = length(fwidth(i.pOS));
                    so = GZStrataEval(i.pOS, nOS, lOS, S, _StrataBump * _Strata * nt.z, pix, _StrataShadow.xyz * float3(_Strata * nt.z, 1, 1));
                    nb = normalize(lerp(n, TransformObjectToWorldDir(so.n, true), _Strata));
                    lead = _StrataLead * _Strata * saturate(so.steep * 1.5);
                }

                // 1 · the own colour along s, the big patches, the faint vertical streaks
                float3 base = Ramp(TEXTURE2D_ARGS(_RockRamp, sampler_RockRamp), s) * _Tint.rgb;
                float patch = GZramp(GZfbm(p / max(_PatchSize, 1.0), 2.0), 0.36, 0.64) * _PatchVar;
                float3 col = lerp(base, base * _PatchDark, patch);
                float st = GZramp(GZfbm(p * float3(1.0, 0.2, 1.0) / max(_StreakSize, 1.0) + 17.3, 1.0), 0.42, 0.68) * _Streak;
                col = lerp(col, base * _StreakDark, st);
                // 2 · the slab's colour family (vertex colour x 2)
                float3 slab = i.color.rgb * 2.0;
                col *= lerp(float3(1, 1, 1), slab, _Slab * (peak ? 0.0 : 1.0) * (1.0 - 0.65 * lead));
                // 8 · the layers' colour
                float3 stTint = float3(1, 1, 1);
                if (_Strata > 0.0 && _StrataColour > 0.0)
                {
                    stTint = GZStrataTint(so, S, _StrataTintA.rgb, _StrataTintB.rgb, _StrataTintC.rgb, _StrataLight.rgb, _StrataHard.xy,
                                          _StrataGullyTint.rgb, _StrataGullyDark, _StrataLine.xyz * float3(nt.y, 1, 1), _StrataLineTint.rgb, length(fwidth(i.pOS)));
                    stTint = lerp(float3(1, 1, 1), stTint, _StrataColour * _Strata * nt.x);
                    col *= stTint;
                }
                // 3 · strokes along the slab's dip, three tones, warmer light / cooler dark
                float tone = 0.0;
                if (_Brush > 0.0)
                {
                    float cs = cos(dip), sn = sin(dip);
                    float bu = w * cs + y * sn, bv = y * cs - w * sn;
                    float k = wall ? 1.0 : 2.5;      // the back walls and peaks: broader strokes
                    tone = _BrushNoise > 0.5
                        ? GZStrokesB(bu, bv, _BrushLen * k, _BrushW * k, dip * 51.0, _BrushLo, _BrushHi, max(_BrushEdge, 0.001), _BrushDetail)
                        : GZStrokes(bu, bv, _BrushLen * k, _BrushW * k, dip * 51.0, _BrushLo, _BrushHi, max(_BrushEdge, 0.001));
                    float bk = GZramp(dist, _BrushFade.y, _BrushFade.x) * _Brush * (1.0 - 0.6 * lead);
                    col *= 1.0 + tone * bk * _BrushValue;
                    col = lerp(col, col * _BrushWarm.rgb, max(tone, 0.0) * bk * _BrushHue);
                    col = lerp(col, col * _BrushCool.rgb, max(-tone, 0.0) * bk * _BrushHue);
                }
                // 4 · cool and deep where the face stands back into the rock and under overhangs
                float rec = max(GZramp(recess, _RecessRange.x, _RecessRange.y), GZramp(n.y, 0.0, -0.35) * _RecessUnder);
                col = lerp(col, col * _RecessTint.rgb, rec * _Recess);
                // 5 · joints: long slanting cracks in the wall's own (w, y), three families, broken into pieces
                float joint = 0.0;
                if (_Joint > 0.0 && wall)
                {
                    float4 fam[3] = { _Joint0, _Joint1, _Joint2 };
                    [unroll] for (int f = 0; f < 3; f++)
                    {
                        float a = radians(fam[f].x), spacing = max(fam[f].y, 1.0);
                        float q = -w * sin(a) + y * cos(a);
                        float al = w * cos(a) + y * sin(a);
                        q += (GZnoise(float3(al / 30.0, q / 30.0, f * 3.7 + _JointSeed)) - 0.5) * 2.0 * _JointWarp * spacing;
                        float qs = q / spacing;
                        float fr = frac(qs);
                        float d = min(fr, 1.0 - fr) * spacing;
                        float idx = floor(qs + 0.5);
                        float pieces = GZramp(GZnoise(float3(al / max(_JointSeg.x, 1.0), idx * 7.31, f * 11.3 + _JointSeed)), _JointSeg.y, _JointSeg.y + 0.08);
                        joint = max(joint, GZramp(d, _JointWidth, _JointWidth * 0.3) * pieces * fam[f].z);
                    }
                    float steep = GZramp(abs(n.y), _JointSteep.x, _JointSteep.y);
                    float fade = GZramp(dist, _JointFade.y, _JointFade.x);
                    float sfade = lerp(_JointS.z, 1.0, GZramp(s, _JointS.y, _JointS.x));
                    float onedge = max(GZramp(edge, 0.05, 0.25), GZramp(recess, 2.0, 5.0));
                    joint *= steep * fade * sfade * (_JointFree + onedge * (1.0 - _JointFree)) * _Joint;
                    col = lerp(col, col * _JointTint.rgb * 0.35, saturate(joint * _JointDark));
                }
                // 6 · moss: where it could grow (ledges, clefts; low; near the pool), big masses, a hard ragged edge
                float moss = 0.0;
                if (_Moss > 0.0 && wall)
                {
                    float ledge = GZramp(n.y, _MossNZ.x, _MossNZ.y) * ((1.0 - _MossEdge) + GZramp(edge, 0.04, 0.22) * _MossEdge);
                    float where = max(ledge, GZramp(recess, _MossCleftRange.x, _MossCleftRange.y) * _MossCleft);
                    where *= GZramp(hf, _MossH.y, _MossH.x) * GZramp(s, _MossS.y, _MossS.x);
                    float mass = GZramp(GZfbm(p * float3(1.0, 1.0 / max(_MossMass.y, 0.05), 1.0) / max(_MossMass.x, 0.5), 1.0), _MossMass.z, _MossMass.z + 0.25);
                    float cover = where * mass + (GZfbm(p / max(_MossRag.y, 0.1) + 5.1, 2.0) - 0.5) * 2.0 * _MossRag.x * min(where * 4.0, 1.0);
                    float aa = max(_MossEdgeSoft, fwidth(cover) * 0.75);       // (never narrower than a pixel: no stair-stepped edges)
                    moss = GZramp(cover, _MossCover - aa, _MossCover + aa) * _Moss;
                    float mt = GZramp(GZnoise(p * float3(1.0, 2.0, 1.0) / max(_MossTone, 0.1)), 0.47, 0.53);
                    col = lerp(col, lerp(_MossColour.rgb, _MossDark.rgb, mt), moss);
                }
                // 7 · sand fallen on the ledges towards the desert
                float sand = GZramp(nb.y, _SandNZ.x, _SandNZ.y) * GZramp(s, _SandS.x, _SandS.y) * _Sand * nt.w;     // (nb: the ledges' tops catch it; by night it drew every lip as a pale line)
                col = lerp(col, Ramp(TEXTURE2D_ARGS(_SandRamp, sampler_SandRamp), s), sand);
                col *= _Bright;

                // the light: the sun (its shadow), the fill, the sky x the cavity occlusion, the warm bounce from below,
                // the night's cold key on the walls
                float ao = lerp(1.0, pow(saturate(i.color.a), _AOPow), _AO);
                float4 cpro = SAMPLE_TEXTURE2D_LOD(_CanyonRamp, sampler_CanyonRamp, float2(saturate(((s - _RampS.x) / max(_RampS.y, 1e-3) + 0.5) / max(_RampS.z, 1.0)), 0.5), 0);
                float canyon = lerp(1.0, GZCanyonWall(n, hf, cpro.r - cpro.g, cpro.b), _Canyon * (wall ? 1.0 : 0.5));
                // (the strata: the carved normal nb for all of it, the ledges' own shadow on the key, the sunk layers'
                // and gullies' sky light deeper and cooler)
                float cav = _Strata > 0.0 ? saturate(-so.form / max(abs(_StrataAmp.x) * so.steep, 0.1)) * _StrataCav * _Strata : 0.0;
                float3 cavT = lerp(float3(1, 1, 1), _StrataCavTint.rgb, cav);
                float3 light = GZDirectS(nb, p, _Wrap, _ShadowK, so.shadow);
                // (by night the faces turned down -- overhangs, and the wall past the shoulder at the mouth, whose triangles face
                // down and away from the moon -- see the sky as a vertical face does instead of going black)
                float3 nsk = nb;
                if (nb.y < 0.0 && nw > 0.0) nsk =normalize(float3(nb.x, nb.y * (1.0 - _NightLift.x * nw), nb.z));
                light += GZSkyLightK(nsk, canyon) * ao * cavT;
                light += _GorgeBounce.rgb * _GorgeAmbientK.z * _Bounce * exp(-max(hf, 0.0) / max(_GorgeBounce.w, 0.5)) * saturate(0.6 - 0.4 * nb.y) * ao * cavT;
                light += _GorgeNightKeyCol.rgb * _NightKey * saturate(dot(nb, _GorgeNightKeyDir.xyz));
                float3 c = col * light;
                c = GZHaze(c, p, _Haze);

                if (_Debug > 0.5)
                {
                    int dbg = (int)round(_Debug);
                    if (dbg == 1) c = slab * 0.5;
                    else if (dbg == 2) c = ao.xxx;
                    else if (dbg == 3) c = float3(frac(s / 100.0), saturate(s / 650.0), 0);
                    else if (dbg == 4) c = float3(saturate(hf / 130.0), 0, 0);
                    else if (dbg == 5) c = float3(saturate(recess / 8.0), 0, saturate(-recess / 8.0));
                    else if (dbg == 6) c = (tone * 0.5 + 0.5).xxx;
                    else if (dbg == 7) c = joint.xxx;
                    else if (dbg == 8) c = float3(0, moss, 0);
                    else if (dbg == 9) c = n * 0.5 + 0.5;
                    else if (dbg == 10) c = light * 0.5;
                    else if (dbg == 11) c = GZShadow(p, n).xxx;
                    else if (dbg == 12) c = float3(creaseK, edge * 2.0, 0);
                    else if (dbg == 13) c = n0 * 0.5 + 0.5;
                    else if (dbg == 14) c = canyon.xxx;
                    else if (dbg == 15) c = float3(saturate(so.form / 3.0), saturate(-so.form / 3.0), so.steep);
                    else if (dbg == 16) c = so.shadow.xxx;
                    else if (dbg == 17) c = stTint * 0.5;
                    else if (dbg == 18) c = GZDirectS(nb, p, _Wrap, 0.0, so.shadow) * 0.5;
                    else if (dbg == 19) c = so.gully.xxx;
                }
                if (_GorgeDebugId.x > 0.5) c = _Kind < 0.5 ? float3(1, 0, 0) : (_Kind < 1.5 ? float3(1, 0, 1) : float3(1, 0.5, 0));
                return half4(c, 1);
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv2 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float s : TEXCOORD0; };
            Varyings vert(Attributes v)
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
                o.s = v.uv2.x;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { if (_ClipOn > 0.5 && i.s < _GorgeLayers.w) discard; return 0; }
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
            struct Attributes { float4 positionOS : POSITION; float2 uv2 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float s : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.s = v.uv2.x;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { if (_ClipOn > 0.5 && i.s < _GorgeLayers.w) discard; return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
