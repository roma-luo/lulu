// Lulu's one surface shader (Docs/art/STYLE.md §2, §3): cel shading that reads like thick gouache.
//   · two or three soft bands of light, no outline;
//   · shadows are never grey: they take the sky's colour, pushed towards blue-violet (set by TimeOfDay);
//   · a faint brush noise in world space breaks up the big flat colours;
//   · an optional glint (sand, shallow water) that sparkles as the eye moves, kept restrained;
//   · fog is half the look: distance fog plus a low ground mist, both the colour of the horizon.
// Vertex colour multiplies the base colour: the Blender models carry their palette in vertex colour.
Shader "Lulu/Toon"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.8, 0.8, 0.8, 1)
        _BaseMap ("Colour map (optional)", 2D) = "white" {}
        _ShadeTint ("Shadow tint (multiplies the sky's shade colour)", Color) = (1, 1, 1, 1)
        _Bands ("Bands of light (2 or 3)", Range(2, 3)) = 3
        _BandSoftness ("Softness of the band edges", Range(0.005, 0.5)) = 0.09
        _Wrap ("Light wraps round the form", Range(0, 1)) = 0.35
        _BrushStrength ("Brush noise strength", Range(0, 0.3)) = 0.06
        _BrushScale ("Brush noise size (per metre)", Float) = 0.9
        _Patch ("Painted patches: hard-edged blotches of lighter and darker (plants)", Range(0, 0.6)) = 0
        _Glint ("Glint strength (sand, shallow water)", Range(0, 2)) = 0
        _GlintScale ("Glint grain (per metre)", Float) = 40
        _Rim ("Sky light on the edges", Range(0, 1)) = 0.15
        _ShadeDeepen ("Shadows deepen and saturate (0 = the plain shadow colour)", Range(0, 1)) = 0.35
        _SandContrast ("Sand: flatten the normal and steepen the light (dunes)", Range(0, 1)) = 0
        _Translucency ("Light through the leaf, seen from its shaded side", Range(0, 2)) = 0
        _TransTint ("Colour of that light", Color) = (1.0, 0.95, 0.55, 1)
        _AirMax ("The most the air can take of it (1 = like everything; the tower: less)", Range(0, 1)) = 1
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _Hero ("Hero (set per renderer by RiverLife: the boat, oars, Lulu, the dog; acts only while _LuluHero.x > 0)", Range(0, 1)) = 0
        _Smoothness ("(unused, kept so old materials load)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _PetalHead ("(river, set at run time) a flower's heart (xyz) and its petals' length (w; 0 = not a flower)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _ShadeTint;
            float4 _EmissionColor;
            float _Bands, _BandSoftness, _Wrap, _BrushStrength, _BrushScale, _Glint, _GlintScale, _Rim, _Smoothness, _Cull;
            float4 _TransTint;
            float _ShadeDeepen, _Translucency, _SandContrast, _Patch, _AirMax, _Hero;
            float4 _PetalHead;
        CBUFFER_END
        // x: how far the heroes are painted flat instead of lit (RiverLife sets it on the river, 0 everywhere else);
        // y: their shaded side as a share of their own colour (the Blender river paints them flat, a little form only)
        float4 _LuluHero;
        // (the stream, Docs/RIVER_PORT_PLAN.md §11.7) x: how far the cast shadow is the stream's soft one (LRShadow), y: how far the
        // air is the stream's (LRAir), z: x the soft shadow's radius. Set by RiverLight only while the river chapter is lit for
        // real; 0 everywhere else (never set = 0), and at 0 the code below is skipped: the output is exactly as before.
        // w: the soft shadow's taps (whole part) and jitter (fraction x 2).
        float4 _LuluToonRiver;
        // set every frame by TimeOfDay for the whole world
        float4 _LuluShadeColor;      // what a shadow looks like right now: the sky, towards blue-violet
        float4 _LuluSkyColor;        // the sky overhead (rim light)
        float4 _LuluMist;            // x: height the ground mist reaches, y: its strength, z: 1 / falloff
        // Aerial perspective, the thing that makes depth (Docs/art/LOOK_STUDY.md): with distance every surface goes
        // towards one colour of air, and towards the sun that air glows. rgb = the colour, a = density per metre.
        float4 _LuluAerial;
        float4 _LuluAerialSun;       // rgb = the glow towards the sun, a = how much of it
        float4 _LuluSunDir;          // xyz = towards the sun

        // The air between the eye and a surface. Shared by every Lulu shader so that water, leaves and stone all
        // sink into the same haze.
        float3 LuluAerial(float3 col, float3 positionWS)
        {
            float3 toSurface = positionWS - _WorldSpaceCameraPos;
            float dist = length(toSurface);
            // the first metres are clear (_LuluMist.w): what is near stays dark and saturated, and frames the rest
            float amount = 1.0 - exp(-max(dist - _LuluMist.w, 0.0) * _LuluAerial.a);
            float towardsSun = saturate(dot(toSurface / max(dist, 1e-4), normalize(_LuluSunDir.xyz)));
            float3 air = lerp(_LuluAerial.rgb, _LuluAerialSun.rgb, pow(towardsSun, 5.0) * _LuluAerialSun.a);
            return lerp(col, air, amount);
        }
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _EMISSION     // multi_compile, not shader_feature: materials made at run time switch it on
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LuluRiver.hlsl"
            #include "LuluRiverLight.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float4 color : COLOR; float2 uv : TEXCOORD2; float fog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // cheap value noise, enough for brush marks and glints
            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            // light quantised into soft bands: 0 = in shade, 1 = fully lit
            float bands(float x)
            {
                float n = round(_Bands) - 1.0;                 // steps between the bands
                float s = x * n;
                float base = floor(s);
                float edge = smoothstep(0.5 - _BandSoftness * n, 0.5 + _BandSoftness * n, s - base);
                return saturate((base + edge) / n);
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 view = normalize(_WorldSpaceCameraPos - i.positionWS);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                // vertex colour is painted as it looks on screen (sRGB), like a material colour: bring it to linear
                float3 albedo = _BaseColor.rgb * tex.rgb * SRGBToLinear(i.color.rgb);

                // brush: broad strokes along the surface, in world space so they stay put
                float3 wp = i.positionWS * _BrushScale;
                float3 an = abs(n);
                float2 buv = an.y > 0.6 ? wp.xz : (an.x > an.z ? wp.zy : wp.xy);
                float brush = noise2(buv * float2(1.0, 2.6)) * 0.65 + noise2(buv * float2(3.1, 7.3) + 11.0) * 0.35;
                albedo *= 1.0 + (brush - 0.5) * 2.0 * _BrushStrength;
                // Painted patches (Docs/art/LOOK_STUDY.md: the reference scene's materials are a noise pushed through
                // a colour ramp of hard steps). A slow noise cut into three flat levels with crisp edges: a leaf is
                // two or three blotches of one green, in shade as well as in light, never one smooth gradient.
                float patch = 0.0;
                if (_Patch > 0.001)
                {
                    float pn = noise2(buv * float2(0.55, 0.9) + 5.3) * 0.6 + noise2(buv * float2(1.5, 2.1) + 17.0) * 0.4;
                    patch = (smoothstep(0.40, 0.415, pn) + smoothstep(0.58, 0.595, pn)) * 0.5 - 0.5;      // −0.5, 0, +0.5
                    albedo *= 1.0 + patch * _Patch;
                }

                // one main light, banded, with the cast shadow folded into the bands
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                // (the stream, §11.7) its soft shadow instead of URP's hard one, as far as _LuluToonRiver.x says (0 elsewhere)
                if (_LuluToonRiver.x > 0.001)
                    light.shadowAttenuation = lerp(light.shadowAttenuation, LRShadowEx(i.positionWS, dot(n, light.direction) >= 0.0 ? n : -n, _LuluToonRiver.z, floor(_LuluToonRiver.w), frac(_LuluToonRiver.w) * 2.0), _LuluToonRiver.x);
                // Sand (Journey's "diffuse contrast": Edwards, GDC 2013): the normal is flattened towards the
                // horizontal before lighting and the result steepened, so a gentle dune under a low sun still has a
                // clear lit face and a clear shaded face. On a plain Lambert slope they are almost the same grey.
                float3 nl = normalize(n * float3(1.0, lerp(1.0, 0.3, _SandContrast), 1.0));
                float ndl = dot(nl, light.direction) * lerp(1.0, 3.0, _SandContrast);
                float lit = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                lit = min(lit, lerp(0.0, 1.0, light.shadowAttenuation) + 0.0001) ;
                // the band edge follows the brush a little, and on plants the patches push it about: the line between
                // light and shade on a leaf is a ragged painted edge, not the curve of the mesh
                lit = bands(lit + (brush - 0.5) * _BrushStrength + patch * _Patch * 0.7);

                // a cast shadow is a little deeper than the unlit side of a form: under the dome, under the lotus
                // roof, the world gets heavier without going grey
                float3 shade = _LuluShadeColor.rgb * _ShadeTint.rgb * lerp(0.8, 1.0, light.shadowAttenuation);
                float3 lightCol = light.color.rgb * light.distanceAttenuation;
                // In shade a colour does not only get darker, it gets deeper: more saturated, a step down in value
                // (the reference's darks are deep teal greens, not grey-greens). Raising a linear colour to a power
                // does both, and leaves white almost alone.
                // First try (run look2a): darkening with a power and multiplying by the sky's teal took the hue out of
                // everything warm; the boat and Lulu came out a dull olive. In the reference scene each thing keeps
                // its own hue in shade: the hull's dark is a dark warm brown. So: in shade a colour keeps its hue and
                // gains saturation, and the shadow colour gives it its value and only half of its tint.
                float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                float3 deep = max(lerp(float3(lum, lum, lum), albedo, 1.0 + 0.7 * _ShadeDeepen), 0.0);
                float shadeLum = dot(shade, float3(0.2126, 0.7152, 0.0722));
                float3 shadeHalf = lerp(float3(shadeLum, shadeLum, shadeLum), shade, 0.5);
                float3 col = lerp(deep * shadeHalf, albedo * max(lightCol, shade), lit);

                // Light through a leaf. Where the sun is on the far side of a thin surface and reaches it (it is
                // not in another leaf's shadow), the side we see glows with the leaf's own colour, warmed: the
                // bright yellow-green undersides of a canopy seen from below.
                if (_Translucency > 0.001)
                {
                    float through = saturate(-ndl) * light.shadowAttenuation;
                    through = smoothstep(0.05, 0.35, through);
                    col = lerp(col, albedo * _TransTint.rgb * lightCol * 1.15, saturate(through * _Translucency));
                }

                // the sky on the edges facing away from the eye: keeps silhouettes readable against dark ground
                float rim = pow(1.0 - saturate(dot(n, view)), 3.0) * saturate(n.y * 0.5 + 0.5);
                col += albedo * _LuluSkyColor.rgb * rim * _Rim;

                // The heroes on the river (stage 3b): the Blender river paints the boat, Lulu and the dog flat in their
                // own colours, so under the lotus roof they are the brightest warm thing in the picture; lit, the
                // leaves' shadow took the hull to a dark brown. Their own colour, a soft form from the light's
                // direction, no cast shadow.
                float heroK = _Hero * _LuluHero.x;
                if (heroK > 0.001)
                {
                    float formLit = bands(saturate((dot(n, light.direction) + _Wrap) / (1.0 + _Wrap)));
                    col = lerp(col, albedo * lerp(_LuluHero.y, 1.0, formLit), heroK);
                }

                float3 addL = 0;      // (kept for the under-water light, §11.14: the oranges' light on the boat's bottom)
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    for (uint k = 0u; k < count; ++k)
                    {
                        Light l2 = GetAdditionalLight(k, i.positionWS);
                        float3 a2 = albedo * l2.color.rgb * l2.distanceAttenuation * bands(saturate(dot(n, l2.direction)));
                        col += a2; addL += a2;
                    }
                #endif

                // glints: grains that flash when the half-vector lines up, only where the light falls
                if (_Glint > 0.001)
                {
                    float2 g = i.positionWS.xz * _GlintScale;
                    float2 cell = floor(g);
                    float r = hash21(cell);
                    float3 gn = normalize(n + (float3(hash21(cell + 3.1), 0.0, hash21(cell + 7.7)) - 0.5) * 1.4);
                    float3 h = normalize(light.direction + view);
                    float spark = pow(saturate(dot(gn, h)), 180.0) * step(0.86, r);
                    float dist = length(_WorldSpaceCameraPos - i.positionWS);
                    col += lightCol * spark * _Glint * lit * saturate(1.0 - dist / 60.0);
                }

                #if defined(_EMISSION)
                    col += _EmissionColor.rgb;
                #endif

                // fog: distance, plus a mist that lies low on the ground; both the colour of the horizon
                float3 clear = col;
                float mist = saturate((_LuluMist.x - i.positionWS.y) * _LuluMist.z) * _LuluMist.y;
                float distW = length(_WorldSpaceCameraPos - i.positionWS);
                mist *= saturate(distW / 80.0);
                col = lerp(col, unity_FogColor.rgb, mist);
                float3 preAir = col;
                col = LuluAerial(col, i.positionWS);
                // (the stream, §11.7) its air (LRAir) instead, as far as _LuluToonRiver.y says (0 elsewhere)
                if (_LuluToonRiver.y > 0.001) col = lerp(col, LRAir(preAir, i.positionWS, 1.0), _LuluToonRiver.y);
                // (the stream, §11.13) under the water (0 everywhere else: skipped)
                // lit by the water, not by the sun: light from above (the water's bright top), dark below, a rim where it stands
                // against the top, light through thin parts (the petals: _Translucency) when looking towards the light; then the water
                if (_RiverUnder > 0.001)
                {
                    float3 vd = normalize(i.positionWS - _WorldSpaceCameraPos);
                    float tl = saturate(n.y * 0.5 + 0.5); tl *= tl;
                    float3 uc = albedo * (_RiverUnderD.y * _RiverUnderShallow.rgb * 4.0 + _RiverUnderD.z * tl * _RiverUnderUp.rgb);
                    float fr = pow(1.0 - saturate(dot(n, -vd)), 3.0) * saturate(n.y + 0.4);
                    uc += _RiverUnderUp.rgb * fr * _RiverUnderD.w;
                    float thr = pow(saturate(dot(vd, _RiverUnderSun.xyz) * 0.5 + 0.5), 3.0) * _Translucency * _RiverUnderE.y;
                    // a flower's petals: deeper and less lit through at the root, light through at the tips (§11.14)
                    bool petal = _PetalHead.w > 0.0;
                    if (petal)
                    {
                        // (§11.23) the flower: its own warm colour (the water's light on it from above), deeper at the root; light through
                        // its thin edges and tips when it is between the eye and the bright top (coral to orange); the heart's light on the
                        // inner side of the petals nearest it
                        float g = saturate(distance(i.positionWS, _PetalHead.xyz) / _PetalHead.w);
                        float3 pc = lerp(albedo, _RiverPetalCol.rgb, _RiverPetalCol.a);
                        // (lit by how bright the water's light is, not by its teal: a red petal under teal light went near black)
                        float lw = dot(_RiverUnderD.y * _RiverUnderShallow.rgb * 4.0 + _RiverUnderD.z * (0.35 + 0.65 * tl) * _RiverUnderUp.rgb, float3(0.3, 0.59, 0.11));
                        uc = pc * lw * _RiverPetalE.w * lerp(_RiverUnderG.z, 1.1, g);
                        float back = pow(saturate(dot(vd, _RiverUnderSun.xyz) * 0.5 + 0.5), 2.0);
                        float edge = pow(1.0 - saturate(abs(dot(n, -vd))), 2.0);
                        uc += _RiverPetalThru.rgb * _RiverPetalThru.a * back * g * g * (0.35 + 0.65 * edge);
                        thr = 0.0;
                    }
                    uc += _TransTint.rgb * (0.25 + albedo) * thr;
                    uc += addL;
                    // (§11.15) the oranges' warm light on the boat's bottom: a soft round patch, falling off fast, the planks' seams
                    // and grain in it; and the flower's heart lit from inside
                    if (_RiverUnderSpotA.w > 0.0)
                    {
                        float3 d = i.positionWS - _RiverUnderSpotA.xyz;
                        float f = exp(-dot(d, d) / (_RiverUnderSpotA.w * _RiverUnderSpotA.w));
                        float3 R = _RiverUnderBoatR.xyz, Fw = normalize(cross(R, float3(0, 1, 0)));
                        float lat = dot(d, R) / max(_RiverUnderSpotAC.w, 0.02), lon = dot(d, Fw);
                        float seam = 1.0 - smoothstep(0.03, 0.1, abs(frac(lat + 0.5) - 0.5));
                        float grain = 0.82 + 0.18 * sin(lon * 9.0 + sin(lat * 6.283 * 0.5 + lon * 2.3) * 2.0 + floor(lat) * 1.7);
                        float fac = saturate(dot(n, normalize(-d)) * 0.7 + 0.3);
                        float lum = dot(albedo, float3(0.3, 0.5, 0.2));
                        uc += _RiverUnderSpotAC.rgb * f * fac * grain * (1.0 - _RiverUnderBoatR.w * seam) * (0.35 + lum);
                    }
                    if (_RiverUnderSpotB.w > 0.0)
                    {
                        float3 d = i.positionWS - _RiverUnderSpotB.xyz;
                        float hk = exp(-dot(d, d) / (_RiverUnderSpotB.w * _RiverUnderSpotB.w));
                        // (on a petal: more on the side that faces the heart)
                        if (petal) hk *= _RiverPetalE.z * (0.45 + 0.55 * saturate(dot(n, normalize(-d)) * 0.5 + 0.5));
                        uc += _RiverUnderSpotBC.rgb * hk;
                    }
                    col = lerp(col, petal ? LRUnderCoreCap(uc, i.positionWS, 1.0, _RiverPetalE.x, _RiverPetalE.y) : LRUnderCore(uc, i.positionWS, 1.0, 1.0), _RiverUnder);
                }
                col = MixFog(col, i.fog);
                // the tower is the one thing the air never quite takes: two kilometres off it is still a faint
                // shape in the haze (§10: a destination always in sight), where anything else would be gone
                col = lerp(col, clear, 1.0 - _AirMax);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"     // Shadows.hlsl needs LerpWhiteTo
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir = normalize(_LightPosition - ws);
                #else
                    float3 dir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, dir));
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
