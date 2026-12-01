// (2026-11-25, Roma: the key caps are frosted glass) The blurred picture behind a key cap: KeyCaps draws a cap-shaped quad
// with this; it shows the small blurred copy of the screen (KeyCapsBlur) at the quad's own place on the screen, cut to the
// cap's rounded shape (_MainTex's alpha). Under Resources so the build keeps it.
Shader "Lulu/UIGlass"
{
    Properties
    {
        _MainTex ("Mask (alpha)", 2D) = "white" {}
        _Blur ("Blurred screen", 2D) = "black" {}
        _Alpha ("Alpha", Float) = 1
        _Flip ("Flip the screen's y", Float) = 0
        _Gamma ("Gamma", Float) = 1
        _Sat ("Saturation", Float) = 1.15
        _Spread ("Tap spread (texels)", Float) = 1.5
        _Screen ("Screen size (px)", Vector) = (1920, 1080, 0, 0)
        _Texel ("Blur texel (uv)", Vector) = (0.004, 0.007, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Blur;
            float _Alpha, _Flip, _Gamma, _Sat, _Spread;
            float4 _Screen, _Texel;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 s = i.pos.xy / _Screen.xy;
                if (_Flip > 0.5) s.y = 1.0 - s.y;
                float2 d = _Texel.xy * _Spread;
                float3 c = tex2D(_Blur, s).rgb * 2.0;
                c += tex2D(_Blur, s + float2(d.x, 0)).rgb + tex2D(_Blur, s - float2(d.x, 0)).rgb;
                c += tex2D(_Blur, s + float2(0, d.y)).rgb + tex2D(_Blur, s - float2(0, d.y)).rgb;
                c += tex2D(_Blur, s + d).rgb + tex2D(_Blur, s - d).rgb;
                c += tex2D(_Blur, s + float2(d.x, -d.y)).rgb + tex2D(_Blur, s + float2(-d.x, d.y)).rgb;
                c /= 10.0;
                c = pow(max(c, 0.0), _Gamma);
                float l = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(float3(l, l, l), c, _Sat);
                return fixed4(c, tex2D(_MainTex, i.uv).a * _Alpha);
            }
            ENDCG
        }
    }
}
