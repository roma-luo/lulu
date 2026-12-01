// The gorge's floor: sand, the river bed, the dunes, the dry bed's banks (Docs/GORGE_UNITY.md §3.2; Blender
// floor_material() and scenery_kit.floor_grass()). Real light (the sun and its shadow, the sky x occlusion), then the air.
// Vertex data: colour R wet, G mossy, B ripk (night ripples' strength), A occlusion; UV0 (x, z) the gorge's own plane,
// UV1 (s, u), UV2 (hf, depth), UV3 (chan, glit). Pass structure from Lulu/Sand.
// Not done here (the night's refinements, PAINTERLY_RECIPE 10.4): the two scales of wind ripples, the glitter, the rim.
Shader "Lulu/GorgeGround"
{
    Properties
    {
        [NoScaleOffset] _SandRamp ("SAND_KEYS: the sand's own colour along s (1 x N, linear)", 2D) = "white" {}
        _RampS ("x: s of the first texel, y: metres per texel, z: texels", Vector) = (-330, 2, 1166, 0)
        [Header(Sand)]
        _Patch ("GROUND_VARIATION: lighter and darker patches (0 = off)", Range(0, 1)) = 0.6
        _PatchScale ("SAND_PATCH_SCALE (per m)", Float) = 0.09
        _SandDark ("SAND_DARK", Range(0, 1)) = 0.74
        _WetDark ("WET_DARK (0 = off)", Range(0, 1)) = 0.2
        _WetTint ("wet sand x", Vector) = (0.86, 0.9, 0.95, 1)
        [Header(Moss on the pool banks)]
        _FloorMoss ("floor moss (0 = off)", Range(0, 1)) = 1
        _FloorMossCut ("FLOOR_MOSS_CUT", Range(0, 1)) = 0.42
        _FloorMossColour ("FLOOR_MOSS_COLOUR", Color) = (0.3, 0.38, 0.17, 1)
        [Header(Painted grass s 150 to 365)]
        _Grass ("SC_GRASS (0 = off)", Range(0, 1)) = 1
        _GrassS ("SC_GRASS_S: in from x..y, straw from z..w", Vector) = (150, 165, 268, 298)
        _GrassGone ("SC_GRASS_S[4]: gone by this s", Float) = 322
        _GrassAbove ("SC_GRASS_ABOVE: m over the water: none at x, full at y", Vector) = (0.18, 0.5, 0, 0)
        _GrassPatch ("SC_GRASS_PATCH (m)", Float) = 26
        _GrassSlope ("SC_GRASS_SLOPE (more on the foot slopes)", Float) = 0.15
        _GrassRag ("SC_GRASS_RAG: x amount, y size (m)", Vector) = (0.3, 1.6, 0, 0)
        _GrassCut ("SC_GRASS_CUT", Range(0, 1)) = 0.54
        _GrassToneSize ("SC_GRASS_TONE_SIZE (m)", Float) = 9
        _GrassDark ("SC_GRASS_TONES[0]", Color) = (0.16, 0.3, 0.2, 1)
        _GrassMid ("SC_GRASS_TONES[1]", Color) = (0.4, 0.54, 0.18, 1)
        _GrassLight ("SC_GRASS_TONES[2]", Color) = (0.7, 0.72, 0.28, 1)
        _GrassDry ("SC_GRASS_DRY", Color) = (0.72, 0.62, 0.4, 1)
        _WaterY ("the water's height in the gorge's own y (0) for 'above the water'", Float) = 0
        [Header(Strokes)]
        _BrushGrass ("SC_BRUSH_GRASS: x len, y wide (m), z value, w hue", Vector) = (4.5, 1.2, 0.18, 0.5)
        _BrushSand ("SC_BRUSH_SAND: x len, y wide (m), z value, w hue", Vector) = (7, 2.2, 0.04, 0.5)
        _BrushFade ("SC_BRUSH_GROUND_FADE: full nearer than x, none past y", Vector) = (50, 220, 0, 0)
        _BrushWarm ("SC_BRUSH_WARM", Vector) = (1.06, 0.98, 0.9, 1)
        _BrushCool ("SC_BRUSH_COOL", Vector) = (0.92, 0.94, 1.06, 1)
        [Header(Night sand the ending sand under the moon only at night)]
        _NightSand ("x the whole night sand (ripples, glints, specks, rim; 0 = off); it also needs the night's weight by t (gorge.night_sand_t)", Range(0, 2)) = 1
        _NSRipple ("SAND_RIPPLE: x height (m), y crest to crest (m), z direction they march (deg, 0 = +x, 90 = +z), w SAND_RIPPLE_CONTOUR (bend to the slopes' contours)", Vector) = (0.045, 0.55, 70, 1.6)
        _NSRippleWavy ("x, y: SAND_RIPPLE_WAVY (m sideways, over m); z, w: SAND_RIPPLE_FADE (full until, gone by; m from the camera)", Vector) = (1.6, 7, 10, 45)
        _NSRipple2 ("SAND_RIPPLE2, the broad ones into the distance: x height (m), y length (m), z direction (deg); w the patches' seed (moves where the bare patches lie; Blender's hash is not ours; 0 left sink's valley floor bare)", Vector) = (0.12, 2.6, 58, 5)
        _NSRipple2Wavy ("SAND_RIPPLE2_WAVY (m, over m)", Vector) = (5, 22, 0, 0)
        _NSRipple2Fade ("SAND_RIPPLE2_FADE (m): in from, full by, full until, gone by", Vector) = (15, 40, 150, 380)
        _NSIrreg ("x SAND_RIPPLE_IRREG (kinks, joins, breaks), y SAND_RIPPLE_PATCH_SIZE (m), z..w SAND_RIPPLE_PATCH_CUT", Vector) = (0.45, 45, 0.43, 0.53)
        _NSRippleK ("x SAND_RIPPLE_PATCH (they come and go in patches), y x every ripple's height, z the fewest pixels a ripple may span before it fades, w x the grain", Vector) = (0.7, 1, 4, 1)
        _NSGrain ("SAND_GRAIN: x height (m), y per m, z..w full until, gone by (m)", Vector) = (0.012, 60, 3, 30)
        _NSShine ("x SAND_SHINE (the moon glancing off the sand towards the eye), y its tightness, z GROUND_SHEEN (grazing brightening, x nf)", Vector) = (0.35, 40, 0.2, 0)
        _NSShineCol ("SAND_SHINE_COLOUR", Color) = (0.42, 0.52, 1, 1)
        _NSGlitter ("x GLITTER, y GLITTER_SPREAD, z GLITTER_POW, w GLITTER_SIZE", Vector) = (0.8, 0.7, 120, 0.3)
        _NSGlitA ("GLITTER_LAYERS 0 and 1: (grains per m, brightness) x2", Vector) = (70, 22, 16, 16)
        _NSGlitB ("GLITTER_LAYERS 2: (grains per m, brightness)", Vector) = (3.5, 12, 0, 0)
        _NSGlitR0 ("layer 0, m from the camera: in from, full by, full until, gone by", Vector) = (0, 0, 8, 22)
        _NSGlitR1 ("layer 1", Vector) = (6, 16, 45, 110)
        _NSGlitR2 ("layer 2", Vector) = (40, 90, 260, 520)
        _NSSpark ("the specks (SPARK_*): x per m, y share of cells, z radius (share of a cell), w brightness", Vector) = (34, 0.5, 0.22, 7)
        _NSSparkK ("x SPARK_MOON (keep to the moonlit slopes), y SPARK_FACING, z SPARK_STRIP (m), w the moon's elevation (deg)", Vector) = (0.9, 0.06, 6.5, 16.6)
        _NSSparkFade ("SPARK_FADE: full until, gone by (m)", Vector) = (6, 24, 0, 0)
        _NSSpark2 ("the farther specks (SPARK2_*): per m, share, radius, brightness", Vector) = (6, 0.4, 0.2, 4)
        _NSSpark2R ("SPARK2_RANGE: in from, full by, gone by (m)", Vector) = (14, 30, 220, 0)
        _NSSparkCol ("SPARK_COLOUR (also the glitter's)", Color) = (0.62, 0.68, 1, 1)
        _NSRim ("GROUND_RIM: x amount, y width, z..w none nearer than, full by (m)", Vector) = (0.6, 0.08, 8, 20)
        _NSRimCol ("GROUND_RIM_COLOUR", Color) = (0.45, 0.52, 1, 1)
        _NSMaster ("restraint: x the sheen + glitter, y the specks, z the rim, w the grazing sheen (1 = Blender's)", Vector) = (0.4, 0.35, 1, 1)
        [Header(Light)]
        _Wrap ("light wrap", Range(0, 1)) = 0.05
        _AO ("occlusion (colour A) on the sky light", Range(0, 1)) = 1
        _ShadowK ("cast shadows received", Range(0, 1)) = 1
        _Bright ("x all", Range(0, 3)) = 1
        _Haze ("the air on it (x)", Range(0, 2)) = 1
        _ClipOn ("discard where s < the clip s", Float) = 1
        [NoScaleOffset] _CanyonRamp ("profiles along s: R top, G base, B half width (m)", 2D) = "black" {}
        _Canyon ("the canyon's walls hide part of the sky (0 = open sky)", Range(0, 1)) = 1
        _Debug ("debug: 0 off, 1 wet/mossy/ripk, 2 occlusion, 3 s, 4 depth, 5 grass mask, 6 light only (white), 7 sun's shadow, 8 normal, 9 canyon sky share, 10 night ripples (R height, G shown, B ripk), 11 the rippled normal, 12 the moon's glints only", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _RampS;
            float _Patch, _PatchScale, _SandDark, _WetDark; float4 _WetTint;
            float _FloorMoss, _FloorMossCut; float4 _FloorMossColour;
            float _Grass, _GrassGone, _GrassPatch, _GrassSlope, _GrassCut, _GrassToneSize, _WaterY;
            float4 _GrassS, _GrassAbove, _GrassRag, _GrassDark, _GrassMid, _GrassLight, _GrassDry;
            float4 _BrushGrass, _BrushSand, _BrushFade, _BrushWarm, _BrushCool;
            float _Wrap, _AO, _ShadowK, _Bright, _Haze, _ClipOn, _Debug, _Canyon;
            float _NightSand;
            float4 _NSRipple, _NSRippleWavy, _NSRipple2, _NSRipple2Wavy, _NSRipple2Fade, _NSIrreg, _NSRippleK, _NSGrain, _NSShine, _NSShineCol;
            float4 _NSGlitter, _NSGlitA, _NSGlitB, _NSGlitR0, _NSGlitR1, _NSGlitR2, _NSSpark, _NSSparkK, _NSSparkFade, _NSSpark2, _NSSpark2R, _NSSparkCol;
            float4 _NSRim, _NSRimCol, _NSMaster;
        CBUFFER_END
        #define GORGE_LAYERS_DECLARED
        float4 _GorgeLayers;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_instancing
            #include "Gorge.hlsl"
            #include "NightSand.hlsl"
            #include "LuluGroove.hlsl"
            TEXTURE2D(_SandRamp); SAMPLER(sampler_SandRamp);
            TEXTURE2D(_CanyonRamp); SAMPLER(sampler_CanyonRamp);

            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR;
                float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; float2 uv3 : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float4 color : COLOR; float4 a : TEXCOORD2; float4 b : TEXCOORD3; float3 localPos : TEXCOORD4;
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
                o.a = float4(v.uv1, v.uv2);      // s, u, hf, depth
                o.b = float4(v.uv3, v.uv0);      // chan, glit, x, z
                o.localPos = v.positionOS.xyz;   // the gorge's own (x, y, z): the export's meshes sit at the origin
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float s = i.a.x, hf = i.a.z, depth = i.a.w;
                if (_ClipOn > 0.5 && s < _GorgeLayers.w) discard;
                float3 n = normalize(i.normalWS);
                float3 p = i.positionWS;
                float3 lp = float3(i.b.z, i.localPos.y, i.b.w);
                float dist = length(p - _WorldSpaceCameraPos);
                float u = ((s - _RampS.x) / max(_RampS.y, 1e-3) + 0.5) / max(_RampS.z, 1.0);
                float3 base = SAMPLE_TEXTURE2D_LOD(_SandRamp, sampler_SandRamp, float2(saturate(u), 0.5), 0).rgb;
                float patch = GZramp(GZfbm(lp * _PatchScale, 2.0), 0.38, 0.65) * _Patch;
                float3 col = lerp(base, base * _SandDark, patch);
                // moss on the pool's banks (mossy = where moss could be, x a noise)
                float mb = GZramp(GZfbm(lp * 0.12 + 3.3, 2.0), _FloorMossCut, _FloorMossCut + 0.15);
                col = lerp(col, _FloorMossColour.rgb, saturate(i.color.g * mb * _FloorMoss));     // (a soft ramp already)
                float bk = GZramp(dist, _BrushFade.y, _BrushFade.x);
                // the sand's own gentle strokes (s 150..420)
                float sg = GZramp(s, 150.0, 165.0) * GZramp(s, 420.0, 400.0);
                if (sg > 0.0)
                {
                    float t = GZStrokes(lp.x + lp.z * 0.35, lp.z - lp.x * 0.35, _BrushSand.x, _BrushSand.y, 9.0, 0.44, 0.56, 0.012) * bk * sg;
                    col *= 1.0 + t * _BrushSand.z;
                    col = lerp(col, col * (t > 0.0 ? _BrushWarm.rgb : _BrushCool.rgb), abs(t) * _BrushSand.w);
                }
                // painted grass (s 150..365): big patches in three tones, ragged edges, drying to straw
                float gm = 0.0;
                if (_Grass > 0.0)
                {
                    float inn = GZramp(s, _GrassS.x, _GrassS.y) * GZramp(s, _GrassGone, _GrassS.w);
                    float dry = GZramp(s, _GrassS.z, _GrassS.w);
                    float above = max(GZramp(i.localPos.y - _WaterY, _GrassAbove.x, _GrassAbove.y), GZramp(s, 300.0, 320.0));
                    float cov = GZfbm(lp / max(_GrassPatch, 1.0), 2.0) + GZramp(hf, 0.8, 3.5) * _GrassSlope;
                    cov += (GZfbm(lp / max(_GrassRag.y, 0.1) + 7.1, 2.0) - 0.5) * _GrassRag.x;
                    cov += (GZnoise(lp / max(_GrassRag.y * 0.3, 0.05) + 2.9) - 0.5) * _GrassRag.x;
                    float aa = max(0.015, fwidth(cov) * 0.75);         // (round 2: never narrower than a pixel, no stair-stepped edges)
                    gm = GZramp(cov, _GrassCut - aa, _GrassCut + aa) * above * inn * _Grass;
                    float n1 = GZfbm(lp * float3(1.0, 3.3, 1.0) / max(_GrassToneSize, 0.5), 2.0), n2 = GZfbm(lp * 1.7 / max(_GrassToneSize, 0.5) + 4.0, 2.0);
                    float a1 = max(0.015, fwidth(n1) * 0.75), a2 = max(0.015, fwidth(n2) * 0.75);
                    float t1 = GZramp(n1, 0.455 - a1, 0.455 + a1);
                    float t2 = GZramp(n2, 0.575 - a2, 0.575 + a2);
                    float3 gc = lerp(_GrassDark.rgb, _GrassMid.rgb, t1);
                    gc = lerp(gc, _GrassLight.rgb, t2);
                    gc = lerp(gc, _GrassDry.rgb, dry);
                    float t = GZStrokes(lp.x, lp.z, _BrushGrass.x, _BrushGrass.y, 5.0, 0.44, 0.56, 0.01) * bk;
                    gc *= 1.0 + t * _BrushGrass.z;
                    gc = lerp(gc, gc * (t > 0.0 ? _BrushWarm.rgb : _BrushCool.rgb), abs(t) * _BrushGrass.w);
                    if (_GorgeGrassDryZ.w < 0.5) col = lerp(col, gc, gm);     // (blades on: the grass's own ground below)
                }
                // wet sand at the water's edge and in the thread's channel
                col *= 1.0 - i.color.r * _WetDark;
                col = lerp(col, col * _WetTint.rgb, i.color.r * _WetDark * 2.0);
                col *= _Bright;
                // (Sound Garden, fluid: LuluGroove.hlsl) s3_sandwind: pale bands of sand sliding along the wind; s3_footsteps: a
                // faint ring going out round each step (a little lighter, a low swell turning the normal). 0 before waking.
                float3 rings = LGStepRings(p.xz);
                float sandLay = LGSandBands(p) + rings.x;      // (laid over the finished colour below: LGSandLay)

                float ao = lerp(1.0, saturate(i.color.a), _AO);
                float4 cpro = SAMPLE_TEXTURE2D_LOD(_CanyonRamp, sampler_CanyonRamp, float2(saturate(u), 0.5), 0);
                float canyon = lerp(1.0, GZCanyon(n, hf, cpro.r - cpro.g, cpro.b, i.a.y), _Canyon);
                // (2026-11-25, §8f) the night sand: the ending's wind ripples and grain turn the normal the moon and the sky
                // light (so every ripple has a lit and a shaded flank), then the moon's sheen, glitter, specks and the crests'
                // rim on top. Only at night: _GorgeNight.x is 0 by day (gorge.night_sand_t), so pool / shallows / dry are
                // untouched; where: the export's ripk (colour B) and glitk (UV3.y), Blender's RIPPLE_S_KEYS / GLITTER_S_KEYS.
                float nsW = _GorgeNight.x * _NightSand;
                float3 nb = n;
                float3 em = 0;
                float graze = 0.0;
                NS_FROM_PROPS(NS)
                NSOut nso = (NSOut)0;
                if (nsW > 1e-4)
                {
                    float3 nOS = normalize(TransformWorldToObjectDir(n, false));
                    nso = NSRipples(i.localPos, nOS, dist, saturate(i.color.b) * nsW, NS);
                    nb = normalize(TransformObjectToWorldDir(nso.n, true));
                    float3 V = normalize(_WorldSpaceCameraPos - p);
                    float pixM = max(length(fwidth(p)), 1e-5);
                    float nfW = _GorgeNight.w * nsW;
                    em = NSMoonGlints(p, nb, n, V, _GorgeSunDir.xyz, dist, saturate(i.b.y) * nsW, nfW, pixM, NS);
                    graze = NSGrazing(nb, V, nfW, NS);
                }
                if (rings.y != 0.0 || rings.z != 0.0) nb = normalize(nb - float3(rings.y, 0.0, rings.z));
                float3 light = GZDirect(nb, p, _Wrap, _ShadowK) + GZSkyLightK(nb, canyon) * ao;
                float3 c = col * light * (1.0 + graze) + em;
                // (2026-11-25, §8c) with the real blades on: under and between them the ground is the blades' feet
                // (their colour, lit as they are), and as the tufts sink away with distance it turns into the stand seen
                // as a whole, so one cannot see where the blades stop
                if (_GorgeGrassDryZ.w > 0.5 && gm > 0.0)
                {
                    float3 cg = GZGrassGround(lp) * GZGrassGroundLight(p) * _GorgeGrassD.w * _Bright;
                    float far = GZramp(dist, _GorgeGrassAvg.y, max(_GorgeGrassAvg.z, _GorgeGrassAvg.y + 1.0)) * _GorgeGrassAvg.x;
                    if (far > 0.0) cg = lerp(cg, GZGrassAverage(p, lp) * _Bright, far);
                    c = lerp(c, cg, gm);
                }
                // (Sound Garden, fluid) the sand wind's bands and the steps' rings, over the sand and the grass's ground alike
                if (sandLay > 0.0) c = LGSandLay(c, sandLay, (GZDirect(float3(0, 1, 0), p, 0.0, _ShadowK) + GZSkyLightK(float3(0, 1, 0), canyon)) * _Bright);
                c = GZHaze(c, p, _Haze);
                if (_Debug > 0.5)
                {
                    int dbg = (int)round(_Debug);
                    if (dbg == 1) c = i.color.rgb;
                    else if (dbg == 2) c = i.color.aaa;
                    else if (dbg == 3) c = float3(frac(s / 100.0), saturate(s / 650.0), 0);
                    else if (dbg == 4) c = float3(0, 0, saturate(depth / 3.0));
                    else if (dbg == 5) c = float3(0, gm, 0);
                    else if (dbg == 6) c = light * 0.5;
                    else if (dbg == 7) c = GZShadow(p, n).xxx;
                    else if (dbg == 8) c = n * 0.5 + 0.5;
                    else if (dbg == 9) c = canyon.xxx;
                    else if (dbg == 10) c = float3(saturate(nso.height / 0.1), nso.ripple, saturate(i.color.b));
                    else if (dbg == 11) c = nb * 0.5 + 0.5;
                    else if (dbg == 12) c = em;
                }
                if (_GorgeDebugId.x > 0.5) c = float3(0, 1, 0);
                c = LGSandDebug(c, p, 0.0);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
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
                o.s = v.uv1.x;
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float s : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.s = v.uv1.x;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { if (_ClipOn > 0.5 && i.s < _GorgeLayers.w) discard; return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
