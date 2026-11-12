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
            CBUFFER_END
            // set every frame by TimeOfDay for the whole world
            float4 _LuluShadeColor;
            float4 _LuluSkyColor;
            float4 _LuluAerial;          // rgb = the colour of the air, a = density per metre (see LuluToon.shader)
            float4 _LuluAerialSun;
            float4 _LuluSunDir;
            float4 _LuluMist;            // w = how many metres from the eye the air starts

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

                // the same air as everything else
                float3 toSurface = -toEye;
                float sunward = saturate(dot(toSurface / max(dist, 1e-4), normalize(_LuluSunDir.xyz)));
                float3 air = lerp(_LuluAerial.rgb, _LuluAerialSun.rgb, pow(sunward, 5.0) * _LuluAerialSun.a);
                col = lerp(col, air, 1.0 - exp(-max(dist - _LuluMist.w, 0.0) * _LuluAerial.a));
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
