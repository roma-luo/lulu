# Lulu — 给 Claude Code 的项目规则

Lulu 是一个第三人称、键鼠操作、一镜到底、约 38 分钟的叙事游戏。Unity 6000.0.23f1 + URP。
课程提交：2026-12-10 23:59（美东），交付物是一个 Windows 版。之后再上 Steam。

## 1. 事实来源（按优先级）

1. `Docs/DECISIONS.md`：已经拍板的决定，冲突时以它为准。你不改它。
2. `Docs/source/Lulu_Final_Narrative.md`：叙事执行版（整夜脚本每次启动时从 `../../00_admin/` 复制最新版过来，你不改它）。所有内容（空间、操作、每个交互、时长）都从这里来。
   - 每一条 `▸` 开头的行都是一条验收标准。
   - 方括号题号（如〔C04〕）是这条规则的 ID，在代码注释、提交信息和 `Docs/COVERAGE.md` 里引用它。
   - 标「待测」的数值先照写，做成可调参数，集中放在一个 ScriptableObject 或常量类里。
3. `Docs/source/Lulu_Final_Project_Plan_v4.md`：日期、里程碑、砍的顺序、永不砍的清单。
4. `Docs/TECH_PLAN.md`：工程架构。改架构前先改这份文档，并在 PROGRESS 里说明原因。

已经作废、不要参考的：`00_admin/Lulu_Final_Project_Proposal.md` 里的城市 / 美术馆 / 学校剧情和第一人称设定，`02_proposal/ui/hud_layout.md` 的 HUD（叙事 N04：平时画面上没有任何 UI），`02_proposal/robot_world.md` 里关于城市的部分，`02_proposal/game_scenes/` 下所有 S01/S02 图。
画面相关的来源：
- `Docs/art/STYLE.md`：画面风格规则，画面上的一切以它为准。
- `Docs/art/reference/`：参考图（Roma 的原图在 `01_source/reference-for-claude/`，这里是副本）。`LULU-river.jpg`、`LULU-tower.jpg` 是本作自己的目标画面；其余是风格参考，只学原则，不照搬任何一款游戏的造型和构图。
- 改任何画面相关的东西前，先用 Read 打开 STYLE.md 指定的那几张参考图看过；改完把游戏截图和参考图并排看一遍。

## 2. 环境

- Unity：`C:\Program Files\Unity\Hub\Editor\6000.0.23f1\Editor\Unity.exe`，不要直接调用，统一用 `bash Tools/cli/unity.sh <参数>`（它会加上 batchmode 和工程路径）。机器上还装了几个 2021.3 版本，不要用。2026-11-11 在这台机器上用 batchmode 编译通过过。
- Unity 编辑器开着这个工程时，batchmode 会因为工程锁失败。编译失败且日志里是工程锁，就按 §8 的「环境出问题」处理。
- Git LFS 已开（见 `.gitattributes`）。新的二进制类型先加进 `.gitattributes` 再提交。
- Blender：`D:\Blender 5.2\blender.exe`（5.2.1 LTS）。**整夜运行只用命令行**，统一用 `bash Tools/cli/blender.sh --python <脚本> -- <参数>`，不依赖 Blender 的图形界面和 MCP。这个会话里如果碰巧有 blender 的 MCP 工具，可以用来看和截图，但没有也不影响任何任务。
- 机器：RTX 4080 Laptop GPU，C 盘和 D 盘空间都充足。
- 不要新增 Unity package 或第三方插件，除非 `DECISIONS.md` 里允许。
- 权限：`.claude/settings.json` 列出了这一轮允许的命令（Unity 和 Blender 的包装脚本、出好的 exe、`python Tools/...`、常用的 git 和文件命令）。不在单子上的命令会被直接拒绝，不会有人来批准。被拒绝了就换一个单子上有的办法，不要反复试。**每条 Bash 命令单独跑**：不要用 `;`、`&&`、`|`、`$(...)` 把几条命令连起来，也不要在后面加 `; echo $?`，连起来的命令只要有一段不在单子上就会整条被拒。需要的工具写成 `Tools/` 下的 Python 脚本，用 `python Tools/...` 跑。

## 3. 你自己验证的方法（每一步都要跑）

你看不到 Unity 编辑器画面，所以一切都靠 batchmode、日志和截图来确认。

| 检查 | 命令 | 通过的标准 |
| --- | --- | --- |
| 编译 | `bash Tools/cli/unity.sh -quit -logFile Logs/compile.log` | 日志里没有 `error CS`，也没有新的 warning |
| 重建灰盒场景 | `bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.SceneBuilder.BuildAll` | 场景文件更新，日志无异常。手工布置过的场景除外，见 §5 |
| 测试 | `bash Tools/cli/unity.sh -runTests -testPlatform EditMode -testResults Logs/tests.xml` | 全部通过 |
| 出包 | `bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.BuildTools.BuildGame` | `Builds/Lulu/Lulu.exe` 生成 |
| 自动通关 | `Builds/Lulu/Lulu.exe -autopilot "Logs/run_<日期>" -autopilot-speed 4` | `autopilot.log` 里没有 stuck、没有 exception，每章时长都记下来 |
| 真人输入通关 | 同上加 `-autopilot-human` | 没有自动解题时也能走完 |
| 看画面 | 用 Read 打开 autopilot 存下的截图 | 每张截图你都要看，写一句「看到了什么、对不对」 |

规则：
- 没跑过上面这些检查，不能说「完成」。跑不了的（比如编辑器开着），就在 PROGRESS 里写「未验证」和原因。
- 自动通关只能证明「能走通」，证明不了「好玩」「看得懂」「感觉对」。这些写进 `Docs/PLAYTEST_ASKS.md`，留给真人测。
- 一章 autopilot 时长和叙事 0.10 的目标差超过 1 分钟，记下来，提出怎么调，不要自己砍内容。

## 4. 架构不变量（不经允许不改）

- 五个空间在同一个世界坐标系里，沿 +Z 朝塔排开（Z 范围见 TECH_PLAN §3）。`00_Boot` 常驻，放 Lulu、镜头、萤火虫、音频、UI、太阳和远景白塔；空间场景叠加加载、卸载。不传送。
- 只有一台镜头（`LuluCamera`），全片不切镜头。所有演出镜头都是混入、混出的姿态覆盖。
- 不存档，没有章节选择。测试用的跳章入口（`Start Chapter`、`-chapter`）保留，但正式版里不出现在菜单上。
- 画面上的文字只有：`Hold RMB · Listen`（全片一次）、坡顶 `LULU`、片尾名单、暂停菜单、声音册。不加任何别的 HUD、提示、字幕、任务列表。
- 萤火虫实体同屏不超过约 500 只，其余用粒子和光带。
- 输入只读键盘和鼠标，全部经过 `LuluInput`。

## 5. 美术和场景的归属

画面的设计和制作都归你（Roma 2026-11-11 授权）。Eva 已经交的 Lulu 和小狗（`Assets/Art/Incoming/`，分支 `dev/art-wip`）可以用，也可以按 STYLE.md 重做，她不会再交新模型。

建模流程：
- 所有模型在 Blender 里做，导出 FBX 到 `Assets/Art/Generated/<空间>/`，1 单位 = 1 米，命名 `category_name_vN`，通过 `ArtSlots` 接进游戏。
- **生成脚本是源文件，模型是产物。** 每个模型或每组模型对应一个 Python 脚本，放在 `Tools/blender/<空间>/<名字>.py`，用 `blender --background --python <脚本> -- --out <fbx 路径>` 能从零重新生成。这样改尺寸、改造型、重做都只要改脚本重跑。
- 检查模型用命令行渲染：写一个通用的 `Tools/blender/render_preview.py`，对任意 FBX 从正面、侧面、45° 三个角度各渲一张 PNG 到 `Logs/previews/`，然后用 Read 打开看。如果会话里有 Blender MCP，也可以用它看，但试出来的结果都要写回脚本，不能只存在某个 .blend 文件里。
- 造型原则：低到中等面数的大块面，边缘略倒角，不做写实细节；顶点色或很小的色板贴图，颜色按 STYLE.md 第 4 节；植物和荷叶用 alpha 剪出笔触轮廓。
- 角色（Lulu、小狗、白色机器人、小禾的投影）：先在 Blender 里建模，绑骨用 Rigify 或简单的手工骨架，动作在 Blender 里做好导出，或者在 Unity 里用程序动画。每个角色都要按 STYLE.md 第 6 节在三个距离（特写、默认镜头、远景）各截一张图检查剪影。
- 场景：大的地形和建筑（300 米荒原、图书馆、河道、白色盘面和柱廊、塔和螺旋阶梯）由脚本按 TECH_PLAN §3 的坐标生成；重复的小东西（草、花、荷叶、书、机器人）做成少量变体，在 Unity 里用 GPU instancing 散布。
**每个物体都是独立资产，方便以后批量替换**（Roma 2026-11-11 要求）：
- 一种物体 = 一个资产：一个 FBX（`Assets/Art/Generated/<类别>/<类别>_<名字>_vN.fbx`）加一个同名 Prefab（`Assets/Lulu/Prefabs/<类别>/<类别>_<名字>.prefab`，Prefab 名字不带版本号）。机器人、小狗、Lulu、书、书架、荷叶、荷花、柱子、船、风滚草、石头、萤火虫的光，哪怕只用一次也一样。
- 场景里只放 Prefab 的实例，不放裸 Mesh，不在场景里直接拼几何体。散布的东西（草、花、荷叶、几百个机器人）也是按 Prefab 引用来实例化。
- 所有资产统一规范：1 单位 = 1 米；轴心在底面中心（角色在两脚之间）；正面朝 +Z；名字只用小写英文和下划线。这样新模型只要守这几条，就能原地替换。
- 替换的方法：换掉 Prefab 里引用的 FBX（或者把新 FBX 存成同一个文件名），所有场景里的实例一起变。不要用「删掉再重新摆」的方式替换。
- 维护一张资产表 `Docs/art/ASSETS.md`：资产 ID、类别、Prefab 路径、当前 FBX 版本、生成脚本路径、出现在哪些场景、数量、状态（占位 / 正式）。每加一个资产或换一个版本，都更新这张表。
- 写一个编辑器菜单 `Lulu/Art/Replace Asset…`：选一个资产 ID 和一个新 FBX，自动更新 Prefab、资产表，并在 Logs 里列出受影响的场景。用 batchmode 也能调用。
- 某个场景一旦被手工布置过，就在 `Docs/DECISIONS.md` 的「手工场景」里登记。登记过的场景，`SceneBuilder` 不能再重建它，你改它只能用增量的编辑器脚本。
- 比例：Lulu 身高 1.1 米，一切按这个搭。

## 6. 音频

**这一阶段不做音乐。** 先把完整的视觉版做出来，音乐之后单独一轮。现在只要求：
- 保留现有的合成音占位（`Synth`、`SynthEngine`、临时主题 D/E/F），不生成、不挑、不改音乐。
- 叙事里所有声音 cue 的触发点都在代码里留好，名字和 `Synth.cs` 对齐，以后放文件就能替换。
- 下面两条和玩法有关，现在就要对：
- 真素材放进 `Assets/Lulu/Resources/Audio/<名字>` 和 `Resources/Music/<层名>`，名字对上就自动替换。主旋律 MIDI 在 `Resources/Theme/theme_notes.txt`。
- 「Lulu。」是全片唯一一句人声，不出字幕。
- 第五章摔倒后是绝对静音：所有 AudioSource、UI 音效、环境音都归零，直到玩家按左键。这一条要写一个测试。

## 7. Git

- 所有工作都在一个分支 `cli/build` 上做（从最新的 `main` 拉出来；已经存在就接着用）。每做完一个任务就提交，提交信息里写叙事题号。
- 每做完一个里程碑：打一个 tag（`m1`、`m2`……），push，开（或更新）一个从 `cli/build` 到 `main` 的 PR。不自己合并。
- 不直接推 `main`，不 force push，不改别人的分支。
- `Builds/`、`Logs/`、`Library/` 不进 Git。

## 8. 自己决定，不要停下来等人

这一轮是整夜无人值守的。Roma 不在，没有人会回答问题，所以**任何事都不要停下来等回复**。

拿不准的时候，按这个顺序取舍，然后自己定：
1. 「永不砍」清单（Plan v4 §05）
2. `Docs/DECISIONS.md`
3. 叙事执行版
4. §10 体验原则和 `Docs/art/STYLE.md`
5. 进度

定了以后，在 `Docs/DECISIONS_LOG.md` 里写一行：日期、问题、你选了什么、为什么、想改回来要动哪里。然后继续做。`DECISIONS.md` 是 Roma 的，你不改；你的决定都进 `DECISIONS_LOG.md`。

几种常见情况的默认做法：
- 叙事两处矛盾，或者叙事和 DECISIONS 冲突：以 DECISIONS 为准；都没说的，选对体验更好的那个。
- 美术拿不准：按 STYLE.md 做，做两个版本各截一张图，留下更像参考图的那个，另一个的截图也存着。
- 数值拿不准：按叙事写的数做成可调参数，往后放。
- 一个问题试了三种办法还没解决：在 PROGRESS 里标「卡住」，写清楚试过什么，跳到下一条任务，之后再回来。
- 环境出问题（Unity 许可证、Blender 打不开、编译器崩溃）：重试一次；还不行就记下来，先做不需要它的任务（比如写 Blender 脚本、写文档、写测试）。

只有下面这几件事绝对不做，碰到就跳过、记下来，留给 Roma：
- 删除仓库以外的任何文件；删除或覆盖 Eva 的文件和登记过的手工场景。
- 推 `main`、force push、合并 PR、改别人的分支。
- 安装或升级软件、package、插件，改 Unity 版本。
- 砍掉「永不砍」清单里的任何一项。按 Plan 的砍掉顺序砍内容，也要留给 Roma，你只写出建议。

## 9. 两条创作底线（来自 proposal，仍然有效）

- 别让他聪明：Lulu 不说话、不反思，人性体现为笨拙和慢半拍。
- 别解释：人类去哪了、Lulu 是什么、她在不在，游戏里一律不说。

## 10. 体验要像《风之旅人》

不是玩法像，是玩起来的感觉像。每做一个功能、每调一个数，都拿这几条来检查：

- **一个永远看得见的目的地。** 白塔就是《风之旅人》的山。玩家任何时候抬头都知道往哪走，不需要地图、箭头、任务提示。引路只靠地形、光、塔、橘色萤火虫和小狗。
- **没有文字，也看得懂。** 新东西第一次出现时，用镜头、光和声音告诉玩家它重要：走近会发光、Lulu 的手会抬起来、镜头会轻轻推过去。全片只有一次 `Hold RMB · Listen`。
- **不惩罚。** 没有死亡、没有血条、没有倒退。调音失败只是声音飞回去，再走过去就能重来。玩家不会因为犯错而焦虑。
- **身体的感觉要好。** 走路有分量但不拖沓；小跑要轻快；转镜头要顺滑、有一点惯性；Lulu 的动作要比按键慢半拍地「跟上」，像一个小孩。身后的绿痕、脚印、随步子飘动的萤火虫队列，都在告诉玩家「你在这里，你走过了」。
- **画面在呼吸。** 风一直在吹，东西一直在慢慢动（STYLE.md 第 5 节）。玩家停下来什么都不按，画面也是活的，也值得看。
- **张弛交替。** 每章都有一段安静的走路和一个「哇」的时刻：坡顶看到图书馆和塔、书页飞起、荷叶散开塔第一次露出来、飞驰冲向塔、音乐厅的压迫、塔顶冲出云层。安静的那段不要塞东西，让它安静；「哇」的时刻镜头要慢、要给足时间。
- **小人物，大世界。** 「哇」的时刻，Lulu 在画面里很小，世界很大。
- **陪伴。** 小狗就是那个同行的人。它会跑在前面回头等、会对声音转耳朵、会在 Lulu 停下时坐下。第四章它缩到脚边发抖、第五章它停在台阶上，玩家要能感觉到失去它。
- **一口气。** 不切镜头、不加载、不存档、不跳出菜单。从第一帧到最后一帧是一段连续的旅程，结尾回到开头。

验收方法：每做完一章，把这一章的 autopilot 截图按时间顺序排成一张联系表（`Docs/shots/<章>_flow.jpg`），对照上面每一条写一句话。哪一条没做到，就是下一条任务。
