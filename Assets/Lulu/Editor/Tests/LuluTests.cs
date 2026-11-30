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
            // TECH_PLAN §3, changed 2026-11-25 (J11): the river is the rowing stretch and 30 m more, under the gorge's first leaves
            Assert.AreEqual(468f, RiverCourse.StartZ); Assert.AreEqual(1000f, RiverCourse.EndZ); Assert.AreEqual(970f, RiverCourse.RowEndZ);
            Assert.AreEqual(30f, RiverCourse.EndZ - RiverCourse.RowEndZ, 0.01f, "the overlap with the gorge");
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
            // (the pool at the tower's foot, 25 m wide and centred on the white disc, is gone with the river's back half; what
            // is asserted now is the end the gorge starts from: still the rowing stretch's water, off to one side of the valley)
            Assert.Less(widest, 8f, "no pool: at most the drop stretch's pool and the rowing stretch's coves");
            float endHalf = RiverCourse.HalfWidth(RiverCourse.EndZ);
            Assert.AreEqual(3.20688581f, endHalf, 1e-4f, "the river's end is as wide as the course made it there (the gorge's lane starts this wide)");
            Assert.GreaterOrEqual(endHalf, RiverCourse.RowMinHalf, "and the boat still fits");
            Assert.AreEqual(8.69184f, RiverCourse.CenterX(RiverCourse.EndZ), 1e-4f, "the end is not centred on x = 0 (it was, into the disc): the gorge's lane picks it up where it is");
            // the two banks are not mirror images of each other
            float uneven = 0f;
            for (float z = 540f; z < RiverCourse.EndZ; z += 1f) uneven = Mathf.Max(uneven, Mathf.Abs(RiverCourse.SideWidth(z, -1) - RiverCourse.SideWidth(z, 1)));
            Assert.Greater(uneven, 1.5f, "each bank has its own line");
            Assert.AreEqual(1f, RiverCourse.Canopy(600f), 0.01f, "the lotus roof covers the rowing stretch");
        }

        /// <summary>(2026-11-25, J11) Ending the river at 1000 must not move the rowing stretch by a hair: the fall, the drop
        /// stretch and the under-water pictures (session D) are built on it. The values were recorded from the course before the
        /// change (RiverCourse with EndZ 1672): z, CenterX, SideWidth left, right, HalfWidth, then GroundHeight at CenterX + each of Xs.</summary>
        static readonly float[] Xs = { -8f, -3f, -1f, 0f, 1.7f, 2.6f, 6f };
        static readonly float[][] RowingStretchBefore =
        {
            new[] { 468f, 0f, 5.75f, 5.75f, 5.75f, 6f, 3.24595666f, 2.28596115f, 1.6296804f, 2.57148123f, 2.99357677f, 4.18875265f },
            new[] { 470f, 0f, 5.75f, 5.75f, 5.75f, 6f, 3.11557484f, 2.1965487f, 1.56094766f, 2.5706892f, 2.92429233f, 4.15886545f },
            new[] { 478f, 0f, 5.223778f, 5.223778f, 5.223778f, 6f, 0.4918809f, -2.24558878f, -3.44493f, -1.24167013f, -0.0256209373f, 5.10944843f },
            new[] { 487.5f, 0.247063041f, 6.75f, 6.75f, 6.75f, 5.73636675f, -2.194768f, -3.52858257f, -3.534977f, -3.526617f, -2.84588051f, 3.866344f },
            new[] { 496f, 2.51119328f, 6.75f, 6.75f, 6.75f, 4.764927f, -2.53862238f, -3.513177f, -3.43357563f, -3.36540413f, -2.92970276f, 3.38516378f },
            new[] { 505f, 6.67531252f, 6.77827454f, 6.718268f, 6.718268f, 4.213344f, -2.562974f, -3.43371582f, -3.416381f, -3.43153477f, -3.02274036f, 3.4053216f },
            new[] { 516f, 9.327183f, 4.86088657f, 4.56473446f, 4.56473446f, 5.51713848f, 0.618046761f, -2.77353287f, -3.37318134f, -1.80070686f, 0.154950619f, 4.7798f },
            new[] { 530f, 5.177859f, 3.15396428f, 2.90737247f, 2.90737247f, 5.548256f, 3.82525134f, 2.54531145f, 1.57316661f, 3.0813098f, 3.44772243f, 5.1366725f },
            new[] { 561f, -8.458414f, 2.72622275f, 2.75332665f, 2.72622275f, 5.42120457f, 4.6633997f, 2.5400362f, 1.3438375f, 3.01433325f, 3.76138043f, 5.22556639f },
            new[] { 600f, -1.07483053f, 2.934241f, 2.86725426f, 2.86725426f, 5.27690554f, 3.80870485f, 2.5755837f, 1.58015442f, 2.9590044f, 3.37459087f, 5.22309828f },
            new[] { 655f, 1.768595f, 2.56079483f, 2.7569313f, 2.56079483f, 5.309799f, 4.35993433f, 2.77193141f, 1.69718051f, 3.15255618f, 3.65812445f, 5.26674938f },
            new[] { 700f, -7.876934f, 3.0963757f, 2.68658257f, 2.68658257f, 5.40494f, 3.85538f, 2.60900474f, 1.59326339f, 3.17308974f, 3.892326f, 5.252606f },
            new[] { 777f, 1.19989765f, 2.830574f, 2.55494976f, 2.55494976f, 5.393442f, 3.822112f, 2.5925746f, 1.39939547f, 3.10512853f, 3.859472f, 5.17185354f },
            new[] { 820f, -9.30326f, 3.2552824f, 5.15024328f, 3.2552824f, 5.43300867f, 3.380866f, 2.32889152f, 1.27691936f, 2.31236959f, 2.6065588f, 4.976611f },
            new[] { 850f, 8.661334f, 4.03606f, 2.54986739f, 2.54986739f, 5.395994f, 3.53160024f, 2.20190787f, 1.41649532f, 3.34826541f, 4.19530439f, 5.16804361f },
            new[] { 900f, -3.38499761f, 2.49713469f, 2.861027f, 2.49713469f, 5.3238945f, 4.8464427f, 2.825223f, 1.57979608f, 3.09800124f, 3.49184823f, 5.20742226f },
            new[] { 930f, -9.534456f, 2.69493937f, 4.405506f, 2.69493937f, 5.56646f, 4.93336058f, 2.7130518f, 1.57631421f, 2.614794f, 2.96531677f, 5.10737848f },
            new[] { 945f, -5.38484526f, 2.869544f, 4.03594f, 2.869544f, 5.27885675f, 4.16042376f, 2.48164487f, 1.42990232f, 2.72140217f, 3.05712175f, 5.116377f },
            new[] { 955f, -0.371026963f, 3.50436926f, 2.93885231f, 2.93885231f, 5.23123264f, 3.4526546f, 2.41069579f, 1.46748281f, 2.98893857f, 3.464885f, 5.105253f },
            new[] { 962f, 3.56084824f, 3.93977833f, 2.69861317f, 2.69861317f, 5.30904341f, 2.96734738f, 2.272683f, 1.67700124f, 2.93813419f, 3.60497546f, 5.11048937f },
            new[] { 966f, 5.72439575f, 4.225382f, 2.68614054f, 2.68614054f, 5.259981f, 2.71797156f, 2.24794054f, 1.390408f, 2.98172283f, 3.689831f, 5.13746262f },
            new[] { 970f, 7.690054f, 4.38204432f, 2.90681314f, 2.90681314f, 5.20801163f, 2.808838f, 2.20225763f, 1.466157f, 3.01820326f, 3.473616f, 5.1458354f },
        };

        [Test]
        public void River_RowingStretch_IsUnchanged()
        {
            foreach (var row in RowingStretchBefore)
            {
                float z = row[0], cx = RiverCourse.CenterX(z);
                Assert.AreEqual(row[1], cx, $"CenterX at z {z}");
                Assert.AreEqual(row[2], RiverCourse.SideWidth(z, -1), $"left bank at z {z}");
                Assert.AreEqual(row[3], RiverCourse.SideWidth(z, 1), $"right bank at z {z}");
                Assert.AreEqual(row[4], RiverCourse.HalfWidth(z), $"half width at z {z}");
                for (int k = 0; k < Xs.Length; k++)
                    Assert.AreEqual(row[5 + k], RiverCourse.GroundHeight(cx + Xs[k], z), $"GroundHeight at z {z}, {Xs[k]} m across (the bed, the drop stretch's pool, the banks)");
            }
        }

        [Test]
        public void Chapter_KeepsItsNumbers()
        {
            // TECH_PLAN §3 (2026-11-25): 4 and 5 are renamed, not renumbered, so -chapter 4 / -chapter 5 jump to the new scenes
            Assert.AreEqual(4, (int)Chapter.Gorge);
            Assert.AreEqual(5, (int)Chapter.NightDesert);
            Assert.AreEqual(3, (int)Chapter.River);
            Assert.AreEqual(6, (int)Chapter.Epilogue);
            Assert.AreEqual(Chapter.Gorge, (Chapter)4);
            Assert.AreEqual("Gorge", ((Chapter)4).ToString(), "no other name shares the value (the logs print it)");
            Assert.AreEqual("NightDesert", ((Chapter)5).ToString());
        }

        [Test]
        public void TempGorgeLane_PicksUpTheRiverWhereItEnds()
        {
            var d = TempGorgeLane.Make();
            Assert.IsTrue(d.IsValid);
            var lane = new PolylineLane(d);
            Vector3 c0 = lane.Center(0f);
            Assert.AreEqual(RiverCourse.CenterX(RiverCourse.RowEndZ), c0.x, 1e-4f, "s 0 is on the river's line at the end of the rowing stretch");
            Assert.AreEqual(RiverCourse.RowEndZ, c0.z, 1e-4f);
            Assert.AreEqual(RiverCourse.WaterTop, c0.y, 1e-4f, "the boat floats where it did on the river");
            // on the river part the lane is the river
            for (float z = RiverCourse.RowEndZ; z <= RiverCourse.EndZ; z += 5f)
            {
                var p = new Vector3(RiverCourse.CenterX(z) + 0.7f, RiverCourse.WaterTop, z);
                Assert.AreEqual(RiverCourse.Across(p), lane.Across(p), 0.1f, $"across at z {z}");
            }
            Assert.AreEqual(TempGorgeLane.StraightMetres, lane.Length - lane.Along(new Vector3(RiverCourse.CenterX(RiverCourse.EndZ), 5f, RiverCourse.EndZ)), 0.5f, "then straight on for the placeholder's length");
            Assert.Less(d.groundAtS, lane.Length, "it runs aground before the lane ends");
            Assert.AreEqual(d.groundAtS, lane.BoatEnd, 1e-4f, "and the boat can go no further than the sandbar");
            Assert.AreEqual(RiverCourse.SideWidth(RiverCourse.EndZ, 1), lane.SideWidth(lane.Length, 1), 1e-4f, "as wide as the river's end");
            // a point past the sandbar is held back to it, keeping its distance across
            Vector3 past = lane.Center(d.groundAtS + 10f) + lane.Right(d.groundAtS + 10f) * 0.5f;
            Vector3 kept = lane.KeepBefore(past, lane.BoatEnd);
            Assert.AreEqual(lane.BoatEnd, lane.Along(kept), 0.05f);
            Assert.AreEqual(0.5f, lane.Across(kept), 0.05f);
        }

        // ------------------------------------------------------------------ chapter 4, the gorge (J11, Q01–Q05; Docs/GORGE_UNITY.md)

        const string GorgeJsonPath = "Assets/Lulu/Resources/Gorge/gorge_scene.json";

        static AlpineParams GorgeJson()
        {
            Assert.IsTrue(File.Exists(GorgeJsonPath), "the gorge's export is imported (SceneBuilder.BuildGorgeOnly)");
            var p = new AlpineParams();
            p.LoadJson(File.ReadAllText(GorgeJsonPath), false);
            return p;
        }

        [Test]
        public void Gorge_JsonReads()
        {
            var p = GorgeJson();
            Assert.AreEqual("gorge_scene v1", p.S("format", ""));
            Assert.AreEqual(0f, p.F("trial", 1f), "the full export, not a trial");
            Assert.Greater(p.F("route.samples.count", 0f), 700f, "the walking line, every 2 m");
            Assert.Greater(p.F("route.channel.count", 0f), 100f, "the boat's channel");
            Assert.AreEqual(101f, p.F("time.sampled.count", 0f), "the time of day, every 0.01 of t");
            foreach (var st in GorgeDirector.Stations) Assert.IsTrue(p.Has("shots." + st + ".pos") && p.Has("shots." + st + ".vfov_deg"), "a camera for " + st);
            Assert.AreEqual(206f, p.F("route.boat.grounds_on_line_s", 0f), 1e-3f, "Q01: where the boat runs aground");
        }

        [Test]
        public void Gorge_LaneIsValid()
        {
            var p = GorgeJson();
            var d = GorgeLane.Make(p, GorgeAnchor.Matrix(p));
            Assert.IsNotNull(d);
            Assert.IsTrue(d.IsValid, "a lane Chapter4Gorge takes instead of the temporary one");
            Assert.AreEqual(GorgeLane.Source, d.source);
            var lane = new PolylineLane(d);
            Assert.Greater(d.groundAtS, 150f, "Q01: it runs aground in the shallows, not in the pool");
            Assert.Less(d.groundAtS, lane.Length, "before the channel ends");
            Assert.AreEqual(d.groundAtS, lane.BoatEnd, 1e-4f);
            Assert.Greater(new Polyline(d.walk).Length, 400f, "Q03: the way on foot from the sandbar to the mouth");
            for (int i = 0; i < d.centre.Length; i++)
            {
                Assert.AreEqual(RiverCourse.WaterTop, d.centre[i].y, 1e-3f, "the boat floats on the water's top");
                Assert.Greater(d.halfLeft[i], 0.5f); Assert.Greater(d.halfRight[i], 0.5f);
            }
        }

        [Test]
        public void Gorge_TimeOnlyGoesForwardWithDistance()
        {
            var r = new GorgeRoute(GorgeJson());
            foreach (float smooth in new[] { 0f, 0.5f, 1f })
            {
                float last = -1f;
                for (float s = -60f; s <= 700f; s += 0.5f)
                {
                    float t = r.T(s, smooth);
                    Assert.GreaterOrEqual(t, last - 1e-6f, $"t never goes back (s {s}, smooth {smooth})");
                    last = t;
                }
            }
            Assert.AreEqual(0f, r.T(-12f, 0.5f), 1e-4f, "the pool's camera is t 0");
            Assert.AreEqual(0.25f, r.T(184f, 0.5f), 1e-4f, "the shallows' t 0.25");
            Assert.AreEqual(1f, r.T(574f, 0.5f), 1e-4f, "the mouth's t 1");
        }

        [Test]
        public void Gorge_AnchorPutsTheWaterLevelWithTheRiver()
        {
            var p = GorgeJson();
            var m = GorgeAnchor.Matrix(p);
            float wy = p.F("anchor.water_y", 0f);
            // the gorge's water (the pool, the open water at y 0) at the river's water top, anywhere along it
            foreach (var local in new[] { new Vector3(0f, wy, 0f), new Vector3(20f, wy, 150f), new Vector3(-30f, wy, -100f) })
                Assert.AreEqual(RiverCourse.WaterTop, m.MultiplyPoint3x4(local).y, 0.01f, "level with the river's water (1 cm)");
            Assert.AreEqual(1f, m.lossyScale.x, 1e-5f, "a rigid transform: no scale");
            // the gorge's line leaves along the river's at the end of the rowing stretch
            Vector3 t = m.MultiplyVector(p.V3("anchor.s0_tangent", GorgeAnchor.DefaultTangent)).normalized;
            Assert.Less(Vector3.Angle(t, RiverCourse.Tangent(GorgeAnchor.RiverZ)), 0.05f, "its line along the river's");
        }

        [Test]
        public void Gorge_LaneStartsWhereTheRiverHandsOver()
        {
            var p = GorgeJson();
            var d = GorgeLane.Make(p, GorgeAnchor.Matrix(p));
            Vector3 c0 = d.centre[0], r = RiverCourse.Center(RiverCourse.RowEndZ);
            Assert.Less(new Vector2(c0.x - r.x, c0.z - r.z).magnitude, 0.1f, "J11: the lane's first point is the river's centre at 970 (0.1 m)");
            var lane = new PolylineLane(d);
            Assert.Less(Vector3.Angle(lane.Tangent(0.5f), RiverCourse.Tangent(RiverCourse.RowEndZ)), 6f, "and it goes on the way the river went (no jump)");
            // at the start it is as wide as the river there, so the boat does not slide through the river's banks
            Assert.AreEqual(RiverCourse.SideWidth(RiverCourse.RowEndZ, -1), d.halfLeft[0], 0.05f);
            Assert.AreEqual(RiverCourse.SideWidth(RiverCourse.RowEndZ, 1), d.halfRight[0], 0.05f);
        }

        // ------------------------------------------------------------------ chapter 5, the night desert (R01–R04; Docs/NIGHTDESERT_UNITY_PLAN.md)

        const string NDJsonPath = "Assets/Lulu/Resources/NightDesert/nightdesert_scene.json";

        static AlpineParams NDJson()
        {
            Assert.IsTrue(File.Exists(NDJsonPath), "the night desert's export (Tools/blender/nightdesert/export_nightdesert.py)");
            var p = new AlpineParams();
            p.LoadJson(File.ReadAllText(NDJsonPath), false);
            return p;
        }

        [Test]
        public void NightDesert_JsonReads()
        {
            var p = NDJson();
            Assert.AreEqual("lulu-nightdesert-1", p.S("format", ""));
            Assert.AreEqual(0f, p.F("trial", 1f), "the full export, not a trial");
            Assert.Greater(p.F("route.samples.count", 0f), 400f, "the route, every 1 m");
            Assert.Greater(p.F("walk.points.count", 0f), 200f, "chapter 5's way on foot");
            foreach (var st in new[] { "start", "mid1", "mid2", "crest", "descent", "lake", "back" })
                Assert.IsTrue(p.Has("shots." + st + ".pos") && p.Has("shots." + st + ".vfov_deg"), "a camera for " + st);
        }

        [Test]
        public void NightDesert_MoonMatchesTheGorge()
        {
            var g = GorgeJson(); var p = NDJson();
            Vector3 gm = GorgeAnchor.Matrix(g).MultiplyVector(g.V3("time.sampled.100.moon.to_moon", Vector3.zero)).normalized;
            Vector3 dm = NightDesertAnchor.Matrix(g, p).MultiplyVector(p.V3("night.moon.to_light", Vector3.zero)).normalized;
            Assert.Less(Vector3.Angle(gm, dm), 0.1f, "walking out of the gorge's mouth the moon does not move");
        }

        [Test]
        public void NightDesert_WalkStartsAtTheGorgeMouth()
        {
            var g = GorgeJson(); var p = NDJson();
            var walk = NightDesertWalk.Make(p, NightDesertAnchor.Matrix(g, p));
            var route = new GorgeRoute(g);
            Vector3 mouth = GorgeAnchor.Matrix(g).MultiplyPoint3x4(route.At(640f));
            Assert.Less(new Vector2(walk[0].x - mouth.x, walk[0].z - mouth.z).magnitude, 0.5f, "Q05 -> R01: the walk goes on from the gorge's line at s 640");
            for (int i = 1; i < walk.Length; i++)
            {
                Vector3 d = walk[i] - walk[i - 1];
                Assert.Less(new Vector2(d.x, d.z).magnitude, 3f, $"no gap in the walk at point {i}");
            }
        }

        [Test]
        public void NightDesert_WalkEndsByTheWater()
        {
            var g = GorgeJson(); var p = NDJson();
            var m = NightDesertAnchor.Matrix(g, p);
            var walk = NightDesertWalk.Make(p, m);
            Vector3 lake = m.MultiplyPoint3x4(p.V3("lake.centre", Vector3.zero));
            Vector3 end = walk[walk.Length - 1];
            float off = new Vector2(end.x - lake.x, end.z - lake.z).magnitude - p.F("lake.r", 220f);
            Assert.That(off, Is.InRange(8f, 12f), "R04: she stands 8 to 12 m from the water");
        }

        [Test]
        public void RiverLane_IsTheRiverCourse()
        {
            var L = RiverLane.I;
            foreach (float z in new[] { 480f, 600f, 777f, 966f })
            {
                var p = new Vector3(RiverCourse.CenterX(z) - 1.1f, 5f, z);
                Assert.AreEqual(z, L.Along(p));
                Assert.AreEqual(RiverCourse.Across(p), L.Across(p));
                Assert.AreEqual(RiverCourse.Yaw(z), L.Yaw(z));
                Assert.AreEqual(RiverCourse.SideWidth(z, -1), L.SideWidth(z, -1));
                Assert.AreEqual(RiverCourse.Tangent(z), L.Tangent(z));
            }
        }

        // ------------------------------------------------------------------ the boat's knocks (2026-11-25; BoatContact)

        const float BoatDt = 1f / 60f;

        static Boat TestBoat(BoatLane lane, Vector3 at, float yaw, float speed)
        {
            var go = new GameObject("boat-test");
            var b = go.AddComponent<Boat>();
            b.lane = lane;
            b.state = Boat.State.Rowing;
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            b.Speed = speed;
            return b;
        }

        static PolylineLane StraightLane(float half)
        {
            var c = new Vector3[41]; var l = new float[41]; var r = new float[41];
            for (int i = 0; i < c.Length; i++) { c[i] = new Vector3(0f, RiverCourse.WaterTop, i * 5f); l[i] = half; r[i] = half; }
            return new PolylineLane(new BoatLaneData { source = "test", centre = c, halfLeft = l, halfRight = r, groundAtS = 195f, walk = new[] { Vector3.zero, Vector3.forward } });
        }

        static float Room(BoatLane L, Vector3 p) { float a = L.Across(p); return L.SideWidth(L.Along(p), a < 0f ? -1 : 1) - BoatContact.BankMargin; }

        /// <summary>Rowed slant into a bank: it knocks once, loses way (not all), comes off the bank, never goes through the bank
        /// line, and rows on.</summary>
        static void KnockOffBank(BoatLane L, Vector3 start, float yaw)
        {
            var b = TestBoat(L == RiverLane.I ? null : L, start, yaw, 2.2f);
            try
            {
                int bumps = 0; float before = 0f, after = 0f, strength = 0f; Vector3 normal = Vector3.zero, point = Vector3.zero;
                b.Bumped += (p, n, s) => { bumps++; if (bumps == 1) { after = b.Speed; strength = s; normal = n; point = p; } };
                float s0 = L.Along(start), worst = -9f, bumpT = -1f, acrossAtBump = 0f, acrossLater = 0f;
                for (float t = 0f; t < 14f; t += BoatDt)
                {
                    float sp = b.Speed;
                    int was = bumps;
                    b.Tick(BoatDt, new Vector2(0f, 1f));
                    Vector3 p = b.transform.position;
                    worst = Mathf.Max(worst, Mathf.Abs(L.Across(p)) - Room(L, p));
                    if (bumps == 1 && was == 0) { before = sp; bumpT = t; acrossAtBump = Mathf.Abs(L.Across(p)); }
                    if (bumpT >= 0f && t - bumpT < 0.6f) acrossLater = Mathf.Abs(L.Across(p));
                }
                Assert.GreaterOrEqual(bumps, 1, $"{L.Name}: rowed into the bank, it knocks");
                Assert.Less(worst, 1e-3f, $"{L.Name}: never past the bank line");
                Assert.Less(after, before, "the knock takes some of its way");
                Assert.Greater(after, before * 0.3f, "but not all of it");
                Assert.Greater(strength, 0f); Assert.LessOrEqual(strength, 1f);
                Assert.AreEqual(1f, normal.magnitude, 1e-3f, "the normal is a unit vector");
                Assert.AreEqual(0f, normal.y, 1e-5f, "and level");
                Vector3 toMiddle = L.Center(L.Along(point)) - point; toMiddle.y = 0f;
                Assert.Greater(Vector3.Dot(normal, toMiddle), 0f, "it points into the water");
                Assert.Less(acrossLater, acrossAtBump - 0.1f, $"{L.Name}: it comes off the bank (from {acrossAtBump:0.00} to {acrossLater:0.00} across)");
                Assert.Greater(L.Along(b.transform.position) - s0, 15f, $"{L.Name}: and rows on");
            }
            finally { Object.DestroyImmediate(b.gameObject); }
        }

        [Test]
        public void Boat_KnocksOffTheRiverBank_AndRowsOn()
        {
            float z = 600f;
            KnockOffBank(RiverLane.I, new Vector3(RiverCourse.CenterX(z) + 0.8f, 5f, z), RiverCourse.Yaw(z) + 35f);
        }

        [Test]
        public void Boat_KnocksOffAPolylineLanesBank_AndRowsOn()
        {
            KnockOffBank(StraightLane(4f), new Vector3(-1.5f, 4.95f, 20f), -35f);
        }

        [Test]
        public void Boat_BrushingAlongABank_DoesNotKnock()
        {
            var L = StraightLane(4f);
            var b = TestBoat(L, new Vector3(4f - BoatContact.BankMargin, 4.95f, 20f), 3f, 1.2f);
            try
            {
                int bumps = 0;
                b.Bumped += (p, n, s) => bumps++;
                for (float t = 0f; t < 6f; t += BoatDt) b.Tick(BoatDt, new Vector2(0f, 1f));
                Assert.AreEqual(0, bumps, "sliding along the bank is not a knock");
                Assert.LessOrEqual(Mathf.Abs(L.Across(b.transform.position)), Room(L, b.transform.position) + 1e-3f);
                Assert.Greater(b.transform.position.z, 30f, "and it goes on");
            }
            finally { Object.DestroyImmediate(b.gameObject); }
        }

        [Test]
        public void Boat_KnocksOffARock_AndGoesRound()
        {
            var L = StraightLane(4f);
            var rock = new BoatObstacle(new Vector3(0f, 5f, 30f), 0.7f, "test rock");
            var b = TestBoat(L, new Vector3(0.25f, 4.95f, 10f), 0f, 2f);
            try
            {
                b.obstacles.Add(rock);
                int bumps = 0; float bumpT = -1f, distAtBump = 0f, distLater = 0f;
                float hr = Tuning.I.boatHullRadius, off = Tuning.I.boatHullOffset, worst = 9f;
                b.Bumped += (p, n, s) => bumps++;
                for (float t = 0f; t < 25f; t += BoatDt)
                {
                    int was = bumps;
                    b.Tick(BoatDt, new Vector2(0f, 1f));
                    var tr = b.transform;
                    Vector3 fwd = tr.forward; fwd.y = 0f; fwd.Normalize();
                    foreach (int k in new[] { -1, 1 })
                    {
                        Vector3 hc = tr.position + fwd * (k * off);
                        worst = Mathf.Min(worst, new Vector2(hc.x - rock.c.x, hc.z - rock.c.y).magnitude - (hr + rock.r));
                    }
                    float dist = new Vector2(tr.position.x - rock.c.x, tr.position.z - rock.c.y).magnitude;
                    if (bumps == 1 && was == 0) { bumpT = t; distAtBump = dist; }
                    if (bumpT >= 0f && t - bumpT < 0.4f) distLater = dist;
                }
                Assert.GreaterOrEqual(bumps, 1, "it knocks on the rock");
                Assert.Greater(worst, -0.02f, "never into the rock");
                Assert.Greater(distLater, distAtBump, "it is pushed off");
                Assert.Greater(b.transform.position.z, 45f, "and gets round it");
            }
            finally { Object.DestroyImmediate(b.gameObject); }
        }

        /// <summary>Into one obstacle nearly head on: the speed lost at the first knock, the closest it came (negative = into it),
        /// the knock's strength, and where it was after `seconds`.</summary>
        static (float loss, float worst, float strength, float z) IntoOne(BoatObstacle o, float seconds)
        {
            var b = TestBoat(StraightLane(4f), new Vector3(0.25f, 4.95f, 10f), 0f, 2f);
            try
            {
                b.obstacles.Add(o);
                float hr = Tuning.I.boatHullRadius, off = Tuning.I.boatHullOffset, worst = 9f, loss = -1f, strength = -1f;
                b.Bumped += (p, n, s) => { if (strength < 0f) strength = s; };
                for (float t = 0f; t < seconds; t += BoatDt)
                {
                    float sp = b.Speed;
                    b.Tick(BoatDt, new Vector2(0f, 1f));
                    if (strength >= 0f && loss < 0f) loss = 1f - b.Speed / sp;
                    var tr = b.transform;
                    Vector3 fwd = tr.forward; fwd.y = 0f; fwd.Normalize();
                    foreach (int k in new[] { -1, 1 })
                    {
                        Vector3 hc = tr.position + fwd * (k * off);
                        worst = Mathf.Min(worst, new Vector2(hc.x - o.c.x, hc.z - o.c.y).magnitude - (hr + o.r));
                    }
                }
                return (loss, worst, strength, b.transform.position.z);
            }
            finally { Object.DestroyImmediate(b.gameObject); }
        }

        [Test]
        public void Boat_BrushesPastAStem_MuchLighterThanARock()
        {
            var rock = IntoOne(new BoatObstacle(new Vector3(0f, 5f, 30f), 0.7f, "rock"), 25f);
            float sr = 0.06f + Tuning.I.boatStemRadiusMargin;
            var stem = IntoOne(new BoatObstacle(new Vector3(0f, 5f, 30f), sr, "stem", true), 25f);
            Assert.Greater(stem.strength, 0f, "brushing a stem is felt");
            Assert.LessOrEqual(stem.strength, Tuning.I.boatStemStrength + 1e-4f, "but lightly");
            Assert.Less(stem.loss, rock.loss, $"it loses less way on a stem ({stem.loss:0.00}) than on a rock ({rock.loss:0.00})");
            Assert.Greater(stem.worst, -0.15f, "never through the stem (it gives a few centimetres, no more)");
            Assert.Greater(stem.z, 45f, "and goes on past it");
        }

        [Test]
        public void Boat_ThroughAStandOfStems_DoesNotRattleOrStick()
        {
            var b = TestBoat(StraightLane(3f), new Vector3(0f, 4.95f, 10f), 0f, 2f);
            try
            {
                float sr = 0.06f + Tuning.I.boatStemRadiusMargin;
                for (float z = 20f; z <= 50f; z += 1.5f)
                    for (float x = -1.8f; x <= 1.81f; x += 1.2f)
                        b.obstacles.Add(new BoatObstacle(new Vector3(x + (z % 3f) * 0.2f, 5f, z), sr, "s", true));
                int bumps = 0;
                b.Bumped += (p, n, s) => bumps++;
                const float secs = 30f;
                for (float t = 0f; t < secs; t += BoatDt) b.Tick(BoatDt, new Vector2(0f, 1f));
                Assert.Greater(b.transform.position.z, 55f, "through the stand");
                Assert.LessOrEqual(bumps, Mathf.CeilToInt(secs / Tuning.I.boatStemMinInterval), "no faster than one brush per boatStemMinInterval");
            }
            finally { Object.DestroyImmediate(b.gameObject); }
        }

        [Test]
        public void Boat_NeverStaysPinned_BetweenTwoRocks()
        {
            var L = StraightLane(2.6f);
            var b = TestBoat(L, new Vector3(0f, 4.95f, 10f), 0f, 1.5f);
            try
            {
                // a gap of 0.4 m: the leaf (1.24 m) cannot pass
                b.obstacles.Add(new BoatObstacle(new Vector3(-1.2f, 5f, 30f), 1f, "a"));
                b.obstacles.Add(new BoatObstacle(new Vector3(1.2f, 5f, 30f), 1f, "b"));
                for (float t = 0f; t < 30f; t += BoatDt) b.Tick(BoatDt, new Vector2(0f, 1f));
                Assert.Greater(b.transform.position.z, 40f, "eased through: nobody is ever stuck");
            }
            finally { Object.DestroyImmediate(b.gameObject); }
        }

        /// <summary>The river's lane is the real water: where the boat's side can reach (its middle BankMargin off the bank line,
        /// half the leaf out from that) the bed is under the leaf's bottom, all along the rowing stretch.</summary>
        [Test]
        public void River_BankLineIsInTheWater()
        {
            float worst = -99f, worstZ = 0f;
            for (float z = RiverCourse.StartZ + 2f; z <= RiverCourse.RowEndZ; z += 0.5f)
                for (int side = -1; side <= 1; side += 2)
                {
                    float a = side * (RiverCourse.SideWidth(z, side) - BoatContact.BankMargin + BoatContact.HullHalfWidth);
                    float x = RiverCourse.CenterX(z) + a / RiverCourse.Tangent(z).z;
                    float h = RiverCourse.GroundHeight(x, z) - (RiverCourse.WaterTop - Tuning.I.boatShoreDraft);
                    if (h > worst) { worst = h; worstZ = z * side; }
                }
            Assert.Less(worst, 0f, $"the leaf's side is over water everywhere (worst {worst:0.00} m over its bottom at z {worstZ})");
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
