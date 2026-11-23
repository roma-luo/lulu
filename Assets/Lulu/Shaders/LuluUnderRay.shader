// (Docs/RIVER_PORT_PLAN.md §11.14) A shaft of light under the water, from the gap in the roof down along the under-water sun
// (the Blender under-water picture: a few wide soft shafts fanning down from the gap, fading with depth). One quad per shaft,
// turned about its own axis to face the camera; across it a soft bell (no edge), along it a soft start and a long fade; it fades
// where it meets things (soft particle) and near the camera, and with the water's distance. Added on (Blend One One).
// RiverUnderRays draws them (a MaterialPropertyBlock each) only while the camera is under the water.
//   _RayO: xyz the top of the axis (on the water's top), w half width there (m)
//   _RayD: xyz down the axis (unit), w length (m)
//   _RayC: rgb colour x strength (linear), w how much wider it gets by its end (x)
Shader "Lulu/UnderRay"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+60" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "UnderRay"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _RayO, _RayD, _RayC, _RayS;    // S: x thin lines along it (0 = none), y its own phase
            CBUFFER_END
            float _RiverUnder;
            float4 _RiverUnderA;     // x the water's visibility (m)

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float u = v.positionOS.x, t = v.positionOS.y;           // u -1..1 across, t 0..1 down the shaft
                float3 axis = _RayO.xyz + _RayD.xyz * (t * _RayD.w);
                float3 toCam = _WorldSpaceCameraPos - axis;
                float3 side = cross(_RayD.xyz, toCam);
                side = dot(side, side) > 1e-8 ? normalize(side) : float3(1, 0, 0);
                float w = _RayO.w * (1.0 + _RayC.w * t);
                float3 wp = axis + side * (u * w);
                o.positionWS = wp;
                o.positionCS = TransformWorldToHClip(wp);
                o.uv = float2(u, t);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float u = i.uv.x, t = saturate(i.uv.y);
                float across = 1.0 - u * u; across *= across;                      // a bell: nothing at its edges
                float along = smoothstep(0.0, 0.12, t) * pow(1.0 - t, 1.6);
                float a = across * along;
                // (§11.19) a few thinner light and dark lines along the shaft
                if (_RayS.x > 0.01) a *= 0.6 + 0.4 * (0.5 + 0.5 * cos((u * _RayS.x + _RayS.y) * 3.14159));
                // soft where it meets the bed, the stems, Lulu; nothing right at the camera
                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
                float sceneZ = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float fragZ = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                a *= saturate((sceneZ - fragZ) / 0.6);
                float dc = distance(i.positionWS, _WorldSpaceCameraPos);
                a *= saturate((dc - 0.4) / 1.6);
                a *= exp(-dc / max(_RiverUnderA.x * 1.5, 0.5));
                return half4(_RayC.rgb * (a * _RiverUnder), 0);
            }
            ENDHLSL
        }
    }
}
