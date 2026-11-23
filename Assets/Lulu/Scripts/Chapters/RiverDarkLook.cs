using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The numbers of the darks under the leaves and of the dark cool depth, for the river (Docs/RIVER_PORT_PLAN.md §9;
    /// the Blender river's DARK* and LIGHT_DEPTH* in Tools/blender/river/scene_layers.py). Written by
    /// Lulu/Art/River Look (RiverLook.Setup, the one place these numbers are set) into
    /// Resources/River/dark_look.asset; read by RiverLife, which draws the map and hands everything to the shaders as
    /// globals. Colours are as on screen (sRGB), like the LOOK block. Each material's own share (DARK_LAYER, DARK_MAT)
    /// is a property of the material (_DarkK), also set by RiverLook.
    /// </summary>
    public class RiverDarkLook : ScriptableObject
    {
        [Header("The darks under the leaves (DARK*)")]
        [Tooltip("DARK: overall strength (0 = off).")]
        public float strength;
        [Tooltip("DARK_COLOUR: the dark under the leaves (as on screen).")]
        public Color colour;
        [Tooltip("DARK_KEEP: how much of a surface's own colour stays in the dark.")]
        public float keep;
        [Tooltip("DARK_REACH, metres: a leaf is darkened only by a leaf at most this far above it (unless it is low, lowZ).")]
        public float reach;
        [Tooltip("DARK_LOW_Z, metres above the water: below x any leaf over a leaf darkens it; above y only within reach.")]
        public Vector2 lowZ;
        [Tooltip("DARK_MARGIN, metres a leaf must be above a surface before it darkens it.")]
        public float margin;
        [Tooltip("DARK_SOFT, metres over which it comes in (the edge).")]
        public float soft;
        [Tooltip("DARK_EDGE_BLUR, metres: blur of the map.")]
        public float edgeBlur;
        [Tooltip("DARK_OCC_SCALE: each leaf covers as a disc this share of its radius.")]
        public float occScale;
        [Tooltip("DARK_Z_FADE, metres above the water: fully dark below x, `high` above y.")]
        public Vector2 zFade;
        [Tooltip("DARK_HIGH: how dark a covered surface high up gets, relative.")]
        public float high;
        [Tooltip("DARK_STEM_LIT: a bright (ochre) stem in the dark becomes this yellow-green line instead.")]
        public Color stemLit;
        [Tooltip("DARK_GROUND: the bank under the leaves.")]
        public float ground;
        [Tooltip("DARK_WATER: the water under the leaves (only leaves lower than lowCut count).")]
        public float water;
        [Tooltip("DARK_WATER_COLOUR: what the water under the leaves goes to.")]
        public Color waterColour;
        [Tooltip("DARK_LOW_CUT, metres: for the water and the pads only leaves whose navel is lower than this count.")]
        public float lowCut;
        [Tooltip("DARK_MAP_RES, metres per texel (made coarser if the map would pass maxTexels).")]
        public float res;
        [Tooltip("The most texels the map may have (memory: 4 bytes each).")]
        public int maxTexels;

        [Header("The dark cool depth (LIGHT_DEPTH*)")]
        [Tooltip("LIGHT_DEPTH: how far things go to depthColour with distance (0 = off). The sky is left out.")]
        public float depth;
        [Tooltip("LIGHT_DEPTH_COLOUR (as on screen).")]
        public Color depthColour;
        [Tooltip("LIGHT_DEPTH_RANGE, metres from the eye: from x, fully at y.")]
        public Vector2 depthRange;

        [Header("Fading in and out")]
        [Tooltip("Seconds over which the darks come in and go out with the river chapter.")]
        public float fade = 1.5f;
    }
}
