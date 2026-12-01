// The water's ripple field (WaterRipples.cs; read by LuluWaterRipple.hlsl in Lulu/Water and Lulu/GorgeWater).
// A square window of the water round the boat (or Lulu), world x, z; R = the surface's height now (m, + up), G = its
// height one step ago. A discrete 2-D wave equation with damping, stepped at a fixed rate; what is pressed into it
// (an oar, the bow, a stem, a fish) spreads out on its own, adds up with everything else and dies away.
// Drawn with GL quads whose texcoord is the window's uv (0..1, v along +z); the vertex shader puts that uv on the screen
// itself (flipped where the platform's render textures start at the top), so what is written at uv is read at uv
// (as Hidden/Lulu/NightSandTrail). The simulation reads texels exactly (LOAD), outside the window: 0.
//   pass 0 "shift": the window moved by whole texels (_Shift.xy): every texel takes what was _Shift texels further on
//   pass 1 "step":  one step of the wave equation
//   pass 2 "stamp": a soft round press (added)
//   pass 3 "line":  a soft press along a segment (added): a blade sweeping, a bow moving
Shader "Hidden/Lulu/WaterRippleSim"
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
        TEXTURE2D(_MainTex);
        float4 _Res;        // x: texels per side, y: 1 / that
        float2 Fetch(int2 p)
        {
            int n = (int)_Res.x;
            if (p.x < 0 || p.y < 0 || p.x >= n || p.y >= n) return 0;
            return LOAD_TEXTURE2D(_MainTex, p).rg;
        }
        int2 Px(float2 uv) { return int2(floor(uv * _Res.x)); }
        ENDHLSL

        Pass
        {
            Name "Shift"
            Blend Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 _Shift;      // xy: whole texels the window moved (the new texel p holds what the old had at p + xy)
            float4 frag(V i) : SV_Target
            {
                return float4(Fetch(Px(i.uv) + int2(round(_Shift.xy))), 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Step"
            Blend Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 _Step;       // x: C^2 (wave speed x step / texel, squared), y: share of the velocity kept per step (damping),
                                // z: viscosity (smooths the finest wrinkles), w: the absorbing edge's width (share of the window)
            float4 _Step2;      // x: share lost per step at the very edge, y: share of the height kept per step (the water
                                // settles back to level: without it the presses, all downwards, leave a standing trench)
            float4 frag(V i) : SV_Target
            {
                int2 p = Px(i.uv);
                float2 c = Fetch(p);
                float2 l = Fetch(p + int2(-1, 0)), r = Fetch(p + int2(1, 0)), d = Fetch(p + int2(0, -1)), u = Fetch(p + int2(0, 1));
                float lapH = l.x + r.x + d.x + u.x - 4.0 * c.x;
                float lapP = l.y + r.y + d.y + u.y - 4.0 * c.y;
                float next = c.x + (c.x - c.y) * _Step.y + _Step.x * lapH + _Step.z * (lapH - lapP);
                // the edge swallows what reaches it (no bounce back into the window)
                float2 uv = (float2(p) + 0.5) * _Res.y;
                float e = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                float k = lerp(1.0 - _Step2.x, 1.0, smoothstep(0.0, max(_Step.w, 1e-3), e)) * _Step2.y;
                return float4(next * k, c.x * k, 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Stamp"
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 _StA;        // xy: the centre (uv), z: its radius (uv), w: how deep it presses (m; + = down)
            float4 _StB;        // x: kick (0 = the surface just set down, 1 = given a push down: it moves on by itself),
                                // y: neutral (0..1): a raised rim round the dent holding the water it pushed aside (1 = as
                                // much as the dent: the press adds no water, so no standing hollow builds up)
            float4 frag(V i) : SV_Target
            {
                float q = length(i.uv - _StA.xy) / max(_StA.z, 1e-6);
                float s = -_StA.w * (exp(-2.0 * q * q) - 0.25 * saturate(_StB.y) * exp(-0.5 * q * q));
                return float4(s, s * (1.0 - saturate(_StB.x)), 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Line"
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 _StA;        // xy: one end (uv), zw: the other (uv)
            float4 _StB;        // x: radius (uv), y: how deep (m; + = down), z: kick, w: neutral (the rims either side)
            float4 frag(V i) : SV_Target
            {
                float2 a = _StA.xy, b = _StA.zw, pa = i.uv - a, ba = b - a;
                float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-12));
                float q = length(pa - ba * h) / max(_StB.x, 1e-6);
                float s = -_StB.y * (exp(-2.0 * q * q) - 0.5 * saturate(_StB.w) * exp(-0.5 * q * q));
                return float4(s, s * (1.0 - saturate(_StB.z)), 0, 0);
            }
            ENDHLSL
        }
    }
}
