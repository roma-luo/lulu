using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lulu
{
    /// <summary>
    /// The stream's real light (Docs/RIVER_PORT_PLAN.md §11, 2026-11-22). Roma: the stream's shapes, assets, layout and flow
    /// stay; its rendering, colour and light go the way of chapter 1 (PAINTERLY_RECIPE §9): a real sun with lit and shaded
    /// sides, cast shadows, light through the leaves, air. The numbers are the Blender stream's (scene_underwater.py --stream:
    /// STREAM over its LOOK block; cycles_kit.py thin() / solid() / fog()), which Roma passed for Unity.
    ///
    /// What this does, every LateUpdate (after TimeOfDay has set the hour), mixed in by `Lit` (0..1, faded over `fade`
    /// seconds in and out of the river chapter; 0 = the flat paint, exactly as before):
    ///   · the river shaders' globals (_LuluRiverLit and _River*: LuluRiver.hlsl, LuluRiverLight.hlsl);
    ///   · TimeOfDay's one sun (Boot's, CLAUDE.md §4: nothing is added, it is steered the way the chapter 1 director steers it)
    ///     turned to the stream's sun, with its URP shadows on: the leaves' shadows fall on the water, the bank and the boat;
    ///   · a Volume of its own (no tonemapping, no bloom, the exposure; as chapter 1, RECIPE 9.7), PostFX's base vignette,
    ///     the brush radius, the sky the camera sees, the old toon shader's shadow colour (Lulu, the boat).
    /// RiverLife reads `Lit` and the shadow / hero / darks numbers below.
    ///
    /// Tuning without a new build: Lulu.exe -river-tune "&lt;absolute path&gt;.json" (a flat JSON object, // comments allowed;
    /// the default file is Tools/river/river_tune.json). The file is read at start and again whenever it changes on disk
    /// (looked at once a second), so a running game can be tuned. -river-tune-dump "&lt;path&gt;" writes every name and value.
    /// -river-light flat|real overrides `realLight`.
    /// </summary>
    [DefaultExecutionOrder(2000)]       // (11.13) after LuluCamera: whether the camera is under the water this frame
    public class RiverLight : MonoBehaviour
    {
        public static RiverLight Current;
        /// <summary>0 = the flat paint, 1 = the real light (eased). 0 when no river is loaded.</summary>
        public static float Lit => Current != null ? Current.lit : 0f;
        /// <summary>The switch itself (not eased): the real light is chosen.</summary>
        public static bool RealOn => Current != null && Current.F("realLight") > 0.5f;

        float lit;
        /// <summary>(§11.8) The river laid out the real goldfish (RiverLife sets it): the water lets them show through.</summary>
        public static bool realFishOn;
        string tunePath; System.DateTime tuneStamp; float nextLook;
        readonly Dictionary<string, float[]> P = new Dictionary<string, float[]>();
        readonly HashSet<string> overridden = new HashSet<string>();
        Volume vol; Tonemapping tone; Bloom bloomFx; ColorAdjustments color;
        float savedShadowDistance = -1f, savedVignette = -1f;

        // ---------------------------------------------------------------- the defaults (the Blender stream)
        // Colours are as on screen (sRGB), like the LOOK block; they are made linear here. Cycles' sun of strength S lights a
        // white diffuse face square to it to S / pi: that division is done here (sun.strength stays Blender's number).
        static readonly (string name, float[] v, string what)[] Defaults =
        {
            ("realLight", new[] { 1f }, "1 = the real light, 0 = the flat paint (as before)"),
            ("fade", new[] { 1.5f }, "seconds the switch takes in and out of the river chapter"),
            // the sun
            ("sun.elevation", new[] { 40f }, "degrees above the horizon (STREAM SUN_ELEV)"),
            ("sun.azimuth", new[] { 25f }, "degrees from the way the boat goes (+z) towards +x (STREAM SUN_AZ: from +y towards +x)"),
            ("sun.strength", new[] { 4.5f }, "Cycles W/m2 (SUN_STRENGTH); the shaders get strength / pi"),
            ("sun.colour", new[] { 1.0f, 0.95f, 0.80f }, "sRGB (SUN_COLOUR)"),
            ("sun.plant_k", new[] { 1f }, "x the sun on the river's own shaders (leaves, stems, petals, bank, water)"),
            ("sun.unity_k", new[] { 1f }, "x the URP light (intensity = strength / pi x this): Lulu, the boat, the dog (Lulu/Toon)"),
            // the sky as light
            ("sky.top", new[] { 0.50f, 0.72f, 0.95f }, "sRGB, the sky overhead (DESC_SKY_TOP)"),
            ("sky.horizon", new[] { 0.80f, 0.90f, 0.95f }, "sRGB, at the horizon (DESC_SKY_HORIZON)"),
            ("sky.light", new[] { 1.2f }, "how strongly the sky lights things (STREAM DESC_SKY_LIGHT)"),
            ("sky.up_mix", new[] { 0.6f }, "a face looking up sees this much top against horizon"),
            ("sky.ground", new[] { 0.30f, 0.50f, 0.45f }, "sRGB, the light from below (water and bank bounce)"),
            ("sky.ground_light", new[] { 0.35f }, "its strength"),
            ("sky.cover_on", new[] { 1f }, "1 = the sky's light is taken away under the leaves (from the darks' map: the highest leaf over a spot)"),
            ("sky.cover", new[] { 0.3f }, "share of the sky's light left under a leaf (Cycles' roof does this by itself)"),
            ("sky.cover_tint", new[] { 0.55f, 0.85f, 0.75f }, "sRGB, the colour of what is left (sky through leaves; STREAM LEAF_SHADOW_TINT is blue-green)"),
            ("sky.cover_margin", new[] { 0.45f }, "m a leaf must be over a point before it counts"),
            ("sky.cover_soft", new[] { 0.6f }, "m over which it comes in"),
            ("sky.seen_on", new[] { 1f }, "1 = the sky the camera sees is set to the two below (0 = TimeOfDay's)"),
            ("sky.seen_top", new[] { 0.50f, 0.72f, 0.95f }, "sRGB, the seen sky overhead"),
            ("sky.seen_horizon", new[] { 0.80f, 0.90f, 0.95f }, "sRGB, at the horizon"),
            // shadows
            ("shadow.strength", new[] { 1f }, "how much the cast shadows count on the river's shaders (0 none .. 1)"),
            ("shadow.offset", new[] { 0.06f }, "m the shadow lookup moves out of a sheet on its sunny side (no self shadow)"),
            ("shadow.along", new[] { 0.02f }, "m it moves along the sun's direction"),
            ("shadow.range", new[] { 45f }, "m along the river round the camera within which leaves cast shadows"),
            ("shadow.near", new[] { 1f }, "NEAR leaves cast (1/0)"), ("shadow.low", new[] { 1f }, "LOW leaves cast"),
            ("shadow.mid", new[] { 1f }, "MID leaves (and the roof) cast"), ("shadow.tall", new[] { 1f }, "TALL leaves cast"),
            ("shadow.far", new[] { 0f }, "FAR leaves cast"), ("shadow.old", new[] { 1f }, "the old hanging leaves cast"),
            ("shadow.pad", new[] { 0f }, "the pads cast"),
            ("shadow.stems", new[] { 0f }, "the leaves' stems cast"), ("shadow.heads", new[] { 0f }, "flowers, buds, seed heads and their stems cast"),
            ("shadow.distance", new[] { 90f }, "URP shadow distance in m while on the river (0 = leave the project's)"),
            // (2nd pass, Roma: the light does not match the Blender picture) soft shadows: a disc of taps across the sun's direction
            ("shadow.soft", new[] { 0.04f }, "penumbra radius (m) right at the leaf that throws it"),
            ("shadow.soft_k", new[] { 0.12f }, "+ m of radius per m the leaf over the point is above it (from the darks' map): the roof's shadow on the water is wide and soft"),
            ("shadow.soft_max", new[] { 0.6f }, "the most the radius can be (m)"),
            ("shadow.taps", new[] { 8f }, "lookups per pixel (1 = the hard one-tap shadow of the first pass; up to 16)"),
            // a soft turn from lit to unlit, and the normals pulled to one per sheet (one soft gradient per leaf)
            ("leaf.wrap", new[] { 0.5f }, "how far the light reaches round past the edge of the lit side (0 = Lambert: a hard terminator)"),
            ("leaf.flatten", new[] { 0.35f }, "the leaf's normals pulled this far to its own mean normal (0 = the mesh's; 1 = one flat light per leaf)"),
            ("stem.wrap", new[] { 0.4f }, "as leaf.wrap, for stems, grass, cattails"),
            ("flower.wrap", new[] { 0.6f }, "as leaf.wrap, for petals"),
            ("flower.flatten", new[] { 0.6f }, "petals' normals pulled to the head's up"),
            ("flower.key_soft", new[] { 0.4f }, "how softly the petals' three painted key colours (inner cream, outer coral, heart) blend into each other (0 = hard blocks, as the flat paint)"),
            ("bank.wrap", new[] { 0.2f }, "as leaf.wrap, for the bank and seed heads"),
            ("leaf.face_soft", new[] { 0.3f }, "band (cos of the angle to the eye) over which a leaf turning its other side to the eye changes light softly (0 = a hard switch per triangle)"),
            ("stem.face_soft", new[] { 0.3f }, "as leaf.face_soft, for stems, grass, cattails"),
            ("flower.face_soft", new[] { 0.4f }, "as leaf.face_soft, for petals (a curled petal tip was a stair-stepped dark patch)"),
            // the dark under the roof: deepening with depth, and the light bounced into it
            ("sky.cover_depth", new[] { 0.4f }, "m under the roof for ~63 % of sky.cover (the dark deepens towards the stems and the bank; 0 = all at once as in the first pass)"),
            ("bounce.leaf", new[] { 0.70f, 0.90f, 0.35f }, "sRGB, the lit leaves' light bounced down under the roof"),
            ("bounce.leaf_k", new[] { 0.15f }, "its strength (x how far under the roof)"),
            ("bounce.water", new[] { 0.30f, 0.62f, 0.58f }, "sRGB, the water's light bounced up onto what is near it"),
            ("bounce.water_k", new[] { 0.15f }, "its strength"),
            ("bounce.water_height", new[] { 1.5f }, "m over the water over which it fades (~63 %)"),
            // thin sheets (cycles_kit.thin(): diffuse + translucent; a share of the light passes on shadow rays, tinted)
            ("leaf.trans", new[] { 0.72f }, "LEAF_TRANS: share of the light through a leaf against what it reflects"),
            ("leaf.mix", new[] { 0.35f }, "STREAM LEAF_TRANS_MIX: how far the light through goes from the leaf's colour to leaf.tint"),
            ("leaf.gain", new[] { 1.5f }, "LEAF_TRANS_GAIN: brightness of the light through"),
            ("leaf.tint", new[] { 0.80f, 0.92f, 0.22f }, "sRGB, LEAF_TRANS_TINT"),
            ("leaf.pass", new[] { 0.15f }, "LEAF_SHADOW_PASS: share of the sun a leaf's shadow lets through"),
            ("leaf.pass_tint", new[] { 0.40f, 0.85f, 0.70f }, "sRGB, STREAM LEAF_SHADOW_TINT: its colour"),
            ("leaf.own", new[] { 0f }, "share of the leaf's painted colour shown unlit (0 = Blender)"),
            ("leaf.veins", new[] { 18f }, "LEAF_VEINS"), ("leaf.vein_dark", new[] { 0.55f }, "LEAF_VEIN_DARK (0 = none)"),
            ("leaf.vein_width", new[] { 0.06f }, "LEAF_VEIN_WIDTH"),
            ("stem.trans", new[] { 0.45f }, "STEM_TRANS (the leaves' tint, mix and gain; stem.mix / stem.gain to differ)"),
            ("stem.mix", new[] { 0.35f }, "as leaf.mix"), ("stem.gain", new[] { 1.5f }, "as leaf.gain"),
            ("stem.pass", new[] { 0.075f }, "LEAF_SHADOW_PASS x 0.5"), ("stem.own", new[] { 0f }, "unlit share"),
            ("flower.trans", new[] { 0.80f }, "FLOWER_TRANS"), ("flower.mix", new[] { 0.5f }, "FLOWER_TRANS_MIX"),
            ("flower.gain", new[] { 1.6f }, "STREAM FLOWER_TRANS_GAIN"), ("flower.tint", new[] { 1.0f, 0.66f, 0.70f }, "sRGB, STREAM FLOWER_TRANS_TINT"),
            ("flower.pass", new[] { 0.55f }, "FLOWER_SHADOW_PASS"), ("flower.pass_tint", new[] { 1.0f, 0.55f, 0.55f }, "sRGB, FLOWER_SHADOW_TINT"),
            ("flower.own", new[] { 0f }, "unlit share"),
            ("bank.albedo_k", new[] { 1f }, "x the painted bank's colour as albedo"), ("bank.own", new[] { 0f }, "unlit share of bank (and seed heads)"),
            ("seed.albedo_k", new[] { 1f }, "x the seed heads' colour"),
            // air
            ("air.amount", new[] { 0.45f }, "STREAM AIR"), ("air.start", new[] { 7f }, "AIR_START m"), ("air.dist", new[] { 22f }, "AIR_DIST m"),
            ("air.colour", new[] { 0.72f, 0.92f, 0.66f }, "sRGB, AIR_COLOUR (high up)"), ("air.low", new[] { 0.20f, 0.46f, 0.44f }, "sRGB, STREAM AIR_LOW (at the water)"),
            ("air.low_top", new[] { 3f }, "AIR_LOW_TOP m over the water"),
            ("air.old_k", new[] { 0f }, "how much of the old canopy air (TimeOfDay) is kept on top (0 = none)"),
            ("air.water_k", new[] { 1f }, "the water's share of the air"),
            // water
            ("water.matte", new[] { 0.3f }, "STREAM DESC_WATER_SCATTER: share of matte murk lit by sun and sky"),
            ("water.murk", new[] { 0.45f, 0.74f, 0.70f }, "sRGB, STREAM DESC_WATER_MURK"),
            ("water.shadow", new[] { 0.55f }, "the painted water's brightness in a leaf's full shadow"),
            ("water.cover", new[] { 0.8f }, "... under the roof"),
            ("water.tint", new[] { 1f, 1f, 1f }, "sRGB, x the painted water in real light"),
            ("water.grain", new[] { 0.1f }, "the flat water's white grain in real light (x its own; 1 = as the flat paint)"),
            ("water.refl", new[] { 1f }, "the reflection of the leaves and flowers in real light (x its own)"),
            ("water.deep", new[] { 0.12f, 0.42f, 0.40f }, "sRGB, the deep still blue-green the water's own colour goes to (under the reflection)"),
            ("water.deep_k", new[] { 0.5f }, "how far (0 = the flat paint's milky turquoise)"),
            ("water.shadow_soft", new[] { 1.0f }, "x the shadow's penumbra on the water"),
            ("water.shadow_k", new[] { 0.85f }, "how much of a leaf's shadow lies on the water (0 none .. 1)"),
            // (§11.7, A) near leaves: in real light they shrink smoothly instead of dissolving into holes
            ("near.smooth", new[] { 1f }, "1 = near leaves / heads shrink about their navel and stems thin (clean edges); 0 = the old dissolve (holes)"),
            ("near.centre", new[] { 1.6f, 3.4f }, "m from the eye to the leaf's nearest edge: gone at x, whole at y, in the middle of the picture (where the boat is)"),
            ("near.edge", new[] { 0.5f, 1.3f }, "the same at the picture's edges (a leaf there stays a frame)"),
            ("near.min_scale", new[] { 0f }, "the smallest a near leaf shrinks to (share of its size)"),
            ("near.reach", new[] { 0.9f }, "share of a leaf's radius that counts for its nearest edge"),
            ("near.soft", new[] { 1f }, "the ease's shape: 1 = smoothstep; up = it stays fuller longer and goes later and faster"),
            // (§11.7, B) the light bands across the water were the flat water's pale streaks
            ("water.streaks", new[] { 0f }, "the flat water's pale horizontal streaks in real light (x its own; they were the light bands across the water)"),
            ("water.strokes", new[] { 1f }, "the flat water's pale strokes along the stream in real light (x its own)"),
            // (§11.7, C) Lulu/Toon (the boat, Lulu, the dog, cypresses, rocks): the stream's soft shadow and air
            ("toon.soft", new[] { 1f }, "how far Lulu/Toon's cast shadow is the stream's soft one (0 = URP's hard one)"),
            ("toon.soft_k", new[] { 1f }, "x its penumbra radius"),
            ("toon.air", new[] { 1f }, "how far Lulu/Toon takes the stream's air (0 = the old air: far cypresses stand out)"),
            // (§11.7, U2) the banks rise and fall (Blender BANK_ROLL; --stream 1.1). Read when the river is laid out (chapter start):
            // editing them in a running game does nothing until the river loads again
            ("roll.on", new[] { 1f }, "1 = humps on the banks; 0 = flat as before"),
            ("roll.height", new[] { 1.1f }, "m: their height (BANK_ROLL; dips go to a fifth of it)"),
            ("roll.size", new[] { 3.2f }, "m: their size (BANK_ROLL_SIZE: a hump is about three times this across)"),
            ("roll.from", new[] { 0.5f }, "m past the shore line where they begin (BANK_ROLL_FROM; the mud shelf at the water stays)"),
            // (§11.8, U3) the goldfish in the water (river_goldfish_a / _c, Lulu/RiverFish). The schools are laid out when the river
            // loads (as roll.*: restart to change fish.real / count / schools / length / depth / spread); the look is live
            ("fish.real", new[] { 1f }, "1 = the generated goldfish under the water; 0 = the old flat fish on it"),
            ("fish.schools", new[] { 90f }, "schools along the whole stream"),
            ("fish.count", new[] { 14f, 26f }, "fish in a school (FISH3D_COUNT)"),
            ("fish.length", new[] { 0.34f, 0.46f }, "m nose to tail: a school's size is drawn from this, each fish within 12 % (FISH3D_LEN)"),
            ("fish.depth", new[] { 0.05f, 0.3f }, "(11.9) m under the surface: the shallow layer"),
            ("fish.depth_mid", new[] { 0.4f, 0.8f }, "m: the middle layer"),
            ("fish.depth_deep", new[] { 0.9f, 1.6f }, "m: the deep layer (where the bed is shallower the fish keep above it)"),
            ("fish.layers", new[] { 0.5f, 0.3f, 0.2f }, "the goldfish schools' shares of the shallow / middle / deep layers"),
            ("koi.layers", new[] { 0.15f, 0.45f, 0.4f }, "the koi schools' shares of them"),
            ("fish.depth_jitter", new[] { 0.08f }, "m a fish strays up or down from its school's band"),
            ("fish.mix", new[] { 0.30f, 0.30f, 0.25f, 0.15f }, "shares of the schools: goldfish a (red, orange, white), goldfish c (white, red), yellow koi, white koi with black and orange"),
            ("fish.hero", new[] { 2f }, "extra schools at every sound of the stream: the first a goldfish school (shallow), the second a koi school (the top of the middle layer), the kinds in turn; so the close-ups and the slow passes have fish to see and tell apart"),
            ("fish.strays", new[] { 120f }, "(11.10, at load) single fish and loose twos and threes between the schools: how many fish in all"),
            ("fish.stray_group", new[] { 1f, 3f }, "(at load) fish in a stray group"),
            ("fish.stray_koi", new[] { 0.5f }, "(at load) share of the strays that are koi (big fish swim alone)"),
            ("fish.stray_pause", new[] { 0.3f, 1f }, "(at load) how much a stray stops now and then (1 = it stands still for a while each loop)"),
            ("fish.loose", new[] { 0.1f }, "(at load) share of a school's fish that fall out of the formation a little"),
            ("fish.loose_dist", new[] { 0.8f, 1.2f }, "(at load) m they fall out to the side, and behind"),
            ("drop.gap", new[] { 1f }, "(11.11, at load) 1 = the gap in the roof over the drop stretch (Lulu comes down through it)"),
            ("drop.gap_r", new[] { 7.5f }, "(at load) m: its mean radius round RiverCourse.DropPoint (Blender GAP_R)"),
            ("drop.gap_irreg", new[] { 0.38f }, "(at load) how ragged its outline is (GAP_IRREG)"),
            ("drop.gap_reach", new[] { 0.35f }, "(at load) share of a leaf's radius that counts (GAP_REACH: leaves hang in over the edge)"),
            ("drop.gap_tall_r", new[] { 7f }, "(11.18, at load) m: every great high leaf (the lid, MTall) whose middle is this near the drop point goes (0 = none)"),
            ("drop.gap_pad_r", new[] { 0f }, "(11.17, at load) m round the drop point where the pads lying on the water are taken out too (0 = they stay)"),
            ("drop.gap_min_z", new[] { 1.0f }, "(at load) m: only leaves and heads higher than this over the water are taken out (GAP_MIN_Z)"),
            ("water.abyss", new[] { 0.04f, 0.22f, 0.24f }, "(11.11) sRGB: the deep water's colour (where the bed is far down)"),
            ("water.abyss_k", new[] { 0.6f }, "how far the deep water goes to it"),
            ("water.abyss_depth", new[] { 2.5f }, "m of depth for ~63 % of that"),
            // (11.13) under the water (the Blender under-water picture: scene_underwater.py LOOK block); live
            ("under.on", new[] { 1f }, "1 = the camera under the water sees the under-water picture"),
            // (11.14) ripples from below, the top's things less fogged, leaves lit through from below, the shafts
            ("under.ripple_k", new[] { 0.25f }, "ripples and the wake seen from below: faint bright lines on the top (0 = none)"),
            ("under.top_fog", new[] { 0.5f }, "x the fog on things over the water seen through the top (the leaves keep their light through)"),
            ("under.leaf_through", new[] { 1.3f }, "leaves seen from below under the water: their light through (x)"),
            ("under.leaf_mix", new[] { 0.85f }, "how much of that instead of their lit colour"),
            ("under.ring_pads", new[] { 16f }, "(11.20, at load) small pads on stems round the drop point (the reference's round pads round the opening); 0 = none"),
            ("under.ring_pads_r", new[] { 2.2f, 6.5f }, "(at load) m from the drop point: nearest, farthest"),
            ("under.ring_pads_size", new[] { 0.22f, 0.5f }, "(at load) m: their radius, smallest, largest"),
            ("under.pad_through", new[] { 0.42f }, "(11.20) the pads lying on the water seen from below: how bright (the reference: dark olive discs against the bright top; the leaves standing over the water keep under.leaf_through). 0 = as the other leaves"),
            ("under.ray_count", new[] { 7f }, "shafts of light from the gap (0 = none, up to 16)"),
            ("under.ray_k", new[] { 0.22f }, "their strength"),
            ("under.ray_colour", new[] { 0.62f, 1.0f, 0.86f }, "sRGB: their colour"),
            ("under.ray_width", new[] { 0.35f }, "m: half a shaft's width at the top"),
            ("under.ray_spread", new[] { 2.2f }, "how much wider it gets by its end (x)"),
            ("under.ray_len", new[] { 8f }, "m: how far down along the sun a shaft reaches (fading all the way)"),
            ("under.ray_from", new[] { 0.6f }, "x the gap's radius: where on the top the shafts start"),
            ("under.ray_sway", new[] { 3f }, "degrees each sways, slowly"),
            // (11.14) S04 the orange fireflies out of the flower, under the boat (read when it starts)
            ("fire.count", new[] { 14f }, "orange fireflies out of the flower (the swarm's own: the jump-in's are reused)"),
            ("fire.colour", new[] { 1.0f, 0.55f, 0.18f }, "sRGB: their light (and the lamps')"),
            ("fire.brightness", new[] { 1.0f }, "their brightness (x the swarm's)"),
            ("fire.heart_boost", new[] { 1.2f }, "the heart flares while they come out (x)"),
            ("fire.heart_k", new[] { 1.5f }, "the flower's heart lighting up: lamp intensity"),
            ("fire.heart_range", new[] { 1.6f }, "m: its reach"),
            ("fire.heart_time", new[] { 1.2f }, "s it takes to light"),
            ("fire.emerge_time", new[] { 1.6f }, "s they take to come out from between the petals, one after another"),
            ("fire.emerge_speed", new[] { 0.5f }, "m/s coming out"),
            ("fire.orbit_time", new[] { 4f }, "s for once round him"),
            ("fire.gather_r", new[] { 0.45f }, "m: how wide they gather under the boat (x1.6 along it)"),
            ("fire.gather_speed", new[] { 1.4f }, "m/s up to the boat"),
            ("fire.gather_time", new[] { 3f }, "s the boat's bottom takes to light up"),
            ("under.stem_above", new[] { 0.35f }, "stems and reeds out of the water seen from below: how much of their sunlit colour (a dark shape against the top)"),
            ("under.obj_cap", new[] { 0.3f }, "the most light (luminance, linear) a thing under the water keeps of its own before the water"),
            ("fall.petal_root", new[] { 0.15f }, "a petal's root under the water: its share of light (the tip has all)"),
            // (11.19) the top seen from below: ripples (live)
            ("under.rip_scale", new[] { 2.2f }, "the ripples' size: per m (up = smaller, more of them)"),
            ("under.rip_stretch", new[] { 1.7f }, "how drawn out each is along its wave (1 = round)"),
            ("under.rip_dir", new[] { 20f }, "degrees: the main way the waves run (on the top, from +x towards +z)"),
            ("under.rip_turn", new[] { 70f }, "degrees: the second layer turned from the first"),
            ("under.rip_drift", new[] { 0.25f }, "m/s they drift"),
            ("under.rip_thr", new[] { 0.64f }, "0..1: how much of the top is a ripple (up = fewer, smaller)"),
            ("under.rip_soft", new[] { 0.03f }, "their edges' softness (small = clean painted edges)"),
            ("under.rip_bite", new[] { 0.12f }, "m: how far the crescent is pushed out of its blob (the moon's thickness)"),
            ("under.rip_warp", new[] { 0.008f }, "how far the ripples bend what is seen through the top (the opening's edge goes ragged)"),
            ("under.rip_edge", new[] { 1.0f }, "the opening's edge: the dark crescents' strength"),
            ("under.rip_in", new[] { 0.12f }, "inside the opening: the faint dark marks' strength"),
            ("under.rip_out", new[] { 0.15f }, "on the dark water outside: the bright marks' strength"),
            ("under.rip_ring", new[] { 0.8f }, "x the gap's radius: where the opening's edge is (the ring of crescents)"),
            ("under.rip_ring_w", new[] { 0.22f }, "x the gap's radius: the ring's width"),
            ("under.rip_mid", new[] { 0.35f }, "x the gap's radius: nothing nearer the middle than this"),
            ("under.rip_far", new[] { 1.4f }, "x the gap's radius: gone by this far out"),
            // (11.19) the shafts: many thin ones round the opening's edge
            ("under.ray_ring", new[] { 1f }, "1 = the shafts start round the opening's edge (evenly, jittered); 0 = anywhere inside it (as before)"),
            ("under.ray_ring_jitter", new[] { 0.18f }, "how far a shaft's start strays from the ring (x its radius)"),
            ("under.ray_vary_w", new[] { 0.35f, 1.4f }, "a shaft's width: x under.ray_width, from .. to"),
            ("under.ray_vary_len", new[] { 0.5f, 1.15f }, "its length: x under.ray_len, from .. to"),
            ("under.ray_vary_k", new[] { 0.35f, 1.1f }, "its brightness: x under.ray_k, from .. to"),
            ("under.ray_stripes", new[] { 0f }, "thin light and dark lines along each shaft (0 = none, 2-3 = a few)"),
            ("under.ray_dist_comp", new[] { 1f }, "(11.23) 0..1: a shaft further from the eye is made wider and brighter by this much of the distance ratio (the near side's shafts no longer outshine the far side's)"),
            ("under.cattail_roots", new[] { 3f }, "(11.24, at load) stems from the bed up into each bank cattail clump standing in the deep water (0 = none)"),
            ("under.stem_cam_clear", new[] { 4.5f }, "(11.24, 11.28: 4.5 Roma) m: no pool stem (as drawn) passes nearer than this to the look-up camera (moved whole; 0 = off)"),
            ("under.stem_cam_path_clear", new[] { 1.0f }, "(11.27, at load) m: no pool stem (as drawn, bowed) nearer than this to the way the camera comes down into the look-up place (from the water's top; 0 = only the place itself)"),
            ("under.stem_orbit_clear", new[] { 1.5f }, "(11.28, at load) m: no pool stem (as drawn) nearer than this to the look-up camera's way round to her left (fall.orbit_*) and where it stops (0 = not looked at)"),
            ("under.stem_near_fade", new[] { 1.0f, 1.8f }, "(11.28) the camera under the water only: a stem whose nearest point is nearer than x m to it is not drawn, thinning away whole from y m (0, 0 = off; over the water never)"),
            ("under.pool_bare_top", new[] { 2f }, "(11.27, at load) the pool's bare stems (no pad), which end up to 0.6 m under the water: 0 as they were; 1 up to the water's top; 2 a small pad on each (in the boat's lane as 1)"),
            ("under.stem_lulu_clear", new[] { 1.0f }, "(11.25, at load) m at her distance: no pool stem in the look-up camera's sight of Lulu on her way down (its foot is moved; 0 = off)"),
            // (11.25) the bed and the pool's sides from under the water (live; all 0 = as before)
            ("under.ground_fog_min", new[] { 0f }, "the least of the water's colour on the bed and sides (0..1)"),
            ("under.ground_lift", new[] { 0f }, "the sides brighter near the top, in the opening's teal-green (x the up colour)"),
            ("under.ground_lift_h", new[] { 2.5f }, "m under the top that lift reaches (fading down)"),
            ("under.ground_deep", new[] { 0f }, "extra dark going down (0..1 at under.fog_depth)"),
            ("under.ground_mottle", new[] { 0f }, "unevenness on the lift and the dark (a slow mottle; breaks the straight edge of the lit part)"),
            ("under.ground_mottle_scale", new[] { 0.6f }, "its size: per m"),
            ("under.stem_lulu_pads", new[] { 1f }, "(11.25, at load) 1 = a stem whose pad holds it in her sight is moved with its pad (sideways on the water: changes the picture over the water a little); 0 = only feet"),
            ("under.near_off", new[] { 0f }, "(11.24) 1 = under the water nothing near the eye is thinned or dissolved (near.*). Off: it was not what cut the stems (that was their feet), and on, a stem right at the lens filled a corner"),
            ("under.stem_root_zone", new[] { 40f }, "(11.24, at load) m beyond the drop stretch within which every stem goes down to the bed (0 = only the pool)"),
            ("under.ray_fan", new[] { 7f }, "degrees the shafts fan apart from the sun's line"),
            // (11.23) out of the flower, one after another; round the flower and him; up to the boat in a string
            ("fire.emerge_gap", new[] { 0.5f }, "s between one and the next coming out of the heart"),
            ("fire.emerge_out", new[] { 0.9f }, "s each takes to come out (and light up)"),
            ("fire.emerge_r", new[] { 0.45f }, "m out from the heart it comes"),
            ("fire.orbit_r", new[] { 1.2f }, "m: the circle round the flower and him (each ±20 %)"),
            ("fire.orbit_turns", new[] { 1.3f }, "how many times round"),
            ("fire.rise", new[] { 1.4f }, "m they rise while they go round"),
            ("fire.chain_gap", new[] { 0.3f }, "s between one and the next leaving for the boat (a string, not a swarm)"),
            ("fire.size_under", new[] { 6.5f }, "under the water their size (x the swarm's orange size; was fire.size)"),
            ("fire.halo_under", new[] { 5f }, "and their halo (x their size)"),
            ("fire.size", new[] { 1.8f }, "under the water: their size (x the swarm's orange size)"),
            ("fire.halo", new[] { 4f }, "their soft halo (x their size; 0 = none)"),
            ("fire.halo_k", new[] { 0.22f }, "its brightness"),
            ("fire.glow_colour", new[] { 1.0f, 0.62f, 0.26f }, "sRGB: their warm light on the boat's bottom (amber)"),
            ("fire.glow_k", new[] { 1.1f }, "its strength"),
            ("fire.glow_r", new[] { 0.55f }, "m: the lit patch's radius (it falls off fast past it)"),
            ("fire.plank_w", new[] { 0.13f }, "m: the planks' width in it"),
            ("fire.seam_dark", new[] { 0.7f }, "how dark the seams between them"),
            ("fire.heart_glow_r", new[] { 0.16f }, "m: the flower's heart lit from inside, its reach"),
            ("fire.light_k", new[] { 0.8f }, "the boat's bottom in their light: lamp intensity"),
            ("fire.light_range", new[] { 3.2f }, "m: its reach"),
            ("fire.light_down", new[] { 0.35f }, "m under the bottom it sits"),
            // (11.14) E02-E04 the memory under the boat (read when it starts)
            ("memory.seconds", new[] { 45f }, "s at most (letting go of LMB after 6 s ends it sooner)"),
            ("memory.below", new[] { 0.02f }, "m under the planks the projection lies"),
            ("memory.side", new[] { 0.1f }, "m to the boat's right of its middle"),
            ("memory.boat_under", new[] { 1f }, "(11.28) 1 = during the memory the boat's underside is a layer of its own just under the top (Lulu/MemoryUnder): a warm-dark plank surface lit by the fireflies, not the boat bent and greyed through the water's underside; 0 = as before"),
            ("memory.boat_base", new[] { 0.17f, 0.10f, 0.065f }, "(11.28) the underside's own colour where no light reaches (sRGB): dark warm"),
            ("memory.boat_wood", new[] { 0.75f, 0.62f, 0.50f }, "(11.28) the wood's colour that the fireflies' light shows (sRGB)"),
            ("memory.boat_light_col", new[] { 1.0f, 0.72f, 0.45f }, "(11.28) the fireflies' light on it (sRGB)"),
            ("memory.boat_light_k", new[] { 0.7f }, "(11.28) how strongly the fireflies light it (x memory.boat_light_col)"),
            ("memory.boat_light_r", new[] { 0.38f }, "(11.28) m: how far each firefly's light reaches on it (near: bright; beyond: back to the dark)"),
            ("memory.oars", new[] { 1f }, "(11.28) 0 = the oars are not drawn during the memory (the camera is under the water all through it); 1 = as before (tried 0 in join51 for the white dashed line: it was not them)"),
            ("memory.above", new[] { 0.5f }, "(11.28) during the memory: what is over the water seen up through the top (x under.surface_gain)"),
            ("memory.refract", new[] { 0.2f }, "(11.28) during the memory: how much the ripples bend what is seen through the top (x under.refract and under.rip_warp; the bending broke a stem over the water into the white dashes)"),
            ("memory.fly_head", new[] { 0.35f }, "(11.28) m: during the memory no firefly comes nearer her head's middle than this (one inside her head drew its glow over her face; 0 = off)"),
            ("memory.queue", new[] { 1f }, "(11.28) the white fireflies' queue behind her during the memory (x their brightness; 1 = as before. Tried 0 in join50 for the white dashed line: it was not them)"),
            ("memory.boat_planks", new[] { 0.13f, 0.45f, 0.12f }, "(11.28) the planks: width (m), the seams' darkness (0..1), how much one plank differs from the next"),
            ("memory.boat_fog", new[] { 0.18f, 5f }, "(11.28) the water between it and the eye during the memory: how much of the fog (0..1), visibility (m)"),
            ("memory.defocus", new[] { 0.6f }, "(11.28) out of focus, 0..1: the planks' seams and grain melt, and the picture's depth of field (PostFX focus; 0.6 = as the memory had)"),
            ("memory.boat_size", new[] { 0.95f, 0.06f, 0.2f }, "(11.28) the layer: its size (x the boat's outline), m under the water's top, how soft its outline (share of its radius)"),
            ("memory.boat_fade", new[] { 1.2f }, "(11.28) s it fades in when the memory starts and out when it ends"),
            ("memory.ripples", new[] { 0f }, "(11.28) the ripples' lines on the top seen from below during the memory (x under.ripple_k; 0 = none)"),
            ("memory.fly_soft", new[] { 0.3f }, "(11.28) m: during the memory a firefly's glow fades out where it meets what is in front of it (her head), instead of a hard disc (0 = off)"),
            ("under.cattail_clip", new[] { 0f }, "(11.28, at load) 1 = under the water the bank cattails' feet are not drawn and their roots go up to the water's top; 0 = as before (tried for the yellow C in join49: it was not them)"),
            ("memory.drift_speed", new[] { 1.2f }, "(11.26) m/s at most he drifts in to under the planks (at least 1.2 s)"),
            ("memory.leave_after", new[] { 6f }, "(11.26) s into the memory before swimming lets go of it (as letting go of LMB)"),
            ("memory.leave_hold", new[] { 1f }, "(11.26) s of swimming (a key pressed afresh) that ends it"),
            ("memory.reach", new[] { 1.3f }, "m from the projection down to his feet (his raised hand at the planks)"),
            ("memory.warm", new[] { 1.0f, 0.78f, 0.5f }, "sRGB: her hand"),
            ("memory.hand_alpha", new[] { 0.8f }, "how much of it"),
            ("memory.wash", new[] { 1.0f, 0.6f, 0.25f }, "sRGB: the warm wash on the planks"),
            ("memory.wash_alpha", new[] { 0.25f }, "how much of it (a wash, not a white-out)"),
            ("memory.cam_side", new[] { 1.2f }, "m: the camera to the boat's right of the projection"),
            ("memory.cam_down", new[] { 1.0f }, "m: and under it"),
            ("memory.cam_fov", new[] { 42f }, "degrees"),
            // (11.23) the glide flower under the water (live)
            ("fall.petal_col", new[] { 1.0f, 0.36f, 0.22f }, "sRGB: its petals' own colour under the water (coral red)"),
            ("fall.petal_col_mix", new[] { 0.75f }, "how much of that instead of the texture's colour"),
            ("fall.petal_through_col", new[] { 1.0f, 0.55f, 0.28f }, "sRGB: the light through its thin edges and tips, backlit (coral to orange)"),
            ("fall.petal_through_k", new[] { 1.6f }, "its strength"),
            ("fall.petal_light", new[] { 2.2f }, "how bright the water's light makes the petals (x its brightness; their colour is their own)"),
            ("fall.heart_r", new[] { 0.35f }, "m: how far the heart's light reaches on the petals (0 = fire.heart_glow_r)"),
            ("fall.petal_fog", new[] { 0.35f }, "x the water's fog on it (it stays the warmest, most saturated thing in the water)"),
            ("fall.petal_cap", new[] { 0.9f }, "the most light it keeps under the water (luminance; everything else: under.obj_cap)"),
            ("fall.heart_col", new[] { 1.0f, 0.78f, 0.38f }, "sRGB: the flower's heart (warm yellow to orange)"),
            ("fall.heart_top", new[] { 0.15f }, "the heart's light just under the top (x fire.heart_k)"),
            ("fall.heart_deep", new[] { 1.0f }, "and at fall.heart_depth and below"),
            ("fall.heart_depth", new[] { 5f }, "m under the top where it is at its brightest"),
            ("fall.heart_on_petals", new[] { 1.2f }, "how much the heart lights the petals round it (their inner side most)"),
            ("fall.heart_dot", new[] { 0.9f }, "a small warm light at the heart itself (0 = none; one of the swarm's orange lights, its brightness)"),
            ("fall.heart_dot_size", new[] { 3.5f }, "its size (x the swarm's orange size)"),
            ("fall.heart_dot_halo", new[] { 3.5f }, "its halo (x its size)"),
            ("fall.heart_dot_halo_k", new[] { 0.25f }, "the halo's brightness"),
            ("fall.flower_petal_len", new[] { 0.35f }, "m from the flower's heart to its petals' tips (the under-water light's root-to-tip)"),
            ("under.up", new[] { 0.22f, 0.66f, 0.62f }, "sRGB: the water looking up (towards the bright top)"),
            ("under.obj_k", new[] { 0.45f }, "how much of a thing's own light is kept under the water (leaves, stems, fish: the rest is the water's)"),
            ("under.bed_fog", new[] { 3.5f }, "x the fog's rate on the bed and banks (they melt into the water a few metres off)"),
            ("under.toon_amb", new[] { 0.08f }, "Lulu, the boat (Lulu/Toon) under the water: light from all round (x the water's colour)"),
            ("under.toon_top", new[] { 0.9f }, "their light from above (x the up colour; underneath gets none: the boat's bottom is dark)"),
            ("under.toon_rim", new[] { 0.5f }, "their rim where they stand against the bright top"),
            ("under.toon_through", new[] { 2.0f }, "light through thin parts looking towards the light (x the material's _Translucency: the flower's petals)"),
            ("under.gap_glow_w", new[] { 1.6f }, "the top seen from below: the glow round the gap, x the gap's radius"),
            ("under.gap_glow_k", new[] { 0.35f }, "its strength"),
            ("under.surface_blur", new[] { 5f }, "pixels (at 1080 lines) the top seen from below is softened over"),
            ("under.pool_stems", new[] { 70f }, "stems (most with a pad) standing up from the pool's floor (read at load)"),
            ("fall.flower_bloom", new[] { 55f }, "degrees each petal opens as the flower sinks"),
            ("fall.flower_bloom_time", new[] { 3f }, "s that takes"),
            ("fall.flower_through", new[] { 0.45f }, "the petals' light through them (Lulu/Toon _Translucency)"),
            ("fall.flower_tint", new[] { 1.0f, 0.62f, 0.5f }, "sRGB: that light (coral)"),
            ("under.shallow", new[] { 0.02f, 0.19f, 0.25f }, "sRGB: the water colour just under the top (WATER_SHALLOW)"),
            ("under.deep", new[] { 0.003f, 0.025f, 0.07f }, "sRGB: deep down / looking along the water (WATER_DEEP)"),
            ("under.visibility", new[] { 6f }, "m for ~63 % of a thing's colour gone into the water (VISIBILITY)"),
            ("under.fog_depth", new[] { 4f }, "m of depth from the shallow colour to the deep (FOG_DEPTH)"),
            ("under.depth_darken", new[] { 0.8f }, "how much darker things are at fog_depth (DEPTH_DARKEN)"),
            ("under.glow", new[] { 0.40f, 0.90f, 0.88f }, "sRGB: the haze towards the sun (WATER_GLOW)"),
            ("under.glow_k", new[] { 0.25f }, "its strength (GLOW)"),
            ("under.glow_width", new[] { 0.15f }, "how wide round the sun (GLOW_WIDTH)"),
            ("under.sun_elev", new[] { 63f }, "degrees: the sun under the water (SUN_ELEV; over the water it is sun.elevation)"),
            ("under.sun_az", new[] { 8f }, "degrees from the way the boat goes towards +x (SUN_AZ)"),
            ("under.shaft", new[] { 0.45f, 1.0f, 0.92f }, "sRGB: the shafts (BEAMS_TINT)"),
            ("under.shaft_k", new[] { 0f }, "the shafts' strength (0 = none)"),
            ("under.shaft_reach", new[] { 8f }, "m along the eye's ray the shafts are gathered over"),
            ("under.shaft_fall", new[] { 5f }, "m down over which a shaft fades (SHAFT_FALLOFF)"),
            ("under.shaft_open", new[] { 1.5f }, "m of leaf over a spot of the top for no light through it (up = softer edges)"),
            ("under.beam_scale", new[] { 0.45f }, "the beams: their size (per m on the top; up = narrower, more of them)"),
            ("under.opening", new[] { 0.82f, 0.98f, 0.95f }, "sRGB: the sky seen through the top from under the water (OPENING_COLOUR)"),
            ("under.opening_k", new[] { 1.3f }, "its brightness (OPENING)"),
            ("under.surface_gain", new[] { 1.0f }, "x what is over the water seen through the top (the leaves lit through)"),
            ("under.window", new[] { 0.66f }, "|cos| of the angle to the vertical past which the top mirrors the deep (the window; SURFACE_DEEP_AT)"),
            ("under.refract", new[] { 0.015f }, "the top's ripples bend what is seen through it"),
            ("under.bed", new[] { 0.03f, 0.09f, 0.11f }, "sRGB: the bed seen from under the water (BED_COLOUR)"),
            // (11.13) the fall into the water (-river-fall); read when the fall starts
            ("fall.height", new[] { 25f }, "m over the water he starts drifting down from"),
            ("fall.descent", new[] { 1.0f }, "m/s down under the flower"),
            ("fall.forward", new[] { 1.2f }, "m/s forward under the flower"),
            ("fall.height_from_clouds", new[] { 25f }, "(11.16) m over the water he comes out of the clouds at, coming from chapter 1"),
            ("fall.from_clouds_blend", new[] { 2.5f }, "(11.16) s from chapter 1's descent speed to fall.descent / fall.forward"),
            ("fall.cloud_hold", new[] { 0.6f }, "(11.16) s the clouds stay over him once he is over the stream"),
            ("fall.cloud_clear", new[] { 1.5f }, "(11.16) s they take to part"),
            // (11.17, Roma 2026-11-22) going under, the camera goes by itself to the reference's view: from down by the bed, up at the bright opening
            ("fall.up_k", new[] { 1f }, "(11.17) 1 = the look-up camera while he sinks and hangs, 0 = the swim camera at once"),
            ("fall.up_down", new[] { 2.0f }, "m the camera is below where he comes to hang"),
            ("fall.up_back", new[] { 2.5f }, "m behind him (against the stream's direction)"),
            ("fall.up_side", new[] { 0f }, "m to his right"),
            ("fall.up_ahead", new[] { 2.5f }, "m ahead of where he went in: the point on the water's top the camera looks at (the boat is fall.boat_ahead)"),
            ("fall.up_fov", new[] { 65f }, "degrees"),
            ("fall.up_pitch", new[] { 52f }, "degrees up the camera is aimed (the Blender frame: 52); 0 = aimed at the fall.up_ahead point instead"),
            ("fall.up_yaw", new[] { -8f }, "degrees from the stream's direction, + = turned to the right (the Blender frame: -8)"),
            ("fall.boat_side", new[] { 0f }, "(11.17) m the waiting boat lies to the right of the stream's middle"),
            ("fall.boat_turn", new[] { 0f }, "degrees it is swung from lying along the stream (the Blender frame: 40)"),
            // (Eva 2026-11-23) the way down from the clouds, and him in the water before he swims
            ("fall.clouds_back", new[] { 4f }, "m: from the clouds he comes down at most this far back from over the drop point"),
            ("fall.sink_more", new[] { 0.09f }, "m/s: after the first sink he goes on down, slowly"),
            ("fall.sink_more_max", new[] { 1.5f }, "m: at most this much further (RiverLife clears the stems off his way down to here)"),
            ("fall.sink_floor", new[] { 1.3f }, "m: and never nearer the bed than this"),
            ("fall.up_clear", new[] { 1.8f }, "m: nor nearer the look-up camera's height than this (he stays in its frame)"),
            ("fall.lie_deg", new[] { 68f }, "degrees he lies back by as he sinks (about the hips)"),
            ("fall.lie_time", new[] { 9f }, "s to lie back"),
            ("fall.draw_pin_back", new[] { 2f }, "m before the drop point: the river is drawn round here for the whole fall (no steps)"),
            ("fall.swim_hint_after", new[] { 0f }, "s after the look-up camera's turn before WASD · Swim shows (the player can swim from then)"),
            ("fall.swim_cam_in", new[] { 3.5f }, "s the swim camera takes to come in from the look-up camera's place"),
            ("fall.under_boat_memory", new[] { 0f }, "(Eva 2026-11-30: back to 0, as her a4577c5: she swims freely to the boat and boards with LMB) 1 = the memory on the boat's bottom (E02-E04) takes him when he comes to the boat (where the board prompt would show, or under it), then the prompt; 0 = straight to the prompt (player and autopilot alike)"),
            ("fall.oranges_fade", new[] { 2f }, "s the fireflies take to fade out when he is near the boat"),
            ("fall.clear_from", new[] { 3.2f }, "m under the top where the water starts to clear as he comes up"),
            ("fall.clear_to", new[] { 1.1f }, "m under the top where it is clearest"),
            ("under.clear_shallow", new[] { 0.22f, 0.55f, 0.56f }, "sRGB: the water's colour near the top when clearest (under.shallow is 0.02 0.19 0.25)"),
            ("under.clear_visibility", new[] { 14f }, "m seen through when clearest (under.visibility 6)"),
            ("under.clear_darken", new[] { 0.35f }, "the darkening with depth when clearest (under.depth_darken 0.8)"),
            ("fall.board_rise", new[] { 1.1f }, "s the camera takes up out of the water to the boat when he boards (he is seated as it breaks the top)"),
            ("fall.board_cam_back", new[] { 4.5f }, "m behind the seat it ends"),
            ("fall.board_cam_up", new[] { 1.6f }, "m over the seat it ends"),
            ("fall.board_prompt_r", new[] { 3.2f }, "m (across the water) from the boat where \"LMB · Board\" shows and a click boards"),
            ("fall.board_prompt_deep", new[] { 3.0f }, "m: and no deeper under the top than this"),
            ("fall.swim_rise", new[] { 1.2f }, "s from lying back to the swimming pose when the player first moves"),
            ("fall.orbit_deg", new[] { 90f }, "degrees the look-up camera goes round him to his left (from the fireflies' coming out)"),
            ("fall.orbit_time", new[] { 25f }, "s it takes (slowly, eased)"),
            ("fall.orbit_delay", new[] { 0f }, "s after the fireflies come out before it starts"),
            ("fall.orbit_r", new[] { 4f }, "m from the line under him at the end (0 = as it starts)"),
            ("fall.orbit_focus", new[] { 0.45f }, "where it looks at the end: 0 him .. 1 the boat"),
            ("fall.up_in", new[] { 2.0f }, "s to blend into it"),
            ("fall.up_out", new[] { 2.5f }, "s to blend back to the swim camera when he starts to swim"),
            ("fall.cam_dist", new[] { 6f }, "m: the camera behind him while he drifts down"),
            ("fall.cam_pitch", new[] { 25f }, "degrees down"),
            ("fall.swim_cam_dist", new[] { 3.6f }, "m: the camera behind him under the water"),
            ("fall.swim_cam_pitch", new[] { -40f }, "degrees (negative = looking up)"),
            ("fall.sink", new[] { 2.5f }, "m he sinks before he hangs"),
            ("fall.sink_time", new[] { 3f }, "s that takes"),
            ("fall.flower_float", new[] { 2f }, "s the flower floats before it sinks"),
            ("fall.flower_sink", new[] { 0.6f }, "m/s it sinks"),
            ("fall.flower_pull", new[] { 0.6f }, "how strongly the camera is drawn to the flower as it passes"),
            ("fall.swim_speed", new[] { 1.4f }, "m/s swimming"),
            ("fall.swim_accel", new[] { 1.8f }, "how fast he gets up to speed and slows (inertia: down = more)"),
            ("fall.buoyancy", new[] { 0.12f }, "m/s he drifts up when not swimming"),
            ("fall.swim_lean", new[] { 35f }, "degrees he leans into the swim"),
            ("fall.boat_ahead", new[] { 5f }, "m down the stream from the drop point the boat waits"),
            ("fall.board_dist", new[] { 1.0f }, "m from the boat side within which he is put into it"),
            ("fall.board_time", new[] { 1.2f }, "s the move into the boat takes (until the climb animation)"),
            ("river.dog", new[] { 0f }, "1 = the dog shows in the river chapter (Roma: the dog is cut; 0 hides it there only)"),
            ("koi.length", new[] { 0.55f, 0.8f }, "m nose to tail of a koi school"),
            ("koi.count", new[] { 5f, 10f }, "koi in a school"),
            ("koi.speed", new[] { 0.6f }, "x the koi's swimming speed (slow and steady)"),
            ("koi.wag", new[] { 0.6f }, "x the tail's sway for koi"),
            ("koi.wag_freq", new[] { 0.6f }, "x the tail's beats for koi"),
            ("koi.deep_k", new[] { 0.5f }, "x the depth a koi's colour goes by (fish.water_depth, fish.deep_dark): 0.5 = it keeps its yellow / its patches twice as deep (they live in the middle and deep layers)"),
            ("fish.spread", new[] { 1.6f, 0.55f }, "m: how far a school strings out along its way, and across it (FISH3D_SPREAD)"),
            ("fish.speed", new[] { 1f }, "x how fast the schools swim their loops"),
            ("fish.avoid", new[] { 2.2f }, "m: the fish keep this far from the boat"),
            ("fish.face", new[] { 0f }, "degrees more to turn every fish about its up (if the heads ever point the wrong way)"),
            ("fish.wag", new[] { 0.06f }, "the tail's sway, share of the fish's length"),
            ("fish.wag_freq", new[] { 2.2f }, "tail beats a second"),
            ("fish.wag_wave", new[] { 0.8f }, "waves along the fish (0 = the whole tail swings as one)"),
            ("fish.wag_from", new[] { 0.15f }, "where on the fish the sway starts (nose +0.5 .. tail -0.5)"),
            ("fish.own", new[] { 0.7f }, "share of the fish's own colour shown unlit (FISH3D_OWN): it keeps its red in the shade"),
            ("fish.water", new[] { 0.10f, 0.40f, 0.40f }, "sRGB: the water's colour the fish sink into"),
            ("fish.water_k", new[] { 0.75f }, "the most of a fish the water takes"),
            ("fish.water_depth", new[] { 0.3f }, "m under the surface for ~63 % of that"),
            ("fish.water_dist", new[] { 30f }, "m off for ~63 % of it by distance (FISH3D_FOG)"),
            ("water.see", new[] { 0.85f }, "how much of what lies just under the surface shows through the painted water (the goldfish, the boat's hull, the shallows; 0 = opaque paint as before)"),
            ("water.see_depth", new[] { 0.35f }, "m under the surface for ~63 % of that gone (the deep bed stays painted water)"),
            ("fish.air_k", new[] { 1f }, "the fish's share of the air"),
            ("fish.deep_dark", new[] { 0.55f }, "(11.9) a fish's brightness at full depth (with fish.water_depth): the deep read as deep"),
            ("fish.see", new[] { 1f }, "(11.9) how much a fish shows through the water: its own curve, apart from the rest under the surface"),
            ("fish.see_depth", new[] { 1.2f }, "m under the surface for ~63 % of a fish gone (water.see_depth is for the rest: the shallows, the hull)"),
            ("fish.see_blur", new[] { 4f }, "px (at 1080 rows) a fish is blurred per m of depth"),
            ("water.see_refract", new[] { 0.35f }, "x the water's bending of what shows through it, while the fish are in (close up it broke the fish into steps)"),
            ("water.see_refract_near", new[] { 4f }, "m from the eye to full bending (nearer, less)"),
            // (§11.8, a) the boat's wake (the short white dashes behind it)
            ("toon.taps", new[] { 16f }, "Lulu/Toon's soft shadow: lookups (its banded light made the 8-tap grain into white specks on Lulu and the boat)"),
            ("toon.jitter", new[] { 0f }, "Lulu/Toon's soft shadow: how much the taps turn per spot (0 = a fixed pattern, no grain; 1 = as the plants)"),
            ("water.wake", new[] { 1f }, "x the boat's wake (the rows of short white dashes behind the boat; 0 = none)"),
            // the boat and the crew (Lulu/Toon: _Hero = share of own colour unlit)
            ("boat.own", new[] { 0.4f }, "BOAT_OWN: the boat's (and oars') own colour unlit"),
            ("lulu.own", new[] { 0f }, "Lulu's"), ("dog.own", new[] { 0f }, "the dog's"),
            ("toon.shade_on", new[] { 1f }, "1 = the toon shader's shadow colour is set to toon.shade"),
            ("toon.shade", new[] { 0.42f, 0.55f, 0.55f }, "sRGB (passed as TimeOfDay passes it)"),
            // the painted darks of the flat river, in real light
            ("dark.keep", new[] { 0f }, "how much of the painted darks under the leaves stays (0: real shadows instead)"),
            ("depth.keep", new[] { 0f }, "how much of the flat river's dark far colour (LIGHT_DEPTH) stays (0: the air instead)"),
            // post
            ("post.exposure", new[] { 0.15f }, "stops (BOATCAM_EXPOSURE)"),
            ("post.tonemap", new[] { 0f }, "0 none (Blender Standard), 1 Neutral, 2 ACES"),
            ("post.bloom", new[] { 0f }, "bloom intensity"),
            ("post.vignette", new[] { 0f }, "PostFX's base vignette while on the river (the calibration close-up adds its own)"),
            ("post.kuwahara_radius", new[] { 2.4f }, "brush radius, px at 1080 rows (Blender KUWAHARA 2 px at 1600 wide); 0 = leave TimeOfDay's"),
        };

        /// <summary>Lulu/Flat _LitKind per river material (also written into the assets by RiverLook.Setup).</summary>
        public static readonly (string mat, float kind)[] LitKinds =
        {
            ("flower", 2f), ("bud", 2f), ("seed", 3f), ("fish_0", 0f), ("fish_1", 0f), ("fish_2", 0f), ("fish_3", 0f),
            ("stem", 1f), ("stem_dark", 1f), ("stem_old", 1f), ("grass", 1f), ("cattail", 1f),
            ("thicket_0", 1f), ("thicket_1", 1f), ("thicket_2", 1f), ("thicket_cattail", 1f),
        };

        // ---------------------------------------------------------------- reading
        public float[] Values(string name) => P.TryGetValue(name, out var v) ? v : null;
        public float F(string name) => P.TryGetValue(name, out var v) && v.Length > 0 ? v[0] : 0f;
        Color Srgb(string name) { var v = P.TryGetValue(name, out var a) ? a : null; return v != null && v.Length >= 3 ? new Color(v[0], v[1], v[2], 1f) : Color.white; }
        Color Lin(string name) => Srgb(name).linear;
        Vector2 V2(string name) { var v = Values(name); return v != null && v.Length >= 2 ? new Vector2(v[0], v[1]) : (v != null && v.Length == 1 ? new Vector2(v[0], v[0]) : Vector2.zero); }
        static readonly int StemNearId = Shader.PropertyToID("_RiverStemNear");

        void ResetDefaults()
        {
            P.Clear(); overridden.Clear();
            foreach (var d in Defaults) P[d.name] = (float[])d.v.Clone();
        }

        static string ArgOf(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        /// <summary>(§11.7) The banks' humps into RiverCourse, from the defaults, the -river-tune file and -river-light: called by
        /// RiverLife before it lays the river out (before this component exists), and again here.</summary>
        static Dictionary<string, float[]> staticP;
        /// <summary>The numbers as they are when the river loads (defaults, the -river-tune file, -river-light), for what is laid
        /// out once (the banks, the fish schools), before this component exists. Read again by every ApplyGeometry.</summary>
        public static float[] Static(string name)
        {
            if (staticP == null) LoadStatic();
            return staticP.TryGetValue(name, out var v) ? v : new[] { 0f };
        }
        static void LoadStatic()
        {
            var v = new Dictionary<string, float[]>();
            foreach (var d in Defaults) v[d.name] = d.v;
            string path = ArgOf("-river-tune");
            string text = !string.IsNullOrEmpty(path) && File.Exists(path) ? File.ReadAllText(path) : BakedTune();
            if (text != null)
            {
                try { foreach (var kv in ParseFlatJson(text)) if (v.ContainsKey(kv.Key)) v[kv.Key] = kv.Value; }
                catch (System.Exception e) { Debug.LogWarning($"[Lulu] RiverLight: could not read the tune at load: {e.Message}"); }
            }
            staticP = v;
        }

        /// <summary>(2026-11-23) Tools/river/river_tune.json as it was at the build (Editor/RiverTuneBake): what the game uses
        /// when no -river-tune is given, so a plain run shows the tuned stream and not the defaults in code.</summary>
        static string BakedTune()
        {
            var ta = Resources.Load<TextAsset>("River/river_tune");
            return ta != null ? ta.text : null;
        }

        public static void ApplyGeometry()
        {
            LoadStatic();
            var v = staticP;
            float G(string n) => v[n].Length > 0 ? v[n][0] : 0f;
            RiverCourse.RollAmp = G("roll.on") > 0.5f ? G("roll.height") : 0f;
            RiverCourse.RollSize = G("roll.size");
            RiverCourse.RollFrom = G("roll.from");
        }

        void Awake()
        {
            Current = this;
            if (GetComponent<RiverUnderRays>() == null) gameObject.AddComponent<RiverUnderRays>();     // (§11.14)
            ApplyGeometry();
            ResetDefaults();
            tunePath = ArgOf("-river-tune");
            ReadTune(true);
            ApplyArgs();
            SetMaterialKinds();
            MakeVolume();
            string dump = ArgOf("-river-tune-dump");
            if (!string.IsNullOrEmpty(dump)) Dump(dump);
        }

        void ApplyArgs()
        {
            string mode = ArgOf("-river-light");
            if (mode == "flat") P["realLight"] = new[] { 0f };
            else if (mode == "real") P["realLight"] = new[] { 1f };
        }

        void ReadTune(bool first)
        {
            bool baked = string.IsNullOrEmpty(tunePath);
            if (baked && !first) return;                       // the baked copy does not change while the game runs
            string bakedText = baked ? BakedTune() : null;
            if (baked && bakedText == null) return;
            if (!baked && !File.Exists(tunePath)) { if (first) Debug.LogWarning($"[Lulu] RiverLight: no tune file at {tunePath}"); return; }
            try
            {
                if (!baked) tuneStamp = File.GetLastWriteTimeUtc(tunePath);
                var parsed = ParseFlatJson(baked ? bakedText : File.ReadAllText(tunePath));
                ResetDefaults();
                int n = 0;
                foreach (var kv in parsed)
                {
                    if (!P.ContainsKey(kv.Key)) { Debug.LogWarning($"[Lulu] RiverLight: unknown name in the tune file: {kv.Key}"); continue; }
                    P[kv.Key] = kv.Value; overridden.Add(kv.Key); n++;
                }
                ApplyArgs();
                Debug.Log($"[Lulu] RiverLight: {(first ? "read" : "re-read")} {n} values from {(baked ? "the baked tune (Resources/River/river_tune)" : tunePath)}; realLight {F("realLight")}");
            }
            catch (System.Exception e) { Debug.LogWarning($"[Lulu] RiverLight: could not read {tunePath}: {e.Message}"); }
        }

        void Dump(string path)
        {
            var sb = new StringBuilder();
            sb.Append("// RiverLight: every name, its value now (* = from the tune file), what it does\n");
            foreach (var d in Defaults)
            {
                var v = P[d.name];
                sb.Append(overridden.Contains(d.name) ? "* " : "  ").Append(d.name).Append(" = ");
                for (int i = 0; i < v.Length; i++) sb.Append(i > 0 ? ", " : "").Append(v[i].ToString("0.###", CultureInfo.InvariantCulture));
                sb.Append("    // ").Append(d.what).Append('\n');
            }
            try { File.WriteAllText(path, sb.ToString()); Debug.Log($"[Lulu] RiverLight: dumped the names to {path}"); }
            catch (System.Exception e) { Debug.LogWarning($"[Lulu] RiverLight: could not write {path}: {e.Message}"); }
        }

        /// <summary>A flat JSON object of numbers, arrays of numbers and true / false; // and /* */ comments allowed.</summary>
        static Dictionary<string, float[]> ParseFlatJson(string s)
        {
            var sb = new StringBuilder(s.Length);
            bool inStr = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (inStr) { sb.Append(c); if (c == '"' && s[i - 1] != '\\') inStr = false; continue; }
                if (c == '"') { inStr = true; sb.Append(c); continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*') { i += 2; while (i + 1 < s.Length && !(s[i] == '*' && s[i + 1] == '/')) i++; i++; continue; }
                sb.Append(c);
            }
            string t = sb.ToString();
            var outp = new Dictionary<string, float[]>();
            int p = t.IndexOf('{');
            if (p < 0) throw new System.FormatException("no {");
            p++;
            while (true)
            {
                int q = t.IndexOf('"', p);
                if (q < 0) break;
                int q2 = t.IndexOf('"', q + 1);
                string key = t.Substring(q + 1, q2 - q - 1);
                int colon = t.IndexOf(':', q2);
                int v0 = colon + 1;
                while (v0 < t.Length && char.IsWhiteSpace(t[v0])) v0++;
                var vals = new List<float>();
                int end;
                if (t[v0] == '[')
                {
                    end = t.IndexOf(']', v0);
                    foreach (var part in t.Substring(v0 + 1, end - v0 - 1).Split(','))
                        if (part.Trim().Length > 0) vals.Add(Num(part));
                    end++;
                }
                else
                {
                    end = v0;
                    while (end < t.Length && t[end] != ',' && t[end] != '}') end++;
                    vals.Add(Num(t.Substring(v0, end - v0)));
                }
                outp[key] = vals.ToArray();
                p = end;
            }
            return outp;
        }

        static float Num(string x)
        {
            x = x.Trim();
            if (x == "true") return 1f;
            if (x == "false") return 0f;
            return float.Parse(x, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        // ---------------------------------------------------------------- the materials' kind (Lulu/Flat _LitKind)
        public static void SetMaterialKinds()
        {
            foreach (var (mat, kind) in LitKinds)
            {
                var m = Resources.Load<Material>("Materials/River/" + mat);
                if (m != null && m.HasProperty("_LitKind")) m.SetFloat("_LitKind", kind);
            }
        }

        void MakeVolume()
        {
            var go = new GameObject("RiverLightVolume");
            go.transform.SetParent(transform, false);
            vol = go.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 60; vol.weight = 0f;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            tone = p.Add<Tonemapping>(true);
            bloomFx = p.Add<Bloom>(true);
            color = p.Add<ColorAdjustments>(false);
            color.postExposure.overrideState = true;
            vol.sharedProfile = p;
        }

        // ---------------------------------------------------------------- every frame
        static readonly int LitId = Shader.PropertyToID("_LuluRiverLit"), SunDirId = Shader.PropertyToID("_RiverSunDir"),
            SunColId = Shader.PropertyToID("_RiverSunCol"), SkyUpId = Shader.PropertyToID("_RiverSkyUp"), SkySideId = Shader.PropertyToID("_RiverSkySide"),
            SkyDownId = Shader.PropertyToID("_RiverSkyDown"), SkyCoverId = Shader.PropertyToID("_RiverSkyCover"), SkyCoverTintId = Shader.PropertyToID("_RiverSkyCoverTint"),
            AirAId = Shader.PropertyToID("_RiverAirA"), AirColId = Shader.PropertyToID("_RiverAirCol"), AirLowId = Shader.PropertyToID("_RiverAirLow"),
            AirBId = Shader.PropertyToID("_RiverAirB"), ShadowKId = Shader.PropertyToID("_RiverShadowK"),
            LeafAId = Shader.PropertyToID("_RiverLeafA"), LeafTintId = Shader.PropertyToID("_RiverLeafTint"), LeafPassId = Shader.PropertyToID("_RiverLeafPassTint"),
            StemAId = Shader.PropertyToID("_RiverStemA"), FlowerAId = Shader.PropertyToID("_RiverFlowerA"), FlowerTintId = Shader.PropertyToID("_RiverFlowerTint"),
            FlowerPassId = Shader.PropertyToID("_RiverFlowerPassTint"), VeinsId = Shader.PropertyToID("_RiverVeins"), OwnId = Shader.PropertyToID("_RiverOwn"),
            SolidAId = Shader.PropertyToID("_RiverSolidA"), WaterAId = Shader.PropertyToID("_RiverWaterA"), WaterMurkId = Shader.PropertyToID("_RiverWaterMurk"),
            WaterTintId = Shader.PropertyToID("_RiverWaterTint"), ShadeId = Shader.PropertyToID("_LuluShadeColor"),
            RadiusId = Shader.PropertyToID("_LuluPainterlyRadius"),
            ShadowSoftId = Shader.PropertyToID("_RiverShadowSoft"), WrapId = Shader.PropertyToID("_RiverWrap"), FlattenId = Shader.PropertyToID("_RiverFlatten"),
            SkyDepthId = Shader.PropertyToID("_RiverSkyDepth"), BounceLeafId = Shader.PropertyToID("_RiverBounceLeaf"),
            BounceWaterId = Shader.PropertyToID("_RiverBounceWater"), BounceBId = Shader.PropertyToID("_RiverBounceB"),
            WaterBId = Shader.PropertyToID("_RiverWaterB"), WaterDeepId = Shader.PropertyToID("_RiverWaterDeep"), KeySoftId = Shader.PropertyToID("_RiverFlowerKeySoft"), AbyssId = Shader.PropertyToID("_RiverWaterAbyss"), AbyssDepthId = Shader.PropertyToID("_RiverWaterAbyssDepth"), FaceSoftId = Shader.PropertyToID("_RiverFaceSoft"),
            NearId = Shader.PropertyToID("_RiverNear"), NearBId = Shader.PropertyToID("_RiverNearB"), WaterCId = Shader.PropertyToID("_RiverWaterC"), ToonRiverId = Shader.PropertyToID("_LuluToonRiver"),
            RollAId = Shader.PropertyToID("_RiverRollA"), UnderId = Shader.PropertyToID("_RiverUnder"), NearOffId = Shader.PropertyToID("_RiverNearOff"), UnderShallowId = Shader.PropertyToID("_RiverUnderShallow"), UnderDeepId = Shader.PropertyToID("_RiverUnderDeep"), UnderAId = Shader.PropertyToID("_RiverUnderA"), UnderGlowId = Shader.PropertyToID("_RiverUnderGlow"), UnderSunId = Shader.PropertyToID("_RiverUnderSun"), UnderShaftId = Shader.PropertyToID("_RiverUnderShaft"), UnderBId = Shader.PropertyToID("_RiverUnderB"), UnderCId = Shader.PropertyToID("_RiverUnderC"), UnderOpenId = Shader.PropertyToID("_RiverUnderOpen"), UnderBedId = Shader.PropertyToID("_RiverUnderBed"), UnderUpId = Shader.PropertyToID("_RiverUnderUp"), UnderDId = Shader.PropertyToID("_RiverUnderD"), UnderEId = Shader.PropertyToID("_RiverUnderE"), UnderGapId = Shader.PropertyToID("_RiverUnderGap"), UnderFId = Shader.PropertyToID("_RiverUnderF"), UnderGId = Shader.PropertyToID("_RiverUnderG"), RipAId = Shader.PropertyToID("_RiverUnderRipA"), PetalColId = Shader.PropertyToID("_RiverPetalCol"), GroundHId = Shader.PropertyToID("_RiverUnderH"), GroundIId = Shader.PropertyToID("_RiverUnderI"), PetalThruId = Shader.PropertyToID("_RiverPetalThru"), PetalEId = Shader.PropertyToID("_RiverPetalE"), RipBId = Shader.PropertyToID("_RiverUnderRipB"), RipCId = Shader.PropertyToID("_RiverUnderRipC"), RipDId = Shader.PropertyToID("_RiverUnderRipD"), RollZId = Shader.PropertyToID("_RiverRollZ"),
            FishAId = Shader.PropertyToID("_RiverFishA"), FishBId = Shader.PropertyToID("_RiverFishB"), FishCId = Shader.PropertyToID("_RiverFishC"), FishWaterId = Shader.PropertyToID("_RiverFishWater"), WaterDId = Shader.PropertyToID("_RiverWaterD"), WaterEId = Shader.PropertyToID("_RiverWaterE");

        static Vector4 V(Color c, float w = 0f) => new Vector4(c.r, c.g, c.b, w);

        /// <summary>Towards the sun, world (Unity: y up, +z the way the boat goes).</summary>
        public Vector3 ToSun()
        {
            Vector3 above = Dir(F("sun.elevation"), F("sun.azimuth"));
            // (11.13) under the water the sun is the Blender under-water picture's (63 / 8 degrees: it comes down through the gap)
            return under > 0f ? Vector3.Slerp(above, Dir(F("under.sun_elev"), F("under.sun_az")), under).normalized : above;
        }
        static Vector3 Dir(float elevDeg, float azDeg)
        {
            float e = elevDeg * Mathf.Deg2Rad, a = azDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e)).normalized;
        }

        float under;
        /// <summary>(11.13) 0..1: the camera is under the water (in the river chapter only).</summary>
        public static float Under => Current != null ? Current.under : 0f;
        /// <summary>(Eva 2026-11-24) 0..1, set by Chapter3River's fall: how far towards the clear water near the top (under.clear_*).</summary>
        public static float ClearK;
        /// <summary>(§11.28) 0..1 while the memory under the boat plays (Chapter3River.Memory).</summary>
        public static float MemoryK;

        void LateUpdate()
        {
            if (!string.IsNullOrEmpty(tunePath) && Time.unscaledTime > nextLook)
            {
                nextLook = Time.unscaledTime + 1f;
                if (File.Exists(tunePath) && File.GetLastWriteTimeUtc(tunePath) != tuneStamp) ReadTune(false);
            }
            var g = Game.I;
            float target = F("realLight") > 0.5f && g != null && g.chapter == Chapter.River ? 1f : 0f;
            lit = Mathf.MoveTowards(lit, target, Time.unscaledDeltaTime / Mathf.Max(F("fade"), 0.01f));
            Shader.SetGlobalFloat(LitId, lit);
            vol.weight = lit;
            // (§11.7) the banks' humps: geometry, so in the flat paint too, as long as the river is loaded (the values it was laid out with)
            Shader.SetGlobalVector(RollAId, new Vector4(RiverCourse.RollAmp, RiverCourse.RollSize, RiverCourse.RollFrom, 0f));
            Shader.SetGlobalVector(RollZId, RiverCourse.RollZ);
            // (§11.8) the goldfish: in the flat paint too
            Shader.SetGlobalVector(FishAId, new Vector4(F("fish.wag"), F("fish.wag_freq"), F("fish.wag_wave"), F("fish.wag_from")));
            Shader.SetGlobalVector(FishBId, new Vector4(F("fish.water_k"), F("fish.water_depth"), F("fish.water_dist"), 0f));
            Shader.SetGlobalVector(WaterDId, new Vector4(realFishOn ? F("water.see") : 0f, F("water.see_depth"), F("water.see_refract"), F("water.see_refract_near")));
            Shader.SetGlobalVector(WaterEId, new Vector4(realFishOn ? F("fish.see") : 0f, F("fish.see_depth"), F("fish.see_blur"), 0f));
            Shader.SetGlobalVector(FishCId, new Vector4(F("fish.own"), F("fish.air_k"), F("fish.deep_dark"), 0f));
            Shader.SetGlobalVector(FishWaterId, V(Lin("fish.water"), RiverCourse.WaterY + 0.05f));
            // (11.13) the camera under the water: the water's underside, the fog and shafts in every river shader
            var cm = Camera.main;
            float topY = RiverCourse.WaterTop;
            under = F("under.on") > 0.5f && cm != null && g != null && g.chapter == Chapter.River ? Mathf.InverseLerp(topY + 0.02f, topY - 0.1f, cm.transform.position.y) : 0f;
            Shader.SetGlobalFloat(UnderId, under);
            Shader.SetGlobalFloat(NearOffId, under * F("under.near_off"));      // (§11.24)
            // (§11.28) under the water a stem near the lens thins away whole (Lulu/Flat StemNearThin); over the water z is 0: nothing
            {
                var nf = V2("under.stem_near_fade");
                Shader.SetGlobalVector(StemNearId, new Vector4(nf.x, nf.y, under > 0.5f && nf.y > 0f ? 1f : 0f, 0f));
            }
            if (under > 0f)
            {
                // (Eva 2026-11-24) ClearK (Chapter3River's fall, as he comes up): the water lighter and clearer
                float ck = Mathf.Clamp01(ClearK);
                Shader.SetGlobalVector(UnderShallowId, V(Color.Lerp(Lin("under.shallow"), Lin("under.clear_shallow"), ck)));
                Shader.SetGlobalVector(UnderDeepId, V(Lin("under.deep")));
                Shader.SetGlobalVector(UnderAId, new Vector4(Mathf.Lerp(F("under.visibility"), F("under.clear_visibility"), ck), F("under.fog_depth"), Mathf.Lerp(F("under.depth_darken"), F("under.clear_darken"), ck), topY));
                Shader.SetGlobalVector(UnderGlowId, V(Lin("under.glow") * F("under.glow_k"), F("under.glow_width")));
                Vector3 us = Dir(F("under.sun_elev"), F("under.sun_az"));
                Shader.SetGlobalVector(UnderSunId, new Vector4(us.x, us.y, us.z, 0f));
                Shader.SetGlobalVector(UnderShaftId, V(Lin("under.shaft") * F("under.shaft_k")));
                Shader.SetGlobalVector(UnderBId, new Vector4(F("under.shaft_reach"), F("under.shaft_fall"), F("under.shaft_open"), F("under.beam_scale")));
                // (§11.28) during the memory: what is over the water, seen up through the top, dimmer (memory.above) and less bent by the
                // ripples (memory.refract): a stem standing out of the water by the boat was a white dashed line down the right of its picture
                float mk = Mathf.Clamp01(MemoryK);
                float bendK = Mathf.Lerp(1f, F("memory.refract"), mk);
                Shader.SetGlobalVector(UnderCId, new Vector4(F("under.window"), F("under.surface_gain") * Mathf.Lerp(1f, F("memory.above"), mk), F("under.surface_blur"), F("under.refract") * bendK));
                Shader.SetGlobalVector(UnderOpenId, V(Lin("under.opening") * F("under.opening_k"), 1f));
                Shader.SetGlobalVector(UnderBedId, V(Lin("under.bed")));
                Shader.SetGlobalVector(UnderUpId, V(Lin("under.up")));
                Shader.SetGlobalVector(GroundHId, new Vector4(F("under.ground_fog_min"), F("under.ground_lift"), F("under.ground_lift_h"), F("under.ground_deep")));
                Shader.SetGlobalVector(GroundIId, new Vector4(F("under.ground_mottle"), F("under.ground_mottle_scale"), 0f, 0f));
                Shader.SetGlobalVector(PetalColId, V(Lin("fall.petal_col"), F("fall.petal_col_mix")));
                Shader.SetGlobalVector(PetalThruId, V(Lin("fall.petal_through_col"), F("fall.petal_through_k")));
                Shader.SetGlobalVector(PetalEId, new Vector4(F("fall.petal_fog"), F("fall.petal_cap"), F("fall.heart_on_petals"), F("fall.petal_light")));
                Shader.SetGlobalVector(RipAId, new Vector4(F("under.rip_scale"), F("under.rip_stretch"), F("under.rip_dir"), F("under.rip_drift")));
                Shader.SetGlobalVector(RipBId, new Vector4(F("under.rip_thr"), F("under.rip_soft"), F("under.rip_bite"), F("under.rip_warp") * bendK));
                Shader.SetGlobalVector(RipCId, new Vector4(F("under.rip_edge"), F("under.rip_in"), F("under.rip_out"), F("under.rip_ring")));
                Shader.SetGlobalVector(RipDId, new Vector4(F("under.rip_ring_w"), F("under.rip_mid"), F("under.rip_far"), F("under.rip_turn")));
                Shader.SetGlobalVector(UnderGId, new Vector4(F("under.stem_above"), F("under.obj_cap"), F("fall.petal_root"), F("under.pad_through")));
                // (§11.28) during the memory under the boat (MemoryK, Chapter3River) the ripples' and the wake's lines on the top, seen
                // from below, go to memory.ripples of themselves (one ran across the memory's picture as a white dashed line)
                float ripK = Mathf.Lerp(1f, F("memory.ripples"), Mathf.Clamp01(MemoryK));
                Shader.SetGlobalVector(UnderFId, new Vector4(F("under.ripple_k") * ripK, F("under.top_fog"), F("under.leaf_through"), F("under.leaf_mix")));
                Shader.SetGlobalVector(UnderDId, new Vector4(F("under.obj_k"), F("under.toon_amb"), F("under.toon_top"), F("under.toon_rim")));
                Shader.SetGlobalVector(UnderEId, new Vector4(F("under.bed_fog"), F("under.toon_through"), F("under.gap_glow_w"), F("under.gap_glow_k")));
                Vector3 gc = RiverCourse.DropPoint; gc.y = topY;
                Shader.SetGlobalVector(UnderGapId, new Vector4(gc.x, gc.y, gc.z, F("drop.gap") > 0.5f ? F("drop.gap_r") : 0f));
            }
            if (lit <= 0f)
            {
                Shader.SetGlobalVector(ToonRiverId, Vector4.zero);       // (Lulu/Toon exactly as everywhere else)
                Shader.SetGlobalVector(NearId, Vector4.zero);
                RestoreShared(); return;
            }
            var nc = P["near.centre"]; var ne = P["near.edge"];
            Shader.SetGlobalVector(NearId, new Vector4(F("near.smooth") * lit, nc[0], nc.Length > 1 ? nc[1] : nc[0] + 1f, F("near.min_scale")));
            Shader.SetGlobalVector(NearBId, new Vector4(ne[0], ne.Length > 1 ? ne[1] : ne[0] + 1f, F("near.reach"), F("near.soft")));
            Shader.SetGlobalVector(WaterCId, new Vector4(F("water.streaks"), F("water.strokes"), 0f, 0f));
            Shader.SetGlobalVector(ToonRiverId, new Vector4(F("toon.soft") * lit, F("toon.air") * lit, F("toon.soft_k"), Mathf.Clamp(F("toon.taps"), 1f, 16f) + Mathf.Clamp01(F("toon.jitter")) * 0.5f));

            Vector3 toSun = ToSun();
            float S = F("sun.strength");
            Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, 0f));
            Shader.SetGlobalVector(SunColId, V(Lin("sun.colour") * (S / Mathf.PI * F("sun.plant_k"))));
            // the sky as light (linear): up / sideways / down
            Color top = Lin("sky.top"), hor = Lin("sky.horizon"), ground = Lin("sky.ground");
            float sl = F("sky.light"), gl = F("sky.ground_light");
            Shader.SetGlobalVector(SkyUpId, V(Color.Lerp(hor, top, F("sky.up_mix")) * sl));
            Shader.SetGlobalVector(SkySideId, V(hor * (sl * 0.5f) + ground * (gl * 0.5f)));
            Shader.SetGlobalVector(SkyDownId, V(ground * gl));
            Shader.SetGlobalVector(SkyCoverId, new Vector4(F("sky.cover"), F("sky.cover_margin"), F("sky.cover_soft"), F("sky.cover_on")));
            Shader.SetGlobalVector(SkyCoverTintId, V(Lin("sky.cover_tint")));
            Shader.SetGlobalVector(AirAId, new Vector4(F("air.amount"), F("air.start"), F("air.dist"), F("air.low_top")));
            Shader.SetGlobalVector(AirColId, V(Lin("air.colour")));
            Shader.SetGlobalVector(AirLowId, V(Lin("air.low")));
            Shader.SetGlobalVector(AirBId, new Vector4(F("air.old_k"), F("air.water_k"), 0f, 0f));
            Shader.SetGlobalVector(ShadowKId, new Vector4(F("shadow.strength"), F("shadow.offset"), F("shadow.along"), 0f));
            Shader.SetGlobalVector(LeafAId, new Vector4(F("leaf.trans"), F("leaf.mix"), F("leaf.gain"), F("leaf.pass")));
            Shader.SetGlobalVector(LeafTintId, V(Lin("leaf.tint")));
            Shader.SetGlobalVector(LeafPassId, V(Lin("leaf.pass_tint")));
            Shader.SetGlobalVector(StemAId, new Vector4(F("stem.trans"), F("stem.mix"), F("stem.gain"), F("stem.pass")));
            Shader.SetGlobalVector(FlowerAId, new Vector4(F("flower.trans"), F("flower.mix"), F("flower.gain"), F("flower.pass")));
            Shader.SetGlobalVector(FlowerTintId, V(Lin("flower.tint")));
            Shader.SetGlobalVector(FlowerPassId, V(Lin("flower.pass_tint")));
            Shader.SetGlobalVector(VeinsId, new Vector4(F("leaf.veins"), F("leaf.vein_dark"), F("leaf.vein_width"), 0f));
            Shader.SetGlobalVector(OwnId, new Vector4(F("leaf.own"), F("stem.own"), F("flower.own"), F("bank.own")));
            Shader.SetGlobalVector(SolidAId, new Vector4(F("bank.albedo_k"), F("seed.albedo_k"), 0f, 0f));
            Shader.SetGlobalVector(WaterAId, new Vector4(F("water.matte"), F("water.shadow"), F("water.cover"), F("water.shadow_soft")));
            Shader.SetGlobalVector(WaterBId, new Vector4(F("water.grain"), F("water.refl"), F("water.deep_k"), F("water.shadow_k")));
            Shader.SetGlobalVector(WaterDeepId, V(Lin("water.deep")));
            Shader.SetGlobalVector(AbyssId, V(Lin("water.abyss"), F("water.abyss_k")));
            Shader.SetGlobalFloat(AbyssDepthId, F("water.abyss_depth"));
            Shader.SetGlobalVector(ShadowSoftId, new Vector4(F("shadow.soft"), F("shadow.soft_k"), Mathf.Clamp(F("shadow.taps"), 1f, 16f), F("shadow.soft_max")));
            Shader.SetGlobalVector(WrapId, new Vector4(F("leaf.wrap"), F("stem.wrap"), F("flower.wrap"), F("bank.wrap")));
            Shader.SetGlobalVector(FlattenId, new Vector4(F("leaf.flatten"), F("flower.flatten"), 0f, 0f));
            Shader.SetGlobalVector(SkyDepthId, new Vector4(F("sky.cover_depth"), 0f, 0f, 0f));
            Shader.SetGlobalVector(BounceLeafId, V(Lin("bounce.leaf") * F("bounce.leaf_k")));
            Shader.SetGlobalVector(BounceWaterId, V(Lin("bounce.water") * F("bounce.water_k")));
            Shader.SetGlobalVector(BounceBId, new Vector4(F("bounce.water_height"), 0f, 0f, 0f));
            Shader.SetGlobalVector(KeySoftId, new Vector4(F("flower.key_soft"), 0f, 0f, 0f));
            Shader.SetGlobalVector(FaceSoftId, new Vector4(F("leaf.face_soft"), F("stem.face_soft"), F("flower.face_soft"), 0f));
            Shader.SetGlobalVector(WaterMurkId, V(Lin("water.murk")));
            Shader.SetGlobalVector(WaterTintId, V(Lin("water.tint")));

            // TimeOfDay's sun, turned to the stream's (TimeOfDay set it this frame in Update; this is after it)
            var sun = g != null && g.timeOfDay != null ? g.timeOfDay.sun : RenderSettings.sun;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Slerp(sun.transform.rotation, Quaternion.LookRotation(-toSun), lit);
                sun.color = Color.Lerp(sun.color, Srgb("sun.colour"), lit);
                sun.intensity = Mathf.Lerp(sun.intensity, S / Mathf.PI * F("sun.unity_k"), lit);
                if (sun.shadows == LightShadows.None) sun.shadows = LightShadows.Hard;
                sun.shadowStrength = Mathf.Lerp(sun.shadowStrength, 1f, lit);
            }
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null && F("shadow.distance") > 0f)
            {
                if (savedShadowDistance < 0f) savedShadowDistance = asset.shadowDistance;
                asset.shadowDistance = Mathf.Lerp(savedShadowDistance, F("shadow.distance"), lit);
            }
            // post: as chapter 1 (RECIPE 9.7)
            int tm = (int)F("post.tonemap");
            tone.mode.Override(tm == 1 ? TonemappingMode.Neutral : tm == 2 ? TonemappingMode.ACES : TonemappingMode.None);
            bloomFx.intensity.Override(F("post.bloom"));
            color.postExposure.Override(F("post.exposure"));
            if (PostFX.I != null)
            {
                if (savedVignette < 0f) savedVignette = PostFX.I.vignetteBase;
                PostFX.I.vignetteBase = Mathf.Lerp(savedVignette, F("post.vignette"), lit);
            }
            if (F("post.kuwahara_radius") > 0f)
            {
                float r = Shader.GetGlobalFloat(RadiusId);
                Shader.SetGlobalFloat(RadiusId, Mathf.Lerp(r, F("post.kuwahara_radius"), lit));
            }
            // the sky the camera sees
            var sky = RenderSettings.skybox;
            if (F("sky.seen_on") > 0.5f && sky != null && sky.HasProperty("_Horizon"))
            {
                sky.SetColor("_Horizon", Color.Lerp(sky.GetColor("_Horizon"), Srgb("sky.seen_horizon"), lit));
                if (sky.HasProperty("_Zenith")) sky.SetColor("_Zenith", Color.Lerp(sky.GetColor("_Zenith"), Srgb("sky.seen_top"), lit));
                var cam = Camera.main;
                if (cam != null) cam.backgroundColor = Color.Lerp(cam.backgroundColor, Srgb("sky.seen_horizon"), lit);
            }
            // the old toon shader's shadow colour (Lulu, the boat, the dog), passed as TimeOfDay passes it
            if (F("toon.shade_on") > 0.5f)
                Shader.SetGlobalColor(ShadeId, Color.Lerp(Shader.GetGlobalColor(ShadeId), Srgb("toon.shade"), lit));
        }

        void RestoreShared()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null && savedShadowDistance >= 0f) { asset.shadowDistance = savedShadowDistance; savedShadowDistance = -1f; }
            if (PostFX.I != null && savedVignette >= 0f) { PostFX.I.vignetteBase = savedVignette; savedVignette = -1f; }
        }

        void OnDisable()
        {
            lit = 0f;
            Shader.SetGlobalFloat(LitId, 0f);
            Shader.SetGlobalVector(ToonRiverId, Vector4.zero);
            Shader.SetGlobalVector(NearId, Vector4.zero);
            Shader.SetGlobalVector(RollAId, Vector4.zero);
            Shader.SetGlobalVector(WaterDId, Vector4.zero);
            Shader.SetGlobalVector(WaterEId, Vector4.zero);
            Shader.SetGlobalFloat(UnderId, 0f); under = 0f; Shader.SetGlobalFloat(NearOffId, 0f);
            if (vol != null) vol.weight = 0f;
            RestoreShared();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (vol != null && vol.sharedProfile != null) Destroy(vol.sharedProfile);
        }
    }
}
