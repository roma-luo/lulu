# 宣传截图和预告片素材的工具（测试入口，2026-12-01）

只在命令行带了对应开关时生效，不改任何默认值、不影响正式流程。代码：`Assets/Lulu/Scripts/Prototype/CleanView.cs`、`ShotCapture.cs`、`FilmShots.cs`。

## 1. `-clean`：干净画面

不画：所有键帽（`KeyCaps`）、点击提示和悬崖大花的 "Collect every sound here to fly on" 加计数点（`ClickPrompt`）、移动提示 WASD、`Hold RMB`、灰盒提示和实验读数（`CalibrationManager`）、收集教程和元素名字（`SoundGarden`）、暂停 / 设置 / 声音册（`GameUI`）、开始页面（等同 `-no-start-menu`）、片名 `LULU` 和片尾名单（加 `-clean-keep-title` 才画）。
自动通关不再打开暂停、设置、声音册去截图；真人输入模式也不按 Tab。
Eva 的测试光球在这次运行里关掉（`SoundGarden.TestOrbs = false`，源码默认值不变），声音自己的光照常出现。第一章空气墙的调试显示强制关。
保留：黑场淡入淡出（`PostFX`）、云海（`CloudVeil`），它们是画面的一部分。

没处理的（都是测试模式自己的界面，正常和自动通关不会出现）：`ExploreDirector`（`-explore`）、`LabDirector`、`AuditionDirector` 的 OnGUI。

## 2. 截图倍率：`-shot-scale N`

`-shot-scale 1`（默认）：和以前完全一样，`ScreenCapture.CaptureScreenshot(path)`。
大于 1：把主镜头在当帧再渲染一次，渲到 N 倍大小的 RenderTexture（`RenderPipeline.SubmitRenderRequest` + `StandardRequest`，走 URP 的完整流程，后处理和厚涂 pass 都在），读回存 PNG。是真的按 4K 渲染，不是放大。
`-shot-method screen` 改用 Unity 自带的 `ScreenCapture.CaptureScreenshot(path, N)`，只用来对比（URP 下它到底是重渲还是放大，没在本机验证过）。

RenderTexture 这条路里 **没有 IMGUI**：没有键帽（正好），但也没有黑场和云海。要黑场或云海的那一帧，用 1 倍。

按像素算的效果：

| 效果 | 4K 时 |
| --- | --- |
| 厚涂（`LuluPainterly`，Kuwahara） | 本来就按 `_ScreenParams.y / 1080` 缩放，不用补 |
| 峡谷的厚涂（`GorgePaint`） | 本来就按 `pixelWidth / 960` 缩放，不用补 |
| 水面颗粒、水下模糊 | 本来就按分辨率缩放，不用补 |
| URP Bloom | 补了：渲染时所有 Volume 的 Bloom 改成 `downscale Quarter`（2 倍时和 1 倍的 mip 链完全相同），超过 2 倍每翻一倍多一级迭代（最多 8），渲完还原 |
| 河上近处荷叶的溶解颗粒（`_LuluNearGrain.x`，按 `Screen.height` 算的） | 补了：渲染时乘 N，渲完还原 |
| URP 高斯景深（只在收集的特写里开） | **补不了**：URP 把半径钳在 2 像素（半分辨率缓冲），1 倍时是 1.5，4K 时要 3，只能到 2，模糊约为 1 倍的 2/3 |
| 河、峡谷的反射贴图 | 按窗口大小分配，4K 截图里反射会软一些 |
| 夜沙漠水面反射的模糊（`_NightReflBlur`，像素） | 4K 时窄一半；那一章的文件不许改，没补 |
| 单像素的抖动、颗粒 | 4K 时更细，这是对的 |

换了截图调用的文件：`Autopilot.cs`、`AlpineDirector.cs`、`GorgeDirector.cs`、`GrooveShots.cs`、`AutoShot.cs`。没换的（还是 1 倍）：`Chapter1Wasteland.cs` 的两处、`BoatShots`、`CamShots`、`LightShots`、`AlpineFly`、`GardenPlayCheck`、`StartMenu`、`NightDesertDirector`。
注意：`-autopilot-compare`、`-canopy-sky ABC` 这些比较模式在大于 1 倍时也能用（同步渲染，帧不会错位），但 `AutoShot` 的相对路径在大于 1 倍时按当前工作目录算，不再落到 `Lulu_Data` 下面。

## 3. `-film`：按计划拍

```
Lulu.exe -autopilot "D:/abs/run" -chapter 3 -autopilot-speed 4 -autopilot-optional -clean ^
         -film "D:/abs/film_out" -film-plan "D:/abs/plan.json" ^
         -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
```

| 开关 | 作用 |
| --- | --- |
| `-film <绝对目录>` | 打开这个工具，输出目录 |
| `-film-plan <绝对路径>` | 计划文件 |
| `-film-survey <秒>` | 探路：每隔这么多游戏秒用三个预设机位各存一张 1 倍 JPG 到 `<输出>/survey/` |
| `-film-timeout <秒>` | 最多跑这么多真实秒就退出 |
| `-film-autoshots` | 保留自动通关自己的截图（默认 `-film` 时自动通关只发节拍、不存图，省盘） |
| `-shot-scale N` | 静帧默认倍率 |

退出：计划里的项都拍完；或自动通关 route complete（正在拍或已触发未拍的项会让它等着拍完）；或超时。
日志：`<输出>/film.log`，每拍一项一行：名字、触发原因、章节、游戏时间、Lulu 位置和朝向、机位世界坐标和欧拉角、fov、分辨率、文件。结束时列出没等到触发的项。

### 计划文件

`JsonUtility` 读，数组包在对象里：`{ "items": [ {…}, {…} ] }`。没写的字段用下面的默认值。

触发：
| 字段 | 默认 | 说明 |
| --- | --- | --- |
| `name` | `itemNN` | 输出名 |
| `beat` | | 自动通关的节拍名（见第 4 节）。末尾 `*` 表示前缀匹配，如 `"c3_t*"` |
| `collected` | | 花园元素被收集：元素 id（如 `"s3_frog"`）或 `"any"` |
| `chapter` | 0 | 单独用（不写 beat / collected）：进入这一章 `afterSeconds` 游戏秒后。和 beat / collected 一起用：只在这一章里才算 |
| `afterSeconds` | 0 | 见上。`chapter` 为 0 时从游戏开始算 |
| `delay` | 0 | 触发后再等多少游戏秒 |
| `retrigger` | false | 每次再触发都拍（第二次起名字加 `_1`、`_2`）；有这种项时不会因「都拍完」而退出 |
| `count`, `every` | 1, 0 | 触发后共拍 `count` 张，间隔 `every` 游戏秒，名字加 `_00`、`_01` |

拍什么：
| 字段 | 默认 | 说明 |
| --- | --- | --- |
| `kind` | `"still"` | `"still"` 或 `"clip"` |
| `scale` | 0 | 静帧：0 = `-shot-scale`；clip：0 = 1 倍 |
| `jpg` | false | 静帧存 JPG（默认 PNG） |
| `png` | false | clip 的帧存 PNG（默认 JPG） |
| `quality` | 95 | JPG 质量 |
| `seconds`, `fps` | 4, 30 | clip 的长度和帧率 |
| `hold` | false | 拍的时候自动通关原地停住（用现成的 `Autopilot.HoldStill`：不走、船不划），拍完恢复 |
| `settle` | 6 | 镜头到位后等几帧再存静帧 / 开始录 |

clip：录的时候 `Time.timeScale = 1`、`Time.captureDeltaTime = 1/fps`、音乐节拍 `TempoScale = 1`，不管 `-autopilot-speed`，录完全部还原。游戏和自动通关照常往前走。帧存成 `<输出>/<name>/f_00000.jpg`，录完写 `<name>/clip.txt`（帧数、fps、分辨率、起止游戏时间，和一行 ffmpeg 合成命令）。1 倍的 clip 帧是屏幕读回，带黑场和云海；大于 1 倍走 RenderTexture，不带。

镜头 `cam`（不写 = 游戏自己的镜头）：
| 字段 | 默认 | 说明 |
| --- | --- | --- |
| `mode` | `""` | `""` 游戏镜头、`"orbit"`、`"fixed"` |
| `dist` | 4 | orbit：离她多远（水平） |
| `height` | 1.5 | orbit：机位比她脚高多少 |
| `yaw0` | 0 | orbit：相对她朝向的角。0 正后方，90 她的左边，-90 右边，180 正前方 |
| `yawSpeed` | 0 | 度/秒 |
| `lookUp` | 0.9 | 看向她脚上方多少米 |
| `lookAhead` | 0 | 看向她前方多少米（把她压到画面下方、看远处） |
| `distSpeed`, `heightSpeed` | 0 | 米/秒，慢慢拉远推近、升降 |
| `follow` | 0.8 | 秒：orbit 跟她朝向转的平滑（她走路时左右修方向，镜头不跟着晃）；静帧没有平滑 |
| `pos`, `look` | | fixed：世界坐标，写成 `{"x":0,"y":10,"z":500}` |
| `lookAtLulu` | false | fixed：看向她（脚上方 `lookUp`） |
| `fov` | 0 | 0 = 拍的时候镜头本来的 fov |
| `blend` | 0 | 混入的真实秒数（`LuluCamera.BlendSlow` 已经除掉了）；0 = 直接切。混入的过程不录 |
| `blendOut` | 0 | 拍完回到游戏镜头的秒数，0 = 直接切 |
| `noClamp` | false | fixed：允许在地面 / 水面以下 |

位置都跟着她动（orbit 跟她的位置和平滑后的朝向）。机位保证高出地面 0.3 米：夜沙漠用它的 `groundHeight`，别的章节向下打 layer 8 的射线；河和峡谷里她在水面上时，机位不低于 `RiverCourse.WaterTop + 0.3`。
用 `SetOverride` 叠上去，拍完放开。拍的时候章节自己要是也起了一个演出镜头，会被记下来，拍完还给它，不会被我们清掉。

### 例子：静帧

```json
{ "items": [
  { "name": "river_rowing_wide", "beat": "key3_river_rowing", "delay": 1.5, "kind": "still", "scale": 2,
    "cam": { "mode": "orbit", "dist": 9, "height": 1.2, "lookAhead": 25, "fov": 40 } }
] }
```

### 例子：clip

```json
{ "items": [
  { "name": "gorge_pool_side", "beat": "gorge_st_pool", "kind": "clip", "seconds": 6, "fps": 30,
    "cam": { "mode": "orbit", "dist": 5, "yaw0": 90, "height": 1.3, "yawSpeed": 4, "distSpeed": 0.15, "fov": 38 } },
  { "name": "first_collect", "collected": "any", "delay": 0.5, "kind": "still", "jpg": true }
] }
```

## 4. 可用的节拍名（`Autopilot.Shot` 的名字）

所有章节：`ch<N>`（进入第 N 章，`ch1` `ch3` `ch4` `ch5`）；`c<N>_t<游戏秒四位>`（每 40 游戏秒一张，`-autopilot-shots` 改间隔，名字不固定，用 `"c3_t*"` 加 `chapter` 或 `afterSeconds` 更好）。

第一章 草甸（`-chapter 1`）：`ch1_opening`、`ch1_tutorial`（第一次收集的特写）、`ch1_orange`、`ch1_orange_held`、`ch1_fluff`、`ch1_fluff_held`、`ch1_road_back`（镜头转身看花路）、`key1_crest`、`ch1_approach`、`ch1_grab`、`ch1_jump`、`ch1_leave`、`ch1_midair`、`ch1_clouds`；接着第二章开头 `ch1_landing_ch2`。

第三章 荷花河（`-chapter 3`）：`seed_approach`、`seed_head`、`key3_river_rowing`、`river_z900`、`river_handoff`；落水那一段（`-river-fall`）：`fall_fall`、`fall_enter`、`fall_sink`、`fall_flower`、`fall_swim`、`fall_under_boat`、`fall_drift_a`、`fall_drift_b`、`fall_board`；只在 `-autopilot-compare nearfade` 时：`nearblock<N>`。

第四章 峡谷（`-chapter 4`）：`gorge_begin`、`gorge_river_end`、`gorge_st_pool`、`gorge_aground`、`gorge_stepped_off`、`gorge_st_shallows`、`gorge_walk_half`、`gorge_st_dry`、`gorge_st_sink`、`gorge_st_mouth`、`gorge_mouth`。

第五章 夜沙漠的湖（`-chapter 5`）：`nd_handover`、`nd_start`、`nd_mid1`、`nd_mid2`、`nd_crest`、`nd_descent`、`nd_lake`、`nd_crest_view`、`nd_end`（到水边；片名在此后约 6 秒出现，`-clean` 时要加 `-clean-keep-title` 才画）。

不在现在流程里的：`key2_library_hall`（第二章）、`key4_tower_base`、`key5_climb`、`c5_summit`（旧的厅和塔）；`start_menu`、`pause`、`settings`、`book`、`book_emptied_page`（`-clean` 时不出现）；`cal_<kind>`（只在 `-autopilot-human`）。
