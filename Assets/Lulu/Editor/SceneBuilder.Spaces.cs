using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// The five spaces in one world frame along +Z (Docs/TECH_PLAN.md §3). Lulu is 1.1 m; everything is
    /// scaled from that. Greybox only: Eva replaces the geometry scene by scene.
    /// </summary>
    public static partial class SceneBuilder
    {
        // ------------------------------------------------------------------ 00 Boot

        [MenuItem("Lulu/Build/00 Boot")]
        public static void BuildBoot()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var core = BuildCore(Vector3.zero, 0f);
            core.game.gameObject.AddComponent<GameFlow>();
            core.game.startChapter = Chapter.Title;
            GB.Save(scene, "00_Boot");
        }

        // ------------------------------------------------------------------ 10 Wasteland

        // Roma, 2026-11-11, on the first desert pass: take out all the grass, the stones, the shrubs; they do not
        // belong to this look and will be designed on their own later; the scene's atmosphere comes first. While
        // this is false the wasteland is land, sky, air and light only. The things the chapter needs (the sound
        // sources, the tumbleweed he chases, the zones) are still there; what stood for them to look at is not.
        static readonly bool WastelandDressing = false;

        public static float WasteHeight(float x, float z)
        {
            float h;
            if (z < 0f) h = 0f;
            else if (z < 300f) h = 18f * Mathf.SmoothStep(0f, 1f, z / 300f);
            else if (z < 345f) h = 18f - 10f * Mathf.SmoothStep(0f, 1f, (z - 300f) / 45f);
            else h = 8f;
            // the dry gully on the left of the start (30 × 20 m)
            float gx = (x + 25f) / 15f, gz = (z - 5f) / 10f;
            float g = 1f - (gx * gx + gz * gz);
            if (g > 0f) h -= 1.5f * Mathf.SmoothStep(0f, 1f, g);
            // the slope's lumps
            h += (Mathf.PerlinNoise(x * 0.03f + 10f, z * 0.03f) - 0.5f) * 1.2f * Mathf.Clamp01((Mathf.Abs(x) - 4f) / 20f);
            // Dunes (Docs/art/LOOK_STUDY.md: the land is layers, not a plate). Away from the line he walks the
            // ground rolls in long ridges that run slantwise across the slope, each with a gentle side and a
            // steeper one; they grow with distance from the path, and near the edge of the walkable ground they
            // rise into the first of the big dunes, so the world has no wall round it. Stops before the crest:
            // the first sight of the library is over open ground.
            float away = Mathf.Abs(x);
            float grow = Mathf.Clamp01((away - 10f) / 50f) * Mathf.Clamp01((330f - z) / 40f);
            float phase = x * 0.045f + z * 0.021f + Mathf.PerlinNoise(x * 0.01f, z * 0.01f + 3f) * 3f;
            float wave = 0.5f + 0.5f * Mathf.Sin(phase);
            // (9 m, was 4.2: beside the target picture, Docs/art/reference/target_desert.png, the land was a plate
            // with ripples on it. Dunes are tall enough to hide what is behind them.)
            h += grow * 9f * Mathf.Pow(wave, 1.8f);
            // and the way itself goes over the land, not along a ramp: two long swells between the opening and the
            // crest, so he climbs, sees, goes down out of sight of the tower's foot, and climbs again
            float along = Mathf.Clamp01((z - 55f) / 50f) * Mathf.Clamp01((285f - z) / 50f);
            h += along * 3.2f * Mathf.Sin((z - 55f) * (Mathf.PI * 2f / 115f));
            h += 22f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(112f, 168f, away)) * Mathf.Clamp01((345f - z) / 30f);
            h += 9f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-30f, -68f, z));
            return h;
        }

        [MenuItem("Lulu/Build/10 Wasteland")]
        public static void BuildWasteland()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = GB.Group("Wasteland");
            // the dust glints towards the low sun, like sand (STYLE §2), and carries broad brush marks
            // warm sand, not grey dust: the colour of the dunes beyond it, so the ground and the far layers are one land
            var sand = new Color(0.80f, 0.66f, 0.46f);
            var ground = GB.Ground(root, "wasteland_ground", WasteHeight, -170, 170, -70, 360, 3f, sand);
            // Sand has its own shader (Lulu/Sand; the target is Docs/art/reference/target_desert.png): pale gold,
            // soft, glittering, never banded. The ground and the far dunes are one material, so they are one land.
            GB.Dir("Assets/Lulu/Art/Materials");
            const string dunePath = "Assets/Lulu/Art/Materials/sand.mat";
            var duneMat = AssetDatabase.LoadAssetAtPath<Material>(dunePath);
            var sandShader = Shader.Find("Lulu/Sand");
            if (duneMat == null) { duneMat = new Material(sandShader); AssetDatabase.CreateAsset(duneMat, dunePath); }
            duneMat.shader = sandShader;
            duneMat.SetColor("_BaseColor", new Color(0.99f, 0.93f, 0.78f));
            duneMat.SetColor("_ShadeColor", new Color(0.92f, 0.82f, 0.62f));        // (0.86, 0.72, 0.50) made every slope facing him a flat mid orange (run desert1): in the target the shaded sand is still pale
            duneMat.SetColor("_ShadeColor", new Color(0.96f, 0.88f, 0.70f));        // paler again: walking up a slope into the sun it was still a mid orange (run desert2)
            duneMat.SetFloat("_Sheen", 0.9f);                                       // the long bright path on the sand under the sun
            duneMat.SetFloat("_Glint", 1.8f);
            duneMat.SetFloat("_RippleStrength", 0.2f);
            duneMat.SetFloat("_RippleScale", 7f);
            duneMat.SetFloat("_Cull", 0f);
            duneMat.SetFloat("_Paint", 0.45f);                                      // brush strokes in the land (0.22 could not be seen, run dawn1)
            duneMat.SetFloat("_Glint", 0.5f);                                       // gouache does not sparkle: a few grains, in sunlight only
            duneMat.SetFloat("_RippleStrength", 0.1f);
            duneMat.enableInstancing = true;
            EditorUtility.SetDirty(duneMat);
            ground.GetComponent<Renderer>().sharedMaterial = duneMat;

            // The layers of land beyond the ground he can walk on: long dunes standing behind one another to the
            // west, the east and behind the start, each layer further off and bigger. Nothing is done to make
            // them paler: the air between does that (the toon shader's aerial perspective), and that is the
            // depth. Before this the ground ended at a straight dark wall with only sky above it.
            var far = GB.Group("FarDunes", root);
            string[] duneIds = { "env_dune", "env_dune_b", "env_dune_c" };
            int dn = 0;
            for (int layer = 0; layer < 4; layer++)
            {
                float off = 215f + layer * 120f, big = 1f + layer * 0.55f, tall = 1f + layer * 0.8f;
                for (int side = -1; side <= 1; side += 2)
                    for (float z = -120f + layer * 70f; z < 520f; z += 300f * big)
                    {
                        var dune = Prop(far, duneIds[dn++ % 3], new Vector3(side * off, -4f - layer * 2f, z + side * 40f), side > 0 ? -90f : 90f, 1f);
                        if (dune == null) continue;
                        dune.transform.localScale = new Vector3(big, tall, big);
                        foreach (var r in dune.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.sharedMaterial = duneMat; }
                    }
                for (float x = -330f * big * 0.5f; x <= 330f * big * 0.5f + 1f; x += 300f * big)
                {
                    var dune = Prop(far, duneIds[dn++ % 3], new Vector3(x, -4f - layer * 2f, -150f - layer * 115f), 0f, 1f);
                    if (dune == null) continue;
                    dune.transform.localScale = new Vector3(big, tall, big);
                    foreach (var r in dune.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.sharedMaterial = duneMat; }
                }
            }
            var rnd = new System.Random(1);
            System.Func<float, float, Vector3> at = (x, z) => new Vector3(x, WasteHeight(x, z), z);

            // dead, motionless plants
            var plants = GB.Group("DeadPlants", root);
            for (int i = 0; WastelandDressing && i < 260; i++)
            {
                float x = (float)rnd.NextDouble() * 200f - 100f, z = (float)rnd.NextDouble() * 360f - 40f;
                if (Mathf.Abs(x) < 1.5f) continue;
                float h = 0.2f + (float)rnd.NextDouble() * 0.5f;
                float tilt = (float)rnd.NextDouble() * 30f - 15f, turn = (float)rnd.NextDouble() * 360f;
                // a tuft of dead grass (plant_dry_grass, two variants); the greybox stalk until the asset exists
                if (Prop(plants, i % 2 == 0 ? "plant_dry_grass" : "plant_dry_grass_b", at(x, z) - Vector3.up * 0.02f, turn, 0.7f + h * 1.6f) == null)
                    GB.Box(plants, "stalk", at(x, z) + Vector3.up * h * 0.5f, new Vector3(0.03f, h, 0.03f), new Color(0.5f, 0.45f, 0.35f), Quaternion.Euler(tilt, turn, 0), false);
            }
            // boulders, alone and in twos and threes, off the line he walks: something for the low sun to catch and
            // for the eye to measure the distance by. The big ones are solid; the small ones are stepped over.
            var rocks = GB.Group("Rocks", root);
            var rrnd = new System.Random(11);
            System.Func<float, float, float> RR = (a, b) => a + (float)rrnd.NextDouble() * (b - a);
            for (int i = 0; WastelandDressing && i < 46; i++)
            {
                float x = RR(-110f, 110f), z = RR(-45f, 330f);
                if (Mathf.Abs(x) < (z < 70f ? 14f : 6f)) continue;         // the opening's sources and the way to the crest stay clear
                if (x < -12f && x > -40f && z < 20f) continue;             // and the optional gully
                int group = rrnd.Next(1, 4);
                for (int g = 0; g < group; g++)
                {
                    float gx = x + (g == 0 ? 0f : RR(-2.2f, 2.2f)), gz = z + (g == 0 ? 0f : RR(-2.2f, 2.2f));
                    float s = g == 0 ? RR(0.9f, 2.6f) : RR(0.35f, 0.9f);
                    var rock = Prop(rocks, Rock(rrnd.Next(3)), at(gx, gz) - Vector3.up * 0.06f * s, RR(0f, 360f), s);
                    // solid only well away from the way up: run m3x's autopilot walked straight into a solid boulder
                    // beside the path and lost a minute to it. Near the path they are passed through.
                    if (rock != null && s > 1.2f && Mathf.Abs(gx) > 18f)
                    {
                        var col = rock.AddComponent<SphereCollider>();
                        col.center = new Vector3(0f, 0.1f, 0f); col.radius = 0.55f;
                    }
                }
            }

            // and a few placed by hand beside the way up, close enough to pass (run m3i: scattered at random they
            // were specks on the horizon and the walk had nothing in it to walk past)
            var beside = new[] { new Vector3(-7f, 0, 78f), new Vector3(8.5f, 0, 118f), new Vector3(-9f, 0, 165f), new Vector3(7f, 0, 214f), new Vector3(-6.5f, 0, 262f), new Vector3(9f, 0, 300f) };
            for (int i = 0; WastelandDressing && i < beside.Length; i++)
            {
                float s = 1.4f + (i % 3) * 0.55f;
                Prop(rocks, Rock(i), at(beside[i].x, beside[i].z) - Vector3.up * 0.06f * s, i * 67f, s);      // no collider: see above
                Prop(rocks, Rock(i + 1), at(beside[i].x + 1.6f, beside[i].z + 1.1f) - Vector3.up * 0.03f, i * 31f, 0.6f);
                Prop(rocks, "plant_dead_shrub", at(beside[i].x - 1.3f, beside[i].z + 0.6f), i * 50f, 1.1f);
            }

            // The boulders are the sand's own colour, darker: in a land of one gold a grey stone is a hole in the
            // picture (run desert1). Their own material here; the river's stones keep the shared one.
            var stoneShared = AssetDatabase.LoadAssetAtPath<Material>("Assets/Lulu/Art/Materials/toon_model.mat");
            if (stoneShared != null)
            {
                const string stonePath = "Assets/Lulu/Art/Materials/toon_sandstone.mat";
                var stone = AssetDatabase.LoadAssetAtPath<Material>(stonePath);
                if (stone == null) { stone = new Material(stoneShared); AssetDatabase.CreateAsset(stone, stonePath); }
                stone.CopyPropertiesFromMaterial(stoneShared);
                stone.SetColor("_BaseColor", new Color(1.0f, 0.80f, 0.52f));
                stone.SetColor("_ShadeTint", new Color(1.15f, 0.95f, 0.70f));
                stone.SetFloat("_ShadeDeepen", 0.15f);
                EditorUtility.SetDirty(stone);
                foreach (var r in rocks.GetComponentsInChildren<Renderer>()) r.sharedMaterial = stone;
            }

            // the opening shot looks at a few still stalks first
            var shot = GB.Group("GrassShot", root);
            shot.position = at(0.3f, -15.3f);
            for (int i = 0; WastelandDressing && i < 5; i++) GB.Box(shot, "stalk", shot.position + new Vector3(i * 0.06f - 0.12f, 0.15f, (i % 2) * 0.05f), new Vector3(0.012f, 0.3f + i * 0.04f, 0.012f), new Color(0.55f, 0.5f, 0.38f), Quaternion.Euler(i * 4f - 8f, 0, 0), false);

            // still until the first wind of the game, then they lean and tremble with it (1-15)
            plants.gameObject.AddComponent<WindSway>();
            shot.gameObject.AddComponent<WindSway>();

            var ch = new GameObject("Chapter1").AddComponent<Chapter1Wasteland>();
            ch.start = at(0, 0);
            ch.grassShot = shot;

            // the glowing crack: the underground hum (tutorial, ~5 s)
            GB.Box(root, "Crack", at(1.5f, 33f) + Vector3.up * 0.01f, new Vector3(0.25f, 0.05f, 1.8f), GB.Dark, Quaternion.Euler(0, 20, 0), false);
            ch.hum = GB.Source(root, "Underground Hum", at(1.5f, 33f) + Vector3.up * 0.05f, SoundKind.Hum, FireflySwarm.White, 1.5f, 0.15f, 0.4f, 98f);

            // the orange appears in the grass ~5 m to the right
            var spot = GB.Group("OrangeSpot", root); spot.position = at(6.5f, 34f) + Vector3.up * 0.15f;
            for (int i = 0; WastelandDressing && i < 6; i++) GB.Box(spot, "stalk", spot.position + new Vector3(i * 0.1f - 0.25f, 0.1f, (i % 3) * 0.08f), new Vector3(0.015f, 0.35f, 0.015f), new Color(0.55f, 0.5f, 0.38f), null, false);
            ch.orangeSpot = spot;
            ch.orangeSource = GB.Source(root, "—", spot.position + Vector3.up * 0.3f, SoundKind.Orange, Story.Orange, 2f, 0.7f, 0.5f, 392f);
            ch.orangeSource.special = CalSpecial.Impossible; ch.orangeSource.available = false;

            // the tumbleweed (moving, ~8 s, needs a jog)
            var tw = new GameObject("Tumbleweed");
            tw.transform.SetParent(root, false);
            tw.transform.position = at(-10, 45) + Vector3.up * 0.35f;
            // the asset prop_tumbleweed (a ball of twigs, pivot at its centre) if generated; the greybox ball until then
            var ball = Prop(tw.transform, "prop_tumbleweed", tw.transform.position, 0f, 1f)
                       ?? GB.Ball(tw.transform, "Ball", tw.transform.position, 0.35f, new Color(0.6f, 0.5f, 0.35f));
            ball.name = "Ball";
            var tsrc = tw.AddComponent<SoundSource>();
            tsrc.displayName = "Tumbleweed"; tsrc.kind = SoundKind.Tumbleweed; tsrc.moving = true; tsrc.holdSeconds = 2f; tsrc.roughness = 0.35f; tsrc.waveLength = 0.45f; tsrc.toneHz = 147f; tsrc.startRadius = 2f; tsrc.slipRadius = 3f; tsrc.available = false;
            var mover = tw.AddComponent<PathMover>();
            mover.speed = 3f; mover.roll = true; mover.visual = ball.transform; mover.running = false; mover.loop = false;
            ch.tumbleweed = tsrc; ch.tumbleMover = mover;

            // the optional gully: a seed pod on a dead shrub, a sun-warmed cracking stone
            var shrub = GB.Group("Shrub", root); shrub.position = at(-30, 9);
            if (WastelandDressing && Prop(shrub, "plant_dead_shrub", shrub.position, 30f, 1.1f) == null)
                for (int i = 0; i < 8; i++) GB.Box(shrub, "branch", shrub.position + Vector3.up * 0.4f, new Vector3(0.04f, 0.9f, 0.04f), new Color(0.45f, 0.38f, 0.28f), Quaternion.Euler(i * 9f - 30f, i * 45f, 0), false);
            // more of them over the wasteland, thinly, beside some of the boulders
            var shrubs = GB.Group("DeadShrubs", root);
            for (int i = 0; WastelandDressing && i < 34; i++)
            {
                float x = RR(-100f, 100f), z = RR(-40f, 320f);
                if (Mathf.Abs(x) < 4f) continue;
                Prop(shrubs, "plant_dead_shrub", at(x, z) - Vector3.up * 0.03f, RR(0f, 360f), RR(0.7f, 1.5f));
            }
            shrubs.gameObject.AddComponent<WindSway>().lean = 5f;
            ch.seedPod = GB.Source(shrub, "Seed Pods", shrub.position + Vector3.up * 0.8f, SoundKind.SeedPod, FireflySwarm.White, 2f, 0.3f, 0.4f, 330f);
            ch.seedPod.optional = true;
            var crackedStone = GB.Prim(PrimitiveType.Sphere, root, "CrackedStone", at(-20, 0) + Vector3.up * 0.3f, new Vector3(1.2f, 0.6f, 0.9f), new Color(0.5f, 0.48f, 0.45f));
            if (!WastelandDressing) crackedStone.GetComponent<Renderer>().enabled = false;
            ch.crackStone = GB.Source(root, "Cracking Stone", at(-20, 0) + Vector3.up * 0.65f, SoundKind.CrackStone, FireflySwarm.White, 2f, 0.3f, 0.4f, 523f);
            ch.crackStone.optional = true;

            ch.gully = GB.Zone(root, "gully", at(-25, 5), new Vector3(32, 12, 22));
            GB.Zone(root, "preload_library", at(0, 220), new Vector3(400, 80, 6), SpaceStreamer.Library);
            ch.crest = GB.Zone(root, "crest", at(0, 296), new Vector3(400, 80, 6));
            ch.door = GB.Zone(root, "library_door", new Vector3(0, 9f, 403f), new Vector3(6, 5, 3));

            var trailGo = new GameObject("GreenTrail");
            trailGo.transform.SetParent(root, false);
            var trail = trailGo.AddComponent<GreenTrail>();
            trail.grassMaterial = GrassMaterial();
            trail.draw = WastelandDressing;
            ch.trail = trail;

            // the air in motion: sand streaming over the ground, veils of dust, gusts (SandWind)
            const string dustPath = "Assets/Lulu/Art/Materials/dust.mat";
            var dust = AssetDatabase.LoadAssetAtPath<Material>(dustPath);
            var dustShader = Shader.Find("Lulu/Dust");
            if (dust == null) { dust = new Material(dustShader); AssetDatabase.CreateAsset(dust, dustPath); }
            dust.shader = dustShader;
            EditorUtility.SetDirty(dust);
            var wind = new GameObject("SandWind").AddComponent<SandWind>();
            wind.transform.SetParent(root, false);
            wind.dustMat = dust;

            // the edge of the walkable world: low ridges, so nobody walks off into nothing
            var ridge = new Color(0.42f, 0.4f, 0.37f);
            var edge = GB.Group("WorldEdge", root);
            GB.Ridge(edge, "edgeS", new Vector2(-168, -68), new Vector2(168, -68), -4, 26, ridge);
            GB.Ridge(edge, "edgeW", new Vector2(-168, -68), new Vector2(-168, 358), -4, 34, ridge);
            GB.Ridge(edge, "edgeE", new Vector2(168, -68), new Vector2(168, 358), -4, 34, ridge);
            GB.Ridge(edge, "edgeNW", new Vector2(-168, 358), new Vector2(-70, 358), 0, 26, ridge);
            GB.Ridge(edge, "edgeNE", new Vector2(70, 358), new Vector2(168, 358), 0, 26, ridge);
            // the walls still stop him, but they are not seen: the ground rises into dunes where they stand
            foreach (var r in edge.GetComponentsInChildren<Renderer>())
                if (r.name == "edgeS" || r.name == "edgeW" || r.name == "edgeE") r.enabled = false;
            GB.PreviewCamera(at(0, -12) + Vector3.up * 6f, at(0, 60) + Vector3.up * 10f);
            GB.Save(scene, "10_Wasteland");
        }

        static Material GrassMaterial()
        {
            const string p = "Assets/Lulu/Greybox/Materials/Grass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(m, p);
            }
            m.SetColor("_BaseColor", Color.white);
            return m;
        }

        // ------------------------------------------------------------------ 20 Library

        const float LibY = 8f;
        static readonly Vector3 LibC = new Vector3(0, LibY, 420f);

        [MenuItem("Lulu/Build/20 Library")]
        public static void BuildLibrary()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = GB.Group("Library");
            var white = GB.White; var shelf = GB.Shelf;
            // a pale sage, close in value to the dust he has just left: as a full mid green the valley floor was one
            // flat dark slab that cut the dawn's warm picture in two (flow sheet c1, frame 13)
            var sage = new Color(0.68f, 0.71f, 0.53f);
            GB.Box(root, "Grounds", new Vector3(0, LibY - 0.51f, 407.75f), new Vector3(140, 1f, 106.5f), sage);
            // behind the library the ground falls away to the river bank, under the steps
            GB.Ground(root, "library_slope", (x, z) => Mathf.Lerp(LibY - 0.01f, 6f, Mathf.InverseLerp(461f, 470f, z)), -70, 70, 461, 470, 1.5f, sage);
            // a warm stone floor, a step below white for the same reason as the wall (see rotunda.py): the pools of
            // light the shafts leave on it have to be brighter than it is
            GB.Prim(PrimitiveType.Cylinder, root, "HallFloor", LibC + Vector3.down * 0.24f, new Vector3(30f, 0.25f, 30f), new Color(0.80f, 0.77f, 0.70f));

            // round hall, 30 m across, openings for the door and the three corridors
            var walls = GB.Group("HallWalls", root);
            // the wall as a model (env_library_rotunda: arched doorways, plinth, string course, windows, cornice);
            // the blocks below stay as its collider, or as the wall itself until the asset exists
            var rotunda = Prop(root, "env_library_rotunda", LibC, 0f, 1f);
            int segs = 36;
            for (int i = 0; i < segs; i++)
            {
                float a = (i + 0.5f) / segs * 360f;
                bool opening = Mathf.Abs(Mathf.DeltaAngle(a, 270f)) < 8f || Mathf.Abs(Mathf.DeltaAngle(a, 180f)) < 8f || Mathf.Abs(Mathf.DeltaAngle(a, 0f)) < 8f || Mathf.Abs(Mathf.DeltaAngle(a, 90f)) < 8f;
                if (opening) continue;
                float r = a * Mathf.Deg2Rad;
                Vector3 p = LibC + new Vector3(Mathf.Cos(r) * 15f, 5f, Mathf.Sin(r) * 15f);
                var seg = GB.Box(walls, "wall", p, new Vector3(0.6f, 10f, 2.7f), white, Quaternion.Euler(0, -a, 0));
                if (rotunda != null) seg.GetComponent<Renderer>().enabled = false;       // the model is what is seen; this is what stops him
            }
            if (rotunda != null)
            {
                // the model's doorways are 16 degrees wide, the gaps in the blocks above 20: close the difference
                foreach (float door in new[] { 0f, 90f, 180f, 270f })
                    foreach (float side in new[] { -9f, 9f })
                    {
                        float a = door + side, r = a * Mathf.Deg2Rad;
                        var jamb = GB.Box(walls, "jamb", LibC + new Vector3(Mathf.Cos(r) * 15f, 5f, Mathf.Sin(r) * 15f), new Vector3(0.6f, 10f, 0.55f), white, Quaternion.Euler(0, -a, 0));
                        jamb.GetComponent<Renderer>().enabled = false;
                    }
            }
            // glass dome: just the ribs, so the tower shows through (I01)
            var dome = GB.Group("DomeRibs", root);
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f;
                for (int s = 0; s < 8; s++)
                {
                    float t0 = s / 8f, t1 = (s + 1) / 8f;
                    Vector3 p0 = DomePt(a, t0), p1 = DomePt(a, t1);
                    var rib = GB.Box(dome, "rib", (p0 + p1) * 0.5f, new Vector3(0.25f, 0.25f, Vector3.Distance(p0, p1)), white, Quaternion.LookRotation(p1 - p0), false);
                    // no shadows from the ribs: in the low dawn light they drew thin arcs right across the valley,
                    // which read as lines drawn by mistake (keyframe 1 notes)
                    rib.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            // Light through the dome (keyframe 2: the reference's brightest thing is the slanting light, and we had
            // none): five shafts between the ribs, all leaning the way the morning sun stands in this chapter
            // (TimeOfDay around 0.25: 34 degrees up, in the south-east), landing on the floor round the middle.
            var shafts = GB.Group("DomeLight", root);
            Vector3 toSun = -(Quaternion.Euler(34f, 152f, 0f) * Vector3.forward);
            var shaftTint = new Color(1f, 0.93f, 0.74f, 0.30f);
            var feet = new[] { new Vector3(-2.5f, 0, 3.5f), new Vector3(4.5f, 0, 0.5f), new Vector3(-6.5f, 0, -2f), new Vector3(1.5f, 0, -5.5f), new Vector3(7.5f, 0, 6f) };
            for (int i = 0; i < feet.Length; i++)
                LightShaft(shafts, LibC + feet[i] + Vector3.up * 0.02f, toSun, 20f + (i % 3) * 3f, 1f + (i % 2) * 0.5f, shaftTint);

            // vines climbing the round wall from the floor, in uneven clumps; none across the four doorways
            for (int i = 0; i < 30; i++)
            {
                float deg = i * 12f + (i % 3) * 2.5f;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, Mathf.Round(deg / 90f) * 90f)) < 14f) continue;
                if (i % 5 == 3) continue;                                  // gaps: bare wall between the clumps
                float a = deg * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vine(root, LibC + radial * 14.5f, -radial, i, 0.9f + (i % 4) * 0.18f);
                // a shorter one beside it: clumps, not a row of poles (seen in run m3h)
                float a2 = (deg + 3.5f) * Mathf.Deg2Rad;
                Vector3 radial2 = new Vector3(Mathf.Cos(a2), 0f, Mathf.Sin(a2));
                Vine(root, LibC + radial2 * 14.5f, -radial2, i + 1, 0.55f + (i % 3) * 0.15f);
            }

            var ch = new GameObject("Chapter2").AddComponent<Chapter2Library>();
            ch.entrance = new Vector3(0, LibY, 407f);

            // front door frame (towards the slope)
            Frame(root, new Vector3(0, LibY, 405f), 0f);
            // three corridors, 25 m long, 6 m shelves
            Corridor(root, new Vector3(-15f, LibY, 420f), new Vector3(-40f, LibY, 420f));   // left: the table by the window
            Corridor(root, new Vector3(15f, LibY, 420f), new Vector3(40f, LibY, 420f));     // right: the librarian robot
            Corridor(root, new Vector3(0, LibY, 435f), new Vector3(0, LibY, 460f));         // ahead: the two old robots, the back door
            GB.Box(root, "EndWallLeft", new Vector3(-40.5f, LibY + 4f, 420f), new Vector3(0.5f, 8f, 5f), white);
            GB.Box(root, "Window", new Vector3(-40.2f, LibY + 2.5f, 420f), new Vector3(0.1f, 1.8f, 2.2f), new Color(1f, 0.97f, 0.85f), null, false);
            GB.Box(root, "EndWallRight", new Vector3(40.5f, LibY + 4f, 420f), new Vector3(0.5f, 8f, 5f), white);

            // pages: an open book on a wooden table by the window
            // the assets prop_table and prop_book_open if generated; the block stays as the table's collider
            var tableBlock = GB.Box(root, "Table", new Vector3(-38f, LibY + 0.4f, 420f), new Vector3(0.9f, 0.8f, 1.4f), GB.Wood);
            if (Prop(root, "prop_table", new Vector3(-38f, LibY, 420f), 0f, 1f) != null) tableBlock.GetComponent<Renderer>().enabled = false;
            // the book lies across the table, open towards him as he comes down the corridor from the hall (+x)
            if (Prop(root, "prop_book_open", new Vector3(-38f, LibY + 0.8f, 420f), 90f, 1f) == null)
                GB.Box(root, "Book", new Vector3(-38f, LibY + 0.83f, 420f), new Vector3(0.35f, 0.06f, 0.5f), new Color(0.95f, 0.93f, 0.85f), null, false);
            ch.pages = GB.Source(root, "Pages", new Vector3(-38f, LibY + 0.95f, 420f), SoundKind.Pages, Story.PagesColor, 3f, 0.45f, 0.6f, 330f);

            // the librarian robot, ≈1 m/s, stops 2 s at each shelf, loops forever
            var robot = new GameObject("LibrarianRobot");
            robot.transform.SetParent(root, false);
            robot.transform.position = new Vector3(18f, LibY, 419f);
            RobotBody(robot.transform, "Body", robot.transform.position, Quaternion.identity);
            GB.Box(robot.transform, "Books", robot.transform.position + new Vector3(0, 1.1f, 0.3f), new Vector3(0.35f, 0.4f, 0.25f), new Color(0.6f, 0.4f, 0.3f), null, false);
            var stepsSrc = robot.AddComponent<SoundSource>();
            stepsSrc.displayName = "Footsteps"; stepsSrc.kind = SoundKind.Footsteps; stepsSrc.moving = true; stepsSrc.holdSeconds = 3f; stepsSrc.roughness = 0.4f; stepsSrc.waveLength = 0.6f; stepsSrc.toneHz = 262f; stepsSrc.startRadius = 2.5f; stepsSrc.slipRadius = 3f;
            var rm = robot.AddComponent<PathMover>();
            rm.points = new List<Vector3> { new Vector3(18, LibY, 419), new Vector3(26, LibY, 419), new Vector3(34, LibY, 419), new Vector3(38, LibY, 421), new Vector3(30, LibY, 421), new Vector3(22, LibY, 421) };
            rm.speed = 1f; rm.pauseAtPoints = 2f; rm.loop = true; rm.source = stepsSrc; rm.followGround = false;
            ch.steps = stepsSrc; ch.robot = rm;

            // the conversation: two old robots leaning together, switched off until the other two are in
            // leaning together, facing each other across the corridor; older and greyer than the rest (B09: told apart by wear)
            // (against the shelves on the west side, out of the way to the back door: the memory that follows happens
            // in the middle of the corridor and its close-up looks from the east side, so that side stays clear)
            ch.oldRobotA = RobotBody(root, "OldRobotA", new Vector3(-1.3f, LibY, 450.5f), Quaternion.Euler(0, 0, 0) * Quaternion.Euler(8, 0, 0), new Color(0.85f, 0.85f, 0.83f));
            ch.oldRobotB = RobotBody(root, "OldRobotB", new Vector3(-1.3f, LibY, 451.35f), Quaternion.Euler(0, 180, 0) * Quaternion.Euler(8, 0, 0), new Color(0.85f, 0.85f, 0.83f));
            ch.talk = GB.Source(root, "Conversation", new Vector3(-1.0f, LibY + 1.2f, 450.9f), SoundKind.Conversation, Story.TalkColor, 3f, 0.5f, 0.7f, 175f);
            ch.talk.overlap = true; ch.talk.available = false;

            // the dusty dog under a small table at the end of the shelves
            GB.Box(root, "SmallTable", new Vector3(1.3f, LibY + 0.65f, 456f), new Vector3(1f, 0.05f, 0.8f), GB.Wood, null, false);
            for (int i = 0; i < 4; i++) GB.Box(root, "leg", new Vector3(1.3f + (i < 2 ? -0.45f : 0.45f), LibY + 0.32f, 456f + (i % 2 == 0 ? -0.35f : 0.35f)), new Vector3(0.05f, 0.65f, 0.05f), GB.Wood, null, false);
            var dogGo = new GameObject("MechDog");
            dogGo.transform.SetParent(root, false);
            dogGo.transform.position = new Vector3(1.3f, LibY, 456f);
            dogGo.transform.rotation = Quaternion.Euler(0, 200f, 0);
            ch.dog = dogGo.AddComponent<MechDog>();
            var route = GB.Group("DogRoute", root);
            foreach (var p in new[] { new Vector3(0.5f, LibY, 458f), new Vector3(0, LibY, 461.5f), new Vector3(0, 6.6f, 466f), new Vector3(0, 6f, 470f) })
            {
                var w = new GameObject("wp").transform; w.SetParent(route, false); w.position = p; ch.dogRoute.Add(w);
            }

            // optional: vines creaking above the left corridor, the dome ticking in the heat, the return-slot bell
            ch.vine = GB.Source(root, "Vines", new Vector3(-30f, LibY + 3.4f, 418.2f), SoundKind.Vine, FireflySwarm.White, 2f, 0.3f, 0.4f, 196f); ch.vine.optional = true;
            ch.dome = GB.Source(root, "Glass Dome", LibC + Vector3.up * 3.6f, SoundKind.Dome, FireflySwarm.White, 2f, 0.3f, 0.4f, 1046f); ch.dome.optional = true;
            GB.Box(root, "ReturnSlot", new Vector3(3f, LibY + 0.6f, 407f), new Vector3(0.6f, 1.2f, 0.4f), new Color(0.6f, 0.55f, 0.5f));
            ch.bell = GB.Source(root, "Return Bell", new Vector3(3f, LibY + 1.3f, 407f), SoundKind.Bell, FireflySwarm.White, 2f, 0.2f, 0.35f, 784f); ch.bell.optional = true;

            // back door, steps down to the river bank
            Frame(root, new Vector3(0, LibY, 460.6f), 0f);
            for (int i = 0; i < 7; i++) GB.Box(root, "step", new Vector3(0, LibY - 0.15f - i * 0.3f, 461.8f + i * 0.7f), new Vector3(3f, 0.3f, 0.7f), new Color(0.8f, 0.78f, 0.74f));
            GB.Box(root, "Dock", new Vector3(0, 5.75f, 471f), new Vector3(4f, 0.5f, 5f), GB.Wood);
            // the way down to the dock is through plants taller than he is, which part as he comes (Roma's brief
            // for scene 3, 2026-11-12)
            var thicket = new GameObject("Thicket").AddComponent<Thicket>();
            thicket.transform.SetParent(root, false);
            thicket.topY = LibY;
            ch.backDoor = GB.Zone(root, "back_door", new Vector3(0, LibY + 1.5f, 461.4f), new Vector3(4, 4, 1.5f));
            // shut until the dog has woken: the story opens it
            ch.backDoorGate = GB.Box(root, "StoryGate_BackDoor", new Vector3(0, LibY + 2.5f, 460.6f), new Vector3(3.9f, 5f, 0.3f), GB.Wood);

            // the only way past the library is through it: hedges from the front door out to the world's edge
            var hedges = GB.Group("Hedges", root);
            // The hedges were four flat green walls, the plainest thing on the way in (NOTES pass 8). They stay as
            // what stops him, unseen; what he sees is rows of tall cypresses (plant_cypress): dark upright shapes
            // against the dawn haze with light between them, the lit doorway in the gap, and their long shadows
            // lying towards him across the grass (Docs/art/LOOK_STUDY.md rules 1 and 2). If the asset is missing
            // the walls show as before.
            bool trees = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath("plant_cypress")) != null;
            GB.Ridge(hedges, "hedgeW", new Vector2(-2.45f, 405), new Vector2(-70, 405), LibY - 1, 7, GB.Vine, !trees, 1.2f);
            GB.Ridge(hedges, "hedgeE", new Vector2(2.45f, 405), new Vector2(70, 405), LibY - 1, 7, GB.Vine, !trees, 1.2f);
            GB.Ridge(hedges, "edgeW", new Vector2(-70, 354), new Vector2(-70, 476), 4, 14, GB.Vine, !trees, 1.2f);
            GB.Ridge(hedges, "edgeE", new Vector2(70, 354), new Vector2(70, 476), 4, 14, GB.Vine, !trees, 1.2f);
            if (trees)
            {
                var rnd = new System.Random(31);
                float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
                var grove = GB.Group("Cypresses", root);
                string Kind() => rnd.Next(2) == 0 ? "plant_cypress" : "plant_cypress_b";
                // A cypress is dense: no light comes through it. With the plants' shared material the low sun
                // behind the rows made every tree glow a mid green on the side he sees (run look3c), and the rows
                // were no darker than the grass. Their own material, the same but opaque to light: dark shapes.
                var plantMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Lulu/Art/Materials/toon_model_twosided.mat");
                Material dense = null;
                if (plantMat != null)
                {
                    const string densePath = "Assets/Lulu/Art/Materials/toon_foliage_dense.mat";
                    dense = AssetDatabase.LoadAssetAtPath<Material>(densePath);
                    if (dense == null) { dense = new Material(plantMat); AssetDatabase.CreateAsset(dense, densePath); }
                    dense.CopyPropertiesFromMaterial(plantMat);
                    dense.SetFloat("_Translucency", 0f);
                    dense.SetFloat("_Wrap", 0.1f);
                    dense.SetFloat("_Cull", 2f);
                    EditorUtility.SetDirty(dense);
                }
                GameObject Tree(Vector3 at, float yaw, float scale)
                {
                    var go = Prop(grove, Kind(), at, yaw, scale);
                    if (go != null && dense != null)
                        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = dense;
                    return go;
                }
                // across the front, either side of the door: a close front row and a taller, looser row behind it
                for (int side = -1; side <= 1; side += 2)
                    for (float x = 4.2f; x < 72f; x += R(2.2f, 3.4f))
                    {
                        // the two nearest the door are the tallest: a gate
                        float tall = x < 7f ? 1.5f : R(0.85f, 1.3f);
                        Tree(new Vector3(side * x, LibY - 0.05f, 405.4f + R(-0.5f, 0.5f)), R(0f, 360f), tall);
                        if (rnd.NextDouble() < 0.6) Tree(new Vector3(side * (x + R(-1f, 1f)), LibY - 0.05f, 409.5f + R(-1f, 1.5f)), R(0f, 360f), R(1.2f, 1.7f));
                    }
                // down both edges of the grounds, to the world's edge and past the library to the river bank
                for (int side = -1; side <= 1; side += 2)
                    for (float z = 356f; z < 476f; z += R(2.6f, 4.2f))
                    {
                        float y = z > 461f ? Mathf.Lerp(LibY, 6f, Mathf.InverseLerp(461f, 470f, z)) : LibY;
                        Tree(new Vector3(side * (70.5f + R(-0.6f, 0.6f)), y - 0.05f, z), R(0f, 360f), R(1.2f, 1.9f));
                        if (rnd.NextDouble() < 0.5) Tree(new Vector3(side * (75f + R(-1f, 2f)), y - 0.05f, z + R(-1f, 1f)), R(0f, 360f), R(1.6f, 2.2f));
                    }
                // a few stand free on the grass between the crest and the door, off the path: something near,
                // something in the middle, the rows behind
                foreach (var p in new[] { new Vector2(-17f, 372f), new Vector2(-21f, 376f), new Vector2(24f, 381f), new Vector2(-34f, 392f), new Vector2(38f, 396f), new Vector2(15f, 393f) })
                    Tree(new Vector3(p.x, LibY - 0.05f, p.y), R(0f, 360f), R(0.9f, 1.5f));
                // and the grass itself: tufts all over the grounds, thicker towards the trees, none on the way to
                // the door (the floor was one bare flat colour from the crest to the wall)
                var tufts = GB.Group("GroundsGrass", root);
                for (int i = 0; i < 260; i++)
                {
                    float x = R(-66f, 66f), z = R(357f, 403f);
                    if (Mathf.Abs(x) < 2.2f) continue;
                    Prop(tufts, rnd.Next(2) == 0 ? "plant_grass" : "plant_grass_b", new Vector3(x, LibY - 0.04f, z), R(0f, 360f), R(0.8f, 2.0f));
                }
            }
            GB.PreviewCamera(new Vector3(0, LibY + 16f, 385f), LibC + Vector3.up * 6f);
            GB.Save(scene, "20_Library");
        }

        /// <summary>
        /// One of the white faceless robots, standing with its feet at `feet`: the asset char_robot if it has been
        /// generated (Docs/art/ASSETS.md), a greybox capsule until then. Returns its renderer, with a material of
        /// its own so a chapter can make it glow (the two old robots switching on).
        /// </summary>
        static Renderer RobotBody(Transform parent, string name, Vector3 feet, Quaternion rot, Color? tint = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath("char_robot"));
            Renderer r;
            if (prefab != null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.name = name;
                go.transform.SetPositionAndRotation(feet, rot);
                r = go.GetComponentInChildren<Renderer>();
                var own = new Material(r.sharedMaterial) { name = name };
                own.SetColor("_BaseColor", tint ?? Color.white);
                own.SetFloat("_Rim", 0.4f);
                GB.Dir("Assets/Lulu/Greybox/Materials");
                AssetDatabase.CreateAsset(own, $"Assets/Lulu/Greybox/Materials/robot_{name}.mat");
                r.sharedMaterial = own;
            }
            else
            {
                var go = GB.Prim(PrimitiveType.Capsule, parent, name, feet + rot * Vector3.up * 0.9f, new Vector3(0.5f, 0.9f, 0.5f), tint ?? GB.Robot, rot, false);
                r = go.GetComponent<Renderer>();
                r.sharedMaterial = GB.M(tint ?? GB.Robot, 0.2f, Color.black);
            }
            return r;
        }

        static Vector3 DomePt(float aDeg, float t)
        {
            float a = aDeg * Mathf.Deg2Rad;
            float phi = t * Mathf.PI * 0.5f;
            return LibC + new Vector3(Mathf.Cos(a) * 15f * Mathf.Cos(phi), 10f + 12f * Mathf.Sin(phi), Mathf.Sin(a) * 15f * Mathf.Cos(phi));
        }

        static void Frame(Transform root, Vector3 p, float yaw)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            GB.Box(root, "doorL", p + q * new Vector3(-2.2f, 2.5f, 0), new Vector3(0.5f, 5f, 0.8f), GB.White, q);
            GB.Box(root, "doorR", p + q * new Vector3(2.2f, 2.5f, 0), new Vector3(0.5f, 5f, 0.8f), GB.White, q);
            GB.Box(root, "doorTop", p + q * new Vector3(0, 5.2f, 0), new Vector3(4.9f, 0.5f, 0.8f), GB.White, q);
        }

        static void Corridor(Transform root, Vector3 a, Vector3 b)
        {
            Vector3 d = (b - a); float len = d.magnitude; d.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, d);
            var q = Quaternion.LookRotation(d);
            // warm stone, a step below white, like the round hall's floor: the light that lands on it must be brighter
            GB.Box(root, "corridorFloor", (a + b) * 0.5f + Vector3.down * 0.24f, new Vector3(4.6f, 0.5f, len), new Color(0.78f, 0.75f, 0.68f), q);
            int n = Mathf.FloorToInt(len / 2.5f);
            var light = new Color(1f, 0.93f, 0.74f, 0.30f);
            for (int i = 0; i < n; i++)
            {
                Vector3 c = a + d * (1.25f + i * 2.5f);
                // The corridor has a roof now, seen only by its shadow: two bays roofed, one open, all the way
                // down. So the corridor is in shade, and every third bay light comes down through the opening in
                // a shaft with a pool under it: bright, dark, dark, bright, receding (Docs/art/LOOK_STUDY.md,
                // rules 1 and 2). It was open to the sky from end to end and one flat pale colour.
                if (i % 3 != 1)
                {
                    // (it was seen only by its shadow, and a strip of blue sky ran down the top of the frame over a
                    // corridor in shade; now it is a ceiling of warm stone slabs, and the open bays are the light)
                    GB.Box(root, "corridorRoof", c + Vector3.up * 6.5f, new Vector3(5.8f, 0.4f, 2.5f), new Color(0.74f, 0.69f, 0.60f), q, false);
                }
                else
                {
                    LightShaft(root, c + Vector3.up * 0.02f + side * ((i % 2 == 0) ? 0.5f : -0.5f), new Vector3(-0.18f, 1f, 0.22f), 7.2f, 0.85f, light);
                }
                Shelf(root, c + side * 2.3f, -side, i);
                Shelf(root, c - side * 2.3f, side, i + 1);
                // every few bays a vine has climbed the front of the shelves, on one side or the other
                if (i % 3 == 1) Vine(root, c + (i % 2 == 0 ? side : -side) * 1.98f, i % 2 == 0 ? -side : side, i, 1f);
            }
        }

        /// <summary>
        /// A shaft of light (fx_light_shaft) landing at `foot`, leaning up towards the sun along `toSun`, `length`
        /// metres long and `width` times its modelled width. Drawn with added light in the tint given: keep the
        /// alpha low, shafts overlap. Nothing if the asset has not been generated.
        /// </summary>
        static GameObject LightShaft(Transform root, Vector3 foot, Vector3 toSun, float length, float width, Color tint)
        {
            var go = Prop(root, "fx_light_shaft", foot, 0f, 1f);
            if (go == null) return null;
            go.name = "lightShaft";
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, toSun.normalized);
            go.transform.localScale = new Vector3(width, length / 12f, width);
            GB.Dir("Assets/Lulu/Art/Materials");
            string path = $"Assets/Lulu/Art/Materials/fx_light_shaft_{ColorUtility.ToHtmlStringRGBA(tint)}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Lulu/FireflyAdditive"));
                mat.SetColor("_Color", tint);
                mat.SetFloat("_Intensity", 1f);
                mat.SetFloat("_NearFade", 2.5f);          // it thins out as he walks into it instead of whiting the screen
                AssetDatabase.CreateAsset(mat, path);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            // where it lands: a pool of the same light on the floor, drawn out away from the sun (fx_light_pool).
            // The pool is what makes the shaft read as light falling on something, not a pale sheet in the air.
            Vector3 flat = new Vector3(-toSun.x, 0f, -toSun.z);
            var pool = flat.sqrMagnitude > 1e-4f ? Prop(root, "fx_light_pool", foot, 0f, 1f) : null;
            if (pool != null)
            {
                pool.name = "lightPool";
                pool.transform.rotation = Quaternion.LookRotation(flat.normalized);
                float stretch = Mathf.Clamp(1f / Mathf.Max(0.25f, toSun.normalized.y), 1f, 3f);     // a low sun draws it out
                pool.transform.localScale = new Vector3(width * 1.3f, 1f, width * 1.1f * stretch);
                foreach (var r in pool.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
            return go;
        }

        /// <summary>
        /// A Lulu/Water material saved as Assets/Lulu/Art/Materials/water_&lt;name&gt;.mat (rewritten on every build, so
        /// the numbers here are the source). `ripplesPerMetre` sets the size of the painted ripples, `amount` how
        /// much of the surface they cover, `crest` how bright their peaks are, `sky` how much the far surface
        /// takes the sky's colour.
        /// </summary>
        static Material WaterMat(string name, Color body, Color inRipples, float ripplesPerMetre, float amount, float crest, float sky)
        {
            GB.Dir("Assets/Lulu/Art/Materials");
            string path = $"Assets/Lulu/Art/Materials/water_{name}.mat";
            var shader = Shader.Find("Lulu/Water");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            mat.SetColor("_BaseColor", body);
            mat.SetColor("_DeepColor", inRipples);
            mat.SetFloat("_RippleScale", ripplesPerMetre);
            mat.SetFloat("_RippleAmount", amount);
            mat.SetFloat("_Crest", crest);
            mat.SetFloat("_SkyAtGrazing", sky);
            mat.SetColor("_InShadow", new Color(0.42f, 0.70f, 0.64f));       // shade on water: deeper, not greyer; lighter and greener than the first try (0.30, 0.56, 0.60), which read as a dark blue next to the reference's pale mint (NOTES pass 9)
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static string Rock(int variant) => variant % 3 == 0 ? "env_rock" : variant % 3 == 1 ? "env_rock_b" : "env_rock_c";

        /// <summary>
        /// An instance of a generated asset's prefab, its foot at `foot`, turned by `yaw` degrees, scaled evenly.
        /// Plants go under a group that carries a WindSway (it moves its children). Returns null, and places nothing,
        /// if the asset has not been generated.
        /// </summary>
        static GameObject Prop(Transform root, string id, Vector3 foot, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath(id));
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            go.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(scale, scale, scale);
            return go;
        }

        /// <summary>
        /// A lotus flower or bud standing where the old whole-plant model stood, the same height (the old flower model
        /// was 2.7 m tall at scale 1, the bud 2.42 m): since 2026-11-14 the assets are heads only (plant_lotus_flower_v2,
        /// plant_lotus_bud_v2, generated), so it is a stem (plant_lotus_stem, bent by Lulu/Flat) with the head on top,
        /// both in the river's flat-paint materials (Resources/Materials/River). Nothing if the assets are missing.
        /// </summary>
        static void LotusOnStem(Transform root, string id, Vector3 foot, float yaw, float scale)
        {
            bool bud = id == "plant_lotus_bud", seed = id == "plant_lotus_seed_head";
            // the head stands this high over the WATER (the foot may be on a bed metres down: in the 5.5 m river the sounds'
            // spots are over the deeper channel, and measured from the bed the seed head stood under the water)
            float above = (seed ? 1.6f : bud ? 2.42f : 2.7f) * scale;     // (stage 3a: the seed head higher, to be seen from the boat)
            float height = Mathf.Max(0.5f, RiverCourse.WaterY - 0.05f + above - foot.y);
            // one parent for both, so a WindSway on the group moves the plant as one (it turns its children)
            var plant = new GameObject(seed ? "lotus_seed_head" : bud ? "lotus_bud" : "lotus_flower").transform;
            plant.SetParent(root, false);
            plant.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            var stem = Prop(plant, "plant_lotus_stem", foot, yaw, 1f);
            var head = Prop(plant, id, foot + Vector3.up * height, yaw, 1f);
            if (head == null) { Object.DestroyImmediate(plant.gameObject); return; }
            // the head is 1 m across (the bud 0.85): a flower a little wider than the stem is tall is too big; about half
            // (the seed head: about half a metre across the top, as big as the river's seed heads near the boat)
            head.transform.localScale = Vector3.one * (seed ? 1.0f : bud ? 0.75f : 1.15f) * scale * 1.2f;
            string matPath = RiverLook.Dir + "/" + (seed ? "seed" : bud ? "bud" : "flower") + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(matPath) == null) RiverLook.Setup();
            var headMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (headMat != null) foreach (var r in head.GetComponentsInChildren<Renderer>()) r.sharedMaterial = headMat;
            if (stem != null)
            {
                float w = 0.03f + 0.012f * scale * 1.2f;
                stem.transform.localScale = new Vector3(w, height, w);
                var stemMat = AssetDatabase.LoadAssetAtPath<Material>(RiverLook.Dir + "/stem_dark.mat");
                if (stemMat != null) foreach (var r in stem.GetComponentsInChildren<Renderer>()) r.sharedMaterial = stemMat;
            }
        }

        /// <summary>
        /// A climbing vine (plant_vine, two variants), its foot at `foot` on the floor against a wall, facing `front`
        /// (into the room). Only to look at: no collider. Nothing if the asset has not been generated.
        /// </summary>
        static void Vine(Transform root, Vector3 foot, Vector3 front, int variant, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath(variant % 2 == 0 ? "plant_vine" : "plant_vine_b"));
            if (prefab == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            go.name = "vine";
            go.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(front));
            go.transform.localScale = new Vector3(scale, scale, scale);
            // it holds on to the wall: the draught only stirs it (STYLE §5: everything moves a little)
            var sway = go.AddComponent<WindSway>();
            sway.lean = 1.2f; sway.tremble = 1f;
        }

        /// <summary>
        /// One bay of shelving, 2.3 m wide and 6 m high, its foot at `foot`, its open front facing `front`: the asset
        /// env_bookshelf (two variants, alternating) if generated, the greybox slab until then. Solid either way.
        /// </summary>
        static void Shelf(Transform root, Vector3 foot, Vector3 front, int variant)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath(variant % 2 == 0 ? "env_bookshelf" : "env_bookshelf_b"));
            Quaternion rot = Quaternion.LookRotation(front);
            if (prefab == null)
            {
                GB.Box(root, "shelf", foot + Vector3.up * 3f, new Vector3(2.3f, 6f, 0.6f), GB.Shelf, rot);
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            go.transform.SetPositionAndRotation(foot, rot);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 3f, 0f); col.size = new Vector3(2.3f, 6f, 0.6f);
        }

        // ------------------------------------------------------------------ 30 River

        [MenuItem("Lulu/Build/30 River")]
        public static void BuildRiver()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = GB.Group("River");
            // the flat-paint materials of the Blender river (Docs/RIVER_PORT_PLAN.md): RiverLife and Thicket load them
            RiverLook.Setup();
            // The course is RiverCourse (DECISIONS 2026-11-11, LULU-river.jpg): a narrow stream winding under lotus
            // leaves for the rowing stretch, opening into the wide straight river for the ride. Same Z range as before.
            float z0 = RiverCourse.StartZ, z1 = RiverCourse.EndZ, len = z1 - z0, zc = (z0 + z1) * 0.5f;
            // blue-green water (STYLE §4), painted in slow drifting ripples with thin bright crests (Lulu/Water).
            // If the shader is missing, the old flat translucent sheet.
            var waterMat = Shader.Find("Lulu/Water") != null
                // a clear bright turquoise in the light, as in the reference scene; the shade and the dapples come
                // from the shadows that fall on it
                // Clear water (Roma, 2026-11-11; Docs/art/reference/target_river_4_clear_water.png): the first colour
                // tints what is seen through the shallows (hardly at all), the second is what the water becomes
                // with depth: a deep clear green, the cool end of the chapter's one green family.
                // (2026-11-12: the depth colour is a clear blue-green turquoise now, not a green: the leaves are
                // the green, the water is the blue under them. target_river2_6_fish.jpg)
                ? WaterMat("river", new Color(0.88f, 0.98f, 0.97f, 1f), new Color(0.04f, 0.42f, 0.60f, 1f), 0.55f, 0.5f, 0.6f, 0.5f)
                : GB.M(new Color(0.36f, 0.66f, 0.6f, 0.78f), 0.9f, null, true);
            if (waterMat.HasProperty("_Clarity")) { waterMat.SetFloat("_Clarity", 3.2f); waterMat.SetFloat("_Caustics", 1.1f); waterMat.SetFloat("_RippleAmount", 0.3f); waterMat.SetColor("_InShadow", new Color(0.56f, 0.74f, 0.90f)); EditorUtility.SetDirty(waterMat); }
            // The Blender river's painted water (2026-11-14, Docs/RIVER_PORT_PLAN.md; scene_layers.py LOOK block, "the water"):
            // milky turquoise, paler strokes along the stream, soft clouds, deeper along the bank, pale streaks across,
            // the stems' dark under the surface. No reflection and no grain yet (stage 2).
            if (waterMat.HasProperty("_Painted"))
            {
                waterMat.SetFloat("_Painted", 1f);
                waterMat.SetColor("_PaintBase", new Color(0.78f, 0.93f, 0.89f));
                waterMat.SetColor("_PaintStroke", new Color(0.88f, 0.97f, 0.95f));
                waterMat.SetColor("_PaintDeep", new Color(0.42f, 0.72f, 0.66f));
                waterMat.SetFloat("_Strokes", 0.9f); waterMat.SetFloat("_StrokeThr", 0.6f); waterMat.SetFloat("_StrokeStretch", 4f);
                waterMat.SetFloat("_Cloud", 0.2f); waterMat.SetFloat("_CloudSize", 9f); waterMat.SetFloat("_CloudFar", 40f);
                waterMat.SetFloat("_ShoreDeep", 0.2f); waterMat.SetFloat("_ShoreDepth", 1.2f);
                waterMat.SetFloat("_Streaks", 0.25f); waterMat.SetFloat("_StreakThr", 0.62f); waterMat.SetVector("_StreakLen", new Vector4(8f, 0.6f, 0f, 0f));
                // the painted reflection (stage 2; scene_layers.py LOOK block REFL_*; RiverReflection renders it)
                waterMat.SetFloat("_Refl", 0.9f); waterMat.SetFloat("_ReflToward", 0.1f); waterMat.SetFloat("_ReflMono", 0.65f);
                waterMat.SetColor("_ReflDark", new Color(0.05f, 0.24f, 0.18f)); waterMat.SetColor("_ReflLight", new Color(0.86f, 0.96f, 0.93f));
                waterMat.SetVector("_ReflMonoRange", new Vector4(0.42f, 0.9f, 0f, 0f)); waterMat.SetVector("_ReflBlur", new Vector4(1.0f, 2.5f, 0f, 0f));
                waterMat.SetFloat("_ReflDrag", 40f); waterMat.SetFloat("_ReflDragFade", 1.5f);
                // (stage 3a: softer. The push smaller and changing slowly along the stream, a second finer layer, more blur
                // down and a longer drag, so a stem's reflection is one bending line, not steps; it was 8 px over 5 x 1.2 m)
                waterMat.SetFloat("_ReflWobble", 4f); waterMat.SetVector("_ReflWobbleLen", new Vector4(5f, 3.5f, 0f, 0f)); waterMat.SetFloat("_ReflWobbleSpeed", 0.15f);
                waterMat.SetFloat("_ReflWobble2", 1.5f); waterMat.SetVector("_ReflWobbleLen2", new Vector4(2.2f, 1.4f, 0f, 0f));
                waterMat.SetVector("_ReflBlur", new Vector4(1.5f, 3.5f, 0f, 0f)); waterMat.SetFloat("_ReflDrag", 60f);
                // (stage 3b: the reflection still showed blocks with straight sides and flat bottoms: wider across, and the
                // drag's length varying along the water so the lower ends are ragged strokes)
                waterMat.SetVector("_ReflBlur", new Vector4(3.5f, 3.5f, 0f, 0f)); waterMat.SetFloat("_ReflDragVary", 0.5f);
                // the grain (GRAIN*, Roma's mock-up F). Pinned to the water's surface (1), not the screen (0): with the camera
                // moving the screen specks stay put while the water slides under them, a dirty pane in front of the picture
                waterMat.SetFloat("_Grain", 1f); waterMat.SetFloat("_GrainWhere", 1f); waterMat.SetFloat("_GrainDot", 0.9f);
                waterMat.SetFloat("_GrainDensity", 0.45f); waterMat.SetFloat("_GrainWhite", 0.38f);
                waterMat.SetVector("_GrainBand", new Vector4(450f, 18f, 0f, 0f)); waterMat.SetVector("_GrainBandM", new Vector4(2.7f, 0.4f, 0f, 0f));
                waterMat.SetFloat("_GrainBandGain", 2.2f); waterMat.SetFloat("_GrainBandThr", 0.48f); waterMat.SetFloat("_GrainBandSoft", 0.14f);
                // (stage 3b: the bands came out as bricks with square ends: the band field warped, two octaves, a wide
                // soft edge; the band thins the specks out instead of greying them)
                waterMat.SetFloat("_GrainBandSoft", 0.4f); waterMat.SetFloat("_GrainBandThr", 0.36f); waterMat.SetFloat("_GrainBandWarp", 1.6f);
                waterMat.SetVector("_ReflNear", new Vector4(2f, 8f, 0f, 0f)); waterMat.SetFloat("_ReflNearFade", 0.5f); waterMat.SetFloat("_ReflOpenFade", 0.55f);
                // (§10, 2026-11-16: the water was a step paler than the approved Blender water (median (144, 181, 163) against
                // (120, 165, 140)): the game's canopy shows more sky, so its reflection is more of the pale; the reflection is
                // repainted darker (the leaves' mid tones to the dark green), and it shows a little more near the camera and
                // in the middle of the stream)
                waterMat.SetVector("_ReflMonoRange", new Vector4(0.5f, 0.95f, 0f, 0f));
                waterMat.SetColor("_ReflLight", new Color(0.66f, 0.82f, 0.74f));
                // (and the water's own colours a step darker and greener: the approved open water is (125, 165, 149),
                // green over blue; the game's leaned to cyan)
                waterMat.SetColor("_PaintBase", new Color(0.68f, 0.85f, 0.77f));
                waterMat.SetColor("_PaintStroke", new Color(0.80f, 0.92f, 0.86f));
                waterMat.SetColor("_PaintDeep", new Color(0.36f, 0.63f, 0.53f));
                waterMat.SetFloat("_ReflNearFade", 0.3f); waterMat.SetFloat("_ReflOpenFade", 0.2f);
                waterMat.SetFloat("_DarkThrough", 0.35f);         // (0.6 without the reflection; the reflection carries the stems now) waterMat.SetColor("_DarkColour", new Color(0.05f, 0.24f, 0.18f)); waterMat.SetFloat("_DarkFade", 1.2f);
                waterMat.SetFloat("_ScreenMatch", 0f);         // (PostFX switches the tonemapper off on the river instead)
                // into the pool it goes back to the clear water, so it meets the disc's water without a line
                waterMat.SetVector("_PaintFadeZ", new Vector4(RiverCourse.PoolZ + 5f, RiverCourse.EndZ - 2f, 0f, 0f));
                EditorUtility.SetDirty(waterMat);
            }
            // one valley floor: the bed where the stream runs, banks everywhere else, a shore that can be walked up
            // moss: a purer, deeper green than the grey-green it was, so its shade goes dark and its lit patches glow
            var valley = GB.Ground(root, "river_valley", RiverCourse.GroundHeight, -80, 80, z0, z1, 1f, new Color(0.36f, 0.58f, 0.20f));
            // The bed and the banks are one painted picture (Lulu/RiverGround; Roma, 2026-11-11: a texture under the
            // water rather than a model for every stone, and banks of stone, earth and grass with no clear line
            // between land and water). It replaces the plain green valley and the sand skin that lay over the bed.
            // Its shade is lifted (_ShadeTint 1.7): a clear stream reads as clear because its bed is light, also
            // under the roof (runs river1 to river4).
            if (Shader.Find("Lulu/RiverGround") != null)
            {
                GB.Dir("Assets/Lulu/Art/Materials");
                const string groundPath = "Assets/Lulu/Art/Materials/river_ground.mat";
                var groundMat = AssetDatabase.LoadAssetAtPath<Material>(groundPath);
                if (groundMat == null) { groundMat = new Material(Shader.Find("Lulu/RiverGround")); AssetDatabase.CreateAsset(groundMat, groundPath); }
                groundMat.shader = Shader.Find("Lulu/RiverGround");
                groundMat.SetFloat("_WaterY", RiverCourse.WaterY);
                // Roma's brief for scene 3 (2026-11-12): a rich palette in layers. Warm sand with coral drifts under
                // blue water, blue-grey stone, red earth, and two greens on the bank.
                groundMat.SetColor("_Sand", new Color(0.96f, 0.84f, 0.66f));
                groundMat.SetColor("_Coral", new Color(0.94f, 0.56f, 0.42f));
                groundMat.SetColor("_StoneLight", new Color(0.80f, 0.82f, 0.84f));
                groundMat.SetColor("_StoneDark", new Color(0.44f, 0.54f, 0.66f));
                groundMat.SetColor("_Gap", new Color(0.15f, 0.26f, 0.36f));
                groundMat.SetColor("_MossLight", new Color(0.40f, 0.66f, 0.30f));
                groundMat.SetColor("_MossDark", new Color(0.10f, 0.40f, 0.36f));
                groundMat.SetColor("_Earth", new Color(0.58f, 0.34f, 0.24f));
                groundMat.SetColor("_Grass", new Color(0.30f, 0.58f, 0.24f));
                groundMat.SetColor("_GrassLow", new Color(0.50f, 0.64f, 0.26f));
                // The Blender river's bank (2026-11-14; scene_layers.py ground_material(), LOOK block BANK_*): blocks of wet
                // mud, ochre earth and two mosses by distance from the shore line, unlit; the bed painted the water's colour.
                if (groundMat.HasProperty("_Painted"))
                {
                    groundMat.SetFloat("_Painted", 1f);
                    groundMat.SetColor("_BankMud", new Color(0.33f, 0.24f, 0.18f));
                    groundMat.SetColor("_BankEarth", new Color(0.76f, 0.60f, 0.30f));
                    groundMat.SetColor("_BankMossA", new Color(0.23f, 0.42f, 0.33f));
                    groundMat.SetColor("_BankMossB", new Color(0.56f, 0.72f, 0.41f));
                    groundMat.SetFloat("_MudW", 0.9f); groundMat.SetFloat("_EarthW", 1.7f); groundMat.SetFloat("_Fray", 1.4f);
                    groundMat.SetFloat("_Block", 0.55f); groundMat.SetFloat("_MossScale", 0.32f);
                    groundMat.SetFloat("_EarthPatch", 0.72f); groundMat.SetFloat("_Tongue", 0.5f);
                    groundMat.SetColor("_UnderColour", new Color(0.78f, 0.93f, 0.89f));
                    groundMat.SetFloat("_Unlit", 1f); groundMat.SetFloat("_ScreenMatch", 0f);
                    groundMat.SetFloat("_AirMax", 1f);
                }
                EditorUtility.SetDirty(groundMat);
                valley.GetComponent<Renderer>().sharedMaterial = groundMat;
            }
            // metres past the shore line at every vertex of the valley (UV1.x), for the painted bank: the shader cannot
            // know where the stream runs, the course can (RiverCourse.SideWidth on the side the vertex is on)
            {
                var mesh = valley.GetComponent<MeshFilter>().sharedMesh;
                var vs = mesh.vertices;
                var shore = new Vector2[vs.Length];
                for (int k = 0; k < vs.Length; k++)
                {
                    float across = (vs[k].x - RiverCourse.CenterX(vs[k].z)) * RiverCourse.Tangent(vs[k].z).z;
                    shore[k] = new Vector2(Mathf.Abs(across) - RiverCourse.SideWidth(vs[k].z, across < 0f ? -1 : 1), 0f);
                }
                mesh.uv2 = shore;
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssets();
            }
            // the water is one sheet under the whole valley; it only shows where the bed is lower than it.
            // Walkable at its surface: only reachable from the dock (the gates below) or in explore mode
            var waterGo = GB.Prim(PrimitiveType.Cube, root, "Water", new Vector3(0, RiverCourse.WaterY, zc), new Vector3(160f, 0.1f, len), GB.Water, null, true, waterMat);
            waterGo.layer = RiverReflection.HiddenLayer;       // the water is not in its own reflection (RiverReflection)

            var ch = new GameObject("Chapter3").AddComponent<Chapter3River>();
            ch.waterSheet = waterGo.transform;
            ch.dock = new Vector3(0, 6f, 470f);
            // the little wooden boat
            var boatGo = new GameObject("Boat");
            boatGo.transform.SetParent(root, false);
            boatGo.transform.position = new Vector3(0, 5f, 476f);
            // the asset prop_boat (Docs/art/ASSETS.md) if it has been generated; the greybox box until then
            var boatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath("prop_boat"));
            if (boatPrefab != null)
            {
                var hull = (GameObject)PrefabUtility.InstantiatePrefab(boatPrefab, boatGo.transform);
                hull.transform.localPosition = new Vector3(0f, -0.16f, 0f);       // it draws a hand's breadth of water
                hull.transform.localRotation = Quaternion.identity;
            }
            else
            {
                GB.Box(boatGo.transform, "Hull", boatGo.transform.position + Vector3.up * 0.1f, new Vector3(1.3f, 0.4f, 3f), GB.Wood, null, false);
                GB.Box(boatGo.transform, "Bench", boatGo.transform.position + new Vector3(0, 0.3f, -0.3f), new Vector3(1.1f, 0.06f, 0.35f), new Color(0.55f, 0.4f, 0.28f), null, false);
            }
            // (0.08: on the floorboards, which lie at 0.235 in the model, 0.075 here; see boat.py FLOOR)
            var seat = new GameObject("Seat").transform; seat.SetParent(boatGo.transform, false); seat.position = boatGo.transform.position + new Vector3(0, 0.08f, -0.35f);
            var bow = new GameObject("Bow").transform; bow.SetParent(boatGo.transform, false); bow.position = boatGo.transform.position + new Vector3(0, 0.3f, 1.2f);
            var boat = boatGo.AddComponent<Boat>();
            boat.seat = seat; boat.bow = bow; boat.endZ = 1670.5f;
            // the two oars, resting on the gunwale either side of his bench (prop_oar; Boat turns them)
            var oarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath("prop_oar"));
            if (oarPrefab != null)
                for (int side = -1; side <= 1; side += 2)
                {
                    var oar = (GameObject)PrefabUtility.InstantiatePrefab(oarPrefab, boatGo.transform);
                    oar.name = side < 0 ? "OarLeft" : "OarRight";
                    oar.transform.localPosition = new Vector3(side * 0.6f, 0.33f, -0.15f);
                    oar.transform.localRotation = Quaternion.LookRotation(new Vector3(side, -0.15f, -0.4f));
                    if (side < 0) boat.oarLeft = oar.transform; else boat.oarRight = oar.transform;
                }
            ch.endZ = 1670.5f;
            ch.boat = boat;
            ch.boatZone = GB.Zone(root, "boat", boatGo.transform.position + Vector3.up * 0.8f, new Vector3(2.4f, 3f, 4f));
            GB.Box(root, "Jetty", new Vector3(1.6f, 5.6f, 474.5f), new Vector3(1.2f, 0.3f, 3f), GB.Wood);

            // sounds in the water and the flowers, about six on each bank, within 2 m of the bank
            var kinds = new[] { SoundKind.RiverPetal, SoundKind.RiverSphere, SoundKind.RiverFish, SoundKind.RiverWave, SoundKind.RiverReed, SoundKind.RiverFlower };
            // (2026-11-14: the rising sphere is gone, Roma "去掉"; the narrative's sound there is now the seeds in a lotus
            // seed head. Same place, same interaction, same cue SoundKind.RiverSphere until the sound itself is replaced.)
            var names = new[] { "Petals", "Seed Head", "Leaping Fish", "Lapping Water", "Reeds", "Opening Flower" };
            for (int i = 0; i < 12; i++)
            {
                float z = 500f + i * 38f;
                // alternating banks, 1.2 m in from the water's edge, wherever the stream has wound to
                Vector3 at = RiverCourse.Edge(z, i % 2 == 0 ? -1 : 1, 1.2f) + Vector3.up * 0.45f;
                var s = GB.Source(root, names[i % 6], at, kinds[i % 6], new Color(1f, 0.8f, 0.6f), 2f, 0.4f, 0.5f, Synth_Hz(64 + (i * 2) % 12));
                s.special = CalSpecial.Join;
                ch.sources.Add(s);
                // Something to see where each sound is (§10: a new thing shows itself). Until now the six sounds
                // of the stream were points in the air with nothing there. Petals: a lotus in flower. The seed
                // head: a lotus seed head on its stem (it was the rising sphere). The fish leaps. Lapping water: a stone
                // the water laps at. Reeds: cattails. The opening flower: a bud.
                Vector3 inWater = new Vector3(at.x, Mathf.Min(RiverCourse.WaterY - 0.2f, RiverCourse.GroundHeight(at.x, at.z)), at.z);     // standing on the bed: the water is clear
                switch (i % 6)
                {
                    case 0: LotusOnStem(root, "plant_lotus_flower", inWater, i * 47f, 0.75f); break;
                    case 1: LotusOnStem(root, "plant_lotus_seed_head", inWater, i * 39f, 0.8f); break;   // the seeds in a seed head
                    case 2:
                        var fish = Prop(root, "prop_fish", new Vector3(at.x, RiverCourse.WaterY, at.z), i * 60f, 1f);
                        if (fish != null) fish.AddComponent<FishLeap>();
                        break;
                    case 3: Prop(root, Rock(i), inWater + Vector3.down * 0.1f, i * 33f, 0.7f); break;
                    case 4:
                        Prop(root, "plant_cattail", inWater + new Vector3(0.25f, 0f, 0.2f), i * 21f, 0.95f);
                        Prop(root, "plant_cattail_b", inWater + new Vector3(-0.3f, 0f, -0.15f), i * 77f, 0.85f);
                        break;
                    case 5: LotusOnStem(root, "plant_lotus_bud", inWater, i * 51f, 0.8f); break;
                }
            }
            for (int i = 0; i < 6; i++)
            {
                float z = 1010f + i * 50f;
                // on the ride: out in the water, close enough to the boat's line to be caught in passing
                float off = Mathf.Min(6f, RiverCourse.HalfWidth(z) - 1.5f);
                Vector3 at = RiverCourse.Center(z) + new Vector3((i % 2 == 0 ? -1 : 1) * off, 0.65f, 0f);
                var s = GB.Source(root, names[(i + 2) % 6], at, kinds[(i + 2) % 6], new Color(1f, 0.8f, 0.6f), 2f, 0.4f, 0.5f, Synth_Hz(69 + i));
                s.special = CalSpecial.Join;
                ch.sources.Add(s);
            }
            ch.wind = GB.Source(root, "Wind", new Vector3(RiverCourse.CenterX(1330f), 6f, 1330f), SoundKind.Wind, FireflySwarm.White, 1.5f, 0.15f, 0.4f, 262f);
            ch.wind.available = false; ch.wind.special = CalSpecial.Wind; ch.wind.radius = 4f;

            var lifeGo = new GameObject("RiverLife");
            lifeGo.transform.SetParent(root, false);
            ch.life = lifeGo.AddComponent<RiverLife>();

            // the banks (keyframe 3 notes: the bare grass slope was too empty, and nothing framed the picture):
            // cattails in clumps at the water's edge, taller than him, and boulders set back among the leaves
            var banks = GB.Group("BankCattails", root);
            var bankRocks = GB.Group("BankRocks", root);
            var reedSway = banks.gameObject.AddComponent<WindSway>();
            reedSway.lean = 6f; reedSway.tremble = 4f;
            var brnd = new System.Random(3);
            System.Func<float, float, float> BR = (a, b) => a + (float)brnd.NextDouble() * (b - a);
            for (float z = 486f; z < 1662f; z += BR(4f, 9f))
            {
                // thick under the lotus roof, thinning out on the open river, thick again at the river mouth
                float density = Mathf.Max(RiverCourse.Canopy(z), Mathf.InverseLerp(1560f, 1640f, z));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (BR(0f, 1f) > 0.35f + 0.6f * density) continue;
                    int clump = brnd.Next(1, 4);
                    for (int c = 0; c < clump; c++)
                    {
                        Vector3 p = RiverCourse.Edge(z + BR(-1.2f, 1.2f), side, BR(-1.1f, 0.25f));
                        p.y = Mathf.Max(RiverCourse.GroundHeight(p.x, p.z), RiverCourse.WaterY - 0.3f) - 0.05f;
                        Prop(banks, brnd.Next(2) == 0 ? "plant_cattail" : "plant_cattail_b", p, BR(0f, 360f), BR(0.8f, 1.35f));
                    }
                    if (BR(0f, 1f) < 0.3f)
                    {
                        Vector3 p = RiverCourse.Edge(z + BR(-2f, 2f), side, BR(-5f, -1.2f));
                        p.y = RiverCourse.GroundHeight(p.x, p.z) - 0.08f;
                        Prop(bankRocks, Rock(brnd.Next(3)), p, BR(0f, 360f), BR(0.5f, 1.8f));
                    }
                }
            }

            // story gates: from the dock the only way on is the boat (J01: he never leaves it)
            float gateHalf = RiverCourse.HalfWidth(474f) + 1.6f;
            GB.Ridge(root, "StoryGate_BankW", new Vector2(-gateHalf, 474), new Vector2(-80, 474), 5, 6, GB.Vine, true, 1.2f);
            GB.Ridge(root, "StoryGate_BankE", new Vector2(gateHalf, 474), new Vector2(80, 474), 5, 6, GB.Vine, true, 1.2f);
            GB.Ridge(root, "StoryGate_Water", new Vector2(-gateHalf, 482), new Vector2(gateHalf, 482), 4, 30, GB.Water, false, 1f);
            // the valley's walls
            // The garden (Roma, 2026-11-11: the last stretch should feel like finding your way into a back garden,
            // not a canal to the tower). Past the lotus roof the stream winds on between cypresses: single trees
            // near the water, and further back rows of them, tall and close, that hide the valley's walls and let
            // the tower show only over their tops and down the reaches that point at it.
            var garden = GB.Group("GardenTrees", root);
            var grnd = new System.Random(19);
            System.Func<float, float, float> GR = (a, b) => a + (float)grnd.NextDouble() * (b - a);
            for (float z = RiverCourse.RowEndZ + 30f; z < 1660f; z += GR(3.5f, 7f))
            {
                float there = 1f - RiverCourse.Canopy(z);              // they come in as the roof goes
                for (int side = -1; side <= 1; side += 2)
                {
                    if (GR(0f, 1f) < there * 0.55f)
                    {
                        // near the water, one here, three there
                        int n = grnd.Next(1, 4);
                        Vector3 c = RiverCourse.Edge(z, side, -GR(3f, 11f));
                        for (int k = 0; k < n; k++)
                        {
                            Vector3 p = c + new Vector3(GR(-1.6f, 1.6f), 0f, GR(-1.6f, 1.6f));
                            p.y = RiverCourse.GroundHeight(p.x, p.z) - 0.1f;
                            Prop(garden, grnd.Next(2) == 0 ? "plant_cypress" : "plant_cypress_b", p, GR(0f, 360f), GR(0.55f, 1.15f));
                        }
                    }
                    if (GR(0f, 1f) < there)
                    {
                        // the far rows: the garden's wall
                        Vector3 p = RiverCourse.Edge(z, side, -GR(16f, 30f));
                        p.y = RiverCourse.GroundHeight(p.x, p.z) - 0.1f;
                        Prop(garden, grnd.Next(2) == 0 ? "plant_cypress" : "plant_cypress_b", p, GR(0f, 360f), GR(1.3f, 2.1f));
                    }
                }
            }
            var bank = new Color(0.20f, 0.38f, 0.22f);
            GB.Ridge(root, "edgeW", new Vector2(-80, 468), new Vector2(-80, 1672), 4, 16, bank);
            GB.Ridge(root, "edgeE", new Vector2(80, 468), new Vector2(80, 1672), 4, 16, bank);
            GB.Ridge(root, "edgeSW", new Vector2(-80, 468), new Vector2(-70, 468), 4, 14, bank);
            GB.Ridge(root, "edgeSE", new Vector2(70, 468), new Vector2(80, 468), 4, 14, bank);
            GB.PreviewCamera(new Vector3(0, 12f, 490f), new Vector3(0, 8f, 700f));
            GB.Save(scene, "30_River");
        }

        static float Synth_Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69f) / 12f);

        // ------------------------------------------------------------------ 40 Concert hall + tower

        static Vector3 HallC => World.HallCenter;

        public static float DiscHeight(float x, float z)
        {
            float r = Vector2.Distance(new Vector2(x, z), new Vector2(HallC.x, HallC.z));
            if (r >= 40f) return 5f;
            if (r <= 8f) return -10f;
            return -10f + 15f * (r - 8f) / 32f;
        }

        [MenuItem("Lulu/Build/40 Hall and Tower")]
        public static void BuildHallTower()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = GB.Group("HallTower");
            // pure white, almost no brush: a quiet area (STYLE §1). The shallow water on it carries the glints.
            GB.Glint(GB.Ground(root, "disc_ground", DiscHeight, -180, 180, 1670, 2160, 2f, new Color(0.95f, 0.95f, 0.94f)), 0.5f, 26f, 0.025f);
            // The bowl's hundred low concentric steps (env_hall_steps): only to look at, lying on the slope he walks
            // on. Without the asset, the old ring lines so the concentric steps read at all.
            // lifted a few centimetres so the coarse ground mesh underneath never shows through a tread
            bool hasSteps = Prop(root, "env_hall_steps", new Vector3(HallC.x, World.HallFloorY + 0.06f, HallC.z), 0f, 1f) != null;
            for (int k = 1; k < 8 && !hasSteps; k++)
            {
                float rr = 8f + k * 4.2f;
                var ring = GB.Prim(PrimitiveType.Cylinder, root, "ringLine", new Vector3(HallC.x, DiscHeight(rr, HallC.z) + 0.02f, HallC.z), new Vector3(rr * 2f, 0.01f, rr * 2f), new Color(0.85f, 0.85f, 0.85f), null, false);
                ring.GetComponent<Renderer>().sharedMaterial = GB.M(new Color(0.88f, 0.88f, 0.87f), 0.3f);
            }
            // the disc is a sheet of shallow water (DECISIONS, LULU-tower.jpg): four panes round the hall's square,
            // a hand's breadth deep, nothing to walk into. The real surface is a shader in M3.
            // a film of water over white stone: almost clear underfoot, the sky's blue further off, broad slow
            // patches of ripple so the disc is not one flat white (keyframe 4 notes)
            var shallow = Shader.Find("Lulu/Water") != null
                ? WaterMat("disc", new Color(0.82f, 0.91f, 0.96f, 0.28f), new Color(0.66f, 0.82f, 0.94f, 0.46f), 0.10f, 0.4f, 0.3f, 0.5f)
                : GB.M(new Color(0.78f, 0.9f, 0.95f, 0.35f), 0.95f, null, true);
            // a film a hand deep over white stone: a faint net of light at most (at the river's strength the whole
            // plaza was scribbled over with white lines, run river5)
            if (shallow.HasProperty("_Caustics")) { shallow.SetFloat("_Caustics", 0.12f); EditorUtility.SetDirty(shallow); }
            float hx = World.HallRadius + 1f, wy = World.DiscY + 0.04f, az = World.TowerAxis.z;
            GB.Prim(PrimitiveType.Cube, root, "ShallowS", new Vector3(0, wy, (1670f + az - hx) * 0.5f), new Vector3(360f, 0.03f, az - hx - 1670f), Color.white, null, false, shallow);
            GB.Prim(PrimitiveType.Cube, root, "ShallowN", new Vector3(0, wy, (2160f + az + hx) * 0.5f), new Vector3(360f, 0.03f, 2160f - az - hx), Color.white, null, false, shallow);
            GB.Prim(PrimitiveType.Cube, root, "ShallowW", new Vector3(-(180f + hx) * 0.5f, wy, az), new Vector3(180f - hx, 0.03f, hx * 2f), Color.white, null, false, shallow);
            GB.Prim(PrimitiveType.Cube, root, "ShallowE", new Vector3((180f + hx) * 0.5f, wy, az), new Vector3(180f - hx, 0.03f, hx * 2f), Color.white, null, false, shallow);
            // pools of standing water that hold the sky: long, irregular, pale blue on the white stone
            // (LULU-tower.jpg; keyframe 4 notes: the ground was one burnt-out white with nothing on it)
            var pools = GB.Group("Pools", root);
            var prnd = new System.Random(14);
            System.Func<float, float, float> PR = (a, b) => a + (float)prnd.NextDouble() * (b - a);
            for (int i = 0; i < 70; i++)
            {
                float px = PR(-150f, 150f), pz = PR(1678f, 2100f);
                if (Vector2.Distance(new Vector2(px, pz), new Vector2(HallC.x, HallC.z)) < World.HallRadius + 6f) continue;   // not over the bowl
                var pool = Prop(pools, i % 2 == 0 ? "env_puddle" : "env_puddle_b", new Vector3(px, World.DiscY + 0.06f, pz), PR(-25f, 25f), 1f);
                if (pool == null) break;
                pool.transform.localScale = new Vector3(PR(0.8f, 3.2f), 1f, PR(0.5f, 1.6f));       // long across the view from the river
                foreach (var r in pool.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // The river mouth is a lotus pond (LULU-tower.jpg): leaves on short stems, flowers, buds and cattails
            // on both sides of the boat's line, thickest at the shore, with a few tall ones right where the arrival
            // camera stands so they frame the first sight of the disc. Nothing within 5 m of the middle.
            var pond = GB.Group("RiverMouthPond", root);
            var pondSway = pond.gameObject.AddComponent<WindSway>();
            pondSway.lean = 4f; pondSway.tremble = 3f;
            var ornd = new System.Random(21);
            System.Func<float, float, float> OR = (a, b) => a + (float)ornd.NextDouble() * (b - a);
            string[] leafIds = { "plant_lotus_leaf", "plant_lotus_leaf_b", "plant_lotus_leaf_c" };
            for (int i = 0; i < 150; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float ox = side * (5f + Mathf.Pow(OR(0f, 1f), 1.6f) * 44f), oz = OR(1650f, 1692f);
                if (oz > 1676f && Mathf.Abs(ox) < 9f + (oz - 1676f) * 1.2f) continue;       // the pond opens out onto the stone
                Vector3 foot = new Vector3(ox, RiverCourse.WaterY - 0.05f, oz);
                int kind = i % 10;
                if (kind < 6) Prop(pond, leafIds[i % 3], foot, OR(0f, 360f), OR(0.14f, 0.5f));          // 0.7–2.5 m: knee high to over his head
                else if (kind < 8) LotusOnStem(pond, i % 4 == 0 ? "plant_lotus_bud" : "plant_lotus_flower", foot, OR(0f, 360f), OR(0.45f, 0.9f));
                else Prop(pond, i % 3 == 0 ? "plant_cattail_b" : "plant_cattail", foot, OR(0f, 360f), OR(0.8f, 1.3f));
            }
            // the frame of the arrival shot (Chapter4Hall: the camera stands at landing + (2.5, 3.3, -15))
            Prop(pond, "plant_lotus_leaf", new Vector3(-4.6f, RiverCourse.WaterY - 0.05f, 1663.5f), 40f, 0.66f);
            Prop(pond, "plant_lotus_leaf_c", new Vector3(8.2f, RiverCourse.WaterY - 0.05f, 1664.5f), 200f, 0.72f);
            Prop(pond, "plant_cattail", new Vector3(6.4f, RiverCourse.WaterY - 0.05f, 1662.2f), 0f, 1.25f);
            Prop(pond, "plant_cattail_b", new Vector3(-6.2f, RiverCourse.WaterY - 0.05f, 1662.8f), 90f, 1.2f);
            LotusOnStem(pond, "plant_lotus_flower", new Vector3(-3.9f, RiverCourse.WaterY - 0.05f, 1665.5f), 130f, 0.8f);

            // where the river spills onto the disc: the last lotus pads and a little green
            var padMat = GB.M(new Color(0.5f, 0.7f, 0.34f), 0.2f);
            var mouth = new System.Random(6);
            for (int i = 0; i < 26; i++)
            {
                float px = ((float)mouth.NextDouble() * 2f - 1f) * 34f, pz = 1672f + (float)mouth.NextDouble() * (float)mouth.NextDouble() * 34f;
                float pr = 0.5f + (float)mouth.NextDouble() * 1.1f;
                GB.Prim(PrimitiveType.Cylinder, root, "lotusPad", new Vector3(px, wy + 0.03f, pz), new Vector3(pr * 2f, 0.01f, pr * 2f), Color.white, null, false, padMat);
            }
            // the high wall that cuts off the river valley: hidden below, raised by chapter 4 once he is down in the hall
            var wall = GB.Box(root, "WallBehind", new Vector3(0, -26f, 1667f), new Vector3(240f, 50f, 2f), GB.White);

            var c4 = new GameObject("Chapter4").AddComponent<Chapter4Hall>();
            c4.landing = new Vector3(0, 5.1f, 1675f);
            c4.wall = wall.transform;
            c4.hallCenter = HallC;
            c4.hallZone = GB.Zone(root, "hall", new Vector3(0, -2f, 1830f), new Vector3(70, 20, 70));

            var robotsGo = new GameObject("Robots");
            robotsGo.transform.SetParent(root, false);
            var robots = robotsGo.AddComponent<RobotRings>();
            robots.center = HallC; robots.floorY = -10f; robots.stepRise = 15f * 4.2f / 32f;
            c4.robots = robots;
            var tracksGo = new GameObject("LightTracks");
            tracksGo.transform.SetParent(root, false);
            var tracks = tracksGo.AddComponent<HallTracks>();
            tracks.center = HallC + Vector3.up * 1f;
            c4.tracks = tracks;

            // the spiral stair, ~100 steps of 0.3 m, up the inside of the colonnade from the far side of the hall:
            // the hall's light is below him the whole way (narrative, chapter 5 space)
            var stairGo = new GameObject("Stair");
            stairGo.transform.SetParent(root, false);
            var stair = stairGo.AddComponent<StairClimb>();
            stair.axis = World.TowerAxis; stair.baseY = World.DiscY; stair.radius = World.StairRadius; stair.rise = 0.3f;
            stair.degPerStep = 0.75f / World.StairRadius * Mathf.Rad2Deg;      // each tread 0.75 m deep
            stair.startAngle = World.StairStartAngle; stair.steps = 100;
            for (int i = 0; i <= 100; i++)
            {
                Vector3 p = stair.StepPos(i);
                GB.Box(stairGo.transform, "step" + i, p + Vector3.down * 0.15f, new Vector3(1.8f, 0.3f, 0.75f), new Color(0.93f, 0.93f, 0.92f), stair.StepRot(i));
                // the stair's supporting wall underneath, every few steps
                if (i % 3 == 0 && p.y > 5.6f) GB.Box(stairGo.transform, "support", new Vector3(p.x, (p.y + 5f) * 0.5f - 0.3f, p.z), new Vector3(0.6f, p.y - 5f, 0.6f), new Color(0.9f, 0.9f, 0.9f), stair.StepRot(i), false);
            }
            var entrance = new GameObject("StairEntrance").transform; entrance.SetParent(root, false); entrance.position = stair.StepPos(0);
            c4.stairEntrance = entrance; c4.stair = stair;
            c4.firstStep = GB.Zone(root, "first_step", stair.StepPos(1) + Vector3.up * 0.6f, new Vector3(2.4f, 2f, 1.4f));

            var c5 = new GameObject("Chapter5").AddComponent<Chapter5Tower>();
            c5.stair = stair; c5.tracks = tracks; c5.robots = robots; c5.hallCenter = HallC;
            var rip = new GameObject("SilenceRipples").AddComponent<SilenceRipples>();
            rip.transform.SetParent(root, false);
            rip.topY = World.ColumnTop - 1f; rip.radius = World.ColumnRing + 4f;     // rings as wide as the colonnade, pressing down from the dome
            c5.ripples = rip;
            c5.summitSource = GB.Source(root, "Summit", World.Summit + new Vector3(0, 0.5f, 1f), SoundKind.None, Color.white, 2f, 0f, 0.5f, 220f);
            c5.summitSource.available = false; c5.summitSource.special = CalSpecial.Summit;

            var ep = new GameObject("Epilogue").AddComponent<EpilogueScript>();
            ep.robots = robots;
            c5.epilogue = ep;

            // a layer of cloud the lift breaks through
            // Each cloud is a heap of five or six flattened lumps, white on top and shaded underneath by the toon
            // shader like everything else. They were single translucent discs, which from the wasteland read as a
            // stack of plates on the tower (flow sheet c6).
            var cloudMat = GB.M(new Color(0.98f, 0.98f, 0.99f), 0.1f);
            var rnd = new System.Random(2);
            var clouds = GB.Group("CloudLayer", root);
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f; float r = 40f + (float)rnd.NextDouble() * 120f;
                Vector3 heart = new Vector3(Mathf.Cos(a) * r, 200f + (float)rnd.NextDouble() * 15f, TowerZ + Mathf.Sin(a) * r);
                float w = 60f + (float)rnd.NextDouble() * 40f, d = 40f + (float)rnd.NextDouble() * 30f;
                int lumps = 5 + rnd.Next(2);
                for (int k = 0; k < lumps; k++)
                {
                    float u = lumps == 1 ? 0.5f : k / (float)(lumps - 1);
                    float big = Mathf.Sin(u * Mathf.PI) * 0.6f + 0.4f;                    // the middle lumps stand highest
                    Vector3 at = heart + new Vector3((u - 0.5f) * w * 0.8f, big * 5f, ((float)rnd.NextDouble() - 0.5f) * d * 0.5f);
                    var lump = GB.Prim(PrimitiveType.Sphere, clouds, "cloud", at, new Vector3(w * 0.42f * big, 10f + 12f * big, d * 0.6f * big), Color.white, null, false, cloudMat);
                    lump.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            // the edge of the disc
            var discEdge = GB.Group("WorldEdge", root);
            var white = new Color(0.9f, 0.9f, 0.89f);
            GB.Ridge(discEdge, "edgeW", new Vector2(-179, 1670), new Vector2(-179, 2159), 4, 16, white);
            GB.Ridge(discEdge, "edgeE", new Vector2(179, 1670), new Vector2(179, 2159), 4, 16, white);
            GB.Ridge(discEdge, "edgeN", new Vector2(-179, 2159), new Vector2(179, 2159), 4, 16, white);
            GB.Ridge(discEdge, "edgeSW", new Vector2(-179, 1671), new Vector2(-80, 1671), 4, 16, white);
            GB.Ridge(discEdge, "edgeSE", new Vector2(80, 1671), new Vector2(179, 1671), 4, 16, white);
            GB.PreviewCamera(new Vector3(0, 30f, 1700f), HallC + Vector3.up * 8f);
            GB.Save(scene, "40_HallTower");
        }
    }
}
