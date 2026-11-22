// The alpine meadow's sky (91_AlpineLab, Docs/ALPINE_UNITY.md; JSON sky.formula and sky.plate):
//   elev = view direction y; toward = its horizontal part . the sun's horizontal direction
//   c = lerp(horizon, mid, smooth(elev, -0.02, mid_el)); c = lerp(c, zenith, smooth(elev, mid_el, top_el))
//   glow = smooth(toward, 1 - 2 w, 1) * (1 - smooth(elev, 0, 0.7)); c = lerp(c, glowColour, glow * amt); c *= show
// then the painted sky plate (cumulus) projected from its camera, faded at its edges, over it; at dawn the plate goes
// through the dawn camera grade (desat, tint). The procedural colours (linear) are set by AlpineDirector, already
// lerped between the day and the dawn.
Shader "Lulu/AlpineSky"
{
    Properties
    {
        _Plate ("Sky plate (straight alpha, sRGB)", 2D) = "black" {}
        _PlateOn ("Plate on (0..1)", Range(0, 1)) = 1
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

            TEXTURE2D(_Plate); SAMPLER(sampler_Plate);
            float _PlateOn;
            float4 _AlpineSkyHor, _AlpineSkyMid, _AlpineSkyZen, _AlpineSkyGlow;
            float4 _AlpineSkyK;        // x mid_el, y top_el, z glow amount, w glow width
            float4 _AlpineSkySunH;     // xy: the sun's horizontal direction (world x, z), unit; z: show (brightness x)
            float4 _AlpinePlateF, _AlpinePlateR, _AlpinePlateU;   // the plate camera's forward, right, up
            float4 _AlpinePlateK;      // x lens/sensor, y aspect (res x / res y), z fade width, w brightness x
            float4 _AlpineSkyGrade;    // rgb: dawn tint (linear), w: desat ... both x _AlpineDawn
            float _AlpineDawn;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float sm(float a, float b, float x) { float t = saturate((x - a) / (b - a)); return t * t * (3.0 - 2.0 * t); }

            half4 frag (Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float elev = d.y;
                float toward = dot(d.xz, _AlpineSkySunH.xy);
                float3 c = lerp(_AlpineSkyHor.rgb, _AlpineSkyMid.rgb, sm(-0.02, _AlpineSkyK.x, elev));
                c = lerp(c, _AlpineSkyZen.rgb, sm(_AlpineSkyK.x, _AlpineSkyK.y, elev));
                float glow = sm(1.0 - _AlpineSkyK.w * 2.0, 1.0, toward) * (1.0 - sm(0.0, 0.7, elev));
                c = lerp(c, _AlpineSkyGlow.rgb, glow * _AlpineSkyK.z);
                c *= _AlpineSkySunH.z;

                // the plate
                float z = dot(d, _AlpinePlateF.xyz), x = dot(d, _AlpinePlateR.xyz), y = dot(d, _AlpinePlateU.xyz);
                float k = _AlpinePlateK.x, A = _AlpinePlateK.y, w = _AlpinePlateK.z;
                float zz = max(z, 1e-4);
                float u = 0.5 + x / zz * k, v = 0.5 + y / zz * k * A;
                float fade = sm(0, w, u) * sm(0, w, 1 - u) * sm(0, w, v) * sm(0, w, 1 - v) * (z > 0 ? 1 : 0);
                if (fade > 0.0 && _PlateOn > 0.0)
                {
                    float4 p = SAMPLE_TEXTURE2D_LOD(_Plate, sampler_Plate, float2(u, v), 0);
                    float3 pc = p.rgb * _AlpinePlateK.w;
                    float l = dot(pc, float3(0.2126, 0.7152, 0.0722));
                    pc = lerp(pc, lerp(pc, l.xxx, _AlpineSkyGrade.w) * _AlpineSkyGrade.rgb, _AlpineDawn);
                    c = lerp(c, pc, saturate(fade * p.a * _PlateOn));
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
