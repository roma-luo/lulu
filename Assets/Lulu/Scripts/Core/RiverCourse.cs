using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The shape of the river, in one place (DECISIONS 2026-11-11, Docs/art/reference/LULU-river.jpg; DECISIONS_LOG 1).
    /// The Z range is the one in TECH_PLAN §3 and does not change. Inside it:
    ///   · rowing stretch (z 476 → 970): a narrow stream that winds from side to side under a roof of great lotus
    ///     leaves. The bends and the leaves hide the tower: here, and only here, it cannot be seen.
    ///   · opening stretch (z 970 → 1150): the bends die out, the stream widens, the leaves thin, the tower appears.
    ///   · the ride and the rush (z 1150 → 1670): straight and wide, open sky, the tower filling the frame.
    /// The scene builder (banks, water), the boat (staying in the channel), the river's life (leaves, flowers, fish)
    /// and the automated run-through all read the course from here, so they cannot disagree.
    /// </summary>
    public static class RiverCourse
    {
        public const float StartZ = 468f, EndZ = 1672f;
        public const float RowEndZ = 970f;          // the end of the rowing stretch (Chapter3River.slowEndZ)
        public const float OpenEndZ = 1150f;        // from here it is straight and wide
        public const float WaterY = 4.95f, BankY = 6f, BedY = 3.6f;

        const float BendLength = 118f;              // metres of z for one full left-right swing
        const float BendAmplitude = 13f;            // metres to each side (the stream turns up to about 35° off the tower)
        const float NarrowHalf = 4.6f;              // rowing stretch: about 9 m of water
        const float WideHalf = 12.5f;               // the ride: about 25 m (the narrative's width)

        /// <summary>0 in the winding stretch, 1 once the river has straightened and opened.</summary>
        public static float Openness(float z) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RowEndZ - 60f, OpenEndZ, z));

        /// <summary>How much of the sky the lotus roof covers at z: 1 over the rowing stretch, 0 on the open river.</summary>
        public static float Canopy(float z) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RowEndZ - 120f, OpenEndZ + 80f, z));

        /// <summary>X of the middle of the stream at z.</summary>
        public static float CenterX(float z)
        {
            // straight for the first metres (the dock) and again at the end (the run at the tower)
            float ease = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(482f, 520f, z)) * (1f - Openness(z));
            return Mathf.Sin((z - 482f) / BendLength * Mathf.PI * 2f) * BendAmplitude * ease;
        }

        /// <summary>Half the width of the water at z.</summary>
        public static float HalfWidth(float z)
        {
            float dock = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(470f, 500f, z));      // a small pool at the dock
            return Mathf.Lerp(NarrowHalf, WideHalf, Openness(z)) + dock * 3f;
        }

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
            return Center(z) + right * side * (HalfWidth(z) - inset);
        }

        /// <summary>Ground height of the valley at (x, z): the bed under the water, banks to each side.</summary>
        public static float GroundHeight(float x, float z)
        {
            float d = Mathf.Abs(x - CenterX(z)) * Tangent(z).z;          // distance from the middle, across the stream
            float hw = HalfWidth(z);
            // the bank rises over about 1.5 m of shore, so it can be climbed on foot (explore mode)
            // The bed is not a flat floor (it was, 1.35 m down everywhere): the water is clear now and its depth is
            // what colours it. Shallow by the banks, a channel up to 2.8 m deep down the middle, humps and hollows
            // all along, so the stream goes from glass over pale sand to deep green and back.
            float mid = 1f - Mathf.Clamp01(d / Mathf.Max(hw, 0.01f));
            float bed = BedY - 1.2f * Mathf.SmoothStep(0f, 1f, mid)
                        + (Mathf.PerlinNoise(x * 0.11f + 31f, z * 0.07f) - 0.5f) * 0.9f
                        + (Mathf.PerlinNoise(x * 0.37f, z * 0.31f + 17f) - 0.5f) * 0.3f;
            bed = Mathf.Min(bed, WaterY - 0.35f);
            return Mathf.Lerp(bed, BankY, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hw - 0.4f, hw + 1.6f, d)));
        }
    }
}
