using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Lulu.Tests
{
    /// <summary>
    /// EditMode tests (CLAUDE.md §3): bash Tools/cli/unity.sh -runTests -testPlatform EditMode -testResults Logs/tests.xml
    /// Each test names the narrative rule it guards.
    /// </summary>
    public class LuluTests
    {
        // ------------------------------------------------------------------ chapter 5: absolute silence (L04, CLAUDE.md §6)

        [Test]
        public void AbsoluteSilence_ZeroesEveryBusAndEverySource()
        {
            var go = new GameObject("audio-test");
            try
            {
                var audio = go.AddComponent<LuluAudio>();
                var sources = new AudioSource[4];
                var buses = new[] { Bus.Music, Bus.Sfx, Bus.Voice, Bus.World };
                for (int i = 0; i < 4; i++)
                {
                    sources[i] = new GameObject("src" + i).AddComponent<AudioSource>();
                    sources[i].transform.SetParent(go.transform);
                    audio.Register(sources[i], buses[i], 0.8f);
                }
                LuluAudio.AbsoluteSilence(false);
                foreach (var s in sources) Assert.Greater(s.volume, 0f, "before the fall there is sound");

                LuluAudio.AbsoluteSilence(true);
                foreach (var b in buses) Assert.AreEqual(0f, LuluAudio.BusVolume(b), "bus " + b + " (the synth, the queue harmony and the palm voice read these)");
                foreach (var s in sources) Assert.AreEqual(0f, s.volume, "a registered source still makes sound");
                Assert.AreEqual(0f, AudioListener.volume, "the listener is the net for anything not registered");

                // a sound started during the silence (a UI click, a late footstep) is silent too
                var late = new GameObject("late").AddComponent<AudioSource>();
                late.transform.SetParent(go.transform);
                audio.Register(late, Bus.Sfx, 1f);
                Assert.AreEqual(0f, late.volume, "a sound started in the silence is heard");

                LuluAudio.AbsoluteSilence(false);     // the player's first tap
                foreach (var s in sources) Assert.Greater(s.volume, 0f, "sound comes back with the tap");
                Assert.AreEqual(1f, AudioListener.volume);
            }
            finally
            {
                LuluAudio.AbsoluteSilence(false);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AbsoluteSilence_IsWhatTheFallCalls()
        {
            string src = File.ReadAllText("Assets/Lulu/Scripts/Chapters/Chapter5Tower.cs");
            int on = src.IndexOf("LuluAudio.AbsoluteSilence(true)");
            int black = src.IndexOf("PostFX.I.FadeToBlack(0f)");
            int tap = src.IndexOf("LuluInput.LmbDown");
            int off = src.IndexOf("LuluAudio.AbsoluteSilence(false)");
            Assert.Greater(on, 0, "the fall must silence everything");
            Assert.Less(on, black, "silence starts at the fall, before the black");
            Assert.Greater(off, tap, "sound only returns after the player's left click");
        }

        /// <summary>Everything audible has to pass through LuluAudio's buses, or the silence would leak.</summary>
        [Test]
        public void NoScriptPlaysSoundAroundLuluAudio()
        {
            var allowed = new[] { "LuluAudio.cs", "SynthEngine.cs", "ToneVoice.cs", "QueueHarmony.cs", "MusicDirector.cs", "AuditionDirector.cs" };
            var rx = new Regex(@"AddComponent<AudioSource>|PlayClipAtPoint|\.PlayOneShot\(");
            foreach (var path in Directory.GetFiles("Assets/Lulu/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                if (System.Array.IndexOf(allowed, Path.GetFileName(path)) >= 0) continue;
                Assert.IsFalse(rx.IsMatch(File.ReadAllText(path)), path + " makes its own AudioSource; use LuluAudio.Play / Loop");
            }
            // the ones that own a source must take their gain from a bus
            foreach (var f in new[] { "SynthEngine.cs", "ToneVoice.cs", "QueueHarmony.cs" })
                StringAssert.Contains("LuluAudio.BusVolume", File.ReadAllText("Assets/Lulu/Scripts/Audio/" + f), f);
        }

        // ------------------------------------------------------------------ the numbers the narrative writes

        [Test]
        public void TuningDefaults_AreTheNarrativesNumbers()
        {
            var t = ScriptableObject.CreateInstance<Tuning>();
            Assert.AreEqual(2.4f, t.camDistance); Assert.AreEqual(0.4f, t.camShoulder); Assert.AreEqual(55f, t.camFov);     // 0.3
            Assert.AreEqual(0.3f, t.worldDuck, 1e-4f);                                                                       // pressed down by 70%
            Assert.LessOrEqual(t.focusBlendOut, 0.5f);                                                                       // back within 0.5 s
            Assert.AreEqual(4f, t.orangeGuideAhead); Assert.AreEqual(6f, t.dogGuideAhead);                                   // C09
            Assert.AreEqual(3f, t.glowRadius); Assert.AreEqual(3f, t.slipRadius); Assert.AreEqual(8f, t.impossibleSeconds);  // 0.4
            Assert.AreEqual(10f, t.windAutoRelease);                                                                         // J05
            Assert.AreEqual(4, t.startColumns); Assert.AreEqual(0.8f, t.queueStartBack); Assert.AreEqual(1.6f, t.queueStartUp);
            Assert.AreEqual(1.2f, t.queueSpread); Assert.AreEqual(0.6f, t.nearFade); Assert.AreEqual(500, t.maxEntities);    // 0.5
            Assert.AreEqual(0.6f, t.hallSlowTo); Assert.AreEqual(120f, t.absorbSeconds);                                     // K03, K04
            Assert.IsTrue(t.darkenShell && t.darkenSaturation && t.darkenSteps);                                             // DECISIONS: all three on
            Assert.IsFalse(t.errorSilent);                                                                                   // DECISIONS: system beep
            Assert.AreEqual(50f, t.stairBpm); Assert.AreEqual(90, t.stairFailFrom); Assert.AreEqual(40, t.dogStopsAtStep);   // L01, L04
            Assert.AreEqual(25, t.stringsGoAtStep); Assert.AreEqual(50, t.boxHighsGoAtStep);
            Assert.AreEqual(70, t.creakGoesAtStep); Assert.AreEqual(85, t.stepsGoAtStep);                                    // L03
            Assert.AreEqual(6f, t.darkIgnoreSeconds); Assert.AreEqual(40f, t.darkHintSeconds); Assert.AreEqual(20f, t.liftSeconds);
            Assert.AreEqual(5f, t.For(SoundKind.Hum).targetSeconds); Assert.AreEqual(8f, t.For(SoundKind.Tumbleweed).targetSeconds);
            Assert.AreEqual(15f, t.For(SoundKind.Pages).targetSeconds); Assert.AreEqual(15f, t.For(SoundKind.Footsteps).targetSeconds);
            Assert.AreEqual(30f, t.For(SoundKind.Conversation).targetSeconds);                                              // 0.4 table
            Object.DestroyImmediate(t);
        }

        [Test]
        public void TheGamesMethod_IsRhythm()
        {
            // was F + A (DECISIONS 2026-11-11, provisional); the Sound Garden's tapping since Eva 2026-11-23, pending Roma
            Assert.AreEqual(CalMethod.R_Rhythm, CalibrationManager.DefaultMethod);
            Assert.IsInstanceOf<MethodRhythm>(CalibrationMethod.Create(CalibrationManager.DefaultMethod));
            Assert.IsFalse(CalibrationManager.GreyboxHints, "only `Hold RMB · Listen` may ever be on screen (0.9)");
        }

        // ------------------------------------------------------------------ the world's shape (DECISIONS 2026-11-11)

        [Test]
        public void River_KeepsItsZRange_WindsThenOpens()
        {
            Assert.AreEqual(468f, RiverCourse.StartZ); Assert.AreEqual(1672f, RiverCourse.EndZ);          // TECH_PLAN §3: unchanged
            float widest = 0f, steepest = 0f, swing = 0f;
            for (float z = RiverCourse.StartZ; z <= RiverCourse.EndZ; z += 1f)
            {
                float hw = RiverCourse.HalfWidth(z);
                // (2026-11-14: the rowing stretch is about 5.5 m of water now, Roma's "可以", Docs/RIVER_PORT_PLAN.md §6.1;
                // it was > 3.5 for the 9 m stream. Boat keeps 0.9 m off each bank and is 1.3 m wide.)
                Assert.Greater(hw, 2.3f, $"the boat (1.3 m wide, 0.9 m off each bank) needs room at z={z}");
                widest = Mathf.Max(widest, hw);
                steepest = Mathf.Max(steepest, Mathf.Abs(RiverCourse.Yaw(z)));
                if (z < RiverCourse.RowEndZ - 80f) swing = Mathf.Max(swing, Mathf.Abs(RiverCourse.CenterX(z)));
                Assert.Less(Mathf.Abs(RiverCourse.CenterX(z)) + hw, 60f, "the stream stays inside the valley walls (x = ±80)");
            }
            Assert.Greater(swing, 8f, "the rowing stretch winds (the bends are what hide the tower)");
            Assert.LessOrEqual(steepest, 36f, "never turned further off the tower than the boat can follow");
            Assert.AreEqual(12.5f, widest, 0.01f, "the pool at the tower's foot is the narrative's 25 m of water");
            Assert.AreEqual(12.5f, RiverCourse.HalfWidth(1670f), 0.01f, "and it is widest where it meets the white disc");
            // Roma, 2026-11-11 (DECISIONS_LOG 43): the last stretch winds like the way into a back garden; it was a
            // straight canal from z 1150
            float gardenSwing = 0f;
            for (float z = RiverCourse.OpenEndZ; z < RiverCourse.PoolZ - 80f; z += 1f) gardenSwing = Mathf.Max(gardenSwing, Mathf.Abs(RiverCourse.CenterX(z)));
            Assert.Greater(gardenSwing, 8f, "the garden stretch winds too");
            Assert.AreEqual(0f, RiverCourse.CenterX(1670f), 0.01f, "straight into the white disc");
            // the two banks are not mirror images of each other
            float uneven = 0f;
            for (float z = 540f; z < 1500f; z += 1f) uneven = Mathf.Max(uneven, Mathf.Abs(RiverCourse.SideWidth(z, -1) - RiverCourse.SideWidth(z, 1)));
            Assert.Greater(uneven, 3f, "each bank has its own line");
            Assert.AreEqual(1f, RiverCourse.Canopy(600f), 0.01f, "the lotus roof covers the rowing stretch");
            Assert.AreEqual(0f, RiverCourse.Canopy(1300f), 0.01f, "open sky for the ride: the tower is in view again");
        }

        [Test]
        public void Tower_StandsOverTheHall_OnSixteenColumns()
        {
            Assert.AreEqual(16, World.ColumnCount);
            Assert.AreEqual(World.HallCenter.x, World.TowerAxis.x); Assert.AreEqual(World.HallCenter.z, World.TowerAxis.z);
            Assert.Greater(World.ColumnRing - World.ColumnRadius, World.HallRadius, "the colonnade stands outside the hall's rim");
            Assert.Less(World.StairRadius + 0.9f, World.ColumnRing - World.ColumnRadius, "the stair runs inside the colonnade");
            Assert.Greater(World.StairRadius - 0.9f, World.HallRadius, "and outside the hall, on the disc");
            Assert.Greater(World.DomeRadius, World.ColumnRing, "the dome rests on the columns");
            // the river side and the foot of the stair are gaps between columns, not columns
            for (int k = 0; k < World.ColumnCount; k++)
            {
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(World.ColumnAngle(k), -90f)), 8f, "a column stands in the river's mouth");
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(World.ColumnAngle(k), World.StairStartAngle)), 8f, "a column stands on the stair's first step");
            }
            Assert.Less(World.TowerAxis.z + World.DomeRadius, 2100f, "inside the space's Z range (TECH_PLAN §3)");
            Assert.Greater(World.TowerAxis.z - World.DomeRadius, 1680f);
        }

        // ------------------------------------------------------------------ F + A: the five story cases (appendix A)

        const float Dt = 1f / 60f;

        static CalContext Ctx(CalSpecial sp, GameObject host, bool overlap = false)
        {
            var d = Tuning.I.For(sp == CalSpecial.Wind ? SoundKind.Wind : SoundKind.Pages);
            return new CalContext
            {
                source = host.GetComponent<SoundSource>(), special = sp, overlap = overlap,
                holdSeconds = d.holdSeconds, roughness = d.roughness, waveLength = d.waveLength, closeSeconds = d.closeSeconds,
                draw = host.GetComponentInChildren<PalmDraw>(), rng = new System.Random(3)
            };
        }

        static GameObject Host()
        {
            var go = new GameObject("cal-test");
            go.AddComponent<SoundSource>();
            new GameObject("draw").AddComponent<PalmDraw>().transform.SetParent(go.transform);
            return go;
        }

        /// <summary>Plays the method with a steady hand (or the given mouse) until it ends or time runs out.</summary>
        static CalResult Play(CalibrationMethod m, CalContext c, float seconds, System.Func<Vector2> mouse = null)
        {
            m.Begin(c);
            for (float t = 0; t < seconds; t += Dt)
            {
                c.time += Dt;
                c.mouse = mouse != null ? mouse() : Vector2.ClampMagnitude(m.BotAim(c, Dt, out _) * 0.8f, 6f);
                c.draw.Begin();
                var r = m.Tick(c, Dt);
                c.draw.End();
                if (r != CalResult.Running) return r;
            }
            return CalResult.Running;
        }

        [Test]
        public void FA_Normal_ASteadyHandCalibrates()
        {
            var host = Host();
            try { Assert.AreEqual(CalResult.Success, Play(new MethodCloseTune(), Ctx(CalSpecial.Normal, host), 60f)); }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void FA_Overlap_BothSoundsAreCalibratedInTurn()
        {
            var host = Host();
            try { Assert.AreEqual(CalResult.Success, Play(new MethodCloseTune(), Ctx(CalSpecial.Normal, host, true), 90f)); }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void FA_ClosingTooFast_SqueezesItOut()
        {
            var host = Host();
            try { Assert.AreEqual(CalResult.Fail, Play(new MethodCloseTune(), Ctx(CalSpecial.Normal, host), 10f, () => new Vector2(0, 3f))); }   // 1800 px/s
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void FA_TheFirstSoundNeverBreaks()
        {
            var host = Host();
            try
            {
                var c = Ctx(CalSpecial.Normal, host); c.cannotFail = true;
                Assert.AreNotEqual(CalResult.Fail, Play(new MethodCloseTune(), c, 10f, () => new Vector2(0, 3f)));
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void FA_Impossible_NeverSucceedsNeverFails_EndsByItself()
        {
            var host = Host();
            try
            {
                var c = Ctx(CalSpecial.Impossible, host);
                Assert.AreEqual(CalResult.Done, Play(new MethodCloseTune(), c, 30f));
                Assert.AreEqual(Tuning.I.impossibleSeconds, c.time, 0.1f);
                Assert.AreEqual(CalResult.Done, Play(new MethodCloseTune(), Ctx(CalSpecial.Impossible, host), 30f, () => new Vector2(0, 3f)), "even forced shut it only slips out");
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void FA_Join_HasNoStandardAndNoFailure()
        {
            var host = Host();
            try
            {
                Assert.AreEqual(CalResult.Success, Play(new MethodCloseTune(), Ctx(CalSpecial.Join, host), 30f, () => Vector2.zero), "doing nothing joins it");
                Assert.AreEqual(CalResult.Success, Play(new MethodCloseTune(), Ctx(CalSpecial.Join, host), 30f, () => new Vector2(3f, 3f)), "nothing the hand does can break it");
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void FA_Wind_HerLaughScattersIt_ThenOnlyLettingGoEndsIt()
        {
            var host = Host();
            try
            {
                var c = Ctx(CalSpecial.Wind, host);
                bool laughed = false; c.Laugh = () => laughed = true;
                var m = new MethodCloseTune();
                Assert.AreEqual(CalResult.Done, Play(m, c, 30f), "he lets go by himself in the end");
                Assert.IsTrue(laughed && c.laughed, "the laugh must come before it can align");
                Assert.AreEqual(Tuning.I.windAutoRelease, c.time, 0.1f);
                Assert.AreEqual(CalResult.Done, m.Release(c), "letting go after the laugh completes it");
                var early = Ctx(CalSpecial.Wind, host);
                Assert.AreEqual(CalResult.Cancel, new MethodCloseTune().Release(early), "letting go before the laugh is just letting go");
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void FA_Summit_NothingToAlign_NeverEndsOnItsOwn()
        {
            var host = Host();
            try { Assert.AreEqual(CalResult.Running, Play(new MethodCloseTune(), Ctx(CalSpecial.Summit, host), 30f, () => new Vector2(3f, 3f))); }
            finally { Object.DestroyImmediate(host); }
        }

        // ------------------------------------------------------------------ chapter 1, the alpine meadow (草甸, 2026-11-21)

        [Test]
        public void Meadow_Route_IsMonotonicAndProjectsBack()
        {
            var r = AlpineRoute.Main;
            Assert.IsNotNull(r, "Resources/Alpine/alpine_scene.json has a route");
            Assert.Greater(r.Length, 300f, "about 400 m from the start to the cliff tip");
            for (int i = 1; i < r.s.Length; i++)
            {
                Assert.Greater(r.s[i], r.s[i - 1], $"s grows (point {i})");
                Assert.GreaterOrEqual(r.p[i].z, r.p[i - 1].z - 0.01f, $"z never goes back (point {i}): the sea of flowers and the guide go by it");
            }
            // a point the route passes through projects back to itself, both sides
            foreach (float s in new[] { 12f, 45f, 150f, 300f, r.Length - 4f })
                foreach (float side in new[] { -5f, 0f, 5f })
                {
                    float got = r.Project(r.At(s, side), out float gotSide);
                    Assert.AreEqual(s, got, 1.0f, $"s at s {s} side {side}");
                    Assert.AreEqual(side, gotSide, 0.5f, $"side at s {s} side {side}");
                }
        }

        [Test]
        public void Meadow_Ch1Events_AreInsideTheWalkableMeadow()
        {
            var r = AlpineRoute.Main;
            var t = new Ch1Params();
            void Inside(string what, float s, float side, float margin = 0f)
            {
                Assert.That(s >= 0f && s <= r.Length, $"{what}: s {s} on the route");
                Assert.Less(Mathf.Abs(side) + margin, r.HalfWidthAt(s), $"{what}: side {side} (+{margin}) inside the half width {r.HalfWidthAt(s):0.0} at s {s}");
            }
            Inside("start", t.startS, 0f);
            Inside("hum", t.humS, t.humSide);
            Inside("orange", t.orangeS, t.orangeSide);
            Inside("gully", t.gullyS, t.gullySide, t.gullyWidth * 0.5f);
            Inside("seed pod", t.shrubS, t.shrubSide);
            Inside("cracking stone", t.stoneS, t.stoneSide);
            Inside("crest", t.crestS, 0f);
            Assert.Less(t.startS, t.humS, "the hum is ahead of the start");
            Assert.Less(t.humS, t.crestS, "the crest comes after the first sounds");
            Assert.Less(t.crestS, r.Length - t.endBefore, "the title before the end zone");
            // the fluff ball's way, from anywhere he can stand on the first half of the route, stays inside the meadow
            for (float s = 40f; s < 250f; s += 10f)
                foreach (var o in Ch1Params.FluffPath)
                {
                    float at = s + o.y;
                    float h = Mathf.Max(0f, r.HalfWidthAt(at) - t.fluffMargin);
                    Assert.Less(Mathf.Clamp(o.x, -h, h), r.HalfWidthAt(at), $"fluff ball at s {at}");
                }
        }

        [Test]
        public void Meadow_FlowerSea_RangeIsValid()
        {
            var r = AlpineRoute.Main;
            var go = new GameObject("bloom-test");
            try
            {
                var b = go.AddComponent<AlpineBloom>();
                Assert.Less(b.seaS.x, b.seaS.y, "the sea opens from its start to its end");
                Assert.Greater(b.seaS.x, new Ch1Params().humS, "the meadow round the first sounds is still closed");
                Assert.Less(b.seaS.y, r.Length, "the sea is open before the cliff");
                Assert.Less(r.PointAt(b.seaS.x).z, r.PointAt(b.seaS.y).z, "as world z (the shader's test), the sea's start comes before its end");
                Assert.That(b.radiusStart > 0f && b.radiusEnd >= b.radiusStart, "the brush only grows");
                Assert.Greater(b.openTime, 0f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
