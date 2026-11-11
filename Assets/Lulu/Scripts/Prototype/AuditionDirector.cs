using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Lulu
{
    /// <summary>
    /// Listening to theme candidates in the picture, not on their own (appendix B F05, F06).
    /// Launch the game with  -audition "D:/…/01_source/music"  and it skips the story:
    ///   F5 library memory · F6 riding the river · F7 the summit at night
    ///   1–9 play a theme candidate (theme_candidates/), 0 back to the placeholder music, [ ] page,
    ///   V plays the next "Lulu." take (voice/) over the summit.
    /// </summary>
    public class AuditionDirector : MonoBehaviour
    {
        public string folder;
        readonly List<(string name, AudioClip clip)> themes = new List<(string, AudioClip)>();
        readonly List<(string name, AudioClip clip)> voices = new List<(string, AudioClip)>();
        AudioSource player;
        int page, playing = -1, voiceIdx = -1;
        string moment = "";
        Game G => Game.I;
        Boat boat;
        bool riding;

        IEnumerator Start()
        {
            player = gameObject.AddComponent<AudioSource>();
            player.loop = true; player.spatialBlend = 0f; player.ignoreListenerPause = true;
            LuluAudio.I.Register(player, Bus.Music, 1f);
            yield return Load(Path.Combine(folder, "theme_candidates"), themes);
            yield return Load(Path.Combine(folder, "voice"), voices);
            Debug.Log($"[Lulu] audition: {themes.Count} themes, {voices.Count} voice takes from {folder}");
            LuluInput.Blocked = true;              // no walking about; this is a listening room
            G.soundBookAllowed = false;
            yield return Library();
        }

        IEnumerator Load(string dir, List<(string, AudioClip)> into)
        {
            if (!Directory.Exists(dir)) yield break;
            foreach (var f in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                AudioType t = ext == ".wav" ? AudioType.WAV : ext == ".mp3" ? AudioType.MPEG : ext == ".ogg" ? AudioType.OGGVORBIS : AudioType.UNKNOWN;
                if (t == AudioType.UNKNOWN) continue;
                using (var req = UnityWebRequestMultimedia.GetAudioClip("file:///" + f.Replace('\\', '/'), t))
                {
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success) into.Add((Path.GetFileNameWithoutExtension(f), DownloadHandlerAudioClip.GetContent(req)));
                    else Debug.LogWarning("[Lulu] audition: cannot read " + f);
                }
            }
            into.Sort((a, b) => string.Compare(a.Item1, b.Item1, System.StringComparison.OrdinalIgnoreCase));
        }

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.f5Key.wasPressedThisFrame) StartCoroutine(Library());
            if (kb.f6Key.wasPressedThisFrame) StartCoroutine(River());
            if (kb.f7Key.wasPressedThisFrame) StartCoroutine(Summit());
            if (kb.leftBracketKey.wasPressedThisFrame) page = Mathf.Max(0, page - 1);
            if (kb.rightBracketKey.wasPressedThisFrame && (page + 1) * 9 < themes.Count) page++;
            if (kb.digit0Key.wasPressedThisFrame) Play(-1);
            int n = LuluInput.NumberDown;
            if (n >= 1 && n <= 9) Play(page * 9 + n - 1);
            if (kb.vKey.wasPressedThisFrame && voices.Count > 0)
            {
                voiceIdx = (voiceIdx + 1) % voices.Count;
                LuluAudio.Play(voices[voiceIdx].clip, null, 1f, Bus.Voice);
            }
            if (riding && boat != null && boat.transform.position.z > 1560f)
                boat.transform.position = new Vector3(0, boat.waterY, 1000f);   // loop the fast stretch
        }

        void Play(int i)
        {
            player.Stop();
            playing = -1;
            if (i < 0 || i >= themes.Count) { RestoreSynth(); return; }
            G.music.SilenceAll(0.5f);
            player.clip = themes[i].clip; player.Play();
            playing = i;
        }

        string synthLayers;
        void RestoreSynth()
        {
            if (string.IsNullOrEmpty(synthLayers)) return;
            foreach (var l in synthLayers.Split(',')) G.music.Set(l, 1f, 1f);
        }

        void Music(string layers)
        {
            synthLayers = layers;
            G.music.SilenceAll(0.3f);
            if (playing < 0) RestoreSynth();
        }

        void Clear()
        {
            riding = false;
            G.swarm.columns.Clear(); G.swarm.oranges.Clear(); G.swarm.SetCloudCount(0);
            PostFX.I.memory = 0f; PostFX.I.black = 0f;
            G.lulu.Detach(MoveMode.Locked);
            G.lulu.body.sitting = false; G.lulu.body.seatHeight = 0f; G.lulu.body.pose = HandPose.Down;
            G.cam.ClearOverride(0f);
        }

        IEnumerator Library()
        {
            Clear();
            moment = "Library memory";
            yield return G.streamer.WaitLoaded(SpaceStreamer.Library);
            G.timeOfDay.SetGoal(0.3f, true);
            var at = new Vector3(0, 8f, 448f);
            G.lulu.Teleport(at, 0f);
            for (int i = 0; i < 14; i++) G.swarm.AddOrange(at + Vector3.up + Random.insideUnitSphere, OrangeMode.Orbit);
            PostFX.I.memory = 1f;
            var l = G.lulu.transform;
            G.cam.SetOverride(() => CamPose.LookAt(l.position + new Vector3(1.6f + Mathf.Sin(Time.time * 0.1f) * 0.3f, 1.7f, -3f), l.position + Vector3.up * 0.9f, 45f), 0f);
            Music("theme,ch2_harp");
        }

        IEnumerator River()
        {
            Clear();
            moment = "River ride";
            yield return G.streamer.WaitLoaded(SpaceStreamer.River);
            G.timeOfDay.SetGoal(0.45f, true);
            var c3 = FindAnyObjectByType<Chapter3River>();
            boat = c3.boat;
            boat.transform.position = new Vector3(0, boat.waterY, 1000f);
            boat.state = Boat.State.Riding; boat.targetRide = 7f;
            G.lulu.Attach(boat.seat, MoveMode.Boat);
            G.lulu.body.sitting = true;
            G.lulu.body.seatHeight = 0.25f;
            G.cam.SetProfile(new CamProfile { distance = 3.6f, shoulder = 0.2f, pivotHeight = 1.5f, pitch = 6f, fov = 60f, minPitch = -20f, maxPitch = 60f }, 0f);
            G.cam.yaw = 0f;
            G.swarm.cloudSpawn = i => boat.transform.position + Random.insideUnitSphere * 4f;
            G.swarm.SetCloudCount(1500);
            G.swarm.RespawnCloud(0, 1500);
            G.swarm.cloudTarget = (i, t) =>
            {
                float along = (i % 200) / 200f, ang = t * 2.2f + along * 12f + (i / 200) * 0.7f, r = 1.6f + (i % 5) * 0.3f;
                return boat.transform.position + new Vector3(Mathf.Cos(ang) * r, 1.2f + Mathf.Sin(ang) * r * 0.6f, -along * 18f + 2f);
            };
            riding = true;
            Music("ch3_strings,ch3_guitar,ch3_marimba,ch3_harp,ch3_flute,ch3_perc");
        }

        IEnumerator Summit()
        {
            Clear();
            moment = "Summit at night";
            yield return G.streamer.WaitLoaded(SpaceStreamer.HallTower);
            G.timeOfDay.SetGoal(0.9f, true);
            var s = G.towerSummit != null ? G.towerSummit.position : World.Summit;
            G.lulu.Teleport(s, 0f);
            Vector3 ant = new Vector3(World.TowerAxis.x, s.y, World.TowerAxis.z);
            G.swarm.cloudSpawn = i => ant + Random.insideUnitSphere * 8f;
            G.swarm.SetCloudCount(3000);
            G.swarm.RespawnCloud(0, 3000);
            G.swarm.cloudTarget = (i, t) => ant + Quaternion.Euler(0, t * (8f + (i % 5)) + i * 3.7f, 0) * Vector3.forward * (3f + (i % 13) * 0.6f) + Vector3.up * (0.5f + (i % 17) * 1.4f);
            var l = G.lulu.transform;
            G.cam.SetOverride(() => CamPose.LookAt(l.position + Quaternion.Euler(0, Time.time * 4f, 0) * new Vector3(0, 1.4f, -3.5f), l.position + Vector3.up * 0.8f, 50f), 0f);
            Music("summit");
        }

        void OnGUI()
        {
            var st = UiStyle.Small;
            float y = 16;
            GUI.Label(new Rect(20, y, 1200, 24), $"AUDITION · {moment}    F5 library · F6 river · F7 summit · 1–9 theme · 0 placeholder · [ ] page · V next \"Lulu.\" take", st); y += 26;
            if (themes.Count == 0) GUI.Label(new Rect(20, y, 1200, 24), $"No candidates in {Path.Combine(folder ?? "", "theme_candidates")}", st);
            for (int k = 0; k < 9; k++)
            {
                int i = page * 9 + k;
                if (i >= themes.Count) break;
                GUI.Label(new Rect(20, y, 900, 24), $"{(i == playing ? "▶" : " ")} {k + 1}  {themes[i].name}", st); y += 22;
            }
            if (voiceIdx >= 0) GUI.Label(new Rect(20, y + 6, 900, 24), $"voice: {voices[voiceIdx].name}", st);
        }
    }
}
