// Petals of the alpine meadow's flowers (91_AlpineLab; Docs/ALPINE_UNITY.md). Instanced by AlpineFlora.
// backlit_kit.mat_petal: a thin Diffuse + Translucent mix; lit through from behind it is a bright coral pink, where a
// second / third petal lies over it (vertex colour "under", G) it goes rose, then crimson (thick_col multiplied in);
// in full shade it is a deep crimson. The colour runs coral -> rose -> crimson by the variant (vertex colour R, +- a
// per-instance jitter); the tip is paler (tip from tip_from), the edge has a light band (rim, V across), the root is
// deeper (root over root_len). Palettes: pink (coral/rose/crimson), white, yellow: one material each.
// UV0: x root (0) .. tip (1), y across (0..1). Vertex colour (FORMAT §5): R rimside, G variant, B (blades only).
// The layering ("under") is not in the export: _UnderK darkens the petal's own back side toward thick_col instead
// (the side away from the eye is the one the light has crossed more petals to reach). 0 = off.
Shader "Lulu/AlpinePetal"
{
    Properties
    {
        _TransCoral ("Translucent coral", Color) = (0.95, 0.52, 0.56, 1)
        _TransRose ("Translucent rose", Color) = (0.93, 0.28, 0.44, 1)
        _TransCrimson ("Translucent crimson", Color) = (0.80, 0.12, 0.28, 1)
        _BaseCoral ("Base coral", Color) = (0.86, 0.46, 0.50, 1)
        _BaseRose ("Base rose", Color) = (0.74, 0.22, 0.34, 1)
        _BaseCrimson ("Base crimson", Color) = (0.62, 0.12, 0.22, 1)
        _Tip ("Tip", Color) = (0.95, 0.84, 0.84, 1)
        _TipAmt ("Tip amount", Range(0, 1)) = 0.3
        _TipFrom ("Tip from", Range(0, 1)) = 0.6
        _Rim ("Rim", Color) = (0.98, 0.86, 0.84, 1)
        _RimCrimson ("Rim (crimson)", Color) = (0.95, 0.45, 0.55, 1)
        _RimAmt ("Rim amount", Range(0, 1)) = 0.45
        _RimW ("Rim width", Range(0, 0.5)) = 0.08
        _Root ("Root", Color) = (0.62, 0.16, 0.30, 1)
        _RootAmt ("Root amount", Range(0, 1)) = 0.35
        _RootLen ("Root length", Range(0.01, 1)) = 0.35
        _Mix ("Translucent share", Range(0, 1)) = 0.82
        _CrimsonPale ("How much the crimson ones lose the pale tip", Range(0, 1)) = 0.7
        _ThickCol ("Thick (layers under) colour", Color) = (0.55, 0.12, 0.22, 1)
        _RimGlow ("Rim glow", Range(0, 2)) = 0.5
        _VarJitter ("Variant jitter per flower", Range(0, 1)) = 0.25
        _VarOffset ("Variant offset (tuning)", Range(-1, 1)) = 0
        _ValJitter ("Per flower: lighter / darker by +- this share", Range(0, 1)) = 0
        _SatJitter ("Per flower: more / less saturated by +- this share", Range(0, 1)) = 0
        _UnderK ("Layers: how much of the step darkening is used (0 = none)", Range(0, 1)) = 1
        _UnderA ("Layers: away-from-the-sun share where the 2nd layer starts", Range(0, 1)) = 0.15
        _UnderB ("Layers: ... where the 3rd layer starts", Range(0, 1)) = 0.6
        _UnderSoft ("Layers: softness of the steps", Range(0.001, 0.5)) = 0.08
        _UnderPass ("Layers: light kept through each extra petal (x shadow tint)", Range(0, 1)) = 0.38
        _RimBoost ("Rim boost (rmb; 0 on the meadow's flowers)", Range(0, 2)) = 0
        _ShadowPass ("Share of the sun passing a shadow", Range(0, 1)) = 0.38
        _ShadowTint ("Its tint", Color) = (0.94, 0.68, 0.74, 1)
        _Bright ("Brightness x (tuning)", Range(0, 3)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _TransCoral, _TransRose, _TransCrimson, _BaseCoral, _BaseRose, _BaseCrimson, _Tip, _Rim, _RimCrimson, _Root, _ThickCol, _ShadowTint;
            float _UnderA, _UnderB, _UnderSoft, _UnderPass;
            float _RimBoost, _ShadowPass, _TipAmt, _TipFrom, _RimAmt, _RimW, _RootAmt, _RootLen, _Mix, _CrimsonPale, _RimGlow, _VarJitter, _VarOffset, _UnderK, _Bright;
            float _ValJitter, _SatJitter;
        CBUFFER_END
        #include "AlpinePlant.hlsl"
        float _AlpinePetalK;      // global: the flowers' brightness x (tuning)
        float4 _AlpinePetalDawn;  // global: x saturation x at dawn, y brightness x at dawn
        float4 _HeadCenter;       // per prototype (AlpineFlora's property block): the flower head's centre, object space
        ENDHLSL

        Pass
        {
            Name "AlpinePetal"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2; float4 attr : TEXCOORD3; nointerpolation float3 jitter : TEXCOORD4;   // x variant, y saturation, z value (-0.5..0.5 per flower)
                float away : TEXCOORD5;    // 0..1: how far this part of the head lies on the side away from the sun
                nointerpolation float2 bloom : TEXCOORD6;   // x 0 a closed bud .. 1 open; y on the flower road (chapter 1)
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float2 bl = ALBloom(origin);
                float3 ws = TransformObjectToWorld(ALPetalBreath(ALRoadHead(ALBud(v.positionOS.xyz, _HeadCenter.xyz, bl.x, _AlpineBloomShape.xy), _HeadCenter.xyz, bl.y), _HeadCenter.xyz, bl.x, origin));
                o.bloom = bl;
                ws = ALShrink(ALFocus(ALClear(ws, origin, 1.0), origin), origin);
                o.positionWS = ALWind(ws, origin, ws.y - origin.y);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.attr = v.color;
                o.jitter = float3(ALhash(origin * 2.3), ALhash(origin * 5.17 + 1.3), ALhash(origin * 3.91 + 7.7)) - 0.5;
                // the light reaching a petal on the far side of the head from the sun has crossed the near-side
                // petals first (Blender: real layered geometry + translucent shadow rays): a step deeper per layer
                float3 c = TransformObjectToWorld(_HeadCenter.xyz);
                float2 rad = ws.xz - c.xz;
                float2 sh = _AlpineSunDir.xz; sh = dot(sh, sh) > 1e-6 ? normalize(sh) : float2(0, 1);
                o.away = saturate(-dot(dot(rad, rad) > 1e-8 ? normalize(rad) : float2(0, 0), sh));
                return o;
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                ALDistClip(i.positionWS, i.positionCS);
                float t = saturate(i.uv.x), v = saturate(i.uv.y);
                float variant = saturate(i.attr.g + i.jitter.x * _VarJitter + _VarOffset);
                float open01 = saturate(i.bloom.x);
                variant = lerp(saturate(variant + 0.25), variant, open01);     // a bud is a deeper rose (one step, not crimson-black)
                float thick = saturate(_UnderK), rimboost = _RimBoost, rimside = i.attr.r;
                float across = abs(v * 2.0 - 1.0);
                float coralness = 1.0 - variant * _CrimsonPale;
                float tipf = ALsmooth(_TipFrom, 1.0, t) * _TipAmt * coralness;
                float rimf = ALsmooth(1.0 - _RimW, 1.0, across) * _RimAmt * ALsmooth(0.15, 0.5, t);
                rimf = min(rimf * (1.0 + rimboost * 1.5), 1.0);
                float rootf = (1.0 - ALsmooth(0.0, _RootLen, t)) * _RootAmt;
                float3 rimCol = lerp(_Rim.rgb, _RimCrimson.rgb, ALsmooth(0.4, 1.0, variant));

                float3 tr = lerp(_TransCoral.rgb, _TransRose.rgb, ALsmooth(0.0, 0.5, variant));
                tr = lerp(tr, _TransCrimson.rgb, ALsmooth(0.5, 1.0, variant));
                tr = lerp(tr, _Tip.rgb, tipf); tr = lerp(tr, rimCol, rimf); tr = lerp(tr, _Root.rgb, rootf);
                float3 bs = lerp(_BaseCoral.rgb, _BaseRose.rgb, ALsmooth(0.0, 0.5, variant));
                bs = lerp(bs, _BaseCrimson.rgb, ALsmooth(0.5, 1.0, variant));
                bs = lerp(bs, _Tip.rgb, tipf); bs = lerp(bs, rimCol, rimf); bs = lerp(bs, _Root.rgb, rootf);
                // two or three steps: lit through one petal / two / three (each extra one keeps _UnderPass x shadow tint)
                float layers = ALsmooth(_UnderA - _UnderSoft, _UnderA + _UnderSoft, i.away) + ALsmooth(_UnderB - _UnderSoft, _UnderB + _UnderSoft, i.away);
                float3 per = _UnderPass * _ShadowTint.rgb;
                float3 deep = tr * lerp(float3(1, 1, 1), per, saturate(layers)) * lerp(float3(1, 1, 1), per, saturate(layers - 1.0));
                tr = lerp(tr, deep, thick * (1.0 - rimf));

                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                float shadow = MainLightRealtimeShadow(sc);
                float3 col = ALThin(bs, tr, _Mix, n, ALSunAt(shadow, _ShadowPass, _ShadowTint.rgb, i.positionWS));
                // the thin lit edge toward the sun
                float gl = ALsmooth(1.0 - _RimW * 0.6, 1.0, across) * rimboost * rimside * ALsmooth(0.3, 0.6, t) * _RimGlow;
                col += _RimCrimson.rgb * gl;
                col *= _Bright * (_AlpinePetalK > 0.0 ? _AlpinePetalK : 1.0);
                // (2026-12-01) neighbours not all alike: per flower a little more / less saturated, lighter / darker
                {
                    float jl = dot(col, float3(0.2126, 0.7152, 0.0722));
                    col = lerp(jl.xxx, col, max(0.0, 1.0 + i.jitter.y * 2.0 * _SatJitter)) * (1.0 + i.jitter.z * 2.0 * _ValJitter);
                }
                if (_AlpineBloomOn > 0.5)
                {
                    col *= lerp(_AlpineBloomShape.z, 1.0, open01);       // and darker, closed
                    // on the flower road: brighter and a little more saturated (it reads as a road of open flowers)
                    float rd = saturate(i.bloom.y);
                    float l = dot(col, float3(0.2126, 0.7152, 0.0722));
                    col = lerp(l.xxx, col, 1.0 + _AlpineBudK.w * rd) * (1.0 + _AlpineBudK.z * rd);
                }
                col = ALNearDetail(col, t, v, i.positionWS);
                // at dawn the petals are less saturated and a little darker (else a loud magenta in the blue hour)
                if (_AlpineDawn > 0.001)
                {
                    float l = ALlum(col);
                    col = lerp(l.xxx, col, lerp(1.0, _AlpinePetalDawn.x, _AlpineDawn)) * lerp(1.0, _AlpinePetalDawn.y, _AlpineDawn);
                }
                col *= 1.0 + LGMeadowGlow(i.positionWS);       // (Sound Garden, fluid: the gust bands' light, the wake's crest)
                col = ALPlantFinish(col, i.positionWS, n);
                return half4(col, 1);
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
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float2 bl = ALBloom(origin);
                float3 ws = TransformObjectToWorld(ALPetalBreath(ALRoadHead(ALBud(v.positionOS.xyz, _HeadCenter.xyz, bl.x, _AlpineBloomShape.xy), _HeadCenter.xyz, bl.y), _HeadCenter.xyz, bl.x, origin));
                ws = ALShrink(ALFocus(ALClear(ws, origin, 1.0), origin), origin);
                o.positionWS = ALWind(ws, origin, ws.y - origin.y);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { ALDistClip(i.positionWS, i.positionCS); return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
