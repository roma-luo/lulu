using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Every number the narrative marks "待测" (to test), in one place (CLAUDE.md §1). The defaults here are the
    /// numbers the narrative writes; the asset at Resources/Tuning.asset overrides them, so Roma can change a
    /// value in the Inspector without touching code. Missing asset = these defaults.
    /// Narrative section and question ID are in each header.
    /// </summary>
    [CreateAssetMenu(menuName = "Lulu/Tuning")]
    public class Tuning : ScriptableObject
    {
        static Tuning cached;
        public static Tuning I
        {
            get
            {
                if (cached == null) cached = Resources.Load<Tuning>("Tuning");
                if (cached == null) cached = CreateInstance<Tuning>();
                return cached;
            }
        }

        /// <summary>For tests: use this instance instead of the asset. Null goes back to the asset.</summary>
        public static void Override(Tuning t) { cached = t; }

        // ------------------------------------------------------------------ 0.3
        [Header("0.3 Camera (C01, to test)")]
        [Tooltip("Metres behind Lulu.")] public float camDistance = 2.4f;
        [Tooltip("Height of the point the camera orbits, above his feet. With the pitch below the camera ends up about 1.5 m high.")] public float camPivotHeight = 1.15f;
        [Tooltip("Metres to the right (over the shoulder).")] public float camShoulder = 0.4f;
        [Tooltip("Degrees looking down.")] public float camPitch = 8f;
        public float camFov = 55f;
        [Tooltip("Seconds to push in on the hands when calibrating.")] public float focusBlendIn = 0.45f;
        [Tooltip("Seconds to return after letting go (narrative: within 0.5 s).")] public float focusBlendOut = 0.5f;
        [Tooltip("World sound while calibrating: 0.3 = pressed down by 70% (C06).")] [Range(0, 1)] public float worldDuck = 0.3f;

        [Header("0.3 Movement (C03)")]
        public float walkSpeed = 1.6f;
        public float jogSpeed = 3.8f;

        [Header("0.3 Guidance (C09)")]
        [Tooltip("The orange firefly waits this far ahead (chapter 1).")] public float orangeGuideAhead = 4f;
        [Tooltip("The dog runs this far ahead, then looks back.")] public float dogGuideAhead = 6f;

        // ------------------------------------------------------------------ 0.4
        [Header("0.4 Calibration: shared (C07, C08)")]
        [Tooltip("A sound glows and can be held within this distance.")] public float glowRadius = 3f;
        [Tooltip("A moving sound slips away when Lulu falls this far behind.")] public float slipRadius = 3f;
        [Tooltip("The orange that cannot be calibrated ends by itself after this long.")] public float impossibleSeconds = 8f;
        [Tooltip("Joining (chapter 3) completes after this long of following.")] public float joinSeconds = 4.5f;
        [Tooltip("The wind: he lets go by himself after this long.")] public float windAutoRelease = 10f;

        [Header("0.4 Calibration: F + A, the chosen method (DECISIONS 2026-11-11)")]
        [Tooltip("The sound's rhythm counts as on the beat within this relative error.")] public float alignTolerance = 0.08f;
        [Tooltip("Closing faster than this many times the safe speed squeezes the sound.")] public float squeezeSpeedFactor = 1.8f;
        [Tooltip("Seconds of squeezing (too fast, or forcing the hands shut while off the beat) before it slips out through the fingers.")] public float squeezeSeconds = 0.45f;
        [Tooltip("How far an off-beat sound keeps the hands apart (gap 0..1 at full error).")] public float swellGap = 0.75f;
        [Tooltip("Mouse left/right: change in rhythm per unit of mouse.")] public float tuneGain = 0.006f;
        [Tooltip("The fastest safe hand speed, in mouse units per second (1 unit = 10 px at sensitivity 1). A sound's closeSeconds is how long closing takes at this speed.")] public float safeCloseSpeed = 20f;
        [Tooltip("The wind scatters when the hands are this far closed.")] public float windScatterGap = 0.22f;

        [Header("0.4 Calibration: the lab's other methods (C07)")]
        [Tooltip("A and H: seconds off the standard in total before the ring breaks.")] public float pulseFailOff = 6f;
        [Tooltip("C: seconds off the line before it snaps.")] public float traceFailOff = 1.5f;

        [Serializable]
        public class Difficulty
        {
            public SoundKind kind;
            [Tooltip("Seconds to stay on the beat with the hands closed.")] public float holdSeconds = 2f;
            [Tooltip("F + A: the fastest safe closing takes this long.")] public float closeSeconds = 3f;
            [Tooltip("How much the sound wanders on its own (0..1).")] [Range(0, 1)] public float roughness = 0.3f;
            [Tooltip("C only: length of the waveform.")] [Range(0.2f, 1f)] public float waveLength = 0.5f;
            [Tooltip("What the 0.4 table says this should take, for the bench.")] public float targetSeconds = 5f;
        }

        [Header("0.4 Difficulty table (C05, to test)")]
        public List<Difficulty> difficulty = new List<Difficulty>
        {
            new Difficulty { kind = SoundKind.Hum,          holdSeconds = 1.5f, closeSeconds = 0.9f, roughness = 0.15f, waveLength = 0.4f,  targetSeconds = 5f },
            new Difficulty { kind = SoundKind.Tumbleweed,   holdSeconds = 2f,   closeSeconds = 1.6f, roughness = 0.35f, waveLength = 0.45f, targetSeconds = 8f },
            new Difficulty { kind = SoundKind.Pages,        holdSeconds = 3f,   closeSeconds = 3.6f, roughness = 0.45f, waveLength = 0.6f,  targetSeconds = 15f },
            new Difficulty { kind = SoundKind.Footsteps,    holdSeconds = 3f,   closeSeconds = 3.6f, roughness = 0.4f,  waveLength = 0.6f,  targetSeconds = 15f },
            new Difficulty { kind = SoundKind.Conversation, holdSeconds = 3f,   closeSeconds = 3.2f, roughness = 0.5f,  waveLength = 0.7f,  targetSeconds = 30f },
            new Difficulty { kind = SoundKind.Wind,         holdSeconds = 1.5f, closeSeconds = 2f,   roughness = 0.1f,  waveLength = 0.4f,  targetSeconds = 10f },
        };
        [Tooltip("Optional sounds and anything not in the table: about 5–10 s.")]
        public Difficulty optionalDifficulty = new Difficulty { kind = SoundKind.None, holdSeconds = 2f, closeSeconds = 1.4f, roughness = 0.3f, waveLength = 0.4f, targetSeconds = 7.5f };

        public Difficulty For(SoundKind k)
        {
            foreach (var d in difficulty) if (d.kind == k) return d;
            return optionalDifficulty;
        }

        // ------------------------------------------------------------------ 0.5
        [Header("0.5 Firefly queue (D01, D03, D06, to test)")]
        [Tooltip("Columns at the very start: 4, 6 or 8.")] public int startColumns = 4;
        public float queueStartBack = 0.8f;
        public float queueStartUp = 1.6f;
        public float queueSpread = 1.2f;
        public float queueStepBack = 0.38f;
        public float queueStepUp = 0.16f;
        public float blinkHz = 1f;
        [Tooltip("Fireflies closer to the camera than this fade out.")] public float nearFade = 0.6f;
        [Tooltip("At most this many individual fireflies on screen; the rest is the cloud.")] public int maxEntities = 500;
        [Tooltip("Two orange fireflies closer than this blink long-short to each other.")] public float orangeTalkDistance = 0.5f;

        // ------------------------------------------------------------------ switches still open
        [Header("G01 · the \"error\" (provisional in DECISIONS)")]
        [Tooltip("Off = a harsh system beep. On = nothing at all.")] public bool errorSilent;

        [Header("K04 · Lulu darkening (DECISIONS: all three on until Roma has seen them)")]
        public bool darkenShell = true;
        public bool darkenSaturation = true;
        public bool darkenSteps = true;
        [Tooltip("Walking speed at the end of chapter 4.")] [Range(0.3f, 1f)] public float hallSlowTo = 0.6f;
        [Tooltip("How grey the shell is at the end of chapter 4 (1 = fully grey, reached on the stair).")] [Range(0, 1)] public float hallGrey = 0.6f;
        [Tooltip("Saturation at the end of chapter 4 (0 = unchanged, -1 = grey).")] [Range(-1, 0)] public float hallDesaturate = -0.55f;

        // ------------------------------------------------------------------ chapters
        [Header("Chapter 1")]
        [Tooltip("Seconds after the first calibration before the orange appears.")] public float orangeAppearsAfter = 2f;
        [Tooltip("If he does not hold it, it comes to him after this long.")] public float orangeComesAfter = 6f;
        public float tumbleweedSpeed = 3f;
        [Tooltip("Ground turns green within this radius of his feet (H05).")] public float greenRadius = 2f;
        [Tooltip("One piano note every this many steps.")] public int pianoEverySteps = 5;

        [Header("Chapter 2")]
        public float librarianSpeed = 1f;
        public float librarianPause = 2f;
        [Tooltip("He reaches by himself after this long (I04).")] public float reachAfter = 5f;
        public float libraryMemorySeconds = 45f;

        [Header("Chapter 3")]
        public float rowSpeed = 2.4f;
        public float rowBonusPerSound = 0.3f;
        public float rideSpeed = 5.5f;
        public float rushSpeed = 9f;
        [Tooltip("(Out of the flow since 2026-11-25, J11: there is no ride; joined sounds only add rowing speed.) Sounds joined before the ribbon formed.")] public int soundsForRibbon = 6;
        [Tooltip("Looking down at the water this long starts the reflection memory (J04).")] public float lookDownSeconds = 1.5f;
        [Tooltip("He reaches for the reflection by himself after this long.")] public float reflectionReachAfter = 8f;

        [Header("Chapter 4 · the gorge (Q01–Q05, 2026-11-25; Chapter4Gorge)")]
        [Tooltip("J11/Q01: how fast the still water carries the boat on when nobody rows (m/s). 0 = it only moves while W is held.")] public float gorgeDrift = 0.6f;
        [Tooltip("Q01: seconds the boat takes to slow from its speed to a stop as its bottom drags on the sand.")] public float gorgeGroundSlowSeconds = 3.5f;
        [Tooltip("Q01: the lean it is left with, degrees: x = roll (to one side), y = pitch (negative = the bow rides up on the sand).")] public Vector2 gorgeGroundTilt = new Vector2(4f, -2.5f);
        [Tooltip("Q01: seconds the lean takes.")] public float gorgeGroundTiltSeconds = 1.4f;
        [Tooltip("Q01→Q02: seconds the grounded boat sits still before she gets out.")] public float gorgeSettleSeconds = 1.2f;
        [Tooltip("Q02: her walking speed getting out (m/s); with the distance below it is the 2–3 s the narrative gives.")] public float gorgeStepOffSpeed = 0.8f;
        [Tooltip("Q02: where she steps to, from the boat: x = metres to the boat's right, y = metres ahead.")] public Vector2 gorgeStepOffTo = new Vector2(1.5f, 0.6f);
        [Tooltip("Q02: if she has not arrived after this long (s), the walk is given back anyway.")] public float gorgeStepOffTimeout = 4f;
        [Tooltip("Q05: within this many metres of the end of the walk she is at the gorge mouth.")] public float gorgeMouthRadius = 3f;
        [Tooltip("TEMP (no gorge scene yet): how far under the water's top the invisible walking floor lies (ankle deep).")] public float gorgeTempFloorDepth = 0.12f;
        [Tooltip("-chapter 4: the boat is put on the river at this z (just past the end of the rowing stretch, 970).")] public float gorgeJumpInZ = 972f;

        [Header("Chapters 3–4 · the boat's knocks (2026-11-25; BoatContact, Boat, Chapter4Gorge.ScanWater)")]
        [Tooltip("Slower than this into a bank or a rock (m/s, the part of its motion going into it) and it only slides along, no knock.")] public float boatBumpMinNormalSpeed = 0.35f;
        [Tooltip("Coming in this fast (m/s, into it) is a knock of full strength (1); slower knocks are weaker in proportion.")] public float boatBumpFullNormalSpeed = 1.6f;
        [Tooltip("At least this long (s) between two knocks.")] public float boatBumpMinInterval = 0.9f;
        [Tooltip("It must have been clear of every bank and rock this long (s) before touching again counts as a knock (no knocking while it scrapes along).")] public float boatBumpRearm = 0.25f;
        [Tooltip("Share of its way a full-strength knock takes (0..1; never all of it).")] [Range(0, 0.9f)] public float boatBumpSpeedLoss = 0.5f;
        [Tooltip("The push into the water a full knock gives (m/s); fades by boatBumpKnockDamp.")] public float boatBumpKnockSpeed = 1.1f;
        [Tooltip("How fast the push fades (1/s): 1.8 = most of it gone in a second (about 0.6 m carried at full strength).")] public float boatBumpKnockDamp = 1.8f;
        [Tooltip("After a knock, for this long (s) it does not go on into what it hit (so it does come away while its bow turns).")] public float boatBumpDeflectSeconds = 0.7f;
        [Tooltip("Degrees the bow turns away from what it hit, at full strength (added over a moment).")] public float boatBumpYaw = 12f;
        [Tooltip("How fast that turn is made (1/s).")] public float boatBumpYawDamp = 3f;
        [Tooltip("Pressing along a bank or a rock: share of its way lost per second (1/s).")] public float boatScrapeDrag = 0.5f;
        [Tooltip("Against a rock: the share of the speed going into it that is turned into sliding round it (0..1).")] public float boatRockSlide = 0.8f;
        [Tooltip("Against a rock: how hard the bow is steered along it (degrees/s per degree off).")] public float boatRockSteer = 1.2f;
        [Tooltip("...and no faster than this (degrees/s).")] public float boatRockSteerMax = 35f;
        [Tooltip("The boat's roll at a full knock (degrees, towards the side it touched).")] public float boatRollAmp = 4f;
        [Tooltip("The boat's pitch at a full head-on knock (degrees, the bow riding up).")] public float boatPitchAmp = 1.8f;
        [Tooltip("How fast the boat rocks back and forth after a knock (Hz).")] public float boatRockFreq = 0.85f;
        [Tooltip("Damping of the rocking (ratio; 0.15 = it swings two or three times and settles).")] [Range(0.02f, 1f)] public float boatRockDamping = 0.15f;
        [Tooltip("Lulu chases the boat's rocking this much (1 = as far; more = she sways further than the boat, a child's slack body).")] public float luluBumpGain = 1.25f;
        [Tooltip("How fast she catches up (Hz; slower than the boat = she is late).")] public float luluBumpFreq = 0.6f;
        [Tooltip("Damping of her sway (ratio).")] [Range(0.05f, 1f)] public float luluBumpDamping = 0.35f;
        [Tooltip("Her lurch forward at a full head-on knock (degrees).")] public float luluBumpLurch = 2.5f;
        [Tooltip("Her lean against the boat never goes past this (degrees): the oars run through her fists, keep it small.")] public float luluBumpMaxLean = 3.5f;
        [Tooltip("The leaf as two circles, bow and stern: radius (m; the leaf is about 1.3 m wide).")] public float boatHullRadius = 0.62f;
        [Tooltip("...each this far ahead of / behind the boat's middle (m).")] public float boatHullOffset = 0.45f;
        [Tooltip("No knocks within this many metres of the end of its lane (the gorge's sandbar, Q01: the grounding is not interrupted).")] public float boatBumpEndGuard = 12f;
        [Tooltip("Pressed against something, being rowed on, and getting on slower than this along the lane (m/s)...")] public float boatPinnedProgress = 0.15f;
        [Tooltip("...for this long (s): it is eased towards the middle of the lane, through anything (nobody is ever stuck).")] public float boatPinnedSeconds = 2.5f;
        [Tooltip("How long that easing lasts (s).")] public float boatRescueSeconds = 1.5f;
        [Tooltip("And how fast (m/s).")] public float boatRescueSpeed = 1f;
        [Tooltip("Loudness of Resources/Audio/boat_bump at a full knock (weaker knocks quieter; no clip = silent).")] [Range(0, 1)] public float boatBumpVolume = 0.7f;
        [Tooltip("J01 (Roma 2026-11-25: the oars must touch the water). While she rows, the blade's tip is pressed down by up to this much (m) in the low part of the stroke (Lulu_Row carries it 4 cm over the water at its lowest). 0 = as animated.")] public float oarDipExtra = 0.11f;
        [Tooltip("The press comes in as the animated tip's height over the water falls from y to x (m): full at x, none at y.")] public Vector2 oarDipFrom = new Vector2(0.03f, 0.2f);
        [Tooltip("The gorge's real water's edge (Chapter4Gorge.ScanWater): the ground counts as shore where it is less than this under the water's top (m; the leaf's bottom is about 0.2 under).")] public float boatShoreDraft = 0.12f;
        [Tooltip("The gorge's lane is never narrowed below this half width (m) by the scan.")] public float boatShoreMinHalf = 1.6f;
        [Tooltip("Rocks in the gorge's water smaller than this radius (m) are ignored (pebbles).")] public float boatRockMinRadius = 0.15f;
        [Tooltip("A rock's circle: this share of its bounds' half width at the leaf's height (its bounds are a box round a round stone).")] public float boatRockRadiusScale = 0.85f;
        [Tooltip("The river's lotus stems (soft): a knock on one is this share of a rock's (way lost, push, turn, rocking; also how much brushing one slows and steers it). 0 = they are passed through.")] [Range(0, 1)] public float boatStemStrength = 0.25f;
        [Tooltip("...and this share of the moment of not going on into it (boatBumpDeflectSeconds).")] [Range(0, 1)] public float boatStemDeflect = 0.3f;
        [Tooltip("How firmly a stem holds the leaf off (0..1 of the overlap pushed out per pass, two passes a frame): below 1 it gives a few centimetres when pressed, so a dense stand is pushed through instead of jamming the boat.")] [Range(0.05f, 1f)] public float boatStemFirmness = 0.5f;
        [Tooltip("A stem's circle: half its width plus this (m).")] public float boatStemRadiusMargin = 0.08f;
        [Tooltip("At least this long (s) between two stem knocks (a dense stand is brushed through, not rattled).")] public float boatStemMinInterval = 0.7f;
        [Tooltip("The stems are read from RiverLife this often (s), this many metres behind and ahead of the boat.")] public Vector2 boatStemRefresh = new Vector2(3f, 40f);

        [Header("The camera's feel (Roma 2026-12-01: smoother, a little viscous, no shake, no flicker; CamFeel.cs)")]
        public CamFeel camFeel = new CamFeel();

        [Header("The lights of the sounds and of the fireflies (Roma 2026-12-01: volume, motion, a slight flicker; SoundLightFx.cs)")]
        public SoundLightFx soundLight = new SoundLightFx();

        [Header("Sound Garden · words on screen (Roma 2026-12-01)")]
        [Tooltip("The element's name on screen while a sound is listened to and tapped back (\"Tutorial\", \"Wind\" ...). Off: no words (Roma 2026-12-01). On puts them back exactly as they were; nothing else reads this. For one run without a build: Lulu.exe -sound-names.")]
        public bool showSoundNames = false;

        [Header("Sound Garden · the fluid groove (PAINTERLY_RECIPE §11; live: -groovefx json, GrooveFx)")]
        public GrooveFx groove = new GrooveFx();

        [Header("Chapter 4 (old: the concert hall, out of the flow)")]
        [Tooltip("Seconds over which every white column is taken (K03).")] public float absorbSeconds = 120f;
        [Tooltip("A caught firefly struggles this long (min, max).")] public Vector2 catchSeconds = new Vector2(2f, 3f);

        [Header("Chapter 5")]
        [Tooltip("Beats per minute on the stair: 50 = about 1.2 s a step (L01).")] public float stairBpm = 50f;
        public int stairSteps = 100;
        [Tooltip("From this step W stops working by degrees (L04).")] public int stairFailFrom = 90;
        public int dogStopsAtStep = 40;
        public int stringsGoAtStep = 25, boxHighsGoAtStep = 50, creakGoesAtStep = 70, stepsGoAtStep = 85;
        [Tooltip("Seconds between silencing ripples at the bottom and near the top (L03).")] public Vector2 rippleInterval = new Vector2(8f, 2.5f);
        [Tooltip("In the dark, nothing responds for this long (L05).")] public float darkIgnoreSeconds = 6f;
        [Tooltip("After this long in the dark his fingertip glows faintly.")] public float darkHintSeconds = 40f;
        [Tooltip("The lift to the summit takes this long (L08).")] public float liftSeconds = 20f;
        [Tooltip("Chapter 5: how long the wide shot of the summit holds before the camera returns to his shoulder.")] public float summitWideSeconds = 7f;
        [Tooltip("How far the river's surface falls when it meets the disc (J06). 1.55 empties it to the bed.")] public float riverDrop = 0.18f;
        [Tooltip("Chapter 4: the wide arrival camera over the pond lets go after this long if he has not walked out onto the disc.")] public float arrivalHoldSeconds = 22f;
        [Tooltip("She takes this long to form out of the firefly's light (the narrative gives the meeting about a minute).")] public float herAppearSeconds = 12f;
        [Tooltip("The pause after each thing she does: after the taps, after the smile.")] public float herBeatSeconds = 3f;
        [Tooltip("From the echo to the moment he is lifted: the lights gather, the river climbs (the narrative gives the rise about a minute with the lift).")] public float riseBuildSeconds = 24f;
    }
}
