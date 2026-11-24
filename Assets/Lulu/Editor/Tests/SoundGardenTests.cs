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
        public void Rhythm_Join_AnOlderSound_CompletesByFollowing()
        {
            var host = Host("");
            try { Assert.AreEqual(CalResult.Success, Play(new MethodRhythm(), Ctx(CalSpecial.Join, host), 60f)); }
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
    }
}
