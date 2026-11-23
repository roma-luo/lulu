# 溪流的氛围：去哪里照着做

写给要做「和溪流同一种空气」的场景的会话（2026-11-23，会话 D）。这里只指路，不重复内容：每一项都给文件，照着那个文件做。

溪流的画面是先在 Blender（Cycles）里定的，Roma 通过以后搬进 Unity。**Blender 的那一套是源头，Unity 的每个数都写了它在 Blender 里的出处。** 所以在 Blender 里搭新场景，直接用同一套材质和同一组数；搬进 Unity 时用同一套着色器和同一份参数文件，不另写一套。

## 1. 先看这几张图（知道要做成什么样）

| 看什么 | 文件 |
| --- | --- |
| 水上，Roma 通过的画面 | `Docs/shots/river/approved_20261116_boat.png`、`_low.png`、`_side.png`、`_close.png` |
| 水上，游戏里现在的样子（真光） | `Docs/shots/river/current_game_rowing.png`、`compare_20261122_game.jpg` |
| 水下，参考图、Blender、游戏并排 | `Docs/shots/river/compare_20261123_under.jpg` |
| 水下，游戏里现在的样子 | `Docs/shots/river/current_game_under.png`、`current_game_fireflies.png` |
| 目标图和说明 | `Docs/art/reference/target_river_final.png`、`target_river_light.png`、`target_river_colour*.{jpg,png}`、`target_river2_brief.txt` |
| Roma 给的水下参考（只读） | `../../01_source/reference-for-claude/river/` |

## 2. 判断（动手之前读）

- `Docs/art/TASTE.md` 第 1 节里 2026-11-22、11-23 的各行：溪流和水下他说过的每一句话，以及哪些做法被否了。第 3 节是否决清单。
- `Docs/art/LOOK_STUDY.md`：Roma 自己做的 Blender 河为什么好看。
- 最容易犯的几条：
  - **要真的光**：受光面、背光面、落影、透光、空气。不受光的平涂被否过三次。
  - **不要散落的小东西**：涟漪、光斑做成打在大形的边上，不做成撒在叶子上的碎屑。
  - **影子是深而纯的冷色**（青绿），不是灰黑。亮的东西衬在暗的东西上。
  - **茎不能断在水里**，叶子不能互相穿插，水面上的浮叶从水下也要看得见。

## 3. Blender 里（源头）

| 文件 | 里面有什么 |
| --- | --- |
| `Tools/blender/river/cycles_kit.py` | 真光的材质：`thin()`（叶、茎、花：透光的薄片）、`solid()`（岸、莲蓬）、`fog()`（空气）、`convert()`（把平涂色当固有色）。**新场景的植物和水直接用它。** |
| `Tools/blender/river/scene_underwater.py` | 溪流的整套数：`STREAM` 块（太阳、天光、叶的透光、空气、水的浑浊），`--stream` 出水上的画面，under 机位出水下仰视的画面。 |
| `Tools/blender/river/scene_layers.py` | 河道的层次和摆放（近叶、低叶、中叶、高叶、浮叶、花、香蒲），以及 `LOOK` 块：每一层的平涂色。 |
| `../blender_river/` | 场景文件，Roma 可以直接打开看。 |

要点（数在 `STREAM` 块里，下面只说是哪几样）：
- 太阳仰角 40°，偏暖；天光偏蓝；从下面有一点水和岸的反光。
- 叶子是**透光的薄片**：背光面不是暗的，是被太阳打透的黄绿色，里面有深色叶脉。影子里还漏下一点带青绿色的光。
- 空气：7 米以外开始混进空气色，近水面是深青绿，高处是暖黄绿。纵深靠它。
- 水：一层玻璃（倒影），上面盖三成被照亮的哑光水色，叶影完整地落在这一层上。

## 4. Unity 里

**文档**：`Docs/RIVER_PORT_PLAN.md` 第 11 节。11.1 是做法，11.2 是文件表，11.3 是怎么调，11.4 是全部参数和各自在 Blender 里的出处。水下是 11.13 到 11.24。

| 文件 | 管什么 |
| --- | --- |
| `Tools/river/river_tune.json` | **全部参数的主文件**（约 370 个，出包时自动打进去）。水上：`sun.*`、`sky.*`、`leaf.*`、`stem.*`、`flower.*`、`air.*`、`water.*`、`shadow.*`、`post.*`。水下：`under.*`。 |
| `Assets/Lulu/Scripts/Chapters/RiverLight.cs` | 每个参数的默认值和一句说明；每帧把它们设成全局量；转太阳、后处理、天。 |
| `Assets/Lulu/Shaders/LuluRiver.hlsl`、`LuluRiverLight.hlsl` | 共用的函数：落影、薄片的光、实体的光、空气、水下的雾和涟漪。 |
| `Assets/Lulu/Shaders/LuluLeaf.shader` | 荷叶（透光、叶脉、从水下看的浮叶）。 |
| `Assets/Lulu/Shaders/LuluFlat.shader` | 茎、草、香蒲、花瓣、莲蓬（`_LitKind` 区分）。 |
| `Assets/Lulu/Shaders/LuluWater.shader`、`LuluWaterPass.hlsl` | 水面：倒影、笔触、颗粒、叶影；背面分支是从水下往上看的那一面（亮口、涟漪）。 |
| `Assets/Lulu/Shaders/LuluRiverGround.shader` | 岸和水底。 |
| `Assets/Lulu/Shaders/LuluUnderRay.shader`、`Assets/Lulu/Scripts/Chapters/RiverUnderRays.cs` | 水下的光束。 |
| `Assets/Lulu/Shaders/LuluRiverFish.shader` | 鱼。 |
| `Assets/Lulu/Scripts/Chapters/RiverLife.cs` | 植物怎么摆：各层的密度、避让穿插、茎扎到水底、落水池上方的缺口。 |
| `Assets/Lulu/Scripts/Core/RiverCourse.cs` | 河道的形状、水面高度、落水池。 |

**怎么调**：不改主文件做试验。`python Tools/river/make_test_tune.py 名字=值 ...` 生成 `Logs/tune_test.json`，游戏加 `-river-tune "<绝对路径>/Logs/tune_test.json"`；游戏开着时改这个文件，一秒内生效。定下来的值写回 `river_tune.json`，并同步 `RiverLight.cs` 的默认值，再出包。

**真光只在第三章里开**（全局数 `_LuluRiverLit`，`RiverLight` 进出时渐变）。新场景要用同一套光，要让 `RiverLight` 在那一章也升起来，这是改代码的事，先和会话 D 说一声，不要另抄一份着色器。

## 5. 资产

荷叶、浮叶、荷花、花苞、莲蓬、香蒲、金鱼、船都是独立资产（植物在 `Assets/Lulu/Prefabs/plant/plant_lotus_*.prefab`，鱼在 `Assets/Lulu/Prefabs/river/`，全表在 `Docs/art/ASSETS.md`）。新场景摆同一批 Prefab，不重新生成。

## 6. 分工上的提醒

- `Chapter3River*.cs`、`RiverLife.cs`、`RiverLight.cs`、`river_tune.json` 和上面的着色器现在由会话 D 在改。要动它们先说，避免两边改同一个文件。
- Unity 一次只能跑一个，Blender 渲染、出包、自动通关合起来一次只跑一个：开跑前 `python Tools/wait_process_gone.py blender.exe Unity.exe Lulu.exe`。
