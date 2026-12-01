using System.Collections;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 00_Boot: loads the wasteland and shows the title screen, which is the wasteland itself with LULU in the
    /// sky (M06). Any key: black and wind, and chapter 1's opening begins. No saving, no chapter select.
    /// (2026-12-01: with TitleAtStart off, a plain start shows the start page instead, StartMenu: Start Game, Settings, Quit.)
    /// For greybox testing only, start straight into a chapter with  -chapter 3  (or Game.startChapter),
    /// or walk the whole world with no story running with  -explore  (or Start Chapter = Explore).
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        Game G => Game.I;

        /// <summary>(Roma 2026-11-26: "LULU" is not shown at the start, only at the end) False: no title screen (the game
        /// goes straight from black into chapter 1's opening shot) and no LULU at the crest; the title comes up once, at the
        /// water's edge (EndingTitle). True puts the old title screen and the crest's title back.</summary>
        public static bool TitleAtStart = false;

        IEnumerator Start()
        {
            StartCoroutine(Synth.Warmup());
            string audition = Arg("-audition");
            if (!string.IsNullOrEmpty(audition)) { gameObject.AddComponent<AuditionDirector>().folder = audition; yield break; }
            var start = G.startChapter;
            string arg = Arg("-chapter");
            if (!string.IsNullOrEmpty(arg) && int.TryParse(arg, out int n)) start = (Chapter)n;
            if (Arg("-explore") != null || HasFlag("-explore")) start = Chapter.Explore;
            // (2026-11-25) -gorgeshot "abs dir": the gorge's five Blender cameras, then quit (GorgeDirector.Shots)
            string gorgeShot = Arg("-gorgeshot");
            if (!string.IsNullOrEmpty(gorgeShot)) { yield return GorgeShot(gorgeShot); yield break; }
            // (2026-11-25) -ndshot "abs dir": the night desert's Blender cameras (and the seam), then quit (NightDesertDirector.Shots)
            string ndShot = Arg("-ndshot");
            if (!string.IsNullOrEmpty(ndShot)) { yield return NightDesertShot(ndShot); yield break; }
#if UNITY_EDITOR
            // pressed Play with a space scene open: start in that space (PlayFromBoot)
            if (start == Chapter.Title)
            {
                switch (UnityEditor.SessionState.GetString("lulu.playFrom", ""))
                {
                    case SpaceStreamer.Library: start = Chapter.Library; break;
                    case SpaceStreamer.River: start = Chapter.River; break;
                    case SpaceStreamer.Gorge: start = Chapter.Gorge; break;
                }
            }
#endif
            // (2026-11-25) chapter 5 is not built yet: -chapter 5 starts chapter 4. The old hall, tower and epilogue are out of
            // the flow and out of the build: they start the game from the title.
            if (start == Chapter.NightDesert && !SpaceStreamer.InBuild(SpaceStreamer.NightDesert)) { Debug.LogWarning("[Lulu] chapter 5 (NightDesert) is not in the build: starting chapter 4"); start = Chapter.Gorge; }
            if (start == Chapter.NightDesert)
            {
                // (2026-11-25) chapter 5 on its own: the gorge (the mouth behind her) and the desert, Lulu at the start of its walk
                PostFX.I.FadeFromBlack(0f);
                yield return G.streamer.WaitLoaded(SpaceStreamer.Gorge);
                yield return G.streamer.WaitLoaded(SpaceStreamer.NightDesert);
                var c5 = FindAnyObjectByType<Chapter5NightDesert>();
                c5.PrepareJumpIn();
                G.lulu.Teleport(c5.JumpInPosition, c5.JumpInYaw);
                G.cam.SnapBehind();
                G.lulu.mode = MoveMode.Walk;
                c5.Begin();
                yield break;
            }
            if ((start == Chapter.OldHall || start == Chapter.OldTower || start == Chapter.Epilogue) && !SpaceStreamer.InBuild(SpaceStreamer.HallTower))
            { Debug.LogWarning($"[Lulu] chapter {start} is out of the flow (40_HallTower is not in the build): starting from the title"); start = Chapter.Title; }
            if (start == Chapter.Title && Chapter1Wasteland.EndTestMode) start = Chapter.Wasteland;     // (test: straight to the cliff tip, no title)
            if (start == Chapter.Explore) { gameObject.AddComponent<ExploreDirector>(); yield break; }

            if (start == Chapter.Title || start == Chapter.Wasteland)
            {
                // black until the meadow has taken the picture over and the plants round the camera are in (else the
                // first frames were Lulu on a bare grey-blue plain under the old sky, run alpine_full2 00_ch0)
                PostFX.I.FadeToBlack(0f);
                yield return G.streamer.WaitLoaded(SpaceStreamer.Wasteland);
                var ch1 = FindAnyObjectByType<Chapter1Wasteland>();
                ch1.SetupStart();
                for (float t = 0f; t < 10f && !(AlpineDirector.Current != null && AlpineDirector.Current.Ready); t += Time.unscaledDeltaTime) yield return null;
                if (start == Chapter.Title && TitleAtStart) yield return Title(ch1);
                else if (start == Chapter.Title && StartMenu.Wanted)
                {
                    // (Roma 2026-12-01) the start page: Start Game / Settings / Quit over the meadow (StartMenu); returns in the black
                    var menu = gameObject.AddComponent<StartMenu>();
                    yield return menu.Run();
                    Destroy(menu);
                }
                ch1.Begin();
                yield break;
            }

            // jump-in (testing): load the chapter's space, set the state, place Lulu, begin
            string scene = start == Chapter.Library ? SpaceStreamer.Library : start == Chapter.River || start == Chapter.Gorge ? SpaceStreamer.River : SpaceStreamer.HallTower;
            yield return G.streamer.WaitLoaded(scene);
            if (start == Chapter.River) yield return G.streamer.WaitLoaded(SpaceStreamer.Library);
            // chapter 4 starts in the boat at the river's end (the boat is in 30_River); its own scene if it is built
            if (start == Chapter.Gorge) yield return G.streamer.WaitLoaded(SpaceStreamer.Gorge);
            ChapterScript ch = start switch
            {
                Chapter.Library => FindAnyObjectByType<Chapter2Library>(),
                Chapter.River => FindAnyObjectByType<Chapter3River>(),
                Chapter.Gorge => Chapter4Gorge.FindOrMake(),
                Chapter.OldHall => FindAnyObjectByType<Chapter4Hall>(),
                _ => FindAnyObjectByType<Chapter5Tower>(),
            };
            if (start == Chapter.Gorge) yield return PrimeRiverLight();
            ch.PrepareJumpIn();
            G.lulu.Teleport(ch.JumpInPosition, ch.JumpInYaw);
            G.cam.SnapBehind();
            G.lulu.mode = MoveMode.Walk;
            if (start == Chapter.Epilogue) { FindAnyObjectByType<EpilogueScript>().Begin(); yield break; }
            ch.Begin();
        }

        /// <summary>(2026-11-25) Before a jump into chapter 4 (or -gorgeshot): the chapter is the river for a moment, so RiverLight
        /// fades its real light in and sets all its globals once: the lotus at the gorge's start use the river's materials, and
        /// RiverLight only sets them while the chapter is the river (it is session D's; GorgeDirector keeps them lit after).</summary>
        IEnumerator PrimeRiverLight()
        {
            if (RiverLight.Current == null) yield break;
            Chapter4Gorge.Priming = true;
            G.SetChapter(Chapter.River);
            yield return new WaitForSecondsRealtime(2.2f);
            Chapter4Gorge.Priming = false;
        }

        /// <summary>-gorgeshot "abs dir" [-gorgeshot-only pool,shallows] [-gorgeshot-size 1376x768] [-gorge-tune "abs.json"]:
        /// the river (the boat, the river's lotus and light) and the gorge streamed in, the river's light primed, chapter 4 set
        /// (without starting it), then GorgeDirector shoots its five stations and quits.</summary>
        IEnumerator GorgeShot(string dir)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            string size = Arg("-gorgeshot-size");
            int w = 1376, h = 768;
            if (!string.IsNullOrEmpty(size))
            {
                var wh = size.ToLowerInvariant().Split('x');
                if (wh.Length == 2) { int.TryParse(wh[0], out w); int.TryParse(wh[1], out h); }
            }
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
            PostFX.I.FadeFromBlack(0f);
            yield return G.streamer.WaitLoaded(SpaceStreamer.River);
            yield return G.streamer.WaitLoaded(SpaceStreamer.Gorge);
            var c4 = FindAnyObjectByType<Chapter4Gorge>();
            if (c4 != null && c4.boat == null) { var c3 = FindAnyObjectByType<Chapter3River>(); if (c3 != null) c4.boat = c3.boat; }
            G.lulu.Teleport(new Vector3(RiverCourse.CenterX(RiverCourse.RowEndZ), RiverCourse.WaterTop + 0.2f, RiverCourse.RowEndZ), RiverCourse.Yaw(RiverCourse.RowEndZ));
            yield return PrimeRiverLight();
            G.SetChapter(Chapter.Gorge);
            var gd = GorgeDirector.Current;
            if (gd == null) { Debug.LogError("[Lulu] -gorgeshot: no GorgeDirector (40_Gorge not built / not in the build)"); Application.Quit(); yield break; }
            yield return gd.Shots(dir, Arg("-gorgeshot-only"));
        }

        /// <summary>-ndshot "abs dir" [-ndshot-only crest,lake,handover] [-ndshot-size 960x576] [-nd-tune "abs.json"] [-ndperf]: the gorge
        /// and the night desert streamed in, chapter 5 set (without starting it), then NightDesertDirector shoots and quits.
        /// 960 x 576 is Blender's 735 : 441.</summary>
        IEnumerator NightDesertShot(string dir)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            string size = Arg("-ndshot-size");
            int w = 960, h = 576;
            if (!string.IsNullOrEmpty(size))
            {
                var wh = size.ToLowerInvariant().Split('x');
                if (wh.Length == 2) { int.TryParse(wh[0], out w); int.TryParse(wh[1], out h); }
            }
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
            PostFX.I.FadeFromBlack(0f);
            yield return G.streamer.WaitLoaded(SpaceStreamer.Gorge);
            yield return G.streamer.WaitLoaded(SpaceStreamer.NightDesert);
            G.SetChapter(Chapter.NightDesert);
            var nd = NightDesertDirector.Current;
            if (nd == null) { Debug.LogError("[Lulu] -ndshot: no NightDesertDirector (50_NightDesert not built / not in the build)"); Application.Quit(); yield break; }
            yield return nd.Shots(dir, Arg("-ndshot-only"));
        }

        IEnumerator Title(Chapter1Wasteland ch1)
        {
            // the title is the wasteland at dawn, Lulu standing far off, LULU in the sky
            LuluInput.Blocked = true;
            G.soundBookAllowed = false;
            var l = G.lulu.transform;
            G.cam.SetOverride(() => TitlePose(l.position), 0f);
            var wind = LuluAudio.Loop(Synth.WindLoop(false), null, 0.5f, Bus.World, false);
            PostFX.I.FadeFromBlack(1.5f);                    // (the title comes up out of the black)
            GameUI.I.ShowTitle("LULU", 2f, -1f, 0f);
            yield return new WaitForSeconds(1f);
            while (!(LuluInput.AnyKeyDown)) yield return null;
            GameUI.I.HideTitle();
            PostFX.I.FadeToBlack(1f);
            yield return new WaitForSeconds(1.2f);
            if (wind != null) Destroy(wind.gameObject);
            G.cam.ClearOverride(0f);
            LuluInput.Blocked = false;
        }

        /// <summary>
        /// The title's view of the wasteland, given where Lulu stands. The epilogue's last shot ends on exactly this
        /// view, so the return to the title has no transition (M06).
        /// </summary>
        /// (The alpine meadow, 2026-11-21: composed as its approved start shot, alpine_scene.json shots.cams.start: low,
        /// 6.8 m behind him and 1.8 m to the left, looking a little up the meadow; he is small at the bottom, the
        /// meadow, the snow peaks and the sky above him, LULU in the sky.)
        public static CamPose TitlePose(Vector3 lulu) => CamPose.LookAt(lulu + new Vector3(-1.8f, 1.15f, -6.8f), lulu + new Vector3(-4.1f, 3.25f, 33.2f), 49.4f);

        static bool HasFlag(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0;

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
