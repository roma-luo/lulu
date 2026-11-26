// The night desert's ground (50_NightDesert; Docs/NIGHTDESERT_UNITY_PLAN.md; Blender ground_material() + sand_surface()):
// two tones of sand in big soft patches leaning to violet, darker at the water, then the ending's night sand from
// NightSand.hlsl (the wind ripples and the grain turning the normal, the sheen, the glitter, the specks, the rim), lit by
// the moon (its shadow), the fill and the sky (Gorge.hlsl, the globals NightDesertDirector sets), then the ending's air.
// Vertex data (export_nightdesert.py): colour R shore (1 at the water), G the gorge's ground share at the seam, UV0 (x, z)
// desert-local. The mesh sits at the scene root's origin: object space IS desert-local.
Shader "Lulu/NightDesertGround"
{
    Properties
    {
        [Header(Sand colour)]
        _Ground1 ("GROUND_COLOUR, violet(GROUND_PURPLE) (as on screen)", Color) = (0.32, 0.29, 0.47, 1)
        _Ground2 ("GROUND_COLOUR2, violet (as on screen)", Color) = (0.23, 0.21, 0.38, 1)
        _Patch ("GROUND_VARIATION: how much the darker patches show", Range(0, 1)) = 0.6
        _PatchScale ("the patches' noise scale (per m; Blender 0.09)", Float) = 0.09
        _ShoreDark ("SHORE_DARK: how dark the sand goes at the water (vertex colour R)", Range(0, 1)) = 0.85
        [Header(Night sand NightSand.hlsl)]
        _NSRipple ("SAND_RIPPLE: x height (m), y crest to crest (m), z direction (deg, 0 = +x, 90 = +z), w SAND_RIPPLE_CONTOUR", Vector) = (0.045, 0.55, 70, 1.6)
        _NSRippleWavy ("x, y: SAND_RIPPLE_WAVY (m, over m); z, w: SAND_RIPPLE_FADE (full until, gone by; m)", Vector) = (1.6, 7, 10, 45)
        _NSRipple2 ("SAND_RIPPLE2: x height, y length, z direction; w the patches' seed", Vector) = (0.12, 2.6, 58, 5)
        _NSRipple2Wavy ("SAND_RIPPLE2_WAVY (m, over m)", Vector) = (5, 22, 0, 0)
        _NSRipple2Fade ("SAND_RIPPLE2_FADE (m): in from, full by, full until, gone by", Vector) = (15, 40, 150, 380)
        _NSIrreg ("x SAND_RIPPLE_IRREG, y SAND_RIPPLE_PATCH_SIZE (m), z..w SAND_RIPPLE_PATCH_CUT", Vector) = (0.45, 45, 0.43, 0.53)
        _NSRippleK ("x SAND_RIPPLE_PATCH, y x every ripple's height, z fewest pixels a ripple may span, w x the grain", Vector) = (1, 1, 4, 1)
        _NSGrain ("SAND_GRAIN: x height (m), y per m, z..w full until, gone by (m)", Vector) = (0.012, 60, 3, 30)
        _NSShine ("x SAND_SHINE, y SAND_SHINE_POW, z GROUND_SHEEN", Vector) = (0.35, 40, 0.2, 0)
        _NSShineCol ("SAND_SHINE_COLOUR", Color) = (0.42, 0.52, 1, 1)
        _NSGlitter ("x GLITTER, y GLITTER_SPREAD, z GLITTER_POW, w GLITTER_SIZE", Vector) = (0.8, 0.7, 120, 0.3)
        _NSGlitA ("GLITTER_LAYERS 0 and 1: (grains per m, brightness) x2", Vector) = (70, 22, 16, 16)
        _NSGlitB ("GLITTER_LAYERS 2: (grains per m, brightness)", Vector) = (3.5, 12, 0, 0)
        _NSGlitR0 ("layer 0, m from the camera: in from, full by, full until, gone by", Vector) = (0, 0, 8, 22)
        _NSGlitR1 ("layer 1", Vector) = (6, 16, 45, 110)
        _NSGlitR2 ("layer 2", Vector) = (40, 90, 260, 520)
        _NSSpark ("SPARK_*: per m, share of cells, radius (share of a cell), brightness", Vector) = (34, 0.5, 0.22, 7)
        _NSSparkK ("x SPARK_MOON, y SPARK_FACING, z SPARK_STRIP (m), w the moon's elevation (deg)", Vector) = (0.9, 0.06, 6.5, 16.6)
        _NSSparkFade ("SPARK_FADE: full until, gone by (m)", Vector) = (6, 24, 0, 0)
        _NSSpark2 ("SPARK2_*: per m, share, radius, brightness", Vector) = (6, 0.4, 0.2, 4)
        _NSSpark2R ("SPARK2_RANGE: in from, full by, gone by (m)", Vector) = (14, 30, 220, 0)
        _NSSparkCol ("SPARK_COLOUR (also the glitter's)", Color) = (0.62, 0.68, 1, 1)
        _NSRim ("GROUND_RIM: x amount, y width, z..w none nearer than, full by (m)", Vector) = (0.6, 0.08, 8, 20)
        _NSRimCol ("GROUND_RIM_COLOUR", Color) = (0.45, 0.52, 1, 1)
        _NSMaster ("restraint: x the sheen + glitter, y the specks, z the rim, w the grazing sheen (1 = Blender's)", Vector) = (0.4, 0.35, 1, 1)
        [Header(Light)]
        _Wrap ("light wrap", Range(0, 1)) = 0.05
        _ShadowK ("cast shadows received", Range(0, 1)) = 1
        _Bright ("x all", Range(0, 3)) = 1
        _Air ("x the air (FOG_*)", Range(0, 2)) = 1
        _Debug ("debug: 0 off, 1 vertex colour, 2 light only, 3 the moon's shadow, 4 normal, 5 rippled normal, 6 the moon's glints only, 7 no air", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Ground1, _Ground2;
            float _Patch, _PatchScale, _ShoreDark, _Wrap, _ShadowK, _Bright, _Air, _Debug;
            float4 _NSRipple, _NSRippleWavy, _NSRipple2, _NSRipple2Wavy, _NSRipple2Fade, _NSIrreg, _NSRippleK, _NSGrain, _NSShine, _NSShineCol;
            float4 _NSGlitter, _NSGlitA, _NSGlitB, _NSGlitR0, _NSGlitR1, _NSGlitR2, _NSSpark, _NSSparkK, _NSSparkFade, _NSSpark2, _NSSpark2R, _NSSparkCol;
            float4 _NSRim, _NSRimCol, _NSMaster;
        CBUFFER_END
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
            #include "NightSky.hlsl"
            #include "NightDesert.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float4 color : COLOR; float3 localPos : TEXCOORD2;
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
                o.localPos = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 p = i.positionWS;
                float3 lp = i.localPos;
                float dist = length(p - _WorldSpaceCameraPos);
                // the sand's colour: two tones in big soft patches (Blender noise(pos, 0.09, 3) in its own (x, y, z) order)
                float patch = NKr(GZfbmB(float3(lp.x, lp.z, lp.y) * _PatchScale, 3.0), 0.38, 0.65) * _Patch;
                float3 col = lerp(_Ground1.rgb, _Ground2.rgb, patch);
                col *= 1.0 - saturate(i.color.r) * _ShoreDark;
                col *= _Bright;
                // the night sand (before any branch: its ripples take screen derivatives)
                NS_FROM_PROPS(NS)
                float3 nOS = normalize(TransformWorldToObjectDir(n, false));
                NSOut nso = NSRipples(lp, nOS, dist, 1.0, NS);
                float3 nb = normalize(TransformObjectToWorldDir(nso.n, true));
                float3 V = normalize(_WorldSpaceCameraPos - p);
                float pixM = max(length(fwidth(p)), 1e-5);
                float3 em = 0;
                if (!NDMirrorCamera()) em = NSMoonGlints(lp, nb, n, V, _GorgeSunDir.xyz, dist, 1.0, 1.0, pixM, NS);
                float graze = NSGrazing(nb, V, 1.0, NS);
                float3 light = GZDirect(nb, p, _Wrap, _ShadowK) + GZSkyLight(nb);
                float3 c = col * light * (1.0 + graze) + em;
                NK_SKY_FROM_ND_GLOBALS(SKY)
                if (_Debug < 6.5) c = NDAir(c, p, lp.y, SKY, _Air);
                if (_Debug > 0.5)
                {
                    int dbg = (int)round(_Debug);
                    if (dbg == 1) c = i.color.rgb;
                    else if (dbg == 2) c = light * 0.5;
                    else if (dbg == 3) c = GZShadow(p, n).xxx;
                    else if (dbg == 4) c = n * 0.5 + 0.5;
                    else if (dbg == 5) c = nb * 0.5 + 0.5;
                    else if (dbg == 6) c = em;
                }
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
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
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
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
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
