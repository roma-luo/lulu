// Chapter 1's ball of dry grass (prop_fluffball, FluffBall): a core of twigs (the tumbleweed's mesh) inside shells of
// fine strands (spheres pushed out, _Kind 1). Pale wheat; with the sun behind it the outer strands catch the light and
// the ball gets a white, fluffy rim (Roma 2026-11-21). Lit by hand as the meadow's plants are (AlpinePlant.hlsl:
// sun, sky, the horizon glow; then the day's haze or the dawn's layers), so it sits in the same light.
//   _Kind 0 core: wheat, darker inside, a little rim
//   _Kind 1 shell: strands (radial noise clip, thinner outward by _Shell 0..1), brighter, mostly rim and light through
// _Fade (FluffBall.SetFade, property block): 1 whole .. 0 gone (dithered).
Shader "Lulu/AlpineFluff"
{
    Properties
    {
        _Base ("Wheat (lit)", Color) = (0.93, 0.84, 0.62, 1)
        _Deep ("Wheat (inside)", Color) = (0.62, 0.50, 0.32, 1)
        _RimCol ("Rim (backlit)", Color) = (1.0, 0.98, 0.92, 1)
        _Kind ("0 core, 1 shell", Float) = 0
        _Shell ("Shell (0 inner .. 1 outer)", Range(0, 1)) = 0
        _Length ("Shell push (share of the radius)", Float) = 0.45
        _Strands ("Strands (noise scale)", Float) = 26
        _Keep ("Strands kept at the inner shell", Range(0, 1)) = 0.55
        _Rim ("Rim amount", Float) = 1.4
        _RimPow ("Rim width (power)", Float) = 2.2
        _Back ("Backlight boost", Float) = 1.6
        _Fade ("Fade", Range(0, 1)) = 1
        _VertexCol ("Vertex colour as the wheat (the Tripo ball)", Range(0, 1)) = 0
        _SelfLit ("Pale by itself (share of the wheat)", Range(0, 1)) = 0.3
        _DawnKeep ("Keeps its warmth at dawn (share; 0 = the meadow's own grade and fog)", Range(0, 1)) = 0
        _Lift ("Vertex colour lifted toward the off-white (share)", Range(0, 1)) = 0.12
        _Desat ("Vertex colour desaturated (share)", Range(0, 1)) = 0
        _SoftEdge ("Soft warm-white edge (fresnel) on the ball itself", Range(0, 1)) = 0.6
        _Push ("Fuzz: pushed out along the normal (m)", Float) = 0.03
        _EdgeLo ("Fuzz: grazing from (1 - |n.v|)", Range(0, 1)) = 0.45
        _EdgeHi ("Fuzz: full at", Range(0, 1)) = 0.85
        _OffWhite ("The off-white", Color) = (0.97, 0.93, 0.84, 1)
        _Puff ("The little white balls: how soft and bright (dandelion puffs)", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Base, _Deep, _RimCol, _OffWhite;
            float _Kind, _Shell, _Length, _Strands, _Keep, _Rim, _RimPow, _Back, _Fade, _VertexCol, _SelfLit, _DawnKeep, _Lift, _Desat, _Puff;
            float _Push, _EdgeLo, _EdgeHi, _SoftEdge;
        CBUFFER_END
        #include "AlpinePlant.hlsl"

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings
        {
            float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
            float3 dirOS : TEXCOORD2; float3 vcol : TEXCOORD3;
        };

        Varyings vertFluff (Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            float3 p = v.positionOS.xyz;
            // the fuzz: the ball's own surface pushed out along its normals by a few cm (_Push, object space = m)
            if (_Kind > 0.5) p += normalize(v.normalOS) * _Push;
            o.positionWS = TransformObjectToWorld(p);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.dirOS = normalize(v.positionOS.xyz + 1e-5);
            o.vcol = v.color.rgb;
            return o;
        }

        // the fuzz shows only at grazing angles (the ball's edge), the middle wholly clear, and noise breaks that edge
        // into an uneven fringe (no clean outline round it)
        void clipFluff (Varyings i)
        {
            if (_Fade < 1.0) clip(_Fade - ALdither(i.positionCS.xy) - 1e-4);
            if (_Kind > 0.5)
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                float f = 1.0 - abs(dot(n, v));
                float edge = ALsmooth(_EdgeLo, _EdgeHi, f);
                float nz = ALnoise(i.dirOS * _Strands) * 0.65 + ALnoise(i.dirOS * _Strands * 2.3 + 3.1) * 0.35;
                clip(edge * (0.35 + nz) - _Keep);
            }
        }
        ENDHLSL

        Pass
        {
            Name "AlpineFluff"
            Tags { "LightMode"="UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertFluff
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            half4 frag (Varyings i) : SV_Target
            {
                clipFluff(i);
                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.positionWS));
                float3 sun = ALSunAt(shadow, 0.5, float3(1, 1, 1), i.positionWS);
                // the ball as a soft, thin thing: a diffuse front and light coming through (more for the strands)
                float3 base = lerp(_Deep.rgb, _Base.rgb, _Kind > 0.5 ? lerp(0.7, 1.0, _Shell) : 0.55);
                // the generated ball's own colours (vertex colour, sRGB in the file) as the wheat of the core
                // (lifted toward an off-white and a little less saturated: the export's wheat read too yellow-brown)
                float puff = 0.0;
                if (_Kind < 0.5 && _VertexCol > 0.0)
                {
                    float3 vc = i.vcol;
                    // the few smooth white balls among the straws (meant as dandelion puffs): pale and grey in the file
                    float hi = max(vc.r, max(vc.g, vc.b)), lo = min(vc.r, min(vc.g, vc.b));
                    puff = ALsmooth(0.72, 0.86, hi) * (1.0 - ALsmooth(0.08, 0.2, hi - lo)) * _Puff;
                    vc = lerp(vc, dot(vc, float3(0.2126, 0.7152, 0.0722)).xxx, _Desat);
                    vc = lerp(vc, _OffWhite.rgb, _Lift);
                    base = lerp(base, pow(max(vc, 0.0), 2.2), _VertexCol);
                }
                float3 col = ALThin(base, base * 1.1, _Kind > 0.5 ? 0.55 : 0.3, n, sun);
                // the rim: strongest with the sun behind the ball (toward the eye)
                float rim = pow(1.0 - saturate(dot(n, v)), _RimPow);
                float behind = saturate(dot(-v, _AlpineSunDir.xyz));
                float rimK = rim * _Rim * (0.25 + _Back * behind * behind) * (_Kind > 0.5 ? 1.0 : 0.4);
                float3 light = _AlpineSunCol.rgb * _AlpinePlantK.x + ALSky(v) * _AlpinePlantK.y;
                col += _RimCol.rgb * rimK * light;
                // the soft edge of the ball (no shells, no alpha edge): toward grazing the colour goes over to a warm white
                // in the light, so the outline is soft and fluffy instead of a line (2026-11-21, third round)
                if (_Kind < 0.5) col = lerp(col, _RimCol.rgb * (light * (0.45 + 0.5 * _Back * behind) + 0.15), saturate(pow(1.0 - abs(dot(n, v)), 2.5) * _SoftEdge));
                // the fuzz: warm white, brighter toward the sun (backlit fluff)
                if (_Kind > 0.5) col = _RimCol.rgb * (_AlpineSunCol.rgb * _AlpinePlantK.x * (0.35 + _Back * behind) * lerp(0.5, 1.0, shadow) + ALSky(n) * _AlpinePlantK.y * 0.9);
                // the puffs: soft and bright, more so at their edge (no hard rim of a smooth ball)
                if (puff > 0.0)
                {
                    float soft = pow(1.0 - saturate(dot(n, v)), 1.2);
                    col = lerp(col, _RimCol.rgb * (0.55 + 0.45 * light), saturate(puff * (0.55 + 0.45 * soft)));
                    col += _RimCol.rgb * soft * puff * (0.3 + _Back * behind) * 0.5;
                }
                // dry grass is pale even out of the sun (at dawn it went a cold blue-grey lump, run alpine_ch1_1)
                col += base * _SelfLit;
                float dist = distance(i.positionWS, _WorldSpaceCameraPos);
                float3 day = ALHaze(col, i.positionWS, dist);
                col = lerp(ALPlantFinish(col, i.positionWS, n), day, _DawnKeep * _AlpineDawn);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma vertex vertFluff
            #pragma fragment fragD
            #pragma multi_compile_instancing
            half4 fragD (Varyings i) : SV_Target { clipFluff(i); return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
