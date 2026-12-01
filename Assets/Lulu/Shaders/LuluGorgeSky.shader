// The gorge's sky (a skybox): the export's sky_colour() (Gorge.hlsl GZSky: zenith to horizon, the sun's glow, the
// night's left side / moon glow / dark zenith / low band) and the moon (a crescent: a disc with a bite out of it,
// MOON_RADIUS / MOON_CUT_*). The stars are TimeOfDay's particles (GorgeDirector turns their intensity).
// Not done: the star band, the nebula, the cloud plate for the sink (10.4).
Shader "Lulu/GorgeSky"
{
    Properties
    {
        _SkyK ("x the sky", Range(0, 3)) = 1
        _MoonK ("x the moon", Range(0, 5)) = 1
        _Below ("below the horizon: the horizon's colour x", Range(0, 1)) = 0.85
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Gorge.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _SkyK, _MoonK, _Below;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 c = GZSky(float3(d.x, max(d.y, 0.0), d.z)) * _SkyK;
                if (d.y < 0.0) c *= lerp(1.0, _Below, saturate(-d.y * 4.0));
                // the moon: a disc with a bite
                float vis = _GorgeMoonDir.w;
                if (vis > 0.0)
                {
                    float3 md = normalize(_GorgeMoonDir.xyz);
                    float R = _GorgeMoonK.x;
                    float3 right = normalize(cross(md, float3(0, 1, 0)));
                    float3 up = normalize(cross(right, md));
                    float ca = radians(15.0);
                    float3 m2 = normalize(md + (right * cos(ca) + up * sin(ca)) * tan(R * _GorgeMoonK.z));
                    float a1 = dot(d, md);
                    float disc = GZramp(a1, cos(R * 1.06), cos(R * 0.94));
                    float Rc = R * _GorgeMoonK.w;
                    float bite = GZramp(dot(d, m2), cos(Rc * 1.04), cos(Rc * 0.96));
                    float moon = disc * (1.0 - bite);
                    float halo = pow(max(a1, 0.0), 4000.0) * 0.03;
                    c += _GorgeMoonCol.rgb * (moon * _GorgeMoonK.y + halo) * vis * _MoonK;
                    // (2026-11-25, §8f) the soft cold glow round it (SC_MOON_GLOW: Blender's halo card, added light), by night
                    if (_GorgeMoonGlow.w > 0.0)
                    {
                        float ang = acos(clamp(a1, -1.0, 1.0)) / _GorgeMoonGlow.w;
                        c += _GorgeMoonGlow.rgb * exp(-4.0 * ang * ang) * vis;
                    }
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
