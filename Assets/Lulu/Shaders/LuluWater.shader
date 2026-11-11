// Lulu's water (Docs/art/STYLE.md §2, §5; LULU-river.jpg, LULU-tower.jpg): a flat sheet painted like gouache.
//   · two colours, laid in broad soft-edged ripples that drift slowly: it is never still (STYLE §5);
//   · thin bright crests where the ripples peak, brighter towards the sun: the "glint", kept restrained;
//   · seen at a low angle, far away, it takes the colour of the sky and turns opaque;
//   · the same fog as everything else, and it darkens with the hour through the world's shadow colour.
// No depth texture, no refraction, no normal map: it has to read as paint, and it has to be cheap.
Shader "Lulu/Water"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.36, 0.66, 0.60, 0.80)
        _DeepColor ("Colour inside the ripples", Color) = (0.26, 0.56, 0.56, 0.88)
        _CrestColor ("Colour of the crests", Color) = (0.90, 0.98, 0.96, 1)
        _RippleScale ("Ripples per metre", Float) = 0.35
        _RippleSpeed ("Drift (m/s)", Float) = 0.25
        _RippleAmount ("How much of the surface is ripple", Range(0, 1)) = 0.45
        _Crest ("Crest strength", Range(0, 1)) = 0.5
        _SkyAtGrazing ("Sky colour at a low angle", Range(0, 1)) = 0.6
        _InShadow ("Colour multiplied in where a shadow falls on the water", Color) = (0.42, 0.62, 0.66, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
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

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _DeepColor;
                float4 _CrestColor;
                float4 _InShadow;
                float _RippleScale, _RippleSpeed, _RippleAmount, _Crest, _SkyAtGrazing;
            CBUFFER_END
            // set every frame by TimeOfDay for the whole world
            float4 _LuluShadeColor;
            float4 _LuluSkyColor;
            float4 _LuluAerial;          // rgb = the colour of the air, a = density per metre (see LuluToon.shader)
            float4 _LuluAerialSun;
            float4 _LuluSunDir;
            float4 _LuluMist;            // w = how many metres from the eye the air starts

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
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

            half4 frag (Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz * _RippleScale;
                float t = _Time.y * _RippleSpeed * _RippleScale;
                // two layers drifting across each other, stretched so the ripples are long rather than round
                float n = vnoise(p * float2(1.0, 2.2) + float2(t, t * 0.35)) * 0.62
                        + vnoise(p * float2(2.1, 4.3) + float2(-t * 1.4, t * 0.6)) * 0.38;
                float edge = 1.0 - _RippleAmount;
                float ripple = smoothstep(edge - 0.03, edge + 0.03, n);            // inside a ripple: the second colour
                float crest = smoothstep(edge + 0.16, edge + 0.19, n) * _Crest;    // its peak: a thin bright stroke

                float3 view = normalize(_WorldSpaceCameraPos - i.positionWS);
                float grazing = pow(1.0 - saturate(view.y), 4.0);                   // 0 looking down, 1 along the surface

                // the shadows of whatever stands over the water lie on it: under the lotus roof the stream is in
                // deep shade, dappled where the light comes through (the reference scene's water is half shadow)
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float inSun = sun.shadowAttenuation;
                // towards the sun the crests flash; away from it they stay quiet
                float towardsSun = saturate(dot(normalize(float3(view.x, 0.0, view.z) + 1e-4), -normalize(float3(sun.direction.x, 0.0, sun.direction.z) + 1e-4)) * 0.5 + 0.5);

                float4 body = lerp(_BaseColor, _DeepColor, ripple);
                float3 col = body.rgb;
                // the hour: full colour in sunlight, the world's shadow colour at night
                float3 light = saturate(sun.color * 0.9 + _LuluShadeColor.rgb * 0.6);
                col *= light;
                col *= lerp(_InShadow.rgb, float3(1.0, 1.0, 1.0), inSun);
                col = lerp(col, _LuluSkyColor.rgb * 0.75 + 0.25 * light, grazing * _SkyAtGrazing * lerp(0.35, 1.0, inSun));
                col = lerp(col, _CrestColor.rgb * light, crest * lerp(0.35, 1.0, towardsSun) * lerp(0.15, 1.0, inSun));

                // shadowed water is also more solid: you see less of the bed through it
                float alpha = saturate(lerp(body.a, 1.0, grazing * 0.7) + crest * 0.25 + (1.0 - inSun) * 0.12);
                // the same air as everything else
                float3 toSurface = i.positionWS - _WorldSpaceCameraPos;
                float dist = length(toSurface);
                float sunward = saturate(dot(toSurface / max(dist, 1e-4), normalize(_LuluSunDir.xyz)));
                float3 air = lerp(_LuluAerial.rgb, _LuluAerialSun.rgb, pow(sunward, 5.0) * _LuluAerialSun.a);
                col = lerp(col, air, 1.0 - exp(-max(dist - _LuluMist.w, 0.0) * _LuluAerial.a));
                col = MixFog(col, i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
