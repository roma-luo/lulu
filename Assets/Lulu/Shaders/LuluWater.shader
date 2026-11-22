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

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _DeepColor;
                float4 _CrestColor;
                float4 _InShadow;
                float _RippleScale, _RippleSpeed, _RippleAmount, _Crest, _SkyAtGrazing, _Clarity, _Refraction, _Caustics;
                float4 _PaintBase, _PaintStroke, _PaintDeep, _StreakLen, _DarkColour, _PaintFadeZ;
                float _Painted, _Strokes, _StrokeThr, _StrokeStretch, _Cloud, _CloudSize, _CloudFar, _ShoreDeep, _ShoreDepth;
                float _Streaks, _StreakThr, _DarkThrough, _DarkFade, _ScreenMatch;
                float4 _ReflDark, _ReflLight, _ReflMonoRange, _ReflBlur, _ReflWobbleLen, _ReflNear;
                float _Refl, _ReflToward, _ReflMono, _ReflDrag, _ReflDragFade, _ReflWobble, _ReflWobbleSpeed, _ReflNearFade, _ReflOpenFade;
                float4 _ReflWobbleLen2, _GrainBand, _GrainBandM;
                float _ReflWobble2, _Grain, _GrainWhere, _GrainDot, _GrainDensity, _GrainWhite, _GrainBandGain, _GrainBandThr, _GrainBandSoft, _GrainBandWarp;
                float _ReflDragVary;
            CBUFFER_END
            float _LuluReflOld, _LuluGrainOverride;     // test only (Autopilot -autopilot-compare): the stage-2 reflection; the grain off / screen / surface
            TEXTURE2D(_LuluReflTex); SAMPLER(sampler_LuluReflTex);
            TEXTURE2D(_LuluRiverCourse); SAMPLER(sampler_LuluRiverCourse);
            float _LuluReflOn;
            float4 _LuluRiverCourseZ;       // x = z of the first texel, z = texels
            // set every frame by TimeOfDay for the whole world
            float4 _LuluShadeColor;
            float4 _LuluSkyColor;
            float4 _LuluAerial;          // rgb = the colour of the air, a = density per metre (see LuluToon.shader)
            float4 _LuluAerialSun;
            float4 _LuluSunDir;
            float4 _LuluMist;            // w = how many metres from the eye the air starts
            #include "LuluRiver.hlsl"
            #include "LuluRiverLight.hlsl"
            // (§11) the real light on the painted water (Blender: glass with DESC_WATER_SCATTER of matte murk lit by the sun
            // and the sky, so the leaves' shadows fall on it): x: the matte share, y: the painted part's brightness in a full
            // shadow, z: ... under the leaves (where the sky is covered), w: -
            float4 _RiverWaterA, _RiverWaterMurk, _RiverWaterTint;
            // (2nd pass) x: the grain in real light (x _Grain), y: the reflection in real light (x _Refl), z: how far the painted
            // water goes to _RiverWaterDeep, w: how much of a leaf's shadow lies on the water (0 none .. 1)
            float4 _RiverWaterB, _RiverWaterDeep;
            // (§11.7, B) x: the pale horizontal streaks in real light (x _Streaks: they were the light bands across the water), y: the pale strokes along the stream (x _Strokes)
            float4 _RiverWaterC;
            // (§11.8) x: how much of what lies just under the surface shows through the painted water (the goldfish, the boat's
            // hull, the shallows), y: metres under the surface for ~63 % of it gone (by how deep it is, not how far the eye looks)
            float4 _RiverWaterD;

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float fogFactor : TEXCOORD1; float eyeDepth : TEXCOORD2; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.eyeDepth = -TransformWorldToView(o.positionWS).z;
                return o;
            }

            float hash21 (float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // smooth value noise, 0..1
            float vnoise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // the surface's height, for its slope: two layers of long ripples drifting across each other
            float surface (float2 p, float t)
            {
                return vnoise(p * float2(1.0, 2.2) + float2(t, t * 0.35)) * 0.62
                     + vnoise(p * float2(2.1, 4.3) + float2(-t * 1.4, t * 0.6)) * 0.38;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz * _RippleScale;
                float t = _Time.y * _RippleSpeed * _RippleScale;
                float e = 0.15;
                float h0 = surface(p, t);
                float2 slope = float2(surface(p + float2(e, 0), t) - h0, surface(p + float2(0, e), t) - h0) / e;     // about ±1
                float3 n = normalize(float3(-slope.x * _RippleAmount * 0.35, 1.0, -slope.y * _RippleAmount * 0.35));

                float3 toEye = _WorldSpaceCameraPos - i.positionWS;
                float dist = length(toEye);
                float3 view = toEye / max(dist, 1e-4);

                // ---- what is under the water ----
                float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                float bedEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float through = max(bedEye - i.eyeDepth, 0.0);                       // metres of water along the eye's ray
                // bent by the ripples, less where the water is thin; never pick up something in front of the water
                float2 bent = uv + slope * _Refraction * saturate(through * 0.8) / max(i.eyeDepth * 0.25, 1.0);
                float bentEye = LinearEyeDepth(SampleSceneDepth(bent), _ZBufferParams);
                if (bentEye > i.eyeDepth) { uv = bent; bedEye = bentEye; through = bentEye - i.eyeDepth; }
                float3 below = SampleSceneColor(uv);

                // where the eye's ray meets the bed, and how deep that is under the surface
                float3 bedWS = _WorldSpaceCameraPos + (i.positionWS - _WorldSpaceCameraPos) * (bedEye / max(i.eyeDepth, 1e-4));
                float deep = max(i.positionWS.y - bedWS.y, 0.0);

                // the sun on the surface here, and on the bed there (the roof's shadow lies on both)
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float inSun = sun.shadowAttenuation;
                float bedSun = MainLightRealtimeShadow(TransformWorldToShadowCoord(bedWS));
                float3 light = saturate(sun.color * 0.9 + _LuluShadeColor.rgb * 0.6);    // the hour

                // caustics: a moving net of light on the bed, strongest in the shallows, only in the sun
                float2 cp = bedWS.xz * 1.1;
                float ct = _Time.y * 0.35;
                float c1 = vnoise(cp + float2(ct, ct * 0.6)), c2 = vnoise(cp * 1.6 + float2(-ct * 0.8, ct) + 5.7);
                float net = pow(saturate(1.0 - abs(c1 - c2) * 2.6), 6.0);
                below += below * net * _Caustics * bedSun * exp(-deep * 0.45) * step(0.02, through);

                // water takes its own colour with distance travelled through it (the eye's ray, and the light's way down)
                // (by how DEEP the bed is there, not by how long the eye's slanting ray is: from the boat's low camera
                // every ray is five or six metres long and the first try, run river1, was one opaque grey-green from
                // bank to bank. Painted this way a shallow reads as a shallow from any angle.)
                float body = 1.0 - exp(-(deep * 2.0 + min(through, deep * 3.0) * 0.25) * 0.6931 / max(_Clarity * 2.0, 0.01));
                float3 own = _DeepColor.rgb * light * lerp(_InShadow.rgb, float3(1, 1, 1), bedSun * 0.6 + inSun * 0.4);
                float3 col = lerp(below * _BaseColor.rgb, own, body);

                // a pale line where the water thins out against a bank, a stone, a stem
                // (a thin line: at 10 cm it also whitened the few centimetres of water standing in the boat, and the
                // inside of the hull looked grey)
                float shore = (1.0 - smoothstep(0.0, 0.035, through)) * step(0.001, through);
                // (0.1, was 0.3: it drew the shore as a line, and the shore is to have none; Roma, 2026-11-12)
                col = lerp(col, _CrestColor.rgb * light, shore * 0.1);

                // ---- the surface ----
                float fres = 0.02 + 0.98 * pow(1.0 - saturate(dot(n, view)), 5.0);
                // what it mirrors: the sky, or under a roof of leaves the air's own colour (TimeOfDay sets both)
                float3 mirror = lerp(_LuluSkyColor.rgb, _LuluAerial.rgb, 0.45) * lerp(0.7, 1.0, inSun) * light;
                col = lerp(col, mirror, saturate(fres * _SkyAtGrazing));

                // glints: hard white sparks where a ripple throws the sun at the eye
                float3 hv = normalize(sun.direction + view);
                float spec = pow(saturate(dot(n, hv)), 260.0);
                float spark = smoothstep(0.35, 0.6, spec) + smoothstep(0.55, 0.9, vnoise(i.positionWS.xz * 9.0 + _Time.y * 1.3)) * pow(saturate(dot(n, hv)), 40.0);
                col += _CrestColor.rgb * sun.color * spark * _Crest * 1.6 * inSun;

                // ---- the painted water (the Blender river) ----
                // (into the pool at the tower's foot the painted water gives way to the clear water of the disc)
                float painted = _Painted * (1.0 - smoothstep(_PaintFadeZ.x, _PaintFadeZ.y, i.positionWS.z));
                if (painted > 0.001)
                {
                    float2 xz = i.positionWS.xz;
                    // the fifth version's water: one milky turquoise, paler strokes drawn out along the stream
                    float sn = LRnoise(float3(xz.x, xz.y / max(_StrokeStretch, 0.01), 0.0) * 1.1, 2.0);
                    float3 paint = lerp(_PaintBase.rgb, _PaintStroke.rgb, LRramp(sn, _StrokeThr - 0.01, _StrokeThr + 0.01) * _Strokes * lerp(1.0, _RiverWaterC.y, _LuluRiverLit));
                    // soft clouds in the water's plane, half to the deeper teal, half to the pale; gone far off
                    float cl = LRnoise(float3(xz / max(_CloudSize, 0.1), 0.0), 1.0);
                    float farK = LRramp(dist, _CloudFar * 0.5, _CloudFar, _Cloud, 0.0);
                    paint = lerp(paint, _PaintDeep.rgb, LRramp(cl, 0.5, 0.68) * farK);
                    paint = lerp(paint, _PaintStroke.rgb, LRramp(cl, 0.5, 0.32) * farK);
                    // deeper along the bank: where the bed comes up (the depth texture says how deep it is here)
                    paint = lerp(paint, _PaintDeep.rgb, LRramp(deep, _ShoreDepth, 0.05) * _ShoreDeep * step(0.001, through));
                    // (§11, 2nd pass) in real light the water's own colour goes towards a deep still blue-green (water.deep), under
                    // the reflection, so the leaves and flowers in it stay as strong
                    paint = lerp(paint, _RiverWaterDeep.rgb, _RiverWaterB.z * _LuluRiverLit);
                    // the dark things just under the surface (stems going down, fish) show through, deep teal, fading
                    // with depth: in the Blender river that is where the reflections of the stems lie
                    float lw = dot(paint, float3(0.2126, 0.7152, 0.0722)), lb = dot(below, float3(0.2126, 0.7152, 0.0722));
                    float dk = saturate((lw - lb) / max(lw, 1e-3)) * exp(-through * _DarkFade);
                    paint = lerp(paint, _DarkColour.rgb, saturate(dk * 1.4) * _DarkThrough);
                    // the painted reflection: the mirrored camera's picture at this place on screen (u mirrored), pushed
                    // sideways by ripple bands, softened more down than across, dragged down, repainted in the water's
                    // two colours by brightness, pulled to the water, fainter near the camera and in the middle of the
                    // stream. Mixed as on screen (gamma 2.2), not in linear light, or the darks hardly show.
                    float reflK = _Refl * _LuluReflOn * lerp(1.0, _RiverWaterB.y, _LuluRiverLit);
                    if (reflK > 0.001)
                    {
                        float4 sp = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                        float2 suv = sp.xy / sp.w;
                        float2 px = float2(1.0 / 1920.0, 1.0 / 1080.0);
                        bool oldRefl = _LuluReflOld > 0.5;      // (test only: the stage-2 reflection, for side-by-side pictures)
                        float2 ruv;
                        float3 r0;
                        // a per-pixel offset (interleaved gradient noise) for the blur's and the drag's taps: fixed taps
                        // laid copies of a bright reflection in rows every few px (the "steps"); jittered, they melt
                        float ign = oldRefl ? 0.0 : frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                        #define REFL_AT(o) SAMPLE_TEXTURE2D_LOD(_LuluReflTex, sampler_LuluReflTex, ruv + (o), 0).rgb
                        if (oldRefl)
                        {
                            float rip = LRnoise(float3(xz.x / 5.0, (xz.y + _Time.y * 0.15) / 1.2, 3.1), 1.0);
                            ruv = float2(1.0 - suv.x + (rip - 0.5) * 4.0 * 8.0 * px.x, suv.y);
                            r0 = (REFL_AT(0) * 2.0 + REFL_AT(float2(1.0 * px.x, 0)) + REFL_AT(float2(-1.0 * px.x, 0))
                                + REFL_AT(float2(0, 2.5 * px.y)) * 1.5 + REFL_AT(float2(0, -2.5 * px.y)) * 1.5) / 7.0;
                        }
                        else
                        {
                            // two layers of ripple, long along the stream so the push changes slowly down the picture: a
                            // stem's reflection bends as one line instead of breaking into steps (stage 3a)
                            float rip1 = LRnoise(float3(xz.x / max(_ReflWobbleLen.x, 0.01), (xz.y + _Time.y * _ReflWobbleSpeed) / max(_ReflWobbleLen.y, 0.01), 3.1), 1.0);
                            float rip2 = LRnoise(float3(xz.x / max(_ReflWobbleLen2.x, 0.01), (xz.y - _Time.y * _ReflWobbleSpeed * 1.3) / max(_ReflWobbleLen2.y, 0.01), 8.7), 1.0);
                            ruv = float2(1.0 - suv.x + ((rip1 - 0.5) * _ReflWobble + (rip2 - 0.5) * _ReflWobble2) * 4.0 * px.x, suv.y);
                            // softened more down than across: seven taps down, five across (stage 3b: two each side
                            // across, so a leaf's straight side in the reflection is a soft edge, not a cut)
                            float3 acc = REFL_AT(0) * 0.18;
                            [unroll] for (int a = 1; a <= 2; a++)
                            {
                                float wa = a == 1 ? 0.12 : 0.07;
                                float ao = _ReflBlur.x * (a - 0.5 + ign) * px.x;
                                acc += (REFL_AT(float2(ao, 0)) + REFL_AT(float2(-ao, 0))) * wa;
                            }
                            [unroll] for (int b = 1; b <= 3; b++)
                            {
                                float wb = b == 1 ? 0.10 : b == 2 ? 0.07 : 0.04;
                                float bo = _ReflBlur.y * (b - 0.5 + ign) * px.y;
                                acc += (REFL_AT(float2(0, bo)) + REFL_AT(float2(0, -bo))) * wb;
                            }
                            r0 = acc / 0.98;
                        }
                        r0 = pow(max(r0, 0.0), 1.0 / 2.2);
                        float3 refl = r0;
                        // dragged down: what is above this point on screen runs down into it, fading over _ReflDrag
                        float drag = oldRefl ? 40.0 : _ReflDrag;
                        // (stage 3b) its length changes along the water, so the lower ends of the dragged shapes are
                        // ragged vertical strokes, not one straight cut; and each tap is a hair to one side or the other
                        float dragSide = 0.0;
                        if (!oldRefl)
                        {
                            drag *= lerp(1.0 - _ReflDragVary, 1.0 + _ReflDragVary, LRnoise(float3(xz.x * 2.3, xz.y * 0.35, 4.7), 1.0));
                            dragSide = (ign - 0.5) * 2.0 * _ReflBlur.x * px.x;
                        }
                        [unroll] for (int k = 1; k <= 6; k++)
                        {
                            float kk = k - ign;
                            float3 s = pow(max(REFL_AT(float2(dragSide * ((k & 1) ? 1.0 : -1.0), drag * px.y * kk / 6.0)), 0.0), 1.0 / 2.2);
                            float wgt = pow(saturate(1.0 - kk / 7.0), _ReflDragFade);
                            refl = min(refl, lerp(r0, s, wgt));
                        }
                        #undef REFL_AT
                        float3 water_g = pow(max(paint, 0.0), 1.0 / 2.2);
                        float bw = dot(refl, float3(0.2126, 0.7152, 0.0722));
                        float3 mono = lerp(pow(max(_ReflDark.rgb, 0.0), 1.0 / 2.2), pow(max(_ReflLight.rgb, 0.0), 1.0 / 2.2), LRramp(bw, _ReflMonoRange.x, _ReflMonoRange.y));
                        refl = lerp(refl, mono, _ReflMono);
                        refl = lerp(refl, water_g, _ReflToward);
                        // how far across the stream: 0 in its middle, 1 at the bank (RiverCourse, as a strip of texels)
                        float4 rc = SAMPLE_TEXTURE2D_LOD(_LuluRiverCourse, sampler_LuluRiverCourse, float2((xz.y - _LuluRiverCourseZ.x + 0.5) / max(_LuluRiverCourseZ.z, 1.0), 0.5), 0);
                        float acr = (xz.x - rc.r) * rc.a;
                        float across01 = saturate(abs(acr) / max(acr < 0.0 ? rc.g : rc.b, 0.5));
                        float nearK = LRramp(dist, _ReflNear.x, _ReflNear.y, 1.0 - _ReflNearFade, 1.0);
                        float openK = LRramp(across01, 0.25, 1.0, 1.0 - _ReflOpenFade, 1.0);
                        paint = pow(max(lerp(water_g, refl, saturate(nearK * openK * reflK)), 0.0), 2.2);
                    }
                    // pale horizontal streaks over it all, laid along world x (across the stream: they stay put when the
                    // camera turns, unlike the Blender picture's camera-axis streaks)
                    float stn = LRnoise(float3(xz.x / max(_StreakLen.x, 0.01), xz.y / max(_StreakLen.y, 0.01), 7.3), 1.0);
                    paint = lerp(paint, _PaintStroke.rgb, LRramp(stn, _StreakThr, _StreakThr + 0.10, 0.0, _Streaks * lerp(1.0, _RiverWaterC.x, _LuluRiverLit)));
                    // the dark under the low leaves (§9, DARK_WATER: deep teal; as in Blender after the reflection, before the grain)
                    paint = LRDark(paint, LRDarkAmount(i.positionWS, _LuluDarkD.y, true, false), _LuluDarkWaterColour.rgb, false);
                    // (§11) the real light: the painted water (its reflection and strokes) stands for the glass, darkened
                    // where a leaf's shadow lies (y) and under the roof (z); over it a share (x) of matte murk lit by the
                    // sun and the sky, which takes the shadows fully (cycles_kit.water_surface() + set_scatter())
                    if (_LuluRiverLit > 0.001)
                    {
                        float3 up = float3(0, 1, 0);
                        // (2nd pass) soft and faint: the water's own penumbra x water.shadow_soft, its depth x water.shadow_k
                        float sh = lerp(1.0, LRShadow(i.positionWS, up, _RiverWaterA.w), _RiverWaterB.w);
                        float cover = LRSkyCover(i.positionWS);
                        float3 irr = _RiverSunCol.rgb * saturate(_RiverSunDir.y) * sh + LRAmbient(up, i.positionWS);
                        float3 glass = paint * _RiverWaterTint.rgb * lerp(_RiverWaterA.y, 1.0, sh) * lerp(1.0, _RiverWaterA.z, cover);
                        float3 real = lerp(glass, _RiverWaterMurk.rgb * irr, _RiverWaterA.x);
                        paint = lerp(paint, real, _LuluRiverLit);
                    }
                    // (§11.8) the goldfish just under the surface show through (drawn before the water, opaque, so they are in
                    // the scene's colour under it); they fade by how deep they are, so the deep bed stays painted water
                    if (_RiverWaterD.x > 0.001 && through > 0.001)
                        paint = lerp(paint, below, _RiverWaterD.x * exp(-deep / max(_RiverWaterD.y, 0.01)));
                    // the grain (GRAIN*, water_grain()): fine pale specks in soft horizontal bands, only on the water. The
                    // water is drawn after the painterly pass (it is transparent), so the specks are not smeared by it.
                    float gMode = _LuluGrainOverride > 0.5 ? _LuluGrainOverride - 2.0 : _GrainWhere;    // -1 off, 0 screen, 1 surface
                    float grainK = _Grain * lerp(1.0, _RiverWaterB.x, _LuluRiverLit);
                    if (grainK > 0.001 && gMode > -0.5)
                    {
                        float speck = 0.0, band;
                        float k = max(_ScreenParams.x / 1920.0, 1e-3);
                        // the band field first (stage 3b): in band units (one band about 2 x 2 across), warped by a slower
                        // noise so the ends and edges wander (unwarped, the gradient noise's lattice showed as bricks), two
                        // octaves for a ragged edge, a wide soft threshold, and squared: most of a band is faint
                        float2 bp = gMode < 0.5 ? (i.positionCS.xy / k) / (2.0 * _GrainBand.xy) : xz / (2.0 * _GrainBandM.xy);
                        float2 warp = float2(LRnoise(float3(bp * 0.37, 11.3), 1.0), LRnoise(float3(bp * 0.37, 23.9), 1.0)) - 0.5;
                        bp += warp * _GrainBandWarp;
                        band = LRnoise(float3(bp, 5.0), 1.0);
                        band = LRramp((band - 0.5) * _GrainBandGain + 0.5, _GrainBandThr, _GrainBandThr + _GrainBandSoft);
                        band *= band;
                        // a speck's cell holds one with chance density x band: the band thins out to its edge instead of
                        // fading every speck to grey
                        float dens = _GrainDensity * band;
                        if (gMode < 0.5)
                        {
                            float2 refPx = i.positionCS.xy / k;
                            [unroll] for (int sy = 0; sy < 3; sy++)
                                [unroll] for (int sx = 0; sx < 3; sx++)
                                {
                                    float2 p = refPx + (float2(sx, sy) + 0.5 - 1.5) / (3.0 * k);
                                    int2 c = int2(floor(p / max(_GrainDot, 0.05)));
                                    float h = (LRpcg(asuint(c.x) * 1973u + LRpcg(asuint(c.y))) & 0xFFFFu) / 65535.0;
                                    speck += step(1.0 - dens, h);
                                }
                            speck /= 9.0;
                        }
                        else
                        {
                            // pinned to the water: each axis's cell is one of the two powers of two around _GrainDot px of
                            // that axis's reach on the water (one size for both axes drew dashes: the water is foreshortened
                            // along z). Which of the two is picked per fine cell, by chance in proportion (not blended as
                            // Blender does: blending the two left a faint haze instead of specks), so no seam where it changes
                            float2 reach = max(fwidth(xz) * 0.7, 1e-5);
                            float2 level = log2(max(reach * _GrainDot, 1e-5));
                            float2 l0 = floor(level), f = level - l0;
                            float2 cs0 = exp2(l0);
                            float2 dx = ddx(xz), dy = ddy(xz);
                            [unroll] for (int sy = 0; sy < 2; sy++)
                                [unroll] for (int sx = 0; sx < 2; sx++)
                                {
                                    float2 p = xz + dx * (sx * 0.5 - 0.25) + dy * (sy * 0.5 - 0.25);
                                    int2 c0 = int2(floor(p / cs0));
                                    uint hd = LRpcg(asuint(c0.x) * 7919u + LRpcg(asuint(c0.y) + 977u));
                                    float2 lv = step(float2(hd & 0xFFFFu, hd >> 16) / 65535.0, f);
                                    int2 c = int2(floor(p / (cs0 * exp2(lv))));
                                    uint salt = (uint)(l0.x + lv.x + 64.0) * 131u + (uint)(l0.y + lv.y + 64.0);
                                    float h = (LRpcg(asuint(c.x) * 1973u + LRpcg(asuint(c.y) + salt)) & 0xFFFFu) / 65535.0;
                                    speck += step(1.0 - dens, h) * 0.25;
                                }
                        }
                        float3 g = pow(max(paint, 0.0), 1.0 / 2.2);
                        g += (1.0 - g) * saturate(speck * _GrainWhite * grainK);
                        paint = pow(max(g, 0.0), 2.2);
                    }
                    col = lerp(col, paint, painted);
                }

                // the same air as everything else
                float3 toSurface = -toEye;
                float sunward = saturate(dot(toSurface / max(dist, 1e-4), normalize(_LuluSunDir.xyz)));
                float3 air = lerp(_LuluAerial.rgb, _LuluAerialSun.rgb, pow(sunward, 5.0) * _LuluAerialSun.a);
                float3 preAir = col;
                float airAmount = 1.0 - exp(-max(dist - _LuluMist.w, 0.0) * _LuluAerial.a);
                col = lerp(col, air, airAmount);
                col = lerp(col, LRDepth(col, dist), painted);
                col = lerp(col, LRNeutralInverse(col), _ScreenMatch * painted);
                // (§11) real light: the Blender stream's air instead (LRFinish's rule; _RiverAirB.y of it on the water)
                if (_LuluRiverLit > 0.001 && painted > 0.001)
                {
                    float3 r = lerp(preAir, air, airAmount * _RiverAirB.x);
                    r = LRAir(LRDepth(r, dist), i.positionWS, _RiverAirB.y);
                    col = lerp(col, r, _LuluRiverLit * painted);
                }
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
