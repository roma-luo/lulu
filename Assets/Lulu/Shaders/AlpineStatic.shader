// The alpine meadow's static world (91_AlpineLab, Docs/ALPINE_UNITY.md): mountains, walls, floor, cloud sea, tower.
// Not lit: the texture is the final colour (Blender baked or painted it). FORMAT.md §2 "每块怎么上色":
//   _Kind 0 painted (range, island, far side/back/land, sea): day = _DayTex as is (x _AirK of the day air, normally 0);
//            dawn = grade(day) [mixed with the dawn painting by its coverage, if any], then surface (pk = 1, or
//            1 - painted_dawn where there is a dawn painting)
//   _Kind 1 baked rock (walls, spurs, near side/back/land) and the floor: day = _DayTex + AIR (+ HAZE on the floor);
//            dawn = _DawnTex + AIR(dawn) + surface
//   _Kind 2 the tower: two tones by n.l (no texture), AIR x _AirK; dawn: graded + surface
// _AlpineDawn (0..1) cross-fades the two results. Unity's own fog is not used. Transparent: _DayTex alpha x _Alpha.
Shader "Lulu/AlpineStatic"
{
    Properties
    {
        _Kind ("0 painted, 1 baked rock / floor, 2 tower", Float) = 0
        _DayTex ("Day texture (final colour)", 2D) = "white" {}
        _DawnTex ("Dawn texture (baked dawn light; rock and floor)", 2D) = "white" {}
        _DawnPaint ("Dawn painting (range / island)", 2D) = "white" {}
        _DawnCov ("Dawn painting coverage (R)", 2D) = "black" {}
        _HasDawnTex ("Has a dawn texture (else the day one is graded)", Float) = 0
        _HasDawnPaint ("Has a dawn painting", Float) = 0
        _Tint ("Tint (multiplies the texture)", Color) = (1, 1, 1, 1)
        _Alpha ("Alpha (transparent pieces)", Range(0, 1)) = 1
        _AirK ("Air: share of it this piece takes (day and dawn)", Range(0, 2)) = 1
        _Haze ("Takes the valley haze (the floor)", Range(0, 1)) = 0
        _FarCol ("Floor: far away pulled toward this (FORMAT §8: lighter, cooler)", Color) = (0.62, 0.74, 0.62, 1)
        _FarAmt ("Floor: how far toward it at the far distance (0 = off)", Range(0, 1)) = 0
        _FarD ("Floor: x from (m), y full at (m)", Vector) = (60, 400, 0, 0)
        _TowerLit ("Tower lit colour (linear)", Color) = (0.95, 0.95, 0.93, 1)
        _TowerShade ("Tower shade colour (linear)", Color) = (0.70, 0.74, 0.86, 1)
        _GrassLayer ("The far grass painted on: 0 off, 1 the floor, 2 rock (only its up-facing green)", Float) = 0
        _SeaLayer ("The cloud sea: a procedural cloud over the stretched texture where it is steep", Float) = 0
        _SrcBlend ("Src blend", Float) = 1
        _DstBlend ("Dst blend", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _DayTex_ST, _DawnTex_ST, _DawnPaint_ST, _DawnCov_ST, _Tint, _FarCol, _FarD, _TowerLit, _TowerShade;
            float _Kind, _HasDawnTex, _HasDawnPaint, _Alpha, _AirK, _Haze, _FarAmt, _SrcBlend, _DstBlend, _ZWrite, _Cull, _GrassLayer, _SeaLayer;
        CBUFFER_END
        // the cloud sea's procedural layer (globals): x amount, y/z: normal y from (full) .. to (none), w 1/scale (per m);
        // lit / trough colours (linear); trough.a: how much of the texture's own brightness is kept
        float4 _AlpineSea, _AlpineSeaLit, _AlpineSeaTrough;
        #include "Alpine.hlsl"
        // the tower (globals): day / dawn colour (linear); x the least width on screen (px), y air share, z dawn layers share,
        // w its shaded side x; axis: xz of its axis
        float4 _AlpineTowerDay, _AlpineTowerDawn, _AlpineTowerK, _AlpineTowerAxis;

        // a thin far tower would vanish between the pixels: never narrower than _AlpineTowerK.x pixels
        float3 ALTowerWiden(float3 ws)
        {
            float2 rad = ws.xz - _AlpineTowerAxis.xz;
            float r = length(rad);
            if (r < 1e-3 || _AlpineTowerK.x <= 0.0) return ws;
            float d = distance(ws, _WorldSpaceCameraPos);
            float perPx = 2.0 * d / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);
            float minR = 0.5 * _AlpineTowerK.x * perPx;
            if (r < minR) ws.xz = _AlpineTowerAxis.xz + rad / r * minR;
            return ws;
        }
        ENDHLSL

        Pass
        {
            Name "AlpineUnlit"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            TEXTURE2D(_DayTex); SAMPLER(sampler_DayTex);
            TEXTURE2D(_DawnTex); SAMPLER(sampler_DawnTex);
            TEXTURE2D(_DawnPaint); SAMPLER(sampler_DawnPaint);
            TEXTURE2D(_DawnCov); SAMPLER(sampler_DawnCov);
            float _AlpineFloorK;      // global: the floor's brightness x (tuning)
            #include "AlpinePlant.hlsl"
            // the far grass painted on the ground where no blade stands (globals, linear colours):
            float4 _AlpineGLBase, _AlpineGLTrans, _AlpineGLTrans2, _AlpineGLPatch, _AlpineGLTip, _AlpineGLGround, _AlpineGLGround2;
            float4 _AlpineGLK;   // x amount, y translucent share, z ground-colour share, w stroke amount
            float4 _AlpineGLP;   // x patch noise scale (per m), y lo, z hi, w patch amount
            float4 _AlpineGLD;   // x, y: it comes in between these distances (m); z, w: the strokes fade between these
            float4 _AlpineGLS;   // x strokes across (per m), y along (per m), z shadow reference x (of the bake's mean), w shadow strength
            float4 _AlpineGLM;   // x, y: up-facing from .. to (normal y); z: only where the bake is green (0..1); w: front-lit patch drop

            float3 ALFloorGrass(float3 baked, float bakedMean, float3 posWS, float3 n, float dist, float layer)
            {
                float amt = _AlpineGLK.x * ALsmooth(_AlpineGLD.x, _AlpineGLD.y, dist);
                float up = ALsmooth(_AlpineGLM.x, _AlpineGLM.y, n.y);
                float green = saturate((baked.g - max(baked.r, baked.b)) / max(baked.g, 1e-3) * 4.0);
                float gm = layer > 1.5 ? green : lerp(1.0, green, _AlpineGLM.z);
                amt *= up * gm;
                if (amt <= 0.001) return baked;
                float pfr = ALsmooth(_AlpineGLP.y, _AlpineGLP.z, ALfbm(posWS * _AlpineGLP.x));
                float3 tr = lerp(_AlpineGLTrans.rgb, _AlpineGLTrans2.rgb, 0.5);
                tr = lerp(tr, _AlpineGLPatch.rgb, pfr * _AlpineGLP.w);
                // blade strokes: a noise stretched along the line of sight, fading with distance
                float3 v = normalize(posWS - _WorldSpaceCameraPos);
                float2 f = v.xz; float fl = length(f); f = fl > 1e-4 ? f / fl : float2(0, 1);
                float2 s = float2(-f.y, f.x);
                float2 q = float2(dot(posWS.xz, s) * _AlpineGLS.x, dot(posWS.xz, f) * _AlpineGLS.y);
                float st = ALnoise(float3(q, 0.5)) * 0.65 + ALnoise(float3(q * 2.13 + 7.3, 0.2)) * 0.35;
                float sk = _AlpineGLK.w * (1.0 - ALsmooth(_AlpineGLD.z, _AlpineGLD.w, dist));
                tr = lerp(tr, _AlpineGLTip.rgb, saturate((st - 0.45) * 1.8) * sk);
                float3 base = _AlpineGLBase.rgb * lerp(1.15, 1.0 - _AlpineGLM.w, pfr);
                // the bake's own shadows (the walls' on the meadow) stay: its brightness against its mean
                float sh = saturate(ALlum(baked) / max(bakedMean * _AlpineGLS.z, 1e-4));
                sh = lerp(1.0, sh, _AlpineGLS.w);
                sh = lerp(sh, 1.0, _AlpineDawn * 0.7);
                float3 g = ALGrassAverage(base, tr, _AlpineGLK.y, posWS, sh);
                g *= lerp(0.75, 1.0, sh);
                float3 gr = lerp(_AlpineGLGround.rgb, _AlpineGLGround2.rgb, pfr) * lerp(0.6, 1.0, sh) * ALCloudShadow(posWS);
                g = lerp(g, gr, _AlpineGLK.z);
                g *= lerp(1.0 - sk * 0.3, 1.0 + sk * 0.3, st);
                g *= 1.0 + LGMeadowGlow(posWS);                // (Sound Garden, fluid: the gust bands' light reaches the far grass too)
                return lerp(baked, g, saturate(amt));
            }

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                if (_Kind > 1.5) o.positionWS = ALTowerWiden(o.positionWS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float dist = distance(i.positionWS, _WorldSpaceCameraPos);
                float4 day = float4(1, 1, 1, 1);
                float3 dayC;
                float towerShade = 1.0;
                if (_Kind > 1.5)
                {
                    towerShade = lerp(_AlpineTowerK.w, 1.0, saturate(dot(n, _AlpineSunDir.xyz)));
                    dayC = _AlpineTowerDay.rgb * towerShade;
                }
                else
                {
                    day = SAMPLE_TEXTURE2D(_DayTex, sampler_DayTex, i.uv);
                    dayC = day.rgb * _Tint.rgb;
                }
                float floorK = (_Haze > 0.0 && _AlpineFloorK > 0.0) ? _AlpineFloorK : 1.0;
                dayC *= floorK;
                // the cloud sea where it drapes a steep bump: its painted texture is stretched into streaks there, so
                // a procedural cloud (rolls of light and shade in world xz) takes over by steepness
                if (_SeaLayer > 0.5 && _AlpineSea.x > 0.0)
                {
                    float steep = 1.0 - ALsmooth(_AlpineSea.y, _AlpineSea.z, n.y);
                    if (steep > 0.001)
                    {
                        float2 q = i.positionWS.xz * _AlpineSea.w;
                        float roll = ALfbm(float3(q.x, q.y * 1.7, 0.3));
                        float lit = ALsmooth(0.35, 0.75, roll) * (0.6 + 0.4 * saturate(dot(n, _AlpineSunDir.xyz) + 0.3));
                        float3 cloud = lerp(_AlpineSeaTrough.rgb, _AlpineSeaLit.rgb, lit);
                        // keep the texture's own brightness in it a little, so it sits in the painting
                        cloud *= lerp(1.0, ALlum(dayC) / max(ALlum(_AlpineSeaLit.rgb), 1e-3), _AlpineSeaTrough.a);
                        dayC = lerp(dayC, cloud, steep * _AlpineSea.x);
                    }
                }
                // the floor was baked as if seen from near by; far off it goes lighter and cooler (FORMAT §8)
                if (_FarAmt > 0.0) dayC = lerp(dayC, _FarCol.rgb, _FarAmt * ALsmooth(_FarD.x, _FarD.y, dist));
                // where no blade stands: the grass painted on, lit like the blades, the bake's shadows kept
                float bakedMean = 1.0;
                if (_GrassLayer > 0.5)
                {
                    bakedMean = ALlum(SAMPLE_TEXTURE2D_LOD(_DayTex, sampler_DayTex, i.uv, 14).rgb * _Tint.rgb * floorK);
                    dayC = ALFloorGrass(dayC, bakedMean, i.positionWS, n, dist, _GrassLayer);
                }

                float airK = _Kind > 1.5 ? _AlpineTowerK.y : _AirK;
                float3 col = dayC;
                if (_Kind > 0.5) col = ALAirDay(col, i.positionWS, dist, airK);
                else if (_AirK > 0.0) col = ALAirDay(col, i.positionWS, dist, airK);
                if (_Haze > 0.0) col = lerp(col, ALHaze(col, i.positionWS, dist), _Haze);

                float dawn = _AlpineDawn;
                if (dawn > 0.001)
                {
                    float3 dc;
                    if (_Kind > 1.5)
                    {
                        dc = ALAirDawn(_AlpineTowerDawn.rgb * towerShade, dist, airK);
                        dc = lerp(dc, ALSurface(dc, i.positionWS, n, dist, 1.0), _AlpineTowerK.z);
                    }
                    else if (_Kind > 0.5)
                    {
                        if (_HasDawnTex > 0.5)
                        {
                            dc = SAMPLE_TEXTURE2D(_DawnTex, sampler_DawnTex, i.uv).rgb * _Tint.rgb * floorK;
                            if (_GrassLayer > 0.5)
                                dc = ALFloorGrass(dc, ALlum(SAMPLE_TEXTURE2D_LOD(_DawnTex, sampler_DawnTex, i.uv, 14).rgb * _Tint.rgb * floorK), i.positionWS, n, dist, _GrassLayer);
                        }
                        else dc = ALGrade(dayC, i.positionWS, n);
                        if (_FarAmt > 0.0) dc = lerp(dc, ALGrade(_FarCol.rgb, i.positionWS, n), _FarAmt * ALsmooth(_FarD.x, _FarD.y, dist));
                        dc = ALAirDawn(dc, dist, airK);
                        dc = ALSurface(dc, i.positionWS, n, dist, 1.0);
                    }
                    else
                    {
                        dc = ALGrade(dayC, i.positionWS, n);
                        float pk = 1.0;
                        if (_HasDawnPaint > 0.5)
                        {
                            float3 paint = SAMPLE_TEXTURE2D(_DawnPaint, sampler_DawnPaint, i.uv).rgb * _Tint.rgb;
                            float cov = SAMPLE_TEXTURE2D(_DawnCov, sampler_DawnCov, i.uv).r;
                            dc = lerp(dc, lerp(ALGrade(paint, i.positionWS, n), paint, _AlpineGrade.z), cov);
                            pk = 1.0 - _AlpineGrade.z;
                        }
                        if (_AirK > 0.0) dc = ALAirDawn(dc, dist, _AirK);
                        dc = ALSurface(dc, i.positionWS, n, dist, pk);
                    }
                    col = lerp(col, dc, dawn);
                }
                return half4(col, day.a * _Alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, _LightDirection));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
