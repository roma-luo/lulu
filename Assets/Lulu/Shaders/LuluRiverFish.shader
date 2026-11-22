// The stream's goldfish, in the water (Docs/RIVER_PORT_PLAN.md §11.8, U3). Roma, 2026-11-22: the flat fish lying on the water
// "完全都不是真正的在水中渲染出来的感觉，完全是扁平的"; the generated goldfish under the water in Blender "好多了".
//   · the mesh: river_goldfish_a / _c (Tools/blender/river/prep_goldfish.py): nose to tail 1 unit along +Z (the nose at
//     z +0.5), colour as vertex colour (sRGB as on screen); RiverLife scales each fish to its length;
//   · the tail swims: past the body every vertex is pushed sideways by a wave that runs down the fish (_RiverFishA);
//   · light: the stream's real light (LRSolid: lit and shaded sides, the leaves' soft shadows, the sky under the roof) with
//     a share of its own colour unlit (fish.own; Blender FISH3D_OWN 0.7) so it keeps its red in the shade; flat paint:
//     its own colour;
//   · in the water: the fish is opaque and drawn before the water (queue 2460), on the Water layer (not in the water's
//     reflection); the painted water then lets what lies just under its surface show through it (LuluWater, water.see /
//     water.see_depth), with its reflection and ripples over it. Here the fish also sinks into the water's colour by its depth
//     and distance (fish.water*), the deeper and further the more.
// Instanced (RiverLife, Graphics.RenderMeshInstanced): its material (Resources/Materials/River/fish3d) has instancing on.
Shader "Lulu/RiverFish"
{
    Properties
    {
        _BaseColor ("Colour (x the vertex colour)", Color) = (1, 1, 1, 1)
        _WagK ("(11.9) this kind: x tail sway x, y beats x, z depth scale for the colour it loses (0 = 1) (RiverLife sets it per kind)", Vector) = (1, 1, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Cull Off
            // (§11.9) the water over a fish uses the fish's own see-through (LuluWater's second pass reads this bit)
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _WagK;
            CBUFFER_END
            float4 _LuluMist, _LuluAerial, _LuluAerialSun, _LuluSunDir;
            #include "LuluRiver.hlsl"
            #include "LuluRiverLight.hlsl"

            // x: tail sway (share of the length), y: beats a second, z: waves along the fish, w: where the sway starts (z, the
            // nose is +0.5)
            float4 _RiverFishA;
            // x: how much of the fish the water's colour takes at most, y: metres under the surface for ~63 %, z: metres off for
            // ~63 % by distance
            float4 _RiverFishB;
            float4 _RiverFishWater;          // rgb: the water's colour (linear); w: the water's top (world y)
            float4 _RiverFishC;              // x: own (unlit) share in real light, y: the water's share of the air, z: brightness at full depth
            #include "LuluRiverFishWag.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 color : COLOR;
                float fog : TEXCOORD2;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(FishWag(v.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 albedo = SRGBToLinear(i.color.rgb) * _BaseColor.rgb;
                float3 col = albedo;
                if (_LuluRiverLit > 0.001)
                {
                    float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                    col = lerp(albedo, LRSolid(albedo, n, i.positionWS, _RiverFishC.x), _LuluRiverLit);
                }
                // in the water: by depth under the surface and by distance
                // (11.9) _WagK.z: this kind's depth scale for the colour it loses (the koi keep theirs deeper: koi.deep_k)
                float depth = max(_RiverFishWater.w - i.positionWS.y, 0.0) * (_WagK.z > 0.0 ? _WagK.z : 1.0);
                float dist = distance(i.positionWS, _WorldSpaceCameraPos);
                float kd = 1.0 - exp(-depth / max(_RiverFishB.y, 0.01));
                float k = _RiverFishB.x * (1.0 - exp(-depth / max(_RiverFishB.y, 0.01) - dist / max(_RiverFishB.z, 0.1)));
                // (§11.9) a deep fish reads as deep: darker (fish.deep_dark at full depth), then into the water's colour (lower
                // contrast, bluer)
                col *= lerp(1.0, _RiverFishC.z, kd);
                col = lerp(col, _RiverFishWater.rgb, k * (1.0 - _RiverUnder));   // (under the water LRUnder does it)
                // the air, as over the water (the flat paint's air outside the real light)
                col = _LuluRiverLit > 0.001 ? lerp(col, LRAir(col, i.positionWS, _RiverFishC.y), _LuluRiverLit) : LRFinish(col, i.positionWS, 1.0, 0.0);
                if (_LuluRiverLit > 0.001) col = LRUnder(col, i.positionWS);     // (LRFinish does it in the flat paint)
                col = MixFog(col, i.fog);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _WagK;
            CBUFFER_END
            float4 _RiverFishA;
            #include "LuluRiverFishWag.hlsl"
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(FishWag(v.positionOS.xyz)));
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
