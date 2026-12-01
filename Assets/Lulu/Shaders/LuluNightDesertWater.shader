// The night desert's lake (50_NightDesert; Blender water_material() + moon_path()): a still dark mirror. Its own colour
// (WATER_COLOUR, lit as a diffuse face) and, by Fresnel (IOR 1.333), WATER_REFLECT of what the mirror sees: the lake's
// planar mirror (GorgeReflection configured as _NightReflTex / _NightReflOn by NightDesertDirector; without it, the
// sky's colour). On top, the moonlight path, worked out from the view direction alone as in Blender (PATH_*): narrow
// and bright far off, wider towards the eye, broken into glints by a ripple pattern fixed on the water. Opaque: the
// lake is a metre deep and only seen as darkness. The disc sits at the scene root's origin: object space = desert-local.
Shader "Lulu/NightDesertWater"
{
    Properties
    {
        _WaterColour ("WATER_COLOUR (as on screen)", Color) = (0.016, 0.018, 0.09, 1)
        _Reflect ("WATER_REFLECT: the mirror's strength", Range(0, 1)) = 0.38
        _MirrorK ("x the planar mirror (0 = the sky's colour only)", Range(0, 2)) = 1
        _GlintColour ("GLINT_COLOUR: the moonlight path's colour (as on screen)", Color) = (0.62, 0.7, 1, 1)
        _PathA ("PATH_BRIGHT, PATH_TILT (deg), PATH_WIDTH_MIN (deg), PATH_REACH (deg)", Vector) = (1.25, 16, 0.35, 9)
        _PathB ("PATH_FAR_GAIN, PATH_FAR_DEP (deg), PATH_EDGE, PATH_EDGE_BREAK", Vector) = (1.2, 4, 0.7, 1)
        _PathC ("PATH_STREAK (m), PATH_STREAK_CUT, PATH_DASH (m), unused", Vector) = (0.5, 0.56, 1.6, 0)
        _PathFill ("PATH_FILL_NEAR, PATH_FILL_FAR, PATH_FILL_DIST (m: near, far)", Vector) = (0.07, 0.6, 40, 420)
        _Moon ("MOON_AZ, MOON_EL (deg, desert frame)", Vector) = (22, 16.6, 0, 0)
        _PathK ("x the moonlight path", Range(0, 3)) = 1
        _Air ("x the air on the water (Blender WATER_FOG: 0)", Range(0, 2)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Gorge.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _WaterColour, _GlintColour, _PathA, _PathB, _PathC, _PathFill, _Moon;
                float _Reflect, _MirrorK, _PathK, _Air;
            CBUFFER_END
            #include "NightSky.hlsl"
            #include "NightDesert.hlsl"
            #include "LuluGroove.hlsl"
            TEXTURE2D(_NightReflTex); SAMPLER(sampler_NightReflTex);
            float _NightReflBlur;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 localPos : TEXCOORD1; float4 screen : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.localPos = v.positionOS.xyz;
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            // moon_path(): the strength of the moonlight path here (V: towards the eye, Blender frame; posB: the point, Blender frame)
            float MoonPath(float3 V, float3 posB, float dist)
            {
                float vx = -V.x, vy = -V.y;
                float az = degrees(atan2(vx, vy));
                float hl = sqrt(vx * vx + vy * vy);
                float dep = degrees(atan2(V.z, hl));                 // degrees below level
                float da = az - _Moon.x;
                da = da - 360.0 * floor((da + 180.0) / 360.0);       // -180 .. 180
                float half_ = max(tan(radians(dep)) * 2.0 * _PathA.y, _PathA.z);
                float q = abs(da) / half_;
                float streaks = NKr(GZfbmB(posB * float3(1.0 / max(_PathC.z, 1e-3), 1.0 / max(_PathC.x, 1e-3), 1.0), 3.0), _PathC.y, min(1.0, _PathC.y + 0.12));
                float rag = (0.5 - streaks) * _PathB.w * _PathB.z;
                float side = NKr(q + rag, 1.0, 1.0 - _PathB.z);
                float along = NKr(dep, _Moon.y + _PathA.w, _Moon.y);
                float far = 1.0 + NKr(dep, _PathB.y, 0.0) * _PathB.x;
                float fill = lerp(_PathFill.x, _PathFill.y, NKr(dist, _PathFill.z, _PathFill.w));
                float body = fill + streaks * (1.0 - fill);
                return side * along * far * body * _PathA.x;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float3 Vw = normalize(_WorldSpaceCameraPos - p);
                float3 n = float3(0, 1, 0);
                // (Sound Garden, fluid: s4_ripples) a wide low swell on the bar, rings going out from where it was collected:
                // it only turns the mirror's normal, pushes the reflection and lights the moonlight path on its crests
                // (LuluGroove.hlsl LGNightSwell; 0 before waking)
                float4 swell = LGNightSwell(p);
                if (swell.x != 0.0 || swell.y != 0.0) n = normalize(float3(-swell.x * _LuluGrooveNightA.x, 1.0, -swell.y * _LuluGrooveNightA.x));
                float dist = length(p - _WorldSpaceCameraPos);
                float cosv = saturate(dot(n, Vw));
                // Fresnel of water (IOR 1.333), Schlick's
                float F = 0.02 + 0.98 * pow(1.0 - cosv, 5.0);
                float3 body = _WaterColour.rgb * (GZDirect(n, p, 0.0, 1.0) + GZSkyLight(n));
                NK_SKY_FROM_ND_GLOBALS(SKY)
                float3 rB = NDToBlender(reflect(-Vw, n));
                float3 refl = NKSkyColour(normalize(float3(rB.x, rB.y, abs(rB.z))), SKY);
                float kp = saturate(_NightReflOn) * _MirrorK;
                if (kp > 0.0)
                {
                    float2 su = i.screen.xy / i.screen.w;
                    float2 ruv = float2(1.0 - su.x, su.y);
                    if (swell.x != 0.0 || swell.y != 0.0) ruv += float2(swell.x, -swell.y) * _LuluGrooveNightB.z / 1080.0 * float2(_ScreenParams.y / max(_ScreenParams.x, 1.0), 1.0);
                    // a touch of the water's roughness (WATER_ROUGH): six taps over _NightReflBlur texels, wider sideways
                    float2 tx = _NightReflBlur / max(_ScreenParams.xy, 1.0);
                    float3 mirror = SAMPLE_TEXTURE2D_LOD(_NightReflTex, sampler_NightReflTex, ruv, 0).rgb * 0.25;
                    mirror += SAMPLE_TEXTURE2D_LOD(_NightReflTex, sampler_NightReflTex, ruv + tx * float2(1.6, 0.4), 0).rgb * 0.15;
                    mirror += SAMPLE_TEXTURE2D_LOD(_NightReflTex, sampler_NightReflTex, ruv + tx * float2(-1.6, -0.4), 0).rgb * 0.15;
                    mirror += SAMPLE_TEXTURE2D_LOD(_NightReflTex, sampler_NightReflTex, ruv + tx * float2(0.6, -0.9), 0).rgb * 0.15;
                    mirror += SAMPLE_TEXTURE2D_LOD(_NightReflTex, sampler_NightReflTex, ruv + tx * float2(-0.6, 0.9), 0).rgb * 0.15;
                    mirror += SAMPLE_TEXTURE2D_LOD(_NightReflTex, sampler_NightReflTex, ruv + tx * float2(3.0, 0.0), 0).rgb * 0.075;
                    mirror += SAMPLE_TEXTURE2D_LOD(_NightReflTex, sampler_NightReflTex, ruv + tx * float2(-3.0, 0.0), 0).rgb * 0.075;
                    refl = lerp(refl, mirror, saturate(kp));
                }
                float3 c = (1.0 - F) * body + F * _Reflect * refl;
                float3 lp = i.localPos;
                float path = MoonPath(NDToBlender(Vw), float3(lp.x, lp.z, lp.y), dist) * _PathK;
                if (any(swell != 0)) path = path * max(0.0, 1.0 + swell.z * _LuluGrooveNightA.y) + swell.w;
                c += _GlintColour.rgb * path;
                if (_Air > 0.0) c = NDAir(c, p, 0.0, SKY, _Air);
                return half4(c, 1);
            }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
