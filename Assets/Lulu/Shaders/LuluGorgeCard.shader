// The gorge's cloud and mist cards (JSON cards, Blender SC_CLOUDS / SC_GORGE_MIST / SC_NIGHT_MIST): a quad that turns to
// the camera about the vertical only (GorgeDirector turns it), pivot at its bottom middle.
// (2026-11-25) Ported kind by kind from Blender's scenery_kit.cloud_material(), on Blender's noise (Gorge.hlsl GZfbmB):
//   sky   ONE painted mass: 3-5 bumps of very different sizes (GorgeCard.Bumps, seeded), a low body joining them, the
//         outline warped by noise, tatters off the lower sides, an edge hard in places and melting in others
//         (SC_SKYC_EDGE); inside three tone blocks (cool base, mid, lit top; ragged borders SC_SKYC_BRUSH), lit on the
//         sun's side; dusk colours by t. Pure emission, no air (Blender's card is emission + transparency).
//   bank  a heap with a billowing top, edge SC_CLOUD_SOFT, lit top -> cool belly by depth, inner billows.
//   wisp  a thin band (Gaussian across), broken.
//   gbank the gorge's low mist: thin, feathered, ragged top, the haze's colour.
//   nbank, halo: the night's (the old soft heap / a radial glow).
// Colours as Blender: lit = (1 - SC_CLOUD_SUN + SC_CLOUD_SUN x sun colour) x SC_CLOUD_LIT x the horizon's brightness;
// shade = the haze's colour (tm["haze"][4]: the WARM one) pulled SC_CLOUD_SHADE_WARM to the horizon x SC_CLOUD_SHADE
// (x SC_CUMULUS_SHADE for sky).
// Property block (GorgeDirector): _CardA x opacity x fade, y seed, z kind (0 bank, 1 wisp, 2 sky, 3 gbank, 4 nbank, 5 halo),
// w aspect; _CardB x half width of the mass (card heights), y vb (its base), z bumps, w 1 = inside the gorge;
// _CardBumps[6] (x, y, r, 0) in card heights.
Shader "Lulu/GorgeCard"
{
    Properties
    {
        [Header(Old soft heap night bank)]
        _Lit ("the lit top x the key light (+ sky)", Vector) = (1, 0.97, 0.92, 1)
        _Shade ("the belly (x the sky light)", Vector) = (0.62, 0.66, 0.86, 1)
        _Soft ("edge softness", Range(0.01, 0.6)) = 0.22
        _Lump ("lumps on the edge", Range(0, 1)) = 0.45
        _Air ("x the scene's air on it (bank, wisp, gbank, nbank; Blender puts none on any)", Range(0, 1)) = 0
        _Alpha ("x the opacity", Range(0, 2)) = 1
        _Core ("(night bank) how the opacity falls from the middle to the edge", Range(0, 1)) = 0.8
        _CoreHeight ("(night bank) how much of that is upward", Range(0, 1)) = 0.5
        _SoftDepth ("metres over which a card fades where it meets what is behind it (the ground, the walls)", Float) = 18
        [Header(Blender colours)]
        _CloudLit ("SC_CLOUD_LIT: the lit top x the horizon's brightness", Float) = 2.2
        _CloudSun ("SC_CLOUD_SUN: how far the lit top takes the sun's colour", Range(0, 1)) = 0.55
        _CloudShade ("SC_CLOUD_SHADE: the belly x the haze's cool colour", Range(0, 2)) = 0.5
        _CloudShadeWarm ("SC_CLOUD_SHADE_WARM: the belly pulled to the horizon's colour", Range(0, 1)) = 0.2
        _CumulusShade ("SC_CUMULUS_SHADE: x the shade for the sky clouds", Range(0, 2)) = 1.2
        _GMist ("x SC_GMIST_LIT (lit, in the gorge), y SC_GMIST_OPA, z SC_GMIST_TOP, w SC_GMIST_VALUE", Vector) = (0.6, 0.4, 0.55, 1.05)
        [Header(Sky clouds SC_SKYC)]
        _SkyWarp ("SC_SKYC_WARP", Float) = 0.22
        _SkyTatter ("SC_SKYC_TATTER", Float) = 0.7
        _SkyEdge ("SC_SKYC_EDGE: how far the edge melts where it is soft (it is hard, 0.015, elsewhere)", Float) = 0.2
        _SkyEdgeMin ("the hard edge's width (card heights; Blender 0.015)", Float) = 0.015
        _SkyBrush ("SC_SKYC_BRUSH: the wobble on the tone blocks' borders", Float) = 0.35
        _SkyBands ("SC_SKYC_BANDS x shade -> mid, y mid -> lit, z SC_SKYC_MID, w the blocks' border width", Vector) = (0.32, 0.58, 0.5, 0.02)
        _SkyDuskT ("SC_SKYC_DUSK_T", Vector) = (0.35, 0.45, 0, 0)
        _SkyDuskShade ("SC_SKYC_DUSK_SHADE (sRGB)", Color) = (0.45, 0.36, 0.62, 1)
        _SkyDuskLit ("SC_SKYC_DUSK_LIT (sRGB)", Color) = (1, 0.72, 0.62, 1)
        _SkyDuskK ("SC_SKYC_DUSK_K", Float) = 0.9
        [Header(Banks SC_CLOUD)]
        _BankSoft ("SC_CLOUD_SOFT: share of the card, the soft edge", Float) = 0.05
        _BankBillow ("SC_CLOUD_BILLOW", Float) = 0.24
        _BankLump ("SC_CLOUD_LUMP", Range(0, 1)) = 0.3
        _BankDepth ("SC_CLOUD_DEPTH", Float) = 0.55
        [Header(Night mist on the saddle nbank SC_NIGHT_MIST)]
        _NMistCol ("SC_NMIST_COLOUR (its moonlit colour)", Color) = (0.48, 0.58, 1, 1)
        _NMistK ("SC_NMIST_K: x the colour (emission)", Range(0, 2)) = 0.14
        [Header(Night heaps vheap SC_VCLOUD_HEAPS as painted cards)]
        _HeapLit ("SC_VCLOUD_LIT: the side lit by the clouds' own key (gorge.heap_key)", Color) = (0.55, 0.65, 1, 1)
        _HeapLitK ("x that colour (emission)", Range(0, 3)) = 0.55
        _HeapBody ("SC_NCLOUD_BODY: the shaded sides and the core", Color) = (0.12, 0.15, 0.38, 1)
        _HeapBodyK ("x that colour", Range(0, 4)) = 1.6
        _HeapRim ("SC_NCLOUD_RIM: the silver edge towards the moon (backlit)", Color) = (0.48, 0.58, 0.92, 1)
        _HeapRimK ("x amount, y width (share of a dome's depth), z how far round from the moon's side it reaches (0 = only the edge facing it), w the opacity left at the very edge (thin, the sky through it)", Vector) = (1.2, 0.18, 0.35, 0.5)
        _HeapShape ("x the edge's softness (card heights), y the inner lumps' light, z their size (card heights), w the outline's scallops", Vector) = (0.07, 0.25, 0.09, 0.06)
        _HeapForm ("x the mound's height (card heights), y a dome's depth as a share of its radius (SC_VCLOUD_ROUND), z light wrap, w the outline's warp", Vector) = (0.5, 0.75, 0.6, 0.12)
        _HeapAir ("x the night air on them", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Gorge.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Lit, _Shade; float _Soft, _Lump, _Air, _Alpha, _Core, _CoreHeight, _SoftDepth;
                float _CloudLit, _CloudSun, _CloudShade, _CloudShadeWarm, _CumulusShade; float4 _GMist;
                float _SkyWarp, _SkyTatter, _SkyEdge, _SkyEdgeMin, _SkyBrush; float4 _SkyBands, _SkyDuskT, _SkyDuskShade, _SkyDuskLit; float _SkyDuskK;
                float _BankSoft, _BankBillow, _BankLump, _BankDepth;
                float4 _NMistCol; float _NMistK;
                float4 _HeapLit, _HeapBody, _HeapRim, _HeapRimK, _HeapShape, _HeapForm; float _HeapLitK, _HeapBodyK, _HeapAir;
            CBUFFER_END
            float4 _GorgeHeapKey;       // xyz: towards the night heaps' own key (SC_VCLOUD_KEY, world), w its strength x
            float4 _CardA, _CardB;
            float4 _CardBumps[6];
            float4 _GorgeSunTint;       // rgb: the sun's colour (linear, no strength), w: 1 = the sun on the left (lit on the left)
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; float4 screen : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }
            float NZ(float ua, float v, float sx, float sy, float seed, float det) { return GZfbmB(float3(ua * sx, v * sy, seed), det); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float seed = _CardA.y;
                float kind = _CardA.z;
                float asp = max(_CardA.w, 0.1);
                bool ing = _CardB.w > 0.5;
                // Blender's card: u -1..1 across, v 0..1 up; ua = u in card heights
                float u = uv.x * 2.0 - 1.0, v = uv.y;
                float ua = u * asp * 0.5, au = abs(u);
                float bs = seed * 7.31;
                float3 hor = _GorgeSkyHor.rgb;
                float hb = max((hor.r + hor.g + hor.b) / 3.0, 0.05);
                float3 litc = (1.0 - _CloudSun + _CloudSun * _GorgeSunTint.rgb) * _CloudLit * hb * (ing ? _GMist.x : 1.0);
                // (Blender reads tm["haze"][4] here, which is the haze's WARM (sun-side) colour, not the cool one its comment
                // says: that is what gives the approved frame its beige cloud bases; kept as Blender has it)
                float3 shc = lerp(_GorgeHazeWarm.rgb, hor, _CloudShadeWarm) * _CloudShade;
                float dens = 0.0;
                float3 c = 0;
                float air = _Air;
                int k = (int)round(kind);
                if (k == 2)
                {
                    // ---- a painted sky cloud
                    float hw = max(_CardB.x, 0.05), vb = _CardB.y;
                    int nb = (int)round(_CardB.z);
                    float wx = ua + (NZ(ua, v, 1.6, 1.6, bs + 11.0, 2.0) - 0.5) * _SkyWarp;
                    float wy = v + (NZ(ua, v, 1.6, 1.6, bs + 23.0, 2.0) - 0.5) * _SkyWarp * 0.7;
                    float f = -10.0;
                    [unroll] for (int j = 0; j < 6; j++)
                    {
                        if (j >= nb) break;
                        float4 B = _CardBumps[j];
                        float dx = wx - B.x, dy = (wy - B.y) * 1.25;
                        f = max(f, 1.0 - sqrt(dx * dx + dy * dy) / max(B.z, 0.01));
                    }
                    float body = 1.0 - (pow(abs(ua / hw), 2.0) + pow(abs((wy - vb - 0.1) / 0.16), 2.0));
                    f = max(f, body * 0.6);
                    f += (NZ(ua, v, 3.2, 3.2, bs + 31.0, 2.0) - 0.5) * 0.45;
                    f += (NZ(ua, v, 9.0, 9.0, bs + 37.0, 3.0) - 0.5) * 0.22;
                    float st = NZ(ua, v, 0.7, 7.0, bs + 41.0, 3.0);
                    float lowside = GZramp(v, vb, vb + 0.06) * GZramp(v, vb + 0.32, vb + 0.12);
                    float tat = GZramp(st, 0.5, 0.75) * lowside * GZramp(abs(ua / hw), 1.35, 0.6);
                    f = max(f, tat * _SkyTatter - 0.02);
                    float bl = vb + (NZ(ua, v, 2.5, 1.0, bs + 47.0, 2.0) - 0.5) * 0.05;
                    f *= GZramp(v - bl, 0.0, 0.05);
                    f *= GZramp(v, 0.99, 0.9);
                    float ew = _SkyEdgeMin + GZramp(NZ(ua, v, 1.8, 1.8, bs + 53.0, 2.0), 0.35, 0.65) * _SkyEdge;
                    ew = max(ew, fwidth(f) * 0.75);      // (never under a pixel: no stair-stepped edge)
                    dens = GZramp(f, 0.0, ew);
                    float side = _GorgeSunTint.w > 0.5 ? 1.0 : -1.0;
                    float L = GZramp(v, vb, vb + 0.7) * 0.55 + (ua / hw) * (-0.28 * side) + min(f, 0.6) * 0.35;
                    L += (NZ(ua, v, 4.0, 6.0, bs + 59.0, 3.0) - 0.5) * _SkyBrush;
                    float e = max(_SkyBands.w, fwidth(L) * 0.75);
                    float kmid = GZramp(L, _SkyBands.x - e, _SkyBands.x + e), klit = GZramp(L, _SkyBands.y - e, _SkyBands.y + e);
                    float dk = GZsmooth(_SkyDuskT.x, _SkyDuskT.y, _GorgeLayers.z);
                    float3 sh3 = lerp(shc * _CumulusShade, _SkyDuskShade.rgb * _SkyDuskK, dk);
                    float3 li3 = lerp(litc, _SkyDuskLit.rgb * _SkyDuskK, dk);
                    float3 mi3 = lerp(sh3, li3, _SkyBands.z);
                    c = lerp(lerp(sh3, mi3, kmid), li3, klit);
                    air = 0.0;
                }
                else if (k == 0)
                {
                    // ---- a bank: billowing top, soft foot and sides, lumps; lit top -> cool belly
                    float b1 = GZfbmB(float3(ua * 1.1, bs, 0.0), 1.0), b2 = GZfbmB(float3(ua * 3.3, bs + 3.0, 0.0), 0.0);
                    float tp = 0.58 + (b1 - 0.5) * 2.0 * _BankBillow + (b2 - 0.5) * 0.8 * _BankBillow - u * u * 0.2;
                    tp = min(tp, 0.97 - _BankSoft);
                    float inside = tp - v;
                    float soft = max(_BankSoft, fwidth(inside) * 0.75);
                    dens = GZramp(inside, 0.0, soft) * GZramp(v, 0.0, 0.25) * GZramp(au, 1.0, 0.55);
                    float lm = GZramp(GZfbmB(float3(ua * 1.6, v * 1.6, bs + 1.0), 3.0), 0.28, 0.62);
                    dens *= (1.0 - _BankLump) + lm * _BankLump;
                    float depth = inside / max(tp, 0.05);
                    float lit = GZramp(depth, _BankDepth, 0.0);
                    float inner = GZramp(GZfbmB(float3(ua * 2.2, v * 2.2, bs + 5.0), 2.0), 0.45, 0.7);
                    lit = max(lit, inner * 0.55);
                    c = lerp(shc, litc, saturate(lit));
                }
                else if (k == 1)
                {
                    // ---- a wisp: a thin broken band
                    float cc = 0.5 + (GZfbmB(float3(ua * 0.15, bs, 0.0), 1.0) - 0.5) * 0.5;
                    float th = (1.0 - au * au) * 0.32;
                    float dv = (v - cc) / max(th, 0.01);
                    dens = exp(-dv * dv);
                    float br = GZramp(GZfbmB(float3(ua * 0.5, v * 3.0, bs), 3.0), 0.3, 0.65);
                    dens *= 0.35 + br * 0.65;
                    dens *= GZramp(au, 1.0, 0.6);
                    float lit = 0.45 + GZramp(v, cc, cc + 0.4) * 0.55;
                    c = lerp(shc, litc, lit);
                }
                else if (k == 3 || k == 4)
                {
                    // ---- the gorge's low mist; (2026-11-25) and the night's mist on the saddle (nbank): Blender gives it the
                    // same feathered shape, coloured SC_NMIST_COLOUR x SC_NMIST_K (it was the old soft heap lit by the sun's
                    // warm key: a lilac slab in the gap)
                    float top = _GMist.z + (GZfbmB(float3(ua * 0.9, bs + 3.0, 0.0), 2.0) - 0.5) * 0.5;
                    dens = GZramp(v, 0.0, 0.35) * GZramp(top - v, 0.0, 0.4) * GZramp(au, 1.0, 0.15);
                    float pz = GZramp(GZfbmB(float3(ua * 1.3, v * 2.5, bs), 2.0), 0.3, 0.72);
                    dens *= 0.15 + pz * 0.85;
                    c = k == 4 ? _NMistCol.rgb * _NMistK : _GorgeHazeWarm.rgb * _GMist.w;     // (Blender: lin(tm["haze"][4]), the warm one, as above)
                }
                else if (k == 6)
                {
                    // ---- (2026-11-25) a night heap (Blender's volume clouds SC_VCLOUD_HEAPS, as a painted card): a broad
                    // mound with domes on it (GorgeCard.MakeHeap), each a half ellipsoid seen from the front, so every point
                    // has a depth and a normal; lit by the heaps' own key (lit top-left, shaded right and under, as Blender's
                    // SC_VCLOUD_KEY), a silver edge on the domes' rims facing the moon behind them, soft lumps inside, the
                    // outline soft and scalloped.
                    float hw = max(_CardB.x, 0.05), vb = _CardB.y;
                    int nb = (int)round(_CardB.z);
                    float wx = ua + (NZ(ua, v, 1.1, 1.1, bs + 11.0, 2.0) - 0.5) * _HeapForm.w;
                    float wy = v + (NZ(ua, v, 1.1, 1.1, bs + 23.0, 2.0) - 0.5) * _HeapForm.w * 0.6;
                    // the mound (a half ellipse on the base)
                    float mh = max(_HeapForm.x, 0.05);
                    float mx = wx / hw, my = (wy - vb) / mh;
                    float qm = 1.0 - mx * mx - my * my;
                    float zm = sqrt(max(qm, 0.0)) * mh;
                    // e: how far inside the outline (1 - (d / r)^2 of the shape that reaches furthest; smooth at the edge,
                    // unlike the depth z, whose slope is endless there and stair-steps)
                    float e = qm * mh;
                    float rnd = max(_HeapForm.y, 0.1);
                    // the depth and the normal: a soft maximum over the mound and the domes (a hard one draws a seam where
                    // one dome's dark underside meets the next one's lit top)
                    float zs[7]; float3 ns[7];
                    zs[0] = zm; ns[0] = normalize(float3(mx / hw, my / mh, max(sqrt(max(qm, 0.0)), 0.02)));
                    float z = zm;
                    [unroll] for (int j = 0; j < 6; j++)
                    {
                        float4 B = _CardBumps[j];
                        float dx = (wx - B.x) / max(B.z, 0.01), dy = (wy - B.y) / max(B.z * rnd, 0.01);
                        float q = 1.0 - dx * dx - dy * dy;
                        bool used = j < nb;
                        if (used) e = max(e, q * B.z);
                        zs[j + 1] = used ? sqrt(max(q, 0.0)) * B.z * rnd : -1.0;
                        ns[j + 1] = normalize(float3(dx / max(B.z, 0.01), dy / max(B.z * rnd, 0.01), max(sqrt(max(q, 0.0)), 0.02) / max(B.z * rnd, 0.01)));
                        z = max(z, zs[j + 1]);
                    }
                    float3 nrm = 0; float wsum = 0.0;
                    [unroll] for (int k2 = 0; k2 < 7; k2++)
                    {
                        float wk = zs[k2] > 0.0 ? exp((zs[k2] - z) / 0.04) : 0.0;
                        nrm += ns[k2] * wk; wsum += wk;
                    }
                    nrm = wsum > 0.0 ? normalize(nrm) : float3(0, 0, 1);
                    // the outline scalloped by small lumps, and soft; the base melts away upward over 0.22 card heights
                    // (behind the far ridges anyway, but never a ruled line)
                    float lump = NZ(ua, v, 1.0 / max(_HeapShape.z, 0.01), 1.0 / max(_HeapShape.z, 0.01), bs + 31.0, 2.0) - 0.5;
                    float ee = e + lump * _HeapShape.w;
                    float soft = max(_HeapShape.x, fwidth(ee) * 1.5);
                    dens = GZsmooth(0.0, soft, ee) * GZsmooth(vb, vb + 0.22, wy + lump * 0.1);
                    dens *= lerp(_HeapRimK.w, 1.0, GZsmooth(0.0, 0.18, z));       // (thin at the edges: the sky shows through, as a volume's)
                    // the key (world -> the card's right / up / towards the eye)
                    float3 right = normalize(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                    float3 toEye = -normalize(float3(UNITY_MATRIX_M._m02, UNITY_MATRIX_M._m12, UNITY_MATRIX_M._m22));
                    float3 up = normalize(cross(right, toEye));
                    float3 Lw = normalize(_GorgeHeapKey.xyz + 1e-5);
                    float3 Lc = float3(dot(Lw, right), dot(Lw, up), dot(Lw, toEye));
                    float wrap = _HeapForm.z;
                    float lit = saturate((dot(nrm, Lc) + wrap) / (1.0 + wrap));
                    lit = saturate(lit + lump * _HeapShape.y);
                    float3 body = _HeapBody.rgb * _HeapBodyK, litc2 = _HeapLit.rgb * _HeapLitK * _GorgeHeapKey.w;
                    c = lerp(body, litc2 + body, lit);
                    // the silver edge on the side towards the moon (it is behind them: the edges glow, not the faces)
                    float3 Mw = normalize(_GorgeMoonDir.xyz + 1e-5);
                    float2 Mc = float2(dot(Mw, right), dot(Mw, up));
                    float2 Mn = Mc / max(length(Mc), 1e-4);
                    float thin = GZramp(z / max(_HeapRimK.y * 0.5, 0.005), 1.0, 0.0);
                    float face = GZramp(dot(normalize(nrm.xy + 1e-5), Mn), -_HeapRimK.z, 1.0);
                    c += _HeapRim.rgb * _HeapRimK.x * thin * face * face * dens;
                    air = _HeapAir;
                }
                else if (k == 5)
                {
                    float rr = length(float2(u, v * 2.0 - 1.0));
                    dens = exp(-rr * rr * 4.0);
                    c = _Lit.rgb * hb;
                }
                else
                {
                    // ---- the night bank: the old soft heap
                    float2 q = float2(u, v);
                    float lumps = GZfbm(float3(uv.x * asp * 0.6, seed * 3.1, seed), 2.0);
                    float top = 0.55 + (lumps - 0.5) * 2.0 * _Lump;
                    float edgeX = 1.0 - q.x * q.x;
                    float shape = (top * edgeX) - q.y;
                    dens = GZramp(shape, 0.0, _Soft) * GZramp(q.y, 0.0, 0.31);
                    float inside = saturate(shape / max(top * edgeX, 0.05));
                    float rad = 1.0 - saturate(length(float2(q.x, (q.y / max(top, 0.05)) * _CoreHeight)));
                    dens *= lerp(1.0, saturate(inside * 0.6 + rad * 0.6), _Core);
                    float3 lit = _Lit.rgb * (_GorgeSunCol.rgb + GZSkyLight(float3(0, 1, 0)));
                    float3 sh = _Shade.rgb * GZSkyLight(float3(0, 0, 1)) * 1.4;
                    c = lerp(sh, lit, GZramp(q.y, 0.0, max(top * edgeX, 0.05)));
                }
                float a = saturate(dens) * saturate(_CardA.x) * _Alpha * (ing ? _GMist.y : 1.0);
                // soft where it meets the ground or a wall behind it
                float sceneZ = LinearEyeDepth(SampleSceneDepth(i.screen.xy / i.screen.w), _ZBufferParams);
                a *= saturate((sceneZ - i.screen.w) / max(_SoftDepth, 0.01));
                if (a <= 0.003) discard;
                if (air > 0.0) c = GZHaze(c, i.positionWS, air);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
