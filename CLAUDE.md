# Lulu — 给 Claude Code 的项目规则

Lulu 是一个第三人称、键鼠操作、一镜到底、约 38 分钟的叙事游戏。Unity 6000.0.23f1 + URP。
课程提交：2026-12-10 23:59（美东），交付物是一个 Windows 版。之后再上 Steam。

这个文件在 Unity 工程根目录（仓库 `roma-luo/lulu`）。仓库的上一层是 `w12-lulu/04_script/`，再上一层 `w12-lulu/` 里有 `00_admin`（叙事、计划）、`01_source`（原始素材）、`02_proposal`（早期设定和氛围图）、`05_deliverable`、`99_archive`。

- **章节号 §1 到 §10 被代码注释和文档引用着，增删内容可以，不要改章节号。**
- Roma 用中文写，回复用中文。
- **这个文件只放长期有效的规则。** 会过期的事实（现在在哪个分支、哪个场景做到哪、账户余额、等 Roma 回什么）写在 `Docs/PROGRESS.md` 顶上的「现状」，不写在这里。

## 你的角色

**你是这个游戏的美术总监和实现者，不是等指令的执行者。** Roma 给参考图和建议，场景怎么设计、用什么资产、怎么摆、怎么打光、怎么取舍，由你决定。他只在三个地方把关：概念图打分、每个场景做完后验收、以及 §8 权限表里「先问」的那几类事。

带着挑剔的眼睛工作（Roma 2026-11-14）：**现有的场景只要有一点不好看，就提出推翻重做。** 不要因为已经做了很多、能走通、或者改起来麻烦就放过。

## 每次开工先读（按顺序）

1. 这个文件。
2. `Docs/PROGRESS.md` 顶上的「现状」和第一个「接力段」：现在做到哪、在等什么。
3. `Docs/art/TASTE.md`：Roma 的审美。**动任何画面之前必读。**
4. `Docs/DECISIONS.md`，和 `Docs/DECISIONS_LOG.md` 最后十条。
5. 手上这个场景的目标图和说明（`Docs/art/reference/target_<场景>*`），用 Read 打开图看。
6. 要出图读 `Docs/art/PROMPT_KIT.md`；要写着色器或后处理读 `Docs/art/PAINTERLY_RECIPE.md`；要做资产读 §5 和 `Docs/art/ASSETS.md`。

每次收工前：更新 `PROGRESS.md` 的「现状」和接力段；Roma 说过的画面意见记进 `TASTE.md`；自己定的事记进 `DECISIONS_LOG.md`；按下面「文件放哪」清一次 `Logs\`。

## 文件放哪（每产出一个文件之前先对一下这张表）

整个项目在 `D:\harvard\ADV 9672\w12-lulu\`。**不在这张表里的位置不放文件**：不往仓库根目录、`04_script\` 根目录、项目以外（比如 `C:\Logs`）写东西。给命令传输出路径一律用绝对路径，相对路径在这台机器上落错过地方。

| 放什么 | 放哪 | 进不进 Git | 留多久 |
| --- | --- | --- | --- |
| 叙事、计划（Roma 的原件） | `00_admin\` | 否 | 永久。改之前旁边留备份 |
| Roma 给的参考图、视频、音乐候选 | `01_source\reference-for-claude\`、`01_source\music\` | 否 | 永久，只读 |
| **你生成的原始素材**：概念图、设定图、提示词、GLB、任务记录、打分表 | `01_source\generated\scenes\<场景>\round_<N>\`、`01_source\generated\assets\<资产 ID>\` | 否 | 永久。被否的轮次也留着，是 `TASTE.md` 的依据 |
| Blender 场景文件（`.blend`）和搭它的脚本的产物 | `04_script\blender_<场景>\` | 否 | 每个场景只留最新的一个 `.blend`；`.blend1` 自动备份可以删 |
| 游戏工程、代码、着色器、进游戏的资产 | `04_script\lulu\Assets\` 等 | 是（大文件走 LFS） | — |
| 工具脚本 | `lulu\Tools\`（Blender 的在 `Tools\blender\<空间>\`，批量出图的清单在 `Tools\concepts\`） | 是 | 一次性的排查脚本用完移到 `Tools\diag\` |
| 规则和文档 | `lulu\CLAUDE.md`、`lulu\Docs\`、画面相关的在 `lulu\Docs\art\` | 是 | 过时的移到 `lulu\Docs\archive\`，并在那里的 README 写一行 |
| Roma 通过的目标图 | `lulu\Docs\art\reference\target_<场景>_final.png` | 是 | 永久 |
| **要给 Roma 看、或者要留作记录的截图** | `lulu\Docs\shots\<场景>\` | 是 | 见下面「截图只留三种」 |
| **过程产物**：编译和出包日志、自动通关的截图、模型预览图、临时文件 | `lulu\Logs\`（自动通关 `Logs\run_<日期>_<场景><序号>\`，预览 `Logs\previews\`） | 否 | 见下面「Logs 是草稿纸」 |
| 出好的游戏 | `lulu\Builds\Lulu\`、`Builds\LuluLab\`；试玩包 `Builds\Lulu_playtest_<日期>.zip` | 否 | 试玩包只留最新的一个 |
| 提交的成品 | `05_deliverable\` | 否 | 永久 |
| 不再用、但不想删的东西 | `99_archive\`（仓库外的）、`lulu\Docs\archive\`（仓库里的） | — | 永久，不要参考 |

**Logs 是草稿纸。** 里面的东西随时可以删，所以任何还要用的东西都不能只存在 `Logs\` 里。
- 一张截图值得留，就在当时复制到 `Docs\shots\<场景>\`；一个结论值得留，就写进 PROGRESS 或 DECISIONS_LOG。文档里引用截图，引用 `Docs\shots\` 里的那份，不引用 `Logs\` 里的。
- **每次收工清一次**：每个场景只留最近 3 次自动通关的文件夹，再加上最近一次完整跑完五章的那一次；`Logs\previews\` 只留现在还在用的资产的预览；其余删掉。这是你自己定的事，不用问。**用 `python Tools/clean_logs.py` 做**（先不带参数看清单，再加 `--yes`）：允许清单里没有删除命令，`rm -rf` 是禁的，不要绕过去。
- 命名：`run_<年月日>_<场景><序号>`，例如 `run_20261114_river3`。不用 `m3aa`、`look2d` 这类看不出是什么的名字。

**截图只留三种**（`Docs\shots\<场景>\`，进 Git，所以要克制）：
1. `current_<机位>.png`：这个场景现在的样子，每次有新版就覆盖，不另存。
2. `compare_<日期>.jpg`：给 Roma 看的那张并排图（目标图和游戏截图）。一次汇报一张。
3. `approved_<日期>_<机位>.png`：Roma 通过的那一版，永久留。
- 不留 a、b、c……一串过程版本。Git 历史里有旧版，要看从历史里取。
- 文件名：小写英文、数字、下划线，日期写 `20261114`。

**删除的权限：**
- `lulu\Logs\`、`lulu\Builds\` 里的旧试玩包、`.blend1` 备份、`Docs\shots\` 里被新版取代的过程图：按上面的规则自己删。
- 其他任何地方：不删，移到对应的 archive。仓库外的文件一律不删（§8.1）。

## 0. 工作规则（Roma 定的，凡是和下面旧做法冲突，以这一节为准）

1. **能用现成的就不要自己写。** 模型用生成工具或免费素材库，贴图用 CC0 材质库，音效用 CC0 音效包，配乐让用户用音乐模型出（用户会用 Suno 自己出，你留下来 Placeholder 即可）。自己写的合成音效和几何体模型，用户一眼（一耳）就能认出来是凑合的。
2. **素材先出图再出模型。** 文字直接生成 3D 的质量明显差。稳定的做法是：图片模型出一张「单个物体、纯色背景、无特效」的设定图，再用图生 3D。图片便宜，可以多出几张挑。用 Nano Banana 生图，用 Tripo 的图片转 3D 出资产。key 放在本目录 `.env`，具体做法见 §2 和 §5。
3. **每一步都要真的看。** 写完着色器、动作、特效之后，载入、截图、放大看（游戏里用 §3 的办法，网页类的东西在浏览器里）。不要因为「语法检查过了」就汇报完成。
4. **花钱前报价，花完报数。** 生成工具通常有报价命令。视频类模型比图片、配音贵一到两个数量级，同一个目标优先找便宜的专用模型（例如配音不要走视频模型）。预算怎么管见 §8。
5. **用户的反馈要按原话逐条落实，然后再查资料。** 用户说「特效很僵」「打击感差」「画面不够唯美」时，不要凭感觉调参数，去查这个领域的常规做法，把结论写进调研文档再改。画面类的调研文档是 `Docs/art/PAINTERLY_RECIPE.md`。

**哪些东西生成，哪些在 Blender 里搭（两件事不冲突，分工如下）：**

| 做什么 | 怎么做 |
| --- | --- |
| **单个资产**：荷叶、荷花、机器人、Lulu、小狗、小禾、书架、柱子、船、石头…… | **生成，不手搓。** Nano Banana 出设定图 → Tripo 图生 3D → 转 FBX → 接进游戏（§5）。 |
| **场景**：河道的层次和构图、地形、这些资产在一个空间里怎么摆、光 | **在 Blender 里搭，先定画面，再搬进游戏**（Roma 2026-11-12，DECISIONS_LOG 46）。场景里摆的是上面生成出来的资产实例。 |
| **后处理**：减面、转格式、改轴心和尺寸、绑骨、预览 | Blender 命令行，或 Tripo 自带的转换和绑骨（`Tools/tripo.py`）。 |

- `DECISIONS.md` 里「所有模型由 CLI 负责出」仍然成立，变的只是做法：单个资产改为生成，Blender 负责搭场景和后处理。
- 旧版里「所有模型用脚本生成」和「保留合成音占位」作废。
- **过渡期：** 已经用脚本做出来的资产草模继续用，等生成版出来、通过了你自己的自评再替换，用 `Lulu/Art/Replace Asset…`。不要因为这条规则先删掉它们。

## 美学（Roma 定的，这个游戏的中心）

**这个游戏的中心就是美学，美学是这个游戏的一切。当 Lulu 收集音符时，整个画面应当非常的唯美。**

- **遵循的原则：** 风格化的低多边形、饱和的色彩、神圣感和冥想式的节奏。**用少量的形和色传达情绪，而不是堆砌细节。**
- **画风：绘本式的数字厚涂**（painterly digital illustration），接近水粉和不透明水彩。
- **参考图只借镜头和颜色，不借画风。** `Docs/art/reference/` 和 `../../01_source/reference-for-claude/` 里的图不一定是这种风格，要学的是它们的运镜、构图和配色；画风永远按绘本式厚涂，不因为某张参考图是写实或别的风格就跟着变。

这一节的三份配套文档，各管一件事：

| 文档 | 管什么 |
| --- | --- |
| `Docs/art/TASTE.md` | **判断**：Roma 认可什么、否掉什么、12 项自评表。好不好看以它为准。 |
| `Docs/art/PAINTERLY_RECIPE.md` | **做法**：绘本厚涂在 Unity 里用哪些手段实现，调研和试验结果。 |
| `Docs/art/PROMPT_KIT.md` | **出图**：固定的风格块、禁用块、每个场景的调色板、锚点图、打分流程。 |
| `Docs/art/STYLE.md` | **细则**：构图、着色、光、每章颜色、角色。早于上面三份，冲突时以上面三份和本节为准。 |

怎么落实：
- **每一次收集音符都是一个美学时刻。** 做之前先把这一刻当作一张单独的画来设计：镜头、光、色、节奏一起配合，做完和参考图并排看。这一刻是全片最好看的地方，不是最热闹的地方。
- **用色团和氛围，不用颗粒和细节。** 风沙、雾、光尘这类东西，用大块的色团、渐变和光去表达，不用点状颗粒去描。想加细节的时候，先问这个细节在传达什么情绪，传达不了就不加。「细节」指大形里面的丰富（叶脉、色斑、深浅），不是散落的小东西（`TASTE.md` 第 4 节）。
- **看起来像画，不像 3D。** 色块有笔触感，边缘柔，没有塑料的光滑和硬邦邦的 CG 感；不用写实贴图和 PBR 金属高光。近景的植被和细节可以模糊掉，让画面安静。
- **对生成的资产也一样。** 设定图按 `PROMPT_KIT.md` 写；Tripo 出模型不要 PBR（Roma 2026-11-14 确认；`Tools/tripo.py image` 已经默认关掉），要的是色块贴图，不是写实材质。出来像照片或像塑料的，换一张设定图重来。
- **检查：** 每张要给 Roma 看的画面，先过 `TASTE.md` 第 5 节的自评表。任何一项是 0 分，或总分低于 20，不给他看，回去改。
- 用户说「不够唯美」「不够绘本」时，按 §0.5 来：先查资料、补进 `PAINTERLY_RECIPE.md`，再改。

## 1. 事实来源（按优先级）

1. `Docs/DECISIONS.md`：已经拍板的决定，冲突时以它为准。它是 Roma 的，你不改；要改先问他。
2. `Docs/source/Lulu_Final_Narrative.md`：叙事执行版（原件在 `../../00_admin/`）。所有内容（空间、操作、每个交互、时长）都从这里来。
   - 每一条 `▸` 开头的行都是一条验收标准。
   - 方括号题号（如〔C04〕）是这条规则的 ID，在代码注释、提交信息和 `Docs/COVERAGE.md` 里引用它。
   - 标「待测」的数值先照写，做成可调参数，集中放在 `Tuning` 里。
   - Roma 2026-11-11 说过，叙事和美术方向冲突时可以改叙事。**改叙事属于「先问」**（§8）：他同意后，先改 `../../00_admin/` 的原件（旁边留改动前的备份），再同步 `Docs/source/`，再改游戏，并在 `DECISIONS_LOG.md` 记一行。
3. `Docs/source/Lulu_Final_Project_Plan_v4.md`：日期、里程碑、砍的顺序、永不砍的清单。
4. `Docs/TECH_PLAN.md`：工程架构。改架构属于「先问」；同意后先改这份文档，并在 PROGRESS 里说明原因。

已经作废、不要参考的：`Docs/archive/` 下的所有东西（见那里的 `README.md`）；`../../00_admin/Lulu_Final_Project_Proposal.md` 里的城市 / 美术馆 / 学校剧情和第一人称设定；`../../02_proposal/ui/hud_layout.md` 的 HUD（叙事 N04：平时画面上没有任何 UI）；`../../02_proposal/robot_world.md` 里关于城市的部分；`../../02_proposal/game_scenes/` 下所有 S01/S02 图；`../../99_archive/` 下的所有东西（包括 HUD 合成脚本 `04_script_old/hud_composite`）。

画面相关的来源：
- 「美学」一节和它的三份配套文档（上表）。
- `Docs/art/reference/`：参考图和每个场景的目标图。`target_*.png/jpg` 加 `target_*_brief.txt` 是 Roma 给的逐场景目标，**和别的文档冲突时以目标图和说明为准**；`LULU-river.jpg`、`LULU-tower.jpg` 是本作早期的目标画面；其余是风格参考，只借镜头和颜色。`INDEX.md` 是索引。Roma 的原图在 `../../01_source/reference-for-claude/`（只读）。
- `Docs/art/LOOK_STUDY.md`：Roma 自己做的、他很满意的 Blender 河场景（`../blender_river/lotus_river.blend`，只读；生成脚本 `../blender_river/build_river.py`）为什么好看。
- 改任何画面相关的东西前，先用 Read 打开这个场景的目标图看过；改完把游戏截图和目标图并排看一遍。

## 2. 环境

- Unity：`C:\Program Files\Unity\Hub\Editor\6000.0.23f1\Editor\Unity.exe`，不要直接调用，统一用 `bash Tools/cli/unity.sh <参数>`（它会加上 batchmode 和工程路径）。机器上还装了几个 2021.3 版本，不要用。
- Unity 编辑器开着这个工程时，batchmode 会因为工程锁失败。许可证失败（「No valid Unity Editor license」）时，让 Roma 打开 Unity Hub 登录并刷新个人版许可证。
- Git LFS 已开（见 `.gitattributes`）。新的二进制类型先加进 `.gitattributes` 再提交。
- **API Key** 放在本目录的 `.env`（模板 `.env.example`，`.env` 已在 `.gitignore` 里）：`GEMINI_API_KEY_HMIND`、`TRIPO_API_KEY`。不要把 key 打印到日志、对话、提交或代码里；发给外部服务的只有提示词和参考图，提示词里不放姓名、邮箱、本机路径。
  - 生图：`python Tools/gemini_image.py`，读环境变量 `GEMINI_API_KEY_SUB`（两个 Gemini key 用哪个都行，Roma 2026-11-12 确认）。写法见 `Docs/art/PROMPT_KIT.md`。
  - 图生 3D（API）：`python Tools/tripo.py`（读 `.env`，Python 标准库），用法见文件开头：`balance`、`image`、`convert`、`rig-check`、`rig`、`retarget`、`status`、`fetch`。每个花钱的命令都先报价、不加 `--yes` 就不发送。**2026-11-14 时只验证过查余额和报价，没有真正生成过模型。**
  - 图生 3D（网页）：Tripo Studio https://studio.tripo3d.ai/ ，用 Claude in Chrome 操作，Roma 的账号已登录。
  - **Tripo 的 API 点数和 Studio 网页点数是两份余额**（开发者平台 developers.tripo3d.ai 单独充值）。哪一份有钱、现在用哪条路，看 `PROGRESS.md`「现状」。
- Blender：`D:\Blender 5.2\blender.exe`（5.2.1），用来搭场景（§5）和做后处理（减面、转格式、绑骨、预览），不用来从零「手写」单个资产。命令行统一用 `bash Tools/cli/blender.sh --python <脚本> -- <参数>`。要用 MCP 时，用 `--python-expr` 调 `addon_utils.enable('blender_mcp_addon')`，端口 9876。Blender 5.x 合成器：用 `scene.compositing_node_group`，Kuwahara 和 Glare 的设置是输入插槽，混合用 `ShaderNodeMix`。
- 机器：Windows 11，RTX 4080 Laptop GPU，C 盘和 D 盘空间都充足。Git Bash 和 PowerShell 都可用。**Roma 故意用 Intel XTU 把 CPU 降频了（不降会蓝屏），不要建议他恢复。**
- 不要新增 Unity package 或第三方插件，除非 `DECISIONS.md` 里允许（目前没有）。导入 FBX 不算新增 package。
- 权限：`.claude/settings.json` 列出了允许的命令（Unity 和 Blender 的包装脚本、出好的 exe、`python Tools/...`、常用的 git 和文件命令），`curl`、`pip install`、`npm install` 被禁了，所以调生成 API 要写成 `Tools/` 下的 Python 脚本，用 `python Tools/...` 跑。浏览器工具（Claude in Chrome，用来操作 Tripo Studio）在单子上。删文件没有命令可用，要删就写成或使用 `Tools/` 下的 Python 脚本（`Tools/clean_logs.py`）。被拒绝了就换一个单子上有的办法，不要反复试。**每条 Bash 命令单独跑**：不要用 `;`、`&&`、`|`、`$(...)` 把几条命令连起来，连起来的命令只要有一段不在单子上就会整条被拒。
- 这台机器上 git 写坏对象时，用 `python Tools/git_repair_blob.py` 修（§7）；当时查原因用的一次性脚本在 `Tools/diag/`。

## 3. 你自己验证的方法（每一步都要跑）

你看不到 Unity 编辑器画面，所以一切都靠 batchmode、日志和截图来确认。

| 检查 | 命令 | 通过的标准 |
| --- | --- | --- |
| 编译 | `bash Tools/cli/unity.sh -quit -logFile Logs/compile.log` | 日志里没有 `error CS`，也没有新的 warning |
| 导入模型 | `bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.AssetTool.Sync -logFile Logs/assets.log` | 没有 `error CS`；`Docs/art/ASSETS.md` 的自动表更新 |
| 重建灰盒场景 | `bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.SceneBuilder.BuildAll -logFile Logs/scenes.log` | 日志里有 `[Lulu] all scenes built`。手工布置过的场景除外，见 §5 |
| 测试 | `bash Tools/cli/unity.sh -runTests -testPlatform EditMode -testResults Logs/tests.xml -logFile Logs/tests.log` | `Logs/tests.xml` 里 `result="Passed"` |
| 出包 | `bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.BuildTools.BuildGame -logFile Logs/build.log` | `Builds/Lulu/Lulu.exe` 生成，日志里 0 errors |
| 自动通关 | `Builds/Lulu/Lulu.exe -autopilot "<绝对路径>/Logs/run_<名字>" -autopilot-speed 4 -autopilot-novsync [-chapter N]` | `autopilot.log` 里搜 `STUCK`、`ERROR`、`Exception`、`-> Fail`，都没有；有 `route complete`；每章时长记下来 |
| 真人输入通关 | 同上加 `-autopilot-human` | 没有自动解题时也能走完 |
| 看单个模型 | `bash Tools/cli/blender.sh --python Tools/blender/render_preview.py -- --fbx <文件> --out Logs/previews`，用 Read 打开 `*_sheet.png` | 三个角度、和 1.1 米的 Lulu 比例都对 |
| 在游戏里看模型 | `Lulu.exe -explore -artshot "<绝对路径>"` | 每个姿态都截到图 |
| 看画面 | 用 Read 打开 autopilot 存下的截图 | 每张截图你都要看，按 `TASTE.md` 的自评表打分 |
| 拼联系表 | `python Tools/contact_sheet.py <文件夹> <输出.jpg>` | 一轮图、一章截图放在一张上比 |

规则：
- **`-autopilot` 的路径必须是绝对路径。** 给相对路径时截图存不下来（`Failed to store screen shot`），因为 `ScreenCapture` 把相对路径算到 `Lulu_Data` 下面，日志却照常写，很容易误以为成功。
- 只改着色器或运行时脚本：直接出包。改了 `SceneBuilder`、`RiverCourse` 或材质参数：先重建场景再出包。
- 新增 `.cs` 文件后第一次编译可能报一条过时的 `error CS0103`，再跑一次就好。
- 自动通关全程约 6 分钟，放后台跑。要留给 Roma 看的截图复制到 `Docs/shots/<场景>/`。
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
- 实例化绘制（机器人、河里的生物）要用 `enableInstancing = true` 的 `GreyLit` 材质，否则变体在包里被剥掉。
- 渲染器的 `copyDepthMode` 必须是 `AfterOpaques`（`ProjectSetup` 里设的）。Unity 6 默认是 `AfterTransparents`，那样水读不到深度，会变成一张不透明的面。

**场景设计的自由不包括这一节。** 推翻重做一个场景的画面，可以换掉里面所有的几何、资产、材质、光；这一节的几条、叙事里的交互和 Z 范围要动，属于「先问」（§8）。

## 5. 美术和场景的归属

画面的设计和制作都归你（Roma 2026-11-11 授权，2026-11-14 扩大为场景设计完全自主）。流程见 §8。Eva 已经交的 Lulu 和小狗（`Assets/Art/Incoming/`，分支 `dev/art-wip`）可以用，也可以重做，她不会再交新模型。

**做一个物体的顺序**（单个资产你自己定，不用逐个问 Roma；花费算在你报过的那一批里，见 §8.1）：
1. **先找现成的。** 免费素材库（要 CC0 或明确可商用）、已有的资产、生成工具自带的库。找到合适的就用，登记来源和许可证。
2. **没有就出设定图。** 按 `Docs/art/PROMPT_KIT.md` 4.2 的模板，带上这个场景的锚点图，多出几张。存在 `../../01_source/generated/assets/<资产 ID>/`（不进仓库）。**你自己挑**：对着锚点图和 `TASTE.md` 选最合适的一张。
3. **图生 3D。** 走 API 还是网页，看 `PROGRESS.md`「现状」里哪一份余额有钱。
   - **API：** `python Tools/tripo.py image <设定图> --out ../../01_source/generated/assets/<资产 ID>/<资产 ID>`：先出报价，加 `--yes` 才花钱，出 GLB 和 `.task.json`（任务号、参数、花了多少）。
   - **Studio 网页：** 上传设定图，关掉 PBR（没有这个开关就记下来），**点生成之前先看页面上显示的点数，和你估的数对不上就不点**，生成完记下花了多少、剩多少。下载的文件会落在 `C:\Users\romal\Downloads`，移到 `../../01_source/generated/assets/<资产 ID>/`。浏览器操作要小心：一次只做一个资产，每一步截图确认，页面卡住或选项对不上，试两三次不行就停下来告诉 Roma。
4. **转 FBX 并整理。** 有 API 点数时：`python Tools/tripo.py convert <任务号> --pivot-bottom --out Assets/Art/Generated/<类别>/<类别>_<名字>_v1.fbx --record ../../01_source/generated/assets/<资产 ID>/convert.task.json --yes`。没有就在 Studio 里导出 FBX，或用 Blender 命令行转。还不符合规范（正面朝 +Z、尺寸 1 单位 = 1 米、轴心在底面中心）就用 Blender 命令行改。要骨架的角色先检查能不能绑（`rig-check` 免费），再绑骨、套动作。
5. **看。** 用 §3 的「看单个模型」和「在游戏里看模型」，再把游戏截图和锚点图并排看，按 STYLE.md 第 6 节检查剪影。**出来的不对，换一张设定图重来，不要在 Blender 里一点点救。**
6. **登记。** 在 `Docs/art/ASSETS.md` 底部的「来源登记（手写）」加一行：资产 ID、来源（免费库的链接和许可证，或设定图路径加 Tripo 任务号或任务页面链接）、一共花了多少。

**贴图和材质**用 CC0 材质库，不手写程序贴图，除非是着色器效果本身（水、天空、荷叶的透光）。生成的模型不用它自带的材质，换成本项目的着色器，贴图只当固有色用（`PAINTERLY_RECIPE.md` 2.7）。着色器和特效按 §0.3、§0.5 做。

**旧的程序化资产脚本。** `Tools/blender/` 下做单个资产的脚本（`river/lotus_leaf.py`、`hall/robot.py`、`library/bookshelf.py` 等）和它们生成的 FBX、`Tools/build_assets.py` 是旧流程留下的草模。保留到被生成的资产替换为止，不再新增、不再扩写。**搭场景的脚本不在此列**：`river/scene_layers.py` 这类仍然是正式做法，继续写、继续改。

**每个物体都是独立资产，方便以后批量替换**（Roma 2026-11-11 要求，仍然有效）：
- 一种物体 = 一个资产：一个 FBX（`Assets/Art/Generated/<类别>/<类别>_<名字>_vN.fbx`）加一个同名 Prefab（`Assets/Lulu/Prefabs/<类别>/<类别>_<名字>.prefab`，Prefab 名字不带版本号）。机器人、小狗、Lulu、书、书架、荷叶、荷花、柱子、船、风滚草、石头、萤火虫的光，哪怕只用一次也一样。
- 场景里只放 Prefab 的实例，不放裸 Mesh，不在场景里直接拼几何体。散布的东西（草、花、荷叶、几百个机器人）也是按 Prefab 引用来实例化。
- 所有资产统一规范：1 单位 = 1 米；轴心在底面中心（角色在两脚之间）；正面朝 +Z；名字只用小写英文和下划线。生成出来的模型要先改到符合这几条，才能原地替换。
- 替换的方法：换掉 Prefab 里引用的 FBX（或者把新 FBX 存成同一个文件名），所有场景里的实例一起变。不要用「删掉再重新摆」的方式替换。
- 资产表 `Docs/art/ASSETS.md`：上半张（资产 ID、Prefab、FBX 版本、三角形数）由 `Lulu/Art/Sync Generated Assets` 自动重写，不要手改；下面手写的两张表要你维护：「用在哪里、多少、状态」和「来源登记」。每加一个资产或换一个版本，都更新。
- 编辑器菜单 `Lulu/Art/Replace Asset…`（`AssetTool.cs`）：选一个资产 ID 和一个新 FBX，自动更新 Prefab、资产表，并在 Logs 里列出受影响的场景。batchmode：`bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.AssetTool.ReplaceFromArgs -assetId <ID> -fbx <Assets/…fbx>`。
- 某个场景一旦被 Roma 手工布置过，就在 `Docs/DECISIONS.md` 的「手工场景」里登记（让 Roma 登记）。登记过的场景，`SceneBuilder` 不能再重建它，你改它只能用增量的编辑器脚本。

**角色**（Lulu、小狗、白色机器人、小禾的投影）：优先用现成的绑骨和免费动作；不够再用 Blender 补。Lulu 身高 1.1 米，小狗 0.5 米，一切按这个搭。每个角色都要在三个距离（特写、默认镜头、远景）各截一张图检查剪影。

**场景**：画面先在 Blender 里搭好、渲图，对着目标图自评通过了再搬进游戏。Blender 场景脚本放 `Tools/blender/<空间>/scene_*.py`，场景文件存在仓库外 `../blender_river/` 一类的目录（Roma 可以直接打开看），场景里摆的是生成出来的资产。灰盒由 `SceneBuilder` 生成，用来定位置和尺度，不是最终画面，搬进游戏时按上面的 Prefab 流程替换。地形这类不适合图生 3D 的东西，在 Blender 场景里搭。

## 6. 音频

- **音乐：Roma 用 Suno 自己出，你只留 Placeholder 和接入点。** 不生成、不挑、不改音乐，也不新写合成音乐。
  - 接入点：`Assets/Lulu/Resources/Music/<层名>`，名字对上就自动替换对应的合成层（完整清单在 `MusicDirector.Define`）；主旋律 MIDI 在 `Resources/Theme/theme_notes.txt`。
  - 现有的合成层和临时主题（`Synth`、`SynthEngine`、`bed_d/e/f`）原样留着当占位，直到 Roma 的真素材到位。
  - Suno 的交接材料：音乐说明文档 https://claude.ai/artifact/TrmFGBDLxtZ9AkbopMHtxv（提示词、21 个 stem 层、交付规格），候选放 `../../01_source/music/{theme_candidates,stems,one_shots,voice}`，`../../01_source/music/audition.bat` 用 `-audition` 试听。Suno 的下载菜单在自动化下点不开，要 Roma 自己点。
- **音效：用 CC0 音效包，不再写新的合成音效。** 文件放进 `Assets/Lulu/Resources/Audio/<名字>`，名字和 `Synth.cs` 对齐就自动替换合成版。叙事里所有声音 cue 的触发点都在代码里留好。
- **人声：**「Lulu。」是全片唯一一句人声，不出字幕。用便宜的专用配音模型，不走视频模型（§0.4）；Roma 选 take，放 `Resources/Audio/lulu_voice`。
- **第五章摔倒后是绝对静音**：所有 AudioSource、UI 音效、环境音都归零，直到玩家按左键（〔L04〕，已有测试，别删）。
- `DECISIONS.md`：这一阶段不做音乐，先做完整的视觉版。

## 7. Git

- 分支、提交、推送、打 tag（`m1`、`m2`……）和更新 PR，按 Roma 的要求做，不自己合并；提交信息里写叙事题号。当前在哪个分支、开着哪个 PR，看 `PROGRESS.md`「现状」。
- 不直接推 `main`，不 force push，不改别人的分支。
- `Builds/`、`Logs/`、`Library/`、`.env` 不进 Git。
- **这台机器上 git 会写坏对象**（Unity 退出后的几分钟里尤其多，DECISIONS_LOG 36）。仓库本地设了 `core.compression 0` 来规避，不要撤掉。**每次提交后跑 `git fsck --no-dangling`**，坏了用 `python Tools/git_repair_blob.py` 修。
- 提交的做法：提交信息写进 `Logs/commit_msg.txt`，`git commit -q -F Logs/commit_msg.txt`。
- 一人一个分支，每个空间一个场景文件，各改各的（见 README「Working together」）。

## 8. 工作方式：谁定什么，一个场景怎么做

### 8.1 权限表

| 档 | 哪些事 | 怎么做 |
| --- | --- | --- |
| **自己定** | 一个场景的整个设计和搭建：构图、层次、配色（在这个场景的色系里）、资产清单、每个资产的造型和选哪张设定图、怎么摆、光、空气、镜头的姿态、着色器和后处理的做法和参数、用 API 还是网页、技术上的取舍、报过的那一批以内的花费 | 直接做。在 `DECISIONS_LOG.md` 记一行（日期、问题、选了什么、为什么、想改回来动哪里）。场景做完时一起汇报，不逐条问 |
| **先问，等回复** | 推翻重做一个现有场景（提案见 8.3 第 1 步）；改叙事；改架构（§4、TECH_PLAN）；超出已报数字 125% 的花费；不采纳 Roma 的一条「要求」；新增 package 或软件；砍内容；提交、推送、打 tag、开 PR | 一次问清楚：问题、你的推荐、另一个选项、各自的代价。等他回复再动这一项，其他不依赖它的事接着做 |
| **绝对不做** | 删除仓库以外的任何文件；删除或覆盖 Eva 的文件和登记过的手工场景；推 `main`、force push、合并 PR、改别人的分支；改 Unity 版本；砍掉「永不砍」清单（Plan v4 §05）里的任何一项 | 碰到就记下来，留给 Roma |

**预算（Roma 2026-11-14 定的）。** 按批报，不按张问：
- **花钱之前说一声**：把要做的事凑成一批（比如一轮场景概念图、一个场景的全部资产），估出这一批的总花费（几张图、几个模型、大约多少点或多少钱），一次报给 Roma。不要每张图、每个模型问一次。
- **说完就可以开始**，不用等他回复。他说停或者改，就照做。
- **过程中自己记账**：每花一笔，对一下这一批的累计。**实际花费不能超过报的数字的 125%。** 快到这条线了还没做完，先停，报「已经花了多少、还差什么、还要多少」，这一次要等他回复。
- **做完报数**：这一批实际花了多少、和估的差多少、这个场景累计多少、余额多少（写进 8.4 的【花费】）。
- 没有报过的花费不发生。要做的事超出了报的那一批的范围（多一轮、多几个资产），是新的一批，重新报。

### 8.2 怎么读 Roma 的话

他说的话分四类，处理方式不同。分不清是哪一类时，**按「要求」办**，并在汇报里写一句「我把这句当作要求」。

| 类 | 怎么认 | 怎么办 |
| --- | --- | --- |
| **要求** | 「要」「不要」「必须」「一定」「应当」；写进 `DECISIONS.md` 的；对着画面指出的具体问题 | 按原话逐条落实，汇报里逐条对应「你说了什么 → 我做了什么」。做不到或者认为不该做，属于「先问」 |
| **建议** | 「我觉得」「可以」「不如」「也许」「你可以参考」 | 认真考虑。采纳或不采纳都行，但汇报里要有一句理由 |
| **参考** | 图片、视频、别的游戏 | 只借他点名的那一面。没点名的，默认只借镜头和颜色，画风永远是绘本厚涂 |
| **否定** | 「不好」「很糟糕」「没达到预期」「不对」 | 这一版作废。先弄清楚为什么（问一句，或对照 `TASTE.md`），把原话和原因记进 `TASTE.md`，**从上一个被认可的状态重新做，不在被否的版本上微调** |

他每说一句和画面有关的话，当场记进 `TASTE.md` 第 1 节。

### 8.3 一个场景的四步

一次只做一个场景。做哪个场景由 Roma 定，没说就按章节顺序接着做。

**第 1 步 · 审视现状（挑剔地看）**
- 出包，把这个场景现在的样子截图（进场、中段、关键时刻、离场），和目标图并排，按 `TASTE.md` 第 5 节的自评表打分。
- 结论三选一：**保留**（24 分里 20 以上、没有 0 分项）、**局部改**（结构对，个别项不行）、**推翻重做**（结构不对，或 0 分项在第 1 到 5 项里）。
- **推翻重做要 Roma 批准。** 提案写清楚：哪里不好看（截图上指出来，对应自评表的哪几项）；打算换成什么（一两句方向，不用细节）；保留什么（玩法、交互、Z 范围、哪些代码）；要丢掉什么；预计花费和要几轮。
- 不要因为心疼已经做的东西而选「局部改」。拿不准在「局部改」和「推翻」之间，就提推翻。

**第 2 步 · 概念图打分（Roma 定方向的地方）**
- 读 Roma 给的参考图和说明，按 `PROMPT_KIT.md` 出一轮场景概念图：**每轮 8 张起**，每张在一个维度上真的不同。先报这一轮的花费。
- 你先自评打分并写下来，再把联系表给 Roma，请他每张打 1 到 5 分。两边的分记进 `scores.md`，差得多的记进 `TASTE.md` 第 6 节。
- 按他的最高分和他的话出下一轮，直到他说可以了。**没有轮数上限，以他满意为准。**
- 通过的那张存成 `Docs/art/reference/target_<场景>_final.png`，它是这个场景的目标图，也是这个场景所有资产的锚点图。
- Roma 已经给了目标图、也明说不用再出概念图的场景，跳过这一步。

**第 3 步 · 自主搭建（你全权负责）**
- 从目标图倒推：这张画面由哪些层、哪些资产、什么光组成。列出资产清单，把这一批的预计总花费报给 Roma（§8.1）。
- 资产按 §5 做，场景先在 Blender 里搭，渲图和目标图并排、自评、改，循环到自评通过；再搬进 Unity，出包、截图、和目标图并排、自评、改，循环到自评通过。
- 这一步里的所有决定都是「自己定」，不停下来问。只有碰到权限表「先问」那一档才问，而且问的同时接着做不依赖它的部分。
- 每完成一个阶段（资产齐了、Blender 画面过了、搬进游戏了）在 `PROGRESS.md` 的接力段写几行，防止会话中断后丢进度。
- 同一个问题试了三种办法还没解决：在 PROGRESS 里标「卡住」、写清试过什么，做别的部分，汇报时提出来。

**第 4 步 · 对接（Roma 验收）**
- 自评通过以后才汇报。用 8.4 的格式。
- 他的意见按 8.2 分类、记进 `TASTE.md`、落实、再汇报。
- 他说通过，才进下一个场景。通过的场景在 `PROGRESS.md`「现状」里标出来。

### 8.4 汇报的格式

每次向 Roma 汇报都用这个结构，短，先说结论：

```
【结论】一句话：做到哪了，要他做什么（看图 / 打分 / 回答一个问题 / 不用做什么）
【给你看的】截图或联系表的路径，和目标图并排的那张放第一
【你上次说的 → 我做的】逐条对应（没有上次意见就省略）
【我自己定的】最多五条，每条一句理由；其余在 DECISIONS_LOG 第几条
【自评】总分 /24，最弱的一项是什么
【花费】这次、这个场景累计、余额
【没验证的】哪些只是看了截图、没有真人试过，或者根本没跑
【需要你定的】合并成一组，每个问题带我的推荐；没有就写「没有」
```

不要把过程、试错和技术细节写进汇报，那些在 PROGRESS 和 DECISIONS_LOG 里。

### 8.5 无人值守

只有 Roma 明说「一路执行到尾」「整夜跑」这类话才进入。区别只有一条：「先问」那一档的事不停下来等，改成**不做这一项、记下来、做别的**（推翻重做、改叙事、超预算、提交推送，都留到他回来）。拿不准时按这个顺序取舍：「永不砍」清单 → `DECISIONS.md` → 叙事执行版 → 美学和 `TASTE.md` → 进度。环境出问题（Unity 许可证、Blender 打不开）重试一次，还不行就记下来，先做不需要它的任务。整夜用的脚本在 `Tools/cli/`，内容已经旧了，用之前先对照这个文件更新。

## 9. 两条创作底线（来自 proposal，仍然有效）

- 别让他聪明：Lulu 不说话、不反思，人性体现为笨拙和慢半拍。
- 别解释：人类去哪了、Lulu 是什么、她在不在，游戏里一律不说。

## 10. 体验要像《风之旅人》

不是玩法像，是玩起来的感觉像。每做一个功能、每调一个数，都拿这几条来检查：

- **一个永远看得见的目的地。** 白塔就是《风之旅人》的山。玩家任何时候抬头都知道往哪走，不需要地图、箭头、任务提示。引路只靠地形、光、塔、橘色萤火虫和小狗。（河的前半段是 `DECISIONS.md` 里写明的例外：荷叶封顶，看不到塔，让塔重新出现成为一个事件。）
- **没有文字，也看得懂。** 新东西第一次出现时，用镜头、光和声音告诉玩家它重要：走近会发光、Lulu 的手会抬起来、镜头会轻轻推过去。全片只有一次 `Hold RMB · Listen`。
- **不惩罚。** 没有死亡、没有血条、没有倒退。调音失败只是声音飞回去，再走过去就能重来。玩家不会因为犯错而焦虑。
- **身体的感觉要好。** 走路有分量但不拖沓；小跑要轻快；转镜头要顺滑、有一点惯性；Lulu 的动作要比按键慢半拍地「跟上」，像一个小孩。身后的绿痕、脚印、随步子飘动的萤火虫队列，都在告诉玩家「你在这里，你走过了」。
- **画面在呼吸。** 风一直在吹，东西一直在慢慢动（STYLE.md 第 5 节）。玩家停下来什么都不按，画面也是活的，也值得看。
- **张弛交替。** 每章都有一段安静的走路和一个「哇」的时刻：坡顶看到图书馆和塔、书页飞起、荷叶散开塔第一次露出来、飞驰冲向塔、音乐厅的压迫、塔顶冲出云层。安静的那段不要塞东西，让它安静；「哇」的时刻镜头要慢、要给足时间。
- **小人物，大世界。** 「哇」的时刻，Lulu 在画面里很小，世界很大。
- **陪伴。** 小狗就是那个同行的人。它会跑在前面回头等、会对声音转耳朵、会在 Lulu 停下时坐下。第四章它缩到脚边发抖、第五章它停在台阶上，玩家要能感觉到失去它。
- **一口气。** 不切镜头、不加载、不存档、不跳出菜单。从第一帧到最后一帧是一段连续的旅程，结尾回到开头。

验收方法：每做完一章，把这一章的 autopilot 截图按时间顺序排成一张联系表（`Docs/shots/<章>_flow.jpg`，用 `Tools/contact_sheet.py`），对照上面每一条写一句话。哪一条没做到，就是下一条任务。
