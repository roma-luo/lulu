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
        _NSMaster ("restraint: x the sheen + glitter, y the specks, z the rim, w the grazing sheen (1 = Blender's)", Vector) = (1, 1, 1, 1)
        _NSAgg ("NightSand NSMoonGlintsAgg: x 1 = keep the sub-pixel glints as a fine shimmer (0 = the gorge's fade-out), y the fewest pixels a cell may span before it is coarsened, z the sheen's tip per facet, w how broken the sheen is (0 smooth .. 1)", Vector) = (1, 2, 0.25, 1)
        [Header(The sand answers the walk and the wind NightSand.hlsl NSTrail NSSlides NSWindDrift)]
        _NSTrail ("the trodden marks: x 1 = on, y the dents' depth (m), z the rims' height (share of the depth), w shown within (m)", Vector) = (1, 0.045, 0.4, 40)
        _NSTrailLook ("where trodden: x the ripples smoothed, y the glints put out (1: gone where half-trodden), z the pits a touch darker (share of the colour), w -", Vector) = (0.85, 1, 0.0, 0)
        _NSSlideK ("the sand a step lets go on a steep face: x 1 = on, y its head lighter (share of the colour), z the ripples smoothed under it, w its glints put out (the sand in motion is dull)", Vector) = (1, 0.5, 0.8, 1)
        _NSWind ("the wind's drift: x 1 = on, y direction (deg, as the ripples), z speed (m/s), w size of its light and dark (m)", Vector) = (1, 70, 1.4, 26)
        _NSDrift ("x amount (0.05 = +-5% of the colour), y how fast it changes shape (1/s), z how much it softens the ripples, w how much it veils the glints", Vector) = (0.045, 0.04, 0.15, 0.3)
        [Header(Light)]
        _Wrap ("light wrap", Range(0, 1)) = 0.05
        _ShadowK ("cast shadows received (the URP shadow map: Lulu, the gorge's rock; only near the camera, _ShadowNear)", Range(0, 1)) = 1
        _ShadowNear ("the URP shadow map counts fully nearer than y m, not at all past x m (beyond: the dunes' soft shadows alone)", Vector) = (30, 15, 0, 0)
        [NoScaleOffset] _Map ("cloud_map.exr: R = the final ground height (-100 behind the seam)", 2D) = "black" {}
        _Rect ("the map's rectangle: x0, z0 (desert-local), size (m); w the height bias (m)", Vector) = (-2600, -2600, 5200, 0.6)
        _TerrainShadow ("the dunes' moon shadows marched on the height map: x 1 = on, y half the moon lamp's angle (deg; MOON_LIGHT_ANGLE 14 / 2), z first step (m), w steps", Vector) = (1, 7, 6, 24)
        _Bright ("x all", Range(0, 3)) = 1
        _Air ("x the air (FOG_*)", Range(0, 2)) = 1
        _Debug ("debug: 0 off, 1 vertex colour, 2 light only, 3 the moon's shadow, 4 normal, 5 rippled normal, 6 the moon's glints only, 7 no air, 8 the walk's marks (r trodden, g dent, b rim + slides)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Ground1, _Ground2;
            float _Patch, _PatchScale, _ShoreDark, _Wrap, _ShadowK, _Bright, _Air, _Debug;
            float4 _ShadowNear, _Rect, _TerrainShadow;
            float4 _NSRipple, _NSRippleWavy, _NSRipple2, _NSRipple2Wavy, _NSRipple2Fade, _NSIrreg, _NSRippleK, _NSGrain, _NSShine, _NSShineCol;
            float4 _NSGlitter, _NSGlitA, _NSGlitB, _NSGlitR0, _NSGlitR1, _NSGlitR2, _NSSpark, _NSSparkK, _NSSparkFade, _NSSpark2, _NSSpark2R, _NSSparkCol;
            float4 _NSRim, _NSRimCol, _NSMaster, _NSAgg;
            float4 _NSTrail, _NSTrailLook, _NSSlideK, _NSWind, _NSDrift;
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
            #include "LuluGroove.hlsl"
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            // the walk's marks and slides (NightSandTrail.cs sets these globals; desert-local x, z)
            TEXTURE2D(_NDTrailTex); SAMPLER(sampler_NDTrailTex);
            float4 _NDTrailRect;            // x0, z0, size (m), 1 / texels; size 0 = no trail yet
            float4 _NDSlide[8], _NDSlideDir[8];
            float _NDSlideCount, _NDTime;

            // The dunes' shadows from the moon, soft as Blender's 14 deg lamp: a march towards it over the ground's height map
            // (the classic soft height-field shadow: the narrowest clearance over the distance, k = 1 / tan(half angle), so the
            // penumbra widens with the distance to what casts it). lp, L: desert-local. 1 lit .. 0 shaded.
            float TerrainShadow(float3 lp, float3 L)
            {
                if (_TerrainShadow.x < 0.5 || L.y <= 0.0) return 1.0;
                float k = 1.0 / tan(radians(max(_TerrainShadow.y, 0.1)));
                float t = max(_TerrainShadow.z, 0.5), res = 1.0;
                int n = (int)clamp(_TerrainShadow.w, 1.0, 48.0);
                [loop] for (int i = 0; i < 48; i++)
                {
                    if (i >= n) break;
                    float3 q = lp + L * t;
                    float2 uv = (q.xz - _Rect.xy) / max(_Rect.z, 1.0);
                    if (any(uv < 0.0) || any(uv > 1.0)) break;
                    float h = SAMPLE_TEXTURE2D_LOD(_Map, sampler_Map, uv, 0).r;
                    res = min(res, 0.5 + 0.5 * k * (q.y - h + _Rect.w) / t);
                    t *= 1.28;
                }
                float s = saturate(res);
                return s * s * (3.0 - 2.0 * s);
            }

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
                // the walk's marks, the slides, the wind's drift (NightSand.hlsl; each off by its own x)
                float4 tr = _NDTrailRect.z > 0.0 ? NSTrail(TEXTURE2D_ARGS(_NDTrailTex, sampler_NDTrailTex), lp, dist, _NDTrailRect, _NSTrail) : 0;
                float2 sl = _NSSlideK.x > 0.5 ? NSSlides(lp, _NDSlide, _NDSlideDir, (int)_NDSlideCount) : 0;
                float3 wd = NSWindDrift(lp, _NDTime, _NSWind, _NSDrift);
                col *= wd.x * (1.0 + sl.x * _NSSlideK.y) * (1.0 - saturate(-tr.z / max(_NSTrail.y, 1e-3)) * _NSTrailLook.z);
                // (Sound Garden, fluid: the gorge's mouth is this ground too) s3_sandwind's pale sand bands, s3_footsteps' rings
                // (LuluGroove.hlsl; their amounts are 0 outside the gorge's scene and before waking)
                float3 rings = LGStepRings(p.xz);
                float sandLay = LGSandBands(p) + rings.x;      // (laid over the finished colour below: LGSandLay)
                float soften = saturate(max(max(tr.w * _NSTrailLook.x, sl.y * _NSSlideK.z), wd.y));
                // the night sand (before any branch: its ripples take screen derivatives)
                NS_FROM_PROPS(NS)
                float3 nOS = normalize(TransformWorldToObjectDir(n, false));
                NSOut nso = NSRipples(lp, nOS, dist, max(1.0 - soften, 0.02), NS);
                if (_NSTrail.x > 0.5) nso.n = NSTurn(nso.n, tr.xy);
                float3 nb = normalize(TransformObjectToWorldDir(nso.n, true));
                if (rings.y != 0.0 || rings.z != 0.0) nb = normalize(nb - float3(rings.y, 0.0, rings.z));
                float3 V = normalize(_WorldSpaceCameraPos - p);
                float pixM = max(length(fwidth(p)), 1e-5);
                float3 em = 0;
                float2 dlx = ddx(lp.xz), dly = ddy(lp.xz);
                float4 jac = float4(dlx.x, dlx.y, dly.x, dly.y);
                if (!NDMirrorCamera()) em = NSMoonGlintsAgg(lp, nb, n, V, _GorgeSunDir.xyz, dist, 1.0, 1.0, pixM, NS, _NSAgg, jac);
                // trodden sand is dull: no fresh glints in a footprint (the glints are far over 1: halving them changes
                // nothing on screen, so they go out by half-trodden)
                em *= saturate(1.0 - 2.0 * tr.w * _NSTrailLook.y);
                em *= saturate(1.0 - sl.y * _NSSlideK.w) * wd.z;     // under a slide and under the wind's veil: fewer glints
                em *= LGInsectGlints(p);     // (Sound Garden, fluid: s4_insects) the glints going up and down in patches; 1 before waking
                float graze = NSGrazing(nb, V, 1.0, NS);
                float3 Ll = normalize(TransformWorldToObjectDir(_GorgeSunDir.xyz, false));
                float terrain = TerrainShadow(lp, Ll);
                float nearK = NKr(dist, _ShadowNear.x, _ShadowNear.y);
                float3 light = GZDirectS(nb, p, _Wrap, _ShadowK * nearK, terrain) + GZSkyLight(nb);
                float3 c = col * light * (1.0 + graze) + em;
                if (sandLay > 0.0) c = LGSandLay(c, sandLay, (GZDirectS(float3(0, 1, 0), p, 0.0, _ShadowK * nearK, terrain) + GZSkyLight(float3(0, 1, 0))) * _Bright);
                NK_SKY_FROM_ND_GLOBALS(SKY)
                if (_Debug < 6.5) c = NDAir(c, p, lp.y, SKY, _Air);
                if (_Debug > 0.5)
                {
                    int dbg = (int)round(_Debug);
                    if (dbg == 1) c = i.color.rgb;
                    else if (dbg == 2) c = light * 0.5;
                    else if (dbg == 3) c = (lerp(1.0, GZShadow(p, n), _ShadowK * nearK) * terrain).xxx;
                    else if (dbg == 4) c = n * 0.5 + 0.5;
                    else if (dbg == 5) c = nb * 0.5 + 0.5;
                    else if (dbg == 6) c = em;
                    else if (dbg == 8) c = float3(tr.w, saturate(-tr.z * 20.0), saturate(tr.z * 40.0)) + float3(0, 0, sl.x);
                }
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
