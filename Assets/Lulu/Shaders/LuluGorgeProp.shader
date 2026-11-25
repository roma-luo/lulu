// The gorge's generated props (plant_gorge_*, env_gorge_river_rock): real light instead of Lulu/Toon's bands. The
// vertex colour (Tripo's texture baked to corners, sRGB numbers) is the own colour; GorgePropTint gives each instance
// the export's colour (plants: how dry; stones: their colour and moss) through a property block.
// Plants: both sides, a share of the sun comes through the leaves from behind (as LRThin, simplified).
Shader "Lulu/GorgeProp"
{
    Properties
    {
        _Tint ("x the own colour", Vector) = (1, 1, 1, 1)
        _Plant ("1 = a plant (two-sided, light through), 0 = a stone", Float) = 1
        _Trans ("plants: the sun through the leaves from behind (SC_VEG_TRANS)", Range(0, 1)) = 0.22
        _TransTint ("the colour the light comes through as (x)", Vector) = (0.9, 1.0, 0.55, 1)
        _DryColour ("plants: the dry colour (SC_VEG_DRY end)", Color) = (0.62, 0.58, 0.3, 1)
        _DryK ("x the instance's dryness", Range(0, 2)) = 1
        _StoneMix ("stones: the instance colour over the vertex colour", Range(0, 1)) = 0.6
        _MossColour ("stones: moss on top", Color) = (0.42, 0.52, 0.16, 1)
        _MossUp ("stones: moss where n.y over x, full at y", Vector) = (0.3, 0.7, 0, 0)
        _Wrap ("light wrap", Range(0, 1)) = 0.25
        _AO ("darker low down (x height share)", Range(0, 1)) = 0.35
        _SkyShare ("the share of the open sky they see in the canyon (the walls' and floor's is worked out per point; props are small)", Range(0, 1)) = 0.6
        _ShadowK ("cast shadows received", Range(0, 1)) = 1
        _Bright ("x all", Range(0, 3)) = 1
        _Haze ("the air on it (x)", Range(0, 2)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Tint, _TransTint, _DryColour, _MossColour, _MossUp;
            float _Plant, _Trans, _DryK, _StoneMix, _Wrap, _AO, _ShadowK, _Bright, _Haze, _Cull, _SkyShare;
        CBUFFER_END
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
            #pragma multi_compile_instancing
            #include "Gorge.hlsl"
            float4 _InstColour;     // (property block) plants: x dryness; stones: rgb linear colour, a moss share
            float4 _InstK;          // (property block) x: 1 = set, y: object height (m) for the low darkening
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 color : COLOR; float hy : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.hy = v.positionOS.y;
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                if (!front) n = -n;
                float3 p = i.positionWS;
                float3 col = SRGBToLinear(i.color.rgb) * _Tint.rgb;
                bool set = _InstK.x > 0.5;
                if (_Plant > 0.5)
                {
                    if (set) col = lerp(col, _DryColour.rgb * (0.6 + 0.4 * GZlum(col) / max(GZlum(_DryColour.rgb), 0.05)), saturate(_InstColour.x * _DryK));
                }
                else
                {
                    if (set) col = lerp(col, _InstColour.rgb, _StoneMix);
                    float m = GZramp(n.y, _MossUp.x, _MossUp.y) * (set ? _InstColour.a : 0.0);
                    col = lerp(col, _MossColour.rgb, saturate(m));
                }
                col *= _Bright;
                float low = lerp(1.0 - _AO, 1.0, saturate(i.hy / max(_InstK.y, 0.3)));
                float3 L = _GorgeSunDir.xyz;
                float3 light = GZDirect(n, p, _Wrap, _ShadowK) + GZSkyLightK(n, _SkyShare) * low;
                if (_Plant > 0.5 && _Trans > 0.0)
                {
                    float thr = saturate(-dot(n, L));
                    float sh = GZShadow(p, -n);
                    light = lerp(light, light + _GorgeSunCol.rgb * _GorgeAmbientK.y * thr * sh * _TransTint.rgb, _Trans * 2.0);
                }
                float3 c = col * light;
                c = GZHaze(c, p, _Haze);
                if (_GorgeDebugId.x > 0.5) c = _Plant > 0.5 ? float3(0, 0, 1) : float3(0, 1, 1);
                return half4(c, 1);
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
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; UNITY_SETUP_INSTANCE_ID(v); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
