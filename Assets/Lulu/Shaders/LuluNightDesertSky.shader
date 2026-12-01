// The night desert's sky (a skybox; 50_NightDesert): the ending's world() (Tools/blender/ending/scene_night_lake.py):
// the sky's colour from NightDesertDirector's globals (_NDSky*: NightSky.hlsl NKSkyColour), the uneven stars, the warm
// cluster and the crescent from this material (NKStarField, NKMoon: reusable, see NightSky.hlsl). In the lake's mirror
// (a camera under the water) the stars come in lower (WATER_STAR_LOW_FADE) and the moon's disc is left out, as Blender's
// glossy rays see the world.
Shader "Lulu/NightDesertSky"
{
    Properties
    {
        _NKLayerA0 ("STAR_LAYERS[0]: cells, density, radius lo, hi (mrad)", Vector) = (300, 0.6, 0.45, 0.85)
        _NKLayerB0 ("STAR_LAYERS[0]: size power, brightness, keep to the rich sky, warm share", Vector) = (1.5, 1.5, 0.92, 0)
        _NKLayerA1 ("STAR_LAYERS[1] a", Vector) = (120, 0.45, 0.7, 1.5)
        _NKLayerB1 ("STAR_LAYERS[1] b", Vector) = (2, 2.8, 0.8, 0.1)
        _NKLayerA2 ("STAR_LAYERS[2] a", Vector) = (48, 0.45, 1.3, 2.8)
        _NKLayerB2 ("STAR_LAYERS[2] b", Vector) = (2.2, 4.6, 0.55, 0.22)
        _NKLayerA3 ("STAR_LAYERS[3] a", Vector) = (15, 0.45, 2.6, 5.2)
        _NKLayerB3 ("STAR_LAYERS[3] b", Vector) = (1.8, 6.5, 0.15, 0.35)
        _NKStarColour ("STAR_COLOUR", Color) = (0.85, 0.88, 1, 1)
        _NKStarBright ("STAR_BRIGHT", Float) = 3.5
        _NKWarmTint ("STAR_WARM_TINT", Color) = (1, 0.78, 0.55, 1)
        _NKClumps ("x STAR_CLUMPS, y STAR_CLUMP_SCALE, z..w STAR_LOW_FADE (sin elevation)", Vector) = (0.75, 2.6, 0.05, 0.3)
        _NKWarm ("the warm cluster: WARM_AZ, WARM_EL, WARM_RADIUS (deg), WARM_SOFT", Vector) = (-27, 21, 26, 0.45)
        _NKWarm2 ("WARM_SCALE, WARM_DENSITY, WARM_REPLACE, WARM_BRIGHT", Vector) = (52, 0.55, 0.85, 5)
        _NKWarmSize ("WARM_SIZE lo, hi (mrad), WARM_SIZE_POW", Vector) = (1, 5, 3, 0)
        _NKWarmColour ("WARM_COLOUR", Color) = (1, 0.8, 0.58, 1)
        _NKWater ("x WATER_STARS, y..z WATER_STAR_LOW_FADE", Vector) = (1, 0, 0.06, 0)
        _NKMoon ("MOON_RADIUS (deg), MOON_CUT_ANGLE (deg), MOON_CUT_OFFSET, MOON_CUT_SIZE", Vector) = (1, 15, 0.45, 0.95)
        _NKMoon2 ("MOON_BRIGHT, MOON_HALO, MOON_AZ, MOON_EL", Vector) = (6, 0.03, 22, 16.6)
        _NKMoonColour ("MOON_COLOUR", Color) = (1, 0.98, 0.92, 1)
        _SkyK ("x the sky", Range(0, 3)) = 1
        _StarK ("x the stars", Range(0, 3)) = 1
        _MoonK ("x the moon", Range(0, 3)) = 1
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
                float4 _NKLayerA0, _NKLayerA1, _NKLayerA2, _NKLayerA3, _NKLayerB0, _NKLayerB1, _NKLayerB2, _NKLayerB3;
                float4 _NKStarColour, _NKWarmTint, _NKClumps, _NKWarm, _NKWarm2, _NKWarmSize, _NKWarmColour, _NKWater, _NKMoon, _NKMoon2, _NKMoonColour;
                float _NKStarBright, _SkyK, _StarK, _MoonK;
            CBUFFER_END
            #include "NightSky.hlsl"
            #include "NightDesert.hlsl"
            #include "LuluGroove.hlsl"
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
                float3 d = NDToBlender(normalize(i.dir));
                d = normalize(d);
                NK_SKY_FROM_ND_GLOBALS(S)
                NK_STARS_FROM_PROPS(T)
                bool mirror = NDMirrorCamera();
                float3 c = NKSkyColour(d, S) * _SkyK;
                // (Sound Garden, fluid: s4_nightbird) the stars' brightness as a wide wave going slowly round the sky; 1 before waking
                c += NKStarField(d, S, T, mirror) * _StarK * LGStarWave(d);
                if (!mirror) c += NKMoon(d, T) * _MoonK;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
