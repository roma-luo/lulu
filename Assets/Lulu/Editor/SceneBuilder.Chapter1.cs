using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// 10_Wasteland: chapter 1, the alpine meadow (草甸; Roma 2026-11-21; Docs/ALPINE_UNITY.md 接入第一章). The alpine
    /// world (BuildAlpineWorld, the same as 91_AlpineLab's, with the director in chapterMode and the flower road) plus
    /// chapter 1's things, placed along the route (AlpineRoute; Ch1Params: s = m along it, side = m to its right).
    /// No core rig: the core is 00_Boot's. The old sand, dunes, edge ridges, sand wind and green trail are gone from it
    /// (their code is still in the project).
    /// Batch: -executeMethod Lulu.EditorTools.SceneBuilder.BuildWasteland [-alpineSrc "abs dir"]
    /// </summary>
    public static partial class SceneBuilder
    {
        public const string FluffPrefabPath = "Assets/Lulu/Prefabs/prop/prop_fluffball.prefab";
        public const string FluffGenerated = "Assets/Art/Generated/prop/prop_fluffball_v1.fbx";
        const string FluffStandIn = "Assets/Art/Generated/prop/prop_tumbleweed_v1.fbx";

        [MenuItem("Lulu/Build/10 Wasteland")]
        public static void BuildWasteland()
        {
            if (!AlpineImport(false, out var p)) return;
            var tune = new Ch1Params();
            tune.Load(p);
            var route = AlpineRoute.FromParams(p);
            var fluffPrefab = FluffPrefab();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var w = BuildAlpineWorld(p, true);
            Physics.SyncTransforms();
            Vector3 At(float s, float side, float up = 0f)
            {
                var q = route.At(s, side);
                if (Physics.Raycast(q + Vector3.up * 150f, Vector3.down, out var hit, 400f, 1 << AlpineFloorLayer, QueryTriggerInteraction.Ignore)) q = hit.point;
                else Debug.LogWarning($"[Lulu] ch1: no floor under s {s:0.0} side {side:0.0}");
                return q + Vector3.up * up;
            }
            Quaternion Along(float s, float turn = 0f) => Quaternion.Euler(0f, route.YawAt(s) + turn, 0f);

            var root = GB.Group("Chapter1Things");
            var ch = new GameObject("Chapter1").AddComponent<Chapter1Wasteland>();
            ch.tune = tune;
            ch.director = w.director;
            ch.bloom = w.director.bloom;
            ch.start = p.V3("shots.cams.start.lulu.position", route.At(tune.startS, 0f));
            ch.startYaw = p.F("shots.cams.start.lulu.yaw", route.YawAt(tune.startS));

            // the opening's first look: the grass behind the start
            var shot = GB.Group("GrassShot", root);
            shot.position = At(tune.startS - tune.grassBack, 0f);
            ch.grassShot = shot;

            // the glowing crack: the underground hum (tutorial, ~5 s). No flowers round it, and the grass short.
            Vector3 humAt = At(tune.humS, tune.humSide);
            // (a thin seam of dark earth laid on the slope, almost flush: the 25 cm black slab of the old wasteland read
            // as a hole cut in the meadow, run alpine_ch1_1)
            Vector3 humN = Physics.Raycast(humAt + Vector3.up * 5f, Vector3.down, out var hn, 10f, 1 << AlpineFloorLayer) ? hn.normal : Vector3.up;
            var crackRot = Quaternion.FromToRotation(Vector3.up, humN) * Along(tune.humS, 20f);
            GB.Box(root, "Crack", humAt - humN * 0.012f, new Vector3(0.09f, 0.03f, 1.3f), new Color(0.16f, 0.13f, 0.10f), crackRot, false);
            ch.hum = GB.Source(root, "Underground Hum", humAt + Vector3.up * 0.05f, SoundKind.Hum, FireflySwarm.White, 1.5f, 0.15f, 0.4f, 98f);

            // the orange appears in the grass ~5 m to the right
            var spot = GB.Group("OrangeSpot", root); spot.position = At(tune.orangeS, tune.orangeSide, 0.15f);
            ch.orangeSpot = spot;
            ch.orangeSource = GB.Source(root, "—", spot.position + Vector3.up * 0.3f, SoundKind.Orange, Story.Orange, 2f, 0.7f, 0.5f, 392f);
            ch.orangeSource.special = CalSpecial.Impossible; ch.orangeSource.available = false;

            // the fluff ball (moving, ~8 s, needs a jog): the moving root (path, sound) and the prefab that hops and rolls
            var fb = new GameObject("FluffBall");
            fb.transform.SetParent(root, false);
            fb.transform.position = At(tune.humS + 10f, -10f, 0.35f);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fluffPrefab, fb.transform);
            inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
            var bounce = inst.GetComponentInChildren<FluffBall>();
            var ball = bounce != null ? bounce.transform.Find("Ball") : inst.transform;
            var tsrc = fb.AddComponent<SoundSource>();
            tsrc.displayName = "Fluff Ball"; tsrc.kind = SoundKind.Tumbleweed; tsrc.moving = true; tsrc.holdSeconds = 2f; tsrc.roughness = 0.35f; tsrc.waveLength = 0.45f; tsrc.toneHz = 147f; tsrc.startRadius = 2f; tsrc.slipRadius = 3f; tsrc.available = false;
            var mover = fb.AddComponent<PathMover>();
            mover.speed = 3f; mover.roll = true; mover.rollRadius = 0.35f; mover.visual = ball; mover.running = false; mover.loop = false;
            ch.tumbleweed = tsrc; ch.tumbleMover = mover; ch.fluff = bounce;

            // the optional gully on the left: a seed pod on a shrub, a sun-warmed cracking stone. Where the meadow allows
            // it: grass can grow there (masks A) and it is gentle; else the nearest such place on the left.
            FindGully(route, tune, p, out float gs, out float gside, out string how);
            Debug.Log($"[Lulu] ch1 gully at s {gs:0.0}, side {gside:0.0} ({how})");
            float dS = gs - tune.gullyS, dSide = gside - tune.gullySide;
            tune.gullyS = gs; tune.gullySide = gside;
            tune.shrubS += dS; tune.shrubSide += dSide; tune.stoneS += dS; tune.stoneSide += dSide;
            var shrub = GB.Group("Shrub", root); shrub.position = At(tune.shrubS, tune.shrubSide);
            ch.seedPod = GB.Source(shrub, "Seed Pods", shrub.position + Vector3.up * 0.8f, SoundKind.SeedPod, FireflySwarm.White, 2f, 0.3f, 0.4f, 330f);
            ch.seedPod.optional = true;
            ch.crackStone = GB.Source(root, "Cracking Stone", At(tune.stoneS, tune.stoneSide, 0.65f), SoundKind.CrackStone, FireflySwarm.White, 2f, 0.3f, 0.4f, 523f);
            // the stone itself, to be seen from the way: the meadow's boulder, about 1.2 m, its broad side to the route
            var stonePrefab = CrackStonePrefab(w.flora.set);
            if (stonePrefab != null)
            {
                var si = (GameObject)PrefabUtility.InstantiatePrefab(stonePrefab, root);
                si.transform.SetPositionAndRotation(At(tune.stoneS, tune.stoneSide) - Vector3.up * 0.15f, Along(tune.stoneS, 90f));
            }
            ch.crackStone.optional = true;
            Vector3 gc = At(gs, gside);
            ch.gully = GB.Zone(root, "gully", gc + Vector3.up * tune.gullyHeight * 0.3f, new Vector3(tune.gullyWidth, tune.gullyHeight, tune.gullyLength));
            ch.gully.transform.rotation = Along(gs);

            // the crest: the title, across the whole width of the meadow
            float crestW = route.HalfWidthAt(tune.crestS) * 2f + 80f;
            ch.crest = GB.Zone(root, "crest", At(tune.crestS, 0f), new Vector3(crestW, 160f, 6f));
            ch.crest.transform.rotation = Along(tune.crestS);

            // the big flower at the cliff tip (the end: he drifts down under it). The route ends on the tip's mound; the
            // drop is a few metres on: it stands parasolBefore short of the drop, on the route's line
            float edgeS = route.Length, prevY = At(route.Length, 0f).y;
            for (float s = route.Length + 0.5f; s < route.Length + tune.edgeSearch; s += 0.5f)
            {
                var q = route.PointAt(s);
                if (!Physics.Raycast(q + Vector3.up * 150f, Vector3.down, out var eh, 400f, 1 << AlpineFloorLayer) || eh.point.y < prevY - 1.5f) break;
                prevY = eh.point.y; edgeS = s;
            }
            var parasolPrefab = ParasolPrefab(w.flora.set, tune);
            Vector3 parasolAt = route.At(edgeS - tune.parasolBefore, 0f);
            if (Physics.Raycast(parasolAt + Vector3.up * 150f, Vector3.down, out var ph, 400f, 1 << AlpineFloorLayer)) parasolAt = ph.point;
            if (parasolPrefab != null)
            {
                var pi = (GameObject)PrefabUtility.InstantiatePrefab(parasolPrefab, root);
                pi.transform.SetPositionAndRotation(parasolAt - Vector3.up * 0.03f, Along(edgeS));
                ch.parasol = pi.transform;
            }
            Debug.Log($"[Lulu] ch1: the edge at s {edgeS:0.0} (route {route.Length:0.0}); the big flower at s {edgeS - tune.parasolBefore:0.0} {parasolAt}");

            // where the meadow is thinner (AlpineFlora clearings)
            var fl = w.flora;
            fl.clearings.Clear();
            fl.clearings.Add(new AlpineFlora.Clearing { xz = new Vector2(parasolAt.x, parasolAt.z), radius = tune.parasolClearR, soft = 0.3f, flowerKeep = 0f, grassKeep = 1f, grassScale = 1f });
            fl.clearings.Add(new AlpineFlora.Clearing { xz = new Vector2(humAt.x, humAt.z), radius = tune.humClearR, soft = 0.4f, flowerKeep = 0f, grassKeep = 0.75f, grassScale = tune.humClearGrass });
            fl.clearings.Add(new AlpineFlora.Clearing { xz = new Vector2(gc.x, gc.z), radius = tune.gullyLength * 0.5f, soft = 0.5f, flowerKeep = tune.gullyFlowerKeep, grassKeep = 1f, grassScale = 1f });

            // what the director hides when it lets go (behind the clouds, for chapter 2's library)
            w.director.world = new[] { w.statics.gameObject, w.collider.gameObject, root.gameObject };

            Vector3 st = ch.start;
            GB.PreviewCamera(p.V3("shots.cams.start.position", st + new Vector3(-1.8f, 1.15f, -6.8f)), st + route.TangentAt(tune.startS) * 40f + Vector3.up * 3f);
            GB.Save(scene, "10_Wasteland");
            AssetDatabase.SaveAssets();
            Debug.Log($"[Lulu] chapter 1 (alpine meadow) built: route {route.Length:0.0} m, start {st}, crest s {tune.crestS}, hum s {tune.humS}");
        }

        /// <summary>The gully: the planned place if grass grows there (masks A) and it is gentle, else the nearest such
        /// place on the left of the route (s 12 .. 90).</summary>
        static void FindGully(AlpineRoute route, Ch1Params t, AlpineParams p, out float bestS, out float bestSide, out string how)
        {
            var masks = AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineRes + "/floor_masks.png");
            var mb = new Vector4(p.F("masks_bounds.x_min", -198.047f), p.F("masks_bounds.x_max", 106f), p.F("masks_bounds.z_min", -420f), p.F("masks_bounds.z_max", 400f));
            bool Check(float s, float side, out float aMean, out float slopeMax)
            {
                aMean = 0f; slopeMax = 0f; int n = 0;
                var f = route.TangentAt(s); var r = route.RightAt(s);
                var c = route.At(s, side);
                for (int i = 0; i < 7; i++)
                    for (int j = 0; j < 5; j++)
                    {
                        Vector3 q = c + f * ((i / 6f - 0.5f) * t.gullyLength) + r * ((j / 4f - 0.5f) * t.gullyWidth);
                        if (!Physics.Raycast(q + Vector3.up * 150f, Vector3.down, out var hit, 400f, 1 << AlpineFloorLayer)) { aMean = 0f; return false; }
                        slopeMax = Mathf.Max(slopeMax, Vector3.Angle(hit.normal, Vector3.up));
                        float a = 1f;
                        if (masks != null && masks.isReadable)
                            a = masks.GetPixelBilinear((q.x - mb.x) / (mb.y - mb.x), (q.z - mb.z) / (mb.w - mb.z)).a;
                        aMean += a; n++;
                    }
                aMean /= Mathf.Max(n, 1);
                return aMean >= 0.6f && slopeMax <= 24f && Mathf.Abs(side) + t.gullyWidth * 0.5f < route.HalfWidthAt(s) - 2f;
            }
            if (Check(t.gullyS, t.gullySide, out float a0, out float sl0)) { bestS = t.gullyS; bestSide = t.gullySide; how = $"as planned: grass {a0:0.00}, steepest {sl0:0}°"; return; }
            bestS = t.gullyS; bestSide = t.gullySide; how = $"planned place unsuitable (grass {a0:0.00}, steepest {sl0:0}°) and nothing better found";
            float bd = float.MaxValue;
            // (ahead of the start only: at s 21 the cracking stone fell behind where he is born, 2026-11-21 review)
            for (float s = 25f; s <= 70f; s += 2.5f)
                for (float side = -12f; side >= -70f; side -= 3f)
                {
                    if (!Check(s, side, out float a, out float sl)) continue;
                    float d = (s - t.gullyS) * (s - t.gullyS) + (side - t.gullySide) * (side - t.gullySide);
                    if (d < bd) { bd = d; bestS = s; bestSide = side; how = $"MOVED: the planned place was unsuitable (grass {a0:0.00}, steepest {sl0:0}°); here grass {a:0.00}, steepest {sl:0}°"; }
                }
        }

        /// <summary>prop_alpine_crackstone: the sun-warmed cracking stone of the gully (an optional sound): the meadow's
        /// boulder (plants.fbx), about 1.2 m long, its own rock materials; pivot at its foot.</summary>
        static GameObject CrackStonePrefab(AlpineFloraSet set)
        {
            var pr = set != null ? set.Find("boulder") : null;
            if (pr == null || pr.mesh == null) { Debug.LogWarning("[Lulu] no boulder for the cracking stone"); return null; }
            GB.Dir("Assets/Lulu/Prefabs/prop");
            var root = new GameObject("prop_alpine_crackstone");
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            float k = 1.2f / Mathf.Max(pr.mesh.bounds.size.x, pr.mesh.bounds.size.z, 0.1f);
            model.transform.localScale = Vector3.one * k;
            model.AddComponent<MeshFilter>().sharedMesh = pr.mesh;
            model.AddComponent<MeshRenderer>().sharedMaterials = pr.materials;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Lulu/Prefabs/prop/prop_alpine_crackstone.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static readonly bool FuzzShells = false;     // the fluff ball's pushed-out fuzz shells (off since the third round)

        public const string ParasolPrefabPath = "Assets/Lulu/Prefabs/plant/plant_alpine_parasol.prefab";
        public const string ParasolMeshPath = "Assets/Art/Alpine/plant_alpine_parasol.asset";

        /// <summary>
        /// plant_alpine_parasol: the big flower at the cliff tip that he drifts down under (Roma 2026-11-21). For now the
        /// meadow's coral flower (plants.fbx, flower_coral) made big: its stem stretched to tune.parasolStem (and a
        /// little thicker), its head scaled to tune.parasolHead wide and turned to face up along the stem; baked into one
        /// mesh with the flower's three submeshes and its own materials (the petal / stem / calyx shaders: backlit,
        /// opening, in the wind), the pivot at the stem's foot. When the colleague's model comes, only the mesh changes
        /// (Model's MeshFilter / the mesh asset).
        /// </summary>
        static GameObject ParasolPrefab(AlpineFloraSet set, Ch1Params t)
        {
            var proto = set != null ? set.Find("flower_coral") : null;
            if (proto == null || proto.mesh == null) { Debug.LogError("[Lulu] no flower_coral for the big flower"); return null; }
            var src = proto.mesh;
            int stemSub = -1;
            for (int i = 0; i < proto.materials.Length; i++) if (proto.materials[i] != null && proto.materials[i].name.Contains("stem")) stemSub = i;
            if (stemSub < 0) stemSub = src.subMeshCount - 1;
            var v = src.vertices; var n = src.normals;
            bool[] isStem = new bool[v.Length];
            foreach (int idx in src.GetIndices(stemSub)) isStem[idx] = true;
            Vector3 hc = proto.headCenter;
            // the head's width, and the way it faces: its normals (turned to point away from the stem's foot) on average
            float hw = 0.01f; Vector3 face = Vector3.zero;
            Vector3 outward = hc.sqrMagnitude > 1e-6f ? hc.normalized : Vector3.up;
            for (int i = 0; i < v.Length; i++)
            {
                if (isStem[i]) continue;
                var o = v[i] - hc;
                hw = Mathf.Max(hw, new Vector2(o.x, o.z).magnitude * 2f, Mathf.Abs(o.y) * 2f);
                if (n != null && n.Length == v.Length) face += Vector3.Dot(n[i], outward) >= 0f ? n[i] : -n[i];
            }
            face = face.sqrMagnitude > 1e-6f ? face.normalized : Vector3.up;
            // facing up, but tipped toward the back and his right (where the camera is on the way down): a flat flower
            // straight up is seen edge-on from the side, a thin red line on the stem (run alpine_ch1_4)
            var faceTo = Quaternion.AngleAxis(t.parasolFaceTilt, new Vector3(-1f, 0f, -0.8f).normalized) * Vector3.up;   // (Unity: +y about +x goes to +z; so this goes to -z, +x)
            var turn = Quaternion.FromToRotation(face, faceTo);
            // the width that counts is the petals' spread across the way the head faces (the calyx hangs down the stem,
            // and with it the head came out a third of the size it should, run alpine_ch1_3)
            int petalSub = 0;
            for (int i = 0; i < proto.materials.Length; i++) if (proto.materials[i] != null && proto.materials[i].name.Contains("petal")) petalSub = i;
            float spread = 0.01f;
            foreach (int idx in src.GetIndices(petalSub))
            {
                var o = v[idx] - hc;
                spread = Mathf.Max(spread, (o - Vector3.Dot(o, face) * face).magnitude * 2f);
            }
            hw = spread;
            float k = t.parasolHead / hw;
            float stemTop = Mathf.Max(hc.y, 0.05f);
            float sy = t.parasolStem / stemTop, sx = 2.2f;
            var nv = new Vector3[v.Length]; var nn = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                if (isStem[i])
                {
                    // (the part of the stem below its foot, sunk in the ground in the meadow, is cut off: held, it hung
                    // 0.8 m below his hands)
                    nv[i] = new Vector3(v[i].x * sx, Mathf.Max(v[i].y, 0f) * sy, v[i].z * sx);
                    nn[i] = n != null && n.Length == v.Length ? new Vector3(n[i].x / sx, n[i].y / sy, n[i].z / sx).normalized : Vector3.up;
                }
                else
                {
                    nv[i] = new Vector3(0f, t.parasolStem, 0f) + turn * ((v[i] - hc) * k);
                    nn[i] = n != null && n.Length == v.Length ? turn * n[i] : Vector3.up;
                }
            }
            // measured: the petals as built (the head); then the head scaled again about its centre so its width
            // across is exactly parasolHead (the spread estimate from the source mesh came out ~0.65 of it, 2026-11-21)
            var hb = new Bounds(new Vector3(0f, t.parasolStem, 0f), Vector3.zero);
            foreach (int idx in src.GetIndices(petalSub)) hb.Encapsulate(nv[idx]);
            float across = Mathf.Max(hb.size.x, hb.size.z, 0.01f);
            float fix = t.parasolHead / across;
            var headTop = new Vector3(0f, t.parasolStem, 0f);
            for (int i = 0; i < v.Length; i++) if (!isStem[i]) nv[i] = headTop + (nv[i] - headTop) * fix;
            hb = new Bounds(headTop, Vector3.zero);
            foreach (int idx in src.GetIndices(petalSub)) hb.Encapsulate(nv[idx]);
            var ab = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var q in nv) ab.Encapsulate(q);
            Debug.Log($"[Lulu] plant_alpine_parasol measured: head {hb.size} (centre {hb.center.y:0.00} m up), whole {ab.size}");
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(ParasolMeshPath);
            bool isNew = m == null;
            if (isNew) m = new Mesh();
            m.Clear();
            m.name = "plant_alpine_parasol";
            m.indexFormat = src.indexFormat;
            m.vertices = nv; m.normals = nn;
            var cols = src.colors; if (cols != null && cols.Length == v.Length) m.colors = cols;
            var uv = new List<Vector4>();
            for (int ch = 0; ch < 4; ch++) { uv.Clear(); src.GetUVs(ch, uv); if (uv.Count == v.Length) m.SetUVs(ch, uv); }
            m.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++) m.SetIndices(src.GetIndices(s), src.GetTopology(s), s);
            m.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(m, ParasolMeshPath); else EditorUtility.SetDirty(m);
            GB.Dir("Assets/Lulu/Prefabs/plant");
            var root = new GameObject("plant_alpine_parasol");
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = model.AddComponent<MeshRenderer>();
            mr.sharedMaterials = proto.materials;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ParasolPrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[Lulu] plant_alpine_parasol: from flower_coral, head {hw:0.000} m -> {t.parasolHead} m (x{k:0.0}), facing {face} turned up, stem {stemTop:0.00} -> {t.parasolStem} m");
            return prefab;
        }

        /// <summary>
        /// prop_fluffball: the ball of dry grass. Its core is the generated ball (prop_fluffball_v1.fbx, pivot at its
        /// centre, vertex colour) when it is there, else the tumbleweed's twigs as a stand-in; round it, shells of fine
        /// strands; all on Lulu/AlpineFluff. root > Bounce (FluffBall: the hop) > Ball (rolls: PathMover.visual) > Core,
        /// Shell_0..5. Rebuilt whole every time (AssetTool.Sync puts a toon "Model" into a prefab of this name when it
        /// sees the FBX: it is removed here; run BuildWasteland after Sync).
        /// </summary>
        static GameObject FluffPrefab()
        {
            // the newest generated version (v2 = the lead's pick, 2026-11-21: v1 was a neat ribbon ball)
            string genPath = null; int best = 0;
            foreach (var f in Directory.GetFiles("Assets/Art/Generated/prop", "prop_fluffball_v*.fbx"))
            {
                var nm = Path.GetFileNameWithoutExtension(f);
                if (int.TryParse(nm.Substring(nm.LastIndexOf('v') + 1), out int v) && v > best && AssetDatabase.LoadAssetAtPath<GameObject>(f.Replace('\\', '/')) != null) { best = v; genPath = f.Replace('\\', '/'); }
            }
            bool generated = genPath != null;
            Mesh mesh = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(generated ? genPath : FluffStandIn))
                if (o is Mesh m) { mesh = m; break; }
            const float diameter = 0.7f;
            var core = AlpineMaterial("fluff_core", "Lulu/AlpineFluff");
            core.SetFloat("_Kind", 0f);
            core.SetFloat("_VertexCol", generated ? 1f : 0f);
            // warm pale wheat: its own colours only a little lifted, not greyed (fluff6 was a grey-white ball of string);
            // at dawn the meadow's own grade (bluish wheat)
            core.SetFloat("_Lift", 0.12f); core.SetFloat("_Desat", 0f); core.SetFloat("_DawnKeep", 0f);
            GB.Dir("Assets/Lulu/Prefabs/prop");
            var root = new GameObject("prop_fluffball");
            var bounce = new GameObject("Bounce"); bounce.transform.SetParent(root.transform, false);
            bounce.AddComponent<FluffBall>();
            var ballT = new GameObject("Ball").transform; ballT.SetParent(bounce.transform, false);
            // the shells: round the generated ball's own shape (it is a little flattened, ~0.73 x 0.64 m: kept, it makes
            // the roll bump), from just inside its surface a short way out; round the stand-in, a full fluffy sphere
            Vector3 shellSize = Vector3.one * diameter * 0.7f;
            if (mesh != null)
            {
                var c = new GameObject("Core");
                c.transform.SetParent(ballT, false);
                // (the generated ball is already in metres, pivot at its centre: its own size)
                float k = generated ? 1f : diameter * 0.75f / Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z, 1e-3f);
                if (generated)
                {
                    // the veil round the ball's body, not round its stray straws: per axis, 85 % of the vertices lie
                    // inside (the bounds were near twice the body: a glass bubble round it, run fluff3)
                    var vs = mesh.vertices; var bc = mesh.bounds.center;
                    var ax = new float[3][];
                    for (int a = 0; a < 3; a++) { ax[a] = new float[vs.Length]; for (int j = 0; j < vs.Length; j++) ax[a][j] = Mathf.Abs(vs[j][a] - bc[a]); System.Array.Sort(ax[a]); }
                    int q = Mathf.Clamp((int)(vs.Length * 0.85f), 0, vs.Length - 1);
                    shellSize = vs.Length > 0 ? new Vector3(ax[0][q], ax[1][q], ax[2][q]) * 2f : mesh.bounds.size * 0.8f;
                    Debug.Log($"[Lulu] prop_fluffball: bounds {mesh.bounds.size}, body {shellSize}");
                }
                c.transform.localScale = Vector3.one * k;
                c.transform.localPosition = -mesh.bounds.center * k;
                c.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = c.AddComponent<MeshRenderer>(); mr.sharedMaterial = core;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            // the fuzz: the ball's own surface pushed 2 and 4 cm out along its normals, shown only at the ball's edge and
            // broken by noise into an uneven fringe, warm white, brighter backlit (Lulu/AlpineFluff _Kind 1). (Two
            // transparent spheres round it read as a glass bubble, fluff6; clipped strand spheres as specks, fluff2.)
            // (2026-11-21 third round: no shells at all, they read as a dotted white outline; the soft edge is the core's
            // own fresnel, _SoftEdge)
            core.SetFloat("_SoftEdge", 0.6f);
            if (FuzzShells && mesh != null && generated)
            {
                float[] push = { 0.02f, 0.04f };
                for (int i = 0; i < push.Length; i++)
                {
                    var m = AlpineMaterial("fluff_fuzz_" + i, "Lulu/AlpineFluff");
                    m.SetFloat("_Kind", 1f);
                    m.SetFloat("_Push", push[i]);
                    m.SetFloat("_Strands", 14f);
                    m.SetFloat("_Keep", i == 0 ? 0.82f : 0.95f);   // (0.5 left a solid white ring round it: only the noise peaks at the very edge pass now)
                    m.SetFloat("_EdgeLo", 0.45f); m.SetFloat("_EdgeHi", 0.85f);
                    m.SetFloat("_DawnKeep", 0f);
                    var s = new GameObject("Fuzz_" + i);
                    s.transform.SetParent(ballT, false);
                    var coreT = ballT.Find("Core");
                    if (coreT != null) { s.transform.localPosition = coreT.localPosition; s.transform.localScale = coreT.localScale; }
                    s.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = s.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            // a few wisps of straw pulled off behind it by the wind (3-5 at a time, short-lived; FluffBall drives the rate)
            {
                var wisps = new GameObject("Wisps");
                wisps.transform.SetParent(bounce.transform, false);
                var ps = wisps.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.02f);
                main.startColor = new Color(0.93f, 0.84f, 0.62f, 0.9f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 6;
                main.gravityModifier = 0.05f;
                var em = ps.emission; em.rateOverTime = 0f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.3f;
                var col = ps.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var pr = wisps.GetComponent<ParticleSystemRenderer>();
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.lengthScale = 6f; pr.velocityScale = 0.15f;
                var wm = AssetDatabase.LoadAssetAtPath<Material>(AlpineMat + "/fluff_wisp.mat");
                var wsh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (wm == null) { wm = new Material(wsh) { name = "fluff_wisp" }; AssetDatabase.CreateAsset(wm, AlpineMat + "/fluff_wisp.mat"); }
                wm.shader = wsh;
                wm.SetColor("_BaseColor", new Color(0.95f, 0.88f, 0.68f, 1f));
                EditorUtility.SetDirty(wm);
                pr.sharedMaterial = wm;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bounce.GetComponent<FluffBall>().wisps = ps;
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, FluffPrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[Lulu] prop_fluffball: core from {(generated ? genPath : FluffStandIn + " (stand-in)")}");
            return prefab;
        }
    }
}
