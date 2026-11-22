"""The river as a composed scene, built in Blender (Roma, 2026-11-12: "你要通过 Blender 来做场景 … 我喜欢的是这种很有
层次感的", targets Docs/art/reference/target_river2_1_layers.jpg and target_river2_4_palette.jpg; of the game's
river: "岸边都是圆形的问题"; and of the first version of this scene: "任何细节都没有").

    bash Tools/cli/blender.sh --background --python Tools/blender/river/scene_layers.py -- --out Logs/previews/river_layers --blend ../blender_river/river_layers.blend

This is the picture before it is the game: a 120 m reach of the stream, rendered from the boat's camera, to be
agreed on first and brought into Unity after.

The composition (unchanged from the first version):
  * There is no bank. The plants stand in the water, and what closes the stream in is leaves, layer behind layer:
    pads on the water -> low leaves (deep blue-green) -> middle (green, mint) -> tall, the light through them
    (yellow-green) -> a far wall of very big leaves going blue -> upright strokes of colour behind that.
  * The leaves beside the stream turn their faces to it.

The detail (second version: the first was flat discs and nothing else):
  * a leaf: veins fanning from the navel, forking towards the rim; a pale navel and a pale rim; the colour broken
    into brush patches and radial streaks; the rim in waves, on some leaves folded up along one side; the
    underside going to rust;
  * among them: old leaves gone rust and hanging like shut umbrellas; seed heads; flowers of three rings of petals,
    pale at the heart and deep at the tips, and buds; reeds and cattails in clumps at the water;
  * on the water: pads with a notch; drifts of duckweed; fallen petals; a ring where a stem stands in it; the
    surface broken by slow ripples; small fish in schools, each school its own way;
  * behind: upright strokes in deep blue-green, blue and violet, pale ones between them; shafts of light;
  * in the air: balls with a thread and a weight; points of light;
  * the game's own boat, oars, Lulu and dog.

Fifth version, flat paint (Roma, 2026-11-14, of a paint-over of the side view, now
Docs/art/reference/target_river_final.png: "很对味，这种扁平感，反倒让这个画风变得非常特殊，我非常喜欢"):
  * the leaves are the same leaves in the same places (same seed, same leaf(), same layers; everything new
    draws from its own random.Random so the main sequence is untouched);
  * every material can be laid flat: the lit colour the old material would give is worked out (Shader to
    RGB), its light (lit colour / own colour) is cut into a few clean steps (lit, turned away, in shadow),
    and the result is given off as a flat colour. FLAT blends between the old look (0) and the flat (1);
    the leaf's own colour is one tone per leaf (no vertex gradient), brush patches and fine veins are
    turned down, the main veins stay as thin pale lines;
  * the bank is low and flat (its steps cut to BANK_LIFT of their height) and painted as blocks of wet
    mud, ochre earth and two mosses, with ragged edges biting into one another, and moss reaching into
    the water here and there; no gradient band;
  * the water is one turquoise with a few paler strokes along the stream;
  * the blue-violet stones, the points of light, the shafts of light, the balls on threads and the
    duckweed are off by default; the pads on the water are halved and the water round the boat is open.
  See the LOOK block below for every number.

Sixth step, the generated lotus (Roma, 2026-11-12, of the hand-built flowers: "太 blocky、没有流线型，要唯美"):
  * every OPEN flower is now the Tripo-generated head (01_source/generated/assets/plant_lotus_flower/
    plant_lotus_flower_head.glb, made by Tools/blender/river/prep_lotus_flower.py: stem cut off, ~5000 triangles,
    1 unit across, base at the origin) standing on the same S-shaped stem, at the same place, lean and width as
    the hand-built flower it replaces (its width is measured from the petals it would have had), turned by the
    same random angle the old petals started from. Buds and seed heads are still the hand-built ones;
  * the old flower is still built, drawing every random number in the same order, into the discard batch, so
    the main sequence and every leaf stay where they were (proved by rendering --set FLOWER_ASSET=False against
    a render from before the change: identical, Tools/diag/image_diff.py);
  * one mesh, one object per flower linking it; its material is the old flowers' (plain_material: laid flat by
    flatten(), light through the petals); its colours are made from FLOWER_INNER / OUTER / HEART and
    FLOWER_TIP_OUTER in the LOOK block (written as on screen, like FLAT_TONES);
  * --set FLOWER_ASSET=False gives the hand-built flowers back.

Seventh step, the generated bud and seed head (same way as the flower; assets from prep_lotus_bud.py and
prep_lotus_seed_head.py, which share lotus_prep.py with prep_lotus_flower.py):
  * every bud (flower(..., bud=True)) is the generated bud on the same stem, at the same place, lean and turn, as
    TALL as the hand-built bud (its width is mostly sepals, which the old bud did not have); BUD_SCALE on top;
  * every seed head on its own stem (seed_head(), not the stemless heart of an open flower, which is already in
    the discard batch with its flower) is the generated pod at the same place, upright as the cone was, as wide
    across the top as the cone's top; turned by an angle worked out from its position, not a random number;
  * the old ones are still built, drawing every random number as before, into the discard batch; no random
    number is drawn anywhere new (not from aux either: aux decides which pads are kept, so drawing from it here
    would move pads);
  * one mesh per kind, one linked object per head (place_heads); colours from the LOOK block by the asset's
    "_KIND" (bud: petal / sepal; seed head: body / rim / seed) and "_TIP"; buds use the flowers' material, seed
    heads the details' (which the old cones were in);
  * --set BUD_ASSET=False / SEED_ASSET=False give the hand-built ones back. All three off is the fifth version
    exactly (Tools/diag/image_diff.py: at most 1/255 from a render before any of this).

Eighth step, placing the heads by hand (hooks in the LOOK block; none draws a random number):
  * every generated head has a number, the order it was recorded in (F.., B.., S..); FLOWER_/BUD_/SEED_SKIP leave
    a head and its stem out, FLOWER_/BUD_MOVE move a head (and the top of its stem, whose foot stays) and scale it,
    HERO_FLOWERS / HERO_BUDS add heads by hand on stems whose bows come from where they stand;
  * --label-heads prints which heads cut through a leaf (a ball against a disc, rough) and, per camera, where each
    head is on screen and what stands in front of it, and writes <out>_<shot>_heads.csv and <out>_scene.json;
    --table-only skips the renders. Tools/diag/label_heads.py draws the labels on a render; Tools/diag/
    place_search.py finds the smallest move that clears a head (from the json);
  * all hooks empty is the seventh step exactly (1/255).

Tenth step, the water (Roma, 2026-11-14, of the colour reference Docs/art/reference/target_river_colour.jpg: "水波实际上是有
一点点 texture 的，并且有倒影"; LOOK block, "the reflection" and "the texture in the water"):
  * a painted reflection. Before each camera's picture the scene is rendered once more from that camera mirrored in the
    water (z -> -z; its picture mirrored left to right so it stays a proper camera), with the water hidden and every
    material cut away below REFL_CLIP_Z (a second ending of each material, linked only for this render). That render
    goes through its own small compositor (reflection_post: the same air, Kuwahara, a blur longer down than across, and
    copies dragged down and fading) into <out>_<shot>_reflection.exr; the water samples it at its own place on screen
    (Window coordinate, u mirrored), pushed sideways by ripple bands lying across the view. The reflection is repainted
    towards two colours of the water by its brightness (REFL_MONO: dark teal under the leaves, milky where the sky is),
    pulled to the water's own colour, and laid on more along the bank and further from the camera; mixed as on screen
    (gamma 2.2), not in linear light;
  * under it, soft cloud-like light and dark in the water's plane and a deeper band along the bank; over it, a few pale
    horizontal streaks on the camera's own axes. No highlights, no glints, no bump, no Fresnel;
  * tried and not used: EEVEE's ray-traced reflection is there on a glossy surface, but Shader to RGB (which flatten()
    reads the light with) does not see it, and a planar light probe gave nothing in a background render
    (Tools/diag/water_reflect_probe.py); flipping the finished picture about a line in the compositor is wrong for
    anything not standing on that line;
  * REFL 0 and the four WATER_CLOUD / SHORE_DEEP / STREAKS 0 give the ninth step exactly (no second render, no node
    added). Costs a second render per camera (REFL_RES, REFL_SAMPLES). With --blend, the saved water points at the last
    camera's reflection EXR.

Eleventh step, the grain on the water (Roma, 2026-11-14: "需要有一点那种颗粒（你看图）的那种 texture", "颗粒要更小一点",
chose mock-up F; LOOK block GRAIN_*):
  * fine pale specks inside soft horizontal bands, only on the water: water_grain(), the last thing in the compositor
    before the bloom (after the Kuwahara and the dry brush), masked by the water's Cryptomatte, lifting towards white as
    on screen. The specks are a white noise of GRAIN_DOT cells sampled GRAIN_SAMPLES^2 times per pixel and averaged (a
    speck smaller than a pixel is a paler pixel, as in F, not an aliased all-or-nothing dot);
  * GRAIN_WHERE "screen" pins them to the picture (as F); "surface" pins them to the water's world x, y (Position pass),
    each axis's cell taken at the two powers of two around GRAIN_DOT px of that pixel's reach on the water (worked out
    from the camera's height and distance) and blended, so they keep about one size on screen near and far;
  * in the material (paint_water(), GRAIN_STAGE "material", screen only) the specks survive EEVEE's 64 samples but the
    Kuwahara after it turns them into little curled smears, and without the Kuwahara the film filter and the brush's
    wobble still clump them: not used;
  * GRAIN 0 builds nothing: the tenth step exactly.

Twelfth step, the colour inside a leaf (Roma, 2026-11-14: "叶子里面要不要有一点青绿到柠檬绿；我需要跟我给你的 reference 图片很像",
of Docs/art/reference/target_river_colour.jpg; LOOK block LEAF_*, LEAF_TONES, AIR_COLOUR):
  * why the leaves came out a notch greyer than FLAT_TONES: the own colour reaching flatten() is exactly the number written
    (--debug-albedo: 0.15, 0.49, 0.42 in, 0.15, 0.49, 0.42 out); flatten() then took LIT_HUE (0.35) of the hue and
    saturation from the lit colour (warm sun, and the yellow-tinted light through the leaf), mixed in linear light, so a
    dark green's tiny red channel jumped (NEAR 0.05, 0.27, 0.18 -> 0.10, 0.27, 0.17; MID 0.24, 0.70, 0.58 -> 0.29, 0.70,
    0.56): every leaf yellower and less saturated, the darks most. The air (then pale warm yellow) added a little more
    with distance; the Kuwahara and the dry brush change nothing inside a flat block. LEAF_LIT_HUE (leaves and stems only)
    is 0 now: what is written is what is on screen, before the air. LIT_HUE still acts on everything else;
  * each leaf goes from its layer's deep colour round the navel, through its own FLAT_TONES tone, to its layer's light
    colour at the rim and on the side towards LEAF_LIGHT_DIR, along f = radial + side + lumpy noise + a per-leaf shift,
    with soft (LEAF_SOFT) edges. Still flat colour, no light in it. Each leaf's lean, strength and shift come from a hash
    of its navel (written by leaf() into the UV layers LeafA = navel x, y; LeafB = navel z, radius; LeafC = two hashes),
    not from rnd or aux: nothing moves. The veins are a paler line of whatever colour they cross (VEIN down to 0.3), the
    navel a small dark dot (LEAF_NAVEL), the rim only faintly pale (LEAF_RIM);
  * the air goes to AIR_COLOUR, the target's pale blue-green white, instead of the old pale yellow (the reflection's own
    render keeps the old air, so the water is not changed by it);
  * LEAF_GRAD 0, VEIN 1.3, VEIN_FINE 0.25, LEAF_LIT_HUE 0.35 and AIR_COLOUR (0.88, 0.95, 0.70) give the eleventh step
    (Tools/diag/image_diff.py).

Thirteenth step, the dark background, goldfish and ripples (Roma, 2026-11-14: "没问题，右边。我觉得加一点橙色的金鱼鱼群……
然后我觉得还需要涟漪"; LOOK block SKY_*, REFL_SKY, GOLDFISH*, HERO_FISH, RIPPLE*, WAKE*):
  * the dark-background leaf colours are the defaults; the sky the camera sees is a deep green (SKY_CAM, soft lighter
    masses SKY_MOTTLE) while the sky that lights the scene is unchanged, and the mirrored reflection camera sees the old
    pale sky (REFL_SKY, a world Value switched by render_reflection()), so the water is unchanged (at most 1/255);
  * goldfish: flat top-view silhouettes (drop body, forked fan tail, pectoral fins, feathered edge), a hair above the
    water (below REFL_CLIP_Z), colours as on screen from a table, in loose schools of their own random.Random; HERO_FISH
    put the ones each camera should see; they get no dry-brush teeth (BRUSH_KEEP_FLOWERS covers them);
  * ripples: broken concentric milky arcs with a darker line outside each, at the feet of the stems standing in water
    (stem() and hero_stem() note where they cross z = 0, drawing no random number), round the boat, the V of its wake,
    at the oars, where a goldfish touches the surface, and a few alone; with RIPPLES on the old ring() draws nothing;
  * GOLDFISH False and RIPPLES False give the picture without them (the old rings back), at most 1/255.

Fourteenth step, the wash inside a leaf (Roma, 2026-11-14: "reference 图片的细节不仅仅是荷叶颜色的渐变，而是有点油画颜色晕染的
感觉", Docs/art/reference/target_river_colour_leaves.png; Docs/art/PAINTERLY_RECIPE.md section 7; LOOK block WASH*,
RIM_LIGHT*, SHADE*):
  * wash(): over the twelfth step's grade (turned down by WASH_REPLACE), a few patches of colour from the layer's palette
    (WASH_PALETTES), in the leaf's own disc (its UV: angle round the navel, navel to rim), pushed by a domain warp so the
    edges flow: a ring round the navel (clear on one side, bled out on the other), fans between veins (some slices painted,
    each from a clear edge to a bled one) and one wide stroke laid across with ragged sides (now and then warm ochre).
    Which, how many, which colours, which way the clear edge faces: hashes of LeafC, no random number drawn. The pads are
    leaves too and get the same with their own palette; the framing darks and the far wall only a little (WASH_LAYER);
  * RIM_LIGHT: a paler yellow-green stretch of rim on the side towards LEAF_LIGHT_DIR, its width and its gaps varying
    slowly along the rim;
  * SHADE: deeper where another leaf lies close over this one. Read from EEVEE's AO node (SHADE_SOURCE "ao"), which is
    soft by nature (but screen-space: a leaf off the picture does not darken anything). The other way, "sun" (the shadow
    of a wide sun lighting only the leaves, by light linking, Tools/diag/eevee_light_link_probe.py), works but in this
    canopy almost every leaf is in shade and the lit ones are big bright islands (a reading of 0.45 or 1, little between):
    it would make sun-dapples, not "under another leaf", so it is not the default;
  * WASH 0, RIM_LIGHT 0 and SHADE 0 build nothing: the thirteenth step exactly (Tools/diag/image_diff.py, 1/255).

Fifteenth step, closer to the leaves of the colour reference (Roma, of the fourteenth: "非常不错"; LOOK block, "fifteenth step"):
  * WASH_MAIN: one main deep-teal fan per big leaf (LOW, MID, TALL), centred where WASH_MAIN_DIR (up, a little along the
    stream) points on that leaf (leaf() works this out from the leaf's own rotation and writes it to the UV layer LeafD:
    no random number), turned a little per leaf, clear on one side and bled on the other, solid from the navel out; the
    other patches on such a leaf are WASH_MAIN_DIM weaker;
  * RIM_LAYERED: the pale rim's width, strength and colour by layer (RIM_LAYERS: wide lemon on the high leaves and the pads),
    reaching further round the rim, and on the underside too (RIM_UNDER: from the boat most high leaves are seen from below,
    and the fourteenth step's rim was only on the upper face, which is why it hardly showed);
  * WASH_HUE_GREEN / WASH_DEEP_PULL: the hue jitter only towards green, and the deepest palette colour pulled to the
    target's deep teal (it was jittering into blue);
  * PAD_WASH: the pads' own palette (olive, yellow-green, warm yellow), more slices, a stroke on every pad, often warm;
  * WASH_TEXTURE: a low noise on the value, streaky from the navel out, a few per cent (not specks);
  * every one of them 0 is the fourteenth step exactly (1/255).

Sixteenth step, the sunlight that gets in (Roma, 2026-11-14: "似乎现在没有阳光（没有光线打进来）对吗？" then "光斑和被照透的叶子要做，
我要看效果"; LOOK block SUN_*; Docs/art/PAINTERLY_RECIPE.md section 8). Painted light on the flat paint, no shading:
  * build_sun_map(): every leaf of LEAVES as a disc (SUN_OCC_SHRINK of its radius) projected along SUN_DIR onto z = 0 and
    rasterised (numpy) into a 0.1 m map; the gaps inside the canopy, not too small, cut into spot-sized pieces by a value
    noise of its own (numpy, SUN_SEED: rnd and aux are never touched) and blurred soft, are the patches; the highest leaf
    over each spot is kept too. Saved as <out>_sunmap.exr (and <out>_sunmap.png to look at) and sampled by the water, the
    pads, the bank and the low and middle leaves at their world position projected the same way;
  * a lit-through leaf (TALL, some MID): seen against the sun or in its direction (SUN_THROUGH_STRICT), facing it enough,
    nothing higher over its navel towards the sun, picked by its hash; it goes to SUN_THROUGH_COLOUR keeping a little of its
    wash, its veins turn darker, and a higher leaf's shade shows through softly. leaf() writes the leaf's normal (LeafE,
    LeafD.y) for this;
  * true gaps only (SUN_SPOTS 0 is the default): with discs at full size almost nothing is open along a 45-degree sun and the
    patches fell where no camera sees them; painted spots where nothing is directly overhead (SUN_SPOTS) gave nothing either,
    the stream is roofed over seen from straight above;
  * SUN_PATCH 0 and SUN_THROUGH 0 build nothing: the fifteenth step exactly (1/255).

Twenty-first step, round leaves that do not cut through one another (Roma, 2026-11-15: "有一些荷叶其实有点穿膜……荷叶片现在感觉它
钝钝的……没有那个圆弧的感觉……圆润的效果很重要"; LOOK block LEAF_ROUND, LEAF_NOTCH_ROUND, LEAF_MOVE, LEAF_SKIP):
  * LEAF_ROUND samples the same outline finer (120 points round and 10 rings instead of 40 and 6; the 17-fold ripple of the rim
    was sampled at 2.4 points a wave, a zigzag of corners), and rounds the lips of the pads' notch. Same random numbers;
  * every leaf() call has a number (LEAF_N, the drawing order, discarded ones included); LEAF_MOVE moves / tilts a leaf (a
    standing leaf's stem keeps its foot and goes to the moved navel), LEAF_SKIP draws it (and its stem and vine) into the
    discard batch. --leaf-table writes <out>_leaves.json (every leaf a disc, every stem, the cameras) and stops;
    Tools/diag/leaf_untangle.py finds leaves and stems cutting through leaves, which a camera sees (with the leaves in front
    of it checked), and works out moves; Tools/diag/apply_leaf_moves.py puts them into the LOOK block;
  * LEAF_ROUND 0 and both hooks empty is the twentieth step (1/255, a few pixels of render noise).

Twenty-second step, no corners, no cuts, clean edges (Roma, 2026-11-15: "边缘有种不平整的感觉，请改掉，变得跟参考图一样边缘干净，分明一
点"; the art director: the big points and the near cuts were still there; LOOK block LEAF_FAR_FACE, LEAF_FOLD_SOFT, BRUSH_TEETH,
BRUSH_WOBBLE, LEAF_MOVE's sixth number, BUD_MOVE):
  * most of the points were cuts (two leaves meeting in a straight line, pointed at both ends); the rest were leaves seen edge
    on: the far wall stood facing across the stream, so from the cameras, which look up it, its leaves were thin dark spikes
    (LEAF_FAR_FACE turns them part of the way down the stream), and a folded rim stood up in a crease (a spike from the side,
    a triangle from below; LEAF_FOLD_SOFT makes it a low curl from the navel, wider round the rim);
  * --id-pass renders, per camera, which leaf / stem / head every pixel shows and how far (<out>_<shot>_id.npy, Cycles, one
    sample): Tools/diag/leaf_seams.py finds where two of them meet at one depth, the cuts a camera really sees. --leaf-table
    also writes every leaf's mesh (<out>_leafmesh.npz); Tools/diag/leaf_fix.py (in Blender, BVH trees of the real meshes)
    clears each seen cut with the change that moves the leaf's outline least on screen, and adds no other clash (or, second
    choice, none with anything the cameras see); --probe lists the choices for a pair, for the ones done by hand;
  * a moved leaf keeps its own wash (its hash comes from where it stood before LEAF_MOVE);
  * the bristle teeth off (BRUSH_TEETH 0), and the slow wobble too (it moved whole pixels: little stairs along long edges).

Twentieth step, the darks under the leaves (Roma, 2026-11-15, of target_river_colour_darks_marked.png; LOOK block DARK*): the leaves
are the flat paint again (FORM 0, LIGHT 0); build_dark_map() keeps, straight down, the height of the highest leaf plane over every
spot, and dark_apply() pushes whatever is lower than that to DARK_COLOUR with the clear curved edge of the leaf above: stems,
grass, the bank, the low leaves and the water (to DARK_WATER_COLOUR, lower leaves only); a leaf only from leaves close over it
(DARK_REACH) unless it is low; the top leaves stay bright. The background back to deep forest green (FAR, AIR_COLOUR, the depth to
LIGHT_DEPTH_COLOUR, SKY_CAM dark). DARK 0 builds nothing.

Nineteenth step, form (Roma, 2026-11-15: "现在有点太平了……我认为有光应该让场景更加的立体"; LOOK block FORM*): flatten() cuts
the real light (sun, sky, the leaves' shadows, the light through them) into four bands again (FORM_CUTS, FORM_LEVELS: value, hue
and saturation of the surface's own colour, deep and cool below, warm on top), their edges pushed by a slow world noise, as Roma's
lotus_river.blend does (LOOK_STUDY.md); the sun is FORM_SUN_ANGLE wide so small shadows fade below the cuts (the shadows stay in
blocks); the water takes the leaves' shadows (FORM_WATER_SHADE); the painted stand-ins for light step back by (1 - FORM).
FORM 0 builds nothing new: the eighteenth step.

Eighteenth step, the light redone (Roma, 2026-11-15: "我觉得光线的氛围感还是不对（我甚至都没意识到光线）？没有这种透亮的感觉",
Docs/art/reference/target_river_light.png; LOOK block LIGHT*; PAINTERLY_RECIPE.md section 8): light_faces() makes every face
the camera sees either lit through (it faces away from the sun, by the leaf's own normal: the layer's LIGHT_TRANS, dark veins,
a bright rim, a higher leaf's soft shade showing through) or sky-lit (cooler, a few pale strokes of sky light); the compositor
pushes things to a dark cool teal with depth (LIGHT_DEPTH, by the Z pass) and blurs the distance (LIGHT_BLUR); the far wall
goes deep teal (LIGHT_FAR_TONE); LIGHT_ROOF adds high leaves over the stream from their own random sequence; stems are two
flat tones (LIGHT_STEM), sunward grass blades bright (LIGHT_GRASS). The patches on the water and the picked lit-through
leaves (SUN_THROUGH, HERO_THROUGH) are off. All LIGHT* 0 with SUN_PATCH_WATER 0.55, SUN_THROUGH 0.9 and AIR_COLOUR
(0.10, 0.34, 0.27) give the seventeenth step (1/255; a few pixels of render noise).

Seventeenth step, the sunlight made readable: the patches' edge is a narrow soft edge pushed about by a small noise of its
own (SUN_PATCH_CUT, SUN_PATCH_SOFT, SUN_PATCH_BLOB_EDGE, SUN_PATCH_RAG*; the sixteenth step's wide soft ramp read as a warm
haze), the patches on the water are a whiter warm (SUN_PATCH_WATER_COLOUR), HERO_SUN adds patches by hand (into the map, same
edge) and HERO_THROUGH makes chosen leaves lit through (by their navel). Tools/diag/sun_place.py checks a spot for a gap
towards the sun. Old values and empty lists give the sixteenth step (boat at 1920: 5 pixels over 1/255, at the dog's edge).

    bash Tools/cli/blender.sh --background --python Tools/blender/river/scene_layers.py -- --out <abs>/Logs/previews/river_flat --size 1920 --blend <abs>/blender_river/river_layers.blend
    --flat 0         the fourth version's shading (content switches and the lower bank still apply; add
                      --set BANK_LIFT=1.0 --set PAD_KEEP=1.0 --set "PAD_CLEAR=(0,0,0)" --set SHOW_STONES=True ... for v4 whole)
    --steps N         values of light per surface        --patches X   brush patches at full flatness
    --set NAME=VALUE  any number in the LOOK block       --shots side  one camera only (fast to iterate)
    --debug-light     the light before it is cut, grey   --debug-albedo  each surface's own colour
"""
import argparse
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

# ================================================================ the LOOK (fifth version): every number to tune
# -- flatness: how the light is laid on
FLAT = 1.0              # 0 = the fourth version's shading exactly; 1 = flat paint. In between blends the two.
STEPS = 2               # how many values of light a surface can have (2 = lit/shadow, 3 = lit/turned/shadow). More = rounder, more 3D.
CUT_LO, CUT_HI = 0.3, 1.4       # where the light is cut: STEPS-1 cuts spread evenly between these, in multiples of the
                                # surface's own colour (see --debug-light). Lower = more of the picture in the lit steps.
LIGHT_LO = 1.0         # the darkest step, as a multiple of the surface's own colour (up = shadows paler, down = shadows deeper)
LIGHT_HI = 1.0         # the brightest step (up = lit faces and leaves against the sun brighter, down = flatter, duller)
TOP_WARM = 0.0         # how far the brighter steps lean to WARM_TINT (the top step fully, the middle half; 0 = not at all)
WARM_TINT = (1.0, 1.0, 0.62)        # multiplied into the brightest step (less blue = yellower)
FLAT_SAT = 1.0         # saturation multiplier of the flat colour (up = more saturated; the target is a little muted)
LIT_HUE = 0.35          # how much of the hue comes from the lit colour (1: warmed by the sun and the yellow light through
                        # the leaves, the near darks go olive) or the surface's own colour (0: the near darks stay blue-green)
TONE_FLAT = 1.0         # how far each leaf/stem/blade's own colour is one tone (1) rather than the old vertex gradient (0); scaled by FLAT
BLOOM = 0.0             # glow round the brightest things, at full flatness (v4: 0.6). The target has none: it washes a
                        # yellow-green haze over the darks in front
AIR = 0.6               # how far the distance goes into the pale warm air (v4: 0.80; down = the far wall keeps its colour)
# -- what is inside a leaf (each one blends from the old value at FLAT 0 to this one at FLAT 1)
VEIN = 0.3              # contrast of the pale veins (0 = none, 1 = as in v4, up to ~1.4 = whiter; the eleventh step had 1.3,
                        # the target's veins are faint: 0.4..0.7)
VEIN_FINE = 0.2         # the fine veins near the rim and the forks, relative to the main veins (0 = only the main ones)
PATCHES = 0.0          # strength of the brush patches and streaks (1 = v4; 0 = each leaf one clean colour)
NAVEL_SHADE = 0.0       # the darkening towards the navel (1 = v4, 0 = none)
UNDER_RUST = 0.0        # how far a leaf's underside goes to rust (1 = v4; the target's undersides are green)
# each layer's tones for the flat look (sRGB, as on screen before light): index for index they replace the v4 palette
# lists below (PAD, NEAR, LOW, MID, TALL, FAR, STEM), blended in by FLAT x TONE_FLAT. Taken from the target: slate
# blue-green in front, sage in the middle, pale yellow-green where the sun comes through; stems dark blue-green.
# (The step of light multiplies these: lit-through leaves show brighter and yellower than the number here.)
FLAT_TONES = {      # (2026-11-14: sampled from Roma's colour reference, Docs/art/reference/target_river_colour.jpg: emerald and
                    # teal leaves, lime where it is brightest, deep forest green darks, no gold, no slate blue. Version "G".)
    "NEAR": [(0.07, 0.29, 0.21), (0.10, 0.33, 0.24), (0.05, 0.27, 0.18)],
    "LOW": [(0.16, 0.60, 0.53), (0.19, 0.64, 0.53), (0.14, 0.56, 0.50), (0.20, 0.62, 0.48)],   # (twelfth step: were
            # (0.15, 0.49, 0.42) ..: the big leaves in front of the side and close cameras are these, and the target's are
            # teal and emerald at a value of 0.6..0.8)
    "MID": [(0.27, 0.76, 0.56), (0.21, 0.65, 0.54), (0.30, 0.78, 0.50), (0.24, 0.70, 0.58)],
    "TALL": [(0.44, 0.84, 0.34), (0.52, 0.87, 0.38), (0.40, 0.82, 0.40), (0.60, 0.89, 0.40)],
    "FAR": [(0.07, 0.30, 0.20), (0.09, 0.34, 0.22), (0.05, 0.27, 0.18), (0.10, 0.36, 0.25)],   # (dark-background version)
    "PAD": [(0.62, 0.78, 0.42), (0.68, 0.82, 0.44), (0.74, 0.86, 0.46), (0.58, 0.76, 0.44)],
    "STEM": [(0.57, 0.68, 0.31), (0.15, 0.37, 0.27), (0.10, 0.30, 0.22), (0.62, 0.72, 0.34), (0.45, 0.40, 0.22)],
    # (twelfth step, stems: the target's ochre stems are yellower and a little greener, 0.55..0.60, 0.64..0.72, 0.29..0.34,
    # were (0.56, 0.62, 0.28) and (0.62, 0.66, 0.30); its dark ones 0.21, 0.37, 0.29. A standing leaf's stem is one of the
    # first four, half ochre, half dark, as in the target; the fifth is the old leaves' brown)
}
# -- the colour inside a leaf (twelfth step; Roma, 2026-11-14: "叶子里面要不要有一点青绿到柠檬绿；我需要跟我给你的
# reference 图片很像", Docs/art/reference/target_river_colour.jpg). Still flat paint, no light in it: each leaf goes from a
# deeper, bluer colour round the navel, through its own tone (FLAT_TONES), to a brighter, yellower colour at the rim and on
# one side, the side towards LEAF_LIGHT_DIR (up and towards the sun, so the picture reads as lit from one way, but it is
# only colour). The boundary is pushed about by a slow lumpy noise and each leaf has its own lean, strength and shift
# (from its navel's position, never from a random draw), so no two leaves are alike and none is a target of rings.
# The field:  f = LEAF_RADIAL x (navel 0 .. rim 1) + LEAF_SIDE x k x (-1 away .. +1 towards LEAF_LIGHT_DIR)
#               + LEAF_NOISE x (lumpy noise, -1..1) + LEAF_SHIFT x (per leaf, -0.5..0.5)
# dark below LEAF_DARK_AT, own tone between, light above LEAF_LIGHT_AT, each edge LEAF_SOFT wide (in f).
LEAF_GRAD = 0.9         # how far the deep and light colours are reached (0 = off: the eleventh step exactly; 1 = the table's
                        # colours in full). 0.4 weak, 0.7 medium, 1.0 strong
LEAF_SOFT = 0.11        # softness of the two edges, in units of f (0.02 = hard: two or three flat blocks; 0.15 = soft-edged
                        # blocks; 0.3+ = wet-in-wet, everything melts)
LEAF_RADIAL = 1.0       # weight of navel-to-rim (up = more a ring round the navel; 0 = only the side and the noise)
LEAF_SIDE = 0.55        # weight of the side towards LEAF_LIGHT_DIR (up = more "half teal, half lime" leaves)
LEAF_SIDE_VARY = 0.7    # how much the side's weight varies leaf to leaf (0 = every leaf the same; 1 = some leaves none at all)
LEAF_LIGHT_DIR = (-0.18, 0.86, 0.9)     # world direction the light colour gathers towards (normalised; +y = the boat's way,
                                        # the sun is at (-0.18, 0.86, 0.47); +z = up)
LEAF_DIR_JITTER = 0.6   # how far each leaf's direction is turned from LEAF_LIGHT_DIR (0 = all alike; 1 = up to ~45 degrees)
LEAF_NOISE = 0.33       # weight of the lumpy noise (0 = clean geometric bands; 0.5+ = blotchy, camouflage)
LEAF_NOISE_SCALE = 1.6  # size of the lumps: noise cells per leaf radius (up = smaller, busier lumps)
LEAF_SHIFT = 0.3        # per-leaf shift of the whole field (up = some leaves mostly deep, others mostly light)
LEAF_DARK_AT = 0.35     # f below which the deep colour takes over (up = more of each leaf deep)
LEAF_LIGHT_AT = 0.85    # f above which the light colour takes over (down = more of each leaf light)
LEAF_NAVEL = -0.5       # the navel's dot: negative = a dark dot (the target's), positive = a pale one (the old look), 0 = none
LEAF_RIM = 0.25         # the thin pale rim (0 = none; the eleventh step had 0.5)
LEAF_UNDER_VEIN = 0.3   # how dark the veins on a leaf's underside go (the eleventh step: 1)
LEAF_OCHRE = 0.0        # ochre on the lower rim of a leaf's underside, as the target shows here and there (0 = off; 0.6 = clear)
LEAF_OCHRE_COLOUR = (0.78, 0.55, 0.26)
LEAF_LIT_HUE = 0.0      # LIT_HUE for the leaves and stems only (LIT_HUE itself stays for everything else). At 0 the colour
                        # written is the colour on screen (before the air); the eleventh step used LIT_HUE's 0.35, which took
                        # a third of the hue and saturation from the warm lit colour: every green one notch greyer and
                        # yellower, the darks most (0.05, 0.27, 0.18 -> 0.10, 0.27, 0.17)
# each layer's deep and light colour (as on screen); the own tone between them is the leaf's FLAT_TONES entry. The
# old leaves (rust, hanging) get none.
LEAF_TONES = {
    # (the dark-background version, Roma 2026-11-14: "没问题，右边": the far wall deep forest green, as in the target)
    "NEAR": [(0.03, 0.22, 0.16), (0.11, 0.38, 0.28)],      # the darks framing the picture: barely moving
    "LOW": [(0.10, 0.48, 0.42), (0.27, 0.77, 0.56)],       # the leaves underneath: deep teal to emerald
    "MID": [(0.14, 0.58, 0.48), (0.46, 0.85, 0.44)],       # the big middle leaves: teal, emerald, fresh green
    "TALL": [(0.30, 0.74, 0.44), (0.74, 0.92, 0.46)],      # high and behind: green, fresh green, lemon
    "FAR": [(0.04, 0.24, 0.16), (0.12, 0.40, 0.26)],       # the far wall: deep forest green, the dark behind everything
    "PAD": [(0.56, 0.74, 0.40), (0.80, 0.90, 0.48)],       # on the water: olive to yellow-green
}
# -- the wash inside a leaf (fourteenth step; Roma, 2026-11-14: "reference 图片的细节不仅仅是荷叶颜色的渐变，而是有点
# 油画颜色晕染的感觉", Docs/art/reference/target_river_colour_leaves.png; Docs/art/PAINTERLY_RECIPE.md section 7). Over the
# deep -> own -> light grade, each leaf gets a few patches of colour from its layer's palette, like strokes of wet paint:
# in its own disc coordinates (navel at the centre, rim at 1), pushed about by a domain warp so the edges flow, and each
# with one edge clear and the other bled out. Three kinds: fans (the slice between two veins), a ring round the navel,
# and one wide stroke laid across. Which kinds, how many, which colours and which way the clear edge faces all come
# from the leaf's own hashes (LeafC): no random number is drawn. All 0 = the thirteenth step exactly.
WASH = 0.9              # opacity of the patches (0 = off; 0.5 = a glaze over the grade; 1 = the palette colours in full)
WASH_LAYER = {"NEAR": 0.25, "LOW": 1.0, "MID": 1.0, "TALL": 0.9, "FAR": 0.4, "PAD": 1.0}  # per layer, times WASH (the
                        # framing darks and the far wall keep almost still)
WASH_REPLACE = 0.2      # how far the twelfth step's smooth deep -> own -> light grade under the patches is turned down to the
                        # leaf's own tone (0 = all of it under the patches; 1 = none: the patches alone make the variation)
WASH_WARP = 0.18        # how far the domain warp pushes the shapes, in leaf radii (0 = geometric fans and rings; 0.4+ = marbled)
WASH_WARP_SCALE = 1.5   # size of the warp's swirls: noise cells per leaf radius (up = smaller, busier wobble of the edges)
WASH_HARD = 0.05        # width of the clear edge, as a share of a patch across (0.01 = a knife edge; 0.15 = soft on both sides)
WASH_BLEED = 0.75       # width of the bled edge, as a share of a patch across (up = the colour fades over more of the patch)
WASH_FANS = 7           # slices round a leaf (each leaf has this to this + 3; up = narrower fans)
WASH_FAN_FILL = 0.35    # share of the slices that are painted (the rest show the grade beneath)
WASH_FAN_REACH = (0.55, 1.0)        # how far out from the navel a fan reaches, in radii (per leaf between the two)
WASH_RING = 0.8         # share of leaves with a ring round the navel
WASH_RING_R = 0.42      # the ring's radius, in leaf radii (per leaf x 0.7 .. 1.3)
WASH_STROKE = 0.6       # share of leaves with a wide stroke across
WASH_STROKE_W = 0.55    # the stroke's width, in leaf radii (per leaf x 0.7 .. 1.3)
WASH_RAGGED = 0.5       # how ragged the stroke's sides are (a noise stretched along it; 0 = straight sides)
WASH_HUE = 0.02         # hue jitter of each patch (0..1 is the whole colour wheel; 0.03 = a slight lean, 0.08 = colourful)
WASH_WARM = (0.76, 0.64, 0.28)      # the warm ochre a few leaves carry (as on screen)
WASH_WARM_SHARE = 0.07  # share of leaves whose stroke is the warm ochre (0 = none)
WASH_PALETTES = {       # each layer's palette, deep to light (as on screen), sampled from target_river_colour_leaves.png
    "NEAR": [(0.03, 0.22, 0.16), (0.05, 0.27, 0.21), (0.08, 0.32, 0.25), (0.06, 0.30, 0.25)],
    "LOW": [(0.06, 0.44, 0.42), (0.12, 0.56, 0.54), (0.18, 0.64, 0.56), (0.24, 0.76, 0.58), (0.30, 0.74, 0.48)],
    "MID": [(0.12, 0.56, 0.55), (0.18, 0.63, 0.56), (0.24, 0.77, 0.58), (0.36, 0.79, 0.47), (0.52, 0.86, 0.38)],
    "TALL": [(0.32, 0.76, 0.42), (0.45, 0.87, 0.33), (0.52, 0.87, 0.31), (0.61, 0.88, 0.37), (0.76, 0.92, 0.50),
             (0.86, 0.97, 0.60)],
    "FAR": [(0.04, 0.24, 0.16), (0.07, 0.30, 0.21), (0.09, 0.34, 0.26), (0.06, 0.28, 0.24)],
    "PAD": [(0.49, 0.68, 0.42), (0.56, 0.74, 0.44), (0.64, 0.77, 0.48), (0.71, 0.89, 0.49), (0.72, 0.77, 0.44),
            (0.80, 0.80, 0.44)],
}
# the pale rim on the lit side (replaces nothing: LEAF_RIM's thin ring all round stays as it is)
RIM_LIGHT = 0.55        # how far that stretch of the rim goes to its pale yellow-green (0 = off)
RIM_LIGHT_W = 0.07      # its width, in leaf radii (varies 0.4 .. 1.6 times this along the rim)
RIM_LIGHT_FROM = 0.15   # how far round the rim it reaches: on the side facing LEAF_LIGHT_DIR above this (-1 = all round, 0.5 = a short stretch)
RIM_LIGHT_GAPS = 0.35   # share of that stretch broken off (0 = unbroken)
RIM_LIGHT_COLOUR = (0.88, 0.96, 0.56)  # mixed half-and-half with the layer's lightest palette colour
# the deeper colour where a leaf lies under another (its shadow, from a sun of its own with a wide angle, lighting only the
# leaves: light linking. The leaves' colour does not depend on light otherwise (LEAF_LIT_HUE 0, LIGHT_LO = LIGHT_HI), so
# taking the main sun off them changes nothing else; nothing but the leaves sees the new sun)
SHADE = 0.5             # how far the shaded part goes to the layer's deepest palette colour (0 = off, builds nothing)
SHADE_SOURCE = "ao"     # what "lies under another leaf" is read from: "ao" (EEVEE's ambient occlusion node within SHADE_AO_DIST:
                        # soft by nature, but screen-space) or "sun" (the shadow of a wide sun of the leaves' own, below)
SHADE_AO_DIST = 3.0     # metres: how near another leaf must be to darken this one ("ao")
SHADE_ANGLE = 30.0      # degrees: the leaves' sun's size (up = softer, wider shadow edges; 1.5 = the main sun's hard edge)
SHADE_RANGE = (0.80, 0.98)          # the reading fully under another leaf and fully open ("ao": EEVEE's AO is weak, most of a
                                    # leaf reads 0.95..1, overlaps 0.75..0.9; "sun": about (0.45, 1.0), see SHADE_DEBUG)
SHADE_DEBUG = False     # True = leaves show their shadow reading in grey (for setting SHADE_RANGE)
# -- fifteenth step (Roma, of the wash: "非常不错"; the next steps towards target_river_colour_leaves.png). Each is 0 = off,
# building nothing: the fourteenth step exactly.
# 1. one main deep fan per big leaf: in the target most big leaves have one slice of deep teal above the navel (towards
# the top and back of the leaf as seen), the strongest thing in the leaf; everything else in it is weaker
WASH_MAIN = 0.9         # how far the main fan goes to the layer's deepest palette colour (0 = off; 1 = fully)
WASH_MAIN_SHARE = 0.85  # share of leaves that have it (NEAR and FAR never: WASH_MAIN_LAYERS)
WASH_MAIN_LAYERS = ("LOW", "MID", "TALL")
WASH_MAIN_DIR = (0.0, 0.4, 1.0)     # world direction the fan points (up, and a little along the stream, away from the boat)
WASH_MAIN_TURN = 0.08   # how far each leaf's fan is turned from that, in turns (0 = exactly; 0.08 = up to ~30 degrees)
WASH_MAIN_W = 0.13      # its half width, in turns (0.13: ~95 degrees across, two or three slices)
WASH_MAIN_HARD = 0.04   # its clear edge (share of its width), on one side
WASH_MAIN_BLEED = 0.7   # its bled edge (share of its width), on the other
WASH_MAIN_REACH = 0.75  # how far out it is solid, in radii; it bleeds out over WASH_MAIN_FADE beyond (towards the rim)
WASH_MAIN_FADE = 0.3
WASH_MAIN_DIM = 0.45    # on leaves with a main fan, how much weaker the other patches are (0 = as before; 1 = gone)
# 2. the pale rim by layer: wide and bright on the pale leaves high up and on the pads, narrower lower down. Per layer:
# (width x RIM_LIGHT_W, strength x RIM_LIGHT, colour as on screen). RIM_LAYERED blends from the fourteenth step's one rim (0)
# to this table (1). (FAR is the dark wall now: a bright rim there would break the dark frame, so it stays thin and dim)
RIM_LAYERED = 1.0
RIM_LAYERED_FROM = -0.3 # with RIM_LAYERED, how far round the rim it reaches (as RIM_LIGHT_FROM; the fourteenth step's 0.15 left
                        # only a short stretch, rarely seen; -1.5 = all round, which reads as an outline)
RIM_LAYERED_GAPS = 0.2  # with RIM_LAYERED, its gaps (as RIM_LIGHT_GAPS)
RIM_UNDER = 0.8         # with RIM_LAYERED, how much of it shows on a leaf's underside too (most high leaves are seen from below)
RIM_LAYERS = {
    "TALL": (2.8, 1.5, (0.93, 0.98, 0.56)),
    "PAD": (2.0, 1.3, (0.90, 0.94, 0.55)),
    "MID": (1.5, 1.1, (0.62, 0.92, 0.52)),
    "LOW": (0.8, 0.8, (0.40, 0.84, 0.56)),
    "NEAR": (0.5, 0.4, (0.14, 0.42, 0.30)),
    "FAR": (0.6, 0.4, (0.16, 0.46, 0.32)),
}
# 3. the hue jitter only towards green (the deepest teal plus a jitter towards blue read as blue patches)
WASH_HUE_GREEN = 1.0    # 0 = either way (fourteenth step); 1 = only towards green
WASH_DEEP_PULL = 0.6    # how far each palette's deepest colour is pulled to WASH_DEEP_TEAL (0 = as in WASH_PALETTES)
WASH_DEEP_TEAL = (0.13, 0.57, 0.52) # the target's deep teal, sampled (0.12..0.14, 0.56..0.60, 0.52..0.55)
# 4. the pads' own wash (the target's pads: olive, yellow-green and warm yellow in a few clear blocks)
PAD_WASH = 1.0          # 0 = the pads as the other leaves; 1 = their own settings below in full
PAD_PALETTE = [(0.50, 0.66, 0.36), (0.60, 0.75, 0.42), (0.70, 0.86, 0.46), (0.78, 0.90, 0.50), (0.80, 0.78, 0.42),
               (0.86, 0.80, 0.44)]
PAD_FAN_FILL = 0.55     # more of the slices painted
PAD_STROKE = 1.0        # every pad has a wide stroke
PAD_WARM_SHARE = 0.3    # share of pads whose stroke is warm yellow (PAD_WARM)
PAD_WARM = (0.84, 0.78, 0.40)
PAD_WARP = 0.3          # cloudier edges
PAD_K = 1.0             # opacity of the pads' patches (replaces WASH x WASH_LAYER)
# 5. the paint's own unevenness inside a patch: a low, radial streaky noise on the value. Not specks
WASH_TEXTURE = 0.05     # amplitude, as a share of the value (0.03..0.06 asked; 0 = off)
WASH_TEXTURE_SCALE = (5.0, 1.2)     # its frequency round the leaf and along the radius (round >> along = streaks from the navel)
# -- the sunlight that gets in (sixteenth step; Roma, 2026-11-14: "似乎现在没有阳光（没有光线打进来）对吗？" then "光斑和被照透
# 的叶子要做，我要看效果"). Painted light, not shading: the picture stays flat. Both come from one map worked out in Python
# from the leaves themselves (LEAVES: each leaf as a disc): every leaf above SUN_OCC_Z is projected along SUN_DIR onto the
# ground plane, so a pixel of the map says whether the sun reaches that spot (and how high the highest leaf over it is).
# Every one of these 0 builds nothing: the fifteenth step exactly.
SUN_DIR = None          # world direction towards the light (None = LEAF_LIGHT_DIR: up and ahead of the boat)
SUN_MAP_RES = 0.1       # metres per pixel of the map
SUN_MAP_BOX = (-55.0, 55.0, -50.0, 145.0)   # x0, x1, y0, y1 of the map in metres (after projection)
# 1. patches of sun through the gaps: on the water, the pads, the bank and the low and middle leaves
SUN_PATCH = 0.0         # overall strength (0 = off)
SUN_OCC_Z = 2.6         # metres: leaves whose navel is above this cast the patches' shade (lower ones, the darks in front,
                        # the low skirt, do not: the low leaves would shade themselves)
SUN_OCC_SHRINK = 0.8    # each leaf casts shade as a disc this much of its radius (cupped, waved and folded, it covers less than
                        # its flat disc; up = fewer, smaller gaps)
SUN_GAP_MIN = 0.3       # metres: gaps narrower than about twice this give no patch (up = only the bigger holes, fewer patches)
SUN_CANOPY = 3.5        # metres: radius over which "is this under the canopy" is judged (a gap counts only inside the
                        # canopy: out in the open the whole stream is in sun, which in flat paint is just its colour)
SUN_CANOPY_RANGE = (0.3, 0.6)       # canopy cover (0..1 within SUN_CANOPY) from which a gap starts to count, and fully counts
SUN_PATCH_SOFT = 0.05   # metres: blur of the finished patches (their soft edge; 0.05 = a narrow soft edge, 0.15 = the
                        # sixteenth step's, read as a warm haze on the water; 0.6 = melting)
SUN_PATCH_CUT = (0.46, 0.54)        # where the patch field is cut into patch / no patch (the sixteenth step's (0.35, 0.6) was a wide
                                    # soft ramp; narrower = a clearer edge)
SUN_PATCH_BLOB_EDGE = 0.03  # softness of the noise that breaks the gaps into pieces (the sixteenth step: 0.08, a soft fall-off
                            # inside each gap; down = the pieces have edges)
SUN_PATCH_RAG = 0.12    # how far a small noise pushes each patch's edge in and out (0 = smooth outlines, which with a crisp edge
                        # read as stickers; 0.25 = torn)
SUN_PATCH_RAG_SIZE = 0.6  # metres: size of those bumps
SUN_PATCH_COVER = 0.45  # share of the candidate patches kept, by a slow blob noise of its own (down = fewer patches)
SUN_PATCH_BLOB = 1.8    # metres: size of that blob noise
SUN_GAPS = 1.0          # (a) weight of the true gaps (projected along the sun; few, and mostly where no camera sees them)
SUN_SPOTS = 0.0         # (b) weight of the painted spots, wherever no leaf is directly overhead (in this canopy, seen along a
                        # 45-degree sun, almost everything is shaded: the true gaps alone are hardly seen from any camera)
SUN_SPOT_SIZE = 1.6     # metres: size of a painted spot (the noise cell; spots come out ~0.5..2.5 m)
SUN_SPOT_THR = 0.66     # noise threshold for a spot (up = fewer, smaller spots)
SUN_SPOT_ZONE = (0.15, 0.5) # leaf cover directly overhead (within ~0.6 m) from which a spot fades, and is gone
SUN_SEED = 4242         # its own random sequence (numpy), never rnd or aux
SUN_PATCH_WATER = 0.0   # how far a patch on the water goes to SUN_PATCH_WATER_COLOUR (the reflection fades under it with it)
SUN_PATCH_WATER_COLOUR = (1.0, 0.98, 0.86)    # a lit surface, whiter and a touch warmer than the water (the sixteenth
                                              # step's (1.0, 0.96, 0.70) read as sand showing through)
SUN_PATCH_LEAF = 0.8    # how far a patch on a leaf goes to its colour, half the layer's lightest, half SUN_PATCH_LEAF_COLOUR
SUN_PATCH_LEAF_COLOUR = (0.98, 0.98, 0.55)
SUN_PATCH_LEAF_LAYERS = ("LOW", "MID", "PAD")
SUN_PATCH_BANK = 0.7    # how far a patch on the bank goes to SUN_PATCH_BANK_COLOUR
SUN_PATCH_BANK_COLOUR = (0.95, 0.84, 0.50)
# 2. leaves lit through from behind (seen against the sun, nothing higher over them)
SUN_THROUGH = 0.0       # overall strength (0 = off)
SUN_THROUGH_SHARE = {"TALL": 0.75, "MID": 0.35}     # share of the leaves that qualify which are lit through, per layer
SUN_THROUGH_COLOUR = (0.84, 0.95, 0.38)      # (0.88, 0.98, 0.28) was neon over a whole big leaf in the close view)
SUN_THROUGH_KEEP = 0.3  # how much of the leaf's own wash stays (0 = one flat lit colour; 1 = no change)
SUN_THROUGH_FACING = (0.08, 0.35)   # |leaf normal . sun| from which a leaf can be lit through, and fully (edge-on ones are not)
SUN_THROUGH_OCC = (0.4, 1.5)        # metres a higher leaf must be above to start / fully stop the light (or shade a part of it)
SUN_THROUGH_STRICT = 0.3  # 1 = only leaves truly seen against the sun (the camera and the sun on opposite sides of the leaf);
                          # lower = also leaves seen in the direction of the sun, at (1 - this) strength (from the boat these are
                          # most of the high leaves; strictly lit through, only two or three)
SUN_THROUGH_DECIDE = (0.3, 0.55)   # the lit-through reading is cut here into lit / not lit, with a soft step (wider = more half-lit,
                                    # olive-grey leaves; (0, 1) = no cut)
SUN_THROUGH_VEIN = 0.5  # the veins on a lit-through leaf turned darker than the leaf (0 = pale as elsewhere)
SUN_THROUGH_SHADOW = 0.3            # the soft shade of a higher leaf seen through a lit leaf (0 = none)
SUN_THROUGH_SHADOW_COLOUR = (0.36, 0.70, 0.28)
HERO_SUN = [            # (seventeenth step) patches placed by hand: (x, y, z where it lands, radius m, length/width, heading
                        # degrees, strength). Placed (Tools/diag/sun_place.py) where the line to the sun is open or at least not
                        # under a dark leaf. z = 0: the water and the bank; a leaf's height: that leaf (LOW, MID or a pad)
    (2.7, 34.2, 0.0, 0.75, 1.8, 20.0, 1.0),     # low: the water in front, left of the middle
    (4.9, 35.6, 0.0, 0.5, 1.4, -30.0, 0.9),     # low: the water in front, a smaller one to the right
    (6.9, 36.3, 0.05, 0.6, 1.6, 70.0, 1.0),     # low: the right bank at the water
    (-9.8, 63.4, 0.0, 0.6, 1.7, 10.0, 1.0),     # close: the strip of water in front, left
    (-8.3, 65.9, 0.0, 0.45, 1.5, -40.0, 0.9),   # close: the water in front, right
    (-13.5, 63.7, 2.5, 0.55, 1.3, 30.0, 1.0),   # close: the middle leaf left of centre (open to the sun)
    (-12.5, 74.3, 3.1, 0.6, 1.3, -20.0, 1.0),   # close: a middle leaf on the right (open to the sun)
]
HERO_THROUGH = [        # leaves made lit-through by hand, by their navel (x, y, z); the nearest leaf within 0.3 m is taken
    (-14.83, 63.17, 5.7),   # close: the big high leaf at the top left
    # (-12.95, 69.23, 5.9),   # close: the big high leaf at the top right (two filled the whole top of the frame)
]
SUN_DEBUG = False       # True = the receivers show the patch map in red, lit-through leaves in yellow
# -- the light (eighteenth step; Roma, 2026-11-15, of the sixteenth and seventeenth: "我觉得光线的氛围感还是不对（我甚至都没意识到
# 光线）？没有这种透亮的感觉", Docs/art/reference/target_river_light.png; PAINTERLY_RECIPE.md section 8). The light is on the leaves
# themselves: a leaf's underside, seen from below with the sun above, is lit through (warm, saturated yellow-green, dark veins,
# the soft shade of a leaf above showing through, a brighter rim); its upper face takes the sky (cool teal, a few pale strokes
# of sky light). Behind it all a dark, cool, blurred depth. Every switch 0 builds nothing: the seventeenth step exactly.
LIGHT = 0.0             # A: the two faces of a leaf (0 = off; 1 = full)
LIGHT_TRANS = {         # each layer's lit-through colour (as on screen): higher = brighter and yellower; the framing darks held back
    "NEAR": (0.22, 0.48, 0.12), "LOW": (0.36, 0.68, 0.12), "MID": (0.42, 0.76, 0.13),
    "TALL": (0.50, 0.82, 0.15), "FAR": (0.28, 0.56, 0.24),
}
LIGHT_TRANS_CUT = 0.06  # a face is lit through when its normal points away from the sun; this is the soft step (in the dot product)
LIGHT_TRANS_WASH = 0.35 # how much of the wash's light and dark stays in a lit-through underside (as a value change only)
LIGHT_TRANS_VEIN = 0.6  # the veins of a lit-through underside: dark lines (0 = none)
LIGHT_TRANS_VEIN_COLOUR = (0.15, 0.36, 0.10)
LIGHT_TRANS_RIM = 0.5   # the brighter ring round a lit-through underside (0 = none)
LIGHT_TRANS_RIM_W = 0.07    # its width, in leaf radii
LIGHT_TRANS_RIM_COLOUR = (0.78, 0.95, 0.40)
LIGHT_TRANS_SHADOW = 0.65   # the soft shade of a higher leaf seen through an underside (0 = none; needs the sun map)
LIGHT_TRANS_SHADOW_COLOUR = (0.18, 0.44, 0.24)  # deeper and cooler green
LIGHT_TRANS_SHADOW_OCC = (0.3, 1.4)     # metres a higher leaf (along the sun) must be above to start / fully shade
LIGHT_COOL_HUE = 0.03   # an upper face's hue turned towards blue (0..1 of the wheel; 0.03 = 11 degrees)
LIGHT_COOL_VALUE = 0.92 # and its value scaled (down = darker)
LIGHT_COOL_SAT = 0.95   # and its saturation scaled
LIGHT_SKY = 0.6         # the pale strokes of sky light on an upper face (0 = none)
LIGHT_SKY_COLOUR = (0.70, 0.88, 0.85)
LIGHT_SKY_LAYER = {"NEAR": 0.25, "LOW": 1.0, "MID": 1.0, "TALL": 0.8, "FAR": 0.3, "PAD": 0.8}
LIGHT_SKY_ZONE = (0.6, 0.9)     # navel-to-rim range over which the strokes come in (outer part of the leaf)
LIGHT_SKY_FROM = 0.15   # side of the leaf towards the sky (LEAF_LIGHT_DIR) from which they come in (-1 = all round)
LIGHT_SKY_THR = 0.64    # noise threshold for a stroke (up = fewer, smaller strokes)
LIGHT_SKY_SCALE = 2.0   # size of the strokes: noise cells round the leaf (along the radius 2.5 x this: strokes run round it)
LIGHT_PAD_COOL = 0.4    # a pad's upper face turns this much as cool as the leaves' (pads stay yellow-green)
LIGHT_PAD_RIM = 0.45    # a pale ring round a pad (0 = none)
LIGHT_PAD_RIM_COLOUR = (0.86, 0.94, 0.56)
LIGHT_FAR_TONE = 0.0    # B: how far the far wall's leaves go to LIGHT_FAR_COLOUR (0 = their own colours)
LIGHT_FAR_COLOUR = (0.12, 0.36, 0.40)
LIGHT_DEPTH = 0.75      # B: the dark cool depth: how far things go to LIGHT_DEPTH_COLOUR with distance (0 = off)
LIGHT_DEPTH_COLOUR = (0.07, 0.27, 0.19)
LIGHT_DEPTH_RANGE = (6, 30)     # metres from the camera: from here, to fully LIGHT_DEPTH (the sky is left out)
LIGHT_BLUR = 0.0        # B: px (of a 1920-wide picture): blur of the distance (0 = off)
LIGHT_BLUR_RANGE = (8.0, 28.0)      # metres: sharp nearer than the first, fully blurred beyond the second (the sky counts as far)
LIGHT_ROOF = 0         # B, sky version 1: this many extra high leaves over the stream (their own random sequence; 0 = none)
LIGHT_ROOF_SEED = 909
LIGHT_ROOF_Z = (6.0, 9.5)           # metres: their height
LIGHT_ROOF_R = (2.6, 4.2)           # metres: their radius
LIGHT_ROOF_Y = (-6.0, 120.0)        # where along the stream
LIGHT_STEM = 0.0        # C: stems two flat tones, the side towards the sun bright, the other dark (0 = off)
LIGHT_STEM_LIT = (0.50, 0.74, 0.20)
LIGHT_STEM_DARK = (0.12, 0.30, 0.16)
LIGHT_STEM_EDGE = 0.08  # how soft the edge between them is (in the dot product; 0.02 = hard)
LIGHT_GRASS = 0.0       # F: grass and reed blades turned to the sun go bright yellow-green (0 = off)
LIGHT_GRASS_COLOUR = (0.62, 0.86, 0.25)
LIGHT_DEBUG = False     # True = lit-through faces yellow, sky-lit faces blue
# -- form (nineteenth step; Roma, 2026-11-15, of the eighteenth: "我觉得还差的很远，现在有点太平了（我知道我之前说过扁平，但是我认为
# 有光应该让场景更加的立体）"). Flat is the way of painting (big blocks, clean shapes), not the absence of volume: the real light
# comes back (the sun and its shadows, read by flatten() as before) and is cut into a few clean bands, the way Roma's own
# lotus_river.blend does (Docs/art/LOOK_STUDY.md): deep and saturated in shadow, keeping each thing's own hue, warm at the top.
# FORM blends from the eighteenth step's flat paint (0) to this (1). FORM 0 builds nothing new.
FORM = 0.0              # how much form: 0 = the flat paint, 1 = the full bands of light and shadow
FORM_CUTS = (0.72, 0.90, 1.30)      # the light (lit / own colour, see --debug-light) where one band gives way to the next
FORM_LEVELS = [         # each band, darkest first: (value x own, hue shift, saturation x). Hue: + towards blue, - towards yellow
    (0.42, 0.024, 1.28),    # in a shadow and turned away: deep, saturated, cooler
    (0.68, 0.010, 1.12),    # in shadow or turned away
    (1.00, 0.000, 1.00),    # lit
    (1.25, -0.024, 0.95),   # full sun and the light through a leaf: brighter, warmer
]
FORM_EDGE = 0.04        # how soft the edge between bands is, in the light reading (0.01 = knife; 0.15 = a gradient)
FORM_EDGE_NOISE = 0.18  # the bands' edges pushed about by a slow noise in the world, like the brush noise on Roma's colour ramps
FORM_EDGE_SCALE = 1.4   # size of that noise (cells per metre)
FORM_SUN_ANGLE = 6.0    # degrees: the sun's size (the shadows' soft edge; a small leaf far above casts only a faint blur, which
                        # the bands then drop: the low-pass that keeps the shadows in blocks, not camouflage)
FORM_WATER_SHADE = 0.72 # the water in a leaf's shadow, as a share of its lit colour (1 = no shadows on the water)
FORM_WASH = 0.7         # at FORM 1 the wash (WASH) is this much of itself (it is the colour inside the leaf; the light now adds more)
FORM_DEPTH_MAX = 0.7    # at FORM 1 the dark depth (LIGHT_DEPTH) goes at most this far (layers stay apart in it)
FORM_DEPTH_RANGE = (6.0, 45.0)      # and over this range of metres
FORM_SKY_UP = 1.0       # at FORM 1 the sky strokes only on faces that truly look up (by the face's normal; 0 = anywhere)
# -- the darks under the leaves (twentieth step; Roma, 2026-11-15, of target_river_colour_darks_marked.png: "荷叶下面的阴影对比是很明
# 显的；荷叶的颜色是好看的，主要就是整个场景还是有点亮……它的背景其实压得挺暗的，然后它的荷叶很亮"). Not light: a painted dark, by
# how much a point is covered from above. A map, straight down, holds the height of the highest leaf over every spot (each leaf
# a disc, its own tilted plane); a surface lower than that by more than DARK_MARGIN goes to DARK_COLOUR, with a clear curved edge
# (the outline of the leaf above). The top leaves, with nothing over them, keep their colour. DARK 0 builds nothing.
DARK = 1.0              # overall strength (0 = off)
DARK_COLOUR = (0.03, 0.19, 0.14)    # the dark under the leaves (as on screen): deep, dense forest green
DARK_KEEP = 0.04         # how much of a surface's own colour stays in the dark (its hue shows through a little)
DARK_REACH = 2.6       # metres: a leaf is darkened only by a leaf at most this far above it (or by anything when it is low, DARK_LOW_Z)
DARK_LOW_Z = (0.6, 1.2) # metres above the water: below the first, any leaf over a leaf darkens it; above the second only DARK_REACH
DARK_MARGIN = 0.45      # metres a leaf must be above a surface before it darkens it (its own cup and folds stay clear)
DARK_SOFT = 0.35        # metres over which it comes in (the edge: 0.1 = sharp, 1 = soft)
DARK_EDGE_BLUR = 0.12   # metres: blur of the map (softens the edge on the surface a little)
DARK_OCC_SCALE = 1.0    # each leaf covers as a disc this share of its radius
DARK_Z_FADE = (2.5, 7.0)            # metres above the water: a covered surface is fully dark below the first, DARK_HIGH above the second
DARK_HIGH = 0.85        # how dark a covered surface high up gets, relative (the canopy's own lower layers stay a little lighter)
DARK_LAYER = {"NEAR": 1.0, "LOW": 1.0, "MID": 1.0, "TALL": 0.8, "FAR": 0.6, "PAD": 0.7, "OLD": 0.8}   # per leaf layer
DARK_MAT = {"stem": 1.0, "detail": 0.9, "flower": 0.15, "flower_head": 0.15, "bud_head": 0.2, "seed_head": 0.6,
            "on_the_water": 0.6}    # per material made by plain_material (others: 0)
DARK_STEM_LIT = (0.40, 0.60, 0.20)  # a bright (ochre) stem in the dark becomes this yellow-green line instead of dark
DARK_GROUND = 0.9       # the bank under the leaves
DARK_WATER = 0.7        # the water under the leaves (lower leaves only, DARK_LOW_CUT: the roof over the open stream leaves it milky)
DARK_WATER_COLOUR = (0.22, 0.48, 0.44)   # the water under the leaves goes to this deep teal (the leaves' forest dark laid
                                    # on the milky water read as a grey stain)
DARK_LOW_CUT = 5.0      # metres: for the water and the pads only leaves whose navel is lower than this count
DARK_MAP_RES = 0.08     # metres per pixel
DARK_DEBUG = False      # True = covered surfaces red
AIR_COLOUR = (0.10, 0.34, 0.27)     # the air the distance goes into (as on screen). The eleventh step's was a pale warm
                                    # yellow (0.88, 0.95, 0.70); this is the target's pale blue-green white. (The reflection
                                    # keeps the old one: the water is not changed by this)
# -- the sky (thirteenth step: with the far wall deep forest green, the pale sky above the boat and low cameras read as a
# hole; the target has no sky, only deeper green behind the leaves). Only what the camera sees changes: the sky that lights
# the scene is the old pale one at 0.5 (so no colour in the picture moves), and the reflection render sees REFL_SKY.
SKY_CAM = ((0.74, 0.88, 0.96), (0.38, 0.64, 0.92))  # (at the horizon, overhead) as on screen. None = the old pale sky, seen at
                                    # SKY_SEEN (the twelfth step exactly). Near AIR_COLOUR at the horizon, so the far leaves melt
                                    # into it; overhead a little lighter and bluer ((0.12, 0.39, 0.31) read as a flat lit wall)
SKY_MOTTLE = 0.5        # soft lighter masses in that sky (0 = one flat gradient, which reads as a painted wall; 1 = clear blobs)
SKY_MOTTLE_COLOUR = (0.97, 0.98, 1.0)  # what the masses go to (as on screen)
SKY_MOTTLE_SCALE = 4.0  # size of the masses: noise cells per unit of direction (up = smaller, more of them)
REFL_SKY = ((0.92, 0.98, 0.95), (0.80, 0.93, 0.91))  # the sky the reflection render sees (the old one, with its faint cloud, at
                                    # SKY_SEEN): what makes the open water milky (REFL_LIGHT). Darker = darker water mid-stream
# -- the bank (flat-paint blocks; the old vertex-colour gradient is used at FLAT 0)
BANK_LIFT = 0.35        # height of the steps of the bank, relative to v4 (1 = v4's two steps; 0 = one flat shelf a hand above water)
BANK_ROLL = 0.0         # m: height of slow humps on the land (0 = the flat steps only, every picture before 2026-11-22)
BANK_ROLL_SIZE = 3.2    # m: their size (a hump is about three times this across)
BANK_ROLL_FROM = 0.5    # m past the shore line where they begin (the mud shelf at the water stays as it is)
BANK_MUD_W = 0.9        # where the wet mud ends, metres past the shore line (up = wider dark strip at the water)
BANK_EARTH_W = 1.7      # where the ochre earth ends and the moss begins (up = more earth)
BANK_FRAY = 1.4         # how ragged the edges between the blocks are, metres (up = deeper bites, 0 = parallel bands)
BANK_BLOCK = 0.55       # scale of the bites (up = smaller, busier blocks; down = bigger, calmer)
BANK_MOSS_SCALE = 0.32  # scale of the two-moss patches (up = smaller patches)
BANK_EARTH_PATCH = 0.72 # earth showing through the moss: noise threshold (down = more bare earth in the moss, 1 = none)
BANK_TONGUE = 0.5       # moss reaching into the water over the mud: noise threshold (down = more tongues of moss at the water, 1 = none)
BANK_MUD = (0.33, 0.24, 0.18)       # colours (as on screen)
BANK_EARTH = (0.76, 0.60, 0.30)
BANK_MOSS_A = (0.23, 0.42, 0.33)
BANK_MOSS_B = (0.56, 0.72, 0.41)
# -- the water
WATER = (0.78, 0.93, 0.89)          # the one turquoise
WATER_STROKE = (0.88, 0.97, 0.95)   # the paler strokes
WATER_STROKES = 0.9     # how much of the stroke colour (0 = none)
WATER_STROKE_THR = 0.60 # noise threshold for a stroke (down = more and bigger strokes)
WATER_STRETCH = 4.0     # how long the strokes are along the stream (up = longer, thinner)
WATER_EMIT = 0.2        # the water's own light in the flat look (up = shadows of the leaves on it fainter, then gone)
WATER_LIGHT = (1.0, 1.0)           # the water's two values, as multiples of WATER: in a leaf's shadow, and lit (lit = WATER exactly).
                                    # This is also the switch for the leaves' shadows on the water: (0.85, 1.0) shows them as a
                                    # step darker, (1.0, 1.0) leaves them out (the reflection then carries the dark under the leaves)
# the reflection (tenth step; Roma, 2026-11-14, of Docs/art/reference/target_river_colour.jpg: "水波实际上是有一点点 texture
# 的，并且有倒影"). Each camera is rendered a second time, mirrored under the water, with everything lower than REFL_CLIP_Z
# left out; that picture is softened, simplified and dragged down in its own small compositor, and the water samples it at
# its own place on screen, pushed sideways by ripples. A painted reflection, not a mirror. Lengths marked px are pixels of a
# 1920-wide picture and scale with --size. All of it is off (no second render) while REFL is 0.
REFL = 0.9              # how much of the reflection is laid on the water (0 = the water as before, no second render; 1 = all of it,
                        # where nothing below fades it). 0.45 faint, 0.75 clear, 1.0 strong
REFL_TOWARD = 0.1       # how far the reflection's colour is pulled to the water's own colour (0 = the reflection's colours as they
                        # are; 1 = nothing of them left). Up = paler, milkier reflections. 0..0.4
REFL_TINT = (1.0, 1.0, 1.0)     # multiplied into the reflection (as on screen): (0.85, 1.0, 0.95) = deeper, bluer teal darks
REFL_MONO = 0.65        # how far the reflection is repainted in two colours of the water by its brightness: darks to REFL_DARK,
                        # lights (the sky) to REFL_LIGHT (0 = the leaves', flowers' and bank's own colours: a blurred photo of
                        # them, yellow-green, orange and pink in the water; 1 = only the two, flowers vanish). 0.5..0.8
REFL_DARK = (0.05, 0.24, 0.18)      # what the darkest things in the reflection become (as on screen): the target's deep forest
                                    # teal under the leaves, (0.13, 0.31, 0.22) sampled
REFL_LIGHT = (0.86, 0.96, 0.93)     # what the brightest (the sky) become: the milky pale of the target's open water (0.81, 0.95, 0.92)
REFL_MONO_RANGE = (0.42, 0.9)       # brightness (0..1, as on screen) mapped to REFL_DARK and to REFL_LIGHT. The leaves are about 0.5
                                    # to 0.7, the sky 0.95: (0.3, 0.85) left the leaves' reflection a grey mid-teal. Narrower = harder,
                                    # more two-tone; both down = more of the reflection pale
REFL_BLUR = (1.0, 2.5)  # px: soft blur across and down the reflection, before the drag (up = vaguer, the stems' lines go; keep down
                        # >= across)
REFL_SIMPLIFY = 8       # px: Kuwahara on the reflection (flat blocks instead of detail: no veins in the water). 0 = off, 12 = blocky
REFL_DRAG = 40.0        # px: how far down each thing's reflection is dragged out, fading (0 = only the true mirror image; up =
                        # longer streaks; 80+ = everything runs into vertical bands)
REFL_DRAG_FADE = 1.5    # how fast the drag fades along its length (1 = evenly to nothing at REFL_DRAG; 3 = a short strong tail)
REFL_WOBBLE = 8.0       # px: how far the ripples push the reflection sideways (0 = straight lines; 3 = a tremble; 12+ = broken into
                        # separate pieces)
REFL_WOBBLE_LEN = (5.0, 1.2)    # metres: a ripple band's length across the view, and its depth along it (down = more, finer
                                # wiggles; (4, 0.5) made every stem a zigzag)
REFL_NEAR = (2.0, 8.0)  # metres from the camera: the reflection is faded by REFL_NEAR_FADE nearer than the first, full beyond the second
REFL_NEAR_FADE = 0.5    # how much fainter the water in front of the camera reflects (0 = as much as anywhere; 1 = none at all)
REFL_OPEN_FADE = 0.55   # how much fainter in the middle of the stream than at the bank (0 = the same; 1 = none in the middle).
                        # (The fades multiply: 0.6 and 0.4 with REFL 0.7 left a fifth of the reflection in front of the boat)
REFL_CLIP_Z = 0.05      # metres: everything lower than this is left out of the mirrored render (the bank under the water, the pads,
                        # rings and fish, the boat's hull: they lie on the water and are drawn over it anyway)
REFL_RES = 1.0          # size of the mirrored render relative to the picture (it is blurred; 0.5 is faster but thins the stems)
REFL_SAMPLES = 16       # samples of the mirrored render
REFL_DEBUG = False      # True = the water shows the reflection alone (REFL, fades and texture ignored), for checking where it lands
# the texture in the water (the fifth version's strokes above stay as they were; these are on top of them)
WATER_DEEP = (0.42, 0.72, 0.66)     # the deeper teal that the clouds' dark side and the water along the bank go to (as on screen)
WATER_CLOUD = 0.2       # the soft, cloud-like lighter and darker patches in the water, like wet-in-wet (0 = none; 0.3 = only just
                        # seen; 0.6+ = blotchy). Half towards WATER_DEEP, half towards WATER_STROKE
WATER_CLOUD_SIZE = 9.0  # metres across one cloud (down = busier; below ~3 it reads as a pattern)
WATER_CLOUD_FAR = 40.0  # metres: the clouds fade out towards this distance (far off they would only be stripes)
WATER_SHORE_DEEP = 0.2  # how far the water along the bank goes to WATER_DEEP (0 = not at all; 0.5 = a soft deeper band)
WATER_STREAKS = 0.25    # the pale horizontal brush streaks, painted over the reflection too (0 = none; 0.6 = clear; 1 = solid)
WATER_STREAK_THR = 0.62 # noise threshold for a streak (down = more and longer streaks)
WATER_STREAK_LEN = (8.0, 0.6)       # metres: a streak's length across the view, and its width along it ((5, 0.18) = thin ruled
                                    # lines, like lined paper)
# the grain (eleventh step; Roma, 2026-11-14: "我觉得它需要有一点那种颗粒（你看图）的那种 texture", then "颗粒要更小一点",
# and chose mock-up F, Logs/previews/water/grain_F_*.png): fine pale specks like a dry brush dragged over rough paper,
# only inside soft horizontal bands, only on the water. colour = colour + (1 - colour) x speck x band x GRAIN_WHITE x GRAIN.
# Laid on in the compositor, after the Kuwahara and the dry brush (in the material the Kuwahara wipes it out: see the
# file's head), on the water's Cryptomatte. Lengths in px are pixels of a 1920-wide picture and scale with --size (F was
# made at 1280: its 0.6 px specks are 0.9 here, its 300 x 12 px bands 450 x 18).
GRAIN = 1.0             # overall strength (0 = none, the picture exactly as without it; 1 = as set below; 2 = twice as white)
GRAIN_WHERE = "screen"  # where the specks are pinned: "screen" (to the picture, as F was made; they stay put on screen when the
                        # camera moves, so they slide over the water) or "surface" (to the water itself, by its world x and y,
                        # their size kept about GRAIN_DOT px on screen at every distance by blending powers-of-two scales; the
                        # bands then run along world x, across the stream, in metres GRAIN_BAND_M). Unity wants "surface"
GRAIN_DOT = 0.9         # px: the cell one speck sits in (up = bigger specks; 1.5 = clearly dots; below ~0.6 they melt to a pale haze)
GRAIN_DENSITY = 0.45    # share of the cells inside a band that hold a speck (up = more, a denser frost; 0.2 = sparse)
GRAIN_WHITE = 0.38      # how far a full speck lifts the colour to white (0.38: the water's 0.8 grey-green to ~0.88; 1 = pure white)
GRAIN_SAMPLES = 3       # sub-samples per pixel side for the specks (3 = 9 per pixel: a speck smaller than a pixel shows as a paler
                        # pixel instead of all or nothing; 1 = hard, aliased single pixels)
GRAIN_BAND = (450.0, 18.0)          # px ("screen"): a band's length and height (up = longer, taller bands; F: 300 x 12 at 1280)
GRAIN_BAND_M = (2.7, 0.4)           # metres ("surface"): the same along world x (across the stream) and y (along it); at the boat
                                    # camera's middle distance these come out about GRAIN_BAND px
GRAIN_BAND_GAIN = 2.2   # contrast of the band noise about its middle before the threshold (Blender's noise keeps near 0.5; this
                        # spreads it like the mock-up's: up = more water fully in or fully out of a band, fewer half-bands)
GRAIN_BAND_THR = 0.48   # where a band begins in its noise (down = more of the water inside bands; F: about half the water in them)
GRAIN_BAND_SOFT = 0.14  # how soft a band's edge is, in the same noise (up = softer, fading edges; 0.03 = hard-edged strips)
GRAIN_BAND_BLUR = 3.0   # px: blur of the band field (softens its edge on screen; F: 2 px at 1280)
# -- goldfish (thirteenth step; Roma, 2026-11-14: "加一点橙色的金鱼鱼群"; and of the river: small schools "不同方向游",
# "铺开，不要成团"). A new kind beside the old dark fish (fish_school(), untouched), drawn from its own random.Random, lying
# on the water a hair above it (below REFL_CLIP_Z: never in the reflection), flat colour, a little see-through and washed
# towards the water so they sit just under the surface, with a feathered edge.
GOLDFISH = True         # False = none (the picture exactly as without them)
GOLDFISH_SEED = 2026    # their own random sequence (change it for another arrangement; rnd and aux are never touched)
GOLDFISH_SCHOOLS = 18   # schools scattered along the whole stream besides HERO_FISH (y drawn freely: no even spacing)
GOLDFISH_COUNT = (5, 12)            # fish per school (fewer if some would land under a pad, the boat or over the bank)
GOLDFISH_LEN = (0.16, 0.26)         # metres, nose to tail tip (Lulu is 1.1 m; the old dark fish are 0.2..0.37). At the asked
                                    # 0.12..0.22 they were orange crumbs from the boat camera (a fish ~10 px long, run life/t1)
GOLDFISH_SPREAD = (1.1, 0.5)        # metres: how far a school strings out along its heading and across it (each way)
GOLDFISH_TURN = 22.0    # degrees each fish is turned from its school's heading, at most (0 = all parallel)
GOLDFISH_BEND = 0.45    # how far a body bends, as if swimming (0 = straight; 0.8 = a strong curve)
GOLDFISH_SCHOOLING = False          # True = each school is one kind moving as one (one colour, one size, all along one bending
                                    # line, thick in the middle); False = the loose schools of 2026-11-14, every picture before 11-22
GOLDFISH_SCHOOL_MULT = 2.6          # ... with this many times the fish in each (GOLDFISH_COUNT and HERO_FISH counts x this)
GOLDFISH_SCHOOL_LONG = 1.5          # ... strung out this many times GOLDFISH_SPREAD[0] along its line
GOLDFISH_SCHOOL_CURVE = 40.0        # degrees: how far, at most, the school's line has turned from its middle to each end
GOLDFISH_SCHOOL_TURN = 6.0          # degrees a fish strays from the line's direction where it is, at most
GOLDFISH_FROM_SHORE = 0.5           # metres a fish keeps from the shore line
GOLDFISH_COLOURS = [    # (weight, body, second colour, pattern: 0 = one colour, 1 = the second from the middle back), as on screen.
                        # The orange is of the boat's family (on screen about 0.82, 0.47, 0.21), brighter
    (0.55, (0.95, 0.50, 0.18), (0.95, 0.50, 0.18), 0),   # orange
    (0.15, (0.90, 0.38, 0.14), (0.90, 0.38, 0.14), 0),   # deep orange
    (0.18, (0.95, 0.52, 0.20), (0.97, 0.93, 0.85), 1),   # orange and white
    (0.12, (0.97, 0.92, 0.82), (0.97, 0.92, 0.82), 0),   # nearly white
]
GOLDFISH_WASH = 0.08    # how far their colours go to WATER (under the surface; 0 = full colour, 0.4 = faded)
GOLDFISH_ALPHA = 1.0    # how solid a body is (down = the water and its reflection show through more)
GOLDFISH_TAIL_ALPHA = 0.6           # how solid the tail and fins are (relative; they are thin and paler)
GOLDFISH_FEATHER = 0.012            # metres of soft edge round each fish
GOLDFISH_TOUCH = True   # one or two fish in each school touch the surface: a small ripple at the nose (needs RIPPLES)
HERO_FISH = [           # schools placed by hand: (x, y, heading in degrees (0 = +x, 90 = +y, the boat's way), count, size x)
    (0.6, 2.9, 80.0, 7, 1.2),       # boat camera: ahead and to the left of the boat
    (3.15, 0.2, 200.0, 6, 1.2),     # boat camera: behind and to the right of it
    (3.9, 34.6, 150.0, 8, 1.2),     # low camera: the water in front (seen very flat from 0.9 m up: a little bigger)
    (-9.0, 63.75, 300.0, 6, 1.0),   # close camera: the strip of water in front
]
# -- ripples (thirteenth step; Roma: "还需要涟漪"). Painted rings: two or three thin concentric arcs, each broken into two or
# three strokes that swell and taper, milky and fainter outwards, with a narrow darker line just outside each (the
# reflection under it looks a little disturbed). Lying on the water (flattened by the view), own random.Random. With
# RIPPLES on, the old ring() draws nothing: the ripples at every stem's foot replace it.
RIPPLES = True          # False = none, and the old single rings come back (the picture exactly as without this step)
RIPPLE_SEED = 7331
RIPPLE_STEM_SHARE = 0.8 # share of the stems standing in the water that have ripples (not under a pad)
RIPPLE_STEM_R = (0.09, 2.5)         # first ring's radius at a stem: metres + this x the stem's width (thicker stem, wider ring)
RIPPLE_RINGS = (2, 3)   # rings per ripple at a stem (from, to)
RIPPLE_GAP = 0.65       # each further ring is this much of the first's radius further out
RIPPLE_WIDTH = 0.016    # metres: a stroke's width at its fattest (the outer rings a little wider)
RIPPLE_BREAK = 0.3      # share of each ring left open between its strokes (0 = whole circles; 0.5 = dashes)
RIPPLE_ALPHA = 0.8      # how solid the inner ring is (0..1)
RIPPLE_FADE = 0.55      # each ring outwards keeps this share of the one inside it
RIPPLE_COLOUR = (0.93, 0.99, 0.97)  # the milky stroke (as on screen)
RIPPLE_DARK = 0.35      # the darker line beside each stroke, how solid relative to it (0 = none)
RIPPLE_DARK_COLOUR = (0.22, 0.46, 0.40)
RIPPLE_OPEN = 14        # single ripples here and there on the open water (as if something just fell)
RIPPLE_BOAT = False     # rings hugging the boat's hull
WAKE = True             # the faint V the boat trails
WAKE_ANGLE = 17.0       # degrees each arm of the V opens from straight behind
WAKE_LEN = 5.0          # metres
WAKE_ALPHA = 0.85       # how solid the V is where it leaves the stern
RIPPLE_OARS = True      # ripples where the oars' blades meet the water
GRAIN_STAGE = "compositor"  # "compositor" (used) or "material" (in paint_water(), "screen" only, kept for the record: the
                            # Kuwahara after it smears the specks into a faint haze)
# -- what is in the picture (the random sequence is kept whatever these are)
SHOW_STONES = False     # the blue-violet stones
SHOW_LIGHTS = False     # points of light in the air
SHOW_SHAFTS = False     # shafts of light
SHOW_BALLS = False      # coloured balls on threads
SHOW_DUCKWEED = False   # drifts of duckweed
PAD_KEEP = 0.5          # share of the pads on the water that are kept (1 = v4)
PAD_CLEAR = (4.0, 8.0, 2.6)   # open water round the boat: metres behind it, ahead of it, and half-width from the stream's middle
# -- the open lotus (sixth step: the generated flower head in place of the hand-built petals; buds and seed heads stay)
FLOWER_ASSET = True     # True = every open flower is the generated head (plant_lotus_flower_head.glb); False = the old hand-built petals
FLOWER_INNER = (1.0, 0.95, 0.82)    # the face of a petal that looks into the cup (as on screen, before light)
FLOWER_OUTER = (0.98, 0.70, 0.58)   # the back of a petal (as on screen; the sheet's coral was (0.96, 0.60, 0.48): seen from
                                    # below, where the cameras are, the whole flower read as one block of salmon)
FLOWER_HEART = (0.98, 0.84, 0.36)   # the yellow between the inner petals (as on screen; only a few faces)
FLOWER_TIP_OUTER = 0.5  # how far the inner face goes to FLOWER_OUTER towards the tips (0 = cream to the tip; 1 = the tips fully
                        # coral). Blends from about a third of the way out (smoothstep 0.35..1 of root-to-tip). 0..0.6 sensible
FLOWER_SCALE = 1.15     # the head's width relative to the hand-built flower it replaces (1 = same width across the petals; 0.8..1.3)
# -- the bud and the seed head (seventh step: their generated heads; the open flower's heart is not a seed head)
BUD_ASSET = True        # True = every bud is the generated bud (plant_lotus_bud_head.glb); False = the old hand-built petals
BUD_BODY = (1.0, 0.88, 0.74)        # a bud's petals at the root (as on screen, before light)
BUD_TIP = (0.97, 0.62, 0.50)        # a bud's petals at the tip
BUD_SEPAL = (0.52, 0.66, 0.50)      # the green sepals under it (sage)
BUD_TIP_FROM = 0.35     # root-to-tip (0 at the base, 1 at the top) where the petals begin to go to BUD_TIP (down = more coral; 0.4..0.8)
BUD_TIP_TO = 0.85       # where they are fully BUD_TIP (must be above BUD_TIP_FROM)
BUD_SCALE = 1.2         # the bud's height relative to the hand-built bud it replaces (0.8..1.4)
SEED_ASSET = True       # True = every seed head on its own stem is the generated one (plant_lotus_seed_head_head.glb); False = the old cone
SEED_BODY = (0.52, 0.64, 0.44)      # the pod (sage)
SEED_RIM = (0.74, 0.68, 0.36)       # the ring round its flat top (ochre)
SEED_SEED = (0.22, 0.30, 0.36)      # the seeds in their pits (deep slate)
SEED_SCALE = 1.4        # the pod's width across the top relative to the hand-built cone's (0.8..1.5)
# -- placing the heads by hand (eighth step). Every generated head has a number: the order it was recorded in (F0, F1 ..
# for flowers, B0 .. for buds, S0 .. for seed heads; render with --label-heads for the table of where each one is in
# each camera). They only act when the matching *_ASSET is on. None of them draws a random number.
FLOWER_SKIP = [8, 12]   # numbers of open flowers not drawn at all (head and stem). 8: cut through by a dark leaf right of
                        # the boat, and in front of the hero; 12: right behind the hero, the two read as one clump
BUD_SKIP = []           # numbers of buds not drawn (head and stem)
SEED_SKIP = [6, 12]     # numbers of seed heads not drawn (head and stem). 6: through a leaf (low and side cameras);
                        # 12: half sunk in a leaf in the close camera, a dim broken blob
FLOWER_MOVE = {         # {number: (dx, dy, dz, scale)}: the head moves by (dx, dy, dz) metres and is scaled; its stem
                        # keeps its foot and bends to the new top. Each one here cut through a leaf (--label-heads)
    7: (-1.25, 0.5, 0.75, 0.85),    # boat, right: the big one a leaf sliced; up and towards the stream, a little smaller
    13: (1.0, -1.0, -0.25, 1.0),    # boat, right, behind a dark leaf
    14: (0.0, 0.0, 0.4, 1.0), 33: (0.0, 0.4, 0.0, 1.0), 35: (-0.25, 0.0, 0.4, 1.0),   # boat; low (shallower cuts)
    15: (-0.5, 0.0, -0.25, 1.0), 16: (-0.5, 0.0, 0.25, 1.0), 18: (0.0, 0.0, -0.25, 1.0),
    20: (-0.5, 0.0, 0.25, 1.0), 21: (0.25, -0.25, 0.5, 1.0),       # boat, middle distance
    23: (0.0, 0.0, -0.25, 1.0),     # low, the big one at the left edge
    24: (0.0, 0.5, -0.25, 1.0), 25: (0.25, 0.5, 0.0, 1.0),        # low
    27: (0.5, 0.5, -0.75, 1.0), 28: (0.25, -1.5, 0.0, 1.0),       # side (and low)
}
BUD_MOVE = {            # the same for buds
    1: (0.0, 0.0, 0.5, 1.0),        # boat, right edge: it was half inside a dark leaf
    3: (-0.25, 0.0, 0.5, 1.0), 4: (0.0, 0.0, 0.4, 1.0), 7: (0.25, -0.5, -0.25, 1.0),
    23: (0.0, 0.0, 0.4, 1.0),       # low and side, small
    # (twenty-second step) the sepals sat in a leaf (the id pass, Tools/diag/leaf_seams.py): lifted clear of it
    6: (0.0, 0.0, 0.2, 1.0),        # boat, left, in leaf 481
    16: (0.0, 0.0, 0.25, 1.0),      # low, right, in leaf 1153
    22: (0.0, 0.0, 0.3, 1.0),       # low, far, in leaf 1506
    28: (0.0, 0.0, 0.18, 1.0),      # close, the one in the middle, on the edge-on leaf 1788
}
HERO_FLOWERS = [        # flowers placed by hand: (x, y, height of the head's base above the water, head width, azimuth the
                        # head leans towards in degrees (0 = +x, 90 = +y), lean in degrees, turn about its axis in degrees);
                        # each on an S-shaped stem like the others, from the water or the bank. They are numbered after the
                        # scene's own flowers (the table calls them F<n> too, marked hero)
    (4.25, 4.55, 1.5, 2.0, 200.0, 8.0, 30.0),   # the one in front: boat camera, right of the boat, against a dark leaf
]
# -- the leaves' outline and their places (twenty-first step; Roma, 2026-11-15: "它有一些荷叶其实有点穿膜……然后那个荷叶片现在感觉它
# 钝钝的就是它有很多个直角，就是它没有那个圆弧的感觉……圆润的效果很重要")
LEAF_ROUND = 1.0        # 0 = the leaves as they were (40 points round, 6 rings); 1 = 120 points round and 10 rings, the pads' notch
                        # with rounded lips. The outline is the same function of the same random numbers, only sampled finer
                        # (with 40 points the 17-fold ripple of the rim was sampled at 2.4 points a wave: a zigzag of corners)
LEAF_NOTCH_ROUND = 0.35 # with LEAF_ROUND: how far the pad's rim draws back at the lips of its notch (0 = sharp corners)
LEAF_FAR_FACE = 0.3     # (twenty-second step) how far the far wall's leaves turn from facing across the stream to facing down it
                        # (0 = as before: from the cameras, which look up the stream, many are seen edge on, as thin dark spikes
                        # against the sky; 1 = all face down the stream). No random number moves
LEAF_FOLD_SOFT = 1.0    # (twenty-second step) 0 = a folded side of the rim as before: a crease halfway out, the flap standing up
                        # (seen from the side it is a spike, from below a triangle with a straight edge); 1 = a gentle curl from
                        # the navel, 40 % lower, wider round the rim (cos^1.5, was cos^3), the rim drawn in less. Which leaves
                        # fold, and how much, is unchanged
LEAF_MOVE = {
    290: (-0.20, 0.00, 0.00, 0.00, 0.00),   # leaves_near
    300: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    330: (0.00, 0.00, -0.12, 0.05, 0.00),   # leaves_near
    355: (0.00, 0.00, 0.35, 0.00, 0.00),   # leaves_mid
    358: (0.00, 0.00, -0.10, 0.00, 0.00),   # leaves_low
    374: (0.35, 0.35, -0.10, 0.00, 0.00),   # leaves_mid
    385: (-0.49, -0.49, 0.10, 0.00, 0.00),   # pads
    386: (-0.30, 0.00, -0.35, 0.00, 0.00),   # ?
    397: (-0.65, -1.35, 0.35, 0.00, 0.00),   # leaves_near
    398: (0.00, 0.00, -0.10, 0.00, 0.00),   # ?
    401: (0.00, 0.00, -0.30, -0.05, 0.00),   # leaves_mid
    408: (-0.30, 0.00, 0.00, 0.00, 0.00),   # leaves_mid
    429: (-0.14, -0.14, 0.00, 0.00, 0.00),   # pads
    430: (0.00, 0.60, 0.75, 0.10, 0.00, 0.85),   # leaves_near
    442: (0.00, 0.00, -0.40, -0.45, 0.00),   # leaves_mid
    451: (0.00, 0.00, 0.30, 0.00, 0.00),   # leaves_mid
    457: (-0.07, -0.07, 0.00, 0.00, 0.00),   # leaves_tall
    481: (0.71, -0.91, 0.35, 0.00, 0.00),   # leaves_near
    482: (0.00, 0.00, 0.08, -0.10, 0.08),   # leaves_mid
    486: (-0.44, -0.14, 0.00, 0.00, 0.00),   # leaves_near
    487: (0.14, 0.14, 0.00, 0.00, 0.00),   # leaves_tall
    510: (0.00, 0.00, -0.75, 0.00, 0.00),   # leaves_mid
    514: (-0.71, -0.71, -0.40, 0.00, 0.00),   # leaves_near
    521: (0.30, -0.60, 0.00, 0.00, 0.00),   # leaves_old
    526: (0.07, 0.07, 0.00, 0.00, 0.00),   # leaves_low
    527: (0.00, 0.00, 0.00, -0.20, 0.00),   # leaves_mid
    535: (0.81, 0.21, 0.00, 0.00, 0.00),   # leaves_low
    536: (0.42, 0.42, 0.50, 0.00, 0.00),   # ?
    539: (0.00, 0.00, 1.40, 0.00, 0.00),   # leaves_tall
    549: (0.00, 0.60, 0.00, 0.00, 0.00),   # leaves_near
    551: (0.42, 0.42, 0.30, 0.00, 0.00),   # leaves_mid
    555: (-0.67, -0.07, 0.10, 0.10, 0.00),   # leaves_near
    578: (0.00, 0.00, 0.10, 0.00, 0.00),   # leaves_low
    579: (0.00, 0.00, -0.10, 0.00, 0.00),   # ?
    593: (0.00, 0.20, -0.30, 0.00, 0.00),   # leaves_low
    594: (0.00, 0.00, -0.10, 0.00, 0.00),   # leaves_mid
    613: (0.30, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    624: (1.00, 0.00, -0.02, 0.30, 0.08),   # leaves_near
    625: (0.30, 0.00, -0.30, 0.00, 0.00),   # leaves_low
    626: (-0.60, 0.00, 0.50, 0.45, 0.00),   # leaves_mid
    673: (0.00, 0.00, -0.35, 0.00, 0.00),   # leaves_mid
    686: (-0.00, -0.30, 0.00, 0.00, 0.00),   # leaves_far
    695: (-1.00, 0.00, 0.35, 0.00, 0.00),   # leaves_near
    704: (1.00, 0.00, 0.20, 0.10, 0.00),   # leaves_mid
    726: (0.00, 0.00, -0.16, 0.32, 0.00),   # leaves_far
    728: (0.00, 0.00, -0.20, 0.00, 0.00),   # leaves_mid
    750: (-0.71, -0.71, 0.35, 0.00, 0.00),   # leaves_low
    756: (0.00, 0.00, 0.10, 0.00, 0.00),   # leaves_mid
    758: (0.00, 0.00, 0.10, 0.00, 0.00),   # leaves_mid
    767: (0.00, 0.00, 0.00, 0.00, 0.00),   # ?
    768: (1.00, 0.00, -0.35, 0.00, 0.00),   # leaves_low
    769: (0.00, 0.00, -0.50, 0.00, 0.00),   # leaves_mid
    776: (0.00, 0.00, -0.50, 0.00, 0.00),   # leaves_mid
    781: (0.00, 0.00, 0.16, 0.05, -0.24),   # leaves_far
    788: (0.30, 0.00, -0.38, -0.05, -0.08),   # leaves_mid
    796: (0.00, 0.00, 0.00, 0.00, 0.00),   # ?
    797: (0.30, 0.00, 0.00, 0.00, 0.00),   # leaves_old
    798: (0.30, 0.00, 0.00, 0.00, 0.00),   # leaves_mid
    812: (0.00, 0.30, 0.00, 0.00, 0.00),   # leaves_far
    813: (0.00, 0.20, 0.00, 0.00, 0.00),   # leaves_mid
    821: (0.00, 0.35, 0.00, 0.00, 0.00),   # leaves_mid
    822: (-1.00, 0.00, 0.65, 0.00, 0.00, 0.78),   # leaves_tall
    829: (0.00, 0.35, 0.00, 0.00, 0.00),   # leaves_mid
    843: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_mid
    851: (0.42, -0.42, 0.35, 0.00, 0.00),   # leaves_low
    864: (0.00, 0.00, -0.40, 0.10, 0.00),   # leaves_mid
    879: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    887: (0.00, 0.00, -1.00, 0.00, 0.00),   # leaves_tall
    903: (-0.00, -0.35, 0.10, 0.00, 0.00),   # leaves_low
    905: (0.60, 0.00, 0.10, -0.10, 0.00),   # leaves_tall
    917: (-0.29, -0.71, -0.70, -0.40, 0.00),   # leaves_tall
    927: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    928: (0.00, 0.00, -0.36, 0.10, -0.08),   # leaves_tall
    943: (0.00, 0.00, -0.10, 0.00, 0.00),   # leaves_low
    962: (0.00, 0.00, 0.20, 0.00, 0.00),   # ?
    975: (-0.00, -0.60, 0.00, 0.00, 0.00),   # leaves_tall
    986: (0.00, 0.00, 0.00, 0.20, 0.00),   # ?
    1063: (0.00, 0.00, -1.40, 0.00, 0.00),   # leaves_tall
    1081: (-0.25, -0.25, 0.20, 0.00, 0.00, 0.72),   # leaves_tall
    1082: (0.00, 0.00, -0.08, -0.05, 0.00),   # leaves_far (twenty-second step)
    1130: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1134: (-0.14, 0.14, 0.00, 0.00, 0.00),   # pads
    1141: (0.00, 0.00, 0.04, 0.30, 0.00, 0.78),   # leaves_low
    1146: (0.25, -0.25, 0.10, 0.00, 0.00),   # leaves_mid
    1153: (-0.00, -0.50, -0.10, 0.00, 0.00),   # leaves_near
    1170: (0.00, 0.00, -0.08, 0.10, 0.00),   # leaves_mid
    1175: (0.00, 0.00, 0.16, 0.10, -0.25),   # leaves_near
    1179: (0.00, 0.00, -0.04, 0.00, 0.00),   # leaves_low
    1184: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_near
    1189: (-0.14, 0.14, -0.08, 0.10, 0.00),   # leaves_low
    1190: (0.00, 0.30, -0.10, 0.06, 0.02),   # leaves_mid
    1198: (0.00, 0.50, 0.00, 0.00, 0.00),   # leaves_near
    1204: (-0.35, 0.00, 0.08, 0.00, 0.00),   # leaves_low
    1209: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1214: (0.35, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1219: (0.00, 0.00, -0.08, 0.00, -0.08),   # leaves_far
    1223: (0.00, 0.00, -0.16, -0.10, 0.00),   # leaves_tall
    1228: (0.00, 0.00, -0.20, 0.00, 0.00, 0.85),   # leaves_mid
    1229: (0.14, -1.14, 0.00, 0.00, 0.00),   # leaves_tall
    1234: (0.00, -0.60, -0.08, -0.05, 0.00),   # leaves_low
    1235: (-1.00, 0.00, -1.30, 0.00, 0.00),   # leaves_mid
    1236: (0.00, 0.00, 0.50, 0.00, 0.00),   # leaves_tall
    1240: (0.00, 0.00, 0.06, -0.05, 0.00),   # leaves_mid
    1244: (0.71, 0.71, 0.30, 0.00, 0.00),   # leaves_mid
    1245: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_tall
    1248: (0.00, 0.00, -0.30, -0.15, 0.00),   # leaves_near
    1249: (-0.25, -0.25, 0.00, 0.00, 0.00),   # leaves_low
    1250: (0.20, 0.00, 0.10, 0.00, 0.00),   # leaves_mid
    1251: (0.00, 1.00, 0.35, -0.10, -0.49),   # leaves_tall
    1254: (-0.14, 0.14, -0.10, 0.00, 0.00),   # leaves_near
    1255: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1256: (0.00, 0.00, 0.50, 0.00, 0.00),   # leaves_mid
    1257: (0.00, 0.00, -0.08, 0.40, -0.33),   # leaves_tall
    1264: (0.07, 0.07, 0.00, 0.00, 0.00, 0.78),   # leaves_near
    1265: (0.00, 0.00, 0.54, 0.00, 0.00),   # leaves_mid
    1266: (0.30, 0.00, -0.16, 0.10, 0.08),   # leaves_tall
    1270: (0.00, 0.00, 0.20, -0.05, 0.00),   # leaves_near
    1276: (0.00, 0.00, 0.40, -0.30, 0.00),   # leaves_tall
    1280: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_near
    1281: (0.35, 0.35, -0.10, 0.00, 0.00, 0.92),   # leaves_low
    1282: (0.00, 0.00, -0.14, -0.32, 0.08),   # ?
    1287: (1.00, 0.00, 0.00, 0.00, 0.00),   # leaves_tall
    1291: (0.07, 0.07, -0.16, 0.30, -0.08),   # leaves_low
    1292: (0.14, 0.14, 0.00, 0.00, 0.00),   # leaves_mid
    1293: (0.00, 0.00, 0.42, -0.05, 0.08),   # leaves_tall
    1302: (0.00, 0.00, -0.35, 0.00, 0.00),   # leaves_tall
    1308: (0.35, 0.35, 0.28, 0.30, -0.08),   # leaves_mid
    1309: (0.00, 0.00, 0.08, -0.10, -0.08),   # leaves_tall
    1310: (0.00, 0.00, 0.00, 0.55, 0.00),   # leaves_far
    1311: (0.00, 0.00, 0.10, 0.25, 0.00),   # leaves_far
    1313: (0.00, 0.00, -1.00, 0.00, 0.00),   # leaves_mid
    1320: (0.00, 0.00, 0.35, 0.00, 0.00),   # ?
    1331: (0.00, 0.00, 0.00, 0.00, 0.00, 0.78),   # leaves_low
    1341: (0.00, 0.30, 0.00, 0.00, 0.00),   # leaves_low
    1359: (0.00, 0.60, 0.00, 0.00, 0.00),   # leaves_low
    1360: (0.00, 0.00, 0.00, 0.15, 0.16),   # leaves_far
    1372: (0.00, 0.30, -0.30, 0.00, 0.00),   # leaves_low
    1373: (-0.60, 0.00, 0.00, 0.00, 0.00),   # leaves_tall
    1389: (0.00, 1.00, 0.00, 0.00, 0.00),   # leaves_low
    1394: (0.35, 0.35, 0.10, 0.00, 0.00),   # leaves_far
    1407: (-0.00, -1.00, 0.00, 0.00, 0.00),   # leaves_tall
    1424: (0.00, 0.30, -0.50, 0.00, 0.00),   # leaves_mid
    1425: (-1.00, 0.00, 0.00, 0.00, 0.00),   # leaves_tall
    1440: (0.00, 0.00, -0.20, 0.00, 0.00),   # leaves_mid
    1463: (-0.30, 0.20, -0.50, 0.00, 0.00),   # leaves_mid
    1465: (0.00, 0.00, 0.00, 0.30, 0.00),   # leaves_far
    1475: (0.00, 0.60, -0.30, 0.00, 0.00),   # ?
    1493: (0.00, 0.60, 0.30, 0.00, 0.00),   # leaves_low
    1508: (0.42, 0.42, 0.00, 0.00, 0.00),   # ?
    1524: (0.30, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1525: (0.97, 0.27, 0.00, 0.00, 0.00),   # leaves_mid
    1526: (-2.00, -1.00, -0.30, 0.00, 0.00),   # leaves_tall
    1536: (0.00, 0.00, 0.20, -0.10, 0.00),   # ?
    1553: (-0.00, -0.40, 0.00, 0.00, 0.00),   # leaves_low
    1554: (-0.71, 0.71, -0.30, 0.00, 0.00),   # ?
    1555: (0.00, 0.00, 0.00, -0.30, 0.00),   # leaves_tall
    1568: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_near
    1572: (0.60, 0.00, 0.00, 0.00, 0.00),   # leaves_far
    1583: (-0.00, -0.35, 0.00, 0.00, 0.00),   # ?
    1604: (-0.00, -0.50, 0.18, -0.05, 0.00),   # leaves_near
    1614: (0.00, 0.00, 0.00, 0.00, 0.00, 0.85),   # leaves_far
    1616: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_near
    1617: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1618: (-0.60, 0.30, -0.30, -0.10, 0.00),   # leaves_tall
    1621: (0.00, 0.00, 0.20, 0.30, 0.00),   # leaves_far
    1628: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1629: (-0.42, 0.42, -0.30, 0.00, 0.00),   # ?
    1642: (0.00, 0.20, -0.10, 0.00, 0.00),   # leaves_low
    1649: (0.00, 0.00, -0.08, 0.10, 0.00),   # leaves_far
    1651: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1652: (-0.00, -0.60, -0.50, 0.00, 0.00),   # ?
    1660: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1661: (-0.35, 0.00, 0.10, 0.00, 0.00),   # leaves_mid
    1669: (0.00, 1.10, -0.12, 0.00, 0.00),   # ?
    1671: (-0.30, 0.00, 0.30, 0.00, 0.00),   # leaves_far
    1673: (-0.10, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1674: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_mid
    1678: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_near
    1679: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_mid
    1680: (-0.00, -1.50, -0.25, 0.00, 0.00),   # leaves_tall
    1684: (0.00, 0.00, 0.00, 0.40, 0.08),   # leaves_far
    1689: (0.00, 0.35, 0.00, 0.00, 0.00),   # ?
    1695: (0.00, 0.00, -0.16, 0.15, -0.16),   # leaves_far
    1698: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1699: (0.00, 0.00, 0.00, 0.10, -0.08),   # leaves_mid
    1700: (0.00, 0.00, 0.16, -0.20, -0.08),   # leaves_far
    1707: (0.00, 0.00, 0.00, 0.10, 0.00),   # leaves_far
    1713: (0.20, 0.00, 0.10, 0.00, 0.00),   # leaves_near
    1714: (0.00, 0.00, 0.08, 0.05, -0.16),   # leaves_low
    1715: (-0.08, 0.42, 0.40, 0.00, 0.00),   # leaves_tall
    1719: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_near
    1720: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1721: (0.00, 0.00, 0.10, 0.00, 0.00),   # ?
    1725: (0.00, 0.00, -0.16, -0.22, 0.00),   # leaves_near
    1726: (-0.49, 0.14, 0.00, 0.30, -0.08),   # leaves_low
    1727: (0.00, 0.30, 0.08, 0.10, -0.08, 0.85),   # leaves_mid
    1728: (0.35, 0.00, -0.18, 0.22, -0.25),   # leaves_tall
    1733: (-0.42, 0.42, -0.20, -0.10, 0.00),   # leaves_tall
    1739: (0.00, 0.00, 0.00, 0.00, -0.08),   # leaves_low
    1747: (0.00, 0.00, -2.16, 0.00, 0.08),   # leaves_tall
    1751: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_near
    1752: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_low
    1761: (0.00, 0.00, 0.00, 0.00, 0.00),   # leaves_mid
    1762: (0.00, 0.00, -0.40, -0.10, 0.00),   # ?
    1763: (0.00, 0.00, 0.00, -0.30, 0.00),   # leaves_far
    1769: (0.55, 0.05, -0.10, 0.00, 0.00),   # leaves_low
    1770: (0.00, 0.00, 0.00, 0.00, 0.00),   # ?
    1771: (0.25, -0.25, 0.00, 0.00, 0.00),   # leaves_tall
    1784: (0.00, 0.00, 1.40, 0.00, 0.00),   # leaves_tall
    1788: (-0.18, 0.18, 0.16, -0.15, 0.00, 0.85),   # leaves_near (twenty-second step)
    1789: (-0.71, 0.71, 0.60, 0.30, 0.08),   # leaves_mid
    1796: (-0.60, 0.00, -0.30, 0.00, 0.00),   # leaves_far
    1804: (-0.14, 0.14, 0.00, 0.00, 0.00),   # leaves_low
    1805: (-0.30, -0.30, 0.20, 0.00, 0.00),   # leaves_mid
    1810: (0.00, 0.00, -0.50, 0.00, 0.00),   # ?
    1816: (0.46, -0.04, -0.10, 0.00, 0.00),   # leaves_near
    1817: (0.00, 0.00, 0.00, 0.00, 0.00),   # ?
    1821: (0.00, 0.00, 0.40, -0.10, 0.00),   # ?
    1826: (0.00, 0.00, 0.16, -0.15, 0.00),   # leaves_near
    1828: (0.00, 0.30, 0.00, 0.00, 0.00),   # leaves_mid
    1835: (-0.00, -0.50, 0.10, -0.12, 0.08),   # leaves_tall
    1838: (0.00, -0.60, 0.00, 0.00, 0.00, 0.78),   # leaves_near
    1839: (-1.00, 0.00, -0.30, 0.00, 0.00),   # ?
    1840: (0.00, 0.00, 0.08, -0.05, -0.08),   # leaves_tall
    1845: (0.30, 0.00, 0.00, 0.00, 0.00),   # leaves_mid
    1846: (0.00, 0.00, -0.16, 0.10, -0.16),   # leaves_tall
    1855: (0.00, 0.00, 0.75, 0.00, 0.00),   # ?
    1856: (0.42, 0.42, 0.00, 0.00, 0.00),   # leaves_tall
    1857: (0.00, 0.00, 0.30, -0.15, 0.00),   # leaves_far
    1858: (0.00, 0.00, 0.00, 0.10, 0.00),   # ?
    1860: (0.00, 0.30, 0.00, 0.00, 0.00),   # leaves_low
    1867: (0.00, 0.00, -0.20, 0.30, 0.00),   # leaves_far
    1869: (0.00, 0.00, -0.08, 0.05, 0.00),   # leaves_low
    1875: (0.00, 0.00, 0.35, 0.00, 0.00),   # leaves_tall
    1879: (0.00, 0.65, 0.00, 0.00, 0.00, 0.85),   # leaves_low
    1880: (0.21, 0.21, -0.46, -0.15, 0.00),   # leaves_mid
    1881: (0.00, 0.00, 0.00, 0.10, 0.00),   # leaves_far
    1900: (0.00, 0.30, -0.22, 0.00, 0.16),   # leaves_mid
    1913: (0.00, 0.00, -0.08, 0.05, -0.16),   # leaves_mid
    1929: (-0.21, 0.21, 0.00, 0.00, 0.00),   # leaves_tall
    1945: (-0.57, 0.07, 0.10, 0.00, 0.00),   # leaves_far
    2289: (0.00, 0.10, 0.00, 0.00, 0.00),   # leaves_low
    2372: (0.00, 0.35, 0.10, 0.00, 0.00),   # leaves_far
    2587: (-0.00, -0.20, 0.00, 0.00, 0.00),   # leaves_far
}          # {leaf number: (dx, dy, dz, tilt change, heading change[, scale])}: metres, radians, and (twenty-second step) an
                        # optional sixth number that scales the leaf about its navel (default 1). The number is the order the
                        # leaf was drawn in (every leaf() call, the discarded ones too; --leaf-table lists them). A standing leaf's
                        # stem keeps its foot and goes to the moved navel. No random number is drawn by this
LEAF_SKIP = [386, 398, 424, 536, 572, 579, 759, 767, 796, 962, 986, 1282, 1320, 1342, 1475, 1508, 1536, 1551, 1554, 1583, 1629, 1652, 1669, 1675, 1689, 1721, 1723, 1762, 1770, 1783, 1810, 1817, 1821, 1827, 1839, 1855, 1857, 1858, 1871, 1944, 1953]          # leaf numbers drawn into the discard batch (with their stems and vines)
HERO_BUDS = [           # buds placed by hand: (x, y, height of the bud's base above the water, bud height, azimuth, lean, turn)
    (5.6, 4.9, 2.3, 0.8, 20.0, 14.0, 0.0),      # beside the hero, a little higher and behind
]
# -- the dry brush at the edges (ninth step; the compositor, after the Kuwahara; Docs/art/PAINTERLY_RECIPE.md section 6).
# The finished picture is pushed sideways by a noise field: inside a flat block of colour that changes nothing, at
# an edge it pulls one colour into the other, so only the edges change. Two fields: a slow one everywhere (the edge
# meanders, like a line drawn by hand) and a fine one only at strong edges (bristle teeth across the edge, like a
# dry flat brush dragged over it). Lengths are in pixels of a 1920-wide picture and scale with --size.
BRUSH = 1.0             # overall strength, multiplies both fields: 0 = off (the picture exactly as before), 1 = as set below, 2 = double
BRUSH_WOBBLE = 0.0      # px: how far every edge wanders from where the 3D put it (slow, whole picture; up = more hand-drawn, >4 = wobbly)
                        # (twenty-second step: was 1.5. The push moves whole pixels, so along a long shallow edge it left little
                        # stairs, even after the SMAA; off, the edges are clean lines. The SMAA still runs over the picture)
BRUSH_WOBBLE_SIZE = 60.0  # px: length of one wander (up = longer, gentler waves; down = a nervous line)
BRUSH_TEETH = 0.0       # (twenty-second step) the bristle teeth on or off: 1 = as set below, 0 = none (Roma 2026-11-15: "边缘有种不平整
                        #的感觉……边缘干净，分明一点")
BRUSH_FRAY = 8.0        # px: how far the bristle teeth reach across a strong edge (up = hairier, >12 = scratchy; 0 = no teeth)
BRUSH_BRISTLE = 2.5     # px: width of one tooth (down = finer, drier; below ~2 it turns to pixel speckle; 4 = torn paper)
BRUSH_STRETCH = 4.0     # a tooth's length to its width in the bristle noise (1 = ragged blobs; 3..6 = clean streaks like bristle marks)
BRUSH_SPARSE = 0.2      # how many bristles stay put: 0 = every one moves (an even saw along the edge); 0.3..0.5 = a few long drags
                        # with clean edge between, like a dry brush; up to 0.8 = only a rare scratch
BRUSH_HAND = 0.0        # which way the teeth point: 0 = across each edge (the target), 1 = all along BRUSH_ANGLE (one hand direction)
BRUSH_ANGLE = 25.0      # degrees from screen-right, anticlockwise: the hand's direction, used as far as BRUSH_HAND says
BRUSH_PATCH = 0.5       # share of the edges that get teeth (1 = every edge all along; down = longer clean stretches between dragged ones)
BRUSH_PATCH_SIZE = 110.0  # px: length of a dragged or clean stretch along an edge
BRUSH_EDGE = 0.12       # the step of colour (distance in linear RGB, 0..1.7) an edge needs for full teeth; half of it gets none
                        # (down = softer, closer colours fray too; up = only the strongest edges, dark leaf against pale sky)
BRUSH_EDGE_BLUR = 8.0   # px: blur before the edges are found (up = a wider band beside each edge can get teeth, and thin things count less)
BRUSH_THIN = 14.0       # px: lines up to about twice this wide (veins, stems, reeds) are taken out before the edges are found, so
                        # they keep clean sides (0 = off: a pale vein on a dark leaf then gets teeth and looks broken, a stem hairy;
                        # 7 = thin stems clean, the thick near ones hairy; 14 = the near stems of the close camera clean too)
BRUSH_FAR = 0.8         # how far the teeth fade into the distance, with the air (0 = as strong far as near; 1 = none at the far wall)
BRUSH_KEEP_PROPS = 1.0  # 1 = Lulu, the dog, the boat and the oars get neither field (their shapes stay); 0 = treated like the rest
BRUSH_KEEP_FLOWERS = 1.0  # 1 = flowers, buds and seed heads get no teeth (clean petals; they still wobble); 0 = teeth like the leaves
BRUSH_AA = True         # True = smooth the pixel steps the push leaves on the teeth (SMAA); False = hard, pixel-stepped teeth
BRUSH_DEBUG = False     # True = render the teeth mask instead (cyan = teeth, red = the props kept out, white = both), for setting BRUSH_EDGE
# ================================================================

ap = argparse.ArgumentParser()
ap.add_argument("--out", required=True, help="PNG path without extension; _boat, _low and _side are added")
ap.add_argument("--blend", default="", help="where to save the scene (optional)")
ap.add_argument("--seed", type=int, default=7)
ap.add_argument("--size", type=int, default=2560)
ap.add_argument("--brush", type=int, default=3, help="Kuwahara size; 0 = none")
ap.add_argument("--flat", type=float, default=FLAT, help="flatness, 0 (v4 shading) .. 1 (flat paint)")
ap.add_argument("--steps", type=int, default=STEPS, help="values of light per surface")
ap.add_argument("--patches", type=float, default=PATCHES, help="brush patches inside a leaf at full flatness")
ap.add_argument("--shots", default="boat,low,side,close", help="which cameras to render, comma-separated")
ap.add_argument("--debug-light", action="store_true", help="show the light before it is cut (grey, /4), for setting CUT_LO/HI")
ap.add_argument("--debug-albedo", action="store_true", help="show each surface's own colour, before any light")
ap.add_argument("--label-heads", action="store_true",
                help="print (and write <out>_<shot>_heads.csv) where every generated head is in each camera, and which "
                     "heads cut through a leaf; the pictures are not changed (Tools/diag/label_heads.py draws the labels on)")
ap.add_argument("--table-only", action="store_true", help="with --label-heads: the tables only, no render (fast, for placing)")
ap.add_argument("--leaf-table", action="store_true",
                help="write <out>_leaves.json (every drawn leaf as a disc with its number, every stem with its leaf, the cameras) "
                     "and stop, for Tools/diag/leaf_untangle.py")
ap.add_argument("--id-pass", action="store_true",
                help="instead of the pictures: per camera <out>_<shot>_id.npy (which leaf / stem / head each pixel shows, and "
                     "how far), for Tools/diag/leaf_seams.py (the cuts that are really seen); nothing else is rendered")
ap.add_argument("--set", action="append", default=[], metavar="NAME=VALUE",
                help="override any number in the LOOK block, e.g. --set LIT_HUE=0 --set WATER=(0.4,0.7,0.7); repeatable")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
FLAT, STEPS, PATCHES = max(0.0, min(1.0, args.flat)), max(2, args.steps), args.patches
for _kv in args.set:
    import ast
    _k, _v = _kv.split("=", 1)
    _k = _k.strip()
    if not _k.isupper() or _k not in globals():
        raise SystemExit(f"[scene_layers] --set: no LOOK number called {_k}")
    globals()[_k] = ast.literal_eval(_v.strip())
    print(f"[scene_layers] {_k} = {globals()[_k]!r}")
if FORM > 0:
    # (nineteenth step) with real light the painted stand-ins for it step back
    SUN_PATCH *= 1.0 - FORM
    LIGHT_TRANS_SHADOW *= 1.0 - FORM
    LIGHT_STEM *= 1.0 - FORM
    WASH *= 1.0 + (FORM_WASH - 1.0) * FORM
    LIGHT_DEPTH *= 1.0 + (FORM_DEPTH_MAX - 1.0) * FORM
    LIGHT_DEPTH_RANGE = tuple(a + (b - a) * FORM for a, b in zip(LIGHT_DEPTH_RANGE, FORM_DEPTH_RANGE))
rnd = random.Random(args.seed)
R = rnd.uniform
aux = random.Random(args.seed + 1001)       # for choices the fifth version adds: never touches rnd, so the leaves stay put
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))


def lerp(a, b, t):
    return a + (b - a) * t


def lin(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def C(r, g, b):
    return (lin(r), lin(g), lin(b), 1.0)


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))


WHITE, BLACK = C(1, 1, 1), C(0, 0, 0)

# ---------------------------------------------------------------- the palette (as seen on screen)
PAD = [C(0.74, 0.86, 0.42), C(0.58, 0.80, 0.50), C(0.86, 0.88, 0.50), C(0.46, 0.76, 0.62)]
LOW = [C(0.08, 0.44, 0.46), C(0.12, 0.52, 0.50), C(0.06, 0.36, 0.42), C(0.10, 0.48, 0.38)]
MID = [C(0.20, 0.66, 0.54), C(0.30, 0.76, 0.62), C(0.34, 0.72, 0.38), C(0.16, 0.60, 0.60)]
TALL = [C(0.66, 0.86, 0.30), C(0.80, 0.90, 0.36), C(0.48, 0.84, 0.44), C(0.56, 0.88, 0.62)]
# (the far wall is where the light is: it was deep blue, a dark lid behind everything. In the light reference the
# furthest things are the palest and warmest, and the darks are in front.)
FAR = [C(0.52, 0.80, 0.42), C(0.66, 0.86, 0.46), C(0.44, 0.78, 0.56), C(0.74, 0.88, 0.52)]
NEAR = [C(0.04, 0.40, 0.34), C(0.08, 0.44, 0.26), C(0.03, 0.34, 0.36)]      # deep, but green: a step darker they went to a muddy olive-black in the shade
OLD = [C(0.70, 0.62, 0.30), C(0.62, 0.56, 0.28), C(0.76, 0.68, 0.36)]    # (were rust: the target has no orange but the boat)
RUST = C(0.74, 0.44, 0.20)
STEM = [C(0.58, 0.64, 0.24), C(0.32, 0.54, 0.32), C(0.22, 0.42, 0.40), C(0.70, 0.58, 0.24), C(0.50, 0.36, 0.20)]
# (heart, tips): cream going to blush as in LULU-river.jpg; white going to rose; pale pink going to deep rose; and
# the dark one for the buds that stand in front of the light
PETAL = [(C(1.0, 0.97, 0.88), C(1.0, 0.84, 0.74)), (C(1.0, 0.97, 0.90), C(1.0, 0.80, 0.68)), (C(1.0, 0.94, 0.84), C(1.0, 0.76, 0.64)), (C(1.0, 0.86, 0.74), C(1.0, 0.72, 0.60))]    # (all cream to coral, as in the target; were pink, rose and a dark red)
BALL = [C(0.38, 0.50, 0.90), C(0.56, 0.44, 0.88), C(0.30, 0.66, 0.82), C(0.80, 0.66, 0.92)]
REED = [C(0.62, 0.78, 0.28), C(0.36, 0.64, 0.36), C(0.18, 0.48, 0.44), C(0.78, 0.80, 0.36)]
STROKE = [C(0.06, 0.26, 0.34), C(0.10, 0.22, 0.42), C(0.22, 0.24, 0.52), C(0.08, 0.34, 0.36), C(0.56, 0.80, 0.80), C(0.80, 0.90, 0.84), C(0.90, 0.78, 0.86)]
# v4 tone -> the flat look's tone for the same leaf (FLAT_TONES).
# (Written raw, not through C(): Blender 5.2 keeps a bmesh loop colour as sRGB bytes, so what is written is read back
# as sRGB and linearised; a C() value is linearised twice and shows much darker than its numbers. The v4 palettes
# above have always gone through that, and were tuned through it; Tools/diag/vcol_roundtrip.py shows it.)
FLAT_TONE_OF = {}
for _name, _flat in FLAT_TONES.items():
    for _old, _new in zip(globals()[_name], _flat):
        FLAT_TONE_OF.setdefault(_old, (_new[0], _new[1], _new[2], 1.0))


def centre_x(y):
    # (it winds more, and tighter: the stream closes on itself within thirty metres; Roma, 2026-11-12: "应该更紧凑")
    return 5.5 * math.sin(y / 15.0) + 1.4 * math.sin(y / 6.5 + 1.0)


HALF = 2.7          # half the open water of the stream (was 4.4)

EARTH = [C(0.72, 0.52, 0.34), C(0.62, 0.42, 0.30), C(0.80, 0.62, 0.40)]
MUD = C(0.46, 0.34, 0.26)
MOSS = [C(0.40, 0.58, 0.30), C(0.54, 0.66, 0.32), C(0.26, 0.46, 0.32), C(0.64, 0.70, 0.36)]
STONE = [C(0.76, 0.74, 0.82), C(0.66, 0.68, 0.76), C(0.82, 0.80, 0.78)]


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def wobble(x, y):
    """A cheap slow noise, -1..1."""
    return (math.sin(x * 0.83 + y * 0.31) + math.sin(x * 0.37 - y * 0.71 + 1.3) + math.sin(x * 1.9 + y * 1.3 + 4.0) * 0.5) / 2.5


def shore(y, side):
    """How far from the middle of the stream the land begins on one side: never straight, with small coves."""
    s = 1.7 if side > 0 else 0.0
    cove = max(0.0, math.sin(y / 11.0 + s * 2.0)) ** 6 * 3.2
    return HALF + 0.8 * math.sin(y / 4.3 + s) + 0.45 * math.sin(y / 1.9 + s * 3.0) + cove


def shore_dist(x, y):
    """Metres past the shore line (negative: in the water)."""
    side = 1 if x >= centre_x(y) else -1
    return abs(x - centre_x(y)) - shore(y, side)


def _bank(x, y, lift):
    d = shore_dist(x, y)
    if d < -0.2:
        return -0.5
    w = wobble(x, y)
    z = -0.5 + 0.62 * smooth(-0.2, 0.9 + 0.4 * w, d)                    # the mud shelf: out of the water to a hand's height
    z += lift * 0.30 * smooth(1.6 + w * 0.7, 2.1 + w * 0.7, d)           # first step
    z += lift * 0.34 * smooth(4.4 + w * 1.2, 5.0 + w * 1.2, d)           # second
    z += (0.05 * w + 0.015 * max(0.0, d)) * (0.4 + 0.6 * lift)
    return z


def layout_z(x, y):
    """The fourth version's land. Only used where its answer decides whether a random number is drawn (a pad in
    the water, a ring round a stem), so the random sequence, and every leaf, stays where it was."""
    return _bank(x, y, 1.0)


def ground_z(x, y):
    """The land (Roma, 2026-11-12: with no ground at all "也是不对的，应该有点泥土，就让它变得更有层次感"; targets
    LULU-river.jpg, target_river_5_bank.png, river/3.jpg). Low, never a mound: wet mud shelving out of the water,
    then a step up to a flat of earth and moss, then another, each with its own ragged edge. In the fifth version
    the steps are cut to BANK_LIFT: the target's bank is low and flat."""
    z = _bank(x, y, BANK_LIFT)
    if BANK_ROLL > 0:
        # (Roma, 2026-11-22: "所有的地面其实全部都是平的……应该是有一些高低起伏的……长荷叶的那个岸边，它应该也是有些高高低低的")
        # slow humps and shallow dips on the land, none at the water's edge (the mud shelf stays), growing a little inland
        d = shore_dist(x, y)
        if d > BANK_ROLL_FROM:
            s = BANK_ROLL_SIZE
            n = (math.sin(x / s + 0.7 * math.sin(y / (s * 1.3))) * math.sin(y / (s * 0.8) + 1.9)
                 + 0.5 * math.sin(x / (s * 0.45) + y / (s * 0.6) + 0.4))             # about -1.5..1.5
            hump = max(-0.2, n / 1.5)                                                # humps full, dips shallow (no puddles)
            z += BANK_ROLL * hump * smooth(BANK_ROLL_FROM, BANK_ROLL_FROM + 2.5, d) * (1.0 + 0.04 * min(d, 12.0))
    return z


def ground_colour(x, y, z):
    side = 1 if x >= centre_x(y) else -1
    d = abs(x - centre_x(y)) - shore(y, side)
    w = wobble(x * 1.7 + 9.0, y * 1.7)
    if z < 0.03:
        return MUD
    if z < 0.16 + 0.05 * w:
        return mix(MUD, EARTH[1], 0.5)
    if d < 1.5 + 0.8 * w:
        return EARTH[0] if w > 0 else EARTH[2]
    if w < -0.45:
        return EARTH[1]                                                   # bare earth shows through, here and there
    g = MOSS[0] if w < 0.1 else MOSS[1] if w < 0.5 else MOSS[3]
    return mix(g, MOSS[2], smooth(6.0, 14.0, d))


# ---------------------------------------------------------------- builders (each kind into one bmesh)
CUR_ID = [0]                # (twenty-second step) --id-pass: leaf number + 1, or 300000 + the number of the leaf a stem carries
                            # (299999: a stem of no leaf), 0 = anything else


class Batch:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.col = self.bm.loops.layers.color.new("Col")
        # "Flat": one tone per thing (a leaf, a stem, a blade) for the flat look; where none is given it is "Col"
        self.flat = self.bm.loops.layers.color.new("Flat")
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        # (twenty-second step) --id-pass: every face knows which leaf (or which leaf's stem) it belongs to
        self.lid = self.bm.faces.layers.int.new("lid") if args.id_pass else None

    def face(self, verts, cols, uvs=None, flat=None):
        try:
            f = self.bm.faces.new(verts)
        except ValueError:
            return
        if self.lid is not None:
            f[self.lid] = CUR_ID[0]
        for k, loop in enumerate(f.loops):
            loop[self.col] = cols[k]
            loop[self.flat] = flat if flat is not None else cols[k]
            if uvs:
                loop[self.uv].uv = uvs[k]
        return f

    def finish(self, material, smooth=True):
        me = bpy.data.meshes.new(self.name)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        for p in me.polygons:
            p.use_smooth = smooth
        me.materials.append(material)
        return ob


LEAVES = []                 # (navel, radius, normal, batch name) of every drawn leaf, for --label-heads
LEAF_META = []              # (twenty-first step) alongside LEAVES: the leaf's number
LEAF_N = [0]                # the number the next leaf() call gets
TUBES_REC = []              # (twenty-second step, --leaf-table) (leaf it belongs to or -1, points, width) of every tube in "stems"
LEAF_MESH = []              # (twenty-second step, --leaf-table) (number, verts, triangles, navel, tilt, heading, radius, batch, fold, droop)
STEMS_REC = []              # (twenty-first step) (number of the leaf it carries or -1, points) of every drawn stem
STEM_OWNER = [-1]


def leaf_place(idx):
    """(twenty-first step) LEAF_MOVE / LEAF_SKIP for the leaf that will be number idx: (offset, tilt change, heading
    change, skipped)."""
    mv = tuple(LEAF_MOVE.get(idx, ())) + (0.0, 0.0, 0.0, 0.0, 0.0, 1.0)[len(LEAF_MOVE.get(idx, ())):]
    dx, dy, dz, dt, dh, sc = mv[:6]
    return Vector((dx, dy, dz)), dt, dh, idx in LEAF_SKIP, sc


def leaf(batch, at, radius, colour, tilt=0.0, heading=0.0, cup=0.10, wave=0.03, notch=False, fold=0.0, droop=0.0, placed=False):
    """A lotus leaf. `at` is its navel. It is tipped by `tilt` so that its upper face turns towards `heading`.
    UV: u = the way round (0..1), v = navel to rim (0..1): the material draws the veins from them.
    notch: a pad's V-shaped cut. fold: how far one side of the rim is folded up. droop: an old leaf, hanging."""
    idx = LEAF_N[0]
    LEAF_N[0] += 1
    if not placed and (LEAF_MOVE or LEAF_SKIP):
        # (twenty-first step) a leaf without a stem of its own (pads, the small ones on vines): moved or skipped here
        off, dt, dh, skip, sc = leaf_place(idx)
        at, tilt, heading, radius = Vector(at) + off, tilt + dt, heading + dh, radius * sc
        if skip:
            batch = discard
    _id_before = CUR_ID[0]
    CUR_ID[0] = idx + 1
    seg, rings = 40, 6
    if LEAF_ROUND > 0:
        seg, rings = int(round(40 * (1 + 2 * LEAF_ROUND))), 6 + int(round(4 * LEAF_ROUND))
    ph, ph2, ph3 = R(0, 6.28), R(0, 6.28), R(0, 6.28)
    fold_at = R(0, 6.28)
    rot = Matrix.Rotation(heading, 4, "Z") @ Matrix.Rotation(tilt, 4, "Y")
    if batch.name != "discard":
        # (for --label-heads: each leaf as a disc, to find the heads that cut through one; a hanging old leaf is
        # narrower than its radius)
        LEAVES.append((Vector(at), radius * (1.0 - 0.45 * min(1.0, droop)), (rot @ Vector((0, 0, 1, 0))).to_3d().normalized(), batch.name))
        LEAF_META.append(idx)
    dark, light = mix(colour, BLACK, 0.16), mix(colour, C(1, 1, 0.8), 0.12)
    flat_tone = FLAT_TONE_OF.get(colour, colour)
    # (twelfth step) what the leaf_material needs to colour the inside of this leaf: its navel and radius, and two
    # numbers of its own worked out from where it stands (a hash of the navel: no random number is drawn here)
    # (twenty-second step: from where the leaf stood before LEAF_MOVE, so a moved leaf keeps its own wash)
    at0 = Vector(at) - leaf_place(idx)[0]
    hx = math.sin(at0[0] * 12.9898 + at0[1] * 78.233 + at0[2] * 37.719) * 43758.5453
    hy = math.sin(at0[0] * 39.3468 + at0[1] * 11.135 + at0[2] * 83.155) * 24634.6345
    # (fifteenth step) LeafD.x: where round this leaf (its own u, 0..1) WASH_MAIN_DIR points, for the main deep fan
    _loc = rot.to_3x3().inverted() @ Vector(WASH_MAIN_DIR).normalized()
    phi_main = (math.atan2(_loc.y, _loc.x) / math.tau) % 1.0
    # (sixteenth step) LeafD.y and LeafE: the leaf's own normal (for "seen against the sun")
    _nrm = (rot @ Vector((0, 0, 1, 0))).to_3d().normalized()
    leaf_info = ((at[0], at[1]), (at[2], radius), (hx - math.floor(hx), hy - math.floor(hy)), (phi_main, _nrm.z), (_nrm.x, _nrm.y))
    info_layers = [batch.bm.loops.layers.uv.get(nm) or batch.bm.loops.layers.uv.new(nm) for nm in ("LeafA", "LeafB", "LeafC", "LeafD", "LeafE")]
    centre = batch.bm.verts.new(Vector(at) + rot @ Vector((0, 0, -cup * radius * 0.5)))
    # (twenty-second step) --leaf-table: the leaf's own mesh, for Tools/diag/leaf_fix.py
    rec = args.leaf_table and batch.name != "discard"
    if rec:
        mv, mf, prev_ix = [tuple(centre.co)], [], None
    prev, prev_c = None, None
    for k in range(1, rings + 1):
        rho = k / rings
        row, row_c = [], []
        for i in range(seg):
            a = i / seg * math.tau
            r = radius * rho * (1 + 0.05 * math.sin(3 * a + ph) + 0.03 * math.sin(5 * a + ph2) + 0.012 * rho * math.sin(17 * a + ph3))
            z = cup * radius * (rho * rho - 0.5) + wave * radius * rho ** 3 * (math.sin(4 * a + ph) + 0.5 * math.sin(9 * a + ph2))
            # one side of the rim folded up and over
            near = max(0.0, math.cos(a - fold_at)) ** 3
            lift = fold * radius * near * max(0.0, rho - 0.55) ** 1.5 * 2.6
            if LEAF_FOLD_SOFT > 0:
                # (twenty-second step) a curl, not a fold: lower, and rising from the navel with no crease (rho^3 reaches
                # the same height at the rim as the creased profile), the rim drawn in less
                soft_ = fold * radius * math.sqrt(near) * 0.785 * rho ** 3       # (and wider round the rim: cos^1.5)
                lift = (lift + (soft_ - lift) * LEAF_FOLD_SOFT) * (1.0 - 0.4 * LEAF_FOLD_SOFT)
            z += lift
            r -= lift * 0.55 * (1.0 - 0.6 * LEAF_FOLD_SOFT)
            # an old leaf hangs from its navel like a shut umbrella
            z -= droop * radius * rho ** 1.6
            r *= 1.0 - droop * 0.45 * rho
            if notch and LEAF_ROUND > 0 and LEAF_NOTCH_ROUND > 0:
                # (twenty-first step) the lips of the pad's notch rounded: the rim draws back near the cut
                w_ = math.tau / 40
                ad = min(a, max(0.0, a - w_), math.tau - a) if a >= w_ else 0.0
                r *= 1.0 - LEAF_NOTCH_ROUND * LEAF_ROUND * rho ** 3 * math.exp(-(ad / 0.12) ** 2)
            row.append(batch.bm.verts.new(Vector(at) + rot @ Vector((math.cos(a) * r, math.sin(a) * r, z))))
            row_c.append(mix(dark, light, 0.2 + 0.8 * rho * (0.6 + 0.4 * math.sin(a + ph))))
        if rec:
            row_ix = list(range(len(mv), len(mv) + seg))
            mv += [tuple(v.co) for v in row]
        for i in range(seg):
            if notch and (i == 0 if seg == 40 else i < seg / 40.0):
                continue
            j = (i + 1) % seg
            if rec:
                if prev is None:
                    mf.append((0, row_ix[i], row_ix[j]))
                else:
                    mf += [(prev_ix[i], row_ix[i], row_ix[j]), (prev_ix[i], row_ix[j], prev_ix[j])]
            u0, u1 = i / seg, (i + 1) / seg
            if prev is None:
                f = batch.face([centre, row[i], row[j]], [dark, row_c[i], row_c[j]], [((u0 + u1) * 0.5, 0.0), (u0, rho), (u1, rho)], flat=flat_tone)
            else:
                rp = (k - 1) / rings
                f = batch.face([prev[i], row[i], row[j], prev[j]], [prev_c[i], row_c[i], row_c[j], prev_c[j]], [(u0, rp), (u0, rho), (u1, rho), (u1, rp)], flat=flat_tone)
            if f is not None:
                for loop in f.loops:
                    for lay, val in zip(info_layers, leaf_info):
                        loop[lay].uv = val
        prev, prev_c = row, row_c
        if rec:
            prev_ix = row_ix
    if rec:
        LEAF_MESH.append((idx, mv, mf, tuple(at), tilt, heading, radius, batch.name, fold, droop))
    CUR_ID[0] = _id_before


def tube(batch, points, colours, width, sides=5, taper=0.4, flat=None):
    """A thin tube through the points (a stem, a thread). `flat`: its one tone for the flat look."""
    _id_before = CUR_ID[0]
    if _id_before == 0:
        CUR_ID[0] = 300000 + STEM_OWNER[0]
    if args.leaf_table and batch.name == "stems":
        TUBES_REC.append((CUR_ID[0] - 300000, [tuple(p) for p in points], width))
    try:
        _tube(batch, points, colours, width, sides, taper, flat)
    finally:
        CUR_ID[0] = _id_before


def _tube(batch, points, colours, width, sides, taper, flat):
    n = len(points)
    rings = []
    for k, p in enumerate(points):
        w = width * (1.0 - taper * k / max(1, n - 1))
        rings.append([batch.bm.verts.new(Vector(p) + Vector((math.cos(a) * w, math.sin(a) * w, 0))) for a in [s / sides * math.tau for s in range(sides)]])
    tone = flat or colours[(n - 1) // 2]               # the flat look: the whole tube one tone
    for k in range(n - 1):
        c0, c1 = colours[k], colours[k + 1]
        for i in range(sides):
            j = (i + 1) % sides
            batch.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], [c0, c0, c1, c1], flat=tone)


def stem(batch, foot, top, colour, width=0.05):
    """From under the water to under the leaf: leaning, bowed, dark and wet at the foot, paler towards the leaf."""
    foot, top = Vector(foot), Vector(top)
    # one long bow and a smaller one against it: an S, never a stick
    bow = Vector((R(-1, 1), R(-1, 1), 0)) * (top - foot).length * 0.09
    bow2 = Vector((R(-1, 1), R(-1, 1), 0)) * (top - foot).length * 0.035
    n = 12
    pts = [foot.lerp(top, k / n) + bow * math.sin(k / n * math.pi) + bow2 * math.sin(k / n * math.tau) for k in range(n + 1)]
    cols = [mix(mix(colour, BLACK, 0.45), mix(colour, C(1, 1, 0.7), 0.15), min(1.0, k / n * 1.4)) for k in range(n + 1)]
    tube(batch, pts, cols, width, flat=FLAT_TONE_OF.get(colour))
    if batch.name != "discard":
        note_stem_foot(pts, width)
        STEMS_REC.append((STEM_OWNER[0], [tuple(q) for q in pts], width))
    return pts


STEM_FEET = []              # (x, y, width) where a drawn stem comes out of the water (thirteenth step: its ripple)


def note_stem_foot(pts, width):
    """Records where the stem through `pts` crosses the water (z = 0), if that is over water and not over the bank.
    Draws no random number."""
    for a, b in zip(pts, pts[1:]):
        if a.z < 0.0 <= b.z:
            t = -a.z / max(b.z - a.z, 1e-6)
            p = a.lerp(b, t)
            if ground_z(p.x, p.y) < -0.03:
                STEM_FEET.append((p.x, p.y, width))
            return


def standing_leaf(leaves, x, y, height, radius, tones, lean=0.5, tilt=0.35, stem_w=0.05, old=0.0, face=0.0):
    off = Vector((R(-1, 1), R(-1, 1), 0)) * lean * height * 0.25
    top = Vector((x, y, height)) + off
    # the boat's lane stays open: a leaf below the roof's height does not hang into the middle of the stream
    # (with the stream narrowed, leaves stood across it and the boat's camera looked into the back of one)
    if height < 3.4:
        cxt = centre_x(top.y)
        need = radius * 0.9 + 1.9
        if abs(top.x - cxt) < need:
            push = (need - abs(top.x - cxt)) * (1 if x >= centre_x(y) else -1)
            top.x += push
            x += push
    to_stream = math.atan2(-6.0, centre_x(y) - x) + R(-0.7, 0.7)
    if face:
        # (twenty-second step) turned part of the way to face down the stream (-y), where every camera stands looking up it:
        # an upright leaf facing straight across the stream is seen edge on from there, a thin spike
        to_stream += face * ((-math.pi / 2 - to_stream + math.pi) % math.tau - math.pi)
    gz = ground_z(x, y)
    # (twenty-first step) this leaf's number, and LEAF_MOVE / LEAF_SKIP for it: the stem follows the moved navel
    idx = LEAF_N[0]
    off, dt, dh, skip, sc = leaf_place(idx)
    top = top + off
    lb, sb = (discard, discard) if skip else (None, stems)
    STEM_OWNER[0] = idx
    if rnd.random() < old:
        # an old leaf: rust, shut, hanging
        leaf(lb or old_leaves, top, radius * R(0.5, 0.8) * sc, rnd.choice(OLD), tilt=R(0.1, 0.5) + dt, heading=to_stream + dh, cup=0.0, wave=0.07, droop=R(0.7, 1.3), placed=True)
        stem(sb, (x, y, gz - 0.3), top, STEM[4], width=stem_w * 0.8)
    else:
        leaf(lb or leaves, top, radius * sc, rnd.choice(tones), tilt=tilt * R(0.5, 1.2) + dt, heading=to_stream + dh, cup=R(0.06, 0.16), wave=R(0.02, 0.06), fold=R(0.2, 0.6) if rnd.random() < 0.3 else 0.0, placed=True)
        stem(sb, (x, y, gz - 0.3), top + Vector((0, 0, -0.04)), rnd.choice(STEM[:4]), width=stem_w * (0.7 + radius * 0.25))
        # from the taller leaves a vine hangs, and ends in a curl
        if height > 3.4 and rnd.random() < 0.22:
            vine(top + Vector((R(-1, 1), R(-1, 1), 0)) * radius * 0.6, R(1.0, min(3.2, height - 1.0)), skip=skip)
    STEM_OWNER[0] = -1
    if layout_z(x, y) < 0.0 and rnd.random() < 0.5:          # (v4's land decides: the random sequence must not move)
        ring(x, y, R(0.18, 0.5))


def vine(start, drop, skip=False):
    """A thin vine hanging from under a leaf: it sways out as it falls and ends in a small curl."""
    start = Vector(start)
    sway = Vector((R(-1, 1), R(-1, 1), 0)).normalized() * drop * R(0.08, 0.25)
    pts = [start + sway * math.sin(k / 10 * math.pi * 0.9) + Vector((0, 0, -drop * k / 10)) for k in range(11)]
    end, turn = pts[-1], R(0.12, 0.22)
    for k in range(1, 9):                                    # the curl
        a = k / 8 * math.pi * 1.7
        pts.append(end + sway.normalized() * math.sin(a) * turn * (1 - k / 12) + Vector((0, 0, -(1 - math.cos(a)) * turn * (1 - k / 12))))
    c = rnd.choice(STEM[:3])
    tube(discard if skip else stems, pts, [mix(c, BLACK, 0.2)] * len(pts), 0.016, sides=4, taper=0.6)
    for k in (3, 5, 7, 9):                                   # small leaves along it
        if rnd.random() < 0.7:
            leaf(discard if skip else details, pts[k] + Vector((R(-0.08, 0.08), R(-0.08, 0.08), 0)), R(0.07, 0.13), rnd.choice(MID + TALL), tilt=R(0.4, 1.2), heading=R(0, 6.28), cup=0.2, wave=0.0)


def fern(x, y, tall):
    """A fern not yet open: a stalk that ends rolled up in a spiral (LULU-river.jpg)."""
    gz = ground_z(x, y)
    lean = Vector((R(-1, 1), R(-1, 1), 0)).normalized()
    pts = [Vector((x, y, gz - 0.05)) + Vector((0, 0, tall * k / 6)) + lean * tall * 0.12 * (k / 6) ** 2 for k in range(7)]
    centre = pts[-1] + lean * tall * 0.16
    for k in range(1, 15):
        a = math.pi - k / 14 * math.pi * 2.6
        r = tall * 0.16 * (1 - k / 16)
        pts.append(centre + lean * math.cos(a) * r + Vector((0, 0, math.sin(a) * r)))
    c = rnd.choice(MOSS)
    tube(stems, pts, [mix(mix(c, BLACK, 0.3), c, min(1.0, k / 8)) for k in range(len(pts))], 0.03 + tall * 0.012, sides=5, taper=0.7)


def tuft(x, y, count, tall):
    """Grass on the bank: short blades, each bent its own way."""
    gz = ground_z(x, y)
    for _ in range(count):
        foot = Vector((x + R(-0.22, 0.22), y + R(-0.22, 0.22), gz - 0.03))
        h = tall * R(0.45, 1.0)
        lean = Vector((R(-1, 1), R(-1, 1), 0)) * h * R(0.15, 0.6)
        a = R(0, 6.28)
        side = Vector((math.cos(a), math.sin(a), 0))
        col = rnd.choice(MOSS + REED[:2])
        prev = None
        for k in range(5):
            t = k / 4
            p = foot + Vector((0, 0, h * t)) + lean * t * t
            w = (0.03 + tall * 0.02) * (1 - t) + 0.003
            cur = (details.bm.verts.new(p - side * w), details.bm.verts.new(p + side * w), mix(mix(col, BLACK, 0.35), mix(col, C(1, 1, 0.6), 0.25), t))
            if prev:
                details.face([prev[0], prev[1], cur[1], cur[0]], [prev[2], prev[2], cur[2], cur[2]], flat=col)
            prev = cur


def stone(x, y, radius):
    """A flat stone at the water's edge: a slab with a level top, pale against the mud (river/3.jpg)."""
    # (worn smooth: a low rounded pebble shape, not a prism. As six-sided slabs they were the blockiest thing in
    # the frame, run bank1)
    gz = max(ground_z(x, y), -0.12)
    n = 18
    h = radius * R(0.28, 0.45)
    a0, squash = R(0, 6.28), R(0.65, 0.9)
    ph = R(0, 6.28)
    c = rnd.choice(STONE)
    shade = mix(c, C(0.30, 0.30, 0.46), 0.5)
    profile = [(1.06, -0.12), (1.0, 0.25), (0.86, 0.68), (0.58, 0.93), (0.25, 1.0)]       # (radius, height) from foot to crown
    rows = []
    for rr, hh in profile:
        row = []
        for i in range(n):
            a = i / n * math.tau
            r = radius * rr * (1 + 0.10 * math.sin(2 * a + ph) + 0.05 * math.sin(3 * a + ph * 2))
            px, py = math.cos(a) * r, math.sin(a) * r * squash
            row.append((stones.bm.verts.new((x + px * math.cos(a0) - py * math.sin(a0), y + px * math.sin(a0) + py * math.cos(a0), gz + h * hh)), mix(shade, mix(c, WHITE, 0.12), max(0.0, hh))))
        rows.append(row)
    for k in range(len(rows) - 1):
        for i in range(n):
            j = (i + 1) % n
            q = [rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i]]
            stones.face([v for v, _ in q], [cc for _, cc in q])
    stones.face([v for v, _ in rows[-1]], [cc for _, cc in rows[-1]])


def petal(batch, base, out, up, length, width, c_in, c_out, opening, cup=0.35, twist=0.0):
    """One lotus petal, as a curved surface (Roma, 2026-11-12: the flowers were "很 blocky … 没有任何的流线型";
    they were four flat quads to a petal). It leaves the heart almost upright, bends outwards along its length
    by `opening` (radians from upright at the tip) and lifts again at the very tip; it is broadest past the
    middle and comes to a point; across, it is hollow like a spoon. Pale at the heart, deep at the tip and
    along the edges."""
    n_along, n_across = 9, 6
    side0 = out.cross(up).normalized()
    p = Vector(base)
    rows = []
    for k in range(n_along + 1):
        t = k / n_along
        # the angle from upright: little at the foot, most of it by two thirds, then the tip turns up again
        a = opening * (0.25 + 0.95 * smooth(0.0, 0.7, t)) - opening * 0.35 * smooth(0.75, 1.0, t)
        tangent = (out * math.sin(a) + up * math.cos(a)).normalized()
        if k > 0:
            p = p + tangent * (length / n_along)
        normal = (out * math.cos(a) - up * math.sin(a)).normalized()         # towards the outside of the flower
        side = (side0 * math.cos(twist * t) + normal * math.sin(twist * t)).normalized()
        # broad and round-shouldered, coming to a soft point only at the very end (a lotus petal is a wide
        # spoon; drawn narrow and evenly tapered the flower was a spiky star, run bank3)
        w = width * (max(0.0, math.sin(math.pi * min(1.0, 0.05 + t * 0.95) ** 0.7)) ** 0.5)
        row = []
        for j in range(n_across + 1):
            s = j / n_across * 2 - 1
            # hollow across: the edges stand towards the heart of the flower
            q = p + side * (s * w * 0.5) - normal * (cup * w * 0.5 * s * s)
            edge = abs(s) ** 2.5
            c = mix(mix(c_in, c_out, smooth(0.15, 0.95, t)), c_out, edge * 0.5)
            row.append((batch.bm.verts.new(q), c))
        rows.append(row)
    for k in range(n_along):
        for j in range(n_across):
            quad = [rows[k][j], rows[k][j + 1], rows[k + 1][j + 1], rows[k + 1][j]]
            batch.face([v for v, _ in quad], [c for _, c in quad])
    return [v.co.copy() for row in rows for v, _ in row]


FLOWER_HEADS = []           # (where, up, turn about up, width) of each open flower, for the generated head (FLOWER_ASSET)
BUD_HEADS = []              # (where, up, turn about up, height) of each bud (BUD_ASSET)
SEED_HEADS = []             # (where, up, turn about up, width across the top) of each seed head on its own stem (SEED_ASSET)


def flower(x, y, height, size, tone, bud=False):
    """A lotus. Open: four rings of petals, the outer ones laid wide and a little down, each ring inside it more
    upright, the innermost closed round the heart; a yellow heart with a fringe of stamens. A bud: plump at the
    foot, drawn to a point, its petals wrapped round one another. On a tall stem that leans and curves.
    With FLOWER_ASSET an open flower is still built exactly as before (every random number drawn in the same
    order), but into the discard batch; its place, lean, turn and width are kept in FLOWER_HEADS and the
    generated head stands there instead (see place_flower_heads)."""
    lean = Vector((R(-1, 1), R(-1, 1), 0)) * height * 0.12
    top = Vector((x, y, height)) + lean
    c_in, c_out = tone
    up = (Vector((0, 0, 1)) + lean.normalized() * 0.25 if lean.length > 0 else Vector((0, 0, 1))).normalized()
    ax = up.orthogonal().normalized()
    ay = up.cross(ax).normalized()
    start = R(0, 6.28)
    stem_to, stem_top = stems, top                  # (FLOWER_/BUD_SKIP and _MOVE change these; no random number is drawn)
    if bud:
        pts = []
        for ring_i, (count, opening, scale) in enumerate(((3, 0.34, 1.0), (3, 0.22, 0.92))):
            for i in range(count):
                a = start + (i + ring_i * 0.5) / count * math.tau
                out = ax * math.cos(a) + ay * math.sin(a)
                pts += petal(discard if BUD_ASSET else flowers, top, out, up, size * scale, size * 0.62, mix(c_in, c_out, 0.3), c_out, opening=opening, cup=0.9, twist=0.5)
        if BUD_ASSET:
            # its height: the furthest any of its petals reaches along its axis
            k = len(BUD_HEADS)
            dx, dy, dz, sc = BUD_MOVE.get(k, (0.0, 0.0, 0.0, 1.0))
            stem_top = top + Vector((dx, dy, dz))
            if k in BUD_SKIP:
                stem_to = discard
            BUD_HEADS.append((stem_top.copy(), up.copy(), start, max((p - top).dot(up) for p in pts) * sc))
    else:
        asset = FLOWER_ASSET
        petals_to, bits_to = (discard, discard) if asset else (flowers, details)
        pts = []
        for ring_i, (count, opening, scale) in enumerate(((6, R(1.15, 1.45), 1.0), (6, 0.85, 0.95), (5, 0.52, 0.86), (4, 0.24, 0.72))):
            for i in range(count):
                a = start + (i + ring_i * 0.5) / count * math.tau + R(-0.08, 0.08)
                out = ax * math.cos(a) + ay * math.sin(a)
                pts += petal(petals_to, top, out, up, size * scale * R(0.92, 1.08), size * 0.66 * scale, c_in, c_out, opening=opening * R(0.9, 1.1), cup=0.3 + 0.15 * ring_i, twist=R(-0.2, 0.2))
        # the heart, and the stamens round it
        seed_head(top + up * size * 0.02, size * 0.13, C(0.98, 0.84, 0.30), stemless=True, batch=bits_to)
        for i in range(26):
            a = i / 26 * math.tau
            out = ax * math.cos(a) + ay * math.sin(a)
            foot = top + out * size * 0.12
            tube(bits_to, [foot, foot + (out * 0.5 + up).normalized() * size * R(0.16, 0.24)], [C(0.98, 0.86, 0.36), C(1.0, 0.94, 0.60)], size * 0.012, sides=3, taper=0.0)
        if asset:
            # its width: twice the furthest any of its petals reaches from the axis
            reach = max(((p - top) - up * (p - top).dot(up)).length for p in pts)
            k = len(FLOWER_HEADS)
            dx, dy, dz, sc = FLOWER_MOVE.get(k, (0.0, 0.0, 0.0, 1.0))
            stem_top = top + Vector((dx, dy, dz))
            if k in FLOWER_SKIP:
                stem_to = discard
            FLOWER_HEADS.append((stem_top.copy(), up.copy(), start, 2.0 * reach * sc))
        # a petal or two has fallen on the water below
        for _ in range(rnd.randint(0, 3)):
            fallen_petal(x + R(-1.5, 1.5), y + R(-1.5, 1.5), c_out)
    stem(stem_to, (x, y, ground_z(x, y) - 0.3), stem_top, rnd.choice(STEM[:3]), width=0.03 + size * 0.02)


def seed_head(at, radius, colour=None, stemless=False, batch=None):
    """The lotus's seed head: a cone with a flat top. (`batch`: where it goes; the details by default.)
    With SEED_ASSET a seed head on its own stem (not stemless: that is an open flower's heart) is still built, into
    the discard batch, and the generated one stands at `at` instead, upright like the cone, as wide as its top;
    it is turned by an angle worked out from where it stands (no random number is drawn)."""
    details = batch or globals()["details"]
    colour = colour or C(0.62, 0.74, 0.30)
    at = Vector(at)
    if SEED_ASSET and not stemless:
        details = discard
        SEED_HEADS.append((at.copy(), Vector((0, 0, 1)), (at.x * 7.31 + at.y * 3.17) % math.tau, 2.0 * radius))
    n = 10
    top = [details.bm.verts.new(at + Vector((math.cos(i / n * math.tau) * radius, math.sin(i / n * math.tau) * radius, radius * 0.9))) for i in range(n)]
    foot = [details.bm.verts.new(at + Vector((math.cos(i / n * math.tau) * radius * 0.25, math.sin(i / n * math.tau) * radius * 0.25, 0))) for i in range(n)]
    details.face(top, [mix(colour, WHITE, 0.2)] * n)
    for i in range(n):
        j = (i + 1) % n
        details.face([foot[i], foot[j], top[j], top[i]], [mix(colour, BLACK, 0.3), mix(colour, BLACK, 0.3), colour, colour])
    if not stemless:
        # the seeds: dark dots on the flat top
        for i in range(6):
            a = i / 6 * math.tau
            c = at + Vector((math.cos(a) * radius * 0.55, math.sin(a) * radius * 0.55, radius * 0.905))
            dot = [details.bm.verts.new(c + Vector((math.cos(k / 5 * math.tau), math.sin(k / 5 * math.tau), 0)) * radius * 0.13) for k in range(5)]
            details.face(dot, [C(0.24, 0.30, 0.14)] * 5)


def fallen_petal(x, y, colour):
    a = R(0, 6.28)
    d, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
    c = Vector((x, y, 0.012))
    l, w = R(0.12, 0.26), R(0.05, 0.1)
    vs = [float_bits.bm.verts.new(p) for p in (c - d * l, c - s * w, c + d * l, c + s * w)]
    float_bits.face(vs, [mix(colour, WHITE, 0.5), colour, colour, colour])


def duckweed(x, y, spread, count):
    """A drift of duckweed: tiny leaves lying on the water, thick at the middle of the drift. (Built either way so
    the random sequence is the same; with SHOW_DUCKWEED off it goes into the discard batch.)"""
    float_bits = globals()["float_bits"] if SHOW_DUCKWEED else discard
    for _ in range(count):
        a, d = R(0, 6.28), abs(rnd.gauss(0, 0.4)) * spread
        c = Vector((x + math.cos(a) * d, y + math.sin(a) * d * 1.6, 0.008))
        r = R(0.03, 0.075)
        col = mix(rnd.choice(PAD), C(0.30, 0.62, 0.30), R(0, 0.6))
        vs = [float_bits.bm.verts.new(c + Vector((math.cos(k / 6 * math.tau + a), math.sin(k / 6 * math.tau + a), 0)) * r) for k in range(6)]
        float_bits.face(vs, [col] * 6)


def ring(x, y, radius):
    """Where a stem stands in the water the surface makes a ring round it: a thin pale line. (With RIPPLES on, the
    thirteenth step's painted ripples at every stem's foot take its place: nothing is drawn here.)"""
    if RIPPLES:
        return
    n = 24
    w = radius * 0.07 + 0.008
    inner = [rings.bm.verts.new((x + math.cos(i / n * math.tau) * radius, y + math.sin(i / n * math.tau) * radius * 1.0, 0.006)) for i in range(n)]
    outer = [rings.bm.verts.new((x + math.cos(i / n * math.tau) * (radius + w), y + math.sin(i / n * math.tau) * (radius + w), 0.006)) for i in range(n)]
    for i in range(n):
        if i % 6 == 5:
            continue                                   # broken, like a brush line
        j = (i + 1) % n
        rings.face([inner[i], inner[j], outer[j], outer[i]], [C(0.90, 0.98, 0.96)] * 4)


def reeds(x, y, count, tall):
    """A clump of blades standing out of the water, each bent its own way; now and then a cattail."""
    for _ in range(count):
        foot = Vector((x + R(-0.25, 0.25), y + R(-0.25, 0.25), min(ground_z(x, y), 0.0) - 0.3))
        h = tall * R(0.5, 1.0) + 0.3
        lean = Vector((R(-1, 1), R(-1, 1), 0)) * h * R(0.05, 0.3)
        a = R(0, 6.28)
        side = Vector((math.cos(a), math.sin(a), 0))
        col = rnd.choice(REED)
        n = 5
        prev = None
        for k in range(n + 1):
            t = k / n
            p = foot + Vector((0, 0, h * t)) + lean * t * t
            w = 0.035 * (1 - t) + 0.004
            cur = (details.bm.verts.new(p - side * w), details.bm.verts.new(p + side * w), mix(mix(col, BLACK, 0.4), mix(col, C(1, 1, 0.7), 0.2), t))
            if prev:
                details.face([prev[0], prev[1], cur[1], cur[0]], [prev[2], prev[2], cur[2], cur[2]], flat=col)
            prev = cur
    if rnd.random() < 0.35:
        top = Vector((x + R(-0.2, 0.2), y + R(-0.2, 0.2), tall * R(0.85, 1.1)))
        tube(stems, [Vector((top.x, top.y, -0.3)), top], [C(0.34, 0.50, 0.26)] * 2, 0.012, taper=0.0)
        tube(details, [top + Vector((0, 0, -0.28)), top], [C(0.42, 0.26, 0.16), C(0.52, 0.32, 0.18)], 0.035, sides=6, taper=0.0)


def fish_school(x, y, count, heading, tone):
    """Small fish just under the surface, all one way, strung out along their line."""
    d, s = Vector((math.cos(heading), math.sin(heading), 0)), Vector((-math.sin(heading), math.cos(heading), 0))
    for _ in range(count):
        c = Vector((x, y, 0.004)) + d * R(-1.6, 1.6) + s * R(-0.5, 0.5)
        turn = R(-0.25, 0.25)
        dd = (d * math.cos(turn) + s * math.sin(turn)).normalized()
        ss = Vector((-dd.y, dd.x, 0))
        l, w = R(0.09, 0.16), R(0.022, 0.034)
        body = [c + dd * l, c + ss * w, c - dd * l * 0.7, c - ss * w]
        vs = [fish.bm.verts.new(p) for p in body]
        fish.face(vs, [tone] * 4)
        tail = [c - dd * l * 0.65, c - dd * l * 1.15 + ss * w * 0.9, c - dd * l * 1.15 - ss * w * 0.9]
        fish.face([fish.bm.verts.new(p) for p in tail], [tone] * 3)


def ball(at, radius, colour):
    # (built either way so the random sequence is the same; with SHOW_BALLS off, into the discard batch)
    balls = globals()["balls"] if SHOW_BALLS else discard
    details = globals()["details"] if SHOW_BALLS else discard
    seg, rows_n = 20, 12
    at = Vector(at)
    rows = []
    for k in range(rows_n + 1):
        phi = k / rows_n * math.pi
        rows.append([balls.bm.verts.new(at + Vector((math.sin(phi) * math.cos(i / seg * math.tau), math.sin(phi) * math.sin(i / seg * math.tau), math.cos(phi))) * radius) for i in range(seg)])
    hi, lo = mix(colour, WHITE, 0.35), mix(colour, C(0.08, 0.08, 0.30), 0.35)
    for k in range(rows_n):
        for i in range(seg):
            j = (i + 1) % seg
            c0, c1 = mix(hi, lo, k / rows_n), mix(hi, lo, (k + 1) / rows_n)
            balls.face([rows[k][i], rows[k + 1][i], rows[k + 1][j], rows[k][j]], [c0, c1, c1, c0])
    # the threads that hang from it, gathered to a small weight (the target's balloons)
    foot = at + Vector((0, 0, -radius * 0.9))
    end = at + Vector((R(-0.1, 0.1), R(-0.1, 0.1), -radius * R(2.0, 2.8)))
    for i in range(4):
        a = i / 4 * math.tau
        tube(details, [at + Vector((math.cos(a), math.sin(a), -0.75)) * radius * 0.66, end], [C(0.10, 0.12, 0.22)] * 2, 0.008 + radius * 0.004, sides=3, taper=0.0)
    w = radius * 0.16
    box = [details.bm.verts.new(end + Vector((sx * w, sy * w, sz * w * 0.8))) for sz in (-1, 0) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    dk = C(0.10, 0.12, 0.20)
    for i in range(4):
        j = (i + 1) % 4
        details.face([box[i], box[j], box[4 + j], box[4 + i]], [dk] * 4)
    details.face(box[:4], [dk] * 4)


# ---------------------------------------------------------------- materials
class Nodes:
    """A few words for building a node tree without a page of boilerplate."""

    def __init__(self, tree):
        self.t = tree

    def link(self, value, socket):
        if isinstance(value, bpy.types.NodeSocket):
            self.t.links.new(value, socket)
        else:
            socket.default_value = value

    def math(self, op, a, b=0.0):
        n = self.t.nodes.new("ShaderNodeMath")
        n.operation = op
        self.link(a, n.inputs[0])
        self.link(b, n.inputs[1])
        return n.outputs[0]

    def ramp(self, value, lo, hi, out_lo=0.0, out_hi=1.0):
        """Smoothstep from lo to hi, mapped to out_lo..out_hi."""
        n = self.t.nodes.new("ShaderNodeMapRange")
        n.interpolation_type = "SMOOTHSTEP"
        self.link(value, n.inputs["Value"])
        n.inputs["From Min"].default_value, n.inputs["From Max"].default_value = lo, hi
        n.inputs["To Min"].default_value, n.inputs["To Max"].default_value = out_lo, out_hi
        return n.outputs["Result"]

    def mix(self, fac, a, b):
        n = self.t.nodes.new("ShaderNodeMix")
        n.data_type = "RGBA"
        self.link(fac, n.inputs[0])
        self.link(a, n.inputs[6])
        self.link(b, n.inputs[7])
        return n.outputs[2]

    def noise(self, vector, scale, detail=2.0):
        n = self.t.nodes.new("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        if vector is not None:
            self.t.links.new(vector, n.inputs["Vector"])
        return n.outputs["Fac"] if "Fac" in n.outputs else n.outputs[0]

    def xyz(self, x, y, z=0.0):
        n = self.t.nodes.new("ShaderNodeCombineXYZ")
        self.link(x, n.inputs[0])
        self.link(y, n.inputs[1])
        self.link(z, n.inputs[2])
        return n.outputs[0]

    def hsv(self, colour):
        n = self.t.nodes.new("ShaderNodeSeparateColor")
        n.mode = "HSV"
        self.link(colour, n.inputs[0])
        return n.outputs[0], n.outputs[1], n.outputs[2]

    def from_hsv(self, h, s, v):
        n = self.t.nodes.new("ShaderNodeCombineColor")
        n.mode = "HSV"
        self.link(h, n.inputs[0])
        self.link(s, n.inputs[1])
        self.link(v, n.inputs[2])
        return n.outputs[0]

    def vcol(self, layer):
        n = self.t.nodes.new("ShaderNodeVertexColor")
        n.layer_name = layer
        return n.outputs["Color"]

    def tone(self, layer="Col"):
        """The vertex colour, pulled towards the one-tone "Flat" layer by FLAT x TONE_FLAT."""
        col = self.vcol(layer)
        k = FLAT * TONE_FLAT
        if layer != "Col" or k <= 0:
            return col
        return self.mix(k, col, self.vcol("Flat"))


def flatten(m, albedo, levels=None, out=None, warm=None, lit_hue=None, form=True):
    """Lays the material flat (the fifth version). `albedo` is the surface's own colour (before light).
    The lit colour the material would have had is read back (Shader to RGB: sun, sky, shadows, and the light
    through a leaf all in it); its light is lit / own colour, cut into STEPS clean values between LIGHT_LO and
    LIGHT_HI; the flat colour is the lit colour's hue and saturation at own value x stepped light, given off as
    it is. The surface is then mixed from the old shader (FLAT 0) to that (FLAT 1)."""
    if FLAT <= 0:
        return
    steps = levels or STEPS
    # the light is cut at STEPS-1 thresholds spread evenly inside CUT_LO..CUT_HI; the steps take the values
    # LIGHT_LO..LIGHT_HI (or `out`)
    lo, hi = CUT_LO, CUT_HI
    out_lo, out_hi = out or (LIGHT_LO, LIGHT_HI)
    warm = TOP_WARM if warm is None else warm
    t = m.node_tree
    n = Nodes(t)
    out_node = next(nd for nd in t.nodes if nd.type == "OUTPUT_MATERIAL")
    src = out_node.inputs["Surface"].links[0].from_socket
    lit = t.nodes.new("ShaderNodeShaderToRGB")
    t.links.new(src, lit.inputs[0])
    h_lit, s_lit, v_lit = n.hsv(lit.outputs["Color"])
    _, _, v_own = n.hsv(albedo)
    light = n.math("DIVIDE", v_lit, n.math("MAXIMUM", v_own, 0.001))
    span = n.t.nodes.new("ShaderNodeMapRange")
    span.clamp = True
    t.links.new(light, span.inputs["Value"])
    span.inputs["From Min"].default_value, span.inputs["From Max"].default_value = lo, hi
    step = n.math("MINIMUM", n.math("FLOOR", n.math("MULTIPLY", span.outputs["Result"], float(steps))), float(steps - 1))
    stepped = n.math("ADD", n.math("MULTIPLY", step, (out_hi - out_lo) / (steps - 1)), out_lo)
    colour = n.from_hsv(h_lit, n.math("MINIMUM", n.math("MULTIPLY", s_lit, FLAT_SAT), 1.0), n.math("MULTIPLY", v_own, stepped))
    lit_hue = LIT_HUE if lit_hue is None else lit_hue
    if lit_hue < 1.0:
        # the surface's own hue, only its value stepped (no warming by the sun or the light through it)
        own = t.nodes.new("ShaderNodeVectorMath")
        own.operation = "SCALE"
        n.link(albedo, own.inputs[0])
        n.link(stepped, own.inputs["Scale"])
        colour = n.mix(lit_hue, own.outputs["Vector"], colour)
    if warm > 0:
        # the brightest step leans to yellow (the target: the leaves the sun comes through are pale yellow-green)
        frac = n.math("DIVIDE", step, float(steps - 1))
        tint = t.nodes.new("ShaderNodeMix")
        tint.data_type = "RGBA"
        tint.blend_type = "MULTIPLY"
        t.links.new(n.math("MULTIPLY", frac, warm), tint.inputs[0])
        n.link(colour, tint.inputs[6])
        tint.inputs[7].default_value = C(*WARM_TINT)
        colour = tint.outputs[2]
    if FORM > 0 and form:
        # (nineteenth step) the light reading, its edges pushed by a slow noise, cut into FORM_LEVELS bands; each band a value,
        # a hue shift and a saturation of the surface's own colour (no hue from the lit colour: warm light on dark green is olive)
        geo_ = t.nodes.new("ShaderNodeNewGeometry")
        nz = n.noise(geo_.outputs["Position"], FORM_EDGE_SCALE, 2.0)
        lf = n.math("MULTIPLY", light, n.math("ADD", 1.0, n.math("MULTIPLY", n.math("SUBTRACT", nz, 0.5), 2.0 * FORM_EDGE_NOISE)))
        h_o, s_o, v_o = n.hsv(albedo)
        val, dh, ds = FORM_LEVELS[0]
        val, dh, ds = float(val), float(dh), float(ds)
        for i, cut in enumerate(FORM_CUTS):
            st = n.ramp(lf, cut - FORM_EDGE, cut + FORM_EDGE)
            a_, b_ = FORM_LEVELS[i], FORM_LEVELS[i + 1]
            val = n.math("ADD", val, n.math("MULTIPLY", st, b_[0] - a_[0]))
            dh = n.math("ADD", dh, n.math("MULTIPLY", st, b_[1] - a_[1]))
            ds = n.math("ADD", ds, n.math("MULTIPLY", st, b_[2] - a_[2]))
        fcol = n.from_hsv(n.math("FRACT", n.math("ADD", h_o, dh)), n.math("MINIMUM", n.math("MULTIPLY", s_o, ds), 1.0),
                          n.math("MULTIPLY", v_o, val))
        colour = n.mix(min(1.0, FORM), colour, fcol)
    if args.debug_albedo:
        colour = albedo
    if args.debug_light:
        # grey = the light before it is cut, /4 (so 0.25 grey = own colour x1); red = clipped below CUT_LO, blue = above CUT_HI
        g = n.math("MULTIPLY", light, 0.25)
        colour = n.xyz(n.math("ADD", g, n.math("MULTIPLY", n.math("LESS_THAN", light, lo), 0.6)), g,
                       n.math("ADD", g, n.math("MULTIPLY", n.math("GREATER_THAN", light, hi), 0.6)))
    em = t.nodes.new("ShaderNodeEmission")
    t.links.new(colour, em.inputs["Color"])
    em.inputs["Strength"].default_value = 1.0
    both = t.nodes.new("ShaderNodeMixShader")
    both.inputs[0].default_value = FLAT
    t.links.new(src, both.inputs[1])
    t.links.new(em.outputs[0], both.inputs[2])
    t.links.new(both.outputs[0], out_node.inputs["Surface"])


def base_material(name, emit, rough=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Emission Strength"].default_value = emit
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Specular IOR Level"].default_value = 0.0
    m.use_backface_culling = False
    return m, bsdf, Nodes(m.node_tree)


def let_light_through(m, bsdf, colour, amount, tint=None):
    """The light comes through it (Roma's light reference, 2026-11-12: flowers seen against the sun; a petal
    alone glows, two petals over each other go deep, and what stands in front of the light is dark).
    Part of the surface is a translucent sheet: the sun on its far side shows on this side, and the shadow of
    whatever lies behind or above it shows through as a darker shape."""
    # How: the light that falls on the far side of the sheet is worked out as if the surface were turned round
    # (a diffuse surface with its normal reversed, read back as a colour: it has the sun, the sky and the
    # shadows in it), tinted with the sheet's own colour, and given off on this side.
    # (A translucent BSDF was tried first, run light1: in EEVEE it gave almost nothing, and every leaf seen
    # against the sun was a dull olive.)
    t = m.node_tree
    n = Nodes(t)
    geo = t.nodes.new("ShaderNodeNewGeometry")
    flip = t.nodes.new("ShaderNodeVectorMath")
    flip.operation = "SCALE"
    flip.inputs["Scale"].default_value = -1.0
    t.links.new(geo.outputs["Normal"], flip.inputs[0])
    far_side = t.nodes.new("ShaderNodeBsdfDiffuse")
    far_side.inputs["Color"].default_value = (1, 1, 1, 1)
    t.links.new(flip.outputs["Vector"], far_side.inputs["Normal"])
    seen = t.nodes.new("ShaderNodeShaderToRGB")
    t.links.new(far_side.outputs[0], seen.inputs[0])
    glow = t.nodes.new("ShaderNodeMix")
    glow.data_type = "RGBA"
    glow.blend_type = "MULTIPLY"
    glow.inputs[0].default_value = 1.0
    n.link(n.mix(0.30, colour, tint or C(1.0, 0.98, 0.42)), glow.inputs[6])
    t.links.new(seen.outputs["Color"], glow.inputs[7])
    # its own small light (the fill) plus what comes through
    fill = bsdf.inputs["Emission Strength"].default_value
    total = t.nodes.new("ShaderNodeMix")
    total.data_type = "RGBA"
    total.blend_type = "ADD"
    total.inputs[0].default_value = 1.0
    n.link(n.mix(1.0 - fill, colour, BLACK), total.inputs[6])
    n.link(n.mix(1.0 - amount, glow.outputs[2], BLACK), total.inputs[7])
    for link in list(bsdf.inputs["Emission Color"].links):
        t.links.remove(link)
    t.links.new(total.outputs[2], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.0


def plain_material(name, emit=0.3, patches=0.0, layer="Col", through=0.0, tint=None, lit_hue=None, sunlit=None):
    """Vertex colour, broken into brush patches if asked. lit_hue: flatten()'s LIT_HUE for this one (None = LIT_HUE).
    sunlit: "stem" (two flat tones round a stem, LIGHT_STEM) or "grass" (blades turned to the sun brighter, LIGHT_GRASS)."""
    m, bsdf, n = base_material(name, emit)
    colour = n.tone(layer)
    if FLAT > 0 and sunlit == "stem" and LIGHT_STEM > 0:
        # (eighteenth step) the side of a stem towards the sun bright yellow-green, the other dark: two tones, a clear edge
        geo_ = m.node_tree.nodes.new("ShaderNodeNewGeometry")
        lh = Vector((SUN_L.x, SUN_L.y, 0.35)).normalized()
        dd = m.node_tree.nodes.new("ShaderNodeVectorMath")
        dd.operation = "DOT_PRODUCT"
        m.node_tree.links.new(geo_.outputs["Normal"], dd.inputs[0])
        dd.inputs[1].default_value = tuple(lh)
        lit_ = n.ramp(dd.outputs["Value"], -LIGHT_STEM_EDGE, LIGHT_STEM_EDGE)
        two = n.mix(lit_, n.mix(0.55, colour, C(*LIGHT_STEM_DARK)), n.mix(0.6, colour, C(*LIGHT_STEM_LIT)))
        colour = n.mix(min(1.0, LIGHT_STEM), colour, two)
    if FLAT > 0 and sunlit == "grass" and LIGHT_GRASS > 0:
        # (eighteenth step) a green blade turned to the sun (either side: it is thin, lit or lit through) goes bright
        geo_ = m.node_tree.nodes.new("ShaderNodeNewGeometry")
        dd = m.node_tree.nodes.new("ShaderNodeVectorMath")
        dd.operation = "DOT_PRODUCT"
        m.node_tree.links.new(geo_.outputs["Normal"], dd.inputs[0])
        dd.inputs[1].default_value = tuple(SUN_L)
        rgb = m.node_tree.nodes.new("ShaderNodeSeparateColor")
        n.link(colour, rgb.inputs[0])
        green = n.ramp(n.math("SUBTRACT", rgb.outputs[1], rgb.outputs[0]), 0.02, 0.08)
        facing_ = n.ramp(n.math("ABSOLUTE", dd.outputs["Value"]), 0.25, 0.4)
        colour = n.mix(n.math("MULTIPLY", n.math("MULTIPLY", green, facing_), min(1.0, LIGHT_GRASS)), colour,
                       n.mix(0.3, colour, C(*LIGHT_GRASS_COLOUR)))
    if patches > 0:
        patches *= lerp(1.0, PATCHES, FLAT)
        geo = m.node_tree.nodes.new("ShaderNodeNewGeometry")
        spot = n.ramp(n.noise(geo.outputs["Position"], 2.2, 3.0), 0.44, 0.50)
        colour = n.mix(n.math("MULTIPLY", spot, patches), colour, n.mix(0.2, colour, C(1, 1, 0.82)))
        spot2 = n.ramp(n.noise(geo.outputs["Position"], 5.0, 2.0), 0.56, 0.60)
        colour = n.mix(n.math("MULTIPLY", spot2, patches), colour, n.mix(0.2, colour, C(0.02, 0.10, 0.20)))
    if FLAT > 0 and DARK > 0 and DARK_IMG is not None and DARK_MAT.get(name, 0.0) > 0:
        colour = dark_apply(n, m.node_tree, colour, DARK_MAT[name], low=(name == "on_the_water"), stem=(sunlit == "stem"))
    m.node_tree.links.new(colour, bsdf.inputs["Base Color"])
    m.node_tree.links.new(colour, bsdf.inputs["Emission Color"])
    if through > 0:
        let_light_through(m, bsdf, colour, through, tint)
    flatten(m, colour, lit_hue=lit_hue)
    return m


SUN_EULER = (math.radians(62), 0.0, math.radians(192))      # the sun: ahead of the boat, a little to the right, 28 degrees up
SUN_TOWARD = Euler(SUN_EULER).to_matrix() @ Vector((0.0, 0.0, 1.0))     # (world direction towards it)


def wash(n, t, own, px, py, h1, h2, h3, pal, k, layer=None, phi=None):
    """The fourteenth step's patches of wet paint over a leaf's colour `own` (LOOK block, WASH_*). px, py: the leaf's
    own disc (navel 0, rim 1); h1..h3: its hashes (0..1). Fans, a ring and a stroke, warped, each with one clear edge and
    one bled edge, coloured from the palette `pal` with a little hue jitter. Returns the new colour."""
    tau = math.tau
    # (fifteenth step) the deepest colour pulled to the target's teal; the pads' own settings
    pal = [tuple(c) for c in pal]
    if WASH_DEEP_PULL > 0:
        pal[0] = tuple(lerp(pal[0][i], WASH_DEEP_TEAL[i], WASH_DEEP_PULL) for i in range(3))
    fan_fill, stroke_share, warm_share, warm_c, warp = WASH_FAN_FILL, WASH_STROKE, WASH_WARM_SHARE, WASH_WARM, WASH_WARP
    if layer == "PAD" and PAD_WASH > 0 and len(PAD_PALETTE) == len(pal):
        w_ = min(1.0, PAD_WASH)
        pal = [tuple(lerp(a[i], b[i], w_) for i in range(3)) for a, b in zip(pal, PAD_PALETTE)]
        fan_fill, stroke_share = lerp(fan_fill, PAD_FAN_FILL, w_), lerp(stroke_share, PAD_STROKE, w_)
        warm_share, warp = lerp(warm_share, PAD_WARM_SHARE, w_), lerp(warp, PAD_WARP, w_)
        warm_c = tuple(lerp(warm_c[i], PAD_WARM[i], w_) for i in range(3))
        k = lerp(k, PAD_K, w_)
    main = WASH_MAIN > 0 and layer in WASH_MAIN_LAYERS and phi is not None

    def hsh(x, salt):
        """A hash of a value, 0..1 (per leaf or per slice). Gentle on purpose: the per-leaf numbers come through the UV
        interpolation with errors of ~1e-7, and the usual fract(sin(x) x 43758) amplifies those into per-pixel noise (it
        did: fine streaks over every leaf, run t4). x 37.7 keeps them below 1e-5."""
        return n.math("FRACT", n.math("ADD", n.math("MULTIPLY", x, 37.719), salt * 0.6180339887))

    def lookup(key):
        """The palette colour a hash 0..1 picks (a constant colour ramp), its hue nudged by another hash."""
        node = t.nodes.new("ShaderNodeValToRGB")
        cr = node.color_ramp
        cr.interpolation = "CONSTANT"
        m = len(pal)
        cr.elements[0].position, cr.elements[0].color = 0.0, C(*pal[0])
        cr.elements[1].position, cr.elements[1].color = 1.0 / m, C(*pal[1])
        for i in range(2, m):
            e = cr.elements.new(i / m)
            e.color = C(*pal[i])
        n.link(key, node.inputs["Fac"])
        hs = t.nodes.new("ShaderNodeHueSaturation")
        if WASH_HUE_GREEN > 0:
            # (fifteenth step) the jitter only towards green (lower hue) as WASH_HUE_GREEN goes to 1
            hk = hsh(key, 3.1)
            j = n.math("SUBTRACT", n.math("MULTIPLY", n.math("SUBTRACT", hk, 0.5), 1.0 - WASH_HUE_GREEN), n.math("MULTIPLY", hk, WASH_HUE_GREEN))
            n.link(n.math("ADD", 0.5, n.math("MULTIPLY", j, 2.0 * WASH_HUE)), hs.inputs["Hue"])
        else:
            n.link(n.math("ADD", 0.5, n.math("MULTIPLY", n.math("SUBTRACT", hsh(key, 3.1), 0.5), 2.0 * WASH_HUE)), hs.inputs["Hue"])
        t.links.new(node.outputs["Color"], hs.inputs["Color"])
        return hs.outputs["Color"]

    def edge(tt):
        """One clear edge at tt = 0, bled out towards tt = 1 (0 outside 0..1)."""
        return n.math("MULTIPLY", n.ramp(tt, 0.0, max(0.002, WASH_HARD)), n.ramp(tt, 1.0, 1.0 - max(0.01, WASH_BLEED)))

    # the domain warp: the disc pushed by two noises (offsets per leaf) so every boundary below flows
    s = WASH_WARP_SCALE
    off = n.xyz(n.math("MULTIPLY", h1, 31.0), n.math("MULTIPLY", h2, 17.0), n.math("MULTIPLY", h3, 5.0))

    def warp_noise(dx, dy):
        vec = t.nodes.new("ShaderNodeVectorMath")
        vec.operation = "ADD"
        t.links.new(n.xyz(n.math("ADD", n.math("MULTIPLY", px, s), dx), n.math("ADD", n.math("MULTIPLY", py, s), dy)), vec.inputs[0])
        t.links.new(off, vec.inputs[1])
        return n.math("MULTIPLY", n.math("SUBTRACT", n.noise(vec.outputs["Vector"], 1.0, 1.0), 0.5), 2.0 * warp)

    qx = n.math("ADD", px, warp_noise(0.0, 0.0))
    qy = n.math("ADD", py, warp_noise(5.2, 1.3))
    rw = n.math("SQRT", n.math("ADD", n.math("MULTIPLY", qx, qx), n.math("MULTIPLY", qy, qy)))
    aw = n.math("FRACT", n.math("ADD", n.math("DIVIDE", n.math("ARCTAN2", qy, qx), tau), h1))     # 0..1 round, turned per leaf
    flip = n.math("GREATER_THAN", h3, 0.5)          # which side of each patch has the clear edge

    def oriented(tt):
        return n.math("ADD", n.math("MULTIPLY", tt, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", flip, 2.0))), flip)   # tt or 1 - tt

    colour = own
    if main:
        # (fifteenth step) on a leaf with a main fan, the other patches are weaker
        main_on = n.math("LESS_THAN", hsh(h2, 11.3), WASH_MAIN_SHARE)
        k = n.math("MULTIPLY", k, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", main_on, WASH_MAIN_DIM)))
    # the ring round the navel: clear on one side of the leaf, bled out on the other
    ring_on = n.math("LESS_THAN", hsh(h2, 7.7), WASH_RING)
    r_ring = n.math("MULTIPLY", WASH_RING_R, n.math("ADD", 0.7, n.math("MULTIPLY", h2, 0.6)))
    lean = n.math("ADD", 0.5, n.math("MULTIPLY", 0.5, n.math("COSINE", n.math("MULTIPLY", n.math("SUBTRACT", aw, h3), tau))))
    bleed_w = n.math("MULTIPLY", n.math("MULTIPLY", r_ring, WASH_BLEED * 1.4), n.math("ADD", 0.1, n.math("MULTIPLY", lean, 0.9)))
    ring_t = n.math("DIVIDE", n.math("SUBTRACT", rw, r_ring), n.math("MAXIMUM", bleed_w, 0.005))
    ring_m = n.ramp(ring_t, 1.0, 0.0)               # 1 inside the ring, fading out over bleed_w
    ring_c = lookup(n.math("MULTIPLY", hsh(h1, 2.3), 0.38))         # from the deepest two of the palette
    colour = n.mix(n.math("MULTIPLY", n.math("MULTIPLY", ring_m, ring_on), k), colour, ring_c)
    # the fans: slices between veins, some painted, each from its clear edge to a bled one
    nf = n.math("FLOOR", n.math("ADD", float(WASH_FANS), n.math("MULTIPLY", h2, 3.999)))
    sx = n.math("MULTIPLY", aw, nf)
    idx = n.math("FLOOR", sx)
    hs1 = hsh(n.math("ADD", idx, n.math("MULTIPLY", h1, 101.0)), 0.7)
    hs2 = hsh(n.math("ADD", idx, n.math("MULTIPLY", h2, 57.0)), 4.1)
    fan_on = n.math("LESS_THAN", hs1, fan_fill)
    reach = n.math("ADD", WASH_FAN_REACH[0], n.math("MULTIPLY", hs2, WASH_FAN_REACH[1] - WASH_FAN_REACH[0]))
    radial = n.math("MULTIPLY", n.ramp(rw, 0.04, 0.16),
                    n.ramp(n.math("SUBTRACT", rw, reach), WASH_BLEED * 0.35, -0.02))       # soft outward past its reach
    fan_m = n.math("MULTIPLY", n.math("MULTIPLY", edge(oriented(n.math("FRACT", sx))), radial), fan_on)
    fan_c = lookup(n.ramp(hs2, 0.2, 0.8))          # (pushed to the ends of the palette: deep or light, rarely the middle)
    colour = n.mix(n.math("MULTIPLY", fan_m, k), colour, fan_c)
    # the wide stroke across: a band along a direction of its own, ragged sides, clear on one side
    stroke_on = n.math("LESS_THAN", hsh(h3, 5.3), stroke_share)
    th = n.math("MULTIPLY", h2, math.pi)
    ct, st = n.math("COSINE", th), n.math("SINE", th)
    across = n.math("ADD", n.math("MULTIPLY", qx, ct), n.math("MULTIPLY", qy, st))
    along = n.math("SUBTRACT", n.math("MULTIPLY", qy, ct), n.math("MULTIPLY", qx, st))
    # (a noise of the position ALONG the stroke only: each side is pushed by a smooth wave and crosses its threshold
    # once. With a term across the stroke too, the side became a zone of fine parallel ripples, like wood grain)
    rag = n.noise(n.xyz(n.math("MULTIPLY", along, 1.6), n.math("MULTIPLY", h1, 9.0), n.math("MULTIPLY", h2, 3.0)), 1.0, 1.0)
    across = n.math("ADD", across, n.math("MULTIPLY", n.math("SUBTRACT", rag, 0.5), 0.3 * WASH_RAGGED))
    width = n.math("MULTIPLY", WASH_STROKE_W, n.math("ADD", 0.7, n.math("MULTIPLY", h1, 0.6)))
    centre = n.math("MULTIPLY", n.math("SUBTRACT", h3, 0.5), 1.1)
    st_t = n.math("DIVIDE", n.math("SUBTRACT", across, n.math("SUBTRACT", centre, n.math("MULTIPLY", width, 0.5))), width)
    stroke_m = n.math("MULTIPLY", edge(oriented(st_t)), stroke_on)
    warm = n.math("LESS_THAN", hsh(h1, 9.9), warm_share)
    stroke_c = n.mix(warm, lookup(hsh(h3, 6.6)), C(*warm_c))
    colour = n.mix(n.math("MULTIPLY", stroke_m, k), colour, stroke_c)
    if main:
        # (fifteenth step) the main deep fan: centred where WASH_MAIN_DIR points on this leaf (phi, from leaf()), turned
        # a little per leaf, clear on one side and bled on the other, solid from the navel out to WASH_MAIN_REACH
        aw0 = n.math("FRACT", n.math("DIVIDE", n.math("ARCTAN2", qy, qx), tau))
        centre_a = n.math("ADD", phi, n.math("MULTIPLY", n.math("SUBTRACT", h3, 0.5), 2.0 * WASH_MAIN_TURN))
        a_rel = n.math("SUBTRACT", n.math("FRACT", n.math("ADD", n.math("SUBTRACT", aw0, centre_a), 0.5)), 0.5)
        tt = oriented(n.math("DIVIDE", n.math("ADD", a_rel, WASH_MAIN_W), 2.0 * WASH_MAIN_W))
        em = n.math("MULTIPLY", n.ramp(tt, 0.0, max(0.002, WASH_MAIN_HARD)), n.ramp(tt, 1.0, 1.0 - max(0.01, WASH_MAIN_BLEED)))
        rad = n.math("MULTIPLY", n.ramp(rw, 0.02, 0.07), n.ramp(rw, WASH_MAIN_REACH + WASH_MAIN_FADE, WASH_MAIN_REACH))
        mm = n.math("MULTIPLY", n.math("MULTIPLY", em, rad), main_on)
        colour = n.mix(n.math("MULTIPLY", mm, min(1.0, WASH_MAIN)), colour, C(*pal[0]))
    return colour


SUN_IMG = None              # (sixteenth step) along the sun: R = true gaps (water, pads, bank), G = highest leaf, B = true gaps (leaves)
SUN_IMG_V = None            # straight down: R = painted spots (water, pads, bank), G = painted spots (low and middle leaves)
SUN_L = Vector(SUN_DIR or LEAF_LIGHT_DIR).normalized()


def build_sun_map(out_prefix):
    """The sixteenth step's two maps, from LEAVES (each leaf a disc). (a) Every leaf projected along SUN_L onto z = 0:
    where the sun really gets through a gap inside the canopy (not too small, soft), and the height of the highest leaf
    over each spot. (b) Every leaf projected straight down: painted spots (a value noise of its own cut into a few
    blobs) wherever no leaf is directly overhead. Saved as EXRs and loaded back. Returns (along the sun, straight down)."""
    import numpy as np
    x0, x1, y0, y1 = SUN_MAP_BOX
    res = SUN_MAP_RES
    W, H = int(round((x1 - x0) / res)), int(round((y1 - y0) / res))

    def rasterise(kx, ky):
        occ_all = np.zeros((H, W), np.float32)      # every leaf but the pads (over the water, the pads and the bank)
        occ_hi = np.zeros((H, W), np.float32)       # leaves above SUN_OCC_Z (over the low and middle leaves)
        top = np.zeros((H, W), np.float32)
        for c, r, nrm, name in LEAVES:
            if name == "pads":
                continue
            a_ = nrm.orthogonal().normalized()
            b_ = nrm.cross(a_).normalized()
            # the projected disc: centre + r (cos t Pa + sin t Pb), Pa/Pb the linear part of the projection of a, b
            pa = Vector((a_.x - kx * a_.z, a_.y - ky * a_.z)) * r * SUN_OCC_SHRINK
            pb = Vector((b_.x - kx * b_.z, b_.y - ky * b_.z)) * r * SUN_OCC_SHRINK
            det = pa.x * pb.y - pa.y * pb.x
            if abs(det) < 1e-4:
                continue
            cx, cy = c.x - kx * c.z, c.y - ky * c.z
            ext_x, ext_y = abs(pa.x) + abs(pb.x), abs(pa.y) + abs(pb.y)
            i0, i1 = max(0, int((cx - ext_x - x0) / res)), min(W, int((cx + ext_x - x0) / res) + 2)
            j0, j1 = max(0, int((cy - ext_y - y0) / res)), min(H, int((cy + ext_y - y0) / res) + 2)
            if i0 >= i1 or j0 >= j1:
                continue
            X, Y = np.meshgrid(x0 + (np.arange(i0, i1) + 0.5) * res - cx, y0 + (np.arange(j0, j1) + 0.5) * res - cy)
            uu = (pb.y * X - pb.x * Y) / det
            vv = (-pa.y * X + pa.x * Y) / det
            inside = (uu * uu + vv * vv) <= 1.0
            tsub = top[j0:j1, i0:i1]
            tsub[inside] = np.maximum(tsub[inside], c.z)
            occ_all[j0:j1, i0:i1][inside] = 1.0
            if c.z > SUN_OCC_Z:
                occ_hi[j0:j1, i0:i1][inside] = 1.0
        return occ_all, occ_hi, top

    def blur(img, radius_m):
        rpx = max(1, int(round(radius_m / res)))
        out = img
        for _ in range(3):                      # three box blurs ~ a gaussian
            for axis in (0, 1):
                pad = [(rpx + 1, rpx), (0, 0)] if axis == 0 else [(0, 0), (rpx + 1, rpx)]
                cs = np.cumsum(np.pad(out, pad, mode="edge"), axis=axis)
                if axis == 0:
                    out = (cs[2 * rpx + 1:] - cs[:-2 * rpx - 1]) / (2 * rpx + 1)
                else:
                    out = (cs[:, 2 * rpx + 1:] - cs[:, :-2 * rpx - 1]) / (2 * rpx + 1)
        return out.astype(np.float32)

    def smooth(e0, e1, x):
        t_ = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
        return t_ * t_ * (3 - 2 * t_)

    def vnoise(rng, cell_m):
        """Value noise of its own random sequence (numpy), cells cell_m across, smoothly interpolated, 0..1."""
        cell = max(1, int(round(cell_m / res)))
        coarse = rng.random((H // cell + 3, W // cell + 3)).astype(np.float32)
        jj, ii = np.arange(H) / cell, np.arange(W) / cell
        j0_, i0_ = jj.astype(int), ii.astype(int)
        fj, fi = smooth(0, 1, jj - j0_)[:, None], smooth(0, 1, ii - i0_)[None, :]
        return ((coarse[j0_][:, i0_] * (1 - fi) + coarse[j0_][:, i0_ + 1] * fi) * (1 - fj)
                + (coarse[j0_ + 1][:, i0_] * (1 - fi) + coarse[j0_ + 1][:, i0_ + 1] * fi) * fj)

    blob = 1.0
    if SUN_PATCH_COVER < 1.0:
        thr = 1.0 - SUN_PATCH_COVER
        blob = smooth(thr - SUN_PATCH_BLOB_EDGE, thr + SUN_PATCH_BLOB_EDGE, vnoise(np.random.default_rng(SUN_SEED), SUN_PATCH_BLOB))
    rag = 0.0
    if SUN_PATCH_RAG > 0:
        # (seventeenth step) a small noise of its own pushing every patch's edge in and out, so a crisp edge is not a sticker
        g3 = np.random.default_rng(SUN_SEED + 2)
        rag = (0.6 * vnoise(g3, SUN_PATCH_RAG_SIZE) + 0.4 * vnoise(g3, SUN_PATCH_RAG_SIZE * 0.4) - 0.5) * 2.0 * SUN_PATCH_RAG

    def cut(pt):
        return blur(smooth(SUN_PATCH_CUT[0], SUN_PATCH_CUT[1], pt + rag), SUN_PATCH_SOFT)

    def finish(pt):
        return cut(pt * blob)

    hero = None
    if HERO_SUN:
        # (seventeenth step) patches placed by hand: an ellipse each, landing at (x, y, z) in the world, put into the map
        # where that point projects along the sun, through the same edge as the others
        kx_, ky_ = SUN_L.x / SUN_L.z, SUN_L.y / SUN_L.z
        X, Y = np.meshgrid(x0 + (np.arange(W) + 0.5) * res, y0 + (np.arange(H) + 0.5) * res)
        hero = np.zeros((H, W), np.float32)
        for (hx_, hy_, hz_, hr, asp, ang, k) in HERO_SUN:
            mx, my = hx_ - kx_ * hz_, hy_ - ky_ * hz_
            ca_, sa_ = math.cos(math.radians(ang)), math.sin(math.radians(ang))
            dx, dy = X - mx, Y - my
            a_ = (dx * ca_ + dy * sa_) / (hr * max(asp, 0.05) ** 0.5)
            b_ = (-dx * sa_ + dy * ca_) / (hr / max(asp, 0.05) ** 0.5)
            d = np.sqrt(a_ * a_ + b_ * b_)
            hero = np.maximum(hero, cut(smooth(1.25, 0.75, d)) * k)

    # (a) along the sun: true gaps inside the canopy
    o_all, o_hi, top = rasterise(SUN_L.x / SUN_L.z, SUN_L.y / SUN_L.z)

    def gaps_of(o):
        gap = smooth(0.4, 0.7, blur(1.0 - o, SUN_GAP_MIN))           # holes, the smallest closed
        canopy = smooth(SUN_CANOPY_RANGE[0], SUN_CANOPY_RANGE[1], blur(o, SUN_CANOPY))
        return finish(gap * canopy) * SUN_GAPS

    gap_all, gap_hi = gaps_of(o_all), gaps_of(o_hi)
    if hero is not None:
        gap_all, gap_hi = np.maximum(gap_all, hero), np.maximum(gap_hi, hero)
    # (b) straight down: painted spots where no leaf is overhead
    v_all, v_hi, _ = rasterise(0.0, 0.0)
    if SUN_SPOTS > 0:
        g2 = np.random.default_rng(SUN_SEED + 1)
        nz_ = 0.65 * vnoise(g2, SUN_SPOT_SIZE) + 0.35 * vnoise(g2, SUN_SPOT_SIZE * 0.45)
        spots = smooth(SUN_SPOT_THR, SUN_SPOT_THR + 0.04, nz_)

        def spotted(o):
            zone = 1.0 - smooth(SUN_SPOT_ZONE[0], SUN_SPOT_ZONE[1], blur(o, 0.6))   # nothing overhead
            return finish(spots * zone) * SUN_SPOTS
        sp_all, sp_hi = spotted(v_all), spotted(v_hi)
    else:
        sp_all = sp_hi = np.zeros((H, W), np.float32)
    one = np.ones((H, W), np.float32)
    zero = np.zeros((H, W), np.float32)
    out = []
    for tag, chans in (("sunmap", (gap_all, blur(top, 0.35), gap_hi)), ("sunmap_down", (sp_all, sp_hi, zero))):
        img = bpy.data.images.new(tag, W, H, alpha=True, float_buffer=True, is_data=True)
        # (setting the colour space after foreach_set wiped the buffer: is_data above instead)
        img.pixels.foreach_set(np.stack(list(chans) + [one], -1).astype(np.float32).ravel())
        img.update()
        path = f"{out_prefix}_{tag}.exr"
        img.filepath_raw = path
        img.file_format = "OPEN_EXR"
        img.save()
        loaded = bpy.data.images.load(path)          # (a generated image's buffer is not what the render sees)
        loaded.colorspace_settings.name = "Non-Color"
        out.append(loaded)
    # a preview to look at, straight down: leaves overhead grey, painted spots yellow, true gaps (along the sun) orange
    pv = bpy.data.images.new("sun_map_preview", W, H, alpha=True)
    grey = 0.15 + 0.35 * v_all
    lit_ = np.maximum(sp_all, gap_all)
    pv.pixels.foreach_set(np.stack([np.maximum(grey, lit_), np.maximum(grey, sp_all * 0.9 + gap_all * 0.5),
                                    grey * (1 - lit_), one], -1).astype(np.float32).ravel())
    pv.filepath_raw = out_prefix + "_sunmap.png"
    pv.file_format = "PNG"
    pv.save()
    print(f"[scene_layers] sun maps {W}x{H}: true gaps {100.0 * float((gap_all > 0.5).mean()):.2f} %, painted spots "
          f"{100.0 * float((sp_all > 0.5).mean()):.2f} % of the map")
    return out[0], out[1]


def sun_sample(n, t, pos):
    """The sun maps at a world position (a Vector socket): returns sockets (patch for the water, pads and bank; highest
    leaf above; patch for the low and middle leaves). A patch is the larger of the true gap and the painted spot."""
    sp = t.nodes.new("ShaderNodeSeparateXYZ")
    n.link(pos, sp.inputs[0])
    x0, x1, y0, y1 = SUN_MAP_BOX
    res_ = []
    for img, (kx, ky) in ((SUN_IMG, (SUN_L.x / SUN_L.z, SUN_L.y / SUN_L.z)), (SUN_IMG_V, (0.0, 0.0))):
        u = n.math("DIVIDE", n.math("SUBTRACT", n.math("SUBTRACT", sp.outputs[0], n.math("MULTIPLY", sp.outputs[2], kx)), x0), x1 - x0)
        v = n.math("DIVIDE", n.math("SUBTRACT", n.math("SUBTRACT", sp.outputs[1], n.math("MULTIPLY", sp.outputs[2], ky)), y0), y1 - y0)
        tex = t.nodes.new("ShaderNodeTexImage")
        tex.image = img
        tex.interpolation = "Linear"
        tex.extension = "CLIP"
        t.links.new(n.xyz(u, v, 0.0), tex.inputs["Vector"])
        ch = t.nodes.new("ShaderNodeSeparateColor")
        t.links.new(tex.outputs["Color"], ch.inputs[0])
        res_.append(ch)
    a_, d_ = res_
    return (n.math("MAXIMUM", a_.outputs[0], d_.outputs[0]), a_.outputs[1],
            n.math("MAXIMUM", a_.outputs[2], d_.outputs[1]))


DARK_IMG = None             # (twentieth step) straight down: R = highest leaf plane over a spot, G = the same for leaves below DARK_LOW_CUT


def build_dark_map(out_prefix):
    """The twentieth step's map: every leaf but the pads, a disc on its own tilted plane, projected straight down; each pixel
    keeps the height of the highest leaf plane over it (R), and the same for leaves whose navel is below DARK_LOW_CUT (G).
    Empty: -2 m. Saved as EXR and loaded back."""
    import numpy as np
    x0, x1, y0, y1 = SUN_MAP_BOX
    res = DARK_MAP_RES
    W, H = int(round((x1 - x0) / res)), int(round((y1 - y0) / res))
    top = np.full((H, W), -2.0, np.float32)
    low = np.full((H, W), -2.0, np.float32)
    n_ = 0
    for c, r, nrm, name in LEAVES:
        if name == "pads":
            continue
        if abs(nrm.z) < 0.12:
            continue
        rr = r * DARK_OCC_SCALE
        i0, i1 = max(0, int((c.x - rr - x0) / res)), min(W, int((c.x + rr - x0) / res) + 2)
        j0, j1 = max(0, int((c.y - rr - y0) / res)), min(H, int((c.y + rr - y0) / res) + 2)
        if i0 >= i1 or j0 >= j1:
            continue
        X, Y = np.meshgrid(x0 + (np.arange(i0, i1) + 0.5) * res - c.x, y0 + (np.arange(j0, j1) + 0.5) * res - c.y)
        dz = -(nrm.x * X + nrm.y * Y) / nrm.z
        inside = (X * X + Y * Y + dz * dz) <= rr * rr
        z = (c.z + dz).astype(np.float32)
        sub = top[j0:j1, i0:i1]
        sub[inside] = np.maximum(sub[inside], z[inside])
        if c.z < DARK_LOW_CUT:
            sub2 = low[j0:j1, i0:i1]
            sub2[inside] = np.maximum(sub2[inside], z[inside])
        n_ += 1

    def blur(img, radius_m):
        rpx = max(1, int(round(radius_m / res)))
        out = img
        for _ in range(3):
            for axis in (0, 1):
                pad = [(rpx + 1, rpx), (0, 0)] if axis == 0 else [(0, 0), (rpx + 1, rpx)]
                cs = np.cumsum(np.pad(out, pad, mode="edge"), axis=axis)
                if axis == 0:
                    out = (cs[2 * rpx + 1:] - cs[:-2 * rpx - 1]) / (2 * rpx + 1)
                else:
                    out = (cs[:, 2 * rpx + 1:] - cs[:, :-2 * rpx - 1]) / (2 * rpx + 1)
        return out.astype(np.float32)
    if DARK_EDGE_BLUR > 0:
        top, low = blur(top, DARK_EDGE_BLUR), blur(low, DARK_EDGE_BLUR)
    img = bpy.data.images.new("dark_map", W, H, alpha=True, float_buffer=True, is_data=True)
    img.pixels.foreach_set(np.stack([top, low, np.zeros_like(top), np.ones_like(top)], -1).astype(np.float32).ravel())
    img.update()
    path = out_prefix + "_darkmap.exr"
    img.filepath_raw = path
    img.file_format = "OPEN_EXR"
    img.save()
    loaded = bpy.data.images.load(path)
    loaded.colorspace_settings.name = "Non-Color"
    print(f"[scene_layers] dark map {W}x{H} from {n_} leaves, written {path}")
    return loaded


def dark_apply(n, t, colour, k, low=False, stem=False, reach=None, dark_c=None):
    """The twentieth step: `colour` pushed to DARK_COLOUR where a leaf is over this point (by DARK_IMG), strength k."""
    geo_ = t.nodes.new("ShaderNodeNewGeometry")
    sp = t.nodes.new("ShaderNodeSeparateXYZ")
    t.links.new(geo_.outputs["Position"], sp.inputs[0])
    x0, x1, y0, y1 = SUN_MAP_BOX
    u = n.math("DIVIDE", n.math("SUBTRACT", sp.outputs[0], x0), x1 - x0)
    v = n.math("DIVIDE", n.math("SUBTRACT", sp.outputs[1], y0), y1 - y0)
    tex = t.nodes.new("ShaderNodeTexImage")
    tex.image = DARK_IMG
    tex.interpolation = "Linear"
    tex.extension = "EXTEND"
    t.links.new(n.xyz(u, v, 0.0), tex.inputs["Vector"])
    ch = t.nodes.new("ShaderNodeSeparateColor")
    t.links.new(tex.outputs["Color"], ch.inputs[0])
    over = n.math("SUBTRACT", ch.outputs[1] if low else ch.outputs[0], sp.outputs[2])
    cover = n.ramp(over, DARK_MARGIN, DARK_MARGIN + DARK_SOFT)
    if reach is not None:
        # (a leaf: only a leaf close over it darkens it; one far above, the roof, leaves it bright. Low down near the water
        # anything over it counts: that is the dark band under the leaves)
        near_ = n.ramp(over, reach + DARK_SOFT, reach)
        lowz = n.ramp(sp.outputs[2], DARK_LOW_Z[1], DARK_LOW_Z[0])
        cover = n.math("MULTIPLY", cover, n.math("MAXIMUM", near_, lowz))
    zk = n.ramp(sp.outputs[2], DARK_Z_FADE[0], DARK_Z_FADE[1], 1.0, DARK_HIGH)
    amount = n.math("MULTIPLY", n.math("MULTIPLY", cover, zk), min(1.0, DARK * k))
    target = n.mix(DARK_KEEP, C(*(dark_c or DARK_COLOUR)), colour)
    if stem:
        _, _, vv = n.hsv(colour)
        target = n.mix(n.ramp(vv, 0.42, 0.55), target, n.mix(0.35, C(*DARK_STEM_LIT), colour))
    out = n.mix(amount, colour, target)
    if DARK_DEBUG:
        out = n.mix(amount, colour, C(1, 0, 0))
    return out


def leaf_material(name, emit=0.07, back=RUST, back_amount=0.35, vein=0.6, through=0.5, layer=None):
    """A painted leaf: the vertex colour is its tone; over it veins, a pale navel, a pale rim, brush patches and
    radial streaks. The underside goes towards `back` and its veins are darker instead of lighter.
    layer: its key in LEAF_TONES (twelfth step: the colour inside the leaf goes from that layer's deep colour round
    the navel to its light colour at the rim and on the light side); None = one tone, as in the eleventh step."""
    m, bsdf, n = base_material(name, emit)
    t = m.node_tree
    base = n.tone("Col")
    # the fifth version's amounts, each blended in by FLAT (at 0 every one of these is 1: the fourth version)
    k_vein = lerp(1.0, VEIN, FLAT)
    k_fine = lerp(1.0, VEIN_FINE, FLAT)
    k_patch = lerp(1.0, PATCHES, FLAT)
    k_navel = lerp(1.0, NAVEL_SHADE, FLAT)
    uvn = t.nodes.new("ShaderNodeUVMap")
    uvn.uv_map = "UVMap"
    sep = t.nodes.new("ShaderNodeSeparateXYZ")
    t.links.new(uvn.outputs["UV"], sep.inputs[0])
    u, v = sep.outputs[0], sep.outputs[1]
    geo = t.nodes.new("ShaderNodeNewGeometry")

    def veins(count, width):
        d = n.math("ABSOLUTE", n.math("SUBTRACT", n.math("FRACT", n.math("MULTIPLY", u, count)), 0.5))
        return n.ramp(d, 0.0, width, 1.0, 0.0)

    # the main veins run from the navel to the rim; between them, from half way out, each forks
    main = n.math("MULTIPLY", veins(12.0, 0.035), n.ramp(v, 0.03, 0.14))
    forks = n.math("MULTIPLY", veins(24.0, 0.05), n.ramp(v, 0.5, 0.72))
    fine = n.math("MULTIPLY", veins(48.0, 0.07), n.ramp(v, 0.82, 0.95))
    vein_mask = n.math("MAXIMUM", n.math("MAXIMUM", main, n.math("MULTIPLY", forks, 0.7 * k_fine)), n.math("MULTIPLY", fine, 0.45 * k_fine))
    navel = n.ramp(v, 0.0, 0.085, 1.0, 0.0)
    rim = n.ramp(v, 0.95, 1.0)

    # the brush: broad patches in world space, and streaks that run out along the veins
    patch_a = n.ramp(n.noise(geo.outputs["Position"], 1.1, 3.0), 0.46, 0.52)
    patch_b = n.ramp(n.noise(geo.outputs["Position"], 2.6, 2.0), 0.55, 0.60)
    streak = n.ramp(n.noise(n.xyz(n.math("MULTIPLY", u, 46.0), n.math("MULTIPLY", v, 1.6)), 1.0, 2.0), 0.50, 0.58)
    # (a step lighter and a step deeper of the leaf's own colour. At 0.34 towards pale yellow and 0.75 strength
    # the patches turned every leaf into grey camouflage, run 2.)
    graded = FLAT > 0 and LEAF_GRAD > 0 and layer in LEAF_TONES
    side = None
    if graded:
        # (twelfth step) the inside of the leaf: deep -> own tone -> light along the field f (LOOK block, LEAF_*)
        def info(name):
            node = t.nodes.new("ShaderNodeUVMap")
            node.uv_map = name
            s_ = t.nodes.new("ShaderNodeSeparateXYZ")
            t.links.new(node.outputs["UV"], s_.inputs[0])
            return s_.outputs[0], s_.outputs[1]
        (nx, ny), (nz, radius), (h1, h2) = info("LeafA"), info("LeafB"), info("LeafC")
        rel = t.nodes.new("ShaderNodeVectorMath")
        rel.operation = "SUBTRACT"
        t.links.new(geo.outputs["Position"], rel.inputs[0])
        t.links.new(n.xyz(nx, ny, nz), rel.inputs[1])
        d = t.nodes.new("ShaderNodeVectorMath")            # navel -> here, in leaf radii
        d.operation = "SCALE"
        t.links.new(rel.outputs["Vector"], d.inputs[0])
        t.links.new(n.math("DIVIDE", 1.0, n.math("MAXIMUM", radius, 0.01)), d.inputs["Scale"])
        # this leaf's light direction: LEAF_LIGHT_DIR turned by its own small amount
        L = Vector(LEAF_LIGHT_DIR).normalized()
        ang = n.math("MULTIPLY", h1, math.tau)
        lean = t.nodes.new("ShaderNodeVectorMath")
        lean.operation = "ADD"
        lean.inputs[0].default_value = tuple(L)
        t.links.new(n.xyz(n.math("MULTIPLY", n.math("COSINE", ang), LEAF_DIR_JITTER),
                          n.math("MULTIPLY", n.math("SINE", ang), LEAF_DIR_JITTER), 0.0), lean.inputs[1])
        unit = t.nodes.new("ShaderNodeVectorMath")
        unit.operation = "NORMALIZE"
        t.links.new(lean.outputs["Vector"], unit.inputs[0])
        dot = t.nodes.new("ShaderNodeVectorMath")
        dot.operation = "DOT_PRODUCT"
        t.links.new(d.outputs["Vector"], dot.inputs[0])
        t.links.new(unit.outputs["Vector"], dot.inputs[1])
        side = dot.outputs["Value"]                         # -1 away from the light side .. +1 towards it (0 at the navel)
        h3 = n.math("FRACT", n.math("ADD", n.math("MULTIPLY", h1, 7.13), n.math("MULTIPLY", h2, 3.71)))
        k_side = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.math("MULTIPLY", h3, LEAF_SIDE_VARY)), LEAF_SIDE)
        # the lumps: a slow noise over the leaf, in its own radii, offset per leaf so neighbours differ
        nvec = t.nodes.new("ShaderNodeVectorMath")
        nvec.operation = "MULTIPLY_ADD"
        t.links.new(d.outputs["Vector"], nvec.inputs[0])
        nvec.inputs[1].default_value = (LEAF_NOISE_SCALE,) * 3
        t.links.new(n.xyz(n.math("MULTIPLY", h1, 37.0), n.math("MULTIPLY", h2, 53.0), n.math("MULTIPLY", h1, 19.0)), nvec.inputs[2])
        lump = n.math("MULTIPLY", n.math("SUBTRACT", n.noise(nvec.outputs["Vector"], 1.0, 1.0), 0.5), 3.0 * LEAF_NOISE)
        f = n.math("ADD", n.math("MULTIPLY", v, LEAF_RADIAL), n.math("MULTIPLY", side, k_side))
        f = n.math("ADD", n.math("ADD", f, lump), n.math("MULTIPLY", n.math("SUBTRACT", h2, 0.5), LEAF_SHIFT))
        deep_c, light_c = LEAF_TONES[layer]
        deep = n.mix(min(1.0, LEAF_GRAD), base, C(*deep_c))
        lite = n.mix(min(1.0, LEAF_GRAD), base, C(*light_c))
        soft = max(0.001, LEAF_SOFT)
        own = n.mix(n.ramp(f, LEAF_DARK_AT - soft, LEAF_DARK_AT + soft, 1.0, 0.0), base, deep)
        own = n.mix(n.ramp(f, LEAF_LIGHT_AT - soft, LEAF_LIGHT_AT + soft), own, lite)
        k_wash = WASH * WASH_LAYER.get(layer, 1.0)
        pal = WASH_PALETTES.get(layer)
        if (k_wash > 0 or RIM_LIGHT > 0 or WASH_TEXTURE > 0) and pal:
            # (fourteenth step) the leaf's own disc: navel at 0, rim at radius 1, the angle from its UV
            ang0 = n.math("MULTIPLY", u, math.tau)
            px = n.math("MULTIPLY", v, n.math("COSINE", ang0))
            py = n.math("MULTIPLY", v, n.math("SINE", ang0))
        if k_wash > 0 and pal:
            if WASH_REPLACE > 0:
                # the smooth grade under the patches is turned down (its soft band is the airbrush look)
                own = n.mix(min(1.0, WASH_REPLACE * WASH_LAYER.get(layer, 1.0)), own, base)
            phi = None
            if WASH_MAIN > 0 and layer in WASH_MAIN_LAYERS:
                phi = info("LeafD")[0]
            own = wash(n, t, own, px, py, h1, h2, h3, pal, k_wash, layer=layer, phi=phi)
        if WASH_TEXTURE > 0 and pal:
            # (fifteenth step) the paint's unevenness: a low noise, streaky from the navel out (fast round the leaf, slow
            # along the radius), on the value only, a few per cent
            ca_, sa_ = n.math("COSINE", ang0), n.math("SINE", ang0)
            fr, fa = WASH_TEXTURE_SCALE
            tex = n.noise(n.xyz(n.math("MULTIPLY", ca_, fr), n.math("MULTIPLY", sa_, fr),
                                n.math("ADD", n.math("MULTIPLY", v, fa), n.math("MULTIPLY", h1, 23.0))), 1.0, 2.0)
            scl = t.nodes.new("ShaderNodeVectorMath")
            scl.operation = "SCALE"
            n.link(own, scl.inputs[0])
            n.link(n.math("ADD", 1.0, n.math("MULTIPLY", n.math("SUBTRACT", tex, 0.5), 2.0 * WASH_TEXTURE * WASH_LAYER.get(layer, 1.0))), scl.inputs["Scale"])
            own = scl.outputs["Vector"]
    else:
        own = base
    light, dark = n.mix(0.16, own, C(0.86, 1.0, 0.56)), n.mix(0.20, own, C(0.02, 0.16, 0.26))
    colour = n.mix(n.math("MULTIPLY", patch_a, 0.55 * k_patch), own, light)
    colour = n.mix(n.math("MULTIPLY", patch_b, 0.50 * k_patch), colour, dark)
    colour = n.mix(n.math("MULTIPLY", streak, 0.35 * k_patch), colour, light)
    # darker towards the navel, where the leaf dips
    colour = n.mix(n.ramp(v, 0.45, 0.05, 0.0, 0.3 * k_navel), colour, dark)

    if graded and SHADE > 0 and layer in WASH_PALETTES:
        # (fourteenth step) deeper and bluer where another leaf lies over this one: the shadow from the leaves' own wide
        # sun (light linking, set up after the sun is made), read by a white diffuse turned to face that sun, so only the
        # shadow changes it
        if SHADE_SOURCE == "ao":
            ao = t.nodes.new("ShaderNodeAmbientOcclusion")
            ao.inputs["Distance"].default_value = SHADE_AO_DIST
            ao.samples = 16
            sv = ao.outputs["AO"]
        else:
            sh = t.nodes.new("ShaderNodeBsdfDiffuse")
            sh.inputs["Color"].default_value = (1, 1, 1, 1)
            sh.inputs["Normal"].default_value = tuple(SUN_TOWARD)
            rd = t.nodes.new("ShaderNodeShaderToRGB")
            t.links.new(sh.outputs[0], rd.inputs[0])
            _, _, sv = n.hsv(rd.outputs["Color"])
        shaded = n.ramp(sv, SHADE_RANGE[1], SHADE_RANGE[0])           # 0 in full sun .. 1 in full shade
        colour = n.mix(n.math("MULTIPLY", shaded, SHADE * WASH_LAYER.get(layer, 1.0)), colour,
                       n.mix(0.35, C(*WASH_PALETTES[layer][0]), colour))
        if SHADE_DEBUG:
            colour = n.xyz(sv, sv, sv)
    lit = None
    if graded and SUN_IMG is not None:
        # (sixteenth step) the sunlight that gets in
        if SUN_PATCH > 0 and layer in SUN_PATCH_LEAF_LAYERS:
            p_all, _, p_hi = sun_sample(n, t, geo.outputs["Position"])
            patch = p_all if layer == "PAD" else p_hi
            pal_ = WASH_PALETTES.get(layer) or [LEAF_TONES[layer][1]]
            pc = tuple(lerp(pal_[-1][i], SUN_PATCH_LEAF_COLOUR[i], 0.5) for i in range(3))
            colour = n.mix(n.math("MINIMUM", n.math("MULTIPLY", patch, SUN_PATCH * SUN_PATCH_LEAF), 1.0), colour, C(*pc))
            if SUN_DEBUG:
                colour = n.mix(patch, colour, C(1, 0, 0))
        share = SUN_THROUGH_SHARE.get(layer, 0.0)
        if SUN_THROUGH > 0 and share > 0:
            # lit through: seen against the sun (the camera and the sun on opposite sides of the leaf's plane), facing
            # the sun enough, nothing higher over its navel towards the sun, and picked by its hash
            def info2(name_):
                node = t.nodes.new("ShaderNodeUVMap")
                node.uv_map = name_
                s_ = t.nodes.new("ShaderNodeSeparateXYZ")
                t.links.new(node.outputs["UV"], s_.inputs[0])
                return s_.outputs[0], s_.outputs[1]
            (lnx, lny), (_, lnz) = info2("LeafE"), info2("LeafD")
            nvec = n.xyz(lnx, lny, lnz)
            dl = t.nodes.new("ShaderNodeVectorMath")
            dl.operation = "DOT_PRODUCT"
            t.links.new(nvec, dl.inputs[0])
            dl.inputs[1].default_value = tuple(SUN_L)
            di = t.nodes.new("ShaderNodeVectorMath")
            di.operation = "DOT_PRODUCT"
            t.links.new(nvec, di.inputs[0])
            t.links.new(geo.outputs["Incoming"], di.inputs[1])
            strict = n.ramp(n.math("MULTIPLY", dl.outputs["Value"], di.outputs["Value"]), 0.0, -0.08)
            # (from the boat most high leaves show their upper face, which is towards the sun too: strictly they are lit,
            # not lit through. SUN_THROUGH_STRICT below 1 also takes leaves seen in the direction of the sun)
            vs = t.nodes.new("ShaderNodeVectorMath")
            vs.operation = "DOT_PRODUCT"
            t.links.new(geo.outputs["Incoming"], vs.inputs[0])
            vs.inputs[1].default_value = tuple(SUN_L)
            towards = n.ramp(vs.outputs["Value"], 0.0, -0.35)
            against = n.math("MAXIMUM", strict, n.math("MULTIPLY", towards, 1.0 - SUN_THROUGH_STRICT))
            facing_ = n.ramp(n.math("ABSOLUTE", dl.outputs["Value"]), SUN_THROUGH_FACING[0], SUN_THROUGH_FACING[1])
            _, top_navel, _ = sun_sample(n, t, n.xyz(nx, ny, nz))
            open_ = n.ramp(n.math("SUBTRACT", top_navel, nz), SUN_THROUGH_OCC[1], SUN_THROUGH_OCC[0])
            pick = n.math("LESS_THAN", n.math("FRACT", n.math("ADD", n.math("MULTIPLY", h2, 7.31), n.math("MULTIPLY", h1, 3.17))), share)
            lit = n.math("MULTIPLY", n.math("MULTIPLY", against, facing_), n.math("MULTIPLY", open_, pick))
            # (decided, not graded: a half-lit leaf, teal half-way to lemon, read as a grey olive)
            lit = n.ramp(lit, SUN_THROUGH_DECIDE[0], SUN_THROUGH_DECIDE[1])
            for (tx, ty, tz) in HERO_THROUGH:
                # (seventeenth step) a leaf made lit-through by hand, found by its navel
                dd = t.nodes.new("ShaderNodeVectorMath")
                dd.operation = "DISTANCE"
                t.links.new(n.xyz(nx, ny, nz), dd.inputs[0])
                dd.inputs[1].default_value = (tx, ty, tz)
                lit = n.math("MAXIMUM", lit, n.math("LESS_THAN", dd.outputs["Value"], 0.3))
            k_lit = n.math("MULTIPLY", lit, min(1.0, SUN_THROUGH))
            colour = n.mix(k_lit, colour, n.mix(SUN_THROUGH_KEEP, C(*SUN_THROUGH_COLOUR), colour))
            if SUN_THROUGH_SHADOW > 0:
                # a higher leaf's shade seen through it: where the map's highest leaf is well above this spot
                sp_ = t.nodes.new("ShaderNodeSeparateXYZ")
                t.links.new(geo.outputs["Position"], sp_.inputs[0])
                _, top_here, _ = sun_sample(n, t, geo.outputs["Position"])
                over = n.ramp(n.math("SUBTRACT", top_here, sp_.outputs[2]), SUN_THROUGH_OCC[0], SUN_THROUGH_OCC[1])
                colour = n.mix(n.math("MULTIPLY", n.math("MULTIPLY", over, k_lit), SUN_THROUGH_SHADOW), colour,
                               C(*SUN_THROUGH_SHADOW_COLOUR))
            if SUN_DEBUG:
                colour = n.mix(lit, colour, C(1, 1, 0))
    if graded:
        # the veins a paler line of the colour they cross; the navel a small dark (or pale) dot; a faint pale rim
        front = n.mix(n.math("MINIMUM", n.math("MULTIPLY", vein_mask, vein * k_vein), 1.0), colour, n.mix(0.6, colour, C(0.96, 1.0, 0.78)))
        dot_c = n.mix(0.5, deep, C(0.02, 0.18, 0.20)) if LEAF_NAVEL < 0 else n.mix(0.7, colour, C(0.98, 1.0, 0.80))
        front = n.mix(n.math("MULTIPLY", navel, abs(LEAF_NAVEL)), front, dot_c)
        front = n.mix(n.math("MULTIPLY", rim, LEAF_RIM), front, light)
        if RIM_LIGHT > 0 and pal:
            # (fourteenth step) a paler yellow-green stretch of rim on the side towards LEAF_LIGHT_DIR, uneven, broken
            # (the wobble and the gaps vary only along the rim, slowly: a noise of the angle's cos and sin, so the band's
            # inner edge is a long smooth line, never speckle)
            ca, sa = n.math("COSINE", ang0), n.math("SINE", ang0)
            wob = n.noise(n.xyz(n.math("MULTIPLY", ca, 1.6), n.math("MULTIPLY", sa, 1.6), n.math("MULTIPLY", h1, 13.0)), 1.0, 1.0)
            rw_k, rs_k, rim_c = 1.0, 1.0, tuple(lerp(pal[-1][i], RIM_LIGHT_COLOUR[i], 0.5) for i in range(3))
            if RIM_LAYERED > 0 and layer in RIM_LAYERS:
                # (fifteenth step) width, strength and colour by layer
                lw, ls, lc = RIM_LAYERS[layer]
                rw_k, rs_k = lerp(1.0, lw, RIM_LAYERED), lerp(1.0, ls, RIM_LAYERED)
                rim_c = tuple(lerp(rim_c[i], lc[i], RIM_LAYERED) for i in range(3))
            width = n.math("MULTIPLY", RIM_LIGHT_W * rw_k, n.math("ADD", 0.4, n.math("MULTIPLY", n.ramp(wob, 0.3, 0.7), 1.2)))
            inner = n.math("SUBTRACT", 1.0, width)
            band = n.ramp(n.math("SUBTRACT", v, inner), -0.02, 0.02)
            r_from, r_gaps = RIM_LIGHT_FROM, RIM_LIGHT_GAPS
            if RIM_LAYERED > 0 and layer in RIM_LAYERS:
                r_from, r_gaps = lerp(r_from, RIM_LAYERED_FROM, RIM_LAYERED), lerp(r_gaps, RIM_LAYERED_GAPS, RIM_LAYERED)
            facing = n.ramp(side, r_from, r_from + 0.35)
            gaps = n.noise(n.xyz(n.math("MULTIPLY", ca, 2.4), n.math("MULTIPLY", sa, 2.4), n.math("MULTIPLY", h2, 17.0)), 1.0, 1.0)
            g0 = 0.5 - 0.35 * (r_gaps - 0.5)
            keep = n.ramp(gaps, g0 - 0.03, g0 + 0.03, 1.0, 0.0) if r_gaps > 0 else 1.0
            rl = n.math("MULTIPLY", n.math("MULTIPLY", band, facing), keep)
            if RIM_LAYERED > 0 and layer in RIM_LAYERS:
                front = n.mix(n.math("MULTIPLY", rl, min(1.0, RIM_LIGHT * WASH_LAYER.get(layer, 1.0) * rs_k)), front, C(*rim_c))
            else:
                front = n.mix(n.math("MULTIPLY", rl, RIM_LIGHT * WASH_LAYER.get(layer, 1.0)), front,
                              n.mix(0.5, C(*pal[-1]), C(*RIM_LIGHT_COLOUR)))
        under = n.mix(back_amount * lerp(1.0, UNDER_RUST, FLAT), colour, back)
        under = n.mix(n.math("MULTIPLY", vein_mask, 0.7 * LEAF_UNDER_VEIN), under, n.mix(0.5, under, C(0.10, 0.16, 0.12)))
        if RIM_LIGHT > 0 and pal and RIM_LAYERED > 0 and layer in RIM_LAYERS:
            # (fifteenth step) the layered rim on the underside too: from the boat most high leaves are seen from below
            under = n.mix(n.math("MULTIPLY", rl, min(1.0, RIM_LIGHT * WASH_LAYER.get(layer, 1.0) * rs_k) * RIM_UNDER), under, C(*rim_c))
        if LEAF_OCHRE > 0:
            # ochre on the lower rim of the underside (the side away from the light)
            och = n.math("MULTIPLY", n.ramp(v, 0.6, 0.95), n.ramp(side, 0.1, -0.5))
            under = n.mix(n.math("MULTIPLY", och, LEAF_OCHRE), under, C(*LEAF_OCHRE_COLOUR))
        if lit is not None and SUN_THROUGH_VEIN > 0:
            # (sixteenth step) seen against the light the veins are darker than the leaf, not paler
            vk = n.math("MINIMUM", n.math("MULTIPLY", n.math("MULTIPLY", vein_mask, lit), SUN_THROUGH_VEIN * min(1.0, SUN_THROUGH)), 1.0)
            front = n.mix(vk, front, n.mix(0.45, colour, C(0.20, 0.45, 0.22)))
            under = n.mix(vk, under, n.mix(0.45, colour, C(0.20, 0.45, 0.22)))
    else:
        front = n.mix(n.math("MINIMUM", n.math("MULTIPLY", vein_mask, vein * k_vein), 1.0), colour, n.mix(0.6, base, C(0.96, 1.0, 0.78)))
        front = n.mix(n.math("MULTIPLY", navel, 0.8), front, n.mix(0.7, base, C(0.98, 1.0, 0.80)))
        front = n.mix(n.math("MULTIPLY", rim, 0.5), front, light)
        under = n.mix(back_amount * lerp(1.0, UNDER_RUST, FLAT), colour, back)
        under = n.mix(n.math("MULTIPLY", vein_mask, 0.7), under, n.mix(0.5, under, C(0.10, 0.16, 0.12)))
    if graded and (LIGHT > 0 or LIGHT_FAR_TONE > 0):
        front, under = light_faces(n, t, geo, layer, colour, base, front, under, u, v, vein_mask, side, h1)
    out = n.mix(geo.outputs["Backfacing"], front, under)
    if FLAT > 0 and DARK > 0 and DARK_IMG is not None:
        kd = DARK_LAYER.get(layer or "OLD", 1.0)
        if kd > 0:
            out = dark_apply(n, t, out, kd, low=(layer == "PAD"), reach=None if layer == "PAD" else DARK_REACH)
    t.links.new(out, bsdf.inputs["Base Color"])
    t.links.new(out, bsdf.inputs["Emission Color"])
    if through > 0:
        let_light_through(m, bsdf, out, through)
    flatten(m, out, lit_hue=LEAF_LIT_HUE)
    return m


def light_faces(n, t, geo, layer, colour, base, front, under, u, v, vein_mask, side, h1):
    """The eighteenth step (LOOK block, LIGHT*): returns (upper face, underside) as the camera sees them. Whichever face is
    seen, if the sun is on the other side of the leaf (the seen face's normal points away from the sun) it is lit through:
    the layer's LIGHT_TRANS colour, the wash kept only as light and dark, dark veins, a brighter rim, the shade of a higher
    leaf showing through. Otherwise the face takes the sky: its colour turned cooler, pale strokes of sky light on its upper
    side. (By the leaf's own normal, LeafE and LeafD.y, so a leaf is one or the other as a whole: flat paint.)"""
    k = min(1.0, LIGHT)
    ang = n.math("MULTIPLY", u, math.tau)
    ca, sa = n.math("COSINE", ang), n.math("SINE", ang)
    rim_m = n.ramp(v, 1.0 - LIGHT_TRANS_RIM_W, 1.0)

    def uvl(name_):
        node = t.nodes.new("ShaderNodeUVMap")
        node.uv_map = name_
        s_ = t.nodes.new("ShaderNodeSeparateXYZ")
        t.links.new(node.outputs["UV"], s_.inputs[0])
        return s_.outputs[0], s_.outputs[1]
    (lnx, lny), (_, lnz) = uvl("LeafE"), uvl("LeafD")
    dl = t.nodes.new("ShaderNodeVectorMath")
    dl.operation = "DOT_PRODUCT"
    t.links.new(n.xyz(lnx, lny, lnz), dl.inputs[0])
    dl.inputs[1].default_value = tuple(SUN_L)
    # the upper face is lit through when the sun is under the leaf (dl < 0); the underside when it is above (dl > 0)
    tk_front = n.ramp(dl.outputs["Value"], LIGHT_TRANS_CUT, -LIGHT_TRANS_CUT)
    tk_under = n.ramp(dl.outputs["Value"], -LIGHT_TRANS_CUT, LIGHT_TRANS_CUT)
    tr = None
    if k > 0 and layer in LIGHT_TRANS:
        tc = C(*LIGHT_TRANS[layer])
        _, _, v_w = n.hsv(colour)
        _, _, v_b = n.hsv(base)
        r = n.math("DIVIDE", v_w, n.math("MAXIMUM", v_b, 0.01))
        sc = t.nodes.new("ShaderNodeVectorMath")
        sc.operation = "SCALE"
        sc.inputs[0].default_value = tc[:3]
        n.link(n.math("ADD", 1.0, n.math("MULTIPLY", n.math("SUBTRACT", r, 1.0), LIGHT_TRANS_WASH)), sc.inputs["Scale"])
        tr = sc.outputs["Vector"]
        if LIGHT_TRANS_SHADOW > 0 and SUN_IMG is not None:
            sp_ = t.nodes.new("ShaderNodeSeparateXYZ")
            t.links.new(geo.outputs["Position"], sp_.inputs[0])
            _, top_here, _ = sun_sample(n, t, geo.outputs["Position"])
            over = n.ramp(n.math("SUBTRACT", top_here, sp_.outputs[2]), LIGHT_TRANS_SHADOW_OCC[0], LIGHT_TRANS_SHADOW_OCC[1])
            tr = n.mix(n.math("MULTIPLY", over, LIGHT_TRANS_SHADOW), tr, C(*LIGHT_TRANS_SHADOW_COLOUR))
        if LIGHT_TRANS_RIM > 0:
            tr = n.mix(n.math("MULTIPLY", rim_m, LIGHT_TRANS_RIM), tr, C(*LIGHT_TRANS_RIM_COLOUR))
        if LIGHT_TRANS_VEIN > 0:
            tr = n.mix(n.math("MINIMUM", n.math("MULTIPLY", vein_mask, LIGHT_TRANS_VEIN), 1.0), tr, C(*LIGHT_TRANS_VEIN_COLOUR))

    def sky_lit(c):
        cool_k = LIGHT_PAD_COOL if layer == "PAD" else 1.0
        hs = t.nodes.new("ShaderNodeHueSaturation")
        hs.inputs["Hue"].default_value = 0.5 + LIGHT_COOL_HUE * cool_k
        hs.inputs["Saturation"].default_value = lerp(1.0, LIGHT_COOL_SAT, cool_k)
        hs.inputs["Value"].default_value = lerp(1.0, LIGHT_COOL_VALUE, cool_k)
        n.link(c, hs.inputs["Color"])
        fr = hs.outputs["Color"]
        ks = LIGHT_SKY * LIGHT_SKY_LAYER.get(layer, 1.0)
        if ks > 0:
            S = LIGHT_SKY_SCALE
            up_k = 1.0
            if FORM > 0 and FORM_SKY_UP > 0:
                sn = t.nodes.new("ShaderNodeSeparateXYZ")
                t.links.new(geo.outputs["Normal"], sn.inputs[0])
                up_k = n.math("ADD", 1.0 - FORM * FORM_SKY_UP, n.math("MULTIPLY", n.ramp(sn.outputs[2], 0.25, 0.6), FORM * FORM_SKY_UP))
            nz = n.noise(n.xyz(n.math("MULTIPLY", ca, S), n.math("MULTIPLY", sa, S),
                               n.math("ADD", n.math("MULTIPLY", v, 2.5 * S), n.math("MULTIPLY", h1, 13.0))), 1.0, 2.0)
            hard = n.ramp(nz, LIGHT_SKY_THR, LIGHT_SKY_THR + 0.025)          # the clear edge
            zone = n.math("MULTIPLY", n.ramp(v, LIGHT_SKY_ZONE[0], LIGHT_SKY_ZONE[1]),
                          n.ramp(side, LIGHT_SKY_FROM, LIGHT_SKY_FROM + 0.5))    # the bled edge
            fr = n.mix(n.math("MULTIPLY", n.math("MULTIPLY", n.math("MULTIPLY", hard, zone), up_k), min(1.0, ks)), fr, C(*LIGHT_SKY_COLOUR))
        if layer == "PAD" and LIGHT_PAD_RIM > 0:
            fr = n.mix(n.math("MULTIPLY", n.ramp(v, 0.9, 1.0), LIGHT_PAD_RIM), fr, C(*LIGHT_PAD_RIM_COLOUR))
        return fr

    if k > 0:
        f_sky, u_sky = sky_lit(front), sky_lit(under)
        if tr is not None:
            f_new, u_new = n.mix(tk_front, f_sky, tr), n.mix(tk_under, u_sky, tr)
        else:
            f_new, u_new = f_sky, u_sky
        front, under = n.mix(k, front, f_new), n.mix(k, under, u_new)
        if LIGHT_DEBUG:
            front = n.mix(tk_front, C(0.2, 0.4, 1.0), C(1.0, 0.9, 0.1))
            under = n.mix(tk_under, C(0.2, 0.4, 1.0), C(1.0, 0.9, 0.1))
    if layer == "FAR" and LIGHT_FAR_TONE > 0:
        front = n.mix(min(1.0, LIGHT_FAR_TONE), front, n.mix(0.25, C(*LIGHT_FAR_COLOUR), front))
        under = n.mix(min(1.0, LIGHT_FAR_TONE), under, n.mix(0.25, C(*LIGHT_FAR_COLOUR), under))
    return front, under


WATER_CAM_COORDS = []       # Texture Coordinate nodes of the water that need the camera (it is made after the water)
REFL_IMG = None             # the mirrored render the water samples (a file, reloaded for every camera)


def paint_water(n, geo, sep, colour):
    """The tenth step's water, over the fifth version's flat colour (LOOK block, REFL_* and WATER_CLOUD.. STREAK*): soft
    clouds, a deeper band along the bank, the painted reflection, pale horizontal streaks over all of it. Returns the
    water's own colour (before flatten())."""
    global REFL_IMG
    t = n.t
    x, y = sep.outputs[0], sep.outputs[1]
    # where the water is on the camera's own axes: x across the view, depth along it (the camera's -z)
    tc = t.nodes.new("ShaderNodeTexCoord")
    WATER_CAM_COORDS.append(tc)
    csep = t.nodes.new("ShaderNodeSeparateXYZ")
    t.links.new(tc.outputs["Object"], csep.inputs[0])
    cam_x, depth = csep.outputs[0], n.math("MULTIPLY", csep.outputs[2], -1.0)
    cam = t.nodes.new("ShaderNodeCameraData")
    dist = cam.outputs["View Distance"]
    # how far across the stream: 0 in its middle, 1 at the shore line (centre_x() and shore() as nodes)
    centre = n.math("ADD", n.math("MULTIPLY", n.math("SINE", n.math("DIVIDE", y, 15.0)), 5.5),
                    n.math("MULTIPLY", n.math("SINE", n.math("ADD", n.math("DIVIDE", y, 6.5), 1.0)), 1.4))
    off = n.math("SUBTRACT", x, centre)
    s = n.math("MULTIPLY", n.math("GREATER_THAN", off, -1e-6), 1.7)            # shore()'s s: 1.7 on the + side, 0 on the other
    cove = n.math("MULTIPLY", n.math("POWER", n.math("MAXIMUM", n.math("SINE", n.math("ADD", n.math("DIVIDE", y, 11.0),
                                                                                  n.math("MULTIPLY", s, 2.0))), 0.0), 6.0), 3.2)
    edge = n.math("ADD", n.math("ADD", HALF, n.math("MULTIPLY", n.math("SINE", n.math("ADD", n.math("DIVIDE", y, 4.3), s)), 0.8)),
                  n.math("ADD", n.math("MULTIPLY", n.math("SINE", n.math("ADD", n.math("DIVIDE", y, 1.9), n.math("MULTIPLY", s, 3.0))), 0.45), cove))
    across = n.math("DIVIDE", n.math("ABSOLUTE", off), n.math("MAXIMUM", edge, 0.5))
    # 1. clouds: one soft noise in the water's plane, half to the deeper teal, half to the pale (faded out far off)
    if WATER_CLOUD > 0:
        cl = n.noise(geo.outputs["Position"], 1.0 / WATER_CLOUD_SIZE, 1.0)
        far_k = n.ramp(dist, WATER_CLOUD_FAR * 0.5, WATER_CLOUD_FAR, WATER_CLOUD, 0.0)
        colour = n.mix(n.math("MULTIPLY", n.ramp(cl, 0.5, 0.68), far_k), colour, C(*WATER_DEEP))
        colour = n.mix(n.math("MULTIPLY", n.ramp(cl, 0.5, 0.32), far_k), colour, C(*WATER_STROKE))
    # 2. deeper along the bank
    if WATER_SHORE_DEEP > 0:
        colour = n.mix(n.ramp(across, 0.45, 1.0, 0.0, WATER_SHORE_DEEP), colour, C(*WATER_DEEP))
    # 3. the reflection: the mirrored render at this pixel's place on screen (its picture is mirrored left to right, see
    # mirror_camera()), pushed sideways by ripple bands that lie across the view
    if REFL > 0 or REFL_DEBUG:
        REFL_IMG = bpy.data.images.new("water_reflection", 4, 4, float_buffer=True)
        win = t.nodes.new("ShaderNodeSeparateXYZ")
        t.links.new(tc.outputs["Window"], win.inputs[0])
        rip = n.noise(n.xyz(n.math("DIVIDE", cam_x, REFL_WOBBLE_LEN[0]), n.math("DIVIDE", depth, REFL_WOBBLE_LEN[1])), 1.0, 1.0)
        push = n.math("MULTIPLY", n.math("SUBTRACT", rip, 0.5), 4.0 * REFL_WOBBLE / 1920.0)   # noise ~0.5 +- 0.25: ~ +-REFL_WOBBLE px
        uv = n.xyz(n.math("ADD", n.math("SUBTRACT", 1.0, win.outputs[0]), push), win.outputs[1])
        tex = t.nodes.new("ShaderNodeTexImage")
        tex.image = REFL_IMG
        tex.interpolation = "Linear"
        tex.extension = "EXTEND"
        t.links.new(uv, tex.inputs["Vector"])
        refl = tex.outputs["Color"]
        if REFL_DEBUG:
            return refl
        if tuple(REFL_TINT) != (1.0, 1.0, 1.0):
            tint = t.nodes.new("ShaderNodeMix")
            tint.data_type, tint.blend_type = "RGBA", "MULTIPLY"
            tint.inputs[0].default_value = 1.0
            n.link(refl, tint.inputs[6])
            tint.inputs[7].default_value = C(*REFL_TINT)
            refl = tint.outputs[2]
        # (mixed as on screen, not in linear light: in linear a third of a dark stem over the pale water was hardly seen,
        # run lvl_mid; a painter's "half way" is half way in what the eye sees)
        def gamma(c, g):
            gm = t.nodes.new("ShaderNodeGamma")
            n.link(c, gm.inputs["Color"])
            gm.inputs["Gamma"].default_value = g
            return gm.outputs["Color"]
        water_g = gamma(colour, 1.0 / 2.2)
        refl = gamma(refl, 1.0 / 2.2)
        if REFL_MONO > 0:
            # the reflection in two colours of the water: its darks to REFL_DARK, its lights to REFL_LIGHT, by brightness
            bw = t.nodes.new("ShaderNodeRGBToBW")
            n.link(refl, bw.inputs[0])
            mono = n.mix(n.ramp(bw.outputs[0], REFL_MONO_RANGE[0], REFL_MONO_RANGE[1]), (*REFL_DARK, 1.0), (*REFL_LIGHT, 1.0))
            refl = n.mix(REFL_MONO, refl, mono)
        refl = n.mix(REFL_TOWARD, refl, water_g)
        near_k = n.ramp(dist, REFL_NEAR[0], REFL_NEAR[1], 1.0 - REFL_NEAR_FADE, 1.0)
        open_k = n.ramp(across, 0.25, 1.0, 1.0 - REFL_OPEN_FADE, 1.0)
        colour = gamma(n.mix(n.math("MULTIPLY", n.math("MULTIPLY", near_k, open_k), REFL), water_g, refl), 2.2)
    # 4. pale horizontal streaks, over the reflection too (they break it, as a dry brush dragged across the wet)
    if WATER_STREAKS > 0:
        st = n.noise(n.xyz(n.math("DIVIDE", cam_x, WATER_STREAK_LEN[0]), n.math("DIVIDE", depth, WATER_STREAK_LEN[1]), 7.3), 1.0, 1.0)
        colour = n.mix(n.ramp(st, WATER_STREAK_THR, WATER_STREAK_THR + 0.10, 0.0, WATER_STREAKS), colour, C(*WATER_STROKE))
    # 5. the grain, here only when GRAIN_STAGE is "material" (not used: the Kuwahara after it smears it; see the head)
    if GRAIN > 0 and GRAIN_STAGE == "material":
        k = args.size / 1920.0
        win = t.nodes.new("ShaderNodeSeparateXYZ")
        t.links.new(tc.outputs["Window"], win.inputs[0])
        px, py = n.math("MULTIPLY", win.outputs[0], float(args.size)), n.math("MULTIPLY", win.outputs[1], float(args.size * 9 // 16))
        band = n.noise(n.xyz(n.math("DIVIDE", px, 2.0 * GRAIN_BAND[0] * k), n.math("DIVIDE", py, 2.0 * GRAIN_BAND[1] * k)), 1.0, 0.0)
        band = n.math("ADD", n.math("MULTIPLY", n.math("SUBTRACT", band, 0.5), GRAIN_BAND_GAIN), 0.5)
        band = n.ramp(band, GRAIN_BAND_THR, GRAIN_BAND_THR + GRAIN_BAND_SOFT)
        cell = t.nodes.new("ShaderNodeVectorMath")
        cell.operation = "FLOOR"
        t.links.new(n.xyz(n.math("DIVIDE", px, GRAIN_DOT * k), n.math("DIVIDE", py, GRAIN_DOT * k)), cell.inputs[0])
        wn = t.nodes.new("ShaderNodeTexWhiteNoise")
        wn.noise_dimensions = "3D"
        t.links.new(cell.outputs["Vector"], wn.inputs["Vector"])
        dot = n.math("GREATER_THAN", wn.outputs["Value"], 1.0 - GRAIN_DENSITY)
        lift = n.math("MULTIPLY", n.math("MULTIPLY", dot, band), min(1.0, GRAIN_WHITE * GRAIN))
        colour = n.mix(lift, colour, (1.0, 1.0, 1.0, 1.0))
    return colour


def water_material():
    m, bsdf, n = base_material("water", 0.22, rough=0.05)
    t = m.node_tree
    geo = t.nodes.new("ShaderNodeNewGeometry")
    sep = t.nodes.new("ShaderNodeSeparateXYZ")
    t.links.new(geo.outputs["Position"], sep.inputs[0])
    # stretched across the stream: long slow ripples
    stretched = n.xyz(n.math("MULTIPLY", sep.outputs[0], 0.5), n.math("MULTIPLY", sep.outputs[1], 1.6))
    ripples = n.noise(stretched, 1.3, 3.0)
    deep = n.ramp(n.noise(geo.outputs["Position"], 0.11, 2.0), 0.40, 0.62)
    colour = n.mix(deep, C(0.60, 0.86, 0.84), C(0.20, 0.56, 0.62))
    # painted lines of light on the ripples' crests
    crest = n.ramp(ripples, 0.60, 0.63)
    colour = n.mix(n.math("MULTIPLY", crest, 0.5), colour, C(0.90, 0.98, 0.96))
    hollow = n.ramp(ripples, 0.40, 0.37)
    colour = n.mix(n.math("MULTIPLY", hollow, 0.3), colour, C(0.10, 0.40, 0.48))
    t.links.new(colour, bsdf.inputs["Base Color"])
    t.links.new(colour, bsdf.inputs["Emission Color"])
    bsdf.inputs["Metallic"].default_value = 0.6
    bump = t.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.25
    t.links.new(ripples, bump.inputs["Height"])
    t.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    if FLAT > 0:
        # the flat water (the target): one turquoise, a few paler strokes drawn out along the stream, and the
        # shadows of the leaves on it in the same clean steps as everything else. No reflection, no bump.
        long_ = n.xyz(sep.outputs[0], n.math("DIVIDE", sep.outputs[1], WATER_STRETCH))
        stroke = n.math("GREATER_THAN", n.noise(long_, 1.1, 2.0), WATER_STROKE_THR)
        flat_col = n.mix(n.math("MULTIPLY", stroke, WATER_STROKES), C(*WATER), C(*WATER_STROKE))
        if REFL > 0 or REFL_DEBUG or WATER_CLOUD > 0 or WATER_SHORE_DEEP > 0 or WATER_STREAKS > 0 or \
                (GRAIN > 0 and GRAIN_STAGE == "material"):
            flat_col = paint_water(n, geo, sep, flat_col)
        if DARK > 0 and DARK_IMG is not None and DARK_WATER > 0:
            flat_col = dark_apply(n, t, flat_col, DARK_WATER, low=True, dark_c=DARK_WATER_COLOUR)
        if SUN_IMG is not None and SUN_PATCH > 0 and SUN_PATCH_WATER > 0:
            # (sixteenth step) a patch of sun on the water: paler and warmer, the reflection fading under it
            patch, _, _ = sun_sample(n, t, geo.outputs["Position"])
            flat_col = n.mix(n.math("MINIMUM", n.math("MULTIPLY", patch, SUN_PATCH * SUN_PATCH_WATER), 1.0), flat_col, C(*SUN_PATCH_WATER_COLOUR))
            if SUN_DEBUG:
                flat_col = n.mix(patch, flat_col, C(1, 0, 0))
        matte = t.nodes.new("ShaderNodeBsdfPrincipled")
        t.links.new(flat_col, matte.inputs["Base Color"])
        t.links.new(flat_col, matte.inputs["Emission Color"])
        matte.inputs["Emission Strength"].default_value = WATER_EMIT
        matte.inputs["Roughness"].default_value = 1.0
        matte.inputs["Specular IOR Level"].default_value = 0.0
        # flatten() reads the light from what is on the output: the matte; then the old water goes back in as
        # the FLAT-0 end of its mix
        out_node = next(nd for nd in t.nodes if nd.type == "OUTPUT_MATERIAL")
        t.links.new(matte.outputs[0], out_node.inputs["Surface"])
        flatten(m, flat_col, levels=2, warm=0.0, form=False,
                out=(lerp(WATER_LIGHT[0], FORM_WATER_SHADE, FORM), WATER_LIGHT[1]) if FORM > 0 else WATER_LIGHT)
        both = out_node.inputs["Surface"].links[0].from_node
        t.links.new(bsdf.outputs[0], both.inputs[1])
    return m


def ground_material():
    """The bank. At FLAT 0: the fourth version's vertex colours. Flat: blocks of wet mud, ochre earth and two
    mosses, by distance from the shore line (the UV's u) pushed about by noise, so each edge is ragged and the
    blocks bite into one another; here and there the moss runs over the mud to the water."""
    m, bsdf, n = base_material("ground", 0.24)
    t = m.node_tree
    colour = n.vcol("Col")
    if FLAT > 0:
        uvn = t.nodes.new("ShaderNodeUVMap")
        uvn.uv_map = "UVMap"
        sep = t.nodes.new("ShaderNodeSeparateXYZ")
        t.links.new(uvn.outputs["UV"], sep.inputs[0])
        d = sep.outputs[0]
        pos = t.nodes.new("ShaderNodeNewGeometry").outputs["Position"]

        def centred(scale, detail=2.0):                       # noise, -1..1 (roughly)
            return n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, scale, detail), 0.5), 2.0)

        key = n.math("ADD", d, n.math("MULTIPLY", centred(BANK_BLOCK, 3.0), BANK_FRAY))
        key = n.math("ADD", key, n.math("MULTIPLY", centred(BANK_BLOCK * 3.3, 2.0), BANK_FRAY * 0.35))
        tongue = n.math("GREATER_THAN", n.noise(pos, BANK_BLOCK * 0.7, 2.0), BANK_TONGUE)
        wet = n.math("LESS_THAN", key, BANK_MUD_W)
        mud = n.math("MULTIPLY", wet, n.math("SUBTRACT", 1.0, tongue))
        earth = n.math("MULTIPLY", n.math("LESS_THAN", key, BANK_EARTH_W), n.math("SUBTRACT", 1.0, n.math("MULTIPLY", wet, tongue)))
        bare = n.math("GREATER_THAN", n.noise(pos, BANK_MOSS_SCALE * 1.7, 2.0), BANK_EARTH_PATCH)
        moss_b = n.math("GREATER_THAN", n.noise(pos, BANK_MOSS_SCALE, 2.0), 0.5)
        blocks = n.mix(moss_b, C(*BANK_MOSS_A), C(*BANK_MOSS_B))
        blocks = n.mix(n.math("MAXIMUM", earth, bare), blocks, C(*BANK_EARTH))
        blocks = n.mix(mud, blocks, C(*BANK_MUD))
        colour = n.mix(FLAT, colour, blocks)
        if DARK > 0 and DARK_IMG is not None and DARK_GROUND > 0:
            colour = dark_apply(n, t, colour, DARK_GROUND)
        if SUN_IMG is not None and SUN_PATCH > 0 and SUN_PATCH_BANK > 0:
            # (sixteenth step) a patch of sun on the bank: the earth brighter and yellower
            patch, _, _ = sun_sample(n, t, pos)
            colour = n.mix(n.math("MINIMUM", n.math("MULTIPLY", patch, SUN_PATCH * SUN_PATCH_BANK), 1.0), colour, C(*SUN_PATCH_BANK_COLOUR))
            if SUN_DEBUG:
                colour = n.mix(patch, colour, C(1, 0, 0))
    t.links.new(colour, bsdf.inputs["Base Color"])
    t.links.new(colour, bsdf.inputs["Emission Color"])
    flatten(m, colour, lit_hue=0.0 if DARK > 0 else None)   # (in the darks the warm lit hue turned the earth olive-grey)
    return m


def glow_material(name, colour, strength, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    bsdf = next(nd for nd in t.nodes if nd.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = colour
    bsdf.inputs["Emission Color"].default_value = colour
    bsdf.inputs["Emission Strength"].default_value = strength
    bsdf.inputs["Alpha"].default_value = alpha
    bsdf.inputs["Specular IOR Level"].default_value = 0.0
    m.use_backface_culling = False
    if alpha < 1.0:
        try:
            m.surface_render_method = "BLENDED"
        except Exception:
            pass
    return m


# ---------------------------------------------------------------- the scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

pads, low, mid_, tall, far, old_leaves = Batch("pads"), Batch("leaves_low"), Batch("leaves_mid"), Batch("leaves_tall"), Batch("leaves_far"), Batch("leaves_old")
near_ = Batch("leaves_near")
stones = Batch("stones")
stems, flowers, balls, details = Batch("stems"), Batch("flowers"), Batch("balls"), Batch("details")
float_bits, rings, fish, strokes, shafts, lights = Batch("on_the_water"), Batch("water_rings"), Batch("fish"), Batch("strokes"), Batch("light_shafts"), Batch("lights")
# what the fifth version leaves out is still built (so every random number is drawn as before), into this, and thrown away
discard = Batch("discard")
BOAT_Y = 1.5                                            # where the boat sits (the props below use the same)


def pad_kept(px, py):
    """Half the pads go, by a separate random sequence; none in the open water round the boat."""
    behind, ahead, half = PAD_CLEAR
    if BOAT_Y - behind < py < BOAT_Y + ahead and abs(px - centre_x(py)) < half:
        return False
    return aux.random() < PAD_KEEP


Y0, Y1 = -16.0, 125.0
y = Y0
while y < Y1:
    y += R(0.45, 0.8)
    cx = centre_x(y)
    for side in (-1, 1):
        edge = cx + side * shore(y, side)                 # where the land begins on this side
        # Everything stands closer in than it did (Roma, 2026-11-12: "应该更紧凑"): the layers begin at the
        # water and are packed within twenty metres of it, where they were spread over thirty-five.
        # ---- pads on the water, out from the shore; duckweed between them
        if rnd.random() < 0.85:
            px, py = edge - side * R(-0.3, 2.6), y + R(-0.4, 0.4)
            if layout_z(px, py) < -0.05:
                leaf(pads if pad_kept(px, py) else discard, (px, py, 0.02 + R(0, 0.012)), R(0.35, 1.0) if rnd.random() < 0.8 else R(1.1, 1.8), rnd.choice(PAD), heading=R(0, 6.28), cup=0.0, wave=0.0, notch=True)
        if rnd.random() < 0.3:
            duckweed(edge - side * R(0.2, 2.2), y, R(0.4, 1.2), rnd.randint(25, 90))
        # ---- the shore itself: flat stones, reeds standing in the shallows, grass and ferns on the mud
        if rnd.random() < 0.07:
            stone(edge + side * R(-0.5, 0.7), y, R(0.45, 1.3))
        if rnd.random() < 0.3:
            reeds(edge + side * R(-0.9, 0.6), y, rnd.randint(5, 14), R(0.8, 2.2))
        for _ in range(2):
            if rnd.random() < 0.75:
                tuft(edge + side * R(0.5, 7.0), y + R(-0.3, 0.3), rnd.randint(6, 14), R(0.2, 0.7))
        if rnd.random() < 0.09:
            fern(edge + side * R(0.6, 4.0), y, R(0.6, 1.5))
        # ---- the darks in front (the light reference: what stands nearest, between the eye and the light, is
        # the deepest thing in the picture: dark leaves and dark buds, with the glow behind them)
        if rnd.random() < 0.24:
            standing_leaf(near_, edge + side * R(-0.8, 1.0), y, R(1.3, 2.9), R(1.0, 2.0), NEAR, tilt=0.5)
        if rnd.random() < 0.04:
            flower(edge + side * R(-0.5, 0.8), y, R(1.2, 2.6), R(0.5, 0.75), PETAL[3], bud=True)
        # ---- low leaves, a metre or so up: the deep blue-green skirt
        if rnd.random() < 0.65:
            standing_leaf(low, edge + side * R(-0.6, 3.0), y, R(0.5, 1.7), R(0.7, 1.5), LOW, tilt=0.45, old=0.05)
        # ---- the middle
        if rnd.random() < 0.7:
            standing_leaf(mid_, edge + side * R(1.0, 6.0), y, R(2.0, 4.4), R(1.4, 2.6), MID, tilt=0.75, old=0.06)
        # ---- tall leaves, the light through them
        if rnd.random() < 0.6:
            standing_leaf(tall, edge + side * R(3.5, 10.0), y, R(4.6, 8.2), R(2.2, 3.8), TALL, tilt=0.95)
        # ---- the far wall: nearly upright, face on, big overlapping discs that shut out the sky
        for _ in range(2):
            standing_leaf(far, edge + side * R(9.0, 22.0), y, R(3.0, 15.0), R(3.0, 5.5), FAR, tilt=1.25, stem_w=0.09, face=LEAF_FAR_FACE)
        # (the upright strokes that stood behind the far wall are gone: from the boat they read as blocks of a
        # town on the skyline)
        # ---- flowers: by the water, where the boat passes them; in twos and threes, a bud beside an open one.
        # Large: an open lotus is as wide as he is tall (LULU-river.jpg).
        if rnd.random() < 0.11:
            fx = edge + side * R(-0.6, 3.5)
            tone = rnd.choice(PETAL[:3])
            for k in range(rnd.randint(1, 3)):
                flower(fx + R(-1.0, 1.0), y + R(-1.0, 1.0), R(1.3, 4.2), R(0.55, 1.0) * (1.0 if k == 0 else 0.7), tone, bud=k > 0 and rnd.random() < 0.6)
        # ---- seed heads
        if rnd.random() < 0.05:
            px, py, ph_ = edge + side * R(-0.3, 4.0), y + R(-0.5, 0.5), R(1.0, 3.2)
            # (the seed head about to be recorded is number len(SEED_HEADS): SEED_SKIP drops its stem with it)
            skip_seed = SEED_ASSET and len(SEED_HEADS) in SEED_SKIP
            pts = stem(discard if skip_seed else stems, (px, py, ground_z(px, py) - 0.3), (px + R(-0.3, 0.3), py + R(-0.3, 0.3), ph_), STEM[1], width=0.03)
            seed_head(pts[-1], R(0.13, 0.22))
        # ---- balls
        if rnd.random() < 0.05:
            big = rnd.random() < 0.4
            ball((edge + side * (R(2, 10) if big else R(-2, 5)), y, R(1.6, 9.5)), R(0.9, 2.0) if big else R(0.22, 0.6), rnd.choice(BALL))
    # ---- fish, in the open water: each school its own way
    if rnd.random() < 0.3:
        tone = rnd.choice([C(0.16, 0.40, 0.50), C(0.16, 0.40, 0.50), C(0.94, 0.52, 0.40), C(0.90, 0.96, 0.92)])
        fish_school(cx + R(-HALF, HALF) * 0.5, y, rnd.randint(8, 26), R(0, 6.28), tone)
    # ---- the roof: great leaves lean out over the stream from either side and close it in overhead
    # (one every five metres or so; it was one every twenty, and the stream lay open to the sky)
    if rnd.random() < 0.13 and y > 2:
        side = rnd.choice((-1, 1))
        fx = cx + side * (shore(y, side) + R(0.3, 2.0))
        foot = Vector((fx, y, ground_z(fx, y) - 0.3))
        top = Vector((cx + side * R(0.2, 2.4), y + R(-1, 1), R(4.4, 7.0)))
        _idx = LEAF_N[0]
        _off, _dt, _dh, _skip, _sc = leaf_place(_idx)
        top = top + _off
        STEM_OWNER[0] = _idx
        leaf(discard if _skip else mid_, top, R(2.4, 3.6) * _sc, rnd.choice(LOW + MID), tilt=R(0.1, 0.4) + _dt, heading=-1.57 + R(-0.5, 0.5) + _dh, fold=R(0.2, 0.5), placed=True)
        stem(discard if _skip else stems, foot, top, rnd.choice(STEM[:4]), width=0.11)
        STEM_OWNER[0] = -1
    # ---- shafts of light across the stream, and points of light in the air
    if rnd.random() < 0.05 and y > 8:
        sx, w = cx + R(-5, 5), R(0.6, 1.6)
        # soft at both edges and fading out towards the water (the vertex colour is how much of it there is):
        # as plain quads they were hard-edged panes of glass standing in the stream, run light3
        cols_ = [(-1.0, 0.0), (-0.35, 1.0), (0.35, 1.0), (1.0, 0.0)]
        for k in range(3):
            (a0, s0), (a1, s1) = cols_[k], cols_[k + 1]
            vs = [shafts.bm.verts.new(p) for p in ((sx + a0 * w, y, 0.02), (sx + a1 * w, y, 0.02), (sx + a1 * w * 2 + 5, y - 2, 16), (sx + a0 * w * 2 + 5, y - 2, 16))]
            shafts.face(vs, [C(0, 0, 0), C(0, 0, 0), C(s1, s1, s1), C(s0, s0, s0)])
    for _ in range(3):
        p = Vector((cx + R(-9, 9), y + R(-0.4, 0.4), R(0.3, 5.0)))
        s = R(0.012, 0.03)
        vs = [lights.bm.verts.new(p + Vector(o) * s) for o in ((1, 0, 0), (0, 0, 1), (-1, 0, 0), (0, 0, -1))]
        lights.face(vs, [WHITE] * 4)
        vs = [lights.bm.verts.new(p + Vector(o) * s) for o in ((0, 1, 0), (0, 0, 1), (0, -1, 0), (0, 0, -1))]
        lights.face(vs, [WHITE] * 4)

if LIGHT_ROOF > 0:
    # (eighteenth step, sky version 1) extra high leaves over the stream, nearly level (seen from below: lit through), from
    # their own random sequence: R is pointed at it while they are built, then back (rnd and aux are never touched)
    _roof = random.Random(LIGHT_ROOF_SEED)
    _R_main = R
    R = _roof.uniform
    for _ in range(LIGHT_ROOF):
        _y = _roof.uniform(*LIGHT_ROOF_Y)
        _s = _roof.choice((-1, 1))
        _top = Vector((centre_x(_y) + _s * _roof.uniform(-0.5, 3.0), _y + _roof.uniform(-1, 1), _roof.uniform(*LIGHT_ROOF_Z)))
        leaf(tall, _top, _roof.uniform(*LIGHT_ROOF_R), _roof.choice(TALL), tilt=_roof.uniform(0.05, 0.35),
             heading=_roof.uniform(0, 6.28), cup=_roof.uniform(0.06, 0.14), wave=0.04)
        _fx = centre_x(_y) + _s * (shore(_y, _s) + _roof.uniform(0.3, 2.5))
        stem(stems, (_fx, _y, ground_z(_fx, _y) - 0.3), _top + Vector((0, 0, -0.05)), _roof.choice(STEM[:4]), width=0.12)
    R = _R_main
    print(f"[scene_layers] light: {LIGHT_ROOF} roof leaves")

N_SCENE_FLOWERS, N_SCENE_BUDS = len(FLOWER_HEADS), len(BUD_HEADS)


def hero_stem(foot, top, colour, width):
    """A stem like stem() (one long bow and a smaller one against it), but its bows come from where it stands, not
    from the random sequence: a hand-placed flower must not move anything else."""
    foot, top = Vector(foot), Vector(top)
    L = (top - foot).length
    a1, a2 = foot.x * 1.7 + foot.y * 0.9, foot.x * 0.6 - foot.y * 1.3
    bow = Vector((math.cos(a1), math.sin(a1), 0)) * L * 0.07
    bow2 = Vector((math.cos(a2), math.sin(a2), 0)) * L * 0.03
    n = 12
    pts = [foot.lerp(top, k / n) + bow * math.sin(k / n * math.pi) + bow2 * math.sin(k / n * math.tau) for k in range(n + 1)]
    cols = [mix(mix(colour, BLACK, 0.45), mix(colour, C(1, 1, 0.7), 0.15), min(1.0, k / n * 1.4)) for k in range(n + 1)]
    tube(stems, pts, cols, width, flat=FLAT_TONE_OF.get(colour))
    note_stem_foot(pts, width)


def place_hero(x, y, h, size, azimuth, lean, turn):
    """Where a hand-placed head stands and which way it faces; its stem from the water (or the bank) below,
    set back against the lean so the stem and head lean together."""
    az, ln = math.radians(azimuth), math.radians(lean)
    up = Vector((math.sin(ln) * math.cos(az), math.sin(ln) * math.sin(az), math.cos(ln)))
    top = Vector((x, y, h))
    back = Vector((up.x, up.y, 0)) * h * 0.6
    foot = Vector((x - back.x, y - back.y, 0))
    foot.z = min(ground_z(foot.x, foot.y), 0.0) - 0.3
    return top, up, foot, math.radians(turn)


if FLOWER_ASSET:
    for (x, y, h, w, az, ln, tn) in HERO_FLOWERS:
        top, up, foot, turn = place_hero(x, y, h, w, az, ln, tn)
        hero_stem(foot, top, STEM[1], 0.035 + w * 0.012)
        FLOWER_HEADS.append((top, up, turn, w / FLOWER_SCALE))       # (size_of multiplies by FLOWER_SCALE again)
if BUD_ASSET:
    for (x, y, h, tall_, az, ln, tn) in HERO_BUDS:
        top, up, foot, turn = place_hero(x, y, h, tall_, az, ln, tn)
        hero_stem(foot, top, STEM[1], 0.03 + tall_ * 0.02)
        BUD_HEADS.append((top, up, turn, tall_ / BUD_SCALE))

# each layer lets through as much light as its place in the picture asks: the darks in front almost none, the
# tall leaves at the back most of it
if args.leaf_table:
    import json
    _cams = {
        "boat": ((centre_x(-4.5), -4.5, 2.1), (centre_x(9), 9.0, 1.6)),
        "low": ((centre_x(30), 30.0, 0.9), (centre_x(43), 43.0, 2.2)),
        "side": ((centre_x(40), 40.0, 1.6), (centre_x(46) + 9.0, 47.0, 1.9)),
        "close": ((centre_x(62), 62.0, 1.2), (centre_x(65) - 7.0, 66.0, 1.6)),
    }
    _path = os.path.abspath(f"{args.out}_leaves.json")
    with open(_path, "w") as _f:
        json.dump({"leaves": [[i, list(at), lr, list(nn), bn] for (at, lr, nn, bn), i in zip(LEAVES, LEAF_META)],
                   "stems": [[o, pts, w] for o, pts, w in STEMS_REC],
                   "cams": {k: [list(a), list(b)] for k, (a, b) in _cams.items()}, "fov_y": 44.0, "aspect": 16 / 9}, _f)
    print(f"[scene_layers] leaf table: {len(LEAVES)} leaves, {len(STEMS_REC)} stems, written {_path}")
    # (twenty-second step) every leaf's mesh and every stem tube, for Tools/diag/leaf_fix.py
    import numpy as np
    _nv = np.array([len(m[1]) for m in LEAF_MESH])
    _nf = np.array([len(m[2]) for m in LEAF_MESH])
    _nt = np.array([len(t[1]) for t in TUBES_REC])
    np.savez_compressed(os.path.abspath(f"{args.out}_leafmesh.npz"),
                        idx=np.array([m[0] for m in LEAF_MESH]), nv=_nv, nf=_nf,
                        verts=np.array([v for m in LEAF_MESH for v in m[1]], dtype=np.float32),
                        faces=np.array([f for m in LEAF_MESH for f in m[2]], dtype=np.int32),
                        frame=np.array([(*m[3], m[4], m[5], m[6], m[8], m[9]) for m in LEAF_MESH], dtype=np.float64),
                        batch=np.array([m[7] for m in LEAF_MESH]),
                        tube_owner=np.array([t[0] for t in TUBES_REC]), tube_n=_nt,
                        tube_pts=np.array([p for t in TUBES_REC for p in t[1]], dtype=np.float32),
                        tube_w=np.array([t[2] for t in TUBES_REC]),
                        cams=np.array([(*a_, *b_) for a_, b_ in _cams.values()]), cam_names=np.array(list(_cams)))
    print(f"[scene_layers] leaf meshes: {len(LEAF_MESH)}, tubes {len(TUBES_REC)}, written {args.out}_leafmesh.npz")
    sys.exit(0)
if FLAT > 0 and DARK > 0:
    DARK_IMG = build_dark_map(os.path.abspath(args.out))
if FLAT > 0 and (SUN_PATCH > 0 or SUN_THROUGH > 0 or (LIGHT > 0 and LIGHT_TRANS_SHADOW > 0)):
    SUN_IMG, SUN_IMG_V = build_sun_map(os.path.abspath(args.out))
near_.finish(leaf_material("leaf_near", emit=0.03, through=0.12, vein=0.3, back=C(0.05, 0.20, 0.16), back_amount=0.5, layer="NEAR"))
low.finish(leaf_material("leaf_low", emit=0.04, through=0.22, vein=0.45, layer="LOW"))
pads.finish(leaf_material("leaf_pad", emit=0.06, through=0.45, layer="PAD"))
mid_.finish(leaf_material("leaf_mid", emit=0.05, through=0.5, layer="MID"))
tall.finish(leaf_material("leaf_tall", emit=0.06, through=0.65, layer="TALL"))
# (the light, second pass: almost nothing shines by itself any more. The first two versions gave every leaf a
# third of its colour as its own light, which is why nothing had a lit side and a shaded side.)
far.finish(leaf_material("leaf_far", emit=0.10, back=C(0.60, 0.80, 0.40), back_amount=0.3, vein=0.35, through=0.6, layer="FAR"))
old_leaves.finish(leaf_material("leaf_old", emit=0.06, back=C(0.50, 0.26, 0.12), back_amount=0.4, vein=0.5, through=0.45))
stems.finish(plain_material("stem", emit=0.05, lit_hue=LEAF_LIT_HUE, sunlit="stem"))
flowers.finish(plain_material("flower", emit=0.10, through=0.6, tint=C(1.0, 0.62, 0.66)))
if SHOW_BALLS:
    balls.finish(plain_material("ball", emit=0.06, patches=0.35))
details.finish(plain_material("detail", emit=0.06, through=0.3, sunlit="grass", lit_hue=0.0 if DARK > 0 else None), smooth=False)
float_bits.finish(plain_material("on_the_water", emit=0.12), smooth=False)
rings.finish(glow_material("water_ring", C(0.92, 0.99, 0.97), 0.9), smooth=False)
fish.finish(plain_material("fish", emit=0.3), smooth=False)


_GENERATED = os.path.abspath(os.path.join(REPO, "..", "..", "01_source", "generated", "assets"))
FLOWER_GLB = os.path.join(_GENERATED, "plant_lotus_flower", "plant_lotus_flower_head.glb")
BUD_GLB = os.path.join(_GENERATED, "plant_lotus_bud", "plant_lotus_bud_head.glb")
SEED_GLB = os.path.join(_GENERATED, "plant_lotus_seed_head", "plant_lotus_seed_head_head.glb")
_ASSET_INNER, _ASSET_OUTER, _ASSET_HEART = (1.0, 0.95, 0.82), (0.96, 0.60, 0.48), (0.98, 0.84, 0.36)   # what prep_lotus_flower.py paints


def _mix3(a, b, k):
    return tuple(a[i] + (b[i] - a[i]) * k for i in range(3))


def flower_colour(col, kind, tip):
    """The open flower: the asset's "_COL" says inner, outer or heart (it has no "_KIND")."""
    near = min((_ASSET_INNER, _ASSET_OUTER, _ASSET_HEART), key=lambda k: sum((col[i] - k[i]) ** 2 for i in range(3)))
    if near == _ASSET_HEART:
        return FLOWER_HEART
    if near == _ASSET_OUTER:
        return FLOWER_OUTER
    return _mix3(FLOWER_INNER, FLOWER_OUTER, FLOWER_TIP_OUTER * smooth(0.35, 1.0, tip))


def bud_colour(col, kind, tip):
    """The bud: "_KIND" red = petal (cream at the root to coral at the tip), green = sepal."""
    if kind[1] > 0.5:
        return BUD_SEPAL
    return _mix3(BUD_BODY, BUD_TIP, smooth(BUD_TIP_FROM, BUD_TIP_TO, tip))


def seed_colour(col, kind, tip):
    """The seed head: "_KIND" red = body, green = rim, blue = seed."""
    return SEED_RIM if kind[1] > 0.5 else SEED_SEED if kind[2] > 0.5 else SEED_BODY


HEADS = []                  # every head as placed, for --label-heads: (tag, hero, base, up, scale, asset height, asset width)
ASSET_WIDTH = {"F": 1.0, "B": 0.85, "S": 0.91}      # each asset's width across, in its own units (prep_lotus_*.py logs)


def place_heads(label, glb, records, colour_of, material, size_of, skip=(), tag="F", n_scene=None):
    """A generated head (Tools/blender/river/prep_lotus_*.py) at every record (where, up, turn, size): one mesh,
    one object per record linking it (so a hundred heads cost one mesh in the file). Its colours are made here
    from the LOOK block, by colour_of(asset colour, asset kind, root-to-tip) per corner, written as on screen;
    size_of(record size, asset height) is the scale (the asset is 1 across, its base at the origin).
    Records whose number is in `skip` are not placed (their stems were already left out)."""
    if not records:
        return
    if not os.path.exists(glb):
        print("[scene_layers] missing", glb, "- no", label)
        return
    before = set(bpy.data.objects)
    mats_before = set(bpy.data.materials)
    bpy.ops.import_scene.gltf(filepath=glb)
    imported_mats = [m for m in bpy.data.materials if m not in mats_before]
    new = [o for o in bpy.data.objects if o not in before]
    src = next(o for o in new if o.type == "MESH")
    src.data.transform(src.matrix_world)
    me = src.data
    me.name = os.path.splitext(os.path.basename(glb))[0]
    per_point = {}
    for name in ("_COL", "_TIP", "_KIND"):
        a = me.attributes.get(name)
        vals = [0.0] * (len(me.vertices) * 4)
        if a is not None:
            a.data.foreach_get("color", vals)
            me.attributes.remove(a)
        per_point[name] = vals
    height = max(v.co.z for v in me.vertices)
    out = []
    for lp in me.loops:
        o = lp.vertex_index * 4
        c = colour_of(per_point["_COL"][o:o + 3], per_point["_KIND"][o:o + 3], per_point["_TIP"][o])
        out.extend((c[0], c[1], c[2], 1.0))
    # written as on screen (color_srgb), like FLAT_TONES; "Flat" the same, so the flat look's tone() changes nothing
    for name in ("Col", "Flat"):
        me.color_attributes.new(name, "BYTE_COLOR", "CORNER").data.foreach_set("color_srgb", out)
    me.materials.clear()
    me.materials.append(material)
    for o in new:
        bpy.data.objects.remove(o)
    for m in imported_mats:                                    # the GLB's own material
        bpy.data.materials.remove(m)
    scales = []
    for k, (where, up, turn, size) in enumerate(records):
        if k in skip:
            continue
        ob = bpy.data.objects.new(f"{label}_{k:03d}", me)
        scene.collection.objects.link(ob)
        q = Vector((0, 0, 1)).rotation_difference(up) @ Quaternion((0, 0, 1), turn)
        s = size_of(size, height)
        scales.append(s)
        ob.matrix_world = Matrix.Translation(where) @ q.to_matrix().to_4x4() @ Matrix.Scale(s, 4)
        HEADS.append((f"{tag}{k}", n_scene is not None and k >= n_scene, where.copy(), up.copy(), s, height, ASSET_WIDTH[tag]))
    if scales:
        print(f"[scene_layers] {len(scales)} {label}s ({len(records) - len(scales)} skipped), {len(me.polygons)} triangles each, "
              f"{min(scales):.2f}..{max(scales):.2f} m across, {min(scales) * height:.2f}..{max(scales) * height:.2f} m tall")


if FLOWER_ASSET:
    # (the asset is 1 wide: as wide as the hand-built flower's petals reached)
    place_heads("flower_head", FLOWER_GLB, FLOWER_HEADS, flower_colour,
                plain_material("flower_head", emit=0.10, through=0.6, tint=C(1.0, 0.62, 0.66)), lambda w, h: w * FLOWER_SCALE,
                skip=set(FLOWER_SKIP), tag="F", n_scene=N_SCENE_FLOWERS)
if BUD_ASSET:
    # (as tall as the hand-built bud: its width is mostly the sepals, which the old bud did not have)
    place_heads("bud_head", BUD_GLB, BUD_HEADS, bud_colour,
                plain_material("bud_head", emit=0.10, through=0.6, tint=C(1.0, 0.62, 0.66)), lambda tall, h: tall / h * BUD_SCALE,
                skip=set(BUD_SKIP), tag="B", n_scene=N_SCENE_BUDS)
if SEED_ASSET:
    # (as wide across the top as the hand-built cone; the old seed heads were in the details batch: same material)
    place_heads("seed_head", SEED_GLB, SEED_HEADS, seed_colour,
                plain_material("seed_head", emit=0.06, through=0.3), lambda w, h: w * SEED_SCALE,
                skip=set(SEED_SKIP), tag="S")


def heads_cutting_leaves():
    """Rough: each head as a ball (its middle, half its larger size as the radius), each leaf as a flat disc. A head
    cuts a leaf when the leaf's plane passes through the ball within the disc. Returns {tag: [(depth, leaf batch)]}:
    depth = how far into the ball the plane reaches, as a share of the radius (1 = through the middle)."""
    hits = {}
    for tag, hero, base, up, s, h, w in HEADS:
        c = base + up * (h * s * 0.5)
        rad = 0.5 * s * max(h, w)
        for at, lr, n, bname in LEAVES:
            d = (c - at).dot(n)
            if abs(d) >= rad:
                continue
            inplane = ((c - at) - n * d).length
            if inplane > lr + math.sqrt(max(0.0, rad * rad - d * d)) * 0.7:
                continue
            hits.setdefault(tag, []).append((1.0 - abs(d) / rad, bname, at, lr, d))
    return hits


if args.label_heads:
    import json
    # every leaf disc and head, for placing heads offline (Tools/diag/place_search.py)
    with open(os.path.abspath(f"{args.out}_scene.json"), "w") as f:
        json.dump({"leaves": [[list(at), lr, list(n), bn] for at, lr, n, bn in LEAVES],
                   "heads": [[tag, hero, list(base), list(up), s, h, w] for tag, hero, base, up, s, h, w in HEADS]}, f)
    HEAD_HITS = heads_cutting_leaves()
    print("[heads] heads that cut through a leaf (depth 0..1, the leaf's layer, its navel and radius, and which side of it "
          "the head's middle is: + above its upper face):")
    for tag, lst in sorted(HEAD_HITS.items(), key=lambda kv: -max(x[0] for x in kv[1])):
        print(f"[heads]   {tag}: " + ", ".join(f"{dep:.2f} {bn} @({a.x:.1f},{a.y:.1f},{a.z:.1f}) r{lr:.1f} {'+' if sd > 0 else '-'}"
                                             for dep, bn, a, lr, sd in sorted(lst, key=lambda t: -t[0])[:3]))
strokes.bm.free()
discard.bm.free()
if SHOW_STONES:
    stones.finish(plain_material("stone", emit=0.10, patches=0.25))
else:
    stones.bm.free()
if not SHOW_BALLS:
    balls.bm.free()

# ---- the land: one sheet, low, in steps; mud at the water, earth above it, moss and grass on the flats
ground = Batch("ground")
GX0, GX1, STEP = -48.0, 48.0, 0.5
nx, ny = int((GX1 - GX0) / STEP) + 1, int((Y1 + 30 - (Y0 - 20)) / STEP) + 1
grid = [[None] * nx for _ in range(ny)]
for j in range(ny):
    gy = Y0 - 20 + j * STEP
    for i in range(nx):
        gx = GX0 + i * STEP
        gz = ground_z(gx, gy)
        # (u: metres past the shore line, for the flat look's blocks)
        grid[j][i] = (ground.bm.verts.new((gx, gy, gz)), ground_colour(gx, gy, gz), gz, (shore_dist(gx, gy), gz))
for j in range(ny - 1):
    for i in range(nx - 1):
        q = [grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]]
        if max(v[2] for v in q) < -0.3:
            continue                                   # under the stream: nothing to see
        ground.face([v[0] for v in q], [v[1] for v in q], [v[3] for v in q])
# (no brush patches on it and a good deal of its own light: it lies in the leaves' shade, and with patches it was
# black and red-brown blotches, runs bank1 and bank2. Its layers are its colours: mud, earth, moss.)
ground.finish(ground_material())
if SHOW_SHAFTS:
    shaft_mat = glow_material("light_shaft", C(1.0, 0.98, 0.82), 1.2, alpha=0.09)
    _vc = shaft_mat.node_tree.nodes.new("ShaderNodeVertexColor")
    _vc.layer_name = "Col"
    _amount = Nodes(shaft_mat.node_tree).math("MULTIPLY", _vc.outputs["Color"], 0.09)
    shaft_mat.node_tree.links.new(_amount, next(nd for nd in shaft_mat.node_tree.nodes if nd.type == "BSDF_PRINCIPLED").inputs["Alpha"])
    shafts.finish(shaft_mat, smooth=True)
else:
    shafts.bm.free()
if SHOW_LIGHTS:
    lights.finish(glow_material("light_point", C(1.0, 0.78, 0.40), 9.0), smooth=False)
else:
    lights.bm.free()

# the water: one sheet under everything (there is no land)
bpy.ops.mesh.primitive_plane_add(size=1, location=(0, (Y0 + Y1) * 0.5, 0))
water = bpy.context.object
water.name = "water"
water.scale = (220, Y1 - Y0 + 160, 1)
water.data.materials.append(water_material())


# ---------------------------------------------------------------- the game's own boat, oars, Lulu and dog
def bring(path, name, height=None):
    """Imports one of the game's models and returns its root, scaled so it is `height` tall if given."""
    full = os.path.join(REPO, path)
    if not os.path.exists(full):
        print("[scene_layers] missing", full)
        return None
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=full)
    new = [o for o in bpy.data.objects if o not in before]
    root = bpy.data.objects.new(name, None)
    scene.collection.objects.link(root)
    for o in new:
        if o.parent is None:
            o.parent = root
    bpy.context.view_layer.update()
    if height:
        zs = [(o.matrix_world @ Vector(c)).z for o in new if o.type == "MESH" for c in o.bound_box]
        if zs and max(zs) - min(zs) > 1e-4:
            s = height / (max(zs) - min(zs))
            root.scale = (s, s, s)
            bpy.context.view_layer.update()
            zs = [(o.matrix_world @ Vector(c)).z for o in new if o.type == "MESH" for c in o.bound_box]
            root["foot"] = min(zs)
    return root


BY = BOAT_Y
BX = centre_x(BY)
turn = math.pi + math.atan2(centre_x(BY + 1) - centre_x(BY - 1), 2.0) * -1.0          # the models' fronts face -Y here
try:
    # the game's generated models carry their colour as vertex colour, which the FBX's own material does not show
    wood = plain_material("game_vertex_colour", emit=0.3, layer="")

    def painted(root):
        for o in root.children_recursive:
            if o.type == "MESH":
                o.data.materials.clear()
                o.data.materials.append(wood)

    boat = bring("Assets/Art/Generated/prop/prop_boat_v1.fbx", "boat")
    if boat:
        boat.location, boat.rotation_euler = (BX, BY, -0.16), (0, 0, turn)
        painted(boat)
    for s in (-1, 1):
        oar = bring("Assets/Art/Generated/prop/prop_oar_v1.fbx", "oar")
        if oar:
            painted(oar)
            oar.location = (BX + s * 0.6, BY - 0.15, 0.17)
            oar.rotation_euler = (0, 0, turn + s * 1.25)
    lulu = bring("Assets/Art/Incoming/char_lulu_v02.fbx", "lulu", height=1.1)
    if lulu:
        lulu.location = (BX, BY - 0.35, -lulu.get("foot", 0.0) - 0.28)          # sitting: sunk to the bench
        lulu.rotation_euler = (0, 0, turn)
    dog = bring("Assets/Art/Incoming/char_dog_v01.fbx", "dog", height=0.42)
    if dog:
        dog.location = (BX + 0.0, BY + 1.1, -dog.get("foot", 0.0) + 0.14)
        dog.rotation_euler = (0, 0, turn)
except Exception as e:                                                             # the picture matters more than the props
    print("[scene_layers] props:", e)


# ---------------------------------------------------------------- goldfish and ripples (thirteenth step)
def vcol_alpha_material(name, alpha=1.0):
    """Flat colour as on screen (the vertex colour, given off, no light), see-through by the vertex alpha x `alpha`."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    for nd in list(t.nodes):
        if nd.type != "OUTPUT_MATERIAL":
            t.nodes.remove(nd)
    out_ = next(nd for nd in t.nodes if nd.type == "OUTPUT_MATERIAL")
    vc = t.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    em = t.nodes.new("ShaderNodeEmission")
    t.links.new(vc.outputs["Color"], em.inputs["Color"])
    see = t.nodes.new("ShaderNodeBsdfTransparent")
    a = t.nodes.new("ShaderNodeMath")
    a.operation = "MULTIPLY"
    a.use_clamp = True
    t.links.new(vc.outputs["Alpha"], a.inputs[0])
    a.inputs[1].default_value = alpha
    mx = t.nodes.new("ShaderNodeMixShader")
    t.links.new(a.outputs[0], mx.inputs[0])
    t.links.new(see.outputs[0], mx.inputs[1])
    t.links.new(em.outputs[0], mx.inputs[2])
    t.links.new(mx.outputs[0], out_.inputs["Surface"])
    m.use_backface_culling = False
    return m


def _pad_over(x, y, margin):
    """True where a kept pad on the water covers (x, y) (within its radius + margin)."""
    for at, lr, nrm, bn in LEAVES:
        if bn == "pads" and (at.x - x) ** 2 + (at.y - y) ** 2 < (lr + margin) ** 2:
            return True
    return False


def _boat_box():
    """(centre, forward, half length, half width) of the boat's hull on the water, from the imported model."""
    fwd = Vector((centre_x(BY + 1) - centre_x(BY - 1), 2.0, 0.0)).normalized()
    side = Vector((fwd.y, -fwd.x, 0.0))
    pts = []
    b = bpy.data.objects.get("boat")
    if b is not None:
        bpy.context.view_layer.update()
        for o in b.children_recursive:
            if o.type == "MESH":
                pts += [o.matrix_world @ Vector(c) for c in o.bound_box]
    if not pts:
        return Vector((BX, BY, 0.0)), fwd, 1.3, 0.55
    c = Vector((BX, BY, 0.0))
    along = [(p - c).dot(fwd) for p in pts]
    across = [(p - c).dot(side) for p in pts]
    mid = c + fwd * (max(along) + min(along)) * 0.5 + side * (max(across) + min(across)) * 0.5
    mid.z = 0.0
    return mid, fwd, (max(along) - min(along)) * 0.5, (max(across) - min(across)) * 0.5


def _in_boat(x, y, margin):
    mid, fwd, hl, hw = BOAT_BOX
    d = Vector((x, y, 0.0)) - mid
    a, s = d.dot(fwd), d.dot(Vector((fwd.y, -fwd.x, 0.0)))
    return (a / (hl + margin)) ** 2 + (s / (hw + margin)) ** 2 < 1.0


def goldfish(batch, c, heading, length, colours, bend, z):
    """One goldfish seen from above, lying on the water at height z: a drop-shaped body, a forked fan tail a little
    shorter than it, two small pectoral fins; a feathered edge (alpha to 0) so it sits a little under the surface.
    colours = (body, second, tail, pattern): pattern 0 = one colour, 1 = second colour from the middle back."""
    body_c, second_c, tail_c, pattern = colours
    d = Vector((math.cos(heading), math.sin(heading), 0.0))
    s = Vector((-d.y, d.x, 0.0))
    lb, lt = length * 0.56, length * 0.44              # body, tail
    w_max = lb * 0.42 * 0.5                            # half width
    fe = GOLDFISH_FEATHER
    n = 10

    def spine(t):                                      # t 0 nose .. 1 root of the tail; the body bends a little
        return c + d * (lb * (0.45 - t)) + s * (bend * lb * (t - 0.15) ** 2)

    def half_w(t):
        return w_max * ((1.0 - t) ** 1.1 + 0.25 * t) * min(1.0, (t + 0.05) / 0.32) ** 0.55

    def col(t, a):
        cc = second_c if (pattern == 1 and t > 0.42) else body_c
        return (cc[0], cc[1], cc[2], a)

    zz = Vector((0, 0, z))
    nose = spine(-0.04) + zz
    left = [spine(i / n) + s * half_w(i / n) + zz for i in range(n + 1)]
    right = [spine(i / n) - s * half_w(i / n) + zz for i in range(n + 1)]
    V = batch.bm.verts.new
    vn = V(nose)
    vl, vr = [V(p) for p in left], [V(p) for p in right]
    batch.face([vn, vl[0], vr[0]], [col(0, 1)] * 3)
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n
        batch.face([vl[i], vl[i + 1], vr[i + 1], vr[i]], [col(t0, 1), col(t1, 1), col(t1, 1), col(t0, 1)])
    # the feathered edge round the body
    out_l = [V(p + s * fe) for p in left]
    out_r = [V(p - s * fe) for p in right]
    vno = V(nose + d * fe)
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n
        batch.face([vl[i], out_l[i], out_l[i + 1], vl[i + 1]], [col(t0, 1), col(t0, 0), col(t1, 0), col(t1, 1)])
        batch.face([vr[i + 1], out_r[i + 1], out_r[i], vr[i]], [col(t1, 1), col(t1, 0), col(t0, 0), col(t0, 1)])
    batch.face([vn, vno, out_l[0], vl[0]], [col(0, 1), col(0, 0), col(0, 0), col(0, 1)])
    batch.face([vr[0], out_r[0], vno, vn], [col(0, 1), col(0, 0), col(0, 0), col(0, 1)])
    # the tail: a fan from the root, forked (two lobes, a notch between), turned on with the bend
    root = spine(1.0) + zz
    tail_dir = (spine(1.0) - spine(0.85)).normalized()
    ts = Vector((-tail_dir.y, tail_dir.x, 0.0))
    ta = GOLDFISH_TAIL_ALPHA
    tc = (tail_c[0], tail_c[1], tail_c[2], ta)
    fan = []
    for ang, ln in ((-34, 0.95), (-20, 1.0), (-8, 0.72), (0, 0.55), (8, 0.72), (20, 1.0), (34, 0.95)):
        a_ = math.radians(ang)
        fan.append(root + (tail_dir * math.cos(a_) + ts * math.sin(a_)) * lt * ln)
    vroot = V(root)
    vf = [V(p) for p in fan]
    vw = [V(root + ts * half_w(1.0)), V(root - ts * half_w(1.0))]
    for i in range(len(vf) - 1):
        batch.face([vroot, vf[i], vf[i + 1]], [tc, tc, tc])
    batch.face([vw[1], vf[0], vroot], [tc, tc, tc])
    batch.face([vroot, vf[-1], vw[0]], [tc, tc, tc])
    # feather on the fan's outer edge
    fo = [V(root + (p - root) * (1.0 + fe / max((p - root).length, 1e-4))) for p in fan]
    t0c = (tail_c[0], tail_c[1], tail_c[2], 0.0)
    for i in range(len(vf) - 1):
        batch.face([vf[i], fo[i], fo[i + 1], vf[i + 1]], [tc, t0c, t0c, tc])
    # pectoral fins: small, swept back
    for sg in (1, -1):
        base = spine(0.3) + s * sg * half_w(0.3) * 0.9 + zz
        tip = base + s * sg * w_max * 0.7 - d * w_max * 0.9
        back = base - d * w_max * 0.7
        fc = (tail_c[0], tail_c[1], tail_c[2], ta * 0.9)
        batch.face([V(base), V(tip), V(back)], [fc, fc, fc])
    return spine(0.0) + zz                              # the nose (for a ripple where it touches the surface)


def ripple(batch, rr, x, y, r0, rings_n, strength=1.0, squash=1.0, angle=0.0, z=0.007, gap_abs=None):
    """Painted ripples: rings_n concentric thin arcs round (x, y), each broken into two or three strokes that swell and
    taper, milky and fainter outwards, each with a narrow darker line just outside it. squash < 1 flattens them along
    `angle` (round a boat). Uses only the random.Random `rr`."""
    ca, sa = math.cos(angle), math.sin(angle)

    def at(rad, a, off=0.0):
        px, py = math.cos(a) * (rad + off), math.sin(a) * (rad + off) * squash
        return Vector((x + px * ca - py * sa, y + px * sa + py * ca, z))

    V = batch.bm.verts.new
    for k in range(rings_n):
        rad = r0 * (1.0 + RIPPLE_GAP * k) if gap_abs is None else r0 + gap_abs * k
        alpha = RIPPLE_ALPHA * strength * (RIPPLE_FADE ** k)
        w = RIPPLE_WIDTH * (1.0 + 0.35 * k) * rr.uniform(0.75, 1.25) * min(1.0, 0.4 + min(r0, 0.5) * 2.0)
        m = rr.choice((2, 3, 3))
        gap = RIPPLE_BREAK / m
        start = rr.uniform(0, math.tau)
        weights = [rr.uniform(0.6, 1.4) for _ in range(m)]
        tot = sum(weights)
        a0 = start
        for wgt in weights:
            span = math.tau * (1.0 - RIPPLE_BREAK) * wgt / tot
            seg = max(6, int(span / math.tau * 48))
            prev = None
            for i in range(seg + 1):
                u = i / seg
                a = a0 + span * u
                ww = w * (math.sin(math.pi * u) ** 0.6)
                cur = (V(at(rad, a, -ww * 0.5)), V(at(rad, a, ww * 0.5)),
                       V(at(rad, a, ww * 0.5 + w * 0.4)), V(at(rad, a, ww * 0.5 + w * 1.4)))
                if prev is not None:
                    cb = (*RIPPLE_COLOUR, alpha)
                    cd = (*RIPPLE_DARK_COLOUR, alpha * RIPPLE_DARK)
                    batch.face([prev[0], cur[0], cur[1], prev[1]], [cb] * 4)
                    if RIPPLE_DARK > 0:
                        batch.face([prev[2], cur[2], cur[3], prev[3]], [cd] * 4)
                prev = cur
            a0 += span + math.tau * gap


def wake_line(batch, rr, start, direction, length, z=0.007):
    """One arm of the boat's V: a faint broken line, widening and fading away from the stern."""
    side = Vector((-direction.y, direction.x, 0.0))
    V = batch.bm.verts.new
    s = 0.0
    while s < length:
        dash = rr.uniform(0.25, 0.7) * length / 5.0
        e = min(length, s + dash)
        prev = None
        steps = 6
        for i in range(steps + 1):
            u = s + (e - s) * i / steps
            f = 1.0 - u / length
            w = 0.02 + 0.045 * (u / length)
            p = start + direction * u + side * rr.uniform(-0.01, 0.01)
            a = WAKE_ALPHA * f * math.sin(math.pi * i / steps) ** 0.5
            cur = (V(Vector((p.x, p.y, z)) - side * w * 0.5), V(Vector((p.x, p.y, z)) + side * w * 0.5), a)
            if prev is not None:
                batch.face([prev[0], cur[0], cur[1], prev[1]],
                           [(*RIPPLE_COLOUR, prev[2]), (*RIPPLE_COLOUR, cur[2]), (*RIPPLE_COLOUR, cur[2]), (*RIPPLE_COLOUR, prev[2])])
            prev = cur
        s = e + rr.uniform(0.1, 0.35) * length / 5.0


def _gold_colour(rr):
    """(body, second, tail, pattern) from GOLDFISH_COLOURS by weight, washed towards the water by GOLDFISH_WASH."""
    tot = sum(e[0] for e in GOLDFISH_COLOURS)
    pick, acc = rr.uniform(0, tot), 0.0
    for wgt, body_, second_, pattern in GOLDFISH_COLOURS:
        acc += wgt
        if pick <= acc:
            break
    wash = lambda c3: tuple(c3[i] + (WATER[i] - c3[i]) * GOLDFISH_WASH for i in range(3))
    tail_ = tuple(body_[i] + (1.0 - body_[i]) * 0.3 for i in range(3))
    return wash(body_), wash(second_), wash(tail_), pattern


GOLD_NOSES = []             # where a goldfish's nose is, per school (for the ripples where one touches the surface)


def place_school(batch, rr, x, y, heading, count, scale=1.0):
    """A loose school: count goldfish about one way, each turned a little, strung out along and across the heading,
    none on top of another, none under a pad or the boat or over the bank."""
    d = Vector((math.cos(heading), math.sin(heading), 0.0))
    s = Vector((-d.y, d.x, 0.0))
    placed, noses = [], []
    tries = 0
    if GOLDFISH_SCHOOLING:
        # (Roma, 2026-11-22: "现在的鱼群，似乎没有群体行为", with a picture of schools under water.) One school = one kind:
        # one colour, one size, every fish along the school's own line, which bends (they are turning together); thick in
        # the middle, thinning to the ends; empty water between schools. More fish in each, fewer strays.
        count = int(round(count * GOLDFISH_SCHOOL_MULT))
        colour = _gold_colour(rr)
        base = rr.uniform(*GOLDFISH_LEN) * scale
        k = math.radians(rr.uniform(-1.0, 1.0) * GOLDFISH_SCHOOL_CURVE)        # how far the line has turned at each end
        L, W = GOLDFISH_SPREAD[0] * GOLDFISH_SCHOOL_LONG, GOLDFISH_SPREAD[1]
        body_bend = (1.0 if k >= 0 else -1.0) * GOLDFISH_BEND * 0.5
        while len(placed) < count and tries < count * 14:
            tries += 1
            u = rr.triangular(-1.0, 1.0, 0.25)                                 # (more of them towards the head of the school)
            v = max(-1.0, min(1.0, rr.gauss(0.0, 0.45))) * (1.0 - 0.6 * abs(u))    # (narrowing to both ends)
            hu = heading + k * u
            du = Vector((math.cos(hu), math.sin(hu), 0.0))
            c = Vector((x, y, 0.0)) + d * (u * L) + s * (0.5 * k * u * u * L) + Vector((-du.y, du.x, 0.0)) * (v * W)
            if shore_dist(c.x, c.y) > -GOLDFISH_FROM_SHORE or _pad_over(c.x, c.y, 0.15) or _in_boat(c.x, c.y, 0.35):
                continue
            ln = base * rr.uniform(0.9, 1.1)
            if any((c - p).length < (ln + l2) * 0.42 for p, l2 in placed):
                continue
            h = hu + math.radians(rr.uniform(-GOLDFISH_SCHOOL_TURN, GOLDFISH_SCHOOL_TURN))
            z = 0.0022 + 0.0002 * (len(placed) % 12)
            noses.append(goldfish(batch, c, h, ln, colour, body_bend + rr.uniform(-0.12, 0.12), z))
            placed.append((c, ln))
        GOLD_NOSES.append([(p, ln) for p, ln in zip(noses, [l2 for _, l2 in placed])])
        return len(placed)
    while len(placed) < count and tries < count * 12:
        tries += 1
        c = Vector((x, y, 0.0)) + d * rr.uniform(-1, 1) * GOLDFISH_SPREAD[0] + s * rr.uniform(-1, 1) * GOLDFISH_SPREAD[1]
        if shore_dist(c.x, c.y) > -GOLDFISH_FROM_SHORE or _pad_over(c.x, c.y, 0.15) or _in_boat(c.x, c.y, 0.35):
            continue
        ln = rr.uniform(*GOLDFISH_LEN) * scale
        if any((c - p).length < (ln + l2) * 0.6 for p, l2 in placed):
            continue
        h = heading + math.radians(rr.uniform(-GOLDFISH_TURN, GOLDFISH_TURN))
        z = 0.0022 + 0.0002 * len(placed)
        noses.append(goldfish(batch, c, h, ln, _gold_colour(rr), rr.uniform(-GOLDFISH_BEND, GOLDFISH_BEND), z))
        placed.append((c, ln))
    GOLD_NOSES.append([(p, ln) for p, ln in zip(noses, [l2 for _, l2 in placed])])
    return len(placed)


BOAT_BOX = _boat_box()
if GOLDFISH:
    gold = Batch("goldfish")
    grr = random.Random(GOLDFISH_SEED)
    n_fish = 0
    for hf in HERO_FISH:
        n_fish += place_school(gold, grr, hf[0], hf[1], math.radians(hf[2]), hf[3], scale=hf[4] if len(hf) > 4 else 1.0)
    # the rest along the whole stream: y drawn freely (so no even spacing), x anywhere in the open water
    for _ in range(GOLDFISH_SCHOOLS):
        sy = grr.uniform(Y0 + 4.0, Y1 - 4.0)
        side_ = 1 if grr.random() < 0.5 else -1
        sx = centre_x(sy) + side_ * grr.uniform(0.0, 1.0) * max(0.3, shore(sy, side_) - GOLDFISH_FROM_SHORE - 0.4)
        n_fish += place_school(gold, grr, sx, sy, grr.uniform(0, math.tau), grr.randint(*GOLDFISH_COUNT))
    gold.finish(vcol_alpha_material("goldfish", GOLDFISH_ALPHA), smooth=False)
    print(f"[scene_layers] goldfish: {n_fish} in {len(GOLD_NOSES)} schools")
if RIPPLES:
    rip = Batch("ripples")
    rrr = random.Random(RIPPLE_SEED)
    n_rip = 0
    for (fx, fy, fw) in STEM_FEET:                         # at the stems' feet (most of them)
        if rrr.random() < RIPPLE_STEM_SHARE and not _pad_over(fx, fy, 0.0):
            ripple(rip, rrr, fx, fy, RIPPLE_STEM_R[0] + RIPPLE_STEM_R[1] * fw, rrr.randint(*RIPPLE_RINGS))
            n_rip += 1
    for noses in GOLD_NOSES:                               # one or two goldfish touching the surface in each school
        for (p, ln) in rrr.sample(noses, min(len(noses), rrr.choice((1, 1, 2)))) if noses and GOLDFISH_TOUCH else []:
            ripple(rip, rrr, p.x, p.y, ln * 0.45, 2, strength=0.8)
            n_rip += 1
    k_open = 0
    while k_open < RIPPLE_OPEN:                            # single rings here and there on the open water
        oy = rrr.uniform(Y0 + 4.0, Y1 - 4.0)
        ox = centre_x(oy) + rrr.uniform(-1, 1) * (HALF - 0.8)
        if _pad_over(ox, oy, 0.2) or _in_boat(ox, oy, 0.5):
            continue
        ripple(rip, rrr, ox, oy, rrr.uniform(0.2, 0.45), rrr.randint(2, 3), strength=0.8)
        k_open += 1
        n_rip += 1
    if RIPPLE_BOAT and bpy.data.objects.get("boat") is not None:
        mid, fwd, hl, hw = BOAT_BOX
        ang = math.atan2(fwd.y, fwd.x)
        # rings hugging the hull (flattened to its shape), and the V from the stern
        ripple(rip, rrr, mid.x, mid.y, hl + 0.1, 2, strength=0.9, squash=(hw + 0.1) / (hl + 0.1), angle=ang, gap_abs=0.2)
        if WAKE:
            stern = mid - fwd * (hl - 0.1)
            for sg in (1, -1):
                a = math.radians(180.0 + sg * WAKE_ANGLE)
                dirn = Vector((fwd.x * math.cos(a) - fwd.y * math.sin(a), fwd.x * math.sin(a) + fwd.y * math.cos(a), 0.0))
                side_v = Vector((-fwd.y, fwd.x, 0.0)) * sg * hw * 0.6
                wake_line(rip, rrr, stern + side_v, dirn, WAKE_LEN)
    if RIPPLE_OARS:
        # where an oar's blade meets the water: its lowest vertices
        for o in bpy.data.objects:
            if o.type != "MESH" or o.parent is None:
                continue
            root = o
            while root.parent is not None:
                root = root.parent
            if not root.name.startswith("oar"):
                continue
            ws = [o.matrix_world @ v.co for v in o.data.vertices]
            if not ws:
                continue
            low_ = sorted(ws, key=lambda p: p.z)[:max(3, len(ws) // 20)]
            cxy = sum((Vector((p.x, p.y, 0)) for p in low_), Vector()) / len(low_)
            ripple(rip, rrr, cxy.x, cxy.y, 0.16, 3, strength=1.0)
            n_rip += 1
    rip.finish(vcol_alpha_material("ripples", 1.0), smooth=False)
    print(f"[scene_layers] ripples: {n_rip} (stem feet recorded: {len(STEM_FEET)})")

# ---------------------------------------------------------------- light and air
# The light (Roma's light reference): the sun stands ahead of the boat and fairly low, so everything is seen
# against it. What it passes through glows (leaves, petals); what faces us is in shade, lit only by the sky,
# cool and deep; shadows of the leaves above lie across the leaves below. The sky is a clear blue with soft
# cloud, and the distance is pale warm light.
world = bpy.data.worlds.new("air")
world.use_nodes = True
wt = world.node_tree
wn = Nodes(wt)
bg = wt.nodes["Background"]
tc = wt.nodes.new("ShaderNodeTexCoord")
sepw = wt.nodes.new("ShaderNodeSeparateXYZ")
wt.links.new(tc.outputs["Generated"], sepw.inputs[0])
up = wn.ramp(sepw.outputs[2], 0.0, 0.7)
sky = wn.mix(up, C(0.92, 0.98, 0.95), C(0.80, 0.93, 0.91))      # (a flat pale blue-green, as in the target; was a clear blue)
cloud = wn.ramp(wn.noise(wn.xyz(sepw.outputs[0], wn.math("MULTIPLY", sepw.outputs[1], 1.0), wn.math("MULTIPLY", sepw.outputs[2], 3.0)), 2.6, 4.0), 0.52, 0.62)
sky = wn.mix(wn.math("MULTIPLY", cloud, 0.2), sky, C(0.98, 0.99, 1.0))
bg.inputs["Strength"].default_value = 0.5           # (0.75 filled the shade in: the leaves in front were a milky grey-green, run light2)
# (seen by the camera the sky is at SKY_SEEN, not at the 0.5 it lights the scene with: at 0.5 the pale blue-green came out a grey)
SKY_SEEN = 1.05
_lp = wt.nodes.new("ShaderNodeLightPath")
_st = wt.nodes.new("ShaderNodeMath")
_st.operation = "MULTIPLY_ADD"
wt.links.new(_lp.outputs["Is Camera Ray"], _st.inputs[0])
_st.inputs[1].default_value = SKY_SEEN - 0.5
_st.inputs[2].default_value = 0.5
SKY_PASS = None             # the world's switch between the picture's sky (0) and the reflection render's (1)
if SKY_CAM is None:
    wt.links.new(sky, bg.inputs["Color"])
    wt.links.new(_st.outputs[0], bg.inputs["Strength"])
else:
    # The sky the camera sees is its own colour (SKY_CAM), given off at strength 1 so the colour is what is on screen;
    # the sky that lights the scene is the old pale one at 0.5, unchanged; the mirrored camera of the reflection render
    # sees the old pale sky at SKY_SEEN (REFL_SKY), so the open water stays milky.
    def _sky_of(pair):
        g_ = wn.mix(up, C(*pair[0]), C(*pair[1]))
        if pair is SKY_CAM:
            # soft, large, slightly lighter masses in it, like leaves far off in the dark (the same slow cloud noise)
            if SKY_MOTTLE <= 0:
                return g_
            blot = wn.ramp(wn.noise(tc.outputs["Generated"], SKY_MOTTLE_SCALE, 2.0), 0.46, 0.64)
            return wn.mix(wn.math("MULTIPLY", blot, SKY_MOTTLE), g_, C(*SKY_MOTTLE_COLOUR))
        return wn.mix(wn.math("MULTIPLY", cloud, 0.2), g_, C(0.98, 0.99, 1.0))
    _vpass = wt.nodes.new("ShaderNodeValue")
    _vpass.outputs[0].default_value = 0.0
    SKY_PASS = _vpass
    seen = wn.mix(_vpass.outputs[0], _sky_of(SKY_CAM), _sky_of(REFL_SKY))
    seen_k = wn.math("ADD", 1.0, wn.math("MULTIPLY", _vpass.outputs[0], SKY_SEEN - 1.0))
    wt.links.new(wn.mix(_lp.outputs["Is Camera Ray"], sky, seen), bg.inputs["Color"])
    _str = wt.nodes.new("ShaderNodeMix")              # strength: 0.5 for light, seen_k for the camera
    _str.data_type = "FLOAT"
    wt.links.new(_lp.outputs["Is Camera Ray"], _str.inputs[0])
    _str.inputs[2].default_value = 0.5
    wt.links.new(seen_k, _str.inputs[3])
    wt.links.new(_str.outputs[0], bg.inputs["Strength"])
scene.world = world
world.mist_settings.start = 10.0
world.mist_settings.depth = 90.0
world.mist_settings.falloff = "QUADRATIC"

sun = bpy.data.lights.new("sun", "SUN")
sun.energy = 6.5
sun.color = (1.0, 0.93, 0.74)
sun.angle = math.radians(lerp(1.5, FORM_SUN_ANGLE, FORM) if FORM > 0 else 1.5)
so = bpy.data.objects.new("sun", sun)
scene.collection.objects.link(so)
so.rotation_euler = SUN_EULER       # ahead of the boat, a little to the right, 28 degrees up
if SHADE > 0 and SHADE_SOURCE == "sun":
    # (fourteenth step) the leaves get a sun of their own, as the main one but SHADE_ANGLE wide (soft shadows), which lights
    # only them; the main sun no longer lights them (it still casts their shadows on everything else). The leaves' colour
    # does not depend on light (LEAF_LIT_HUE 0, one step of light), only SHADE's reading does.
    _leaf_obs = [bpy.data.objects[nm] for nm in ("leaves_near", "leaves_low", "pads", "leaves_mid", "leaves_tall", "leaves_far")
                 if nm in bpy.data.objects]
    _only = bpy.data.collections.new("leaf_sun_receivers")
    _not = bpy.data.collections.new("main_sun_receivers")
    for _ob in _leaf_obs:
        _only.objects.link(_ob)
        _not.objects.link(_ob)
    for _co in _not.collection_objects:
        _co.light_linking.link_state = "EXCLUDE"
    so.light_linking.receiver_collection = _not
    _ls = bpy.data.lights.new("leaf_sun", "SUN")
    _ls.energy, _ls.color, _ls.angle = sun.energy, sun.color, math.radians(SHADE_ANGLE)
    _lso = bpy.data.objects.new("leaf_sun", _ls)
    scene.collection.objects.link(_lso)
    _lso.rotation_euler = SUN_EULER
    _lso.light_linking.receiver_collection = _only
    print(f"[scene_layers] shade: a {SHADE_ANGLE} degree sun for {len(_leaf_obs)} leaf objects")

cam = bpy.data.cameras.new("boat_cam")
cam.sensor_fit = "VERTICAL"
cam.angle_y = math.radians(44)
cam.clip_end = 400
co = bpy.data.objects.new("boat_cam", cam)
scene.collection.objects.link(co)
scene.camera = co
for _tc in WATER_CAM_COORDS:
    _tc.object = co


def look(pos, target):
    co.location = pos
    co.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()


# ---------------------------------------------------------------- render
r = scene.render
r.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in type(r).bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
r.resolution_x, r.resolution_y, r.resolution_percentage = args.size, args.size * 9 // 16, 100
r.image_settings.file_format = "PNG"
scene.eevee.taa_render_samples = 64
scene.eevee.use_shadows = True
scene.eevee.use_raytracing = True
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "None"
bpy.context.view_layer.use_pass_mist = True

g = bpy.data.node_groups.new("gouache_post", "CompositorNodeTree")
g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
rl = g.nodes.new("CompositorNodeRLayers")
rl.scene = scene
# the air: with distance everything goes to one pale blue-green
air = g.nodes.new("ShaderNodeMix")
air.data_type = "RGBA"
air.inputs[7].default_value = C(*AIR_COLOUR)               # (LOOK block; was a pale warm yellow (0.88, 0.95, 0.70))
scale = g.nodes.new("ShaderNodeMath")
scale.operation = "MULTIPLY"
scale.inputs[1].default_value = lerp(0.80, AIR, FLAT)
# (not the sky: the air's colour laid over it turned the blue sky yellow-green, run light1)
bpy.context.view_layer.use_pass_z = True
near = g.nodes.new("ShaderNodeMath")
near.operation = "LESS_THAN"
near.inputs[1].default_value = 380.0
g.links.new(rl.outputs["Depth"], near.inputs[0])
solid = g.nodes.new("ShaderNodeMath")
solid.operation = "MULTIPLY"
g.links.new(rl.outputs["Mist"], solid.inputs[0])
g.links.new(near.outputs[0], solid.inputs[1])
g.links.new(solid.outputs[0], scale.inputs[0])
g.links.new(scale.outputs[0], air.inputs[0])
g.links.new(rl.outputs["Image"], air.inputs[6])
last = air.outputs[2]
if FLAT > 0 and (LIGHT_DEPTH > 0 or LIGHT_BLUR > 0):
    # (eighteenth step) the dark, cool, blurred depth: by the Z pass, metres from the camera; before the Kuwahara and the dry
    # brush (whose teeth already fade with distance, BRUSH_FAR)
    def _ramp01(value, a, b):
        m_ = g.nodes.new("ShaderNodeMath")
        m_.operation = "MULTIPLY_ADD"
        m_.use_clamp = True
        g.links.new(value, m_.inputs[0])
        m_.inputs[1].default_value = 1.0 / (b - a)
        m_.inputs[2].default_value = -a / (b - a)
        return m_.outputs[0]
    if LIGHT_DEPTH > 0:
        fd = g.nodes.new("ShaderNodeMath")
        fd.operation = "MULTIPLY"
        g.links.new(_ramp01(rl.outputs["Depth"], *LIGHT_DEPTH_RANGE), fd.inputs[0])
        g.links.new(near.outputs[0], fd.inputs[1])
        fk = g.nodes.new("ShaderNodeMath")
        fk.operation = "MULTIPLY"
        g.links.new(fd.outputs[0], fk.inputs[0])
        fk.inputs[1].default_value = min(1.0, LIGHT_DEPTH)
        dm = g.nodes.new("ShaderNodeMix")
        dm.data_type = "RGBA"
        g.links.new(fk.outputs[0], dm.inputs[0])
        g.links.new(last, dm.inputs[6])
        dm.inputs[7].default_value = C(*LIGHT_DEPTH_COLOUR)
        last = dm.outputs[2]
    if LIGHT_BLUR > 0:
        _r = LIGHT_BLUR * args.size / 1920.0
        bl_ = g.nodes.new("CompositorNodeBlur")
        g.links.new(last, bl_.inputs["Image"])
        bl_.inputs["Size"].default_value = (_r, _r)
        bm_ = g.nodes.new("ShaderNodeMix")
        bm_.data_type = "RGBA"
        g.links.new(_ramp01(rl.outputs["Depth"], *LIGHT_BLUR_RANGE), bm_.inputs[0])
        g.links.new(last, bm_.inputs[6])
        g.links.new(bl_.outputs[0], bm_.inputs[7])
        last = bm_.outputs[2]
    print(f"[scene_layers] light: depth {LIGHT_DEPTH}, blur {LIGHT_BLUR} px")
if args.brush > 0:
    # a small brush: enough to lay the colour flat, not enough to wipe the veins out (the first version used 5
    # at 1600 pixels and nothing finer than a leaf was left)
    kw = g.nodes.new("CompositorNodeKuwahara")
    kw.inputs["Type"].default_value = "Anisotropic"
    kw.inputs["Size"].default_value = args.brush
    kw.inputs["Uniformity"].default_value = 3
    kw.inputs["Sharpness"].default_value = 0.6
    kw.inputs["Eccentricity"].default_value = 1.0
    g.links.new(last, kw.inputs["Image"])
    last = kw.outputs["Image"]


def brush_edges(g, image):
    """The dry brush at the edges (LOOK block, BRUSH_*): returns the picture pushed by a slow wobble everywhere and by
    bristle teeth at strong edges. Builds nothing when BRUSH is 0."""
    k = args.size / 1920.0                       # pixels of this picture per pixel of a 1920-wide one

    def node(kind, **inputs):
        n = g.nodes.new(kind)
        for key, v in inputs.items():
            if isinstance(v, bpy.types.NodeSocket):
                g.links.new(v, n.inputs[key] if not isinstance(key, int) else n.inputs[key])
            else:
                n.inputs[key].default_value = v
        return n

    def math(op, a, b=None, clamp=False):
        n = g.nodes.new("ShaderNodeMath")
        n.operation = op
        n.use_clamp = clamp
        for i, v in enumerate((a, b)):
            if v is None:
                continue
            if isinstance(v, bpy.types.NodeSocket):
                g.links.new(v, n.inputs[i])
            else:
                n.inputs[i].default_value = v
        return n.outputs[0]

    def vmath(op, a, b=None, scale=None):
        n = g.nodes.new("ShaderNodeVectorMath")
        n.operation = op
        for i, v in enumerate((a, b)):
            if v is None:
                continue
            if isinstance(v, bpy.types.NodeSocket):
                g.links.new(v, n.inputs[i])
            else:
                n.inputs[i].default_value = v
        if scale is not None:
            if isinstance(scale, bpy.types.NodeSocket):
                g.links.new(scale, n.inputs["Scale"])
            else:
                n.inputs["Scale"].default_value = scale
        return n.outputs["Value" if op in ("LENGTH", "DOT_PRODUCT", "DISTANCE") else "Vector"]

    def smooth(x, lo, hi):
        n = g.nodes.new("ShaderNodeMapRange")
        n.interpolation_type = "SMOOTHSTEP"
        g.links.new(x, n.inputs["Value"])
        n.inputs["From Min"].default_value, n.inputs["From Max"].default_value = lo, hi
        return n.outputs["Result"]

    def noise(vec, size_px, detail=0.0, rough=0.5, w=0.0, out="Factor"):
        """noise on reference-pixel coordinates, one feature about size_px across; Factor 0..1 around 0.5"""
        n = g.nodes.new("ShaderNodeTexNoise")
        n.noise_dimensions = "4D"
        n.inputs["Scale"].default_value = 1.0 / max(size_px, 1e-3)
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        n.inputs["W"].default_value = w
        g.links.new(vec, n.inputs["Vector"])
        return n.outputs[out]

    # where every pixel is, in pixels of a 1920-wide picture (so the noise is the same size at any --size)
    ic = node("CompositorNodeImageCoordinates", Image=image)
    ref = vmath("SCALE", ic.outputs["Pixel"], scale=1.0 / k)

    # 1. the wobble: a slow 2D push, everywhere
    wob = noise(ref, BRUSH_WOBBLE_SIZE, detail=1.0, w=3.1, out="Color")
    wob = vmath("SCALE", vmath("SUBTRACT", wob, (0.5, 0.5, 0.5)), scale=4.0 * BRUSH_WOBBLE * BRUSH * k)  # ~ +-1 x BRUSH_WOBBLE px

    # 2. the teeth. Edges are found on the colour (not only the brightness: moss against ochre earth is a colour
    # edge of nearly one brightness), blurred, as the structure tensor of its gradient over +-1 reference pixel
    def tensor(col):
        """(Jxx, Jyy, Jxy) of the blurred colour: sums over R, G, B of gx*gx, gy*gy, gx*gy"""
        bl = node("CompositorNodeBlur", Image=col, Size=(BRUSH_EDGE_BLUR * k, BRUSH_EDGE_BLUR * k)).outputs[0]
        gx = vmath("SUBTRACT", node("CompositorNodeTranslate", Image=bl, X=-k, Y=0.0).outputs[0],
                   node("CompositorNodeTranslate", Image=bl, X=k, Y=0.0).outputs[0])
        gy = vmath("SUBTRACT", node("CompositorNodeTranslate", Image=bl, X=0.0, Y=-k).outputs[0],
                   node("CompositorNodeTranslate", Image=bl, X=0.0, Y=k).outputs[0])
        return vmath("DOT_PRODUCT", gx, gx), vmath("DOT_PRODUCT", gy, gy), vmath("DOT_PRODUCT", gx, gy)
    jxx, jyy, jxy = tensor(image)                # the direction of the teeth comes from the picture as it is
    found = (jxx, jyy)
    if BRUSH_THIN > 0.0:
        # which edges get teeth is decided without the thin lines: per channel, an opening (min then max) wipes pale
        # lines narrower than 2 x BRUSH_THIN (veins), a closing (max then min) dark ones (stems, reeds)
        r = max(1, round(BRUSH_THIN * k))
        sep = node("CompositorNodeSeparateColor", Image=image)
        cc = g.nodes.new("CompositorNodeCombineColor")
        for ch in ("Red", "Green", "Blue"):
            c = sep.outputs[ch]
            for s in (-r, r, r, -r):
                c = node("CompositorNodeDilateErode", Mask=c, Size=s).outputs[0]
            g.links.new(c, cc.inputs[ch])
        found = tensor(cc.outputs[0])[:2]
    # a step of colour (distance in linear RGB) c, blurred, gives a gradient of about 2c / BRUSH_EDGE_BLUR here: so
    # this is about the step
    step = math("MULTIPLY", math("SQRT", math("ADD", found[0], found[1])), 0.5 * BRUSH_EDGE_BLUR)
    mask = smooth(step, 0.5 * BRUSH_EDGE, BRUSH_EDGE)
    # stretches of edge with teeth and without
    if BRUSH_PATCH < 1.0:
        patch = smooth(noise(ref, BRUSH_PATCH_SIZE, detail=1.0, w=7.7), 0.62 - 0.24 * BRUSH_PATCH, 0.70 - 0.24 * BRUSH_PATCH)
        mask = math("MULTIPLY", mask, patch)
    # direction of the teeth: across the edge (the gradient, made unit), or the hand's one direction, or between
    hand = node("ShaderNodeCombineXYZ", X=math_cos(BRUSH_ANGLE), Y=math_sin(BRUSH_ANGLE)).outputs[0]
    # the tensor's main direction: half the angle of (Jxx - Jyy, 2 Jxy); an axis, not an arrow, so it is turned to
    # the hand's side before the two are mixed
    phi = math("MULTIPLY", math("ARCTAN2", math("MULTIPLY", jxy, 2.0), math("SUBTRACT", jxx, jyy)), 0.5)
    across = node("ShaderNodeCombineXYZ", X=math("COSINE", phi), Y=math("SINE", phi)).outputs[0]
    across = vmath("SCALE", across, scale=math("SIGN", math("ADD", vmath("DOT_PRODUCT", across, hand), 1e-6)))
    if BRUSH_HAND >= 1.0:
        dirn = hand
    elif BRUSH_HAND <= 0.0:
        dirn = across
    else:
        mx = g.nodes.new("ShaderNodeMix")
        mx.data_type = "VECTOR"
        mx.inputs[0].default_value = BRUSH_HAND
        g.links.new(across, mx.inputs[4])
        g.links.new(hand, mx.inputs[5])
        dirn = vmath("NORMALIZE", mx.outputs[1])
    # the bristles: fine noise drawn out along the direction of the teeth (so each tooth is one clean stroke, and
    # neighbouring teeth reach different lengths). The noise cannot turn with every pixel, so it is made for four
    # directions (0, 45, 90, 135 degrees) and each pixel takes them weighted by how close each is to its own direction
    total, wsum = None, None
    for i in range(4):
        th = 45.0 * i
        rot = g.nodes.new("ShaderNodeVectorRotate")
        rot.rotation_type = "Z_AXIS"
        rot.inputs["Angle"].default_value = -math_radians(th)
        g.links.new(ref, rot.inputs["Vector"])
        bvec = vmath("MULTIPLY", rot.outputs[0], (1.0 / max(BRUSH_STRETCH, 1e-3), 1.0, 1.0))
        n_i = math("SUBTRACT", noise(bvec, BRUSH_BRISTLE, detail=1.0, rough=0.5, w=11.3 + 2.9 * i), 0.5)
        d_i = (math_cos(th), math_sin(th), 0.0)
        w_i = math("POWER", math("ABSOLUTE", vmath("DOT_PRODUCT", dirn, d_i)), 6.0)
        term = math("MULTIPLY", n_i, w_i)
        total = term if total is None else math("ADD", total, term)
        wsum = w_i if wsum is None else math("ADD", wsum, w_i)
    bristle = math("MULTIPLY", math("DIVIDE", total, math("ADD", wsum, 1e-4)), 4.0)       # about -1..1
    if BRUSH_SPARSE > 0.0:
        # only the strongest bristles drag: below the threshold a tooth is 0 (clean edge), above it grows from 0
        t = min(BRUSH_SPARSE, 0.95)
        mag = math("DIVIDE", math("MAXIMUM", math("SUBTRACT", math("ABSOLUTE", bristle), t), 0.0), 1.0 - t)
        bristle = math("MULTIPLY", math("SIGN", bristle), mag)
    bristle = math("MULTIPLY", bristle, 0.25)                                            # back to about -0.25..0.25
    if BRUSH_FAR > 0.0:
        # the far wall stays calm: the teeth fade with the same distance the air uses (the sky counts as near, so a
        # leaf against it keeps its teeth on both sides)
        mask = math("MULTIPLY", mask, math("SUBTRACT", 1.0, math("MULTIPLY", solid.outputs[0], BRUSH_FAR), clamp=True))
    if BRUSH_KEEP_FLOWERS > 0.0:
        # the flowers, buds and seed heads keep clean petals (no teeth; the slow wobble still moves them); so do the
        # goldfish (thirteenth step: the teeth tore the nearer ones into orange shreds)
        heads = sorted(o.name for o in bpy.data.objects
                       if o.name.startswith(("flower_head_", "bud_head_", "seed_head_", "goldfish")) and not o.hide_render)
        if heads:
            bpy.context.view_layer.use_pass_cryptomatte_object = True
            fm = g.nodes.new("CompositorNodeCryptomatteV2")
            fm.source, fm.scene = "RENDER", scene
            fm.layer_name = bpy.context.view_layer.name + ".CryptoObject"
            fm.matte_id = ",".join(heads)
            g.links.new(rl.outputs["Image"], fm.inputs["Image"])
            reach = BRUSH_FRAY * BRUSH * k + 2.0
            fgrow = node("CompositorNodeBlur", Image=fm.outputs["Matte"], Size=(2.0 * reach, 2.0 * reach)).outputs[0]
            fkeep = math("MULTIPLY", math("MULTIPLY", fgrow, 4.0, clamp=True), BRUSH_KEEP_FLOWERS, clamp=True)
            mask = math("MULTIPLY", mask, math("SUBTRACT", 1.0, fkeep))
            print(f"[scene_layers] brush: flowers kept out of the teeth ({len(heads)} heads)")
    amount = math("MULTIPLY", math("MULTIPLY", bristle, mask), 5.0 * BRUSH_FRAY * BRUSH * BRUSH_TEETH * k)   # ~ +-1 x BRUSH_FRAY px
    teeth = vmath("SCALE", dirn, scale=amount)

    push = vmath("ADD", wob, teeth)
    # the props keep their shapes: their pixels (and a margin as wide as the push, from where it could pull them) are left
    keep = None
    if BRUSH_KEEP_PROPS > 0.0:
        def root_of(o):
            while o.parent is not None:
                o = o.parent
            return o
        names = sorted(o.name for o in bpy.data.objects if o.type == "MESH" and o.parent is not None
                       and root_of(o).name.split(".")[0] in ("boat", "oar", "lulu", "dog"))
        if names:
            bpy.context.view_layer.use_pass_cryptomatte_object = True
            cm = g.nodes.new("CompositorNodeCryptomatteV2")
            cm.source = "RENDER"
            cm.scene = scene
            cm.layer_name = bpy.context.view_layer.name + ".CryptoObject"
            cm.matte_id = ",".join(names)
            g.links.new(rl.outputs["Image"], cm.inputs["Image"])
            reach = (BRUSH_FRAY + BRUSH_WOBBLE) * BRUSH * k + 2.0
            grow = node("CompositorNodeBlur", Image=cm.outputs["Matte"], Size=(2.0 * reach, 2.0 * reach)).outputs[0]
            keep = math("MULTIPLY", math("MULTIPLY", grow, 4.0, clamp=True), BRUSH_KEEP_PROPS, clamp=True)
            push = vmath("SCALE", push, scale=math("SUBTRACT", 1.0, keep))
            print(f"[scene_layers] brush: props kept out ({len(names)} meshes)")
    if BRUSH_DEBUG:
        cc = g.nodes.new("CompositorNodeCombineColor")
        g.links.new(keep if keep is not None else mask, cc.inputs["Red"])
        g.links.new(mask, cc.inputs["Green"])
        g.links.new(mask, cc.inputs["Blue"])
        return cc.outputs[0]
    dp = node("CompositorNodeDisplace", Image=image, Displacement=push)
    for ext in ("Extension X", "Extension Y"):
        dp.inputs[ext].default_value = "Extend"
    if BRUSH_AA:
        # the pushed edges come out as hard pixel steps; one pass of SMAA rounds the steps off the teeth
        return node("CompositorNodeAntiAliasing", Image=dp.outputs[0]).outputs[0]
    return dp.outputs[0]


def math_radians(d):                # (inside brush_edges the name math is its node helper)
    return math.radians(d)


def math_cos(d):
    return math.cos(math.radians(d))


def math_sin(d):
    return math.sin(math.radians(d))


GRAIN_CAM = []          # the compositor's camera-position node ("surface" grain), set for every shot


def water_grain(g, image):
    """The grain on the water (LOOK block, GRAIN_*), on the finished picture: specks (a white noise of GRAIN_DOT cells,
    thresholded at 1 - GRAIN_DENSITY, sub-sampled GRAIN_SAMPLES^2 times per pixel and averaged) times soft horizontal bands
    (a slow noise drawn out long, contrast GRAIN_BAND_GAIN, thresholded softly, blurred) times the water's Cryptomatte;
    lifts the colour towards white as on screen (gamma 2.2)."""
    k = args.size / 1920.0

    def node(kind, **inputs):
        nd = g.nodes.new(kind)
        for key, v in inputs.items():
            if isinstance(v, bpy.types.NodeSocket):
                g.links.new(v, nd.inputs[key])
            else:
                nd.inputs[key].default_value = v
        return nd

    def m(op, a, b=None, clamp=False):
        nd = g.nodes.new("ShaderNodeMath")
        nd.operation = op
        nd.use_clamp = clamp
        for i, v in enumerate((a, b)):
            if v is None:
                continue
            if isinstance(v, bpy.types.NodeSocket):
                g.links.new(v, nd.inputs[i])
            else:
                nd.inputs[i].default_value = v
        return nd.outputs[0]

    def xyz(x, y, z=0.0):
        nd = g.nodes.new("ShaderNodeCombineXYZ")
        for i, v in enumerate((x, y, z)):
            if isinstance(v, bpy.types.NodeSocket):
                g.links.new(v, nd.inputs[i])
            else:
                nd.inputs[i].default_value = v
        return nd.outputs[0]

    def white(x, y, w):
        """1 where the cell (floor x, floor y) holds a speck, else 0"""
        wn = g.nodes.new("ShaderNodeTexWhiteNoise")
        wn.noise_dimensions = "3D"
        g.links.new(xyz(m("FLOOR", x), m("FLOOR", y), w), wn.inputs["Vector"])
        return m("GREATER_THAN", wn.outputs["Value"], 1.0 - GRAIN_DENSITY)

    def smooth(x, lo, hi):
        nd = g.nodes.new("ShaderNodeMapRange")
        nd.interpolation_type = "SMOOTHSTEP"
        g.links.new(x, nd.inputs["Value"])
        nd.inputs["From Min"].default_value, nd.inputs["From Max"].default_value = lo, hi
        return nd.outputs["Result"]

    def noise(vec):
        nd = g.nodes.new("ShaderNodeTexNoise")
        nd.inputs["Scale"].default_value = 1.0
        nd.inputs["Detail"].default_value = 0.0
        g.links.new(vec, nd.inputs["Vector"])
        return nd.outputs["Factor"] if "Factor" in nd.outputs else nd.outputs[0]

    ns = max(1, int(GRAIN_SAMPLES))
    subs = [((i + 0.5) / ns - 0.5, (j + 0.5) / ns - 0.5) for i in range(ns) for j in range(ns)]
    ic = node("CompositorNodeImageCoordinates", Image=image)
    pix = node("ShaderNodeSeparateXYZ", Vector=ic.outputs["Pixel"])
    px, py = pix.outputs[0], pix.outputs[1]
    if GRAIN_WHERE == "surface":
        bpy.context.view_layer.use_pass_position = True
        pos = node("ShaderNodeSeparateXYZ", Vector=rl.outputs["Position"])
        wx, wy, wz = pos.outputs[0], pos.outputs[1], pos.outputs[2]
        camn = g.nodes.new("ShaderNodeCombineXYZ")
        GRAIN_CAM.append(camn)
        csep = node("ShaderNodeSeparateXYZ", Vector=camn.outputs[0])
        dx, dy = m("SUBTRACT", wx, csep.outputs[0]), m("SUBTRACT", wy, csep.outputs[1])
        hgt = m("MAXIMUM", m("SUBTRACT", csep.outputs[2], wz), 0.05)
        rxy = m("MAXIMUM", m("SQRT", m("ADD", m("MULTIPLY", dx, dx), m("MULTIPLY", dy, dy))), 1e-3)
        dist = m("SQRT", m("ADD", m("MULTIPLY", rxy, rxy), m("MULTIPLY", hgt, hgt)))
        rx, ry = m("DIVIDE", dx, rxy), m("DIVIDE", dy, rxy)            # towards the camera's foot and away: the foreshortened way
        f_px = (args.size * 9 // 16) * 0.5 / math.tan(cam.angle_y * 0.5)
        per_px = m("DIVIDE", dist, f_px)                               # metres per pixel across the line of sight
        stretch = m("MINIMUM", m("DIVIDE", dist, hgt), 40.0)           # how much longer a pixel is along it, on the water
        # a pixel's reach along world x and y: across the line of sight it is per_px, along it per_px x stretch
        reach = []
        for a in (rx, ry):
            tang = m("SUBTRACT", 1.0, m("MULTIPLY", a, a))            # (the other component squared)
            along = m("MULTIPLY", m("MULTIPLY", a, a), m("MULTIPLY", stretch, stretch))
            reach.append(m("MULTIPLY", per_px, m("SQRT", m("ADD", tang, along))))
        # the cell wanted along each axis is GRAIN_DOT px of reach; it is taken at the two powers of two around it and the
        # two blended, per axis (4 patterns), so the specks stay pinned to the water and keep about one size on screen
        want = [m("MULTIPLY", rch, GRAIN_DOT * k) for rch in reach]
        lv = [m("LOGARITHM", m("MAXIMUM", w_, 1e-6), 2.0) for w_ in want]
        lo = [m("FLOOR", l_) for l_ in lv]
        fr = [m("SUBTRACT", l_, lo_) for l_, lo_ in zip(lv, lo)]
        speck = None
        for ax in (0, 1):
            for ay in (0, 1):
                cx = m("POWER", 2.0, m("ADD", lo[0], float(ax)))
                cy = m("POWER", 2.0, m("ADD", lo[1], float(ay)))
                acc = None
                for sx, sy in subs:
                    x = m("DIVIDE", m("ADD", wx, m("MULTIPLY", reach[0], sx)), cx)
                    y = m("DIVIDE", m("ADD", wy, m("MULTIPLY", reach[1], sy)), cy)
                    w_ = m("ADD", m("MULTIPLY", m("ADD", lo[0], float(ax)), 7.31), m("MULTIPLY", m("ADD", lo[1], float(ay)), 3.17))
                    s_ = white(x, y, w_)
                    acc = s_ if acc is None else m("ADD", acc, s_)
                wgt = m("MULTIPLY", fr[0] if ax else m("SUBTRACT", 1.0, fr[0]), fr[1] if ay else m("SUBTRACT", 1.0, fr[1]))
                term = m("MULTIPLY", acc, wgt)
                speck = term if speck is None else m("ADD", speck, term)
        speck = m("DIVIDE", speck, float(len(subs)))
        band = noise(xyz(m("DIVIDE", wx, 2.0 * GRAIN_BAND_M[0]), m("DIVIDE", wy, 2.0 * GRAIN_BAND_M[1]), 5.3))
    else:
        cell = GRAIN_DOT * k
        acc = None
        for sx, sy in subs:
            s_ = white(m("DIVIDE", m("ADD", px, sx), cell), m("DIVIDE", m("ADD", py, sy), cell), 0.0)
            acc = s_ if acc is None else m("ADD", acc, s_)
        speck = m("DIVIDE", acc, float(len(subs)))
        # (a band is about half the noise's lattice: the lattice is twice the band)
        band = noise(xyz(m("DIVIDE", px, 2.0 * GRAIN_BAND[0] * k), m("DIVIDE", py, 2.0 * GRAIN_BAND[1] * k), 5.3))
    band = smooth(m("ADD", m("MULTIPLY", m("SUBTRACT", band, 0.5), GRAIN_BAND_GAIN), 0.5), GRAIN_BAND_THR, GRAIN_BAND_THR + GRAIN_BAND_SOFT)
    if GRAIN_BAND_BLUR > 0:
        band = node("CompositorNodeBlur", Image=band, Size=(GRAIN_BAND_BLUR * k, GRAIN_BAND_BLUR * k)).outputs[0]
    # only on the water (its Cryptomatte: what stands in front of it is left out)
    bpy.context.view_layer.use_pass_cryptomatte_object = True
    wm = g.nodes.new("CompositorNodeCryptomatteV2")
    wm.source, wm.scene = "RENDER", scene
    wm.layer_name = bpy.context.view_layer.name + ".CryptoObject"
    wm.matte_id = "water"
    g.links.new(rl.outputs["Image"], wm.inputs["Image"])
    lift = m("MULTIPLY", m("MULTIPLY", m("MULTIPLY", speck, band), wm.outputs["Matte"]), GRAIN_WHITE * GRAIN, clamp=True)
    # colour + (1 - colour) x lift, as on screen
    gm = node("ShaderNodeGamma", Color=image, Gamma=1.0 / 2.2)
    mx = g.nodes.new("ShaderNodeMix")
    mx.data_type = "RGBA"
    g.links.new(lift, mx.inputs[0])
    g.links.new(gm.outputs[0], mx.inputs[6])
    mx.inputs[7].default_value = (1.0, 1.0, 1.0, 1.0)
    back = node("ShaderNodeGamma", Color=mx.outputs[2], Gamma=2.2)
    print(f"[scene_layers] grain: {GRAIN_WHERE}, {len(subs)} sub-samples")
    return back.outputs[0]


if BRUSH > 0.0:
    last = brush_edges(g, last)
if GRAIN > 0.0 and GRAIN_STAGE == "compositor":
    last = water_grain(g, last)
gl = g.nodes.new("CompositorNodeGlare")
gl.inputs["Type"].default_value = "Bloom"
gl.inputs["Threshold"].default_value = 1.0
gl.inputs["Strength"].default_value = lerp(0.6, BLOOM, FLAT)
gl.inputs["Size"].default_value = 0.3
g.links.new(rl.outputs["Image"], gl.inputs["Image"])
add = g.nodes.new("ShaderNodeMix")
add.data_type = "RGBA"
add.blend_type = "ADD"
add.inputs[0].default_value = 1.0
g.links.new(last, add.inputs[6])
g.links.new(gl.outputs["Glare"], add.inputs[7])
out = g.nodes.new("NodeGroupOutput")
g.links.new(add.outputs[2], out.inputs[0])
scene.compositing_node_group = g


# ---------------------------------------------------------------- the reflection's own render (tenth step, REFL_*)
def reflection_post():
    """The compositor of the mirrored render: the same air as the picture (by the reflected ray's length), then
    simplified (Kuwahara), softened (blur, more down than across) and dragged down (copies moved down, fading)."""
    k = args.size * REFL_RES / 1920.0
    rg = bpy.data.node_groups.new("reflection_post", "CompositorNodeTree")
    rg.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    rr = rg.nodes.new("CompositorNodeRLayers")
    rr.scene = scene
    a = rg.nodes.new("ShaderNodeMix")
    a.data_type = "RGBA"
    a.inputs[7].default_value = C(0.88, 0.95, 0.70)      # the eleventh step's air, kept here so AIR_COLOUR leaves the water as it was
    dn = rg.nodes.new("ShaderNodeMath")
    dn.operation = "LESS_THAN"
    dn.inputs[1].default_value = 380.0
    rg.links.new(rr.outputs["Depth"], dn.inputs[0])
    am = rg.nodes.new("ShaderNodeMath")
    am.operation = "MULTIPLY"
    rg.links.new(rr.outputs["Mist"], am.inputs[0])
    rg.links.new(dn.outputs[0], am.inputs[1])
    asc = rg.nodes.new("ShaderNodeMath")
    asc.operation = "MULTIPLY"
    asc.inputs[1].default_value = scale.inputs[1].default_value
    rg.links.new(am.outputs[0], asc.inputs[0])
    rg.links.new(asc.outputs[0], a.inputs[0])
    rg.links.new(rr.outputs["Image"], a.inputs[6])
    img = a.outputs[2]
    if REFL_SIMPLIFY > 0:
        kw_ = rg.nodes.new("CompositorNodeKuwahara")
        kw_.inputs["Type"].default_value = "Anisotropic"
        kw_.inputs["Size"].default_value = max(1, round(REFL_SIMPLIFY * k))
        rg.links.new(img, kw_.inputs["Image"])
        img = kw_.outputs["Image"]
    bx, by = REFL_BLUR[0] * k, REFL_BLUR[1] * k
    if bx > 0 or by > 0:
        bl = rg.nodes.new("CompositorNodeBlur")
        bl.inputs["Size"].default_value = (bx, by)
        bl.inputs["Extend Bounds"].default_value = False
        rg.links.new(img, bl.inputs["Image"])
        img = bl.outputs["Image"]
    drag = REFL_DRAG * k
    if drag > 0.5:
        # copies moved down by 0 .. drag, weighted (1 - i/N)^REFL_DRAG_FADE, averaged; enough copies that the steps
        # between them are hidden by the blur
        taps = max(4, min(32, math.ceil(drag / max(1.0, 0.75 * max(by, 1.0)))))
        ws = [(1.0 - i / taps) ** REFL_DRAG_FADE for i in range(taps)]
        total = sum(ws)
        acc = None
        for i, w in enumerate(ws):
            tr = rg.nodes.new("CompositorNodeTranslate")
            tr.inputs["Y"].default_value = -drag * i / taps
            tr.inputs["Extension X"].default_value = "Extend"
            tr.inputs["Extension Y"].default_value = "Extend"
            rg.links.new(img, tr.inputs["Image"])
            mx = rg.nodes.new("ShaderNodeMix")
            mx.data_type = "RGBA"
            mx.inputs[0].default_value = w / total
            if acc is None:
                mx.inputs[6].default_value = (0.0, 0.0, 0.0, 1.0)
            else:
                mx.blend_type = "ADD"
                rg.links.new(acc, mx.inputs[6])
            rg.links.new(tr.outputs[0], mx.inputs[7])
            acc = mx.outputs[2]
        img = acc
        print(f"[scene_layers] reflection: dragged {drag:.0f} px in {taps} copies")
    o = rg.nodes.new("NodeGroupOutput")
    rg.links.new(img, o.inputs[0])
    return rg


REFL_CLIPS = []         # (tree, output socket, the material's own surface, the same with the low part cut away)
if REFL_IMG is not None:                 # (the water asked for a reflection: REFL or REFL_DEBUG, at FLAT > 0)
    refl_group = reflection_post()
    # every material but the water gets a second ending that cuts away what is lower than REFL_CLIP_Z (made see-through),
    # used only while the mirrored camera renders; the picture itself is rendered with the material's own ending
    for _m in bpy.data.materials:
        if _m.name == "water" or not _m.node_tree:
            continue
        _t = _m.node_tree
        _o = next((nd for nd in _t.nodes if nd.type == "OUTPUT_MATERIAL" and nd.inputs["Surface"].links), None)
        if _o is None:
            continue
        _src = _o.inputs["Surface"].links[0].from_socket
        _geo = _t.nodes.new("ShaderNodeNewGeometry")
        _sz = _t.nodes.new("ShaderNodeSeparateXYZ")
        _t.links.new(_geo.outputs["Position"], _sz.inputs[0])
        _lo = _t.nodes.new("ShaderNodeMath")
        _lo.operation = "LESS_THAN"
        _lo.inputs[1].default_value = REFL_CLIP_Z
        _t.links.new(_sz.outputs[2], _lo.inputs[0])
        _see = _t.nodes.new("ShaderNodeBsdfTransparent")
        _cut = _t.nodes.new("ShaderNodeMixShader")
        _t.links.new(_lo.outputs[0], _cut.inputs[0])
        _t.links.new(_src, _cut.inputs[1])
        _t.links.new(_see.outputs[0], _cut.inputs[2])
        REFL_CLIPS.append((_t, _o.inputs["Surface"], _src, _cut.outputs[0]))


def mirror_camera():
    """The camera mirrored in the water (z -> -z), turned so that it is a proper camera again by mirroring its picture
    left to right: what the water shows at (u, v) on screen is at (1 - u, v) in this camera's picture."""
    mw = co.matrix_world.copy()
    flip_z = Matrix.Diagonal((1.0, 1.0, -1.0, 1.0))
    flip_x = Matrix.Diagonal((-1.0, 1.0, 1.0, 1.0))
    co.matrix_world = flip_z @ mw @ flip_x
    bpy.context.view_layer.update()


def render_reflection(name):
    """Renders the mirrored camera for one shot into <out>_<name>_reflection.exr and points the water at it."""
    bpy.context.view_layer.update()             # (look() set the camera's location and rotation; its matrix follows only now)
    keep = (scene.compositing_node_group, r.resolution_percentage, scene.eevee.taa_render_samples, r.filepath,
            r.image_settings.file_format, r.image_settings.color_depth, co.matrix_world.copy())
    water.hide_render = True
    for t_, sock, src, cut in REFL_CLIPS:
        t_.links.new(cut, sock)
    mirror_camera()
    if SKY_PASS is not None:
        SKY_PASS.outputs[0].default_value = 1.0             # the reflection's own sky (REFL_SKY)
    scene.compositing_node_group = refl_group
    r.resolution_percentage = max(10, round(100 * REFL_RES))
    scene.eevee.taa_render_samples = REFL_SAMPLES
    r.image_settings.file_format = "OPEN_EXR"
    r.image_settings.color_depth = "16"
    path = os.path.abspath(f"{args.out}_{name}_reflection.exr")
    r.filepath = path
    bpy.ops.render.render(write_still=True)
    print("[scene_layers] wrote", path)
    for t_, sock, src, cut in REFL_CLIPS:
        t_.links.new(src, sock)
    if SKY_PASS is not None:
        SKY_PASS.outputs[0].default_value = 0.0
    water.hide_render = False
    (scene.compositing_node_group, r.resolution_percentage, scene.eevee.taa_render_samples, r.filepath,
     r.image_settings.file_format) = keep[:5]
    r.image_settings.color_depth = keep[5]
    co.matrix_world = keep[6]
    bpy.context.view_layer.update()
    REFL_IMG.source = "FILE"
    REFL_IMG.filepath = path
    REFL_IMG.reload()
    for cs in ("Linear Rec.709", "Linear", "Non-Color"):
        try:
            REFL_IMG.colorspace_settings.name = cs
            break
        except TypeError:
            continue

def heads_table(shot):
    """--label-heads: for every head, where its middle is on screen in this camera (pixels at the current --size,
    from the top left), whether that is in the frame, how far it is, how big it looks (radius in pixels), what the
    camera's line to its middle hits first (another object = something stands in front of it) and how deep it cuts a
    leaf. Printed, and written to <out>_<shot>_heads.csv for Tools/diag/label_heads.py."""
    from bpy_extras.object_utils import world_to_camera_view
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    W, H_ = r.resolution_x, r.resolution_y
    cam_pos = co.matrix_world.translation
    right = co.matrix_world.to_3x3() @ Vector((1, 0, 0))
    rows = []
    for tag, hero, base, up, s, h, w in HEADS:
        c = base + up * (h * s * 0.5)
        rad = 0.5 * s * max(h, w)
        p = world_to_camera_view(scene, co, c)
        q = world_to_camera_view(scene, co, c + right * rad)
        x, y = p.x * W, (1.0 - p.y) * H_
        inside = p.z > 0 and -0.02 <= p.x <= 1.02 and -0.02 <= p.y <= 1.02
        if not inside:
            continue
        d = c - cam_pos
        hit, _, _, _, obj, _ = scene.ray_cast(dg, cam_pos, d.normalized(), distance=d.length)
        own = {"F": "flower_head_", "B": "bud_head_", "S": "seed_head_"}[tag[0]] + f"{int(tag[1:]):03d}"
        front = "" if not hit or obj is None or obj.name == own else obj.name
        cut = max((hh[0] for hh in HEAD_HITS.get(tag, [])), default=0.0)
        rows.append((tag + ("*" if hero else ""), round(x), round(y), round(abs(q.x - p.x) * W), round(d.length, 1), front, round(cut, 2),
                     round(base.x, 2), round(base.y, 2), round(base.z, 2), round(base.x - centre_x(base.y), 2), round(2 * rad, 2)))
    rows.sort(key=lambda rr: rr[4])
    path = os.path.abspath(f"{args.out}_{shot}_heads.csv")
    with open(path, "w") as f:
        f.write("head,x,y,radius_px,distance_m,in_front,cuts_leaf,world_x,world_y,world_z,from_mid_stream,size_m\n")
        for rr in rows:
            f.write(",".join(str(v) for v in rr) + "\n")
    print(f"[heads] {shot}: {len(rows)} heads in the frame ({W}x{H_}; * = placed by hand; in_front = what the line to its middle "
          f"hits first; base = where the head sits, metres; mid = metres from the middle of the stream, + = right bank in x):")
    for rr in rows:
        print(f"[heads]   {rr[0]:6s} x {rr[1]:5d} y {rr[2]:5d} r {rr[3]:4d}px  {rr[4]:5.1f} m  front: {rr[5] or '-':16s} cuts leaf: {rr[6]:4.2f}"
              f"  base ({rr[7]:6.2f}, {rr[8]:6.2f}, {rr[9]:5.2f})  mid {rr[10]:6.2f}  size {rr[11]:4.2f}")
    print("[heads] wrote", path)


# every camera stands in the middle of the stream, where the boat goes
shots = {
    "boat": ((centre_x(-4.5), -4.5, 2.1), (centre_x(9), 9.0, 1.6)),
    "low": ((centre_x(30), 30.0, 0.9), (centre_x(43), 43.0, 2.2)),
    "side": ((centre_x(40), 40.0, 1.6), (centre_x(46) + 9.0, 47.0, 1.9)),
    "close": ((centre_x(62), 62.0, 1.2), (centre_x(65) - 7.0, 66.0, 1.6)),
}
wanted = [s.strip() for s in args.shots.split(",") if s.strip()]
if args.id_pass:
    # (twenty-second step) one Cycles sample a pixel, no filter, no compositor: every pixel's red is the number of what it
    # shows (leaf number + 1; 300000 + leaf number for a stem; 20000.. a head; 0 anything else), its green how far it is
    import numpy as np
    for ob in scene.objects:
        if ob.name in ("water_rings", "light_shafts", "lights", "ripples", "goldfish", "fish", "on_the_water", "strokes"):
            ob.hide_render = True
        for pre, base in (("flower_head_", 20000), ("bud_head_", 21000), ("seed_head_", 22000)):     # (pass_index stops at 32767)
            if ob.name.startswith(pre):
                ob.pass_index = base + int(ob.name[len(pre):])
    idm = bpy.data.materials.new("id_pass")
    idm.use_nodes = True
    nt = idm.node_tree
    nt.nodes.clear()
    at_ = nt.nodes.new("ShaderNodeAttribute")
    at_.attribute_type = "GEOMETRY"
    at_.attribute_name = "lid"
    oi_ = nt.nodes.new("ShaderNodeObjectInfo")
    ad_ = nt.nodes.new("ShaderNodeMath")
    ad_.operation = "ADD"
    nt.links.new(at_.outputs["Fac"], ad_.inputs[0])
    nt.links.new(oi_.outputs["Object Index"], ad_.inputs[1])
    cd_ = nt.nodes.new("ShaderNodeCameraData")
    cc_ = nt.nodes.new("ShaderNodeCombineXYZ")
    nt.links.new(ad_.outputs[0], cc_.inputs[0])
    nt.links.new(cd_.outputs["View Distance"], cc_.inputs[1])
    em_ = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(cc_.outputs[0], em_.inputs["Color"])
    em_.inputs["Strength"].default_value = 1.0
    out_ = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(em_.outputs[0], out_.inputs["Surface"])
    bpy.context.view_layer.material_override = idm
    scene.world = None
    r.engine = "CYCLES"
    scene.cycles.samples = 1
    scene.cycles.use_adaptive_sampling = False
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 0
    scene.cycles.filter_width = 0.01
    scene.cycles.seed = 0
    try:
        _cp = bpy.context.preferences.addons["cycles"].preferences
        _cp.compute_device_type = "OPTIX"
        _cp.get_devices()
        for _d in _cp.devices:
            _d.use = True
        scene.cycles.device = "GPU"
    except Exception as _e:
        print("[scene_layers] id pass: no GPU,", _e)
    r.use_compositing = False
    try:
        scene.compositing_node_group = None
    except Exception:
        pass
    scene.view_settings.view_transform = "Standard"
    r.image_settings.file_format = "OPEN_EXR"
    r.image_settings.color_depth = "32"
    for name, (pos, target) in shots.items():
        if name not in wanted:
            continue
        look(pos, target)
        r.filepath = os.path.abspath(f"{args.out}_{name}_id.exr")
        bpy.ops.render.render(write_still=True)
        im_ = bpy.data.images.load(r.filepath)
        px_ = np.empty(len(im_.pixels), dtype=np.float32)
        im_.pixels.foreach_get(px_)
        px_ = px_.reshape(im_.size[1], im_.size[0], im_.channels)[::-1, :, :2]      # top row first
        np.save(os.path.abspath(f"{args.out}_{name}_id.npy"), px_)
        bpy.data.images.remove(im_)
        print("[scene_layers] id pass", name, px_.shape, "written", os.path.abspath(f"{args.out}_{name}_id.npy"))
    sys.exit(0)
for name, (pos, target) in shots.items():
    if name not in wanted:
        continue
    look(pos, target)
    for _cn in GRAIN_CAM:                                       # the "surface" grain needs where the camera is
        _cn.inputs[0].default_value, _cn.inputs[1].default_value, _cn.inputs[2].default_value = pos
    if args.label_heads:
        heads_table(name)
        if args.table_only:
            continue
    if REFL_IMG is not None:
        render_reflection(name)                                 # the mirrored render the water samples (REFL_*)
    r.filepath = os.path.abspath(f"{args.out}_{name}.png")      # (a relative path lands in the drive's root)
    bpy.ops.render.render(write_still=True)
    print("[scene_layers] wrote", r.filepath)

if args.blend:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    print("[scene_layers] saved", args.blend)
