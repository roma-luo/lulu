// The gorge sandbar's grass blades (GorgeGrass instances chapter 1's grass_tuft_* meshes; GORGE_UNITY §8c). A copy of
// Lulu/AlpineBlade's blade (kind 0; TASTE "草的标准做法") lit by the gorge's light instead of chapter 1's
// (Gorge.hlsl: the sun / moon and its shadow, the sky x the canyon's share, the fill, the air, the time keys: at night
// everything here goes as dark as the light does: nothing is self-lit):
//   translucent colour trans .. trans2 by the blade's random (vertex colour B), toward the patch colour in big slow
//   patches (world-fixed noise over the tuft's origin, the same one the floor reads), the foot deeper, the tip lit;
//   the lower share of the blade turns into the ground's own colour, lit as a face looking up (so the stand and the floor
//   between the tufts are one field); the tip fades out (dithered); drying toward straw along the gorge (its own z).
// UV0.x runs root (0) to tip (1); vertex colour B = the blade's random. Double-sided, casts no shadow, receives the sun's.
// Every number is a global (_GorgeGrass*, set by GorgeDirector from gorge.grass_*); the material has none.
Shader "Lulu/GorgeBlade"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Gorge.hlsl"
            #include "LuluGroove.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2; float rnd : TEXCOORD3; nointerpolation float3 originL : TEXCOORD4;
            };

            float GZhash13(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            float GZdither(float2 px) { return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }

            float3 Place(float3 posOS, out float3 origin)
            {
                origin = TransformObjectToWorld(float3(0, 0, 0));
                float3 ws = TransformObjectToWorld(posOS);
                float3 o = ws - origin;
                // far off the tufts sink into the ground instead of stopping at a line
                float d = distance(origin, _WorldSpaceCameraPos);
                o.y *= 1.0 - GZsmooth(_GorgeGrassFade.x, max(_GorgeGrassFade.y, _GorgeGrassFade.x + 1.0), d);
                // (Sound Garden, fluid: s3_sandwind) woken, a lagged bend along the sand wind; the wind gives way (LuluGroove.hlsl)
                float yieldK;
                float3 bent = LGSandGrass(origin + o, origin, yieldK);
                // the wind: a sway about the foot, more the higher
                if (_GorgeGrassFade.z > 0.0 && yieldK > 0.0)
                {
                    float t = _Time.y * _GorgeGrassFade.w;
                    float ph = dot(origin.xz, float2(0.13, 0.17));
                    float h = max(o.y, 0.0);
                    bent.xz += float2(sin(t + ph), cos(t * 0.83 + ph * 1.3)) * _GorgeGrassFade.z * h * h * yieldK;
                }
                return bent;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 origin;
                o.positionWS = Place(v.positionOS.xyz, origin);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.rnd = frac(v.color.b + GZhash13(origin * 1.7));
                o.originL = mul(_GorgeWorldToLocal, float4(origin, 1.0)).xyz;
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float u = saturate(i.uv.x);
                // the tip's fade: 0 = dithered in screen space (Lulu/AlpineBlade's; it crawls over the blades as the camera
                // moves, and the painting filter turns that into flicker), 1 = each blade cut at its own height (stable)
                if (_GorgeGrassA.w > 0.0) clip(1.0 - GZsmooth(_GorgeGrassB.x, 1.0, u) * _GorgeGrassA.w - (_GorgeGrassF.x > 0.5 ? i.rnd * 0.999 : GZdither(i.positionCS.xy)) - 1e-4);
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 lp = i.originL;
                float pfr = GZGrassPatch(lp), dry = GZGrassDry(lp);
                float3 tr = lerp(_GorgeGrassTrans.rgb, _GorgeGrassTrans2.rgb, i.rnd);
                tr = lerp(tr, _GorgeGrassPatchCol.rgb, pfr * _GorgeGrassC.w);
                float foot = (1.0 - GZsmooth(0.0, max(_GorgeGrassB.y, 0.01), u)) * _GorgeGrassB.z;
                tr = lerp(tr, _GorgeGrassFoot.rgb, foot);
                float tip = GZsmooth(_GorgeGrassB.w, 1.0, u) * _GorgeGrassD.x;
                tr = lerp(tr, _GorgeGrassTip.rgb, tip);
                tr = lerp(tr, _GorgeGrassDryTrans.rgb, dry);
                float3 base = lerp(_GorgeGrassBase.rgb, _GorgeGrassBaseFoot.rgb, foot);
                base *= lerp(1.0 + _GorgeGrassE.x, 1.0 - _GorgeGrassE.y, pfr);
                base = lerp(base, _GorgeGrassTip.rgb * 0.8, tip * _GorgeGrassE.z);
                base = lerp(base, _GorgeGrassDryGround.rgb, dry * 0.7);
                float3 col = GZGrassThin(base, tr, _GorgeGrassA.x, n, GZGrassSun(i.positionWS, 1.0));
                // the lower part IS the ground (its colour, lit as the floor between the tufts is)
                float3 gc = GZGrassGround(lp) * GZGrassGroundLight(i.positionWS);
                col = lerp(col, gc, 1.0 - GZsmooth(0.0, max(_GorgeGrassA.y, 0.01), u));
                col *= _GorgeGrassD.w;
                // farther off a blade is a pixel or less wide: its own light and dark against the ground between the tufts
                // then sparkles from frame to frame as the camera moves (and the painting filter makes patches of it), so
                // the blades go over to the stand's seen-as-a-whole colour (the floor beyond reads the same) with distance
                if (_GorgeGrassF.w > 0.0)
                {
                    float dk = GZramp(distance(i.positionWS, _WorldSpaceCameraPos), _GorgeGrassF.y, max(_GorgeGrassF.z, _GorgeGrassF.y + 1.0)) * _GorgeGrassF.w;
                    if (dk > 0.0) col = lerp(col, GZGrassAverage(i.positionWS, lp), dk);
                }
                col = GZHaze(col, i.positionWS, 1.0);
                col = LGSandDebug(col, i.positionWS, 0.5);      // (test only) grass: red lifted
                return half4(col, 1);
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
            #include "Gorge.hlsl"
            #include "LuluGroove.hlsl"
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float u : TEXCOORD0; float rnd : TEXCOORD1; };
            float GZdither(float2 px) { return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }
            float GZhash13(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 off = ws - origin;
                float d = distance(origin, _WorldSpaceCameraPos);
                off.y *= 1.0 - GZsmooth(_GorgeGrassFade.x, max(_GorgeGrassFade.y, _GorgeGrassFade.x + 1.0), d);
                float yieldK;
                o.positionCS = TransformWorldToHClip(LGSandGrass(origin + off, origin, yieldK));   // (the groove's bend, as the colour pass)
                o.u = v.uv.x;
                o.rnd = frac(v.color.b + GZhash13(origin * 1.7));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                if (_GorgeGrassA.w > 0.0) clip(1.0 - GZsmooth(_GorgeGrassB.x, 1.0, saturate(i.u)) * _GorgeGrassA.w - (_GorgeGrassF.x > 0.5 ? i.rnd * 0.999 : GZdither(i.positionCS.xy)) - 1e-4);
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
