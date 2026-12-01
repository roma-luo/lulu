using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Lulu
{
    // ======================================================================== the parameters (-boatfx "<file>.json")
    // Every number BoatWater uses is here. The defaults are in Tools/boatfx/boatfx_default.json (BoatWaterSetup.Build, or
    // -boatfx-dump "<path>"). A built game started with -boatfx "<absolute path>" reads that file at the start and again
    // whenever it changes (checked once a second): JsonUtility.FromJsonOverwrite, so a file may hold only some fields.
    // Colours are as on screen (sRGB).
    // (2026-12-01) The group "field" is the water's travelling ripple field (WaterRipples.cs) and how the water shows it;
    // its "lineShare" / "stemLineShare" fade the old line marks (these here and the river's stem rings).

    /// <summary>How a ring mark looks over its life (the river's standing ripple's way: LuluRipple _Mode 0).</summary>
    [Serializable]
    public class BoatRingLook
    {
        [Tooltip("Strength of the inner ring at its strongest (0..1; x the group's and the master's strength).")] public float alpha = 0.5f;
        [Tooltip("The first ring's radius when it is born (m).")] public float radius = 0.14f;
        [Tooltip("How far the first ring grows over its life (m; fast at first, slowing).")] public float spread = 0.36f;
        [Tooltip("Seconds from birth to gone.")] public float life = 2.2f;
        [Tooltip("Seconds it takes to come in.")] public float fadeIn = 0.08f;
        [Tooltip("How it fades out: (1 - age/life) to this power. Higher = gone sooner.")] public float fadePower = 1.4f;
        [Tooltip("How many concentric rings (1..3).")] public int rings = 3;
        [Tooltip("Each further ring is this share of the first's radius further out.")] public float ringGap = 0.45f;
        [Tooltip("Each further ring keeps this share of the one inside it.")] public float ringFade = 0.55f;
        [Tooltip("A stroke at its fattest (m).")] public float width = 0.024f;
        [Tooltip("The stroke gets this much fatter by the end of its life (share).")] public float widthGrow = 0.5f;
        [Tooltip("Share of each ring left open (the breaks between its two or three strokes).")] public float breakShare = 0.35f;
        [Tooltip("The milky stroke (as on screen).")] public Color colour = new Color(0.93f, 0.99f, 0.97f, 1f);
        [Tooltip("The narrow darker line just outside it (as on screen).")] public Color dark = new Color(0.22f, 0.46f, 0.40f, 1f);
        [Tooltip("The dark line's strength, relative to the stroke.")] public float darkAlpha = 0.35f;

        public BoatRingLook() { }
        public BoatRingLook(float alpha, float radius, float spread, float life, int rings, float ringGap, float width)
        { this.alpha = alpha; this.radius = radius; this.spread = spread; this.life = life; this.rings = rings; this.ringGap = ringGap; this.width = width; }
    }

    /// <summary>How an arc mark looks over its life: one bent stroke (or two or three pieces of one) swelling and tapering.</summary>
    [Serializable]
    public class BoatArcLook
    {
        [Tooltip("Strength at its strongest (0..1).")] public float alpha = 0.45f;
        [Tooltip("Its length along the arc when born (m).")] public float length = 0.4f;
        [Tooltip("How much longer it gets over its life (m).")] public float lengthGrow = 1f;
        [Tooltip("How bent: 1 / the arc's radius (1/m). 0 = straight.")] public float curvature = 1.5f;
        [Tooltip("Share of the bend it loses by the end of its life (it flattens as it spreads).")] public float straighten = 0.5f;
        [Tooltip("Seconds from birth to gone.")] public float life = 2.6f;
        [Tooltip("Seconds it takes to come in.")] public float fadeIn = 0.1f;
        [Tooltip("(1 - age/life) to this power.")] public float fadePower = 1.3f;
        [Tooltip("Pieces the arc is broken into (1..3).")] public int pieces = 2;
        [Tooltip("Share of the arc left open between the pieces.")] public float breakShare = 0.25f;
        [Tooltip("At its fattest (m).")] public float width = 0.022f;
        [Tooltip("Fatter by this share at the end of its life.")] public float widthGrow = 0.4f;
        [Tooltip("The stroke (as on screen).")] public Color colour = new Color(0.93f, 0.99f, 0.97f, 1f);
        [Tooltip("The dark line on its outer side (as on screen).")] public Color dark = new Color(0.22f, 0.46f, 0.40f, 1f);
        [Tooltip("The dark line's strength, relative to the stroke.")] public float darkAlpha = 0.3f;

        public BoatArcLook() { }
        public BoatArcLook(float alpha, float length, float lengthGrow, float curvature, float life, int pieces, float width)
        { this.alpha = alpha; this.length = length; this.lengthGrow = lengthGrow; this.curvature = curvature; this.life = life; this.pieces = pieces; this.width = width; }
    }

    [Serializable]
    public class BoatFxGeneral
    {
        [Tooltip("Everything on / off.")] public bool enabled = true;
        [Tooltip("x every mark's strength.")] public float strength = 1f;
        [Tooltip("River: the marks lie this far over RiverCourse.WaterY (m; RiverLife's own oar rings use 0.013).")] public float riverLift = 0.013f;
        [Tooltip("Gorge: the marks lie this far over the lane's water (Boat.Lane.WaterY) (m).")] public float gorgeLift = 0.012f;
        [Tooltip("River: where the oar counts as in the water, relative to RiverCourse.WaterY (m).")] public float riverSurface = 0f;
        [Tooltip("Gorge: the same, relative to the lane's water (m).")] public float gorgeSurface = 0f;
        [Tooltip("The most marks at once (the oldest go first).")] public int maxStamps = 700;
        [Tooltip("Seconds to change from the river's finish to the gorge's when the boat changes water.")] public float spaceBlend = 2.5f;
        [Tooltip("-1 = by itself (the gorge's finish once the boat has a gorge lane and the gorge is loaded); 0 = always the river's; 1 = always the gorge's.")] public float forceSpace = -1f;
        [Tooltip("The blade: this share of the oar's length (from its mesh bounds) from the tip.")] public float bladeShare = 0.3f;
        [Tooltip("If the oar has no mesh to measure: its tip is this far along its local +Z (m; RiverLife's 1.25).")] public float tipFallback = 1.25f;
        [Tooltip("Measure the hull (half beam, bow, stern) from the boat's own meshes; off = the three numbers below.")] public bool autoHull = true;
        [Tooltip("Half the hull's width (m), if not measured.")] public float halfBeam = 0.65f;
        [Tooltip("The bow's local z (m), if not measured.")] public float bowZ = 1.05f;
        [Tooltip("The stern's local z (m), if not measured.")] public float sternZ = -1.05f;
        [Tooltip("River finish: the most air on the strokes (LRFinish airMax).")] public float riverAir = 1f;
        [Tooltip("Gorge finish: x the light on the strokes.")] public float gorgeLight = 1f;
        [Tooltip("Gorge finish: share of the sky's colour (as reflected) in the strokes.")] public float gorgeSky = 0.3f;
        [Tooltip("Gorge finish: in a cast shadow the sun's share kept.")] public float gorgeShadow = 0.5f;
        [Tooltip("Gorge finish: x the air.")] public float gorgeHaze = 1f;
        [Tooltip("Gorge: every stroke's colour x this (as on screen).")] public Color gorgeTint = new Color(1f, 1f, 1f, 1f);
        [Tooltip("Gorge: the dark line's colour (in place of each look's own).")] public Color gorgeDark = new Color(0.16f, 0.24f, 0.30f, 1f);
        [Tooltip("Write a line to the player log for every mark made (for checking what fired when).")] public bool logMarks = false;
    }

    [Serializable]
    public class BoatFxCatch
    {
        [Tooltip("The catch: rings where a blade goes in.")] public bool enabled = true;
        [Tooltip("x its alpha.")] public float strength = 1f;
        [Tooltip("The blade tip counts as in once it is this far under the surface (m).")] public float depthIn = 0.02f;
        [Tooltip("And as out again once it is this far over it (m).")] public float depthOut = 0.01f;
        [Tooltip("The rings' middle: from where the oar crosses the surface (0) to the blade's tip (1).")] public float centreShare = 0.55f;
        [Tooltip("At most one catch per oar this often (s).")] public float minInterval = 0.4f;
        [Tooltip("Only while the boat is being rowed (state Rowing). Off: whenever a blade goes in.")] public bool onlyRowing = true;
        public BoatRingLook look = new BoatRingLook(0.55f, 0.14f, 0.36f, 2.2f, 3, 0.45f, 0.024f);
    }

    [Serializable]
    public class BoatFxPull
    {
        [Tooltip("The water line: small bent strokes left along the path where the oar cuts the surface while it pulls.")] public bool enabled = true;
        [Tooltip("x its alpha.")] public float strength = 1f;
        [Tooltip("A new one every this many metres the cut moves (m)...")] public float spacing = 0.24f;
        [Tooltip("...or every this many seconds, whichever first.")] public float interval = 0.2f;
        [Tooltip("Below this speed (m/s) of the cut, it bulges backwards from the boat (the blade pushes the water back) instead of along its motion.")] public float minSpeed = 0.25f;
        [Tooltip("Pushed sideways off the shaft by this (m), towards the way it bulges.")] public float offset = 0.02f;
        // (tuned on screenshots 2026-11-25: every 0.1 m they stacked into a ladder of identical eyebrows behind the blade)
        public BoatArcLook look = new BoatArcLook(0.34f, 0.24f, 0.25f, 5f, 1.0f, 1, 0.018f);
    }

    [Serializable]
    public class BoatFxRelease
    {
        [Tooltip("The release: a smaller ring where the blade comes out.")] public bool enabled = true;
        [Tooltip("x its alpha.")] public float strength = 1f;
        [Tooltip("Its middle: from the last cut (0) to the tip (1).")] public float centreShare = 0.6f;
        public BoatRingLook look = new BoatRingLook(0.4f, 0.07f, 0.22f, 1.3f, 2, 0.6f, 0.018f);
    }

    [Serializable]
    public class BoatFxDrip
    {
        [Tooltip("Drips off the blade on its way back: a tiny single ring under the tip each.")] public bool enabled = true;
        [Tooltip("x its alpha.")] public float strength = 1f;
        [Tooltip("Drops per release.")] public int count = 3;
        [Tooltip("First drop this long after the blade leaves the water (s).")] public float delay = 0.12f;
        [Tooltip("The drops fall over this many seconds after that.")] public float window = 0.7f;
        [Tooltip("Chance each drop falls at all (0..1).")] public float chance = 0.85f;
        public BoatRingLook look = new BoatRingLook(0.32f, 0.015f, 0.13f, 0.9f, 1, 0.5f, 0.012f);
    }

    [Serializable]
    public class BoatFxWave
    {
        [Tooltip("On / off.")] public bool enabled = true;
        [Tooltip("x its alpha.")] public float strength = 1f;
        // (tuned on screenshots 2026-11-25: at 0.55 m / 65° / alpha 0.5 the boat sat in a fan of white dashes, like rays)
        [Tooltip("A pair (one each side) every this many metres the boat goes (m).")] public float spacing = 0.95f;
        [Tooltip("None below this speed (m/s).")] public float minSpeed = 0.25f;
        [Tooltip("Full strength and size from this speed (m/s).")] public float fullSpeed = 2.6f;
        [Tooltip("At low speed the marks are this share of their size.")] public float slowSize = 0.6f;
        [Tooltip("Where along the hull: metres from the bow (bow) / stern (stern) point, + = towards the middle.")] public float along = 0.1f;
        [Tooltip("How far out: share of the half beam.")] public float across = 0.95f;
        [Tooltip("The way each mark drifts and bulges: degrees from the boat's forward, outwards (90 = straight out, more = back).")] public float angle = 72f;
        [Tooltip("Drift speed when born (m/s, at full speed; half at low speed).")] public float drift = 0.55f;
        [Tooltip("How fast the drift dies (1/s).")] public float damping = 0.6f;
        public BoatArcLook look = new BoatArcLook(0.36f, 0.7f, 1.5f, 0.9f, 3.0f, 2, 0.02f);
    }

    [Serializable]
    public class BoatFxBump
    {
        [Tooltip("Rings where the boat hits something (Boat.Bumped) and one round the hull.")] public bool enabled = true;
        [Tooltip("x its alpha.")] public float strength = 1f;
        [Tooltip("Bumps weaker than this make nothing (0..1).")] public float minStrength = 0.05f;
        [Tooltip("At most one every this many seconds.")] public float cooldown = 0.5f;
        [Tooltip("The bump's strength sets the size between this share (weak) and 1 (hard).")] public float weakSize = 0.6f;
        [Tooltip("The ring round the hull on / off.")] public bool hullRing = true;
        [Tooltip("The hull ring: its length / its width.")] public float hullAspect = 1.7f;
        [Tooltip("The rings at the point of contact.")] public BoatRingLook point = new BoatRingLook(0.6f, 0.12f, 0.7f, 2.4f, 3, 0.5f, 0.026f);
        [Tooltip("The ring round the hull (radius = across; x hullAspect along the boat).")] public BoatRingLook hull = new BoatRingLook(0.35f, 0.78f, 0.6f, 2.6f, 2, 0.22f, 0.022f);
    }

    [Serializable]
    public class BoatFxIdle
    {
        [Tooltip("The boat resting: now and then a faint ring round the hull, on the bob's low point.")] public bool enabled = true;
        [Tooltip("x its alpha.")] public float strength = 1f;
        [Tooltip("Only while slower than this (m/s).")] public float maxSpeed = 0.2f;
        [Tooltip("Roughly this often (s).")] public float interval = 3.5f;
        [Tooltip("Chance on each low point of the bob (0..1).")] public float chance = 0.7f;
        [Tooltip("Also at the jetty (Docked).")] public bool whenDocked = false;
        [Tooltip("Its length / its width.")] public float aspect = 1.6f;
        public BoatRingLook look = new BoatRingLook(0.16f, 0.72f, 0.35f, 3.2f, 1, 0.3f, 0.018f);
    }

    /// <summary>The diagnostic shots' cameras and timing (BoatShots, -boatshots). Offsets are in the boat's flat frame:
    /// x right, y up from the water, z forward; for b and the bump x is mirrored to the side looked at.</summary>
    [Serializable]
    public class BoatShotParams
    {
        [Tooltip("Game seconds between shots.")] public float every = 0.1f;
        [Tooltip("Frames rendered per shot (the game steps every/sub seconds per frame while shooting).")] public int sub = 3;
        [Tooltip("Shots in each of a, b, c.")] public int frames = 36;
        [Tooltip("Game seconds of rowing before the first shot.")] public float settle = 3f;
        public Vector3 aPos = new Vector3(0f, 3f, -3.2f), aLook = new Vector3(0f, 0f, 0.6f);
        public float aFov = 50f;
        [Tooltip("b: which oar, +1 right, -1 left.")] public int bSide = 1;
        public Vector3 bPos = new Vector3(2.6f, 0.9f, 1.4f), bLook = new Vector3(1.45f, 0f, -0.3f);
        public float bFov = 45f;
        public Vector3 bumpPos = new Vector3(0f, 4.2f, -4.5f), bumpLook = new Vector3(1f, 0f, 0.8f);
        public float bumpFov = 50f;
        [Tooltip("Start shooting the bump this close to the bank (m).")] public float bumpStartDist = 1.6f;
        [Tooltip("Keep shooting this long after the bump (s).")] public float bumpAfter = 2f;
        [Tooltip("At most this many bump shots.")] public int bumpFrames = 40;
        [Tooltip("Give up steering into the bank after this long (game s).")] public float bumpTimeout = 15f;
        [Tooltip("(2026-12-01) Each shot also a second picture one frame later with the ripple field drawn as grey on the water (<run>dbg_<n>.png). Command line: -boatshots-field. Needs sub >= 2.")] public bool fieldDebug = false;
    }

    /// <summary>
    /// (2026-12-01, Roma: 「划桨的涟漪根本没有匹配实际涟漪的波纹」) The water's ripple field (WaterRipples.cs) and how the water
    /// shows it (LuluWaterRipple.hlsl). JSON key "field". The field is a real height field (m) that travels: what is pressed
    /// into it spreads out at waveSpeed, adds up, and dies away. Every "...Strength" is how deep it presses the water (m,
    /// + = down; negative lifts it); the continuous ones (pull, bow, stern, bob) are per (m/s of speed) per second.
    /// Ranges in brackets are where it is sensible to look; the defaults are a restrained start for tuning on screen.
    /// </summary>
    [Serializable]
    public class BoatFxField
    {
        [Header("the field")]
        [Tooltip("The ripple field on / off (off: no travelling ripples; the ambient swell stays).")] public bool enabled = true;
        [Tooltip("The window's side (m) [20..80]. It follows the boat (Lulu when she is not in it).")] public float size = 40f;
        [Tooltip("Texels per side, a power of two [256..1024]. 512 over 40 m = 7.8 cm a texel.")] public int resolution = 512;
        [Tooltip("32-bit float texels (off: 16-bit half; fine wrinkles may get noisy).")] public bool fullFloat = true;
        [Tooltip("The window's centre lies this far ahead of the boat (m) [0..size/3]: more water seen ahead than behind.")] public float lead = 5f;
        [Tooltip("The window moves (by whole texels) once its centre is this far off (m) [0.5..4].")] public float recenter = 1f;
        [Tooltip("How fast ripples travel (m/s) [0.3..1.6]. Under the boat's speed (2.4 rowing) the bow leaves a V; half-angle = asin(this / speed).")] public float waveSpeed = 0.75f;
        [Tooltip("Simulation steps per game second [60..240] (raised by itself if waveSpeed needs it to stay stable).")] public float stepsPerSecond = 90f;
        [Tooltip("At most this many steps a frame [2..12] (at 4x autopilot speed the ripples then run slower, never blow up).")] public int maxStepsPerFrame = 6;
        [Tooltip("How fast a ripple dies (1/s of its motion) [0.2..3]. Higher = shorter trails, fewer rings.")] public float damping = 0.5f;
        [Tooltip("Smooths the finest wrinkles (grid noise) [0..0.15].")] public float viscosity = 0.05f;
        [Tooltip("The absorbing edge: share of the window [0.05..0.3] where what arrives is swallowed instead of bouncing back.")] public float edge = 0.14f;
        [Tooltip("Share lost per step at the very edge [0.02..0.3].")] public float edgeDamp = 0.1f;
        [Tooltip("A press: 0 = the surface is set down and let go, 1 = it is given a push down [0..1].")] public float kick = 0.5f;
        [Tooltip("A press carries a raised rim holding the water it pushed aside [0..1]; 1 = it adds no water (no standing trench builds up behind the boat).")] public float neutral = 1f;
        [Tooltip("The water settles back to level (1/s) [0..2]: the slow drift of the whole surface back to flat, on top of damping.")] public float restore = 0.35f;
        [Tooltip("No press is narrower than this many texels (narrower ones make grid noise) [1.2..3].")] public float minRadiusTexels = 1.6f;
        [Tooltip("At most this many presses a frame (the rest are dropped).")] public int maxStampsPerFrame = 256;

        [Header("how the water shows it")]
        [Tooltip("x the field's slope everywhere [0..4].")] public float slopeGain = 4.5f;
        [Tooltip("The slope is measured over this many texels each way [0.5..3] (more = softer).")] public float sampleTexels = 1.5f;
        [Tooltip("How far the slope pushes the reflection about (px of a 1080-row picture per unit of slope) [0..60].")] public float distort = 18f;
        [Tooltip("Share of that push on what is seen through the water (refraction) [0..1].")] public float refract = 0.6f;
        [Tooltip("Tilt of the clear water's normal per unit of slope (its glints and sky; the gorge's water) [0..3].")] public float normalTilt = 1f;
        [Tooltip("The light band on the faces leaning to the light [0..1].")] public float light = 0.2f;
        [Tooltip("The dark band on the faces turned away [0..1].")] public float dark = 1f;
        [Tooltip("Slope for a full band [0.02..0.5]: smaller = harder, narrower bands; larger = softer, wider.")] public float soft = 0.16f;
        [Tooltip("The light band's colour: 0 = what the water mirrors (the sky), 1 = lightColour x the light [0..1].")] public float tint = 0.2f;
        [Tooltip("The light band's own colour (as on screen; a pale warm white).")] public Color lightColour = new Color(1f, 0.97f, 0.9f, 1f);
        [Tooltip("The dark band multiplies the water by this (as on screen): deep and pure, never grey.")] public Color darkColour = new Color(0.45f, 0.68f, 0.72f, 1f);
        [Tooltip("The light's way on the water: share of the eye's direction in it (0 = the sun only, 1 = towards the eye) [0..1].")] public float viewShare = 0.35f;
        [Tooltip("The field fades out between these distances from the eye (m).")] public float fadeStart = 16f, fadeEnd = 32f;

        [Header("the ambient swell (always there, on all the water)")]
        [Tooltip("Its slope [0..0.15] (0 = none). Kept faint: the water breathes, it does not ripple.")] public float ambient = 0.035f;
        [Tooltip("Waves per metre [0.05..1] (0.25 = one every 4 m).")] public float ambientScale = 0.22f;
        [Tooltip("How fast it drifts (m/s) [0..1].")] public float ambientSpeed = 0.2f;
        [Tooltip("It fades out between these distances from the eye (m).")] public float ambientFadeStart = 30f, ambientFadeEnd = 90f;

        [Header("the old line marks")]
        [Tooltip("x every BoatWater line mark's alpha (rings, arcs: Lulu/BoatRipple) [0..1]. The real ripples are in the field now.")] public float lineShare = 0.12f;
        [Tooltip("x the river's standing stem rings (Lulu/Ripple, RiverLife) [0..1].")] public float stemLineShare = 0.2f;

        [Header("who presses (m; + = down)")]
        [Tooltip("A blade going in: one clear press.")] public float catchStrength = 0.04f;
        [Tooltip("Its radius (m).")] public float catchRadius = 0.12f;
        [Tooltip("The blade pulling: along the line where it is in the water, per (m/s of the blade's tip) per second.")] public float pullStrength = 0.07f;
        [Tooltip("Its radius (m).")] public float pullRadius = 0.08f;
        [Tooltip("The blade coming out.")] public float releaseStrength = 0.015f;
        [Tooltip("Its radius (m).")] public float releaseRadius = 0.1f;
        [Tooltip("A drip off the blade.")] public float dripStrength = 0.005f;
        [Tooltip("Its radius (m).")] public float dripRadius = 0.04f;
        [Tooltip("The bow's two shoulders while it moves, per (m/s) per second.")] public float bowStrength = 0.016f;
        [Tooltip("Its radius (m).")] public float bowRadius = 0.12f;
        [Tooltip("The stern's two corners while it moves, per (m/s) per second.")] public float sternStrength = 0.005f;
        [Tooltip("Its radius (m).")] public float sternRadius = 0.16f;
        [Tooltip("The hull bobbing: along both sides, per (m/s of its rise and fall) per second (the boat at rest breathes).")] public float bobStrength = 0.25f;
        [Tooltip("The hull's press radius (m).")] public float hullRadius = 0.12f;
        [Tooltip("A bump: at the point of contact (x the bump's strength).")] public float bumpStrength = 0.08f;
        [Tooltip("Its radius (m).")] public float bumpRadius = 0.25f;
        [Tooltip("A bump: along both sides of the hull (x the bump's strength).")] public float bumpHull = 0.03f;
        [Tooltip("A stem standing in the water: now and then a faint press at its foot.")] public float stemStrength = 0.008f;
        [Tooltip("Its radius: this + 2.5 x the stem's width (m).")] public float stemRadius = 0.05f;
        [Tooltip("Each stem roughly every this many seconds.")] public float stemInterval = 5f;
        [Tooltip("Share of the stems that do it [0..1].")] public float stemShare = 0.45f;
        [Tooltip("At most this many stem presses a frame.")] public int stemMaxPerFrame = 12;
        [Tooltip("The leaping fish leaving the water.")] public float fishOut = 0.03f;
        [Tooltip("The leaping fish falling back in.")] public float fishIn = 0.05f;
        [Tooltip("Their radius (m).")] public float fishRadius = 0.15f;

        [Header("checking")]
        [Tooltip("1 = draw the field's height as grey on the water (mid grey = still; command line -ripple-debug or -boatshots-field also).")] public int debugView = 0;
        [Tooltip("Grey per metre of height in the debug view.")] public float debugGain = 25f;
    }

    [Serializable]
    public class BoatFxParams
    {
        public BoatFxGeneral general = new BoatFxGeneral();
        [Tooltip("The ripple field (WaterRipples) and how the water shows it.")] public BoatFxField field = new BoatFxField();
        [Tooltip("JSON key \"catch\".")] public BoatFxCatch @catch = new BoatFxCatch();
        public BoatFxPull pull = new BoatFxPull();
        public BoatFxRelease release = new BoatFxRelease();
        public BoatFxDrip drip = new BoatFxDrip();
        public BoatFxWave bow = new BoatFxWave();
        public BoatFxWave stern = new BoatFxWave
        {
            spacing = 1.1f, along = 0.1f, across = 0.5f, angle = 100f, drift = 0.3f, damping = 0.5f,
            look = new BoatArcLook(0.2f, 0.5f, 1.0f, 0.5f, 2.6f, 1, 0.016f)
        };
        public BoatFxBump bump = new BoatFxBump();
        public BoatFxIdle idle = new BoatFxIdle();
        public BoatShotParams shots = new BoatShotParams();
    }

    // ======================================================================== the marks

    /// <summary>
    /// The boat's marks on the water (Roma 2026-11-25: "the oar touching the water should ripple, a little more real"). It
    /// starts by itself (one object for the whole game), finds the one Boat, and leaves marks that stay where they were made,
    /// in the world, and spread and fade on their own:
    ///   catch   - each blade going in (left and right each, on the frame its tip passes under the surface): rings there;
    ///   pull    - while a blade is in: small bent strokes along the path where the oar cuts the surface;
    ///   release - the blade coming out: a smaller ring; then drip: two or three tiny rings under the tip on the way back;
    ///   bow / stern - a pair of arcs every so many metres the boat goes, drifting outwards (they make the V by themselves);
    ///                 when the boat stops none are made, those on the water spread and fade;
    ///   bump    - Boat.Bumped (point, normal, strength): rings at the point and one round the hull;
    ///   idle    - resting: now and then a faint ring round the hull on the bob's low point.
    /// All drawn by Lulu/BoatRipple (instanced), the same way as the river's standing ripples. Two waters: the river (finished
    /// with LuluRiver.hlsl) and the gorge (lit by Gorge.hlsl's light, darkening into the night).
    /// Parameters: BoatFxParams, -boatfx "&lt;json&gt;" (reread whenever it changes).
    /// (Runs after Boat.LateUpdate, which aims the oars from Lulu's fists.)
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class BoatWater : MonoBehaviour
    {
        public static BoatWater I { get; private set; }
        public BoatFxParams p = new BoatFxParams();

        /// <summary>Every mark made: kind, side (-1 left oar, +1 right, 0 none), where. (BoatShots logs it.)</summary>
        public static event Action<string, int, Vector3> Emitted;
        /// <summary>Marks made so far, by kind.</summary>
        public readonly Dictionary<string, int> counts = new Dictionary<string, int>();

        enum Kind : byte { Catch, Pull, Release, Drip, Bow, Stern, BumpPoint, BumpHull, Idle }
        static readonly string[] KindName = { "catch", "pull", "release", "drip", "bow", "stern", "bump", "bump_hull", "idle" };

        struct Stamp
        {
            public Kind kind;
            public Vector3 p0, v0;      // where it was born, its drift velocity then (m/s)
            public float damp, born, yaw, seed, k, size, aspect;
        }

        class Oar
        {
            public Transform t;
            public int side;
            public Vector3 tipLocal;
            public float lengthLocal;
            public bool measured, inWater, hasPrev;
            public float lastCatch = -99f, lastPullT = -99f;
            public Vector3 cross, prevCross, lastPullAt, tip, prevTip;
            public readonly List<float> drips = new List<float>();
        }

        Boat boat;
        readonly Oar[] oars = { new Oar { side = -1 }, new Oar { side = 1 } };
        Chapter3River river;
        GorgeDirector gorge;
        float nextFind;
        Delegate bumpHandler;
        EventInfo bumpEvent;
        public bool HasBumpEvent => bumpEvent != null;
        public float LastBumpTime { get; private set; } = -99f;

        float halfBeam, bowZ, sternZ;
        bool hullMeasured;
        float waterY, surfaceY, space, waveAccBow, waveAccStern;
        Vector3 lastBoatPos; bool hasLastBoat;
        float lastBoatY, lastBoatVy, lastIdle = -99f;

        readonly List<Stamp> stamps = new List<Stamp>();
        Material mat;
        Mesh quad;
        const int Batch = 511;
        readonly Matrix4x4[] mats = new Matrix4x4[Batch];
        readonly Vector4[] va = new Vector4[Batch], vb = new Vector4[Batch], vc = new Vector4[Batch], vd = new Vector4[Batch], ve = new Vector4[Batch];
        readonly List<MaterialPropertyBlock> blocks = new List<MaterialPropertyBlock>();
        System.Random rng = new System.Random(7);

        string fxPath; DateTime fxStamp; float nextFxCheck;

        public Boat Boat => boat;
        public float WaterY => waterY;
        public float HalfBeam => halfBeam;
        public float Space => space;
        public int Count => stamps.Count;
        /// <summary>How far the blade's tip is under the surface (m; negative = over it), side -1 left, +1 right.</summary>
        public float BladeDepth(int side) => surfaceY - oars[side < 0 ? 0 : 1].tip.y;
        /// <summary>Whether that blade counts as in the water now.</summary>
        public bool BladeIn(int side) => oars[side < 0 ? 0 : 1].inWater;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (I != null) return;
            var go = new GameObject("BoatWater");
            DontDestroyOnLoad(go);
            go.AddComponent<BoatWater>();
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        void Awake()
        {
            I = this;
            string dump = Arg("-boatfx-dump");
            if (!string.IsNullOrEmpty(dump))
            {
                try { Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(dump))); File.WriteAllText(Path.GetFullPath(dump), JsonUtility.ToJson(new BoatFxParams(), true)); Debug.Log("[Lulu] BoatWater: defaults written to " + dump); }
                catch (Exception e) { Debug.LogWarning("[Lulu] BoatWater: could not write " + dump + ": " + e.Message); }
            }
            fxPath = Arg("-boatfx");
            if (!string.IsNullOrEmpty(fxPath)) { fxPath = Path.GetFullPath(fxPath); ReadFx(); }

            var src = Resources.Load<Material>("Materials/Boat/boat_ripple");
            if (src != null) mat = new Material(src) { name = "boat_ripple (runtime)" };
            else
            {
                var sh = Shader.Find("Lulu/BoatRipple");
                if (sh != null) mat = new Material(sh) { name = "boat_ripple (fallback)" };
                Debug.LogWarning("[Lulu] BoatWater: Resources/Materials/Boat/boat_ripple missing" + (sh == null ? " and the shader too: nothing will be drawn" : ": made one from the shader (may be stripped from a build)"));
            }
            if (mat != null) mat.enableInstancing = true;
            quad = new Mesh { name = "boat_ripple_quad" };
            quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            quad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            quad.bounds = new Bounds(Vector3.zero, new Vector3(1f, 0.1f, 1f));
            ApplyMaterial();
        }

        void OnDestroy()
        {
            Unhook();
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ the parameter file

        void ReadFx()
        {
            try
            {
                if (!File.Exists(fxPath)) { Debug.LogWarning("[Lulu] BoatWater: -boatfx file not found: " + fxPath); fxStamp = default; return; }
                fxStamp = File.GetLastWriteTimeUtc(fxPath);
                JsonUtility.FromJsonOverwrite(File.ReadAllText(fxPath), p);
                ApplyMaterial();
                hullMeasured = false;
                foreach (var o in oars) o.measured = false;
                Debug.Log("[Lulu] BoatWater: parameters read from " + fxPath);
            }
            catch (Exception e) { Debug.LogWarning("[Lulu] BoatWater: could not read " + fxPath + " (" + e.Message + "); keeping the old values"); }
        }

        void ApplyMaterial()
        {
            if (mat == null) return;
            var g = p.general;
            mat.SetFloat("_RAir", g.riverAir);
            mat.SetFloat("_GLight", g.gorgeLight);
            mat.SetFloat("_GSky", g.gorgeSky);
            mat.SetFloat("_GShadow", g.gorgeShadow);
            mat.SetFloat("_GHaze", g.gorgeHaze);
        }

        // ------------------------------------------------------------------ finding the boat

        void Find()
        {
            var b = FindFirstObjectByType<Boat>();
            if (b != boat)
            {
                Unhook();
                boat = b;
                hullMeasured = false; hasLastBoat = false;
                foreach (var o in oars) { o.measured = false; o.inWater = false; o.hasPrev = false; o.drips.Clear(); }
                if (boat != null) Hook();
            }
            river = FindFirstObjectByType<Chapter3River>();
            gorge = FindFirstObjectByType<GorgeDirector>();
        }

        void Hook()
        {
            // (Boat.Bumped is being added by another session: found by name so this compiles either way)
            bumpEvent = typeof(Boat).GetEvent("Bumped", BindingFlags.Public | BindingFlags.Instance);
            if (bumpEvent == null) { Debug.Log("[Lulu] BoatWater: Boat has no Bumped event yet: no bump marks (BoatShots can fake one)"); return; }
            try
            {
                bumpHandler = Delegate.CreateDelegate(bumpEvent.EventHandlerType, this, nameof(OnBumped));
                bumpEvent.AddEventHandler(boat, bumpHandler);
            }
            catch (Exception e) { Debug.LogWarning("[Lulu] BoatWater: could not listen to Boat.Bumped (" + e.Message + ")"); bumpEvent = null; bumpHandler = null; }
        }

        void Unhook()
        {
            if (boat != null && bumpEvent != null && bumpHandler != null) { try { bumpEvent.RemoveEventHandler(boat, bumpHandler); } catch { } }
            bumpEvent = null; bumpHandler = null;
        }

        void MeasureHull()
        {
            hullMeasured = true;
            var g = p.general;
            halfBeam = g.halfBeam; bowZ = g.bowZ; sternZ = g.sternZ;
            if (!g.autoHull || boat == null) return;
            bool any = false;
            Vector3 lo = Vector3.one * 1e9f, hi = -Vector3.one * 1e9f;
            foreach (var mf in boat.GetComponentsInChildren<MeshFilter>(true))
            {
                var t = mf.transform;
                if (mf.sharedMesh == null) continue;
                if (Under(t, boat.oarLeft) || Under(t, boat.oarRight) || Under(t, boat.seat) || Under(t, boat.bow) || Under(t, boat.boardSpot)) continue;
                if (t.GetComponentInParent<LuluController>() != null) continue;
                var b = mf.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    var l = boat.transform.InverseTransformPoint(t.TransformPoint(corner));
                    lo = Vector3.Min(lo, l); hi = Vector3.Max(hi, l);
                }
                any = true;
            }
            float hb = any ? Mathf.Max(-lo.x, hi.x) : 0f, len = any ? hi.z - lo.z : 0f;
            if (any && hb > 0.3f && hb < 2f && len > 0.8f && len < 5f) { halfBeam = hb; bowZ = hi.z; sternZ = lo.z; Debug.Log($"[Lulu] BoatWater: hull measured: half beam {hb:0.00}, bow z {bowZ:0.00}, stern z {sternZ:0.00}"); }
            else Debug.Log($"[Lulu] BoatWater: hull not measurable ({(any ? $"half beam {hb:0.00}, length {len:0.00}" : "no mesh")}): using the parameters");
        }

        static bool Under(Transform t, Transform root) => root != null && (t == root || t.IsChildOf(root));

        void MeasureOar(Oar o)
        {
            o.measured = true;
            o.tipLocal = Vector3.forward * p.general.tipFallback;
            o.lengthLocal = p.general.tipFallback;
            if (o.t == null) return;
            bool any = false;
            Vector3 lo = Vector3.one * 1e9f, hi = -Vector3.one * 1e9f;
            foreach (var mf in o.t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    var l = o.t.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    lo = Vector3.Min(lo, l); hi = Vector3.Max(hi, l);
                }
                any = true;
            }
            if (any && hi.z > 0.2f)
            {
                o.tipLocal = new Vector3((lo.x + hi.x) * 0.5f, (lo.y + hi.y) * 0.5f, hi.z);
                o.lengthLocal = hi.z - lo.z;
                // world length, for the log
                float wl = Vector3.Distance(o.t.TransformPoint(new Vector3(o.tipLocal.x, o.tipLocal.y, lo.z)), o.t.TransformPoint(o.tipLocal));
                Debug.Log($"[Lulu] BoatWater: oar {(o.side < 0 ? "left" : "right")} measured: tip at local {o.tipLocal}, {wl:0.00} m long (blade = last {p.general.bladeShare:0.00} of it)");
            }
            else Debug.Log($"[Lulu] BoatWater: oar {(o.side < 0 ? "left" : "right")} has no measurable mesh: tip at local z {p.general.tipFallback}");
        }

        // ------------------------------------------------------------------ each frame

        void LateUpdate()
        {
            // (Roma 2026-11-25: only one set) while this draws, RiverLife's old oar ring and trailing V do not
            RiverLife.BoatMarksElsewhere = p.general.enabled && mat != null;
            if (fxPath != null && Time.unscaledTime > nextFxCheck)
            {
                nextFxCheck = Time.unscaledTime + 1f;
                try { if (File.Exists(fxPath) && File.GetLastWriteTimeUtc(fxPath) != fxStamp) ReadFx(); } catch { }
            }
            if (Time.unscaledTime > nextFind || (boat == null && !ReferenceEquals(boat, null)))
            {
                nextFind = Time.unscaledTime + 1f;
                Find();
            }
            float t = Time.time, dt = Time.deltaTime;
            var g = p.general;
            if (boat != null && g.enabled)
            {
                if (!hullMeasured) MeasureHull();
                oars[0].t = boat.oarLeft; oars[1].t = boat.oarRight;
                bool inGorge = boat.lane != null;
                if (inGorge) { var L = boat.Lane; float wy = L.WaterY(L.Along(boat.transform.position)); waterY = wy + g.gorgeLift; surfaceY = wy + g.gorgeSurface; }
                else { waterY = RiverCourse.WaterY + g.riverLift; surfaceY = RiverCourse.WaterY + g.riverSurface; }
                float target = g.forceSpace >= 0f ? Mathf.Clamp01(g.forceSpace) : (inGorge && gorge != null ? 1f : 0f);
                space = Mathf.MoveTowards(space, target, dt / Mathf.Max(0.01f, g.spaceBlend));
                if (dt > 0f)
                {
                    OarMarks(t, dt);
                    Waves(t);
                    Idle(t, dt);
                }
            }
            if (mat != null) mat.SetFloat("_Space", space);
            Draw(t);
        }

        bool Falling => river != null && river.FallActive;

        void OarMarks(float t, float dt)
        {
            var c = p.@catch;
            bool allowed = !Falling && (!c.onlyRowing || boat.state == Boat.State.Rowing);
            foreach (var o in oars)
            {
                if (o.t == null) { o.inWater = false; o.hasPrev = false; continue; }
                if (!o.measured) MeasureOar(o);
                Vector3 pivot = o.t.position, tip = o.t.TransformPoint(o.tipLocal);
                o.prevTip = o.tip;
                o.tip = tip;
                float depth = surfaceY - tip.y;
                Vector3 cross = Crossing(pivot, tip, surfaceY);
                if (!allowed)
                {
                    o.inWater = false; o.hasPrev = false; o.drips.Clear();
                    continue;
                }
                if (!o.inWater && depth > c.depthIn)
                {
                    o.inWater = true;
                    o.lastPullAt = cross; o.lastPullT = t; o.prevCross = cross;
                    // (2026-12-01) the ripple field: one clear press where the blade goes in
                    WaterRipples.Stamp(Vector3.Lerp(cross, tip, c.centreShare), F.catchRadius, F.catchStrength);
                    if (c.enabled && t - o.lastCatch > c.minInterval)
                    {
                        o.lastCatch = t;
                        Vector3 at = Vector3.Lerp(cross, tip, c.centreShare);
                        Emit(Kind.Catch, o.side, at, Vector3.zero, 0f, BoatYaw, 1f, 1f, 1f);
                    }
                }
                else if (o.inWater && depth < -c.depthOut)
                {
                    o.inWater = false;
                    var r = p.release;
                    WaterRipples.Stamp(Vector3.Lerp(o.cross, tip, r.centreShare), F.releaseRadius, F.releaseStrength);
                    if (r.enabled) Emit(Kind.Release, o.side, Vector3.Lerp(o.cross, tip, r.centreShare), Vector3.zero, 0f, BoatYaw, 1f, 1f, 1f);
                    var d = p.drip;
                    o.drips.Clear();
                    if (d.enabled)
                        for (int k = 0; k < Mathf.Clamp(d.count, 0, 8); k++)
                            if (Rand() < d.chance) o.drips.Add(t + d.delay + d.window * (k + Rand()) / Mathf.Max(1, d.count));
                }
                if (o.inWater)
                {
                    o.cross = cross;
                    var pl = p.pull;
                    Vector3 vel = o.hasPrev ? (cross - o.prevCross) / dt : Vector3.zero; vel.y = 0f;
                    // (2026-12-01) the ripple field: the blade presses along the line where it is in the water (the cut to the
                    // tip), as hard as its tip moves through the water; frame after frame these lines sweep the stroke's area
                    if (o.hasPrev)
                    {
                        float tipSpeed = Mathf.Min(Flat(tip - o.prevTip).magnitude / dt, 6f);
                        WaterRipples.StampLine(cross, tip, F.pullRadius, F.pullStrength * tipSpeed * dt);
                    }
                    Vector3 move = Flat(cross - o.lastPullAt);
                    if (pl.enabled && (move.magnitude >= pl.spacing || t - o.lastPullT >= pl.interval))
                    {
                        Vector3 back = -BoatFwd;
                        float sp = vel.magnitude;
                        Vector3 dir = sp >= pl.minSpeed ? vel / sp : back;
                        if (sp > 0.01f && sp < pl.minSpeed) dir = Vector3.Slerp(back, vel / sp, sp / pl.minSpeed);
                        Emit(Kind.Pull, o.side, cross + dir * pl.offset, Vector3.zero, 0f, Yaw(dir), 1f, 1f, 1f);
                        o.lastPullAt = cross; o.lastPullT = t;
                    }
                    o.prevCross = cross; o.hasPrev = true;
                }
                else o.hasPrev = false;
                // drips under the tip on the way back, while it is out of the water and outboard
                for (int k = o.drips.Count - 1; k >= 0; k--)
                {
                    if (t < o.drips[k]) continue;
                    o.drips.RemoveAt(k);
                    float outboard = Mathf.Abs(Vector3.Dot(tip - boat.transform.position, BoatRight));
                    if (tip.y > surfaceY && outboard > halfBeam + 0.05f)
                    {
                        WaterRipples.Stamp(tip, F.dripRadius, F.dripStrength);
                        Emit(Kind.Drip, o.side, tip, Vector3.zero, 0f, Rand() * 360f, 1f, Mathf.Lerp(0.8f, 1.2f, Rand()), 1f);
                    }
                }
            }
        }

        // where the line from a (over the water) to b crosses the surface y; if both are under, b; if both over, b
        static Vector3 Crossing(Vector3 a, Vector3 b, float y)
        {
            float da = a.y - y, db = b.y - y;
            if (da > 0f && db < 0f) return Vector3.Lerp(a, b, da / (da - db));
            return b;
        }

        void Waves(float t)
        {
            Vector3 pos = boat.transform.position;
            float moved = hasLastBoat ? Flat(pos - lastBoatPos).magnitude : 0f;
            lastBoatPos = pos; hasLastBoat = true;
            var st = boat.state;
            bool under = st == Boat.State.Rowing || st == Boat.State.Riding || st == Boat.State.Held;
            float speed = boat.Speed;
            Wave(p.bow, Kind.Bow, under, speed, moved, bowZ, -1f, ref waveAccBow);
            Wave(p.stern, Kind.Stern, under, speed, moved, sternZ, 1f, ref waveAccStern);
            FieldHull(under, Time.deltaTime);
        }

        // (2026-12-01) the ripple field: the bow's two shoulders and the stern's two corners press the water as the boat
        // moves (each frame along the way they came, so a fast boat leaves no dotted line); moving faster than the ripples
        // travel, the bow's two make the V by themselves
        readonly Vector3[] lastHullPts = new Vector3[4];
        bool hasHullPts;
        void FieldHull(bool under, float dt)
        {
            var f = F;
            float v = hasLastBoat ? Mathf.Abs(boat.Speed) : 0f;
            var tr = boat.transform;
            for (int i = 0; i < 4; i++)
            {
                bool bow = i < 2;
                float s = (i & 1) == 0 ? -1f : 1f;
                var w = bow ? p.bow : p.stern;
                Vector3 local = bow ? new Vector3(s * halfBeam * w.across, 0f, bowZ - w.along) : new Vector3(s * halfBeam * w.across, 0f, sternZ + w.along);
                Vector3 at = tr.TransformPoint(local);
                if (under && hasHullPts && v > 0.05f && dt > 0f && Flat(at - lastHullPts[i]).sqrMagnitude < 1f)
                {
                    float k = (bow ? f.bowStrength : f.sternStrength) * Mathf.Min(v, 8f) * dt;
                    WaterRipples.StampLine(lastHullPts[i], at, bow ? f.bowRadius : f.sternRadius, k);
                }
                lastHullPts[i] = at;
            }
            hasHullPts = true;
        }

        // (2026-12-01) the ripple field: a press along both sides of the hull (bow to stern), `k` deep
        void FieldHullSides(float k)
        {
            if (k == 0f) return;
            var tr = boat.transform;
            for (int s = -1; s <= 1; s += 2)
                WaterRipples.StampLine(tr.TransformPoint(new Vector3(s * halfBeam, 0f, bowZ * 0.85f)), tr.TransformPoint(new Vector3(s * halfBeam, 0f, sternZ * 0.85f)), F.hullRadius, k);
        }

        void Wave(BoatFxWave w, Kind kind, bool under, float speed, float moved, float endZ, float inward, ref float acc)
        {
            if (!w.enabled || !under || speed < w.minSpeed) { acc = 0f; return; }
            acc += moved;
            if (acc < Mathf.Max(0.05f, w.spacing)) return;
            acc = 0f;
            float k = Mathf.Clamp01((speed - w.minSpeed) / Mathf.Max(0.01f, w.fullSpeed - w.minSpeed));
            float size = Mathf.Lerp(w.slowSize, 1f, k);
            Vector3 f = BoatFwd;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 local = new Vector3(s * halfBeam * w.across, 0f, endZ + inward * w.along);
                Vector3 at = boat.transform.TransformPoint(local);
                Vector3 dir = Quaternion.Euler(0f, s * w.angle, 0f) * f;
                Emit(kind, s, at, dir * w.drift * Mathf.Lerp(0.5f, 1f, k), w.damping, Yaw(dir), Mathf.Lerp(0.35f, 1f, k), size, 1f);
            }
        }

        void Idle(float t, float dt)
        {
            var id = p.idle;
            float y = boat.transform.position.y, vy = (y - lastBoatY) / dt;
            bool trough = lastBoatVy < -1e-4f && vy >= 0f;
            lastBoatY = y; lastBoatVy = vy;
            var st = boat.state;
            // (2026-12-01) the ripple field: the hull rising and settling presses the water along its sides (the boat at
            // rest breathes); going down presses down
            if (st != Boat.State.Aground && !Falling && Mathf.Abs(vy) < 3f) FieldHullSides(-vy * F.bobStrength * dt);
            bool ok = id.enabled && st != Boat.State.Aground && (st != Boat.State.Docked || id.whenDocked) && Mathf.Abs(boat.Speed) < id.maxSpeed && !Falling;
            if (!ok) return;
            float since = t - lastIdle;
            bool go = (trough && since > id.interval * 0.6f && Rand() < id.chance) || since > id.interval * 1.6f;
            if (!go) return;
            lastIdle = t;
            Emit(Kind.Idle, 0, boat.transform.position, Vector3.zero, 0f, BoatYaw, 1f, Mathf.Lerp(0.9f, 1.1f, Rand()), id.aspect);
        }

        /// <summary>Boat.Bumped: point (world, at the water), normal (into the water, flat, unit), strength 0..1.</summary>
        public void OnBumped(Vector3 point, Vector3 normal, float strength) => Bump(point, normal, strength);

        /// <summary>A bump's marks (also for BoatShots when Boat has no Bumped event yet).</summary>
        public void Bump(Vector3 point, Vector3 normal, float strength)
        {
            var b = p.bump;
            if (!p.general.enabled || boat == null) return;
            float t = Time.time;
            if (strength < b.minStrength || t - LastBumpTime < b.cooldown) return;
            LastBumpTime = t;
            float k = Mathf.Clamp01(strength);
            // (2026-12-01) the ripple field: a hard press at the point of contact and along both sides of the hull
            WaterRipples.Stamp(point, F.bumpRadius, F.bumpStrength * k);
            FieldHullSides(F.bumpHull * k);
            if (!b.enabled) return;
            float size = Mathf.Lerp(b.weakSize, 1f, k);
            Vector3 n = Flat(normal); n = n.sqrMagnitude > 1e-6f ? n.normalized : BoatRight;
            Emit(Kind.BumpPoint, 0, point, Vector3.zero, 0f, Yaw(n), k, size, 1f);
            if (b.hullRing) Emit(Kind.BumpHull, 0, boat.transform.position, Vector3.zero, 0f, BoatYaw, k, size, b.hullAspect);
        }

        void Emit(Kind kind, int side, Vector3 at, Vector3 v0, float damp, float yaw, float k, float size, float aspect)
        {
            at.y = waterY;
            v0.y = 0f;
            int cap = Mathf.Max(16, p.general.maxStamps);
            while (stamps.Count >= cap) stamps.RemoveAt(0);
            stamps.Add(new Stamp { kind = kind, p0 = at, v0 = v0, damp = damp, born = Time.time, yaw = yaw, seed = Rand(), k = k, size = size, aspect = aspect });
            string name = KindName[(int)kind];
            counts.TryGetValue(name, out int c); counts[name] = c + 1;
            if (p.general.logMarks) Debug.Log($"[BoatWater] {Time.time:0.000} {name} side {side} at {at}");
            Emitted?.Invoke(name, side, at);
        }

        Vector3 BoatFwd { get { var f = boat.transform.forward; f.y = 0f; return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward; } }
        Vector3 BoatRight { get { var f = BoatFwd; return new Vector3(f.z, 0f, -f.x); } }
        float BoatYaw => Yaw(BoatFwd);
        static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        float Rand() => (float)rng.NextDouble();
        BoatFxField F => p.field;

        // ------------------------------------------------------------------ drawing

        bool Enabled(Kind k)
        {
            switch (k)
            {
                case Kind.Catch: return p.@catch.enabled;
                case Kind.Pull: return p.pull.enabled;
                case Kind.Release: return p.release.enabled;
                case Kind.Drip: return p.drip.enabled;
                case Kind.Bow: return p.bow.enabled;
                case Kind.Stern: return p.stern.enabled;
                case Kind.BumpPoint: return p.bump.enabled;
                case Kind.BumpHull: return p.bump.enabled && p.bump.hullRing;
                default: return p.idle.enabled;
            }
        }

        float Strength(Kind k)
        {
            switch (k)
            {
                case Kind.Catch: return p.@catch.strength;
                case Kind.Pull: return p.pull.strength;
                case Kind.Release: return p.release.strength;
                case Kind.Drip: return p.drip.strength;
                case Kind.Bow: return p.bow.strength;
                case Kind.Stern: return p.stern.strength;
                case Kind.BumpPoint: case Kind.BumpHull: return p.bump.strength;
                default: return p.idle.strength;
            }
        }

        BoatRingLook Ring(Kind k)
        {
            switch (k)
            {
                case Kind.Catch: return p.@catch.look;
                case Kind.Release: return p.release.look;
                case Kind.Drip: return p.drip.look;
                case Kind.BumpPoint: return p.bump.point;
                case Kind.BumpHull: return p.bump.hull;
                case Kind.Idle: return p.idle.look;
                default: return null;
            }
        }

        BoatArcLook Arc(Kind k) => k == Kind.Pull ? p.pull.look : k == Kind.Bow ? p.bow.look : k == Kind.Stern ? p.stern.look : null;

        static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x); }
        static float Envelope(float age, float x, float fadeIn, float fadePower) =>
            Mathf.SmoothStep(0f, 1f, fadeIn > 1e-4f ? age / fadeIn : 1f) * Mathf.Pow(Mathf.Clamp01(1f - x), Mathf.Max(0.05f, fadePower));

        static Vector4 Lin(Color c) { var l = c.linear; return new Vector4(l.r, l.g, l.b, 1f); }

        void Draw(float t)
        {
            // drop the dead (the longest life among the looks bounds every kind)
            stamps.RemoveAll(s => t - s.born > Life(s.kind) || t < s.born - 1f);
            if (mat == null || quad == null || stamps.Count == 0 || !p.general.enabled) return;
            Camera cam = Game.I != null && Game.I.cam != null ? Game.I.cam.Cam : null;
            if (cam == null) cam = Camera.main;
            // (2026-12-01) the line marks x field.lineShare: the real ripples are in the water's ripple field now
            float master = p.general.strength * Mathf.Clamp01(p.field.lineShare);
            if (master <= 0f) return;
            Color gTint = p.general.gorgeTint, gDark = p.general.gorgeDark;
            int n = 0, batch = 0;
            Vector3 lo = Vector3.one * 1e9f, hi = -Vector3.one * 1e9f;
            foreach (var s in stamps)
            {
                if (!Enabled(s.kind)) continue;
                float age = t - s.born;
                Vector3 pos = s.p0 + (s.damp > 1e-4f ? s.v0 * ((1f - Mathf.Exp(-s.damp * age)) / s.damp) : s.v0 * age);
                Vector4 a, b, c; Color col, dk; float darkA, ext, extZ;
                var ring = Ring(s.kind);
                if (ring != null)
                {
                    float x = age / Mathf.Max(0.01f, ring.life);
                    if (x >= 1f) continue;
                    float alpha = ring.alpha * Strength(s.kind) * master * s.k * Envelope(age, x, ring.fadeIn, ring.fadePower);
                    if (alpha < 0.002f) continue;
                    float r = (ring.radius + ring.spread * EaseOut(x)) * s.size;
                    float w = ring.width * (1f + ring.widthGrow * x);
                    int rings = Mathf.Clamp(ring.rings, 1, 3);
                    a = new Vector4(0f, r, alpha, s.seed);
                    b = new Vector4(w, rings, ring.ringGap, Mathf.Clamp(ring.breakShare, 0f, 0.8f));
                    c = new Vector4(ring.ringFade, s.aspect, 0f, 0f);
                    col = ring.colour; dk = ring.dark; darkA = ring.darkAlpha;
                    ext = (r * (1f + ring.ringGap * (rings - 1)) + w * 4f) * 2f;
                    extZ = ext * Mathf.Max(0.05f, s.aspect);
                }
                else
                {
                    var arc = Arc(s.kind);
                    float x = age / Mathf.Max(0.01f, arc.life);
                    if (x >= 1f) continue;
                    float alpha = arc.alpha * Strength(s.kind) * master * s.k * Envelope(age, x, arc.fadeIn, arc.fadePower);
                    if (alpha < 0.002f) continue;
                    float len = (arc.length + arc.lengthGrow * EaseOut(x)) * s.size;
                    float curv = Mathf.Max(0f, arc.curvature * (1f - Mathf.Clamp01(arc.straighten) * x)) / Mathf.Max(0.2f, s.size);
                    float w = arc.width * (1f + arc.widthGrow * x);
                    a = new Vector4(1f, 0f, alpha, s.seed);
                    b = new Vector4(w, Mathf.Clamp(arc.pieces, 1, 3), len, Mathf.Clamp(arc.breakShare, 0f, 0.8f));
                    c = new Vector4(curv, 1f, 0f, 0f);
                    col = arc.colour; dk = arc.dark; darkA = arc.darkAlpha;
                    // an arc whose apex is at the origin bulging to +z: it reaches back (-z) by its sagitta; across, never
                    // further than half its length (the quad is centred on the apex, so it is sized for the larger side)
                    float half = len * 0.5f;
                    float sag = curv > 1e-3f ? (1f - Mathf.Cos(Mathf.Min(half * curv, Mathf.PI))) / curv : 0f;
                    ext = (half + w * 4f) * 2f;
                    extZ = (sag + w * 4f) * 2f;
                }
                c.z = darkA;
                // the gorge: its own tint on the stroke, its own dark line
                Color cUse = Color.Lerp(col, col * gTint, space), dUse = Color.Lerp(dk, gDark, space);
                mats[n] = Matrix4x4.TRS(pos, Quaternion.Euler(0f, s.yaw, 0f), new Vector3(ext, 1f, extZ));
                va[n] = a; vb[n] = b; vc[n] = c; vd[n] = Lin(cUse); ve[n] = Lin(dUse);
                float e = Mathf.Max(ext, extZ) * 0.5f;
                lo = Vector3.Min(lo, pos - Vector3.one * e); hi = Vector3.Max(hi, pos + Vector3.one * e);
                n++;
                if (n == Batch) { Submit(cam, n, batch++, lo, hi); n = 0; }
            }
            if (n > 0) Submit(cam, n, batch, lo, hi);
        }

        float Life(Kind k)
        {
            var r = Ring(k);
            return r != null ? r.life : Arc(k).life;
        }

        void Submit(Camera cam, int n, int batch, Vector3 lo, Vector3 hi)
        {
            while (blocks.Count <= batch) blocks.Add(new MaterialPropertyBlock());
            var mpb = blocks[batch];
            mpb.Clear();
            mpb.SetVectorArray("_StA", va); mpb.SetVectorArray("_StB", vb); mpb.SetVectorArray("_StC", vc);
            mpb.SetVectorArray("_StD", vd); mpb.SetVectorArray("_StE", ve);
            var rp = new RenderParams(mat)
            {
                camera = cam,
                matProps = mpb,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds((lo + hi) * 0.5f, (hi - lo) + Vector3.one),
            };
            Graphics.RenderMeshInstanced(rp, quad, 0, mats, n);
        }
    }
}
