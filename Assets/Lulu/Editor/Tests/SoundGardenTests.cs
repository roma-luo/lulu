using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Lulu.Tests
{
    /// <summary>The Sound Garden (Docs/SOUND_GARDEN.md): the rhythm table, the judgement and the tapping method.</summary>
    public class SoundGardenTests
    {
        const float Dt = 1f / 60f;

        [Test]
        public void RhythmBook_ThreeElementsAScene_RhythmsStartAtZeroAndRise()
        {
            var ids = new HashSet<string>();
            foreach (var sc in RhythmBook.Scenes)
            {
                Assert.AreEqual(3, RhythmBook.CountIn(sc), sc);
                Assert.IsTrue(RhythmBook.SceneInfo.ContainsKey(sc), sc);
            }
            foreach (var e in RhythmBook.All)
            {
                Assert.IsTrue(ids.Add(e.id), "duplicate id " + e.id);
                Assert.IsTrue(e.id.StartsWith(e.scene + "_"), e.id);
                Assert.GreaterOrEqual(e.beats.Length, 3, e.id);
                Assert.AreEqual(0f, e.beats[0], e.id);
                for (int i = 1; i < e.beats.Length; i++) Assert.Greater(e.beats[i], e.beats[i - 1], e.id);
                Assert.Greater(e.cycle, e.LastBeat, e.id);
                Assert.IsFalse(string.IsNullOrEmpty(e.name), e.id);
                Assert.AreSame(e, RhythmBook.Get(e.id));
            }
        }

        static List<float> Taps(float[] beats, float bpm, float scale = 1f, float start = 3f)
        {
            var t = new List<float>();
            foreach (var b in beats) t.Add(start + b * 60f / bpm * scale);
            return t;
        }

        [Test]
        public void Judge_SameRhythm_EvenALittleSlower_IsRight()
        {
            var e = RhythmBook.Get("s2_frog");
            Assert.IsTrue(MethodRhythm.Judge(e.beats, e.bpm, e.tolerance, 0.15f, Taps(e.beats, e.bpm), out _, out _));
            Assert.IsTrue(MethodRhythm.Judge(e.beats, e.bpm, e.tolerance, 0.15f, Taps(e.beats, e.bpm, 1.1f), out _, out _), "10% slower");
            Assert.IsTrue(MethodRhythm.Judge(e.beats, e.bpm, e.tolerance, 0.15f, Taps(e.beats, e.bpm, 0.9f), out _, out _), "10% faster");
        }

        [Test]
        public void Judge_OtherRhythm_OrWrongCount_IsNotRight()
        {
            var e = RhythmBook.Get("s2_frog");                                       // 0, 1, 1.5, 3
            var even = Taps(new[] { 0f, 1f, 2f, 3f }, e.bpm);                        // four even taps
            Assert.IsFalse(MethodRhythm.Judge(e.beats, e.bpm, e.tolerance, 0.15f, even, out var ok, out _));
            Assert.IsFalse(ok[2], "the third tap is half a beat late");
            Assert.IsFalse(MethodRhythm.Judge(e.beats, e.bpm, e.tolerance, 0.15f, Taps(new[] { 0f, 1f, 1.5f }, e.bpm), out _, out _), "one short");
            Assert.IsFalse(MethodRhythm.Judge(e.beats, e.bpm, e.tolerance, 0.15f, Taps(e.beats, e.bpm, 1.5f), out _, out _), "50% slower");
        }

        static GameObject Host(string gardenId)
        {
            var go = new GameObject("garden-test");
            go.AddComponent<SoundSource>().gardenId = gardenId;
            new GameObject("draw").AddComponent<PalmDraw>().transform.SetParent(go.transform);
            return go;
        }

        static CalContext Ctx(CalSpecial sp, GameObject host) => new CalContext
        {
            source = host.GetComponent<SoundSource>(), special = sp,
            draw = host.GetComponentInChildren<PalmDraw>(), rng = new System.Random(5)
        };

        /// <summary>Plays the method, tapping when its bot says so (or never), until it ends or time runs out.</summary>
        static CalResult Play(MethodRhythm m, CalContext c, float seconds, bool tap = true)
        {
            m.Begin(c);
            for (float t = 0; t < seconds; t += Dt)
            {
                c.time += Dt;
                m.BotAim(c, Dt, out bool lmb);
                c.lmbDown = tap && lmb; c.lmbHeld = c.lmbDown;
                c.draw.Begin();
                var r = m.Tick(c, Dt);
                c.draw.End();
                if (r != CalResult.Running) return r;
            }
            return CalResult.Running;
        }

        [Test]
        public void Rhythm_EveryElement_TappedBackInTime_IsCollected()
        {
            foreach (var e in RhythmBook.All)
            {
                var host = Host(e.id);
                try { Assert.AreEqual(CalResult.Success, Play(new MethodRhythm(), Ctx(CalSpecial.Normal, host), 40f), e.id); }
                finally { Object.DestroyImmediate(host); }
            }
        }

        [Test]
        public void Rhythm_NoTaps_NeverFails_ItPlaysAgain()
        {
            var host = Host("s1_grass");
            try { Assert.AreEqual(CalResult.Running, Play(new MethodRhythm(), Ctx(CalSpecial.Normal, host), 40f, tap: false)); }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Rhythm_AnOlderSound_TapsWithItsOwnPulse()
        {
            var host = Host("");
            try { Assert.AreEqual(CalResult.Success, Play(new MethodRhythm(), Ctx(CalSpecial.Normal, host), 40f)); }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Rhythm_Impossible_EndsByItself_NeverCollected()
        {
            var host = Host("s1_wind");
            try { Assert.AreEqual(CalResult.Done, Play(new MethodRhythm(), Ctx(CalSpecial.Impossible, host), 60f)); }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Rhythm_Wind_HerLaughScattersIt()
        {
            var host = Host("s1_wind");
            var c = Ctx(CalSpecial.Wind, host);
            try
            {
                Assert.AreEqual(CalResult.Done, Play(new MethodRhythm(), c, 60f));
                Assert.IsTrue(c.laughed);
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Rhythm_Join_AnOlderSound_IsPlayedAndCopiedToo()
        {
            // (Eva 2026-11-25) the river's petal, sphere, reed and flower used to complete by themselves while held
            var host = Host("");
            try { Assert.AreEqual(CalResult.Running, Play(new MethodRhythm(), Ctx(CalSpecial.Join, host), 40f, tap: false), "no taps: it is not collected"); }
            finally { Object.DestroyImmediate(host); }
            host = Host("");
            try
            {
                var m = new MethodRhythm();
                var c = Ctx(CalSpecial.Join, host);
                m.Begin(c);
                Assert.IsTrue(m.Listening, "it is played first");
                Assert.AreEqual(CalResult.Success, Play(new MethodRhythm(), Ctx(CalSpecial.Join, host), 60f), "its rhythm tapped back collects it");
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Rhythm_WrongThenRight_ShowsTryingAgainThenSolved()
        {
            var host = Host("s2_frog");
            try
            {
                var m = new MethodRhythm();
                var c = Ctx(CalSpecial.Normal, host);
                m.Begin(c);
                bool sawTurn = false, sawAgain = false;
                int wrongTaps = 0; float lastTap = -9f;
                for (float t = 0; t < 30f && !m.Solved; t += Dt)
                {
                    c.time += Dt;
                    c.lmbDown = false;
                    if (m.PlayersTurn) sawTurn = true;
                    if (m.TryingAgain) sawAgain = true;
                    if (!sawAgain && m.PlayersTurn && wrongTaps < 4 && c.time - lastTap > 0.25f) { c.lmbDown = true; wrongTaps++; lastTap = c.time; }   // four even, too-fast taps
                    else if (sawAgain && m.PlayersTurn) { m.BotAim(c, Dt, out bool l); c.lmbDown = l; }
                    c.lmbHeld = c.lmbDown;
                    c.draw.Begin();
                    m.Tick(c, Dt);
                    c.draw.End();
                }
                Assert.IsTrue(sawTurn, "it became the player's turn");
                Assert.IsTrue(sawAgain, "the wrong rhythm is shown as wrong and played again");
                Assert.IsTrue(m.Solved, "then the right rhythm is solved");
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Rhythm_Join_AGardenElement_IsCopiedLikeAnyOther()
        {
            var host = Host("s2_waves");
            try { Assert.AreEqual(CalResult.Running, Play(new MethodRhythm(), Ctx(CalSpecial.Join, host), 40f, tap: false), "no taps: it waits, as a normal sound does"); }
            finally { Object.DestroyImmediate(host); }
            host = Host("s2_waves");
            try { Assert.AreEqual(CalResult.Success, Play(new MethodRhythm(), Ctx(CalSpecial.Join, host), 60f)); }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Rhythm_TappedEarly_AfterHearingItOnce_IsCollectedBeforeTheSecondPlayEnds()
        {
            var e = RhythmBook.Get("s2_waves");                  // 60 BPM: two plays take about 9 s
            var host = Host(e.id);
            try
            {
                var m = new MethodRhythm();
                var c = Ctx(CalSpecial.Normal, host);
                m.Begin(c);
                float spb = (float)e.BeatLen;
                float start = 0.45f + 0.4f + (e.LastBeat + 0.6f) * spb;   // intro, lead, the first play heard
                float fullDemo = 0.45f + 0.4f + ((MethodRhythm.DemoRepeats - 1) * e.cycle + e.LastBeat + 1f) * spb;
                int next = 0;
                var r = CalResult.Running;
                for (float t = 0; t < 30f && r == CalResult.Running; t += Dt)
                {
                    c.time += Dt;
                    bool tap = next < e.beats.Length && c.time >= start + e.beats[next] * spb;
                    if (tap) next++;
                    c.lmbDown = tap; c.lmbHeld = tap;
                    c.draw.Begin(); r = m.Tick(c, Dt); c.draw.End();
                }
                Assert.AreEqual(CalResult.Success, r);
                Assert.Less(c.time, fullDemo + 1f, "collected while the second play would still have been going");
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Rhythm_TapsDuringTheFirstPlay_AreIgnored()
        {
            var e = RhythmBook.Get("s2_frog");
            var host = Host(e.id);
            try
            {
                var m = new MethodRhythm();
                var c = Ctx(CalSpecial.Normal, host);
                m.Begin(c);
                for (float t = 0; t < 1.2f; t += Dt)              // inside the first play: tapping now must not start the turn
                {
                    c.time += Dt;
                    c.lmbDown = Mathf.Repeat(c.time, 0.3f) < Dt;
                    c.draw.Begin(); m.Tick(c, Dt); c.draw.End();
                }
                Assert.IsFalse(m.PlayersTurn);
                Assert.AreEqual(0, m.Taps);
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Placements_AreKnownElements_InSpacesThatExist()
        {
            var spaces = new[] { SpaceStreamer.Wasteland, SpaceStreamer.River, SpaceStreamer.Library, SpaceStreamer.Gorge, SpaceStreamer.NightDesert };
            var seen = new HashSet<string>();
            foreach (var p in GardenPlacements.All)
            {
                Assert.IsNotNull(RhythmBook.Get(p.id), p.id);
                Assert.Contains(p.scene, spaces, p.id);
                Assert.IsTrue(seen.Add(p.scene + p.id), "placed twice: " + p.id);
                Assert.Greater(p.radius, 0f, p.id);
            }
        }

        [Test]
        public void Rhythm_TappingAlongFromTheFirstBeat_IsCollectedWithTheSecondPlay()
        {
            foreach (var e in RhythmBook.All)
            {
                var host = Host(e.id);
                try
                {
                    var m = new MethodRhythm();
                    var c = Ctx(CalSpecial.Normal, host);
                    m.Begin(c);
                    var r = CalResult.Running;
                    int k = 0;
                    for (float t = 0; t < 40f && r == CalResult.Running; t += Dt)
                    {
                        c.time += Dt;
                        var times = m.DemoTimes;
                        bool tap = k < times.Count && c.time >= times[k] + 0.08f;     // a little late, as people are
                        if (tap) k++;
                        c.lmbDown = tap; c.lmbHeld = tap;
                        c.draw.Begin(); r = m.Tick(c, Dt); c.draw.End();
                    }
                    Assert.AreEqual(CalResult.Success, r, e.id);
                    float secondPlayEnd = m.DemoTimes.Count > 0 ? m.DemoTimes[m.DemoTimes.Count - 1] : 0f;
                    Assert.Less(c.time, secondPlayEnd + 1.5f, e.id + ": collected with the second play, not after another round");
                }
                finally { Object.DestroyImmediate(host); }
            }
        }

        [Test]
        public void Music_EveryScene_HasItsAmbienceOrLayersAndOneLoopLength()
        {
            // (2026-11-30) each scene grows from its ambience through its three element layers to its full part, all cut from one
            // song: the layers and the full part must be the same length, or they drift apart as they loop
            foreach (var sc in RhythmBook.Scenes)
            {
                var full = Resources.Load<AudioClip>("Music/garden_full_" + sc);
                Assert.IsNotNull(full, "Music/garden_full_" + sc);
                foreach (var e in RhythmBook.All)
                {
                    if (e.scene != sc) continue;
                    var c = Resources.Load<AudioClip>("Music/" + e.Layer);
                    Assert.IsNotNull(c, "Music/" + e.Layer);
                    Assert.AreEqual(full.samples, c.samples, e.id + " and garden_full_" + sc + " loop together");
                    Assert.AreEqual(sc, MusicDirector.GardenScene(e.Layer));
                }
                Assert.AreEqual(sc, MusicDirector.GardenScene("garden_full_" + sc));
                Assert.AreEqual(sc, MusicDirector.GardenScene("garden_amb_" + sc));
                Assert.AreEqual(4, RhythmBook.SceneInfo[sc].bar, sc + " is cut in 4/4 bars");
                // whole bars: the loop is a whole number of bars at the scene's tempo (to a few ms)
                double bars = full.samples / (double)full.frequency / (240.0 / RhythmBook.SceneInfo[sc].bpm);
                Assert.Less(System.Math.Abs(bars - System.Math.Round(bars)) * 240.0 / RhythmBook.SceneInfo[sc].bpm, 0.02, sc + ": " + bars + " bars");
            }
            Assert.IsNull(MusicDirector.GardenScene("bed_e"));
            Assert.IsNull(MusicDirector.GardenScene("ch3_strings"));
        }
    }
}
