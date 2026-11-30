// The gorge's far layers: the far peaks (massif_*) and the night's three sand ridges (night_ridge_*), 1.3 to 8 km off
// (PAINTERLY_RECIPE 10.2; Blender scenery_kit build_massif() / far_haze()). Own colour, the faces turned from the
// (side-pulled) sun go cool (SC_FAR_FORM), broad strokes (SC_BRUSH_FAR), N.L with no shadow map, then the far air:
// the scene's haze x SC_FAR_HAZE_NEAR, plus a distance term and a foot term, coloured x SC_FAR_HAZE_VALUE; then each
// object's own _LayerHaze (to pull two neighbouring layers apart by eye), and the day / night fade (pushed into the air,
// not faded out: 10.2).
Shader "Lulu/GorgeFar"
{
    Properties
    {
        _Colour ("SC_FAR_COLOUR (sRGB here, linear in the shader)", Color) = (0.66, 0.6, 0.6, 1)
        _Var ("SC_FAR_VAR: big lighter / darker patches", Range(0, 0.5)) = 0.1
        _Form ("SC_FAR_FORM: the cold on the faces away from the sun (0 = off)", Range(0, 1.5)) = 1
        _FormTint ("SC_FAR_FORM_TINT (x, a multiplier)", Vector) = (0.3, 0.32, 0.62, 1)
        _FormPull ("SC_FAR_FORM_PULL: the sun pulled sideways for the form", Range(0, 1)) = 0.15
        _Brush ("SC_BRUSH_FAR: x len, y wide (m), z value, w hue", Vector) = (170, 45, 0.16, 0.6)
        _BrushOn ("strokes (0 = off)", Range(0, 1)) = 1
        _BrushWarm ("SC_BRUSH_WARM", Vector) = (1.06, 0.98, 0.9, 1)
        _BrushCool ("SC_BRUSH_COOL", Vector) = (0.92, 0.94, 1.06, 1)
        _SunK ("x the sun on it", Range(0, 3)) = 1
        _SkyK ("x the sky light on it", Range(0, 3)) = 1
        [Header(The far air)]
        _HazeNear ("SC_FAR_HAZE_NEAR: x the scene's haze", Range(0, 2)) = 0.28
        _HazeFar ("SC_FAR_HAZE: x from (m), y to 63 % (m), z most", Vector) = (2000, 4000, 0.7, 0)
        _HazeFoot ("SC_FAR_HAZE_FOOT: x at the foot, y fades up over (m)", Vector) = (0.35, 320, 0, 0)
        _HazeValue ("SC_FAR_HAZE_VALUE: the haze colour x (else the far peaks are white)", Range(0, 2)) = 0.76
        _LayerHaze ("this object's own extra air (0 .. 1)", Range(0, 1)) = 0
        _Night ("0 a day layer (fades with _GorgeLayers.x), 1 a night ridge (comes with .y), 2 always", Float) = 0
        _Melt ("night ridges: melted into the horizon's colour (fade_into_horizon)", Range(0, 1)) = 0
        _Bright ("x all", Range(0, 3)) = 1
        [Header(Strata as Lulu GorgeRock at the far scale Gorge.hlsl GZStrataEval)]
        _Strata ("strata (0 = off)", Range(0, 1)) = 1
        _StrataTilt ("the bedding plane's normal (object space, y up; normalised)", Vector) = (0.07, 1, 0.03, 0)
        _StrataWarp ("x: metres the layers wander, y: over this size (m), z: thick and thin layers (under 0.5)", Vector) = (12, 350, 0.3, 0)
        _StrataStep ("x: major layer thickness, y: minor (m)", Vector) = (60, 16, 0, 0)
        _StrataAmp ("x: major, y: minor: how far a hard layer stands out (m)", Vector) = (10, 2.6, 0, 0)
        _StrataShape ("x: hard share, y: soft sink, z: rise share, w: lip share", Vector) = (0.45, 0.35, 0.12, 0.04)
        _StrataLipMin ("no rise or lip narrower than this (m)", Float) = 2
        _StrataGully ("gullies: x spacing, y length (m), z sharpness, w depth (m)", Vector) = (110, 900, 0.86, 7)
        _StrataButtress ("broad ribs: x spacing, y length, z height (m)", Vector) = (300, 1100, 10, 0)
        _StrataSteep ("x: n.y under it fully carved, y: over it gentle, z: the share a gentle face keeps", Vector) = (0.55, 0.85, 0.25, 0)
        _StrataBump ("the light turns with the carved form (0 = paint only)", Range(0, 3)) = 1
        _StrataShadow ("x amount, y steps, z softness (m): the ledges' own shadow", Vector) = (1, 4, 1.2, 0)
        _StrataCav ("the sunk layers and gullies: their sky light x _StrataCavTint by this", Range(0, 1)) = 0.5
        _StrataCavTint ("(x)", Vector) = (0.55, 0.58, 0.9, 1)
        _StrataColour ("the layers' colour bands (0 = off)", Range(0, 1.5)) = 1
        _StrataTintA ("major layer tint 1 (x)", Vector) = (1.08, 1.0, 0.88, 1)
        _StrataTintB ("major layer tint 2", Vector) = (0.92, 0.78, 0.74, 1)
        _StrataTintC ("major layer tint 3", Vector) = (0.97, 0.98, 1.08, 1)
        _StrataLight ("the hard layers' pale band (x)", Vector) = (1.25, 1.15, 1.0, 1)
        _StrataHard ("x: hard layers toward the pale band, y: +- per minor layer", Vector) = (0.4, 0.1, 0, 0)
        _StrataGullyTint ("the gullies (x)", Vector) = (0.72, 0.72, 0.86, 1)
        _StrataGullyDark ("how far the gullies go to it", Range(0, 1)) = 0.3
        _StrataLine ("x amount, y width (m), z major x wider", Vector) = (0.35, 0.6, 2, 0)
        _StrataLineTint ("(x)", Vector) = (0.6, 0.6, 0.8, 1)
        _StrataLead ("how far the broad strokes give way (0 = not, 1 = x 0.4)", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Colour, _FormTint, _Brush, _BrushWarm, _BrushCool, _HazeFar, _HazeFoot;
            float _Var, _Form, _FormPull, _BrushOn, _SunK, _SkyK, _HazeNear, _HazeValue, _LayerHaze, _Night, _Melt, _Bright;
            float _Strata, _StrataLipMin, _StrataBump, _StrataCav, _StrataColour, _StrataGullyDark, _StrataLead;
            float4 _StrataTilt, _StrataWarp, _StrataStep, _StrataAmp, _StrataShape, _StrataGully, _StrataButtress, _StrataSteep, _StrataShadow;
            float4 _StrataCavTint, _StrataTintA, _StrataTintB, _StrataTintC, _StrataLight, _StrataHard, _StrataGullyTint, _StrataLine, _StrataLineTint;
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
            #pragma multi_compile_instancing
            #include "Gorge.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 lp : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.lp = v.positionOS.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 n0 = normalize(i.normalWS);
                float3 p = i.positionWS;
                float3 L = _GorgeSunDir.xyz;
                // the strata (as Lulu/GorgeRock, at the far scale; not on the night's sand ridges)
                float stOn = (_Night > 0.5 && _Night < 1.5) ? 0.0 : _Strata;
                GZ_STRATA_FROM_PROPS(S)
                GZStrataOut so = (GZStrataOut)0;
                so.n = n0; so.shadow = 1.0;
                float3 n = n0;
                float3 stTint = float3(1, 1, 1);
                float cav = 0.0;
                if (stOn > 0.0)
                {
                    float3 nOS = normalize(TransformWorldToObjectDir(n0, false));
                    float3 lOS = normalize(TransformWorldToObjectDir(L, false));
                    float pix = length(fwidth(i.lp));
                    so = GZStrataEval(i.lp, nOS, lOS, S, _StrataBump * stOn, pix, _StrataShadow.xyz * float3(stOn, 1, 1));
                    n = normalize(lerp(n0, TransformObjectToWorldDir(so.n, true), stOn));
                    stTint = lerp(float3(1, 1, 1), GZStrataTint(so, S, _StrataTintA.rgb, _StrataTintB.rgb, _StrataTintC.rgb, _StrataLight.rgb, _StrataHard.xy,
                                  _StrataGullyTint.rgb, _StrataGullyDark, _StrataLine.xyz, _StrataLineTint.rgb, pix), _StrataColour * stOn);
                    cav = saturate(-so.form / max(abs(_StrataAmp.x) * so.steep, 0.1)) * _StrataCav * stOn;
                }
                float3 col = _Colour.rgb;       // (a Color property: Unity hands it over linear)
                col *= 1.0 + (GZfbm(i.lp / 600.0, 2.0) - 0.5) * 2.0 * _Var;
                col *= stTint;
                // the form: away from the sun (pulled a little sideways) goes cold
                float3 side = normalize(cross(float3(0, 1, 0), float3(L.x, 0, L.z) + 1e-4));
                float3 Lf = normalize(float3(L.x, max(L.y, 0.15), L.z) + side * _FormPull);
                float back = GZramp(dot(n, Lf), 0.1, -0.35);
                col = lerp(col, col * _FormTint.rgb, back * _Form);
                // broad strokes on the face (in its own x + z, y)
                float t = GZStrokes(i.lp.x * 0.7 + i.lp.z * 0.7, i.lp.y, _Brush.x, _Brush.y, 3.0, 0.44, 0.56, 0.01) * _BrushOn * (1.0 - 0.6 * _StrataLead * stOn);
                col *= 1.0 + t * _Brush.z;
                col = lerp(col, col * (t > 0.0 ? _BrushWarm.rgb : _BrushCool.rgb), abs(t) * _Brush.w);
                col *= _Bright;
                float3 c = col * (_GorgeSunCol.rgb * _GorgeAmbientK.y * saturate(dot(n, L)) * so.shadow * _SunK
                                  + GZSkyLight(n) * _SkyK * lerp(float3(1, 1, 1), _StrataCavTint.rgb, cav));
                // the far air
                float3 hc;
                float fa = GZHazeAmount(p, hc) * _HazeNear;
                float d = length(p - _WorldSpaceCameraPos);
                float fd = _HazeFar.z * (1.0 - exp(-max(d - _HazeFar.x, 0.0) / max(_HazeFar.y - _HazeFar.x, 1.0)));
                float ff = _HazeFoot.x * exp(-max(i.lp.y, 0.0) / max(_HazeFoot.y, 1.0));
                float f = 1.0 - (1.0 - saturate(fa)) * (1.0 - fd) * (1.0 - ff);
                f = 1.0 - (1.0 - f) * (1.0 - _LayerHaze);
                // the day layers go into the air as the night comes; the night ridges come out of it
                float vis = _Night < 0.5 ? _GorgeLayers.x : (_Night < 1.5 ? _GorgeLayers.y : 1.0);
                // (2026-11-25, §8f) a day layer gone into the air is gone: by night (sink, mouth) it stood in the gap as a
                // flat lilac plane in front of the night's ridges and heaps (Blender takes them out). On its way out it goes
                // to the sky's own colour behind it, so it leaves without a step. vis 1 (every day station): unchanged.
                if (_Night < 0.5 && vis <= 0.002) discard;
                f = 1.0 - (1.0 - f) * vis;
                float3 air = hc * _HazeValue;
                if (_Night < 0.5 && vis < 0.35)
                {
                    float3 vd = normalize(p - _WorldSpaceCameraPos);
                    air = lerp(air, GZSky(float3(vd.x, max(vd.y, 0.0), vd.z)), GZsmooth(0.35, 0.0, vis));
                }
                if (_Night > 0.5 && _Night < 1.5) air = lerp(air, GZSky(float3(0, 0.02, 1)), _Melt);
                c = lerp(c, air, saturate(f));
                if (_GorgeDebugId.x > 0.5) c = float3(1, 1, 0);
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            float4 _GorgeLayers;
            Varyings vert(Attributes v) { Varyings o; UNITY_SETUP_INSTANCE_ID(v); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { if (_Night < 0.5 && _GorgeLayers.x <= 0.002) discard; return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
