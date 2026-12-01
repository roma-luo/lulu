using System;
using System.IO;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Roma 2026-12-01: "每个声音光波做的更沉浸……能够让它变成动态的效果吗" / "萤火虫的光波能否做的更加动人？有那种轻微的闪烁效果")
    /// Every number of the sounds' lights (SoundLight, Lulu/SoundLight + Lulu/SoundLightGround), the listening ring
    /// (MethodRhythm's drawing) and the fireflies' glow (FireflySwarm, Lulu/FireflyGlow), in Tuning.soundLight.
    ///   legacy true, or -light-legacy on the command line: everything drawn exactly as before (for the "before" shots).
    ///   -lightfx "C:/abs/file.json": these numbers overridden from a json (JsonUtility, so a file may hold only some fields),
    ///                                read again whenever the file changes (checked once a second).
    ///   -lightfx-dump "C:/abs/out.json": writes these defaults.
    /// Brightness is linear and additive; times are seconds unless a field says beats.
    /// </summary>
    [Serializable]
    public class SoundLightFx
    {
        [Tooltip("true = every light here drawn as before (the old flat white spheres, the old ring, the old fireflies): the 'before' of a comparison. -light-legacy forces it")]
        public bool legacy = false;

        [Tooltip("The light of a sound waiting to be collected: near it (SoundSource's glow) and from afar (SoundGarden's beacon)")]
        public Look glow = new Look();

        [Tooltip("Eva's big test orbs (SoundGarden.TestOrbs): with overTestOrbs on, drawn as this light instead of the white sphere, at the same place and as findable from any distance")]
        public Look orb = Look.OrbDefaults();

        [Tooltip("true = the test orbs are drawn as the new light (orb). false = Eva's white spheres exactly as they are")]
        public bool overTestOrbs = true;

        [Tooltip("The listening ring and the row of lights in the palms (MethodRhythm)")]
        public Ring ring = new Ring();

        [Tooltip("The fireflies (FireflySwarm)")]
        public Flies flies = new Flies();

        /// <summary>One sound's light: a soft core, a volume of light round it with slow flowing masses, waves going out
        /// through the volume and over the ground, a real point light on what is near.</summary>
        [Serializable]
        public class Look
        {
            [Header("Shape")]
            [Tooltip("Radius of the volume of light (m) when Lulu is near")] public float radius = 0.55f;
            [Tooltip("Radius (m) of the far light (SoundGarden's beacon, 3.5 m .. 40 m away)")] public float beaconRadius = 0.5f;
            [Tooltip("Height of its centre above the sound (m). The test orbs use SoundGarden.orbHeight instead")] public float height = 0.3f;
            [Tooltip("Never smaller on screen than this many degrees across (0 = no minimum). The test orbs need it to be found from far")] public float minAngleDeg = 0f;
            [Tooltip("The soft core: its radius as a share of the volume's radius (a gaussian)")] public float core = 0.12f;
            [Tooltip("The core's brightness")] public float coreGain = 0.9f;
            [Tooltip("The halo: how it falls off towards the edge ((1 - r)^this: higher = tighter round the core)")] public float haloPower = 3.6f;
            [Tooltip("The halo's brightness (integrated through the volume: a thicker look through the middle)")] public float haloGain = 0.35f;
            [Tooltip("A faint brighter shell inside the volume (limb brightening: it reads as a body of light from any side)")] public float rimGain = 0f;
            [Tooltip("... its radius (share of the volume's radius)")] public float rimRadius = 0.72f;
            [Tooltip("Overall brightness (x everything above)")] public float intensity = 1.0f;
            [Tooltip("Core colour (linear). Eva 2026-11-30: every waiting sound is white")] public Color coreColor = new Color(1f, 1f, 1f);
            [Tooltip("Halo colour (linear)")] public Color color = new Color(0.92f, 0.95f, 1f);
            [Tooltip("Colour of the slow flowing masses inside the halo (linear)")] public Color flowColor = new Color(0.80f, 0.90f, 1f);
            [Tooltip("The camera nearer than this (m) to the centre: the light fades (so it does not fill the screen)")] public float nearFade = 0.4f;

            [Header("Flow (light moving in water)")]
            [Tooltip("Size of the flowing masses: noise cycles across the radius (low = big soft masses)")] public float flowScale = 1.5f;
            [Tooltip("How much they thicken / thin the halo (0..1)")] public float flowStrength = 0.6f;
            [Tooltip("How fast they drift (noise units per second)")] public float flowSpeed = 0.12f;
            [Tooltip("How much of the thick parts takes the flow colour (0..1)")] public float flowTint = 0.5f;

            [Header("Breath and flicker")]
            [Tooltip("Beats of the element's music per breath (garden sounds). The breath's phase is accumulated, never reset")] public float breathBeats = 4f;
            [Tooltip("Seconds per breath for a sound without a garden element")] public float breathSeconds = 4f;
            [Tooltip("Share of a breath breathing in (under 0.5 = in faster than out)")] public float inhale = 0.4f;
            [Tooltip("How much the brightness goes down at the out-breath (0 = steady, 0.35 = to 65%)")] public float breathDepth = 0.3f;
            [Tooltip("How much the size breathes (share of the radius, +/-)")] public float sizeBreath = 0.06f;
            [Tooltip("Slight irregular flicker (share of the brightness, +/-): three slow waves and a slow noise; never goes out")] public float flicker = 0.08f;
            [Tooltip("The flicker's main frequency (Hz); the others are 1.65x and 0.55x of it")] public float flickerHz = 0.7f;

            [Header("Waves (光波)")]
            [Tooltip("A soft wave sent out at the top of every breath (its strength; 0 = none, only the calls send waves)")] public float breathPulse = 0.35f;
            [Tooltip("Strength of the wave sent on each beat of the sound's call (SoundGarden's woodblock call)")] public float callPulse = 1f;
            [Tooltip("... the call's first beat (the accent)")] public float callAccent = 1.25f;
            [Tooltip("A last wave when the sound is collected, as its light fades")] public float collectPulse = 0.8f;
            [Tooltip("The light brightens on a wave by this share (rise beatAttack, fall beatDecay: no hard flash)")] public float beatGlow = 0.25f;
            [Tooltip("Rise of that brightening (s)")] public float beatAttack = 0.09f;
            [Tooltip("Fall of that brightening (s)")] public float beatDecay = 0.55f;
            [Tooltip("Through the volume: the wave's speed (m/s)")] public float waveSpeed = 0.8f;
            [Tooltip("... its strength")] public float waveGain = 0.9f;
            [Tooltip("... its width (share of the radius)")] public float waveWidth = 0.14f;
            [Tooltip("... seconds for it to fade to 1/e")] public float waveLife = 1.1f;

            [Header("On the ground")]
            [Tooltip("1 = the light lies on the ground round it (a pool and the waves going out over the real ground and grass), 0 = off")] public float ground = 1f;
            [Tooltip("Reach of the ground light (m)")] public float groundRadius = 5f;
            [Tooltip("The pool of light: its radius (m, a gaussian)")] public float poolRadius = 1.6f;
            [Tooltip("The pool: how much it lights what is there (x its own colour: like a light, not paint)")] public float poolGain = 0.55f;
            [Tooltip("The pool: a little added glow as well (so it reads on dark ground; share of poolGain)")] public float poolAdd = 0.08f;
            [Tooltip("The ground waves' speed (m/s)")] public float groundWaveSpeed = 1.4f;
            [Tooltip("The ground waves' width (m)")] public float groundWaveWidth = 0.35f;
            [Tooltip("The ground waves: how much they light what is there")] public float groundWaveGain = 0.45f;
            [Tooltip("The ground waves: a little added glow (share of groundWaveGain)")] public float groundWaveAdd = 0.12f;
            [Tooltip("The ground waves: seconds to fade to 1/e")] public float groundWaveLife = 1.6f;
            [Tooltip("Only what is within this many metres above or below the sound's foot is lit (a soft limit)")] public float groundBand = 1.2f;
            [Tooltip("The ground light is drawn only within this distance of the camera (m)")] public float groundMaxDist = 70f;

            [Header("A real light")]
            [Tooltip("1 = a point light (no shadows) lights the grass and Lulu near it (only shaders that take additional lights: Lulu/Toon), 0 = off")] public float pointLight = 1f;
            [Tooltip("Its range (m)")] public float lightRange = 4.5f;
            [Tooltip("Its intensity at full brightness (x the breath)")] public float lightIntensity = 1.2f;
            [Tooltip("Its colour")] public Color lightColor = new Color(0.9f, 0.95f, 1f);
            [Tooltip("Only within this many metres of the camera (URP: 4 additional lights per object)")] public float lightMaxDist = 25f;

            [Header("Fades")]
            [Tooltip("Seconds to come in (time constant)")] public float fadeIn = 0.6f;
            [Tooltip("Seconds to go (time constant): leaving, holding it, collected")] public float fadeOut = 0.9f;

            public static Look OrbDefaults() => new Look
            {
                radius = 1.0f, beaconRadius = 1.0f, minAngleDeg = 0.45f, core = 0.12f, coreGain = 1.0f, haloGain = 0.4f,
                intensity = 1.1f, breathSeconds = 3.5f, breathBeats = 4f, breathDepth = 0.35f, sizeBreath = 0.07f,
                waveSpeed = 1.3f, groundRadius = 6f, poolRadius = 2f, poolGain = 0.45f, pointLight = 0f, nearFade = 1f,
            };
        }

        /// <summary>The ring and the row of lights in the palms while listening and tapping (drawing only: no rule, no timing changes).</summary>
        [Serializable]
        public class Ring
        {
            [Tooltip("The ring's own line: x the old width")] public float coreWidth = 0.8f;
            [Tooltip("A soft glow on both sides of the ring: its width (x the line's width)")] public float haloWidth = 4.5f;
            [Tooltip("... its brightness (x the ring's colour)")] public float haloGain = 0.45f;
            [Tooltip("On each beat the ring grows this much (palm units; the old was 0.12)")] public float punchRadius = 0.05f;
            [Tooltip("On each beat it brightens by this share (the old was 0.6)")] public float punchBright = 0.3f;
            [Tooltip("The beat's rise (s): it swells in, it does not jump")] public float punchAttack = 0.07f;
            [Tooltip("Not right: how far the ring goes to red (the old was 0.85)")] public float wrongTint = 0.35f;
            [Tooltip("Not right: the red's rise (s)")] public float wrongAttack = 0.15f;
            [Tooltip("Not right: a slow sway (palm units; the old was a 9 Hz shake of 0.06)")] public float wrongSway = 0.015f;
            [Tooltip("... its frequency (Hz)")] public float wrongSwayHz = 2f;
            [Tooltip("A soft wave going out from the ring when a tap is right: its brightness (0 = none)")] public float waveHit = 0.8f;
            [Tooltip("... and on each woodblock of the demonstration")] public float waveDemo = 0.35f;
            [Tooltip("... seconds it lives")] public float waveSeconds = 1.1f;
            [Tooltip("... how far beyond the ring it goes (palm units)")] public float waveReach = 0.85f;
            [Tooltip("... its width at the start and at the end (palm units)")] public Vector2 waveWidth = new Vector2(0.08f, 0.45f);
            [Tooltip("Right: the opening ring's brightness (a soft widening wave; the old was a hard line at 1.6)")] public float bloomGain = 0.9f;
            [Tooltip("Right: the ring takes the sound's colour over this long (s)")] public float solvedAttack = 0.3f;
            [Tooltip("The row's lights: a soft glow round each, its brightness")] public float dotHalo = 0f;      // (0.45 drew a wedge across each light: a line wider than its ring's radius folds over itself)
            [Tooltip("... its width (x the light's radius)")] public float dotHaloWidth = 1.6f;
            [Tooltip("The row's lights: a flash rises over this long (s) instead of in one frame")] public float flashAttack = 0.05f;
        }

        /// <summary>The fireflies: each its own slow uneven blink, a core and a halo in one quad, a little drift, a slow wave along the queue.</summary>
        [Serializable]
        public class Flies
        {
            [Tooltip("Quad size x this for a firefly with a core (the halo needs room round it; overdraw grows with its square)")] public float quadScale = 1.25f;
            [Tooltip("The cloud's quads (thousands of them): x this")] public float cloudQuadScale = 1.35f;
            [Tooltip("The core's radius as a share of the quad's half size (a gaussian)")] public float core = 0.2f;
            [Tooltip("The halo: (1 - d)^this across the quad")] public float haloPower = 2.4f;
            [Tooltip("The halo's brightness against the core's")] public float haloGain = 0.3f;
            [Tooltip("How far the core goes to white (keeps the colour's brightness; 0 = the colour)")] public float coreWhite = 0.45f;
            [Tooltip("Overall intensity (the old material: 1.6)")] public float intensity = 1.4f;
            [Tooltip("Each firefly's own blink: the shortest and longest period (s)")] public Vector2 period = new Vector2(2f, 5f);
            [Tooltip("... share of a period lighting up")] public float rise = 0.14f;
            [Tooltip("... share of a period staying lit")] public float hold = 0.12f;
            [Tooltip("... the fall (the rest of the period): (1 - x)^this, higher = darker sooner then a long tail")] public float fallPower = 1.6f;
            [Tooltip("... how dark between blinks (share of full; never out)")] public float floor = 0.38f;
            [Tooltip("... each blink's peak varies by this share")] public float peakVary = 0.25f;
            [Tooltip("... the period wanders by this many cycles (slowly; keeps the rhythm uneven)")] public float wobble = 0.25f;
            [Tooltip("The orange ones: how dark between blinks (they stay the most visible)")] public float orangeFloor = 0.62f;
            [Tooltip("The cloud (thousands, the river's swarm out of the flowers): how dark between blinks")] public float cloudFloor = 0.45f;
            [Tooltip("Share of the old together-blink kept (the white queue blinked as one, the orange late: 0.5 D05/F02). 0 = each its own only")] public float unison = 0.3f;
            [Tooltip("Size breathes with the blink by this share (+/-)")] public float sizeBreath = 0.12f;
            [Tooltip("A slow drift of each firefly round where it is (m; drawn only, the simulation is not touched)")] public float drift = 0.03f;
            [Tooltip("A slow bright wave along each queue from its head (nearest Lulu) to its tail: depth (0 = none)")] public float waveDepth = 0.3f;
            [Tooltip("... seconds for it to start again at the head")] public float wavePeriod = 6f;
            [Tooltip("... fireflies from one bright band to the next")] public float waveLength = 14f;
            [Tooltip("... narrowness of the band (power on a cosine)")] public float waveSharp = 2f;
            [Tooltip("Two talking (long-short) blink with soft edges this long (s) instead of switching in a frame")] public float talkSoft = 0.08f;
        }

        // ------------------------------------------------------------------ live numbers

        static string fxPath;
        static DateTime fxStamp;
        static float nextPoll;
        static bool forceLegacy;

        /// <summary>The numbers now (Tuning.soundLight, with -lightfx applied).</summary>
        public static SoundLightFx Fx
        {
            get
            {
                var t = Tuning.I;
                if (t.soundLight == null) t.soundLight = new SoundLightFx();
                return t.soundLight;
            }
        }

        /// <summary>Everything drawn as before.</summary>
        public static bool Legacy => forceLegacy || Fx.legacy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReadArgs()
        {
            var a = Environment.GetCommandLineArgs();
            forceLegacy = Array.IndexOf(a, "-light-legacy") >= 0;
            string dump = Arg(a, "-lightfx-dump");
            if (!string.IsNullOrEmpty(dump))
            {
                try
                {
                    dump = Path.GetFullPath(dump);
                    Directory.CreateDirectory(Path.GetDirectoryName(dump));
                    File.WriteAllText(dump, JsonUtility.ToJson(new SoundLightFx(), true));
                    Debug.Log("[Lulu] lightfx: defaults written to " + dump);
                }
                catch (Exception ex) { Debug.LogWarning("[Lulu] lightfx: could not write " + dump + ": " + ex.Message); }
            }
            fxPath = Arg(a, "-lightfx");
            if (!string.IsNullOrEmpty(fxPath)) { fxPath = Path.GetFullPath(fxPath); Read(); }
            if (forceLegacy) Debug.Log("[Lulu] lightfx: -light-legacy, every light drawn as before");
        }

        static string Arg(string[] a, string name)
        {
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        static void Read()
        {
            try
            {
                if (!File.Exists(fxPath)) { Debug.LogWarning("[Lulu] lightfx: -lightfx file not found: " + fxPath); fxStamp = default; return; }
                fxStamp = File.GetLastWriteTimeUtc(fxPath);
                JsonUtility.FromJsonOverwrite(File.ReadAllText(fxPath), Fx);
                Debug.Log($"[Lulu] lightfx: parameters read from {fxPath} (legacy {Legacy})");
            }
            catch (Exception ex) { Debug.LogWarning("[Lulu] lightfx: could not read " + fxPath + ": " + ex.Message); }
        }

        /// <summary>Reads the -lightfx file again if it changed (at most once a second). Cheap; every user calls it.</summary>
        public static void Poll()
        {
            if (string.IsNullOrEmpty(fxPath) || Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 1f;
            try { if (File.Exists(fxPath) && File.GetLastWriteTimeUtc(fxPath) != fxStamp) Read(); } catch { }
        }
    }
}
