// Lulu's water, second version (Roma, 2026-11-11: "这次想要这个水也非常的清澈…能看到下面的鱼群和下面这些石子和一些隐隐约约的
// 海草"; target: Docs/art/reference/target_river_4_clear_water.png).
//
// The first version was a painted sheet you could not see into. This one is clear water:
//   · what is under it is seen through it, bent a little by the ripples (the camera's opaque texture);
//   · the deeper the water, the more it takes its own colour: the shallows are almost glass over the bed, the
//     channel is a deep clear green. One colour family: the tint and the depth colour are set per place;
//   · light on the bed: a moving net of caustics, only where the sun reaches (so the lotus roof's shadow dapples
//     the bed as well as the surface);
//   · the surface itself: the sky in it at a low angle (Fresnel), soft drifting ripples, hard white glints
//     towards the sun, and a pale line where it thins out against a bank or a stone;
//   · the same air as every other Lulu shader.
// Needs the pipeline's depth texture and opaque texture (ProjectSetup switches them on).
Shader "Lulu/Water"
{
    Properties
    {
        _BaseColor ("Tint of what is seen through shallow water", Color) = (0.82, 0.98, 0.90, 1)
        _DeepColor ("Colour the water goes to with depth", Color) = (0.10, 0.46, 0.40, 1)
        _CrestColor ("Colour of the glints", Color) = (1.0, 1.0, 0.96, 1)
        _Clarity ("Metres of water before half its own colour", Float) = 2.2
        _Refraction ("How much the ripples bend what is below", Range(0, 0.1)) = 0.025
        _RippleScale ("Ripples per metre", Float) = 0.35
        _RippleSpeed ("Drift (m/s)", Float) = 0.25
        _RippleAmount ("Ripple strength", Range(0, 1)) = 0.45
        _Crest ("Glint strength", Range(0, 1)) = 0.5
        _SkyAtGrazing ("Sky in the surface at a low angle", Range(0, 1)) = 0.6
        _Caustics ("Caustics on the bed", Range(0, 2)) = 0.8
        _InShadow ("Colour multiplied in where a shadow falls on the water", Color) = (0.62, 0.80, 0.74, 1)

        // ---- the painted water of the Blender river (scene_layers.py, water_material() flat branch and paint_water();
        // Docs/RIVER_PORT_PLAN.md). Unlit, no glints, no Fresnel. 0 = the clear water above exactly; 1 = painted only.
        [Header(Painted water of the Blender river)]
        _Painted ("Painted: 0 = the clear water, 1 = the Blender river's flat painted water", Range(0, 1)) = 0
        _PaintBase ("WATER: the one milky turquoise", Color) = (0.78, 0.93, 0.89, 1)
        _PaintStroke ("WATER_STROKE: the paler strokes", Color) = (0.88, 0.97, 0.95, 1)
        _PaintDeep ("WATER_DEEP: the deeper teal (cloud dark sides, along the bank)", Color) = (0.42, 0.72, 0.66, 1)
        _Strokes ("WATER_STROKES: pale strokes drawn out along the stream", Range(0, 1)) = 0.9
        _StrokeThr ("WATER_STROKE_THR (down = more, bigger strokes)", Range(0.3, 0.9)) = 0.6
        _StrokeStretch ("WATER_STRETCH: how long along the stream", Float) = 4
        _Cloud ("WATER_CLOUD: soft cloud-like light and dark", Range(0, 1)) = 0.2
        _CloudSize ("WATER_CLOUD_SIZE, metres", Float) = 9
        _CloudFar ("WATER_CLOUD_FAR: gone by this distance, metres", Float) = 40
        _ShoreDeep ("WATER_SHORE_DEEP: deeper along the bank", Range(0, 1)) = 0.2
        _ShoreDepth ("Water this shallow (metres, from the depth texture) counts as along the bank", Float) = 1.2
        _Streaks ("WATER_STREAKS: pale horizontal streaks", Range(0, 1)) = 0.25
        _StreakThr ("WATER_STREAK_THR", Range(0.3, 0.9)) = 0.62
        _StreakLen ("WATER_STREAK_LEN (x across the stream, y along it), metres", Vector) = (8, 0.6, 0, 0)
        _DarkThrough ("Dark things under the surface (the stems) show through as _DarkColour (0 = opaque paint)", Range(0, 1)) = 0.6
        _DarkColour ("REFL_DARK: what they show as", Color) = (0.05, 0.24, 0.18, 1)
        _DarkFade ("How fast they fade with depth (per metre)", Float) = 1.2
        _ScreenMatch ("Undo the Neutral tonemapper on the painted water (0: PostFX switches it off on the river instead)", Range(0, 1)) = 0
        _PaintFadeZ ("The painted water fades back to the clear water between these world z (x to y)", Vector) = (100000, 100001, 0, 0)

        // ---- the painted reflection (scene_layers.py paint_water() step 3; the texture is RiverReflection's mirrored
        // camera, global _LuluReflTex, only there on the river: _LuluReflOn). Lengths in px are pixels of a 1920-wide picture.
        [Header(Reflection REFL)]
        _Refl ("REFL: how much of the reflection is laid on (0 = none)", Range(0, 1)) = 0
        _ReflToward ("REFL_TOWARD: pulled to the water's own colour", Range(0, 1)) = 0.1
        _ReflMono ("REFL_MONO: repainted in two colours of the water by its brightness", Range(0, 1)) = 0.65
        _ReflDark ("REFL_DARK", Color) = (0.05, 0.24, 0.18, 1)
        _ReflLight ("REFL_LIGHT", Color) = (0.86, 0.96, 0.93, 1)
        _ReflMonoRange ("REFL_MONO_RANGE (x dark, y light; brightness as on screen)", Vector) = (0.42, 0.9, 0, 0)
        _ReflBlur ("REFL_BLUR (x across, y down), px", Vector) = (1.0, 2.5, 0, 0)
        _ReflDrag ("REFL_DRAG: how far down each reflection is dragged, px", Float) = 40
        _ReflDragFade ("REFL_DRAG_FADE", Float) = 1.5
        _ReflWobble ("REFL_WOBBLE: ripples push it sideways, px", Float) = 8
        _ReflWobbleLen ("REFL_WOBBLE_LEN (x across the stream, y along it), metres", Vector) = (5, 1.2, 0, 0)
        _ReflWobbleSpeed ("How fast the ripple bands drift (m/s, along the stream)", Float) = 0.15
        _ReflWobble2 ("A second, finer layer of the push, px", Float) = 1.5
        _ReflDragVary ("How much the drag's length changes from one spot on the water to the next (0 = all the same; ragged lower ends)", Range(0, 0.9)) = 0
        _ReflWobbleLen2 ("Its lengths (x across, y along), metres", Vector) = (2.2, 1.4, 0, 0)

        [Header(Grain GRAIN)]
        _Grain ("GRAIN: overall (0 = none)", Range(0, 2)) = 0
        _GrainWhere ("GRAIN_WHERE: 0 = screen (as in Blender), 1 = on the water's surface", Range(0, 1)) = 0
        _GrainDot ("GRAIN_DOT: px of a 1920-wide picture", Float) = 0.9
        _GrainDensity ("GRAIN_DENSITY", Range(0, 1)) = 0.45
        _GrainWhite ("GRAIN_WHITE: how far a speck lifts to white", Range(0, 1)) = 0.38
        _GrainBand ("GRAIN_BAND (screen): a band's length and height, px", Vector) = (450, 18, 0, 0)
        _GrainBandM ("GRAIN_BAND_M (surface): along world x and z, metres", Vector) = (2.7, 0.4, 0, 0)
        _GrainBandGain ("GRAIN_BAND_GAIN", Float) = 2.2
        _GrainBandThr ("GRAIN_BAND_THR", Range(0, 1)) = 0.48
        _GrainBandSoft ("GRAIN_BAND_SOFT", Range(0.01, 0.8)) = 0.14
        _GrainBandWarp ("How far the band field is pushed about by a slower noise (bands' ends and edges wander; 0 = none)", Range(0, 4)) = 0
        _ReflNear ("REFL_NEAR (x, y): fainter nearer than x metres, full beyond y", Vector) = (2, 8, 0, 0)
        _ReflNearFade ("REFL_NEAR_FADE", Range(0, 1)) = 0.5
        _ReflOpenFade ("REFL_OPEN_FADE: fainter in the middle of the stream than at the bank", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend Off
            ZWrite Off
            Cull Back
            // (§11.9) not over a goldfish (its stencil bit 64): the second pass draws there
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "LuluWaterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "OverFish"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend Off
            ZWrite Off
            Cull Back
            Stencil { Ref 64 ReadMask 64 Comp Equal }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #define LULU_WATER_FISH 1
            #include "LuluWaterPass.hlsl"
            ENDHLSL
        }
    }
}
