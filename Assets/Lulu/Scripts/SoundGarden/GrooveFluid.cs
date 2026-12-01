using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The pure numbers of the fluid groove (PAINTERLY_RECIPE §11), the same as LuluGroove.hlsl's, so C# motion (the frog,
    /// the flower stems, BeatSway) and the shaders agree, and the tests can check them.
    /// </summary>
    public static class GrooveMath
    {
        /// <summary>One breath, -1..1 (= LGBreath): rises over `inhale` of the cycle, falls over the rest, rounded at both
        /// ends, its top `peakLag` cycles after the start.</summary>
        public static float Breath(double phaseCycles, float inhale, float peakLag)
        {
            double p = phaseCycles - peakLag;
            p -= Math.Floor(p);
            double a = Mathf.Clamp(inhale, 0.05f, 0.95f);
            double q = p < a ? 0.5 * p / a : 0.5 + 0.5 * (p - a) / (1.0 - a);
            return (float)-Math.Cos(2.0 * Math.PI * q);
        }

        public static float Breath(double phaseCycles) { var g = Groove.Fx.general; return Breath(phaseCycles, g.inhale, g.peakLag); }

        /// <summary>The wake front's radius t seconds after it began: fast then slow (fastDist in fastSeconds, slowing to
        /// slowSpeed, which it keeps, the speed continuous), never past reachMax.</summary>
        public static float WakeRadius(float t, GrooveFx.WakeFx w)
        {
            if (t <= 0f) return 0f;
            float T = Mathf.Max(0.01f, w.fastSeconds), slow = Mathf.Max(0f, w.slowSpeed);
            float A = Mathf.Max(0f, w.fastDist - slow * T);
            float r = t < T ? slow * t + A * (1f - (1f - t / T) * (1f - t / T)) : Mathf.Max(w.fastDist, slow * T) + slow * (t - T);
            return Mathf.Min(r, Mathf.Max(0f, w.reachMax));
        }

        /// <summary>Volume-keeping squash: s along the vertical, 1/sqrt(s) across (x, z).</summary>
        public static Vector3 Squash(float s)
        {
            s = Mathf.Max(0.05f, s);
            float a = 1f / Mathf.Sqrt(s);
            return new Vector3(a, s, a);
        }

        public static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        /// <summary>= LGAwake: level x a soft step that has passed this point by the band's width.</summary>
        public static float Awake(float level, float radius, float band, float dist)
            => level <= 0f ? 0f : level * Smooth01((radius - dist) / Mathf.Max(0.01f, band));

        /// <summary>An envelope follower: up with `attack` seconds, down with `release`.</summary>
        public static float EnvStep(float env, float x, float dt, float attack, float release)
        {
            float tau = x > env ? Mathf.Max(1e-3f, attack) : Mathf.Max(1e-3f, release);
            return env + (x - env) * (1f - Mathf.Exp(-dt / tau));
        }

        /// <summary>The motion's size from the envelope (0..1): 1 at 0.5, share up and down at the ends.</summary>
        public static float EnvMul(float env, float share) => Mathf.Max(0f, 1f - share + 2f * share * Mathf.Clamp01(env));

        /// <summary>(= LGGeese) goose i of the V from its leader: x metres back along the heading, y metres to its left (+) or
        /// right (-). 0 the leader, then pairs, odd ones to the right, even to the left, `spacing` apart along each arm.</summary>
        public static Vector2 GeeseOffset(int i, float spacing, float halfAngleDeg)
        {
            if (i <= 0) return Vector2.zero;
            float rank = (i + 1) / 2;
            float side = (i & 1) == 1 ? -1f : 1f;
            float a = halfAngleDeg * Mathf.Deg2Rad;
            return new Vector2(rank * spacing * Mathf.Cos(a), side * rank * spacing * Mathf.Sin(a));
        }

        /// <summary>(= LGStepRings) a footstep's ring `age` seconds after the step: its radius (out fast, then slower, from
        /// r0 to rMax) and its strength (in softly, then fading to 0 at `life`).</summary>
        public static Vector2 StepRing(float age, float life, float r0, float rMax)
        {
            if (age < 0f || age >= life || life <= 0f) return new Vector2(age < 0f ? r0 : rMax, 0f);
            float x = Mathf.Clamp01(age / life);
            float r = Mathf.Lerp(r0, rMax, 1f - (1f - x) * (1f - x));
            float s = Mathf.Clamp01(x / 0.08f); s = s * s * (3f - 2f * s);
            return new Vector2(r, (1f - x) * s);
        }
    }

    /// <summary>A phase in cycles the CPU adds up from the beats that pass (so changing its rate never rewinds it), kept
    /// softly in line with the beat count (its cycles start on a beat). Silenced: it does not move.</summary>
    public class GroovePhase
    {
        public double Value;
        public void Advance(double dBeats, double beatsNow, float beatsPerCycle, float dt)
        {
            float bpc = Mathf.Max(0.05f, beatsPerCycle);
            Value += dBeats / bpc;
            // drift back towards the beat grid (a few seconds), so the breath's start stays on a beat
            double target = beatsNow / bpc;
            double off = target - Value;
            off -= Math.Round(off);
            Value += off * Mathf.Clamp01(dt * 0.2f);
        }
        public float Frac => (float)(Value - Math.Floor(Value));
    }

    /// <summary>
    /// The fluid groove's runtime (DECISIONS_LOG 85): one wake field per collected element (origin, front radius, level,
    /// crest), the breath and per-kind phases (added up on the CPU), the music's loudness envelope, and the shader globals
    /// (LuluGroove.hlsl). SoundGarden drives it each frame. Live numbers: Tuning.groove, -groovefx json (hot reloaded).
    /// When general.fluid is 0 every new global is zero and the shaders take Eva's old path exactly.
    /// </summary>
    public static class GrooveFluid
    {
        public class Wake
        {
            public GardenElement e;
            public Vector3 origin;
            public double unlockDsp;
            public bool begun;
            public double startSec;
            public float level, radius, crest;
            public float Since => begun ? (float)(Groove.Seconds - startSec) : -1f;
        }

        static readonly Dictionary<string, Wake> wakes = new Dictionary<string, Wake>();
        public static IReadOnlyDictionary<string, Wake> Wakes => wakes;
        /// <summary>An element's wake began (its music's bar line came): the element and where it was collected.</summary>
        public static event Action<GardenElement, Vector3> WakeBegan;

        public static readonly GroovePhase Breath = new GroovePhase(), Leaf = new GroovePhase(), LeafTurn = new GroovePhase(),
            Water = new GroovePhase(), Tail = new GroovePhase(), Petal = new GroovePhase(), Creature = new GroovePhase();
        // (s1, s3, s4) their own breaths; Bar counts bars (the tumbleweeds' rolls)
        public static readonly GroovePhase Meadow = new GroovePhase(), MeadowTip = new GroovePhase(), MeadowPetal = new GroovePhase(),
            Gust = new GroovePhase(), GeeseFlap = new GroovePhase(), Sand = new GroovePhase(), NightWater = new GroovePhase(),
            Insect = new GroovePhase(), Star = new GroovePhase(), Bar = new GroovePhase();
        /// <summary>(s3) metres the sand bands have slid along the wind (only forwards).</summary>
        public static double SandDrift;
        static readonly GroovePhase[] scenePhases = { Meadow, MeadowTip, MeadowPetal, Gust, GeeseFlap, Sand, NightWater, Insect, Star, Bar };
        public static float Envelope, EnvMul = 1f, Gain = 1f;
        static double lastDsp = -1, lastBeats = double.NaN;
        static readonly Dictionary<string, float> gates = new Dictionary<string, float>();
        static string slotScene = "";
        static readonly GardenElement[] slotOf = new GardenElement[3];

        public static bool Fluid => Groove.Fx.general.fluid > 0.5f;

        // ---------------------------------------------------------------- the json
        static string fxPath; static DateTime fxStamp; static float nextPoll;

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            wakes.Clear(); gates.Clear(); slotScene = ""; Envelope = 0f; EnvMul = 1f; Gain = 1f; lastDsp = -1; lastBeats = double.NaN;
            Breath.Value = Leaf.Value = LeafTurn.Value = Water.Value = Tail.Value = Petal.Value = Creature.Value = 0;
            foreach (var p in scenePhases) p.Value = 0;
            SandDrift = 0;
            for (int i = 0; i < 3; i++) slotOf[i] = null;
            WakeBegan = null;
            fxPath = null;
            lastLeapBar = long.MinValue; leapTurn = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReadArgs()
        {
            string dump = Arg("-groovefx-dump");
            if (!string.IsNullOrEmpty(dump)) Dump(dump);
            fxPath = Arg("-groovefx");
            if (!string.IsNullOrEmpty(fxPath)) { fxPath = Path.GetFullPath(fxPath); Read(); }
        }

        /// <summary>Writes the defaults (a fresh GrooveFx) as json.</summary>
        public static void Dump(string path, GrooveFx fx = null)
        {
            try
            {
                path = Path.GetFullPath(path);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(fx ?? new GrooveFx(), true));
                Debug.Log("[Lulu] groove: parameters written to " + path);
            }
            catch (Exception ex) { Debug.LogWarning("[Lulu] groove: could not write " + path + ": " + ex.Message); }
        }

        static void Read()
        {
            try
            {
                if (!File.Exists(fxPath)) { Debug.LogWarning("[Lulu] groove: -groovefx file not found: " + fxPath); fxStamp = default; return; }
                fxStamp = File.GetLastWriteTimeUtc(fxPath);
                JsonUtility.FromJsonOverwrite(File.ReadAllText(fxPath), Groove.Fx);
                Debug.Log($"[Lulu] groove: parameters read from {fxPath} (fluid {Groove.Fx.general.fluid})");
            }
            catch (Exception ex) { Debug.LogWarning("[Lulu] groove: could not read " + fxPath + ": " + ex.Message); }
        }

        static void Poll()
        {
            if (string.IsNullOrEmpty(fxPath) || Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 1f;
            try { if (File.Exists(fxPath) && File.GetLastWriteTimeUtc(fxPath) != fxStamp) Read(); } catch { }
        }

        // ---------------------------------------------------------------- the wakes

        /// <summary>An element was collected at `origin`; its wake begins at unlockDsp (its music's bar line).</summary>
        public static void Unlocked(GardenElement e, Vector3 origin, double unlockDsp)
        {
            if (e == null || string.IsNullOrEmpty(e.id) || wakes.ContainsKey(e.id)) return;
            wakes[e.id] = new Wake { e = e, origin = origin, unlockDsp = unlockDsp };
        }

        public static Wake WakeOf(string id) => id != null && wakes.TryGetValue(id, out var w) ? w : null;

        public static float Gate(string scene) => !string.IsNullOrEmpty(scene) && gates.TryGetValue(scene, out var g) ? g : 0f;

        /// <summary>How awake a thing at p is to one element (C#'s LGAwake), with its scene's fade.</summary>
        public static float AwakeAt(string id, Vector3 p)
        {
            var w = WakeOf(id);
            if (w == null || !w.begun) return 0f;
            float d = new Vector2(p.x - w.origin.x, p.z - w.origin.z).magnitude;
            return GrooveMath.Awake(w.level * Gate(w.e.scene), w.radius, Groove.Fx.wake.band, d);
        }

        /// <summary>The element in a slot of the scene the motion is following (null = none).</summary>
        public static GardenElement SlotElement(int slot) => slot >= 0 && slot < 3 ? slotOf[slot] : null;

        public static float AwakeSlot(int slot, Vector3 p) { var e = SlotElement(slot); return e != null ? AwakeAt(e.id, p) : 0f; }

        /// <summary>A scene's element in a slot (its k-th in RhythmBook.All order), whatever scene the motion follows now.</summary>
        public static GardenElement ElementOf(string scene, int slot)
        {
            int k = 0;
            foreach (var e in RhythmBook.All) if (e.scene == scene) { if (k == slot) return e; k++; }
            return null;
        }

        /// <summary>The field phase (cycles) of a point: LGFieldPhase.</summary>
        public static float FieldPhase(Vector3 p)
        {
            var g = Groove.Fx.general;
            float a = g.fieldDirDeg * Mathf.Deg2Rad;
            return (p.x * Mathf.Sin(a) + p.z * Mathf.Cos(a)) * g.fieldShare / Mathf.Max(0.5f, g.fieldWavelength);
        }

        /// <summary>The size every motion of this group is multiplied by now: fluid x not silenced x loudness x its scene's fade.</summary>
        public static float Amp(string scene) => (Fluid ? 1f : 0f) * Gain * EnvMul * Gate(scene);

        // ---------------------------------------------------------------- each frame

        static readonly int IdDebug = Shader.PropertyToID("_LuluGrooveDebug");
        static readonly int IdFluid = Shader.PropertyToID("_LuluGrooveFluid"), IdT = Shader.PropertyToID("_LuluGrooveT"),
            IdShape = Shader.PropertyToID("_LuluGrooveShape"), IdField = Shader.PropertyToID("_LuluGrooveField"),
            IdWakeP = Shader.PropertyToID("_LuluWakeP"), IdWakeK = Shader.PropertyToID("_LuluWakeK"),
            IdLeafA = Shader.PropertyToID("_LuluGrooveLeafA"), IdLeafB = Shader.PropertyToID("_LuluGrooveLeafB"), IdLeafC = Shader.PropertyToID("_LuluGrooveLeafC"),
            IdWaterA = Shader.PropertyToID("_LuluGrooveWaterA"), IdWaterB = Shader.PropertyToID("_LuluGrooveWaterB"),
            IdFishA = Shader.PropertyToID("_LuluGrooveFishA"), IdFishB = Shader.PropertyToID("_LuluGrooveFishB"),
            IdPetalA = Shader.PropertyToID("_LuluGroovePetalA");
        static readonly Vector4[] wakeP = new Vector4[4], wakeK = new Vector4[4];
        static readonly string[] Scenes = { "s1", "s2", "s3", "s4" };

        /// <summary>Called by SoundGarden every frame, after it has moved Groove.Beats.</summary>
        public static void Tick(float dt, double dsp, string scene, MusicDirector music, double beatLen)
        {
            Poll();
            var fx = Groove.Fx;
            var g = fx.general;
            bool silenced = LuluAudio.Silenced;
            bool capture = Time.captureDeltaTime > 0f;
            // the groove's own clock: the audio clock normally, game time while frames are being captured
            double dSec = capture ? Time.deltaTime : (lastDsp < 0 ? dt : Math.Min(Math.Max(dsp - lastDsp, 0.0), 0.5));
            lastDsp = dsp;
            double beats = Groove.Beats;
            double dB = double.IsNaN(lastBeats) ? 0.0 : Math.Min(Math.Max(beats - lastBeats, 0.0), 4.0);
            lastBeats = beats;
            Gain = silenced ? 0f : 1f;
            if (silenced) { dSec = 0; dB = 0; }
            Groove.Seconds += dSec;
            Groove.BeatSeconds = (float)beatLen;

            if (!silenced)
            {
                Breath.Advance(dB, beats, g.beatsPerBreath, dt);
                Leaf.Advance(dB, beats, fx.leaves.beatsPerCycle, dt);
                LeafTurn.Advance(dB, beats, fx.leaves.rimTurnBeats, dt);
                Water.Advance(dB, beats, fx.water.beatsPerCycle, dt);
                Tail.Advance(dB, beats, fx.fish.beatsPerTail, dt);
                Petal.Advance(dB, beats, fx.plants.beatsPerCycle, dt);
                Creature.Advance(dB, beats, fx.creature.beatsPerCycle, dt);
                var md = fx.meadow; var sd = fx.sand; var nt = fx.night;
                Meadow.Advance(dB, beats, md.beatsPerCycle, dt);
                MeadowTip.Advance(dB, beats, md.tipBeats, dt);
                MeadowPetal.Advance(dB, beats, md.petalBeats, dt);
                Gust.Advance(dB, beats, md.gustBeats, dt);
                GeeseFlap.Advance(dB, beats, md.geeseFlapBeats, dt);
                Sand.Advance(dB, beats, sd.beatsPerCycle, dt);
                NightWater.Advance(dB, beats, nt.waterBeats, dt);
                Insect.Advance(dB, beats, nt.insectBeats, dt);
                Star.Advance(dB, beats, nt.starBeats, dt);
                Bar.Advance(dB, beats, Mathf.Max(1, Groove.BeatsPerBar), dt);
                SandDrift += dB * sd.bandMetresPerBeat;
                if (SandDrift > 4096.0) SandDrift -= 4096.0;
            }

            // the scenes' fades
            foreach (var sc in Scenes)
            {
                float cur = Gate(sc);
                gates[sc] = Mathf.MoveTowards(cur, sc == scene ? 1f : 0f, dt / Mathf.Max(0.05f, g.sceneFade));
            }

            // the wakes
            double barLen = beatLen * Mathf.Max(1, Groove.BeatsPerBar);
            foreach (var w in wakes.Values)
            {
                if (!w.begun && dsp >= w.unlockDsp)
                {
                    w.begun = true;
                    w.startSec = Groove.Seconds;
                    Debug.Log($"[Lulu] groove: {w.e.id} wakes from {w.origin}");
                    WakeBegan?.Invoke(w.e, w.origin);
                }
                if (!w.begun) continue;
                float t = w.Since;
                w.radius = GrooveMath.WakeRadius(t, fx.wake);
                w.level = GrooveMath.Smooth01(t / Mathf.Max(0.1f, (float)(fx.wake.levelBars * barLen)));
                w.crest = fx.wake.crest * Mathf.Exp(-w.radius / Mathf.Max(1f, fx.wake.crestReach));
            }

            // the slots: the scene the motion follows (kept while between scenes, so it fades instead of vanishing)
            if (!string.IsNullOrEmpty(scene) && scene != slotScene)
            {
                slotScene = scene;
                int k = 0;
                for (int i = 0; i < 3; i++) slotOf[i] = null;
                foreach (var e in RhythmBook.All) if (e.scene == scene && k < 3) slotOf[k++] = e;
            }

            // the loudness of the scene's music that is in (its element layers and its full part)
            float rms = 0f;
            if (music != null && !string.IsNullOrEmpty(slotScene))
            {
                foreach (var e in RhythmBook.All) if (e.scene == slotScene) rms += music.Loudness(e.Layer);
                rms += music.Loudness("garden_full_" + slotScene);
            }
            // (while frames are captured the audio runs on real time and the game does not: the envelope is held)
            if (capture && fx.shots.envWhileCapturing >= 0f) Envelope = Mathf.Clamp01(fx.shots.envWhileCapturing);
            else Envelope = GrooveMath.EnvStep(Envelope, Mathf.Clamp01(rms * g.envGain), dt, g.envAttack, g.envRelease);
            EnvMul = GrooveMath.EnvMul(Envelope, g.envShare);

            Apply(fx);
            Leapers();
        }

        static void Apply(GrooveFx fx)
        {
            var g = fx.general;
            bool fluid = Fluid;
            Shader.SetGlobalFloat(IdFluid, fluid ? 1f : 0f);
            Shader.SetGlobalFloat(IdDebug, fluid ? fx.general.debug : 0f);
            float energy = 0f;
            for (int i = 0; i < 4; i++)
            {
                var e = i < 3 ? slotOf[i] : null;
                var w = e != null ? WakeOf(e.id) : null;
                if (fluid && w != null && w.begun)
                {
                    float gate = Gate(e.scene);
                    wakeP[i] = new Vector4(w.origin.x, w.origin.y, w.origin.z, w.radius);
                    wakeK[i] = new Vector4(w.level * gate, fx.wake.band, w.crest, 0f);
                    energy += w.level * gate / 3f;
                }
                else { wakeP[i] = Vector4.zero; wakeK[i] = Vector4.zero; }
            }
            // slot 3: the whole scene, everywhere (a huge radius round the first element's origin)
            if (fluid && energy > 0f) { wakeP[3] = new Vector4(wakeP[0].x, 0f, wakeP[0].z, 1e5f); wakeK[3] = new Vector4(energy, fx.wake.band, 0f, 0f); }
            Shader.SetGlobalVectorArray(IdWakeP, wakeP);
            Shader.SetGlobalVectorArray(IdWakeK, wakeK);
            float hold = !string.IsNullOrEmpty(Groove.Scene) ? g.hold * (1f - Groove.Energy) : 0f;
            Shader.SetGlobalVector(IdT, new Vector4(Breath.Frac, (float)(Groove.Beats - Math.Floor(Groove.Beats)), hold, Envelope));
            Shader.SetGlobalVector(IdShape, new Vector4(g.inhale, g.peakLag, g.envShare, 0f));
            float a = g.fieldDirDeg * Mathf.Deg2Rad;
            Shader.SetGlobalVector(IdField, new Vector4(Mathf.Sin(a), Mathf.Cos(a), g.fieldShare / Mathf.Max(0.5f, g.fieldWavelength), 0f));

            var lv = fx.leaves; float la = Amp(lv.scene);
            Shader.SetGlobalVector(IdLeafA, new Vector4(lv.radial * la, lv.rim * la, lv.tiltDeg * la, lv.slot));
            Shader.SetGlobalVector(IdLeafB, new Vector4(Leaf.Frac, lv.radialLag, LeafTurn.Frac, lv.padRim * la));
            Shader.SetGlobalVector(IdLeafC, new Vector4(fluid ? g.windYield : 0f, lv.crestGain, lv.crestBright * Gain * Gate(lv.scene), 0f));
            var wa = fx.water; float wamp = Amp(wa.scene);
            Shader.SetGlobalVector(IdWaterA, new Vector4(wa.normal * wamp, wa.bright * wamp, 1f / Mathf.Max(0.5f, wa.wavelength), wa.slot));
            Shader.SetGlobalVector(IdWaterB, new Vector4(Water.Frac, wa.ring * Gain * Gate(wa.scene), wa.reflPush * wamp, 0f));
            var fi = fx.fish; float fa = Amp(fi.scene);
            Shader.SetGlobalVector(IdFishA, new Vector4(Tail.Frac, fi.spineLag, fi.tailAwake * fa, fi.slot));
            Shader.SetGlobalVector(IdFishB, new Vector4(fluid ? Mathf.Lerp(1f, fi.quietBefore, Gate(fi.scene)) : 1f, fi.spread, 0f, 0f));
            var pl = fx.plants; float pa = Amp(pl.scene);
            Shader.SetGlobalVector(IdPetalA, new Vector4(pl.petal * pa, pl.petalLag, Petal.Frac, pl.slot));
            ApplyScenes(fx, fluid);
        }

        // ---------------------------------------------------------------- s1, s3, s4 (LuluGroove.hlsl)
        static readonly int IdMeadowA = Shader.PropertyToID("_LuluGrooveMeadowA"), IdMeadowB = Shader.PropertyToID("_LuluGrooveMeadowB"),
            IdMeadowC = Shader.PropertyToID("_LuluGrooveMeadowC"), IdMeadowD = Shader.PropertyToID("_LuluGrooveMeadowD"),
            IdGustA = Shader.PropertyToID("_LuluGrooveGustA"), IdGustB = Shader.PropertyToID("_LuluGrooveGustB"), IdGustC = Shader.PropertyToID("_LuluGrooveGustC"),
            IdSandA = Shader.PropertyToID("_LuluGrooveSandA"), IdSandB = Shader.PropertyToID("_LuluGrooveSandB"), IdSandC = Shader.PropertyToID("_LuluGrooveSandC"),
            IdSandD = Shader.PropertyToID("_LuluGrooveSandD"), IdSandE = Shader.PropertyToID("_LuluGrooveSandE"), IdSandF = Shader.PropertyToID("_LuluGrooveSandF"),
            IdNightA = Shader.PropertyToID("_LuluGrooveNightA"), IdNightB = Shader.PropertyToID("_LuluGrooveNightB"), IdNightC = Shader.PropertyToID("_LuluGrooveNightC"),
            IdNightD = Shader.PropertyToID("_LuluGrooveNightD"), IdNightE = Shader.PropertyToID("_LuluGrooveNightE"), IdNightF = Shader.PropertyToID("_LuluGrooveNightF");

        /// <summary>A direction in degrees from world +z towards +x, as (x, z).</summary>
        public static Vector2 Dir(float deg) { float a = deg * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(a), Mathf.Cos(a)); }

        static void ApplyScenes(GrooveFx fx, bool fluid)
        {
            float y = fluid ? 1f : 0f;
            var md = fx.meadow; float ma = Amp(md.scene), mg = Gain * Gate(md.scene) * y;
            Vector2 gd = Dir(md.gustDirDeg);
            Shader.SetGlobalVector(IdMeadowA, new Vector4(md.bend * ma, md.bendLag, md.tip * ma, md.grassSlot));
            Shader.SetGlobalVector(IdMeadowB, new Vector4(Meadow.Frac, MeadowTip.Frac, Mathf.Max(0.05f, md.bendHeight), fluid ? fx.general.windYield : 0f));
            Shader.SetGlobalVector(IdMeadowC, new Vector4(md.petal * ma, md.petalLag, MeadowPetal.Frac, Mathf.Max(0.005f, md.petalReach)));
            Shader.SetGlobalVector(IdMeadowD, new Vector4(md.crestGain, md.crestBright * mg, 0f, 0f));
            Shader.SetGlobalVector(IdGustA, new Vector4(gd.x, gd.y, fluid ? 1f / Mathf.Max(1f, md.gustSpacing) : 0f, Gust.Frac));
            Shader.SetGlobalVector(IdGustB, new Vector4(md.gustAmp, md.gustPush * ma, md.gustBright * mg, md.windSlot));
            Shader.SetGlobalVector(IdGustC, new Vector4(md.gustSharp, 0f, 0f, 0f));

            var sd = fx.sand; float sa = Amp(sd.scene);
            Vector2 wd = Dir(sd.windDirDeg);
            Shader.SetGlobalVector(IdSandA, new Vector4(sd.grassBend * sa, sd.bendLag, Mathf.Max(0.05f, sd.bendHeight), sd.windSlot));
            Shader.SetGlobalVector(IdSandB, new Vector4(Sand.Frac, fluid ? sd.windYield : 0f, wd.x, wd.y));
            Shader.SetGlobalVector(IdSandC, new Vector4(sd.propBend * sa, sd.propPower, sd.crestGain, Mathf.Max(0.1f, sd.propHeight)));
            Shader.SetGlobalVector(IdSandD, new Vector4(sd.bands * sa, sd.bandLength, sd.bandWidth, (float)SandDrift));
            Shader.SetGlobalVector(IdSandE, new Vector4(sd.bandCover, sd.bandSoft, sd.bandBreath, 0f));
            Shader.SetGlobalVector(IdSandF, new Vector4(sd.bandColour.r, sd.bandColour.g, sd.bandColour.b, sd.bandLift));

            var nt = fx.night; float na = Amp(nt.scene), ng = Gain * Gate(nt.scene) * y;
            Shader.SetGlobalVector(IdNightA, new Vector4(nt.waterNormal * na, nt.waterBright * na, 1f / Mathf.Max(0.5f, nt.waterWavelength), nt.waterSlot));
            Shader.SetGlobalVector(IdNightB, new Vector4(NightWater.Frac, nt.waterRing * ng, nt.waterReflPush * na, 0f));
            Shader.SetGlobalVector(IdNightC, new Vector4(nt.insects * na, Insect.Frac, 1f / Mathf.Max(0.5f, nt.insectPatch), nt.insectSlot));
            Shader.SetGlobalVector(IdNightD, new Vector4(nt.insectSpread, 0f, 0f, 0f));
            Shader.SetGlobalVector(IdNightE, new Vector4(nt.stars * na, Star.Frac, nt.starBands, nt.birdSlot));
            Shader.SetGlobalVector(IdNightF, new Vector4(nt.starTilt, nt.cloudLift * na, Breath.Frac, 0f));

            GrooveGeese.Apply(fx, fluid);
            GrooveSteps.Apply(fx, fluid);
        }

        // ---------------------------------------------------------------- the other leaping fish (s2)
        static long lastLeapBar = long.MinValue;
        static int leapTurn;

        /// <summary>The stream's leaping fish switched off for the garden (GardenPlacements.SleepingLeaps): once the leaping fish
        /// is collected they come back and leap on a bar line, in turns, every few bars.</summary>
        static void Leapers()
        {
            var list = GardenPlacements.SleepingLeaps;
            if (list.Count == 0) return;
            var fi = Groove.Fx.fish;
            var w = WakeOf("s2_fish");
            bool on = Fluid && fi.leapersOn > 0.5f && w != null && w.begun && Gate(w.e.scene) > 0.01f;
            foreach (var l in list)
            {
                if (l == null) continue;
                if (on && !l.gameObject.activeSelf) { l.driven = true; l.gameObject.SetActive(true); Debug.Log($"[Lulu] groove: leaping fish '{l.name}' at z {l.transform.position.z:F0} wakes (leaps on the bar)"); }
                else if (!on && l.gameObject.activeSelf && l.driven && !l.InAir) l.gameObject.SetActive(false);
            }
            if (!on) return;
            int bpb = Mathf.Max(1, Groove.BeatsPerBar) * Mathf.Max(1, fi.leapEveryBars);
            long bar = (long)Math.Floor(Groove.Beats / bpb);
            // (only forwards: after frames are captured the beat count falls back in line with the music, a few bars back,
            // and those bars are not leapt again)
            if (bar <= lastLeapBar) return;
            bool first = lastLeapBar == long.MinValue;
            lastLeapBar = bar;
            if (first) return;
            for (int k = 0; k < list.Count; k++)
            {
                var l = list[(leapTurn + k) % list.Count];
                if (l == null || !l.gameObject.activeInHierarchy) continue;
                l.LeapNow();
                Debug.Log($"[Lulu] groove: leaping fish '{l.name}' at z {l.transform.position.z:F0} leaps on bar {bar * Mathf.Max(1, fi.leapEveryBars)} (beat {Groove.Beats:F1})");
                leapTurn = (leapTurn + k + 1) % list.Count;
                break;
            }
        }
    }
}
