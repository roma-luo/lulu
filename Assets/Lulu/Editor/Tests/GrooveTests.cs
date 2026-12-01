using NUnit.Framework;
using UnityEngine;

namespace Lulu.Tests
{
    /// <summary>The Sound Garden's fluid groove (PAINTERLY_RECIPE §11, GrooveFluid): the pure numbers the shaders share.</summary>
    public class GrooveTests
    {
        [Test]
        public void WakeRadius_FastThenSlow_ContinuousAndCapped()
        {
            var w = new GrooveFx.WakeFx();
            Assert.AreEqual(0f, GrooveMath.WakeRadius(0f, w));
            Assert.AreEqual(w.fastDist, GrooveMath.WakeRadius(w.fastSeconds, w), 0.01f, "fastDist in fastSeconds");
            float prev = 0f, prevSpeed = float.MaxValue;
            const float dt = 0.05f;
            for (float t = dt; t < 120f; t += dt)
            {
                float r = GrooveMath.WakeRadius(t, w);
                Assert.GreaterOrEqual(r, prev, "never goes back, t " + t);
                float speed = (r - prev) / dt;
                if (r < w.reachMax - 1f && t > dt * 2f)
                {
                    Assert.LessOrEqual(speed, prevSpeed + 0.05f, "slows down, never speeds up, t " + t);
                    Assert.GreaterOrEqual(speed, w.slowSpeed - 0.05f, "never slower than slowSpeed, t " + t);
                }
                Assert.Less(r - prev, w.fastDist / w.fastSeconds * 3f * dt, "no jump, t " + t);
                prev = r; prevSpeed = speed;
            }
            Assert.AreEqual(w.reachMax, GrooveMath.WakeRadius(10000f, w), 1e-3f);
        }

        [Test]
        public void Breath_InRange_Continuous_PeaksAfterTheBeat()
        {
            float inhale = 0.375f, lag = 0.03f;
            float prev = GrooveMath.Breath(0.0, inhale, lag), max = -9f, min = 9f; double atMax = 0, atMin = 0;
            for (int i = 1; i <= 4000; i++)
            {
                double p = i / 2000.0;                   // two cycles
                float b = GrooveMath.Breath(p, inhale, lag);
                Assert.LessOrEqual(Mathf.Abs(b), 1.0001f);
                Assert.Less(Mathf.Abs(b - prev), 0.02f, "continuous at " + p);
                prev = b;
                if (i <= 2000) { if (b > max) { max = b; atMax = p; } if (b < min) { min = b; atMin = p; } }
            }
            Assert.AreEqual(1f, max, 1e-3f); Assert.AreEqual(-1f, min, 1e-3f);
            Assert.AreEqual(inhale + lag, atMax, 2e-3, "the top: after the in-breath, a little after the beat");
            Assert.AreEqual(lag, atMin, 2e-3, "the bottom: on the beat, a little late");
            // in faster than out: the rise takes `inhale` of the cycle
            Assert.Less(atMax - atMin, 0.5);
        }

        [Test]
        public void Squash_KeepsTheVolume()
        {
            foreach (var s in new[] { 0.9f, 0.96f, 1f, 1.04f, 1.2f })
            {
                var v = GrooveMath.Squash(s);
                Assert.AreEqual(1f, v.x * v.y * v.z, 1e-5f, "s " + s);
                Assert.AreEqual(s, v.y, 1e-6f);
            }
        }

        [Test]
        public void Awake_ZeroBeforeTheFront_FullBehindItsBand()
        {
            Assert.AreEqual(0f, GrooveMath.Awake(1f, 30f, 6f, 31f));
            Assert.AreEqual(0f, GrooveMath.Awake(1f, 30f, 6f, 30f));
            Assert.AreEqual(1f, GrooveMath.Awake(1f, 30f, 6f, 24f), 1e-5f);
            Assert.AreEqual(0.5f, GrooveMath.Awake(0.5f, 30f, 6f, 0f), 1e-5f, "x the level");
            Assert.AreEqual(0f, GrooveMath.Awake(0f, 30f, 6f, 0f));
        }

        [Test]
        public void Silenced_EveryMotionIsZero_AndThePhasesStop()
        {
            var keep = Groove.Fx.general.fluid;
            Groove.Fx.general.fluid = 1f;
            try
            {
                Groove.Beats = 10.0;
                GrooveFluid.Tick(0.02f, 100.0, "s2", null, 1.0);
                Groove.Beats = 10.5;
                GrooveFluid.Tick(0.02f, 100.5, "s2", null, 1.0);
                double before = GrooveFluid.Breath.Value;
                Assert.AreEqual(1f, GrooveFluid.Gain);

                LuluAudio.AbsoluteSilence(true);
                Groove.Beats = 12.0;
                GrooveFluid.Tick(0.02f, 102.0, "s2", null, 1.0);
                Assert.AreEqual(0f, GrooveFluid.Gain, "gain");
                Assert.AreEqual(0f, GrooveFluid.Amp("s2"), "amplitude of every group");
                Assert.AreEqual(before, GrooveFluid.Breath.Value, 1e-12, "the breath does not move");
                Assert.AreEqual(0f, Shader.GetGlobalVector("_LuluGrooveLeafA").x, "the leaves' wave");
                Assert.AreEqual(0f, Shader.GetGlobalVector("_LuluGrooveWaterA").x, "the water's swell");

                LuluAudio.AbsoluteSilence(false);
                Groove.Beats = 13.0;
                GrooveFluid.Tick(0.02f, 103.0, "s2", null, 1.0);
                Assert.AreEqual(1f, GrooveFluid.Gain);
                Assert.Greater(GrooveFluid.Breath.Value, before, "moves again");
            }
            finally
            {
                LuluAudio.AbsoluteSilence(false);
                Groove.Fx.general.fluid = keep;
            }
        }

        [Test]
        public void Legacy_FluidOff_EveryNewGlobalIsZero()
        {
            var keep = Groove.Fx.general.fluid;
            Groove.Fx.general.fluid = 0f;
            try
            {
                GrooveFluid.Tick(0.02f, 200.0, "s2", null, 1.0);
                Assert.AreEqual(0f, Shader.GetGlobalFloat("_LuluGrooveFluid"));
                Assert.AreEqual(Vector4.zero, (Vector4)new Vector4(Shader.GetGlobalVector("_LuluGrooveLeafA").x, Shader.GetGlobalVector("_LuluGrooveLeafA").y, Shader.GetGlobalVector("_LuluGrooveLeafA").z, 0f));
                Assert.AreEqual(1f, Shader.GetGlobalVector("_LuluGrooveFishB").x, "the fish's sway kept whole");
            }
            finally { Groove.Fx.general.fluid = keep; }
        }

        [Test]
        public void Geese_AVee_LeaderFirst_PairsOnBothArms()
        {
            Assert.AreEqual(Vector2.zero, GrooveMath.GeeseOffset(0, 2.8f, 35f), "the leader");
            float c = Mathf.Cos(35f * Mathf.Deg2Rad), s = Mathf.Sin(35f * Mathf.Deg2Rad);
            for (int i = 1; i < 7; i += 2)
            {
                Vector2 a = GrooveMath.GeeseOffset(i, 2.8f, 35f), b = GrooveMath.GeeseOffset(i + 1, 2.8f, 35f);
                int rank = (i + 1) / 2;
                Assert.AreEqual(rank * 2.8f * c, a.x, 1e-4f, "goose " + i + " behind by its rank");
                Assert.AreEqual(a.x, b.x, 1e-5f, "a pair side by side");
                Assert.AreEqual(-rank * 2.8f * s, a.y, 1e-4f, "odd ones to the right");
                Assert.AreEqual(-a.y, b.y, 1e-5f, "even ones mirrored to the left");
                Assert.AreEqual(rank * 2.8f, a.magnitude, 1e-4f, "spacing along the arm");
            }
            Assert.Greater(GrooveMath.GeeseOffset(5, 2.8f, 35f).x, GrooveMath.GeeseOffset(3, 2.8f, 35f).x, "further back the further out");
        }

        [Test]
        public void StepRing_GoesOut_Fades_GoneAtItsLife()
        {
            float life = 2f, r0 = 0.25f, rMax = 2f;
            Assert.AreEqual(0f, GrooveMath.StepRing(0f, life, r0, rMax).y, 1e-5f, "comes in softly");
            Assert.AreEqual(r0, GrooveMath.StepRing(0f, life, r0, rMax).x, 1e-5f);
            Assert.AreEqual(0f, GrooveMath.StepRing(life, life, r0, rMax).y, "gone at its life");
            Assert.AreEqual(0f, GrooveMath.StepRing(life * 3f, life, r0, rMax).y);
            float prevR = 0f, prevStep = float.MaxValue, peak = 0f;
            for (float t = 0.01f; t < life; t += 0.01f)
            {
                var v = GrooveMath.StepRing(t, life, r0, rMax);
                Assert.Greater(v.x, prevR, "always going out, t " + t);
                Assert.LessOrEqual(v.x - prevR, prevStep + 1e-4f, "out fast, then slower, t " + t);
                Assert.LessOrEqual(v.x, rMax + 1e-5f);
                Assert.GreaterOrEqual(v.y, 0f); Assert.LessOrEqual(v.y, 1f);
                if (prevR > 0f) prevStep = v.x - prevR;
                prevR = v.x; peak = Mathf.Max(peak, v.y);
            }
            Assert.Greater(peak, 0.8f, "seen clearly early on");
            Assert.Less(GrooveMath.StepRing(life * 0.75f, life, r0, rMax).y, 0.3f, "mostly gone by three quarters");
            Assert.Greater(GrooveMath.StepRing(life * 0.5f, life, r0, rMax).y, 0.4f, "still seen half way, once it has grown");
        }

        [Test]
        public void Legacy_FluidOff_TheNewScenesGlobalsAreZero()
        {
            var keep = Groove.Fx.general.fluid;
            Groove.Fx.general.fluid = 0f;
            try
            {
                GrooveFluid.Tick(0.02f, 300.0, "s1", null, 1.0);
                foreach (var n in new[] { "_LuluGrooveMeadowA", "_LuluGrooveMeadowC", "_LuluGrooveSandA", "_LuluGrooveSandC", "_LuluGrooveSandD",
                                          "_LuluGrooveNightA", "_LuluGrooveNightC", "_LuluGrooveNightE" })
                    Assert.AreEqual(0f, Shader.GetGlobalVector(n).x, n + ".x");
                Assert.AreEqual(0f, Shader.GetGlobalVector("_LuluGrooveGustA").z, "no gust bands");
                Assert.AreEqual(0f, Shader.GetGlobalVector("_LuluGrooveGustB").y, "no gust lean");
                Assert.AreEqual(0f, Shader.GetGlobalVector("_LuluGrooveStepK").z, "no footstep rings");
                Assert.AreEqual(0f, Shader.GetGlobalVector("_LuluGeeseB").w, "no geese");
                Assert.AreEqual(0f, Shader.GetGlobalVector("_LuluGrooveMeadowB").w, "the wind never gives way");
            }
            finally { Groove.Fx.general.fluid = keep; }
        }

        [Test]
        public void ScenesOff_NothingCollected_EveryAmountIsZero()
        {
            // fluid on, but outside a garden scene (no scene fades in): every s1 / s3 / s4 amount is zero
            var keep = Groove.Fx.general.fluid;
            Groove.Fx.general.fluid = 1f;
            try
            {
                for (int i = 0; i < 3; i++) GrooveFluid.Tick(0.02f, 400.0 + i, "", null, 1.0);
                Assert.AreEqual(0f, GrooveFluid.Amp("s1") + GrooveFluid.Amp("s3") + GrooveFluid.Amp("s4"), 1e-4f);
                Assert.AreEqual(0f, Shader.GetGlobalVector("_LuluGeeseB").w, "no geese without the geese collected");
            }
            finally { Groove.Fx.general.fluid = keep; }
        }

        [Test]
        public void Fx_RoundTripsAsJson_DefaultIsFluid()
        {
            var a = new GrooveFx();
            Assert.AreEqual(1f, a.general.fluid);
            a.leaves.radial = 0.123f;
            var b = new GrooveFx();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(a), b);
            Assert.AreEqual(0.123f, b.leaves.radial);
            Assert.AreEqual(a.wake.fastDist, b.wake.fastDist);
            a.shots.perElement[0].lookUp = 33f;
            a.meadow.geeseCount = 9;
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(a), b);
            Assert.AreEqual(33f, b.shots.perElement[0].lookUp, "the per-element cameras go through the json");
            Assert.AreEqual(9, b.meadow.geeseCount);
            Assert.AreEqual(a.shots.perElement.Length, b.shots.perElement.Length);
        }
    }
}
