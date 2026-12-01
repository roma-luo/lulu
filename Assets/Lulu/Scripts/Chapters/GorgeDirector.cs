using System.Collections;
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
    /// The gorge's light, sky and air (chapter 4, 40_Gorge; Docs/GORGE_UNITY.md, PAINTERLY_RECIPE §10.2), after
    /// AlpineDirector's pattern. Reads Resources/Gorge/gorge_scene.json and an optional tuning file
    /// (-gorge-tune "abs.json": a flat {"name": value} table, // comments allowed) that overrides:
    ///   · any of the export's keys (flattened: "time.sampled.25.sun.strength", "s_to_t.keys.1" ...),
    ///   · the director's own (gorge.*: Keys below, with their defaults and what each does),
    ///   · any material property of the gorge's materials: "mat.&lt;material name&gt;.&lt;_Property&gt;" (one number, or 3–4 for a
    ///     colour / vector; "mat.*._Prop" = every gorge material that has it),
    ///   · any shader global: "global.&lt;_Name&gt;" (one number or 4).
    /// The file is read when the scene wakes, again whenever it changes (checked once a second), and before every shot of
    /// -gorgeshot, so: change the file, run the exe again, look.
    ///
    /// Every frame (LateUpdate, after RiverLight's) it turns how far Lulu has walked along the gorge's line (s, only
    /// forwards) into the time of day t (s_to_t), looks t up in the export's own sampled table (time.sampled, 101 rows that
    /// are Blender's time_of_day() and lights() computed: no key tables re-implemented here) and sets the _Gorge* shader
    /// globals, the sun (TimeOfDay's one light), the sky (Lulu/GorgeSky), the exposure (its own Volume's Post Exposure),
    /// the painterly filter (_LuluPainterly*), the stars (TimeOfDay's particles), the cloud cards.
    /// While the chapter is the gorge it owns those (as AlpineDirector does chapter 1): TimeOfDay.external, the skybox, the
    /// fog off, Boot's far white tower hidden, the camera's far plane, URP's shadow distance and cascades; Release() puts
    /// all of it back (the scene unloading, the chapter moving on). Before (the river, with 40_Gorge streamed in early) it
    /// only feeds its own shaders, from the light the river has set.
    /// The river's lotus in the gorge's first 110 m use the river's materials, lit by RiverLight's globals, which RiverLight
    /// only drives while the chapter is the river: in the gorge this keeps _LuluRiverLit up and gives the river shaders the
    /// gorge's sun (gorge.lotus.*). The leaves' other globals stay as RiverLight last set them.
    /// </summary>
    [DefaultExecutionOrder(2100)]
    public class GorgeDirector : MonoBehaviour
    {
        public Transform root;              // the export's root: carries GorgeAnchor's pose
        public Material skyMaterial;
        public Transform cardRoot;
        public Chapter4Gorge chapter;
        /// <summary>Hidden/Lulu/GorgePaint (the anisotropic Kuwahara; a material so the shader is in the build)</summary>
        public Material paintMaterial;
        /// <summary>Lulu/GorgeWater (the renderers using it go on the Water layer: the mirror leaves them out)</summary>
        public Material waterMaterial;
        /// <summary>The sandbar's grass blades (set up and fed from gorge.grass_* here)</summary>
        public GorgeGrass grass;

        public static GorgeDirector Current { get; private set; }
        public AlpineParams P { get; private set; }
        public GorgeRoute Route { get; private set; }
        /// <summary>The furthest s Lulu has come along the gorge's line (only forwards), and the t it gives.</summary>
        public float MaxS { get; private set; } = -1000f;
        public float CurrentS { get; private set; } = -1000f;
        public float T { get; private set; }
        /// <summary>Test / shot mode: t set from outside (-1 = by walking).</summary>
        [System.NonSerialized] public float forcedT = -1f;
        [System.NonSerialized] public bool forceOwn;
        public bool Owning => state == State.Active;

        enum State { Passive, Active }
        State state = State.Passive;
        string tunePath;
        System.DateTime tuneStamp;
        float nextLook;
        Light sun;
        Volume vol;
        ColorAdjustments color; Tonemapping tone; Bloom bloomFx;
        float own;      // 0..1: how far the gorge's light has taken over from what was there (activate_fade)
        readonly List<GorgeCard> cards = new List<GorgeCard>();
        readonly List<Material> mats = new List<Material>();
        Row[] rows;

        // ---------------------------------------------------------------- the director's own keys (gorge.*)
        /// <summary>name, default, what it does. Written out (with every material's properties) by SceneBuilder.BuildGorge
        /// to Tools/gorge/gorge_tune.example.json.</summary>
        public static readonly (string name, float[] def, string doc)[] Keys =
        {
            ("gorge.t_force", new[] { -1f }, "t fixed (0 .. 1) instead of by walking; -1 = by walking"),
            ("gorge.t_smooth", new[] { 0.5f }, "s -> t between the stations' keys: 0 linear .. 1 each stretch eased in and out"),
            ("gorge.t_speed", new[] { 0.05f }, "the most t may move in a second (live play; shots set it at once)"),
            ("gorge.clip_s", new[] { 0f }, "anything of the export (walls, floor, water) with s under this is not drawn: it lies over the river's own stretch (the river's valley and water run to s ~30)"),
            ("gorge.activate_fade", new[] { 2.5f }, "seconds the gorge's light takes over from the river's when chapter 4 starts"),
            ("gorge.sun_k", new[] { 1f }, "x the key light on the gorge's shaders (strength / pi x colour)"),
            ("gorge.light_k", new[] { 1f }, "x the URP light's intensity (= strength / pi x this): Lulu, the boat (Lulu/Toon)"),
            ("gorge.sun_dip", new[] { 0.385f, 0.398f, 0.422f, 0.435f }, "the sun's jump (t 0.40 -> 0.42, az -140 -> 60): its strength goes down from x to 0 at y, stays 0 to z, back up by w"),
            ("gorge.moon_k", new[] { 1f }, "x the moon as the key light (MOON_LIGHT x MOONLIGHT_FADE) once the sun is under"),
            ("gorge.fill_k", new[] { 1f }, "x the fill light (FILL_*)"),
            ("gorge.night_key_k", new[] { 1f }, "x the cold key on the walls (SC_NIGHT_KEY)"),
            ("gorge.sky_k", new[] { 1f }, "x the sky's light on everything"),
            ("gorge.sky_up_mix", new[] { 0.84f }, "the sky light on a face looking up: horizon (0) .. zenith (1); 0.84 = the cosine-weighted mean of the export's gradient (SKY_GRAD 0.7)"),
            ("gorge.sky_side_mix", new[] { 0.35f }, "the same for a vertical face (it sees the upper half of its hemisphere's sky, mostly low)"),
            ("gorge.ground_colour", new[] { 0.62f, 0.55f, 0.44f }, "sRGB: the floor seen from below (the light from beneath)"),
            ("gorge.ground_k", new[] { 0.2f }, "the share of the floor seen from the walls that is sunlit sand (the rest is water, shade, the other wall): x the sun on it + the sky"),
            ("gorge.bounce_colour", new[] { 1.0f, 0.80f, 0.58f }, "sRGB: the warm light bounced up off the sand and the lit walls"),
            ("gorge.bounce_k", new[] { 0.18f }, "x the sun on the floor: the bounce's strength"),
            ("gorge.bounce_h", new[] { 25f }, "metres over the floor the bounce fades over (63 %)"),
            ("gorge.shadow_distance", new[] { 400f }, "URP shadow distance while the gorge owns the light (m)"),
            ("gorge.shadow_cascades", new[] { 4f }, "URP shadow cascades (1 .. 4)"),
            ("gorge.shadow_split", new[] { 0.04f, 0.14f, 0.38f }, "the 4-cascade splits (shares of the distance)"),
            ("gorge.shadow_strength", new[] { 1f }, "how much the cast shadows count (0 none)"),
            ("gorge.shadow_offset", new[] { 0.08f }, "m the shadow lookup moves off the surface"),
            ("gorge.shadow_soft", new[] { 0.12f }, "penumbra radius (m); SUN_ANGLE 0.8 deg is small"),
            ("gorge.shadow_taps", new[] { 4f }, "taps for the penumbra (1 = one hard lookup)"),
            ("gorge.haze_k", new[] { 1f }, "x the day haze's amount (HAZE_KEYS)"),
            ("gorge.haze_low_below", new[] { 5f }, "HAZE_LOW_BELOW: the low air starts this far under the camera"),
            ("gorge.night_air_t", new[] { 0.86f, 0.92f }, "t: the day haze turns into the night's air (HAZE_NIGHT_T 0.9) between x and y"),
            ("gorge.exposure", new[] { 0f }, "stops added to EXPOSURE_KEYS (Volume Post Exposure)"),
            ("gorge.exposure_k", new[] { 1f }, "x EXPOSURE_KEYS"),
            ("gorge.tonemap", new[] { 0f }, "0 none (Blender's Standard), 1 Neutral, 2 ACES"),
            ("gorge.bloom", new[] { 0f }, "bloom intensity"),
            ("gorge.paint", new[] { 0f }, "x the OLD painterly filter of the other chapters (Lulu/Painterly, square Kuwahara: it only rounds; 2026-11-25 off, gorge.kuwahara replaces it)"),
            ("gorge.paint_fade", new[] { 0.78f, 0.92f }, "t: the painterly filters (both) fade out from x to y (10.3)"),
            ("gorge.paint_radius", new[] { 2.5f }, "_LuluPainterlyRadius (px at 1080 high; 6 made squares in chapter 1)"),
            ("gorge.kuwahara", new[] { 1f }, "the gorge's own painting filter (GorgePaint: anisotropic Kuwahara, Blender's PAINT_FILTER): its mix, x the export's paint by t, x paint_fade. This is what straightens the creases' 1 m stairs and pulls the stroke noise into long hard-edged strokes in the Blender frame. 0 = off"),
            ("gorge.kuwahara_size", new[] { 4f }, "PAINT_SIZE: the brush's radius, px at 960 wide (scaled with the screen's width: 5.7 px at 1376)"),
            ("gorge.kuwahara_sharp", new[] { 8f }, "q: how decisively the calmest sector wins (more = harder edges between the patches; Kyprianidis 8)"),
            ("gorge.kuwahara_ecc", new[] { 1f }, "PAINT_ECCENTRICITY: how far the brush stretches along the edges (more = longer strokes)"),
            ("gorge.kuwahara_uniformity", new[] { 4f }, "the uniformity: blur radius of the edge directions, px at 960 wide (more = straighter, calmer strokes)"),
            ("gorge.refl", new[] { 1f }, "the planar mirror (GorgeReflection): strength 0 .. 1 (0 = off: the water falls back to the screen-space march)"),
            ("gorge.refl_res", new[] { 0.75f }, "its texture's size, share of the screen each way"),
            ("gorge.refl_shadows", new[] { 1f }, "cast shadows in the mirror (1) or not (0; cheaper)"),
            ("gorge.refl_clip", new[] { 0.03f }, "m over the water under which nothing is mirrored (the bed)"),
            ("gorge.kuwahara_in", new[] { 0.05f, 0.15f }, "t over which gorge.kuwahara comes in. The default keeps pool (t 0) as it was (the lead has not decided on pool); [-2, -1] = on from the start, as Blender (its pool frame is filtered too)"),
            ("gorge.far_shots_only", new[] { 1f, 0.08f, 0.1f }, "x: 1 = the far peaks the export marks for one station only (massif_2 shallows, massif_3 dry) are seen only near that station's t (Blender hides them elsewhere), 0 = all always; y: t either side over which they fade; z: under this t nothing is hidden (keeps pool, t 0, as it was; -1 = as Blender at pool too)"),
            ("gorge.cards_shots_only", new[] { 1f, 0.08f, -1f }, "the same for the cloud / mist cards (the day clouds: shallows .. mouth; the night's: sink). z -1: at pool too, as Blender (pool had faint soft clouds before; with the new crisp clouds they would be a new thing in that approved frame)"),
            ("gorge.shadow_res", new[] { 4096f }, "URP main light shadow map resolution while the gorge owns the light (1024 .. 8192)"),
            ("gorge.stars_k", new[] { 1f }, "x the stars (TimeOfDay's particles) by STAR_FADE"),
            ("gorge.moon_bright", new[] { 6f }, "MOON_BRIGHT: the moon disc in the sky"),
            ("gorge.moon_radius", new[] { 1f }, "MOON_RADIUS (deg)"),
            ("gorge.moon_cut", new[] { 0.45f, 0.95f }, "MOON_CUT_OFFSET, MOON_CUT_SIZE: the crescent's bite"),
            ("gorge.cards_on", new[] { 1f }, "the cloud / mist cards (0 = hidden)"),
            ("gorge.cards_alpha", new[] { 1f }, "x their opacity (2026-11-25: 1, Blender's; 0.6 was for the old soft heaps)"),
            ("gorge.lotus_river_lit", new[] { 1f }, "keep the river's real light on the lotus (_LuluRiverLit) in the gorge"),
            ("gorge.lotus_drive_sun", new[] { 1f }, "give the river's shaders the gorge's key light (_RiverSunDir / _RiverSunCol)"),
            ("gorge.lotus_sun_k", new[] { 1f }, "x that light on them"),
            ("gorge.lotus_relink", new[] { 1f }, "(2026-12-01) at wake, put the river's materials back on the gorge's lotus instances (leaf_<layer>, leaf_pad, flower, bud, cattail by the export's lists): Lulu/Art/Sync re-makes every prefab's Model child, which orphans 40_Gorge's material overrides, and the leaves came out white (the prefab's own toon_model_twosided). 0 = leave them as the scene has them"),
            ("gorge.lotus_handoff", new[] { 1f }, "(2026-12-01) 1 = at the hand-over the river shaders' sun (_RiverSunDir / _RiverSunCol) goes from the river's to the gorge's with the take-over (activate_fade, as the URP sun and its shadows do), and _LuluRiverLit never dips below what it was; 0 = as before (the sun swapped in one frame, the lit dipped to ~0.4 for a second)"),
            ("gorge.vol_fade", new[] { 1f }, "(2026-12-01) 1 = the gorge's post volume (exposure, bloom, tonemap) comes in with the take-over (weight = activate_fade's 0..1); 0 = weight 1 at once (as before: the exposure stepped in one frame)"),
            ("gorge.lulu_shade_k", new[] { 1f }, "Lulu/Toon's shadow colour (_LuluShadeColor) = the sky's side light x this"),
            ("gorge.camera_far", new[] { 12000f }, "the camera's far plane while owning (the far peaks are 8 km off)"),
            ("gorge.hide_tower", new[] { 1f }, "hide Boot's far white tower while owning"),
            ("gorge.unload_river_s", new[] { 330f }, "s past which the river (30_River) is unloaded, the boat moved to the persistent scene first"),
            ("gorge.lotus_on", new[] { 1f }, "the gorge's own lotus instances (leaves, flowers, reeds, pads from the export; not the river's) shown"),
            ("gorge.scenery_on", new[] { 1f }, "the generated props (bushes, trees, reeds, river rocks) shown"),
            ("gorge.walls_on", new[] { 1f }, "the rock (walls, boulders, back walls, upland) shown"),
            // ---- (2026-11-25) the sandbar's real grass blades (GorgeGrass + Lulu/GorgeBlade, GORGE_UNITY §8c). Where they stand
            // follows the floor's painted grass (mat.gorge_ground._GrassS / _GrassCut / _GrassPatch / _GrassRag ...)
            ("gorge.grass_on", new[] { 1f }, "the grass blades (0 = off: the floor's painted grass as before)"),
            ("gorge.grass_density", new[] { 55f }, "tufts per m2 near the camera (chapter 1: 60; each tuft 8-13 blades)"),
            ("gorge.grass_dist", new[] { 90f, 14f }, "x: tufts out to this many m from the camera; y: full density within this radius, beyond it falls with 1/r^2"),
            ("gorge.grass_far", new[] { 3f, 45f, 0.45f }, "x: x the density at the near radius beyond it; y: from this distance (m) the tufts thin to z of the density and grow by 1/sqrt(z) (the same cover, fewer draws)"),
            ("gorge.grass_height", new[] { 0.22f, 0.42f }, "a tuft's height (m), lowest .. tallest (chapter 1's were 0.25-0.5: the dry gorge's are lower)"),
            ("gorge.grass_grow", new[] { 70f }, "farther tufts bigger: x (1 + distance / this)"),
            ("gorge.grass_edge", new[] { 0.025f, 0.5f }, "x: the ragged edge: the floor's cover from (_GrassCut - x) no tufts .. (_GrassCut + x) all of them; y: tufts at the very edge are this share as tall"),
            ("gorge.grass_min_up", new[] { 0.78f }, "no tufts where the floor's normal y is under this (the steep sand under the walls)"),
            ("gorge.grass_build_ms", new[] { 4f }, "ms a frame spent filling the cells round the camera (0 = all at once)"),
            ("gorge.grass_fade", new[] { 60f, 90f }, "the tufts sink into the ground between these distances (m), so the stand has no far edge"),
            ("gorge.grass_wind", new[] { 0.02f, 1.3f }, "x: sway (m at 1 m high), y: speed"),
            ("gorge.grass_tip_mode", new[] { 1f }, "the tips' fade: 0 dithered on the screen (as chapter 1; crawls over the blades when the camera moves), 1 each blade cut at its own height (stable)"),
            ("gorge.grass_far_flat", new[] { 12f, 40f, 0.8f }, "against the far shimmer: from x to y m the blades go over to the stand's seen-as-a-whole colour, by z (0 = off)"),
            ("gorge.grass_freeze", new[] { 0f }, "(a check) 1 = a filled cell is never refilled when the camera's distance band changes (no density / size pops; the far bands stay as dense as they were filled)"),
            ("gorge.grass_trans_share", new[] { 0.7f }, "the translucent share of a blade's light (TASTE grass 6)"),
            ("gorge.grass_ground_len", new[] { 0.55f }, "the blade's lower share that IS the ground's colour (TASTE grass 1)"),
            ("gorge.grass_ground_flat", new[] { 0.25f }, "how much of the shadow's dark the ground part ignores (0 = the walls' and Lulu's shadows in full; chapter 1 0.75, but there the blades cast shadows, here they cast none)"),
            ("gorge.grass_tip_fade", new[] { 0.6f, 0.7f }, "x: the tip fades out (dithered) by this much, y: from this share of the blade (TASTE grass 5)"),
            ("gorge.grass_foot", new[] { 0.4f, 0.45f }, "x: the foot's length (share of the blade), y: how far it goes to the foot colour"),
            ("gorge.grass_tip", new[] { 0.55f, 0.3f }, "x: the tip colour from this share of the blade, y: how much"),
            ("gorge.grass_patch", new[] { 0.25f, 0.42f, 0.6f, 0.7f }, "the big light / deep patches (TASTE grass 2; blades and floor read the same): x noise scale (per m), y..z its lo..hi, w how far to the patch colour"),
            ("gorge.grass_front", new[] { 0.15f, 0.25f, 0.4f }, "the patches and tips read with the sun behind the eye too: x light patches lifted, y deep ones dropped, z tip colour share on the diffuse side"),
            ("gorge.grass_sky", new[] { 0.7f }, "the share of the open sky the grass sees in the canyon"),
            ("gorge.grass_shadow_pass", new[] { 0.5f }, "the sun's share still coming through a shadow onto the blades"),
            ("gorge.grass_bright", new[] { 1f }, "x the grass (blades and the floor's grass)"),
            ("gorge.grass_avg", new[] { 0.6f, 50f, 90f }, "the floor's grass turns toward the stand seen as a whole by x, from y to z m (where the tufts sink away)"),
            ("gorge.grass_dry_k", new[] { 1f }, "the most it dries toward straw along the gorge (from the floor's _GrassS z..w)"),
            ("gorge.grass_col_trans", new[] { 0.82f, 0.8f, 0.4f }, "sRGB: the light through a blade (olive-yellow, not fluorescent)"),
            ("gorge.grass_col_trans2", new[] { 0.64f, 0.67f, 0.29f }, "sRGB: the same, the other end of the blades' random"),
            ("gorge.grass_col_base", new[] { 0.48f, 0.54f, 0.24f }, "sRGB: a blade's face toward the eye"),
            ("gorge.grass_col_foot", new[] { 0.4f, 0.47f, 0.19f }, "sRGB: the foot, light through"),
            ("gorge.grass_col_base_foot", new[] { 0.26f, 0.32f, 0.13f }, "sRGB: the foot, face"),
            ("gorge.grass_col_patch", new[] { 0.44f, 0.49f, 0.19f }, "sRGB: the deep patches' colour"),
            ("gorge.grass_col_tip", new[] { 0.88f, 0.84f, 0.5f }, "sRGB: the lit tip"),
            ("gorge.grass_col_ground", new[] { 0.52f, 0.56f, 0.27f }, "sRGB: the ground under the stand (= the blades' feet), light patches"),
            ("gorge.grass_col_ground2", new[] { 0.41f, 0.47f, 0.21f }, "sRGB: the same, deep patches"),
            ("gorge.grass_col_dry_trans", new[] { 0.8f, 0.7f, 0.42f }, "sRGB: dried, light through"),
            ("gorge.grass_col_dry_ground", new[] { 0.58f, 0.5f, 0.32f }, "sRGB: dried, the ground and faces"),
            // ---- (2026-11-25, GORGE_UNITY §8f) the night: sink and mouth. Every weight below is 0 at the day stations' t
            // (pool 0, shallows 0.25, dry 0.45), so they are untouched
            ("gorge.moon_key_el", new[] { 3f, 0.5f }, "the key light goes over from the sun to the moon as the sun sinks: the sun in full above x deg of elevation, the moon in full under y; between, one fades out to nothing before the other comes in (no swing of the shadows). Blender lights sink (sun 0.7 deg, x 1.0) with the moon only to the eye; the sun as the one key made the sand on the left warm brown-red"),
            ("gorge.night_sand_t", new[] { 0.6f, 0.72f }, "t over which the night sand comes in (NightSand.hlsl on the floor: ripples, sheen, glitter, specks, rim; where: the export's ripk / glitk by s). Before x: none"),
            ("gorge.night_rock_t", new[] { 0.6f, 0.74f }, "t over which the walls go over to night (mat._NightStrata: the layers' bands, lines, lips and ledge sand thinned; mat._NightLift: the turned-down faces lifted, the crease band thinned)"),
            ("gorge.moon_glow", new[] { 0.6f, 7f, 0.9f }, "SC_MOON_GLOW: x opacity, y radius (deg), z brightness of the soft glow round the moon (in the sky shader; x night_layers_k). 0 = none"),
            ("gorge.moon_glow_colour", new[] { 0.62f, 0.72f, 1f }, "sRGB: its colour (SC_MOON_GLOW[3]; cold, not the old warm halo card)"),
            ("gorge.night_cards_hold", new[] { 1f }, "1 = the night's cards (the saddle's mist, the heaps) stay on from their station (sink) to the end (Blender: sink only; mouth had none)"),
            ("gorge.night_halo_card", new[] { 0f }, "the old halo card round the moon (warm, flat): 0 = hidden (the sky's moon glow replaces it), 1 = shown"),
            ("gorge.night_heaps", new[] { 1f }, "the night heaps (sc_vheap_*: Blender's volume clouds SC_VCLOUD_HEAPS as painted cards) shown"),
            ("gorge.heap_size", new[] { 1f, 1f }, "x the night heaps' width, height (each about its base middle; their domes are made anew)"),
            ("gorge.heap_lift", new[] { 0f, 0f }, "x: metres the night heaps' bases are raised; y: degrees they are all turned about the sink camera (+ = to the right)"),
            ("gorge.heap_key", new[] { -70f, 40f, 1f },"SC_VCLOUD_KEY: the heaps' own key (azimuth, elevation deg; z x their lit colour): lit top-left, shaded right and under"),
        };

        /// <summary>The groups under the root that the *_on keys switch.</summary>
        void ShowGroups()
        {
            if (root == null) return;
            void Set(string child, string key)
            {
                var t = root.Find(child);
                if (t != null) t.gameObject.SetActive(F(key) > 0.5f);
            }
            Set("Lotus", "gorge.lotus_on");
            Set("Scenery", "gorge.scenery_on");
            Set("gorge_rock", "gorge.walls_on");
        }

        // ---------------------------------------------------------------- the sampled table
        struct Row
        {
            public float nf, stars, moonVis, moonf, sunAz, sunEl, sunStr, moonStr, fillStr, nkStr, skyLight, leftAmt, zenDark, exposure, sunGlowAz, dayK, nightK, paint;
            public Vector3 sunCol, toSun, toMoon, fillTo, nkTo, skyTop, skyHor, skyLightCol, skyGlow, skyLow, sunGlow, hazeCool, hazeWarm;
            public float hStart, hReach, hAmount, hLow, hHeight, aStart, aDist, aBright;
        }

        Row ReadRow(int i)
        {
            string k = "time.sampled." + i + ".";
            var r = new Row
            {
                nf = P.F(k + "nf", 0f), stars = P.F(k + "stars", 0f), moonVis = P.F(k + "moon_vis", 0f), moonf = P.F(k + "moonf", 0f),
                sunAz = P.F(k + "sun.az", 0f), sunEl = P.F(k + "sun.el", 30f), sunStr = P.F(k + "sun.strength", 4f),
                sunCol = P.V3(k + "sun.colour_linear", Vector3.one), toSun = P.V3(k + "sun.to_sun", new Vector3(0f, 0.7f, 0.7f)),
                toMoon = P.V3(k + "moon.to_moon", new Vector3(0.13f, 0.29f, 0.95f)), moonStr = P.F(k + "moon.strength", 0f),
                fillStr = P.F(k + "fill.strength", 0f), fillTo = P.V3(k + "fill.to_light", Vector3.up),
                nkStr = P.F(k + "night_key.strength", 0f), nkTo = P.V3(k + "night_key.to_light", Vector3.up),
                skyTop = P.V3(k + "sky_top_srgb", new Vector3(0.4f, 0.58f, 0.84f)), skyHor = P.V3(k + "sky_horizon_srgb", new Vector3(0.9f, 0.9f, 0.85f)),
                skyLight = P.F(k + "sky_light", 1f), skyLightCol = P.V3(k + "sky_light_colour", Vector3.one),
                leftAmt = P.F(k + "sky_left_amount", 0f), zenDark = P.F(k + "sky_zenith_dark", 0f),
                skyGlow = P.V3(k + "sky_glow_srgb", Vector3.zero), skyLow = P.V3(k + "sky_low_srgb", Vector3.zero),
                sunGlow = P.V3(k + "sun_glow_srgb", Vector3.zero), sunGlowAz = P.F(k + "sun_glow_az", 0f),
                exposure = P.F(k + "exposure_stops", 0f),
                hStart = P.F(k + "haze.start", 60f), hReach = P.F(k + "haze.reach", 320f), hAmount = P.F(k + "haze.amount", 0.8f),
                hazeCool = P.V3(k + "haze.cool_srgb", new Vector3(0.66f, 0.7f, 0.88f)), hazeWarm = P.V3(k + "haze.warm_srgb", new Vector3(1f, 0.92f, 0.8f)),
                hLow = P.F(k + "haze.low", 0.55f), hHeight = P.F(k + "haze.height", 45f),
                aStart = P.F(k + "night_air.start", 150f), aDist = P.F(k + "night_air.dist", 4000f), aBright = P.F(k + "night_air.bright", 0.9f),
                dayK = P.F(k + "day_layers_k", 1f), nightK = P.F(k + "night_layers_k", 0f), paint = P.F(k + "paint", 1f),
            };
            return r;
        }

        static float L(float a, float b, float u) => a + (b - a) * u;
        static Vector3 L(Vector3 a, Vector3 b, float u) => a + (b - a) * u;

        Row Sample(float t)
        {
            if (rows == null || rows.Length == 0) return default;
            float f = Mathf.Clamp01(t) * (rows.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(f), rows.Length - 2);
            if (i < 0) return rows[0];
            float u = f - i;
            Row a = rows[i], b = rows[i + 1];
            return new Row
            {
                nf = L(a.nf, b.nf, u), stars = L(a.stars, b.stars, u), moonVis = L(a.moonVis, b.moonVis, u), moonf = L(a.moonf, b.moonf, u),
                sunAz = L(a.sunAz, b.sunAz, u), sunEl = L(a.sunEl, b.sunEl, u), sunStr = L(a.sunStr, b.sunStr, u), moonStr = L(a.moonStr, b.moonStr, u),
                fillStr = L(a.fillStr, b.fillStr, u), nkStr = L(a.nkStr, b.nkStr, u), skyLight = L(a.skyLight, b.skyLight, u),
                leftAmt = L(a.leftAmt, b.leftAmt, u), zenDark = L(a.zenDark, b.zenDark, u), exposure = L(a.exposure, b.exposure, u),
                sunGlowAz = Mathf.LerpAngle(a.sunGlowAz, b.sunGlowAz, u), dayK = L(a.dayK, b.dayK, u), nightK = L(a.nightK, b.nightK, u), paint = L(a.paint, b.paint, u),
                sunCol = L(a.sunCol, b.sunCol, u), toSun = Vector3.Slerp(a.toSun, b.toSun, u), toMoon = Vector3.Slerp(a.toMoon, b.toMoon, u),
                fillTo = Vector3.Slerp(a.fillTo, b.fillTo, u), nkTo = Vector3.Slerp(a.nkTo, b.nkTo, u),
                skyTop = L(a.skyTop, b.skyTop, u), skyHor = L(a.skyHor, b.skyHor, u), skyLightCol = L(a.skyLightCol, b.skyLightCol, u),
                skyGlow = L(a.skyGlow, b.skyGlow, u), skyLow = L(a.skyLow, b.skyLow, u), sunGlow = L(a.sunGlow, b.sunGlow, u),
                hazeCool = L(a.hazeCool, b.hazeCool, u), hazeWarm = L(a.hazeWarm, b.hazeWarm, u),
                hStart = L(a.hStart, b.hStart, u), hReach = L(a.hReach, b.hReach, u), hAmount = L(a.hAmount, b.hAmount, u),
                hLow = L(a.hLow, b.hLow, u), hHeight = L(a.hHeight, b.hHeight, u),
                aStart = L(a.aStart, b.aStart, u), aDist = L(a.aDist, b.aDist, u), aBright = L(a.aBright, b.aBright, u),
            };
        }

        // ---------------------------------------------------------------- parameters
        public static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length; i++)
                if (a[i] == name) return i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : "";
            return null;
        }

        float[] Def(string name) { foreach (var k in Keys) if (k.name == name) return k.def; return new[] { 0f }; }
        public float F(string name) => P.F(name, Def(name)[0]);
        Vector2 V2(string name) { var d = Def(name); return P.V2(name, new Vector2(d[0], d.Length > 1 ? d[1] : d[0])); }
        Vector4 V4(string name) { var d = Def(name); return P.V4(name, new Vector4(d[0], d.Length > 1 ? d[1] : 0f, d.Length > 2 ? d[2] : 0f, d.Length > 3 ? d[3] : 0f)); }
        Color Srgb(string name) { var d = Def(name); var c = P.Col(name, new Color(d[0], d.Length > 1 ? d[1] : d[0], d.Length > 2 ? d[2] : d[0])); return c; }
        static Vector4 Lin(Vector3 srgb) => new Vector4(Mathf.GammaToLinearSpace(Mathf.Max(srgb.x, 0f)), Mathf.GammaToLinearSpace(Mathf.Max(srgb.y, 0f)), Mathf.GammaToLinearSpace(Mathf.Max(srgb.z, 0f)), 1f);
        static Vector4 Lin(Color c) => Lin(new Vector3(c.r, c.g, c.b));
        static Color ToSrgb(Vector3 l) => new Color(Mathf.LinearToGammaSpace(Mathf.Max(l.x, 0f)), Mathf.LinearToGammaSpace(Mathf.Max(l.y, 0f)), Mathf.LinearToGammaSpace(Mathf.Max(l.z, 0f)), 1f);

        /// <summary>The export's JSON (Resources) and the tuning file over it; the materials' overrides applied.</summary>
        public void Reload()
        {
            P = new AlpineParams();
            var ta = Resources.Load<TextAsset>("Gorge/gorge_scene");
            if (ta != null) P.LoadJson(ta.text, false); else Debug.LogWarning("[Gorge] Resources/Gorge/gorge_scene.json missing: defaults only");
            if (!string.IsNullOrEmpty(tunePath))
            {
                if (File.Exists(tunePath))
                {
                    P.LoadJson(File.ReadAllText(tunePath), true);
                    tuneStamp = File.GetLastWriteTimeUtc(tunePath);
                    Debug.Log($"[Gorge] tuning {tunePath}: {P.overridden.Count} entries");
                }
                else Debug.LogWarning("[Gorge] tuning file not found: " + tunePath);
            }
            Route = new GorgeRoute(P);
            int n = (int)P.F("time.sampled.count", 0f);
            rows = new Row[n];
            for (int i = 0; i < n; i++) rows[i] = ReadRow(i);
            // (2026-12-01) once, before the overrides: the lotus instances' river materials, then the material list again
            if (!lotusRelinked) { lotusRelinked = true; if (RelinkLotus() > 0) CollectMaterials(); }
            ApplyOverrides();
            ShowGroups();
            ConfigureGrass();
            ConfigureHeaps();
        }

        // ---------------------------------------------------------------- (2026-11-25, §8f) the night heaps' size and place
        readonly Dictionary<GorgeCard, (Vector3 pos, Vector3 scale)> heapBase = new Dictionary<GorgeCard, (Vector3, Vector3)>();
        void ConfigureHeaps()
        {
            if (cards.Count == 0) return;
            var sz = V2("gorge.heap_size"); var lift = V2("gorge.heap_lift");
            Vector3 cam = P.V3("shots.sink.pos", Vector3.zero);
            foreach (var c in cards)
            {
                if (c == null || c.kind != 6) continue;
                if (!heapBase.ContainsKey(c)) heapBase[c] = (c.transform.localPosition, c.transform.localScale);
                var (bp, bsc) = heapBase[c];
                Vector3 off = bp - new Vector3(cam.x, bp.y, cam.z);
                off = Quaternion.Euler(0f, lift.y, 0f) * off;
                c.transform.localPosition = new Vector3(cam.x + off.x, bp.y + lift.x, cam.z + off.z);
                c.transform.localScale = new Vector3(bsc.x * Mathf.Max(sz.x, 0.05f), bsc.y * Mathf.Max(sz.y, 0.05f), 1f);
                c.aspect = c.transform.localScale.x / Mathf.Max(c.transform.localScale.y, 0.01f);
                c.MakeMass();
            }
        }

        // ---------------------------------------------------------------- the grass (gorge.grass_*)
        Vector4 grassDryZ;
        void ConfigureGrass()
        {
            if (grass == null) return;
            grass.on = F("gorge.grass_on") > 0.5f;
            grass.nearDensity = F("gorge.grass_density");
            var d = V4("gorge.grass_dist"); grass.maxDist = d.x; grass.nearR = d.y;
            var fa = V4("gorge.grass_far"); grass.farK = fa.x; grass.farThinFrom = fa.y; grass.farThin = fa.z;
            grass.height = V2("gorge.grass_height");
            grass.grow = F("gorge.grass_grow");
            var e = V4("gorge.grass_edge"); grass.edgeSoft = e.x; grass.edgeShort = e.y;
            grass.minUp = F("gorge.grass_min_up");
            grass.freeze = F("gorge.grass_freeze") > 0.5f;
            grass.buildMs = forcedT >= 0f ? 0f : F("gorge.grass_build_ms");
            grass.Setup(P, Route);
            // where it dries: the floor's _GrassS z..w (s) as the gorge's own z
            var gm = grass.groundMaterial;
            Vector4 gs = gm != null && gm.HasProperty("_GrassS") ? gm.GetVector("_GrassS") : new Vector4(150, 165, 268, 298);
            grassDryZ = new Vector4(Route != null ? Route.At(gs.z).z : gs.z, Route != null ? Route.At(gs.w).z : gs.w, F("gorge.grass_dry_k"), 0f);
        }

        void GrassGlobals()
        {
            bool on = grass != null && grass.on;
            Shader.SetGlobalVector("_GorgeGrassA", new Vector4(F("gorge.grass_trans_share"), F("gorge.grass_ground_len"), F("gorge.grass_ground_flat"), V2("gorge.grass_tip_fade").x));
            var tf = V2("gorge.grass_tip_fade"); var ft = V2("gorge.grass_foot"); var tp = V2("gorge.grass_tip");
            Shader.SetGlobalVector("_GorgeGrassB", new Vector4(tf.y, ft.x, ft.y, tp.x));
            var pa = V4("gorge.grass_patch");
            Shader.SetGlobalVector("_GorgeGrassC", pa);
            Shader.SetGlobalVector("_GorgeGrassD", new Vector4(tp.y, F("gorge.grass_sky"), F("gorge.grass_shadow_pass"), F("gorge.grass_bright")));
            Shader.SetGlobalVector("_GorgeGrassE", V4("gorge.grass_front"));
            var fd = V2("gorge.grass_fade"); var wd = V2("gorge.grass_wind");
            Shader.SetGlobalVector("_GorgeGrassFade", new Vector4(fd.x, fd.y, wd.x, wd.y));
            Shader.SetGlobalVector("_GorgeGrassDryZ", new Vector4(grassDryZ.x, grassDryZ.y, grassDryZ.z, on ? 1f : 0f));
            Shader.SetGlobalVector("_GorgeGrassAvg", V4("gorge.grass_avg"));
            var ff = V4("gorge.grass_far_flat");
            Shader.SetGlobalVector("_GorgeGrassF", new Vector4(F("gorge.grass_tip_mode"), ff.x, ff.y, ff.z));
            void C(string g, string key) { Shader.SetGlobalVector(g, Lin(Srgb(key))); }
            C("_GorgeGrassTrans", "gorge.grass_col_trans"); C("_GorgeGrassTrans2", "gorge.grass_col_trans2"); C("_GorgeGrassBase", "gorge.grass_col_base");
            C("_GorgeGrassFoot", "gorge.grass_col_foot"); C("_GorgeGrassBaseFoot", "gorge.grass_col_base_foot"); C("_GorgeGrassPatchCol", "gorge.grass_col_patch");
            C("_GorgeGrassTip", "gorge.grass_col_tip"); C("_GorgeGrassGround", "gorge.grass_col_ground"); C("_GorgeGrassGround2", "gorge.grass_col_ground2");
            C("_GorgeGrassDryTrans", "gorge.grass_col_dry_trans"); C("_GorgeGrassDryGround", "gorge.grass_col_dry_ground");
            Shader.SetGlobalMatrix("_GorgeWorldToLocal", root != null ? root.worldToLocalMatrix : Matrix4x4.identity);
        }

        void CollectMaterials()
        {
            mats.Clear();
            var seen = new HashSet<Material>();
            foreach (var r in gameObject.scene.GetRootGameObjects())
                foreach (var rend in r.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in rend.sharedMaterials)
                        if (m != null && seen.Add(m)) mats.Add(m);
            if (skyMaterial != null && seen.Add(skyMaterial)) mats.Add(skyMaterial);
        }

        // ---------------------------------------------------------------- (2026-12-01) the lotus instances' materials
        /// <summary>SceneBuilder.Gorge GorgeLotusFromS: instances further back than this (the gorge's own z) were never placed.</summary>
        const float LotusFromS = -15f;
        bool lotusRelinked;

        /// <summary>SceneBuilder.Gorge.GorgeLotus gives every lotus instance (a prefab: root, its "Model" child = the FBX) the river's
        /// material as a scene override on the Model's renderer. Lulu/Art/Sync Generated Assets destroys and re-instantiates every
        /// prefab's Model child, so that renderer's file id changes and the scene's overrides point at nothing: the leaves fell back
        /// to the prefab's own material (toon_model_twosided, white) and were white sheets from the river's end on (run_20261201_full2
        /// 46–50; since dbbb312, 2026-11-30). This puts the same materials back at wake, walking the export's lists in the builder's
        /// order (leaves, pads, flowers, reeds; the same skip), matching each instance by its prefab name. gorge.lotus_relink 0 = off.</summary>
        int RelinkLotus()
        {
            if (F("gorge.lotus_relink") < 0.5f || root == null) return 0;
            var group = root.Find("Lotus");
            if (group == null) { Debug.LogWarning("[Gorge] lotus relink: no Lotus group under the root"); return 0; }
            Material M(string n) => Resources.Load<Material>("Materials/River/" + n);
            var layerMat = new Dictionary<string, Material> { { "NEAR", M("leaf_near") }, { "LOW", M("leaf_low") }, { "MID", M("leaf_mid") }, { "TALL", M("leaf_tall") }, { "FAR", M("leaf_far") } };
            Material pad = M("leaf_pad"), flower = M("flower"), bud = M("bud"), cattail = M("cattail");
            int child = 0, changed = 0, kept = 0, notPlaced = 0;
            void Each(string list, System.Func<int, Material> mat)
            {
                int n = (int)P.F("lotus." + list + ".count", 0f);
                for (int i = 0; i < n && child < group.childCount; i++)
                {
                    string k = "lotus." + list + "." + i + ".";
                    if (P.V3(k + "pos", Vector3.zero).z < LotusFromS) continue;
                    string id = System.Text.RegularExpressions.Regex.Replace(P.S(k + "fbx", ""), "_v\\d+$", "");
                    var t = group.GetChild(child);
                    if (t.name != id) { notPlaced++; continue; }       // (its prefab was missing when the scene was built)
                    child++;
                    var m = mat(i);
                    if (m == null) continue;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        var sm = r.sharedMaterials;
                        bool diff = sm.Length == 0;
                        var arr = new Material[Mathf.Max(1, sm.Length)];
                        for (int j = 0; j < arr.Length; j++) { arr[j] = m; if (j < sm.Length && sm[j] != m) diff = true; }
                        if (diff) { r.sharedMaterials = arr; changed++; } else kept++;
                        r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    }
                }
            }
            Each("leaves", i => layerMat.TryGetValue(P.S("lotus.leaves." + i + ".layer", "MID"), out var lm) && lm != null ? lm : layerMat["MID"]);
            Each("pads", i => pad);
            Each("flowers", i => P.S("lotus.flowers." + i + ".asset", "flower") == "bud" ? bud : flower);
            Each("reeds", i => cattail);
            Debug.Log($"[Gorge] lotus relink: {changed} renderers given the river's material back, {kept} already had it; {child} of {group.childCount} instances matched, {notPlaced} export entries not placed");
            return changed;
        }

        /// <summary>"mat.&lt;name&gt;.&lt;_Prop&gt;" and "global.&lt;_Name&gt;" from the tuning file.</summary>
        void ApplyOverrides()
        {
            if (mats.Count == 0) CollectMaterials();
            int done = 0;
            foreach (var kv in P.num)
            {
                string key = kv.Key; float[] v = kv.Value;
                if (key.StartsWith("global."))
                {
                    string g = key.Substring(7);
                    if (v.Length == 1) Shader.SetGlobalFloat(g, v[0]);
                    else Shader.SetGlobalVector(g, new Vector4(v[0], v.Length > 1 ? v[1] : 0f, v.Length > 2 ? v[2] : 0f, v.Length > 3 ? v[3] : 1f));
                    done++;
                    continue;
                }
                if (!key.StartsWith("mat.")) continue;
                int dot = key.LastIndexOf('.');
                if (dot <= 4) continue;
                string mname = key.Substring(4, dot - 4), prop = key.Substring(dot + 1);
                foreach (var m in mats)
                {
                    // (2026-11-25: the lotus sheet's copy of the water, gorge_water_lotus, takes gorge_water's keys too)
                    if (mname != "*" && m.name != mname && !(mname == "gorge_water" && m.name == "gorge_water_lotus")) continue;
                    if (mname == "gorge_water" && m.name == "gorge_water_lotus" && prop == "_FadeInS") continue;
                    if (!m.HasProperty(prop)) continue;
                    int pi = m.shader.FindPropertyIndex(prop);
                    var pt = pi >= 0 ? m.shader.GetPropertyType(pi) : ShaderPropertyType.Float;
                    if (pt == ShaderPropertyType.Color && v.Length >= 3) m.SetColor(prop, new Color(v[0], v[1], v[2], v.Length > 3 ? v[3] : 1f));
                    else if (pt == ShaderPropertyType.Vector) m.SetVector(prop, new Vector4(v[0], v.Length > 1 ? v[1] : 0f, v.Length > 2 ? v[2] : 0f, v.Length > 3 ? v[3] : 0f));
                    else m.SetFloat(prop, v[0]);
                    done++;
                }
            }
            if (done > 0) Debug.Log($"[Gorge] {done} material / global overrides applied");
        }

        // ---------------------------------------------------------------- life
        void Awake()
        {
            Current = this;
            tunePath = Arg("-gorge-tune");
            CollectMaterials();
            Reload();
            foreach (var c in (cardRoot != null ? cardRoot : transform).GetComponentsInChildren<GorgeCard>(true))
            {
                c.mpb = new MaterialPropertyBlock();
                c.rend = c.GetComponentInChildren<Renderer>();
                c.MakeMass();
                cards.Add(c);
            }
            ConfigureHeaps();
            // the painting filter (enqueued on the main camera while owning) and the mirror
            if (paintMaterial == null) { var sh = Shader.Find("Hidden/Lulu/GorgePaint"); if (sh != null) paintMaterial = new Material(sh); }
            paintPass = new GorgePaintPass { material = paintMaterial };
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            var rg = new GameObject("GorgeReflection");
            rg.transform.SetParent(transform, false);
            reflection = rg.AddComponent<GorgeReflection>();
            int nw = GorgeReflection.TagWater(root, waterMaterial);
            // the far peaks one station only sees (FORMAT §5.10 far.massifs[].shots_only)
            if (root != null)
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.gameObject.name.StartsWith("massif_")) continue;
                    int mi = -1;
                    int nm = (int)P.F("far.massifs.count", 0f);
                    for (int i = 0; i < nm; i++) if (P.S("far.massifs." + i + ".name", "") == r.gameObject.name) mi = i;
                    if (mi < 0) continue;
                    var ts = StationTs("far.massifs." + mi + ".shots_only");
                    if (ts != null) shotOnly.Add((r, ts, r.sharedMaterial != null && r.sharedMaterial.HasProperty("_LayerHaze") ? r.sharedMaterial.GetFloat("_LayerHaze") : 0f));
                }
            {
                int nc = (int)P.F("cards.count", 0f);
                foreach (var c in cards)
                    for (int i = 0; i < nc; i++)
                        if (P.S("cards." + i + ".name", "") == c.name) { cardTs[c] = StationTs("cards." + i + ".shots_only"); break; }
            }
            Debug.Log($"[Gorge] mirror: {nw} water renderers on the Water layer; {shotOnly.Count} far peaks seen by one station only");
        }

        GorgePaintPass paintPass;
        GorgeReflection reflection;
        readonly Dictionary<GorgeCard, float[]> cardTs = new Dictionary<GorgeCard, float[]>();
        readonly List<(Renderer r, float[] ts, float haze)> shotOnly = new List<(Renderer, float[], float)>();

        /// <summary>1 near (in t) one of the stations listed, 0 away from all of them (gorge.far_shots_only); null = always 1.</summary>
        float ShotOnlyWeight(float[] ts, float t, string key = "gorge.far_shots_only")
        {
            var fso = V4(key);
            if (ts == null || ts.Length == 0 || fso.x < 0.5f || t < fso.z) return 1f;
            float wv = 0f;
            foreach (float st in ts) wv = Mathf.Max(wv, 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(t - st) / Mathf.Max(fso.y, 1e-3f)));
            return wv;
        }

        float[] StationTs(string listKey)
        {
            int ns = (int)P.F(listKey + ".count", 0f);
            if (ns <= 0) return null;
            var ts = new List<float>();
            for (int j = 0; j < ns; j++) { string st = P.S(listKey + "." + j, ""); if (P.Has("shots." + st + ".t")) ts.Add(P.F("shots." + st + ".t", 0f)); }
            return ts.Count > 0 ? ts.ToArray() : null;
        }

        void BeginCamera(ScriptableRenderContext ctx, Camera c)
        {
            if (state != State.Active || paintPass == null || paintPass.material == null || paintPass.k.x <= 0.001f) return;
            if (c != Camera.main || c.cameraType != CameraType.Game) return;
            var data = c.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null) return;
            float sc = c.pixelWidth / 960f;
            paintPass.k.y = F("gorge.kuwahara_size") * sc;
            paintPass.tensorBlur = F("gorge.kuwahara_uniformity") * sc;
            data.scriptableRenderer.EnqueuePass(paintPass);
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            Release();
            if (Current == this) Current = null;
        }

        /// <summary>Local (the export's coordinates) to world.</summary>
        public Vector3 ToWorld(Vector3 local) => root != null ? root.TransformPoint(local) : local;
        public Vector3 DirToWorld(Vector3 local) => root != null ? root.TransformDirection(local) : local;
        public Vector3 ToLocal(Vector3 world) => root != null ? root.InverseTransformPoint(world) : world;
        public Quaternion RotToWorld(Quaternion local) => root != null ? root.rotation * local : local;

        /// <summary>s along the gorge's line of a world point.</summary>
        public float SOf(Vector3 world) => Route != null ? Route.Project(ToLocal(world)) : 0f;

        // ---------------------------------------------------------------- taking the world over, giving it back
        struct Saved
        {
            public bool valid;
            public Material skybox; public bool fog; public AmbientMode ambientMode; public Color ambient;
            public float far, near; public float shadowDistance; public int cascades; public Vector3 split4; public int shadowRes;
            public Quaternion sunRot; public Color sunCol; public float sunI, sunShadow; public LightShadows sunShadows;
            public float painterly, painterlyRadius;
            public List<Renderer> tower;
            public Vector3 riverSunDir; public Vector4 riverSunCol; public float riverLit;
        }
        Saved saved;

        public void Activate()
        {
            if (state == State.Active) return;
            var g = Game.I;
            sun = g != null && g.timeOfDay != null ? g.timeOfDay.sun : RenderSettings.sun;
            var cam = Camera.main;
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            saved = new Saved
            {
                valid = true,
                skybox = RenderSettings.skybox, fog = RenderSettings.fog, ambientMode = RenderSettings.ambientMode, ambient = RenderSettings.ambientLight,
                far = cam != null ? cam.farClipPlane : 6000f, near = cam != null ? cam.nearClipPlane : 0.05f,
                shadowDistance = asset != null ? asset.shadowDistance : 0f, cascades = asset != null ? asset.shadowCascadeCount : 1,
                split4 = asset != null ? asset.cascade4Split : new Vector3(0.067f, 0.2f, 0.467f),
                shadowRes = asset != null ? asset.mainLightShadowmapResolution : 4096,
                sunRot = sun != null ? sun.transform.rotation : Quaternion.identity, sunCol = sun != null ? sun.color : Color.white,
                sunI = sun != null ? sun.intensity : 1f, sunShadow = sun != null ? sun.shadowStrength : 1f, sunShadows = sun != null ? sun.shadows : LightShadows.Soft,
                painterly = Shader.GetGlobalFloat("_LuluPainterly"), painterlyRadius = Shader.GetGlobalFloat("_LuluPainterlyRadius"),
                tower = new List<Renderer>(),
                // (2026-12-01, gorge.lotus_handoff) the river shaders' sun and lit as RiverLight left them this frame (its
                // LateUpdate runs before this one): the gorge's are blended in from these by own
                riverSunDir = (Vector3)Shader.GetGlobalVector("_RiverSunDir"), riverSunCol = Shader.GetGlobalVector("_RiverSunCol"),
                riverLit = Shader.GetGlobalFloat("_LuluRiverLit"),
            };
            if (g != null && g.timeOfDay != null) g.timeOfDay.external = true;
            if (F("gorge.hide_tower") > 0.5f && g != null && g.tower != null)
                foreach (var r in g.tower.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; saved.tower.Add(r); }
            if (skyMaterial != null) RenderSettings.skybox = skyMaterial;
            if (cam != null) { cam.clearFlags = CameraClearFlags.Skybox; cam.farClipPlane = F("gorge.camera_far"); }
            RenderSettings.fog = false;
            if (asset != null)
            {
                asset.shadowDistance = F("gorge.shadow_distance");
                asset.shadowCascadeCount = Mathf.Clamp((int)F("gorge.shadow_cascades"), 1, 4);
                var sp = V4("gorge.shadow_split");
                asset.cascade4Split = new Vector3(sp.x, sp.y, sp.z);
                asset.mainLightShadowmapResolution = Mathf.ClosestPowerOfTwo(Mathf.Clamp((int)F("gorge.shadow_res"), 512, 8192));
            }
            MakeVolume();
            state = State.Active;
            own = 0f;
            Debug.Log($"[Gorge] owning the light (chapter {(g != null ? g.chapter.ToString() : "-")})");
        }

        public void Release()
        {
            if (state != State.Active) return;
            state = State.Passive;
            var g = Game.I;
            var cam = Camera.main;
            if (saved.valid)
            {
                RenderSettings.skybox = saved.skybox; RenderSettings.fog = saved.fog;
                RenderSettings.ambientMode = saved.ambientMode; RenderSettings.ambientLight = saved.ambient;
                if (cam != null) { cam.farClipPlane = saved.far; cam.nearClipPlane = saved.near; }
                var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (asset != null) { asset.shadowDistance = saved.shadowDistance; asset.shadowCascadeCount = saved.cascades; asset.cascade4Split = saved.split4; asset.mainLightShadowmapResolution = saved.shadowRes; }
                if (sun != null)
                {
                    sun.transform.rotation = saved.sunRot; sun.color = saved.sunCol; sun.intensity = saved.sunI;
                    sun.shadowStrength = saved.sunShadow; sun.shadows = saved.sunShadows;
                }
                Shader.SetGlobalFloat("_LuluPainterly", saved.painterly);
                Shader.SetGlobalFloat("_LuluPainterlyRadius", saved.painterlyRadius);
                if (saved.tower != null) foreach (var r in saved.tower) if (r != null) r.enabled = true;
                saved.valid = false;
            }
            if (vol != null) { Destroy(vol.gameObject); vol = null; color = null; tone = null; bloomFx = null; }
            if (reflection != null) reflection.on = false;
            SetStars(0f);
            if (g != null && g.timeOfDay != null) { g.timeOfDay.external = false; g.timeOfDay.ApplyNow(); }
            Debug.Log("[Gorge] released the light");
        }

        void MakeVolume()
        {
            if (vol != null) return;
            var go = new GameObject("GorgeVolume");
            go.transform.SetParent(transform, false);
            vol = go.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 60;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            tone = prof.Add<Tonemapping>(true);
            bloomFx = prof.Add<Bloom>(true);
            color = prof.Add<ColorAdjustments>(true);
            var vig = prof.Add<Vignette>(true); vig.intensity.Override(0f);
            var dof = prof.Add<DepthOfField>(true); dof.mode.Override(DepthOfFieldMode.Off);
            vol.sharedProfile = prof;
        }

        Material starMat;
        void SetStars(float k)
        {
            var g = Game.I;
            if (starMat == null && g != null && g.timeOfDay != null)
            {
                var st = g.timeOfDay.transform.Find("Stars");
                var r = st != null ? st.GetComponent<Renderer>() : null;
                if (r != null) starMat = r.sharedMaterial;
            }
            if (starMat != null && starMat.HasProperty("_Intensity")) starMat.SetFloat("_Intensity", k);
        }

        // ---------------------------------------------------------------- every frame
        void LateUpdate()
        {
            if (!string.IsNullOrEmpty(tunePath) && Time.unscaledTime > nextLook)
            {
                nextLook = Time.unscaledTime + 1f;
                if (File.Exists(tunePath) && File.GetLastWriteTimeUtc(tunePath) != tuneStamp) Reload();
            }
            var g = Game.I;
            bool want = forceOwn || (g != null && g.chapter == Lulu.Chapter.Gorge);
            if (want && state != State.Active) Activate();
            else if (!want && state == State.Active) Release();
            if (state == State.Active) own = Mathf.MoveTowards(own, 1f, Time.unscaledDeltaTime / Mathf.Max(F("gorge.activate_fade"), 0.01f));
            if (forceOwn) own = 1f;

            // where Lulu is along the line: s (only forwards), then t
            if (g != null && g.lulu != null && Route != null)
            {
                CurrentS = SOf(g.lulu.transform.position);
                if (state == State.Active) MaxS = Mathf.Max(MaxS, CurrentS);
            }
            float tf = F("gorge.t_force");
            float target = forcedT >= 0f ? forcedT : tf >= 0f ? tf : Route != null ? Route.T(Mathf.Max(MaxS, -1000f), F("gorge.t_smooth")) : 0f;
            if (forcedT >= 0f || tf >= 0f || state != State.Active) T = target;
            else T = Mathf.MoveTowards(T, target, Time.deltaTime * F("gorge.t_speed"));
            Apply();
        }

        static readonly int SunDirId = Shader.PropertyToID("_GorgeSunDir"), SunColId = Shader.PropertyToID("_GorgeSunCol");

        /// <summary>Everything from t (and the tuning) onto the globals, the light, the sky, the post.</summary>
        public void Apply()
        {
            if (P == null || rows == null) return;
            var r = Sample(T);
            float t = T;
            GrassGlobals();
            // the key light: the sun, dipped through its jump; once it is down, the moon
            var dip = V4("gorge.sun_dip");
            float sunK = Mathf.Min(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(dip.x, dip.y, t)) + (t >= dip.z ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(dip.z, dip.w, t)) : 0f), 1f);
            if (t < dip.x || t > dip.w) sunK = 1f;
            float sunS = r.sunStr * sunK;
            float moonS = r.moonStr * F("gorge.moon_k");
            bool useSun = sunS >= moonS || r.sunEl > 0f && sunS > 0.05f;
            // (2026-11-25, §8f) as the sun sinks the key goes over to the moon (gorge.moon_key_el): the sun fades to nothing,
            // then the moon comes up from nothing, so the shadows never swing while they are seen
            var mke = V2("gorge.moon_key_el");
            if (r.sunEl < mke.x && mke.x > mke.y)
            {
                float ws = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(mke.y, mke.x, r.sunEl));
                if (ws >= 0.5f) { useSun = true; sunS *= (ws - 0.5f) * 2f; }
                else { useSun = false; moonS *= (0.5f - ws) * 2f; sunS = 0f; }
            }
            Vector3 toKey = DirToWorld(useSun ? r.toSun : r.toMoon).normalized;
            // (light colours are linear in the export: FORMAT §0)
            Vector3 moonCol = P.V3("time.MOON_LIGHT_COLOUR", new Vector3(0.6f, 0.74f, 1f));
            Vector3 keyLin = useSun ? r.sunCol * (sunS / Mathf.PI) : moonCol * (moonS / Mathf.PI);
            // passive (the river is the chapter): feed the gorge's shaders the light the river set
            var g = Game.I;
            Light L = sun != null ? sun : (g != null && g.timeOfDay != null ? g.timeOfDay.sun : RenderSettings.sun);
            Vector3 curDir = L != null ? -L.transform.forward : toKey;
            Vector3 curCol = L != null ? new Vector3(L.color.linear.r, L.color.linear.g, L.color.linear.b) * L.intensity : keyLin;
            float w = state == State.Active ? own : 0f;
            Vector3 dirNow = Vector3.Slerp(curDir, toKey, w).normalized;
            Vector3 colNow = Vector3.Lerp(curCol, keyLin * F("gorge.sun_k"), w);
            Shader.SetGlobalVector(SunDirId, new Vector4(dirNow.x, dirNow.y, dirNow.z, useSun ? 1f : 0f));
            Shader.SetGlobalVector(SunColId, new Vector4(colNow.x, colNow.y, colNow.z, 1f));
            if (state == State.Active && L != null)
            {
                L.transform.rotation = Quaternion.Slerp(saved.sunRot, Quaternion.LookRotation(-toKey), w);
                L.color = Color.Lerp(saved.sunCol, ToSrgb(useSun ? r.sunCol : moonCol), w);
                L.intensity = Mathf.Lerp(saved.sunI, (useSun ? sunS : moonS) / Mathf.PI * F("gorge.light_k"), w);
                L.shadows = LightShadows.Soft;
                L.shadowStrength = 1f;
            }
            // the fill and the walls' night key (no shadows)
            Vector3 fd = DirToWorld(r.fillTo).normalized;
            Vector3 fc = P.V3("time.FILL_COLOUR", new Vector3(0.45f, 0.52f, 1f)) * (r.fillStr / Mathf.PI * F("gorge.fill_k"));
            Shader.SetGlobalVector("_GorgeFillDir", fd);
            Shader.SetGlobalVector("_GorgeFillCol", fc);
            Vector3 nd = DirToWorld(r.nkTo).normalized;
            var nkc = P.Arr("time.SC_NIGHT_KEY.3", new[] { 0.72f, 0.8f, 1f });
            Shader.SetGlobalVector("_GorgeNightKeyDir", nd);
            Shader.SetGlobalVector("_GorgeNightKeyCol", new Vector3(nkc[0], nkc[1], nkc[2]) * (r.nkStr / Mathf.PI * F("gorge.night_key_k")));

            // the sky seen
            Vector4 top = Lin(r.skyTop), hor = Lin(r.skyHor);
            Shader.SetGlobalVector("_GorgeSkyTop", top);
            Shader.SetGlobalVector("_GorgeSkyHor", hor);
            Shader.SetGlobalVector("_GorgeSkyGlow", new Vector4(Lin(r.sunGlow).x, Lin(r.sunGlow).y, Lin(r.sunGlow).z, P.F("time.SUN_GLOW_SHARP", 6f)));
            Vector3 gd = DirToWorld(SkyDir(r.sunGlowAz, 0f));
            Shader.SetGlobalVector("_GorgeSkyGlowDir", new Vector4(gd.x, gd.y, gd.z, P.F("time.SUN_GLOW_HEIGHT", 0.35f)));
            Shader.SetGlobalVector("_GorgeSkyNight", new Vector4(r.nf, r.zenDark, r.leftAmt, P.F("time.SKY_GRAD", 0.7f)));
            Shader.SetGlobalVector("_GorgeSkyLeft", Lin(P.V3("look.SKY_LEFT", new Vector3(0.026f, 0.024f, 0.2f))));
            Shader.SetGlobalVector("_GorgeSkyLeftDir", DirToWorld(Vector3.left));
            var low = Lin(r.skyLow); low.w = P.F("look.SKY_LOW_HEIGHT", 0.35f);
            Shader.SetGlobalVector("_GorgeSkyLow", low);
            var ng = Lin(r.skyGlow); ng.w = P.F("look.SKY_GLOW_SHARP", 14f);
            Shader.SetGlobalVector("_GorgeSkyNGlow", ng);
            Vector3 md = DirToWorld(r.toMoon).normalized;
            Shader.SetGlobalVector("_GorgeMoonDir", new Vector4(md.x, md.y, md.z, r.moonVis));
            var cut = V2("gorge.moon_cut");
            Shader.SetGlobalVector("_GorgeMoonK", new Vector4(F("gorge.moon_radius") * Mathf.Deg2Rad, F("gorge.moon_bright"), cut.x, cut.y));
            Shader.SetGlobalVector("_GorgeMoonCol", Lin(P.V3("look.MOON_COLOUR", new Vector3(1f, 0.98f, 0.92f))));

            // the sky as light (Blender's world: the sky's colour x SKY_LIGHT_COLOUR / its max x SKY_LIGHT)
            float mx = Mathf.Max(r.skyLightCol.x, Mathf.Max(r.skyLightCol.y, r.skyLightCol.z), 1e-3f);
            Vector3 lc = r.skyLightCol / mx * r.skyLight;
            // (round 2, checked against Blender's world: a face's diffuse light from a sky of radiance L(d) is the cosine-weighted
            // mean of L over its hemisphere. The sky is horizon -> zenith linearly up to SKY_GRAD 0.7 of the height: for a face
            // looking up the mean mix is 0.84 (integral of min(z / 0.7, 1) x 2z dz); a vertical face sees sky only in the upper
            // half of its hemisphere (x 0.5), mostly low sky (mix ~0.35). The canyon's walls then hide part of that sky per point
            // (Gorge.hlsl GZCanyon: that is what made the shade grey-violet instead of deep; sky_k stays 1). The lower half of a
            // vertical face sees the floor: its radiance = albedo x (sun on it x the share of it that is sunlit sand, ground_k, +
            // the sky), Cycles' 2 diffuse bounces.)
            Vector3 topL = top, horL = hor;
            Vector3 up = Vector3.Scale(Vector3.Lerp(horL, topL, F("gorge.sky_up_mix")), lc);
            Vector3 sideSky = Vector3.Scale(Vector3.Lerp(horL, topL, F("gorge.sky_side_mix")), lc) * 0.5f;
            float sunOnFloor = sunS / Mathf.PI * Mathf.Max(Mathf.Sin(r.sunEl * Mathf.Deg2Rad), 0f) + moonS / Mathf.PI * 0.25f;
            Vector3 groundAlb = Lin(Srgb("gorge.ground_colour"));
            Vector3 groundL = groundAlb * F("gorge.ground_k") * sunOnFloor + Vector3.Scale(groundAlb, up) * F("gorge.ground_k");
            Vector3 side = sideSky + groundL * 0.5f;
            float skyK = F("gorge.sky_k");
            Shader.SetGlobalVector("_GorgeSkyUp", up); Shader.SetGlobalVector("_GorgeSkySide", sideSky); Shader.SetGlobalVector("_GorgeSkyDown", groundL);
            Shader.SetGlobalVector("_GorgeAmbientK", new Vector4(skyK, 1f, 1f, 1f));
            Vector3 bc = (Vector3)Lin(Srgb("gorge.bounce_colour")) * (F("gorge.bounce_k") * sunOnFloor);
            Shader.SetGlobalVector("_GorgeBounce", new Vector4(bc.x, bc.y, bc.z, F("gorge.bounce_h")));
            Shader.SetGlobalVector("_GorgeShadow", new Vector4(F("gorge.shadow_strength"), F("gorge.shadow_offset"), F("gorge.shadow_soft"), Mathf.Clamp(F("gorge.shadow_taps"), 1f, 16f)));

            // the air
            var cam = Camera.main;
            float camY = cam != null ? cam.transform.position.y : 0f;
            var nat = V2("gorge.night_air_t");
            float nightW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(nat.x, nat.y, t));
            Shader.SetGlobalVector("_GorgeHazeA", new Vector4(r.hStart, r.hReach, r.hAmount, r.hLow));
            Shader.SetGlobalVector("_GorgeHazeB", new Vector4(r.hHeight, P.F("time.HAZE_SUN_SHARP", 3f), camY - F("gorge.haze_low_below"), nightW));
            Shader.SetGlobalVector("_GorgeHazeCool", Lin(r.hazeCool));
            Shader.SetGlobalVector("_GorgeHazeWarm", Lin(r.hazeWarm));
            Vector3 hs = DirToWorld(SkyDir(r.sunAz, 0f)); var hs2 = new Vector2(hs.x, hs.z).normalized;
            Shader.SetGlobalVector("_GorgeHazeSun", new Vector4(hs2.x, hs2.y, 0f, F("gorge.haze_k")));
            Shader.SetGlobalVector("_GorgeNightAir", new Vector4(r.aStart, r.aDist, r.aBright, 0f));
            Shader.SetGlobalVector("_GorgeLayers", new Vector4(r.dayK, r.nightK, t, F("gorge.clip_s")));
            Shader.SetGlobalVector("_GorgeNightWater", new Vector4(r.nf, 0f, 0f, 0f));
            // (2026-11-25, §8f) the night's weights (0 at the day stations), the moon's glow, the night heaps' own key
            var nst = V2("gorge.night_sand_t"); var nrt = V2("gorge.night_rock_t");
            float nsw = nst.y > nst.x ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(nst.x, nst.y, t)) : (t >= nst.x ? 1f : 0f);
            float nrw = nrt.y > nrt.x ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(nrt.x, nrt.y, t)) : (t >= nrt.x ? 1f : 0f);
            Shader.SetGlobalVector("_GorgeNight", new Vector4(nsw, nrw, r.nightK, r.nf));
            var mg = V4("gorge.moon_glow");
            Vector4 mgc = Lin(Srgb("gorge.moon_glow_colour")) * (mg.x * mg.z * r.nightK);
            mgc.w = mg.x > 0f && r.nightK > 0f ? Mathf.Max(mg.y, 0.1f) * Mathf.Deg2Rad : 0f;
            Shader.SetGlobalVector("_GorgeMoonGlow", mgc);
            var hk = V4("gorge.heap_key");
            Vector3 hkd = DirToWorld(SkyDir(hk.x, hk.y)).normalized;
            Shader.SetGlobalVector("_GorgeHeapKey", new Vector4(hkd.x, hkd.y, hkd.z, hk.z));

            if (state != State.Active) return;

            // the post: no tone curve (Blender's Standard), the exposure by t
            if (color != null)
            {
                int tm = (int)F("gorge.tonemap");
                tone.mode.Override(tm == 1 ? TonemappingMode.Neutral : tm == 2 ? TonemappingMode.ACES : TonemappingMode.None);
                bloomFx.intensity.Override(F("gorge.bloom"));
                color.postExposure.Override(r.exposure * F("gorge.exposure_k") + F("gorge.exposure"));
                // (2026-12-01) with the take-over, over RiverLight's volume (which fades out over its own `fade`)
                vol.weight = F("gorge.vol_fade") > 0.5f ? own : 1f;
            }
            if (PostFX.I != null) PostFX.I.glare = 0f;
            var pf = V2("gorge.paint_fade");
            float paint = r.paint * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pf.x, pf.y, t))) * F("gorge.paint");
            Shader.SetGlobalFloat("_LuluPainterly", Mathf.Lerp(saved.painterly, paint, own));
            Shader.SetGlobalFloat("_LuluPainterlyRadius", F("gorge.paint_radius"));
            // the gorge's own painting filter (BeginCamera enqueues it): Blender's PAINT_FILTER x the export's paint by t
            if (paintPass != null)
            {
                var kin = V2("gorge.kuwahara_in");
                float kw = r.paint * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pf.x, pf.y, t))) * F("gorge.kuwahara") * own
                           * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(kin.x, kin.y, t));
                paintPass.k = new Vector4(kw, paintPass.k.y, F("gorge.kuwahara_sharp"), F("gorge.kuwahara_ecc"));
            }
            // the mirror
            if (reflection != null)
            {
                reflection.strength = F("gorge.refl");
                reflection.on = reflection.strength > 0.001f;
                reflection.resolution = Mathf.Clamp(F("gorge.refl_res"), 0.2f, 1f);
                reflection.shadows = F("gorge.refl_shadows") > 0.5f;
                reflection.clipAbove = F("gorge.refl_clip");
                reflection.waterY = ToWorld(new Vector3(0f, P.F("anchor.water_y", 0f), 0f)).y;
            }
            // the far peaks of one station only
            foreach (var (fr, ts, baseHaze) in shotOnly)
            {
                if (fr == null) continue;
                float wv = ShotOnlyWeight(ts, t);
                fr.enabled = wv > 0.002f;
                if (fr.sharedMaterial != null && fr.sharedMaterial.HasProperty("_LayerHaze")) fr.sharedMaterial.SetFloat("_LayerHaze", Mathf.Lerp(1f, baseHaze, wv));
            }
            Shader.SetGlobalVector("_GorgeSunTint", new Vector4(r.sunCol.x, r.sunCol.y, r.sunCol.z, Mathf.Sin(r.sunAz * Mathf.Deg2Rad) < 0f ? 1f : 0f));
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            Color shade = ToSrgb(side * F("gorge.lulu_shade_k"));
            RenderSettings.ambientLight = shade;
            Shader.SetGlobalColor("_LuluShadeColor", shade);
            Shader.SetGlobalVector("_LuluAerial", new Vector4(hor.x, hor.y, hor.z, 0f));     // (no old air on Lulu: the gorge's shaders carry it)
            Shader.SetGlobalVector("_LuluSunDir", new Vector4(toKey.x, toKey.y, toKey.z, useSun ? 1f : 0f));
            if (cam != null) cam.backgroundColor = ToSrgb(hor);
            SetStars(r.stars * F("gorge.stars_k"));
            // the river's lotus in the gorge's first stretch: lit with the gorge's sun (RiverLight lets go of them here)
            // (2026-12-01, gorge.lotus_handoff) RiverLight's lit fades out over its 1.5 s while own comes in over 2.5 s: the max of
            // the two dipped to ~0.4 about a second in. Held at least where it was at the hand-over, rising to 1 with own.
            bool handoff = F("gorge.lotus_handoff") > 0.5f && saved.valid;
            if (F("gorge.lotus_river_lit") > 0.5f)
            {
                float hold = handoff ? Mathf.Lerp(saved.riverLit, 1f, own) : own;
                Shader.SetGlobalFloat("_LuluRiverLit", Mathf.Max(Shader.GetGlobalFloat("_LuluRiverLit"), hold));
            }
            if (F("gorge.lotus_drive_sun") > 0.5f)
            {
                // (handoff) from the river's sun to the gorge's by own, as the URP sun above (its shadow map) turns: the leaves'
                // light and their cast shadows stay together, and nothing swaps in one frame
                Vector3 dirK = toKey;
                Vector3 rc = keyLin * F("gorge.lotus_sun_k");
                if (handoff && saved.riverSunDir.sqrMagnitude > 1e-6f)
                {
                    dirK = Vector3.Slerp(saved.riverSunDir.normalized, toKey, own).normalized;
                    rc = Vector3.Lerp((Vector3)saved.riverSunCol, rc, own);
                }
                Shader.SetGlobalVector("_RiverSunDir", new Vector4(dirK.x, dirK.y, dirK.z, 0f));
                Shader.SetGlobalVector("_RiverSunCol", new Vector4(rc.x, rc.y, rc.z, 1f));
            }
            Cards(t);
        }

        /// <summary>Blender's sky_dir(az, el) in the export's Unity coordinates (checked on time.sampled: to_sun).</summary>
        public static Vector3 SkyDir(float azDeg, float elDeg)
        {
            float a = azDeg * Mathf.Deg2Rad, e = elDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(a));
        }

        void Cards(float t)
        {
            var cam = Camera.main;
            bool on = F("gorge.cards_on") > 0.5f;
            float ak = F("gorge.cards_alpha");
            bool hold = F("gorge.night_cards_hold") > 0.5f, haloOn = F("gorge.night_halo_card") > 0.5f, heapsOn = F("gorge.night_heaps") > 0.5f;
            foreach (var c in cards)
            {
                if (c == null) continue;
                cardTs.TryGetValue(c, out var cts);
                float so = ShotOnlyWeight(cts, t, "gorge.cards_shots_only");
                // (2026-11-25, §8f) the night's cards stay on from their station to the end of the gorge
                if (hold && c.IsNight && cts != null) { float st0 = 1f; foreach (float st in cts) st0 = Mathf.Min(st0, st); if (t >= st0) so = 1f; }
                float f = c.Fade(t) * so;
                if (c.kind == 5 && !haloOn) f = 0f;
                if (c.kind == 6 && !heapsOn) f = 0f;
                bool show = on && f > 0.003f;
                if (c.gameObject.activeSelf != show) c.gameObject.SetActive(show);
                if (!show) continue;
                if (cam != null)
                {
                    Vector3 to = cam.transform.position - c.transform.position; to.y = 0f;
                    if (to.sqrMagnitude > 1e-4f) c.transform.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up);
                }
                if (c.rend != null)
                {
                    c.rend.GetPropertyBlock(c.mpb);
                    c.mpb.SetVector("_CardA", new Vector4(c.opacity * f * ak, c.seed, c.kind, c.aspect));
                    c.mpb.SetVector("_CardB", c.mass);
                    c.mpb.SetVectorArray("_CardBumps", c.bumps);
                    c.rend.SetPropertyBlock(c.mpb);
                }
            }
        }

        // ---------------------------------------------------------------- -gorgeshot: the five Blender cameras
        public static readonly string[] Stations = { "pool", "shallows", "dry", "sink", "mouth" };
        /// <summary>(2026-11-25) Cameras of our own over the river's end (s 30, z 1000, where the river's water stops and the
        /// gorge's goes on): seam looks down from over the boat, seam_fwd from the follow camera's height behind it. The
        /// boat on the lane at SeamBoatS (x for seam, y for seam_fwd; s, m), the time of pool (t 0).</summary>
        public static readonly string[] SeamStations = { "seam", "seam_fwd", "riverrow" };     // (riverrow: the rowing stretch at z 925 .. 965, a check that it did not change)
        static readonly Vector2 SeamBoatS = new Vector2(20f, 20f);
        const float SeqStep = 0.03f;

        static readonly Vector3 SeamProbe = new Vector3(975f, 1045f, 6f);

        static string PathOf(Transform t) { var sb = new StringBuilder(t.name); while (t.parent != null) { t = t.parent; sb.Insert(0, t.name + "/"); } return sb.ToString(); }

        string ProbeSeam()
        {
            var sb = new StringBuilder("probe (renderers reaching world z " + SeamProbe.x + ".." + SeamProbe.y + ", y water +- " + SeamProbe.z + "):\n");
            float wy = ToWorld(new Vector3(0f, P.F("anchor.water_y", 0f), 0f)).y;
            for (int si = 0; si < UnityEngine.SceneManagement.SceneManager.sceneCount; si++)
            {
                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(si);
                if (!sc.isLoaded) continue;
                foreach (var go in sc.GetRootGameObjects())
                    foreach (var r in go.GetComponentsInChildren<Renderer>(false))
                    {
                        var b = r.bounds;
                        if (b.max.z < SeamProbe.x || b.min.z > SeamProbe.y || b.max.y < wy - SeamProbe.z || b.min.y > wy + SeamProbe.z) continue;
                        if (b.size.magnitude < 0.5f) continue;
                        var m = r.sharedMaterial;
                        sb.Append("  ").Append(sc.name).Append(" | ").Append(PathOf(r.transform)).Append(" | ").Append(m != null ? m.name + " (" + m.shader.name + ")" : "-")
                          .Append(" | bounds ").Append(b.min.ToString("F1")).Append(" .. ").Append(b.max.ToString("F1")).Append('\n');
                    }
            }
            return sb.ToString();
        }

        static string HideByName(string[] tokens)
        {
            var sb = new StringBuilder("hidden:");
            int n = 0;
            for (int si = 0; si < UnityEngine.SceneManagement.SceneManager.sceneCount; si++)
            {
                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(si);
                if (!sc.isLoaded) continue;
                foreach (var go in sc.GetRootGameObjects())
                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                        foreach (var tok in tokens)
                            if (tok.Length > 0 && t.name.Contains(tok)) { t.gameObject.SetActive(false); n++; if (n <= 40) sb.Append(' ').Append(sc.name).Append(':').Append(t.name); break; }
            }
            sb.Append(" (").Append(n).Append(" objects)\n");
            return sb.ToString();
        }

        // ---------------------------------------------------------------- (2026-11-25) -gorgeperf <variants.txt>: what the frame costs
        // After a station's still, each line of the file is set up, settled and timed (two windows of PerfFrames frames), then
        // undone. A line: name | hide tokens (comma; "=x" an exact name, "$x" a name ending so, else "contains") | render scale
        // (1 = as is) | key=json;key=json (any tuning key: gorge.*, mat.<m>.<_P>, global.*). Lines starting with # are skipped.
        const int PerfFrames = 60;

        IEnumerator Perf(string station, string file, StringBuilder log)
        {
            if (!File.Exists(file)) { log.Append("perf: no file ").Append(file).Append('\n'); yield break; }
            log.Append("perf ").Append(station).Append(" (").Append(Screen.width).Append('x').Append(Screen.height).Append(")\n");
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            foreach (var raw in File.ReadAllLines(file))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var parts = line.Split('|');
                string vname = parts[0].Trim();
                string hideS = parts.Length > 1 ? parts[1].Trim() : "";
                float scale = 1f;
                if (parts.Length > 2 && parts[2].Trim().Length > 0) float.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out scale);
                string keys = parts.Length > 3 ? parts[3].Trim() : "";
                // the keys: as a JSON over the tuning; the materials' values they touch remembered first
                var saved = new List<(Material m, string prop, ShaderPropertyType t, Vector4 v)>();
                if (keys.Length > 0)
                {
                    var js = new StringBuilder("{");
                    foreach (var kv in keys.Split(';'))
                    {
                        int eq = kv.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = kv.Substring(0, eq).Trim(), val = kv.Substring(eq + 1).Trim();
                        if (js.Length > 1) js.Append(',');
                        js.Append('"').Append(key).Append("\": ").Append(val);
                        if (key.StartsWith("mat."))
                        {
                            int dot = key.LastIndexOf('.');
                            string mname = key.Substring(4, dot - 4), prop = key.Substring(dot + 1);
                            foreach (var m in mats)
                            {
                                if ((mname != "*" && m.name != mname) || !m.HasProperty(prop)) continue;
                                int pi = m.shader.FindPropertyIndex(prop);
                                var pt = pi >= 0 ? m.shader.GetPropertyType(pi) : ShaderPropertyType.Float;
                                Vector4 v = pt == ShaderPropertyType.Vector || pt == ShaderPropertyType.Color ? m.GetVector(prop) : new Vector4(m.GetFloat(prop), 0, 0, 0);
                                saved.Add((m, prop, pt, v));
                            }
                        }
                    }
                    js.Append('}');
                    P.LoadJson(js.ToString(), true);
                    ApplyOverrides(); ShowGroups(); ConfigureGrass();
                }
                ApplyShadowSettings();
                var hidden = new List<GameObject>();
                if (hideS.Length > 0) HideList(hideS.Split(','), hidden);
                float scale0 = urp != null ? urp.renderScale : 1f;
                if (urp != null) urp.renderScale = Mathf.Clamp(scale, 0.1f, 2f);
                for (int f = 0; f < 20; f++) yield return null;
                string stats = ViewStats();
                var w = new float[2];
                for (int k = 0; k < 2; k++)
                {
                    var ft = new List<float>();
                    for (int f = 0; f < PerfFrames; f++) { yield return null; ft.Add(Time.unscaledDeltaTime); }
                    w[k] = Avg(ft) * 1000f;
                    for (int f = 0; f < 10; f++) yield return null;
                }
                log.Append("  ").Append(vname.PadRight(22)).Append(w[0].ToString("0.0", CultureInfo.InvariantCulture)).Append(" / ").Append(w[1].ToString("0.0", CultureInfo.InvariantCulture))
                   .Append(" ms, mean ").Append(((w[0] + w[1]) * 0.5f).ToString("0.0", CultureInfo.InvariantCulture)).Append(" | ").Append(stats).Append(" | hidden ").Append(hidden.Count).Append('\n');
                // undo
                if (urp != null) urp.renderScale = scale0;
                foreach (var go in hidden) if (go != null) go.SetActive(true);
                foreach (var (m, prop, pt, v) in saved)
                {
                    if (pt == ShaderPropertyType.Color) m.SetColor(prop, v); else if (pt == ShaderPropertyType.Vector) m.SetVector(prop, v); else m.SetFloat(prop, v.x);
                }
                Reload();
                ApplyShadowSettings();
                for (int f = 0; f < 5; f++) yield return null;
            }
        }

        void ApplyShadowSettings()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null || state != State.Active) return;
            asset.shadowDistance = F("gorge.shadow_distance");
            asset.shadowCascadeCount = Mathf.Clamp((int)F("gorge.shadow_cascades"), 1, 4);
            var sp = V4("gorge.shadow_split");
            asset.cascade4Split = new Vector3(sp.x, sp.y, sp.z);
            asset.mainLightShadowmapResolution = Mathf.ClosestPowerOfTwo(Mathf.Clamp((int)F("gorge.shadow_res"), 512, 8192));
        }

        static void HideList(string[] tokens, List<GameObject> hidden)
        {
            for (int si = 0; si < UnityEngine.SceneManagement.SceneManager.sceneCount; si++)
            {
                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(si);
                if (!sc.isLoaded) continue;
                foreach (var go in sc.GetRootGameObjects())
                    foreach (var t in go.GetComponentsInChildren<Transform>(false))
                        foreach (var raw in tokens)
                        {
                            string tok = raw.Trim();
                            if (tok.Length == 0) continue;
                            bool hit = tok[0] == '=' ? t.name == tok.Substring(1) : tok[0] == '$' ? t.name.EndsWith(tok.Substring(1)) : t.name.Contains(tok);
                            if (hit && t.gameObject.activeSelf) { t.gameObject.SetActive(false); hidden.Add(t.gameObject); break; }
                        }
            }
        }

        /// <summary>Renderers in the main camera's frustum, by scene (and the gorge's props apart): count, triangles.</summary>
        static string ViewStats()
        {
            var cam = Camera.main;
            if (cam == null) return "";
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var sb = new StringBuilder();
            long totalTris = 0; int totalN = 0;
            for (int si = 0; si < UnityEngine.SceneManagement.SceneManager.sceneCount; si++)
            {
                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(si);
                if (!sc.isLoaded) continue;
                long tris = 0, ptris = 0; int n = 0, pn = 0, shadowN = 0;
                foreach (var go in sc.GetRootGameObjects())
                    foreach (var r in go.GetComponentsInChildren<Renderer>(false))
                    {
                        if (!r.enabled || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                        long t = 0;
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) t += mf.sharedMesh.GetIndexCount(s) / 3;
                        else if (r is SkinnedMeshRenderer sm && sm.sharedMesh != null) t = sm.sharedMesh.triangles.Length / 3;
                        n++; tris += t;
                        if (r.shadowCastingMode != ShadowCastingMode.Off) shadowN++;
                        if (r.GetComponentInParent<GorgePropTint>() != null) { pn++; ptris += t; }
                    }
                sb.Append(sc.name).Append(' ').Append(n).Append(" r ").Append((tris / 1000).ToString()).Append("k tri (casters ").Append(shadowN).Append(')');
                if (pn > 0) sb.Append(" [props ").Append(pn).Append(" r ").Append((ptris / 1000).ToString()).Append("k tri]");
                sb.Append("; ");
                totalTris += tris; totalN += n;
            }
            sb.Append("total ").Append(totalN).Append(" r ").Append((totalTris / 1000).ToString()).Append("k tri");
            return sb.ToString();
        }

        /// <summary>The boat's place and heading on the lane at s (the lane's centre is every 2 m of s from s 0).</summary>
        void SeamPose(float s, out Vector3 pos, out Vector3 fwd)
        {
            var c = chapter != null && chapter.laneData != null ? chapter.laneData.centre : null;
            if (c == null || c.Length < 2)
            {
                pos = ToWorld(Route != null ? Route.At(s) : Vector3.zero); fwd = DirToWorld(Vector3.forward);
                return;
            }
            int i = Mathf.Clamp(Mathf.RoundToInt(s / 2f), 0, c.Length - 2);
            pos = c[i];
            fwd = c[i + 1] - c[i]; fwd.y = 0f; fwd.Normalize();
        }

        /// <summary>Lulu.exe -gorgeshot "abs dir" [-gorgeshot-only pool,shallows] [-gorgeshot-size 1376x768] [-gorge-tune "abs.json"]:
        /// for each of the JSON's station cameras, t set to its t, Lulu (and the boat) where that shot has them, the one
        /// LuluCamera laid on the camera's pose (SetOverride: position, rotation, vertical FOV), the tuning file read again,
        /// a shot dir/&lt;name&gt;.png; then done.txt (frame times) and quit. Called by GameFlow once the scenes are in.</summary>
        public IEnumerator Shots(string dir, string only)
        {
            Directory.CreateDirectory(dir);
            var onlySet = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            var g = Game.I;
            forceOwn = true;
            var log = new StringBuilder();
            var all = new List<float>();
            Boat boat = chapter != null ? chapter.boat : null;
            if (boat == null) { var c3 = FindAnyObjectByType<Chapter3River>(); if (c3 != null) boat = c3.boat; }
            if (Persist.Dog != null) Persist.Dog.gameObject.SetActive(false);
            CamPose pose = default;
            g.cam.SetOverride(() => pose, 0f);
            // (2026-11-25) -gorgeshot-seq <station>:<frames>: after that station's still, the camera moves on along the line
            // SeqStep m a frame (walking pace) for that many frames (12 by default, at most 24), a picture each: what flickers
            string seqArg = Arg("-gorgeshot-seq");
            string seqName = null; int seqN = 12; float seqStep = SeqStep;
            if (!string.IsNullOrEmpty(seqArg))
            {
                var parts = seqArg.Split(':');
                seqName = parts[0];
                if (parts.Length > 1 && int.TryParse(parts[1], out int sn)) seqN = sn;
                seqN = Mathf.Clamp(seqN, 1, 24);
                // (a third part: metres a frame, for a longer stretch: what pops as the camera passes the grass's bands)
                if (parts.Length > 2 && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float st)) seqStep = Mathf.Clamp(st, 0.001f, 5f);
            }
            var names = new List<string>(Stations);
            names.AddRange(SeamStations);
            // (2026-11-25) lane<s>: the follow camera behind the boat on the lane at s (e.g. lane60), asked for by -gorgeshot-only
            if (onlySet != null) foreach (var o in onlySet) if (o.StartsWith("lane") && !names.Contains(o)) names.Add(o);
            // (2026-11-25, a check) -gorge-probe: list every renderer of every loaded scene whose bounds reach the river's end
            // (world z SeamProbe.x .. y, within SeamProbe.z m of the water's height); -gorge-hide a,b,c: switch off every
            // object whose name contains one of those (all loaded scenes), to see who is who in the pictures
            if (Arg("-gorge-probe") != null) log.Append(ProbeSeam());
            string hide = Arg("-gorge-hide");
            if (!string.IsNullOrEmpty(hide)) log.Append(HideByName(hide.Split(',')));
            foreach (var name in names)
            {
                if (onlySet != null && !onlySet.Contains(name)) continue;
                bool lane = name.StartsWith("lane");
                bool seam = System.Array.IndexOf(SeamStations, name) >= 0 || lane;
                float laneS = 0f;
                if (lane) float.TryParse(name.Substring(4), NumberStyles.Float, CultureInfo.InvariantCulture, out laneS);
                string k = "shots." + (seam ? "pool" : name) + ".";
                if (!P.Has(k + "pos")) { log.Append(name).Append(": no camera in the JSON\n"); continue; }
                Reload();
                forcedT = P.F(k + "t", 0f);
                T = forcedT;
                // Lulu and the boat where the shot has them
                bool inBoat = P.F(k + "spec.in_boat", 0f) > 0.5f;
                Vector3 seamBoat = Vector3.zero, seamFwd = Vector3.forward;
                if (seam)
                {
                    // the river's end (s 30 = z 1000): the boat on the lane a little before it
                    SeamPose(lane ? laneS : name == "seam" ? SeamBoatS.x : SeamBoatS.y, out seamBoat, out seamFwd);
                    if (lane) { forcedT = Route != null ? Route.T(laneS, F("gorge.t_smooth")) : 0f; T = forcedT; }
                    inBoat = true;
                    if (boat != null)
                    {
                        boat.enabled = false;
                        boat.transform.SetPositionAndRotation(seamBoat - Vector3.up * boat.sink, Quaternion.LookRotation(seamFwd, Vector3.up));
                    }
                }
                else if (boat != null && P.Has(k + "props.boat.root.pos"))
                {
                    boat.enabled = false;
                    Vector3 bp = ToWorld(P.V3(k + "props.boat.root.pos", Vector3.zero)); bp.y -= boat.sink;
                    var bq = P.V4(k + "props.boat.root.rot", new Vector4(0, 0, 0, 1));
                    boat.transform.SetPositionAndRotation(bp, RotToWorld(new Quaternion(bq.x, bq.y, bq.z, bq.w)));
                }
                float yaw = P.F(k + "props.lulu.yaw", 0f) + (root != null ? root.eulerAngles.y : 0f);
                if (inBoat && boat != null) { g.lulu.body.sitting = false; boat.SeatAboard(g.lulu); }
                else
                {
                    g.lulu.Attach(null, MoveMode.Locked);
                    g.lulu.body.sitting = false; g.lulu.body.seatHeight = 0f;
                    g.lulu.Teleport(ToWorld(P.V3(k + "props.lulu.feet", Vector3.zero)), yaw);
                    g.lulu.Attach(null, MoveMode.Locked);
                }
                var cq = P.V4(k + "rot", new Vector4(0, 0, 0, 1));
                pose = new CamPose(ToWorld(P.V3(k + "pos", Vector3.zero)), RotToWorld(new Quaternion(cq.x, cq.y, cq.z, cq.w)), P.F(k + "vfov_deg", 42.25f));
                MaxS = P.F(k + "s", 0f);
                if (seam)
                {
                    // seam: over the boat, looking down at the river's end ahead; seam_fwd: the follow camera's height
                    // behind the boat, looking on
                    Vector3 eye, look;
                    if (name == "riverrow") { eye = RiverCourse.Center(925f) + Vector3.up * 3f; look = RiverCourse.Center(962f) + Vector3.up * 0.5f; }
                    else if (name == "seam") { eye = seamBoat - seamFwd * 3f + Vector3.up * 8f; look = seamBoat + seamFwd * 14f; }
                    else { eye = seamBoat - seamFwd * 7f + Vector3.up * 2.2f; look = seamBoat + seamFwd * 30f + Vector3.up * 0.3f; }
                    pose = new CamPose(eye, Quaternion.LookRotation(look - eye, Vector3.up), 49.4f);
                    MaxS = lane ? laneS : -12f;
                }
                for (int f = 0; f < 25; f++) yield return null;
                // the grass round the new camera, all of it (at most ~10 s)
                if (grass != null && grass.on)
                {
                    grass.buildMs = 0f;
                    float until = Time.realtimeSinceStartup + 10f;
                    while (grass.Pending > 0 && Time.realtimeSinceStartup < until) yield return null;
                    log.Append(name).Append(": grass ").Append(grass.Total).Append(" tufts, ").Append(grass.Visible).Append(" in view\n");
                }
                var ft = new List<float>();
                for (int f = 0; f < 30; f++) { yield return null; ft.Add(Time.unscaledDeltaTime); }
                all.AddRange(ft);
                yield return new WaitForEndOfFrame();
                string file = Path.Combine(dir, name + ".png");
                ScreenCapture.CaptureScreenshot(file);
                yield return null; yield return null; yield return null;
                float ms = Avg(ft) * 1000f;
                log.Append(name).Append(": t ").Append(T.ToString("0.00", CultureInfo.InvariantCulture)).Append(", ").Append(ms.ToString("0.0", CultureInfo.InvariantCulture))
                   .Append(" ms/frame, camera ").Append(pose.pos).Append(" fov ").Append(pose.fov.ToString("0.0", CultureInfo.InvariantCulture)).Append('\n');
                Debug.Log($"[Gorge] shot {file} t {T:0.00} {ms:0.0} ms");
                string perfFile = Arg("-gorgeperf");
                if (!string.IsNullOrEmpty(perfFile))
                {
                    var plog = new StringBuilder();
                    yield return Perf(name, perfFile, plog);
                    log.Append(plog);
                    File.AppendAllText(Path.Combine(dir, "perf.txt"), plog.ToString());
                }
                if (seqName == name)
                {
                    // on along the line (the walking stations) or the boat's way (seam*), SeqStep m a frame
                    Vector3 d;
                    if (seam) d = seamFwd;
                    else
                    {
                        float s0 = P.F(k + "s", 0f);
                        d = Route != null ? DirToWorld(Route.At(s0 + 2f) - Route.At(s0)) : pose.rot * Vector3.forward;
                    }
                    d.y = 0f; d = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
                    for (int f = 0; f < seqN; f++)
                    {
                        pose = new CamPose(pose.pos + d * seqStep, pose.rot, pose.fov);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + "_seq_" + f.ToString("00") + ".png"));
                    }
                    yield return null; yield return null; yield return null;
                    log.Append(name).Append(": sequence of ").Append(seqN).Append(" frames, ").Append(seqStep).Append(" m a frame along ").Append(d).Append('\n');
                }
            }
            log.Append("average ").Append((Avg(all) * 1000f).ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms/frame at ").Append(Screen.width).Append('x').Append(Screen.height).Append('\n');
            log.Append("tuning: ").Append(string.IsNullOrEmpty(tunePath) ? "(none)" : tunePath).Append('\n');
            foreach (var o in P.overridden) log.Append("  ").Append(o).Append('\n');
            File.WriteAllText(Path.Combine(dir, "done.txt"), log.ToString());
            Debug.Log("[Gorge] shots done\n" + log);
            yield return null;
            Application.Quit();
        }

        static float Avg(List<float> l) { if (l.Count == 0) return 0f; float s = 0; foreach (var x in l) s += x; return s / l.Count; }
    }
}
