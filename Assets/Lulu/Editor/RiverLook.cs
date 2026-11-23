using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// The river's flat-paint materials, from the Blender river's LOOK block (Tools/blender/river/scene_layers.py;
    /// Docs/RIVER_PORT_PLAN.md). This file is where those numbers live on the Unity side: change them here and run
    /// it (or rebuild the river, which calls it). Every colour is written as on screen (sRGB), like the LOOK block.
    ///   Assets/Lulu/Resources/Materials/River/leaf_{near,low,mid,tall,far,pad,old}.mat   (Lulu/Leaf)
    ///   .../stem.mat, stem_dark.mat, stem_old.mat, flower.mat, bud.mat, seed.mat, grass.mat, fish_0..3.mat (Lulu/Flat)
    /// They are in Resources so the shaders and their instanced variants are in a build (RiverLife and Thicket load
    /// them by name; CLAUDE.md §4: instanced drawing needs instancing on in a material the build keeps).
    /// Batch: -executeMethod Lulu.EditorTools.RiverLook.Setup
    /// </summary>
    public static class RiverLook
    {
        public const string Dir = "Assets/Lulu/Resources/Materials/River";

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        // ---------------------------------------------------------------- the LOOK block, per layer
        // FLAT_TONES: each leaf's own tone (one of these, per leaf)
        static readonly (string layer, Color[] own, Color deep, Color light, float washLayer, Color[] pal, float vein,
                         float rimW, float rimS, Color rimC, bool main)[] Layers =
        {
            ("near", new[] { C(0.07f, 0.29f, 0.21f), C(0.10f, 0.33f, 0.24f), C(0.05f, 0.27f, 0.18f) },
                C(0.03f, 0.22f, 0.16f), C(0.11f, 0.38f, 0.28f), 0.25f,
                new[] { C(0.03f, 0.22f, 0.16f), C(0.05f, 0.27f, 0.21f), C(0.08f, 0.32f, 0.25f), C(0.06f, 0.30f, 0.25f) },
                0.3f, 0.5f, 0.4f, C(0.14f, 0.42f, 0.30f), false),
            ("low", new[] { C(0.16f, 0.60f, 0.53f), C(0.19f, 0.64f, 0.53f), C(0.14f, 0.56f, 0.50f), C(0.20f, 0.62f, 0.48f) },
                C(0.10f, 0.48f, 0.42f), C(0.27f, 0.77f, 0.56f), 1.0f,
                new[] { C(0.06f, 0.44f, 0.42f), C(0.12f, 0.56f, 0.54f), C(0.18f, 0.64f, 0.56f), C(0.24f, 0.76f, 0.58f), C(0.30f, 0.74f, 0.48f) },
                0.45f, 0.8f, 0.8f, C(0.40f, 0.84f, 0.56f), true),
            ("mid", new[] { C(0.27f, 0.76f, 0.56f), C(0.21f, 0.65f, 0.54f), C(0.30f, 0.78f, 0.50f), C(0.24f, 0.70f, 0.58f) },
                C(0.14f, 0.58f, 0.48f), C(0.46f, 0.85f, 0.44f), 1.0f,
                new[] { C(0.12f, 0.56f, 0.55f), C(0.18f, 0.63f, 0.56f), C(0.24f, 0.77f, 0.58f), C(0.36f, 0.79f, 0.47f), C(0.52f, 0.86f, 0.38f) },
                0.6f, 1.5f, 1.1f, C(0.62f, 0.92f, 0.52f), true),
            ("tall", new[] { C(0.44f, 0.84f, 0.34f), C(0.52f, 0.87f, 0.38f), C(0.40f, 0.82f, 0.40f), C(0.60f, 0.89f, 0.40f) },
                C(0.30f, 0.74f, 0.44f), C(0.74f, 0.92f, 0.46f), 0.9f,
                new[] { C(0.32f, 0.76f, 0.42f), C(0.45f, 0.87f, 0.33f), C(0.52f, 0.87f, 0.31f), C(0.61f, 0.88f, 0.37f), C(0.76f, 0.92f, 0.50f), C(0.86f, 0.97f, 0.60f) },
                0.6f, 2.8f, 1.5f, C(0.93f, 0.98f, 0.56f), true),
            ("far", new[] { C(0.07f, 0.30f, 0.20f), C(0.09f, 0.34f, 0.22f), C(0.05f, 0.27f, 0.18f), C(0.10f, 0.36f, 0.25f) },
                C(0.04f, 0.24f, 0.16f), C(0.12f, 0.40f, 0.26f), 0.4f,
                new[] { C(0.04f, 0.24f, 0.16f), C(0.07f, 0.30f, 0.21f), C(0.09f, 0.34f, 0.26f), C(0.06f, 0.28f, 0.24f) },
                0.35f, 0.6f, 0.4f, C(0.16f, 0.46f, 0.32f), false),
            // the pads take PAD_PALETTE (wash() replaces the layer's palette with it in full)
            ("pad", new[] { C(0.62f, 0.78f, 0.42f), C(0.68f, 0.82f, 0.44f), C(0.74f, 0.86f, 0.46f), C(0.58f, 0.76f, 0.44f) },
                C(0.56f, 0.74f, 0.40f), C(0.80f, 0.90f, 0.48f), 1.0f,
                new[] { C(0.50f, 0.66f, 0.36f), C(0.60f, 0.75f, 0.42f), C(0.70f, 0.86f, 0.46f), C(0.78f, 0.90f, 0.50f), C(0.80f, 0.78f, 0.42f), C(0.86f, 0.80f, 0.44f) },
                0.6f, 2.0f, 1.3f, C(0.90f, 0.94f, 0.55f), false),
        };
        // the old leaves, rust gone ochre and hanging: one flat tone, no grade (OLD through C() shows as these)
        static readonly Color[] OldTones = { C(0.45f, 0.34f, 0.07f), C(0.34f, 0.27f, 0.06f), C(0.54f, 0.42f, 0.11f) };

        // shared numbers (the LOOK block's names)
        const float WASH = 0.9f, WASH_REPLACE = 0.2f, WASH_TEXTURE = 0.05f, VEIN = 0.3f, RIM_LIGHT = 0.55f, RIM_LIGHT_W = 0.07f, WASH_DEEP_PULL = 0.6f;
        static readonly Color WASH_DEEP_TEAL = C(0.13f, 0.57f, 0.52f);
        // Blender axes (x, y downstream, z up) -> Unity (x, y up, z downstream)
        static readonly Vector4 LEAF_LIGHT_DIR = new Vector4(-0.18f, 0.9f, 0.86f, 0f), WASH_MAIN_DIR = new Vector4(0f, 1f, 0.4f, 0f);

        // stems (FLAT_TONES["STEM"]): two ochre, two dark; the old leaves' brown
        static readonly Color[] StemTones = { C(0.57f, 0.68f, 0.31f), C(0.15f, 0.37f, 0.27f), C(0.10f, 0.30f, 0.22f), C(0.62f, 0.72f, 0.34f) };
        static readonly Color StemDark = C(0.15f, 0.37f, 0.27f), StemOld = C(0.45f, 0.40f, 0.22f);
        // the generated heads: what prep_lotus_flower.py painted, and what the scene shows (FLOWER_*)
        static readonly Color AssetInner = C(1.0f, 0.95f, 0.82f), AssetOuter = C(0.96f, 0.60f, 0.48f), AssetHeart = C(0.98f, 0.84f, 0.36f);
        static readonly Color FlowerInner = C(1.0f, 0.95f, 0.82f), FlowerOuter = C(0.98f, 0.70f, 0.58f), FlowerHeart = C(0.98f, 0.84f, 0.36f);
        const float FLOWER_TIP_OUTER = 0.5f;
        // GOLDFISH_COLOURS (body colours; the orange-and-white pattern is not drawn yet: stage 3)
        static readonly Color[] FishColours = { C(0.95f, 0.50f, 0.18f), C(0.90f, 0.38f, 0.14f), C(0.95f, 0.52f, 0.20f), C(0.97f, 0.92f, 0.82f) };
        static readonly Color WATER = C(0.78f, 0.93f, 0.89f);
        // (§10) the cattails as the approved Blender picture shows them (measured on approved_20261116_boat.png)
        static readonly Color CattailHead = C(0.15f, 0.055f, 0.024f), CattailStem = C(0.13f, 0.26f, 0.07f), CattailStemDark = C(0.09f, 0.21f, 0.06f);

        // ---------------------------------------------------------------- the darks under the leaves (§9)
        // DARK* and LIGHT_DEPTH* of the LOOK block (the MVP Blender river, approved 2026-11-16). RiverLife draws the map
        // (every leaf but the pads, a disc on its own plane, projected straight down: the highest leaf over each spot)
        // and hands these to the shaders; each material's own share is _DarkK below.
        const string DarkLookPath = "Assets/Lulu/Resources/River/dark_look.asset";
        const float DARK = 1.0f, DARK_KEEP = 0.04f, DARK_REACH = 2.6f, DARK_MARGIN = 0.45f, DARK_SOFT = 0.35f, DARK_EDGE_BLUR = 0.12f;
        const float DARK_OCC_SCALE = 1.0f, DARK_HIGH = 0.85f, DARK_GROUND = 0.9f, DARK_WATER = 0.7f, DARK_LOW_CUT = 5.0f, DARK_MAP_RES = 0.08f;
        static readonly Vector2 DARK_LOW_Z = new Vector2(0.6f, 1.2f), DARK_Z_FADE = new Vector2(2.5f, 7.0f);
        static readonly Color DARK_COLOUR = C(0.03f, 0.19f, 0.14f), DARK_STEM_LIT = C(0.40f, 0.60f, 0.20f), DARK_WATER_COLOUR = C(0.22f, 0.48f, 0.44f);
        // DARK_LAYER (per leaf layer) and DARK_MAT (per flat material; the others 0)
        static readonly (string mat, float k)[] DarkK =
        {
            ("leaf_near", 1.0f), ("leaf_low", 1.0f), ("leaf_mid", 1.0f), ("leaf_tall", 0.8f), ("leaf_far", 0.6f), ("leaf_pad", 0.7f), ("leaf_old", 0.8f),
            ("stem", 1.0f), ("stem_dark", 1.0f), ("stem_old", 1.0f), ("grass", 0.9f), ("flower", 0.15f), ("bud", 0.2f), ("seed", 0.6f),
            ("cattail", 0.9f),
        };
        // the dark cool depth (compositor in Blender: by the Z pass; here in each river shader's last step)
        const float LIGHT_DEPTH = 0.75f;
        static readonly Color LIGHT_DEPTH_COLOUR = C(0.07f, 0.27f, 0.19f);
        static readonly Vector2 LIGHT_DEPTH_RANGE = new Vector2(6f, 30f);

        static void DarkLook()
        {
            GB.Dir("Assets/Lulu/Resources/River");
            var d = AssetDatabase.LoadAssetAtPath<RiverDarkLook>(DarkLookPath);
            if (d == null) { d = ScriptableObject.CreateInstance<RiverDarkLook>(); AssetDatabase.CreateAsset(d, DarkLookPath); }
            d.strength = DARK; d.colour = DARK_COLOUR; d.keep = DARK_KEEP; d.reach = DARK_REACH; d.lowZ = DARK_LOW_Z;
            d.margin = DARK_MARGIN; d.soft = DARK_SOFT; d.edgeBlur = DARK_EDGE_BLUR; d.occScale = DARK_OCC_SCALE; d.zFade = DARK_Z_FADE;
            d.high = DARK_HIGH; d.stemLit = DARK_STEM_LIT; d.ground = DARK_GROUND; d.water = DARK_WATER; d.waterColour = DARK_WATER_COLOUR;
            d.lowCut = DARK_LOW_CUT; d.res = DARK_MAP_RES; d.maxTexels = 12_000_000;
            d.depth = LIGHT_DEPTH; d.depthColour = LIGHT_DEPTH_COLOUR; d.depthRange = LIGHT_DEPTH_RANGE; d.fade = 1.5f;
            EditorUtility.SetDirty(d);
            foreach (var (mat, k) in DarkK)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/{mat}.mat");
                if (m == null) continue;
                m.SetFloat("_DarkK", k);
                // the pads: only the low leaves count, and any height (no reach); the stems: the ochre ones become a lit line
                m.SetFloat("_DarkLow", mat == "leaf_pad" ? 1f : 0f);
                m.SetFloat("_DarkReach", mat.StartsWith("leaf_") && mat != "leaf_pad" ? 1f : 0f);
                m.SetFloat("_DarkStem", mat.StartsWith("stem") ? 1f : 0f);      // (not the cattails: their brown heads would go to the lit stems' yellow green)
                EditorUtility.SetDirty(m);
            }
        }

        [MenuItem("Lulu/Art/River Look (materials)")]
        public static void Setup()
        {
            GB.Dir(Dir);
            var leaf = Shader.Find("Lulu/Leaf");
            var flat = Shader.Find("Lulu/Flat");
            if (leaf == null || flat == null) { Debug.LogError("[Lulu] RiverLook: Lulu/Leaf or Lulu/Flat not found"); return; }

            foreach (var L in Layers)
            {
                var m = Mat("leaf_" + L.layer, leaf);
                for (int i = 0; i < 4; i++) m.SetColor("_Own" + i, L.own[Mathf.Min(i, L.own.Length - 1)]);
                m.SetFloat("_OwnCount", L.own.Length);
                m.SetFloat("_Grade", 0.9f);
                m.SetColor("_Deep", L.deep); m.SetColor("_Light", L.light);
                m.SetFloat("_Soft", 0.11f); m.SetFloat("_Radial", 1f); m.SetFloat("_Side", 0.55f); m.SetFloat("_SideVary", 0.7f);
                m.SetVector("_LightDir", LEAF_LIGHT_DIR); m.SetFloat("_DirJitter", 0.6f);
                m.SetFloat("_Noise", 0.33f); m.SetFloat("_NoiseScale", 1.6f); m.SetFloat("_Shift", 0.3f);
                m.SetFloat("_DarkAt", 0.35f); m.SetFloat("_LightAt", 0.85f);
                bool pad = L.layer == "pad";
                m.SetFloat("_Sway", pad ? 0f : 1.5f);       // (the leaves breathe in the shader now; the pads lie still)
                m.SetFloat("_Wash", pad ? 1f : WASH * L.washLayer);
                m.SetFloat("_Replace", Mathf.Min(1f, WASH_REPLACE * L.washLayer));
                m.SetFloat("_Warp", pad ? 0.3f : 0.18f); m.SetFloat("_WarpScale", 1.5f);
                m.SetFloat("_Hard", 0.05f); m.SetFloat("_Bleed", 0.75f);
                m.SetFloat("_Fans", 7f); m.SetFloat("_FanFill", pad ? 0.55f : 0.35f); m.SetVector("_FanReach", new Vector4(0.55f, 1f, 0f, 0f));
                m.SetFloat("_Ring", 0.8f); m.SetFloat("_RingR", 0.42f);
                m.SetFloat("_Stroke", pad ? 1f : 0.6f); m.SetFloat("_StrokeW", 0.55f); m.SetFloat("_Ragged", 0.5f);
                m.SetFloat("_Hue", 0.02f); m.SetFloat("_HueGreen", 1f);
                m.SetColor("_Warm", pad ? C(0.84f, 0.78f, 0.40f) : C(0.76f, 0.64f, 0.28f));
                m.SetFloat("_WarmShare", pad ? 0.3f : 0.07f);
                var pal = (Color[])L.pal.Clone();
                if (!pad) pal[0] = Color.Lerp(pal[0], WASH_DEEP_TEAL, WASH_DEEP_PULL);     // (the pads' own palette is not pulled)
                m.SetFloat("_PalCount", pal.Length);
                for (int i = 0; i < 6; i++) m.SetColor("_Pal" + i, pal[Mathf.Min(i, pal.Length - 1)]);
                m.SetFloat("_Main", L.main ? 0.9f : 0f); m.SetFloat("_MainShare", 0.85f); m.SetVector("_MainDir", WASH_MAIN_DIR);
                m.SetFloat("_MainTurn", 0.08f); m.SetFloat("_MainW", 0.13f); m.SetFloat("_MainHard", 0.04f); m.SetFloat("_MainBleed", 0.7f);
                m.SetFloat("_MainReach", 0.75f); m.SetFloat("_MainFade", 0.3f); m.SetFloat("_MainDim", 0.45f);
                m.SetFloat("_Texture", WASH_TEXTURE * L.washLayer); m.SetVector("_TextureScale", new Vector4(5f, 1.2f, 0f, 0f));
                m.SetFloat("_Vein", L.vein * VEIN); m.SetFloat("_VeinFine", 0.2f); m.SetFloat("_UnderVein", 0.7f * 0.3f);
                m.SetFloat("_Navel", -0.5f); m.SetFloat("_RimThin", 0.25f);
                m.SetFloat("_RimLight", Mathf.Min(1f, RIM_LIGHT * L.washLayer * L.rimS)); m.SetFloat("_RimW", RIM_LIGHT_W * L.rimW);
                m.SetFloat("_RimFrom", -0.3f); m.SetFloat("_RimGaps", 0.2f); m.SetColor("_RimColour", L.rimC); m.SetFloat("_RimUnder", 0.8f);
                Finish(m);
            }
            {
                var m = Mat("leaf_old", leaf);
                for (int i = 0; i < 4; i++) m.SetColor("_Own" + i, OldTones[Mathf.Min(i, OldTones.Length - 1)]);
                m.SetFloat("_OwnCount", OldTones.Length);
                m.SetFloat("_Grade", 0f); m.SetFloat("_Wash", 0f); m.SetFloat("_Texture", 0f); m.SetFloat("_RimLight", 0f);
                m.SetFloat("_Sway", 1.5f);
                m.SetFloat("_Vein", 0.5f * VEIN); m.SetFloat("_VeinFine", 0.2f); m.SetFloat("_UnderVein", 0.7f);
                m.SetFloat("_Navel", 0.8f); m.SetFloat("_RimThin", 0.5f);
                Finish(m);
            }

            // stems: the S is bent in the shader (scene_layers.stem(): one bow of 0.09 x its length, one of 0.035 against it)
            System.Action<Material, Color[]> stem = (m, tones) =>
            {
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_VColour", 0f); m.SetFloat("_Remap", 0f);
                m.SetFloat("_ToneCount", tones.Length);
                for (int i = 0; i < 4; i++) m.SetColor("_Tone" + i, tones[Mathf.Min(i, tones.Length - 1)]);
                m.SetFloat("_Bow", 0.09f); m.SetFloat("_Bow2", 0.035f);
                Finish(m);
            };
            stem(Mat("stem", flat), StemTones);
            stem(Mat("stem_dark", flat), new[] { StemDark });
            stem(Mat("stem_old", flat), new[] { StemOld });

            {
                var m = Mat("flower", flat);
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_ToneCount", 0f); m.SetFloat("_Bow", 0f); m.SetFloat("_Bow2", 0f);
                m.SetFloat("_Remap", 1f);
                m.SetColor("_KeyA", AssetInner); m.SetColor("_KeyB", AssetOuter); m.SetColor("_KeyC", AssetHeart);
                m.SetColor("_OutA", FlowerInner); m.SetColor("_OutB", FlowerOuter); m.SetColor("_OutC", FlowerHeart);
                m.SetColor("_TipColour", FlowerOuter); m.SetFloat("_TipAmount", FLOWER_TIP_OUTER);
                m.SetFloat("_TipFrom", 0.35f); m.SetFloat("_TipTo", 1f);
                m.SetFloat("_TipLen", TipLength("plant_lotus_flower", 0.7f));
                Finish(m);
            }
            {
                // the bud's own colours are near the scene's (BUD_BODY 1.0, 0.88, 0.74 against the asset's 1.0, 0.94, 0.80)
                var m = Mat("bud", flat);
                m.SetColor("_BaseColor", C(1f, 0.95f, 0.93f)); m.SetFloat("_VColour", 1f); m.SetFloat("_Remap", 0f);
                m.SetFloat("_ToneCount", 0f); m.SetFloat("_Bow", 0f); m.SetFloat("_Bow2", 0f);
                Finish(m);
            }
            {
                var m = Mat("seed", flat);        // painted with SEED_BODY / RIM / SEED already
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_VColour", 1f); m.SetFloat("_Remap", 0f);
                m.SetFloat("_ToneCount", 0f); m.SetFloat("_Bow", 0f); m.SetFloat("_Bow2", 0f);
                Finish(m);
            }
            {
                var m = Mat("grass", flat);       // the old grass model's own vertex colours, a little towards the moss
                m.SetColor("_BaseColor", C(0.80f, 0.92f, 0.78f)); m.SetFloat("_VColour", 1f); m.SetFloat("_Remap", 0f);
                m.SetFloat("_ToneCount", 0f); m.SetFloat("_Bow", 0f); m.SetFloat("_Bow2", 0f);
                Finish(m);
            }
            // the thicket at the dock (Thicket): grass and old leaves by height in the river's LOW, MID and TALL tones,
            // a little of their own vertex colour kept; cattails keep their brown heads, a little quieter
            Color[] thicketTones = { C(0.16f, 0.60f, 0.53f), C(0.27f, 0.76f, 0.56f), C(0.44f, 0.84f, 0.34f) };
            for (int t = 0; t < 3; t++)
            {
                var m = Mat("thicket_" + t, flat);
                m.SetColor("_BaseColor", thicketTones[t]); m.SetFloat("_VColour", 0.35f); m.SetFloat("_Remap", 0f);
                m.SetFloat("_ToneCount", 0f); m.SetFloat("_Bow", 0f); m.SetFloat("_Bow2", 0f);
                Finish(m);
            }
            {
                var m = Mat("thicket_cattail", flat);
                m.SetColor("_BaseColor", C(0.82f, 0.92f, 0.80f)); m.SetFloat("_VColour", 1f); m.SetFloat("_Remap", 0f);
                m.SetFloat("_ToneCount", 0f); m.SetFloat("_Bow", 0f); m.SetFloat("_Bow2", 0f);
                Finish(m);
            }
            {
                // (§10) the cattails of the river (BankCattails, the ones by the sounds): the old low-poly model, flat now, in
                // the approved picture's colours: the head deep brown, the stem and blades a dark green; in the darks too
                var m = Mat("cattail", flat);
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_VColour", 1f); m.SetFloat("_Remap", 1f);
                m.SetFloat("_ToneCount", 0f); m.SetFloat("_Bow", 0f); m.SetFloat("_Bow2", 0f);
                m.SetColor("_KeyA", C(0.34f, 0.62f, 0.20f)); m.SetColor("_KeyB", C(0.45f, 0.30f, 0.20f)); m.SetColor("_KeyC", C(0.24f, 0.50f, 0.20f));
                m.SetColor("_OutA", CattailStem); m.SetColor("_OutB", CattailHead); m.SetColor("_OutC", CattailStemDark);
                m.SetColor("_TipColour", CattailStem); m.SetFloat("_TipAmount", 0f);
                Finish(m);
            }
            for (int i = 0; i < FishColours.Length; i++)
            {
                // drawn after the water (queue 3001): the painted water hides what is under it, the fish show through
                var m = Mat("fish_" + i, flat);
                m.SetColor("_BaseColor", FishColours[i]); m.SetFloat("_VColour", 0f); m.SetFloat("_Remap", 0f);
                m.SetFloat("_ToneCount", 0f); m.SetFloat("_Bow", 0f); m.SetFloat("_Bow2", 0f);
                m.SetColor("_Toward", WATER); m.SetFloat("_TowardAmount", 0.08f);
                Finish(m);
                m.renderQueue = 3001;
            }
            // ripples (RIPPLE*, WAKE*): rings at stems in the water, the oars and the open water; the boat's wake
            var ripple = Shader.Find("Lulu/Ripple");
            if (ripple != null)
            {
                foreach (var nm in new[] { "ripple", "wake" })
                {
                    var m = Mat(nm, ripple);
                    m.SetFloat("_Mode", nm == "wake" ? 1f : 0f);
                    m.SetColor("_Colour", C(0.93f, 0.99f, 0.97f)); m.SetColor("_Dark", C(0.22f, 0.46f, 0.40f));
                    // (alpha 0.8 in Blender; the game's water is paler behind them, so the milky rings read stronger: 0.6)
                    // (3b: wider, softer-edged strokes that taper to nothing, broken more: Blender's ring from the low
                    // camera read as hairlines drawn with compasses at 0.016 / 0.3)
                    m.SetFloat("_DarkAlpha", 0.35f); m.SetFloat("_Alpha", 0.5f); m.SetFloat("_Fade", 0.55f);
                    m.SetFloat("_Width", 0.028f); m.SetFloat("_Gap", 0.65f); m.SetFloat("_Rings", 3f); m.SetFloat("_Break", 0.4f);
                    m.SetFloat("_Period", 3.2f); m.SetFloat("_Grow", 1.3f);
                    m.SetFloat("_WakeAngle", 17f); m.SetFloat("_WakeAlpha", 0.45f); m.SetFloat("_WakeSpeed", 1.2f);
                    m.enableInstancing = true;
                    EditorUtility.SetDirty(m);
                }
            }
            SetupFish();
            SetupUnder();
            DarkLook();
            // (§11) how each flat material takes the real light (the same table RiverLight sets at run time)
            foreach (var (mat, kind) in RiverLight.LitKinds)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/{mat}.mat");
                if (m == null || !m.HasProperty("_LitKind")) continue;
                m.SetFloat("_LitKind", kind);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] river look: materials written to " + Dir + "; the darks to " + DarkLookPath);
        }

        /// <summary>(§11.8, U3) Only the goldfish's material (Lulu/RiverFish: RiverLife draws river_goldfish_a / _c with it,
        /// instanced, before the water, which shows them through its surface). Batch: -executeMethod Lulu.EditorTools.RiverLook.SetupFish</summary>
        public static void SetupFish()
        {
            GB.Dir(Dir);
            var fishShader = Shader.Find("Lulu/RiverFish");
            if (fishShader == null) { Debug.LogError("[Lulu] RiverLook: Lulu/RiverFish not found"); return; }
            var m = Mat("fish3d", fishShader);
            m.SetColor("_BaseColor", Color.white);
            m.enableInstancing = true;
            m.renderQueue = -1;          // (the shader's: Geometry+10, opaque, before the water, which lets it show through)
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] river look: fish3d written");
        }

        /// <summary>(§11.14) The under-water shafts' material (Lulu/UnderRay; RiverUnderRays draws it).
        /// Batch: -executeMethod Lulu.EditorTools.RiverLook.SetupUnder</summary>
        public static void SetupUnder()
        {
            GB.Dir(Dir);
            var sh = Shader.Find("Lulu/UnderRay");
            if (sh == null) { Debug.LogError("[Lulu] RiverLook: Lulu/UnderRay not found"); return; }
            var m = Mat("under_ray", sh);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] river look: under_ray written");
        }

        static Material Mat(string name, Shader shader)
        {
            string path = $"{Dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.renderQueue = -1;
            return m;
        }

        static void Finish(Material m)
        {
            m.SetFloat("_AirMax", 1f);
            // 0: the tonemapper is switched off on the river instead (PostFX.riverNoTonemap); undoing it here overshot
            m.SetFloat("_ScreenMatch", 0f);
            m.SetFloat("_Cull", 0f);
            // what the camera passes through dissolves (0.8..2.2 m from the eye): the boat camera rides through the leaves
            // of the narrow stream at the bends
            // (the heads only very near: a sound's close-up looks at the seed head or the flower from about 2 m)
            bool head = m.name == "flower" || m.name == "bud" || m.name == "seed";
            m.SetVector("_NearFade", head ? new Vector4(0.2f, 0.6f, 0f, 0f) : new Vector4(0.9f, 1.15f, 0f, 0f));  // (3b: was 0.8..2.2 m: a leaf dissolved long before the camera reached it,
                                                                                              //  and a wide dissolve on a leaf filling the frame was a sheet of grain; now a short ragged edge)
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }

        /// <summary>How far the furthest corner of an asset's mesh bounds is from its origin (root-to-tip = 1 there).</summary>
        static float TipLength(string id, float fallback)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath(id));
            var mf = p != null ? p.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return fallback;
            var b = mf.sharedMesh.bounds;
            float x = Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x)), z = Mathf.Max(Mathf.Abs(b.min.z), Mathf.Abs(b.max.z));
            float y = Mathf.Max(Mathf.Abs(b.min.y), Mathf.Abs(b.max.y));
            // (the corner is further than any vertex: the furthest petal tip is about the radius and the height together)
            return Mathf.Max(0.1f, Mathf.Sqrt(Mathf.Max(x, z) * Mathf.Max(x, z) + y * y) * 0.85f);
        }
    }
}
