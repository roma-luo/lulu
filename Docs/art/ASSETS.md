# ASSETS · 资产表

规则见 CLAUDE.md §5：一种物体 = 一个 FBX（`Assets/Art/Generated/<类别>/<类别>_<名字>_vN.fbx`）+ 一个同名 Prefab（`Assets/Lulu/Prefabs/<类别>/<类别>_<名字>.prefab`，不带版本号）。场景里只放 Prefab 的实例。**新资产用生成工具出（设定图 → Tripo 图生 3D → FBX），来源记在文末的「来源登记」；表里「生成脚本」一列是旧流程的草模才有的。**

所有资产：1 单位 = 1 米；轴心在底面中心（角色在两脚之间）；正面朝 Unity 的 +Z（Blender 里是 −Y）；名字只用小写英文和下划线；颜色用顶点色（调色板在 `Tools/blender/lulu_bl.py`，对应 STYLE.md §4）。

**怎么做一个资产（新流程，CLAUDE.md §5）**
0. 先找免费素材；没有就 `Tools/gemini_image.py` 出设定图（单个物体、纯色背景、无特效），`Tools/tripo.py image` 图生 3D，`Tools/tripo.py convert --pivot-bottom` 转 FBX 放进 `Assets/Art/Generated/<类别>/`，然后从第 3 步起：看、接进游戏、登记来源。

**旧流程（只用于已有的草模，不再新增）**
1. 写 `Tools/blender/<空间>/<名字>.py`（照 `Tools/blender/river/lotus_leaf.py` 的样子，公共函数在 `Tools/blender/lulu_bl.py`）。
2. 生成：`bash Tools/cli/blender.sh --python Tools/blender/<空间>/<名字>.py -- --out Assets/Art/Generated/<类别>/<类别>_<名字>_v1.fbx`
3. 看：`bash Tools/cli/blender.sh --python Tools/blender/render_preview.py -- --fbx <那个 fbx>`，然后打开 `Logs/previews/<名字>_sheet.png`（正面、侧面、45°，旁边的灰柱子是 1.1 米的 Lulu）。
   一次全部重新生成并出预览：`python Tools/build_assets.py`（清单在 `Tools/blender/assets.json`，新资产在那里加一行）。
4. 接进游戏：Unity 菜单 `Lulu/Art/Sync Generated Assets`（或者重建场景时自动跑）：给每个 FBX 建好同名 Prefab，登记进 `Resources/AssetLibrary.asset`，并重写下面那张表。代码里用 `AssetLibrary.Spawn("资产 ID", …)` 放一个，或者 `AssetLibrary.Mesh("资产 ID", …)` 拿去做 GPU 实例化。
5. 换模型：菜单 `Lulu/Art/Replace Asset…`，选资产 ID 和新的 FBX。所有用到它的地方一起变，受影响的场景列在 `Logs/replace_<ID>.log`。命令行：`bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.AssetTool.ReplaceFromArgs -assetId <ID> -fbx <Assets/…fbx>`。

**状态**：占位 = 灰盒几何体（代码里拼的方块、胶囊）；草模 = 旧流程做的（Blender 脚本和 FBX），等生成的版本来替换；正式 = 接进游戏、截图对过参考图。

### 已经生成的资产（这一块由 `Lulu/Art/Sync Generated Assets` 自动重写，不要手改）

<!-- generated: begin (Lulu/Art/Sync Generated Assets rewrites this block) -->

| 资产 ID | 类别 | Prefab | FBX | 版本 | 生成脚本 | 三角形 |
| --- | --- | --- | --- | --- | --- | --- |
| char_robot | char | `Assets/Lulu/Prefabs/char/char_robot.prefab` | `Assets/Art/Generated/char/char_robot_v1.fbx` | v1 | `Tools/blender/hall/robot.py` | 508 |
| char_xiaohe | char | `Assets/Lulu/Prefabs/char/char_xiaohe.prefab` | `Assets/Art/Generated/char/char_xiaohe_v1.fbx` | v1 | `Tools/blender/tower/xiaohe.py` | 896 |
| env_alpine_boulder_b | env | `Assets/Lulu/Prefabs/env/env_alpine_boulder_b.prefab` | `Assets/Art/Generated/env/env_alpine_boulder_b_v1.fbx` | v1 | — | 3000 |
| env_alpine_stones | env | `Assets/Lulu/Prefabs/env/env_alpine_stones.prefab` | `Assets/Art/Generated/env/env_alpine_stones_v1.fbx` | v1 | — | 1999 |
| env_bookshelf | env | `Assets/Lulu/Prefabs/env/env_bookshelf.prefab` | `Assets/Art/Generated/env/env_bookshelf_v1.fbx` | v1 | `Tools/blender/library/bookshelf.py` | 3396 |
| env_bookshelf_b | env | `Assets/Lulu/Prefabs/env/env_bookshelf_b.prefab` | `Assets/Art/Generated/env/env_bookshelf_b_v1.fbx` | v1 | `Tools/blender/library/bookshelf.py` | 3408 |
| env_dune | env | `Assets/Lulu/Prefabs/env/env_dune.prefab` | `Assets/Art/Generated/env/env_dune_v1.fbx` | v1 | `Tools/blender/wasteland/dune.py` | 1344 |
| env_dune_b | env | `Assets/Lulu/Prefabs/env/env_dune_b.prefab` | `Assets/Art/Generated/env/env_dune_b_v1.fbx` | v1 | `Tools/blender/wasteland/dune.py` | 1344 |
| env_dune_c | env | `Assets/Lulu/Prefabs/env/env_dune_c.prefab` | `Assets/Art/Generated/env/env_dune_c_v1.fbx` | v1 | `Tools/blender/wasteland/dune.py` | 1344 |
| env_gorge_river_rock | env | `Assets/Lulu/Prefabs/env/env_gorge_river_rock.prefab` | `Assets/Art/Generated/env/env_gorge_river_rock_v2.fbx` | v2 | — | 23759 |
| env_hall_steps | env | `Assets/Lulu/Prefabs/env/env_hall_steps.prefab` | `Assets/Art/Generated/env/env_hall_steps_v1.fbx` | v1 | `Tools/blender/hall/steps.py` | 38400 |
| env_library_rotunda | env | `Assets/Lulu/Prefabs/env/env_library_rotunda.prefab` | `Assets/Art/Generated/env/env_library_rotunda_v1.fbx` | v1 | `Tools/blender/library/rotunda.py` | 5352 |
| env_puddle | env | `Assets/Lulu/Prefabs/env/env_puddle.prefab` | `Assets/Art/Generated/env/env_puddle_v1.fbx` | v1 | `Tools/blender/hall/puddle.py` | 120 |
| env_puddle_b | env | `Assets/Lulu/Prefabs/env/env_puddle_b.prefab` | `Assets/Art/Generated/env/env_puddle_b_v1.fbx` | v1 | `Tools/blender/hall/puddle.py` | 120 |
| env_river_stone | env | `Assets/Lulu/Prefabs/env/env_river_stone.prefab` | `Assets/Art/Generated/env/env_river_stone_v1.fbx` | v1 | `Tools/blender/river/river_stone.py` | 142 |
| env_river_stone_b | env | `Assets/Lulu/Prefabs/env/env_river_stone_b.prefab` | `Assets/Art/Generated/env/env_river_stone_b_v1.fbx` | v1 | `Tools/blender/river/river_stone.py` | 124 |
| env_river_stone_c | env | `Assets/Lulu/Prefabs/env/env_river_stone_c.prefab` | `Assets/Art/Generated/env/env_river_stone_c_v1.fbx` | v1 | `Tools/blender/river/river_stone.py` | 138 |
| env_rock | env | `Assets/Lulu/Prefabs/env/env_rock.prefab` | `Assets/Art/Generated/env/env_rock_v1.fbx` | v1 | `Tools/blender/common/rock.py` | 172 |
| env_rock_b | env | `Assets/Lulu/Prefabs/env/env_rock_b.prefab` | `Assets/Art/Generated/env/env_rock_b_v1.fbx` | v1 | `Tools/blender/common/rock.py` | 158 |
| env_rock_c | env | `Assets/Lulu/Prefabs/env/env_rock_c.prefab` | `Assets/Art/Generated/env/env_rock_c_v1.fbx` | v1 | `Tools/blender/common/rock.py` | 150 |
| env_tower | env | `Assets/Lulu/Prefabs/env/env_tower.prefab` | `Assets/Art/Generated/env/env_tower_v1.fbx` | v1 | `Tools/blender/tower/tower.py` | 7774 |
| fx_light_pool | fx | `Assets/Lulu/Prefabs/fx/fx_light_pool.prefab` | `Assets/Art/Generated/fx/fx_light_pool_v1.fbx` | v1 | `Tools/blender/common/light_pool.py` | 140 |
| fx_light_shaft | fx | `Assets/Lulu/Prefabs/fx/fx_light_shaft.prefab` | `Assets/Art/Generated/fx/fx_light_shaft_v1.fbx` | v1 | `Tools/blender/common/light_shaft.py` | 60 |
| plant_alpine_broadleaf | plant | `Assets/Lulu/Prefabs/plant/plant_alpine_broadleaf.prefab` | `Assets/Art/Generated/plant/plant_alpine_broadleaf_v1.fbx` | v1 | — | 1999 |
| plant_alpine_grass_tuft | plant | `Assets/Lulu/Prefabs/plant/plant_alpine_grass_tuft.prefab` | `Assets/Art/Generated/plant/plant_alpine_grass_tuft_v1.fbx` | v1 | — | 1499 |
| plant_alpine_shrub | plant | `Assets/Lulu/Prefabs/plant/plant_alpine_shrub.prefab` | `Assets/Art/Generated/plant/plant_alpine_shrub_v1.fbx` | v1 | — | 2999 |
| plant_bed_moss | plant | `Assets/Lulu/Prefabs/plant/plant_bed_moss.prefab` | `Assets/Art/Generated/plant/plant_bed_moss_v1.fbx` | v1 | `Tools/blender/river/water_weed.py` | 66 |
| plant_bed_moss_b | plant | `Assets/Lulu/Prefabs/plant/plant_bed_moss_b.prefab` | `Assets/Art/Generated/plant/plant_bed_moss_b_v1.fbx` | v1 | `Tools/blender/river/water_weed.py` | 66 |
| plant_cattail | plant | `Assets/Lulu/Prefabs/plant/plant_cattail.prefab` | `Assets/Art/Generated/plant/plant_cattail_v1.fbx` | v1 | `Tools/blender/river/cattail.py` | 227 |
| plant_cattail_b | plant | `Assets/Lulu/Prefabs/plant/plant_cattail_b.prefab` | `Assets/Art/Generated/plant/plant_cattail_b_v1.fbx` | v1 | `Tools/blender/river/cattail.py` | 266 |
| plant_cypress | plant | `Assets/Lulu/Prefabs/plant/plant_cypress.prefab` | `Assets/Art/Generated/plant/plant_cypress_v1.fbx` | v1 | `Tools/blender/library/cypress.py` | 984 |
| plant_cypress_b | plant | `Assets/Lulu/Prefabs/plant/plant_cypress_b.prefab` | `Assets/Art/Generated/plant/plant_cypress_b_v1.fbx` | v1 | `Tools/blender/library/cypress.py` | 984 |
| plant_dead_shrub | plant | `Assets/Lulu/Prefabs/plant/plant_dead_shrub.prefab` | `Assets/Art/Generated/plant/plant_dead_shrub_v1.fbx` | v1 | `Tools/blender/wasteland/dead_shrub.py` | 594 |
| plant_dry_grass | plant | `Assets/Lulu/Prefabs/plant/plant_dry_grass.prefab` | `Assets/Art/Generated/plant/plant_dry_grass_v1.fbx` | v1 | `Tools/blender/wasteland/dry_grass.py` | 102 |
| plant_dry_grass_b | plant | `Assets/Lulu/Prefabs/plant/plant_dry_grass_b.prefab` | `Assets/Art/Generated/plant/plant_dry_grass_b_v1.fbx` | v1 | `Tools/blender/wasteland/dry_grass.py` | 123 |
| plant_gorge_cliff_tree | plant | `Assets/Lulu/Prefabs/plant/plant_gorge_cliff_tree.prefab` | `Assets/Art/Generated/plant/plant_gorge_cliff_tree_v2.fbx` | v2 | — | 24426 |
| plant_gorge_dead_bush | plant | `Assets/Lulu/Prefabs/plant/plant_gorge_dead_bush.prefab` | `Assets/Art/Generated/plant/plant_gorge_dead_bush_v1.fbx` | v1 | — | 8000 |
| plant_gorge_reeds | plant | `Assets/Lulu/Prefabs/plant/plant_gorge_reeds.prefab` | `Assets/Art/Generated/plant/plant_gorge_reeds_v2.fbx` | v2 | — | 23760 |
| plant_gorge_shrub_low | plant | `Assets/Lulu/Prefabs/plant/plant_gorge_shrub_low.prefab` | `Assets/Art/Generated/plant/plant_gorge_shrub_low_v2.fbx` | v2 | — | 23636 |
| plant_gorge_shrub_round | plant | `Assets/Lulu/Prefabs/plant/plant_gorge_shrub_round.prefab` | `Assets/Art/Generated/plant/plant_gorge_shrub_round_v2.fbx` | v2 | — | 23870 |
| plant_grass | plant | `Assets/Lulu/Prefabs/plant/plant_grass.prefab` | `Assets/Art/Generated/plant/plant_grass_v1.fbx` | v1 | `Tools/blender/wasteland/dry_grass.py` | 102 |
| plant_grass_b | plant | `Assets/Lulu/Prefabs/plant/plant_grass_b.prefab` | `Assets/Art/Generated/plant/plant_grass_b_v1.fbx` | v1 | `Tools/blender/wasteland/dry_grass.py` | 116 |
| plant_lily_pad | plant | `Assets/Lulu/Prefabs/plant/plant_lily_pad.prefab` | `Assets/Art/Generated/plant/plant_lily_pad_v1.fbx` | v1 | `Tools/blender/river/lily_pad.py` | 140 |
| plant_lily_pad_b | plant | `Assets/Lulu/Prefabs/plant/plant_lily_pad_b.prefab` | `Assets/Art/Generated/plant/plant_lily_pad_b_v1.fbx` | v1 | `Tools/blender/river/lily_pad.py` | 140 |
| plant_lotus_bud | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_bud.prefab` | `Assets/Art/Generated/plant/plant_lotus_bud_v2.fbx` | v2 | `Tools/blender/river/lotus_flower.py` | 2000 |
| plant_lotus_disc | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_disc.prefab` | `Assets/Art/Generated/plant/plant_lotus_disc_v2.fbx` | v2 | — | 864 |
| plant_lotus_disc_b | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_disc_b.prefab` | `Assets/Art/Generated/plant/plant_lotus_disc_b_v2.fbx` | v2 | — | 864 |
| plant_lotus_disc_c | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_disc_c.prefab` | `Assets/Art/Generated/plant/plant_lotus_disc_c_v2.fbx` | v2 | — | 864 |
| plant_lotus_disc_d | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_disc_d.prefab` | `Assets/Art/Generated/plant/plant_lotus_disc_d_v2.fbx` | v2 | — | 864 |
| plant_lotus_disc_old | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_disc_old.prefab` | `Assets/Art/Generated/plant/plant_lotus_disc_old_v2.fbx` | v2 | — | 864 |
| plant_lotus_disc_pad | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_disc_pad.prefab` | `Assets/Art/Generated/plant/plant_lotus_disc_pad_v2.fbx` | v2 | — | 837 |
| plant_lotus_flower | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_flower.prefab` | `Assets/Art/Generated/plant/plant_lotus_flower_v2.fbx` | v2 | `Tools/blender/river/lotus_flower.py` | 4999 |
| plant_lotus_leaf | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_leaf.prefab` | `Assets/Art/Generated/plant/plant_lotus_leaf_v2.fbx` | v2 | `Tools/blender/river/lotus_leaf.py` | 1824 |
| plant_lotus_leaf_b | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_leaf_b.prefab` | `Assets/Art/Generated/plant/plant_lotus_leaf_b_v1.fbx` | v1 | `Tools/blender/river/lotus_leaf.py` | 1824 |
| plant_lotus_leaf_c | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_leaf_c.prefab` | `Assets/Art/Generated/plant/plant_lotus_leaf_c_v1.fbx` | v1 | `Tools/blender/river/lotus_leaf.py` | 1824 |
| plant_lotus_leaf_d | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_leaf_d.prefab` | `Assets/Art/Generated/plant/plant_lotus_leaf_d_v1.fbx` | v1 | `Tools/blender/river/lotus_leaf.py` | 1824 |
| plant_lotus_leaf_e | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_leaf_e.prefab` | `Assets/Art/Generated/plant/plant_lotus_leaf_e_v1.fbx` | v1 | `Tools/blender/river/lotus_leaf.py` | 1824 |
| plant_lotus_seed_head | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_seed_head.prefab` | `Assets/Art/Generated/plant/plant_lotus_seed_head_v1.fbx` | v1 | — | 2500 |
| plant_lotus_stem | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_stem.prefab` | `Assets/Art/Generated/plant/plant_lotus_stem_v1.fbx` | v1 | — | 125 |
| plant_moss_mound | plant | `Assets/Lulu/Prefabs/plant/plant_moss_mound.prefab` | `Assets/Art/Generated/plant/plant_moss_mound_v1.fbx` | v1 | `Tools/blender/common/rock.py` | 320 |
| plant_moss_mound_b | plant | `Assets/Lulu/Prefabs/plant/plant_moss_mound_b.prefab` | `Assets/Art/Generated/plant/plant_moss_mound_b_v1.fbx` | v1 | `Tools/blender/common/rock.py` | 320 |
| plant_vine | plant | `Assets/Lulu/Prefabs/plant/plant_vine.prefab` | `Assets/Art/Generated/plant/plant_vine_v1.fbx` | v1 | `Tools/blender/library/vine.py` | 668 |
| plant_vine_b | plant | `Assets/Lulu/Prefabs/plant/plant_vine_b.prefab` | `Assets/Art/Generated/plant/plant_vine_b_v1.fbx` | v1 | `Tools/blender/library/vine.py` | 954 |
| plant_water_weed | plant | `Assets/Lulu/Prefabs/plant/plant_water_weed.prefab` | `Assets/Art/Generated/plant/plant_water_weed_v1.fbx` | v1 | `Tools/blender/river/water_weed.py` | 112 |
| plant_water_weed_b | plant | `Assets/Lulu/Prefabs/plant/plant_water_weed_b.prefab` | `Assets/Art/Generated/plant/plant_water_weed_b_v1.fbx` | v1 | `Tools/blender/river/water_weed.py` | 154 |
| plant_water_weed_c | plant | `Assets/Lulu/Prefabs/plant/plant_water_weed_c.prefab` | `Assets/Art/Generated/plant/plant_water_weed_c_v1.fbx` | v1 | `Tools/blender/river/water_weed.py` | 44 |
| prop_boat | prop | `Assets/Lulu/Prefabs/prop/prop_boat.prefab` | `Assets/Art/Generated/prop/prop_boat_v2.fbx` | v2 | `Tools/blender/river/boat.py` | 94544 |
| prop_book_open | prop | `Assets/Lulu/Prefabs/prop/prop_book_open.prefab` | `Assets/Art/Generated/prop/prop_book_open_v1.fbx` | v1 | `Tools/blender/library/table.py` | 32 |
| prop_fish | prop | `Assets/Lulu/Prefabs/prop/prop_fish.prefab` | `Assets/Art/Generated/prop/prop_fish_v1.fbx` | v1 | `Tools/blender/river/fish.py` | 125 |
| prop_fluffball | prop | `Assets/Lulu/Prefabs/prop/prop_fluffball.prefab` | `Assets/Art/Generated/prop/prop_fluffball_v2.fbx` | v2 | — | 3999 |
| prop_oar | prop | `Assets/Lulu/Prefabs/prop/prop_oar.prefab` | `Assets/Art/Generated/prop/prop_oar_v2.fbx` | v2 | `Tools/blender/river/oar.py` | 316 |
| prop_table | prop | `Assets/Lulu/Prefabs/prop/prop_table.prefab` | `Assets/Art/Generated/prop/prop_table_v1.fbx` | v1 | `Tools/blender/library/table.py` | 96 |
| prop_tumbleweed | prop | `Assets/Lulu/Prefabs/prop/prop_tumbleweed.prefab` | `Assets/Art/Generated/prop/prop_tumbleweed_v1.fbx` | v1 | `Tools/blender/wasteland/dead_shrub.py` | 1404 |
| river_goldfish_a | river | `Assets/Lulu/Prefabs/river/river_goldfish_a.prefab` | `Assets/Art/Generated/river/river_goldfish_a_v1.fbx` | v1 | — | 2400 |
| river_goldfish_c | river | `Assets/Lulu/Prefabs/river/river_goldfish_c.prefab` | `Assets/Art/Generated/river/river_goldfish_c_v1.fbx` | v1 | — | 2400 |
| river_koi_a | river | `Assets/Lulu/Prefabs/river/river_koi_a.prefab` | `Assets/Art/Generated/river/river_koi_a_v1.fbx` | v1 | — | 2400 |
| river_koi_b | river | `Assets/Lulu/Prefabs/river/river_koi_b.prefab` | `Assets/Art/Generated/river/river_koi_b_v1.fbx` | v1 | — | 2399 |

<!-- generated: end -->

### 用在哪里、多少、状态（手写）

| 资产 ID | 出现在 | 数量 | 状态 |
| --- | --- | --- | --- |
| prop_fluffball | 10_Wasteland（第一章草甸）：被风卷着滚的干草绒球（声源 Fluff Ball）；91_AlpineLab 里藏着一个，给 `-alpine-only fluff` 拍照。Prefab 由 `SceneBuilder.BuildWasteland` / `BuildAlpine` 整个重建（不走 `AssetTool.Sync` 的 toon 版）：核心 = 最高版本的 `prop_fluffball_vN.fbx`（现在 v2），材质 `Lulu/AlpineFluff`（顶点色提亮、去一点饱和、往米白靠；白色小球做成发虚的绒团），外面两层 `Lulu/AlpineFluffHalo` 软绒边 | 1 | 2026-11-21 接进第一章；外观待主管调（`Docs/ALPINE_UNITY.md`） |
| plant_lotus_disc、_b、_c、_d | 30_River：五层立叶和探出河面的屋顶叶（`RiverLife` 按 ID 实例化，材质 `Resources/Materials/River/leaf_*`，`Lulu/Leaf`）。从 Blender 河场景的 `leaf()` 原样导出（`Tools/blender/river/export_river_assets.py`），半径 1 m，轴心在脐 | 约 9000（整条河，同屏约四分之一） | 2026-11-14 接进游戏（搬河阶段 1，`Docs/RIVER_PORT_PLAN.md`） |
| plant_lotus_disc_pad | 30_River：水面的浮叶，贴着两岸（`RiverLife`，`leaf_pad`） | 约 800 | 同上 |
| plant_lotus_disc_old | 30_River：垂下的赭色枯叶（`RiverLife`，`leaf_old`） | 约 200 | 同上 |
| plant_lotus_stem | 30_River：所有叶、花、花苞、莲蓬的茎（`RiverLife`，`stem*`，`Lulu/Flat` 在顶点着色器里弯成 S 形）；`Thicket` 的花茎；声源旁边和塔脚荷塘的花茎（`SceneBuilder.LotusOnStem`） | 约 10000 | 同上 |
| plant_lotus_flower（v2）、plant_lotus_bud（v2） | 30_River：两岸的花丛（`RiverLife`，材质 `flower`/`bud`，`Lulu/Flat` 按 LOOK 块重映射颜色）；`Thicket`（图书馆后门到码头）；声源旁边；40_HallTower 塔脚荷塘（`LotusOnStem`）。v2 只有花头，所以每处都配了一根 `plant_lotus_stem` | 约 1000 | 2026-11-14 Sync 进来（v1 带茎的整朵花不再用，文件留着） |
| plant_lotus_seed_head（v1） | 30_River：莲蓬（`RiverLife`，`seed`） | 约 120 | 2026-11-14 新 Prefab，接进游戏 |
| plant_lotus_leaf、_b、_c、_d、_e | `Thicket`（图书馆后门到码头的高草）、40_HallTower 塔脚荷塘。**河里不再用**（换成 `plant_lotus_disc*`）。叶连茎的整株，轴心在脚，所以没有原地替换（见 `Docs/RIVER_PORT_PLAN.md` §2） | 约 300 | 草模：只剩这两处 |
| plant_lily_pad、_b | 现在没在用：河里的浮叶换成 `plant_lotus_disc_pad` | 0 | 草模：闲置 |
| env_river_stone、_b、_c | 现在没在用：Blender 河里没有石头（`RiverLife.stones = false`，代码留着） | 0 | 草模：闲置 |
| plant_water_weed、_b、_c | 现在没在用：水改成平涂以后看不见水下（`RiverLife.underwater = false`） | 0 | 草模：闲置 |
| plant_moss_mound、_b | 现在没在用：岸上的苔藓包就是 Roma 否掉的「圆包」（`RiverLife.mossMounds = false`） | 0 | 草模：闲置 |
| plant_bed_moss、_b | 现在没在用：河床的苔藓改成画在地面上了（`Lulu/RiverGround`，DECISIONS_LOG 43） | 0 | 草模：闲置 |
| prop_fish | 30_River：鱼群（`RiverLife`，2026-11-14 起是金鱼的四种颜色 `fish_0..3`，画在水面之上）；跃出水面的那条（`FishLeap`） | 约 1600 | 草模：已接进游戏；金鱼的平涂剪影是搬河阶段 3 |
| prop_boat | 30_River：小木船（`SceneBuilder.BuildRiver` 放的 Prefab 实例）；船底有一层底板，高过水面 | 1 | 草模：已接进游戏 |
| prop_oar | 30_River：船两边的桨（`BuildRiver` 放的 Prefab 实例，`Boat.Oars` 摆动）。轴心在搁在船舷上的那一点，不在底面 | 2 | 草模：已接进游戏 |
| plant_cypress、_b | 20_Library：图书馆两侧和场地两边的柏树排、草地上零散几棵（`BuildLibrary`） | 约 150 | 草模：已接进游戏 |
| plant_gorge_shrub_low（**v2**，23636 三角形；v1 11999 留着不用） | 衔接段峡谷（gorge）：岩壁脚下和台地上的低矮灌丛（Blender `SC_ASSETS` 的 `bush`，权重 1.5）。v2：三根粗枝各顶一簇尖长叶，2.40 × 0.81 × 0.66 米（x × 高 × z），宽 2.4 米 = Blender 里最小一档灌丛的宽。**前后很浅**（深是宽的 28%），侧着看只剩一小簇 | `40_Gorge`（Prefab 实例，数量没数） | 2026-11-25 换成 v2（`ReplaceFromArgs`），Prefab 材质照旧；法线由 `GorgePropImport` 按 100° 重算 |
| plant_gorge_shrub_round（**v2**，23870） | 峡谷：丘形灌丛（`bush`，权重 1.0）。v2：一层层外翻的厚尖叶（像龙舌兰），2.40 × 1.40 × 2.39 米 | 同上 | 同上（100°） |
| plant_gorge_cliff_tree（**v2**，24426） | 峡谷：岩壁脚下和台地上的小树（`tree`）。v2：歪干加五片分开的薄云片，高 2.8 米，4.06 × 2.80 × 1.28 米（比 v1 的 3.15 米宽，云片都在一个面里，前后浅）；**树根不在包围盒中心**，轴心按规范放在包围盒底面中心 | Blender 里约 5%（`SC_VEG_TREE_ASSET`） | 同上（100°）；云片顶面的黄绿偏荧光 |
| plant_gorge_dead_bush（v1，8000） | 峡谷：干河床石头堆旁的枯灌木（`dead`）。高 1.2 米，1.15 × 1.20 × 0.23 米：**Tripo 做成了一片扇面**，正面看是设定图，侧面看只剩一条线。**round 2 也是扇面**（深是宽的 31%，还有一截飘着的断枝），没换，仍是 v1 | Blender 里每四组石头约一株 | 同上；用的时候要随机转向或两株交叉摆 |
| plant_gorge_reeds（**v2**，23760） | 峡谷：沙洲水边的芦苇丛（`reeds`）。v2：宽叶向四面拱出、四根香蒲穗，高 1.4 米，1.42 × 1.40 × 1.07 米 | Blender 里沙洲草丛的 35% | 同上（80°） |
| env_gorge_river_rock（**v2**，23759） | 峡谷：水里、岸上、前景的石头和大石（`stone`、`boulder`、`fgstone`）。v2：圆石侧面一道台阶，横向浅色层理，台阶和顶上有苔藓；宽 1.0 米，1.00 × 0.55 × 0.96 米 | Blender 里最多的资产 | 2026-11-25 换成 v2，Prefab 材质照旧（`toon_model`）；法线 180° |
| 上面五个 v2 的 LOD（2026-11-25） | 峡谷 pool 一站帧时间（27.5 → 11 ms）：每个 Prefab 加 LODGroup，LOD0 是 v2 本身，LOD1 `<ID>_v2_lod1.fbx`（约 3500 三角形），LOD2 `<ID>_v2_lod2.fbx`（约 700，不投影），切换高度 0.10 / 0.03 / 0.004（屏幕高的份额，`GorgePropLod.Heights`）。由 `Tools/blender/gorge/make_prop_lods.py` 从 v2 的 FBX 焊接后减面，顶点色保留；Prefab 名和 v2 FBX 不变 | 同上 | `SceneBuilder.BuildGorge` 每次重建调 `GorgePropLod.Apply` |
| char_lulu | 00_Boot | 1 | Eva 的 `Assets/Art/Incoming/char_lulu_v02.fbx` 在用（走 ArtSlots）；按 STYLE §6 重做是 M3-5 |
| char_dog | 20_Library 起 | 1 | Eva 的 `char_dog_v01.fbx` 在用（走 ArtSlots） |
| char_robot | 20_Library（3），40_HallTower（约 500，实例化） | 约 500 | 占位（胶囊体） |
| char_xiaohe | 三段回忆 | 1 | 占位（橘色几何体） |

下面这些都还是 `SceneBuilder` 里用代码拼的灰盒，M3-5 逐个换成资产（每章【本章清单】里的东西）：

- 荒原：地形、干草、石缝、风滚草、枯灌木和种荚、裂石、绿草。
- 图书馆：圆厅和穹顶、三条走廊的书架、木桌和书、还书口、书页、藤蔓、后门石阶。
- 河：河谷地形、小木船、荷花、香蒲、蓝紫圆球、鱼、6 种声源各自的东西。
- 塔脚和塔：盘面和下沉的音乐厅、16 根柱、穹顶、塔身、螺旋阶梯、天线、云。
- 萤火虫的光、光轨、消音波纹是着色器和粒子，不是模型。

### 来源登记（手写）

每个生成或下载来的资产一行。设定图、GLB 和 `.task.json` 存在 `../../01_source/generated/assets/<资产 ID>/`（仓库外）。

| 资产 ID | 来源 | 设定图 | Tripo 任务号 | 花费 | 许可证 |
| --- | --- | --- | --- | --- | --- |
| ui_font_quicksand（`Assets/Lulu/Resources/Fonts/Quicksand.ttf`，全片界面的字） | Google Fonts 仓库 `github.com/google/fonts/tree/main/ofl/quicksand`，用 `python Tools/fetch_font.py` 下载（2026-11-26） | — | — | 0 | SIL Open Font License 1.1，全文在同目录 `Quicksand_OFL.txt` |
| 峡谷的 6 个：plant_gorge_shrub_low、plant_gorge_shrub_round、plant_gorge_cliff_tree、plant_gorge_dead_bush、plant_gorge_reeds、env_gorge_river_rock。Blender 里用（`Tools/blender/gorge/scenery_kit.py` 的 `SC_ASSETS`）；**2026-11-25 转了 FBX（v1）、建了 Prefab**，场景还没搬进 Unity | Tripo API 图生 3D，2026-11-24。原始 GLB 一百多万面；`Tools/blender/gorge/clean_assets.py` 减到 8000 到 1.2 万面、轴心放到包围盒底面中心、贴图烘成顶点色 `_COL`（`<资产 ID>_clean.glb`，尺寸保持 Tripo 原样约 1 单位）。`Tools/blender/desert/export_clean_fbx.py --height/--width --rot-z -90` 出 FBX：缩到实际米数、转 −90° 让设定图的正面朝 Unity +Z（Tripo 这一批把正面放在 Blender +X）、顶点色层 `Col`（sRGB）。Prefab 由 `AssetTool.Sync` 建，材质是 `toon_model_twosided`（植物）/ `toon_model`（石头）。预览 `Logs/previews/<资产 ID>_v1_sheet.png` | 各 3 张候选（`Tools/concepts/gorge_assets.json`，画风样本 `target_gorge_valley_style.png`）；选的是 shrub_low a、shrub_round a、cliff_tree a、dead_bush b、reeds a、river_rock b | rock `35d3a57c-0ee5-4834-be1a-29592e2ce651`；tree `1dc196a3-320d-4d64-ae10-3a3d5825df16`；dead `1ed24823-1233-44b6-b96d-10fb0a51b694`；reeds `2910d7cd-9d2b-425f-8a22-8a31191b2fd8`；low `d3b78eed-9518-4e7a-b973-ee3c99590c35`；round `8130f10e-e62d-4f78-ab7b-5ebeae75361e` | 180 点（各 30，余额 1310）；设定图 18 张约 2.45 美元（估） | Tripo 生成，账号是 Roma 的 |
| 峡谷 round 2（v2）：plant_gorge_shrub_low、plant_gorge_shrub_round、plant_gorge_cliff_tree、plant_gorge_reeds、env_gorge_river_rock 换成 v2；plant_gorge_dead_bush 生成了但没用（又是扇面），仍是 v1 | Tripo API 图生 3D，2026-11-25，`--face-limit 25000`（v3.1，PBR 关，带贴图），不再减面。`Tools/blender/gorge/clean_assets_r2.py --sharp 180`（焊接、轴心、贴图烘成 `_COL`，输入输出都在 `<资产 ID>/round_2/`，round 1 的文件没动）；`export_clean_fbx.py --src round_2/<资产 ID> --width/--height --rot-z -90 --version 2`。预览 `Logs/previews/<资产 ID>_r2_raw.png`（GLB 四视图） | `<资产 ID>/round_2/` 里 4 张一组（`Tools/concepts/gorge_props_round2.json`，gemini-2.5-flash-image，画风样本 `target_gorge_valley_style.png`）；选的是 shrub_low r2_2、shrub_round r2_1、cliff_tree r2_4、reeds r2_3、dead_bush r2_1、river_rock r2_4 | low `0be65647-3cd4-4954-88d7-39951c6efca4`；round `0a155ee3-0491-44cc-a998-2bdcd195fa3d`；tree `48c16728-26b9-46cc-a8ab-3d426aea65bf`；reeds `3a4d70a6-b92a-4c01-934a-487701fcba3e`；dead `1917d19d-5a18-4e78-a42a-019680c7fc34`（没用）；rock `ddce7c09-38ff-4c66-9a65-281855a17cd0` | 180 点（6 个各 30，没有转换费；余额 1310 → 1130）；设定图 24 张约 0.94 美元（估） | Tripo 生成，账号是 Roma 的 |
| plant_lotus_flower（v2，花头，不带茎） | Tripo Studio 网页，图生 3D（H3.1，PBR 关，4K 贴图，三角面，200 万面）；`Tools/blender/river/prep_lotus_flower.py` 切茎、焊接、减到 4999 面、按内外面写平色（不用 Tripo 的贴图）。2026-11-14 Sync 进 Unity，Prefab 指向 v2 | `plant_lotus_flower/sheet_c_few_big_petals.jpg` | https://studio.tripo3d.ai/workspace/generate/f91d5ab6-d281-41d5-9dad-c75945a533e2 | 50 点；设定图 4 张 | Tripo 生成，账号是 Roma 的 |
| fish_koi（a：黄锦鲤；b：白底黑橙斑锦鲤）。进了 Unity：`river_koi_a_v1.fbx`、`river_koi_b_v1.fbx` + Prefab | Tripo API 图生 3D（同下一行）。2026-11-22。`Tools/blender/river/prep_goldfish.py --src --id` 减到 2400 面、头朝 +Z、鼻到尾 1 单位、贴图写成顶点色。游戏里 0.55 到 0.8 米，一群 5 到 10 条，多在中层和深层 | `fish_koi/koi_a_yellow.jpg`、`koi_b_white_black_orange.jpg`（批量文件 `Tools/concepts/river_fish_more.json`；第三张 `minnow_c_blue_silver.jpg` 蓝银小鱼没做成模型，在青绿的水里会看不见） | a：`6faced5a-eec7-41e3-8253-43c1b016c54b`；b：`77cbd10a-a750-4431-a3f8-6a8894d31593` | 60 点（各 30，余额 1490）；设定图 3 张约 0.4 美元（估） | Tripo 生成，账号是 Roma 的 |
| fish_goldfish（a：红橙白；c：白底红斑）。2026-11-22 进了 Unity：`river_goldfish_a_v1.fbx`、`river_goldfish_c_v1.fbx` + Prefab（`prep_goldfish.py`，各 2400 面） | Tripo API 图生 3D（`Tools/tripo.py image`，v3.1，PBR 关，带贴图）。2026-11-22。Blender 里由 `scene_underwater.py` 的 `FISH3D_*` 直接读 GLB、成群摆在水面以下；模型 1 米长、头朝 −Y，用时缩到 0.34 到 0.46 米。贴图当固有色用 | `fish_goldfish/goldfish_a_red_white.jpg`、`goldfish_c_white_red_cap.jpg`（批量文件 `Tools/concepts/river_goldfish.json`，参考图 `Docs/art/reference/target_river_goldfish_style.png`；b 橙色有描边，没用） | a：`ec72b03f-31c2-4b43-b40b-f45c1327f66c`；c：`dbf78726-39d4-42be-80a7-9cff0c104907` | 60 点（各 30）；设定图 3 张约 0.4 美元（估） | Tripo 生成，账号是 Roma 的 |
| plant_lotus_bud（v2，花苞头） | 同上，面数 20 万；`prep_lotus_bud.py` 减到 2000 面，花瓣从根到尖奶油到珊瑚，萼片灰绿。2026-11-14 Sync 进 Unity | `plant_lotus_bud/sheet_b_opening.jpg` | https://studio.tripo3d.ai/workspace/generate/d615f384-7203-42e4-ae24-6f6f27c8184a | 50 点；设定图 2 张 | 同上 |
| plant_lotus_seed_head（v1，莲蓬头） | 同上，面数 20 万；`prep_lotus_seed_head.py` 减到 2500 面，身体、边缘、莲子三块平色。2026-11-14 Sync 进 Unity，有 Prefab | `plant_lotus_seed_head/sheet_a.jpg` | https://studio.tripo3d.ai/workspace/generate/6ce6874e-a767-4465-b236-dd0c9d48db2b | 50 点；设定图 2 张 | 同上 |
| plant_alpine_flower_pink、_flower_bud、_flower_daisy、_flower_yellow、_flower_spike、plant_alpine_grass_tuft、plant_alpine_broadleaf、plant_alpine_shrub、env_alpine_boulder、env_alpine_boulder_b、env_alpine_stones（2026-11-18/19，第一章高山草甸用；**只有 GLB，还没出 FBX、没进 Unity、没有 Prefab**，现在只在 Blender 场景里用） | Tripo **API** 图生 3D（`python Tools/tripo.py image`，PBR 关；这是 API 第一次真正生成，脚本没改就跑通）。原始 141 万到 149 万面，`Tools/blender/desert/prep_alpine_assets.py` 焊接、切掉花头下面的茎、减到 800 到 3000 面、定尺寸和轴心，贴图烘成顶点色 `_COL`（sRGB 原值），分区 `_PART`（0 花瓣、1 花心、2 绿色部分、3 石头；草、大叶、灌木没有分区）。成品 `<资产 ID>_clean.glb`，面数和尺寸在各自的 `prep.json`。预览 `Logs/previews/alpine_assets/models_sheet.jpg` | 各自文件夹里：pink `sheet_a_flat_open`、bud `sheet_a_tight`、daisy `sheet_b_few_wide_petals`、yellow `sheet_a_open_star`、spike `sheet_a_dense_cone`、grass_tuft `sheet_d_arching_natural_base`、broadleaf `sheet_b_upright_vase`、shrub `sheet_b_low_mat`、boulder `sheet_c_tall_wedge`、boulder_b `sheet_b_whaleback`、stones `sheet_a_round_cluster` | 在各自的 `<资产 ID>.task.json` 里 | 每个 30 点，共 330 点（API 余额 2000 → 1670）；设定图 35 张约 4.7 美元（估） | Tripo 生成，账号是 Roma 的 |
| prop_fluffball（第一章被风卷着滚的干草绒球，替代风滚草；2026-11-21。**v2 是推荐版**，v1 是第一次试） | Tripo **API** 图生 3D（`tripo.py image`，PBR 关）。`prep_alpine_assets.py`（表里 `prop_fluffball`、`prop_fluffball_d` 两行）焊接、减到 3999 三角形、定尺寸、贴图烘成顶点色；`Tools/blender/desert/export_clean_fbx.py` 出 FBX（顶点色层 `Col`，sRGB；材质只读顶点色，不带贴图）。**轴心在包围盒中心（球心），不在底面中心：它要滚，这是 §5 规范的例外。** v1 0.70×0.70×0.69 米，v2 0.73×0.73×0.64 米（略扁），平均直径都是 0.7 米；+Y 向上。预览 `Logs/previews/prop_fluffball_v1_sheet.png`、`_v2_sheet.png` | v1 `prop_fluffball/sheet_c_bold_bundles.jpg`（宽草带缠成的球，规整，像丝带球）；v2 `prop_fluffball/sheet_d_with_seed_heads.jpg`（细一些的草带、麦穗、蒲公英绒团，更像干草）。提示词在同名 `.txt`，批量文件 `Tools/concepts/desert_fluffball.json` | v1 `41bcae5a-1649-4cb1-8cba-119801798ff6`；v2 `cd39c5aa-437b-408b-b648-dca6ae27392f`（`prop_fluffball.task.json`、`prop_fluffball_d.task.json`） | 60 点（2 × 30，API 余额 1670 → 1610）；设定图 4 张约 0.54 美元（估） | Tripo 生成，账号是 Roma 的 |
| plant_lotus_disc、_b、_c、_d、_pad、_old；plant_lotus_stem（v1） | 不是生成的新造型：Blender 河场景（Roma 认可的那一版）里 `scene_layers.leaf()` 和 `tube()` 的几何原样导出，`Tools/blender/river/export_river_assets.py`（每种变体的 cup、wave、fold 和随机种子写在脚本里） | — | — | 0 | 自己的 |
