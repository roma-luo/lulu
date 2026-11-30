# Sound Garden：节奏收集 + 声音驱动生态律动（Eva 2026-11-23）

设计总表（四个场景、十二个元素、拟声层乐器、Suno 提示词）：https://claude.ai/artifact/MCpaS45iSvV99KDhHejMm9

## 玩法

1. Lulu 靠近一个声音（约 3 米）：它发光，Lulu 抬手；第一次出现 `Hold RMB · Listen`（原有流程，没改）。还没收集的声音每隔几秒在原地放一次它的真实录音，玩家循声找过去。
2. 按住右键：镜头推到手上，世界音量压低（原有流程）。**掌心上方出现这个声音的名字**，木鱼把它的节奏敲两遍，掌心里的一排光点跟着亮；光点之间的间距就是节奏的间距。
3. 光点下面出现一条细线 = 轮到你了。**右键继续按住**，用左键敲同样的节奏，每一下都有木鱼声：敲在点上，光点变成这个声音的颜色；偏了，变成暖橘色。
4. 敲对（整体快慢允许差 ±15%）：**Lulu 合拢双手把它收进去**（听和敲的时候她双手捧着、张开），0.7 秒后走原有流程（叮咚、光缩成一只萤火虫飞进队列）。然后：
   - 它的拟声旋律层从**下一小节**开始，用 1.5 小节淡入；
   - 它的真实录音先响一次，之后按规则时不时回到背景里（对齐小节，或随机）；
   - 这个场景的草木多“醒”三分之一。
5. 敲错：约 1 秒后再示范一遍。**不会失败，也不会丢东西**（§10「不惩罚」）。松开右键 = 退出，下次再来。

## 声音驱动生态律动

- `Groove.Energy`（0..1）= 当前场景收集了几个 / 3，跟着旋律层的淡入一起慢慢长。当前场景 = 离 Lulu 最近的那个花园声音所属的场景（220 米内）。
- **收集前屏息**：在花园场景里，世界原有的风先只保留 15%（`Groove.HoldBreath = 0.85`），收集越多越接近原来的样子。不在花园场景里，什么都不改。
- **随拍子起舞**：两拍一个来回（`Groove.BeatsPerSway`），和音乐的拍子锁在一起（读 MusicDirector 的音频时钟）。
  - 云上红花山的草和花（GPU 实例化绘制）：在 `AlpinePlant.hlsl` 的 `ALWind` 里加了一项，全部收集后约 7 cm（1 米高处，`Groove.PlantSway`），横着风向，像一阵波穿过花海。
  - 荷花河的荷叶（`LuluLeaf`）：在 `LuluRiver.hlsl` 的 `LRSway` 里加了一项，全部收集后 4°（`Groove.LeafSway`）。`_Sway` 为 0 的浮叶不动（原来就设计成不动）。
  - 有 Transform 的东西（香蒲、风滚草、云……）：挂 `BeatSway`，或在父物体上挂 `BeatSwayGroup`（菜单 `Lulu/Sound Garden/Make selection's children dance`）。`respondTo` 填一个元素 id，可以让它特别响应那个声音（荷叶 → `s2_waves`）。
- Shader 全局变量 `_LuluGroove`：x 草花摆幅（米）、y 相位（弧度）、z 风被压住的比例、w 叶子摆角（度）。全 0 = 和改之前完全一样。

## 改了哪些文件

新增：
- `Scripts/Calibration/MethodRhythm.cs`：新的收集方式 `CalMethod.R_Rhythm`。叙事附录 A 的五种情况都处理了：普通、不可能（橘色：每次示范节奏都会变，8 秒后自己结束）、加入（随便跟着敲，4.5 秒完成）、风（快敲对时她的笑声把它打散，10 秒后松手）、山顶。
- `Scripts/SoundGarden/RhythmBook.cs`：**十二个元素的唯一数据表**（名字、BPM、节奏、木鱼音高、误差、颜色、背景出现规则）。要调就改这里。
- `Scripts/SoundGarden/SoundGarden.cs`：`Groove` 和 `SoundGarden`（Game 在 00_Boot 上自动加）：旋律层解锁、真实录音、找声音的召唤、场景底乐、名字、`_LuluGroove`。
- `Scripts/SoundGarden/BeatSway.cs`、`BeatSwayGroup.cs`
- `Editor/SoundGardenMenu.cs`：菜单 `Lulu/Sound Garden`：`Place sound/…`（在 Scene 视图中心放一个元素的声音）、`Make selection's children dance`、`Check`
- `Editor/Tests/SoundGardenTests.cs`：数据表、判定、每个元素都能用机器人敲对、各种特殊情况
- `Resources/Audio/garden/README.txt`

小改（每处几行）：
- `CalibrationMethod.cs`：枚举加 `R_Rhythm`，`Create` 加一个分支
- `CalibrationManager.cs`：`DefaultMethod` 改成 `R_Rhythm`；加只读的 `Sources`；花园声音按名字找自己的萤火虫队列（它们都是 `SoundKind.None`）
- `SoundSource.cs`：加一个字段 `gardenId`
- `MusicDirector.cs`：十二个元素各一层、四个场景各一个底乐层（都是**静音的占位**，有同名 stem 才出声）；加 `HasStem`
- `Game.cs`：Awake 里加上 `SoundGarden`
- `AlpinePlant.hlsl`、`LuluRiver.hlsl`：见上面
- `LuluTests.cs`：`TheGamesMethod_IsFPlusA` 改成 `TheGamesMethod_IsRhythm`

## 素材放哪（名字对上就自动接上）

| 什么 | 放哪 |
|---|---|
| 元素的真实录音，3–5 段 | `Assets/Lulu/Resources/Audio/garden/<元素 id>/` 下面，文件名随意；按字母排第一个是收集那一刻播的 |
| 元素的拟声旋律层（Suno 拆出来的那一轨） | `Assets/Lulu/Resources/Music/<元素 id>.wav` |
| 场景的底乐 | `Assets/Lulu/Resources/Music/garden_base_s1.wav` … `s4` |

元素 id：`s1_grass s1_wind s1_geese s2_fish s2_waves s2_frog s3_sandwind s3_tumbleweed s3_footsteps s4_ripples s4_insects s4_nightbird`（2026-11-30：云雀换成大雁 `s1_geese`，`s4_owl` 改名 `s4_nightbird`）。
同一个场景的底乐和三条旋律层要一样长（同样的采样数），MusicDirector 让所有 stem 在同一个 dsp 时刻开始循环。

## 和现有规则冲突的地方（要 Roma 同意才能进 main）

1. **玩家的收集操作换了，Lulu 的收集动作没换。**（Eva 2026-11-23：Roma 的收集是 Lulu 的动作，和玩家怎么操作不冲突；玩家敲完木鱼，Lulu 再做这个动作收集。）`DECISIONS.md` 2026-11-11 暂定的 F + A 是玩家用鼠标合拢双手；这个分支把玩家操作改成敲节奏（R · Rhythm），敲对后 Lulu 合拢双手收集。F + A 和其他方式都还在实验室里，改回去只要改 `CalibrationManager.DefaultMethod` 一行。
2. **屏幕上多了元素的名字。** CLAUDE.md §4 和叙事 0.9 规定画面上只能有 `Hold RMB · Listen`。名字由 `MethodRhythm.ShowName` 控制，设成 false 就回到规则内。
3. **收集前草木“屏息”。** §10 说「风一直在吹，东西一直在慢慢动」。现在只在花园场景里、只压到 15%；`Groove.HoldBreath = 0` 就完全不压。

## 还没做 / 没验证

- 现有的场景里还没有放这十二个声音（场景是 Roma 那边搭的）。用 `Place sound` 放。原来河里的鱼（RiverFish）和水波（RiverWave）已经自动对应到 `s2_fish`、`s2_waves`；其他旧声音用它自己的脉冲速度生成一个三四下的节奏，照样能敲。
- 岩壁沙漠在游戏里还没有对应的空间。
- 真实录音、旋律层 stem 都还没有：没有的时候，敲击和律动照常工作，只是收集后听不到新的音乐层。
- Autopilot：默认模式下声音被自动判定成功（原来就这样）；`-autopilot-human` 模式下机器人会按节奏敲。

## 2026-11-24 夜间（Claude，未提交，在 `eva/river-fall-swim` 的工作区里）

### 改了什么
1. **听一遍就可以开始敲。** 第一遍示范结束后（最后一拍之后过 1/3 拍），玩家左键的第一下就算开始，不用等第二遍。原因：60 BPM 下两遍要 9 秒，第一次试玩在 4.6 秒时松手了（日志 "Lapping Water -> Cancel after 4.6s"）。第一遍里的敲击不算；跟着木鱼从头一路打拍子的玩家，会在第二遍时被判对。
2. **掌心那排节奏光点**挪到圆环上方，放大。实跑截图里原位置被 Lulu 的手臂挡住。
3. **补齐场景里的声音**（`GardenPlacements.cs`，运行时放进去，不改场景文件）：荷花河的蛙鸣（芦苇下游 10 米，左岸）；第一章花海的草丛（路线 s 85，右 4 米）、山顶的风（s 150，左 5 米）、云雀（s 230，右 3 米，离地 2 米）。都是 optional，不挡剧情和 Autopilot。位置都在表里，可以直接改。手动用 `Place sound` 放过的不会重复放。岩壁沙漠和环形湖还没有对应的空间。
4. **找声音：** 没收集的花园声音从 40 米外就有一团淡光，25 米内最亮，按它自己的节奏一下一下地亮。每隔几秒在原地放一次真实录音；还没有录音的，就用 3D 木鱼声敲一遍它的节奏。收集后（任何一处）都停。
5. **Play Check：** 菜单 `Lulu/Sound Garden/Play Check (lab, pictures)` 会在实验室场景里像玩家一样走一遍（靠近 → 按住右键 → 名字和木鱼 → 敲错 → 敲对 → 双手合拢 → 萤火虫 → 跟着打拍子），截图和 report.txt 放在 `Logs/sound_garden_check/`，跑完自动停止并回到原来的场景。
6. **测试：** 新加 4 个（提前敲、第一遍里的敲击不算、跟着打拍子、放置表），一共 32 个。

### 验证到哪一步
- 第 1–5 项的第一版：编译 0 错误，测试 31/31，Play Check 跑通，0 个错误。名字、示范、轮到玩家（两遍 9.3 秒）、敲错重来、敲对、Lulu 合拢双手、成功、场景生长和音乐层淡入都对。
- Play Check 发现的问题已经修了：跟着打拍子时第一遍最后一拍被当成开始，判错；光点被手臂挡住；远处的光太弱。
- **修完之后还没重新编译、没跑测试和 Play Check。** 凌晨 2:30 左右一个 Windows 弹窗（shellhost）挡在 Unity 前面，无法关掉。

### 早上要做
1. Unity 切到前台（会自动编译），Test Runner 里 Run All，应该是 32/32。
2. `Lulu/Sound Garden/Play Check (lab, pictures)`，看 `Logs/sound_garden_check/` 里的 report.txt 和 01–09 号截图。第 9 步现在是"跟着打拍子"，应该是 `solved = True`。
3. 用 GitHub Desktop 提交：只勾 Sound Garden 的文件（见下），新建分支 `eva/sound-garden-night`。

本次改动的文件：`Scripts/Calibration/MethodRhythm.cs`、`Scripts/SoundGarden/SoundGarden.cs`、`Scripts/SoundGarden/GardenPlacements.cs`（新）、`Scripts/SoundGarden/GardenPlayCheck.cs`（新）、`Editor/SoundGardenPlayCheck.cs`（新）、`Editor/Tests/SoundGardenTests.cs`、本文件，以及 Unity 为新文件生成的 `.meta`。

### 注意
- 近景时右边那团很大的绿光，是声音自己原有的发光球（所有声音都一样，镜头离得近才显得大），不是这次加的。要不要在聆听时把它调暗，由你和 Roma 决定。
- 实验室场景开着读数面板（左上角和左下角的文字），所以截图里有这些字，游戏里没有。


## 2026-11-30（夜）四个场景都“从环境声长成一首歌”

荷花河的结构照搬到另外三个场景：进场只有环境声 → 每收集一个，下一小节它那组乐器淡入、真实录音之后按规则出现 → 三个都收集，收齐层两小节后涨起来。

| 场景 | 空间 / 章节 | 音乐（循环） | 环境声 | 收集顺序 → 加入的乐器 | 收齐层 |
|---|---|---|---|---|---|
| s1 花海山 | 10_Wasteland，第一章 | S1 花海山 B-inspo 第 8–48 小节，40 小节 146.2 s，65.68 BPM（原曲有渐慢，逐小节拉齐到一个速度） | 花海山环境音 48 s | 草丛 = 吉他 + 键盘 → 山顶的风 = 弦乐 + 合成器 → 天上的大雁 = 木管 + 低音 | 铜管 + 鼓 + 打击乐 + 其他 |
| s2 荷花河 | 30_River，第三章 | 不变（E_01 分轨，第 14–46 小节） | **换成**荷花池环境音 48 s | 水波 = 键盘 → 鱼 = 木管 + 合成器 → 蛙 = 低音 + 吉他 | 不变 |
| s3 岩壁日落 | 40_Gorge，第四章（下船后步行） | S3 岩壁日落 B-inspo 第 18–34 小节，16 小节 67.4 s，57.0 BPM | **还没有**（素材缺） | 黄沙风 = 合成器 + 木管 → 风滚草 = 打击乐 + 吉他 → 脚步 = 低音 + 键盘 | 弦乐 + 铜管 + 鼓 + 其他 |
| s4 沙漠湖夜 | 50_NightDesert，第五章 | S4 沙漠湖夜 D-sparse 第 8–32 小节，24 小节 101.8 s，56.6 BPM，4/4（不是 3/4；逐小节拉齐） | 沙漠湖夜环境音 48 s | 虫鸣 = 吉他 + 合成器 → 夜鸟 = 木管 + 低音 → 水波轻推 = 键盘 | 弦乐 + 铜管 |

- 每一步的响度：单独第一组约 −23 LUFS，加第二组 −20.5，第三组 −18，收齐 −15（花海山的收齐层鼓点峰值高，做了限幅，整体约 −16）；环境声 −33 LUFS
- 真实录音（`Resources/Audio/garden/<id>/`，5 段）和敲击切片（`Resources/Audio/garden_hits/<id>/`，5 段，峰值 −6 dBFS）都从 `lulu/Sound/<场景> sound effect/` 切出。蛙鸣每段调到 D 大调最近的音（B6 / A6 / C#6 附近）。荷花河的鱼第一次有了录音
- 岩壁日落的风滚草、脚步还没有录音：收集时只有木鱼，收集后没有录音回来（音乐层照常加入）
- 摆放（`GardenPlacements`，运行时放，不改场景）：峡谷按 `Chapter4Gorge.laneData.walk` 的 18% / 48% / 78%；夜沙漠按 `Chapter5NightDesert.walk` 的 30% / 62% / 终点前 7 m。都离路 2–2.5 m，optional
- `MusicDirector`：花园分轨不再从开机就全部播放（20 条音量为 0 的循环会挤占 Unity 的 32 个真实声部），而是某个场景到了才一起 `PlayScheduled`（`StartScene`），离开且淡到 0 后停掉。节拍按该场景循环的开始时刻计
- `SoundGarden.NearestScene`：离所有声音都超过 220 m 时，按章节判断场景（第一章 s1、第三章 s2、第四章 s3、第五章 s4），长长的步行路中间音乐不会断
- 注意：Roma 的峡谷章节注释写着“No sounds, no calibration”，这次在峡谷和夜沙漠加了可收集的声音，需要和 Roma 对齐
