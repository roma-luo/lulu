using System;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Every number of the Sound Garden's fluid motion (PAINTERLY_RECIPE §11, DECISIONS_LOG 85), in Tuning.groove. Live:
    /// launch with -groovefx "C:/abs/file.json" (JsonUtility, read again whenever the file changes, once a second) and
    /// -groovefx-dump "C:/abs/out.json" writes these defaults. Tools/groovefx/groovefx_default.json is a copy of them,
    /// groovefx_legacy.json the same with general.fluid 0 (Eva's first version, to compare).
    /// Units: a cycle is one full back-and-forth; "beats" are the music's beats (s2 56.82 BPM: 1.056 s); distances in metres.
    /// Defaults are small and slow on purpose: easier to turn up than to calm down.
    /// </summary>
    [Serializable]
    public class GrooveFx
    {
        public General general = new General();
        public WakeFx wake = new WakeFx();
        public Plants plants = new Plants();
        public Leaves leaves = new Leaves();
        public Water water = new Water();
        public Fish fish = new Fish();
        public Creature creature = new Creature();
        public Meadow meadow = new Meadow();
        public Sand sand = new Sand();
        public Night night = new Night();
        public Shots shots = new Shots();

        [Serializable]
        public class General
        {
            [Tooltip("1 = the fluid motion, 0 = Eva's first version (BeatSway's rigid sway and pulse, _LuluGroove): the switch for before / after")]
            public float fluid = 1f;
            [Tooltip("Beats for one slow breath (the default period of everything that breathes; each kind can have its own)")]
            public float beatsPerBreath = 8f;
            [Tooltip("Share of a breath spent breathing in (0.05..0.95; under 0.5 = in faster than out)")]
            public float inhale = 0.375f;
            [Tooltip("Cycles the whole breath is late on the beat (its top comes a little after the beat: it answers the music)")]
            public float peakLag = 0.03f;
            [Tooltip("Before a scene's sounds are collected, this share of the world's own wind is held back (Eva's 屏息; 0 = none)")]
            public float hold = 0.85f;
            [Tooltip("How much of the wind / old breathing gives way as a thing wakes (1 = all of it: the groove replaces it)")]
            public float windYield = 1f;
            [Tooltip("Share of the motion's size that follows the music's loudness (0 = none, 0.25 = loud passages up to 25% bigger, quiet ones smaller)")]
            public float envShare = 0.25f;
            [Tooltip("Loudness envelope rise time (s)")] public float envAttack = 0.12f;
            [Tooltip("Loudness envelope fall time (s; at least 10x the rise)")] public float envRelease = 1.6f;
            [Tooltip("RMS of the scene's music layers x this = the envelope (0..1); tune so ordinary passages sit near 0.5")]
            public float envGain = 4f;
            [Tooltip("The travelling waves over the ground: their direction (degrees from world +z towards +x)")]
            public float fieldDirDeg = 35f;
            [Tooltip("...their wavelength (m): neighbours a wavelength apart breathe together")]
            public float fieldWavelength = 18f;
            [Tooltip("...how much of a cycle they shift over one wavelength (0 = everything in unison, 1 = one whole cycle)")]
            public float fieldShare = 0.6f;
            [Tooltip("Seconds a scene's motion takes to fade in / out as Lulu comes to / leaves it")]
            public float sceneFade = 4f;
            [Tooltip("-groove-collect-all: seconds after the chapter's sounds are placed before the first is collected")]
            public float collectAllDelay = 8f;
            [Tooltip("-groove-collect-all: seconds between collecting one and the next")]
            public float collectAllGap = 30f;
            [Tooltip("Test only: 1 = the s3 sand's surfaces show what reaches them (magenta: the sand bands; green: how awake the sand wind is; cyan: the footstep rings). 0 = off")]
            public float debug = 0f;
        }

        [Serializable]
        public class WakeFx
        {
            [Tooltip("The front's fast first stretch: metres it covers ...")] public float fastDist = 60f;
            [Tooltip("... in this many seconds (slowing down as it goes)")] public float fastSeconds = 12f;
            [Tooltip("After that it goes on at this speed (m/s) ...")] public float slowSpeed = 3f;
            [Tooltip("... until it reaches this far (m)")] public float reachMax = 600f;
            [Tooltip("The front's soft band (m): a thing is fully awake this far behind the front")] public float band = 6f;
            [Tooltip("Crest: extra strength in the band (the motion x (1 + crest x the kind's crestGain))")] public float crest = 1f;
            [Tooltip("The crest fades as the front goes far: 1/e at this radius (m)")] public float crestReach = 70f;
            [Tooltip("Bars the element's wake level takes to come up (as its music layer fades in)")] public float levelBars = 1f;
        }

        [Serializable]
        public class Plants
        {
            [Tooltip("Scene this group answers in")] public string scene = "s2";
            [Tooltip("Slot (0..2 = the scene's elements in RhythmBook order; s2: 0 fish, 1 waves, 2 frog)")] public int slot = 2;
            [Tooltip("Beats for one breath of the flowers")] public float beatsPerCycle = 8f;
            [Tooltip("Petals: opening and closing, share of the head's radius at the tips")] public float petal = 0.14f;
            [Tooltip("Petals: lag from base to tip (cycles)")] public float petalLag = 0.4f;
            [Tooltip("Flower and bud stems: degrees they lean with the breath (C#, RiverLife)")] public float stemDeg = 3.5f;
            [Tooltip("Stems: lag of the stem's foot relative to the field (cycles; 0 = none)")] public float stemLag = 0.1f;
            [Tooltip("Heads: how much later than their stem they follow (cycles)")] public float headLag = 0.15f;
            [Tooltip("Heads: their own nod, x the stem's lean")] public float headNod = 0.8f;
        }

        [Serializable]
        public class Leaves
        {
            [Tooltip("Scene this group answers in")] public string scene = "s2";
            [Tooltip("Slot (s2: 1 = the lapping water)")] public int slot = 1;
            [Tooltip("Beats for one breath of the leaves")] public float beatsPerCycle = 8f;
            [Tooltip("Navel-to-rim wave: the rim rises and falls this share of the leaf's radius")] public float radial = 0.10f;
            [Tooltip("Lag from the navel to the rim (cycles): the wave runs outwards")] public float radialLag = 0.35f;
            [Tooltip("The two-lobe wave going round the rim (share of the radius)")] public float rim = 0.05f;
            [Tooltip("Beats for the two lobes to go once round")] public float rimTurnBeats = 32f;
            [Tooltip("The whole leaf tilts this much (degrees)")] public float tiltDeg = 0.9f;
            [Tooltip("Pads lying on the water (_Sway 0): only a rim wave this big (m)")] public float padRim = 0.012f;
            [Tooltip("The wake's crest: motion x (1 + crest x this)")] public float crestGain = 1f;
            [Tooltip("The wake's crest: colour lifted by this share (0 = none)")] public float crestBright = 0.06f;
        }

        [Serializable]
        public class Water
        {
            [Tooltip("Scene this group answers in")] public string scene = "s2";
            [Tooltip("Slot (s2: 1 = the lapping water)")] public int slot = 1;
            [Tooltip("Beats for one swell (4 = a bar)")] public float beatsPerCycle = 4f;
            [Tooltip("Swell wavelength (m), rings going out from where it was collected")] public float wavelength = 7f;
            [Tooltip("How far the swell tilts the surface's normal")] public float normal = 0.5f;
            [Tooltip("Crests lighter, troughs deeper by this share")] public float bright = 0.06f;
            [Tooltip("The wake's ring on the water: brightness (pale water colour x this x crest)")] public float ring = 0.14f;
            [Tooltip("The swell pushes the reflection this many px (1080 rows) per unit slope")] public float reflPush = 5f;
        }

        [Serializable]
        public class Fish
        {
            [Tooltip("Scene this group answers in")] public string scene = "s2";
            [Tooltip("Slot (s2: 0 = the leaping fish)")] public int slot = 0;
            [Tooltip("Beats for one tail stroke once woken (0.5 = two a beat)")] public float beatsPerTail = 0.5f;
            [Tooltip("Lag of the tail's wave from nose to tail (cycles)")] public float spineLag = 0.6f;
            [Tooltip("Tail sway woken, x the old sway")] public float tailAwake = 1f;
            [Tooltip("Before waking, this share of the old sway (a little stiller)")] public float quietBefore = 0.8f;
            [Tooltip("Spread of the stroke between fish (cycles per metre)")] public float spread = 0.15f;
            [Tooltip("Swimming: one push a beat then a glide; share of a beat the fish runs ahead / behind (0 = steady)")] public float surge = 0.25f;
            [Tooltip("Beats per push of the swimming")] public float beatsPerSurge = 2f;
            [Tooltip("The stream's other leaping fish come back once the fish is collected (1 = yes)")] public float leapersOn = 1f;
            [Tooltip("... and leap on a bar line, in turns, one every this many bars")] public int leapEveryBars = 3;
        }

        [Serializable]
        public class Creature
        {
            [Tooltip("Scene this group answers in")] public string scene = "s2";
            [Tooltip("Slot (s2: 2 = the frog)")] public int slot = 2;
            [Tooltip("Beats for one breath of the frog's body")] public float beatsPerCycle = 4f;
            [Tooltip("Body: squash and stretch, keeping its volume (0.04 = 4%)")] public float squash = 0.04f;
            [Tooltip("Before it is collected, this share of the breath (it stays something to find)")] public float before = 0.35f;
            [Tooltip("Head: lean (degrees) following the body, late by headLag")] public float headDeg = 3f;
            [Tooltip("Head: lag behind the body (cycles)")] public float headLag = 0.12f;
            [Tooltip("Throat sac: its size at the top of a puff (x its rest)")] public float throat = 2.2f;
            [Tooltip("BeatSway (fluid): how far the secondary, lagged turn is (x the main)")] public float secondary = 0.35f;
            [Tooltip("BeatSway (fluid): its lag (cycles)")] public float secondaryLag = 0.12f;
        }

        /// <summary>花海山 (s1, chapter 1): the meadow's grass and flowers (AlpinePlant.hlsl ALWind, AlpinePetal), the gusts
        /// walking over the sea of flowers, the geese's shadows (Alpine.hlsl ALCloudShadow). Every amount 0 = that part off.</summary>
        [Serializable]
        public class Meadow
        {
            [Tooltip("Scene this group answers in")] public string scene = "s1";
            [Tooltip("Slot of the grass (s1: 0 = s1_grass): the grass and flower stems' breathing bend")] public int grassSlot = 0;
            [Tooltip("Slot of the wind (s1: 1 = s1_wind): the petals opening and closing, the gusts")] public int windSlot = 1;
            [Tooltip("Slot of the geese (s1: 2 = s1_geese): the shadows")] public int geeseSlot = 2;
            [Tooltip("Grass: beats for one breath of the bend")] public float beatsPerCycle = 8f;
            [Tooltip("Grass: the bend at bendHeight (m), along the travelling waves' direction; length kept (the tip drops as it bends)")] public float bend = 0.05f;
            [Tooltip("Grass: the height the bend is measured at (m); higher parts bend as much (h/this)^2, capped at 1")] public float bendHeight = 0.7f;
            [Tooltip("Grass: lag from root to tip (cycles): a follow-through, not a rigid swing")] public float bendLag = 0.3f;
            [Tooltip("Grass: the tips' own smaller, quicker detail, across the bend (m at bendHeight; grows as h^3)")] public float tip = 0.012f;
            [Tooltip("Grass: beats for one cycle of that detail")] public float tipBeats = 2f;
            [Tooltip("Grass: the wake's crest doubles the bend by this (motion x (1 + crest x this))")] public float crestGain = 1f;
            [Tooltip("Grass and flowers: colour lifted by this share while the wake's crest passes (0 = none)")] public float crestBright = 0.04f;
            [Tooltip("Petals: beats for one opening and closing")] public float petalBeats = 8f;
            [Tooltip("Petals: how far a petal tip rises (share of its distance from the head's centre; the petal keeps its length: it turns, the tip comes in)")] public float petal = 0.22f;
            [Tooltip("Petals: lag from the head's centre to the tip (cycles)")] public float petalLag = 0.35f;
            [Tooltip("Petals: the head's radius (m, the flower's own units) the lag is measured over")] public float petalReach = 0.1f;
            [Tooltip("Gusts: direction they walk (degrees from world +z towards +x; 70 = Wind.Direction)")] public float gustDirDeg = 70f;
            [Tooltip("Gusts: metres between one band and the next")] public float gustSpacing = 70f;
            [Tooltip("Gusts: beats for a band to walk one spacing (speed = spacing / (this x beat))")] public float gustBeats = 16f;
            [Tooltip("Gusts: narrowness of a band (power on a cosine; 1 = half the spacing wide, 6 = about a fifth)")] public float gustSharp = 4f;
            [Tooltip("Gusts: in a band the bend is x (1 + this)")] public float gustAmp = 1f;
            [Tooltip("Gusts: in a band everything leans this far along the gust (m at bendHeight)")] public float gustPush = 0.04f;
            [Tooltip("Gusts: the band's faint light (colour x (1 + this); a colour mass, no grains)")] public float gustBright = 0.08f;
            [Tooltip("Geese: 1 = their shadows, 0 = none")] public float geese = 1f;
            [Tooltip("Geese: how many (a V: the leader, then pairs)")] public int geeseCount = 7;
            [Tooltip("Geese: a shadow's wingspan (m)")] public float geeseSpan = 3.4f;
            [Tooltip("Geese: a shadow's length nose to tail (m)")] public float geeseLength = 2.4f;
            [Tooltip("Geese: metres between one goose and the next along an arm")] public float geeseSpacing = 4f;
            [Tooltip("Geese: half the V's angle (degrees from the heading)")] public float geeseAngleDeg = 35f;
            [Tooltip("Geese: soft edge (share of the shadow's radius)")] public float geeseSoft = 0.75f;
            [Tooltip("Geese: how dark (share of the sun taken away; tinted as the cloud shadows)")] public float geeseDepth = 0.8f;
            [Tooltip("Geese: ground speed (m/s)")] public float geeseSpeed = 11f;
            [Tooltip("Geese: heading, degrees from the camera's view (0 = straight away, 90 = left to right across the picture)")] public float geeseHeadingDeg = 70f;
            [Tooltip("Geese: a pass leaves on a bar line every this many bars (the first on the wake's own bar line)")] public int geeseEveryBars = 3;
            [Tooltip("Geese: metres the path passes to the side of Lulu")] public float geeseOffset = 4f;
            [Tooltip("Geese: the path's length (m), centred on Lulu")] public float geesePath = 110f;
            [Tooltip("Geese: wing beats: the span breathes by this share")] public float geeseFlap = 0.08f;
            [Tooltip("Geese: beats per wing beat")] public float geeseFlapBeats = 1f;
            [Tooltip("Geese: under a shadow the grass and flowers tremble this much more (m at bendHeight)")] public float geeseFlutter = 0.006f;
            [Tooltip("Geese: a shadow also takes this share of the whole colour, not only the sun (the meadow is mostly self-lit, so the sun alone barely shows it); 0 = the sun only")] public float geeseAmbient = 0.5f;
        }

        /// <summary>岩壁日落 (s3, the gorge): the sand bands on the floor (LuluGorgeGround), the grass (LuluGorgeBlade) and the bushes,
        /// reeds, trees (LuluGorgeProp), the tumbleweeds (GrooveTumble), the rings of the footsteps. Every amount 0 = that part off.</summary>
        [Serializable]
        public class Sand
        {
            [Tooltip("Scene this group answers in")] public string scene = "s3";
            [Tooltip("Slot of the sand wind (s3: 0): sand bands, grass, bushes")] public int windSlot = 0;
            [Tooltip("Slot of the tumbleweed (s3: 1)")] public int tumbleSlot = 1;
            [Tooltip("Slot of the footsteps (s3: 2)")] public int stepsSlot = 2;
            [Tooltip("The wind's direction (degrees from world +z towards +x; 0 = up the gorge)")] public float windDirDeg = 0f;
            [Tooltip("Beats for one breath (grass, bushes, the bands' rise and fall)")] public float beatsPerCycle = 8f;
            [Tooltip("Sand bands: how far the sand in a band goes over to bandColour (lit as a face looking up), 0..1; a colour mass that reads at dusk and at night too")] public float bands = 1.0f;
            [Tooltip("Sand bands: their length along the wind (m)")] public float bandLength = 30f;
            [Tooltip("Sand bands: their width across it (m)")] public float bandWidth = 5f;
            [Tooltip("Sand bands: metres they slide along the wind per beat")] public float bandMetresPerBeat = 1.6f;
            [Tooltip("Sand bands: share of the floor that is not in a band (0.5 = half; higher = fewer, thinner)")] public float bandCover = 0.55f;
            [Tooltip("Sand bands: their soft edge (in the noise's 0..1)")] public float bandSoft = 0.18f;
            [Tooltip("Sand bands: how much they rise and fall with the breath (0 = steady, 1 = gone at the out-breath)")] public float bandBreath = 0.4f;
            [Tooltip("Sand bands and footstep rings: their pale sand colour (linear), lit by the sun and the sky on a face looking up")] public Color bandColour = new Color(0.80f, 0.68f, 0.50f);
            [Tooltip("Sand bands and rings: the least they lift the ground under them, x (1 + this) (under the moon the sand is already as pale as bandColour)")] public float bandLift = 1.6f;
            [Tooltip("Grass: the bend at bendHeight (m)")] public float grassBend = 0.12f;
            [Tooltip("Grass: the height the bend is measured at (m)")] public float bendHeight = 0.6f;
            [Tooltip("Grass, bushes: lag from root to tip (cycles)")] public float bendLag = 0.3f;
            [Tooltip("How much of the grass's old wind gives way as it wakes (1 = all)")] public float windYield = 1f;
            [Tooltip("Bushes, reeds, trees: the bend at propHeight (m; growing as (h / propHeight)^propPower, capped there: the foot does not move)")] public float propBend = 0.22f;
            [Tooltip("Bushes, reeds, trees: the height (m) the bend is measured at")] public float propHeight = 0.8f;
            [Tooltip("Bushes, reeds, trees: how the bend grows with height (h^this: 2.5 = the trunk nearly still)")] public float propPower = 2f;
            [Tooltip("The wake's crest: motion x (1 + crest x this)")] public float crestGain = 1f;
            [Tooltip("Tumbleweeds: 1 = placed (prop_tumbleweed, along the walk round the tumbleweed's sound), 0 = none")] public float tumbleweeds = 1f;
            [Tooltip("Tumbleweeds: metres one rolls in a bar")] public float rollMetres = 2.2f;
            [Tooltip("Tumbleweeds: share of the bar the roll and its little hop take (it lands, settles, waits for the next bar)")] public float rollShare = 0.55f;
            [Tooltip("Tumbleweeds: the hop's height (m)")] public float hop = 0.14f;
            [Tooltip("Tumbleweeds: landing, squashed by this share (keeping its volume), then back")] public float squash = 0.1f;
            [Tooltip("Tumbleweeds: bars it rolls on before drifting back to where it lay (the drift back takes as many)")] public int rollBars = 5;
            [Tooltip("Footsteps: the ring's radius when it is gone (m)")] public float stepRadius = 2.5f;
            [Tooltip("Footsteps: its radius at the step (m)")] public float stepStart = 0.4f;
            [Tooltip("Footsteps: beats a ring lives")] public float stepBeats = 3f;
            [Tooltip("Footsteps: the ring's width (m)")] public float stepWidth = 0.45f;
            [Tooltip("Footsteps: how far the ring goes over to bandColour at its brightest (0..1)")] public float stepBright = 0.5f;
            [Tooltip("Footsteps: the ring's swell turning the normal (slope at its flank)")] public float stepNormal = 0.4f;
        }

        /// <summary>沙漠湖夜 (s4, the night desert): the lake's swell (LuluNightDesertWater), the glints on the sand going in patches
        /// (LuluNightDesertGround), the stars' wave and the clouds' moonlit edge (LuluNightDesertSky / Cloud). 0 = off.</summary>
        [Serializable]
        public class Night
        {
            [Tooltip("Scene this group answers in")] public string scene = "s4";
            [Tooltip("Slot of the ripples (s4: 0): the lake")] public int waterSlot = 0;
            [Tooltip("Slot of the insects (s4: 1): the glints")] public int insectSlot = 1;
            [Tooltip("Slot of the night bird (s4: 2): the sky")] public int birdSlot = 2;
            [Tooltip("Lake: beats for one swell (4 = a bar)")] public float waterBeats = 4f;
            [Tooltip("Lake: the swell's wavelength (m), rings going out from where it was collected")] public float waterWavelength = 13f;
            [Tooltip("Lake: how far the swell tilts the mirror's normal")] public float waterNormal = 0.3f;
            [Tooltip("Lake: the moonlight path brighter on a crest, dimmer in a trough, by this share")] public float waterBright = 0.14f;
            [Tooltip("Lake: the wake's ring (the moonlight colour x this x crest)")] public float waterRing = 0.05f;
            [Tooltip("Lake: the swell pushes the reflection this many px (1080 rows) per unit slope")] public float waterReflPush = 4f;
            [Tooltip("Glints: how much they go up and down (0.7: from 0.3 to 1.7 x; they are bright, it is the dimming that shows)")] public float insects = 0.7f;
            [Tooltip("Glints: beats for one patch to light and go out")] public float insectBeats = 4f;
            [Tooltip("Glints: the patches' size (m)")] public float insectPatch = 14f;
            [Tooltip("Glints: how far apart in time neighbouring patches are (cycles of spread)")] public float insectSpread = 1f;
            [Tooltip("Stars: how much brighter in the wave, dimmer out of it (share)")] public float stars = 0.9f;
            [Tooltip("Stars: beats for the wave to go round once")] public float starBeats = 8f;
            [Tooltip("Stars: bright bands round the sky at once")] public float starBands = 2f;
            [Tooltip("Stars: the wave's tilt (cycles added from the horizon to the top)")] public float starTilt = 0.3f;
            [Tooltip("Clouds: their moonlit side brighter by this share at the top of the breath (0 = none)")] public float cloudLift = 0.1f;
        }

        [Serializable]
        public class Shots
        {
            [Tooltip("-grooveshots: the 'before' run starts within this distance of a sound (m)")] public float beforeDist = 8f;
            [Tooltip("Frames in the before / wake / after runs")] public int beforeFrames = 12, wakeFrames = 40, afterFrames = 34;
            [Tooltip("Game seconds between frames (the before run; and the others while theirs is 0). Down to 1/12 s for clips")] public float every = 0.25f;
            [Tooltip("Game seconds between frames of the wake run (0 = every)")] public float wakeEvery = 0f;
            [Tooltip("Game seconds between frames of the after run (0 = every)")] public float afterEvery = 0f;
            [Tooltip("Rendered frames per shot (the game steps every / sub per frame)")] public int sub = 8;
            [Tooltip("The 'after' run starts this many game seconds after the wake began")] public float afterDelay = 14f;
            [Tooltip("While frames are captured the loudness envelope is held at this (the audio runs on real time, the game does not); < 0 = the real one")]
            public float envWhileCapturing = 0.5f;
            [Tooltip("-grooveshots-hold: the camera's fixed place: metres back along its view from the game camera's pose when the before run starts")]
            public float holdBack = 1.5f;
            [Tooltip("-grooveshots-hold: metres up from it")] public float holdUp = 0.6f;
            [Tooltip("-grooveshots-hold: field of view (degrees; 0 = the game camera's)")] public float holdFov = 0f;
            [Tooltip("-grooveshots-hold: 1 = look at the middle between the sound and Lulu, 0 = keep the game camera's direction")]
            public float holdLookAtSource = 0f;
            [Tooltip("-grooveshots-hold: in the hold the run still creeps up to this many metres from the sound (it must be in reach to collect it), then stops")]
            public float holdNear = 1.8f;
            [Tooltip("-grooveshots-hold: ... rowing this hard (0..1) while it creeps")] public float holdRow = 0.5f;
            [Tooltip("-grooveshots-hold: the before frames start once it has stopped there, or this many game seconds after the hold began")]
            public float holdSettle = 10f;
            [Tooltip("-grooveshots-hold: if it is not collected this many game seconds after listening is allowed, the hold is given up")]
            public float holdTimeout = 45f;
            [Tooltip("-grooveshots-hold: per element, a camera of its own (what it moves has to be big in the picture: the sky, the lake, a wide field)")]
            public PerElement[] perElement =
            {
                new PerElement { id = "s1_grass", holdBack = 1.5f, holdUp = 0.6f, lookUp = -6f },
                new PerElement { id = "s1_wind", holdBack = 5f, holdUp = 2.5f, lookUp = -8f },
                new PerElement { id = "s1_geese", holdBack = 4f, holdUp = 10f, lookUp = -35f },
                new PerElement { id = "s3_sandwind", holdBack = 5f, holdUp = 3f, lookUp = -12f },
                new PerElement { id = "s3_tumbleweed", holdBack = 4f, holdUp = 2f, lookUp = -10f },
                new PerElement { id = "s3_footsteps", holdBack = 2f, holdUp = 2.5f, lookUp = -18f, release = "wake", releaseKeepCamera = 1f },
                new PerElement { id = "s4_ripples", holdBack = 3f, holdUp = 3f, lookUp = -14f },
                new PerElement { id = "s4_insects", holdBack = 4f, holdUp = 2.5f, lookUp = -14f },
                new PerElement { id = "s4_nightbird", holdBack = 1f, holdUp = 0.5f, lookUp = 34f },
            };
        }

        [Serializable]
        public class PerElement
        {
            [Tooltip("The element (RhythmBook id)")] public string id = "";
            [Tooltip("Metres back along the view from the game camera's pose")] public float holdBack;
            [Tooltip("Metres up")] public float holdUp;
            [Tooltip("Field of view (0 = the game camera's)")] public float holdFov;
            [Tooltip("1 = look at the middle between the sound and Lulu, 0 = keep the game camera's direction, -1 = shots.holdLookAtSource")]
            public float lookAtSource = -1f;
            [Tooltip("Degrees the view turns up (negative = down) after that")] public float lookUp;
            [Tooltip("\"wake\" / \"after\": the hold ends before that run and its frames follow the game camera as the run goes on (the footsteps: she has to walk); empty = held to the end")]
            public string release = "";
            [Tooltip("With release: 1 = the camera stays where it was held while the run walks on out of it (what she leaves behind can be compared frame to frame), 0 = it follows the game camera")]
            public float releaseKeepCamera = 0f;
        }
    }
}
