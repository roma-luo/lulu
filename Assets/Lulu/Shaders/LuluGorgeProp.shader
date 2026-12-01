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
        [Header(Against the lumpy low poly read 2026 11 25 GORGE_UNITY 8b)]
        _NormalSphere ("the light turns with a round normal out from the object's middle instead of the decimated, crumpled surface's own (0 = its own, 1 = one round mass; foliage's usual trick, PAINTERLY_RECIPE 2.4)", Range(0, 1)) = 0.5
        _SphereCentre ("x: the middle's height (share of the object's height), y: how flat the round normal is (1 round, under 1 flatter: tops wider)", Vector) = (0.42, 0.8, 0, 0)
        _OwnFlat ("the vertex colour's own light and dark (Tripo baked the concept's top light into it) pulled toward one value, so the real light models it (0 = as baked)", Range(0, 1)) = 0.4
        _OwnRef ("that value (linear luminance)", Range(0.01, 0.6)) = 0.12
        _Rag ("plants: a leafy fringe cut into the silhouette where the surface turns away (0 = the closed smooth outline)", Range(0, 1)) = 0
        _RagSize ("its leaf size (m)", Float) = 0.12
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
            float _NormalSphere, _OwnFlat, _OwnRef, _Rag, _RagSize; float4 _SphereCentre;
        CBUFFER_END
        // (2026-11-25, the pool's frame time) GorgePropTint's per-object values as INSTANCED properties: with them as plain
        // globals each of the ~1750 props was its own draw call in every pass (the property block also keeps the SRP
        // batcher off); instanced, the props of one mesh are drawn together. _InstColour: plants x dryness; stones rgb linear
        // colour, a moss share. _InstK: x 1 = set, y object height (object units).
        UNITY_INSTANCING_BUFFER_START(GorgeProp)
            UNITY_DEFINE_INSTANCED_PROP(float4, _InstColour)
            UNITY_DEFINE_INSTANCED_PROP(float4, _InstK)
        UNITY_INSTANCING_BUFFER_END(GorgeProp)
        // (Sound Garden, fluid: s3_sandwind) a plant woken by the sand wind bends with it, the foot still, the top most and a
        // little later (LuluGroove.hlsl LGSandProp); stones and everything before waking: as ever. Every pass the same.
        #include "LuluGroove.hlsl"
        float3 GZPropPlace(float3 posOS)
        {
            float3 ws = TransformObjectToWorld(posOS);
            if (_Plant < 0.5 || _LuluGrooveFluid < 0.5 || _LuluGrooveSandC.x <= 0.0) return ws;
            // (bent by metres at a fixed height, sand.propHeight: the instances' own heights (GorgePropTint) came out several
            // metres for a reed, so its leaves sat low in h / H and hardly moved)
            return LGSandProp(ws, TransformObjectToWorld(float3(0, 0, 0)), _LuluGrooveSandC.w);
        }
        // the leafy fringe: 1 keep / clip under 0; posOS object space, n world normal, v world view dir
        float GZPropRag(float3 posOS, float3 posWS, float3 nWS)
        {
            if (_Plant < 0.5 || _Rag <= 0.0) return 1.0;
            float3 v = normalize(_WorldSpaceCameraPos - posWS);
            float edge = 1.0 - abs(dot(nWS, v));
            float3 q = TransformObjectToWorld(posOS) / max(_RagSize, 0.01);
            float3 i = floor(q), f = frac(q); f = f * f * (3.0 - 2.0 * f);
            #define RH(o) frac(sin(dot(i + o, float3(12.9898, 78.233, 37.719))) * 43758.5453)
            float nz = lerp(lerp(lerp(RH(float3(0,0,0)), RH(float3(1,0,0)), f.x), lerp(RH(float3(0,1,0)), RH(float3(1,1,0)), f.x), f.y),
                            lerp(lerp(RH(float3(0,0,1)), RH(float3(1,0,1)), f.x), lerp(RH(float3(0,1,1)), RH(float3(1,1,1)), f.x), f.y), f.z);
            #undef RH
            return nz - _Rag * edge * edge;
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
            #pragma multi_compile_instancing
            #include "Gorge.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 color : COLOR; float hy : TEXCOORD2; float3 pOS : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = GZPropPlace(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.hy = v.positionOS.y;
                o.pOS = v.positionOS.xyz;
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float4 instK = UNITY_ACCESS_INSTANCED_PROP(GorgeProp, _InstK);
                float4 instC = UNITY_ACCESS_INSTANCED_PROP(GorgeProp, _InstColour);
                float3 n = normalize(i.normalWS);
                if (!front) n = -n;
                float3 p = i.positionWS;
                bool set = instK.x > 0.5;
                // the round normal: out from the object's middle (its height from the property block), a little flattened
                if (_NormalSphere > 0.0)
                {
                    float h = set ? instK.y : 1.0;
                    float3 d = i.pOS - float3(0.0, h * _SphereCentre.x, 0.0);
                    d.y /= max(_SphereCentre.y, 0.05);
                    float3 ns = TransformObjectToWorldNormal(normalize(d + float3(0, 1e-4, 0)));
                    n = normalize(lerp(n, ns, _NormalSphere));
                }
                clip(GZPropRag(i.pOS, p, n));
                float3 col = SRGBToLinear(i.color.rgb) * _Tint.rgb;
                // the baked light and dark pulled toward one value (the hue stays)
                if (_OwnFlat > 0.0)
                {
                    float lu = max(GZlum(col), 1e-4);
                    col *= exp(lerp(log(lu), log(_OwnRef), _OwnFlat)) / lu;
                }
                if (_Plant > 0.5)
                {
                    if (set) col = lerp(col, _DryColour.rgb * (0.6 + 0.4 * GZlum(col) / max(GZlum(_DryColour.rgb), 0.05)), saturate(instC.x * _DryK));
                }
                else
                {
                    if (set) col = lerp(col, instC.rgb, _StoneMix);
                    float m = GZramp(n.y, _MossUp.x, _MossUp.y) * (set ? instC.a : 0.0);
                    col = lerp(col, _MossColour.rgb, saturate(m));
                }
                col *= _Bright;
                float low = lerp(1.0 - _AO, 1.0, saturate(i.hy / max(instK.y, 0.3)));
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
                if (_Plant > 0.5) c = LGSandDebug(c, p, 0.8);   // (test only, general.debug) bushes: red high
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
                float3 ws = GZPropPlace(v.positionOS.xyz);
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 pOS : TEXCOORD0; float3 nWS : TEXCOORD1; float3 pWS : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings vert(Attributes v)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.pWS = GZPropPlace(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.pWS);
                o.pOS = v.positionOS.xyz; o.nWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                if (_Rag > 0.0 && _Plant > 0.5)
                {
                    float3 n = normalize(i.nWS); if (!front) n = -n;
                    if (_NormalSphere > 0.0)
                    {
                        float4 instK = UNITY_ACCESS_INSTANCED_PROP(GorgeProp, _InstK); float h = instK.x > 0.5 ? instK.y : 1.0;
                        float3 d = i.pOS - float3(0.0, h * _SphereCentre.x, 0.0); d.y /= max(_SphereCentre.y, 0.05);
                        n = normalize(lerp(n, TransformObjectToWorldNormal(normalize(d + float3(0, 1e-4, 0))), _NormalSphere));
                    }
                    clip(GZPropRag(i.pOS, i.pWS, n));
                }
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
