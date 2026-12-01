using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Lulu.EditorTools
{
    /// <summary>
    /// Builds the greybox scenes from code so they can be regenerated. Once Eva starts dressing a scene
    /// by hand, stop rebuilding that one (each scene has its own menu item).
    /// Batch: -executeMethod Lulu.EditorTools.SceneBuilder.BuildAll
    /// </summary>
    public static partial class SceneBuilder
    {
        // where the tower stands and how big it is: World.cs (shared with the game's scripts)
        public static float TowerZ => World.TowerAxis.z;
        public const float TowerHeight = World.TowerHeight;

        [MenuItem("Lulu/Build/All Scenes")]
        public static void BuildAll()
        {
            ProjectSetup.Run();
            GB.Dirs();
            AssetTool.Sync();          // prefabs for every generated model, before the scenes that place them
            BuildLab();
            BuildBoot();
            BuildWasteland();
            BuildLibrary();
            BuildRiver();
            // (2026-11-25: the hall and the tower are out of the flow; BuildHallTower stays, run it from its menu item)
            SetBuildList();
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] all scenes built");
        }

        /// <summary>Only 30_River (and the build list), for when only the river's builder changed: BuildAll also rebuilds
        /// chapter 1 and runs AssetTool.Sync. Batch: -executeMethod Lulu.EditorTools.SceneBuilder.BuildRiverOnly</summary>
        public static void BuildRiverOnly()
        {
            GB.Dirs();
            BuildRiver();
            SetBuildList();
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] river built");
        }

        public static void SetBuildList()
        {
            var names = BuildTools.GameScenes.Concat(new[] { "90_CalibrationLab" }).ToArray();
            EditorBuildSettings.scenes = names
                .Select(n => "Assets/Lulu/Scenes/" + n + ".unity")
                .Where(p => System.IO.File.Exists(p))
                .Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
        }

        // ------------------------------------------------------------------ core rig

        public class Core { public Game game; public LuluController lulu; public LuluCamera cam; public FireflySwarm swarm; public Transform tower; }

        public static Core BuildCore(Vector3 luluPos, float yaw, bool withTower = true)
        {
            var core = new Core();
            var gameGo = new GameObject("Game");
            var game = gameGo.AddComponent<Game>();
            gameGo.AddComponent<LuluInputDriver>();
            game.streamer = gameGo.AddComponent<SpaceStreamer>();
            gameGo.AddComponent<LuluAudio>();
            var postfx = gameGo.AddComponent<PostFX>();
            var ui = gameGo.AddComponent<GameUI>();
            game.timeOfDay = gameGo.AddComponent<TimeOfDay>();

            // sun
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1f;
            sunGo.transform.rotation = Quaternion.Euler(30, 30, 0);
            game.timeOfDay.sun = sun;
            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Lulu/Resources/Materials/Sky.mat");

            // audio
            var musicGo = new GameObject("Music");
            musicGo.transform.SetParent(gameGo.transform, false);
            musicGo.AddComponent<AudioSource>();
            var engine = musicGo.AddComponent<SynthEngine>();
            game.music = musicGo.AddComponent<MusicDirector>();
            game.music.engine = engine;
            var harmGo = new GameObject("QueueHarmony");
            harmGo.transform.SetParent(gameGo.transform, false);
            harmGo.AddComponent<AudioSource>();
            game.harmony = harmGo.AddComponent<QueueHarmony>();
            var voiceGo = new GameObject("PalmVoice");
            voiceGo.transform.SetParent(gameGo.transform, false);
            voiceGo.AddComponent<AudioSource>();
            var voice = voiceGo.AddComponent<ToneVoice>();

            // Lulu
            var luluGo = new GameObject("Lulu");
            luluGo.transform.SetPositionAndRotation(luluPos, Quaternion.Euler(0, yaw, 0));
            luluGo.AddComponent<CharacterController>();
            var body = luluGo.AddComponent<LuluBody>();
            var lulu = luluGo.AddComponent<LuluController>();
            lulu.body = body;
            luluGo.AddComponent<LuluFootsteps>().lulu = lulu;
            game.lulu = lulu;

            // camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 6000f; cam.fieldOfView = 55f;
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var lc = camGo.AddComponent<LuluCamera>();
            lc.target = luluGo.transform;
            lc.yaw = yaw;
            camGo.transform.position = luluPos + Quaternion.Euler(0, yaw, 0) * new Vector3(0.4f, 1.5f, -2.4f);
            game.cam = lc;

            // fireflies
            var swarmGo = new GameObject("Fireflies");
            var swarm = swarmGo.AddComponent<FireflySwarm>();
            swarm.lulu = luluGo.transform;
            swarm.harmony = game.harmony;
            game.swarm = swarm;
            ui.swarm = swarm;

            // calibration
            var calGo = new GameObject("Calibration");
            calGo.transform.SetParent(gameGo.transform, false);
            var cal = calGo.AddComponent<CalibrationManager>();
            var draw = new GameObject("PalmDraw").AddComponent<PalmDraw>();
            draw.transform.SetParent(calGo.transform, false);
            cal.lulu = lulu; cal.cam = lc; cal.voice = voice; cal.draw = draw; cal.swarm = swarm;
            game.calibration = cal;

            if (withTower) core.tower = BuildTower(game);

            core.game = game; core.lulu = lulu; core.cam = lc; core.swarm = swarm;
            return core;
        }

        /// <summary>The one white tower, visible from every space (shared distant model, plan 02).</summary>
        public static Transform BuildTower(Game game)
        {
            // DECISIONS 2026-11-11 (LULU-tower.jpg): a ring of 16 tall, slender columns carries a white dome over the
            // concert hall; the tower rises from the dome. All the numbers are in World.cs.
            var root = GB.Group("WhiteTower");
            Vector3 axis = World.TowerAxis;
            root.position = axis;
            var white = GB.M(new Color(0.96f, 0.96f, 0.95f), 0.4f);
            // the colonnade
            float colH = World.ColumnTop - World.DiscY;
            for (int i = 0; i < World.ColumnCount; i++)
            {
                Vector3 p = World.OnRing(World.ColumnRing, World.ColumnAngle(i), World.DiscY + colH * 0.5f);
                GB.Prim(PrimitiveType.Cylinder, root, "Column" + i, p, new Vector3(World.ColumnRadius * 2f, colH * 0.5f, World.ColumnRadius * 2f), GB.White, null, true, white);
                // a plain capital and base, so the columns read as columns from far away
                GB.Prim(PrimitiveType.Cylinder, root, "Capital" + i, new Vector3(p.x, World.ColumnTop - 1f, p.z), new Vector3(World.ColumnRadius * 3f, 1f, World.ColumnRadius * 3f), GB.White, null, false, white);
                GB.Prim(PrimitiveType.Cylinder, root, "Base" + i, new Vector3(p.x, World.DiscY + 0.4f, p.z), new Vector3(World.ColumnRadius * 3f, 0.4f, World.ColumnRadius * 3f), GB.White, null, false, white);
            }
            // the dome: flat underneath (the hall's ceiling), swelling above into the foot of the tower
            float domeY = World.ColumnTop + World.DomeThickness * 0.5f;
            GB.Prim(PrimitiveType.Cylinder, root, "DomeSlab", new Vector3(axis.x, domeY, axis.z), new Vector3(World.DomeRadius * 2f, World.DomeThickness * 0.5f, World.DomeRadius * 2f), GB.White, null, false, white);
            // (a stack of narrowing discs stands in for the curve until the Blender model; nothing may hang below the slab)
            const int rings = 5;
            for (int i = 1; i <= rings; i++)
            {
                float rr = Mathf.Lerp(World.DomeRadius, World.TowerRadius * 1.3f, Mathf.Sin(i / (float)rings * Mathf.PI * 0.5f));
                GB.Prim(PrimitiveType.Cylinder, root, "DomeRing" + i, new Vector3(axis.x, World.ColumnTop + World.DomeThickness + (i - 0.5f) * 4f, axis.z), new Vector3(rr * 2f, 2f, rr * 2f), GB.White, null, false, white);
            }
            // the shaft: stacked, slightly tapering cylinders from the dome to the summit
            int seg = 8;
            float baseY = World.ColumnTop + World.DomeThickness + rings * 4f;
            for (int i = 0; i < seg; i++)
            {
                float y0 = baseY + (World.TowerHeight - baseY) * i / seg;
                float h = (World.TowerHeight - baseY) / seg;
                float r = Mathf.Lerp(World.TowerRadius, World.TowerRadius * 0.55f, i / (float)seg);
                GB.Prim(PrimitiveType.Cylinder, root, "Body" + i, new Vector3(axis.x, y0 + h * 0.5f, axis.z), new Vector3(r * 2, h * 0.5f, r * 2), GB.White, null, i == seg - 1, white);
            }
            // summit platform and the oldest antenna
            float top = World.TowerHeight;
            GB.Prim(PrimitiveType.Cylinder, root, "Summit", new Vector3(axis.x, top + 0.25f, axis.z), new Vector3(World.TowerRadius * 1.3f, 0.25f, World.TowerRadius * 1.3f), GB.White, null, true, white);
            GB.Prim(PrimitiveType.Cylinder, root, "Antenna", new Vector3(axis.x, top + World.AntennaHeight * 0.5f, axis.z), new Vector3(0.5f, World.AntennaHeight * 0.5f, 0.5f), new Color(0.50f, 0.45f, 0.42f), null, true);     // old weathered metal; near-black filled a third of the summit shot (flow sheet c6)
            GB.Ball(root, "AntennaTip", World.AntennaTip, 0.6f, new Color(1f, 0.9f, 0.7f));
            // The asset env_tower (columns with base and capital, the dome as one curve, the banded shaft) is what is
            // seen, if it has been generated; the cylinders above then stay only as colliders. The antenna and
            // its tip are separate objects either way.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath("env_tower"));
            if (model != null)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                    if (r.name != "Antenna" && r.name != "AntennaTip") r.enabled = false;
                var tower = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
                tower.transform.SetPositionAndRotation(new Vector3(axis.x, 0f, axis.z), Quaternion.identity);
                // its own material: the same as every model's, but the air never takes all of it. From the
                // wasteland, 1.8 km away through thick gold haze, it was not there at all; the target picture's
                // mountain is a faint darker shape in the haze with a light at its top.
                var shared = AssetDatabase.LoadAssetAtPath<Material>("Assets/Lulu/Art/Materials/toon_model.mat");
                if (shared != null)
                {
                    const string towerMatPath = "Assets/Lulu/Art/Materials/toon_tower.mat";
                    var towerMat = AssetDatabase.LoadAssetAtPath<Material>(towerMatPath);
                    if (towerMat == null) { towerMat = new Material(shared); AssetDatabase.CreateAsset(towerMat, towerMatPath); }
                    towerMat.CopyPropertiesFromMaterial(shared);
                    towerMat.SetFloat("_AirMax", 0.86f);
                    EditorUtility.SetDirty(towerMat);
                    foreach (var r in tower.GetComponentsInChildren<Renderer>()) r.sharedMaterial = towerMat;
                }
            }
            // the light at its top: a thin beam straight up from the antenna, seen from everywhere
            LightShaft(root, World.AntennaTip, Vector3.up, 420f, 5f, new Color(1f, 0.97f, 0.86f, 0.55f));
            var summit = new GameObject("SummitPoint").transform;
            summit.SetParent(root, false);
            summit.position = World.Summit;
            if (game != null) { game.tower = root; game.towerSummit = summit; }
            return root;
        }

        // ------------------------------------------------------------------ lab

        [MenuItem("Lulu/Build/90 Calibration Lab")]
        public static void BuildLab()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var core = BuildCore(new Vector3(0, 0, -6), 0f);
            var world = GB.Group("LabWorld");
            GB.Ground(world, "lab_ground", (x, z) => 0f, -60, 60, -40, 80, 4f, GB.Dust);
            var lab = new GameObject("LabDirector").AddComponent<LabDirector>();

            // the five sounds of the prototype table, the same for every method (appendix A)
            var hum = GB.Source(world, "Underground Hum", new Vector3(-8, 0.05f, 4), SoundKind.Hum, FireflySwarm.White, 1.5f, 0.2f, 0.4f, 98f);
            GB.Box(world, "Crack", new Vector3(-8, 0.02f, 4), new Vector3(0.3f, 0.04f, 1.6f), GB.Dark, Quaternion.Euler(0, 25, 0), false);

            var tumbleGo = new GameObject("Tumbleweed");
            tumbleGo.transform.SetParent(world, false);
            tumbleGo.transform.position = new Vector3(-20, 0.35f, 20);
            var tv = GB.Ball(tumbleGo.transform, "Ball", tumbleGo.transform.position, 0.35f, new Color(0.6f, 0.5f, 0.35f));
            var tSrc = tumbleGo.AddComponent<SoundSource>();
            tSrc.displayName = "Tumbleweed"; tSrc.kind = SoundKind.Tumbleweed; tSrc.moving = true; tSrc.holdSeconds = 2f; tSrc.roughness = 0.35f; tSrc.waveLength = 0.45f; tSrc.toneHz = 147f; tSrc.startRadius = 2f; tSrc.slipRadius = 3f;
            var mover = tumbleGo.AddComponent<PathMover>();
            mover.points = new List<Vector3> { new Vector3(-20, 0, 20), new Vector3(20, 0, 30), new Vector3(30, 0, 55), new Vector3(-10, 0, 60), new Vector3(-25, 0, 40) };
            mover.speed = 3f; mover.loop = true; mover.roll = true; mover.visual = tv.transform; mover.source = null;
            lab.tumbleweed = mover; lab.tumbleStart = tumbleGo.transform.position;

            var table = GB.Box(world, "Table", new Vector3(0, 0.4f, 8), new Vector3(1.2f, 0.8f, 0.8f), GB.Wood);
            GB.Box(world, "Book", new Vector3(0, 0.83f, 8), new Vector3(0.5f, 0.06f, 0.35f), new Color(0.9f, 0.88f, 0.8f), null, false);
            var pages = GB.Source(world, "Pages", new Vector3(0, 0.9f, 8), SoundKind.Pages, Story.PagesColor, 3f, 0.45f, 0.6f, 330f);

            GB.Prim(PrimitiveType.Capsule, world, "OldRobotA", new Vector3(7.4f, 0.8f, 6), new Vector3(0.5f, 0.8f, 0.5f), GB.Robot);
            GB.Prim(PrimitiveType.Capsule, world, "OldRobotB", new Vector3(8.6f, 0.8f, 6), new Vector3(0.5f, 0.8f, 0.5f), GB.Robot);
            var talk = GB.Source(world, "Conversation", new Vector3(8, 1.1f, 6.6f), SoundKind.Conversation, Story.TalkColor, 3f, 0.5f, 0.7f, 175f);
            talk.overlap = true;

            var wind = GB.Source(world, "Wind", new Vector3(14, 1.2f, 2), SoundKind.Wind, FireflySwarm.White, 1.5f, 0.15f, 0.4f, 262f);
            wind.special = CalSpecial.Wind;

            // the special cases
            var imp = GB.Source(world, "Orange (impossible)", new Vector3(-14, 0.5f, -2), SoundKind.Orange, Story.Orange, 2f, 0.6f, 0.5f, 392f);
            imp.special = CalSpecial.Impossible;
            var join = GB.Source(world, "River petal (join)", new Vector3(-3, 0.6f, 18), SoundKind.RiverPetal, Story.Orange, 2f, 0.4f, 0.5f, 440f);
            join.special = CalSpecial.Join;
            var sum = GB.Source(world, "Summit (hold)", new Vector3(5, 0.8f, 18), SoundKind.None, Color.white, 2f, 0f, 0.5f, 220f);
            sum.special = CalSpecial.Summit;

            // camera test: a 3 m library-like corridor with 6 m shelves
            for (int i = 0; i < 6; i++)
            {
                GB.Box(world, "ShelfL" + i, new Vector3(-31.6f, 3f, 4 + i * 4), new Vector3(0.6f, 6f, 3.8f), GB.Shelf);
                GB.Box(world, "ShelfR" + i, new Vector3(-28.4f, 3f, 4 + i * 4), new Vector3(0.6f, 6f, 3.8f), GB.Shelf);
            }

            lab.stations = new List<SoundSource> { hum, tSrc, pages, talk, wind };
            lab.impossible = imp; lab.join = join; lab.wind = wind; lab.summit = sum;
            GB.Save(scene, "90_CalibrationLab");
        }
    }
}
