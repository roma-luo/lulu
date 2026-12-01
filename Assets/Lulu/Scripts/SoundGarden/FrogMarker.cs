using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-11-30, redrawn 2026-12-01) Something to see where the frog sound is: two chubby frogs sitting up on lily
    /// pads, a big one and a small one in two greens, built from primitives in a simple rounded style: a pear-shaped body
    /// whose top is the head, two small eye bumps with dot eyes on top, a big pale belly in front, the haunches folded at the
    /// sides, the little arms straight down in front. Their bellies puff out on the frog's own rhythm (RhythmBook s2_frog:
    /// 0, 1, 1.5, 3, every cycleBeats), on the music's beat (Groove.Beats); the small one a moment after the big one.
    /// Like the leaping fish they make no sound themselves; the SoundSource beside them does.
    /// </summary>
    public class FrogMarker : MonoBehaviour
    {
        [Tooltip("When they puff, in beats within the cycle (the frog's tapping rhythm).")]
        public float[] beats = { 0f, 1f, 1.5f, 3f };
        [Tooltip("The rhythm comes round every this many beats (the rest is quiet).")] public float cycleBeats = 8f;
        [Tooltip("How long one puff lasts, in beats.")] public float puffBeats = 0.45f;
        [Tooltip("How far the belly swells out at the top of a puff (times its resting depth).")] public float puffSize = 1.7f;
        [Tooltip("The small frog answers this many beats after the big one.")] public float smallLag = 0.12f;

        class Frog { public Transform root, body, belly, head; public Vector3 bodyRest, bellyRest, headRest; public Quaternion headRot; public float lag; }
        Frog[] frogs;

        struct Look { public Color skin, back, belly, foot; }
        static readonly Look Teal = new Look
        {
            skin = new Color(0.17f, 0.58f, 0.42f), back = new Color(0.09f, 0.40f, 0.28f),
            belly = new Color(0.64f, 0.82f, 0.26f), foot = new Color(0.12f, 0.47f, 0.33f)
        };
        static readonly Look Leaf = new Look
        {
            skin = new Color(0.40f, 0.68f, 0.28f), back = new Color(0.25f, 0.49f, 0.18f),
            belly = new Color(0.88f, 0.90f, 0.48f), foot = new Color(0.31f, 0.57f, 0.22f)
        };
        static readonly Color Pad = new Color(0.2f, 0.48f, 0.22f), Eye = new Color(0.05f, 0.09f, 0.07f), Mouth = new Color(0.06f, 0.30f, 0.21f);

        /// <summary>Two frogs on lily pads standing on the water at `onWater`, facing `facing` (flat).</summary>
        public static FrogMarker Build(Transform parent, Vector3 onWater, Vector3 facing)
        {
            var root = new GameObject("FrogMarker (s2_frog)").transform;
            root.SetParent(parent, false);
            root.position = onWater;
            facing.y = 0f;
            if (facing.sqrMagnitude > 1e-4f) root.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);

            // the lily pads, floating: a big one for the big frog, a small one beside it
            // (Eva 2026-12-01: 「两只青蛙尺寸都再缩小一点点」) frogs and pads a fifth smaller than at first
            Mats.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 0.015f, 0f), new Vector3(0.95f, 0.012f, 0.95f), Pad, false, "lily pad");
            Mats.Prim(PrimitiveType.Cylinder, root, new Vector3(0.52f, 0.02f, -0.32f), new Vector3(0.52f, 0.01f, 0.52f), Pad * 0.92f, false, "lily pad, small");

            var f = root.gameObject.AddComponent<FrogMarker>();
            f.frogs = new[]
            {
                MakeFrog(root, new Vector3(-0.04f, 0.03f, 0.02f), 0.8f, 8f, Teal, 0f, "frog (big)"),
                MakeFrog(root, new Vector3(0.54f, 0.03f, -0.31f), 0.48f, -22f, Leaf, f.smallLag, "frog (small)"),
            };
            return f;
        }

        static Frog MakeFrog(Transform parent, Vector3 at, float scale, float turnDeg, Look k, float lag, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, turnDeg, 0f);
            t.localScale = Vector3.one * scale;
            var fr = new Frog { root = t, lag = lag };

            // the body: a pear, wide and round at the bottom; its top is the head (no neck); a darker back behind
            fr.body = Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 0.21f, 0f), new Vector3(0.44f, 0.42f, 0.38f), k.skin, false, "body").transform;
            Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 0.27f, -0.05f), new Vector3(0.40f, 0.40f, 0.30f), k.back, false, "back");
            fr.head = Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 0.39f, 0.015f), new Vector3(0.34f, 0.24f, 0.30f), k.skin, false, "head").transform;
            // the eye bumps on top, a little apart, each with a small dark dot looking forward
            for (int s = -1; s <= 1; s += 2)
            {
                var bump = Mats.Prim(PrimitiveType.Sphere, fr.head, new Vector3(s * 0.31f, 0.36f, 0.12f), new Vector3(0.34f, 0.40f, 0.36f), k.skin, false, "eye bump").transform;
                Mats.Prim(PrimitiveType.Sphere, bump, new Vector3(0.05f * s, 0.12f, 0.42f), new Vector3(0.30f, 0.36f, 0.18f), Eye, false, "eye");
            }
            // a wide shallow smile across the face, just above the belly
            var smile = Mats.Prim(PrimitiveType.Capsule, fr.head, new Vector3(0f, -0.18f, 0.47f), new Vector3(0.035f, 0.42f, 0.03f), Mouth, false, "smile").transform;
            smile.localRotation = Quaternion.Euler(0f, 0f, 90f);
            // the big pale belly in front: this is what puffs
            fr.belly = Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 0.22f, 0.105f), new Vector3(0.31f, 0.34f, 0.2f), k.belly, false, "belly").transform;
            for (int s = -1; s <= 1; s += 2)
            {
                // the haunches folded at the sides, the long back feet flat on the pad pointing forward
                Mats.Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.19f, 0.12f, -0.03f), new Vector3(0.17f, 0.21f, 0.27f), k.skin, false, "haunch");
                Mats.Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.23f, 0.02f, 0.08f), new Vector3(0.13f, 0.035f, 0.17f), k.foot, false, "back foot");
                // the little arms straight down in front of the belly's sides, the hands flat on the pad
                Mats.Prim(PrimitiveType.Capsule, t, new Vector3(s * 0.115f, 0.11f, 0.16f), new Vector3(0.06f, 0.09f, 0.06f), k.skin, false, "arm");
                Mats.Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.12f, 0.02f, 0.19f), new Vector3(0.085f, 0.03f, 0.075f), k.foot, false, "hand");
            }
            fr.bodyRest = fr.body.localScale; fr.bellyRest = fr.belly.localScale; fr.headRest = fr.head.localScale; fr.headRot = fr.head.localRotation;
            return fr;
        }

        /// <summary>How puffed the belly is now (0..1) for a frog `lag` beats behind the rhythm, each puff a rounded swell.</summary>
        float Puff(float lag, float widen)
        {
            float ph = (float)((Groove.Beats - lag) % cycleBeats);
            if (ph < 0f) ph += cycleBeats;
            float puff = 0f, len = puffBeats * widen;
            foreach (var b in beats)
            {
                float d = ph - b;
                if (d >= 0f && d < len) { float x = Mathf.Sin(d / len * Mathf.PI); puff = Mathf.Max(puff, x * x); }
            }
            return puff;
        }

        void Update()
        {
            if (frogs == null) return;
            bool fluid = GrooveFluid.Fluid;
            float amt = 1f, b = 0f, bh = 0f;
            if (fluid)
            {
                // (Roma's fluid groove: GrooveFx.creature) the body breathes keeping its volume, the head a little late;
                // before it is collected only creature.before of it, so it stays something to find
                var c = Groove.Fx.creature;
                float awake = GrooveFluid.AwakeSlot(c.slot, transform.position);
                amt = Mathf.Lerp(c.before, 1f, awake) * GrooveFluid.Gain;
                double ph = GrooveFluid.Creature.Value;
                b = GrooveMath.Breath(ph) * c.squash * amt * GrooveFluid.EnvMul;
                bh = GrooveMath.Breath(ph - c.headLag);
                foreach (var fr in frogs)
                {
                    fr.body.localScale = Vector3.Scale(fr.bodyRest, GrooveMath.Squash(1f + b));
                    fr.head.localScale = Vector3.Scale(fr.headRest, GrooveMath.Squash(1f + c.squash * 0.5f * amt * bh));
                    fr.head.localRotation = fr.headRot * Quaternion.Euler(-c.headDeg * amt * bh, 0f, 0f);
                    float p = Puff(fr.lag, 1.6f) * amt;
                    fr.belly.localScale = BellyScale(fr, p);
                }
                return;
            }
            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
            foreach (var fr in frogs)
            {
                float p = Puff(fr.lag, 1f);
                fr.belly.localScale = BellyScale(fr, p + 0.08f * breathe);
                fr.body.localScale = new Vector3(fr.bodyRest.x * (1f + 0.03f * breathe + 0.04f * p), fr.bodyRest.y * (1f + 0.02f * breathe), fr.bodyRest.z);
                fr.head.localScale = fr.headRest * (1f + 0.03f * p);
            }
        }

        /// <summary>The belly swollen by `p` (0..1): mostly forward, a little wider, keeping its height.</summary>
        Vector3 BellyScale(Frog fr, float p) => new Vector3(
            fr.bellyRest.x * (1f + 0.22f * p),
            fr.bellyRest.y * (1f + 0.06f * p),
            fr.bellyRest.z * (1f + (puffSize - 1f) * p));
    }
}
