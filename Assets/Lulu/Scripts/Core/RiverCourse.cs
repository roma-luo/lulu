using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The shape of the river, in one place (DECISIONS 2026-11-11, Docs/art/reference/LULU-river.jpg; DECISIONS_LOG 1, 43).
    /// The Z range is the one in TECH_PLAN §3 and does not change. Inside it:
    ///   · rowing stretch (z 476 → 970): a narrow stream that winds from side to side under a roof of great lotus
    ///     leaves. The bends and the leaves hide the tower: here, and only here, it cannot be seen.
    ///   · the roof thins (z 850 → 1230) and the tower shows.
    ///   · the garden stretch (z 970 → 1620): the stream goes on winding, a little wider, under open sky, between
    ///     banks that come and go. It was a straight 25 m canal to the tower; Roma, 2026-11-11: "应该是像你到了一个
    ///     后花园，就弯弯延延，结果你摸索到了一个后花园的感觉".
    ///   · the pool (z 1620 → 1672): it straightens and opens into the wide water at the tower's foot.
    /// Nothing here is even (Roma, same day: the banks were "很等距"): each bank has its own line, with narrows,
    /// coves and small wobbles; the shore rises steeply in one place and shelves away for metres in another; the
    /// land behind it rolls.
    /// The scene builder (banks, water), the boat (staying in the channel), the river's life (leaves, flowers, fish)
    /// and the automated run-through all read the course from here, so they cannot disagree.
    ///
    /// (2026-11-25, 〔J11〕, TECH_PLAN §3 "Changed 2026-11-25") The river now ends at EndZ 1000: the rowing stretch (to RowEndZ
    /// 970, where the gorge, chapter 4, takes the boat over) and 30 m more, which lie under the gorge's first leaves. The garden
    /// and the pool are out of the flow: nothing past EndZ is built. The curves themselves are unchanged, number for number,
    /// over z 468–970 (LuluTests.River_RowingStretch_IsUnchanged): that is why OpenEndZ and PoolZ keep their old values though
    /// both now lie past the end. The functions still answer there, and RiverLife (session D's) still reads PoolZ.
    /// </summary>
    public static class RiverCourse
    {
        public const float StartZ = 468f, EndZ = 1000f;        // (EndZ was 1672, into the white disc)
        public const float RowEndZ = 970f;          // the end of the rowing stretch (Chapter3River.slowEndZ); chapter 4 starts here (J11)
        public const float OpenEndZ = 1150f;        // by here the roof has mostly gone (past EndZ since 2026-11-25; the curves before it use it)
        public const float PoolZ = 1620f;           // from here it straightened and widened into the pool (gone since 2026-11-25; kept, see above)
        public const float WaterY = 4.95f, BankY = 6f, BedY = 3.6f;

        // Rowing stretch: about 5.5 m of water where both banks keep to their line (Roma, 2026-11-14: "可以", the Blender
        // river's HALF 2.7; it was 4.6, about 9 m). Docs/RIVER_PORT_PLAN.md §6.1 lists everything that depends on it.
        public const float RowHalf = 2.75f;
        // the banks' wandering (narrows, coves, wobble) under the roof, as a share of the garden's (the Blender river:
        // ±0.8 m and ±0.45 m and coves of up to 3.2 m on a 2.7 m half width)
        public const float RowIrregular = 0.45f;
        // the narrowest half width allowed under the roof (a soft floor: the bank never runs along it as a straight line);
        // the boat is 1.3 m wide and Boat keeps it 0.9 m off each bank
        public const float RowMinHalf = 2.4f;
        const float NarrowHalf = RowHalf;
        const float GardenHalf = 6.2f;              // the garden stretch
        const float WideHalf = 12.5f;               // the pool: about 25 m (the narrative's width)

        /// <summary>0 in the winding stretch under the roof, 1 once the roof has gone.</summary>
        public static float Openness(float z) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RowEndZ - 60f, OpenEndZ, z));

        /// <summary>How much of the sky the lotus roof covers at z: 1 over the rowing stretch, 0 on the open river.</summary>
        public static float Canopy(float z) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RowEndZ - 120f, OpenEndZ + 80f, z));

        /// <summary>0 along the stream, 1 in the pool at the tower's foot.</summary>
        public static float Pool(float z) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PoolZ - 20f, PoolZ + 30f, z));

        /// <summary>How irregular the banks are allowed to be at z: nothing at the dock and in the pool (the gates,
        /// the jetty and the white disc were built to the plain shape).</summary>
        static float Wild(float z) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(500f, 530f, z)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PoolZ - 40f, PoolZ, z)));

        /// <summary>X of the middle of the stream at z.</summary>
        public static float CenterX(float z)
        {
            // straight for the first metres (the dock) and again at the end (into the pool, into the white disc)
            float ease = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(482f, 520f, z)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PoolZ - 70f, PoolZ, z)));
            // under the roof: one long swing and a smaller one across it, so no two bends are alike
            // (the sizes keep the stream within about 35° of the way to the tower: the boat's clamp, the test)
            float row = Mathf.Sin((z - 482f) / 118f * Mathf.PI * 2f) * 11f + Mathf.Sin((z - 482f) / 73f * Mathf.PI * 2f + 1.3f) * 1.2f;
            // the garden: longer, wider wanderings
            float garden = Mathf.Sin((z - 482f) / 163f * Mathf.PI * 2f + 0.9f) * 13.5f + Mathf.Sin((z - 482f) / 79f * Mathf.PI * 2f + 2.1f) * 1.6f;
            return Mathf.Lerp(row, garden, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RowEndZ - 40f, OpenEndZ + 40f, z))) * ease;
        }

        /// <summary>Half the width of the water at z if both banks kept to their line (no coves, no narrows).</summary>
        static float BaseHalf(float z)
        {
            float dock = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(470f, 500f, z));      // a small pool at the dock
            float b = Mathf.Lerp(Mathf.Lerp(NarrowHalf, GardenHalf, Openness(z)), WideHalf, Pool(z)) + dock * 3f;
            // (§11.13) the drop stretch opens into a pool (Lulu sinks and swims here: under the water it is a body of water, not a ditch)
            return Mathf.Lerp(b, Mathf.Max(b, DropWideHalf), DropWideAmount(z));
        }

        /// <summary>How far the water reaches from the middle of the stream on one side at z (side −1 = left, +1 = right).
        /// Each bank has its own line: it draws in and out by a metre or two all the time, opens now and then into
        /// a cove several metres deep, and its edge is never straight for more than a couple of metres.</summary>
        public static float SideWidth(float z, int side)
        {
            float b = BaseHalf(z);
            float wild = Wild(z);
            if (wild <= 0f) return b;
            float s = side < 0 ? 13.7f : 71.3f;
            float slow = (Mathf.PerlinNoise(z * 0.043f, s) - 0.5f) * 4.4f;                        // narrows and widenings
            float cove = Mathf.Max(0f, Mathf.PerlinNoise(z * 0.019f + 7f, s + 40f) - 0.58f) * 17f;  // now and then a cove, up to 5 or 6 m
            float fine = (Mathf.PerlinNoise(z * 0.31f, s + 80f) - 0.5f) * 1.1f;                    // the edge itself wobbles
            float open = Openness(z);
            float irregular = Mathf.Lerp(RowIrregular, 1f, open);
            float w = b + (slow + cove + fine) * wild * irregular;
            // a soft floor (smooth maximum), so a narrow reach still wanders instead of running dead straight along it
            float floor = Mathf.Lerp(RowMinHalf, 3.7f, open), k = Mathf.Lerp(0.8f, 0.01f, open);
            float h = Mathf.Clamp01(0.5f + 0.5f * (w - floor) / k);
            return Mathf.Lerp(floor, w, h) + k * h * (1f - h);
        }

        /// <summary>Half the width of the water the boat can count on at z: the nearer of the two banks.</summary>
        public static float HalfWidth(float z) => Mathf.Min(SideWidth(z, -1), SideWidth(z, 1));

        public static Vector3 Center(float z) => new Vector3(CenterX(z), WaterY, z);

        /// <summary>Direction of the stream at z (unit, in the XZ plane, always with +z).</summary>
        public static Vector3 Tangent(float z)
        {
            float dx = CenterX(z + 0.5f) - CenterX(z - 0.5f);
            return new Vector3(dx, 0f, 1f).normalized;
        }

        /// <summary>Heading of the stream at z, degrees about Y (0 = straight at the tower).</summary>
        public static float Yaw(float z) { var t = Tangent(z); return Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg; }

        /// <summary>Signed distance from the middle of the stream, across it (+ = to the right when looking downstream).</summary>
        public static float Across(Vector3 p) => (p.x - CenterX(p.z)) * Tangent(p.z).z;

        /// <summary>A point on the water's edge at z; side −1 = left bank, +1 = right bank; inset metres in from the bank.</summary>
        public static Vector3 Edge(float z, int side, float inset = 0f)
        {
            Vector3 t = Tangent(z), right = new Vector3(t.z, 0f, -t.x);
            return Center(z) + right * side * (SideWidth(z, side) - inset);
        }

        /// <summary>A point across the stream at z: u = −1 is the left bank's waterline, 0 the middle, +1 the right
        /// bank's (so u spread evenly fills the coves as well as the channel).</summary>
        public static Vector3 At(float z, float u)
        {
            Vector3 t = Tangent(z), right = new Vector3(t.z, 0f, -t.x);
            return Center(z) + right * (u * SideWidth(z, u < 0f ? -1 : 1));
        }

        // ---- (2026-11-22, Docs/RIVER_PORT_PLAN.md §11.7, U2) the banks rise and fall: Roma "所有的地面其实全部都是平的……长荷叶的那个岸边，
        // 它应该也是有些高高低低的", then "更明显一点". The Blender stream's BANK_ROLL (scene_layers.py ground_z(): slow humps and shallow
        // dips on the land, none at the water's edge, growing a little inland), Blender (x, y) -> Unity (x, z). Set at run time by
        // RiverLight (roll.* in the -river-tune file) before the river is laid out; 0 (the default, and in the editor, so the baked
        // valley mesh and the props SceneBuilder places stay flat) = no humps. The valley mesh is lifted by the same function in
        // its shader (Lulu/RiverGround, LuluRiver.hlsl LRBankRoll), the river's plants by GroundHeight here, the props on the banks
        // by RiverLife.RollProps.
        public static float RollAmp = 0f, RollSize = 3.2f, RollFrom = 0.5f;

        /// <summary>How far the humps lift the land at (x, z) (0 in the water, at the dock and in the pool; RollAmp 0 = none).</summary>
        public static float BankRoll(float x, float z)
        {
            if (RollAmp <= 0f) return 0f;
            float across = (x - CenterX(z)) * Tangent(z).z;
            float d = Mathf.Abs(across) - SideWidth(z, across < 0f ? -1 : 1);
            return BankRollAt(x, z, d);
        }
        /// <summary>The same, given d = metres past the shore line (the valley mesh carries it in uv2.x).</summary>
        public static float BankRollAt(float x, float z, float d)
        {
            if (RollAmp <= 0f || d <= RollFrom) return 0f;
            float s = Mathf.Max(RollSize, 0.1f);
            float n = Mathf.Sin(x / s + 0.7f * Mathf.Sin(z / (s * 1.3f))) * Mathf.Sin(z / (s * 0.8f) + 1.9f)
                      + 0.5f * Mathf.Sin(x / (s * 0.45f) + z / (s * 0.6f) + 0.4f);
            float hump = Mathf.Max(-0.2f, n / 1.5f);
            // (2026-11-25) gone past the rowing stretch with the sinking land (EndSinkZ, linear: as the shader's LRramp)
            float end = 1f - Mathf.Clamp01((z - EndSinkZ.x) / Mathf.Max(EndSinkZ.y - EndSinkZ.x, 0.01f));
            return RollAmp * hump * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RollFrom, RollFrom + 2.5f, d)) * (1f + 0.04f * Mathf.Min(d, 12f)) * Wild(z) * end;
        }
        /// <summary>Where the humps are along the river (Wild's z ramps: in, out), for the shader. (2026-11-25: out over
        /// EndSinkZ, was PoolZ − 40 .. PoolZ, both past the river's end now; nothing at or before z 970 changes.)</summary>
        public static Vector4 RollZ => new Vector4(500f, 530f, EndSinkZ.x, EndSinkZ.y);

        /// <summary>Ground height of the valley at (x, z): the bed under the water, banks to each side (and the humps, §11.7).</summary>
        public static float GroundHeight(float x, float z) => GroundHeightFlat(x, z) + BankRoll(x, z);

        /// <summary>(2026-11-25, the seam with the gorge) Past the rowing stretch the river's land goes down under the water:
        /// from EndSinkZ.x (> RowEndZ: nothing at or before 970 moves, LuluTests.River_RowingStretch_IsUnchanged) to EndSinkZ.y
        /// every point of the valley (banks and bed) is lowered toward EndSinkDepth m under the water's top (never raised).
        /// The valley mesh ends at EndZ 1000 with a straight edge; sunk, that edge lies under the gorge's water, whose own
        /// colour hides the bed there (SceneBuilder.Gorge GorgeSeamVeilS), and the gorge's banks take over the shore.</summary>
        public static Vector2 EndSinkZ = new Vector2(972f, 996f);
        public static float EndSinkDepth = 1.2f;

        /// <summary>The valley without the humps (as it is baked into the valley mesh).</summary>
        public static float GroundHeightFlat(float x, float z)
        {
            float h = GroundHeightFlatRow(x, z);
            if (z <= EndSinkZ.x) return h;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(EndSinkZ.x, EndSinkZ.y, z));
            return Mathf.Lerp(h, Mathf.Min(h, WaterTop - EndSinkDepth), k);
        }

        static float GroundHeightFlatRow(float x, float z)
        {
            float across = (x - CenterX(z)) * Tangent(z).z;               // distance from the middle, across the stream
            float d = Mathf.Abs(across);
            int side = across < 0f ? -1 : 1;
            float hw = SideWidth(z, side);
            float wild = Wild(z);
            // The bed is not a flat floor (it was, 1.35 m down everywhere): the water is clear now and its depth is
            // what colours it. Shallow by the banks, a channel up to 2.8 m deep down the middle, humps and hollows
            // all along, so the stream goes from glass over pale sand to deep green and back.
            float mid = 1f - Mathf.Clamp01(d / Mathf.Max(hw, 0.01f));
            float bed = BedY - 1.2f * Mathf.SmoothStep(0f, 1f, mid)
                        + (Mathf.PerlinNoise(x * 0.11f + 31f, z * 0.07f) - 0.5f) * 0.9f
                        + (Mathf.PerlinNoise(x * 0.37f, z * 0.31f + 17f) - 0.5f) * 0.3f;
            bed = Mathf.Min(bed, WaterY - 0.35f);
            // (2026-11-22, Docs/RIVER_PORT_PLAN.md §11.11) dug deeper (Roma: "河道挖深"): a bowl, BedShore deep at the shore
            // line going to BedDeep in the middle by (metres in from the shore / half width)^BedPow, a little uneven; the
            // drop stretch (DropZ0..DropZ1, where Lulu comes down into the water, sinks and swims to the boat: DECISIONS_LOG
            // 66) dug to DropDeep. Not in the pool at the tower's foot (it keeps its old bed). BedDig 0 = the old bed.
            if (BedDig > 0f)
            {
                float e = Mathf.Max(hw - d, 0f);
                float t = Mathf.Clamp01(e / Mathf.Max(hw, 0.5f));
                float drop = DropAmount(z);
                float deepest = Mathf.Lerp(BedDeep, DropDeep, drop);
                float prof = Mathf.Lerp(Mathf.Pow(t, Mathf.Lerp(BedPow, DropPow, drop)), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.75f)), DropWideAmount(z));
                float depth = BedShore + (deepest - BedShore) * prof
                              + (Mathf.PerlinNoise(x * 0.23f + 5f, z * 0.17f) - 0.5f) * 2f * BedNoise * t;
                float dug = WaterTop - Mathf.Max(depth, BedShore);
                bed = Mathf.Lerp(bed, Mathf.Min(bed, dug), BedDig * (1f - Pool(z)));
            }
            // The shore: in one place it rises over a metre and a half (it can still be climbed on foot, explore
            // mode), in another it shelves away for six or seven metres, wet ground and shallows with no clear
            // line between them. The land behind rolls a little, and in places stays low.
            float s = side < 0 ? 23.1f : 57.9f;
            // (3.4 to 11 m, was 1.3 to 7.5: on the steep stretches the shore's layers were squeezed into a line at
            // the water, the "trim" Roma asked to be rid of, 2026-11-12. Now even the steepest shore takes metres.)
            float shelf = Mathf.Lerp(1.6f, Mathf.Lerp(3.4f, 11f, Mathf.SmoothStep(0.25f, 0.8f, Mathf.PerlinNoise(z * 0.027f, s))), wild);
            float top = BankY + ((Mathf.PerlinNoise(x * 0.06f + 11f, z * 0.05f) - 0.5f) * 1.5f - 0.25f) * wild
                        + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hw + 10f, hw + 45f, d)) * 3.5f * wild;      // and climbs towards the valley's edge
            float old = Mathf.Lerp(bed, top, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hw - 0.4f, hw + shelf, d)));
            // The lip (stage 3b, 2026-11-15): on a wide shelf the old profile only came out of the water 4 to 6 m past the
            // shore line, so the painted mud and ochre earth (Lulu/RiverGround, measured from SideWidth) lay under the
            // water and the water ran on under the leaves. Now the ground meets the water at the shore line and keeps a
            // low wet flat a hand above it before rising to the bank as before: the warm band the Blender river has.
            // Only where the banks are wild (not at the dock, not in the pool). BankLip 0 = the old profile.
            if (BankLip <= 0f || wild <= 0f) return old;
            float lip;
            if (d < hw + LipWidth)
                lip = Mathf.Lerp(bed, WaterY + LipHeight, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hw - 0.6f, hw + LipWidth, d)));
            else
                lip = Mathf.Lerp(WaterY + LipHeight, Mathf.Max(top, WaterY + LipHeight), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hw + LipWidth, hw + LipWidth + shelf, d)));
            return Mathf.Lerp(old, lip, BankLip * wild);
        }

        // ---- (§11.11) the dug bed. Read when the valley is built (SceneBuilder.BuildRiver bakes GroundHeight into the
        // valley's mesh and collider) and at run time by everything that stands on it (RiverLife, the fish): change them here
        // and rebuild 30_River (BuildAll). The water's top is WaterY + 0.05.
        public const float WaterTop = WaterY + 0.05f;
        /// <summary>1 = dug (the bowl and the drop stretch), 0 = the old bed.</summary>
        public static float BedDig = 1f;
        /// <summary>metres deep: at the shore line, in the middle of the stream</summary>
        public static float BedShore = 0.35f, BedDeep = 3.5f;
        /// <summary>the bowl's shape: depth goes as (in from the shore / half width)^BedPow (1.2 on the 2.75 m rowing stretch:
        /// ~1.05 m deep a metre in, ~2.4 m two metres in); BedNoise: metres of unevenness (none at the shore)</summary>
        public static float BedPow = 1.2f, BedNoise = 0.3f;
        /// <summary>The drop stretch: z from..to (DropRamp metres of slope at each end), DropDeep metres in its middle,
        /// DropPow its bowl. Lulu comes down at DropPoint (on the stream's line, DropAt along it).</summary>
        public static float DropZ0 = 478f, DropZ1 = 516f, DropRamp = 8f, DropDeep = 8.5f,   // (§11.18: 8.5, was 5: the Blender frame's DIG_DEPTH)
                             DropPow = 0.8f, DropAt = 496f;
        public static Vector3 DropPoint => new Vector3(CenterX(DropAt), WaterY, DropAt);
        /// <summary>0..1: how much of the drop stretch's depth is at z.</summary>
        public static float DropAmount(float z) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DropZ0 - DropRamp, DropZ0, z)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DropZ1, DropZ1 + DropRamp, z)));

        /// <summary>(§11.13) The drop stretch's pool: DropWideHalf metres from the stream's line to each bank (the rowing
        /// stretch is RowHalf 2.75), reached over DropWideRamp metres inside DropZ0..DropZ1 (the dock and its gates are before
        /// it, the boat's line is the same). DropWideHalf 0 = no pool. Rebuild 30_River after changing.</summary>
        public static float DropWideHalf = 6.75f, DropWideRamp = 9f;
        public static float DropWideAmount(float z) => DropWideHalf <= 0f ? 0f :
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DropZ0, DropZ0 + DropWideRamp, z)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DropZ1 - DropWideRamp * 0.5f, DropZ1 + DropWideRamp * 0.5f, z)));

        /// <summary>1 = the ground meets the water at the shore line (SideWidth), 0 = the old wide drowned shelf.</summary>
        public const float BankLip = 1f;
        /// <summary>metres past the shore line where the ground is LipHeight over the water; it stays about that low across
        /// the painted mud and earth bands (Lulu/RiverGround _MudW 0.9, _EarthW 1.7) and then rises over the shelf</summary>
        public const float LipWidth = 0.5f, LipHeight = 0.13f;     // (the water's sheet is a 0.1 m slab: its top is WaterY + 0.05)
    }
}
