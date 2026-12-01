using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-11-30) Something to see where the frog sound is: a chubby frog built from primitives, sitting on a lily pad
    /// on the water, its throat puffing out on the frog's own rhythm (RhythmBook s2_frog: 0, 1, 1.5, 3), on the music's
    /// beat (Groove.Beats). A placeholder until there is a frog model: swap Build for the model, keep the puffing.
    /// Like the leaping fish it makes no sound itself; the SoundSource beside it does.
    /// </summary>
    public class FrogMarker : MonoBehaviour
    {
        [Tooltip("When it puffs, in beats within its cycle (the frog's tapping rhythm).")]
        public float[] beats = { 0f, 1f, 1.5f, 3f };
        [Tooltip("The rhythm comes round every this many beats (the rest is quiet).")] public float cycleBeats = 8f;
        [Tooltip("How long one puff lasts, in beats.")] public float puffBeats = 0.45f;
        [Tooltip("How big the throat gets at the top of a puff (times its resting size).")] public float puffSize = 2.6f;

        Transform sac, body, head;
        Vector3 sacRest, bodyRest, headRest;

        static readonly Color Skin = new Color(0.36f, 0.66f, 0.26f), Dark = new Color(0.22f, 0.45f, 0.17f),
            Belly = new Color(0.86f, 0.9f, 0.62f), Throat = new Color(0.96f, 0.93f, 0.72f),
            Pad = new Color(0.2f, 0.48f, 0.22f), EyeWhite = new Color(0.97f, 0.97f, 0.9f), Pupil = new Color(0.06f, 0.06f, 0.05f);

        /// <summary>A frog on a lily pad standing on the water at `onWater`, facing `facing` (flat).</summary>
        public static FrogMarker Build(Transform parent, Vector3 onWater, Vector3 facing)
        {
            var root = new GameObject("FrogMarker (s2_frog)").transform;
            root.SetParent(parent, false);
            root.position = onWater;
            facing.y = 0f;
            if (facing.sqrMagnitude > 1e-4f) root.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);

            // the lily pad, floating
            Mats.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 0.015f, 0f), new Vector3(1.1f, 0.012f, 1.1f), Pad, false, "lily pad");
            Mats.Prim(PrimitiveType.Cylinder, root, new Vector3(0.25f, 0.02f, -0.3f), new Vector3(0.5f, 0.01f, 0.5f), Pad * 0.92f, false, "lily pad, small");

            var frog = new GameObject("frog").transform;
            frog.SetParent(root, false);
            frog.localPosition = new Vector3(0f, 0.03f, 0f);

            var f = root.gameObject.AddComponent<FrogMarker>();
            // a round, chubby body sitting low, a pale belly, a wide head
            f.body = Mats.Prim(PrimitiveType.Sphere, frog, new Vector3(0f, 0.15f, -0.02f), new Vector3(0.38f, 0.27f, 0.42f), Skin, false, "body").transform;
            Mats.Prim(PrimitiveType.Sphere, frog, new Vector3(0f, 0.11f, 0.05f), new Vector3(0.31f, 0.18f, 0.3f), Belly, false, "belly");
            f.head = Mats.Prim(PrimitiveType.Sphere, frog, new Vector3(0f, 0.25f, 0.13f), new Vector3(0.32f, 0.2f, 0.27f), Skin, false, "head").transform;
            // big eyes on top
            for (int s = -1; s <= 1; s += 2)
            {
                Mats.Prim(PrimitiveType.Sphere, f.head, new Vector3(s * 0.27f, 0.42f, 0.12f), new Vector3(0.36f, 0.5f, 0.42f), Skin, false, "eye lid");
                Mats.Prim(PrimitiveType.Sphere, f.head, new Vector3(s * 0.29f, 0.5f, 0.25f), new Vector3(0.24f, 0.33f, 0.28f), EyeWhite, false, "eye");
                Mats.Prim(PrimitiveType.Sphere, f.head, new Vector3(s * 0.3f, 0.53f, 0.36f), new Vector3(0.12f, 0.17f, 0.12f), Pupil, false, "pupil");
                // folded back legs and little front feet
                Mats.Prim(PrimitiveType.Sphere, frog, new Vector3(s * 0.17f, 0.07f, -0.07f), new Vector3(0.13f, 0.09f, 0.24f), Dark, false, "back leg");
                Mats.Prim(PrimitiveType.Sphere, frog, new Vector3(s * 0.2f, 0.02f, 0.06f), new Vector3(0.09f, 0.025f, 0.1f), Dark, false, "back foot");
                Mats.Prim(PrimitiveType.Sphere, frog, new Vector3(s * 0.1f, 0.03f, 0.21f), new Vector3(0.06f, 0.03f, 0.08f), Dark, false, "front foot");
            }
            // the throat sac that puffs
            f.sac = Mats.Prim(PrimitiveType.Sphere, frog, new Vector3(0f, 0.17f, 0.25f), new Vector3(0.09f, 0.08f, 0.08f), Throat, false, "throat").transform;
            f.sacRest = f.sac.localScale; f.bodyRest = f.body.localScale; f.headRest = f.head.localScale;
            return f;
        }

        Quaternion headRot0; bool headRotSet;

        void Update()
        {
            if (sac == null) return;
            if (GrooveFluid.Fluid) { Fluid(); return; }
            float ph = (float)(Groove.Beats % cycleBeats);
            if (ph < 0f) ph += cycleBeats;
            float puff = 0f;
            foreach (var b in beats)
            {
                float d = ph - b;
                if (d >= 0f && d < puffBeats) puff = Mathf.Max(puff, Mathf.Sin(d / puffBeats * Mathf.PI));
            }
            // breathing between, a puff on each beat of its rhythm
            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
            sac.localScale = sacRest * (1f + (puffSize - 1f) * puff + 0.15f * breathe);
            body.localScale = new Vector3(bodyRest.x * (1f + 0.04f * breathe + 0.05f * puff), bodyRest.y * (1f + 0.03f * breathe), bodyRest.z);
            head.localScale = headRest * (1f + 0.04f * puff);
        }

        /// <summary>(2026-11-30, the fluid groove: GrooveFx.creature) the body breathes keeping its volume (taller and thinner,
        /// then lower and rounder), the head follows a little late, the throat puffs on the frog's own rhythm with a round swell.
        /// Before it is collected it breathes at creature.before of that, so it stays something to find.</summary>
        void Fluid()
        {
            var c = Groove.Fx.creature;
            if (!headRotSet) { headRot0 = head.localRotation; headRotSet = true; }
            float awake = GrooveFluid.AwakeSlot(c.slot, transform.position);
            float amt = Mathf.Lerp(c.before, 1f, awake) * GrooveFluid.Gain * GrooveFluid.EnvMul;
            double ph = GrooveFluid.Creature.Value;
            float b = GrooveMath.Breath(ph);
            Vector3 sq = GrooveMath.Squash(1f + c.squash * amt * b);
            body.localScale = Vector3.Scale(bodyRest, sq);
            float bh = GrooveMath.Breath(ph - c.headLag);
            head.localScale = Vector3.Scale(headRest, GrooveMath.Squash(1f + c.squash * 0.5f * amt * bh));
            head.localRotation = headRot0 * Quaternion.Euler(-c.headDeg * amt * bh, 0f, 0f);
            // the throat: its rhythm (beats, a cycle of cycleBeats), each puff a rounded swell, a little late
            float beatsIn = (float)(Groove.Beats % cycleBeats);
            if (beatsIn < 0f) beatsIn += cycleBeats;
            float puff = 0f;
            foreach (var bt in beats)
            {
                float d = beatsIn - bt;
                if (d >= 0f && d < puffBeats * 1.6f) { float x = d / (puffBeats * 1.6f); puff = Mathf.Max(puff, Mathf.Sin(x * Mathf.PI) * Mathf.Sin(x * Mathf.PI)); }
            }
            puff *= Mathf.Lerp(c.before, 1f, awake) * GrooveFluid.Gain;
            sac.localScale = sacRest * (1f + (c.throat - 1f) * puff);
        }
    }
}
