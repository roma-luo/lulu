using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lulu
{
    /// <summary>
    /// 五 · 夜沙漠 · 湖 (chapter 5, 50_NightDesert; Docs/source/Lulu_Final_Narrative.md 〔R01〕–〔R04〕, Docs/NIGHTDESERT_UNITY_PLAN.md).
    /// Walking only: out of the gorge's mouth, among the dunes (〔R01〕), over the ridge where the lake is first seen
    /// (〔R02〕: the camera slows and holds, Lulu small, the lake large), down to the water (〔R03〕), and at the water's edge
    /// the game stops there (〔R04〕; what follows is not decided: one line in the log).
    ///
    /// It takes over by itself (Chapter4Gorge is not changed, NIGHTDESERT_UNITY_PLAN §4.3): NightDesertLoader (below, in the
    /// persistent world) streams this scene in once the gorge's walk is far enough along; this script, once loaded, waits
    /// until Lulu is at the gorge's mouth (GorgeDirector.MaxS ≥ handOverGorgeS, before the gorge's own end of route), stops
    /// the gorge's chapter coroutine and begins. No cut: the walk goes on from where she is.
    /// </summary>
    public class Chapter5NightDesert : ChapterScript
    {
        public override Chapter Id => Chapter.NightDesert;

        [Tooltip("The way on foot (world), from the gorge's s 640 to 9 m from the water: SceneBuilder.BuildNightDesert, from the export's walk.")]
        public Vector3[] walk;
        [Tooltip("Gorge s at which chapter 5 takes over from chapter 4 (the gorge's walk ends at s 647).")]
        public float handOverGorgeS = 640f;
        [Tooltip("〔R02〕 desert s of the ridge's crest view (Blender's crest camera at s 335.5).")]
        public float crestS = 333f;
        [Tooltip("〔R02〕 seconds the crest view holds at least; it lets go once she has walked crestRelease m on.")]
        public float crestHold = 6f;
        public float crestRelease = 6f;
        [Tooltip("〔R02〕 camera blend in / out (s).")]
        public float crestBlendIn = 2.5f, crestBlendOut = 3f;
        [Tooltip("〔R02〕 the crest view: metres back, up, and its pitch (deg, - = down) and vertical fov (Blender: 24 mm on 735:441 = 48.5)")]
        public Vector4 crestPose = new Vector4(14f, 6f, -9f, 48.5f);
        [Tooltip("〔R04〕 within this many metres of the walk's end she is at the water (the walk ends 9 m from it).")]
        public float endRadius = 1.5f;
        [Tooltip("〔R04〕 the last view: metres back, up, pitch (deg, + = up), fov")]
        public Vector4 endPose = new Vector4(5f, 1.6f, 5f, 48.5f);

        Polyline line;
        public string Beat { get; private set; } = "";
        public bool Walking => Beat == "walk";
        float startTime;

        public static Chapter5NightDesert Current { get; private set; }
        void Awake() { Current = this; }
        void OnDestroy() { if (Current == this) Current = null; }

        Polyline Line { get { if (line == null && walk != null && walk.Length > 1) line = new Polyline(walk); return line; } }
        public float WalkLength => Line != null ? Line.Length : 0f;
        public float WalkProgress(Vector3 p) => Line != null ? Line.Project(p) : 0f;
        /// <summary>A point on the way on foot `ahead` metres past where p is (for the autopilot).</summary>
        public Vector3 WalkAhead(Vector3 p, float ahead) => Line != null ? Line.At(Mathf.Min(WalkProgress(p) + ahead, Line.Length + 2f)) : p;

        // ---------------------------------------------------------------- taking over from chapter 4
        void Update()
        {
            if (Running || G == null) return;
            if (G.chapter != Chapter.Gorge) return;
            var gd = GorgeDirector.Current;
            var c4 = FindAnyObjectByType<Chapter4Gorge>();
            if (gd == null || c4 == null || !c4.Walking || gd.MaxS < handOverGorgeS) return;
            c4.StopAllCoroutines();            // (its ReachMouth would end the route: chapter 5 goes on instead)
            Debug.Log($"[Lulu] night desert: takes over from the gorge at gorge s {gd.MaxS:0} ({Lulu.transform.position})");
            Begin();
        }

        // ---------------------------------------------------------------- -chapter 5
        public override Vector3 JumpInPosition => walk != null && walk.Length > 0 ? Ground(walk[0], 0.05f) : transform.position;
        public override float JumpInYaw
        {
            get
            {
                if (walk == null || walk.Length < 2) return 0f;
                Vector3 d = walk[1] - walk[0]; d.y = 0f;
                return Quaternion.LookRotation(d).eulerAngles.y;
            }
        }
        public override void PrepareJumpIn()
        {
            if (Persist.Dog != null) Persist.Dog.gameObject.SetActive(false);
            var gd = GorgeDirector.Current;
            if (gd != null) gd.forcedT = 1f;       // the gorge behind at its night
        }

        // ---------------------------------------------------------------- the chapter
        protected override IEnumerator Run()
        {
            startTime = Time.time;
            if (Persist.Dog != null) Persist.Dog.gameObject.SetActive(false);
            // (the light is taken over in NightDesertDirector.LateUpdate, after GorgeDirector's has let go: activating it here,
            // in Update, let the gorge's Release() run after it and put TimeOfDay's day sky back)
            Lulu.Detach(MoveMode.Walk);
            Lulu.mode = MoveMode.Walk;
            Mark($"begin, walk {WalkLength:0} m");
            if (Autopilot.I != null) Autopilot.I.BeatShot("nd_handover");
            Beat = "walk";
            bool crestDone = false;
            int shot = 0;
            float end = WalkLength - endRadius;
            // (Eva 2026-12-01) the ending comes when the night's last sound is collected (LakeFinale), not on reaching the
            // water: she may walk on to the water and about while a sound is still out there
            bool atWater = false;
            while (!LastSoundHome())
            {
                if (!atWater && WalkProgress(Lulu.transform.position) >= end) { atWater = true; Mark("at the water's edge; a sound of the night is still out there"); }
                var nd = NightDesertDirector.Current;
                float s = nd != null ? nd.CurrentS : -1000f;
                if (shot < Shots.Length && s >= Shots[shot].s)
                {
                    if (Autopilot.I != null) Autopilot.I.BeatShot("nd_" + Shots[shot].name);
                    Mark($"station {Shots[shot].name} (desert s {s:0})");
                    shot++;
                }
                if (!crestDone && s >= crestS) { crestDone = true; yield return Crest(); }
                yield return null;
            }
            yield return Finale();
        }

        /// <summary>(Eva 2026-12-01) All of the night's sounds collected (s4), and no collecting going on.</summary>
        bool LastSoundHome()
        {
            var sg = SoundGarden.I;
            if (sg == null) return WalkProgress(Lulu.transform.position) >= WalkLength - endRadius;   // (no garden: the old end)
            return sg.SceneComplete("s4") && (Cal == null || !Cal.Busy);
        }

        /// <summary>For LakeFinale: the beat (EndingTitle brings up LULU on "end").</summary>
        public void SetBeat(string b) => Beat = b;

        /// <summary>(Eva 2026-12-01) The ending: LakeFinale (she walks to the water by herself, sits, the lights rise, the
        /// camera draws back, LULU).</summary>
        IEnumerator Finale()
        {
            Beat = "finale";
            Mark("the last sound is home: the finale");
            yield return new WaitForSeconds(1.5f);       // (the last sound's music comes in first)
            var f = LakeFinale.Play(gameObject);
            Vector3 dir = Line.Direction(Line.Length);
            yield return f.Run(this, dir);
            Done = true;
            if (Autopilot.I != null) { Autopilot.I.BeatShot("nd_end"); yield return new WaitForSeconds(4f); Autopilot.I.RouteComplete("night desert: the finale"); }
        }

        static readonly (string name, float s)[] Shots = { ("start", 3f), ("mid1", 95f), ("mid2", 185f), ("crest", 335f), ("descent", 362f), ("lake", 403f) };

        /// <summary>〔R02〕 the top of the ridge: the camera slows and draws back and up, Lulu small, the lake large below.</summary>
        IEnumerator Crest()
        {
            Beat = "crest";
            Mark("the crest: the lake");
            Vector3 dir = Line.Direction(WalkProgress(Lulu.transform.position));
            CamPose Pose()
            {
                Vector3 l = Lulu.transform.position;
                Vector3 eye = l - dir * crestPose.x + Vector3.up * crestPose.y;
                Quaternion q = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(-crestPose.z, 0f, 0f);
                return new CamPose(eye, q, crestPose.w);
            }
            Cam.SetOverride(Pose, crestBlendIn);
            if (Autopilot.I != null) Autopilot.I.BeatShot("nd_crest_view");
            Beat = "walk";                     // (she may walk on; the view holds)
            float t0 = Time.time, p0 = WalkProgress(Lulu.transform.position);
            // (Eva 2026-12-01) the held view lets go at once when the night's last sound is home: the finale takes the camera
            while ((Time.time - t0 < crestHold || WalkProgress(Lulu.transform.position) - p0 < crestRelease) && !LastSoundHome()) yield return null;
            Cam.ClearOverride(crestBlendOut);
        }

        /// <summary>〔R04〕 at the water's edge she stops; the view settles level over the lake. What follows is not decided.</summary>
        IEnumerator End()
        {
            Beat = "end";
            Vector3 dir = Line.Direction(Line.Length);
            Lulu.Attach(null, MoveMode.Locked);
            Cam.SetOverride(() =>
            {
                Vector3 l = Lulu.transform.position;
                Vector3 eye = l - dir * endPose.x + Vector3.up * endPose.y;
                return new CamPose(eye, Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(-endPose.z, 0f, 0f), endPose.w);
            }, 3f);
            Mark("at the water's edge (R04): the end of what is built; what follows is not decided");
            Debug.Log("[Lulu] night desert: R04 reached the water's edge (the ending after this is not built)");
            Done = true;
            if (Autopilot.I != null) { Autopilot.I.BeatShot("nd_end"); yield return new WaitForSeconds(4f); Autopilot.I.RouteComplete("night desert: the water's edge (R04)"); }
        }

        void Mark(string what) => Debug.Log($"[Lulu] night desert: {what} (t {Time.time - startTime:0.0} s into chapter 5, walk {WalkProgress(Lulu.transform.position):0} / {WalkLength:0} m)");
    }
}
