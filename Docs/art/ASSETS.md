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
| env_bookshelf | env | `Assets/Lulu/Prefabs/env/env_bookshelf.prefab` | `Assets/Art/Generated/env/env_bookshelf_v1.fbx` | v1 | `Tools/blender/library/bookshelf.py` | 3396 |
| env_bookshelf_b | env | `Assets/Lulu/Prefabs/env/env_bookshelf_b.prefab` | `Assets/Art/Generated/env/env_bookshelf_b_v1.fbx` | v1 | `Tools/blender/library/bookshelf.py` | 3408 |
| env_dune | env | `Assets/Lulu/Prefabs/env/env_dune.prefab` | `Assets/Art/Generated/env/env_dune_v1.fbx` | v1 | `Tools/blender/wasteland/dune.py` | 1344 |
| env_dune_b | env | `Assets/Lulu/Prefabs/env/env_dune_b.prefab` | `Assets/Art/Generated/env/env_dune_b_v1.fbx` | v1 | `Tools/blender/wasteland/dune.py` | 1344 |
| env_dune_c | env | `Assets/Lulu/Prefabs/env/env_dune_c.prefab` | `Assets/Art/Generated/env/env_dune_c_v1.fbx` | v1 | `Tools/blender/wasteland/dune.py` | 1344 |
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
| plant_bed_moss | plant | `Assets/Lulu/Prefabs/plant/plant_bed_moss.prefab` | `Assets/Art/Generated/plant/plant_bed_moss_v1.fbx` | v1 | `Tools/blender/river/water_weed.py` | 66 |
| plant_bed_moss_b | plant | `Assets/Lulu/Prefabs/plant/plant_bed_moss_b.prefab` | `Assets/Art/Generated/plant/plant_bed_moss_b_v1.fbx` | v1 | `Tools/blender/river/water_weed.py` | 66 |
| plant_cattail | plant | `Assets/Lulu/Prefabs/plant/plant_cattail.prefab` | `Assets/Art/Generated/plant/plant_cattail_v1.fbx` | v1 | `Tools/blender/river/cattail.py` | 227 |
| plant_cattail_b | plant | `Assets/Lulu/Prefabs/plant/plant_cattail_b.prefab` | `Assets/Art/Generated/plant/plant_cattail_b_v1.fbx` | v1 | `Tools/blender/river/cattail.py` | 266 |
| plant_cypress | plant | `Assets/Lulu/Prefabs/plant/plant_cypress.prefab` | `Assets/Art/Generated/plant/plant_cypress_v1.fbx` | v1 | `Tools/blender/library/cypress.py` | 984 |
| plant_cypress_b | plant | `Assets/Lulu/Prefabs/plant/plant_cypress_b.prefab` | `Assets/Art/Generated/plant/plant_cypress_b_v1.fbx` | v1 | `Tools/blender/library/cypress.py` | 984 |
| plant_dead_shrub | plant | `Assets/Lulu/Prefabs/plant/plant_dead_shrub.prefab` | `Assets/Art/Generated/plant/plant_dead_shrub_v1.fbx` | v1 | `Tools/blender/wasteland/dead_shrub.py` | 594 |
| plant_dry_grass | plant | `Assets/Lulu/Prefabs/plant/plant_dry_grass.prefab` | `Assets/Art/Generated/plant/plant_dry_grass_v1.fbx` | v1 | `Tools/blender/wasteland/dry_grass.py` | 102 |
| plant_dry_grass_b | plant | `Assets/Lulu/Prefabs/plant/plant_dry_grass_b.prefab` | `Assets/Art/Generated/plant/plant_dry_grass_b_v1.fbx` | v1 | `Tools/blender/wasteland/dry_grass.py` | 123 |
| plant_grass | plant | `Assets/Lulu/Prefabs/plant/plant_grass.prefab` | `Assets/Art/Generated/plant/plant_grass_v1.fbx` | v1 | `Tools/blender/wasteland/dry_grass.py` | 102 |
| plant_grass_b | plant | `Assets/Lulu/Prefabs/plant/plant_grass_b.prefab` | `Assets/Art/Generated/plant/plant_grass_b_v1.fbx` | v1 | `Tools/blender/wasteland/dry_grass.py` | 116 |
| plant_lily_pad | plant | `Assets/Lulu/Prefabs/plant/plant_lily_pad.prefab` | `Assets/Art/Generated/plant/plant_lily_pad_v1.fbx` | v1 | `Tools/blender/river/lily_pad.py` | 140 |
| plant_lily_pad_b | plant | `Assets/Lulu/Prefabs/plant/plant_lily_pad_b.prefab` | `Assets/Art/Generated/plant/plant_lily_pad_b_v1.fbx` | v1 | `Tools/blender/river/lily_pad.py` | 140 |
| plant_lotus_bud | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_bud.prefab` | `Assets/Art/Generated/plant/plant_lotus_bud_v1.fbx` | v1 | `Tools/blender/river/lotus_flower.py` | 216 |
| plant_lotus_flower | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_flower.prefab` | `Assets/Art/Generated/plant/plant_lotus_flower_v1.fbx` | v1 | `Tools/blender/river/lotus_flower.py` | 504 |
| plant_lotus_leaf | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_leaf.prefab` | `Assets/Art/Generated/plant/plant_lotus_leaf_v2.fbx` | v2 | `Tools/blender/river/lotus_leaf.py` | 1824 |
| plant_lotus_leaf_b | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_leaf_b.prefab` | `Assets/Art/Generated/plant/plant_lotus_leaf_b_v1.fbx` | v1 | `Tools/blender/river/lotus_leaf.py` | 1824 |
| plant_lotus_leaf_c | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_leaf_c.prefab` | `Assets/Art/Generated/plant/plant_lotus_leaf_c_v1.fbx` | v1 | `Tools/blender/river/lotus_leaf.py` | 1824 |
| plant_lotus_leaf_d | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_leaf_d.prefab` | `Assets/Art/Generated/plant/plant_lotus_leaf_d_v1.fbx` | v1 | `Tools/blender/river/lotus_leaf.py` | 1824 |
| plant_lotus_leaf_e | plant | `Assets/Lulu/Prefabs/plant/plant_lotus_leaf_e.prefab` | `Assets/Art/Generated/plant/plant_lotus_leaf_e_v1.fbx` | v1 | `Tools/blender/river/lotus_leaf.py` | 1824 |
| plant_moss_mound | plant | `Assets/Lulu/Prefabs/plant/plant_moss_mound.prefab` | `Assets/Art/Generated/plant/plant_moss_mound_v1.fbx` | v1 | `Tools/blender/common/rock.py` | 320 |
| plant_moss_mound_b | plant | `Assets/Lulu/Prefabs/plant/plant_moss_mound_b.prefab` | `Assets/Art/Generated/plant/plant_moss_mound_b_v1.fbx` | v1 | `Tools/blender/common/rock.py` | 320 |
| plant_vine | plant | `Assets/Lulu/Prefabs/plant/plant_vine.prefab` | `Assets/Art/Generated/plant/plant_vine_v1.fbx` | v1 | `Tools/blender/library/vine.py` | 668 |
| plant_vine_b | plant | `Assets/Lulu/Prefabs/plant/plant_vine_b.prefab` | `Assets/Art/Generated/plant/plant_vine_b_v1.fbx` | v1 | `Tools/blender/library/vine.py` | 954 |
| plant_water_weed | plant | `Assets/Lulu/Prefabs/plant/plant_water_weed.prefab` | `Assets/Art/Generated/plant/plant_water_weed_v1.fbx` | v1 | `Tools/blender/river/water_weed.py` | 112 |
| plant_water_weed_b | plant | `Assets/Lulu/Prefabs/plant/plant_water_weed_b.prefab` | `Assets/Art/Generated/plant/plant_water_weed_b_v1.fbx` | v1 | `Tools/blender/river/water_weed.py` | 154 |
| plant_water_weed_c | plant | `Assets/Lulu/Prefabs/plant/plant_water_weed_c.prefab` | `Assets/Art/Generated/plant/plant_water_weed_c_v1.fbx` | v1 | `Tools/blender/river/water_weed.py` | 44 |
| prop_boat | prop | `Assets/Lulu/Prefabs/prop/prop_boat.prefab` | `Assets/Art/Generated/prop/prop_boat_v1.fbx` | v1 | `Tools/blender/river/boat.py` | 1044 |
| prop_book_open | prop | `Assets/Lulu/Prefabs/prop/prop_book_open.prefab` | `Assets/Art/Generated/prop/prop_book_open_v1.fbx` | v1 | `Tools/blender/library/table.py` | 32 |
| prop_fish | prop | `Assets/Lulu/Prefabs/prop/prop_fish.prefab` | `Assets/Art/Generated/prop/prop_fish_v1.fbx` | v1 | `Tools/blender/river/fish.py` | 125 |
| prop_oar | prop | `Assets/Lulu/Prefabs/prop/prop_oar.prefab` | `Assets/Art/Generated/prop/prop_oar_v1.fbx` | v1 | `Tools/blender/river/oar.py` | 132 |
| prop_table | prop | `Assets/Lulu/Prefabs/prop/prop_table.prefab` | `Assets/Art/Generated/prop/prop_table_v1.fbx` | v1 | `Tools/blender/library/table.py` | 96 |
| prop_tumbleweed | prop | `Assets/Lulu/Prefabs/prop/prop_tumbleweed.prefab` | `Assets/Art/Generated/prop/prop_tumbleweed_v1.fbx` | v1 | `Tools/blender/wasteland/dead_shrub.py` | 1404 |

<!-- generated: end -->

### 用在哪里、多少、状态（手写）

| 资产 ID | 出现在 | 数量 | 状态 |
| --- | --- | --- | --- |
| plant_lotus_leaf、_b、_c | 30_River：荷叶顶和岸边立叶（`RiverLife` 按 ID 实例化） | 约 2000 | 草模：三种变体，已接进游戏 |
| plant_lotus_flower、plant_lotus_bud | 30_River：两岸（`RiverLife` 按 ID 实例化） | 约 3000 | 草模：已接进游戏 |
| plant_lotus_leaf_d、_e | 30_River：同上，第三版荷叶新增的两种变体 | 同上 | 草模：已接进游戏 |
| plant_lily_pad、_b | 30_River：水面的浮叶，沿两岸成片（`RiverLife`） | 约 3000 | 草模：已接进游戏 |
| env_river_stone、_b、_c | 30_River：河床上的石子和岸边露出水面的大石（`RiverLife`）；`_c` 顶上有苔 | 约 4000 | 草模：已接进游戏 |
| plant_water_weed、_b、_c | 30_River：河床上的水草丛，随水流摆（`RiverLife`）；`_c` 是宽叶 | 约 1000 | 草模：已接进游戏 |
| plant_bed_moss、_b | 现在没在用：河床的苔藓改成画在地面上了（`Lulu/RiverGround`，DECISIONS_LOG 43） | 0 | 草模：闲置 |
| prop_fish | 30_River：鱼群（`RiverLife`，深色和少量浅色两种材质）；跃出水面的那条（`FishLeap`） | 约 1300 | 草模：已接进游戏 |
| prop_boat | 30_River：小木船（`SceneBuilder.BuildRiver` 放的 Prefab 实例）；船底有一层底板，高过水面 | 1 | 草模：已接进游戏 |
| prop_oar | 30_River：船两边的桨（`BuildRiver` 放的 Prefab 实例，`Boat.Oars` 摆动）。轴心在搁在船舷上的那一点，不在底面 | 2 | 草模：已接进游戏 |
| plant_cypress、_b | 20_Library：图书馆两侧和场地两边的柏树排、草地上零散几棵（`BuildLibrary`） | 约 150 | 草模：已接进游戏 |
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
