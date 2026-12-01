IN_PROGRESS · 接手先读 `CLAUDE.md` 的「每次开工先读」。2026-11-12：第一幕按新美术说明做了第一步，Roma 看过，剩下的问题他说先搁置；河按新说明在游戏里做的一版 Roma 否了，改成先在 Blender 里定画面（`Docs/shots/river/m_blender_layers_*`），**等 Roma 看**；叙事改了（第三章撞船、水下、圣水池），代码还没跟；仓库设了 `core.compression 0` 规避 git 写坏对象

# PROGRESS

第一行是给 `Tools/cli/run_overnight.ps1` 看的：写上 `ROUND_DONE` 这一轮就结束。

## 现状（会过期的事实都写在这里，每次收工更新；`CLAUDE.md` 里不写这些）

**更新于 2026-12-01 夜：最新的现状写在接力段第一条（分支、流程、Eva 在做结局、等 Roma 验收的九条）。** 以下是 11-17 的旧内容。**下面这一段和「等 Roma 的」是 11-14 写的，已经过时；以这一行下面的两张表和接力段 11-16 的几条为准。** 新流程已经在河上走完一遍；河有锚点图 `target_river_final.png`；Tripo Studio 余额 15050；11-16 的改动 11-17 已提交，`cli/build` 上的提交都没推送。

**两个会话同时在跑（2026-11-17 起，Roma 定的）。** 会话 A 管图书馆、音乐厅、塔三个场景（第 1 轮概念图在等 Roma 打分）；会话 B 管荒原（第一章）的重做或细修。规则：
- **会话 B 先只做 §8.3 第 1、2 步**：用现有的 `Builds/Lulu/Lulu.exe` 截图审视现状、出概念图打分、Blender。**不跑 Unity batchmode（编译、重建场景、测试、出包都不跑）**，因为同一个工程一次只能开一个 Unity，`Builds/Lulu/` 也只有一份。到第 3 步要进 Unity 时，先停下来问 Roma 怎么排（排队，或者开 git worktree）。
- 会话 A 在会话 B 截图期间不出包，要出先问 Roma。
- **Git 的写操作只由会话 A 做**（提交、推送）。会话 B 不提交。
- 记录：会话 B 只写荒原自己的接力段（标「荒原 · 会话 B」）、`01_source/generated/scenes/desert/`；`TASTE.md` 只往第 1 节末尾追加，`DECISIONS_LOG.md` 只往末尾追加，不改已有的行。「现状」和下面的状态表只由会话 A 改。
- 花钱各报各的批，报价时写明是哪个会话。
- 荒原以外的东西（`SceneBuilder.Spaces.cs` 里别的空间、河的着色器和脚本）会话 B 不改。

**规则刚换过，还没有按新流程做过任何一个场景。** 2026-11-12 到 14 把项目规则重写了（`CLAUDE.md`：角色、权限表、一个场景四步走；新增 `Docs/art/TASTE.md`、`PAINTERLY_RECIPE.md`、`PROMPT_KIT.md`；旧文档进了 `Docs/archive/`）。这几天只动了文档和 `Tools/tripo.py`，游戏代码没动。

| 项 | 现在的情况 |
| --- | --- |
| 分支和 PR | `cli/build`，PR #6（到 `main`）开着，正文过时（截至 11-11 的交接文档） |
| 没提交的改动 | 11-12 到 14 的全部文档改动、`Tools/tripo.py`、`.env.example`、`.gitignore`、`Docs/archive/` 的移动。**等 Roma 说提交** |
| Tripo | API 余额 0；Studio 网页 15200 点（11-14 Roma 的截图）。**现在走 Studio 网页。** `Tools/tripo.py` 只验证过查余额和报价；Studio 里有没有关 PBR 的开关还没看 |
| Gemini 出图 | `Tools/gemini_image.py` 能用（11-11 出过 12 张）。`PROMPT_KIT.md` 的新写法还没出过图 |
| Suno | Pro，每月 20 次下载，11 月已用 6 次（截至 11-04）。这一阶段不做音乐 |
| 锚点图 | 没有任何场景有 `target_<场景>_final.png` |

| 场景 | 状态 |
| --- | --- |
| 荒原（第一章） | 坡顶的淡金色版 Roma 11-11 通过。11-12 按新说明加了日出前的蓝色进场、远山、色团风沙、全屏厚涂滤镜，Roma 看过，剩下的问题他说先搁置（见下面接力段） |
| 图书馆（第二章） | **11-16 开始。** 游戏里是灰盒（白书架、硬边）。第 1 轮概念图在出 |
| 河（第三章） | **MVP 做完，先放下（Roma 11-16：「这个部分可以先 mark done，我们得同时开始推进别的场景了」「以后有时间再 refine（还没有完成）」）。** Blender 画面是 MVP 通过版（`Docs/shots/river/approved_20261116_*.png`）；游戏里搬了第一趟（圆叶、叶下的暗、避让穿插），第二趟在收尾。以后有空再修的清单见接力段 11-16。叙事改了（撞船、水下、圣水池），代码没跟 |
| 塔脚、音乐厅（第四章） | **11-16 开始。** 游戏里是灰盒（灰白剪影的机器人、灰色看台）。第 1 轮概念图在出 |
| 塔（第五章）、尾声 | **11-16 开始（塔）。** 游戏里是灰盒（深蓝里的灰色方块台阶）。第 1 轮概念图在出。尾声排在后面 |

**2026-11-14 清过一次文件。** `Logs/` 只留了 `run_20261112_riv5`、`run_20261112_dawn5`、`run_20261111_river7`，其余自动通关的文件夹都删了；`Docs/shots/` 只留当前版和通过版（河的 a 到 n、荒漠的 a、b、d 删了，o 改名 `current_*`，e_dawn 改名 `current_*`），各章联系表和 `keyframes/` 移到了 `Docs/archive/shots_2026-11-11/`。**下面旧段落里提到的这些路径大多已经不存在**，要看旧图从 Git 历史里取。

**扁平画法已经是全片出图的画风（11-14）。** Roma 看了换上生成荷花的 Blender 河，说「看起来不错，继续」；我把它当作他之前那句「blender 模型也好的话，也 apply 到别的图上」的条件满足了，改了 `Docs/art/PROMPT_KIT.md` 第 1 节的风格块，并规定每条提示词都带 `target_river_final.png` 当画风样本（只取笔触，不取构图）。已经做过的场景（荒原）没有动；别的场景还没按新风格块出过图。`CLAUDE.md`「美学」一节的文字还是「绘本式的数字厚涂」，没有写扁平，要不要写进去等 Roma 定。

**等 Roma 的：**
2. 河的 Blender 第四版看了没有、怎么样。
3. `TASTE.md` 第 4 节两处「我的理解」对不对（细节指什么、丰富指什么）。
4. 新流程从哪个场景开始。
5. 旧的事：时长（自动通关约 24 分钟，目标 38）、片尾名单、`Docs/PLAYTEST_ASKS.md`、仓库外两个留下的文件（`C:\Logs\previews\` 下）删不删。

**下一步（Roma 定了场景以后）：** 按 `CLAUDE.md` §8.3 第 1 步审视这个场景的现状，给出保留、局部改还是推翻重做的结论。

## 接力段（下一次会话从这里读）

**2026-12-01 · 封面图：出了第一版，等 Roma 看**

- 成品 `05_deliverable\itch_promo\lulu_cover.png`（3840×2160）。底图是 Roma 点名的 `itch_photos\lulu_04_meadow_leap.png`，片名 `LULU`（Quicksand，字重 500，深蓝紫）排在天空正中，红花的花瓣按颜色抠出来压在字前面。
- 重出：`C:/Users/romal/anaconda3/python.exe Tools/film/cover_title.py <底图> <输出> [--size --cy --cx --tracking --weight --color --front]`。
- **第二版（Roma 点名的脸部特写，背景换云海）**：`05_deliverable\itch_promo\lulu_cover_face.png`。标题现在是 Quicksand 占位，**等 Roma 给他做的 LULU 字的原图文件**（聊天里贴的那张没落到盘上），拿到后在 `Tools/film/cover_layout.json` 的 `title` 里写 `"image": "<路径>"` 重跑即可。人物参考截图十张在 `itch_promo\lulu_character\`。
- 抠图的做法：`-film` 计划里静帧加 `"matte": true`，同一帧多存 `<名字>_solo.png`（只留 Lulu 和滑翔花的 Renderer）和 `<名字>_empty.png`（全关），两张相减就是遮罩（`ShotCapture.GrabSolo`）。实例化画的草不是 Renderer，两张里都有，所以花茎穿过草的那一段减不出来，`cover_compose.py` 用 `stem_fit` 把茎的两条边拟合成曲线重画。
- 重出：`Lulu.exe … -ch1-end -film … -film-plan Tools/film/stills_cover.json`（人物）和 `stills_cover_plate.json`（背景），再 `C:/Users/romal/anaconda3/python.exe Tools/film/cover_compose.py Tools/film/cover_layout.json`。layout 里引用的是 `Logs\run_20261201_cover3`、`cover4` 的帧，清 Logs 前先重拍或挪走。

**2026-12-01 · itch 的十张截图和三版预告片：做完，等 Roma 看；结局合并后要重出带 wip 的那几样**

- 成品在仓库外：`05_deliverable\itch_photos\`（`lulu_01…10_*.png` 3840×2160、`lulu_contact.jpg`）和 `05_deliverable\itch_video\`（三版 `lulu_trailer_v*_silent.mp4`、`check\` 每版的抽帧联系表、`src\` 用到的素材段）。
- **带 wip 的（Eva 的结局合并后重出）**：截图 `lulu_10_lake_night_wip.png`；预告片 v2 的最后一段 `c5_dunes_wip`。v1、v3 没有用结局。预告片都没有拍湖（不剧透最后的画面）。
- **没有声音**：帧是按固定时间步长离线录的，游戏的声音没录；三版都只有 `_silent`。
- 工具（`Docs/FILM_TOOLS.md`）：`-clean`（不画任何 UI、运行时关测试光球）、`-shot-scale N`（按 N 倍重新渲染）、`-film "<绝对目录>" -film-plan "<绝对 json>"`（跟着自动通关按章节时间、节拍或收集事件拍静帧和连续帧）、`-film-survey <秒>`（三个预设机位撒候选）。
- 计划和脚本都在 `Tools/film/`：`stills_itch.json`（截图机位）、`itch_select.json`（入选）、`export_itch_photos.py`；`clips_ch1/3/4/5.json`（素材段）、`assemble_clips.py`（帧 → mp4，核对帧数后清帧）、`trailers.json`（三版的剪法）、`cut_trailers.py`、`video_sheet.py`（每秒抽一帧的联系表）。
- 重做的顺序：出包 → 每章跑一次 `-film`（第 1、3 章从头跑，第 3 章要从头才有落水；第 4、5 章用 `-chapter N`）→ `assemble_clips.py <那一趟的 film 目录>` → `cut_trailers.py Logs\trailer_src <输出目录>`。导出和剪辑脚本都不覆盖已有文件（`cut_trailers.py --overwrite` 才覆盖），重出前先把旧文件挪走或换输出目录。
- 坑：`afterSeconds` 是进入那一章以后的游戏秒，每趟会差一两秒；低机位远景（orbit dist 9 height 1.2）在第一章坡上有时钻到地面下，草甸用游戏自己的镜头；4K 下河里近处的茎看得出贴图马赛克；`Logs\trailer_src\`（约 1.2 GB）是草稿，用到的段在成品目录 `src\` 里有一份。

**2026-12-01 夜 · 整合和检查（Roma 的九条，无人值守一轮）：做完，等 Roma 早上验收**

- 现状：分支 `cli/build`，PR #7 到 `main` 开着没动。流程 草甸（`-chapter 1`）→ 荷花河（3）→ 峡谷（4）→ 夜沙漠的湖（5）。Roma 的九条原话在 `TASTE.md` 第 1 节最后一行，我定的事在 DECISIONS_LOG 90 到 94。
- **Eva 12-01 夜里在做结局（夜沙漠的湖），早上会交一个分支。这一轮没有改她的文件**（`Chapter5NightDesert.cs`、`NightDesert*.cs`、`NightSand*`、`LuluNightDesert*`、`50_NightDesert.unity`）。会波及那一章画面的全局改动：镜头的平滑、声音的光、萤火虫的光晕。合她的分支时注意 `SoundGarden.cs`、`MethodRhythm.cs`、`Autopilot.cs`、`GameFlow.cs`、`GameUI.cs` 这几个我们改过的共用文件。
- **镜头**（`Player/CamFeel.cs`，在 `Tuning.camFeel`；`LuluCamera.cs`、`PostFX.cs`、`CalibrationManager.cs`、`AlpineDirector.FollowPose`）：调参不用出包 `Lulu.exe -camfeel "<绝对路径 json>"`（存盘即重读，`-camfeel-dump` 写出模板）；`-cam-legacy` 回到旧行为。录连续帧：`-camshots "<绝对目录>" -ch1-end`（或 `-chapter 1/3/4`），加 `-camshots-collect` 录收集那一刻（只在走路时）。做法和出处在 `PAINTERLY_RECIPE.md` 第 12 节。
- **声音的光和萤火虫**（`SoundGarden/SoundLightFx.cs` 在 `Tuning.soundLight`，`SoundLight.cs`，`Resources/Shaders/LuluSoundLight*.shader`、`LuluFireflyGlow.shader`；`SoundSource.cs`、`SoundGarden.cs` 的 beacon 和测试光球、`MethodRhythm.DrawSoft`、`PalmDraw.SoftRing`、`FireflySwarm.DrawGlow`）：`-lightfx "<绝对路径 json>"` 调，`-light-legacy` 旧画法，`-lightshots "<绝对目录>" -chapter 1` 录四段连续帧。Eva 的测试光球代码和 `TestOrbs` 默认值没动，`overTestOrbs` true 时在同一位置画新的光。
- **开始页面**（`UI/StartMenu.cs`，`GameUI.OpenSettingsFromStart`、`GameUI.StartButton`，`GameFlow.Start`）：不带测试参数或带 `-autopilot` 从头开始时出；`-no-start-menu` 跳过；截图 `-start-menu-shot "<绝对目录>"`。片名开关 `StartMenu.ShowTitle`（false）。
- **空气墙**（`Chapter1Wasteland.BuildFloorSkirt`、`WallReach`、`WallSegOk`；键 `unity.ch1.wallOut / wallMaxSlope / wallDropTol / wallGuard / floorSkirt*`，说明在 `ALPINE_UNITY.md`「地面裙边」）：`-ch1-walltest "<绝对目录>"` 现在是 33 处撞墙加 22 处「草地不该被挡」，结果在 `walltest.txt` 头四行。
- **文字开关**：`Tuning.showSoundNames`（默认 false）；`Lulu.exe -sound-names` 临时打开。只有 `MethodRhythm.ShowName` 读它。
- **白荷叶**：DECISIONS_LOG 94。`Tools/diag/stale_overrides.py`（只读，数各场景失效的 Prefab 覆盖）、`remap_overrides.py <工程根> dbbb312~1 [--yes]`（把场景里的旧 id 换成新的，**没执行过写入**）。下次谁再跑 `Lulu/Art/Sync Generated Assets` 还会坏一次，`AssetTool.cs` 该改成原地换 mesh。
- **打包**：`BuildTools.ApplyPackaging`（出包前自动调）设图标、关 Unity 启动画面；`python Tools/package_playtest.py <日期>` 打 `Builds/Lulu_playtest_<日期>.zip`（已存在就停下，不覆盖）。
- 对比图的工具：`C:/Users/romal/anaconda3/python.exe Tools/diag/shots_compare.py <旧目录> <新目录> <前缀> <绝对输出，不带扩展名> [--fps 60] [--csv] [--crop x0,y0,x1,y1]` 出并排 mp4、帧条和曲线；`Tools/diag/pair_sheet.py` 拼前后对照。
- **没做、没验证的**见汇报；最要紧的三件：真人没试过镜头手感（`PLAYTEST_ASKS.md` 末尾）；厚涂滤镜和细草在镜头转动时的闪没有修；`Builds/` 里的旧试玩包和旧整包（`Lulu_before_*`、`Playtest/`、`Lulu_playtest_20261111.zip`）没有删除命令可用，没删。
- 坑：新 `.cs` 多的时候出包日志里会先出现一批过时的 `error CS0246`，以最后一行 `[Lulu] build ... 0 errors` 为准；EditMode 测试里 `PalmDraw` 没有 `Awake`，材质是空的。

**2026-12-01 · 第一幕的谷边和花色、空气墙、溪流的波纹（单独的会话）：做完，等 Roma 验收**

- Roma 11-30 的三条原话和 12-01 的一条在 `TASTE.md` 第 1 节最后两行；做法和怎么改回去在 DECISIONS_LOG 87、88、89。
- **第一幕花草**（`AlpineFlora.cs` 重写、`AlpineDirector.cs`、`AlpinePetal.shader`）：遮罩软边、边外三层的过渡带、碰撞体以外用高度图取高、四个调色板（粉、白、黄、淡紫）成片成带并沿路线分区。键都在 `Docs/ALPINE_UNITY.md` 2.2a。调参不用出包：`Lulu.exe -ch1-end -ch1-lookshot "<绝对目录>" -alpine-tune "<绝对路径 json>"`；批量拍 `python Tools/alpine/run_lookshots.py <exe> <输出目录> [--tune x.json] [--only 机位,机位]`，机位在 `Tools/alpine/cams/`（13 个，`python Tools/alpine/make_cams.py` 按 s 和 side 生成）。回到旧样子：`Tools/alpine/ch1_flora_legacy.json`。
- **空气墙**（`Chapter1Wasteland.BuildWalls`，运行时生成，不用重建场景）：311 段围成一圈，`Leap` 时关掉。看墙线：`-alpine-tune Tools/alpine/ch1_wall_debug.json`；自动撞墙测试：`-ch1-walltest "<绝对目录>"`（29 处全部挡住）。保险网（掉 25 米瞬移回去）原样留着。**Roma 说的是「暂时」「先」，谷边别的做法等他提，不主动再提。**
- **水的波纹场**（`WaterRipples.cs`、`LuluWaterRippleSim.shader`、`LuluWaterRipple.hlsl`；`LuluWaterPass.hlsl`、`LuluGorgeWater.shader` 读它；`BoatWater.cs` 的 `field` 一组参数）：桨、船身、茎、跳鱼往一张跟着船走的高度场里按，水面读坡度。调参不用出包：`-boatfx "<绝对路径 json>"`（存盘即重读）；录连续帧 `-autopilot "<绝对>" -chapter 3 -boatshots "<绝对>/boat"`，加 `-boatshots-field` 多存一套灰度的高度场。`GrooveSwell`（流体律动）没动。
- 对比图：`Docs/shots/desert/compare_20261201_edge.jpg`、`compare_20261201_color.jpg`，`Docs/shots/river/compare_20261201_ripple.jpg`、`.mp4`、`_top.mp4`（左旧右新；旧 = 改动前的整包 `Builds/Lulu_before_20261201/`，验收完可以删）。拼图脚本 `Tools/diag/compare_20261201.py`。
- **我自己看下来还弱的**：① 岩脚的石头在画面里基本看不到，草和岩石仍是一条比较实的交线；② 花成片以后，有的机位里一种颜色占满（s180 没有粉、崖尖的土丘没有粉），嫌散或嫌整都只调 `unity.flora.patch_contrast`（现在 3.0）；③ 草甸段（s 0–150）花仍然很少，没有单独提草甸段花密度的键；④ 清晨淡紫偏蓝；⑤ 水的亮带压得很低，波纹主要靠暗带读，远处和逆光处偏淡；⑥ 河的截帧里右上角出现过一个大的白色光斑，我判断是 Eva 默认开着的测试光球飘到镜头前（旧包同一段也有那个光球），没动它。
- **没验证的**：真人没试过墙和划桨；高度图取高的植株没有贴地逐处查；别的 `Lulu/Water` 水面（塔下的水池等）上新加的缓波没看过；帧时间没和旧包比过；自动通关在峡谷 (121.6, 4.8, 1176.5) 仍有一次 `STUCK`（合并 Eva 分支后就有，自己挤过去了，没查）。
- 坑：**Bash 命令里不能出现反引号**（这次有一条 `python -c "..."` 里带了反引号的文本，shell 把反引号里的文件名当命令去执行了；查过没有文件被改坏）。写带反引号的文档内容一律用 Edit / Write 工具。`-autopilot-stop ch1` 现在等不到（第一幕之后直接接河），要配 `-ch1-to-library`。

**2026-11-30 · 「声音唤醒」的流体律动（四个场景，无人值守一轮）**

- 任务（Roma 11-30）：收集到一个声音后，对应的资产跟着音乐像在水里呼吸一样律动，收集前安静、收集的一刻被唤醒、之后一直活着。方案在 DECISIONS_LOG 85，做法调研在 `PAINTERLY_RECIPE.md` 第 11 节。
- 现在的流程是 草甸（s1）→ 荷花河（s2）→ 峡谷（s3）→ 夜沙漠（s4），Eva 的 Sound Garden 已在 `cli/build`（`0447875`）。
- **核心**：`Assets/Lulu/Shaders/LuluGroove.hlsl`（顶上有每个场景每个槽对应哪些资产的表）、`Scripts/SoundGarden/GrooveFluid.cs`（唤醒场、相位、响度包络、全局量）、`GrooveFx.cs`（全部参数，在 `Tuning.groove`）。`general.fluid` 0 = Eva 的旧版（对照用）。
- **调参不用出包**：`Lulu.exe -groovefx "<绝对路径 json>"`，存盘即重读；默认值 `Tools/groovefx/groovefx_default.json`，旧版 `groovefx_legacy.json`。
- **录帧**：`Lulu.exe -autopilot "<绝对>" -chapter N -autopilot-optional -autopilot-speed 1 -autopilot-novsync -grooveshots "<绝对>" -grooveshots-hold -grooveshots-quit -screen-width 960 -screen-height 540 -screen-fullscreen 0`。定机位，每个元素拍 before / wake / after 三组。拼图 `C:/Users/romal/anaconda3/python.exe Tools/groove_sheet.py <目录> <元素id> <输出> --diff`（PATH 里的 python 没有 PIL）；`--clip --compare <旧版那趟的目录>` 出左右并排的 mp4。
- 坑：自动通关不传 `-autopilot-speed` 默认 4 倍速，音乐节拍也跟着乘 4；s1、s2_frog、s3、s4 的声音要 `-autopilot-optional` 才收；录帧时节拍按游戏时间走、响度包络固定 0.5（`shots.envWhileCapturing`）；出包第一次常失败（新 .cs 的过时报错或 ILPostProcessor 崩溃），原样再跑一次。
- 成品在 `Docs/shots/<场景>/compare_20261130_<元素id>.jpg`（联系表）和 `.mp4`（左旧右新）。「旧」是同一个包里 `general.fluid` 0 录的，不是改动前的包。
- **状态（11-30 收工）：十二个元素都做了、都录了，两轮都已提交推送到 `cli/build`，等 Roma 验收。** 第二轮修了峡谷的黄沙风和脚步环（DECISIONS_LOG 86）。
- 我自己看下来偏弱、要他判断的：大雁影子（只在动的时候读得出）、星星的明暗波（淡）、黄沙风的沙带（柔的淡色团，慢）、青蛙（占位模型太小，律动基本看不到）、风滚草（占位模型像线框环）。
- 留给后面的：青蛙和风滚草换生成的模型（要花钱，没做）；Eva 试玩分支 `origin/eva/sound-garden-playtest`（c80e012）没合，里面有屏幕文字、默认开的测试光球、把可选收集改成必须，违反 §4 或属于「先问」；s3 的环境声和几层音乐要 Eva 或 Roma 给。
- 排查两帧差多少：`C:/Users/romal/anaconda3/python.exe Tools/diag/frame_diff.py <a.png> <b.png> <绝对路径 out.jpg> [放大倍数]`。子 agent 说「看得见」的时候用它量一下。

**2026-11-25 · 入场和所有界面（单独的会话）：§8.3 第 1 步审视完，方案已报给 Roma，等他回**

- 管的范围：双击 exe 到第一次能动（启动、片名、开场镜头、第一次提示），加全片的字和界面（暂停、设置、声音册、片尾、交互提示）。Roma 的原话和图标参考在 `TASTE.md` 第 1 节 11-25 最后一行，参考图 `Docs/art/reference/target_ui_icons.png`。
- 现状的截图（现有的包，没改代码、没出包）：`Docs/shots/ui/current_{title,hint,prompt,pause,book}.png`；整串在 `Logs/run_20261125_ui1/`（`entry_NN` 是从启动起第 NN 秒）。截法不用新参数：入场 `-autopilot <目录> -autopilot-speed 1 -autoshot <前缀> -autoshot-times 1,2,…`；片名单独 `-autoshot`（不带自动通关，片名会一直等按键）；花旁提示 `-ch1-end -autoshot`。都加 `-screen-width 1920 -screen-height 1080 -screen-fullscreen 0`。
- 看到的：所有的字和控件都是 Unity IMGUI 的默认样子（Arial、灰色渐变按钮、默认滑条），`UiStyle.cs` 自己写着是灰盒；暂停是整屏 60% 的黑；花旁的「LMB · Pick the Flower」白字落在白云上读不出，旁边的圆点成了一个灰方块；片名压在雪山的天际线上；入场是黑 5 秒 → 片名 → 按键 → 再黑 5 秒 → 贴草的开场镜头 → 约第 39 秒交出控制，交出时没有任何提示；结尾什么都没有（路线到峡谷口为止，`EpilogueScript` 的片名和名单随旧章节退出了构建）。`ProjectSettings` 里 Unity 启动画面还开着。
- 结论：入场的结构保留、局部改（去掉第二次黑、片名的字和位置）；片名、提示、暂停、设置、声音册的画法推翻重做（等 Roma 批）；结尾新做。
- 等 Roma 定的：§4 改成允许无字的按键图标；下载一套 CC0 按键图标和一个 OFL 字体；结尾怎么收；名单上写谁。
- 不是这个会话的、已报给他：片名画面的天上还有白塔的光柱（塔已退出流程）。
- 提交信息写在 `Logs/commit_msg_ui.txt`。
- **键帽提示第一版做了（Roma 11-25 第二条：明确的框、只有要按的键、没有注释、自己在「被按」；参考 `target_ui_keycaps.png`）。** 新文件 `Assets/Lulu/Scripts/UI/KeyCaps.cs`：深藏青的圆角键帽加奶白的字母，鼠标是键帽里一只小鼠标、要按的键涂橘色；每 1.5 秒自己按下去一次（缩小 14%、变暗），「按住」的按下去停得久；`WASD` 是四个键按键盘的位置排、一个接一个按。数都在 `KeyCaps.Look`。
  - 接法：`ClickPrompt` 的 `label` 还是原来的字符串，只画「·」前面那一段（`LMB · Pick the Flower` → 鼠标左键），所以会话 D 的 `Chapter3River.Fall.cs` 没动，游泳（WASD）和上船（左键）自动换了样子；`CalibrationManager` 的 `Hold RMB · Listen` 换成按住的鼠标右键，加了淡入淡出；`Chapter1Wasteland.MoveHint` 是新加的：第一次交出控制时 Lulu 头上出 WASD，走满 1.2 秒就消失（`tune.moveHintUp/After/Walk`）。
  - 字母现在用的是 Unity 自带字体的粗体，等 Roma 批了下载字体再换。暂停、设置、声音册、片名、结尾都还没动，等他回。
  - 截图 `Docs/shots/ui/current_flower.png`（花旁的左键）、`current_move.png`（WASD，是挪低之前那一版截的，现在低 0.4 米）。`current_prompt.png` 还是改之前的白字（当时文件被看图软件占着盖不掉），下次用新图盖掉或删掉。
  - **第二版（Roma：不要深蓝，要 iOS 那种半透明玻璃，高亮是白色）：** `KeyCaps.cs` 重写了画法：一层很淡的暗底（`shade`，白云上白字才读得出）、半透明的白玻璃（`glass` 0.16）、顶部一层亮（`sheen`）、一圈细亮边（`rim`）；按下去时整块变白（`lit` 0.94），字从白变深。橘色不用了。**没有做真的背景模糊**（只是半透明，后面的画面是清楚的）；要毛玻璃得加一个取屏幕的着色器，等他看了再说。截图是 `Docs/shots/ui/current_keys.png`；`current_move.png`、`current_flower.png`、`current_prompt.png` 都是旧版（被看图软件占着盖不掉），下次删掉或盖掉。这一版只出了包、截了 WASD，没重跑自动通关（只改了画法）。
  - **第三版（Roma：「加模糊」）：真的毛玻璃。** 着色器 `Assets/Lulu/Resources/UI/LuluUIGlass.shader`（放在 Resources 下，出包才带得上）；`KeyCaps.cs` 末尾的 `KeyCapsBlur`：只在有键帽显示的那些帧，帧末把屏幕拷一份、连缩三次到 1/8，键帽用它在自己位置上的那一块、裁成圆角。数在 `KeyCaps.Look`（`blur`、`blurSpread`、`blurSaturation`、`shade` 0.10）。坑：`Graphics.Blit` 做完要把 `RenderTexture.active` 还成 null，不然之后的截图全失败（「exceeds the active Render Target」）；拷来的图直接画偏暗，着色器里补了 gamma 0.4545（`-glass-gamma`、`-glass-flip` 可以不出包试）。拷的是上一帧、含键帽自己，所以亮白的键会往旁边的玻璃里透一点光。别的会话改了镜头以后，WASD 出现的时间从约 38 秒变成约 44 秒。
  - **暂停、设置、声音册改成同一种毛玻璃（Roma 11-25「接着做」）。** 都在 `GameUI.cs`，数在里面的 `Glass`。打开时背后整屏是打开前那一帧的模糊（`KeyCapsBlur.DrawBackdrop`，用 1/16 的拷贝；菜单开着时 `KeyCapsBlur.Hold` 不再重拷，不然菜单自己会被一遍遍糊进去），上面一层很淡的暗；按钮是玻璃条（九宫格拉伸的圆角片），鼠标悬停时整条亮白、字变深；设置是一块玻璃板加四根细线滑条，下面两个玻璃钮（Invert Y 开着时常亮）；声音册是一页玻璃：名字、一排光点代替数字（最多 36 个，行数自动排匀；声音被吸走的页光点变暗，无名的那页是橘色）、页码也是小点。0.3 秒淡入。坑：整屏模糊取样间距 1.6 个像素格时有细格子纹，1.0 没有。截图 `Docs/shots/ui/current_{pause,settings,book}.png`。验证：EditMode 39/39；`run_20261126_ui1` 自动通关 `route complete`（到水边），没有 STUCK、ERROR。**没看过的**：鼠标悬停的亮白只在上一版的暂停截图里见过一次；拖滑条、点按钮只靠代码没真人点过；声音被吸走的页和橘色页没截到（现在的流程里不会有被吸走的页）；夜里场景上的菜单没看过。字体还是 Unity 自带的，片名和结尾没动。
  - **字体换了（Roma 11-26「可以下载」）：Quicksand（SIL OFL 1.1），`Assets/Lulu/Resources/Fonts/Quicksand.ttf`，许可证在旁边，`python Tools/fetch_font.py` 下的，来源登记在 `ASSETS.md`。** `UiStyle.Font`、`UiStyle.Face(style)`；片名、名单、键帽的字母、三个菜单都用它。是可变字重的文件，Unity 取的是最细的那一档（Light），键帽的字母是合成的粗体。截图 `current_{title,settings,book}.png`；`run_20261126_ui2` 自动通关 `route complete`。片名的位置没动，仍压在雪山的天际线上。
  - **11-26 Roma 试玩后的三条（原话在 `TASTE.md` 第 1 节最后一行），代码改了，等他试：**
    - 开场不出 LULU：`GameFlow.TitleAtStart = false`，没有片名画面了（黑里直接进第一章的开场镜头，不再等按键，也就没有第二次黑屏），坡顶那一次也不出。片名只在结尾出：`Assets/Lulu/Scripts/UI/EndingTitle.cs` 只是看着 `Chapter5NightDesert.Current.Beat == "end"`（没动会话 E 的文件），到水边 6 秒后 LULU 用 4 秒淡入、留在天上。名单和之后怎么回去还没做。`CLAUDE.md` §4 和叙事里「坡顶 LULU」「片名画面」的文字还没跟着改。
    - 镜头放慢：`LuluCamera.BlendSlow` 1.8（所有混入混出机位、换镜头配置的时间乘这个数）、`FocusSlow` 2.4（调音时推近手的特写，原来 0.4 秒进、0.5 秒出）。各章脚本里等镜头的秒数没改，所以镜头会比脚本晚一点到位。
    - 视野：`Settings.View`（0 到 1，默认 0.5，存在玩家设置里），设置菜单多了一根「View」滑条。`LuluCamera.ViewFovGain` 18 度、`ViewDistGain` 0.5：默认比原来宽 9 度、肩后镜头远 25%。只作用在跟随镜头上，演出机位不变；第一章的镜头是自己的一套，只加了视角没拉远。
    - 验证：`run_20261126_ui3` 自动通关 `route complete`，日志里有 `ending: LULU`。画面一张都没看，测试没重跑。
  - 验证（第一版）：EditMode 35/35；`run_20261125_ui3` 自动通关 `route complete`，没有 STUCK、ERROR。**没在画面上看到的**：按住右键的那个提示（自动通关一到就按，截不到；和左键是同一段代码）、游泳和上船的提示、按下去的动态。

**2026-11-25 · 船和水的细节（单独的会话）：第一轮做完，等 Roma 自己划一遍**

- Roma 的原话在 `TASTE.md` 第 1 节 11-25 那一行（船没有碰撞；桨碰到水要有涟漪）。做法和怎么改回去在 DECISIONS_LOG 82。
- **碰撞**：`BoatContact.cs`（核心，可手动步进）、`Boat.cs`（`Tick`、`Bumped` 事件、`obstacles`、桨下压）、`Chapter4Gorge.ScanWater`（峡谷岸线收紧、扫石头）、`RiverLife.StemsNear`（只读接口，Roma 同意加的）、`Autopilot.AroundRocks`。数在 `Tuning`「the boat's knocks」一组。声音接入点：`Resources/Audio/boat_bump`，没有文件就静音。
- **涟漪**：`BoatWater.cs`（自己找船，不用重建场景）、`LuluBoatRipple.shader`、`Resources/Materials/Boat/boat_ripple.mat`（`Lulu.EditorTools.BoatWaterSetup.Build` 重建材质并导出 `Tools/boatfx/boatfx_default.json`）。调参不用出包：`Lulu.exe -boatfx "<绝对路径 json>"`，运行中改文件会重读。
- **查出来的根因**：划桨动画里桨叶尖最低也在水面上 4 厘米，桨从来没进过水。现在划的时候把最低那一段往下压 11 厘米（`Tuning.oarDipExtra`、`oarDipFrom`），桨杆仍穿过拳头，在茎的卷里低两三厘米。
- **检查工具**：`-boatshots "<绝对路径文件夹>"`（配 `-autopilot`、`-chapter 3` 或 `4`），四个机位连续截帧加一次故意撞岸，`boatshots.log` 里每帧有桨叶入水深度。峡谷要看真水面，用 `Tools/boatfx/boatfx_try_gorge.json`（`shots.settle` 45）。
- **验证过的**：EditMode 35/35；`run_20261125_river1`：`-chapter 3` 划到峡谷口，`route complete`，没有 STUCK，搁浅照常；日志：溪流每段船够得着的茎 4 到 27 根；峡谷岸线 12 处收紧（最多 10.8 米）、水里的石头 79 块。截图：`Docs/shots/river/current_oar_ripple.png`、`current_boat_bump.png`、`Docs/shots/gorge/current_boat_ripple.png`。
- **没做、没验证的**：
  - （已做，Roma 11-25「关掉旧的」）河里 `RiverLife` 旧的桨圈和船尾 V 关了：`RiverLife.BoatMarksElsewhere`，`BoatWater` 在画的时候置真；`general.enabled` false 时旧的自动回来。截帧 `run_20261125_boatshots5` 确认只剩一套。
  - 自动通关一路只撞了 2 次，石头和茎的反应没在画面上看过（只有测试）；卡住保险（`pinned`）没被真正触发过。
  - 峡谷里撞「岸」的位置在水深不到 0.12 米处，水是镜面看不到浅滩，可能像撞了空气：留给真人试（`PLAYTEST_ASKS.md`）。
  - 峡谷 z 970–1000 那一段船道水面比河的水面高 1 厘米，印记略浮。夜里（t 接近 1）的涟漪亮度没看过，船到不了那里（s 213 搁浅，t 约 0.25）。
  - 需要会话 E 配合的：没有。`BoatWater` 只 include `Gorge.hlsl`，没改它。
  - `Logs/` 这次没清（别的会话的截图文件夹很多，怕误删），自己的在 `run_20261125_boat*`、`run_20261125_boatshots1..4`、`run_20261125_gorgeboat*`、`run_20261125_river1`。

**2026-11-22 · 结尾场景（冰山和山顶的湖）· 会话 E：第 1 轮概念图出了，等 Roma 打分**

- 任务（Roma 11-22，原话在 `TASTE.md` 第 1 节最后一行）：高塔的结尾去掉，换成攀登冰山：一条很窄的路慢慢走上去，山顶中心是一个湖，湖面很多浮冰、碎冰和冰山。前面接哪个场景没定，**先当独立场景做**。溪流归会话 D，不碰。
- 参考图（原件在 `../../01_source/reference-for-claude/ending/`，点名的四张复制成 `Docs/art/reference/target_ending_{climb,crater_lake,atmosphere,iceberg_forms}.jpg`）：攀登时人在大山下；山顶中心是湖；氛围和大背景（夜、银河、镜面、圆浮冰）；冰山形态（高而窄的板状、斜切的顶）。同一个文件夹里另有三张他没点名（`b8b8cbbc` 草地上的机器人、`075daaf7` 俯看浮冰、`2d9cde80` 蓝紫的夜），没用。
- §8.3 第 1 步跳过：他已经定了推翻，新场景是从零做。现有的 `Chapter5Tower`、尾声、叙事都没动。
- 第 2 步第 1 轮：8 张 1K，`../../01_source/generated/scenes/ending/round_1/`（`sheet.jpg`、`scores.md`），批量文件 `Tools/concepts/ending_round1.json`。我定的事在 DECISIONS_LOG 72。我的推荐：攀登取 02；山顶氛围取 05、冰山的形和光取 06；03 当地形示意。通病：Lulu 偏大、浮冰成等大的圆点、银河出成照片、机器人造型不稳。
- **Roma 否了第 1 轮：「都不对，整体场景不符合我的设想，我觉得整体场景应当更简单」**，给了两张《风之旅人》截图（`Docs/art/reference/target_ending_simple_green.png`、`target_ending_simple_gold.png`；他消息里有四个图位，只收到这两张）。原话和我的分析在 `TASTE.md` 第 1 节最后一行、第 6 节最后一行。第 1 轮作废；银河夜景不再当主调。
- **第 2 轮 8 张出了，等 Roma 打分：`../../01_source/generated/scenes/ending/round_2/sheet.jpg`、`scores.md`**（`Tools/concepts/ending_round2.json`，风格块整段重写：三四个大形、一个色系、高明度、山顶一处光）。我的推荐：远看 02、攀登 05、湖 06。没解决：Lulu 偏大和造型不稳；01、03 离《风之旅人》太近。
- **Roma 看了第 2 轮：「感觉7是比较对的，但是白塔确实是不在远景里面的」；《风之旅人》那两张只管氛围和简单，他第一次说的那些仍然算数**（`TASTE.md` 第 1 节最后一行）。第 2 轮 07（冰蓝、浮冰成带、雾里的冰山淡影）是现在的画风样本；白塔不在这个场景的远景里（DECISIONS_LOG 73）。
- **第 3 轮 8 张出了，等 Roma 打分：`../../01_source/generated/scenes/ending/round_3/sheet.jpg`、`scores.md`**（`Tools/concepts/ending_round3.json`，每张带第 2 轮 07，逐条对应他最初的要求）。我的推荐：湖 02 加 01、到达 07、攀登 06 加 05。坑：带 `ea1ed1ec`（有人物）当参考会被图像服务拦（`PROHIBITED_CONTENT`），改用文字描述构图。`Logs/commit_msg.txt` 会话 D 也在用，这个会话的提交信息写在 `Logs/commit_msg_ending.txt`。
- **Roma 看了第 3 轮：「感觉相对来说2 和1 还不错」**（不是通过；`TASTE.md` 第 1 节最后一行、第 6 节最后一行）。我的理解：他要身在其中、贴地往前看、一层层退进雾里的视角，不要空的雪坡和俯看的全景。
- **第 4 轮 8 张出了，等 Roma 看：`../../01_source/generated/scenes/ending/round_4/sheet.jpg`、`scores.md`**（`Tools/concepts/ending_round4.json`，带第 3 轮 02、01 当样本）。4 张湖、3 张攀登、1 张到达。攀登这次和湖是同一个世界了（06 冰壁和云海之间的窄路、07 冰壁间的窄缝）。01、08 是第 3 轮 02 的翻版（样本被照抄），没有新信息。我的推荐：湖的目标图就用第 3 轮 02；最后一刻 04；岸边 02；湖深处 03；攀登 06、07。
- **Roma 没评第 4 轮，发来一张夜景：「找到一个非常好的reference，而且它就是夜晚，和我们最后一幕很相符」**（`Docs/art/reference/target_ending_night.png`；我的分析在 `TASTE.md` 第 1 节最后一行）。**定了：最后一幕是夜。** 整幅一个群青蓝、天占大半、星星是圆点（左上一团暖橘色）、新月和水面的碎银、水中央一点暖光。
- **第 5 轮（夜）8 张出了，等 Roma 看：`../../01_source/generated/scenes/ending/round_5/sheet.jpg`、`scores.md`**（`Tools/concepts/ending_round5.json`）。我的推荐：氛围 01、最后一帧 04（Lulu 坐在湖心的暖光旁，暖色光点升上去汇进那团橘色的星：萤火虫成了星，是我的设想，没确认）。夜里的攀登三张（05、06、07）不够好，打算在 Blender 里用同一套月光搭，不再靠出图。「山顶的一处柔光」（DECISIONS_LOG 73）现在具体成湖心的一点暖光。
- **Roma 否了第 5 轮：「不不不，非常不像，你能够完全按照这个来搭建吗」**（又发了一次那张夜景；`TASTE.md` 第 1 节最后一行）。我又把它翻译成了冰湖。**现在的做法（DECISIONS_LOG 74）：不再出概念图，在 Blender 里把 `target_ending_night.png` 原样复刻**（同机位、两道缓坡、一汪小水、水中央的小岛和一点暖光、石板路、右边一小片月光的碎银、近处地面的碎点、星空和左上那团暖橘色的星、新月）。冰山、浮冰、Lulu 都先不放。
- **在跑（Opus 子 agent）：** 新脚本 `Tools/blender/ending/scene_night_lake.py`（参数块在最上面，`--set`、`--res`、`--samples`、`--out`、`--blend`），试渲 `Logs/previews/ending/try_*.png`、并排图 `Logs/previews/ending/compare.jpg`，场景 `../blender_ending/night_lake.blend`。只渲单张静帧，起 Blender 前先查有没有别的在跑。它交回后主管自己并排看、调参数，像了才给 Roma（存 `Docs/shots/ending/compare_<日期>.jpg`）。
- **Roma（11-22）：「先Blender复刻，然后我再想怎么融入」。** 冰山、浮冰、攀登怎么合进来由他想，这边不往里加东西。
- **复刻第一版交回，没给 Roma 看（我自评约 15/24），已退回同一个子 agent（第一次退回，在跑）。** 天、星、月像了；地面那一半不像。我自己用 `--set` 调过四轮（`Logs/previews/ending/tune_01..04.png`，并排图 `Docs/shots/ending/compare_20261122.jpg`、`current_lake.png` 是第四轮的），调数解决不了的六条退回去改做法：石板路像凸起的栈桥（要嵌进地里、边缘被盖住、两侧一圈暗）；水像剪出来的洞（岸要缓、水边压暗）；碎银是细白硬线（要一大片柔的淡蓝横纹，别处水面干净）；岛是光滑圆台（要不规则的低包加两条臂，灯不要光晕）；地面被我调得太亮太蓝、碎点太匀（要偏暗的灰紫蓝，碎点集中在朝月的坡）；坡顶的细亮边。试过的坑：`MOON_LIGHT_ANGLE` 14 时第一张渲了 52 秒（之后回到 5 秒，原因没查）；`SKY_LIGHT` 从 1 加到 2.2 地面几乎不变亮，地面亮度主要跟 `GROUND_COLOUR` 走。它交回后我再并排看、调，过了 20 分才给 Roma。
- **复刻第二版交回，我再调两轮后已给 Roma 看，等他回。** 图：`Docs/shots/ending/compare_20261122.jpg`（左原图，右 Blender）、`current_lake.png`；场景 `../blender_ending/night_lake.blend`。子 agent 改的做法：地面、洼、岛、两条臂、路基是同一张地形网格；石板、缝、湿岸、路两侧的暗槽都画在地面材质里（顶点属性 `pathd/pathu/pathw/shore/trough/isle/isle_top`）；水是不起伏的暗镜面，碎银画在水的材质里（`GLINT_*`，物理倒影只出细白硬线，弃用）；灯不吃合成辉光。**给 Roma 看的这张不是脚本默认值**，是默认值加这一串 `--set`（下次先把它们写成默认值）：`STONE_COLOUR=(0.05,0.08,0.25) TROUGH_DARK=0.8 PATH_SAND=0.05 STONE_SEAM_DARK=0.9 GLINT_AZ=(10.0,27.0) GLINT_DEP=(4.2,11.0) GLINT_STREAK_DISTORT=7 GLINT_BREAK=0.7 GLINT_STREAK_SCALE=0.45 GLINT_STREAK_CUT=0.62 GLINT_BRIGHT=1.9 GLINT_EVEN=0.2 ISLAND_R=3.6 ISLAND_H=0.3 ISLAND_COLOUR=(0.62,0.56,0.58) ISLAND_EDGE_DARK=0.35 LAMP_POWER=90 ARM_H=0.12 ARM_LEN=3.0 ARM_W=0.5 POND_RX=9.6`。试过的坑：`GLINT_STREAK_DISTORT` 25 时碎银成了一张网，7 才是横纹；`LAMP_POWER` 150 岛顶过亮。我看到还不像的：石板路几乎看不见（原图近处读得出一块块石板）；右前方受月光的坡没亮起来、右边远坡几乎没了（`RIGHT_FACE` 一调大地面就沉进水里）；岛像个枕头，两条臂是小鼓包；左下的石子和近处碎点偏少。自评约 19/24。
- **Roma 看了复刻第一版，在图上圈了岛和岛前岸边的鼓包：「去掉中间这个部分……岸边……让它变得更平滑，去掉那个凸起来的部分」**（`TASTE.md` 第 1 节最后一行）。别的他没提。**已改、已给他看：`Docs/shots/ending/current_lake.png`**（`compare_20261122.jpg` 还是带岛的旧并排图，没重拼）。做法是在上一条那串 `--set` 上把岛的几项换掉：去掉 `ISLAND_R/ISLAND_H/ISLAND_COLOUR/ISLAND_EDGE_DARK/LAMP_POWER/ARM_*` 原来的值，加 `ISLAND_H=-0.8 ARM_H=-0.8 PATH_RISE=0.0 STONE_ABOVE_WATER=-0.8 LAMP_POWER=0 LAMP_GLOW=0 TROUGH_DEPTH=0.0 RIGHT_BANK_H=0.0`（岛、两条臂、跨水的路基都沉到水面以下，灯关掉；脚本里没有删这些东西的代码）。`night_lake.blend` 是这一版。岸上的石板路还在（几乎看不见），通到水边没有去处，留不留等他定。**这串覆盖值还没写成脚本默认值。**
- **Roma：石板路「去掉；暂时不需要留暖光」。已做、已给他看：`Docs/shots/ending/current_lake.png`（`night_lake.blend` 是这一版）。** 现在这一帧的完整命令（脚本默认值加这一串，上面几条里的旧串作废）：`bash Tools/cli/blender.sh --python Tools/blender/ending/scene_night_lake.py -- --res 960 --samples 128 --out "<绝对路径>" --set "GLINT_AZ=(10.0,27.0)" --set "GLINT_DEP=(4.2,11.0)" --set GLINT_STREAK_DISTORT=7 --set GLINT_BREAK=0.7 --set GLINT_STREAK_SCALE=0.45 --set GLINT_STREAK_CUT=0.62 --set GLINT_BRIGHT=1.9 --set GLINT_EVEN=0.2 --set POND_RX=9.6 --set ISLAND_H=-0.8 --set ARM_H=-0.8 --set PATH_RISE=0.0 --set STONE_ABOVE_WATER=-0.8 --set LAMP_POWER=0 --set LAMP_GLOW=0 --set TROUGH_DEPTH=0.0 --set TROUGH_DARK=0.0 --set RIGHT_BANK_H=0.0 --set PATH_X=500.0`。路是用 `PATH_X=500` 挪到画面外去掉的，岛、臂、路基是沉到水下的，都不是删代码。**下一步第一件事：把这串写成默认值，并给岛、灯、路各加一个开关。** `compare_20261122.jpg` 还是带岛的旧并排图。
- **Roma 认可了这一帧是终点（11-22）：「这个应该是……最后的一个最终的一个场景」，并给了下一步**（`TASTE.md` 第 1 节最后一行，DECISIONS_LOG 75）：湖改正圆；景要大得多（从一个地点走到湖）；平滑 FBM 加高斯坡度做开阔的山谷和蜿蜒的路；夜里的沙漠（`Docs/art/reference/target_ending_desert.png`，起伏方式看 `target_ending_hills_1.png`、`_2.png`，只借地形）；不要花；颜色和发光的沙粒照现在这一帧。**最后一幕现在是夜里的沙漠加一汪圆湖，不是冰山。**
- **在跑（新的 Opus 子 agent）：** 在 `scene_night_lake.py` 上接着做：把那串覆盖值写成默认值、岛/灯/路做成默认关的开关、湖改正圆、大地形（纯 Python 的 `height(x,y)`：FBM + 高斯沙丘 + 沿弯的样条压出的谷 + 湖的洼地，路线约 280 米）、`--shots lake,start,mid1,mid2,crest,back,map`。输出 `Logs/previews/ending/desert_<机位>.png`、`desert_sheet.jpg`，场景 `../blender_ending/night_desert.blend`。它交回后主管自己逐张看、调，过了自评再给 Roma。
- **大地形第一版交回，我调了两轮后已给 Roma 看，等他回。** 图：`Docs/shots/ending/current_desert.jpg`（六个机位：起点、中段一、中段二、第一次看到湖、终点、回头看）、`current_map.png`（俯视图，路线和各机位）、`current_lake.png`（终点，湖已是正圆）。
  - 子 agent 做的：`Tools/blender/ending/desert_terrain.py`（纯 Python 的 `Desert(cfg).height(x,y)`：大势 + FBM + 三圈高斯沙丘 + 手摆沙丘 + 沿样条压出的谷 + 湖的碗）、`desert_maps.py`（俯视图、剖面）、`sheet.py`（拼图）；`scene_night_lake.py` 加了 `TERRAIN_MODE`（默认 `desert`，`pond` 是旧的单帧）、岛/灯/臂/路/槽/坎的开关（默认全关，真的不生成）、`--shots lake,start,mid1,mid2,crest,back`、`--prefix`、`--out` 给文件夹。地形 5.2 公里见方、43 万顶点；路线 281.5 米、四个弯、从 7.4 米降到水面；搭场景约 35 秒，每张 7 到 20 秒。搬进 Unity 的注意事项写在 `desert_terrain.py` 末尾（沙丘清单读 `desert_terrain.json`，最省事是直接导出高度图；湖北边地面低于水面，Unity 里不能铺整片水）。
  - 我调的（已写成默认值）：沙丘加高（近圈 10–22 米、中圈 24–48、远圈 45–90；手摆的几座约翻倍）；谷收窄（`VALLEY_WIDTH`）、边坡 `VALLEY_BANK` 22、`VALLEY_RISE` 6、`VALLEY_DISH` 3、`FLOOR_NOISE` 1、`FBM_AMP` 4.5；光 `MOON_LIGHT` 2.6、`SKY_LIGHT` 1.9、`FILL_LIGHT` 0.4、`GROUND_RIM` 0.6；空气 `FOG_DIST` 450、`FOG_BRIGHT` 1.25；`DUNE_CLEAR` 70。第一版的问题是沙丘只有 4 到 12 米，机位里下半张全是平的暗底。
  - 我看到的不足：中段二和「第一次看到湖」两张仍然偏平（湖周围 70 米内没有沙丘，碗太大太平）；「第一次看到湖」画面最下面有一条浅色横带（近处碎点带的远端）；往湖走时月亮在前方，沙丘多是背光的剪影，只有坡顶一道亮边，受光的大坡只在回头看时有；终点帧比认可的那版地平线高了一点。**`night_desert.blend` 还是子 agent 存的旧参数版，没按现在的默认值重存。** 过程图 `Logs/previews/ending/tuneA_*`、`tuneB_*`。
- **Roma 看了大地形（11-22）：「这个湖有点太小了……把它弄得非常的大，非常的宏伟」**（`TASTE.md` 第 1 节最后一行）。沙丘和谷他没评。我试过只调数（`Logs/previews/ending/tuneC_*`、`tuneD_*`：`LAKE_R=150`、路线终点挪到湖心、加一道 18 米的沙脊）：站在 2.2 米高的平地上，再大的湖也只是一条细暗带；终点相机是绝对高度，地面一抬就埋进沙里（整张黑）；月光成了一根方柱子；远离路线的岸线是锯齿。**所以定了改地形和机位的安排，已派给新的 Opus 子 agent（在跑）：** 湖半径 150 到 200 米、水映星空；到湖之前翻上一道比水面高约 25 米的大沙脊，上脊之前看不到湖，一上去整片湖铺在脚下（`crest`，略俯看）；沿斜面下到水边（新机位 `descent`）；终点 `lake` 站在离水 8 到 12 米的岸上；月光改成一条从远处伸过来的光路；岸线整圈平滑；终点相机改成站在地面上方 2.2 米；路线到水边为止。输出 `Logs/previews/ending/big_<机位>.png`、`big_sheet.jpg`，覆盖 `../blender_ending/night_desert.blend`，做完后脚本默认值就是大湖版。它交回后主管自己看、调，过了自评再给 Roma。
- **大湖版交回，我再调一轮后已给 Roma 看，等他回。** 图：`Docs/shots/ending/current_desert.jpg`（六张：起点、中段一、中段二、第一次看到湖、下坡途中、水边）、`current_crest.png`、`current_lake.png`、`current_map.png`。
  - 子 agent 做的：湖由「路线最后一个点 = 水边」推出（`LAKE_R`、`LAKE_OFFSET`、`SHORE_SLOPE`）；湖外一圈盆地 `basin()`，近侧就是到达的那道沙脊（`RIM_H_NEAR`、`RIM_DIST_NEAR` 80、`RIM_POW`、`RIM_ROUND`、`RIM_BACK`），对岸和两侧 `RIM_H_FAR`、`RIM_DIST_FAR`、`RING_DUNES`；所有机位都站在地面上方 2.2 米，`SHOTS` 里负数是「离水边多少米」，新机位 `descent`；月光路 `moon_path()`（画的，按视线和月亮方向算，远窄近宽，`PATH_*`；物理倒影试过两档，一档是过曝的光柱、一档是软雾加一个白球，关了，开关 `MOON_MIRROR`）；水里映星（`WATER_STARS`）；网格按区域定大小，约 55 万顶点，搭场景约 68 秒，每张约 20 秒。`VALLEY_WIDTH` 的键改成了离起点多少米；`BOWL_*`、`LAKE_SHORE`、`LAKE_WOBBLE` 删了。路线全长 412.5 米。
  - 我调的（已写成默认值）：`LAKE_R` 180→220、`RIM_H_NEAR` 28→34、`PATH_TILT` 8→16（月光路原来是一根窄柱子）、`crest` 俯仰 −4→−7、`descent` −3→−4。
  - 没对齐的：并排图里起点、中段一、中段二三张是脊高 28 时渲的（`big_*.png`），后三张是 34（`tuneE_*.png`）；`night_desert.blend` 是 180/28 那版，没按现在的默认值重存；`back` 机位很空（一整面受光的坡），没放进并排图。
  - 我看到的不足：对岸的沙丘融成一两层均匀的雾蓝，没有「一重一重」；月光路和对岸相接处是一个亮的小方头；水边那张近岸线是斜的（湖心横移了 40 米）；中段二到脊顶之间没有机位，脊背那一段长什么样没看过。
  - **属于「先问」、还没问的：** 湖心在 y≈366、远岸 y≈586，路线 412 米，超出了 TECH_PLAN §3 里这个空间原来的 Z 范围；这个场景接在谁后面也没定，等接进游戏时一起问。
- **Roma 看了大湖版：「OK现在我需要你做一点雾气」，再发了一次沙漠那张图**（`TASTE.md` 第 1 节最后一行）。**已做、已给他看，等他回：`Docs/shots/ending/current_desert.jpg`（四张：起点、中段一、第一次看到湖、水边）、`current_crest.png`、`current_lake.png`；更浓的一版留作对比 `compare_20261122_fog_strong.jpg`。**
  - 做法（主管自己改的，在 `scene_night_lake.py` 地面材质的雾那一段）：原来的雾只按到相机的距离把地面融进天色；加了「贴地」：地面越高雾越薄（`FOG_LOW` 0.75、`FOG_BASE` 2、`FOG_HEIGHT` 12），所以远处沙丘的脚融进去、脊露出来。默认值现在是 `FOG_START` 15、`FOG_DIST` 180、`FOG_BRIGHT` 1.35，天在地平线处提亮了（`SKY_HORIZON` (0.090,0.115,0.420)，原来 (0.044,0.062,0.310)），不然雾里的沙丘和天之间是一条硬边。
  - 试过的三档：`FOG_DIST` 260 / `FOG_BRIGHT` 1.5（几乎看不出）；120 / 2.6（很明显，但远处沙丘成了平的浅蓝剪影，就是对比图那一版）；180 / 1.35 加亮地平线（现在的，远处是融进去的）。
  - 没做的：水面不吃雾（远处的湖面仍是黑的，只是映着被雾提亮的对岸）；中段二、下坡途中、回头看三个机位这一版没重渲；雾是画在地面材质上的，不是体积雾，空中没有成团的雾。**天的地平线颜色是 Roma 认可过的那一帧里的东西，这次为了雾改了，汇报里说了。** `night_desert.blend` 仍是旧版没重存。
- **Roma 看了上一条那版雾：「没注意到任何雾」**（`TASTE.md` 第 1 节最后一行）。太淡，作废。**加重后的一版已给他看，等他回：`Docs/shots/ending/current_desert.jpg`、`current_crest.png`、`current_lake.png`；`compare_20261122_fog_strong.jpg` 现在放的是他说没看到雾的那版，留作对比（文件名没改）。** 现在的默认值：`FOG_START` 4、`FOG_DIST` 55、`FOG_BRIGHT` 2.3、`FOG_HEIGHT` 9、`FOG_LOW` 0.85；新加 `FOG_BANKS` 0.7、`FOG_BANK_SIZE` 70（雾成团，按世界坐标的大块噪声忽浓忽淡）；新加 `WATER_FOG` 0.2（湖面上也有雾；0.5 时从脊顶看整片湖被糊掉）。我看到的不足：雾是一个均匀的亮蓝色，近处被雾盖住的坡偏「荧光」；脊顶那张湖面的黑被冲淡了一些；仍是画在地面和水面材质上的，空中没有体积、月光穿不过它；只渲了四个机位。
- **Roma 看了加重的雾：「确实是能看到有一些模糊，但是……reference 图片的那种雾气是有点体积化的，它是能够看到它的形状的。你可以再分析一下吗？」**（`TASTE.md` 第 1 节最后一行有我对参考图的重新分析）。前两版距离雾都不通过。参考图里的「雾」是云：有圆包和扇贝边的轮廓、在远处和天上不在脚下、挡住山脚让山脊一层层浮出来、有受光面和背光面、和天同色相只差明度。**在跑（新的 Opus 子 agent）：** 把我加的距离雾改回很轻的远景空气（代码留着）；做有体积的云（首选 Cycles 真体积，密度由三维噪声刻出堆云形；不行再用椭球网格替代），位置：远处沙丘后面和之间、湖的对岸一带、地平线以上三四成高的几团堆云、少量薄带；路线两侧 80 米内干净；朝月的一侧亮；水里有倒影；量是「一点」。输出 `Logs/previews/ending/cloud_<机位>.png`、`cloud_sheet.jpg`，覆盖 `night_desert.blend`。它交回后主管自己看、调，过了自评再给 Roma。
- **沙子通过（Roma 11-22「好多了，就这样」）。下一条：星星太均匀、大小太一致，按 `Docs/art/reference/target_ending_stars.png` 的感觉做，天色要有一点渐变（`TASTE.md` 第 1 节最后一行）。第一版已做，已给他看，等他回。** 图：`Docs/shots/ending/current_desert.jpg`（六张）、`current_mid1.png`、`current_crest.png`、`current_lake.png`。
  - 做法（`scene_night_lake.py` 的 `# ---- STARS, uneven` 和天色那一块，函数 `star_band()`、`star_layers()`，天色在 `sky_colour()` 里）：一条斜着的星带（`STAR_BAND_AZ` −20、`_TILT` 24、`_WIDTH` 0.26）加零散的星团（`STAR_CLUMPS`）决定哪里密；星分四层 `STAR_LAYERS`（细尘、小、中、几颗大的），细尘几乎只在星带里，大的哪里都有，一部分是暖色；原来的暖色星团留着，大小范围拉开（`WARM_SIZE` 1.0–5.0、`WARM_SIZE_POW` 3）。天色：星带那里一层断续的紫（`SKY_BAND`）、零散的酒红色暗斑（`SKY_NEBULA`）、靠近地平线略亮略青（`SKY_LOW`）、头顶压暗（`SKY_ZENITH_DARK`）。`STAR_LAYERS = []` 就回到旧的单层星星。
  - 不足：起点那张朝向偏右，看不到星带，天色变化最少；地平线的渐变很轻，被云和沙丘挡掉大半；参考图里大星的光晕没单独做（只有合成里原有的柔光）。天色也是地面的环境光来源，加了紫以后地面只变了很少，没有单独核对。
- **（已通过）沙子的纹理。云通过（Roma 11-22「OK这个过了」）。下一条要求：「着重做沙子的纹理」，按 `Docs/art/reference/target_ending_sand.png`（`TASTE.md` 第 1 节最后一行有我对那张图的分析）。第一版已做，已给他看，等他回。** 图：`Docs/shots/ending/current_desert.jpg`（六张）、`current_mid1.png`（沙子看得最清楚）、`current_crest.png`、`current_lake.png`。`night_desert.blend` 是这一版。
  - 做法（主管自己写的，`scene_night_lake.py` 的 `# ---- SAND` 参数块，函数 `sand_ripples()`、`sand_surface()`，只在沙漠模式）：① 风的波纹是凹凸：近处细的一层（`SAND_RIPPLE`，间距 0.55 米，45 米外淡出）和一直铺到远处的宽的一层（`SAND_RIPPLE2`，间距 2.6 米）；相位里加了地面高度（`SAND_RIPPLE_CONTOUR`），所以波纹会贴着坡的走势弯；`SAND_RIPPLE_PATCH` 让它一片有一片没有。② 颗粒是细噪声凹凸（`SAND_GRAIN`）。③ 月光掠过沙面的光泽（`SAND_SHINE`）和闪粒（`GLITTER`、`GLITTER_LAYERS` 近中远三层）是按视线和月亮方向算出来画上去的（每粒一个随机朝向，朝对了才亮，所以镜头动的时候会闪），只对镜头可见。原来的发光沙粒（`SPARK_*`）没动。
  - 不足：中段二近处的闪粒撒得太匀，像盐；远坡上宽波纹太规整，像灯芯绒；起点那张的光泽是一团圆斑，不是沿着坡肩的一条；画上去的光泽不知道投影，落在影子里的沙也会亮；参考图里又硬又长的影子这一版没有东西来投（场景里没有立着的物体）。
  - **第二版（Roma：「波纹稍微轻一点，弄得更不规则一点」「波纹只在一部分坡上出现」），已给他看，等他回。** 波纹高度 0.05/0.13 → 0.045/0.12 米，并且线会拐、会并、会断（`SAND_RIPPLE_IRREG` 0.45；0.7 时断得太碎，像干裂的泥）；只成片出现（`SAND_RIPPLE_PATCH` 1.0，片的大小 `SAND_RIPPLE_PATCH_SIZE` 45 米，多少由 `SAND_RIPPLE_PATCH_CUT` 定，现在大约一半的地面有）。试过「只在迎风坡」（`SAND_RIPPLE_SIDE`、`SAND_RIPPLE_WIND`），它把镜头里正好看得见的坡都排除了，波纹几乎全没了，现在关着（0），代码留着。`current_mid1.png` 现在放的是起点那张（波纹看得最清楚）。
  - 搬进 Unity：这套做法和《风之旅人》公开讲过的沙子着色是同一路（颗粒法线、闪粒、掠射光泽、波纹法线），可以原样写成着色器；波纹和颗粒要换成法线贴图。
- **（已通过）有体积的云。** 图：`Docs/shots/ending/current_desert.jpg`（六张：起点、中段一、中段二、第一次看到湖、下坡途中、水边）、`current_crest.png`、`current_lake.png`；`compare_20261122_fog_strong.jpg` 现在放的是他说「只是模糊」的那版。`../blender_ending/night_desert.blend` 是这一版（带云、大湖、34 米脊）。
  - 做法（子 agent）：Cycles 真体积，一个盒子罩住整片地形（高 −6 到 700 米），Principled Volume 加吸收和一点按密度的自发光；形状是分带的高度场：每带每个 (x,y) 有一个顶高（两种尺寸的 Voronoi 圆顶 = 扇贝边），顶以下是实的（底平顶圆），再用三维噪声把侧面推出鼓包（`CLOUD_PUFF`）。四带：`LOW`（远处沙丘之间的谷雾）、`SHORE`（对岸贴水的一带）、`HEAP`（天上的堆云）、`STREAK`（薄带）。总开关 `CLOUD_AMOUNT`；路线两侧 `CLOUD_CLEAR` 80 米内没有云。每张 15 到 25 秒，搭场景约 60 秒。椭球网格的替代做法没试（真体积第一版就有轮廓）。
  - 距离雾收回成很轻的远景空气（`FOG_START` 300、`FOG_DIST` 1100、`FOG_BRIGHT` 1.15、`FOG_BANKS` 0、`WATER_FOG` 0，代码留着）；`SKY_HORIZON` 改回 Roma 认可过的 (0.044,0.062,0.310)（天暗一些云的亮边更跳）。
  - 不足：脊顶、下坡、水边三张里重的堆云集中在右边一大团，左边只有淡的几缕（`HEAP_GAP` 0.415：0.40 时这团云顶到月亮，0.43 时中段只剩一小朵）；远处沙丘之间的谷雾 `LOW` 几乎认不出，「一重一重浮出来」只在对岸那一带做到；薄带 `STREAK` 几乎看不见；中段一、中段二云很少；回头看的机位被坡挡住看不到云。
  - 过程里两件事：子 agent 第 2 轮起 Blender 前看到别的会话有 blender.exe 在跑，没等就起了（之后每次都等）；最后一趟渲到第 6 张时后台 shell 因系统内存紧张被停，Blender 进程自己跑完了，七张和 `.blend` 都写完整了。D 盘没有报错。
  - 搬进 Unity：远处堆云用烘出来的带透明的云图卡片加按月亮方向的明暗；对岸和谷雾用软边面片加深度淡出；湖要平面反射才映得出云。真的自遮挡带不过去。
- **（下面这一条是给了新要求之前写的，已被上面取代）等 Roma：这一帧行不行；冰山、浮冰、窄路的攀登怎么融进来（他说他来想）。** 我看到还剩的：月光横纹和右岸相接处有一小段硬边；右前方的坡没被月光照亮；只有一个机位，没转过镜头。
- 花费（会话 E）：五轮概念图约 5.5 美元（估，没核对账单）。Blender 这一步不花钱。
- **2026-11-23：夜沙漠的星星和天色通过，Roma 说整个沙漠「比较满意」。接着做新场景：衔接段 `gorge`（溪流 → 峡谷 → 夜沙漠）。**
  - Roma 的设想和三张参考在 `TASTE.md` 第 1 节 11-23 的几行，参考图是 `Docs/art/reference/target_gorge_{layout_ref,valley_style,desert_ref}.png`。
  - 他同意的四件事：天色从傍晚走到夜里；坐船进来、水浅处下船步行；走 2 到 3 分钟不放交互；画风按已通过的 Blender 夜沙漠，不再探索。
  - 概念图两轮（`01_source/generated/scenes/gorge/round_1`、`round_2`，清单 `Tools/concepts/gorge_round{1,2}.json`），约 2.2 美元（估）。通过的五站存成了目标图 `Docs/art/reference/target_gorge_{1_pool,2_shallows,3_dry,4_sink,5_mouth}.jpg`，俯瞰是 `target_gorge_0_overview.jpg`。被否的是「岩壁散成孤立石柱」：石和沙要是同一座山，沙贴着岩壁脚下堆上去。
  - Blender 骨架搭好了：`Tools/blender/gorge/scene_gorge.py`（Opus 子 agent 写的，主管在调参），场景文件 `04_script/blender_gorge/gorge.blend`，预览在 `Logs/previews/gorge/`。它不改 `scene_night_lake.py`，用 `ast` 读那边的参数，着色的函数是抄过来的。六个机位 `overview,pool,shallows,dry,sink,mouth`，每个机位有自己的时刻 `T_<机位>`（0 傍晚，1 夜）。单机位 `--res 640 --samples 24` 约 25 秒，六个机位 960/64 约 3 分钟；`--map` 出俯视地图。
  - 做到第 4 版（`v4_sheet.jpg`）：入口和浅水两站方向对了；岩壁网格在 s 430–600 自相交的问题子 agent 修了（截面沿平滑过的线排、深度按曲率封顶、岩顶并进地面高度场）。**还不行的**：峡谷口（mouth）还是一大片 V 形沙坡、两肩只在角上；黄昏两站偏暗偏蓝；岩壁的形还像圆角积木；浅水处 Lulu 站的地方是个深色圆盘。还没给 Roma 看过。
  - 第 11 版（`Docs/shots/gorge/current_gorge.jpg`，2026-11-23 给 Roma 看的第一版，等他回话）。第 5 版那次渲染被系统因内存不足停过一次，Roma 腾了内存后重跑正常；之后渲染都在前台跑。
    - 岩壁子 agent 重做成了平面拼的（`FacetField`：`FACET_*`、`DIAG_*`），蜡一样的感觉没了；`LEDGE_COUNT=1`，短的岩壁上两层台阶会叠成一层层的。
    - 光：深谷里低角度的太阳照不到地面。入口 `t=0` 太阳从左侧偏后（方位 -110、仰角 38）照亮右壁、水面在影子里；浅水 `t=0.25` 太阳顺着峡谷从后面来，地面才有光；黄昏两站只有岩壁顶上一道暖光，其余靠天光。白天的空气（`AIR_KEYS`）几乎关掉了，开着就是一片粉灰。
    - 地形：出口不让地面爬高坡（镜头只会看到一面沙坡），沙坡贴着岩壁堆到二十多米，岩顶从 120 降到 60 上下，峡谷口半宽 22 米、门外地面往下走。
    - **Roma 看了第 11 版：空间「还行」，荷叶「肯定不 OK」，要照溪流的荷叶和氛围做（TASTE 11-23）。** 第 14 版换成了溪流的真资产：`Tools/blender/gorge/lotus_kit.py` 导入 `plant_lotus_disc{,_b,_c,_d}_v2`、`disc_pad_v2`、`stem_v1`、`flower_v2`、`bud_v2`、`prop_boat_v1`、`prop_oar_v1`、`char_lulu_v03`（机器人；`ASSETS.md` 还写着 v02）、`char_dog_v01`，叶子的透光材质抄自 `river/cycles_kit.py` 的 `thin()`；溪流的文件没动。布局参数 `LOTUS_CLUSTERS`、`LOTUS_FRAME`、`LOTUS_PADS`。入口的太阳改成方位 -150、仰角 48，水面右半边才晒得到、叶子才真的透光；`LOTUS_SUN`（只照荷叶的作弊光）关着。俯瞰改成和入口同一个时刻。给 Roma 看的是 `Docs/shots/gorge/current_pool.png` 和 `current_gorge.jpg`，等他回话。还没有的：鱼、香蒲、涟漪；叶子的密度和暗部不如溪流。
    - **第 15 版（11-23，照 `Docs/art/STREAM_LOOK_GUIDE.md` 重做入口，等 Roma 看）**：`lotus_kit.py` 由子 agent 重写，直接 import `river/cycles_kit.py`（没改它），数用 `scene_underwater.py` 的 `STREAM` 块，层次照 `scene_layers.py`，加了香蒲和鱼群，荷叶区的水是溪流的水。主管调的：溪流出口两侧的岩壁压到十几米（`TOP_KEYS` 开头），不然 100 米的壁把太阳全挡住、叶子发灰；荷叶区水深 0.6–0.8 米；入口太阳方位 -128、仰角 46、颜色照溪流的偏白，天光 1.6 偏青；顶棚叶 `LOTUS_ROOF` 0.3（0.6 时水道全在影子里，水是暗绿的）；岸边浮叶 `LOTUS_BANK_PADS` 0.22、香蒲 0.05、花 0.2；机位在水道里 s -12、高 3.1 米，船在 s -1。图：`Docs/shots/gorge/current_pool.png`、`current_gorge.jpg`（五站）、`compare_20261123.jpg`（和溪流通过的那张并排）。和溪流比还差：叶子偏黄绿（溪流偏青）、水偏深、鱼看不见、近处的叶子有点虚。**俯瞰机位坏了**（岩壁压低后看到壁外面），没放进给 Roma 的图，要重定机位。
    - **Roma 看了第 15 版的入口：「OK好多了，就是这样」（通过，TASTE 11-23）。第 16 版（11-23，往里走的四站，等他看）**：子 agent 给岩壁加了斜裂线（`JOINTS`、`JOINT_*`）、凹处的深冷色（`RECESS*`）、顺裂线和台阶走的苔藓（`MOSS_JOINT*`、`MOSS_STREAK_*`）、岩层（`STRATA*`）；给沙加了有脊线的小沙丘（`DRIFT_*`，在高度场里，走线两侧 6 米内不长）和沿路渐入的风纹、细闪（`RIPPLE_S_KEYS`、`GLITTER_S_KEYS`、`GLITTER_DAY`）。主管调的：裂线改直改淡（`JOINT_WARP` 0.05、`JOINT_DARK` 0.38，原来弯得像手画的）；岩层关掉（`STRATA` 0，开着像条纹）；`RECESS` 0.65、`ROCK_VAR` 0.7；苔藓延到 s 400、顺裂线的减到 0.3（多了是一截截绿色短线）；沙丘加高、脊线改成顺着峡谷斜走（`DRIFT_DIR` 115）；**沉沙那一站的时刻从 0.5 推到 0.76、月光从 t 0.45 起（`MOONLIGHT_FADE`）**：黄昏的平光打不出沙的形，月亮从前方照过来风纹和脊线才读得出，这一站也因此和干峡谷不再像同一张图。图：`Docs/shots/gorge/current_gorge.jpg`（五站加夜沙漠的 `current_crest`）。还差：岩壁仍比参考图素（没有参考图那种沿裂缝的大片苔藓和受光的黄）；干峡谷的沙是平的；雾和云没做；俯瞰机位子 agent 挪到了 s 25（看不到荷叶），没放进图。
    - **Roma 否了第 16 版的浅水沙洲和干峡谷：「崖谷没有任何材质，没有任何纹理层次感，而且你要营造远的山更模糊」（TASTE 11-23，两张新参考 `target_gorge_depth_ref_{haze,peaks}.png`）。第 17 版（11-23，等他看）是重做的岩壁和空气**：子 agent 两趟搭的结构：岩壁网格里的真凹凸（`Relief`：裂隙 `CLEFT_*`、扶壁 `BUTTRESS_*`、挑檐 `OH_*`、脚下碎石坡 `TALUS_*`）；每块岩板自己的色族（`SLAB*`，按顶点存、交界落在折线上，`SLAB_BAND`）；顺岩板走向的笔触（`BRUSH_*`）；裂线只留在板边；苔藓改成实心的大片（`MOSS_COVER`、`MOSS_MASS_*`，`MOSS_CUT` 现在管成片的多少）；白天的空气 `haze()`（`HAZE_KEYS`：背着太阳冷蓝紫、朝太阳暖亮、低处浓）取代原来的 `air()`，t≥0.9 仍用夜沙漠的；交错的山嘴 `SPURS`；远山 `PEAK_RANKS`、`PEAK_BACK_RANKS`；干河床的堤 `CH_BANK_*` 和落石 `BOULDER_*`。主管调的：浅水那一站改成真的斜阳（t 0.25 太阳仰角 34、强度 6.5，天光 0.7，天顶蓝、地平线浅），岩石固有色改暖赭；干峡谷的太阳加强到 9、地平线改成晚霞色、曝光降到 0.55；`SLAB_VALUE` 0.24、`BRUSH_VALUE` 0.10；苔藓 `MOSS_COVER` 0.10、`MOSS_NZ` (0.12, 0.45)、顺裂线的关掉；`MIST_GAIN` 1.2（3 的时候峡谷缺口的天上是一条灰带，那是雾的体积，不是空气）；落石 11 块放在 s 335–440。图：`Docs/shots/gorge/current_gorge.jpg`、`current_shallows.png`、`current_dry.png`、`current_pool.png`。还差：远山从地面机位几乎看不见（近处的壁太高，只有干峡谷左上露出一排）；要再多层得抬高拐弯处的远壁或改机位；光束没做；俯瞰没重定；`PAINTERLY_RECIPE.md` 没有岩石和空气透视的章节，子 agent 给了建议稿（在它的报告里），还没写进去。
    - **第 18 版（11-24）**：Roma 否了第 17 版的浅水沙洲（「现在这个程度是肯定没有办法交图的……非常有层次感，你做不出来不要回来找我」，参考 `target_gorge_depth_ref_layers.png`）。这一版补的是「层」：
      - 新文件 `Tools/blender/gorge/scenery_kit.py`（子 agent 搭，参数都是 `SC_*`）：壁后的远峰和三道更淡的山脊（`build_massif`）、天上的云和谷内的薄雾（朝镜头的发光透明片，不是体积）、成片的草地（`floor_grass`）、灌木、草丛、石头、s>150 的开阔水改成映天的镜面（`open_water`）。远山、云、植被在 t 0.55–0.75 淡掉，夜里两站不变。
      - `scene_gorge.py`：岩壁的面更小更多（`FACET_ALONG` 22–60、`FACET_UP` 0.3、`FACET_AMP` 12）、折线按角度做硬边（`WALL_SHARP_ANGLE` 13）、网格加密（`WALL_STEP` 1、`M_FACE` 160）、笔触加重（`BRUSH_VALUE` 0.22）、苔藓两个调子（`MOSS_DARK`）；太阳变小（`SUN_ANGLE` 0.8，影子边硬）；合成器里加了 Kuwahara 绘画滤镜（`PAINT_*`，只在 t<0.8 开）；`TOP_KEYS` s 360 起压低；shallows 机位降到 2.6 米。
      - 光：浅水的太阳方位 -176（从镜头背后照，两壁都亮）；干峡谷太阳仰角 15–17，左壁受晚霞；白天的空气 reach 480。
      - 坑：草地的干草色块在黄昏里像脏斑（`SC_GRASS_S` 提前到 322 结束）；散布的板石有一块渲成纯黑（`SC_STONE_SLAB` 置 0，原因没查）；`MOSS_S` 现在是 (285, 338)。
      - 还差：浅水的主峰仍是一个大三角；云的形偏插画；左壁脚的绿连成一条；月下沉沙那一站现在是五站里最素的；俯瞰没重定；`PAINTERLY_RECIPE.md` 还没补岩石、空气和滤镜的做法。
    - **第 19 版（11-24）**：Roma 同意生成资产（「生成」）。6 个新资产（三种灌木和树、枯灌木、芦苇、带苔河石，登记在 `ASSETS.md`）加高山那章已有的草丛、灌木、石头，经 `scenery_kit.py` 的 `SC_ASSETS` 表放进场景，程序拼的形只在资产缺失时出现。花费：设定图约 2.45 美元（估），Tripo 180 点（余额 1310），在报的数里。
      - 坑：原始 GLB 一百多万面，每次搭场景都要减面，搭建从 60 秒涨到约 230 秒；该给这 6 个出 `_clean.glb`（代码优先读它）。小花资产没有茎、看不见，关了。`env_alpine_boulder`（高楔形）放大后像碎片，权重 0。`SC_KEEP` 7（Lulu 周围 7 米不放东西）。
      - 还差：浅水主峰是大三角；云偏插画；月下沉沙右坡的石头在夜里偏亮；俯瞰没重定；没进 Unity。
    - **第 20 版，没渲完（11-24）**：Roma「继续下一步」。月下沉沙（sink）补了层：缺口后面三道淡下去的沙脊（`SC_NIGHT_RIDGES`）、鞍部的月光薄雾（`SC_NIGHT_MIST`）、月亮光晕（`SC_MOON_GLOW`）、只照岩壁的冷补光（`SC_NIGHT_KEY`）、夜里的石头压暗半埋；我调的：`DRIFT_KEYS` s 430/520 提到 6/8 米、`DRIFT_SLIP` 0.12、t 0.7 的曝光 0.8 → 0.5。夜云那张扁平的关了（`SC_NIGHT_CLOUDS` 只留低的一团），要像夜沙漠得用体积云，没做。试渲 `Logs/previews/gorge/rk_sink.png` 我看过，可以。6 个峡谷资产出了 `_clean.glb`（`Tools/blender/gorge/clean_assets.py`，各约 1.2 万面），搭场景回到 50–70 秒。
      - **五站连渲在第二站内存不足停了**（Cycles Out of memory，已用约 6.8 GB），只出了 `v20_pool.png`；没重试，等 Roma 腾内存。再渲时一站起一次 Blender。**补：Roma 腾了内存后，四站各起一次 Blender 渲完了（960/128，每站连搭带渲 2–3.5 分钟），`Docs/shots/gorge/current_*` 已是第 20 版，新增 `current_sink.png`。以后五站一律分开渲。**
    - **第 21 版（11-25）**：Roma「同意，先做那种成团的云」。sink 加了体积云（`scenery_kit.py` 的 `SC_VCLOUD_*`，做法照 `ending/scene_night_lake.py` 的 HEAP；只在渲 sink 时才建，其余四站不建）。三团：月亮左边一大团、左壁顶上一团、缺口右边一小团（`SC_VCLOUD_HEAPS`）。这个机位正对月亮，云是逆光的，照搬夜沙漠的参数只出一片发亮的平色，所以加了一盏只照云的侧光 `SC_VCLOUD_KEY`（方位 -70、仰角 40、强度 4.5），并把前向散射降到 0.35、自发光 0.4、吸收 0.6、圆顶改小改圆（SIZE 0.2、MOUND 0.6、PUFF 0.9）。云片 `SC_NIGHT_CLOUDS` 在体积云开着时不建。云对内存和时间没有看得出的影响（峰值仍约 15 GB，是搭场景阶段的）。`current_sink.png` 已换。还差：云的明暗对比比夜沙漠那张弱，团的边偏软。
    - 已知不足：岩壁现在偏素，面上没有东西；苔藓只有零星几块，有一块偏荧光绿；雾几乎看不见；Lulu、船、荷叶是占位的简单形体；俯瞰那张最弱；峡谷口近处沙上的波纹和闪粒偏重（是夜沙漠的沙在近处的样子）；夜沙漠的云没搬过来。
  - 留着问的：这一段会加长全片、要动叙事和 TECH_PLAN §3 的排布，接进游戏之前要 Roma 点头（他口头说了「没问题」，改原件时再确认一次）。**11-25 问了，见下一条。**
- **2026-11-25 · 会话 E · 搬进 Unity 的第 0 步（准备）做完，Unity 里还没有 gorge 的场景**
  - Roma：「要开始将这一幕搬进游戏并且真正的和溪流那一幕结合了」。四个「先问」他都答了（DECISIONS_LOG 80）：划船段后接峡谷，河后半段、音乐厅、塔、尾声退出流程（全片约 19 分钟）；会话 D 名单外的河的文件我可以改；叙事和 TECH_PLAN 直接改；不要冰，夜沙漠按现在的搬。
  - 已改：叙事（`00_admin` 原件和 `Docs/source/`，备份 `Lulu_Final_Narrative_before_2026-11-25.md`）：0.10 的表、第三章到划船段为止〔J11〕、新的第四章峡谷〔Q01–Q05〕、第五章夜沙漠〔R01–R04〕，旧四、五、尾声标「〔退出流程〕」原文不删；`TECH_PLAN.md` §3 追加了新排布（峡谷 z 970–约 1570 `40_Gorge`，夜沙漠约 1570–2200 `50_NightDesert`，枚举 4、5 改名不改号）。**游戏代码一行没动。**
  - `PAINTERLY_RECIPE.md` 第 10 节（子 agent 写，我读过）：岩壁、空气层次、绘画滤镜、夜的三样在 Unity 里怎么做，全部未验证。要点：岩壁网格直接导 FBX（硬边法线 Import），岩板色族进顶点色、`s/hf/edge/w/recess/dip` 进 UV 层，新着色器 `Lulu/GorgeRock`（光照抄 `LuluRiverLight.hlsl` 的 `LRSolid`、`LRShadowEx`，实时阴影，不烘光）；远峰用网格加 `_LayerHaze`；体积云在 Blender 渲成天空板；浅水复用 `RiverReflection`；`GorgeDirector` 按 s 推进 t、只进不退、`TimeOfDay.external = true`。**两处要我看着画面定**：`SUN_KEYS` 在 t 0.40–0.42 太阳方位从 −140 跳到 60（连续走时影子会甩）；`PAINT_T` 代码是 t<0.8（sink 开着滤镜）而注释说 sink 不开。
  - 只读审视的结论（子 agent，行号在它的报告里，这里记要点）：河没有结尾段，`RiverCourse.EndZ` 1672 直接进白盘；`RowEndZ` 970；`LuluTests.cs:125,141,147,172` 把 468/1672 和池的宽度钉死；第三章结尾全在 `Chapter3River.cs` 的 `Run()`（:100–155），J07–J10 从没写过；下船唯一的实现在 `Chapter4Hall.cs:55-72`（`Lulu.Detach` → `WalkTo`），`Boat` 没有下船接口，只有 `Aground`；`StreamTrigger` 不存在，用的是 `Core/Zone.cs`，加载卸载是各章脚本直接调 `SpaceStreamer`；场景清单写死三份（`SceneBuilder.cs` 的 `BuildAll`/`SetBuildList`、`BuildTools.cs:12`、`PlayFromBoot.cs:33`）；`Lulu/Sky` 没有月亮，星星是 `TimeOfDay.MakeStars()` 的粒子；Boot 的白塔只有 `AlpineDirector.Activate()` 会藏；小狗还在第三、四、五章和尾声的代码里；会碰到但在会话 D 名单里的：`RiverLife.cs`（荷叶生成 z 480–1670、`riverPaint` 按 EndZ 淡出）、`RiverLight.cs`（`RollZ`）、`water_river.mat` 的 `_PaintFadeZ` (1625,1670)。
  - **资产**：六个峡谷资产已转 FBX（`Assets/Art/Generated/{plant,env}/*_gorge_*_v1.fbx`）并建了 Prefab（子 agent 做，预览图我看过四张，形和颜色对）。尺寸是代表值（灌丛宽 2.4 米、树高 2.8、枯灌木高 1.2、芦苇高 1.4、石头宽 1.0），摆的时候再缩放；这一批 Tripo 的正面在 Blender +X，导出时转了 −90°，从 Blender 原样搬旋转角要补这 90°。`export_clean_fbx.py` 加了 `--height/--width/--rot-z/--version`。已知问题：小树树冠偏黄、树干斜（树根离轴心约半米）；枯灌木是一片扇面，要随机转向或交叉摆；Prefab 用的是 `Lulu/Toon`（切色阶），进场景时换成真光的材质。**没在游戏里看过（没出包）。**
  - **坑：`AssetTool.Sync` 会把全部 Prefab 重写一遍，并给 `prop_fluffball.prefab` 多塞一个 `Model` 子物体（会多出一个球）。** 这次子 agent 先备份 `Assets/Lulu/Prefabs` 再覆盖回去（备份在 `Logs/sync_backup_20261125_prefabs`）。下次跑 Sync 之前先把它改成只处理新的或版本变了的资产。Sync 还让 `toon_model*.mat` 各多了一行 `_PetalHead`，不是这边的改动，没提交。
  - **Roma 11-25 定了：「永不砍」里那六场戏不要，整个放下（DECISIONS_LOG 81）。** 夜沙漠不加交互，走到水边结束。还没定的：水边那一帧之后怎么收（片名、名单）；白塔不在以后的「目的地」（先按我的想法做：峡谷里是缺口的光和月亮，夜沙漠里是月亮）。
  - **下一步（新会话接着做，顺序）**：
    1. 河收尾：`RiverCourse` 的终点改到约 1000、`Chapter3River.Run()` 在 970 后不进飞驰而是交给新的第四章、`LuluTests` 跟着改；`RiverLife`、`water_river.mat` 里按 EndZ 的数在会话 D 名单里，列清单给 Roma 转。
    2. 导出：`scene_gorge.py` 加导出（地面、两壁、山嘴、远峰、水面网格、碰撞走廊、`*_KEYS` 的 JSON、资产摆放表），照 `Docs/ALPINE_UNITY.md` 的格式。
    3. Unity：`SceneBuilder.Gorge.cs`、`Lulu/GorgeRock`、`GorgeDirector`、`Chapter4Gorge`（搁浅、下船、步行）；先把 pool 和 shallows 两站在游戏里和 Blender 并排。
    4. 夜沙漠同样的三步。
  - 花费：这一步没有花钱。
- **2026-11-25 · 会话 E · Roma 试玩后：水的接缝修了，草的闪减了三分之一（原话在 TASTE §1；子 agent 做，我看了图）**
  - 接缝：硬边是河水网格的尽头（z 1000，河水后画、不透明，盖住峡谷水）。只改了峡谷这边：荷叶区水面用自己的材质 `gorge_water_lotus`（队列 2995，在河水之后画），从 s 0 起、s 12 到 28 淡入（`_FadeInS`），再用峡谷水自己的颜色盖住 s 8 到 64 的水底（`_VeilS`、`_VeilK`）。常量在 `SceneBuilder.Gorge` 顶上（`GorgeSeam*`）。新机位 `-gorgeshot-only seam,seam_fwd`。说明在 `Docs/GORGE_UNITY.md` §8d。
  - **切口后来修了（同一天，Roma：「修切口」）**：两块都是河谷网格 `river_valley`（左边是高出水面的左岸，右边的直边是网格在 z 1000 的尽头）。`RiverCourse.cs` 加了 `EndSinkZ` (972, 996)、`EndSinkDepth` 1.2：河谷在这一段沉到水下 1.2 米，岸上的起伏同段淡掉（`RollZ` 改成 (500, 530, 972, 996)），峡谷自己的岸接过来。z ≤ 972 不变（测试过，`riverrow` 机位修前修后平均差 0.48/255）。重建了 30_River。第四章自动通关 `Logs/run_20261125_gorge1` 有 route complete。图：`Docs/shots/gorge/current_game_seam.png`、`current_game_pool.png`。附带：原来立在那段岸上的几片荷叶跟着低了，站在水里。新的排查参数 `-gorge-probe`、`-gorge-hide <名字>`。下面是修之前写的：
  - **（已修）河谷地面在 z 1000 的切口。** `Logs/gorgeshot_83/seam.png` 里左边水中一块带深色斑和褐色条的绿地、右边一块边缘笔直的黄绿地，都是河的岸在峡谷的水里露出来的端头。要在 `SceneBuilder.Gorge` 里加一条过渡地面（z 990 到 1040，高度从 `RiverCourse.GroundHeight` 渐变到峡谷地面），或者让河的岸在 970 之后沉下去。
  - 闪：`-gorgeshot-seq <站>:<帧数>` 连拍量的。原因是远处不到一个像素宽的草叶和灌丛轮廓，被 Kuwahara 的扇区翻转放大成一块块地跳。修了：12 到 40 米草叶过渡到平均草色（`gorge.grass_far_flat`）、叶尖改成按高度切（`gorge.grass_tip_mode`）。量到的闪 1.63% → 1.05%。还能降的：`gorge.kuwahara_sharp` 8 → 4（0.87%，但硬边会软，没动）；灌丛轮廓占剩下的四成。**Roma 走动加转镜头时看到的闪是不是这个，没法确认。**
  - 静水站中景的水略亮略青了（`Logs/gorgeshot_83/pool.png`），我看可以接受。测试 35/35，出包 0 错。没重跑自动通关。
- **2026-11-25 · 会话 E · 沙洲铺了真草叶，地上的东西成组加密（Roma：「铺草加密」；子 agent 做，我看图、调）**
  - 草：`GorgeGrass.cs` 加 `LuluGorgeBlade.shader`（没复用 `AlpineFlora`，只引用第一章的四个草丛网格），长在 `GorgeGround` 草遮罩的同一个函数上，草下地面用草脚的颜色，60 到 90 米沉进地面的平均草色。37 个 `gorge.grass_*` 键，说明在 `Docs/GORGE_UNITY.md` §8c。帧时间 shallows 多 1.25 ms。
  - 加密：`SceneBuilder.Gorge` 的 `GorgeSceneryMore`（种子 4517，常量在文件顶上）：薄的三种两株交叉；灌丛和石头旁补 1 到 3 个成组；shallows 前景补两组。实例 1174 → 1758。只覆盖 s 140 到 700，pool 一带没补。
  - 我的 tune（还没写成默认值）：`gorge.grass_bright` 1.3，地面 `_GrassCut` 0.52、`_GrassPatch` 40、`_GrassRag` 0.15：绿地从沙上的碎屑并成几大片。
  - 现在的图：`Docs/shots/gorge/current_game_shallows.png`（`Logs/gorgeshot_67`）。
  - **性能后来修了（同一天，Roma：「先修卡顿」）**：量出来道具一项占约 17 ms（五种 v2 各约 2.4 万面、1751 个在视锥里、每个单独一次 draw call，主相机、4 级阴影、镜面各画一遍）；草、河、地层、滤镜各只有 1 到 2 ms。修法：每种两档 LOD（`Tools/blender/gorge/make_prop_lods.py` 出 `_v2_lod1` 约 3500 面、`_v2_lod2` 约 700 面；`GorgePropLod.cs` 给 Prefab 加 LODGroup，`Heights` (0.10, 0.03, 0.004)，LOD2 不投影）；`LuluGorgeProp` 的 `_InstColour`、`_InstK` 改成实例化属性，同网格同材质合批。**pool 稳定 27.5 → 10.7 ms，沿路峰值 14.6 ms（s 180）**，shallows 14.5，dry 6.5；画面对比看不出变化（`Logs/crop103_shallows.png`）。我之前写的 50 ms 是拍图时第一站的热身（着色器首次编译），**开局那一下的卡还在，没处理**（可以在进第四章前预热着色器）。新的测量：`-gorgeperf`、`lane<s>` 机位。没验证：走动时 LOD 切换跳不跳。下面是修之前写的：
  - **（已修）pool 一站 50 ms/帧**（换资产之前 16 ms）。我猜是新模型每个两万多面、七百多块石头、没有 LOD，pool 机位顺着峡谷看过去全在视野里，再乘阴影级联和镜面相机；没验证。下一步给这五个资产做远处用的低面版本或按距离剔除。
  - 没验证：sink、mouth；走动时草格子填充卡不卡；自动通关没重跑（出包 0 错，测试 27/27）。
  - **Roma 第二次试玩（11-25，`f201665`）**：走到峡谷口「过不去了……有个空气墙」，「沙子感觉做的很粗糙，完全没有之前 Blender 的那种感觉」（TASTE 11-25 最后一行）。原因：第五章夜沙漠没搬进游戏，`Chapter4Gorge` 到峡谷口就结束（TODO〔R01〕）；sink、mouth 两站的沙和夜里的岩壁从没在游戏里拍过调过。**下一阶段就是这两件：先把 sink、mouth 调到 Blender 的样子，再把夜沙漠搬进 `50_NightDesert`（跟峡谷口 x≈241、z≈1557 接上）。** 卡顿和模型远近切换他没有再提。
  - **同一天做了这两件（`a5ff621` 峡谷的夜、`6133071` 夜沙漠，加这一轮的修补）。Roma：「就是按照图中的这样来」（照 Blender 图做）。** 决定在 DECISIONS_LOG 83，做法在 `Docs/NIGHTDESERT_UNITY_PLAN.md`（第 7 节是实际做成的样子）和 `GORGE_UNITY.md` §8f。
    - 现状：`50_NightDesert` 在游戏里，`Chapter5NightDesert` 在峡谷 s 640 自己接棒，空气墙没了，自动通关 `-chapter 4` 走到水边 `route complete`（`Logs/run_20261125_nightdesert2`，在沙和阴影的修补之前跑的）。到水边只打一行日志，之后的收尾没做。测试 39/39。
    - 拍图：`Lulu.exe -ndshot "<绝对路径>" [-ndshot-only start,mid1,mid2,crest,descent,lake,back,handover] -ndshot-size 960x576 -nd-tune "<绝对路径>/Tools/nightdesert/nd_tune.json"`；峡谷的夜用 `-gorge-tune .../Tools/gorge/gorge_tune_night.json`（= 我的 tune 加夜里的几行）。最后用的编号：ndshot_08、gorgeshot_120。
    - 我的调参（没写进默认值）：`nd_tune.json` 里闪粒收到 0.55、聚合格子 3 像素。
    - 截图：`Docs/shots/ending/current_game_*.png`、`Docs/shots/gorge/current_game_{sink,mouth}.png`。
    - **Roma 试玩后（11-25 晚）：「还挺不错的效果」；要求修下坡镜头陷进地形；建议沙对走过有反应、更生动。都做了（DECISIONS_LOG 84）**：镜头不再穿地（逐帧最低离地 0.8 米）；脚印、陡坡滑沙、风的明暗；闪粒减少调暗、脚印加深、云步进 52，这些已写进 `SceneBuilder.NightDesert` 的默认值，`nd_tune.json` 现在是空的。自动通关 `Logs/run_20261125_nightdesert3` 到水边 `route complete`（在我改默认值之前跑的）。走动序列：`-ndshot-seq down|up|seam|flat|steep`。最后用的编号 ndshot_14。**等 Roma 再试玩。**
    - 还没验证：鼠标把镜头转到侧面或回头时下坡的表现；脚印只留在沙漠自己的地上，峡谷口那段没有；峡谷的夜沙没接脚印和风（接口留了，默认关）。
    - 没验证／没做：走动时闪粒会不会爬和闪（只看了静帧）；36° 下坡真人走稳不稳；沙丘的月影不落在 Lulu 身上；crest 倒影里还有淡的横纹；对岸云带偏亮偏硬；峡谷的云堆偏卡通、mouth 左壁一整块暗；走出峡谷口星星会跳一下（`NightSky.hlsl` 的 `NKStarField` 可以接进 `LuluGorgeSky`）；crest、descent、lake 帧时间 10.5–11.6 ms 贴着 12；第五章 5.5 分钟比叙事多；水边之后怎么收没定；修补之后自动通关没重跑。
- **2026-11-25 · 会话 E · 峡谷地上的资产重新生成了五个（Roma：「重新生成」；子 agent 做，我挑图、看图）**
  - 设定图第 2 轮：`Tools/concepts/gorge_props_round2.json`，24 张在 `01_source\generated\assets\<ID>\round_2\`，用的是便宜的 `gemini-2.5-flash-image`（约 0.94 美元，估）。我挑的：shrub_low r2_2、shrub_round r2_1、cliff_tree r2_4、reeds r2_3、dead_bush r2_1、river_rock r2_4。
  - Tripo（API，`--face-limit 25000`，不再减面）：六个各 30 点，共 **180 点，余额 1130**。五个换成 v2（`ReplaceFromArgs`，Prefab 原地换）；**dead_bush 又出成一片扇面，跳过，留 v1**。后处理脚本是新的 `Tools/blender/gorge/clean_assets_r2.py`（旧的会覆盖第 1 轮的文件）。`GorgePropImport` 版本 2，灌丛和树的平滑角 100。
  - 已知的毛病：shrub_low 和 cliff_tree 前后很浅（深是宽的三成），侧着摆时显得小而稀；cliff_tree 云片顶面黄绿偏荧光，没拍近景。
  - **滤镜笔刷减半**（`gorge.kuwahara_size` 2，在我的 tune 文件里）：4 的时候地上的叶片、芦苇、草被抹成一团，2 的时候看得清，岩壁的折线仍然是直的。
  - 现在的图：`Docs/shots/gorge/current_game_shallows.png`（pool、dry 还是换资产之前的）。我看：球团没了，但**地面变稀、变空**，要靠真草叶和更密的摆放补。没验证：sink、mouth；测试和自动通关没重跑（出包 0 错）。
- **2026-11-25 · 会话 E · 峡谷的山改成第一幕那种地层山（Roma：「山脉的感觉应该跟第一幕匹配」「地上的元素还是很低面」，TASTE §1；子 agent 写，我看了图）**
  - 山：第一幕的山壁来自 `Tools/blender/desert/wall_rock.py` 的 `material()`（真位移加烘焙），不是 `AlpineRock`。同一个函数搬进了像素着色器（`Gorge.hlsl` 的 `GZStrataEval`/`GZStrataTint`，`_Strata*` 参数，`GorgeRock` 和 `GorgeFar` 都有）：大小两档地层、软硬层、唇、冲沟、扶壁、色带，法线由高度差分得到，朝太阳走 6 步做层间投影。**顶点没动**，所以剪影、墙顶、两块大面的交界还是直的；要一级级的剪影得回 Blender 给墙加真位移再导出（会动到已通过的静水站，没做，要先问 Roma）。说明在 `Docs/GORGE_UNITY.md` §8b。`SceneBuilder.Gorge` 每次重建把 `_Strata*` 重置成着色器默认值，改默认值改着色器的 Properties。
  - 地上的东西：带棱是因为 FBX 带的是减面后的硬边法线，`Assets/Lulu/Editor/GorgePropImport.cs` 让六个 `*_gorge_*` 按角度重算法线（`AssetTool` 会把法线设回「导入」，所以单独写了导入处理）；`GorgeProp` 加了 `_NormalSphere`、`_OwnFlat`、`_Rag`。**成团是模型本身的造型**（设定图就是几个圆球拼成一团），着色器救不了，要重出设定图重新生成，没做。沙洲换真草叶（抄一份 `GorgeBlade`、复用 `AlpineFlora`）只有方案，约一天，没做。
  - 现在的图：`Docs/shots/gorge/current_game_{pool,shallows,dry}.png`。我看：山是同一种山了；地上的灌丛和石头仍是圆团。没验证：sink、mouth 和夜里的地层；走动时远处层理线闪不闪；帧时间 dry 8.8 ms、pool 16 ms 各只跑一次；自动通关没重跑。
- **2026-11-25 · 会话 E · 峡谷「很糊」修了一轮（Roma 的原话在 TASTE §1；子 agent 写，我看了图）**
  - 原因：Blender 的清晰来自合成器的各向异性 Kuwahara（不开滤镜的原始帧 `Logs/previews/gorge/sk_nopaint_shallows.png` 同样有台阶和软斑）。Unity 里补上了：`Hidden/Lulu/GorgePaint`（`LuluGorgePaint.shader`、`GorgePaint.cs`，只挂主相机，只写了 render graph 路径）。旧的方块滤镜 `gorge.paint` 默认 0。
  - 一起做的：笔触改用仿 Blender 的 Perlin（`_BrushNoise`、`_BrushDetail`）；水面平面镜面反射 `GorgeReflection.cs`（`gorge.refl*`，s 270 到 290 以后退回屏幕反射）；云按 `scenery_kit.cloud_material()` 移植成成团的硬边云；只给某一站用的远峰和云片按 t 淡入淡出（`gorge.far_shots_only`、`gorge.cards_shots_only`）；阴影贴图 4096。全部键在 `gorge_tune.example.json`，说明在 `Docs/GORGE_UNITY.md` §8a。
  - 我的 tune 文件（`Tools/gorge/gorge_tune.json`，还没写成默认值）现在多了：折线带收窄、笔触和苔藓硬边、影子硬、静水站从头就开滤镜并藏掉 dry 那座台阶峰（照 Blender 的静水帧）。
  - 现在的图：`Docs/shots/gorge/current_game_{pool,shallows,dry}.png`。自评 shallows 约 18/24：折线直了、笔触对了、云和倒影对了；差在倒影偏淡、右墙苔藓比 Blender 少、前景灌丛被滤镜抹得有点软、Blender 右侧大岩下半的斜投影游戏里没有（没查）、左墙的长裂线看不到（没查）。
  - **没验证**：sink、mouth 两站；走动时滤镜和镜面的帧率（静帧 shallows 10 ms、pool 15 ms）；滤镜盖在河的荷叶上（静水站）走起来的观感；没重跑自动通关。
- **2026-11-25 · 会话 E · 河尾的荷叶收住了（Roma：「你来改」，改的是会话 D 的 `RiverLife.cs`）**
  - `RiverLife.CutRiverEnd()`，排在 `CutDropGap()` 后面，同一个做法：布局照旧铺到旧的静水塘，**随机序列不动，划船段每片叶子、光柱、鱼都在原位**；铺完再按位置的哈希删：高叶（水面 3.4 米以上）从 z 930 到 990 逐渐删光，低叶、花、睡莲叶从 974 起，998 以后全删，岸上的草、苔、石头同样截掉。三个数是 `endRoofZ0/endRoofZ1/endLowZ0`。日志一行 `the river's end at 1000: 2616 leaves, 640 heads`。
  - 结果：静水那一站从荷叶缝里看到峡谷了，构图和 Blender 的对上（`Docs/shots/gorge/current_game_pool.png` 对 `current_pool.png`）。出包 0 错，测试 27/27。**没重跑自动通关，没看划船段 930 到 970 的实际观感（会话 D 可能要看一眼）。**
  - 还在的：河和峡谷水面之间有一条沙洲带灌丛；远处正中那面墙有横向的台阶条纹；游戏里的水面比 Blender 的窄、叶子多。
- **2026-11-25 · 会话 E · 第 2、3 步：峡谷导出并进了 Unity（`40_Gorge`），能从划船走到峡谷口；画面在调，还没给 Roma 验收**
  - 导出：`scene_gorge.py --export`（`Tools/blender/gorge/export_gorge_unity.py`，读回检查 `check_gorge_export.py`），格式 `Docs/GORGE_UNITY.md`，导出包在仓库外 `../blender_gorge/unity_export/`。搭 22 秒、导出 69 秒、峰值 4.2 GB。搁浅点 s 206。
  - Unity：`SceneBuilder.Gorge.cs`（`BuildGorgeOnly`，导入后处理 `GorgeImport`）、`GorgeDirector`（按走过的最远处推进 t，读 `Resources/Gorge/gorge_scene.json`）、`GorgeData.cs`、着色器 `Lulu/GorgeRock/Ground/Far/Water/Prop/Sky/Card` 加 `Gorge.hlsl`。锚点：根在 (7.69, 5.0, 970)、绕 y 转 +21.63°，所以**峡谷口落在 x≈+241、z≈1557**（夜沙漠要跟着这个摆）。
  - **我的调参路（不用出包、不用 Unity）**：改 `Tools/gorge/gorge_tune.json` → `Builds/Lulu/Lulu.exe -gorgeshot "<绝对路径>/Logs/gorgeshot_N" [-gorgeshot-only shallows,dry] -gorge-tune "<绝对路径>/Tools/gorge/gorge_tune.json" -logFile "<绝对路径>"` → 看图。全部可调的键在 `Tools/gorge/gorge_tune.example.json`。现在 tune 文件里有四项还没写成默认值（苔藓 `_MossCover` 0.46 和两个更深的颜色、水的 `_ReflK` 0.8）。
  - 退回过一次，修掉的：岩面交界的锯齿（硬边只能沿 1 米网格走；导入时写一层 UV4 的平均法线，折线窄带里用它，`_Crease`）；天光加了峡谷遮挡 `GZCanyon`（背光面发灰的原因）；草和苔藓的边缘抗锯齿；云雾片软边；439 个高山实例放进去了（五个新 FBX 和 Prefab，`AssetTool.SyncNew` 只建没有 Prefab 的，不再重写别的）。视角量过是对的（叠图 `Logs/overlay_*`）。
  - 现在的图：`Docs/shots/gorge/current_game_shallows.png`、`current_game_dry.png`（Blender 的是 `current_shallows.png`、`current_dry.png`）。我的自评约 15/24（压过一档）：构图、真影子、岩面的块面有了；差在天上的云（平的条）、远峰轮廓的台阶、沙偏素、灌丛偏荧光黄、整体比 Blender 软。**不到 20，不请 Roma 验收。**
  - **没解决**：① Blender 里 dry 左边沙丘大半在影子里、Unity 里整片受光（子 agent 猜是 Blender 的体积雾带挡了斜阳，没验证；Unity 这版反差更大，我看着不差，先留）；② pool 被河的荷叶顶盖住（`RiverLife`，会话 D）；③ 第四章走 5.3 分钟（目标 2.5，步行 444 米）；④ 夜里三站没精修（体积云板、两档风纹、月光边、闪粒）、平面反射、鱼和萤火虫没放；⑤ 这一轮修完后没重跑自动通关。
- **2026-11-25 · 会话 E · 第 1 步「河收尾和第四章骨架」做完（子 agent 写，我读了关键 diff、看了截图）**
  - `RiverCourse.EndZ` 1672 → 1000，别的常量不动；z 468–970 逐数不变（测试 `River_RowingStretch_IsUnchanged`）。`Chapter` 枚举 `Gorge = 4`、`NightDesert = 5`，旧的三个类留着，用 `OldHall = 40`、`OldTower = 50`。场景清单统一成 `BuildTools.GameScenes`（不存在的场景自动跳过），`40_HallTower` 退出；新入口 `SceneBuilder.BuildRiverOnly`。
  - 第三章划到 970 做〔J11〕，把船交给新的 `Chapter4Gorge`（`DriftIn` → `RunAground` → `StepOff` → `WalkUp` → `ReachMouth`）；旧的飞驰到 J06 搬进没人调用的 `OldRideAndRush()`。`Boat` 改成读可替换的航道 `BoatLane`（河上是 `RiverLane`，逐项等价）；下船抽成 `ChapterScript.StepOffBoat`。参数在 `Tuning` 的「Chapter 4 · the gorge」。
  - **现在峡谷用的是临时直线航道 `TempGorgeLane`（没有地面没有水，只有一层看不见的地板）**：真数据用 `BoatLaneData`（`centre`、`halfLeft/Right`、`groundAtS`、`walk`）喂给 `Chapter4Gorge.laneData` 就自动换掉。Q04 天色、卸载 30_River 前把船移到常驻场景，是 TODO。
  - 检查：编译干净；测试 22/22；出包 0 errors；`Logs/run_20261125_gorge1`（`-chapter 3`，河 3.53 分钟、第四章 0.89 分钟）和 `gorge2`（`-chapter 4`）都 `route complete`，没有 STUCK/ERROR。河前段的截图和以前一样。
  - **卡在会话 D 名单上、没改的**：① `RiverLife.cs:255`（荷叶铺到 `PoolZ+20` = 1640）、`:25`（`z1 = 1670`）、`:1577`：1000 以后荷叶和茎浮在空中，交接处往前看得见。改了会让划船段上后面铺的光柱、光球、鱼换位置（同一条随机序列），所以由 D 定。为了不动这条序列，飞驰段和风的 7 个声源还建着（`RetiredRideSounds`，不可用）。② `water_river.mat` 的 `_PaintFadeZ` 还是 (1625, 1670)。③ 重建让 `Resources/Materials/River/*.mat` 16 个材质各多一行 `_ClipUnder: 0`（D 的着色器新属性），没提交。
  - （下面一行是当时没查的；后来 `GameFlow.PrimeRiverLight` 让 `-chapter 4` 先当 2.2 秒河，解决了。）没查的：`-chapter 4` 直接跳进来时河的光比划过来时亮、平（猜是河的光靠第三章流程初始化）；`AuditionDirector` 的「Summit at night」还读 HallTower；小狗还在船上。
- 复刻像了以后要问 Roma 的：冰山、浮冰、窄路的攀登怎么和这张画面合在一起（这张图里是沙或雪的缓坡和石板路，没有冰）；湖心那点光是什么、Lulu 到了以后做什么。
- 我对空间的设想（白模就按这个搭，还没给他确认）：山脚起步 → 贴着冰壁的窄路盘上去（一边是壁一边是云海，路上能看到山顶的光）→ 最后一段是两面冰壁之间的窄缝 → 走出窄缝平视整片湖 → 踩着浮冰沿一道水路往湖心走，两侧冰山越来越高 → 湖心一片开阔的水，光悬在上面。
- 他回了以后：按最高分出第 2 轮；定了目标图出 2K 存 `target_ending_final.png`；然后 Blender 白模（山的整体、窄路的路线、山口、湖），进 Unity 前要和别的会话排队。

**2026-11-21 · 溪流 · 会话 D：第 1 步审视完，提案已交给 Roma，等他回（没动任何代码、没跑 Unity、没花钱）**

- 任务（Roma 11-21）：图书馆场景删掉，第一章之后直接是溪流。新开场：抱着大花降落 → 落进溪流、沉下去一点 → 花也沉下来（Lulu 看见）→ 水下看到船底、游过去 → 接现有的河。水下的目标图：`../../01_source/reference-for-claude/river/1b917868977b6603f7b81cb6e6854cc4.jpg`（只点名了视角；画风仍按河的 MVP 通过版）。和第一章的分界：`Chapter1Wasteland.OnEnteredClouds` / `DescentHandoff`（`Docs/ALPINE_UNITY.md`），第一章的文件不改。
- 审视用的是会话 B 11-21 的包的截图（`Logs/run_20261121_alpine_full2/34_c3`、`38_c3`），没有新出包。结论：新开场是从零做（现在没有落水潭、没有水下画面、没有游泳，全工程只有 `RiverLife` 里几处水下相关的字样）；现有的河保留 MVP，不在这次范围里。
- 查到的硬数：河水面 y 4.95、河床 y 3.6（水深 1.35 米）、划船段宽约 5.5 米、`RiverCourse.StartZ` 468；草甸崖尖 y −48.8、云顶 y −85。**河面比云顶高约 90 米**，所以「真的落下去」在现在的坐标里不成立。
- 提案里等 Roma 定的（都属于「先问」）：① 云里换位算不算写明的例外（我推荐算），还是抬高草甸或下沉后面四个空间；② 图书馆内容的去处（我推荐：三种声音砍掉；第一段回忆和「敲一下，停很久」搬到船底；小狗睡在船里被敲醒；十几只橘色在花沉下去时出来）；③ 叙事的「二」换成「溪流 · 落水」（约 3 分钟），章节号、枚举、`-chapter N` 不动，`20_Library` 退出流程移到 archive；④ 总时长约 39.5 → 35.5；⑤ 第三章结尾的水下段〔J08〕保留，和开场共用一套游泳；⑥ 游泳、入水、爬上船的动作同事做不做。
- **Roma 回了（11-21）：不是推翻。溪流的景、流程、荷叶和荷花的形他满意，建模 somewhat 满意；不对的是溪流现在的渲染、颜色、光影，要照第一章的做法重做（`PAINTERLY_RECIPE.md` 第 9 节）。他落进去的那片水是一个新场景，要我设计它和它怎么接到溪流。** 原话在 `TASTE.md` 第 1 节最后一行。范围因此变成两件事：A 溪流换光（形和摆放不动）；B 新场景「落水的潭」加衔接。我给的意见：潭是溪流源头一片开阔的深水（放在原图书馆的 z 约 400–468，水面和溪流同高），船漂在潭里，上船后划过一道高草和荷叶的帘子进现有的溪流；先在潭的水下仰看那一帧上把光做对，再把同一套光搬到溪流。等他回。上面 ①②③ 他还没回。
- **Roma 再回（11-21）：落水处必须是同一条溪流（否了「另做一片潭」）；「二」换成「溪流 · 落水」同意；图书馆大概率砍掉，先专注溪流；穿云的问题他没看懂，我重新解释了，等他回。** 我定的做法在 DECISIONS_LOG 66：溪流最前面 30 到 40 米局部挖深到约 5 米、头顶荷叶留缺口、船漂在这一段。**正在跑（Opus 子 agent）：Blender 水下仰看那一帧**，新脚本 `Tools/blender/river/scene_underwater.py`（复用 `scene_layers.py` 的荷叶和摆放，不改它的默认值），输出 `Logs/previews/stream_under/`，场景 `../blender_river/stream_under.blend`。开工时机器上有别的会话的 Blender 在跑，子 agent 每次启动前先查、有就等。交回来以后主管自己看图、对着参考图调，满意了才给 Roma。叙事文件还没改（「二」的改写等这一帧定了、内容清楚了一起改，改之前留备份）。
- **（11-21 下午）水下那一帧第一版交回来了，没给 Roma 看，退回修改（第一次退回），在跑。** 中间 D 盘掉过一次、电脑关机一次，仓库没坏。脚本：`Tools/blender/river/scene_underwater.py`（LOOK 块是全部参数，`--set`、`--shots under,sink,swim`、`--prefix`、`--res`、`--blend`）加 `cycles_kit.py`（可复用的 Cycles 薄片透光材质、水面、水色、光带）；`scene_layers.py` 没改（在同一个 Blender 里用 `--shots none --id-pass --debug-albedo` 跑它，拿它的几何和固有色）。场景 `../blender_river/stream_under.blend`，图 `Logs/previews/stream_under/`。一次试渲约 2 分钟（搭溪流 85 秒）。子 agent 把深潭默认做成 8.5 米深、主机位在水下 7.6 米（5 米深时 Lulu 占画面四成，做不到「小人物」）；缺口在船的左前方约 3 米。我调了两轮定下的明暗（已让它写成默认值）：水色压到深青蓝、`OPENING` 3.6、`SKY_LIGHT` 0.2、`UNDER_LENS` 16、`UNDER_PITCH` 52、`GAP_R` 6。退回的六条：池壁像两块斜板（放宽放缓）、长茎太少、开口边缘缺小浮叶（现在读成树冠）、Lulu 和花太小太暗、鱼在广角下看不见和右下的浅色尖刺、光带是硬的直条。`sink`、`swim` 两个机位还不行，等 `under` 定了再摆。
- **（11-21 傍晚）第二版交回，结构过了（池壁、长茎、浮叶、Lulu 剪影、被打透的花、鱼），仍没给 Roma 看。** 我又调两轮定的值：`WATER_SHALLOW (0.03,0.30,0.37)`、`WATER_DEEP (0.006,0.08,0.13)`、`VISIBILITY 9`、`DEPTH_DARKEN 0.65`、`GLOW 0.5`、`GLOW_WIDTH 0.28`、`EXPOSURE -0.2`、`OPENING 2.8`、`GAP_R 7.5`、`SHAFTS 0`（试过的坑：`GLOW 0.8` 加 `GLOW_WIDTH 0.45` 整张发白）。第三轮在跑（同一个子 agent `a1703b5bc0993fdc0`），只改三处：光带换成合成里从开口放射拉丝（面片做法退回两次，弃用）；下半画面补停在不同深度的小圆叶；船底读不出是船（查模型和朝向）。这一轮回来还不行，光带和下半我自己看脚本改，不再原样派。
- **（11-21 晚）第三版回来，我再调一轮后自评 20/24，已给 Roma 看，等他回。** 图：`Docs/shots/river/compare_20261121.jpg`（左目标右现在）、`current_under.png`。脚本默认值就是这一版（水色 `(0.02,0.32,0.42)`/`(0.004,0.07,0.14)`，`BEAMS_ADD 0.75`，`UWL_DIM 0.35`）。光带改成合成里 Glare Sun Beams（`BEAMS_*`），出来是柔光雾不是分开的光束，是最弱项；水下小荷叶按主镜头视野放（`UWL_*`）；船为了读成船形转了 40 度（`BOAT_TURN`，船模型是平底）。下一步：他认可后摆 `sink`、`swim`，再把同一套光搬到水上的船后机位。
- **（11-21 夜）Roma：水下仰看一帧「看起来不错」，船先不动。** 他要求推送：全部改动（第一章草甸、Lulu v03、溪流脚本和截图）已提交 `bf0fffc` 并推到 `origin/cli/build`，`git fsck` 干净；根目录的 `blender.crash.txt` 没提交。`sink` 机位能用；`swim` 机位不行，已派子 agent 重摆（在跑）。穿云：我推荐云盖满时换位并记成明确的例外，等他回。之后：三个机位齐了 → 同一套光渲水上的船后机位，和现有的河并排给他看。
- **（11-21 夜）Roma 否了云里换位：「要从头到尾看得见她在落」**（DECISIONS_LOG 67）。下落要是真的：我提的方案是草甸整体抬高约 120 米，等他点头，要第一章那边做，TECH_PLAN §3 要改。子 agent 改做「降落入水」四张静帧（高处、近水面、触水、刚入水；`Logs/previews/stream_under/try_desc1..4.png`），`swim` 放下；四张过了再连成几秒的小视频给他看速度。
- **（11-21 夜）降落入水四张静帧已给 Roma 看**：`Docs/shots/river/compare_20261121_descent.jpg`（960 宽试渲拼的）。机位在 `scene_underwater.py` 的 `DESC` 字典（`--shots desc1,desc2,desc3,desc4`），desc1 的镜头和 desc4 的曝光我调过。已知不足：desc1 读不出离水面多高（缺落影）、desc2 天平逆光弱、手指没握、第 2、3 张 Lulu 面向镜头而 1、4 张背对。等他回：画面行不行、要不要连成小视频、草甸抬高 120 米同不同意。`swim` 机位没做完（`SWIM_*`）。
- **（11-21 夜）Roma：四张「看起来不错，按照你推荐的做」**（DECISIONS_LOG 68）：草甸抬高 120 米定了（`TECH_PLAN.md` §3 已写，游戏里要第一章那边做，给会话 B 的话已交给 Roma 转）；镜头近水面绕到侧前方。子 agent 在做约 10 秒的降落小视频（`../blender_river/descent_preview.mp4`，抽查帧 `Logs/previews/stream_under/try_anim_*.png`）并修四处（落影、天的渐变、手指、花瓣）。回来后我先自己看，再给他。
- **（11-22 凌晨）降落小视频已给 Roma 看**：`../blender_river/descent_preview.mp4`（10 秒、120 帧、12 帧/秒、960×540），帧在 `Logs/previews/stream_under/descent_frames/`。做法：`--anim a-b` 前台分段渲（每段不超过 27 帧，后台整段渲被系统因内存不足杀过两次），`--encode` 出 mp4，`--anim f85,90` 渲单帧。这一轮改的：整段隐藏糊镜头的 27 片叶和茎（`ANIM_CLEAR_*`）、脱手 0.6 秒过渡（`ANIM_LET_GO_BLEND`）、水下调色（`ANIM_UW_GAIN`）、刚入水那一秒提亮（`ANIM_UW_LIFT`，我加的）并让镜头早点上仰。已知不足：第 82 帧（穿水面那一帧）偏亮一闪；水下 Lulu 偏画面下方；高处落影不明显；手没合在一起。等他回。`swim` 机位、`stream_under.blend` 重存都没做。
- **（11-22 凌晨）Roma：视频「可以的，继续做」；已提交推送 `2c26840`。** 之后重做 `swim`（朝船游）静帧，**卡住**：机位改成以船倒推（`SWIM_AZ/BOAT_ELEV/CAM_DEPTH/LULU_*`），船底衬在亮水面上、花完整入画都做到了，`stream_under.blend` 重存了；但 Lulu 从正下方仰看是一团深色，读不出人形和「在游」。试过三种：前倾 70 度（`SWIM_LULU_LEAN`）、挪到亮水面前（`SWIM_LULU_ELEV 57`，和船叠在一起）、加补光（`SWIM_FILL 400`，几乎看不出，水的材质按距离吃掉了光）。下一步的想法：不再从正下方看，改用降落视频结尾那种机位（身后偏下、仰角约 30 度，第 110–119 帧里她读得清、船底在旁边），接受船在亮区边缘；或者先看 `cycles_kit.py` 里水色怎么衰减灯光，把补光做成不被水吃掉的。这张没给 Roma 看。这一段的改动（`scene_underwater.py` 的 `SWIM_*`、TASTE 一行、本段）没提交。
- **（11-22）`swim` 解决了，已给 Roma 看，等他回**：`Docs/shots/river/current_swim.png`（1600 宽）。机位改成接着降落视频结尾（DECISIONS_LOG 69）：她右后方偏下、仰约 30 度，曝光 0.45 加水下调色（`SWIM_EXPOSURE`、`SWIM_GRADE`）；默认值就是这一版，旧的 `SWIM_AZ/BOAT_ELEV/CAM_DEPTH/LULU_ELEV/LULU_DIST/LULU_SIDE/PITCH*/YAW_BIAS` 删了，补光 `SWIM_FILL` 默认 0。试过的坑：正后方（`SWIM_CAM_ROUND -12`）她和船叠在一起、前倾 40 度只看得到脚底。已知不足：船是平底，从这个角度像一片长叶（Roma 说过船先不动）；头被身体挡了一半；没有划水的腿部动作。`stream_under.blend` 没按新机位重存。下一步：同一套光渲水上的船后机位，和现有的河并排给他（溪流换光）。未提交：`scene_underwater.py`、DECISIONS_LOG 69、`current_swim.png`、本段。
- **（11-22）Roma：`swim`「没问题，请继续」（TASTE 已记）。水上的船后机位（溪流换光）第一版已给他看，等他回**：`Docs/shots/river/compare_20261122.jpg`（左：通过的平涂版，右：真光版，960 宽），单张 `current_boatlight.png`。做法：`scene_underwater.py` 新机位 `--shots boat`（`BOATCAM_*`、`BOAT_CREW`），新参数 `AIR`、`AIR_START`、`AIR_DIST`、`AIR_COLOUR`（水面以上按距离混入空气色，在 `cycles_kit.fog()` 里，默认 0，不影响以前的图）。**这张用的不是默认值**，整条命令的 `--set` 写在脚本 `BOAT_CREW` 上面的注释里：去掉缺口、船摆正、船上坐人、太阳改成仰角 40 方位 25（默认的 63 度是为水下开口定的，水上叶子打不透）、`AIR 0.45`。试过的坑：`AIR 0.6` 不设起始距离整张发白。我看到的不足：叶子的色相比平涂版单一（全是黄绿，没有青绿和深绿的变化）；花偏橙红，平涂版是淡粉；船发灰不够橙；锦鲤、涟漪、水面光斑在这个脚本里是隐藏的。**没定的事：水下（太阳 63 度）和水上（40 度）用的是两个太阳**，游戏里太阳只有一个，进 Unity 前要统一或说明水下是另算的。
- **（11-22）Roma 回了五条（DECISIONS_LOG 70）**：换光方向行；水上 40 度、水下 63 度两个太阳没问题；提交推送；**「砍掉小狗」**（范围已问：整部游戏还是只溪流，等回；回之前不动叙事和代码，Blender 的船上先不放狗）；入水、游泳、上船的动作同事做（游戏里留接入点，不自己做动作）。下一步：真光版补颜色（叶子的青绿和深绿变化、淡粉的花、橙色的船、锦鲤和涟漪），再渲低、侧、近三个机位，过了自评再给他。
- **（11-22）真光版第二版（补了颜色、四个机位）已给 Roma 看，等他回**：`Docs/shots/river/compare_20261122.jpg`（覆盖了上一张；上排平涂通过版，下排真光版，船后、低、侧、近），`current_boatlight.png` 也更新了。命令简化成 `--stream`（脚本里的 `STREAM` 字典，一次设好：无缺口、船摆正、船上只坐 Lulu 不放狗、太阳 40/25、空气、冷调的影子、粉花、船的固有色、锦鲤和涟漪），机位 `--shots boat,low,side,close`（后三个和 `scene_layers.py` 的一样，镜头 25 毫米）。新参数：`FLOWER_TRANS_MIX/GAIN`、`BOAT_OWN`、`STREAM_LIFE`。这一轮定的值和试过的坑写在 `STREAM` 的注释里（花亮度 1.2 是橙红、2.0 加奶色是黄灯泡，1.6 加粉色对；影子透光色从黄绿改成蓝绿、天光 1.2，叶子才有青绿和深绿）。我看到的不足：侧、近两个机位的远处是一片灰绿的平雾（空气色盖在远岸上，没有层次）；水比平涂版暗，没有水面的亮光斑；岸上的土是脏的芥末色；花是珊瑚粉，不是平涂版的淡粉。未提交：`scene_underwater.py`、`cycles_kit.py`、本段、两张图。
- **（11-22）Roma 回了（TASTE 已记，DECISIONS_LOG 71）**：建议岸和地面要有高低起伏（现在是一个平面），我采纳；花定珊瑚粉；**小狗整部游戏都砍掉**（改叙事，还没落实，涉及别的会话的章节，等他定谁做）；提交推送。下一步：岸的起伏、远处的层次、水面亮光斑、土色，再出一版。
- **（11-22）岸的起伏做了第一版，已给 Roma 看，等他回**（上一段的改动已提交推送 `9535c33`）。`scene_layers.py` 新参数 `BANK_ROLL`（米，默认 0，以前的图不变）、`BANK_ROLL_SIZE` 3.2、`BANK_ROLL_FROM` 0.5：岸上慢的土包和浅洼，水边的泥滩不动，越往里越高；茎和叶跟着地面走。`scene_underwater.py` 把它传过去，`--stream` 里设 0.6。图：`compare_20261122.jpg` 下排的低、侧、近三张换成了带起伏的（船后那张还是没起伏的）。我看到的：近机位读得出土包和背光的坡，低机位几乎看不出（岸被叶子挡住）；0.6 偏保守，没试更高的。还没修：侧、近远处的平雾、水面亮光斑。**起伏只在 Blender 里**，游戏里的河岸是另一套（`RiverCourse`、`SceneBuilder`），进 Unity 时要一起做。未提交：`scene_layers.py`、`scene_underwater.py`、本段、`compare_20261122.jpg`。
- **（11-22）Roma：起伏「更明显一点」；提交推送以后不用问，每做完一轮就提交推送（已写进 `CLAUDE.md` §7、§8.1 和记忆）。** 起伏加到 `BANK_ROLL` 1.1（`--stream` 的默认），近机位读得出一个受光的土包；并排图下排的船后、侧、近换成了 1.1 的，低机位那张还是 0.6 的。砍小狗：他回的是「由我只改叙事原件」，「我」指他自己还是我没分清，已问，回之前不动叙事。还没修：侧、近远处的平雾、水面亮光斑。
- **（11-22）Roma：「接着修」；鱼群「似乎没有群体行为」，给了一张水下鱼群的参考图（TASTE 已记）。这一轮做了三件，已给他看、已提交推送：** ① 锦鲤成群：`scene_layers.py` 新开关 `GOLDFISH_SCHOOLING`（默认关，旧图不变）加 `GOLDFISH_SCHOOL_MULT/LONG/CURVE/TURN`：一群一个颜色、一个大小，沿一条会弯的线同向，中间密两头稀，每群条数 ×2.6，群数 18→10；② 远处的空气分上下两色（`AIR_LOW`、`AIR_LOW_TOP`，低处深青绿、高处暖黄绿）；③ 受光的水更亮（`DESC_WATER_MURK`）。都在 `--stream` 里，`scene_underwater.py` 多了 `LAYERS_SET`（往 `scene_layers.py` 传别的参数）。并排图四张全换了。和 11-14 他说的「铺开，不要成团」怎么并存：群和群之间铺开、各朝各的方向，群里面是一起的。我看到的不足：近机位水面窄，那一群挤成一个结；深色小鱼（`fish_school`）没改；**水下的鱼（`uw_life` 里的，仰看那几帧）没改**；游戏里真正「一起游、一起转向」要在 Unity 里做（`RiverLife`）。
- **（11-22）Roma 否了平面的鱼：「完全都不是真正的在水中渲染出来的感觉，完全是扁平的，你可以使用tripo去生成」，附厚涂金鱼的图（存成 `Docs/art/reference/target_river_goldfish_style.png`，TASTE 已记）。成群摆法的平面锦鲤作废（`GOLDFISH_SCHOOLING` 的代码留着，默认关，`--stream` 不再用）。改成真的鱼，已给他看、已提交推送：**
  - 资产 `fish_goldfish`：设定图 3 张（`Tools/concepts/river_goldfish.json`，要加 `--model gemini-3-pro-image`，不加会报模型名错误），选了 a（红橙白）和 c（白底红斑）；Tripo **API**（余额有钱了：1610 → 1550）各 30 点出 GLB，在 `../../01_source/generated/assets/fish_goldfish/`；`render_preview.py` 现在能读 GLB。登记在 `ASSETS.md`。**只在 Blender 里用，没转 FBX、没减面、没进 Unity。**
  - `scene_underwater.py` 的 `FISH3D_*`（`--stream` 里开）：直接读 GLB，实例摆在水面以下 0.16 米上下，一群一种鱼、一个大小、沿一条弯线同向；鱼头朝向从模型形状判断再加 `FISH3D_FACE -90`（这个值是看图定的：0 是横着游，90 是倒着游）。`cycles_kit.py`：`fish` 这一类材质（七成不受光的固有色 `FISH3D_OWN`，只吃一成五的水色 `FISH3D_FOG`）。水面的哑光份额 `DESC_WATER_SCATTER` 0.45 → 0.3（0.45 时鱼是白影子）。新机位 `--shots fish`（贴近水面看船边那一群）。
  - 图：`Docs/shots/river/current_fish.png`（近看）、`current_boatlight.png`、`compare_20261122.jpg`（下排四张都是带真鱼的）。
  - 踩的坑：改 `STREAM` 那一行时把注释写在行中间，后半行的 `AIR` 和 `DESC_SKY_SUN_GLOW` 被注释掉，渲了一轮没有空气的图才发现；看 `--stream:` 那行打印能查出来。
  - 我看到的不足：鱼是僵直的（没有摆尾的弯）；低、近机位里鱼小而淡；两群交叉时方向相反有点乱；**水下仰看那几帧里的鱼还是原来的深色剪影，没换**；游戏里要会游的真鱼（减面、FBX、Prefab、群游）没做。
  - 花费（会话 D 累计）：出图约 0.4 美元（估），Tripo 60 点。都在报过的数里（≤ 4 美元、≤ 120 点）。
- **（11-22）Roma：鱼「好多了；我觉得这个阶段可以进unity了，开始吧」。溪流进 Unity 开始。** 我定的分段（一次只做一段，每段过了自评再给他）：**U1 换光**（叶、茎、花、浮叶、船、水、空气，形和摆放不动；做一个不用重新出包就能调的覆盖文件）→ **U2 岸的起伏** → **U3 真的鱼**（减面、FBX、Prefab、群游）→ **U4 落水段**（河道挖深、水下、游泳、演出、接第一章；依赖同事的动作和会话 B 的草甸抬高）。目标图：`Docs/shots/river/compare_20261122.jpg` 下排、`current_boatlight.png`、`current_fish.png`；Blender 的参数是 `scene_underwater.py` 的 `STREAM` 字典和 `cycles_kit.py`。**U1 已派给 Opus 子 agent（在跑，用 Unity）**：这期间主会话不起 Blender、不出包。它交回后我自己看截图、调参数。
- **（11-22）U1 换光做完，已给 Roma 看、已提交推送，等他回。** 图：`Docs/shots/river/compare_20261122_game.jpg`（左上 Blender 目标，其余三张游戏）、`current_game_rowing.png`。
  - 子 agent 搭的（做法、86 个参数的表都在 `Docs/RIVER_PORT_PLAN.md` 第 11 节）：`RiverLight.cs`（读覆盖文件、每帧设全局量、把 `00_Boot` 的同一个太阳在第三章期间转到仰角 40 方位 25、自己的后处理 Volume）、`LuluRiverLight.hlsl`（薄片光照）、`LuluLeaf/Flat/Water/RiverGround` 加真光分支。§4 没碰。旧的平涂一个开关切回（`"realLight": 0` 或 `-river-light flat`）。
  - **怎么调（不用出包）**：改 `Tools/river/river_tune.json`，然后 `Builds/Lulu/Lulu.exe -autopilot "<绝对路径>/Logs/run_<日期>_river<N>" -autopilot-speed 4 -autopilot-novsync -chapter 3 -autopilot-stop river -river-tune "<绝对路径>/Tools/river/river_tune.json"`，约两分钟，13 张截图。游戏开着时改文件一秒后生效。
  - 我调的（`river_tune.json` 里现在的值）：`sky.cover` 0.3→0.55、`shadow.strength` 1→0.88、`leaf.pass` 0.15→0.25、`leaf.own` 0→0.10（影子里的叶子原来黑成一团）；花 `flower.mix` 0.5→0.85、`gain` 1.6→1.0、`tint` (1,0.50,0.48)（游戏里花的固有色是淡奶色，照 Blender 的数会爆成白色）；水 `water.matte` 0.3→0.45、`murk` (0.36,0.74,0.72)；曝光 0.15→0.05。
  - 检查：编译干净、测试 18/18、出包 0 错误、`run_20261122_river5` 走到第四章干净。帧率（子 agent 量的，河段平均）：改前 169，真光 150。
  - 我看到的不足：近处的大花上明暗是硬的色块（一瓣亮一瓣暗，有条纹）；码头高草逆光很亮、地面偏淡黄；前景浮叶整片在影子里偏暗；水面的颗粒在真光下有点脏。**船上还有小狗**（砍小狗没落实）。倒影里的叶子没有影子，没专门查。
  - 未提交的遗留：`Assets/Lulu/Animation/Lulu.controller` 被 Unity 重新生成过（366 行，不是这一趟的改动），我没提交它，等确认是不是别的会话的事。
  - `Logs\` 5.5 GB，超了 5 GB 的线；`clean_logs.py` 清了 79 MB，其余是它保留的 60 个自动通关文件夹（多数是别的会话的），要 Roma 定清不清。
  - 下一步：他认可后做 U2 岸的起伏。
- **（11-22）Roma 否了游戏里真光的第一版：「整体的光影感觉跟blender你给我看的对不上」**（TASTE 已记，含我并排看到的六处差别）。结构保留，改的是光影的质地。**已退回同一个子 agent（第一次退回，在跑，用 Unity）**，六条：影子变软、一片叶子是一个渐变不是几块面、叶顶下柔的有深浅的暗加反弹光、水改成静的深青绿并关掉颗粒、确认空气没有漏掉的材质、花瓣的硬色块。它交回后我自己并排看、调，像了才给 Roma。这期间主会话不起 Blender、不出包、不跑游戏。
- **（11-22）退回的那一趟交回，我再调一轮后已给 Roma 看、已提交推送，等他回。** 图：`Docs/shots/river/compare_20261122_game.jpg`（左上 Blender 目标，其余三张游戏，`run_20261122_river14`）。
  - 子 agent 改的（`RIVER_PORT_PLAN.md` 11.6）：影子自己做多次采样的软阴影（`shadow.soft*`、`shadow.taps`，半影按上方叶面的高度变宽，URP 资产没动）；新的 `LRThinSoft`（不再把法线翻向眼睛，两面的光各算一次柔混合，`*.wrap`、`*.flatten`、`*.face_soft`）——叶子被切成硬面的原因查到是「法线翻向眼睛」逐三角形跳变，不是网格；叶顶下的遮挡连续加深（`sky.cover_depth`）加两项反弹光（`bounce.*`）；水的颗粒、倒影、深色（`water.grain/refl/deep*`）；花的键色软混合（`flower.key_soft`）。检查：编译、测试 18/18、出包都干净，平涂没坏。帧率河段平均 138（改前 169，第一趟真光 150）。
  - 我调的：质地对了以后整体还是太亮太平均，把我上一轮调亮的调回去并再压深：`sky.light` 1.2→0.95、`sky.cover` 0.55→0.28、`shadow.strength` 1、`leaf.pass` 0.15、`leaf.own` 0.04、`leaf.wrap` 0.35、`bounce.leaf_k` 0.10、空气 `amount` 0.5 `start` 9 颜色略深、水 `matte` 0.3 `deep_k` 0.85 `shadow_k` 1、曝光 −0.12。**教训（已记 TASTE）：硬影子时为了不黑把影子调浅，是在错的质地上调数值。**
  - 我看到的不足：有一帧（`09_c3_t0165`）挡船的近叶在淡出时边缘是一块块蚀掉的洞，在深色下很显眼（平涂版就有的「近叶避让」，真光下更明显）；水面左侧有几道浅色横带（旧颗粒带的残留）；花瓣尖深一档；船、Lulu、柏树走的是 `Lulu/Toon`，影子仍是硬的、远处柏树不吃新空气；船上还有小狗。
- **（11-22）Roma 认可了游戏里光影的第二版（「对的，按照你的建议继续」）。第三趟做完：光的三处收尾 + 岸的起伏（U2）进了游戏。** 图同上（`run_20261122_river20`）。细节 `RIVER_PORT_PLAN.md` 11.7。
  - 子 agent 改的：① 真光里近叶不再按噪声蚀洞，改成顶点着色器里整片平滑缩掉（`near.*`，`near.smooth 0` 回到旧的）；② 水面浅色横带是旧平涂水的 `_Streaks`，真光里默认关（`water.streaks`）；③ `Lulu/Toon` 加全局量 `_LuluToonRiver`，只在第三章真光时由 RiverLight 设（`toon.soft`、`toon.air`），权重 0 时走原来的代码，别的章节不变；④ 岸的起伏：`RiverCourse.GroundHeight` = 平地 + 起伏，地面在 `Lulu/RiverGround` 顶点里抬，运行时摆的植物自动跟，场景里的香蒲、石头、柏树由 `RiverLife.RollProps` 载入时抬（`roll.*`，**进这一章时读一次，改了要重进**）。场景没有重建。帧率河段平均 138。
  - 我调的：`roll.height` 1.1→1.5、`roll.size` 3.2→4.0（1.1 在画面里看不出；2.0 时有一帧镜头被抬高的近叶整个挡住）；`near.centre` [1.6,3.4]→[2.4,4.8]（挡船的叶子退得更早）；`water.strokes` 1→0。
  - 还剩的不足：船周围水面上还有几道白色短线（不是 `water.strokes`，没查是什么）；上船前在岸上走的那两帧（`01_ch3`、`02_c3_t0005`）看上去仍偏亮偏平，没细看；近叶「挡住的那一刻」没有专门拍到；起伏后植物有没有悬空或埋土没有逐个查；Toon 权重 0 只在溪流的平涂跑里比过，别的章节没单独跑；花瓣尖深一档；船上还有小狗。
  - 下一步：U3 真的鱼（减面、FBX、Prefab、群游），再 U4 落水段。
- **（11-22）Roma：「岸我觉得起伏要更大一点」「做真的鱼进游戏」。第四趟（U3）做完：立体金鱼进了游戏，岸加到 3 米。** 图同上（左上换成 Blender 的鱼，`run_20261122_river25`）。细节 `RIVER_PORT_PLAN.md` 11.8。
  - 岸：`roll.height` 3.0、`roll.size` 6.0、`roll.from` 1.0。开阔段两岸读得出是坡，荷叶下的岸仍大多被叶子盖住。
  - 鱼（子 agent）：`Tools/blender/river/prep_goldfish.py` 减面到每条 2400 三角形 → `river_goldfish_a/c_v1.fbx` + Prefab；`LuluRiverFish.shader`（受真光、0.7 固有色、按深度和距离融进水色、顶点摆尾）；鱼不透明、画在水之前，水按水下深度把浅处的东西透出来（`water.see*`，船体水下那截、浅岸的泥也会透一点）；90 群共约 1400 条，实例化，沿用避船。`fish.real 0` 回平面鱼。帧率河段平均 146（子 agent 量的）。Toon 软影改成 16 点固定点阵（上一趟的随机转在 Lulu 身上出白点）。
  - 我调的：鱼游浅一点（深度 0.04–0.28）、少被水吃（`fish.water_k` 0.6、`water.see_depth` 0.45）、船的尾迹短线减到 0.4（`water.wake`，上一轮没查出来的白短线就是它）。
  - 还剩的不足：特写里折射把鱼扭成锯齿状，太强；鱼是不是头朝前游、绕船避让、跳鱼，静帧证明不了；上船前岸上两帧偏亮是因为那里在荷叶区之外、头顶没有叶子（不是没吃真光）；花瓣尖；船上还有小狗；水下仰看的几帧仍是 Blender 的旧剪影鱼。
  - 下一步：U4 落水段（依赖同事的入水/游泳/上船动作和会话 B 的草甸高度），先做不依赖它们的部分：河道挖深、水下的光和水色。
- **（11-22）Roma：「鱼似乎永远在差不多的水里面的高度？应该有一些看起来在更深一点点的海域；新增一点相同画风，不同种类的，颜色的鱼群（比如黄色的锦鲤）」。第五趟做完：鱼分浅、中、深三层，加了黄锦鲤和花锦鲤。** 图同上（`run_20261122_river33`）。细节 `RIVER_PORT_PLAN.md` 11.9。
  - 子 agent：每群一个深度层（浅 0.05–0.3、中 0.4–0.8、深 0.9–1.6 m；金鱼多在浅层，锦鲤多在中深层）；深处的鱼压暗、融进水色、加模糊；鱼写模板位，水分两个 pass，鱼的透视走自己的曲线（`fish.see*`），浅岸不跟着透；折射减弱（`water.see_refract*`）；两条锦鲤各 2400 面进了 Unity；每个声源旁固定放两群（`fish.hero`）。鱼不投影（帧率不够）。现在河心深约 2–2.6 m，靠岸 0.35–0.5 m，深层的鱼只能在河心一条窄带里。
  - 我调的：`fish.see_depth` 1.2→1.8、`fish.deep_dark` 0.55→0.65、`koi.deep_k` 0.5→0.35（深处的鱼和锦鲤的颜色更看得见）；`fish.schools` 90→80（子 agent 量的帧率 128，贴着 125 的线；减群后的帧率我没量）。
  - 花费：设定图 3 张约 0.4 美元（估），Tripo 60 点。会话 D 累计约 0.8 美元、120 点，到了报过的 Tripo 上限；再要生成得重新报。
  - 还剩的不足：花锦鲤在这一轮截图里没有清楚拍到；划船机位下最深的鱼只是暗影认不出种类；游动方向、绕船、跳鱼只看过静帧；平涂模式那一趟（river32）没拍到鱼。
- **（11-22）Roma：「鱼群大部分都是成群的，也有一些需要散落一点点的」。第六趟做完：加了散鱼。** 图同上（`run_20261122_river37`）。细节 `RIVER_PORT_PLAN.md` 11.10。
  - 子 agent：120 条散鱼，1–3 条一组，各有自己的路线、速度、方向（约一半逆着游）、深度，会停一停（`fish.stray*`）；每群约一成落在队形外（`fish.loose*`）。都在载入时读。帧率河段平均 140（80 群时，子 agent 量的）。
  - 我调的：`fish.schools` 80→95（帧率有余量，群少时有几帧里几乎只见散鱼；95 群时的帧率我没量）。
  - 没验证：散鱼停顿、逆游、群边落后的动态只看过静帧。
- **（11-22）Roma：「1. 河道挖深 2. 改 3. 同事发来的更新（拉花滑翔包）」。第七趟做完。** 细节 `RIVER_PORT_PLAN.md` 11.11、11.12；自动通关 `run_20261122_river42`（53 帧，干净）。
  - 河道（子 agent，重建了 `30_River`）：全程碗形，河心约 3.5 m（离岸 1 m 约 1.05 m、2 m 约 2.4 m）；落水段 z 478–516 挖到 5 m（两头各 8 m 的坡），落点 `RiverCourse.DropPoint`（z 496，x 约 2.5），头顶缺口半径约 7.5 m（`drop.gap*`）；深水颜色 `water.abyss*`。码头 z 468–474、船起始 (0,5,476)、航线、交互没动。
  - 我调的：`fish.depth_deep` [1.1, 2.4]、`fish.depth_mid` [0.4, 0.9]、`water.abyss_k` 0.75、`water.abyss_depth` 2.2、`fish.schools` 85（子 agent 有一次量到 126 帧，贴线）。
  - 滑翔包（同事 Eva，`01_source/Flower glide HANDOFF.md`）：**只接了共用部分**：`Assets/Art/Glide/`、`LuluGlideImport.cs`（`ArtPipeline` 里自动调）、`Lulu.controller` 多了 Glide_Jump / Glide_Loop / Glide_Land、`ArtSlots.luluGlide`、`GlideFlower.cs`、`GlidePath.cs`。没有任何代码调用它们。**第一章结尾（HANDOFF 第 7 节，改 `Chapter1Wasteland.Leap()`、`unity.ch1.parasolBefore`）没做，等 Roma 定谁做。** Lulu 播 Glide_Loop、花在右手上的样子没验证（没有现成办法播指定状态）。包里没有入水、游泳、上船的动作。
  - 叙事（DECISIONS_LOG 75）：我把「改」读成「你来改」，第二章换成「溪流 · 落水」，备份 `00_admin/Lulu_Final_Narrative_before_2026-11-22.md`，已同步 `Docs/source/`。别的章节里的小狗和图书馆没改，清单在叙事附录 C。
  - 看到的不足：落水段岸边露出几块平的黄土色坡面（起伏 3 m 落在码头附近）；近处的粗茎贴图是一格格的；落水段的水只比别处深一档。
  - 下一步（新会话）：U4 的演出：出云 → Glide_Loop 飘落 → Glide_Land 在水面接下沉 → 水下的光和水色 → 花沉 → 橘色萤火虫引到船底 → 回忆 → 上船。水下游泳和上船等同事的动作。
- **（11-22）Roma：拔花后起跳那一段同事做，所有动作类的都不用我们操心；落水段继续由会话 D 做。** 所以不碰第一章结尾，不等动画：姿势用现成状态占位，留好接入点。**U4 第一段已派给同一个子 agent（在跑，用 Unity）**：水下的画面（`under.*`）+ 落水到上船的灰盒流程（测试开关 `-river-fall`；橘色萤火虫和船底回忆只留钩子；溪流里隐藏小狗）。目标：`Docs/shots/river/` 里水下的几张和 `scene_underwater.py` 的 LOOK 默认值。它交回后主管并排看、调。
- **（11-22）U4 第一段交回（退回过一次），我调了一轮，已提交。** 图：`Docs/shots/river/compare_20261122_under.jpg`（左上 Blender 水下目标，其余游戏，`run_20261122_river56`，命令加 `-river-fall`）。细节 `RIVER_PORT_PLAN.md` 11.13。
  - 水下（`under.*`，不用后处理）：按视线方向变的水色（上亮、平视深青绿、往下深蓝）、深度压暗、河床浓雾、物体只留一部分自身光再被水吃、`Lulu/Toon` 的水下分支（逆光剪影加轮廓光）、从下面看的水面。落水段放宽成约 13.5 m 的池（`RiverCourse.DropWideHalf`，重建过 `30_River`），池里 70 根立到底的茎（`under.pool_stems`）。
  - 流程（`Chapter3River.Fall.cs`，开关 `-river-fall`，不带时开场不变）：fall → enter → sink → flower → swim → under_boat → board，自动通关能走完。钩子：`Chapter3River.FlowerBelow`、`UnderBoat`（橘色萤火虫和船底回忆还没做）。动画接入点：`Glide_Loop`（有）、`Water_Enter`、`Water_Hang`、`Water_Swim`、`Boat_Climb`（都等同事，现在占位）。溪流里小狗的渲染关掉（`river.dog`）。
  - 我调的：光束和缺口的亮雾压低（`under.shaft_k` 0.3、`glow_k` 0.15、`gap_glow_k` 0.12、`opening_k` 0.9），水面少糊一点（`surface_blur` 2、`surface_gain` 1.25）。
  - **没解决的**：① 不带开关的溪流帧率 137 → 约 107，池里的茎占约 8，其余约 22 没查清；② 水面的涟漪圈和船的尾迹在水下也画出来，悬在水里；③ 没有 Blender 那种从缺口斜下来的光柱（我把乳白的亮斑压掉了，光柱还没有）；④ 从下面看缺口是一片乳白，叶子透亮的黄绿读不出，浮叶是灰影；⑤ 沉下去的花是一片平的珊瑚色；⑥ 穿过水面那一帧没逐帧查，真人游泳没试。水下帧率子 agent 量的 119。
  - 下一步：修 ①②③④，再做橘色萤火虫和船底的回忆。
- **（11-22）U4 第二段（第九趟，B 的画面退回过一次）已提交：光柱、从下面透亮的叶、橘色萤火虫、船底的回忆。** 图：`Docs/shots/river/compare_20261122_under.jpg`、`current_game_memory.png`（`run_20261122_river69`，`-river-fall`）。细节 `RIVER_PORT_PLAN.md` 11.14、11.15。
  - 做了：光柱面片（`under.ray_*`，旧的逐像素光束 `under.shaft_k` 关成 0）；涟漪和尾迹在水下只作水面上的淡纹；叶和浮叶从下面看透光；14 只橘色萤火虫（FireflySwarm 现成的实体，水下加大加光晕 `fire.size/halo`）从花里出来、绕一圈、聚到船底；船底只有一小片琥珀色的暖斑、看得出船板（`fire.glow_*`、`plank_w`、`seam_dark`，点光去掉了）；`Chapter3River.Memory.cs` 照搬图书馆回忆的节奏和输入，投在船底（图书馆代码没动、没抽共用）；自动通关按分段记帧率。第五章不读「回忆已发生」的标记。
  - 帧率（子 agent 量的）：不带开关约 138–142；带开关 122–150（波动没复查）；水下约 145。上一趟的 107 没复现。
  - **还不行的**：① 回忆里她的手只读成几个亮点，读不出「她握着他的手指」；② 沉下去的花仍偏平的饱和红，花心亮不明显；③ 萤火虫从花里出来、绕一圈那一段太小跟不上；④ 光柱只是一两道隐约的斜光；⑤ 水下有一根斜的白色细针，排除了涟漪、鱼、茎、粒子，没找到来源；⑥ 真人游泳和按住左键过回忆没试；⑦ `Lulu.controller` 每次出包后都显示被改，没查，这两趟没提交它。
  - 下一步：①②③⑤；然后落水段和第一章结尾的衔接（云里换位，等同事的起跳和会话 B）。
- **（11-22）Roma 发来同事的走 / 跑 / 待机包（`01_source/Locomotion HANDOFF.md`）。已换进全片共用的 Lulu 并提交。** 细节 `Docs/art/LOCOMOTION.md`；截图 `Logs/previews/loco/loco_sheet.jpg`。
  - 做了：原 FBX 的动画 Unity 读不出，经 `Tools/blender/reexport_fbx.py` 重导出到 `Assets/Art/Locomotion/`（逐帧比过无损）；导入器和滑翔包共用（`LuluGlideImport`）；`ArtPipeline.Controller()` 里 Walk / Run / Stand 换成 `Lulu_Walk` / `Lulu_Run` / `Lulu_Idle`（状态名不变，找不到新 FBX 时退回旧的）；Sit 仍是代码姿势。移动速度、速度缩放、手部 IK、脚部钉地本来就符合说明，没改。
  - **改了全片共用的角色代码（别的会话注意）**：`LuluController.Awake` 的 `cc.center.y` 加了 skinWidth（站着靴底离地 3.3 cm → 0.2–0.4 cm）；`CharacterModel.SetLift` 走跑时再下沉 1.6–2.1 cm（`ArtSlots.luluWalkDrop/luluRunDrop`）。
  - `Lulu.controller` 每次出包显示被改的原因：每次刷新都删掉重建、fileID 随机。现在结构不变就保留原文件，已稳定，这次的要提交（GUID 换了一次）。
  - 同事清单：走路贴地 ✓；站着靴底贴地 ✓；手腕手指不扭 基本 ✓；跑步落地打不打滑 4 帧看不出；**站立时手臂外张、肘微弯，不是自然下垂**（重定向误差：同事用的是 v3 绑定，游戏里是 v2 的模型，关键骨骼最大偏差约 13 cm；换成同事包里的 v3 模型误差基本消失，要 Roma 定）；走跑站的切换没专门拍。
  - **第一章 `-chapter 1` 的自动通关现在一进场就穿过地面掉下去**（`run_20261122_alpine_loco1`）；把这次的改动撤掉跑也一样（`run_20261122_alpine_base`），所以和这一趟无关，是第一章当前场景或进场点的问题，归会话 B，我没动。
  - 溪流：不带开关和带 `-river-fall` 的通关都干净；不带开关那次帧率 98（上一趟 138），没查，帧率在这台机器上波动很大。
- 2026-11-22 给同事的交接：`Docs/art/HANDOFF_ANIMATION_WATER.md`（落水段要的四段动画 `Water_Enter / Water_Hang / Water_Swim / Boat_Climb`，前两个包接进去后的情况，v2 / v3 模型的问题）。第一章结尾和溪流还没有接上：`Chapter1Wasteland.Leap` 仍是旧的走两步加脚本下降，落水段只在 `-river-fall` 下跑，`OnEnteredClouds` 溪流这边没有订阅。
- 2026-11-22 **第一章结尾接上溪流了**（Roma 让做的；`Docs/RIVER_PORT_PLAN.md` §11.16，DECISIONS_LOG 76）：拔花 → `Glide_Jump` → `Glide_Loop` → 云盖满 → 溪流落水段上空 10 米出云 → `Fall()` → 上船 → 河。正式顺序 草甸 → 溪流，图书馆不再加载（代码留着，`-ch1-to-library`、`-chapter 2`）。测试入口 `-chapter 1 -ch1-end`（从拔花那一拍开始）。第一章进场掉穿地面已修（`AlpineDirector.Start()` 的 else）。检查：编译、测试 18/18、出包、`run_20261122_join2`（第一章从头到河）、`join_full1`（五章 22.86 分钟，route complete）、`join3`（出云 10 米）。没验证：真人操作；码头往回看图书馆那一侧是空的没看过；入水后手里的花在荷叶影子里发黑。水里四个动作仍是占位，等同事（`Docs/art/HANDOFF_ANIMATION_WATER.md`）。
- 2026-11-23 **入水后镜头自己转成仰视**（Roma：「到水中的时候摄像头自动进入参考图那样的视角」，TASTE 11-22 末行）：`Chapter3River.Fall()` 在 S02 起一个镜头覆盖，机位在她悬停处下方靠近水底，仰看水面的亮口，保持到开始游泳再混回游泳镜头。参数 `fall.up_*`（`river_tune.json`；`up_k 0` 关掉）。镜头的混入按真实时间算，4 倍速自动通关时截图会显得没转过去，调机位时临时把 `fall.up_in` 设 0.5。看的是 `run_20261123_river77`，图在 `Docs/shots/river/current_game_under.png`。没解决：这个机位里看不到船底（参考图里有）；Lulu 和鱼的轮廓有一圈重影；画面中间有一片暗的椭圆（浮叶的底面）。真实速度下没跑过。
- 2026-11-23 仰视机位被否（「视角不太像，之前你实现过」）后改成照 Blender 的 under 机位摆：`fall.up_pitch 52 / up_yaw -8 / up_back 3 / up_side 0.8 / up_fov 65`，镜头贴水底；等着的船挪近并斜过来（`fall.boat_ahead 2 / boat_side 2.2 / boat_turn 40`），船底进了画面右侧；落点 5 米内水面上的浮叶和矮叶拿掉（`drop.gap_pad_r 5`，载入时生效）。并排图 `Docs/shots/river/compare_20261123_under.jpg`（`run_20261123_river81`，河段也照常走完）。**没解决**：亮口正中还有一片透光的大荷叶，不是浮叶，也不在顶上缺口的清除范围里（把缺口调圆也没去掉），没查出它是哪一类叶子；水比 Blender 浅（5 米对 8.5 米），所以镜头离她近；`current_game_under.png` 当时被看图程序占着没能覆盖，还是上一版。
- 2026-11-23 Roma 认可了仰视机位（「对的，按照你推荐的来」）。做了：落水段池底 `RiverCourse.DropDeep` 5 → 8.5 米并重建 `30_River`（`RIVER_PORT_PLAN` §11.18）；亮口正中那片大荷叶查出是挡塔用的「盖子」高叶（MTall，离水面 9 米，正好压在缺口边上），新参数 `drop.gap_tall_r 7` 拿掉了 2 片；镜头跟着新水深往下放（`fall.up_down 4.4 / up_back 3.2`，约在水下 6.9 米），亮口提亮（`under.opening_k 0.9 → 1.3`，`surface_gain 1.25 → 1.5`）。看的是 `run_20261123_river84`；并排图 `Docs/shots/river/compare_20261123_under.jpg`（Roma 的参考图、Blender 那一帧、游戏两帧）。子 agent 跑过的检查：编译、测试 18/18、出包、`river82`（落水）、`river83`（码头）、`join3`（第一章结尾下来）。没验证：真人操作；镜头放低和提亮之后只跑了落水入口；提亮对船底回忆那一段的影响没看。
- 2026-11-23 亮口的最亮处和光束（Roma：「开始做那个最亮处和斜下来的光束」），只调了 `river_tune.json`，没改代码：`under.gap_glow_k 0.12 → 0.4`、`gap_glow_w 1.6 → 0.9`（亮心收窄加强）、`under.glow_k 0.15 → 0.22`；光束 `ray_count 8 / ray_k 0.42 / ray_width 0.28 / ray_spread 1.8 / ray_fan 14 / ray_len 11`。试过的：亮心 0.5 时水面上的花被冲成白的；光束 12 根、宽 0.5、扇 18° 时下半张糊成一片雾，深处不暗了。看的是 `run_20261123_river87`，图在 `compare_20261123_under.jpg` 和 `current_game_under.png`。船底回忆那一帧看过，没被冲淡。还差：花在水面上时偏粉白；能看清的光束只有两三束，都在右下；Lulu 和鱼外面的重影。
- 2026-11-23 **水面从水下看有涟漪了**（Roma：「那个水是有涟漪的，你现在还没有做出来」，TASTE 11-23）。子 agent 搭了 `under.rip_*`（画出来的月牙波纹）和细光束（`ray_ring / ray_vary_* / ray_stripes`，上限 48 束；`RIVER_PORT_PLAN` §11.19）；它交的那版波纹散在叶子上像碎屑，我在 `LuluWaterPass.hlsl` 里改成**用波纹去推亮口和暗水的交界线（窗口的边）并切硬**，月牙也聚到那条边上，再调 `rip_scale 3.6 / stretch 3.4 / dir 0 / turn 24 / thr 0.6 / edge 0.8 / in 0.05 / out 0.05`，光束 `count 28 / k 0.2 / width 0.14`。看的是 `run_20261123_river93` 和 `join4`。水下约 124 帧（原来 140）。没验证：波纹动起来快不快、闪不闪，只看了静帧。
- 2026-11-23 **重要：直接运行 Lulu.exe 以前用不到 `river_tune.json`**，只有带 `-river-tune` 才读，不带时用的是 `RiverLight.cs` 里的代码默认值，两边并不同步（子 agent 提醒光束默认值不一样才发现）。也就是说之前所有「调好的溪流」只在我的调参命令里成立。修法：`Assets/Lulu/Editor/RiverTuneBake.cs` 每次出包前把 `Tools/river/river_tune.json` 复制到 `Assets/Lulu/Resources/River/river_tune.json`，`RiverLight` 没有 `-river-tune` 时读这份。`run_20261123_join4`（`-chapter 1 -ch1-end`，不带开关）日志里有 `read 334 values from the baked tune`，画面和调参时一致。**以后改了 tune 文件要出包才进游戏。**
- 2026-11-23 Roma：「为什么水面上的荷叶都没有了？」是我删的：`drop.gap_pad_r 5` 把落点 5 米内的浮叶和矮叶清光了（14 片），水上成了秃水加几根光茎。改回 `1.6`（只空她正上方一小圈）。水上 `Docs/shots/river/current_game_enter.png`、水下 `current_game_under.png` 两帧都看过（`run_20261123_river94`）：浮叶回来了，水下的亮口没有被填满。**结论：当初挡住亮口的只是那两片挡塔的高叶（`drop.gap_tall_r`），浮叶根本不用删。** 教训记在 TASTE：改一个机位要把另一个机位也看一遍。包已重出（参数打进去了）。
- 2026-11-23 **从水下看得见浮叶了**（Roma 说「开始」；§11.20，这一节的说明写在代码注释里，`RIVER_PORT_PLAN` 还没补）。原因：浮叶在水面下 5 毫米，从水下看是直接画的，8 米外被水下的雾冲成和亮口差不多的浅色，融掉了。改法：`LuluLeaf.shader` 水下分支里，贴着水面的叶子（浮叶和矮叶）改成深橄榄绿的暗圆片并且不被雾冲掉（`under.pad_through 0.6`；先试过带它自己的赭色，出来是芥末黄，改成固定的橄榄绿）；亮口的光晕在叶子上只加三成半（`LuluWaterPass.hlsl`）；落点周围加一圈 16 片带茎的小浮叶（`under.ring_pads*`，`RiverLife.PoolStems`，船往下游走的那条道不放）；水波对透过水面看到的东西的扭曲调小（`rip_warp 0.008 → 0.0025`），圆叶的轮廓才认得出。看的是 `run_20261123_river99`：水下 114 帧（加涟漪前 140）。**调参的坑**：tune 文件现在会打进包，测试时临时改的值（`fall.up_in 0.5`）不改回去再出包就会进游戏；以后测试用 `Logs/` 下的临时 tune 文件。没验证：新加的小浮叶从水上看和船、鱼有没有穿插；动起来的样子。
- 2026-11-23 Roma 认可浮叶（「没问题，继续做」）。这一轮：**重影去掉了**（`LuluWaterPass.hlsl`：偏移的取样点落在水面前面的东西上就改取正对的位置）；**涟漪调小调密**（`rip_scale 5.5 / rip_thr 0.57`）；`RIVER_PORT_PLAN` 补了 §11.20、11.21；测试用的调参文件改由 `Tools/river/make_test_tune.py` 生成（`Logs/tune_test.json`），主文件不再临时改。**检查（都是我自己跑的）**：测试 18/18、出包 0 错误；不带 `-river-tune`：`run_20261123_join5`（第一章结尾下来，水下 123 帧，河段走完）、`run_20261123_river101`（码头开始，河段走完）；`river100`（直接落水，出最终包之前跑的，代码相同）。已知：码头入口船会压过上游一两片新加的小浮叶；从云里下来的仰视画面前景有几根很粗的暗茎和一根尖刺（`current_game_under.png`）。
- 2026-11-23 PR #6（`cli/build` → `main`）由 Roma 合并（`e51f514`）；`cli/build` 继续用。合并命令在这边的权限里是禁的，以后也是他来点。另有一个新对话在做河的结尾到下一个场景的衔接：它不该动落水段的文件（清单在这次对话里给过 Roma）。
- 2026-11-23 **正式路线里前景的粗茎和尖刺没了**（§11.22，写在 `Chapter3River.Fall.cs` 的注释里）。原因：从云里交过来的下降速度比 `fall.descent` 快，她落在预定落点的前面，仰视镜头是按她入水的位置摆的，就坐进了一丛茎里。改法：下落时水平速度按「离水面还剩多少时间」算，不管交来的速度是多少都落在 `RiverCourse.DropPoint`。`run_20261123_join6`（`-chapter 1 -ch1-end`）：水下画面和测试入口一致，河段走完，无报错。图 `Docs/shots/river/current_game_under.png`、`compare_20261123_under.jpg`（下面两格都是正式路线）。这一轮只跑了这一条路线和出包，没重跑测试。
- 2026-11-23 Roma 问「你怎么不开 subagent 执行了」：前几轮我把写着色器和脚本也自己做了，不合分工，改回来（写代码派出去，我看图调参）。**第十四趟（子 agent，`RIVER_PORT_PLAN` §11.23）**：沉下去的花用自己的珊瑚红、只按水光的亮度照、雾和亮度上限单独放宽（`fall.petal_*`）；花心越沉越亮并照到最近的花瓣（`fall.heart_*`）；萤火虫一只接一只从花心出来、绕 1.3 圈上升、再连成一串去船底，自动通关等它们开始离开才游（`fire.emerge_* / orbit_* / chain_gap / size_under / halo_under`，新截图节拍 `fall_fireflies_out / _round`）；光束左侧弱是因为镜头不在亮口正中、左边那半圈离得远，加了按距离补偿（`under.ray_dist_comp`）。我调的：`fire.size_under 5 → 6.5`、`halo_under 4 → 5`、`orbit_r 1.5 → 1.2`。检查：测试 18/18（子 agent）、出包 0 错误、`run_20261123_join11`（正式路线，不带开关，读到 366 个值，水下 121 帧，河段走完）。图：`current_game_under.png`（花）、`current_game_fireflies.png`。还差：花是一片比较平的橘色；花心的亮只在近处读得出。
- 2026-11-23 Roma 圈出水下画面左下、右下有茎悬空断掉（TASTE 最后一行）。**已修（第十五趟，子 agent，`RIVER_PORT_PLAN` §11.24）**：原因是落水池里自己生成的茎，脚的高度是在浮叶正下方量的池底，脚的位置又随机偏了 0.3–0.6 米，池壁陡，偏出去就悬空 0.4 米（我猜的 `Ground()` 夹限不是原因）。改法（都在 `RiverLife.cs`，没删茎、没重建场景）：在偏移后的位置重新量池底，脚扎进底下 0.2 米；深水里的每丛香蒲从池底补 3 根茎接到它脚下（`under.cattail_roots`）；离仰视镜头太近的池茎把脚挪开（`under.stem_cam_clear`，子 agent 给 1.6，左上角还剩一根很粗的暗茎，我调到 3.2，挪开 8 根）；诊断 `RiverLife.LogHanging` 留着，只在自动通关时跑。检查：测试 18/18（子 agent）、出包 0 错误；`run_20261123_join20`（测试 tune）仰视机位悬空的茎 0 根；`join21`（不带开关）干净、水下 120 帧。改前改后图 `Docs/shots/river/compare_20261123_stems.jpg`。没验证：`join21` 的诊断是在镜头转到一半时截的，报了 1 根悬空（机位不同）；镜头转过去那两秒里有没有茎从镜头前扫过，真人速度下没看；游泳镜头和船底回忆没逐帧查；码头入口水面上只看了日志没看图。子 agent 报过帧率偶尔掉到 77–102，重跑又正常，没查清。
- 2026-11-23 **Lulu 身前的细茎和画面右边的暗池壁**（§11.25，Roma 点名要处理）。细茎：是池里一根带浮叶的茎，直线上离视线 1.6 m，但着色器让长茎弯开约 1 m，正好弯进她的剪影；`RiverLife.ClearLuluSight()` 把落在「仰视镜头看她整段下沉路径」那束视线里的池茎的脚挪开（算上弯曲），不删茎，`under.stem_lulu_clear` 1.0。暗池壁：是落水池右壁（`river_valley`，离镜头约 6 m），水下雾在这个距离已是 96 % 水色，所以是一整块平色，边是池壁的轮廓；子 agent 加的 `under.ground_*` 提亮参数试了都更难看（露出河谷网格的折面），全部留 0。主管的办法：仰视镜头回到池中心（`fall.up_side` 0.8 → 0），池壁退出画面，没有重建场景。另写了 `Docs/art/STREAM_LOOK_GUIDE.md`（`bfe52bf`），给做下一个场景的会话指路。**检查**：测试 18/18（子 agent）、出包 0 错误、不带 `-river-tune` 的 `run_20261123_join29`（第一章结尾下来，视线里 6 根茎都挪开，水下 120 帧，河段走完，无报错）。图 `Docs/shots/river/compare_20261123_wall.jpg`、`current_game_under.png`。已知：一根近茎斜穿过画面右半、压到船的剪影；镜头转过去的两秒、游泳和船底回忆没逐帧看。
- 2026-11-24 **Eva 的东西进了 `cli/build`**（DECISIONS_LOG 78）：荷叶船 v4、站立和走路的手臂修复、崖尖点击拔花（整个分支合并）；落水到上船的新做法（继续下沉、向后躺、仰视镜头绕到左侧、游到船边点击上船、近水面水变清；只取了那一个提交）。**Sound Garden 没进**（Roma：先不进），在 `origin/eva/sound-garden`。合并后修了两处：出好的游戏里采样动画每帧报错；自动通关不会点击。Roma 定的：操作提示的三行字先保留（以后放 UI）；船底回忆（E02–E04）在玩家流程里先关着（`fall.under_boat_memory` 0，自动通关照播），**由会话 D 修好「吸到船底卡住」再打开**；头顶缺口 7.5 / 9.5 米等他看 `Docs/shots/river/compare_20261124_gap.jpg` 选（现在是 Eva 的 9.5）。**检查**：测试 18/18、出包 0 错误、`run_20261124_join33`（不带 `-river-tune`，第一章结尾到河段结束，无报错，水下 120 帧）。已知：她下沉更深以后，视线里 15 根茎只挪开 12 根，3 根还在；真人点击拔花、游泳、点击上船都没人试过。
- 2026-11-24 **船底回忆修好，重新打开**（§11.26，`fall.under_boat_memory` 1）。卡住的原因：回忆只在叶子船正下方 1.5 m 内触发，玩家看不到那个位置；回忆开着时「LMB · Board」又要等回忆播过才出现，于是玩家在船边 2–3 m 打转，什么都不发生（真人输入模式复现，`run_20261124_join36`）。改法：游到本该出现上船提示的范围里回忆就开始；回忆开始 6 s 后重新按 WASD 游 1 s 可以离开（播满 45 s、按住左键 6 s 松开照旧）；回忆结束 1.5 s 后才出现上船提示；上船统一走「提示 → 点击」。`-autopilot-human` 以前在这一段走的是自动通关的路，现在走玩家的路。**检查**：测试 18/18、出包 0 错误；自动通关 `join37`（第一章结尾到河段结束）、真人输入 `join38`（游到船边：回忆播满、点击上船）、`join39`（回忆中游走、上船），都无报错。没验证：真人手玩；从船边 3 m 被带到船底那 2–3 秒的画面；真人输入只跑了落水入口。已知：视线里还有 3 根茎挪不开（浮叶本身就在视线里，只挪脚不够）。
- 2026-11-24 **头顶缺口回到 7.5 米**（Roma 看 `compare_20261124_gap.jpg` 后按我的推荐选的；`drop.gap_r` 7.5、`drop.gap_tall_r` 7，Eva 改成过 9.5 / 10）。出包 0 错误，`run_20261124_join40`（第一章结尾到河段结束，不带 `-river-tune`）无报错，回忆播了，水下 115 帧。Roma 说开 PR（`cli/build` → `main`）。**会话 D 到这里交接**，接下来要做的：① 视线里挪不开的 3 根茎（10261、10266、10297：浮叶本身在视线里；连浮叶一起挪 `under.stem_lulu_pads 1`，那段代码没实际跑过）；② 仰视画面里从顶部斜到右下、压过船的那根近茎，左边梢头停在亮口里的那根；③ 真人手玩拔花到上船（三次点击、回忆、镜头绕 25 秒都没有真人试过）；④ 从船边 3 米被带到船底那两三秒的画面没看过；⑤ Sound Garden 在 `origin/eva/sound-garden`，等 Roma 试玩后定；⑥ 操作提示的文字 Roma 说先保留，以后放 UI，`CLAUDE.md` §4 的那一条还没改。
- 2026-11-24（接班的会话 D）**仰视画面的茎清干净了；船底回忆修了硬伤，但还不能算通过**（`RIVER_PORT_PLAN` §11.27、§11.28，DECISIONS_LOG 79）。茎：视线里 19 根全挪开（`under.stem_lulu_pads` 1，连浮叶）；斜穿画面的近茎是旧避让只挪脚、顶留在镜头正上方，改成整根平移，避让 `under.stem_cam_clear` 4.5，绕行的路 `under.stem_orbit_clear` 1.5；水下贴镜头的茎淡出（`under.stem_near_fade` 1.0/1.8，水上不受影响）；亮口里的断梢是池里 24 根顶上没叶子的光茎，顶上加小浮叶（`under.pool_bare_top` 2）。漂移时「WASD · Swim」淡出。回忆：船几乎全在水面以上，隔着水面看是被涟漪扭花的灰片，新加一层水面下的暗暖色船底（`Lulu/MemoryUnder`，`memory.boat_*`，萤火虫按位置照亮），萤火虫不再钻进她头里。新截图节拍 `fall_orbit_1…4`（普通自动通关只到 2，真人输入四张）、`fall_drift_a/b`。**检查**：测试 18/18（子 agent）、出包 0 错误、`run_20261124_join55`（不带 `-river-tune`，第一章结尾到河段结束，无报错，回忆播完，水下 107 帧）；真人输入 `join47`、`join52` 走完。图：`Docs/shots/river/current_game_under.png`、`current_game_memory.png`。**没解决**：① 回忆画面右边一条白色虚线，没查出是什么（排除了涟漪、尾迹、萤火虫队列、桨、茎；下一步在那一帧把线上的 renderer 逐个关掉）；② 回忆画面本身只是一块暖色的船底加光斑，没有内容（E02–E04 只有钩子），投什么要 Roma 定；③ 池右岸一片老叶（叶子 325）垂进水里的黄边，从水下看是个黄色的「C」，没动；④ 真人手玩仍没人试过；⑤ 近处淡出和萤火虫软粒子只在落水段看过。自评：仰视一帧约 21/24（最弱：鱼和光束偏淡）；回忆一帧不到 20，不给 Roma 当成品看。
- 报的预算（会话 D）：出图 ≤ 4 美元，Tripo ≤ 120 点。
- 他回了以后的顺序：出一轮 8 张 1K 概念图（出云俯看、水下仰看、花沉、船底）→ Blender 定三张画面 → Unity（落水潭的河道、水下的渲染、游泳、演出、接第一章）。**进 Unity 和出包之前先问 Roma 排队。**

**2026-11-19/20 · 新 Lulu 导入 · 会话 C：机器人 Lulu 已经接进游戏（`char_lulu_v03`），没提交；详见本段最后的「11-20 导入」**

- 来源：同事送来的 `../../01_source/Lulu_Animation.zip`（`Lulu_Locomotion.fbx` 加 `README_Unity导入说明.md`），解压在 `Logs/lulu_import/unzipped/`（草稿，原件还在 zip 里）。新脚本 `Tools/blender/inspect_character.py`（读尺寸、朝向、轴心、骨骼、动作、根位移、三角形、贴图，并渲预览）。报告 `Logs/previews/lulu_locomotion/report.txt`，预览 `Logs/previews/lulu_locomotion/lulu_sheet.jpg`。
- 模型：一个小机器人（米色外壳、橙色圆眼、胸口一朵小花），和现在游戏里 Eva 的 `char_lulu_v02`（穿大衣的人类小男孩）是两个角色。
- 对规范：高 0.979 m（规范 1.1，差 11%，游戏里 `CharacterModel.Fit` 会自动放大 1.124 倍）；正面朝 Blender −Y = Unity +Z ✓；轴心在两脚之间、最低点 z=0 ✓；FBX 用厘米（骨架缩放 0.01），Unity 的 Convert Units 会处理 ✓；文件名不是 `char_lulu_vN`，进工程要改名。
- 骨架：Mixamo 命名 65 根骨（52 根带权重），和 Eva 的 v02 骨骼名完全一样。网格 98886 三角形（v02 是 93732），4 张 4K 贴图打包在 FBX 里（颜色、金属、法线、粗糙，是 PBR 一套；游戏里 `CharacterModel` 只取颜色贴图换成 `Lulu/Toon`）。
- 动作 4 段（30 fps）：`Lulu_Walk` 1.467 s 前进 0.26 m，`Lulu_Run` 2.3 s 前进 0.78 m，各有原地版。首尾帧一致。
- **两个冲突（等 Roma 定）：**
  1. **速度差 8 到 10 倍。** 游戏里 Lulu 走 1.6 m/s、小跑 3.8 m/s（`Tuning.asset`）；这套动作放大到 1.1 m 后自带速度是走 0.20 m/s、跑 0.38 m/s。用根运动，Lulu 会慢 8 倍；用原地版按游戏速度播，要快放 8 到 10 倍。
  2. **Generic 和现有代码冲突。** `ArtPipeline.cs` 对 `char_lulu*` 强制 Humanoid；`CharacterModel` 的手部 IK（收集声音时抬手、捧、够）、蹲下时脚钉在地上、程序生成的站立/蹲/坐姿势全都要 Humanoid（`avatar.isHuman`）。照说明选 Generic，这些全部失效。
- 没跑 Unity。没改 `Assets/`。
- **（11-20）同事送来 v2：`../../01_source/Lulu_Unity_Locomotion_Game_v2.zip`，取代上面那一版（不导入第一版）。** 解压在 `Logs/lulu_import/unzipped_v2/`，报告和预览在 `Logs/previews/lulu_locomotion_v2/`（`report.txt`、`walk_strip.jpg`、`run_strip.jpg`）。同一个网格；只有两段原地动作 `Lulu_Walk`（0.65 s）、`Lulu_Run`（0.883 s），60 fps，按游戏速度 1.6 / 3.8 m/s 做，专门按 Humanoid 能表达的范围做。两个冲突都解决了：速度对上；用 Humanoid，现有的手部 IK 代码能接着用。
  - 我自己核了速度：`inspect_character.py` 新加的一项，量踩地那只脚趾骨往后滑的速度，放大到 1.1 m 后走 1.55、跑 3.73 m/s，和说明差 2–3%，在量法误差内。
  - **新的约束**（说明里的「安全范围」）：脊柱必须保持 0，大腿前摆 ≤ 28°，膝弯 ≤ 40°，手臂侧抬 ≤ 9°，手臂和腿的拉伸设 0。`ArtPipeline.cs` 现在生成的蹲（脊柱前弯 0.45、大腿 −0.6）和坐（大腿 −1、小腿 0.75）都远超这个范围，会穿模。用到坐或蹲的地方：第三章船上（`Chapter3River.cs:62`）、第五章（`Chapter5Tower.cs:106`）、尾声（`EpilogueScript.cs:53`）、教「Hold RMB · Listen」时站着不动蹲下（`CalibrationManager.cs:120`）、爬台阶（`StairClimb.cs:86`）。这个机器人身体坐不下去，这几处要么请同事做专门的姿势，要么改成站着。等 Roma 定。
  - 导入方案（等 Roma 说可以、并确认会话 A 没在用 Unity）：复制成 `Assets/Art/Incoming/char_lulu_v03.fbx`（`ArtSlots` 自动选最高版本，Eva 的 v02 不动）；`ArtPipeline.cs` 加上拉伸 0、肌肉范围收窄、两段动作的循环和烘焙设置、压缩关；状态机按名字取走和跑，播放速度改成「实际速度 ÷ 1.6」和「÷ 3.8」（现在是只取第一段、÷ 1.2）；蹲和坐的程序姿势先压进安全范围。然后编译、出包、自动通关、三个距离截图，重点看抬手 IK 有没有穿模。
- **（11-20）导入（Roma：「一口气做完」，用完关 Unity、不出 `Builds/LuluLab/`、不留编译不过的代码）。蹲和坐他没回，按我的推荐先做「站着」。**
  - 进工程的是 `Assets/Art/Incoming/char_lulu_v03.fbx` 加 `char_lulu_v03.fbm/char_lulu_v03_color.png`，**不是同事的原文件，是 Blender 重新导出的**：`Tools/blender/reexport_fbx.py --color-only --texture-dir <…>/char_lulu_v03.fbm`。原因三个：① 原文件（FBX 7.2，FBX SDK 2020.3.9 写的）Unity 一段动作都读不出（`importedTakeInfos` 为空，Blender 能读）；② 贴图名字是通用的 `Color.png`，Unity 按文件名找贴图，找到了旁边 Eva 小男孩的 `char_lulu_v02.fbm/Color.png`，机器人满身迷彩色块（原文件的法线图也叫 `Normal.png`，和小狗的重名）；③ 嵌在 FBX 里的贴图 Unity 6 没有解出来，机器人是纯白。现在只留颜色贴图，起唯一的名字，作为文件放在 FBX 旁边（和 Eva 的 v02 同样的放法）。用 `Tools/blender/compare_rigs.py` 逐帧比过：所有顶点最大偏差 0.0001 cm。**同事以后再送新版，照这条命令重导出再放进来**，或者请他导 FBX 7.4 以上、贴图用唯一的文件名、只带颜色贴图。
  - 结果：最后一包出包 0 错误，EditMode 测试 15/15（贴图修好之前跑的，之后只改了资源和一行日志）；自动通关 `Logs/run_20261120_lulu3` 走完（`route complete`，365 秒，没有 STUCK/ERROR/Exception）；姿势截图 `Logs/lulu_import/artshot3/`。三个距离的截图存在 `Docs/shots/lulu/current_{close,default,far}.png`。船上是站着的（按「蹲坐等于站姿」）。Unity 用完已关，`Builds/LuluLab/` 没出。
  - 期间碰到别的会话正在写的 `Alpine*.cs`（未跟踪的新文件），有一次编译报 `AlpineFlora.cs(401) Props` 不存在，几秒后他们自己改掉了，最后一包编译通过。我没碰这些文件。
  - 要调的：手的 IK 目标点（`LuluBody` 里 Raised/Closed/Cupped 的位置）是按旧的 1.1 m 小孩定的，机器人肚子大，「举起」的手在肚子前，看不出是举起；侧面看合手时手有一点压进外壳。要看着画面往前、往上挪。
  - Unity 自动识别骨骼找不到 `mixamorig:LeftFoot`，所以 `ArtPipeline.ConfigureRigid` 按 Mixamo 名字写死 52 根骨的映射，静止姿势取文件自己的（换文件时自动更新）。Avatar 用的是文件的静止姿势（手臂下垂），没有做 Enforce T-Pose。
  - 代码：`ArtPipeline.cs`（v03 起算刚体机器人：拉伸 0、脚间距 0、压缩关、两段循环原地、Walk/Run 两个状态按名字取、蹲坐等于站姿；`[Lulu] lulu rig` 和 `lulu takes` 两行日志）；`ArtSlots.cs`（`luluRigid`、`luluWalkSpeed` 1.6、`luluRunSpeed` 3.8；`CharacterModel.SetAnim` 播放速度 = 实际速度 ÷ 这两个数，多一个 `RunRate` 参数）；`LuluBody.cs`（刚体时蹲只下沉 1.2 cm、坐时不下沉也不抬到座位高）；`ArtShot.cs`（多拍一个 cupped）。走→跑在 2.7 m/s 切，跑→走 2.5。
  - 还没做：按同事的安全范围收窄 Avatar 的肌肉范围；手臂侧抬 ≤ 9° 没有硬限制，IK 目标要靠截图看；同事做坐、蹲的专门姿势以后，替换 `ConfigureRigid` 后面那段「蹲坐等于站姿」。

**2026-11-17 · 荒原 · 会话 B：第 1 步审视完（等 Roma 批推翻坡顶那一段），第 2 步出了第 1 轮概念图（等 Roma 打分）**

- Roma：「我们开始做/Refine 荒原这个场景。」按双会话规则，这个会话只做第 1、2 步，不跑 Unity batchmode、不提交。
- 第 1 步用的是现有的包（11-15 出的），`Logs/run_20261117_desert1`（完整五章，干净，`route complete`；荒原 329 帧）。并排图 `Docs/shots/desert/compare_20261117.jpg`（上排三张目标图，下面八张第一章截图，按时间）。
- 自评约 10/24，0 分项：第 6 项（地面从头到尾是一整块空的平色，没有干草、石头，连叙事里的石缝、枯灌木都看不到）、第 8 项（坡顶绿地是一块硬边的长方形压在沙上）、第 9 项（柏树是两排对称、等距、一样的圆锥）。其他：蓝色清晨的地面是灰绿不是蓝，没有近景；`t0125` 紫灰发闷；Lulu 在蓝里是一块暖黄，没融进去；萤火虫是一排等距的白点；左边地平线上有一块灰色长方体（图书馆的墙）；坡顶 `LULU` 片名几乎看不见；进图书馆前的草地是橄榄色平面加零星的荧光绿草丛。
- 结论（提给 Roma，等他批）：**坡道那一段局部改**（地形、时间轴蓝→紫→桃→金、平涂的云和远山保留；地面里面的东西、近景层、蓝的颜色、Lulu 的融入重做）；**坡顶到图书馆门口那一段推翻重做**（对称的柏树阵、硬边绿地、灰盒外墙）。图书馆建筑本身归会话 A，这里只管从坡顶看下去的那一眼和门前的草地、树。
- 第 2 步：这个场景没有 `target_desert_final.png`（`target_desert.png` 是《风之旅人》的截图，只借颜色），所以出了第 1 轮 8 张 1K：`../../01_source/generated/scenes/desert/round_1/`（`sheet.jpg`、`scores.md`，批量文件 `Tools/concepts/desert_round1.json`）。8 张我都逐张看了，自评在 `scores.md`。我的推荐：进场画法取 03、构图取 02；坡顶 07（单一淡金）和 08（丰富配色）请他选。
- 风格块在这一轮里改了两处（只在批量文件里，`PROMPT_KIT.md` 没动，那是会话 A 记的待改项）：去掉「边缘带干笔触」（Roma 11-16 要干净的边）；加了「风和尘用大的色带画，不用点」「不要等距对称的排列」。
- 通病（下一轮要钉死）：Lulu 像人类小孩；萤火虫一多成颗粒；塔的造型每张不同。
- 花费：约 1.1 美元（估，没核对账单）。
- **Roma 看了第 1 轮（没逐张打分）：图书馆的衔接先不管，他自己在改（推翻坡顶那一段的提案因此搁置，不做）；地形要更陡，山谷山峰；光不够，参考 `Docs/art/reference/target_desert_light.png`**（原话和我的分析在 `TASTE.md` 第 1 节最后一行）。
- **第 2 轮 8 张出了，等 Roma 打分：`../../01_source/generated/scenes/desert/round_2/sheet.jpg`、`scores.md`**（批量文件 `Tools/concepts/desert_round2.json`；每张带光的参考图和河的锚点图）。我的推荐：白天 02（刀刃沙脊，一面白一面赭），进场 04（蓝的山谷，峰尖第一道光），08 是同样地形的金色调，请他比。花费约 1.1 美元，荒原累计约 2.2（估）。
- **地形变陡会动的东西（进第 3 步时要处理）**：`WasteHeight`（地形高度函数）、自动通关的路线、风滚草的滚动、可选浅沟的位置；叙事写的是「约 300 米长的缓坡」，改成山谷山峰算不算改叙事要问 Roma 一句（Z 范围和交互点不动）。
- **（11-18）Roma 看了第 2 轮（没逐张打分），加了四条：场景更大、有自由探索的感觉；背景要宏伟（云海里一重重巨大的沙丘）；背景的山脉感按蓝色清晨那张；后半段景观慢慢变成绿色的高山（这段他还没完全想好）**（原话在 `TASTE.md` 第 1 节最后一行）。
- **第 3 轮 8 张出了，等 Roma 打分：`../../01_source/generated/scenes/desert/round_3/sheet.jpg`、`scores.md`**（批量文件 `Tools/concepts/desert_round3.json`）。我的推荐：白天 03、进场 04、沙原的安排 05；02 是金色调；06 到 08 是绿色高山的方向。花费约 1.1 美元，荒原累计约 3.3（估）。坑：把参考图传进去模型会抄签名（03、05 右下角），定稿要去掉。
- **「更大、自由探索」对工程的影响（进第 3 步之前要问 Roma，属于「先问」）**：`TECH_PLAN.md` §3 里荒原是 z 0 到 360、一条 300 米的坡，图书馆的门在坡的尽头（z 220 起加载）。要更大有两种做法：① Z 范围不动，横向放宽成几百米宽的盆地，远处的巨大沙丘和云海全是走不到的背景（不碰架构，推荐）；② 拉长 Z 范围（碰 §4 和后面四个空间的坐标）。还有时长（叙事第一章约 6 分钟）和「后半段变成绿色高山」怎么接图书馆（他在改图书馆，等他）。
- **（11-18）Roma 看了第 3 轮：「场景来说6和7可能更符合」**（06 过渡、07 绿色高山；我推荐的沙丘那几张他没选，见 `TASTE.md` 第 1 节最后一行）。
- **第 4 轮 8 张出了，等 Roma 打分：`../../01_source/generated/scenes/desert/round_4/sheet.jpg`、`scores.md`**（批量文件 `Tools/concepts/desert_round4.json`，每张以第 3 轮 06、07 当锚点）。按「沙色高山 → 长草 → 绿色高山」过了一遍整章。我的推荐：开头 02（蓝）和 01（日出后）、过渡 04、结尾 06。花费约 1.1 美元，荒原累计约 4.4（估）。没解决：塔带小窗、萤火虫不稳、收集的那一刻还没有好图。上一轮问他的三件事（金色还是蓝紫天、「更大」怎么做、叙事的「缓坡」）还没回；金色那个问题因为他选了 06、07 基本不用问了。
- **（11-18）Roma 否了四轮的画风：「7是有那种感觉的，问题你现在所有的图片画风都不对，有点过于卡通了」，给了质感参考图 `Docs/art/reference/target_desert_texture.png`（「不是指颜色，就是质感」）。** 第 4 轮 07（收集的那一刻）的感觉保留。我的分析和校准在 `TASTE.md` 第 1 节最后一行、第 6 节最后两行：他要的是风格化三维动画电影的质感（真的软的光、深的暗、空气、景深），我一直用的「扁平、剪纸」风格块对荒原是错的。
- **第 5 轮 8 张（新质感）出了，等 Roma 打分：`../../01_source/generated/scenes/desert/round_5/sheet.jpg`、`scores.md`**（批量文件 `Tools/concepts/desert_round5.json`，风格块整段重写）。01 作废。出来两档质感：完全的三维动画电影感（02、05、07、08）和有光但还像画的（03、06）；我推荐 02、03。花费约 1.1 美元，荒原累计约 5.5（估）。坑：带旧图让模型「换质感重画」换不干净，写新构图只带质感参考图才行。
- **要问 Roma 的（已问）**：这个质感只用在荒原，还是全片？它和 `CLAUDE.md`「美学」一节的「绘本式的数字厚涂」、`PROMPT_KIT.md` 的扁平风格块相反，会话 A 的三个场景正在按扁平出图。`PROMPT_KIT.md` 和 `CLAUDE.md` 我没有动。
- **（11-18）Roma 看了第 5 轮：「3和6我都很喜欢，我倾向于3」，随后「蓝色应当只是清晨的样子」。** 第 5 轮 03 是荒原的画风锚点（有真实光感的画：不是剪纸，也不是三维渲染），06 第二；蓝调只在清晨。记在 `TASTE.md` 第 1 节最后两行、第 6 节最后一行。
- **第 6 轮 8 张出了，等 Roma 看：`../../01_source/generated/scenes/desert/round_6/sheet.jpg`、`scores.md`**（批量文件 `Tools/concepts/desert_round6.json`，每张带第 5 轮 03、06）。按时间过了整章：01 蓝色清晨、02 日出的沙山、03 开阔的谷底、04 收集的那一刻、06 过渡、07 草甸、08 终点远景；05（风）作废。花费约 1.1 美元，荒原累计约 6.6（估）。我的判断：画风可以定了；塔、萤火虫、Lulu 的走样不再靠出图解决（游戏里是现成的）。
- **他点头以后要做的**：① 第 5 轮 03 出 2K，和 1K 对过，存 `Docs/art/reference/target_desert_final.png`；各段关键帧（第 6 轮 02、04、06、07、08）存 `target_desert_<段>.jpg`。② 进第 3 步之前要他定：「更大」怎么做（我推荐 Z 范围不动、横向放宽成谷地，高山和云海做背景）、叙事「约 300 米长的缓坡」改不改、后半段的绿山怎么接他在改的图书馆。③ 列资产清单报价（干草、枯灌木和种荚、风滚草、裂石板、石头、草、小歪树；山和云海在 Blender 里搭）。④ **进 Unity 前先问他怎么和会话 A 排队。** ⑤ 新画风对游戏做法的影响：要真的方向光和软阴影、谷里的雾（高度雾或体积雾）、景深、成片的草；现在全片开着的 Kuwahara 厚涂滤镜和「不受光的平涂」要重新评估。
- **（11-18）Roma 否了第 6 轮，方向大改：「还是不对，请就用这个……高山草甸 → 绚烂花海 → 雄伟雪山」。** 第一章不再是沙漠。画风和世界以 `Docs/art/reference/target_desert_alpine_style.png` 为准（厚涂笔触、碎色、阳光和云影、带雪的大山），`target_desert_daisy_hills.png` 借坡上的光带和近处的大花。要很多大山、在云间、辽阔、人在山谷里穿行；地面用花、草、石子等不同材质叠层次。他说先出几张图，然后进 Blender 慢慢改。原话在 `TASTE.md` 第 1 节最后一行。**之前六轮的沙漠、沙山、「第 5 轮 03 当锚点」全部作废；上面写的「他点头以后要做的」不再适用。**
- **第 7 轮 8 张出了，等 Roma 看：`../../01_source/generated/scenes/desert/round_7/sheet.jpg`、`scores.md`**（批量文件 `Tools/concepts/desert_round7.json`）。草甸 01、02、03，花海 04、05，雪山 06、07，清晨 08。我的推荐：画风看 03；三段取 03、05、07，进场 08。六张右下角抄了参考图的签名，只当方向用。花费约 1.1 美元，七轮累计约 7.7（估）。
- **正在跑：Blender 第一版（Opus 子 agent）。** 新脚本 `Tools/blender/desert/scene_alpine.py`，场景文件 `../blender_desert/alpine.blend`，渲图 `Logs/previews/alpine/alpine_{follow,wide,low,flowers,pass,dawn}.png` 和 `sheet.jpg`。设计是我定的（DECISIONS_LOG 56）：山谷长 360 米、宽 60 到 120 米，三段沿 y 分布（草甸 0–140、花海 140–260、碎石雪和山口 260–360）；两侧山壁 150 到 400 米，外面至少 12 座 600 到 2500 米的山峰分四五重；云海、山腰的云带、积云；材质按坡度高度噪声分层；花草石头是占位几何体（以后换生成的资产）；晴天和清晨两套光。**交回来以后主管要自己打开六张图看、对着目标图自评、自己调参数，再给 Roma 看。**
- **这次改动碰到叙事，还没动叙事文件，要 Roma 定（已问）**：第一章叫「荒原」，写的是灰色的尘土、干枯的植被、走过的地方变绿〔H05〕、风滚草〔H04〕、干种荚和裂石（可选声源）、石缝里的地底低鸣。景观变成草甸花海雪山以后，这些要不要换、换成什么（比如走过的地方开花）。尾声「回到第一章的荒原，但已经是绿的」也受影响。坡顶看到图书馆圆顶和片名〔G02〕那一下，他说图书馆衔接先不管。
- **（11-18）Roma 看了第 7 轮：「1；4；5都不错」，点名把 04 在 Blender 里建出来（延绵的山峦），完全按那张画面；先做白模，渲染和材质先不动，整体场景搭起来给他看；清晨进场靠光线调，不靠改资产颜色；Tripo 用不用我定。** 原话和校准在 `TASTE.md` 第 1 节最后一行、第 6 节最后一行。**这一章 Blender 的目标图现在是 `../../01_source/generated/scenes/desert/round_7/04_flower_sea_valley.jpg`。** 概念图到此为止。
- **Blender 的子 agent 已改派**（同一个 agent，用 SendMessage 追加的）：新增主机位 `hero`（复现 04 的镜头）；`CLAY=1` 白模开关；先交白模 `Logs/previews/alpine/clay_{hero,follow,wide,low,flowers,pass,dawn}.png` 和 `clay_sheet.jpg`；材质做了的留着、没做的不做；`TIME=dawn` 只许改光。**交回来以后主管自己看 `clay_hero.png` 和 04 的并排，过了再给 Roma。** Tripo：白模阶段先不用，等他认了白模再报一批资产（花几种、草丛、大石头、灌木）。他没回叙事的那几个问题（走过的地方开花、三个声源、章名），先不动叙事。
- **（11-18）Roma 再补：交互类的（走过开花、三个声源）现在不做也不问，先做场景；白模出来直接给他看，不用先和 04 并排把关（04 只是概念图）；渲染方式他还没想好，不碰；他看白模只看「有没有层次感」。** 已转给 Blender 的子 agent（第三条消息）：不必对齐 04，白模只追层次（前景、谷底、近坡、交错退远的山脊、雪山、远山、云，靠交叠、大小、空气、光分开），材质和画风化一概不做。**交回来以后：主管打开每张图看一遍（确认不是坏图），然后直接打开给 Roma，不再设自评门槛。**
- **（11-18）Blender 白模第一版交回来了，已直接打开给 Roma：`Logs/previews/alpine/clay_sheet.jpg`**（七个机位 `clay_{hero,follow,wide,low,flowers,pass,dawn}.png`；脚本 `Tools/blender/desert/scene_alpine.py`，场景 `../blender_desert/alpine.blend`；用法和 LOOK 块的参数表在子 agent 的报告里，要点：`SPURS` 管山脊的层数和交错，`VALLEY_HALF_WIDTH` 管谷宽，`SNOW_PEAK` 管雪山，`HERO` 管主机位，`NOON`/`DAWN` 只有光，`CLAY=1` 白模，`--shots map` 出俯视图）。我看了联系表和 hero：没坏图，但层次没到（中景没有交错的山脊、近景是一大片平的卵石地、Lulu 太大、雪山不够大、整体偏灰暗）。**已退回同一个子 agent 改这五条（第一次退回），在跑。** 子 agent 改掉的原设计：y≈360 不再是山口，谷收窄后继续往前约 5 公里到雪山脚下；云海没做。
- **（11-18）Roma 没评白模的画面，提了新的事：要我在 Blender 里验证 Lulu 的行走路线和这一章的终点。他的设想（「目前的想法」）：一路往下走，走到一个边缘，外面全是云层，从悬崖跳下去进第二幕。** 参考图 `Docs/art/reference/target_desert_cliff_clouds.png`。原话在 `TASTE.md` 第 1 节最后一行。
- **布局改了（我定的，已发给同一个子 agent，和退回的五条合并做，在跑）**：整条路是弯的下坡（两三个 S 弯，下降 45 到 60 米，分几级，有一两道草坎）；草甸 → 花海（向前倾的大碗）→ 崖角（最后约 80 米收窄成伸进云海的山脊，三面陡崖，云面在崖尖下 25 到 40 米）；云海里有山岛，隔着云海是一列雪山和塔；原来「谷往前 5 公里到雪山脚下」删掉。新机位八个：`start`、`follow`、`flowers`、`ridge`、`edge`（崖尖，最要紧）、`back`、`wide`、`dawn`，加 `map.png`（俯视路线）和 `profile.png`（纵剖面，带走完要多久）。交回来以后主管看一遍，直接打开给 Roma。
- **「跳下去进第二幕」碰架构和叙事，要问 Roma（已告知，不急着定）**：`CLAUDE.md` §4 是五个空间在同一个世界坐标里沿 +Z 排开、不传送、不切镜头；现在第一章的尽头是走到图书馆门口（z 220 起加载图书馆）。跳崖要成立而不碰「不传送、不切镜头」，图书馆得在云层下面、崖的前下方，Lulu 穿过云落下去（Z 继续往前，只是高度降下去）。图书馆他自己在改，等他。
- **（11-18）白模第二版（路线和悬崖）交回来了，已打开给 Roma：`Logs/previews/alpine/clay_sheet.jpg`（八个机位）、`map.png`、`profile.png`。** `scene_alpine.py` 整个重写（核心是路线：`ROUTE` 控制点、`PROFILE` 纵剖面、`FLOOR_HALF` 可走半宽、`SPURS` 六道山脊、`SHADE_CARDS` 按机位放的云影、`TUFTS` 草丘、`RISES` 前景隆起）；新脚本 `route_plots.py` 画地图和剖面（`python Tools/blender/desert/route_plots.py <输出目录>`）；场景 `../blender_desert/alpine.blend`。
  - **路线的结论（值得留的数）**：沿路线 399 米，两个半 S 弯，净降约 48 米；草甸到 160 米、花海到 300 米、之后是崖角；坡度一级一级，有两道草坎（+11%、+8%）；走路 1.4 米/秒要 4.8 分钟，小跑 2.2 分钟；崖角从半宽 44 米收到崖尖约 14 米；崖尖高出云面 35 米；云海铺到天边，云里 6 座山岛，8 到 10 公里外一列雪山，塔在 13.5 公里外；跳的方向正对最大的山岛和雪山列中间，塔偏右。
  - 我看了联系表、`edge`、地图、剖面：路线和终点说得清楚，可以用来和 Roma 讨论；**画面的层次还不行**：中景几道山脊是同一个灰、云海读成雪原、远山是尖刺和光滑的大片像布帘、`back` 和 `wide` 最平。子 agent 自己也这么报。**这是同一件事第二次没到位，不第三次原样派**：等 Roma 看了路线和空间以后，换做法（候选：远山不用程序噪声，改成手摆的几座大山体加雕刻的轮廓；或者用生成的山体资产；空气按层手动给明度）。其余大图（start、follow、flowers、ridge、back、wide、dawn）我只在联系表里看过。
- **（11-18）Roma 看了白模第二版：路线和终点通过（「目前看没有什么问题」）；云面再降一点点；云海从起点就看得见，保持；可以开始上材质；Tripo 网页端放开用；材质和画风以 `Docs/art/reference/target_desert_material_style.png`（逆光的粉红色花，透光）为准；「记得使用我们一开始的 reference image」我理解为 `target_desert_alpine_style.png`（管世界和景观），已告诉他这个理解。** 原话在 `TASTE.md` 第 1 节最后一行。
- **正在跑两个子 agent（互不碰同一个文件）：**
  - ① **Blender 上材质**（原来那个 agent，接着用）：云面降约 20 米并做成一垄垄的云；地面材质（草、花的色带 粉红 6：白 2：黄 1：蓝紫 1、小径、岩石、雪、崖壁）；六道山脊每道一个明度和色相台阶（一张表，可逐道调，不只靠雾）；山岛和雪山列分开；最显眼的远山改成手摆的大山体；植物占位加 `ASSET_<名字>` 接口（给 GLB 路径就换）；花和叶透光；前景一圈暗的叶子和花苞；太阳放到逆光位；画风收口（柔渐变加宽笔触、边干净）。输出 `Logs/previews/alpine/alpine_<机位>.png`、`alpine_sheet.jpg`。**交回来以后主管自己看图调参数。**
  - ② **资产设定图**（新的 agent）：11 个资产各 3 张候选，共 33 张 1K，上限 6 美元：`plant_alpine_flower_pink`、`_flower_bud`、`_flower_daisy`、`_flower_yellow`、`_flower_spike`、`plant_alpine_grass_tuft`、`plant_alpine_broadleaf`、`plant_alpine_shrub`、`env_alpine_boulder`、`_b`、`env_alpine_stones`。图在 `../../01_source/generated/assets/<资产 ID>/`，总表 `Logs/previews/alpine_assets/all_sheets.jpg`。**交回来以后主管逐个挑一张，再派浏览器的 agent 去 Tripo Studio 生成（每个 50 点，这一批上限 700 点；一次一个资产；注意会话 A 可能也在用浏览器）。**
  - 报给 Roma 的这一批：设定图约 4.5 美元（上限 6），Tripo 约 550 点（上限 700，余额 15050）。
- **（11-18）资产设定图交回来了：35 张（33 加草丛重出 2 张），估约 4.7 美元（上限 6，没核对账单）。** 总表 `Logs/previews/alpine_assets/all_sheets.jpg`（我看过），单张和提示词在 `../../01_source/generated/assets/<资产 ID>/`，批量文件 `Tools/concepts/desert_assets_round1.json`。`Tools/contact_sheet.py` 拼不了正方形图、还会跳过 `sheet` 开头的文件，子 agent 的拼表脚本在会话临时目录里，没进仓库（以后要拼设定图得给 `contact_sheet.py` 加正方形模式）。
  - **我挑的（每个资产一张）**：`plant_alpine_flower_pink` → `sheet_a_flat_open`；`_flower_bud` → `sheet_a_tight`（最像参考图近处的花苞，形最稳；子 agent 推荐 b）；`_flower_daisy` → `sheet_b_few_wide_petals`（花瓣少而宽，图生 3D 不容易粘；子 agent 推荐 c）；`_flower_yellow` → `sheet_a_open_star`；`_flower_spike` → `sheet_a_dense_cone`；`plant_alpine_grass_tuft` → `sheet_d_arching_natural_base`（a、c 底部画成了捆扎的结，作废）；`plant_alpine_broadleaf` → `sheet_b_upright_vase`；`plant_alpine_shrub` → `sheet_b_low_mat`；`env_alpine_boulder` → `sheet_c_tall_wedge`；`env_alpine_boulder_b` → `sheet_b_whaleback`；`env_alpine_stones` → `sheet_a_round_cluster`。风险：草丛几乎是一个平面，出模后先看侧面；石头偏灰偏粉，颜色反正不用 Tripo 的贴图。
  - **卡住：这个会话里没有浏览器工具（Claude in Chrome 没加载），Tripo Studio 网页操作不了；Tripo API 余额是 0。** 已告诉 Roma，等他在这个会话里打开浏览器工具，或者让会话 A 代做，或者给 API 充值。在那之前 Blender 用占位的面片（`ASSET_*` 接口留好了）。Tripo 这一批的 550 点还没花。
- **（11-18）Blender 彩色第一版交回来了，我调了一遍参数，已打开给 Roma：`Logs/previews/alpine/alpine_sheet.jpg`（八个机位 `alpine_<机位>.png`）。** 场景 `../blender_desert/alpine.blend` 已重存；云面已降到崖尖下 55 米，`map.png`、`profile.png` 已重出。
  - 子 agent 搭的结构（参数都在 `scene_alpine.py` 的 LOOK 块）：材质读真实光再切成暗、中、亮三级取调色板（`PAINT`）；`LAYER_TONES` 每个距离层一行（1 到 6 山脊、7 两侧的山、8 起点背后的山、9 云里的岛、10 雪山列）；`FLOWER_MIX`、`FLOWER_COLOURS`、`FLOWERS_GROUND`；`PLANT`；`CLOUD_PAINT`、`CLOUD_SEA`；`FRAME`（前景的暗叶和花苞）；`KUWAHARA`；`NOON`、`DAWN` 只有光；`ASSET_<名字>=<GLB>` 换掉占位（**没用真的 GLB 测过，只给第一个材质槽上色**）。
  - **我调并写成默认值的**：`FLOWER_MIX` 粉 12：白 1.5：黄 0.6：蓝 0.5（原来 6:2:1:1，太花、白太多）；`FRAME.leaves` 16→34、`buds` 5→8；近处植物离相机最近 1.2→4 米（原来镜头前是一堆碎纸片）；`band_follow` 0.4→0.15；`PAINT.trans` 1.1→1.6；`KUWAHARA` 5→9；太阳仰角 32→24；`LAYER_TONES` 1、2、7 的暗面压深，9 提亮。顺手修了 `--set LAYER_TONES.7=…` 整数键不认的问题。
  - **我看到还差的**：花是占位的平面多边形，没有参考图那种透光和渐变（要等 Tripo 的模型）；中景山脊和山岛还是一片青灰，分不出一道一道；`back` 背后的山是一整块灰石头，`wide` 是一张看不懂的图；清晨是偏蓝的白天，不是清澈的蓝；积云像棉花疙瘩；前景的暗叶是一排尖刺，不像大叶子；草是一片片尖三角。
- **（11-18）Roma 看了彩色第一版：去掉小径，地面全是草、全自然；光影不对，没有影子、没有渲染感、非常扁平；Tripo 直接用 `.env` 里的 API。** 原话在 `TASTE.md` 第 1 节最后一行。**API 余额现在是 2000 点（约 20 美元），图生 3D 报价每个约 30 点**（`python Tools/tripo.py balance` / `image` 不加 `--yes`）。浏览器那条路不用了。
- **正在跑两个子 agent：**
  - ① Blender（原来那个）：加 `TRAIL_ON`（默认 0）去掉小径；材质从「三级平涂加自发光」改成真实受光加投影，`PAINT.flat` 默认约 0.15；花、草、Lulu、石头的影子和草丛里的暗都要看得见；透光保留；影子是深而纯的冷色；Kuwahara 调低。输出覆盖 `Logs/previews/alpine/alpine_<机位>.png`，加 `light_before.png`、`light_after.png`。交回来主管自己看图调。
  - ② Tripo API（新的）：11 张挑定的设定图各生成 GLB（`../../01_source/generated/assets/<资产 ID>/<资产 ID>.glb`、`.task.json`），再出 `_clean.glb`（减面、定尺寸和轴心、贴图烘成顶点色）和预览 `Logs/previews/alpine_assets/<资产 ID>_clean_sheet.png`、总表 `models_sheet.jpg`；新脚本 `Tools/blender/desert/prep_alpine_assets.py`。**报给 Roma 的这一批：约 330 点，硬上限 410 点。** 这是 `Tools/tripo.py` 第一次真正生成模型，可能要修脚本。交回来主管看预览、登记 `ASSETS.md`，再让 ① 用 `ASSET_*` 接进场景。
- **（11-18）`CLAUDE.md`「美学」一节按 Roma 的要求改了**：加了「厚涂不等于平，光影是真的」；「低多边形」注明圆润优先；「色块」的说法改掉；参考图在他点名画风、质感、材质时照那张做。`PROMPT_KIT.md`、`PAINTERLY_RECIPE.md`、`STYLE.md` 里同样的说法没动（会话 A 在用），已问 Roma 要不要改。
- **（11-18）Blender 改成真实光照、去掉小径，交回来以后我调了三轮，已打开给 Roma：`Logs/previews/alpine/alpine_sheet.jpg`。** `.blend` 已重存。
  - 子 agent 加的：`TRAIL_ON=0`；`PAINT.flat=0.15`（1 = 旧的三级平涂）、`trans_real`、`ao`、`root`、`fill`；`RAYTRACE`、`SHADOW`；`CLOUD_SHADOW`（材质里按太阳方向投的云影图案，只改颜色，不真的挡光）；`LULU_CLEAR`；`CLOUD_CASTS=False`、`SHADE_CARDS_ON=0`。**坑：天上高处的投影物（积云、遮影面片）在低太阳时会让整条谷底都在影子里，原因没查清，所以真的云投影关着。**
  - **我调并写成默认值的**：太阳从右前方低角度（方位 55、仰角 28）改到左前方高一点（方位 -35、仰角 46）：原来起点那段被右侧的山挡住，地面只有天光，所以看不到影子；`sun` 6→9、`sky` 0.5→1.2、`exposure` -2.1→-1.35、`sky_show` 4.3→2.5；`CLOUD_SHADOW.cover` 0.45→0.12；`PAINT.ao` 0.7→0.45、`root` 0.55→0.4、`trans_real` 0.85→1.15。试渲在 `Logs/previews/alpine/tune2`、`tune3`、`tune4`（可删）。
  - **我的判断：比上一版有光了（Lulu 有影子、山有受光背光面、草丛有深浅），但还不好看**：草偏橄榄色、发闷；花是暗红的平面片，没有透光；地面上花草彼此的影子看不清；没有大块的云影把草地分成亮和暗；`back`、`wide`、`dawn` 仍然不行。花和草换成 Tripo 的模型以后再判断一次。
- **（11-19）Roma 否了真实光照那版：「一点都不像……很扁平」，要我重新分析花的图，并「100% 复刻这个光影」（花遇光透亮、明显的光影变化、像动漫）；`PROMPT_KIT.md` 让我按理解改。** 重新分析和取样值在 `TASTE.md` 第 1 节最后一行。要点：光在花后上方、镜头贴地仰看、看到的是被打透的花瓣背面；透光三个台阶（一层亮珊瑚粉、叠两层或落影处玫红、全背光深绛红）；茎被照透比背景亮；背景是一片发光的黄绿雾；四角是近黑的墨绿叶和深红花苞。**我前两版错在：太阳在侧前上方、花是朝上摊开的平面片、镜头俯看受光的正面、透光只是整片加色。**
- **换做法：先做一个小的复刻场景，把光影和花瓣材质做对，再搬回大场景。** 正在跑（新的 Opus 子 agent）：`Tools/blender/desert/study_backlit.py`，场景 `../blender_desert/study_backlit.blend`，输出 `Logs/previews/study_backlit/`（`study_cycles.png` 真值、`study_eevee.png`、`compare.jpg` 目标图/Cycles/Eevee 并排、`compare_r<N>.jpg` 每一轮、`compare_values.txt` 取样对比）。用 Tripo 的花、花苞、大叶模型。要它交回花瓣材质的配方（Cycles 和 Eevee 各一套），拿去改 `scene_alpine.py`，将来写 Unity 着色器。**交回来主管自己看并排图，像了才给 Roma。**
- **`PROMPT_KIT.md` 第 1 节的风格块已改成「真的光」**（河保留扁平版当例外；改动记录在它的第 7 节）。**会话 A 下一轮出图要换成新的风格块。** 第 3 节荒原的两行调色板过时了，还没改。
- **Tripo API 那一路**：到 11-19 已有粉红花、花苞、雏菊、黄花、花穗、草丛、大叶、灌木的 `_clean.glb` 和预览（`Logs/previews/alpine_assets/`，总表 `models_sheet.jpg`），子 agent 的最终报告还没到。粉红花的干净版我看过：花瓣一片片分开、有弧度、可用。
- **（11-19）Roma：「跑到我满意为止。直到你自己检查或满意了再交给我。你要是自己都不满意的话，不要交给我看。」** 从现在起：复刻场景和之后的大场景，主管自己循环（看并排图、退回或自己调、重渲），到自己认为像目标图了才打开给他；中途不交半成品。这条取代了 11-18「白模直接给我看」对画面的适用（那句是针对白模和路线的）。
- **（11-19）Tripo API 那一路交回来了：11 个资产都生成并清理好，花了 330 点（上限 410），API 余额 1670。** `Tools/tripo.py` 没改就跑通。总表 `Logs/previews/alpine_assets/models_sheet.jpg` 我看过：花、花苞、草丛、大叶、灌木、碎石、鲸背石可用；**`env_alpine_boulder` 顶面是一整块平的米色面，像切过的石料，不用它**（要用石头先用 `_b` 和碎石，以后换一张设定图重出，30 点）；花穗 2000 面偏碎，只放中远景；雏菊花盘歪约 10°。干净版正面朝 -Y、+Z 朝上；颜色在 `_COL`（要做 gamma 2.2 转线性），分区在 `_PART`。已登记 `ASSETS.md` 来源登记。新脚本 `Tools/blender/desert/prep_alpine_assets.py`（`--only id,id`）、`preview_glb.py`、`models_sheet.py`。还没出 FBX，没进 Unity。
- **（11-19）Roma：Tripo 省着点用。** 现有 11 个模型用足，不为小毛病重出；要新生成时先单独问他（哪一个、为什么、多少点），等他同意再花。余额 1670。
- **（11-19）复刻场景第一趟（11 轮）交回来了，我看了 `Logs/previews/study_backlit/compare.jpg`：透光是真的了，但还是「同题材的 3D 渲染」，没给 Roma，已退回同一个子 agent（第一次退回，从 r12 接着做）。**
  - 做对的、要留的配方（Cycles）：花瓣是薄的单面曲面；`Mix(0.82)` 的 Diffuse 加 Translucent；**外面再套一层：阴影射线时 0.55 的比例走带粉色的 Transparent**，这样下面那片花瓣收到的是「透过上面那片的粉光」，叠一层深一级是算出来的，不加这层第二层几乎全黑；尖部变浅、边缘亮带、根部加深；色彩管理 Standard。天光分「看到的」和「照明的」两路，身后地平线方向一圈黄绿的辉光托住影子里的透光。
  - Eevee 版的关键：阴影贴图分不开相隔几毫米的两片花瓣，所以建模时给每个顶点烘一个 `under` 属性（被上面那片盖住多少），透光乘上去。**搬进 Unity 时就是一个顶点色通道。** Eevee 里天光要乘 3、辉光乘 2.5。
  - **Tripo 的花、花苞、大叶在复刻里没用上**：子 agent 说要的是单面薄曲面加可控的 UV 和叠层顺序，全部自己用几何搭的。花苞的 GLB 是闭合的蛋形，逆光读不出瓣。这对大场景是个问题：要么给 Tripo 的花补 `under` 和沿花瓣的坐标，要么大场景近处的花也用这套程序花。等复刻过关再定。
  - 退回要改的：花的形（去掉中脉深线，5 到 8 瓣、每片各自随机、花头朝向差别大、大小有大有小）；暗的框（左三分之一和底边压到近黑的墨绿，大叶有中脉和卷边，大的深红花苞）；茎少而粗、背景糊成宽的色带；颜色从橙桃改回偏冷的粉、不过曝；顶上露出淡青的天；Kuwahara 加一点。
- **（11-19）复刻第二趟（r12 到 r17）交回来：花不再是伞、暗角对上了、不过曝了，但 Kuwahara 12 加景深模糊把花瓣糊成粉彩的软团。我自己调了两轮并写成 `study_backlit.py` 的默认值**（太阳 3.6、`SKY.light` 0.42、天 0.16/0.33/0.48、透光色更深更粉、`PETAL.shadow_pass` 0.38、`tip_amt` 0.3、茎压深、`KUWAHARA` 6、`BG_BLUR.px` 5、叶缘和花苞亮边加强）。试渲 `Logs/previews/study_backlit/study_cycles_t1.png`、`_t2.png`。我的判断：透光、叠层、暗框住亮都成立了，已经像动画背景，约七成半；还没到给 Roma 看的程度。**第三趟在跑**（同一个 agent，r18 起）：底部中间的阶梯状方块、花瓣拉长并打破对称、近叶的明暗转折和细亮边、左上的大花露出来、中段的花加密一倍、茎上的一段深一段亮、Eevee 重新对。下一趟回来还不行，就不再派，主管自己改脚本。
- **（11-19）复刻第三趟（r18 到 r20）交回来，我看了 `study_cycles.png`：光影这一条我认为到位了，已把「原画 / Cycles 复刻」并排图给 Roma：`Docs/shots/desert/compare_20261119.jpg`。等他看。** Eevee 版（`study_eevee.png`）偏正红、偏平，叠层的层次弱，我不满意，没给他。
  - 第三趟改的：阶梯方块是背景叶片的底边露在地面上（茎和叶的脚沉到 -0.6 米解决）；花瓣拉长到约 2.2:1、每朵挑两三片放大在上层、整朵朝一边弯；近叶中脉两侧分明暗；左上大花露出来；中段和远处的花加密；茎透光 0.72。太阳被子 agent 从我的 3.6 降到 3.2（3.6 时花瓣 28% 过曝），我认可。
  - **两条不是算出来的线**：叶缘的奶白细线（`LEAF.rim_glow` 0.35）和花苞朝光一侧的玫红细线（`PETAL.rim_glow` 0.5）是自发光的描边，设 0 关掉。我留着：原画那一线亮边物理上在影子里出不来，是画的。
  - 还差的：花瓣现在偏长，有点像桨叶；中段不如原画连成一片；底部大叶是斜带不是卷起的弧；形仍比原画规整。
  - **接下来（他认可光影以后）**：① 把 Eevee 版做到接近 Cycles（游戏最终要靠它那一套：`under` 顶点属性乘透光、天光补偿），或者评估 Unity 里的做法；② 把这套花瓣材质、逆光的太阳、发光的背景雾、暗的前景框搬回 `scene_alpine.py` 的大场景，花海段的低机位先做；③ Tripo 的花没有 `under` 属性和沿花瓣的坐标，决定近处用程序花还是给 Tripo 的花补属性。
- **（11-19）Roma 看了复刻的并排图：「相对来说是对了的……光影上面来说是好很多的」，一条意见：下面还可以更暗；让我把这套光影用到实际场景里。** 原话在 `TASTE.md` 第 1 节最后一行。
- **正在跑（新的 Opus 子 agent）：把复刻的配方搬进 `scene_alpine.py`。** 做法我定的：大场景也用 Cycles 出图（真值，Eevee 先不管）；花换成复刻里的程序薄曲面花（五六种原型，实例化），Tripo 的花不用，草丛、大叶、灌木、碎石、鲸背石可以用（换透光材质和我们的颜色）；太阳挪到前进方向的前上方（逆光）；机位改低（`flowers` 镜头高约 0.35 米在花丛里略仰，是最重要的一张；`start`、`follow` 降到约 1 米；`ridge`、`edge` 低机位）；四个地面机位都加近黑的墨绿叶和深红花苞压住下沿，比复刻还暗一点；`back`、`wide`、`dawn` 这一趟不做。可能抽公共模块 `Tools/blender/desert/backlit_kit.py`。输出在新文件夹 `Logs/previews/alpine_backlit/`（`backlit_{flowers,start,follow,ridge,edge}.png`、`compare_flowers.jpg`、`sheet.jpg`），场景另存 `../blender_desert/alpine_backlit.blend`。**交回来主管自己看、自己调，满意了才给 Roma。**
- **（11-19）大场景的逆光版第一趟交回来了，我看了 `Logs/previews/alpine_backlit/sheet.jpg`：近景的光影搬过来了（花瓣透光、叠层、暗的下沿），是大场景到现在最好的一版；没给 Roma，已退回同一个子 agent（第一次退回）。**
  - 新文件 `Tools/blender/desert/backlit_kit.py`（复刻的花、茎、花苞、近叶、草丛和 Cycles 材质的分支；色档等从网格属性读，实例化后还在；`study_backlit.py` 没动，两份代码）。`scene_alpine.py` 加了 `ENGINE`（默认 cycles）和一组 `BL_*` 参数：`BL_SUN`（方位 6°、仰角 36°）、`BL_SKY`、`BL_AIR`（合成器里按深度加空气）、`BL_FOG`（关着）、`BL_CLOUD`（云用 light linking 自投影，不挡谷底）、`BL_RIM`、`BL_GROUND`、`BL_CAMS`（五个低机位；`flowers` 是 `free` 机位，镜头高 0.35 米）、`BL_FLOWERS`（六种原型）、`BL_TUFTS`、`BL_SCATTER*`、`BL_FRAME`、`CY`。约 3.3 万个实例，384 采样每张 17 到 20 秒。场景 `../blender_desert/alpine_backlit.blend`。
  - Tripo 模型：鲸背石、碎石、灌木接进去了（不确定画面里看得见）；草丛和大叶是闭合的厚壳，没用，用的是程序薄片。
  - 退回要改的：远山是灰色剪纸（太阳改成侧逆光 30 到 40°、山的固有色和受光面回来、近处少加空气、雪山认得出）；草甸里没有成片的花；草是均匀的中绿，没有大块明暗；谷底贴地的发光空气；云过曝像贴纸；五张的前景框一模一样；茎像竹林。
- **（11-19）大场景逆光版第二趟（r1 到 r6）交回来。`start` 和 `flowers` 两张我满意了，已给 Roma：`Docs/shots/desert/compare_20261119_scene.jpg`（左起点、右花海低机位；单张 `current_alpine_start.png`、`current_alpine_flowers.png`）。等他看。** `follow`、`ridge`、`edge` 三张不满意，没给他，第三趟在改（同一个 agent，第二次退回；再不行主管自己改）。
  - 第二趟改的要点：太阳方位 6° → 35°（侧逆光，试过 28/35/42）；山的固有色回来（`BL_TONE`，按 `LAYER_TONES` 着色，背光色只混 0.25）；雪线降到 470 米；远处背光面加冷色补光；空气改在着色器里做（`backlit_kit.AIR`，1.5 公里内不加）；花按 `FLOWERS_GROUND` 遮罩成片铺（每平方米 7 朵）；每机位两三张只投影的云影片（`BL_SHADE_CARDS`，Cycles 下真的投影）；草的疏密高矮按噪声变；低处的黄绿辉光在着色器里只对接近水平、朝太阳的镜头射线加（`HAZE`）；积云关自投影、去掉画的亮边；每个机位的前景各摆各的；茎变细、略弯、有暗段。约 4.4 万实例，每张 17 到 19 秒。
  - 第三趟要修：`follow` 下半张是黑的草；`ridge`、`edge` 的云海是平的灰白（要一垄垄的云团）、崖角上没花、右侧山坡是一块平的浅绿、`edge` 里云海只剩一条；陡处露出暖的岩石。`start`、`flowers` 的参数不许动。
- **（11-19）Roma 看了 `start` 和 `flowers` 两张：「这张看起来不错」「草是对的」。新要求：山脉要设计、要很有细节、要配合光影说话；山是远景，要考虑优化；云朵要做好；整个画面的细节都完善。** 原话在 `TASTE.md` 第 1 节最后一行。**草的做法定了，不再改。** 他没回低机位是特定时刻还是一直这么低。
- **同一个子 agent 的优先级已改（消息已发，它手上的 `follow`、`ridge`、`edge` 那一趟先停）**：
  - 山：形（主峰、肩膀、分叉的山脊和沟谷、陡崖和台地）；表面（成块的岩面和层理、顺沟流下来的雪、碎石扇、往上爬的草、岩石露头）；山脊投在相邻坡上的大块影子；受光和背光两大块。
  - 优化：先做高精度版，再做「游戏版」（低模加烘焙的固有色和法线贴图；预算：两侧山壁各 ≤1.5 万面、中景山脊各约 5000、山岛和雪山各 2000 到 4000、远景合计 ≤10 万面），同镜头并排 `mountains_hi_vs_game.jpg`、`budget.txt`；云同理 `clouds_hi_vs_game.jpg`。烘焙产物放 `../blender_desert/bake/`。不许用 Tripo。
  - 云：积云要有大形、平底、明暗块面、薄边透亮；云海一垄垄；山腰的云带。白塔要一眼看得见。
  - 新机位 `vista`（`start` 的位置、约 50 毫米，只看山、云、塔）；重渲 `start`、`flowers`（前景不许变）、`edge`。至少五轮，`sheet_r<N>.jpg`。
  - `follow`、`ridge` 两张排在后面。
- **（11-19）山和云的程序化版本（r8 到 r14）交回来，我不满意，没给 Roma**：`Logs/previews/alpine_backlit/backlit_vista.png`、`backlit_start.png`。山有了分叉的山脊和沟，但整体发灰发闷，近处的山是暗紫和锈红的色块，雪山认不出受光背光；云是灰的气球；`start` 的背景比批准的那版（`ref_start_r6.png`）更差。子 agent 自己也这么判断。可留用的成果：`Tools/blender/desert/bake_far.py`（把远景切成 51 块、减面到合计 10.0 万面、烘固有色和法线；云 4.6 万面；`--set MOUNTAIN_LOD='game'` 切换；产物在 `../blender_desert/bake/`，预算 `Logs/previews/alpine_backlit/budget.txt`）；`vista` 里游戏版和高精度版几乎看不出差别，说明「低模加烘焙贴图」这条路是通的。它对投影的建议：远景的山脊投影只能烘，用 RGB 三个通道存清晨、中段、上午三个太阳位置。
- **换做法（同一件事程序化做了两趟不行）：远山和云用「画」的。** 我试了让图像模型在我们的渲图上只重画远景（山、云、天、塔），前景不动：`../../01_source/generated/scenes/desert/matte_test/`（`start_a_faithful.jpg` 前景几乎原样保住、山和云画得好；`start_b_grander.jpg` 更宏伟、有云海，但前景被改了；`vista_c_mountains_only.jpg` 没看），批量文件 `Tools/concepts/desert_matte_test.json`，3 张约 0.4 美元（事后才报给 Roma）。**已把 A、B 并排给 Roma：`matte_test/sheet_a_b.jpg`，等他定。**
  - 设想的落地：Blender 里只渲远景（没有前景植物），让模型照着轮廓重画成厚涂；再从那个视点投影回低模的远山网格上当贴图（云画在天幕上，云海单独一层）。玩家只走 400 米，山在 1 到 10 公里外，一个视点的投影够用。清晨和上午各画一套做过渡。这样远景的面数和贴图都很省，细节是画出来的。还没试投影这一步。
- **（11-19）Roma：「B，继续出图吧」。** 远山和云按 `matte_test/start_b_grander.jpg` 的方向（更宏伟、一重重、远处有云海），远景用画的做法他同意了，预算约 2 美元。记在 `TASTE.md` 第 1 节最后一行和 `DECISIONS_LOG` 57。
- **正在跑（新的 Opus 子 agent）：把画出来的远景接进场景。** `scene_alpine.py` 加 `FAR_MODE`（`'geo'` 程序远景 / `'matte'` 画的背景）；先渲只有远景的画布，让图像模型照 B 重画（没有前景、塔是光滑的白柱、没有签名），再接回场景（投影回低模，或者拆成天幕、弧形面片、近处山壁几层，由它选并验证）；近处的云海保留几何。**出图上限 12 张（2K 不超过 4 张），约 2.2 美元。** 只做上午这一个光。输出：画和画布在 `../../01_source/generated/scenes/desert/matte/`，贴图在 `../blender_desert/matte/`，渲图在 `Logs/previews/alpine_matte/`（`backlit_{start,flowers,edge,follow,ridge,vista}.png`、`sheet.jpg`、`compare_start.jpg`、`compare_edge.jpg`、`matte_budget.txt`），场景 `../blender_desert/alpine_matte.blend`。前景必须和 `Logs/previews/alpine_backlit/ref_start_r6.png`、`ref_flowers_r6.png` 一致。**交回来主管自己看，满意才给 Roma。**
- **（11-19）画的远景接进场景了（`FAR_MODE='matte'`），我看了 `start`、`edge`、`vista` 三张：`edge` 我满意，`start` 基本满意，已把这两张给 Roma：`Docs/shots/desert/compare_20261119_matte.jpg`（单张 `current_alpine_start.png`、`current_alpine_edge.png`）。等他看。** `vista`（50 毫米）偏软、塔压在画的雪峰前面，没给他；`flowers`、`follow`、`ridge` 和 8 张沿路线的检查图我还没逐张看。
  - 做法（子 agent）：三个固定视点（起点 s、路线中段 m、崖尖 e，14 毫米，2752×1536）各画一张，从视点投影回地形，只对相机光线生效，所以前景受的光和影子不变（前景和批准版的差是噪声水平）；6.5 到 8 公里以外全给天幕；后两张是在前一张已经投上去的画布上续画的。新脚本 `Tools/blender/desert/far_matte.py`、`matte_prep.py`（抠天、出 RGBA 贴图和天幕）。流程：`--canvas s,e` 渲画布 → 出图 → `matte_prep.py` → `--set FAR_MODE=matte` 渲图；`--walk N` 出沿路线的检查机位。场景 `../blender_desert/alpine_matte.blend`，贴图 `../blender_desert/matte/`，画和画布 `../../01_source/generated/scenes/desert/matte/`。
  - 花费：5 张（1K 一张、2K 四张），约 1.09 美元（上限 2.2）。加上试的 3 张，画远景这件事累计约 1.5 美元。
  - 预算（`Logs/previews/alpine_matte/matte_budget.txt`）：贴图 4 张 2752×1536 共 16.9 Mpx（程序版 51 Mpx）；远景几何估约 2 万三角形（程序版 14.6 万；这个数是估的）。
  - **没解决的**：① 三个视点都朝前，回头看是程序的山和天，游戏里镜头能转 360°，至少还要一张朝后的画；② `start` 看不到方向图 B 左边那堵大岩壁，远山整体偏淡偏蓝，要像 B 得把近处山壁的几何挪近加高（会碰植物撒点读的地形）；③ 塔是几何，会站在画出来的雪峰前面；④ 右侧大山朝我们的面在画里是受光的暖色，和太阳方向不符（B 就是这么画的）；⑤ 路线约 150 米处的空谷底有一片偏紫的地，被花草盖着；⑥ 画的峰一半在地形上一半在天幕上，走 400 米会错开几到十几个像素，没做逐帧检查；⑦ 只有上午一个光；⑧ 游戏里怎么实现（顶点权重加三张投影贴图加天幕）只是设想。
- **（11-19）Roma 看了画的远景那两张：「建模型啊，建了模型我才能知道真正的效果，直接搭 Blender 吧」；草矮一点、花矮一点（挡住了很多景）。** 记在 `TASTE.md` 第 1 节最后一行。他没评远景好不好；「贴一张画」他不当作真的效果。
- **正在跑（同一个子 agent，接着做）：山做成真的模型。**
  - 草降到约 0.6 倍高，花头 0.2 到 0.5 米为主；走路机位里花草不许盖过地平线上的山脚；`flowers` 低机位是特例。前景不再要求和 r6 一致，但配比、颜色、透光、草的质感不变。
  - 山按方向图 B 的布局建成几何：两侧的大山壁挪近加高压进画面；中景交错的山脊扎进云里；谷的远端一片云海；隔着云海一列更高的雪山（几何，不是天幕）；云里的山岛。形用 r8 到 r14 的生成办法。取消「6.5 公里以外全给天幕」。路线、可走的谷底和崖角、云面高度不动。
  - 上色：多个视点（往前 s、m、e，加往回、往侧）渲画布、照 B 重画、投影，再**烘成每座山自己的 UV 贴图**，没被看到的面用程序着色或邻近色填；`MOUNTAIN_SHADE='painted'|'lit'` 开关。塔放回雪山列后面。云海是几何；积云做几何壳加烘的画，实在像气球就留在天幕的画里。
  - 出图上限：这一趟最多再 5 张，累计不超过 2.3 美元。
  - 输出 `Logs/previews/alpine_model/`：六个机位加 `turn_back.png`、`turn_side.png`、`overview.png`、`start_lit.png`、`sheet.jpg`、`compare_start.jpg`、`model_budget.txt`、`reopen_check.png`。**场景 `../blender_desert/alpine_model.blend` 是给 Roma 自己打开看的**（贴图打包、相机起好名字、植物都显示、不靠脚本就能看）。
- **（11-19）山的模型那一趟没做完就交回来了：烘焙跑到一半被系统以内存不足停掉。我看了 `Logs/previews/alpine_model/r8/sheet.jpg`（48 采样的投影版检查图）：山成立了，是到现在最好的（左边的大岩壁、中间的雪山列、`edge` 的云海、`overview` 的整片山）；但前景变暗了（草几乎是黑的、花又小又稀），没给 Roma，已让同一个 agent 接着做。**
  - 已做完：草 0.6 倍高、花头 0.2 到 0.5 米（`flower_pow`、`grow` 等）；`NEAR_WALLS`（两堵近处大山壁）、`NEAR_CLEAR`；雪山列加高到 2600 到 3700 米；新机位 `BL_TURN`（`turn_back`、`turn_side`、`overview`）；四个视点的画（s 起点、e 崖尖、k 中段回头、o 高处俯瞰）投影到新几何，天际线对齐到 0 到 12 像素；`far_matte.py` 支持 6 个视点、按「足迹」选投影、取消天幕接管；新脚本 `Tools/blender/desert/model_bake.py`（`MOUNTAIN_LOD='model'`，按 owner 切块、减面、展 UV、EMIT 烘焙；`MOUNTAIN_SHADE='painted'|'lit'`）。面数约 35 万三角形（两侧山壁各 4 万，雪山 5 块各 2 万等），还没压。
  - 花费：这一趟 5 张 2K 约 1.20 美元，画远景两趟累计 10 张约 2.29 美元，**报的上限用到头了，不能再出图**（加上最早试的 3 张，远景这件事约 2.7 美元）。画和画布在 `../../01_source/generated/scenes/desert/model/`。
  - 接着做的：① 先查前景为什么变暗（我猜新的近山壁把谷底挡在影子里，或者自发光的山不再给谷里反弹光），修到和 `ref_start_r6.png` 一样亮；花的密度和花头大小回来，高度保持矮；② 烘焙拆成只烘不渲和读贴图渲两趟，改 UV 展法，解决 `turn_side` 的拉花和 `follow` 的接缝线；③ 出正式图、`alpine_model.blend` 和重开检查；④ 云海从 `start` 看不到（被 f≈0.27 的小坡挡住），不改路线，试抬一点镜头或者让谷口的云更鼓。
- **（11-19）山的模型做完了，我看了 `Logs/previews/alpine_model/sheet.jpg` 和 `backlit_start.png`，六张满意，已给 Roma：`Docs/shots/desert/compare_20261119_model.jpg`（起点、草甸、崖角、崖尖、远山、俯看；单张 `current_alpine_<机位>.png`）。场景文件 `../blender_desert/alpine_model.blend`（112 MB，九台命名的相机，贴图打包，重开检查通过）也告诉他了。等他看。** `turn_side`（往侧面看）不满意，没放进拼图，但在场景文件里他转过去会看到，已如实告诉他。
  - 前景变暗的原因不是山影（`--sun-check` 沿路线 60 个点 0 个在影子里），是草变矮以后镜头看到了专门压暗的地面。改了：草缩放 0.55 到 1.0、密度 7 → 11/㎡、草下地面提亮到 (0.26,0.40,0.13)；花头横向放大 1.45（`head_k`）、密度加大。`start` 下半张亮度 0.271（批准版 0.261）。
  - 烘焙：先 `--no-render --set PLANTS=0` 单独烘（每块山只裁自己范围的源地形，烘完就释放；56 块 91 秒），再读贴图渲。UV 不用 smart project：近处分三张图块（顶视加两侧），远山一律从上往下投影。没被视点看到的面用画里的调色板填。`MATTE.res`：某视点在一个面上的贴图像素比从路线上看粗 4 到 8 倍就不用它（解决了拉花，但 `turn_side` 那面墙因此只剩成块的调色板色）。
  - 预算（`Logs/previews/alpine_model/model_budget.txt`）：44.7 万三角形、56 张贴图 195.6 Mpx。**这是求好看的版本，没有为游戏压过**；进 Unity 前要减面、并图集。
  - **（11-19 晚）Roma 看了：「大概对」，远山特写和俯看两张不错；「草黑的部分很多，有点渣渣的、很硬」，让先改草。已改并给他看 `Docs/shots/desert/compare_20261119_grass.jpg`（左改前右改后），等他看。** 我自己调的，都写成了默认值：`backlit_kit.py` 的 `BLADE`（草脚从近黑改深绿、`foot_amt` 0.85→0.45、`foot_len` 0.55→0.4、`shadow_pass` 0.22→0.75、`tip_amt` 0.6→0.35）；`scene_alpine.py` 的 `BL_TUFTS`（叶宽约 ×1.6、每丛少两三片）、`BL_SCATTER`（`near_grass` 11→26、`grass_patch` 保留 0.55→0.85、`grass_short` 0.35→0.7、`grass_tall` 下限 0.55→0.8）、`BL_GROUND`（地面再提亮、`ao` 0.6→0.15）、Lulu 周围只清花不清草、`edge` 不再单独用稀的草、Tripo 灌木关掉（`SHRUBS.per_shot=0`）。渲图命令：`--set MOUNTAIN_LOD=model --set MODEL.bake=0 --shots <机位>`，约 80 秒一轮。`alpine_model.blend` 已按新草重存。试图在 `Logs/previews/alpine_grass/`（可清）。另：花和草的独立资产包导给他发同事了，`../../01_source/generated/assets/plant_alpine_backlit_kit/`（脚本 `Tools/blender/desert/export_flower_kit.py`；注意这个包是改草之前导的，要新草得重跑一遍）。
  - **（11-19 更晚）上一条的草被否：「依然不对……慢慢融入成同一个颜色……很软……你现在这个很硬很尖」，参考图存成 `Docs/art/reference/target_desert_grass_soft.png`。已改成「草是一片颜色」的做法并给他看（覆盖了 `compare_20261119_grass.jpg`，六个机位），等他看。** 做法：`BLADE` 新键 `ground`/`ground2`/`ground_len=0.8`/`ground_emit=0.75`（每片草下面八成变成地面的颜色，七成五是不受光的固有色）、`tip_fade`（草尖淡出）；地面近处用同一组颜色和同一张慢噪声（`BL_GROUND.as_grass`）；`BL_GRASS_SHADOW=0`（草不投影）；`BL_FRAME_STRIP=0`（走路机位底下那排深色尖叶去掉，`flowers` 低机位的暗框没动）。上一条里的密度、叶宽等改动都留着。`alpine_model.blend` 已重存。
  - **（11-19 再晚）他说只有远山特写那张对，宽镜头三张「很稀疏……要找一个平衡」。已加密并给他看（又覆盖了 `compare_20261119_grass.jpg`），等他看。** 默认值：`BL_SCATTER.near_grass` 26→60、新键 `far_grass_k=3.0`；`BLADE.ground_len` 0.8→0.55、`ground`/`ground2` 加深。起点一个机位约 4.8 万丛草，渲一张约 10 秒；**这个密度没有为游戏考虑过**。
  - **（11-19 夜）草通过了：「对！！！就是这个效果！」** 做法七条记在 `TASTE.md` 第 1 节最后一行（他要求记的，是全片草的标准做法）。通过的图 `Docs/shots/desert/approved_20261119_{vista,start,follow,edge}.png`。还没做的：花海低机位的暗框要不要改软（问了，没答）；侧面岩壁；进游戏时草的做法。
  - **（11-19 夜）花海低机位的暗框改软了（他说「改」），给他看了 `Docs/shots/desert/current_alpine_flowers.png`，等他看。** `BL_FRAME_SOFT`（`leaf_light=0.9`：近处大叶子从近黑改成受光的绿；`bud_shade=0.1`）、`TULIP.variant` 1.0→0.6（花苞从深红改玫红）。`alpine_model.blend` 已重存。Blender 启动时崩过一次（访问冲突），原样重跑就好了。
  - **（11-19 夜）侧面岩壁补好了（Roma 说「开始吧」），我看了 `Logs/previews/alpine_model/sheet.jpg` 九张和改前改后的并排图，满意，已给他看 `Docs/shots/desert/compare_20261119_side.jpg`，等他看。** 子 agent 做的：`MATTE` 加三个视点 `l`（起点朝左）、`r`、`m2`（路线中段朝右、朝左），`views="s,e,k,l,r,m2,o"`，`matte_cam` 新参数 `side`；`far_matte.py` 加第三个权重属性 `mw3`（最多 9 个视点）；`model_bake.py` 的 `unwrap_charts` 改成五张图块（上加四个水平方向），这才是之前成块平面的真正原因（侧着朝的陡面 UV 被压成一条线）；`matte_prep.py` 把画布轮廓外 14 px 还给天，`follow`、`ridge` 天上那道细线没了。花费：3 张 2K 约 0.72 美元（报 0.7），远景这件事累计约 3.4 美元；批量文件 `Tools/concepts/desert_matte_r10.json`。`alpine_model.blend` 已重存，重开检查通过。**还差的**：`turn_side` 右边岩壁有一道细的浅色斜线（不确定是笔触还是接缝），侧面比正面软；往右转头时天上有一道斜的亮带（画的天幕和程序天的接缝，九个机位都没拍到）；崖尖附近往两侧看没验证；`turn_back` 右边有一块近黑的石头。
  - `MOUNTAIN_SHADE='lit'`（贴图当固有色再受光）比 `painted` 差：雪山变灰蓝、整体偏暗（`start_lit.png`）。
  - **还差的**：`turn_side` 的岩壁是成块的平面（要一张侧面视点的画，出图额度用完了，要问 Roma）；`follow`、`ridge` 天上有一道很淡的细线；云海从 `start` 看不到（被画面里的山嘴和山岛挡住，镜头已抬到 1.3 米）；草甸上 Tripo 的灌木和石头是近黑的团块；远山陡面的贴图偏软；Lulu 还是占位体；只有上午一个光；没逐帧走过路线；没进 Unity。
  - **（会话 B，11-19 晚，进行中）Roma 否了侧面岩壁**：「是生成的图片吗？这样不行……还不如你原来的模型里面的效果」（已记 `TASTE.md` 第 1 节末尾）。直接退回原来的程序山也不行（`Logs/previews/alpine_side_geo/`：光滑、Voronoi 色块、近黑）。正在让子 agent a05b22b209db7eaba 把近处山壁改成「形体上真的有岩层和沟 + 场景的光 + 程序材质」，参数集中在 `WALL`，渲图到 `Logs/previews/alpine_wall/`；远处雪山和云海仍用烘好的画。交回后主管看图调背光面的亮度，满意了再给 Roma。
  - **（会话 B，11-20 凌晨）近处山壁 Roma 通过（「没问题，开始 2 吧」）。沿路线环视查了一遍，正在搭清晨的光。**
    - 环视的办法：`--walk N --walk-yaw 0,60,...`（路线上 N 个点各转这些角度，无植物），图在 `Logs/previews/alpine_walk/`。
    - 已修并设成默认：草甸上近黑的石头（新 `BL_BOULDER`）；转头时远处地面深紫（`BL_GROUND.near_d=(250,700)`）；往右转头天上的斜亮带（`MATTE.sky_fade=0.3`）；崖尖回头看两侧的深灰蓝平面（原因：可走地面自己的陡坡面用的是地面材质，现在并进岩石，`WALL.floor_nz=0.6`）；岩檐毛边（`WALL.bump=1`、`lip_min=0.8`，好了一些）。`edge`、`ridge`、`start` 验证过没变（`Logs/previews/alpine_walk/f3/sheet.jpg`）。**这些改动之后 `alpine_model.blend` 还没重存。**
    - 还差：崖尖草地和岩石交界一圈小锯齿（`WALL.floor_subdiv=1` 理论能修，但渲染时内存不足被系统停过，保持 0；游戏里草会盖住）；崖尖旁很近的浅色岩壁仍像蜡；朝太阳方向右边山脚一片发白的黄绿雾（`K.HAZE`，无草时显眼，有草时待判断）。
    - **清晨（搭好并调过，等 Roma 看）**：目标图 `01_source/generated/scenes/desert/round_5/03_rerender_r4_02_blue_hour.jpg`（蓝调、无直射光、只有峰尖暖、谷里发光的雾）。开关 `--set BL_TIME=dawn`，参数 `scene_alpine.py` 的 `BL_DAWN`，实现在新文件 `Tools/blender/desert/dawn.py`（建材质前换太阳和天；建好后给所有自发光颜色统一染色、给每个材质套上按距离和高度的雾和峰尖暖光）。主管调过的值：天光更蓝更强（`light=1.8`）、`unlit_tint=(0.45,0.60,1.0)`、`unlit_desat=0.3`、`unlit_k=0.86`、`fog=0.75`、`peak_z=(1800,2700)`、`exposure=0.4`。八机位 `Docs/shots/desert/compare_20261120_dawn.jpg`，原图 `Logs/previews/alpine_dawn/`。还差：峰尖的暖光是几块橙色的斑，不是一整个被照亮的山头；草比目标图偏绿；塔在清晨是一条深蓝的线（应该是浅的）；清晨到白天之间怎么过渡没做。
    - **（11-20）Roma 看了清晨：「我觉得对的，但是增添一点点光影的层次感会更好……你需要尝试拆解」，并同意花一张图画清晨的雪山。** 层次的拆解和做法（`dawn.py` 的 `surface_group`，参数在 `BL_DAWN`）：① 一道很宽很柔的方向性天光（`sun=1.3`、`sun_angle=40`，方向同白天），给形体受光和背光，没有硬影子；② 环境天光压低（`light=1.3`），让①读得出来；③ 按距离的明度阶梯：40 到 400 米的东西（两侧山壁）往深蓝沉（`shade=0.42`，1.5 到 6 公里再放开），所以近处的山壁最深、远处的雪山更亮；④ 谷底一层低雾（`mist`，只在低处的面上，120 米起）；⑤ 远处的雾（原有的 `fog`）；⑥ 花逆着地平线的亮光（`back=1.6`）。试过的错：雾从 70 米就开始，近处山壁被洗成和天一样浅，层次反而没了（`Logs/previews/alpine_dawn/L1/`）；`shade=0.62` 时侧面和回头看的山壁成了没有岩层的平面（`L2/`）。**清晨的雪山画接好了（等 Roma 看）**：出了 1 张 2K（约 0.24 美元，`Tools/concepts/desert_matte_r11.json`，图在 `01_source/generated/scenes/desert/model/dawn/model_s_dawn_2k.jpg`，山脊线和白天的对得上），只烘了 `s` 视点看得见的 11 块（`range_17` 到 `21`、`island_11` 到 `16`）到 `../blender_desert/model/tex_dawn/`，清晨时这些块按覆盖度混清晨贴图和染色后的白天贴图（`DAWN_PAINT`、`model_bake.piece_material_dawn`）。`BL_DAWN.painted_dawn=0.5`（1.0 时雪山太亮太白像白天，0.5 时是蓝的山加干净的粉色峰顶，左缘没覆盖到的补丁也融进去了）。最终八机位 `Docs/shots/desert/compare_20261120_dawn.jpg`，原图 `Logs/previews/alpine_dawn/`。还差：暖光落在三四个峰顶，不是一两个；崖尖视点（`e`）没有清晨的画，`edge` 里山岛大部分是染色的白天画；塔在清晨是深蓝的线；草比目标图偏绿；清晨到白天的过渡没做；`matte_prep` 把检查图 `prep_s.jpg` 覆盖成了清晨版（不是贴图，无影响）。
    - 白天九机位已用这一轮的修复重渲（`Logs/previews/alpine_model/sheet.jpg`），**`alpine_model.blend` 已重存（白天的光；没重开检查）**。**内存紧，任何时候只跑一个 Blender。**
  - **（会话 B，11-20 凌晨 3 点起，无人值守到约 8 点）Roma：清晨「可以的」，「自跑循环，自己检查，跑到这个场景你认为满意为止……你可以生图（预算 5 美金）……aim for Unity 的场景」。** 我把这句当作允许会话 B 跑 Unity batchmode（每次跑之前先查没有别的 Unity 进程）；仍然不提交、不推送；不碰第一章现有的玩法、Z 范围和叙事（那些属于「先问」），所以做成**一个独立的 Unity 场景**，只放高山场景的画面。两路子 agent：① Blender 导出包 `../blender_desert/unity_export/`（`FORMAT.md`、`alpine_static.fbx`、`floor_collider.fbx`、`tex/`、`alpine_scene.json`、`floor_masks.png`、`plants.fbx`；脚本 `Tools/blender/desert/export_unity.py`；山壁和地面烘白天、清晨两张 COMBINED 贴图，空气和雾留给 Unity 着色器按距离做）；② Unity 侧（场景搭建、着色器、草花实例化、命令行截图）。做法见 DECISIONS_LOG 61。
    - **04:25 Unity 第一版通了**：场景 `Assets/Lulu/Scenes/91_AlpineLab.unity`，包 `Builds/LuluLab/LuluLab.exe`（`-alpine` 自己走，`T` 切白天/清晨；`-alpineshots "<绝对目录>" -alpine-time day|dawn`；`-alpinewalk`；`-alpine-tune "<json>"` 不出包就能调参）。全部说明在 `Docs/ALPINE_UNITY.md`。约 140 帧（1600×900）。截图 `Logs/run_20261120_alpine4/sheet.jpg`、环视 `alpine4walk/sheet.jpg`。我调过的值在 `Logs/alpine_tune_r1.json`（已让子 agent 写成默认）。Lulu 已是会话 C 换上的机器人。
    - 导出包第二版：近处 9 块山壁拆成 `_near/_mid/_far`（带真位移几何，72 个物体 146 万三角形）。第三轮在修：发皱和黑块（改成在部件自己的 UV 上自烘，不投影）、`_far` 贴图糊、崖角地面和岩石间透天的洞。
    - **（11-21）Roma：「把它正式接成正式的第一章」。最新的在这一条。** 他定的四条和我定的几条在 DECISIONS_LOG 64；叙事原件第一章已改成草甸版（备份 `00_admin/Lulu_Final_Narrative_before_2026-11-21.md`），`Docs/source/` 已同步，`TECH_PLAN.md` §3 已改。**会话 B 现在接管第一章，可以出 `Builds/Lulu/`**（出之前把旧包复制到 `Builds/Lulu_before_alpine/`）；会话 A、C 出包前先看一眼有没有 Unity 进程。两路子 agent 在跑：
      - ① Blender：崖角段崖壁换做法重做（新物体 `tip_block` = 原始未减面地形网格里不属于 floor 的面，不位移，按构造封闭；取代 `cliff_tip`、`cliff_curtain`），交付记在 `../blender_desert/unity_export/DELIVERED.txt`。
      - ② Unity：四个阶段。1 场景和导演脱离实验室（`BuildWasteland` 换成高山世界，场景名仍 `10_Wasteland`；`AlpineDirector` 不再占 `LuluCamera` 的覆盖槽、离开时恢复 `TimeOfDay` 和全局渲染设置、隐藏 Boot 的塔）；2 事件搬到路线上（`AlpineRoute`；石缝 s=45、橘色 s=46 右 6.5、可选区 s=30 左 28、片名 s=300；花路：开花遮罩，草甸的花清晨是花苞、走过才开，花海本来全开；干草绒球沿路线滚）；3 崖尖的跳（`Chapter1Wasteland.OnEnteredClouds` 是给同事降落的接入点；默认实现临时接到现在的第二章入口并隐藏草甸）；4 自动通关、探索、测试、出 `Builds/Lulu/`。进度它写在 `Docs/ALPINE_UNITY.md` 末尾「接入第一章 · 进度」。
      - **（11-21 稍后）Roma 再定三条**：① 章名改：叙事全文「荒原」→「草甸」（名字是我起的，他只说了「改」）、「绿痕」→「花路」，原件和 `Docs/source/` 已改（一次性脚本 `Tools/diag/rename_ch1_meadow.py`）；代码里的名字（`10_Wasteland`、`Chapter1Wasteland`、枚举 `Wasteland`）不改。② 干草绒球用 Tripo 生成（「好，请用我的 tripo」）：第三个子 agent 在做 `prop_fluffball`（设定图 4 张 1K → Tripo → `Assets/Art/Generated/prop/prop_fluffball_v1.fbx`，轴心在球心），这一批报的是出图 ≤ 0.6 美元、Tripo ≤ 80 点（余额 1670）。③ 下一个场景是什么、落在哪：「我正在整理这个部分」，等他。
      - **（11-21 再后）Roma 给了下一个场景**：下一章专注溪流，**由他新开的另一个 Claude Code 会话做**。离开崖尖的方式：Lulu 抱着一朵大花缓缓降落（同事在做动作，视频 `../../01_source/f59a77453d05e093ba987f43ef110fb9.mp4`，抽帧 `Logs/previews/descent_ref/sheet.jpg`），落进溪流、沉下去一点，花也慢慢沉进水里（Lulu 会看见），从水下看到船的底面（参考图 `../../01_source/reference-for-claude/river/1b917868977b6603f7b81cb6e6854cc4.jpg`），玩家朝船游去。**第一章这边的分界（给新会话）**：第一章做到「抱着花降进云里、云盖满画面」，然后调 `Chapter1Wasteland.OnEnteredClouds`，交出 `DescentHandoff`（Lulu、花、下降速度；花不销毁）；溪流场景接上之前临时落到现在的第二章入口。接入点和参数在 `Docs/ALPINE_UNITY.md`。DECISIONS_LOG 65。
    - **（11-21，掉盘之后）现在的状态，最新的在这一条**：
      - 11-21 02:59 D 盘掉线（见 `CLAUDE.md`「磁盘负载」）。恢复后查过：`git fsck --no-dangling` 干净，工作区完整，掉盘前写的文档没有截断。`Logs` 当时 21 GB，已清到约 5 GB（`Tools/clean_logs.py` 加了 `--older N`：N 天没写过的运行目录和预览子目录也删；河 11-12 到 11-16 的过程记录都清了，要看的在 `Docs/shots/river/`）。
      - **第一章已接成正式的第一章，能从标题走完五章**（`Logs/run_20261121_alpine_full3`：`route complete`，第一章 5.3 分钟，1080p 平均约 100 帧；EditMode 测试上一轮 18/18）。旧的正式包在 `Builds/Lulu_before_alpine/`。记录截图 `Docs/shots/desert/current_ch1_*.png`，联系表 `Docs/shots/desert_flow.jpg`。
      - 已做完并看过的：场景替换（`SceneBuilder.Chapter1.cs`，`AlpineDirector.chapterMode`，`LuluCamera.basePoseOverride`）；事件都在路线上（`AlpineRoute`，参数表 `Ch1Params`，可用 `unity.ch1.*` 覆盖）；花路（`AlpineBloom`，草甸的花清晨是合着的尖苞，走过处花开）；干草绒球 `prop_fluffball`（Tripo v2）；崖尖的大花 `plant_alpine_parasol` 和抱花降落；给溪流会话的接入点（`OnEnteredClouds`、`DescentHandoff`、Animator 状态 `Parasol_Grab` / `Parasol_Descend`、挂点 `ParasolGrip`）。清晨「比批准图暗」是我看错了（拿调音特写和远景比），同机位只差约 3%，不用改。
      - **正在跑（Unity 子 agent，第三轮，串行）**：降落镜头三拍、绒球去掉虚线边、一处 1.3 秒卡顿的预热，然后 `ch1_r4`、`fluff8`、`full4`、测试。写好并出过包，但掉盘前没看过图。
      - **排在它后面（Blender 子 agent，还没重新开始）**：崖尖崖壁 `tip_block`。新做法成立（草边尖牙没了、区域内射线零漏），但它和旧的位移岩壁的交界线（s=250）正好落在崖尖回头看的视野里，有一片乱；下一步把交界挪到 s=150、`tip_block_l` 拆成两张 4096。它掉盘前最后生成的 s=150 版（`Logs/previews/alpine_export/split_pieces.blend`、pkg_test 里的 fbx）按规则作废，从 `split_pieces_fade250.blend` 之前的备份重做。导出包 `unity_export/` 没被动过，还是 11-20 07:01 那版。
      - **工作区攒了很多没提交的改动**（第一章整套代码、场景、约 400 MB 贴图、文档），已提醒 Roma 该提交了。
    - **06:40 收工状态（11-20，实验场景，等 Roma 看）**：
      - **怎么看**：`Builds/LuluLab/LuluLab.exe -alpine`（WASD、Shift 小跑、鼠标转镜头、`T` 手动切清晨/白天、`F9` 截图到 `Logs/alpine_manual/`）。说明和全部参数在 `Docs/ALPINE_UNITY.md`。截图记录：`Docs/shots/desert/current_unity_<机位>.png`、`current_unity_dawn_start/edge.png`，并排图 `Docs/shots/desert/compare_20261120_unity.jpg`（上 Blender、下 Unity），沿路线走一遍 `Docs/shots/desert_flow.jpg`。过程图：最终包（07:05 出的）拍的是 `Logs/run_20261120_alpine16/`、`alpine16tip/`；环视和自动走是 `alpine13walk/`、`alpine13fly/`（内容相同的前一个包）。06:36 之后多做的一轮崖角修补（双层帘子、统一法线）反而更差，已整体退回，`alpine14*`、`alpine15*` 是那段的坏图，不要参考。
      - **做到的**：独立场景 `91_AlpineLab`；79 块静态网格（约 150 万三角形，贴图 389 MB）不受光显示烘好的白天/清晨光；空气、清晨的峰尖暖光/压暗/低雾/远雾在着色器里；草和花实例化（逆光透亮、风、云影、最远 260 米，再远是地面上画的草）；真的 Lulu（会话 C 的机器人）用低机位跟随镜头从起点走到崖尖，清晨随路线变白天；1600×900 约 120 帧（自动走平均 8.3 ms），卡住/掉落/穿地 0。
      - **已知问题**：崖尖往回看两侧崖面贴图像泥面、没有岩层，左侧一个小白洞、右侧一条细白缝，草边一圈尖牙（修过三轮没修干净，下次要重做这一段的崖壁几何）；崖尖右侧云海盖在一个山包上有条纹；`turn_side` 左边雪山偏糊、有几条弯线、一个透天小三角；`wall_L/R` 一公里外偏糊；近处岩壁贴地一段没有岩层；自动走偶尔有一帧 60 ms 左右（可能是截图写盘）；石头默认关；Lulu 清晨略暖；**真人键鼠没人试过**；没有这个场景的声音；没有收集音符等玩法。
      - **没碰的（都要 Roma 定）**：第一章现有的 `10_Wasteland`、玩法、Z 范围、叙事（荒原 → 草甸、终点悬崖、跳下去进第二幕）；把这个场景接成正式的第一章属于改叙事和架构。
      - **重跑导出**：`bash Tools/cli/blender.sh --python Tools/blender/desert/scene_alpine.py -- --out "<绝对>/Logs/previews/alpine_export" --no-render --set PLANTS=0 --set MOUNTAIN_LOD=model --set MODEL.bake=0 [--set BL_TIME=dawn] --export-unity "<绝对>/blender_desert/unity_export" --export-step "<步骤>"`；顺序：`static,plants,masks,json,tex` → `split` → `round3` → `fixseam` → `tip5` → `curtain` → `selfbake_day` + `unsplit_day` + `bake_day:floor` → `static2` → `leaks` → 清晨单独一趟 `selfbake_dawn,unsplit_dawn` + `bake_dawn:floor`。一次只开一个 Blender。从 FBX 恢复过的 28 个 near/mid 部件不能单独重烘（丢了未位移坐标），要重烘得从 `split` 重做。然后 Unity：`BuildAlpine`（导入）→ `BuildTools.BuildAlpine`（出包）。
      - **Unity 排队**：会话 C 换 Lulu 模型时两边错开用过 Unity，没冲突；我这边每次跑之前都查过没有 Unity 进程。会话 B 仍然没提交、没推送：`Assets/` 下新增了 `Assets/Art/Alpine/`、`Assets/Lulu/Resources/Alpine/`、`Resources/Materials/Alpine/`、`Scenes/91_AlpineLab.unity`、`Alpine*` 脚本和着色器，改了 `BuildTools.cs`（加 `BuildAlpine`）和 `TimeOfDay.cs`（加 `external` 开关，默认关）；提交前要给 `Assets/Art/Alpine/` 的大文件确认 LFS 规则。
      - **花费**：这一夜没出图、没用 Tripo（预算 5 美元没动）。
    - **05:35 状态（旧）**：Unity 里已能用真的 Lulu 和跟随镜头从起点走到崖尖（`-alpinefly "<目录>"` 自动走并截图、统计帧时间：平均约 100 帧，卡住/掉落/穿地都是 0）；跟随镜头用 `LuluCamera.SetOverride` 叠成 Blender 批准的低机位（身后 7 米、高 1.2 米、仰 3°，最后 40 米抬到 edge 机位）；清晨随路线进度变白天（30→170 米）；远处地面有程序草层、草画到 260 米、云影层、塔加粗变白、掉崖兜底。石头（Tripo 的 boulder）是光滑白包，默认关了。导出包做到第五轮（自烘、按距离拆 near/mid/far/far2、崖角换成规则裙边）。**还没好的：崖角段往回看右侧有一个透天拱洞和一排绿色尖牙（第六轮在按「裙边顶行复用 floor 边界顶点」重做）；`turn_side` 左边未拆的块上有弯曲细线；`wall_*_far2` 偏糊。** 最新截图看 `Logs/run_20261120_alpine9*/sheet.jpg`（下一组是 `alpine10*`）。
    - Unity 第二轮在做：草铺不到的地面是平的亮绿（加程序草层、草画到 260 米）、塔看不见、贴镜头的草叶、顺光的草太平（加云影层）、Lulu 清晨偏暖。
  - **（会话 B，11-19 深夜）Roma：「方向是对的，我们可以继续了。」之后又调了一轮（已通过，见上一条）**：岩层改成硬台阶（`ledge_rise=0.12`、`ledge_lip=0.03`、`amp=(7,1.8)`），沟 `gully=(34,360)`、`gully_sharp=0.88`、`amp_gully=3`；背光 `emit=0.14`、`fill=0.2`、`shade_tint=(0.34,0.38,0.95)`；雪只留高处朝上的大面（`snow_z=190`、`snow_nz=(0.42,0.66)`，岩檐和沟里的雪关掉，开着是蚯蚓状的白线）；岩色第三档改灰；**范围扩到 `kinds=nearwall,wall,spur,side,back,land`、`reach=2500`**（25 块，约 67 万三角形的源网格），所以往侧面和往回看已经没有画的山，远处雪山列、山岛、云海仍是画。九机位 `Docs/shots/desert/compare_20261119_wall.jpg`，`alpine_model.blend` 已重存（没重开检查）。还差：`turn_side` 左边山脚草坡仍是一团软的绿、左边山上的雪有点像糖霜；`turn_back` 右边近黑的石头；`overview` 左下角变成一团起伏的雪（不是游戏机位）；真岩石和画的远山的交界只看了九个机位；没为游戏减面。下面一条是上一轮的记录。
  - **（会话 B，11-19 夜）近处山壁改成真模型了，等 Roma 看**：新模块 `Tools/blender/desert/wall_rock.py`，参数 `scene_alpine.py` 的 `WALL`（`WALL.on=0` 回到画的版本，这个分支没单独渲过）。九块近处山壁（wall_L/R、nearwall_0/1、spur_1 到 5，离路线 26 到 518 米）取烘焙前的高精度地形（约 49 万三角形），Cycles 自适应细分加真位移做岩层台阶、沟、扶壁；材质是世界坐标的程序色，吃场景的光，无图片。主管调过的值：`amp=(6,1.6)`、`ledge_rise=0.3`、`ledge_lip=0.06`、`amp_gully=4`、`amp_buttress=5`、`steep_nz=(0.6,0.88)`、`gentle_k=0.2`、`emit=0.2`、`fill=0.28`、`shade_tint=(0.40,0.44,0.95)`、岩色调浅。九机位渲在 `Logs/previews/alpine_model/`，对比图 `Docs/shots/desert/compare_20261119_wall.jpg`，`alpine_model.blend` 已重存（没重开检查）。**还差的**：山壁形体仍偏软；`turn_side` 左上角还有两块画的山（橙色、一块白），和新岩石不是一个质感；`turn_side` 左边山脚的草坡是一团糊的绿；`turn_back` 左下一块橙色的画和右边的近黑石头；`start`、`follow` 左崖比通过的那版暗、没有雪痕（Roma 还没看过这个变化）；没为游戏减面。
- 下一步（第 1 轮时写的）：Roma 打分 → 按他的话出下一轮（1K）→ 定锚点图 → 列资产清单报价（干草、枯灌木、风滚草、裂石、石缝的石板、柏树等，都要生成）→ Blender 搭场景。**进 Unity 之前先问 Roma 怎么排队。**

**2026-11-14 · 河，按新流程重新开始：第 1 步审视完，第 2 步出了第 1 轮概念图（等 Roma 打分）**

- Roma：「开始做溪流的场景。目前荷叶的感觉是对的，应当保留。」已记进 `TASTE.md`。
- 第 1 步的结论（看的是 Blender 第四版 `Docs/shots/river/current_*.png`；游戏里的那一版 Roma 11-12 已经否了，没有再出包）：**荷叶保留，其余局部重做**。不合格的：泥岸是一条红褐到绿的渐变带（自评第 6、8 项）；石头是蓝紫色的大圆包（第 2 项，也是他否过的「圆包」）；中远处的荷花有折角；光点是散落的菱形小点（第 7 项，0 分）；光柱是方块；船道上浮叶太满；荷花、石头、香蒲、船都是手搓的，按规则要换成生成的资产。
- 这个场景没有锚点图，所以先走第 2 步。第 1 轮 8 张在 `../../01_source/generated/scenes/river/round_1/`（`sheet.jpg`、`scores.md`，批量文件 `Tools/concepts/river_round1.json`）。每张都带了 Blender 第四版的渲图当参考，为的是保住荷叶。8 张我都逐张看了，自评写在 `scores.md`。
- 这一轮出的是 2K；出图之后规则改成打分图一律 1K，下一轮起照做。
- 花费：8 张 Nano Banana Pro 2K，按公开单价估约 1.1 美元（报的是 2 美元以内）。**实际账单没有核对。**
- Roma 看了第 1 轮：「1、3、5 相对来说是对的，别的都不对。然后荷叶都不对……稍微来说 4 比较符合那个形态」。已记进 `TASTE.md` 第 1、6 节（我高估了两张暗的图，低估了黄绿到蓝的那张）。
- 第 2 轮 8 张（1K）在 `../../01_source/generated/scenes/river/round_2/`，批量文件 `Tools/concepts/river_round2.json`，只试「把荷叶换回 Blender 场景里的形态」。8 张都看了，自评在 `scores.md`，我推荐 06、04。**等 Roma 打分。** 学到的：让模型在已有的画上「只换叶子」换不动；让它在 Blender 渲图上重画、叶子不动，才保得住叶子。
- **Roma 看了第 2 轮：「7 很对味，这种扁平感，反倒让这个画风变得非常特殊，我非常喜欢」。** 07 出了 2K，和 1K 对过没走样，存成 `Docs/art/reference/target_river_final.png`：河的目标图和锚点图。已记进 `TASTE.md` 第 1、6 节（扁平不是缺点，是这个画风的特点）。
- 第 3 轮 8 张（`round_3/`，`river_round3.json` 和 `river_round3b.json`）：试扁平画法套到船后、贴水机位上。前 6 张里 5 张照抄了锚点图的构图，作废；换写法补的 07、08 和 05 成立。**Roma 还没看这一轮。** 概念图到此为止，进第 3 步。
- **第 3 步开始：Blender 场景按锚点图改成扁平画法**（DECISIONS_LOG 51）。派了一个 Opus 子 agent 改 `Tools/blender/river/scene_layers.py`，渲图存 `Logs/previews/river_flat_*.png`。它交回来以后主管要自己看图、自己调参数。
- **Blender 第五版（扁平）出来了，等 Roma 看。** 子 agent 把 `scene_layers.py` 改成了扁平画法（文件开头的 LOOK 块是全部参数，`--set NAME=VALUE` 可以覆盖，`--shots side` 只渲一个机位，一次约 15 秒）。它验证过：`--flat 0` 加 v4 的开关重渲，和第四版逐像素一致，叶子没动（这一条我没有自己重跑）。我看图以后自己调了两遍：明度台阶 3 改 2（近处深色叶上的碎斑没了）、切点、上层叶的固有色调成柠檬黄绿、水改青绿、花从艳粉改成奶油到珊瑚、枯叶从锈色改成赭黄、天空改成淡青绿（相机看到的天比照明用的亮，`SKY_SEEN`）、泥带收窄。图：`Docs/shots/river/current_boat/low/side/close.png`（覆盖了第四版，第四版在 Git 历史里），并排图 `Docs/shots/river/compare_20261114.jpg`（左上目标图，右上同机位，下面船后和贴水）。场景文件 `../blender_river/river_layers.blend`。
- 第五版自评 21/24，没有 0 分项。最弱：花还是手搓的折角几何（下一步用 Tripo 生成荷花来换）；边缘是干净的 3D 边，没有目标图的干笔触；`_side` 左上亮黄里有一些碎斑；岸在 `_close` 里泥带几乎没了，土直接接水。
- 一个坑：Blender 5.2 把 bmesh 写的顶点色线性化了两次，所以走 `C()` 的旧色板屏幕上比数字暗；`FLAT_TONES` 是按屏幕颜色直接写的。排查脚本 `Tools/diag/vcol_roundtrip.py`。
- **Roma 看了第五版，说可以开始用 Tripo 生成荷花。** 设定图 8 张在 `../../01_source/generated/assets/plant_lotus_flower|plant_lotus_bud|plant_lotus_seed_head/`（批量文件 `Tools/concepts/river_assets_lotus.json`），我挑的：荷花 `sheet_c_few_big_petals`、花苞 `sheet_b_opening`、莲蓬 `sheet_a`。
- **Tripo Studio 第一次真正跑通（子 agent 操作浏览器）。** 荷花：50 点（15200 → 15150），约 2 分钟；`plant_lotus_flower_tripo.glb`（57 MB，194 万三角面），记录在同文件夹的 `tripo_studio.task.md`。Studio 里**有 PBR 开关，默认开，已关掉**（55 点变 50 点；设置会保存）；导出 GLB 不扣点；默认面数 200 万。模型我只看了 Studio 的截图：花瓣流线型、一片片分开，形是对的；颜色跑偏成艳橙红，所以不用它的贴图，改用顶点色。
- **正在跑的两个子 agent**：① 浏览器那个接着做花苞和莲蓬（各 50 点，合计上限 100）；② 另一个把荷花模型切掉茎、减面、写顶点色，出 `plant_lotus_flower_head.glb` 和 `Assets/Art/Generated/plant/plant_lotus_flower_v2.fbx`，再接进 `scene_layers.py` 换掉手写的花（开关 `FLOWER_ASSET`），图存 `Logs/previews/river_flower_*.png`。交回来以后主管要自己看图。
- **两个子 agent 都交回来了，三个生成的资产都接进了 Blender 的河（等 Roma 看）。** 花苞、莲蓬各 50 点（余 15050；Studio 记住了 20 万面和 PBR 关）。`Tools/blender/river/lotus_prep.py`（公共部分）加 `prep_lotus_flower.py`、`prep_lotus_bud.py`、`prep_lotus_seed_head.py`：切茎、焊接、减面（4999、2000、2500）、按面写平色。场景里 70 朵花、55 个花苞、23 个莲蓬换成了生成的头（LOOK 块里 `FLOWER_ASSET`、`BUD_ASSET`、`SEED_ASSET` 三个开关，全关就是手写的旧花）。子 agent 的像素比对：三个开关全关和改之前只差 1/255，叶子没动（我没有自己重跑）。我看图调了花的外侧色、花苞的颜色和大小、莲蓬的大小。FBX 写在 `Assets/Art/Generated/plant/plant_lotus_flower_v2.fbx`、`plant_lotus_bud_v2.fbx`、`plant_lotus_seed_head_v1.fbx`，**都没进过 Unity、没有 `.meta`、Prefab 没改**；`ASSETS.md` 来源登记已写。
- 图已更新：`Docs/shots/river/current_*.png` 和 `compare_20261114.jpg`（含调过的岸）。
- **Roma 看了换上生成花的版本：「看起来不错，继续」。** 之后子 agent 做了摆放：LOOK 块里加了 `FLOWER_SKIP`、`BUD_SKIP`、`SEED_SKIP`、`FLOWER_MOVE`、`BUD_MOVE`、`HERO_FLOWERS`、`HERO_BUDS`；`--label-heads --table-only` 打印每个头的编号、屏幕坐标和穿叶深度（配套 `Tools/diag/label_heads.py`、`place_search.py`）。被叶子切断的花挪开或去掉了（F7 挪、F8 和 F12 去掉等），船右前方放了一朵 2 米宽的主角花 `HERO_FLOWERS = [(4.25, 4.55, 1.5, 2.0, 200, 8, 30)]` 加一个花苞。我看了 boat 和 low 两张，side 和 close 没看。图已更新到 `Docs/shots/river/current_*.png` 和 `compare_20261114.jpg`。
- **正在跑：干笔触的边缘**（新的子 agent）：先查做法写进 `Docs/art/PAINTERLY_RECIPE.md` 新的一节，再在 `scene_layers.py` 的合成器里实现，图存 `Logs/previews/river_brush_*.png`。交回来以后主管自己看图调，然后带 `--blend` 存场景文件。之后是搬进 Unity。
- **Roma 看了摆好主角花的渲图：「渲染出来的色调/颜色我不满意，你可以做多几个版本给我打分吗？」**（颜色不通过；形、扁平、花没被否。）出了第 4 轮 8 张只换颜色的图：`../../01_source/generated/scenes/river/round_4_colour/`（`sheet.jpg`、`scores.md`，批量文件 `Tools/concepts/river_round4_colour.json`），03 作废。**等 Roma 打分。** 他选定以后在 Blender 的 LOOK 块里把颜色调过去（`FLAT_TONES`、`WATER`、`BANK_*`、`FLOWER_*`、`TOP_WARM`、`WARM_TINT`、天空），再渲给他看。
- **Roma 看了第 4 轮：「都不太对，2 可能相对好一点（因为颜色更扁平，更简洁）」。** 我的理解：问题主要不在色相，在一个形里面颜色太多（光的两级、叶子投在叶子上的影子、透光的深浅）。于是在 Blender 里真渲了 6 张船后机位（1280，带干笔触），都把光的台阶关掉（`LIGHT_LO=1 LIGHT_HI=1 TOP_WARM=0 WATER_LIGHT=(1,1) PATCHES=0 NAVEL_SHADE=0 UNDER_RUST=0`），只换 `FLAT_TONES` 和 `WATER`：`Logs/previews/flatcol/sheet.jpg`（A 现在的颜色；B 金黄、翠绿、远处蓝；C 同 B 但远处是浅绿；D 目标图的柔和色；E 全图只有三种绿；F 同 B 但留两级明暗）。每张的完整 `--set` 在当时的命令里，Roma 选了以后要写进 LOOK 块的默认值。**等 Roma 打分。脚本的默认值还没改。**
- **Roma 看了 A 到 F：「颜色都不太对」，给了一张颜色参考图**，已存 `Docs/art/reference/target_river_colour.jpg`（翠绿的荷叶；取样的颜色记在 `TASTE.md` 第 1 节最后一行）。**河的颜色以它为准。** 按它在 Blender 里渲了 4 张船后机位：`Logs/previews/refcol/sheet.jpg`（左上是参考图；G 深绿框、关明暗；H 全部提亮；I 同 G 留两级明暗；J 中等深的框、水偏青）。我看到的差距：渲出来的翠绿比参考图灰一档、饱和度不够（原因没查，可能是远处的空气 `AIR` 或扁平材质里的换算）；参考图的每片叶里有青绿到柠檬绿的过渡，我们是纯平色。**等 Roma 打分。脚本默认值还没改。**
- **Roma 看了 G 到 J：「注意水波的处理……有一点点 texture，并且有倒影；叶子我们先保持，先看看改水波会怎么样」。** 他没点名哪一张；我把 G（深森林绿做框、关明暗、参考图取样的翠绿）写进了 `scene_layers.py` LOOK 块的默认值（`FLAT_TONES`、`LIGHT_LO/HI=1`、`TOP_WARM=0`、`PATCHES=0`、`WATER` 等）。**正在跑：一个子 agent 重做水**（倒影、柔和的云状深浅、横向刷痕；参数进 LOOK 块的水那一段；图存 `Logs/previews/water/river_water_*.png`）。交回来以后主管看图调，打开给 Roma 看。`Docs/shots/river/current_*.png` 还是换颜色之前的旧图。
- **水重做了（子 agent），等 Roma 看：`Logs/previews/water/sheet_for_roma.jpg`。** 做法：每个机位先用一台沿水面镜像的相机渲一遍倒影（存 `<out>_<机位>_reflection.exr`），简化、竖向拖长，水的材质按屏幕位置采它，重画成深青绿和乳白两种水色，按离相机和离岸远近淡出，再加云状深浅和横向刷痕（`paint_water()`；参数在 LOOK 块 `-- the water`，`REFL=0` 回到平水）。试过走不通的：光追反射经过 Shader to RGB 读不到；平面光照探针在后台渲染里不出。渲染时间约翻倍。表里「1」是子 agent 的默认值，「2」是我调的（`REFL_BLUR=(1.0,2.5) REFL_RES=1.0 REFL_DARK=(0.05,0.24,0.18) REFL_MONO_RANGE=(0.42,0.9) REFL_OPEN_FADE=0.55 REFL_NEAR_FADE=0.5 REFL_WOBBLE=8 WATER=(0.78,0.93,0.89) WATER_CLOUD=0.2`，**还没写进默认值**）。和参考图还差：茎的倒影不够深不够利；开阔处不够白；远处涟漪被透视压成细密的横纹（low 机位）。搬进 Unity 对应平面反射 RT，要注意线性空间和每帧多渲一遍的开销（子 agent 的报告里有，没试）。
- **Roma 看了水：「OK 我觉得它需要有一点那种颗粒（你看图）的那种 texture」。** 我用 Python 在渲图上做了三档颗粒的示意（不是 Blender 渲的）：`Logs/previews/water/grain_sheet.jpg`（0 没有；A 淡，横向带状的白色碎点；B 浓，加倒影边缘的断续；C 整幅画都有纸纹）。我自己看：碎点比参考图粗、太白、太硬，参考图的更细更柔。**等 Roma 选方向**，选了以后要在 `paint_water()` 里真做（带状遮罩乘细噪声，注意屏幕空间的噪声在 Unity 里镜头一动会游），并把水的「2」那组参数写进默认值。
- **Roma 说颗粒要更小，然后从第二张示意（`grain_sheet2.jpg`）里选了 F。** 正在跑：水的那个子 agent 把 F 在 `paint_water()` 里真做出来（参数进 LOOK 块；`screen` 和 `surface` 两种贴法；同时把水的「2」那组参数写成默认值），最终图 `Logs/previews/water/river_grain_*.png`，这次带 `--blend` 存场景。交回来以后：主管看图，复制到 `Docs/shots/river/current_*.png`，重拼 `compare_20261114.jpg`（目标图换成两张：`target_river_final.png` 管画法，`target_river_colour.jpg` 管颜色），打开给 Roma。
- **水的颗粒（F）在 Blender 里做好了，等 Roma 看：`Docs/shots/river/compare_20261114.jpg`**（上排两张目标图：`target_river_final.png` 管画法，`target_river_colour.jpg` 管颜色；下面四个机位）。`current_*.png` 已更新，`../blender_river/river_layers.blend` 已重存（里面的水指向 close 机位的倒影 EXR，换机位要重渲）。颗粒在合成器最后一步 `water_grain()`，只作用在水的 Cryptomatte 上，参数 `GRAIN*` 在 LOOK 块；默认 `GRAIN_WHERE="screen"`。走不通的：放进材质会被 Kuwahara 抹成虫子一样的小卷。`surface`（钉在水面上）能出，但斜着看点会变成横向短划、带是斜的，只渲过 boat 和 close。我看了并排表和 `zoom_boat.png`：不放大时和 F 的示意对得上；在联系表的缩小图里，船后机位的带读成几条偏灰的横带，略规整。水的「2」那组参数已是默认值。搬进 Unity：颗粒必须排在画风化处理之后；屏幕空间的会随镜头滑，没试。
- **Roma 看了带颗粒的水，没有否，接着说叶子：「叶子里面要不要有一点青绿到柠檬绿；我需要跟我给你的 reference 图片很像」。** 河的画面现在要和 `target_river_colour.jpg` 很像，不只是借颜色（`TASTE.md` 第 1 节最后一行）。**正在跑：一个子 agent 改叶子的上色**（先查清为什么渲出来比给的数值灰；每片叶「深、本、亮」三色的软过渡，每层一张表；茎；不动几何、随机数、水、花、岸），图存 `Logs/previews/leafcol/river_leaf_*.png` 和 `sheet.jpg`。交回来以后主管看图调，打开给 Roma。
- **叶子的上色改好了（子 agent），等 Roma 看：`Logs/previews/leafcol/sheet_for_roma.jpg`**（最上面参考图；左列「1」是写进脚本默认值的那一版，叶缝和远处是亮的；右列「2」是我用 `--set` 试的暗背景版，**没写进默认值**：`FAR` 层和 `AIR_COLOUR` 改成深森林绿、`AIR=0.6`、`LEAF_SOFT=0.11`、`LEAF_NOISE=0.33`、LOW 和 MID 的深色少一点蓝，完整命令在当时的调用里）。查清了发灰的原因：`flatten()` 里 `LIT_HUE=0.35` 把暖光的色相混进了深绿，新增 `LEAF_LIT_HUE=0` 只管叶子和茎；空气颜色做成了 `AIR_COLOUR`。每片叶沿「脐到叶缘 + 朝光的一侧 + 成块噪声」从深色经本色到亮色（`LEAF_*`、`LEAF_TONES`，`LEAF_GRAD=0` 关）；每叶的数据由脐的坐标算哈希写进三层 UV，没抽随机数；子 agent 的对比：关掉过渡、参数设回旧值时和改之前只差 1/255 到 2/255（我没重跑）。`Docs/shots/river/current_*.png` 还是只有水改过的那一版，等他选了再更新。还差的：深色区是喷枪感的软团，不是参考图那种有边的色块；「2」里远墙变暗以后天空还是亮的（天空的颜色不在 LOOK 块里）；搬进 Unity 时 Tripo 的叶子没有「脐到叶缘」的 UV，要另算。
- **Roma 选了右列（暗背景），并要橙色的金鱼鱼群和涟漪。** 我定的：样子先在 Blender 里做（这一步是定画面，改起来快），动起来（鱼游、涟漪扩散）等搬进 Unity 时做，游戏里已经有 `RiverLife` 的鱼群。**正在跑：水的那个子 agent** 做四件事：① 把暗背景版写成默认值；② 天空的颜色做成参数，默认压成深森林绿（只改相机看到的天，照明和倒影里的天不变）；③ 金鱼（平涂剪影、自己的随机数、`HERO_FISH` 手摆列表）；④ 涟漪（断开的同心弧、船尾的 V 形水痕）。图存 `Logs/previews/life/river_life_*.png`、`sheet.jpg`、`zoom.jpg`，带 `--blend`。交回来以后主管看图调，更新 `Docs/shots/river/current_*.png`，打开给 Roma。
- **暗背景、暗的天、金鱼、涟漪都做好了，等 Roma 看：`Docs/shots/river/compare_20261114.jpg`**（参考图、四个机位，下面是金鱼和涟漪的放大）。`current_*.png` 已更新，`../blender_river/river_layers.blend` 已重存。LOOK 块新参数：`SKY_CAM`、`SKY_MOTTLE*`、`REFL_SKY`（相机看到的天、照明用的天、倒影里的天三者分开）；`GOLDFISH*`、`HERO_FISH`（146 条、22 群，自己的随机种子，贴在水面上方 2 到 3 毫米、不进倒影）；`RIPPLE*`、`WAKE*`（129 处；`RIPPLES` 打开时旧的 `ring()` 不画）。金鱼默认身长 16 到 26 厘米（我要的是 12 到 22，子 agent 说那样只有约 10 像素、像碎屑，改大了）。我看到的问题：原尺寸下金鱼还是小，单条认不出是金鱼，贴水机位里被压成橙色细条；贴水机位头顶的天是一大块平的深绿，偏闷；船周围那两圈涟漪有点像靶子；船尾的 V 形水痕几乎看不见。茎有一类比 Roma 选的那张图暗一点（`FLAT_TONES["STEM"]` 第 3 项是 (0.10,0.30,0.22)，那张图里是 (0.15,0.37,0.27)），没改。搬进 Unity 的对应办法在子 agent 的报告里（金鱼交给 `RiverLife`，涟漪做成会扩散的面片），没试。
- **Roma 看了：「我觉得现在效果非常好」，一处要改进：叶子里要有「油画颜色晕染的感觉」，不只是渐变。** 他附的参考图叶子放大存在 `Docs/art/reference/target_river_colour_leaves.png`。**正在跑：叶子的那个子 agent**：先查做法写进 `PAINTERLY_RECIPE.md` 新的一节「叶子里面的晕染」，再做晕染的色块（每层一张小色表、扇面、绕脐的环、宽笔，一侧软一侧清楚的边）、朝光那段叶缘的浅边、被压住处软的深色、浮叶同一套；顺手 `RIPPLE_BOAT=False`、`WAKE_ALPHA=0.85`。图存 `Logs/previews/wash/river_wash_*.png`、`sheet.jpg`、`zoom.jpg`，带 `--blend`。我上次问他的三件事（金鱼大小、贴水机位头顶的暗天加叶子）他没回，先不动。
- **叶子的晕染做好了，等 Roma 看：`Docs/shots/river/compare_20261114.jpg`**（上面是他给的叶子放大，中间四个机位，下面是叶子的放大对比：参考图、改之前、改之后）。`current_*.png` 已更新，`.blend` 已重存。新函数 `wash()`：在叶子自己的圆盘坐标里画绕脐的环、扇面、一条宽笔，域扭曲，一侧清楚一侧化开的边，颜色取每层的小色表（`WASH*`、`WASH_PALETTES`）；朝光那段叶缘的浅边（`RIM_LIGHT*`）；被压住处用 AO 轻轻加深（`SHADE*`，「从影子读」做了但出来是大块光斑，留作选项）。三项都为 0 时和改之前逐像素一致（子 agent 的对比，我没重跑）。`PAINTERLY_RECIPE.md` 加了第 7 节。`RIPPLE_BOAT=False`、`WAKE_ALPHA=0.85` 已是默认值。我看图：叶子从喷枪感变成了一块块叠的颜料，方向对；还差：每片叶缺一块主要的深色（参考图是脐上方的一瓣深青），所以有点花；色块里面太干净，没有颜料的肌理；上层柠檬绿叶的浅边太细；个别色块偏蓝；浮叶的晕染弱。一个坑：每叶的哈希不能用 `fract(sin(x)*43758)`，会把插值误差放大成木纹，Unity 里也一样。
- **Roma 看了晕染的版本：「非常不错」。** 这一版存成 `Docs/shots/river/approved_20261114_boat/low/side/close.png`，是河的 Blender 画面现在的标尺（`TASTE.md` 第 1 节最后一行）。**正在跑：叶子的子 agent 做五处细化**（每片大叶一块主要的深青；上层叶的浅边加宽；色块偏蓝收一点；浮叶的晕染加强；很轻的颜料肌理），图存 `Logs/previews/wash2/`，并排图里是「通过的那一版 / 现在」。**交回来以后主管逐个机位判断是不是真的比通过的那一版好；不是就不采用，把默认值设回去**，再决定要不要给 Roma 看。之后的大事：他还没说可以搬进 Unity；搬之前要问他一句，并且列出搬的时候要解决的事（屏幕空间的颗粒和干笔触随镜头滑、平面反射的开销、叶子没有「脐到叶缘」的 UV、金鱼和涟漪要动起来、三个新 FBX 还没进 Unity）。
- **叶子的五处细化做完了，我看过并排图，采用了**（`Docs/shots/river/current_*.png` 已更新；`compare_20261114.jpg` 现在是「通过的那一版 / 现在」逐机位并排；`approved_20261114_*.png` 没动；`.blend` 已重存）。新参数：`WASH_MAIN*`（每片大叶脐上方一块主要的深青，方向写进新的 UV 层 LeafD）、`RIM_LAYERED`、`RIM_LAYERS`、`RIM_UNDER`（浅边按层、也画到叶背）、`WASH_HUE_GREEN`、`WASH_DEEP_PULL`、`PAD_*`（浮叶自己的一套）、`WASH_TEXTURE`（±5% 的放射状深浅）。我的判断：侧面机位明显更好（大叶有了主次）；贴水机位浮叶有了几块颜色，个别偏赭，有一点脏的风险（要退把 `PAD_WARM_SHARE` 降到 0.15）；船后机位差别很小；近景机位基本没变。没有哪个机位变差。还差：上层大片柠檬绿叶没有参考图那条宽的柠檬黄翻边。子 agent 最后两处改动之后没有重跑「全为 0」的对比。**Roma 还没看这一版。下一步问他要不要搬进 Unity。**
- **Roma：「搬」。开始把 Blender 的河搬进 Unity（DECISIONS_LOG 52，分三个阶段）。** 正在跑：阶段 1 的子 agent（先写 `Docs/RIVER_PORT_PLAN.md`，出改之前的包和截图 `Logs/run_20261114_river_before`，再做资产、荷叶着色器、摆放、颜色、岸、平水；游戏截图 `Logs/previews/port/game_1..4.png`、`sheet.jpg`）。**Unity 现在被它占着，别的要用 Unity 的活要排队。** 要问 Roma 的：平面反射用第二台相机算不算碰 §4；所有改动还没提交（Blender 这一天的工作和接下来的 Unity 改动混在一起），建议先提交一次。
- **阶段 1 交回来了，游戏里的河换成了 Blender 那一套（等 Roma 看：`Logs/previews/port/sheet.jpg`，左 Blender、右游戏；`game_1..4.png`）。** 计划在 `Docs/RIVER_PORT_PLAN.md`。新东西：着色器 `LuluLeaf.shader`、`LuluFlat.shader`、`LuluRiver.hlsl`；`Assets/Lulu/Editor/RiverLook.cs`（河的材质数值都在这一个文件）；`Tools/blender/river/export_river_assets.py` 导出的 7 个 FBX（`plant_lotus_disc`、`_b`、`_c`、`_d`、`_pad`、`_old`、`plant_lotus_stem`，新的资产 ID，没有原地替换旧荷叶）；花是原地替换成 v2（只有花头），用到花的地方都补了茎；`RiverLife.cs` 重写（约 9900 片叶、9900 根茎、1100 个花头）；`TimeOfDay`、`PostFX` 加了只在荷叶下起作用的空气、天、厚涂半径，**河上关掉了色调映射**（在码头硬切）；`LuluWater`、`LuluRiverGround` 加了 `_Painted` 模式（默认 0，别处不变）；旧的苔藓包、河石、光柱、水草关掉了（代码留着）。子 agent 跑过的检查：编译、Sync、BuildAll、测试 15/15、出包、第三章起和完整五章的自动通关都干净（`Logs/run_20261114_river3`、`run_20261114_full1`，改之前 `run_20261114_river_before`）；别的章节并排看一样（`Logs/previews/port/other_chapters.jpg`）。**这些检查我没有重跑，只看了三张图。河的帧率 157 → 103（完整五章里 91），原因没查。** 副作用：Sync 和 BuildAll 把所有 Prefab、六个场景重存了。
- 我看游戏截图：叶子的颜色、晕染、五层、花都搬过来了，方向成立。差的：水是一大片平的浅色（没有倒影和颗粒，阶段 2）；河约 9 米宽，Blender 是 5.5 米，叶子框不住画面；划船镜头俯 12°，半个画面是水；蓝紫色的球和满屏的光点（萤火虫和飞驰段的光尘）在新画面里很扎眼；码头的草还是旧的饱和绿；码头那里天是蓝灰的；飞驰段的水也成了乳白。
- 要问 Roma 的（已问，等回）：第二台相机做倒影；蓝紫色的球去不去（叙事里有）；河收窄到 5.5 米左右（要动 `RiverCourse` 的宽度，影响划船）；划船镜头压低；提交。
- **Roma 看了阶段 1：「天空的颜色为什么是绿色？」→「2 和 3 都试一下」。** 深绿的天是我推断过头（`TASTE.md` 第 1 节最后一行）。正在跑：Unity 的那个子 agent 出三版同机位截图（A 现在的深绿、B 淡青白、C 蓝天），`Logs/previews/port/sky_sheet.jpg`，默认值先不改。**Unity 被它占着。** Blender 那边的天（`SKY_CAM`）等他选了以后跟着改，`approved_20261114_*.png` 里的天是深绿的，到时候要说明。另外四个问题（第二台相机、蓝紫色的球、河收窄、提交）他还没回。
- **三种天出来了，等 Roma 选：`Logs/previews/port/sky_blender_sheet.jpg`**（Blender 的船后和贴水两个机位，A 深绿、B 淡青白、C 蓝天；B、C 是 `--set SKY_CAM=...` 渲的，脚本默认值没改）。游戏里的三版在 `Logs/previews/port/sky_sheet.jpg`（`Logs/run_20261114_sky_abc2`）：划船镜头俯 12°，几乎拍不到天，三版看不出差别，所以没拿它给 Roma 选。子 agent 为这个加了测试参数 `-canopy-sky A|B|C|ABC`（`ABC` 是同一帧拍三张；菜单上没有；默认 A），改了 `TimeOfDay.cs`、`Autopilot.cs`、`LuluCamera.cs`（时间停住时镜头不动，一行），检查通过（编译、测试 15/15、出包、两次自动通关），我没重跑。他选了以后：改 Blender 的 `SKY_CAM` 默认值和游戏里的 `TimeOfDay.canopyGlare/canopyZenith`（或让荷叶下沿用外面的天）。
- **Roma：「C；提交一下；然后似乎现在没有阳光（没有光线打进来）对吗？」** ① 已提交：`f22e990`（`cli/build`，没推送；`git fsck --no-dangling` 干净；包含今天 Blender 的全部工作和 Unity 阶段 1，那一笔里荷叶下的天还是深绿）。② 天选 C：Blender 的 `SKY_CAM` 默认已改成蓝天加淡云（**提交之后改的，未提交；`current_*.png` 和 `approved_20261114_*.png` 里的天还是深绿，下次渲图会变**）；Unity 的默认值派给子 agent 改并验证（`Logs/run_20261114_sky_default_c`），**Unity 被它占着**。③ 阳光：确实没有，受光台阶、叶影、光柱都在他说「更扁平」时关了；我给了做法（漏下来的光斑、叶缘和水面上的亮块，不恢复整体明暗），等他定。
- **游戏里荷叶下的天默认已是 C（蓝天），子 agent 改好并验证了**（`TimeOfDay.canopySky = 2`，生效的值存在 `00_Boot.unity` 里，用 `BuildAll` 重建写进去的；`-canopy-sky A` 还能切回深绿）。检查：编译、重建、测试 15/15、出包、第三章起自动通关 `Logs/run_20261114_sky_default_c` 都干净，河平均 109 帧。我看了 `21_c3_t0185.png`：叶缝里是浅蓝的天和白云，塔在缝里露出来。**未提交的改动**：这次的 `TimeOfDay.cs`、`Autopilot.cs`、重建带出来的全部场景和 Prefab（fileID 变了，`00_Boot.unity` diff 约 5400 行），加上 Blender 的 `SKY_CAM` 默认值和 `PROGRESS.md`、`TASTE.md`。Unity 现在空了。等 Roma 回：阳光要哪几样；第二台相机；蓝紫色的球；河收窄；这一小笔要不要提交。
- **Roma：「光斑和被照透的叶子要做，我要看效果；2. 可以；3. 去掉 4. 可以」**（DECISIONS_LOG 53）。叙事已改（去掉蓝紫色圆球，声源换成莲蓬里莲子的轻响，备份在 `00_admin/Lulu_Final_Narrative_before_2026-11-14.md`）。**同时在跑两个子 agent：** ① Blender（叶子的那个）：阳光，光斑和被照透的叶子，`Logs/previews/sun/river_sun_*.png`、`sheet.jpg`，不带 `--blend`；② Unity（搬运的那个）：去掉球并把那个声源换成莲蓬、河收窄到约 5.5 米（先把影响写进 `RIVER_PORT_PLAN.md`）、平面反射的倒影、划船镜头俯角降到 5°、码头草的颜色，`Logs/previews/port/stage2_*.png`、`stage2_sheet.jpg`、`refl_onoff.jpg`，自动通关 `Logs/run_20261114_stage2_river`、`_full`。**Unity 被 ② 占着；`scene_layers.py` 被 ① 占着。** 未提交：蓝天那一小笔、叙事的同步、文档。
- **阳光在 Blender 里做好了，等 Roma 看：`Logs/previews/sun/sheet.jpg`**（四个机位，左没有阳光、右有阳光；蓝天）。做法：Python 里把每片叶当圆盘沿光的方向投到地面，算一张「阳光图」（`build_sun_map()`，存 `<out>_sunmap.exr`），光斑是图里被叶子围着的洞，再切成块、软边；水、浮叶、岸、LOW 和 MID 的叶各取样它；TALL 和部分 MID 的背光叶「被照透」（整片推向柠檬黄绿、叶脉变深、上面叶子的影子软软透过来）。参数 `SUN_*`，`SUN_PATCH=0`、`SUN_THROUGH=0` 时和之前逐像素一致。`PAINTERLY_RECIPE.md` 加了第 8 节。**没带 `--blend`，`current_*.png` 没更新，默认值已经是开着阳光的。** 我看图：船后机位最明显（船周围水面两三块奶黄的光斑、右上几片柠檬色的叶）；侧面顶上一片大叶被照透，成立；贴水和近景几乎看不出。问题：水上的光斑边太软，有几块像暖色的雾，不像读得出形状的光斑；水上的光斑偏黄，有点像沙底。Unity 那一路（阶段 2）还在跑。
- **Unity 阶段 2 交回来了，等 Roma 看：`Logs/previews/port/stage2_3.png`（河心，游戏截图，已存 `Docs/shots/river/current_game_rowing.png`）、`stage2_sheet.jpg`（左 Blender、右游戏）、`refl_onoff.jpg`（倒影关和开同帧）。** 做了：蓝紫色的球关掉（`RiverLife.risingSpheres`，560 个）；两个「圆球」声源（z 539、z 767）改名 `Seed Head`、旁边立了带茎的莲蓬，cue 没动，自动通关接得上；河收窄（`RiverCourse.RowHalf = 2.75`，原 4.6；`RowIrregular`、`RowMinHalf`；影响清单在 `RIVER_PORT_PLAN.md` §6.1；测试 `River_KeepsItsZRange_WindsThenOpens` 的半宽下限从 3.5 改成 2.3）；平面反射 `RiverReflection.cs`（半分辨率、只渲 Default 层、水和鱼在 Water 层、萤火虫在 TransparentFX 层）；划船镜头俯角 5°（`Chapter3River.rowPitch`）；近处的叶子抖动消隐（`_NearFade`）；码头草的颜色。检查（子 agent 跑的，我没重跑）：编译、Sync、BuildAll、测试 15/15、出包、第三章起和五章的自动通关都干净（`Logs/run_20261114_stage2_river6`、`run_20261114_stage2_full`）；河时长 281.4 秒没变；别的章节前后一样。**帧率：河 70 到 75（阶段 1 是约 105，更早 157）；倒影开和关都是 75，掉的不是倒影**，子 agent 猜是镜头放平后叶子多、窄河叶子近、消隐用了 clip，没拆开量。`run_20261114_stage2_river` 那次的 27 帧不作数（同时在跑 Blender）。
- 我看 `stage2_3.png`：这是游戏里第一张接近 Blender 画面的图，叶子封顶、暗的叶子框住、水里有茎的倒影、金鱼、花。差的：倒影是一道道整齐的横向错位，比 Blender 的硬；莲蓬声源没拍到莲蓬（特写对着手）；急弯处镜头还会被近处的叶子盖住（例如 run6 的 t0168）；萤火虫的白点偏多；没有颗粒、涟漪、干笔触、阳光；码头是灰盒的棕色方块。
- 未提交：蓝天、阶段 2、叙事同步、Blender 的阳光、文档。
- **Roma：「你先专心把场景弄好，真人划船的感觉先不用管；接下来继续，提交一下」。** 已提交 `c5f0ce1`（`cli/build`，没推送，`git fsck` 干净；含蓝天、阶段 2、叙事同步、Blender 的阳光第一版）。**同时在跑两个子 agent：** ① Blender：阳光细化（水上光斑的边收紧、从黄改成亮的暖白、`HERO_SUN` 手摆光斑给贴水和近景机位、被照透的叶子少而明显），`Logs/previews/sun2/`，带 `--blend`；② Unity 阶段 3a：先拆开量帧率并把河拉回 100 帧以上，倒影调软，水面颗粒（屏幕空间和贴水面两种，排在 Painterly 之后），会动的涟漪，莲蓬在划船镜头里看得见，河上萤火虫的白点压一点；`Logs/previews/port/stage3a_*`，自动通关 `Logs/run_20261114_stage3a_river`、`_full`。之后：阳光搬进 Unity、干笔触边缘、主角花、岸的色块、码头。划船手感 Roma 说先不管。
- **（11-15）Blender 的阳光定了一版，等 Roma 看：`Docs/shots/river/compare_20261115.jpg`**（四个机位，蓝天加阳光；`current_*.png` 已更新；`.blend` 已重存）。子 agent 细化：光斑的边收窄并加了不规则（`SUN_PATCH_CUT`、`SUN_PATCH_SOFT=0.05`、`SUN_PATCH_RAG`），水上光斑改成亮的暖白，`HERO_SUN`（7 块，给贴水和近景）、`HERO_THROUGH`（按叶脐手动指定被照透的叶）。我看图后又收了一道并写成默认值：`SUN_PATCH_WATER 0.8→0.55`（水本身是乳白，提亮只会像雾）、`SUN_THROUGH_COLOUR=(0.84,0.95,0.38)`（之前的太荧光）、`SUN_THROUGH_KEEP=0.3`、`HERO_THROUGH` 只留一片。我的判断：四个机位都读得出是晴天；近景和侧面顶上被照透的叶成立；船后水上的光斑淡，像一片亮的水，不抢；没解决的：水上光斑没有清楚的形状，贴水机位阳光弱。`approved_20261114_*.png`（深绿天、没有阳光）没动。**这一版在 `c5f0ce1` 之后，未提交。** Unity 阶段 3a 还在跑。
- **（11-15）Roma 否了阳光：「光线的氛围感还是不对（我甚至都没意识到光线）？没有这种透亮的感觉」，给了光的参考图 `Docs/art/reference/target_river_light.png`。** 我的分析在 `TASTE.md` 第 1 节最后一行：光靠暗的冷的纵深衬出来；每片叶正反两面冷暖并排（叶背被照透是饱和的暖黄绿、深色叶脉；叶面冷青绿加淡青白的天光高光）。**正在跑：Blender 的子 agent 重做光**（叶子正反面分开上色、远处退成深青蓝并且虚、茎分受光背光、水上光斑关掉；天出两版：1 蓝天但盖得更严，2 深青蓝的纵深），图存 `Logs/previews/light/`（`river_light1_*`、`river_light2_*`、`sheet.jpg`、`zoom.jpg`），不带 `--blend`。`current_*.png` 现在是被否的那版阳光，等新的出来再换。河现在有三张参考图：`target_river_final.png`（画法）、`target_river_colour.jpg`（颜色，要很像）、`target_river_light.png`（光）；后两张可能打架，让子 agent 照实报。Unity 阶段 3a 还在跑。
- **（11-15）Unity 阶段 3a 交回来了，部分通过，没给 Roma 看，退回去修水。** 通过的：帧率 75 → 107 到 111（叶子分桶、静态矩阵、每桶剔除、摆动搬进着色器、30 米外简化着色、近处消隐只给近处的桶；拆分表 `Logs/previews/port/stage3a_fps.md`）；倒影的台阶原因是固定采样点，按像素抖动后茎的倒影连续了；莲蓬在划船镜头里看得见（`stage3a_4.png`）；河上萤火虫压暗压小（`FireflySwarm.canopy*`）；涟漪 `Lulu/Ripple` 会动；检查都过（测试 15/15、两次自动通关干净，`Logs/run_20261114_stage3a_river`、`_full`）。**没通过的（我看 `stage3a_3.png`）：水面的颗粒带是一块块长方形的灰条，水整体变灰变脏；有几道斜穿水面的长直白线；倒影里有方块；涟漪的圈像圆规画的。** 正在跑阶段 3b：修这四条，加上船和 Lulu 在叶影里太暗、最近的叶子的 Bayer 网格、泥岸露不出来；`Logs/previews/port/stage3b_*`，`Logs/run_20261115_stage3b_river`。3a 的改动未提交。
- **（11-15）Blender 的光重做了第一版，给 Roma 看了，等他回：`Logs/previews/light/sheet.jpg`**（最上面光的参考图；每个机位「被否的那版 / 版本 1 蓝天加 40 片高叶 / 版本 2 深青蓝的天」）。`scene_layers.py` 第十八步，LOOK 块 `LIGHT*`，**默认值已经是新的光（版本 1），没带 `--blend`，`current_*.png` 还是被否的那版**。做法：按每片叶的法线和太阳方向定这一面是「被照透」（层的透光色、深叶脉、亮叶缘、上面叶子的影子透过来）还是「受天光」（转冷加几笔淡青白）；合成器按深度往深青蓝推并模糊远处；FAR 和 `AIR_COLOUR` 改深青蓝；茎分两色；水上光斑和旧的 `SUN_THROUGH` 关了。回到之前要把 `LIGHT*` 设 0 并把 `SUN_PATCH_WATER=0.55`、`SUN_THROUGH=0.9`、`AIR_COLOUR=(0.10,0.34,0.27)` 设回去。我的判断：暗的冷的纵深有了，贴水和近景机位顶上被照透的叶成立；**但离参考图还远**：画面主体还是冷青绿的叶面（叶子都朝河道翻，看到的多是叶面），被照透的暖黄绿只占一小部分；深青蓝是一堵平的墙，没有参考图里一层层虚的叶影；贴水机位原来通向远处的亮走廊没了；近处的水是画面里最亮的一大块；版本 1 和 2 几乎一样。子 agent 列了两张参考图打架的四处（叶面翠绿对冷青、背景森林绿对青蓝、水亮对暗、照透叶的比例），已原样问 Roma。
- **（11-15）Roma 否了光的第一版：「还差的很远，现在有点太平了（我知道我之前说过扁平，但是我认为有光应该让场景更加的立体）」。** 方向改了（`TASTE.md` 第 1 节最后一行）：扁平是画法，不是没有体积；把真的光照加回来（受光背光的台阶、成块的投影、透光、叶面的高光、圆的茎、水接影子），再用画法收。依据是 `Docs/art/LOOK_STUDY.md`（他自己的 Blender 河就是「漫反射 → 3 到 7 级硬边色带 → 透光 → 空气」，有真投影）和 11-12 他认可过的逆光透光版。**正在跑：Blender 的子 agent**，加总参数 `FORM`（0 = 现在的平涂），出 0.5 和 1.0 两档，`Logs/previews/form/`（`river_form05_*`、`river_form10_*`、`sheet.jpg`、`zoom.jpg`），不带 `--blend`。他上一条里我问的四个问题（照透叶的比例、水压不压暗、两张参考图以哪张为准）没逐条回，这一趟按我的推荐做：叶面保留翠绿、背景青蓝、水保持亮。**这对 Unity 的影响大**：游戏里阶段 1 把河的所有表面做成了不受光的平涂（依据是当时 Blender 不受光），光定了以后叶子要改回受光加投影，帧率要重新看。Unity 阶段 3b（修水）还在跑，和光无关，照常做。
- **（11-15）Unity 阶段 3b 交回来了，我看了 `stage3b_2.png`（近岸）和 `stage3b_3.png`（河心），通过，给 Roma 看了 `stage3b_2.png`（已存 `Docs/shots/river/current_game_rowing.png`）。** 修好的：颗粒带（域扭曲、软阈值、带让颗粒变稀而不是压淡）；斜穿水面的直线是 5 米长的尾迹，改成短划、3 米、往后淡掉；倒影的方块（横向模糊加大、拖的长度沿水面变化）；涟漪的弧两头收尖、长短不一；船、桨、Lulu、小狗在第三章用 `_Hero`（`Lulu/Toon` 的每物体属性加全局 `_LuluHero`，别的章是 0）不被叶影压暗，船回到亮橙；近处消隐从 Bayer 换成按像素的哈希、距离收到 0.9 到 1.15 米；**泥岸露出来了**：`RiverCourse.GroundHeight` 在岸线外 0.5 米加了一道高出水面 0.13 米的「唇」（`BankLip`，设 0 回到原来；原因是画好的泥和土一直在水下）。检查（子 agent 跑的）：编译、测试 15/15、出包、第三章起（`Logs/run_20261115_stage3b_river2`，最终包）和五章（`Logs/run_20261115_stage3b_full`，最后两处材质微调之前的包）自动通关干净；河 110 到 118 帧；别的章前后一样（`stage3b_other_chapters.jpg`）。还差：颗粒比 Blender 淡；1 到 2 米处的大叶有时挡住小半个画面（要镜头避让）；没有深色小鱼群；主角花；干笔触；**光**（游戏里的河还是不受光的平涂，等 Blender 的光定了再搬）。阶段 3a 加 3b 的改动未提交。`RIVER_PORT_PLAN.md` 第 7、8 节有参数表。
- **（11-15）Blender 把真的光照加回来了（第十九步，`FORM`，默认 1.0），我判断还没到，给 Roma 看了并排图并说明：`Logs/previews/form/sheet.jpg`**（上面两张参考；每个机位「平涂 / FORM 0.5 / FORM 1.0」）。做法：`flatten()` 读到的真实光切成四级硬边色带（`FORM_CUTS`、`FORM_LEVELS`，每级改明度、冷暖、饱和），边上加世界噪声；太阳角直径 6°（小影子落进半影被色带切掉，影子成块）；水在叶影里是 0.72；晕染降到 0.7。`FORM=0` 回到上一版的平涂。没带 `--blend`，`current_*.png` 还是 11-15 早上被否的那版阳光。我的判断：叶子有体积了、没有回到迷彩；但整体偏暗偏青，离光的参考图那种「亮的黄绿衬在暗的冷色上」还远，侧面机位最闷；花瓣也被切出明暗变成偏橘（没让它改）。**连着三版光都没到，我换了做法：先出一轮光的概念图把目标定下来**（第 5 轮，8 张 1K，`Tools/concepts/river_round5_light.json`，输出 `../../01_source/generated/scenes/river/round_5_light/`；以 `form/river_form10_boat.png` 当画布、`target_river_light.png` 当光的样本，每张试一个维度：照样本、头顶整片透光、暗框亮心、成块的投影、保留翠绿、强纵深、仰视、柔和的晨光）。出完自评、拼联系表、打开给 Roma 打分。
- **（11-15）第 5 轮光的概念图出了，等 Roma 打分：`../../01_source/generated/scenes/river/round_5_light/sheet.jpg`、`scores.md`**（8 张，07 作废：模型换了人物）。我的推荐 03（四周暗中间亮）加 05（保留翠绿、被照透的大叶）。这一轮告诉我 Blender 差在哪：每片叶的叶缘要有亮边、叶面有成块的淡青白高光、被照透的叶整片发亮且叶脉粗而清楚、近处的暗叶要真的暗、亮暗面积大约各半。他选了以后：把选中的那张当光的目标（存 `Docs/art/reference/target_river_light_final.png`，要不要出 2K 看情况），让 Blender 的子 agent 照着做。花费：这一轮约 1 美元，出图累计约 6.3 美元，没核对账单。
- **（11-15）Roma 否了第 5 轮全部概念图（「不要使用任何的这些图片」），并说清了他要的**（`TASTE.md` 第 1 节最后一行；他圈了红线的图存 `Docs/art/reference/target_river_colour_darks_marked.png`）：荷叶现在的颜色好看、保留；整个场景太亮；要两处暗：叶子后面的背景压暗，荷叶下面（茎那一层）是很深的阴影；我们画面里全是亮的荷叶所以没有明暗对比。**这三天关于「光」的各种做法（光斑、照透、冷暖两面、`FORM` 真实光照、重新打光的概念图）都不是他要的，默认全关，开关留着。** 正在跑：Blender 的子 agent 做「暗」：叶子回到 11-14 通过的平涂上色；按「头顶被盖住多少」把茎、下层叶被盖住的那一块（成块、有形状的边）、岸、叶下的水压到深森林绿，最上面的叶子不压；背景（FAR、空气）回到深森林绿；天出两版（1 暗的，2 蓝天），`Logs/previews/darks/`（`river_darks1_*`、`river_darks2_*`、`sheet.jpg` 含灰度缩略图、`zoom.jpg`），不带 `--blend`。蓝天是他 11-14 选的，和「背景压暗」冲突，出来以后请他选。Unity 阶段 3a、3b 未提交（问过两次没回）。
- **（11-15）「暗」的第一版做了，等 Roma 看：`Logs/previews/darks/sheet_for_roma.jpg`**（最上面他圈红线的参考；每个机位「11-14 通过的那版 / 现在」）。`scene_layers.py` 第二十步，LOOK 块 `DARK*`：`build_dark_map()` 把每片叶按自己的倾斜平面竖直投下去记高度，`dark_apply()` 让低于头顶那片叶 0.45 米以上的表面推向深森林绿，边就是上面那片叶的轮廓；叶子只被 2.6 米以内的叶压暗（`DARK_REACH`），茎、岸、草在叶下就暗，水推向深青；FAR、`AIR_COLOUR` 回到深森林绿，按深度往森林绿推（`LIGHT_DEPTH*`）；`FORM`、`LIGHT`、`SUN_PATCH`、`SUN_THROUGH` 默认都关了。**脚本默认值是子 agent 的那版（带 40 片高叶 `LIGHT_ROOF`、暗的天）；给 Roma 看的是我用 `--set` 调的一版，还没写进默认值**：`LIGHT_ROOF=0`（高叶把顶上的暗背景盖成了亮的）、`DARK_LOW_Z=(0.6,1.2)`（侧面机位前景大叶不再整片变暗）、`DARK_KEEP=0.04`、`DARK_COLOUR=(0.03,0.19,0.14)`、`LIGHT_DEPTH_RANGE=(6,30)`、`LIGHT_DEPTH=0.75`；图是 `Logs/previews/darks/tune1_*.png`（1280）。我的判断：方向对了。侧面：下层叶上有清楚的、叶子形状的暗块；近景：茎那一层是一条暗带；贴水和船后：中远处暗下去了。问题：远处亮黄绿的叶被压成了发褐的橄榄色；贴水机位的水变灰了一点；船后机位左上的暗块有点突兀；暗还不如参考图深而浓。子 agent 还出了蓝天的一版 `river_darks2_*`（顶被高叶盖住，看不出差别），没给他看。
- **（11-15）Roma：「先把天空改成蓝的（原来的样子），然后才能评估方向对不对」。** 蓝天是定了的，不再提暗的天。重渲了蓝天版，等他看：`Logs/previews/darks/sheet_blue_sky.jpg`（`tune2_*.png`，1280；参数是上一条的 `--set` 加 `SKY_CAM=((0.74,0.88,0.96),(0.38,0.64,0.92)) SKY_MOTTLE=0.5 SKY_MOTTLE_COLOUR=(0.97,0.98,1.0) SKY_MOTTLE_SCALE=4.0`）。**这组参数仍然没写进脚本默认值**（默认值里天是暗的、有高叶），他认可方向以后一起写。蓝天下：船后和贴水机位顶上是蓝天，远处的叶墙是深绿的剪影；暗的面积主要在叶下和中远处。
- **（11-15）Roma：「提交一下」。已提交（见 `git log` 最新一笔，`cli/build`，没推送，`git fsck` 干净）**：Unity 阶段 3a、3b；Blender 第十六到二十步。提交前我把他正在看的那组参数（蓝天、`LIGHT_ROOF=0`、`DARK_LOW_Z=(0.6,1.2)`、`DARK_KEEP=0.04`、`DARK_COLOUR=(0.03,0.19,0.14)`、`LIGHT_DEPTH_RANGE=(6,30)`、`LIGHT_DEPTH=0.75`）写成了 `scene_layers.py` 的默认值，`Docs/shots/river/current_*.png` 和 `compare_20261115.jpg` 换成了这一版（1280，**他还没说方向对不对**）；`.blend` 没重存。这条 PROGRESS 的记录本身在提交之后，未提交。等他回：「暗」的方向对不对。
- **（11-16）Roma 看了蓝天加暗的那版：「材质，颜色目前都对的」。两个形状问题：荷叶互相穿插；荷叶的轮廓钝、有很多直角，要圆润**（他明说圆润比之前的「低多边形」重要，`TASTE.md` 第 1 节最后一行）。正在跑：Blender 的子 agent：① `leaf()` 的轮廓和起伏做圆（不改主随机数的抽数，给一个平滑程度的参数）；② 叶对叶、茎对叶的相交检查，加 `LEAF_MOVE`、`LEAF_SKIP` 钩子，用最小的挪动（优先挪高度让它们一上一下叠着）消掉四个机位里看得见的穿插；材质和颜色一个数不动。图存 `Logs/previews/round/`（`river_round_*`、`sheet.jpg`、`zoom.jpg`），带 `--blend`。**之后要做的**：游戏里的荷叶是 `export_river_assets.py` 从这个脚本导出的，轮廓变圆以后要重新导出并 Sync；叶下的暗（`build_dark_map()` 的做法，子 agent 说搬进 Unity 就是一张烘好的遮挡图加每个材质一次采样）也还没搬。这版通过以后存 `approved_20261116_*.png`。
- **（11-16）Roma：「没错这个很好，这版可以标注为MVP通过版」。河的 Blender 画面 = MVP 通过版**，存成 `Docs/shots/river/approved_20261116_{boat,low,side,close}.png`。他接着要玩这一段：游戏里还是 11-15 的包（没有圆叶、没有叶下的暗、没有挪叶），下一步就是把这版搬进游戏。
- **（11-16）图书馆、塔脚和音乐厅、塔的第 1 轮概念图出完，等 Roma 打分**（DECISIONS_LOG 54）。`../../01_source/generated/scenes/{library,hall,tower}/round_1/`（`sheet.jpg`、`scores.md`，我的自评已写）；批量文件 `Tools/concepts/{library,hall,tower}_round1.json`。共 29 张 1K（24 张加 5 张重出），估约 4 美元，账单没核对。我的推荐：图书馆 05、08；音乐厅 03b、07；塔 04b、07。整轮的问题：比河平、更像一般童书插画，色块里的晕染少；Lulu 看起来像人类小孩；机器人是带关节的假人；一到很多萤火虫就成颗粒。`PROMPT_KIT.md` 有三处要改（风格块还写着干笔触的边；图书馆调色板的 shafts of light 和禁用块冲突；「不画别的人」对第五章的女孩要有例外），还没改。
- **（11-16）河在游戏里的第二趟做完，河到此先放下，没提交。** 细节在 `Docs/RIVER_PORT_PLAN.md` 第 10 节。水调深了（水面明度中位 172–182 → 133–136，通过版 138–153）；第二遍避让（看得见的叶对叶 235 → 74 对，茎穿叶 408 → 223，工具 `-river-dump` 加 `Tools/diag/game_seams.py`）；挡船的近叶在画面中间提前溶解（`RiverLife.nearTier` 默认 2）；香蒲换平涂材质；`38_ch3` 整张褐色修了（路线走完不再拍换章图）。检查是子 agent 跑的：编译、BuildAll、15/15、出包、第三章 `run_20261116_river25`、五章 `run_20261116_full3` 干净，河段 105 fps。图：`Logs/previews/round/game_before_after.jpg`、`game_vs_approved.jpg`、`nearfade_settings.jpg`。**河以后有空再修的清单**：① 近叶溶解的边是破碎的块，和「边缘干净」相反，要改成干净的弧或者整片淡出（`nearGrain.z`）；② 开阔段远处的尖塔是 `GardenTrees` 的柏树（Roma 11-11 要的后花园，Toon 材质），要不要换要问他；③ 茎穿叶还剩一半；④ 水里大块的深绿倒影还偏少；⑤ 香蒲模型本身是方的，要换生成的资产；⑥ `-chapter 3` 直接进河时开头约 6 秒是旧布局然后跳一下（正常游玩看不到）；⑦ Blender 里 close 机位两片侧看的叶像木板、side 机位一根花茎截断；⑧ 游戏里没有主角花；⑨ 叙事改的撞船、水下、圣水池代码没跟。
- **（11-16）通过版搬进游戏，第一趟做完，没提交。** 细节和所有参数在 `Docs/RIVER_PORT_PLAN.md` 第 9 节。① 六个荷叶换成 `plant_lotus_disc*_v2.fbx`（96 点一圈，864 三角形；`export_river_assets.py` 现在读 `scene_layers.py` 的参数并在导出前逐顶点核对）。② 叶下的暗：`RiverLife` 摆完叶后在工作线程画一张俯视遮挡图，`LuluRiver.hlsl` 的 `LRDark`/`LRDepth`，叶、茎、岸、水各采样一次；远处压暗也补上了；数值在 `RiverLook.cs` → `Resources/River/dark_look.asset`；开关 `-perf-dark off`、`-autopilot-compare dark`。坑：`Shader.SetGlobalColor` 在这个工程里不转线性，全局颜色用 `.linear` 加 `SetGlobalVector`。③ `RiverLife.Untangle()`：摆放时挪开相交的叶（8562 片里挪了 1695、去掉 10、还有约 1060 片大叶相交没解；茎穿叶没处理）；开关 `-perf-untangle off`。检查（子 agent 跑的，我没重跑）：编译、BuildAll、15/15、出包、第三章和完整五章（`Logs/run_20261116_full2`）都干净；河段 98–115 fps。图：`Docs/shots/river/compare_20261116_game.jpg`、`current_game_rowing.png`。**我看图后认为还差的**：水偏白、倒影里的暗比通过版淡；香蒲是旧的方块模型；河后半段开阔处远处的叶还是一排尖塔（游戏里没有 `LEAF_FAR_FACE`）；近处大叶有时挡住半个画面；自动通关最后一张 `38_ch3` 是整张棕色（这一趟之前就有，没查）。
- **（11-16，接上一条）两趟做完。** 他看了第一趟说「好多了」，加了一条：叶缘不平整，要和参考图一样干净分明（干笔触的齿去掉）。现在的默认值：`LEAF_ROUND=1`（一圈 120 点）、`LEAF_FOLD_SOFT=1`（折边改成平缓卷起）、`LEAF_FAR_FACE=0.3`（远墙的叶转向镜头，不再是一排尖塔）、`BRUSH_TEETH=0`、`BRUSH_WOBBLE=0`、`LEAF_MOVE`（六个数，第六个是缩放）、`LEAF_SKIP`、`BUD_MOVE`。四个机位里看得见的相交从 189 处降到 28 处（子 agent 的数，我只看了图）。查相交的工具：`scene_layers.py --id-pass`、`--leaf-table`，`Tools/diag/leaf_seams.py`、`leaf_fix.py`。图：`Docs/shots/river/current_*.png`（1920）、`compare_20261116.jpg`；`.blend` 已存这一版。**我看到还剩的**：close 机位中间两片侧着看的叶像两根交叉的木板、上面有小方块；side 机位一根花茎在大叶面上截断（约 x1365 y510）；远处几处小相交。导出脚本 `export_river_assets.py` 自己抄了一份旧的 `leaf()`，要同步三处（120×10 采样、缺口圆角、软折边）再 `--version 2` 导出。
- **Roma 的新要求（11-14）：试图的时候直接把图片打开给他看。** 用 `explorer.exe "<反斜杠的绝对路径>"`（返回码 1 是正常的；`cmd.exe /c start` 在 Git Bash 里不行）。已存进会话记忆。
- **干笔触的边缘做好了（Blender 合成器），Roma 还没评价。** 子 agent 在 `PAINTERLY_RECIPE.md` 加了第 6 节（七种做法、选了整幅慢起伏加强边上的鬃毛齿），`scene_layers.py` 的 LOOK 块加了 `BRUSH_*`（`BRUSH=0` 关，和以前逐像素一致）。我看了 `Logs/previews/brush/zoom_side_levels.png` 和 `river_brush_boat.png`：边缘有细毛了，整幅看很轻，色块内部没有颗粒；离目标图的差别是齿太细太匀，像绒毛，不像干刷的碎块。**`Docs/shots/river/current_*.png` 还是没有干笔触的那一版，场景文件也还没重存**，等颜色定了一起出。搬进 Unity 时这个效果是屏幕空间的，镜头动会游，文档 6 节里写了三种办法，没试。
- 下面这一条是摆放之前写的，前两项已经解决：船后机位右侧有两朵花被叶子切断（1920 图上约 x 1460 到 1700、y 210 到 350，和 x 1390 到 1520、y 450 到 570）；没有一朵花是画面的主角；边缘没有干笔触；莲蓬在场景里太小太暗，几乎认不出；花心的黄看不到。
- 岸又调了一遍（泥断成几块、苔伸到水边、土少苔多），已写进脚本默认值。
- 花费累计：Tripo 50 点（余 15150）；出图三轮 24 张 1K 或 2K 加 1 张 2K 加 8 张设定图，按公开单价估约 3.3 美元，实际账单没有核对。
- 下一步（第 1 轮时写的，仍然有效）：Roma 打分 → 按最高分出下一轮（1K）→ 他说可以了，那张重出 2K 存成 `Docs/art/reference/target_river_final.png` → 列资产清单报价 → 生成荷花等资产（Tripo Studio 网页，还没真正跑通过）→ 改 Blender 场景。

**2026-11-12 · 河：Roma 否了游戏里的那一版，改成先在 Blender 里定画面；叙事改了（撞船、水下、圣水池）（等 Roma 看 Blender 的图）**

- Roma 的话：做的不好，岸边都是圆形的；要通过 Blender 做场景；喜欢 `target_river2_1_layers.jpg`、`target_river2_4_palette.jpg` 的层次感。DECISIONS_LOG 46。
- Blender 场景：`Tools/blender/river/scene_layers.py`（命令在文件头）。渲出的三张在 `Docs/shots/river/m_blender_layers_boat.png`、`_low.png`、`_side.png`；场景文件存在仓库外 `../blender_river/river_layers.blend`，Roma 可以直接打开。
- **游戏里的河没有动**，还是下面一段那一版（圆包、岸坡都在）。Roma 认可 Blender 的画面以后才搬：叶子做成资产、按层摆放、去掉岸和苔藓包。
- 叙事：`Docs/source/Lulu_Final_Narrative.md` 第三章结尾、第四章开头、0.10 的表、附录 C。**代码一行没改**：撞船、水下游泳、圆盘下的水道、圣水池、第四章反过来走，都还没做。`Docs/COVERAGE.md` 也没更新（J06 变了意思，J07 到 J10、K08 是新的）。
- Roma 看了第一版：「任何细节都没有」。第二版加了细节：叶脉、淡色的叶脐和叶缘、笔触色斑、卷起的叶缘、锈色的枯叶、莲蓬、三层花瓣的花和花苞、芦苇和香蒲、带缺口的浮叶、浮萍、落瓣、茎周围的水圈、水纹、朝不同方向的小鱼群、背景的竖向笔触、光柱、光点、带线和坠子的球；船、桨、Lulu、小狗换成了游戏里的模型。出图 2560 宽，厚涂的笔刷从 5 降到 3。现在四张：`_boat`、`_low`、`_side`、`_close`。
- 第二版我看了 `_boat` 和 `_side`；`_low`、`_close` 只看了色斑调淡之前的那一轮。没验证的：这个画面搬进 Unity 以后是不是还是这样（光、雾、厚涂滤镜都不是同一套）。
- 我看到的问题：远处的大叶墙偏灰蓝、发闷；正前方的天空还是一片空的淡青，背景的竖向笔触几乎被叶子挡完；花少而小，深红的那几朵像星形；Lulu 是站姿沉进船里的，不是坐姿。
- Roma 看了第二版：「好多了，现在这画风非常的可爱」，接下来要花时间的是光影，给了光的参考（逆光的花，贴在对话里，原图在 `01_source/reference-for-claude/art/734512ebf5e27f55b96c42ffd48be178.jpg`）。第三版只做光：太阳放在船的前方偏低（逆光）；叶和花瓣透光（背面受到的光，连同落在上面的影子，从正面发出来），每层透多少不一样；几乎去掉了自发光；天空改成蓝天和云，远处是暖的亮光而不是冷雾；远处的叶墙从深蓝改成亮的黄绿；水边加了一层压暗的近景叶和深红花苞；光柱改成两边虚、向下淡出。图：`Docs/shots/river/n_blender_light_boat.png`、`_low.png`、`_side.png`、`_close.png`（`m_blender_layers_*` 是加光之前的第二版，留着对比）。
- 第三版最后一轮（修光柱、调近景叶颜色）之后我只看了 `_low` 和 `_close`；`_boat`、`_side` 看的是前一轮。
- 第三版我看到的问题：近处的暗叶还是偏灰橄榄色，不如参考图的暗部那样又深又纯；花还是少而小，参考图里花是主角；叶子上别的叶子投下的影子有，但不够成形。
- Roma 看了第三版：荷叶的感觉是对的；要更紧凑；完全没有土地和岸边不对，要有点泥土，增加层次；荷花太 blocky、没有流线型，要唯美；让我看 `01_source/reference-for-claude/river/` 整个文件夹的参考图（我都看了，含 `2.jpg`、`3.jpg`、`reference-1.jpg`、`reference-2.jpg`、`LULU-river.jpg`）。第四版：河道水面从约 9 米收到约 5.5 米、弯得更急，各层往河心收到 20 米以内，头顶探出的大叶多了三倍；加了低矮的泥岸（出水的泥滩、两级台地：泥、土、苔）、岸线不直有小湾、草丛、卷着的蕨、垂藤、水边的卵石；荷花重做（每瓣是 9×6 的曲面，勺形、向外翻、瓣尖回翘，四圈由外到内越来越收，黄色花心和花蕊；花苞是包起来的），花放大并放在水边；茎改成 S 形；背景的竖向笔触去掉了（从船上看像城市天际线）。图：`Docs/shots/river/o_blender_bank_boat.png`、`_low.png`、`_side.png`、`_close.png`。四张我都看了。
- 第四版我看到的问题：**泥岸不好**：是一条红褐到绿的渐变带，没有分出层次，也没有笔触，在 `_close` 里最明显；卵石是一坨坨蓝紫色，偏大、颜色不对；中景的荷花还是有折角，只有近处那朵（`_low` 左边）是柔的；近景偶尔还有叶子占掉画面一大块（`_boat` 左侧）；船道上浮叶太多，船压在浮叶上。
- 我丢在仓库外的文件：`C:\Logs\previews\river_layers_boat.png`、`_low.png`、`_side.png`（第一次渲图路径写错）。按规则我不删仓库外的文件。
- 下一步：等 Roma 看 Blender 的图。

**2026-11-12 · 河，按新美术说明做的第一步：拨开的高草、丰富的配色、小鱼群、岸的过渡（等 Roma 看）**

- Roma 看了第一幕的第一步，说：我提的那几个问题先搁置、记下来，做下一个场景（河）。**第一幕搁置的问题就是下面一段「我看到的问题」那五条，没有动。**
- 河的说明：`Docs/art/reference/target_river2_brief.txt`，参考图 `target_river2_4_palette.jpg`（配色）、`_5_tall_leaves.jpg`（进场的高草）、`_6_fish.jpg`（鱼群）。交互先留空。
- 做完了什么（DECISIONS_LOG 45）：`Thicket`（后门到码头的高草，会分开）；配色（水、河床、荷叶五个色层、四色的花、彩色的球、荷叶下的空气）；鱼群（330 群，各游各的方向）；岸（六层过渡，岸坡放缓）。
- 同一天 Roma 又发了一张颜色参考（逆光的红粉色花）：花改成淡粉、玫红、深红一个色系，花瓣透光；草丛里加了高过头顶的花。
- 怎么验证的：测试 15/15（改花色之前跑的，之后只改了颜色和草丛里的花，没重跑）；出包 `0 errors`；`Logs/run_20261112_riv5`（从第三章后门起，到进音乐厅后手动结束）没有 `STUCK`、`ERROR`、`Exception`、`Fail`；河平均 136 帧（上次 195）。五张存在 `Docs/shots/river/k_painted_1…5`。
- 没验证的：第一、二章这一版没跑（`BuildLibrary` 加了 `Thicket`，从图书馆里面走出后门的那一下没看）；第四章以后只看到进场；草分开、鱼游、球上升都是动的，只看了静态图；完整五章自动通关没跑。
- 我看到的问题
  - 穿过草丛只有 12 米，走过去大约 5 秒，「一点点拨开」的时间不够。要更长得挪码头或者让他在草里走慢。
  - 草丛的草叶是一个绿，三个色层只在立叶上看得出。
  - 彩色的球还是偏平，像贴上去的圆片。
  - 河床的石头仍然像铺地（上一轮就有）。
  - 左岸个别地方红褐色的泥土块边缘还是清楚的。
  - 参考图 4 里球下面挂着的线和小篮子没做。
- 下一步：等 Roma 看。

**2026-11-12 · 第一幕，新画风第一步：蓝色清晨、远山、色团式风沙、厚涂（等 Roma 看）**

- Roma 的说明：`Docs/art/reference/target_dawn_brief.txt`，参考图 `target_dawn_1_blue_hour.jpg`（清晨的蓝、近景虚化的镜头）、`target_dawn_2…3_far_hills.jpg`（远山）。场景的形态他满意；要厚涂画风、远景的山、风沙不要颗粒。
- 做完了什么（DECISIONS_LOG 44）
  - 时间轴：日出前的蓝 → 紫 → 桃色日出 → 金色（坡顶）。日出前没有太阳、没有影子、没有星星。
  - 天空：三个色阶的平涂云块；三层远山，塔站在缺口里。
  - 厚涂滤镜 `Lulu/Painterly`，全片开着（`ProjectSetup` 往渲染器上加了 URP 的全屏通道）。
  - 风沙：`SandWind` 重写（色带和色团，没有粒子点）；沙地上有随风滑动的浅色带和笔触。
- 怎么验证的：测试 15/15；出包 `0 errors`；`Logs/run_20261112_dawn5`（只跑了第一幕到进图书馆，然后手动结束）没有 `STUCK`、`ERROR`、`Exception`、`Fail`；荒原平均 346 帧（上次 531，滤镜的代价）。看了第一幕每一张，六张存在 `Docs/shots/desert/e_dawn_1…6`。
- 没验证的：**第二章以后这一版没跑**，滤镜在图书馆、河、音乐厅、塔上的样子只看了进图书馆前的一张草地（草丛被抹成色块，看着可以）；尾声最后回到黎明的那一段没看；风沙和云是动的，静态图看不出动起来对不对；完整五章自动通关没跑。
- 我看到的问题
  - 蓝到紫的过渡中段（`e_dawn_3`），远处的沙丘偏灰。
  - 近景虚化（参考图 1 的镜头）还没做：现在近景没有东西可以虚。要等草、花这些资产。
  - 尘雾色团在静态图里很淡，几乎看不出。
  - Lulu 的模型在蓝色清晨里还是暖黄色、偏亮，没有融进画面。
  - 坡顶以后的草地和柏树还是旧的。
- 下一步：等 Roma 看。之后按他的话调；我打算接着做的是近景的草和花（虚化）、收集音符时的画面。

**2026-11-11 · 河，按 Roma 第三次意见重做：画出来的河床和岸、铺开的摆放、不规则的两岸、后花园（等 Roma 看）**

- Roma 看了第三步：「总体来说还是没有达到我预期的效果」，四点意见见 DECISIONS_LOG 43；新目标图 `Docs/art/reference/target_river_5_bank.png`。
- 做完了什么
  - 新着色器 `Lulu/RiverGround`（材质 `river_ground.mat`，用在 `river_valley` 上，原来盖在河床上的沙皮 `river_bed` 不要了）：按相对水面的高度在世界坐标里画一张图。水下是浅沙、成片的平石（每块一个色调、细石缝）、散石子、两种绿的苔藓；水线处没有线；水上由一张慢噪声决定这段岸是石、泥还是草，高处草一舌一舌地盖上来。
  - `RiverCourse`：两岸各有自己的线（`SideWidth`：收窄放宽 ±2 米、偶尔 5 到 6 米深的港湾、岸线细碎起伏），`HalfWidth` 是两岸里近的那一边；岸坡 1.3 到 7.5 米不等；岸后的地面起伏、向河谷边缘抬高；船可以划进港湾。码头和塔脚水池保持原样。
  - 河的后半段：不再是直河。继续蜿蜒（摆幅约 13 米），水面约 12 米宽，到 z 1620 才直、放宽到 25 米接盘面。两岸种柏树（近水零散几棵、远处成排，约 500 棵），岸边的立叶稀稀拉拉延续下去。河谷两边的墙改成深绿。
  - 摆放：浮叶全河面铺开（多数小，约一万片）；鱼 560 组、每组 1 到 4 条，散开；水草全河都有、只有疏密；3D 石头只留大的；河床苔藓片模型不再用。草丛长进浅水；岸上的苔藓包改成一段有一段没有。
- 怎么验证的：测试 15/15（河道那条测试按新形状改了）；出包 `0 errors`；`Logs/run_20261111_river11`（从第三章起）`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；帧率河 195（上一轮 243）、音乐厅 269、塔 245、尾声 413。看了六张，三张存在 `Docs/shots/river/h_…`、`i_…`、`j_…`。
- 没验证的：荒原和图书馆没跑；真人划船进港湾、过弯的手感；漂流段（自动前进）在弯道上的感觉；目标机器帧率。
- 我看到的问题
  - 河床的石头是规则的多边形格子，仍然有点像铺地；离目标图那种大小混杂的石头还有距离。
  - 开阔段的花在太阳下是白底橘边，过曝；岸上石头的那几段偏白。
  - 上岸处（盘面，`10_ch4.png`）没动：盘面前一条深青色的带子、水面上方块状的亮斑还在。**「后花园」目前只是弯河加柏树，没有花园本身的东西（花坛、小径、拱门之类）。**
  - 河比上一轮慢了两成（多了一万片浮叶和每像素的画）。
  - `ASSETS.md`：`plant_bed_moss` 两个模型现在没在用。
- 下一步：等 Roma 看。

**2026-11-11 · 河，第三步：水下的东西（Roma：没达到预期，见上）**

- Roma 看了层次：「没问题，继续。」
- 做完了什么（`RiverLife`，DECISIONS_LOG 42）
  - 鱼群：110 群，每群 7 到 18 条，用 `prop_fish`；整群朝塔游、左右游荡，每条在自己位置上小幅摆动、摆尾；靠近船 2.4 米会让开；深色背为主，九条里一条浅桃色；每八群里一条独行的大鱼（约 1 米）。原来的小胶囊只在模型缺失时才画。
  - 河石：新资产 `env_river_stone`、`_b`、`_c`（浅色平顶、几个大面，`_c` 顶上有苔），比原来密、大一些；岸边每隔十几到三十米有一组大石露出水面。
  - 水草：新资产 `plant_water_weed`、`_b`、`_c`（带状叶，朝水流方向倒；`_c` 宽叶），按一张慢噪声成片出现，随水流慢慢摆，顶端留在水面下。
  - 河床苔藓片：新资产 `plant_bed_moss`、`_b`。**截图里我没认出它们**（可能和河床颜色太近，也可能没画出来），没查清。
  - 船：模型里加了一层底板（`boat.py` 的 `floorboards`），高过水面。船里那条灰色没有了。
  - 资产 56 个；`ASSETS.md` 手写表补了荷叶 d/e、浮叶、河石、水草、苔藓片、鱼。
- 怎么验证的：出包 `0 errors`；`Logs/run_20261111_river9`（从第三章起）`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；帧率河 243、音乐厅 281、塔 257、尾声 428。测试 15/15。看了河五张（三张存在 `Docs/shots/river/e_…`、`f_…`、`g_…`）。
- 没验证的：荒原和图书馆这一轮没跑（没动）；鱼和水草的动态从截图看不出来；目标机器帧率没量。
- 我看到的问题
  - 鱼在截图里是水下一道道深色的短条，认不出是鱼（从船后低角度看是缩短的，又被涟漪折弯）。动起来可能好些，要 Roma 看。
  - 画面底部水下有几处方块状的亮斑或暗斑（`07_c3_t0165.png` 左下、`08_c3_t0205.png` 中下），像是低分辨率的阴影，原因没查。
  - **第一次看了河的后半段（`g_game_open_river.png`）：两边是灰色的直墙，花在太阳下偏黄，岸是一条直线。这一段还没按目标图做过。**
  - 光柱仍然看不出来；岸上的苔藓堆还是光滑的大圆包。
- 下一步：等 Roma 看水下。然后第四步花和船，再是河的后半段。

**2026-11-11 · 河，第二步：层次（Roma：没问题，继续）**

- Roma 看了清水：「看起来还可以，我很想看看加了层次是什么感觉。」
- 做完了什么
  - 荷叶模型第三版（`Tools/blender/river/lotus_leaf.py`）：边缘有大的波瓣、叶脉之间的小缺口、一道通到茎的裂口和一两处撕口；十几条叶脉（略凸起、颜色更浅），中心一个浅色的点；茎是一条长弧线。五种变体（新增 `plant_lotus_leaf_d`、`_e`）。
  - 河上的叶子分三层（`RiverLife`）：低层小叶在头顶上方、中层是屋顶、高层最大最高、逆光发亮。原来是随机高度。
  - 水面一层：浮叶 `plant_lily_pad`、`_b`，沿两岸成片，偶尔在河中间；每片的影子透过清水落在河床上。
  - 屋顶缺口处的斜光柱（`fx_light_shaft`，跟着太阳的方向）。**截图里我没看出它们，可能太淡。**
  - 修了：近处挡镜头的低叶子（抬高、外移、缩小）；岸边那条浅线变细（原来把船里的积水染白了）；塔脚盘面的光网调到很淡。
  - 资产 48 个。
- 怎么验证的：出包 `0 errors`，`Logs/run_20261111_river7` 整条 `route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；帧率荒原 509、图书馆 394、河 225、音乐厅 228、塔 216、尾声 372。看了河两张（`Docs/shots/river/c_…`、`d_…`）和塔脚一张。
- 没验证的：测试这一轮没跑（没动测试覆盖的逻辑，`RiverLife` 只加了画的东西）；河的后半段没看；帧率比上一轮各章都掉了一成多（不透明贴图和深度图的代价，加上河里多画的东西），目标机器上没量。
- 我看到的问题：船里还有一条灰色（船底低于水面，水画进了船里）；石子还是深色圆块；鱼没做；没有水草和苔藓；苔藓堆还是光滑的大圆包；光柱看不出来；ASSETS.md 的手写表没补新资产。
- 下一步：等 Roma 看层次。然后第三步水下的东西（鱼群、石子、水草），第四步花和船。

**2026-11-11 · 河，第一步：清澈的水（等 Roma 看；荷叶、鱼、花都还没做）**

- Roma：荒漠过了，细节以后再回来加。下一个是河（荷叶那一段）。四张目标图在 `Docs/art/reference/target_river_1…4`：前三张是巨大荷叶下的层次和透光，第四张是清澈见底的水（鱼群、石子、隐约的水草和苔藓）。要非常有层次感；整体颜色仍然参考《风之旅人》，不要太复杂。
- 我定的做法（已告诉他）：水、光、空气、颜色在 Unity 里直接做；荷叶、茎、花、石子、水草、鱼在 Blender 里建。顺序：① 水和水底 ② 荷叶的造型和三层 ③ 水下的东西 ④ 花和船。颜色一个绿色系，暖色只留花和船。
- 第一步做完了什么
  - `Lulu/Water` 重写：透过水看到水下（管线的不透明贴图）、涟漪折射、越深越是水自己的颜色（按水深算，不按视线长度）、水底的光网（只在太阳照到的地方）、水面的菲涅耳反光和白色闪点、岸边一条浅线。
  - **`ProjectSetup`：管线开了深度图和不透明贴图；渲染器的深度图改在不透明物体之后生成**（Unity 6 默认在透明物体之后，水读不到；我为这个错判了三版，以为是水底太暗）。
  - 河床不再是平的：岸边浅、中间最深 2.8 米、沿途有起伏（`RiverCourse.GroundHeight`）；水下铺一层浅色沙（`river_bed`）；水底撒石子（`RiverLife`，用现成的 `env_rock`）；荷叶的茎和花扎到河床。
  - 划船镜头俯角 5 → 12 度。
- 怎么验证的：编译干净，出包 `0 errors`，`Logs/run_20261111_river5` 整条 `route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；帧率荒原 518、图书馆 448、河 271、音乐厅 251、塔 249、尾声 438。看了河两张（`Docs/shots/river/`）和塔脚一张。
- 测试 15/15（河床改完以后跑的）。
- 没验证的：深度图和不透明贴图对目标机器帧率的影响；河后半段（开阔的大河、冲向塔）没看。
- 我看到的问题：**塔脚的盘面上现在满是白色的光网线，太花**（盘面的水也用这个着色器，要把那里的光网调低）；河口靠盘面的地方是一条深青色的平带；船里面是一块灰色；石子是几团深色的圆块，还不是石子的样子；鱼还是原来的小深色条。
- 下一步：等 Roma 看水。然后第二步，荷叶。

**2026-11-11 · 荒漠第二轮：只做氛围（等 Roma 看）**

- Roma 看了第一轮：方向和颜色是对的。三条意见：① 草、石头这些资产都不符合画风，全部去掉，以后单独设计，先把场景的氛围做好；② 要有一点沙尘暴、雾，云也要设计；③ 光：是早上，太阳直射 Lulu 的眼睛，玩家看到的太阳特别耀眼。
- 做完了什么
  - 荒原上的草、石头、灌木、开场那几根草茎全部不摆了（`SceneBuilder.WastelandDressing = false`）。声源、风滚草、触发区都还在；裂石只是不显示。**身后的绿痕也不画了**（`GreenTrail.draw`，走过的距离照记）。
  - 风沙 `SandWind`：贴地的沙流、大片很淡的尘雾、每十几秒一阵风（沙流变密、空气变浓）。新着色器 `Lulu/Dust`，颜色取空气的颜色。
  - 天空：黎明有两层云（地平线上的长条薄云带、高处的卷云丝），原来堆起的云到上午才出现。太阳压低到 10 度、几乎正对着塔；很宽的光晕；圆盘亮度提高到会泛光。
  - 眩光：镜头越朝向太阳，泛光越强、画面整体提亮（`PostFX.glare`）。
  - 沙子：背光面更浅；朝太阳的沙面上一条亮带和闪粒更强；谷地里积雾。
- 怎么验证的：编译干净，出包 `0 errors`，`Logs/run_20261111_desert3` 整条 `route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；荒原平均 531 帧。看了标题、上坡、迎着太阳走三张，和目标图并排在 `Docs/shots/desert_compare.jpg`。
- 没验证的：**风沙是动的，静态截图上看不出来，我没法判断它动起来对不对、够不够**；测试这一轮没跑；眩光和新的云只在黎明起作用，但尾声用的也是黎明这一档，没看；其余各章没看。
- 我看到的问题：接近坡顶时左边露出一堵灰色的平墙和一排柏树的剪影（图书馆那边的东西，还是旧的）；Lulu 的影子边缘是锯齿；上坡那张的沙面是一整片平的颜色，没有起伏的明暗。
- 下一步：等 Roma 看。之后：他要单独设计的资产（草、石头）；坡顶到图书馆。

**2026-11-11 · 一个场景一个场景来：荒漠第一轮（等 Roma 看）**

- Roma 看了 12 张概念图：「非常糟糕」（我的理解：平涂插画的质感不对，他要的是真实渲染的柔和质感）。改成一张一张来，先做荒漠，目标图是他给的 `Docs/art/reference/target_desert.png`。**概念图那一轮作废，`ART_DIRECTION.md` 里只有「每章一个色系」这条经这一轮验证过。**
- 做完了什么：沙子专用着色器 `Lulu/Sand`（柔和不分层、压平法线的明暗、风纹、闪粒、掠射角变浅）；地面和远沙丘用同一个材质 `sand.mat`；沙丘加高到 9 米，路线上加了两道起伏；黎明这一档的天、阴影、空气全改成同一个淡金色，雾加厚；黎明的云改成柔边；石头改成沙色；塔用自己的材质（`_AirMax` 0.86，雾永远吃不完它），塔顶加一道竖直的光束。LOG 39。
- 怎么验证的：编译干净，出包 `0 errors`，`Logs/run_20261111_desert2` 整条 `route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`。看了标题画面、上坡、坡顶三张；标题画面和目标图的并排在 `Docs/shots/desert_compare.jpg`。
- 测试 15/15（地形改完以后跑的）。
- 没验证的：帧率没量；其余各章没看（黎明这一档也用在尾声，塔的材质和光束在每一章都看得见）。
- 我自己看到还差的：朝太阳上坡时沙子偏橙偏深（`c_game_walking.png`）；身后的绿痕是几块平的绿色多边形，很难看；云几乎看不出来；目标图里谷地上散着很多小的深色竖影，我们只有几块石头和草；Lulu 的头发太红太饱和；坡顶以后的图书馆那一段还是旧的（绿柏树、草地），不属于这个色系。
- 下一步：等 Roma 看荒漠。他认可了再做下一个场景。

**2026-11-11 · 画面的做法换了第二次：先出概念图，Roma 认可后再建模（等 Roma）**

- Roma 看了第十三批：只看视觉，「总体效果很糟糕」；要一次把美术做到位；参考视频 `01_source/reference-for-claude/art-reference.mp4`；让我用 `GEMINI_API_KEY_SUB` 出每个场景的概念图给他看，再进 Blender；叙事里不符合这个美术方向的可以改。另外：他的 XTU 降频是有意的（不降会蓝屏），不要再建议恢复默认；git 那边继续靠 `core.compression 0`。
- 做完了什么：看了视频（每 2 秒一帧，`Logs/ref_video/`）；写了 `Docs/art/ART_DIRECTION.md`（八条观察、每章一个色系、和叙事不一样的四处、「听」的交互提案）；出了 12 张概念图 `Docs/art/concepts/round1/`（总览 `Docs/art/concepts/round1_sheet.jpg`，提示词在 `Tools/concepts/round1.json` 和每张图旁边的 `.txt`）。工具：`Tools/gemini_image.py`、`Tools/blender/video_frames.py`。
- **游戏本身这一步什么都没改。** 第十三批还是分支上的最新画面。
- 下一步：**等 Roma 看概念图。** 他定了哪几张对，再按那几张建模和改着色器（先做「按章节的色调」这件事，再建东西）。第十三批「下一步」里列的音乐厅、塔脚等不再照旧做，等新方向。

**2026-11-11 · 第 1 次会话 · M3 第十三批：河第三轮、图书馆外面和书架、音乐厅的空气（没有 tag）**

- 做完了什么
  - 着色器 `Lulu/Toon` 加了硬边色块 `_Patch`（植物材质用 0.55）：叶子、苔藓、草上是两三块深浅不同的色块，不再是一片平滑渐变。
  - 河：花用自己的一份材质，在阴影里也是亮的淡桃色；屋顶下的天改成透过叶子的黄绿亮光，不出云；加了一对桨（`prop_oar`，`Boat.Oars`：划的时候摆，不划时拖在水里）；阴影里的水改浅改绿。LOG 37。
  - 图书馆外面：四堵平的绿墙不显示了（还挡人），换成一排排柏树（`plant_cypress`、`_b`，约 150 棵），草地上铺了草丛。
  - 图书馆里面：书架背板改深色、书脊从奶油色到深石青和暗红拉开；走廊的屋顶从「只投影」改成看得见的暖石板；馆内的空气调薄（`roofAirDensity` 0.016 → 0.011）。
  - 音乐厅：下到厅里以后空气是深紫色的（`TimeOfDay.hallAir`、`hallAirDensity`），阴影和太阳都再压低（`hallShade` 0.28、`hallSun` 0.12）。
  - 资产 41 个。
- 怎么验证的：编译干净；测试 15/15；出包 `0 errors`；`Logs/run_20261111_look3d`（整条，关垂直同步）`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；4.95 / 2.80 / 4.76 / 4.70 / 3.78 / 2.95。帧率：荒原 599、图书馆 459、河 316、音乐厅 275、塔 252、尾声 411；游戏中最差一帧 70 毫秒（河）。看了坡下、走廊、划船、音乐厅四张，评语在 NOTES 第 9、10 遍。五张定调画面的并排图用这一版重出了。
- 没验证的：音乐厅的深紫色空气基本没起作用（地面还是浅灰），原因只是猜测，没查；圆厅、塔脚、攀登、尾声这一版没有逐张看；真人划船时桨的动作顺不顺眼；柏树没有碰撞体，草地上零散的几棵人可以穿过去；六张每章联系表和试玩包没有重出；`Docs/MORNING.md` 没更新。
- 下一步：① 音乐厅：查是什么把地面照亮，把厅压暗到「只有中间那束光是亮的」；② 塔脚和攀登按 LOOK_STUDY 八条过一遍；③ 河剩下的：水里的鱼影和浮叶、平顶的苔藓小岛、叶子的不规则边；④ 草地加光斑或起伏；⑤ 然后才是 Lulu 的外壳、书页、LUT，再到 M4。

**2026-11-11 · git 坏对象：查到了什么（Roma 让我自己查）**

- 结论：不是 D 盘，也不是仓库的问题。**是这台机器在 Unity 刚退出后的几分钟里，git 压缩大文件时偶尔算错。** 这个仓库已经设了 `core.compression 0`（不压缩）躲开它，LOG 36。根本原因要 Roma 在机器上查（见下面「留给 Roma」）。
- 证据（都能重跑）：
  - `python Tools/git_corrupt_diff.py`、`git_corrupt_diff2.py`：四个坏对象解压出来和好的一样长，但有几处短文本被文件里别处的文字顶替了（压缩器写错了回溯引用），后面重复引用它的地方跟着错。不是整页清零，不对齐 4096，和磁盘损坏的样子不一样。git 压缩前后各算一次哈希都是对的，所以读进来的内容没错，错在压缩这一步。
  - `python Tools/git_write_test.py`：让 git 把六个场景文件反复写成对象（写到 `Logs/git_write_test/`，不碰真的对象库）再读回来校验。Unity 出包刚结束时：240 次坏 35 次、180 次坏 31 次（还有一次 git 直接崩溃，退出码 0xC0000005）；从管道喂内容也一样坏（所以和文件映射、D 盘无关）。几分钟后同样的测试 1,800 多次全对。
  - 同一个出错的时间段里对照着跑：`--level 0`（不压缩）240 次、360 次全对；紧接着 `--level 1` 180 次坏 13 次。所以关掉压缩确实躲得开。
  - `python Tools/hw_consistency.py`：Python 自带的 zlib 压同样的数据，8 进程 70 GB、16 进程 209 GB、出错时间段里单进程 4 GB，一次都没错。CPU 满载的时候跑 git 测试 1,260 次也全对。所以不是「CPU 或内存普遍不稳」，是 git 这个程序在那几分钟里出错。
  - `python Tools/ram_test.py`：占住 7.2 GB 刚被 Unity 释放的内存反复写读，没有错（只测到了空闲的那部分，不能替代整机内存检测）。
- 没查到的：为什么是 Unity 退出后那几分钟、为什么只有 git 中招。我不能装工具，也读不了 Windows 的硬件错误日志（命令被拦）。
- 两条线索，都没有证实：这台机器是 Intel 13/14 代 HX（`Family 6 Model 183`），这一代有过已知的不稳定问题；后台有 `XtuService.exe`（Intel XTU，调电压和频率的工具）在运行。游戏偶发过一次段错误退出和一次查不到原因的空引用，可能是同一个毛病。
- 留给 Roma：① 打开 Intel XTU 看有没有降压或超频的配置，恢复默认再跑 `python Tools/git_write_test.py --rounds 40 --level 1`（Unity 出包后马上跑）看还坏不坏；② 更新 BIOS（带 Intel 微码修复的版本）；③ 跑一次 Windows 内存诊断；④ 事件查看器里看有没有 WHEA 硬件错误。
- 以后的做法不变：每次提交后、推送前跑 `git fsck --no-dangling`；坏了用 `python Tools/git_repair_blob.py <sha> --apply`。

**2026-11-11 · 第 1 次会话 · M3 第十二批：图书馆照新做法做了第一遍；河第二轮（没有 tag）**

- 做完了什么
  - 图书馆：人在馆内时阴影加深、空气换成带尘的暖金色（`TimeOfDay.underRoof`、`roofShade`、`roofAir*`）；走廊加了只投影不显示的屋顶（两格有、一格空），空的那一格落一道光束；光束落地处有光斑（`fx_light_pool`）；走廊地面改暖石色。
  - 河：屋顶下的阴影更深、空气更薄更远；两岸加了伸到水面上方的低叶子；船改成橘棕色（LOG 34）。
- 怎么验证的：编译干净；出包 `0 errors`；`Logs/run_20261111_look2f` 整条 `route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`（4.95 / 2.81 / 4.68 / 4.70 / 3.82 / 2.95）。看了图书馆两张，评语在 NOTES「第 8 遍」。
- 没验证的：这一版的河、荒原和其余各章没有再看截图（河上低叶子减量以后的样子没看过）；测试这一批没重跑（上一批 15/15，这一批没动测试覆盖的逻辑）；帧率没重量（走廊多了投影）；联系表和试玩包没重出。中途我手动结束过一次还在跑的游戏进程（`look2e_c3`，为了出包），那次的日志不完整。
- 下一步：河的近景叶子看一遍、调到「框住而不挡住」；书架的暗部和书脊的颜色；坡下到图书馆门口那一段；然后塔脚、音乐厅、攀登各按 LOOK_STUDY 的八条过一遍。

**2026-11-11 · 第 1 次会话 · M3 第十一批：画面的做法换了（Roma 的反馈以后）**

Roma 看了前十批说：没有《风之旅人》的感觉，没有层次，不美；参考他的 `04_script/blender_river/lotus_river.blend`。**先读 `Docs/art/LOOK_STUDY.md`，再动任何画面。**

- 做完了什么
  - 拆了他的 Blender 场景（`Tools/blender/inspect_blend.py`），结论和八条做法写在 `Docs/art/LOOK_STUDY.md`。它的渲染图进了参考图文件夹（`LULU-river-blend_camera.png`），定调画面 3 现在和它并排。
  - 着色器：`Lulu/Toon` 加了暗部加深（保留色相）、透光、按距离融进空气色（朝太阳发亮）、沙子的明暗对比；`Lulu/Water` 接收投影、进同一种空气。阴影 4 级级联、90 米。
  - 河：荷叶屋顶和茎、花开了投影（原来是关的，这是最大的毛病）；荷叶 6–9 米、错开高度；溪流正中留一条阳光带；两岸叶墙六排；岸上铺苔藓堆和草丛；花少而大；茎粗而深；球改成小光球；划船的镜头低、平、窄。
  - 荒原：地面起伏成沙丘、边上隆起，矮墙不显示；外面四层远沙丘；沙子的着色；黎明阴影更深更紫。
  - 在这之前做了但没单独提交的：白塔的模型 `env_tower`（柱头、柱础、穹顶、塔身）；图书馆圆厅改暖石色、光束加亮；河上六个声源各有一个看得见的东西（会跳的鱼 `prop_fish` + `FishLeap`、荷花、花苞、香蒲、石头）；尾声流星回望时天亮得更早。资产 37 个。
- 怎么验证的
  - 编译干净，着色器没有报错；测试 15/15；出包 `0 errors`。
  - `Logs/run_20261111_look2d`（整条，关垂直同步）：`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；4.95 / 2.80 / 4.76 / 4.70 / 3.73 / 2.95。帧率：荒原 612、图书馆 462、河 311、音乐厅 275、塔 244、尾声 385；游戏中最差一帧 72 毫秒（河）。
  - 看了：标题画面、划船的定调画面（和两张参考图并排）、整条的总览（`Logs/run_20261111_look2d/sheet_all.jpg`，41 张小图）。评语在 NOTES「第 7 遍」，写了和 Roma 的场景比还差的六条。
- 没验证的和原因
  - 其余各章只在总览的小图上看过，没有逐张看大图。
  - 中间有一次（`m3af`，改光影之前）日志里出现过一行 `NullReferenceException … RiverLife.Update`，只有一次，之后四次跑河都没有再出现，原因没查到。`RiverLife.Draw` 加了空检查。
  - 会跳的鱼没有拍到过截图。
  - 真人划船时新镜头（更远、更窄）顺不顺手。
  - 六张每章联系表、试玩包没有用这一版重出。
- 环境：`inspect_blend.py` 第一次用相对路径渲图，图落到了 `C:\Logs\previews\ref_lotus_river_camera.png`（仓库外面，是我造成的，我没有删）。Roma 可以自己删掉。
- 下一步（按先后）
  1. 河，照 NOTES「第 7 遍」的六条：近景的暗再深、空气再退远、最前面放极大的叶子和花、船更暖加桨、水面的鱼影浮叶、挡掉漏天。
  2. 图书馆和坡下到门口那一段，用同样的办法：先定明暗（室内在阴影里，光从穹顶和门洞进来），再定空气色。
  3. 塔脚、音乐厅、攀登各定一种空气色，检查「暗的框住亮的」。
  4. 然后才是之前清单上的东西（Lulu 的外壳、书页、LUT）。

**2026-11-11 · 第 1 次会话收尾：现在分支上的状态（没有 tag；`ROUND_DONE` 没到）**

- 最后一次从头到尾：`Logs/run_20261111_m3ad`，`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；4.95 / 2.81 / 4.68 / 4.70 / 3.76 / 2.96，合计 23.9 分钟。包含塔顶远景的那个标记改动。测试 15/15（第十批时跑的，之后只加了那个标记）。
- 试玩包 `Builds/Lulu_playtest_20261111.zip` 是这一版出的；出了以后没有再跑。
- 第五章的联系表用这一版重新出了，没有再打开看；其余五张是 `m3aa` 的。
- 这一次会话做到哪：M1、M2 完成；M3 十批（清单见下面各段和 M3 一节）；M4 量了帧率、出了试玩包。
- 还开着的，按我建议的先后：
  1. FLOW_NOTES「没做到的」里剩下的：尾声流星回望那一段认不出东西；第五章第一张的粉色过曝；图书馆的光束在近白的墙面上几乎看不出来（加色的光在白底上没有余量，要先把室内压暗）；圆厅里看不到塔；谷地两侧的树篱是平墙；河上船道里的茎和紫色的球；音乐厅的光轨近看是平板。
  2. M3-5 还没有模型的：塔脚的柱子和穹顶、河上声源的六种东西、书页。
  3. Lulu 的三种外壳（变灰、剥落现在只靠整体染色和粒子）。
  4. M3-3 每章的 LUT。
  5. 然后 M4：冻结内容、在目标机器上量帧率、重新出包、打 `m3`、`m4`。

**2026-11-11 · 第 1 次会话 · M3 第十批：塔顶的远景（没有 tag）**

- 做完了什么：被托到塔顶的头 7 秒，镜头在塔外高处往回看（`Chapter5Tower.Summit` 开头的姿态覆盖，`Tuning.summitWideSeconds`），然后混回肩后。autopilot 的塔顶截图改成到顶 4 秒以后拍，不管镜头是不是「空闲」。试玩包重新出了。
- 怎么验证的：编译干净；测试 15/15；出包 `0 errors`；`Logs/run_20261111_m3ac_c5`（第五章到回标题）`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；塔顶的调音和尾声在远景之后照常接管镜头。看了塔顶那一张，评语在 FLOW_NOTES「第 5 遍」。
- 没验证的：这一版没有从头跑整条（只改了第五章结尾和 autopilot 的截图；上一次整条是 `m3aa`）。真人在远景那 7 秒里按住右键调音是什么感觉，留给真人。试玩包出了以后没有再跑。
- 一个边角，已处理但**没有跑过**：远景是定时 7 秒放开的。如果有人在 7 秒内就完成了塔顶的调音（自动通关要 13 秒，真人更慢），放开会打断尾声的镜头。加了一个标记（`Chapter5Tower.summitWide`），调音一完成定时器就不再碰镜头。这个改动在第十批提交之后，编译过、整条跑过（见下一段），但「7 秒内完成」这个情况本身造不出来，没有验证。

**2026-11-11 · 第 1 次会话 · M3 第九批：桌子和书；水面以后第一次从头跑整条（没有 tag）**

- 做完了什么：`prop_table`、`prop_book_open`（图书馆左走廊窗下，原来的方块留作桌子的碰撞体）。资产 28 个。六张联系表、五张定调画面、试玩包都用这一版重新出了。
- 怎么验证的：编译干净；出包 `0 errors`；`Logs/run_20261111_m3aa` 从头到尾 `route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`（4.95 / 2.81 / 4.69 / 4.70 / 3.81 / 2.95，合计 23.9 分钟）。这是加了水面着色器和角色新材质以后第一次完整的一遍。看了走廊那一张和第五章的联系表，评语在 FLOW_NOTES「第 4 遍」。
- 没验证的：书翻开的样子在游戏里没有近景截图；其余五张联系表和拼好的定调画面这一版没有再打开；测试没重跑（没有动逻辑，上一次 15/15）；试玩包出了以后没有再跑。

**2026-11-11 · 第 1 次会话 · M3 第八批：水面着色器（没有 tag）**

- 做完了什么：`Assets/Lulu/Shaders/LuluWater.shader`；`SceneBuilder.WaterMat` 生成 `Assets/Lulu/Art/Materials/water_river.mat` 和 `water_disc.mat`（每次重建场景都按代码里的数重写）。河的水面和盘面的四块浅水换成了它。试玩包又重新出了一次。
- 怎么验证的：编译干净，着色器没有报错；出包 `0 errors`；`Logs/run_20261111_m3z_c3`（从第三章到回标题）`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`。看了两张定调画面，评语在 NOTES「第 6 遍」。
- 没验证的：这一版没有从头跑整条（第一、二章没有水，也没有改动；上一次整条是 `m3y`）。水在夜里（第五章从台阶上往下看盘面）、黄昏、尾声里的样子没有看。测试没重跑（没有动逻辑）。试玩包出了以后没有再跑。
- 下一步：FLOW_NOTES 的清单；M3-5 剩下的模型（塔脚的柱子和穹顶、桌子和书、河上声源的六种东西）；Lulu 的三种外壳；每章的 LUT。

**2026-11-11 · 第 1 次会话 · M3 第七批：角色换成三渲二的材质；路边的石头不再挡路（没有 tag）**

- 做完了什么
  - Lulu 和小狗（Eva 的模型）在运行时换成 `Lulu/Toon` 的替身材质，贴图和颜色照旧，模型文件没动（DECISIONS_LOG 28，`CharacterModel.ToonCharacters`）。
  - 荒原上离路 18 米以内的石头去掉了碰撞。原因：`Logs/run_20261111_m3x` 里 autopilot 正面撞上路边一块带碰撞的石头，卡了一下（日志里有一行 `STUCK … nudging`，自己挣开了，第一章多花了 1 分钟）。之前五次整条都没撞上，是路线每次略有不同。
  - 六张联系表和五张定调画面用最后一次整条（`m3y`）重新出了。试玩包重新出了。
- 怎么验证的
  - 编译干净；测试 15/15；出包 `0 errors`。
  - `Logs/run_20261111_m3y`（整条，去掉碰撞以后）：`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；4.95 / 2.81 / 4.69 / 4.70 / 3.75 / 2.96，合计 23.9 分钟。
  - 角色的样子看了六张（`m3w_c2`、`m3x`）：第一章调音的侧面特写、图书馆的回忆、船上、音乐厅底、小禾面前、塔顶。贴图都在，眼睛正常，身上有两三阶的明暗，和周围是一个画法。塔顶上他不再是纯黑的，被橘色的光淡淡照亮；小禾面前他是暖棕色。
- 没验证的和原因
  - 重新出的联系表、定调画面拼图和试玩包都没有再打开看或者再跑（`m3y` 本身是干净的，包是同一份代码出的）。
  - 第四章变灰、第五章剥落这两种外壳状态在新材质上对不对：只在联系表大小的图上扫过，没有逐张看特写。
  - 石头没有碰撞以后，人可以从石头里穿过去。看着别不别扭，留给真人（PLAYTEST_ASKS 里那一条改了）。

**2026-11-11 · 第 1 次会话 · M4 先做了能做的两条：量帧率、出试玩包（M3、M4 都没做完，没有 tag，这一轮没有到 ROUND_DONE）**

- 做完了什么
  - `-autopilot-novsync`，关掉垂直同步跑了一遍整条路线，数字写在 M4-2 下面：各章平均 264–701 帧/秒（开发机）。
  - 出了一次试玩包 `Builds/Lulu_playtest_20261111.zip`（102 MB）。
  - `Docs/MORNING.md` 重写了，是现在的状态。
- 怎么验证的
  - 测试 15/15。
  - `Logs/run_20261111_perf`：`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`。
  - 包里的 `Builds/Playtest/Lulu/Lulu.exe` 从第五章跑到回标题（`Logs/run_20261111_package_c5`）：`route complete`，没有报错。
- 没验证的和原因
  - 试玩包只从第五章试了后半段，没有从头跑；zip 没有解开到别的地方试；`LuluLab.exe` 没有打开过。
  - 目标机器上的帧率。
- 为什么没到 ROUND_DONE：M3-2（水、角色的材质）、M3-3（每章的 LUT）、M3-5（Lulu 的三种外壳和苔藓、小狗、桌子和书、河上声源的六种东西、塔脚的柱子和穹顶的模型）、M3-6（FLOW_NOTES 的清单）都还开着；COVERAGE 里还有 5 条「部分」。M4-1（内容冻结）因此不成立。
- 下一步：按 `Docs/shots/FLOW_NOTES.md` 的清单和上面这几条 M3 往下做；做完重新出包、打 `m3`。

**2026-11-11 · 第 1 次会话 · M3 第六批：光束、尘土、谷地、小狗的苔藓（没有 tag，M3 没做完）**

- 做完了什么：`fx_light_shaft`（柔边的加色光片）和 `SceneBuilder.LightShaft`，图书馆穹顶下放了五道；第一章风里的尘土改成暖色的柔光点；图书馆前的地面改成浅灰绿；尾声里小狗身上的苔藓贴到背上。资产 26 个。
- 怎么验证的：编译干净；出包 `0 errors`；`Logs/run_20261111_m3v` 整条 `route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`（4.95 / 2.81 / 4.68 / 4.70 / 3.82 / 2.95）。看了三张，评语在 FLOW_NOTES「第 3 遍」。
- 没验证的：测试这一批没重跑（没有动测试覆盖的逻辑，上一批 15/15）。光束在圆厅里正面看是什么样没有截图（定调画面的机位只扫到一道）。
- 环境（**要 Roma 看一眼**）：这一批 push 时又有两个对象写坏了（`20_Library.unity`、`10_Wasteland.unity` 的 blob），加上上一批的一个，两次提交坏了三个，都是几兆大的场景文件。三个都用 `Tools/git_repair_blob.py` 从工作区重写、`git fsck` 干净以后推上去了，远端是好的。原因没查出来：坏的时候没有别的程序在写仓库。可能是磁盘、内存或者杀毒软件。从现在起每次提交以后先跑 `git fsck --no-dangling` 再 push。坏掉的三份留在 `Logs/git_corrupt/`。
- 下一步：光束挪到进门看得到的位置；然后接着 FLOW_NOTES 的清单。

**2026-11-11 · 第 1 次会话 · M3 第五批：每章联系表（M3-6 第一遍），尾声和塔顶的修补（没有 tag，M3 没做完）**

- 做完了什么
  - M3-6 第一遍：六张联系表 `Docs/shots/c1_flow.jpg` … `c6_flow.jpg`，逐章对照 §10 九条的评语在 `Docs/shots/FLOW_NOTES.md`，最后有一张「没做到的」清单，就是后面的任务。`Tools/contact_sheet.py --match` 现在可以写几个词（逗号分开）。
  - 河到塔脚：水面只落 0.18 米，不再抽干到河床（DECISIONS_LOG 27，`Tuning.riverDrop`）。水洼的蓝加深了。
  - 尾声：黎明的草换成和绿痕一样的草叶；苔藓改成贴身的扁片、不上脸；时间流过那一段的机位挪到侧面，避开天线；天线从近黑改成旧金属色；塔腰的云从一摞圆盘改成几团云。
  - 塔顶：橘色的光给 Lulu 和小狗打一盏灯；autopilot 多存一张塔顶的截图 `c5_summit`。
  - `Tools/git_repair_blob.py`：见下面「环境」。
- 怎么验证的
  - 编译干净；测试 15/15；出包 `0 errors`。
  - `Logs/run_20261111_m3u`（整条路线）：`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；时长 4.95 / 2.81 / 4.69 / 4.69 / 3.79 / 2.96，合计 23.9 分钟。
  - 六张联系表都看过（第一遍用 `m3s`，尾声和塔顶用 `m3u` 又看了一遍），评语在 FLOW_NOTES。
- 没验证的和原因
  - 第一到四章的联系表是用 `m3u` 重新出的，但重新出的这四张没有再打开看（内容和 `m3s` 那一版应当一样，这几章没有改动）。
  - 塔顶那盏灯从身后看不出效果（它在 Lulu 正前方）；从正面是什么样没有截图。
- 环境
  - 这一批 push 时报过一次 `corrupt loose object`（`10_Wasteland.unity` 的那个 blob 在磁盘上写坏了，原因不明）。工作区的文件和它是同一个哈希，所以用 `python Tools/git_repair_blob.py <sha> --apply` 从文件重写了这个对象（坏的那份挪到了 `Logs/git_corrupt/`，没删），`git fsck` 干净，再 push 成功。再遇到就照这个做；如果工作区的文件已经变了，这个办法不能用，要留给 Roma。
- 下一步：FLOW_NOTES 最后那张清单，从上往下。然后是光束、水面着色器、角色（Lulu 的外壳、小狗、Eva 的模型换三渲二材质），再 M4。

**2026-11-11 · 第 1 次会话 · M3 第四批：塔脚进场（没有 tag，M3 没做完）**

- 做完了什么
  - 第四章下船的那一刻，镜头退到荷塘上方往上看（`Chapter4Hall` 开头的姿态覆盖；Lulu 走出 18 米或者过了 `Tuning.arrivalHoldSeconds`＝22 秒就回到肩后）。还是那一台镜头，混入混出，没有切。
  - 河口的荷塘：约 150 株现成的荷叶、荷花、花苞、香蒲，船道两侧各一片，镜头跟前摆了几株高的做前景。
  - 盘面上的水洼 `env_puddle` ×2（约 60 片，淡蓝，边缘淡出）。资产一共 25 个。
  - autopilot 的第 4 张定调画面改在走出 10 米时拍（还在远机位里）。
- 怎么验证的
  - 编译干净；测试 15/15；出包 `0 errors`。
  - `Logs/run_20261111_m3q_c3`（从第三章开始）：`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`。河 4.59、音乐厅 4.70、塔 3.74、尾声 2.97 分钟。
  - 看了 `12_key4_tower_base.png`，评语在 NOTES「第 5 遍」。
- 没验证的和原因
  - 这一批改完以后没有从头跑整条路线（第一、二章没有改动；上一次整条是 `m3p`）。
  - 船冲进河口时会不会穿过荷塘里的植物：没有拍到那一刻的截图。
  - 远机位下真人操作顺不顺手（方向是相对镜头的，镜头不动）：留给真人，写进 PLAYTEST_ASKS。

**2026-11-11 · 第 1 次会话 · M3 第三批（没有 tag，M3 没做完）**

- 做完了什么
  - `env_hall_steps`：音乐厅的一百级同心圆矮台阶（只是看的，碰撞仍是原来的斜面，踏面比斜面最多高出一级 0.15 米）。原来那七圈线拿掉了。
  - `env_library_rotunda`：图书馆圆厅的墙（四个圆拱门洞、墙脚、线脚、一圈高窗、檐口）。原来的 36 块方墙留作碰撞体，不显示；门洞两侧各补了一块窄的碰撞体。
  - `char_xiaohe`：小禾的投影（1.25 米，短发，连衣裙），用暖色的加色材质画；眼睛和伸出的手仍然是代码里的光点。原来的胶囊和球只在资产缺失时用。
  - 资产一共 23 个。
- 怎么验证的
  - 编译干净；出包 `0 errors`。
  - `Logs/run_20261111_m3m`（台阶和圆厅的墙）：`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；时长没变。看过的截图和评语在 NOTES「第 4 遍」。
  - `Logs/run_20261111_m3n`（再加小禾的模型）：走通，但她是一块纯白的剪影，头被画面切掉。查出来是加色着色器没有颜色属性（DECISIONS_LOG 25），修了；她出现时镜头往后往上退。
  - `Logs/run_20261111_m3p`（修完以后的整条路线）：`route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`；时长 4.95 / 2.81 / 4.69 / 4.70 / 3.78 / 2.96。看了两张：`45_c5_t1205.png`，小禾是一个半透明的暖橘色的小女孩，眼睛是两点亮光，站在上面三级台阶上，她的光照在台阶和 Lulu 身上，两个人从头到脚都在画面里；`19_c2_t0445.png`，图书馆的回忆，书页是一层淡淡的暖色，一只发光的小手搭在 Lulu 的手指前面。
  - 着色器这一改会影响所有用加色材质的东西。看过的只有上面两处；**没看的**：河上的回忆、尾声的露水和花上的闪光、调音时手心的图形。
- 没验证的和原因
  - Lulu 走在矮台阶上脚会不会明显陷进去：autopilot 的截图里他在平的厅底，没拍到走在台阶上的近景。留给真人看（已写进 PLAYTEST_ASKS）。
  - （测试重跑过，15/15。）
- 下一步
  1. 光束：图书馆穹顶漏下来的、河上荷叶缝里的、黎明的低角度光。一个通用的加色光片资产加一个着色器。
  2. 水面着色器（河、塔脚的浅水）。
  3. 塔脚进场（定调画面 4）：镜头拉远、盘面压暗、河口的荷塘用现成的荷叶和香蒲。
  4. 荒原风里的尘土粒子；谷地的地形。
  5. Lulu 的三种外壳、小狗；Eva 的模型换成三渲二材质。
  6. M3-6 每章的联系表和 §10 评语。然后 M4。

**2026-11-11 · 第 1 次会话 · M3 第二批（没有 tag，M3 没做完）**

- 做完了什么
  - 第五章三处：被托起时的镜头改成跟在身后、在柱廊里面时靠内侧（不再被柱子挡住）；小禾的投影和托起他的萤火虫各带一盏点光源（DECISIONS_LOG 21）；剥落的沙粒跟着环境光变暗。
  - 音乐厅：人往下沉的大厅里走，太阳和阴影自动压暗（`TimeOfDay.indoors`，LOG 22）；白机器人在里面带一点自己的淡光。
  - 11 个新模型，都接进了场景：藤蔓 ×2（图书馆圆厅的墙和走廊，替掉悬空的绿方块，LOG 23）、香蒲 ×2 和石头 ×3（河两岸，约每 6 米一丛）、干草丛 ×2（荒原，替掉 260 根方柱）、枯灌木（荒原 34 丛加路边 6 丛）、风滚草（替掉那个球）。荒原路边手摆了 6 组石头。资产一共 20 个，表在 `Docs/art/ASSETS.md`。
  - 绿痕：草叶换成弯的、带尖的叶片，地上的绿斑换成不规则的圆斑（`GreenTrail.BladeMesh / DabMesh`）。
  - 图书馆穹顶的肋不再投影。`.gitignore` 加了 `__pycache__`。
- 怎么验证的
  - 编译干净；测试 15/15；出包 `0 errors`。
  - 四次完整的 autopilot（`Logs/run_20261111_m3h`、`m3i`、`m3j`、`m3k`）都是 `route complete`，没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`。每章时长没变（4.95 / 2.81 / 4.69 / 4.70 / 3.79 / 2.96）。
  - 看过的截图和评语在 `Docs/shots/keyframes/NOTES.md` 的「第 3 遍」。
- 没验证的和原因
  - 最后改的四处只在 `m3k` 里。m3k 看到的（三张）：坡顶，穹顶的肋投在谷地上的弧线没有了；图书馆圆厅，藤蔓一高一矮成丛，不再像一排豆架；被托起，Lulu 和小狗是本来的颜色，被身后的光点淡淡照亮，不再是一块橘色。**没看的**：小禾的光调到 1.8 以后摔倒那一段的样子；m3k 的其余截图。
  - 新加的 400 多个场景实例对帧率的影响没量（日志里是垂直同步上限 144，最差帧 14–42 ms，和之前一样）。
  - 荒原上带碰撞的大石头会不会挡住真人玩家的路：autopilot 走的是直线，碰不到，证明不了。
- 下一步
  1. 音乐厅的空间：同心圆台阶、墙和穹顶做成读得出来的形体；光束换成柔边的锥形。
  2. 图书馆圆厅的墙、拱门、穹顶玻璃、光束（定调画面 2 仍然差得最远）。
  3. 水面着色器（河和塔脚的浅水）；河上的光柱；挪开船道上的茎。
  4. 塔脚进场（定调画面 4）：这一批没动。
  5. 荒原风里的尘土粒子（还是米色长方形）；谷地的地形。
  6. 角色：小禾的投影模型、Lulu 的三种外壳、小狗。
  7. M3-6 每章的联系表和 §10 评语。

**2026-11-11 · 第 1 次会话 · M3 第一遍（没有 tag，M3 没做完）**

- 做完了什么
  - M3-1 资产流水线，整条跑通：`Tools/blender/lulu_bl.py`（公共函数和调色板）→ `python Tools/build_assets.py`（按 `Tools/blender/assets.json` 全部重新生成 FBX 并出三视图预览到 `Logs/previews/`）→ Unity `Lulu/Art/Sync Generated Assets`（建 Prefab、填 `Resources/AssetLibrary.asset`、重写 `Docs/art/ASSETS.md` 里的表；`SceneBuilder.BuildAll` 会先跑它）→ 代码里 `AssetLibrary.Spawn / Mesh` 按 ID 取。`Lulu/Art/Replace Asset…` 和它的命令行入口 `AssetTool.ReplaceFromArgs` 写好了，**还没实际跑过一次替换**。
  - M3-2 着色：`Assets/Lulu/Shaders/LuluToon.shader`（2–3 阶软色阶、阴影取天色、笔触噪声、高光点、地面薄雾、顶点色）。所有不透明的灰盒材质都换成它了（`ProjectSetup` 里的 `GreyLit`，`GB.M`）。
  - M3-3 天空和时间：`LuluSky.shader`（地平线到天顶的渐变加一个太阳圆盘）；`TimeOfDay` 的 8 个关键帧按 STYLE §4 重写（光色、阴影色、地平线色、天顶色、雾），黎明和黄昏是逆光；后处理去掉了常驻的色差，色调映射换成 Neutral。
  - 模型（草模，都已接进游戏）：荷叶三种、荷花、花苞、小木船。
  - 第五章摔倒的机位挪开了，不再被 Lulu 的头挡住。绿痕的颜色改成嫩黄绿。
- 怎么验证的
  - 编译干净；出包 `0 errors`（着色器第一次有一个错，`LerpWhiteTo`，已修）。
  - `Logs/run_20261111_m3a`（着色器和天空，灰盒几何体）：全程走通；联系表 `sheet_a.jpg`（标题、荒原、坡顶）、`sheet_c34.jpg`（河）、`sheet_c45.jpg`（塔脚、音乐厅）、`sheet_c5.jpg`（攀登）都看过，评语在下面「M3 第一遍看到的」。
  - `Logs/run_20261111_m3d`（9 个模型都接进去以后）：全程走通，`route complete`，没有 STUCK、ERROR；联系表 `sheet_c2.jpg`（图书馆）、`sheet_c3.jpg`（河）、`sheet_c4.jpg`（塔脚）、`sheet_c5.jpg`（攀登、摔倒的新机位）、`sheet_c6.jpg`（尾声：流星飞回荒原时绿痕还在）都看过。
  - `Logs/run_20261111_m3e`：五张定调画面，和参考图拼好，逐张写了评语（`Docs/shots/keyframes/`）。
  - `Logs/run_20261111_m3f`：提交前最后一遍（加了云、细茎、第一章全程黎明、坡顶镜头拉远、图书馆的旧机器人挪到西侧、夜里的沙粒压暗）。结果见这一段末尾的「最后一遍」。
  - 测试 15/15（换着色器以后重新跑过）。`Replace Asset` 的命令行入口跑过一次（`Logs/replace_plant_lotus_bud.log`）。
- 没验证的和原因
  - `run_20261111_m3f` 的 50 张截图里看了 11 张（坡顶、图书馆回忆、划船、塔脚、音乐厅两张、攀登、摔倒、升起、塔顶、尾声），评语在 `Docs/shots/keyframes/NOTES.md`。其余的（荒原路上、图书馆走廊、飞驰段）这一版没逐张看。五张定调画面已经用这一版重新拼过，但**拼好的图没有再打开看**。
  - 帧率：荷叶从 2000 个圆片换成 2000 个 580 三角形的模型，没量。日志里的 fps 是垂直同步上限 144，看不出余量。
- 最后一遍（`Logs/run_20261111_m3f`，自动解题，4 倍速）
  - `back at title: route complete`；没有 `STUCK`、`ERROR`、`Exception`、`-> Fail`。唯一的 hitch 是开场加载的 167 ms。
  - 每章时长（游戏分钟）：荒原 4.95、图书馆 2.81、河 4.69、音乐厅 4.69、塔 3.83、尾声 2.95，合计 23.9（目标 38）。塔比 M2 那次长了 0.7 分钟（3.11 → 3.83），原因没查。
  - 这一遍新看到的毛病：① 重新站起来以后，镜头和 Lulu 之间隔着一根半透明的柱子，下半身被盖住（`46_c5_t1245.png`）；② 摔倒以后 Lulu 是一块纯黑的剪影，没有边光；③ 夜里的沙粒还是米黄色的亮方块；④ 塔顶看不到云海；⑤ 音乐厅里面仍然是一片雾。
- 下一步（按顺序；每张定调画面具体差什么在 `Docs/shots/keyframes/NOTES.md`）
  1. 第五章的三个毛病（上面 ①②③），都是小改动，先做：升起那一段的机位避开柱子；夜里角色留一点冷色边光；沙粒在夜里再压暗。然后打开重新拼好的五张定调画面看一遍。
  2. 图书馆圆厅（定调画面 2，差得最远）：圆厅的墙和拱门、穹顶、藤蔓的模型；穹顶漏下来的光束（可以先用加色的光片）。墙上那些悬空的绿方块要拿掉。
  3. 河岸和前景（定调画面 3）：岸边的叶子、香蒲、石头；水面着色器（波纹、高光点、鱼影）；光柱；桨。
  4. 塔脚（定调画面 4）：盘面的浅水和倒影、河口的荷塘、音乐厅的同心圆台阶（做成模型，碰撞仍用现在的斜面）、柱子和穹顶的模型；进场镜头拉远抬高。
  5. 音乐厅里面太朦胧，白机器人读不出来：加深穹顶下的影子、加强轮廓光、把雾调薄。
  6. 荒原的干草、石头、风滚草、枯灌木；然后是角色（Lulu 的三种外壳和苔藓、小狗、小禾的投影）。

**2026-11-11 · 第 1 次会话 · M2 整条路线（tag m2）**

- 做完了什么（COVERAGE 编号）
  - M2-2 塔脚按 DECISIONS 重建，塔轴挪到音乐厅上方（4-02）；`World.cs` 收走了所有写死的坐标。
  - M2-3 … M2-8 各章的细节（1-15、2-17、2-18、2-22、2-23、3-13、3-17、3-18、4-05、4-07、5-05、5-07、5-13、5-15、5-18、5-21、E-02、E-03、E-06、E-08、E-10）。
  - M2-9 autopilot 的两种新跑法；真人输入模式的手速改成按游戏时间算。
  - 第五章重逢和升起按叙事的时长放慢（DECISIONS_LOG 14）；第四章进场是中午（LOG 16）。
- 怎么验证的
  - 编译干净；测试 `Logs/tests.xml` 15/15；出包成功。
  - 三次 autopilot 都是 `back at title: route complete`，没有 `STUCK`、`ERROR`、`-> Fail`：`Logs/run_20261111_tower`（标准）、`Logs/run_20261111_m2_optional`（收齐 5 个可选声音；河上一个不收也到终点）、`Logs/run_20261111_m2_human`（真人输入，调音时长对上 0.4 表）。
  - 看过的联系表：`run_20261111_river/sheet_c3.jpg`（河）、`run_20261111_tower/sheet_c45.jpg`、`sheet_c5.jpg`（塔脚、台阶）、`run_20261111_m2_optional/sheet_c12.jpg`、`sheet_c2.jpg`（荒原、图书馆）。
- 没验证的和原因
  - 最后一版包（放慢了第五章重逢和升起）只跑了真人输入模式那一遍，没有单独截第五章升起和尾声新镜头的图来看。下一次会话先补：`Builds/Lulu/Lulu.exe -autopilot Logs/run_x -autopilot-speed 4 -chapter 5`，把 `_c5_`、`_c6_` 的联系表看一遍（星空、星河爬台阶、小狗被点亮、晨露、回塔顶的长镜头、回标题）。
  - 听感全部没验证（远处的八音盒、从闷到开、哼唱下面的风）。
  - 帧率只在开发机上看过（全程 144，垂直同步上限）。河谷卸载时有一次 132 毫秒的卡顿（`run_20261111_river` 日志 `hitch 132 ms`），M4-2 处理。
- 自己做的决定：DECISIONS_LOG 12–16。
- 下一步：M3。已经有的半成品（都还没接进游戏，也还没在 Unity 里编译过）：
  - `Assets/Lulu/Shaders/LuluToon.shader`、`LuluSky.shader`：写好了，没编译过。接法：`ProjectSetup` 里把 `GreyLit`、`Sky` 两个材质的 shader 换掉，`GB.M` 新建材质用 `Lulu/Toon`，`TimeOfDay` 每帧设全局量 `_LuluShadeColor`、`_LuluSkyColor`、`_LuluMist`、`_LuluSunDir` 和天空材质的 `_Horizon`、`_Zenith`、`_SunColor`。
  - `Tools/blender/lulu_bl.py`、`render_preview.py`、`river/lotus_leaf.py`、`lotus_flower.py`、`boat.py`：流水线跑通了，预览图在 `Logs/previews/`。FBX 在 `Assets/Art/Generated/plant/`、`prop/`。
  - 还没做：Prefab、`Lulu/Art/Replace Asset…`、把资产接进 `RiverLife` 和 `SceneBuilder`。资产表在 `Docs/art/ASSETS.md`。

**2026-11-11 · 第 1 次会话 · M1 核心锁定 + M2-1 河**

- 做完了什么（COVERAGE 编号）
  - M1-1 autopilot：回到标题就退出；相对路径能存截图；台阶节拍跟倍速；每章分钟数是游戏内时间；正门不再卡；每 40 秒游戏时间一张截图。（G-34）
  - M1-2 `Tuning` 配置资产，`Assets/Lulu/Resources/Tuning.asset`。（G-35）
  - M1-3/4 调音 F + A（`MethodCloseTune`），设为默认；五种特殊情况；难度表进 Bench 范围。（G-12、G-13、G-14、G-16、1-06、2-03、2-10、3-15、5-22）
  - M1-5 灰盒提示文字关掉。（G-11、G-25、G-33）
  - M1-6 测试 13 条，含绝对静音 3 条。（G-40、5-08、5-09）
  - M1-7 远处的八音盒 `far_box`。（G-31）　M1-8 橘色自己对闪。（G-22、2-14）　M1-9 尾声不硬切。（G-04）
  - M1-10 调准时形状收成一点；橘色漏出去时特写还在。（1-08、1-13）　M1-11 实体上限 500。（G-24）　M1-12 菜单和声音册截图。（G-09、G-27、G-36）
  - M2-1 河：`RiverCourse`（弯溪 → 打开 → 直河）、荷叶顶和岸边立叶、船沿河道走、冲刺时只剩镜头、搁浅时水落下去。（3-03、3-04、3-14、3-17、3-18，见下面「M2-1 验证」）
- 怎么验证的
  - 编译：`Logs/compile.log` 末尾 `Exiting batchmode successfully now!`，无 `error CS`、无 warning。**注意**：新加 .cs 文件后第一次 batchmode 编译会报「找不到类型」，那是 Unity 还没导入新文件；再跑一次就干净。两次都看。
  - 测试：`Logs/tests.xml` → `total="13" passed="13" failed="0"`。
  - Bench：`Docs/calibration_bench.md` 末尾 `BENCH_RESULT: IN_RANGE`。
  - 出包：`[Lulu] build Builds/Lulu/Lulu.exe: Succeeded`。
  - autopilot：`Logs/run_20261111_m1/autopilot.log` → `back at title: route complete`，没有 `STUCK`、没有 `ERROR`；联系表 `Logs/run_20261111_m1/sheet.jpg` 49 张逐格看过（评语在下面「截图里看到的」）。
- 没验证的和原因
  - `-autopilot-human`（真人输入）：还没跑。M2 的整条路线做完一起跑。
  - 「形状收成一点」「橘色从指缝漏出去」「远处的八音盒听不听得到」：autopilot 截图间隔太粗，抓不到这几帧，写进了 PLAYTEST_ASKS。
- 自己做的决定：DECISIONS_LOG 1–13。
- 下一步：**M2-2 塔脚**（先改 TECH_PLAN §3：塔轴从 z 1930 挪到音乐厅中心 z 1830，原因见 DECISIONS_LOG 13；代码里所有写死的 1930 收进一个常量）。

**2026-11-11 · 第 1 次会话 · 第 0 步审计**

**2026-11-11 · 第 1 次会话 · 第 0 步审计**

- 做完了什么
  - `Docs/COVERAGE.md`：叙事 121 条 ▸ 全部编号对照（1-01 … E-10），外加 40 条全局规则（G-01 … G-40）。
  - `Docs/DECISIONS_LOG.md`：11 条冲突和处理（河、塔脚、调音方式、提示文字、测试放哪）。
  - `Tools/coverage_stats.py`：数 COVERAGE 里每种状态有几条。
  - 没有改任何游戏代码。
- 怎么验证的
  - 编译：`bash Tools/cli/unity.sh -quit -logFile Logs/compile.log` → `Exiting batchmode successfully now!`，没有 `error CS`，没有 warning。
  - 出包：`BuildTools.BuildGame` → `Build Finished, Result: Success`，`Builds/Lulu/Lulu.exe`，123 MB。
  - autopilot（4 倍速，自动解题）：`Logs/run_20261111_audit/autopilot.log`。从标题走到片尾名单再回到标题，没有 exception。一次 `STUCK`（见下面「现在的真实状态」）。
- 没验证的和原因
  - 真人输入通关（`-autopilot-human`）：没跑。调音方式马上要换成 F + A，换完再跑才有意义。
  - 60 帧：autopilot 里全程 144（垂直同步上限），但这是 RTX 4080 的开发机，不是 Roma 的 MSI。
  - EditMode 测试：工程里一个测试都没有。
- 自己做的决定：`Docs/DECISIONS_LOG.md` 第 1–11 条。
- 下一步：M1-1（autopilot 的三个毛病），然后 M1-2、M1-3。

## 现在的真实状态（2026-11-11，`main@7566f6f`）

能从头走到尾。每条 ▸ 都能触发，是灰盒：方块、胶囊体、合成音。

**每章时长**（autopilot，自动解题，不收可选声音；游戏内时间）

| 章 | 目标 | 实测 | 差 | 说明 |
| --- | --- | --- | --- | --- |
| 一 · 荒原 | 6 | 4.9 | −1.1 | 自动解题把三次调音压到各约 2.5 秒；真人会多 20–30 秒。没去可选浅沟（0–1 分钟） |
| 二 · 图书馆 | 7 | 3.5 | −3.5 | 三次调音一共只用了约 8 秒（目标约 60 秒）；回忆 autopilot 一开始就按住左键 |
| 三 · 河 | 8 | 4.8 | −3.2 | 划船段只用了约 1.5 分钟就收满 6 个进入飞驰（目标 3.5 分钟）；风只握了 4 秒 |
| 四 · 音乐厅 | 6 | 5.3 | −0.7 | 在范围内 |
| 五 · 塔 | 8 | 约 4（估） | 约 −4 | 这一章 4 倍速量不准：台阶的节拍跟的是音频时钟，不随倍速变快（M1-1 要修）。攀登约 1.9 分钟是准的；摔倒以后到松手 autopilot 只用了约 1.5 分钟，叙事是 6 分钟 |
| 尾声 | 3 | 2.8 | −0.2 | 在范围内 |
| 合计 | 38 | 约 25 | 约 −13 | |

差得多的三章（二、三、五）先不动内容：等 F + A 和 0.4 的难度表落地、用真人输入模式重新量过，再提调整方案。方案写在这里，不自己砍也不自己加。

**毛病**
1. autopilot 走完一遍不退出，会从标题再开一遍。原因：`Autopilot.Loaded` 数 `00_Boot` 的加载次数，第一次加载发生在它自己被创建之前，所以数不到 2。
2. `-autopilot` 给相对路径时，截图全部存不下来（`Failed to store screen shot`）：`ScreenCapture` 把相对路径算到 `Lulu_Data` 下面。CLAUDE.md §3 给的命令恰好就是相对路径。日志能写是因为 `StreamWriter` 按当前目录算。
3. `STUCK going to into corridor at (2.2, 8.0, 404.4)`：autopilot 卡在图书馆正门的门框上（门柱在 x = ±2.2）。是 autopilot 的路线贴着门柱走，不是关卡的问题，但要修，不然日志里一直有 stuck。
4. 4 倍速下第五章的台阶不加速（见上表）。
5. 游戏里除了叙事允许的文字，还有两行灰盒提示（G-11）。
6. 默认调音方式是 A，而且读的是这台机器上次在实验室里选的（G-12）。

**冲突清单**（处理见 DECISIONS_LOG）

| 冲突 | 谁和谁 | 处理 |
| --- | --- | --- |
| 河的样子：笔直大河 + 高花 ↔ 弯溪 + 荷叶封顶 | 叙事、代码 ↔ DECISIONS | LOG 1、2 |
| 塔脚：四根巨柱 ↔ 16 根细柱 + 浅水 | 叙事、TECH_PLAN、代码 ↔ DECISIONS | LOG 3 |
| 第四章身后的高墙 ↔ 参考图里水漫上盘面、柱间是天 | 叙事 ↔ `LULU-tower.jpg` | LOG 4 |
| 调音方式：A / C 两个原型，代码默认 A ↔ F + A | 叙事、Plan、代码 ↔ DECISIONS | LOG 5、6 |
| 多余的提示文字 | 代码 ↔ 叙事 0.9、CLAUDE §4 | LOG 7 |
| 美术分工、音乐日期 | Plan v4 ↔ DECISIONS | LOG 8 |
| 片尾名单的署名 | 代码 ↔ 现在的分工 | LOG 9，留给 Roma |
| 要跑测试但没有测试 | CLAUDE §3 ↔ 工程 | LOG 10 |
| 实体萤火虫上限 900 ↔ 约 500 | 代码 ↔ CLAUDE §4 | LOG 11 |

## 里程碑和任务

每条任务后面的括号是 COVERAGE 编号。做完一条打勾，写一句怎么验证的。

### M1 · 核心锁定（目标 11/15）

- [x] M1-1 autopilot：走完回到标题就退出；相对路径也能存截图；台阶节拍跟着倍速走；日志里的每章分钟数换算成游戏内时间；正门不再卡（G-34）。验证：`run_20261111_m1` 日志第 1 行输出路径是绝对的，末尾 `route complete` + `quit` + `minutes …`，无 STUCK
- [x] M1-2 配置资产 `Tuning`（G-35）。验证：测试 `TuningDefaults_AreTheNarrativesNumbers`
- [x] M1-3 调音方式 F + A（G-12、G-14、G-16、1-06、2-03、2-10、3-15、5-22）。验证：测试 `FA_*` 8 条；日志里每次 hold 都是 `with FA_CloseTune`
- [x] M1-4 难度按 0.4 表（G-13）。验证：Bench 普通玩家 3.9 / 6.7 / 12.3 / 12.1 / 24.5 秒，失败 0.0，`IN_RANGE`
- [x] M1-5 关掉灰盒提示文字（G-11、G-25、G-33）。验证：联系表里调音特写（06、07、21、25 格）没有文字条
- [x] M1-6 测试 13 条全过（G-40、5-08、5-09）
- [x] M1-7 远处的八音盒（G-31、4-03）。验证：只读了代码和编译；听感留给真人
- [x] M1-8 橘色靠近时自己「说话」（G-22、2-14）。验证：读代码；截图太粗看不出闪烁
- [x] M1-9 尾声不硬切（G-04）。验证：尾声 2.84 分钟（原 2.79，多出的就是飞回塔顶的 7 秒）；联系表 45 格是塔顶
- [x] M1-10 形状收成一点；橘色漏出去时特写还在（1-08、1-13）。验证：读代码；留给真人
- [x] M1-11 实体上限 500（G-24）。验证：日志 `fireflies` 最大 97
- [x] M1-12 菜单截图（G-09、G-27、G-36）。验证：联系表 03、04、05、30 格
- [x] M1 验收：G 条目除 G-29、G-38、G-39（画面，归 M3）外全部「已做」；Bench `IN_RANGE`；出包、autopilot 走通；tag `m1`；PR；`Docs/MORNING.md`

**M1 之后的每章时长**（autopilot，自动解题；游戏内时间；第五章这次量准了）

| 章 | 目标 | 实测 | 差 |
| --- | --- | --- | --- |
| 一 | 6 | 4.95 | −1.05 |
| 二 | 7 | 2.81 | −4.19 |
| 三 | 8 | 4.82 | −3.18 |
| 四 | 6 | 5.30 | −0.70 |
| 五 | 8 | 3.09 | −4.91 |
| 尾声 | 3 | 2.84 | −0.16 |
| 合计 | 38 | 23.81 | −14.19 |

自动解题把每次调音压到 2.5 秒以内，回忆和黑屏也是立刻按键，所以这是下限，不是玩家的时长。按 Bench 的普通玩家补回调音时间：一章 +0.2、二章 +0.7、三章（12 次顺着接各 4.5 秒已经算在内）+0。真人还会看、会停。M2-9 用 `-autopilot-human` 重新量，再写调整方案。先记下已经看得见的两处：
- 第二章：自动通关里回忆只放了几秒（autopilot 一松左键就结束）。玩家如果按住，是 45 秒。
- 第五章：摔倒以后到松手一共只有约 1.2 分钟，叙事是 6 分钟（死寂约 1、重逢约 1、升起约 1、塔顶约 2、其余约 1）。这一章的节奏本身偏快，不只是 autopilot 按得快。方案等量完再提。

**截图里看到的**（`Logs/run_20261111_m1/sheet.jpg`，格子编号）
- 00–01 标题：荒原、远处的塔、`LULU`，Lulu 很小。对。
- 03–05 暂停、设置、声音册：能开能关，字很小，灰盒 IMGUI，画面归 M3。
- 06–07 调音特写：两道手的弧线、中间的圆环、右上的光点都在，没有文字。对。镜头里 Lulu 的侧脸占了左边三分之一，可以接受。
- 08–10 第一章走路：风里的尘土是一块块米色长方形，太大太实；绿草是粗方柱。难看，是灰盒粒子，M3-2 换。
- 11 坡顶：`LULU`、图书馆穹顶骨架、塔在后面。构图对，定调画面 1 的机位可以用这个。
- 14–16 图书馆走廊：镜头不穿墙。灰。
- 17 图书馆回忆：**镜头钻进了 Lulu 的头发里，半个画面是后脑勺**，书页是一块过曝的白。要修（M2-4）。
- 18–26 河（旧的直河，M2-1 之前拍的）。
- 27–35 音乐厅：进场时盘面被黄昏染成粉色，塔和四根柱；吸走时满屏橘色粒子；机器人让路时两个大胶囊挡在镜头前（31–33）。光轨看得见。要修的是挡镜头（M2-6）。
- 36–41 塔：台阶、夜、小狗停在台阶上（41 格看得到它）。对。
- 42 尾声开头：镜头在 Lulu 正面，他一只手伸着（摔倒时的 Reach 姿势没收回）。小毛病，记下（M2-8）。
- 43–44 流星回望：**几乎全黑，什么都认不出**。夜里的各个空间没有光。M3-3 做夜景时处理，M2-8 先保证路线上的场景都加载了。
- 45 塔顶时间流逝：Lulu 和小狗身上长了绿球。对（画面归 M3）。
- 46 最后一个镜头：黎明的荒原和几根绿草。对。
- 47–49 回到标题、新游戏的黑屏。对。

### M2 · Alpha：整条路线（目标 11/15）

- [x] M2-1 河按 DECISIONS 重建（3-03、3-04、3-14、3-17、3-18）。验证：`Logs/run_20261111_river`，联系表 `sheet_c3.jpg`：02–06 格弯溪、荷叶顶、看不见塔；07 格塔露出来；08 格冲刺。声源对应的东西（花瓣、鱼、芦苇）还没有，3-04 仍是「部分」，归 M3 模型
- [x] M2-2 塔脚按 DECISIONS 重建（4-02）。TECH_PLAN §3 先改了：塔轴 z 1930 → 1830。验证：`Logs/run_20261111_tower` 全程走通；联系表 `sheet_c45.jpg`（柱廊、浅水、穹顶下的暗厅）、`sheet_c5.jpg`（沿柱廊内侧的台阶、升起）
- [x] M2-3 第一章：起风后干草会动（1-15）
- [x] M2-4 第二章：书页从书架上飞出来；小狗为可选声音停下；小铃碰一下才响；回忆的镜头不再钻进头里（2-17、2-18、2-22、2-23）
- [x] M2-5 第三章：回忆伸手的时间；冲刺时只剩镜头；河水干涸（3-13、3-17、3-18）
- [x] M2-6 第四章：光轨越来越满；抓住的那只光被拉长；机器人不挡镜头；进场是中午、随吸走变黄昏（4-05、4-07）
- [x] M2-7 第五章：沙沿台阶滑；膝盖那一下的碎屑；她敲回玩家的停顿；声音从闷到开；星河经过才点亮小狗；星空（5-05、5-07、5-13、5-15、5-18、5-21）
- [x] M2-8 尾声：绿痕留到最后；晨露；塔顶的小花用一点光代表、会晃；哼唱下面有风声；回标题时镜头先移到标题机位（E-02、E-03、E-06、E-08、E-10）
- [x] M2-9 autopilot 两种跑法：`-autopilot-optional`（收齐可选声音）、`-autopilot-nocollect`（河上一个都不收）（1-19、2-23、3-07）
- [x] M2 验收：COVERAGE「没做」「不符」为 0（▸ 121 条：已做 109，部分 6，音乐轮 6）；`-autopilot`（`run_20261111_tower`）、`-autopilot-optional -autopilot-nocollect`（`run_20261111_m2_optional`）、`-autopilot-human`（`run_20261111_m2_human`）都从标题走到片尾再回标题，没有 STUCK、没有 ERROR；测试 15 条全过；tag `m2`；PR #6 已更新；MORNING 已更新

#### M2 的时长（游戏内分钟）

| 章 | 目标 | 自动解题 | 真人输入 | 收齐可选、河上不收 | 真人输入和目标的差 |
| --- | --- | --- | --- | --- | --- |
| 一 · 荒原 | 6 | 4.95 | 5.03 | 6.08 | −0.97（去浅沟就是 6.08，在范围内） |
| 二 · 图书馆 | 7 | 2.81 | 3.54 | 2.96 | **−3.46** |
| 三 · 河 | 8 | 4.69 | 4.69 | 5.91 | **−3.31** |
| 四 · 音乐厅 | 6 | 4.69 | 4.70 | 4.70 | **−1.30** |
| 五 · 塔 | 8 | 3.11 | 3.79 | 3.21 | **−4.21** |
| 尾声 | 3 | 2.85 | 2.96 | 2.98 | −0.04 |
| 合计 | 38 | 23.1 | 24.7 | 25.8 | −13.3 |

「真人输入」是模拟的手，不是人：调音时长是准的（低鸣 4.6 秒、风滚草 6.8 秒、脚步 13.1 秒、翻书 13.4 秒、交谈 30.3 秒，对 0.4 表的 5 / 8 / 15 / 15 / 30），但它不停下来看、不走弯路、黑屏里 6 秒一到就敲。真人会更长，长多少要等试玩。下面是按「模拟的手」算出来的缺口和**建议**，都没有做，等 Roma 定：

- **二 · 图书馆（差 3.5 分钟）**。叙事的分配是：前两个声音 2.5 分钟、交谈 1.5、对闪到回忆 1.5、小狗和走出 1、可选 0.5。实际：三次调音一共约 1 分钟，回忆 45 秒，其余是走路。空间按叙事的尺寸搭的（大厅直径 30 米、走廊 25 米），走一条走廊只要 16 秒，所以怎么走都凑不出 7 分钟。可以选的：
  - A（推荐）：不动空间，接受这一章约 4–5 分钟，全片约 30 分钟（Plan 写的范围是 30–40）。
  - B：走廊从 25 米加到 40 米，借书机器人的巡回路线跟着加长（跟着它调音的那一段会自然变长）。多约 1 分钟。动 `SceneBuilder.BuildLibrary`。
  - C：进门到第一个声音之间加一段「只是听」的时间（翻书声从远处传来，光从穹顶慢慢移过去）。这是加内容，要改叙事。
- **三 · 河（差 3.3 分钟）**。划船段现在约 2 分钟（收满 6 个就进飞驰；一个都不收、划到头是 3.9 分钟，正好是叙事的 3.5）。飞驰段 360 米按 5.5 米/秒只有 65 秒，叙事写 2.5 分钟；冲刺 340 米按 9 米/秒只有 38 秒，叙事写 1 分钟。叙事的数自己对不上：1.2 公里的河要用 8 分钟走完，后 700 米平均只能 2.6 米/秒，和划船差不多，谈不上「飞驰」。可以选的：
  - A（推荐）：进入飞驰的条件从「收满 6 个」改成「收满 9 个」（`Tuning.soundsForRibbon`），划船段回到约 3 分钟；飞驰和冲刺的速度不动，保住「快」。这一章约 6 分钟。
  - B：飞驰 5.5 → 4 米/秒，冲刺 9 → 6 米/秒（`Tuning.rideSpeed`、`rushSpeed`）。到 7 分钟，但不那么像飞。
- **四 · 音乐厅（差 1.3 分钟）**。塔轴挪到音乐厅上方以后，从音乐厅到阶梯入口近了约 60 米。吸走是按叙事的 2 分钟做的（`Tuning.absorbSeconds`）。建议不动；真人在这里会去抓萤火虫、开声音册看，自然会长。
- **五 · 塔（差 4.2 分钟）**。攀登 1.9 分钟（准）。摔倒以后：黑屏由玩家决定（模拟的手只等了 6 秒，叙事按约 1 分钟算）；重逢约 35 秒、升起约 45 秒、塔顶约 15 秒。重逢和升起已经按叙事的「各约 1 分钟」放慢过一次（DECISIONS_LOG 14）。塔顶叙事给了 2 分钟，现在只有「走到天线、按住、听完、松手」。可以选的：
  - A（推荐）：塔顶落地后先不给调音，让镜头绕天线和星海慢慢转约 20 秒再交出控制；全部声音回放从每个 1 秒改成 1.5 秒（十几列就是多出约 8 秒）。动 `Chapter5Tower.Summit`、`SummitSequence`。
  - B：不动。黑屏和塔顶本来就是让玩家自己停留的地方。
- **一 · 荒原、尾声**：在 ±1 分钟内。

### M3 · 画面（目标 11/22）

- [x] M3-1 Blender 流水线：`Tools/blender/lulu_bl.py`、`render_preview.py`、`assets.json`、`python Tools/build_assets.py`；`AssetLibrary` + `AssetTool`（`Lulu/Art/Sync Generated Assets`、`Lulu/Art/Replace Asset…`）；`Docs/art/ASSETS.md`。验证：9 个资产生成、同步、进游戏；`ReplaceFromArgs` 命令行跑过一次（`Logs/replace_plant_lotus_bud.log`）。**还差**：场景里其余的灰盒几何体（墙、地形、柱子、台阶）还是代码拼的，没有变成 Prefab；它们换成资产是 M3-5 的事
- [ ] M3-2 着色：`Lulu/Toon` 第一遍做完，全部不透明材质都在用。Eva 的 Lulu 和小狗在运行时换成了三渲二的替身材质（LOG 28）。水有了自己的着色器 `Lulu/Water`（两色的软边涟漪慢慢漂、浅色的波峰、远处映天色），河和盘面的浅水都在用。**还差**：水没有倒影；萤火虫的光没动
- [ ] M3-3 天空和时间：渐变天空、太阳圆盘、8 个关键帧的色表、地面薄雾、星空第一遍做完。**还差**：云（塔脚要大团白云，STYLE §4）；每章一张 LUT；光束（黎明的低角度光、穹顶漏下的光、荷叶缝里漏下的光）
- [ ] M3-4 五张定调画面：autopilot 在固定时刻存 `key1_crest` … `key5_climb`，`python Tools/keyframes.py <run 文件夹>` 把它们和参考图并排拼进 `Docs/shots/keyframes/`。**第 1 遍拼过了，评语在 `Docs/shots/keyframes/NOTES.md`**：色调对上的是河（3）、塔脚（4）、攀登（5）；坡顶（1）主色不对（已改，待看）；图书馆圆厅（2）差得最远，要等模型。五张都还差「只剩模型精度」很远，每张的下一步写在 NOTES 里
- [ ] M3-5 模型。已有（草模，已接进游戏）：荷叶 ×3、荷花、花苞、小木船、白色机器人、书架 ×2、藤蔓 ×2、香蒲 ×2、石头 ×3、干草丛 ×2、枯灌木、风滚草。**还差**（按定调画面的先后）：图书馆圆厅和穹顶、桌子和书、书页；塔脚的柱子和穹顶、音乐厅的同心圆台阶；河上声源的 6 种东西；Lulu（三种外壳 + 苔藓）、小狗、小禾的投影（G-37、G-38、G-39、2-18、3-04、3-12、4-03、5-07、5-13、E-07）
**M3 第一遍看到的**（联系表在 `Logs/run_20261111_m3a`、`m3d` 下；这些文件不进 Git，重跑 autopilot 再用 `python Tools/contact_sheet.py` 就有）

- 标题和第一章（`m3a/sheet_a.jpg`）：金色的黎明，太阳在塔右边，塔是雾里淡淡的剪影，地面是赭色的尘土，标题那一帧 Lulu 很小。主色对、最亮处对、三层纵深有了（近处深赭、中景 Lulu、远处溶进天色）。差：干草还是细方棍；绿痕是方柱和方片（颜色已经改成嫩黄绿，形状要换成草的模型）；地上的高光点在截图里看不出来；起点两侧的山脊是两块深色的斜板，要换成地形。
- 坡顶（`m3a` 11、12 格）：图书馆穹顶的骨架和塔都在画面里，`LULU` 在天上。差：穹顶只有骨架，后面一片平绿。
- 图书馆（`m3d/sheet_c2.jpg`）：书架进来以后像图书馆了，白架子、淡色的书、淡青的阴影，走廊尽头是两个旧机器人，穹顶外看得见塔。差：圆厅的墙是一块块方板；没有穹顶漏下来的光；回忆那一场的画面还是橘色几何体。
- 河（`m3d/sheet_c3.jpg`）：最接近参考图的一处。青绿的水、头顶连成片的大荷叶、小木船、小狗、蓝紫的圆球、橘色的光点。差：荷叶的茎太多太黑、斜着交叉（已改成每片叶子自己一根直茎，还没看结果）；岸是光秃秃的草坡，参考图里岸边堆满了叶子、花和香蒲；水是一块平色，没有波纹和倒影；没有漏下来的光柱；码头还是一块棕色方板。
- 塔脚进场（`m3d/sheet_c4.jpg` 27、28 格）：白盘面、蓝天、一圈淡蓝白的高柱，和 `LULU-tower.jpg` 的色调对上了。差：没有云（参考图一半是大团白云）；盘面白得过曝，看不出浅水和倒影；河口的荷叶只有几片平的圆片；柱子没有柱头柱础的细节；下沉的音乐厅在这个机位几乎看不见（参考图里是画面中间一圈圈的台阶）。
- 音乐厅里面（`m3a/sheet_c45.jpg` 29–34 格）：一片淡紫的雾，Lulu 看得清，别的都糊在一起；白机器人在白地上读不出来。这一章要的是压迫感，现在是「朦胧」。下一步：穹顶下面更暗、机器人加强轮廓光、雾调薄。
- 攀登（`m3a/sheet_c5.jpg`）：深蓝的夜、星空、柱子的剪影、下面发亮的浅水。定调画面 5 的气氛有了。差：消音波纹在截图里看不见。
- 摔倒和她出现：机位已经挪到侧后方，还没看新的截图。

- [ ] M3-6 每个空间每个关键时刻一张截图进 `Docs/shots/`，每张一句评语；每章一张联系表 `Docs/shots/<章>_flow.jpg`，对照 CLAUDE §10 写评语。**第一遍做了**：六张联系表和 `Docs/shots/FLOW_NOTES.md`。**还差**：FLOW_NOTES 里「没做到的」七条；书页飞起、小狗醒来这两个时刻没有截图
- [ ] M3 验收：截图表完整；tag `m3`

### M4 · 视觉版 Beta（目标 11/25）

- [ ] M4-1 内容冻结；COVERAGE 里除「音乐轮」外全部「已做」
- [ ] M4-2 性能：河和塔顶的帧率（关垂直同步量），写在这里；不达标就降实体数、加 LOD、合批。**在开发机上量过了**（2026-11-11，`Logs/run_20261111_perf`，`-autopilot-novsync`，RTX 4080 Laptop，2560×1440，4 倍速所以每帧的物理步数比正常多，数字偏保守）：标题 85（含加载）、荒原 701、图书馆 507、河 306、音乐厅 303、塔 264、尾声 430 帧/秒。最差的一帧：开场加载 141 毫秒；游戏中是河上的一次 65 毫秒，其余都在 22 毫秒以内。之前河谷卸载时的 132 毫秒卡顿这一次没出现。在这台机器上不需要降。**还差**：目标机器（MSI）上没测，留给 Roma；所以这一条不打勾
- 新加的 autopilot 开关：`-autopilot-novsync`（关垂直同步，日志里的 fps 才是真的余量）
- [ ] M4-3 测试全部通过
- [ ] M4-4 试玩包（`PlaytestPackage`）+ `Docs/PLAYTEST_ASKS.md`。**出过一次**（2026-11-11）：`Builds/Lulu_playtest_20261111.zip`，102 MB，里面是 `Lulu.exe` 和 `LuluLab.exe`；包里的游戏从第五章跑到片尾的结果见接力段。PLAYTEST_ASKS 加了 M3 的四个问题。内容还没冻结（M4-1），所以这一条不打勾，冻结以后要重新出
- [ ] M4 验收：这份文件第一行写 `ROUND_DONE`

### M5 · 音乐（这一轮不做）　M6 · 交付（12/7 冻结，12/10 提交）

## 留给 Roma

1. **片尾名单怎么署名**：现在写的是 Eva 做美术、Roma 做引擎。（LOG 9）
2. **F + A 试玩**：M1 做完以后玩一遍第一、二章，看不给文字能不能懂。问题列在 `Docs/PLAYTEST_ASKS.md`（M1 结束时写）。
3. **K04 三种变暗减不减**、**G01 用系统音还是无声**：DECISIONS 里都是「暂定」。实验室里能逐个开关。
4. **在 MSI 上跑一次**：这台开发机是 RTX 4080，测不出目标机器的帧率。
5. **时长**：灰盒比 38 分钟短约 13 分钟，主要在第二、三、五章。M2 结束时会有真人输入模式的数和调整方案，方案等你点头。
6. **音乐轮**：COVERAGE 里标「音乐轮」的 6 条，触发点都在，名字和 `Synth.cs`、`MusicDirector.Define` 对齐。
7. **这台机器写坏了四个 git 对象**（2026-11-11，三次提交里；其中三个是 `10_Wasteland.unity`，一个是 `20_Library.unity`，都是最大的场景文件）：都修好并推上去了，远端没问题，但原因不明。第四个是提交以后、push 之前的 `git fsck` 查出来的，所以这一步有用，要一直留着。建议查一下 D 盘（`chkdsk`）、内存，或者看杀毒软件有没有在扫 `.git`。细节在接力段「M3 第六批」的「环境」。
8. **标题画面天上有 `LULU`**：CLAUDE §4 只列了「坡顶 `LULU`」。标题那一处是原来就有的，我没动。要不要留，你定。
9. **J06 河水「瞬间干涸」**：现在只落 0.18 米，剩一片浅水荷塘（LOG 27，为了对上 DECISIONS 的塔脚画面）。想要真的抽干，把 `Tuning.riverDrop` 改成 1.55。
