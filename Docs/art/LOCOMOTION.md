# Lulu 的走 / 跑 / 待机（v3，2026-11-22）

**来源**：同事交的 `Lulu_Unity_Locomotion_Game_v3.zip`（原件在 `01_source/`，只读），说明在 `01_source/Locomotion HANDOFF.md`。
包里的 `Lulu_Locomotion_Game_v3.fbx` 有三段原地循环动画：`Lulu_Walk`（0.6 s，对应 1.6 m/s）、`Lulu_Run`（0.883 s，3.8 m/s）、`Lulu_Idle`（4 s）。

## 导入
- **Unity 读不出原文件里的动画。** 这个文件是 FBX SDK 2020.3.9 写的 FBX 7.2，Unity 6000.0.23 的 `importedTakeInfos` 是空的，按 Generic 导入也一样。v2 包当时就是这个问题，所以用 `Tools/blender/reexport_fbx.py --color-only --texture-dir` 经 Blender 重新导出了一遍（每帧都打关键帧，不做简化）。`Tools/blender/compare_rigs.py` 逐帧对比了原件和重导出的文件：三段动画里蒙皮顶点的最大偏差 0.0001 cm。
- 放在 `Assets/Art/Locomotion/`：`Lulu_Locomotion_Game_v3.fbx`（就是这份重导出的文件）和 `Lulu_Locomotion_Game_v3_color.png`。不放 Incoming / Generated，因为那两个文件夹的 OnPreprocessModel 会改导入设置。
- 导入设置由 `Assets/Lulu/Editor/LuluGlideImport.cs` 完成，滑翔包用的也是它，两个文件共用一个导入器：Humanoid，Mixamo 骨骼映射写死，Arm / Leg Stretch 0，Feet Spacing 0，没有平移自由度，压缩 Off；三段 `Lulu_*` 都勾 Loop，Root 的旋转、Y、XZ 全部 Bake Into Pose（Based Upon Original）。参考姿势照抄游戏 Lulu（`char_lulu_v03`）的参考旋转，Hips 按身高比例抬高。
- 什么时候重新导入：`ArtPipeline.Controller()` 调 `LuluGlideImport.EnsureConfiguredLoco()`。importer 的 userData 里记着一个戳，内容是游戏 Lulu 的路径、它的导入哈希和这个 FBX 的内容哈希；三者有一个变了才重新导入。手动执行：`-executeMethod LuluGlideImport.ApplyLocoFromBatch`。

## 重定向误差（`-executeMethod Lulu.EditorTools.LuluLocoCheck.Run`）
做法：临时拷一份 FBX 按 Generic 导入，这就是原始曲线；再把同一段 Humanoid clip 播到游戏 Lulu 身上，两边按 1.1 m 身高比较关键骨骼。
- 两个模型本身就不是一套绑定：静止姿势的局部旋转最大差 31.5°（LeftLeg），骨长最大差 6.9 %（Hips）。同事的模型是 v3 绑定，游戏里用的是 v2 包的模型。
- **照抄参考旋转（现在用的）**：关键骨骼和原件比，最大偏差约 13 cm、平均 4 cm（主要来自两个模型的比例不同）；手的旋转最大 9°。
- 改用这个 FBX 自己的静止姿势作参考：手的旋转差到 57°，所以没用。
- 同事自己的模型配它自己的静止姿势时，误差只有 0.1–1 cm。以后要是游戏 Lulu 换成这个包里的 v3 模型，误差基本会消失。这件事由 Roma 定。
- 脚底离地（以游戏 Fit 时静止姿势的最低点为地面）：Idle 0–0.8 cm；Walk 1.6–3.2 cm，每一帧都离地；Run 最低 2.1 cm。走和跑因此要往下补一点，见下一节。

## 状态表（`Assets/Lulu/Animation/Lulu.controller`，由 `ArtPipeline.Controller()` 生成）
| 状态 | 以前 | 现在 |
|---|---|---|
| Stand（按 Crouch 混合） | 代码生成的 `lulu_idle` 站姿（手臂抬平、手指勾起） | `Lulu_Idle`；刚性机器人蹲下时也是 `Lulu_Idle`（它只能下沉约 1 cm） |
| Walk（速度参数 WalkRate = 速度/1.6） | `char_lulu_v03` 里的 v2 `Lulu_Walk`（0.65 s） | v3 `Lulu_Walk`，Foot IK 关 |
| Run（RunRate = 速度/3.8，速度 > 2.7 时进入） | v2 `Lulu_Run` | v3 `Lulu_Run`，Foot IK 关 |
| Sit | 代码生成的 `lulu_idle` | 没变 |
| Glide_Jump / Loop / Land | 滑翔包 | 没变 |

## 改了哪些代码
- `ArtPipeline.Controller()`：
  - 换了三段 motion；找不到 v3 FBX 或其中的 clip 时，退回旧 clip 和代码站姿，并打一条警告。
  - Walk 和 Run 显式设 `iKOnFeet = false`。
  - 控制器先在 `Lulu_build.controller` 生成，结构签名（`Signature`）和现有的一样就保留现有的。以前每次都删掉重建，子对象的 fileID 每次随机，所以 `Lulu.controller` 每次出包或跑测试后都显示有改动。
- `ArtPipeline.Pose()`：代码生成的姿势改为写进现有的 .anim（`CopySerialized`），不再替换资产。替换资产会断掉旧控制器对它的引用，签名比较也就跟着失效。
- `ArtPipeline.Refresh()`：多写 `ArtSlots.luluWalkDrop` 0.016 和 `luluRunDrop` 0.021。
- `CharacterModel`（`ArtSlots.cs`）：新增 `walkDrop` / `runDrop`。按当前速度在两者之间插值（每秒最多变 0.2 m），坐下时为 0，`SetLift` 把模型往下放这么多。
- `LuluBody.Awake`：把这两个值从 ArtSlots 传给模型，只加了这一行。
- `LuluController.Awake`：CharacterController 的 center 抬高一个 skinWidth（3 cm）。原来胶囊底贴在脚底，而胶囊总是停在离地 skinWidth 的地方，所以站着时靴底悬空 3.3 cm。现在测到 0.2–0.4 cm。这只改变被 CharacterController 推着走的时候人有多高；Place / Attach 放置的位置（船、座位、脚本节拍）不受影响。
- `LuluGlideImport`：加了 `LocoPath`、`EnsureConfiguredLoco()`、`ApplyLocoFromBatch()`；名字是 `Armature|Lulu_*` 的 clip 取 `|` 后面那段；`Lulu_*` 都循环；戳里加了文件内容哈希。滑翔包因为戳变了会重新导入一次，导入逻辑本身没变。
- 不需要改的（核对过）：Apply Root Motion 本来就关（`CharacterModel.Attach`）；`animator.speed` 本来就是按 速度/1.6、速度/3.8 缩放（WalkRate / RunRate 参数，限制在 0.5–2.5 和 0.5–2）；脚部钉地本来就只在蹲下时开（`footWeight = crouch`）；手部 IK 在 `HandPose.Down` 时权重本来就是 0，走路时手臂能自己摆；没有任何地方用 LookAt IK，所以不存在 bodyWeight 的问题。
- 验证入口：`Lulu.exe -explore -artshot <目录> -artshot-loco`（`ArtShot.Loco`）。在离地 40 m 的一条平地上，以 1.6 m/s 走、3.8 m/s 跑、站着，各拍 4 帧（侧面和斜后方两个机位），日志里有靴底离地的高度。`Autopilot` 在第三章每 5 s 记一次分段帧率。

## 回滚
- 把 `Assets/Art/Locomotion/Lulu_Locomotion_Game_v3.fbx` 移走，跑一次 `-executeMethod Lulu.EditorTools.ArtPipeline.RefreshSlots`，控制器就会退回旧的 Walk / Run 和代码站姿，`luluWalkDrop` / `luluRunDrop` 也会变回 0。
- `LuluController` 那一行是独立的：把 center 改回 `Height * 0.5f` 即可。
