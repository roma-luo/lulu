// (Roma 2026-12-01) A sound's light lying on the ground round it: a pool and the waves going out, on whatever is really there
// (the ground, the grass, Lulu's feet), read back from the depth buffer. Drawn on the back faces of a box round the sound (so it
// works with the camera inside it); each pixel's world position comes from the scene depth. Two passes:
//   "Light" (Blend DstColor One): adds the light x what is there, like a light on its colour, not paint over it;
//   "Glow"  (Blend One One, SRPDefaultUnlit): a little plain added glow, so it still reads on dark ground at night.
// The waves' radii and strengths (_PulseR, _PulseA) and the breath come from the CPU (SoundLight.cs).
// Under Resources (Resources.Load<Shader>("Shaders/LuluSoundLightGround")) so the build keeps it.
Shader "Lulu/SoundLightGround"
{
    Properties
    {
        _Color ("Light colour (linear)", Color) = (0.92, 0.95, 1, 1)
        _Center ("The sound's foot (world xyz), w reach (m)", Vector) = (0, 0, 0, 5)
        _Pool ("x pool radius (m), y pool gain, z pool's added glow (share), w height band (m)", Vector) = (1.6, 0.35, 0.08, 1.2)
        _Ring ("x wave width (m), y wave gain, z waves' added glow (share)", Vector) = (0.35, 0.45, 0.12, 0)
        _Level ("x visibility 0..1, y brightness, z intensity", Vector) = (0, 1, 1, 0)
        _PulseR ("Each wave's radius (m; < 0 = none)", Vector) = (-1, -1, -1, -1)
        _PulseA ("Each wave's strength", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+1" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        ZWrite Off
        ZTest Always
        Cull Front

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Color, _Center, _Pool, _Ring, _Level, _PulseR, _PulseA;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; };

        Varyings vert (Attributes v)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
            return o;
        }

        // x: light (x what is there), y: added glow
        float2 Amount (Varyings i)
        {
            float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
            #if UNITY_REVERSED_Z
                float depth = SampleSceneDepth(suv);
            #else
                float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(suv));
            #endif
            float3 wp = ComputeWorldSpacePosition(suv, depth, UNITY_MATRIX_I_VP);
            float3 d = wp - _Center.xyz;
            float R = max(_Center.w, 1e-3);
            float hd = length(d.xz);
            float edge = 1.0 - smoothstep(0.6 * R, R, hd);
            if (edge <= 0.0) return float2(0, 0);
            float band = exp(-abs(d.y) / max(_Pool.w, 0.01));
            float pr = hd / max(_Pool.x, 0.01);
            float pool = exp(-pr * pr);
            float4 valid = step(0.0, _PulseR);
            float4 rr = (hd - _PulseR) / max(_Ring.x, 0.01);
            float ring = dot(_PulseA * valid, exp(-rr * rr));
            float k = band * edge * _Level.x * _Level.y * _Level.z;
            float lit = (pool * _Pool.y + ring * _Ring.y) * k;
            float add = (pool * _Pool.y * _Pool.z + ring * _Ring.y * _Ring.z) * k;
            return float2(lit, add);
        }
        ENDHLSL

        Pass
        {
            Name "Light"
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragLight
            half4 fragLight (Varyings i) : SV_Target
            {
                return half4(_Color.rgb * Amount(i).x, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Glow"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragGlow
            half4 fragGlow (Varyings i) : SV_Target
            {
                return half4(_Color.rgb * Amount(i).y, 0);
            }
            ENDHLSL
        }
    }
}
