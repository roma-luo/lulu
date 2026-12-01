// Grass blades, stems and calyxes of the alpine meadow (91_AlpineLab; Docs/ALPINE_UNITY.md). Instanced by AlpineFlora.
// _Kind 0 = a grass blade (backlit_kit.mat_blade, TASTE "草的标准做法"):
//   translucent colour = trans .. trans2 by the blade's random (vertex colour R), toward patch_col in big slow patches
//   (noise over the tuft's position), the foot deeper (foot over foot_len), the tip lit (tip_col from tip_from);
//   diffuse colour = base, its foot base_foot; the lower ground_len of the blade turns into the ground's own colour
//   (ground .. ground2 by the same patches: mostly self-lit, ground_emit) so the stand melts into one colour field;
//   the tip fades out (dithered) from tip_fade_from.
// _Kind 1 = a stem (mat_stem): darker under its head (U 0 = top .. top_len) and in a seeded band.
// _Kind 2 = a calyx / plain thin surface (base, trans, mix).
// UV0.x runs root (0) to tip (1) for blades (for stems: 0 at the top); vertex colour B = the blade's random.
// Double-sided, no culling. Lit by hand (AlpinePlant.hlsl), receives the sun's shadow, casts none.
Shader "Lulu/AlpineBlade"
{
    Properties
    {
        _Kind ("0 blade, 1 stem, 2 plain", Float) = 0
        _Base ("Base (diffuse)", Color) = (0.30, 0.44, 0.18, 1)
        _Trans ("Translucent", Color) = (0.68, 0.82, 0.38, 1)
        _Trans2 ("Translucent 2 (by the blade's random)", Color) = (0.44, 0.60, 0.22, 1)
        _Mix ("Translucent share", Range(0, 1)) = 0.7
        _Foot ("Foot colour (translucent)", Color) = (0.22, 0.38, 0.12, 1)
        _BaseFoot ("Foot colour (diffuse)", Color) = (0.12, 0.22, 0.07, 1)
        _FootAmt ("Foot amount", Range(0, 1)) = 0.45
        _FootLen ("Foot length (share of the blade)", Range(0.01, 1)) = 0.4
        _PatchCol ("Patch colour", Color) = (0.26, 0.40, 0.12, 1)
        _PatchScale ("Patch noise scale (per m)", Float) = 0.25
        _PatchAmt ("Patch amount", Range(0, 1)) = 0.7
        _PatchLo ("Patch lo", Range(0, 1)) = 0.42
        _PatchHi ("Patch hi", Range(0, 1)) = 0.6
        _TipCol ("Tip colour", Color) = (0.88, 0.94, 0.52, 1)
        _TipAmt ("Tip amount", Range(0, 1)) = 0.35
        _TipFrom ("Tip from", Range(0, 1)) = 0.55
        _Ground ("Ground colour", Color) = (0.36, 0.56, 0.20, 1)
        _Ground2 ("Ground colour 2", Color) = (0.26, 0.44, 0.17, 1)
        _GroundAmt ("Ground amount", Range(0, 1)) = 1
        _GroundLen ("Ground length (share of the blade)", Range(0, 1)) = 0.55
        _GroundEmit ("Ground: self-lit share", Range(0, 1)) = 0.75
        _TipFade ("Tip fade amount", Range(0, 1)) = 0.6
        _TipFadeFrom ("Tip fade from", Range(0, 1)) = 0.7
        _Dark ("Stem: dark colour", Color) = (0.10, 0.20, 0.06, 1)
        _TopDark ("Stem: dark under the head", Range(0, 1)) = 0.75
        _TopLen ("Stem: its length", Range(0.01, 1)) = 0.22
        _Band ("Stem: band amount", Range(0, 1)) = 0.6
        _BandScale ("Stem: band scale", Float) = 3
        _ShadowPass ("Share of the sun passing a shadow", Range(0, 1)) = 0.75
        _ShadowTint ("Its tint", Color) = (0.70, 0.85, 0.35, 1)
        _Bright ("Brightness x (tuning)", Range(0, 3)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Base, _Trans, _Trans2, _Foot, _BaseFoot, _PatchCol, _TipCol, _Ground, _Ground2, _Dark, _ShadowTint;
            float _ShadowPass, _Kind, _Mix, _FootAmt, _FootLen, _PatchScale, _PatchAmt, _PatchLo, _PatchHi, _TipAmt, _TipFrom;
            float _GroundAmt, _GroundLen, _GroundEmit, _TipFade, _TipFadeFrom, _TopDark, _TopLen, _Band, _BandScale, _Bright;
        CBUFFER_END
        #include "AlpinePlant.hlsl"
        float _AlpineGrassK;      // global: the grass's brightness x (tuning)
        float4 _AlpineBladeFront; // global: x patch lift, y patch drop, z tip share on the diffuse side
        float4 _HeadCenter;       // per prototype (AlpineFlora's property block): the flower head's centre (calyx, kind 2)

        // chapter 1's flower road (AlpinePlant.hlsl ALBloom): a closed bud's calyx drawn in about the head's centre;
        // the grass on the road a little taller. Returns the world position; road = how much of the road is here.
        float3 ALBladeBloom(float3 posOS, float3 origin, out float road)
        {
            road = 0.0;
            if (_AlpineBloomOn < 0.5) return TransformObjectToWorld(posOS);
            float2 b = ALBloom(origin);
            road = b.y;
            if (_Kind > 1.5)
            {
                float k = lerp(_AlpineBloomShape.w, 1.0, saturate(b.x));
                return TransformObjectToWorld(_HeadCenter.xyz + (posOS - _HeadCenter.xyz) * k);
            }
            if (_Kind < 0.5)
                return TransformObjectToWorld(float3(posOS.x, posOS.y * (1.0 + _AlpineBloomGrass.x * road), posOS.z));
            return TransformObjectToWorld(posOS);
        }
        ENDHLSL

        Pass
        {
            Name "AlpineBlade"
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
                float2 uv : TEXCOORD2; float rnd : TEXCOORD3; nointerpolation float3 origin : TEXCOORD4;
                nointerpolation float road : TEXCOORD5;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float road;
                float3 ws = ALBladeBloom(v.positionOS.xyz, origin, road);
                o.road = road;
                ws = ALShrink(ALFocus(ALClear(ws, origin, _Kind > 0.5 ? 1.0 : 0.0), origin), origin);
                o.positionWS = ALWind(ws, origin, ws.y - origin.y);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                // the blade's own random (vertex colour B, FORMAT §5), made different per tuft
                o.rnd = frac(v.color.b + ALhash(origin * 1.7));
                o.origin = origin;
                return o;
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                ALDistClip(i.positionWS, i.positionCS);
                float u = saturate(i.uv.x);
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                float shadow = MainLightRealtimeShadow(sc);
                float3 sun = ALSunAt(shadow, _ShadowPass, _ShadowTint.rgb, i.positionWS);
                float3 col;
                if (_Kind < 0.5)
                {
                    if (_TipFade > 0.0) clip(1.0 - ALsmooth(_TipFadeFrom, 1.0, u) * _TipFade - ALdither(i.positionCS.xy) - 1e-4);
                    float3 tr = lerp(_Trans.rgb, _Trans2.rgb, i.rnd);
                    float pfr = ALsmooth(_PatchLo, _PatchHi, ALfbm(i.origin * _PatchScale));
                    tr = lerp(tr, _PatchCol.rgb, pfr * _PatchAmt);
                    float foot = (1.0 - ALsmooth(0.0, _FootLen, u)) * _FootAmt;
                    tr = lerp(tr, _Foot.rgb, foot);
                    tr = lerp(tr, _TipCol.rgb, ALsmooth(_TipFrom, 1.0, u) * _TipAmt);
                    float3 base = lerp(_Base.rgb, _BaseFoot.rgb, foot);
                    // the patches and the lit tips read with the sun behind the eye too (on the diffuse side):
                    // _AlpineBladeFront: x patch lift (light stands), y patch drop (deep stands), z tip share
                    base *= lerp(1.0 + _AlpineBladeFront.x, 1.0 - _AlpineBladeFront.y, pfr);
                    base = lerp(base, _TipCol.rgb * 0.8, ALsmooth(_TipFrom, 1.0, u) * _TipAmt * _AlpineBladeFront.z);
                    col = ALThin(base, tr, _Mix, n, sun);
                    if (_GroundAmt > 0.0)
                    {
                        // the blade's lower part IS the ground: its two colours, the up normal, mostly self-lit
                        float3 g = lerp(_Ground.rgb, _Ground2.rgb, pfr);
                        float3 up = float3(0, 1, 0);
                        float3 gl = g * (sun * saturate(dot(up, _AlpineSunDir.xyz)) + ALSky(up) * _AlpinePlantK.y);
                        float3 ge = _AlpineDawn > 0.001 ? lerp(g, ALGrade(g, i.positionWS, up), _AlpineDawn) : g;
                        float3 gc = lerp(gl, ge, _GroundEmit);
                        col = lerp(col, gc, (1.0 - ALsmooth(0.0, _GroundLen, u)) * _GroundAmt);
                    }
                    col *= _AlpineGrassK > 0.0 ? _AlpineGrassK : 1.0;
                    col *= 1.0 + _AlpineBloomGrass.y * i.road;     // (the flower road: the grass on it a little brighter)
                }
                else if (_Kind < 1.5)
                {
                    float top = (1.0 - ALsmooth(0.0, _TopLen, u)) * _TopDark;
                    float nz = ALnoise(float3(u * _BandScale, ALhash(i.origin) * 17.0, 0));
                    float dk = max(top, ALsmooth(0.55, 0.65, nz) * _Band);
                    col = ALThin(lerp(_Base.rgb, _Dark.rgb, dk), lerp(_Trans.rgb, _Dark.rgb, dk), _Mix, n, sun);
                }
                else
                {
                    col = ALThin(_Base.rgb, _Trans.rgb, _Mix, n, sun);
                }
                col *= _Bright;
                col = ALNearDetail(col, u, i.uv.y, i.positionWS);
                col *= 1.0 + LGMeadowGlow(i.origin);           // (Sound Garden, fluid: the gust bands' light, the wake's crest)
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
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float u : TEXCOORD1; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float road;
                float3 ws = ALBladeBloom(v.positionOS.xyz, origin, road);
                ws = ALShrink(ALFocus(ALClear(ws, origin, _Kind > 0.5 ? 1.0 : 0.0), origin), origin);
                o.positionWS = ALWind(ws, origin, ws.y - origin.y);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.u = v.uv.x;
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                ALDistClip(i.positionWS, i.positionCS);
                if (_Kind < 0.5 && _TipFade > 0.0) clip(1.0 - ALsmooth(_TipFadeFrom, 1.0, saturate(i.u)) * _TipFade - ALdither(i.positionCS.xy) - 1e-4);
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
