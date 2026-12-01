// The night desert's trail texture (NightSandTrail.cs; read by NightSand.hlsl NSTrail in the ground shader).
// R the dents, G the rims, B where the sand was trodden flat; a square window round Lulu, desert-local x, z.
// Drawn with GL quads whose texcoord is the window's uv (0..1, v along +z); the vertex shader puts that uv on the screen
// itself (flipped where the platform's render textures start at the top), so what is written at uv is read at uv.
//   pass 0 "shift": the whole window from _MainTex moved by _Shift (uv) and every value lowered by _Decay (the sand
//                   filling back in); outside the old window: nothing
//   pass 1 "stamp": one footprint (or a slide's streak), blended with Max over what is there
Shader "Hidden/Lulu/NightSandTrail"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        ZTest Always ZWrite Off Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
        struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        V vert(A a)
        {
            V o;
            float2 c = a.uv * 2.0 - 1.0;
            #if UNITY_UV_STARTS_AT_TOP
                c.y = -c.y;
            #endif
            o.pos = float4(c, 0.5, 1.0);
            o.uv = a.uv;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Shift"
            Blend Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _Shift;     // xy: uv offset (where this texel was in the old window), z: decay (subtracted), w: -
            float4 frag(V i) : SV_Target
            {
                float2 uv = i.uv + _Shift.xy;
                if (any(uv < 0.0) || any(uv > 1.0)) return 0;
                float4 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0);
                return saturate(c - _Shift.z);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Stamp"
            BlendOp Max
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 _StampA;    // x, y: the centre (uv); z, w: the foot's forward (unit, x z)
            float4 _StampB;    // half length (m), half width (m), the dent (0..1), the rim (0..1)
            float4 _StampC;    // the broad trodden patch: radius (m), strength (0..1); z: how much more rim downhill (0..1); w: the window (m)
            float4 _StampD;    // xy: downhill (unit, x z; 0 = level); z: how much the print smears downhill (m); w -
            float4 frag(V i) : SV_Target
            {
                float2 d = (i.uv - _StampA.xy) * _StampC.w;              // metres from the centre
                float2 f = _StampA.zw, r = float2(f.y, -f.x);
                // a print on a slope slides a little: stretched downhill
                float2 dn = _StampD.xy;
                float sm = max(dot(d, dn), 0.0);
                float2 dd = d - dn * min(sm, _StampD.z);
                float2 q = float2(dot(dd, f) / max(_StampB.x, 1e-3), dot(dd, r) / max(_StampB.y, 1e-3));
                float e = length(q);
                float dent = (1.0 - smoothstep(0.5, 1.0, e)) * _StampB.z;
                float down = saturate(dot(normalize(dd + 1e-5), dn));
                float rim = exp(-pow((e - 1.2) / 0.28, 2.0)) * _StampB.w * (1.0 + _StampC.z * down);
                float broad = (1.0 - smoothstep(0.35, 1.0, length(d) / max(_StampC.x, 1e-3))) * _StampC.y;
                return float4(dent, saturate(rim), max(broad, dent), 0);
            }
            ENDHLSL
        }
    }
}
