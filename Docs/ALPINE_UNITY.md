# 高山草甸 · 第一章「草甸」和实验场景（10_Wasteland、91_AlpineLab）

第一章「草甸」的 Blender 画面搬进 Unity：先做成独立的实验场景 `91_AlpineLab`，2026-11-21 起接成正式的第一章（场景仍叫 `10_Wasteland`，见文末「接入第一章」）。
导出包和它的格式说明：`../blender_desert/unity_export/FORMAT.md`（坐标、贴图、公式都以它为准）。

## 给第一次打开的人

**启动（正式包）**：双击 `D:\harvard\ADV 9672\w12-lulu\04_script\lulu\Builds\Lulu\Lulu.exe`。第一章就是这片草甸：先是标题（从黑里淡入，天上 `LULU`），按任意键开始；开场长镜头之后交给你，一路走到崖尖，抱着大花飘进云里，然后（暂时）落到第二章。只想看第一章：加 `-chapter 1`（跳过标题）。窗口模式：加 `-screen-fullscreen 0 -screen-width 1920 -screen-height 1080`。正式包里第一章不能用 T 和 F9（那是实验场景的键）；按键见下表的前三行，调音按住鼠标右键。

**实验场景（只看画面）**：`Builds\LuluLab\LuluLab.exe -alpine`，必须带 `-alpine`，不带就是原来的校准实验场景。按键是下表全部。

**按键**

| 键 | 做什么 |
| --- | --- |
| W A S D | 走（方向跟着镜头） |
| 按住 Shift | 小跑 |
| 鼠标 | 转镜头（左右转一圈；上下有限度） |
| T | 切到手动，白天和清晨互换；再按一次回到自动（清晨随走的路程变成白天：30 米以内是清晨，到 170 米变成白天，往回走不会倒回去） |
| F9 | 截一张当前画面，存到 `D:\harvard\ADV 9672\w12-lulu\04_script\lulu\Logs\alpine_manual\`（文件名带时间、路程米数和清晨程度；这个路径是 exe 往上两级再进 `Logs\alpine_manual`） |
| Esc | 游戏原有的暂停菜单（在这个场景里没验证过） |

路线从草甸起点一直到崖尖，约 400 米。走出崖边掉下去会被放回最后站过的地面。

**已知问题**（2026-11-20 07:05 的最终包，截图 `run_20261120_alpine16*`；`Docs/shots/desert/current_unity_*` 就是这一包拍的）

- **崖尖往回看**：右侧帘子那里一条竖的细白缝，左侧草檐下一个小透白洞（和 06:33 的包一样；导出第 8、9 轮试过的新崖面带来更大的洞，已退回）。`cliff_tip` 和帘子都按双面渲染。
- **崖尖两侧的崖面（cliff_tip / 帘子）**：贴图竖向拉伸、几乎没有岩层，下部有成串的三角折面；草檐边缘一圈绿色尖牙垂在崖面上。
- **云海**：盖在崖尖右侧一个山包上，贴图被拉成条纹；程序云层（`unity.sea.*`）只减轻了一部分。
- **远处岩壁**：wall_L / wall_R 远处的部件偏糊；turn_side 左上那片雪坡（wall_L_mid / far2）还有几条弯线（第三次重烘后变淡）。
- **近处岩壁**：贴地的一段有一条没有岩层的竖纹带子；台阶影子边凑近看有小锯齿。
- **石头**：草甸上的鲸背石默认关掉（`unity.rocks.on` = 0：光滑的白包，不好看）。
- **Lulu**：会话 C 换上的机器人模型，用游戏原来的着色器，没按这个场景的光调；清晨时比周围略亮、略暖。
- **草和花**：最远 260 米，再远是地面上画的草；走路时近处格子分帧填充。最终包 2 倍速自动走平均 8.3 毫秒；偶尔有单帧长停顿（最后一次跑在 182 米和 300 米各有一帧 60–70 毫秒，前几次跑没有，原因没查清）。
- **没测过的**：真人键鼠（WASD、鼠标转镜头的手感、T、F9、Esc 菜单）都没有人按过，只有程序自动走（`-alpinefly`）。
- 没有音乐和这个场景专用的音效。

## 1. 怎么跑

| 做什么 | 命令 |
| --- | --- |
| 导入导出包、建材质、建场景（可重复跑；真贴图覆盖同名文件后再跑一次即可） | `bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.SceneBuilder.BuildAlpine -logFile Logs/alpine_scene.log`（可加 `-alpineSrc "<绝对路径>"`，默认 `../blender_desert/unity_export`） |
| 出包（校准实验 + 高山，非 development，截图没有水印） | `bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.BuildTools.BuildAlpine -logFile Logs/alpine_build.log` → `Builds/LuluLab/LuluLab.exe` |
| 自己走 | `Builds/LuluLab/LuluLab.exe -alpine`（WASD + 鼠标，`T` 白天/清晨平滑切换） |
| 九机位截图 | `Builds/LuluLab/LuluLab.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -alpineshots "<绝对目录>" -alpine-time day`（或 `dawn`、`0.5`） |
| 只截几张 | 加 `-alpine-only start,edge` |
| 沿路线环视 | `-alpinewalk "<绝对目录>" -alpine-n 8`：路线等分 N 点，眼高 1.6 米，前/左/右/后各一张 |
| 自动走一遍（代替真人试走） | `-alpinefly "<绝对目录>" [-alpine-speed 2]`：真的 Lulu 控制器和 `LuluCamera`，程序给移动输入，从起点小跑到崖尖前 3 米；每 20 米 `fly_<米>.png`，在 100、200、300 米停下绕她转一圈（`fly_<米>_yaw<角度>.png`）；`done.txt` 写全程帧时间（平均、最差 1%、最长一帧、超过 25 ms 的帧数）和卡住、掉落、穿地的次数。清晨按路线变成白天，和真人走一样 |
| 调参数不重新出包 | 加 `-alpine-tune "<绝对路径.json>"` |
| 认物体 | 加 `-alpine-tint "块名1,块名2"`：把这几块依次染成洋红、青、黄、红、绿（查哪块有问题用） |
| 石头的验证截图 | `-alpineshots` 跑完九机位后自动多截一张 `<time>_rocks.png`：离开场最近的一组石头的主石，5 米外、1.2 米高，Lulu 站在旁边比大小 |
| 列出所有读到的名字和值 | 加 `-alpine-dump "<绝对路径.txt>"`（上半：导演读了哪些名字、用的值或默认值；下半：JSON 里所有扁平化的名字） |

- 路径必须是绝对路径（相对路径 `ScreenCapture` 会存到 `Lulu_Data` 下）。
- 截图文件：`<目录>/<time>_<机位>.png`、`<time>_walkNN_<方向>.png`；完成后写 `done.txt`（每张的平均帧时间、画了多少棵、总平均帧率），然后退出。截图模式关掉了垂直同步，所以帧时间是真实的。
- 不带这几个参数时 `LuluLab.exe` 照旧进校准实验场景（`AlpineDirector.Redirect` 只在有 `-alpine*` 时切场景）。
- 自己走的模式每 5 秒在 `Player.log` 里写一行帧率。

## 2. 覆盖文件（-alpine-tune）

一个扁平的 JSON：`{"名字": 数值或数组}`，可以写 `//` 注释。名字有两类：

1. **JSON 里的任何一项**：`alpine_scene.json` 拍扁以后的名字，用点连，数组下标也是一段。例：`dawn.params.shade`、`air.AIR.max`、`sky.day.light`、`blade.trans`、`scatter.BL_SCATTER.near_grass`。
   - 颜色：JSON 里 `{srgb, linear}` 两份的，覆盖时写 `<名字>.linear`（线性）或 `<名字>.srgb`；先认 `.linear`，再认 `.srgb`。只有一个数组的（`blade.*`、`air.AIR.warm`、`dawn.params.*_col`）是 sRGB，直接写那个名字……**但** `dawn.params.peak_col` 这类在 `dawn.colours.<名字>.linear` 里也有一份，导演读的是 `dawn.colours`，覆盖要写 `dawn.colours.peak_col.linear`。拿不准就先 `-alpine-dump` 看导演读的是哪个名字。
2. **Unity 专用**：`unity.*`，下表。

例：

```json
{
  "unity.kuwahara_radius": 4,
  "unity.flora.density": 0.7,
  "dawn.params.shade": 0.3,
  "sky.day.zenith.linear": [0.12, 0.30, 0.75],
  "unity.post.exposure": 0.1
}
```

### 2.1 Unity 专用参数

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `unity.dawn` | 0 | 截图模式启动时的清晨程度（`-alpine-time` 优先） |
| `unity.route_dawn_on` / `unity.route_dawn` | 1 / [30, 170] | 走路模式（`-alpine`、`-alpinefly`）里清晨由路线进度决定：走到过的最远进度 s ≤ 30 米是清晨，到 170 米平滑变成白天，往回走不倒回；`T` 切手动（白天 ↔ 清晨），再按一次回自动。截图模式不受影响 |
| `unity.route_dawn_speed` | 0.08 | 按路线变化时每秒最多变多少 |
| `unity.fall_net` | 30 | Lulu 掉到比路线最低点还低这么多米时，放回最后一次站在地面碰撞体上的位置 |
| `unity.rocks.on` / `.groups` / `.per_group` / `.seed` | 0（光滑的白包不好看，先关）/ 5 / [2, 4] / `scatter.BOULDERS.seed` | 草甸上的石头（`plants.fbx` 的 boulder / stones，运行时摆，不带碰撞）：开关、几组、每组几块、随机种子 |
| `unity.rocks.f` / `.band` / `.size` | `scatter.BOULDERS` 的 f [0, 0.48] / band [-25, 45] / size [1.2, 4.5] | 沿路线的范围（路线长度的份额）、离路线的侧向距离（米）、主石的大小（米） |
| `unity.rocks.clear` / `.spread` / `.bury` | 4 / 4 / 0.35 | 避开路线中线多少米、一组散开多大、埋进土里的高度份额。石头材质在 `boulder.mat`（`Lulu/AlpineRock`：不受光的暖灰，朝下偏 `BL_BOULDER.shade_tint` 冷色） |
| `unity.petal.dawn_sat` / `.dawn_k` | 0.8 / 0.9 | 清晨时花瓣的饱和度 × / 亮度 × |
| `unity.cam.on` | 1 | 走路模式（`-alpine`、`-alpinefly`）的跟随镜头照 Blender 批准的 start / follow 机位：叠在 `LuluCamera` 上当覆盖姿态（`SetOverride`，`LuluCamera` 本身没改），鼠标照样转（偏航和俯仰） |
| `unity.cam.distance` / `.height` / `.side` / `.pitch` / `.fov` | 7 / 1.2 / -0.5 / 3 / JSON start 的竖直视场角 49.4 | 在 Lulu 身后多远、离镜头脚下的地面多高、往右偏多少（负 = 左）、仰角（正 = 往上看）、竖直视场角 |
| `unity.cam.edge_from` / `.edge_distance` / `.edge_height` / `.edge_side` / `.edge_pitch` | 40 / 8 / 4 / -0.4 / -10（JSON `BL_CAMS.edge`） | 路线最后多少米里逐渐抬到 edge 机位：高约 4 米、俯 10°，越过崖尖看到云海 |
| `unity.cam.aim` / `.clear` / `.smooth` | 1.4 / 0.15 / 6 | 视线检查的目标点（她脚下往上多少米：1.4 = 头顶上方 0.3 米）、这条视线离坡面至少多高（被草坡挡住时把镜头抬起来）、镜头位置跟随的平滑（每秒） |
| `unity.cam.slope_follow` | 1 | 下坡时镜头比她高：按她比平地情形低下去的角度往下看，让她留在批准机位里的位置（0 = 不跟） |
| `unity.flora.slice` | 600 | 一个格子分几片填：每片多少个候选点（每帧不超过 `build_ms`） |
| `unity.sea.amount` / `.steep` / `.scale` / `.keep` | 1 / [0.9, 0.985] / 140 / 0.1 | 云海（`sea_*`）在坡上的程序云：多少、法线 y 从多少（全盖）到多少（不盖）、云垄的尺度（米）、保留多少原贴图的明暗 |
| `unity.sea.lit` / `.trough` | `cloud_sea.BL_CLOUD.sea_col` / sRGB (0.76,0.80,0.93) | 程序云的亮面 / 谷底颜色 |
| `unity.dawn_speed` | 0.5 | `T` 切换时每秒变多少 |
| `unity.camera.near` / `.far` | 0.1 / 40000 | 相机裁剪面（塔在 13.5 km 外） |
| `unity.shadow_distance` | 250 | URP 阴影距离（草接山壁和 Lulu 的影子） |
| `unity.kuwahara` | 1 | 全屏厚涂滤镜的强度（`_LuluPainterly`，0 关） |
| `unity.kuwahara_radius` | 2（主管第 1 轮） | 笔触半径，1080 高时的像素（Blender 是 1316 宽上 6 像素，换到 1080 高约 8.8；但这个滤镜每个方块只采 4×4，6 就把花和岩层打成方格子，所以先 3） |
| `unity.post.tonemap` | 0 | 0 不做色调映射（Blender Standard），1 Neutral，2 ACES |
| `unity.post.exposure` | 0 | 额外曝光（档），白天清晨都加 |
| `unity.post.day_exposure` / `.dawn_exposure` | 0 / 0.4 | 白天 / 清晨的曝光（默认读 `sun.day.exposure`、`sun.dawn.exposure`），按 `_AlpineDawn` 插值：清晨的 +0.4 档没烘进贴图，在这里加 |
| `unity.post.bloom` / `.bloom_threshold` | 0 / 1 | 泛光 |
| `unity.post.vignette` | 0 | 暗角 |
| `unity.post.saturation` / `.contrast` | 0 / 0 | URP Color Adjustments（-100..100） |
| `unity.sun.k` | 1 | 照植物的太阳强度 × |
| `unity.sun.direction` | JSON | 覆盖太阳方向（朝太阳的单位向量） |
| `unity.light.intensity` / `.dawn_intensity` | 1.1 / 0.35 | Unity 平行光强度（只影响 Lulu 这些用老着色器的东西） |
| `unity.light.shadow` / `.dawn_shadow` | 1 / 0.35 | 平行光的阴影强度（也决定草上的影子深浅；清晨的太阳 40° 宽，影子很软） |
| `unity.sky.k` | 1 | 天空亮度 × |
| `unity.sky.plate` / `.plate_k` | 1 / 1 | 天空板（积云，`sky_plate.png`，按 `sky.plate` 的公式投影）白天盖在渐变上的量 / 亮度 × |
| `unity.sky.plate_dawn` | 1 | 清晨时天空板（先过 `sky.dawn_camera_grade`）盖在清晨渐变上的量 |
| `unity.air_k` | 1 | 白天 AIR 的量 × |
| `unity.haze_k` | 0.6（主管第 2 轮） | 白天谷里黄绿 HAZE 的量 × |
| `unity.dawn.air_k` | 1 | 清晨 AIR 的量 × |
| `unity.dawn.grade_air` | 1 | 清晨空气颜色是否也过 grade（FORMAT §7 说要） |
| `unity.dawn.surface_k` | 1 | 清晨 surface 四项（峰尖暖光、shade、mist、fog）总开关 × |
| `unity.dawn.grade_k` | 1 | 清晨 grade（去饱和、偏蓝、压暗）总开关 × |
| `unity.floor_k` | 0.85（主管第 2 轮） | 地面（floor）贴图亮度 × |
| `unity.grass_k` / `unity.petal_k` | 0.9 / 1 | 草 / 花瓣的亮度 × |
| `unity.blade.front` | [0.18, 0.3, 0.5, 0] | 顺光时草也读得出明暗斑和亮尖：x 浅斑提亮、y 深斑压暗（乘在漫反射色上，按同一个 patch 噪声）、z 草尖亮色在漫反射一侧的份额 |
| `unity.plant.near_detail` | [0.6, 3, 0.12, 0.12] | 离相机近时草叶和花瓣上的轻微明暗：x 强度、y 多远以外没有（米）、z 中脉宽（半宽的份额）、w 中脉提亮 |
| `unity.cloud_shadow.scale` / `.cover` / `.soft` / `.amount` | 90 / 0.35 / 0.12 / 0.2 | 飘过草地的云影（草、花、地面的程序草层共用）：尺度（米）、覆盖比例、边的软硬、压暗多少（0 = 关） |
| `unity.cloud_shadow.tint` / `.wind` / `.dawn_k` | sRGB (0.93,0.97,1.06) / [1.5, 0.8] / 0.3 | 云影的冷色（乘在压暗后的颜色上）、漂移速度（米/秒，x 和 z）、清晨时强度 × |
| `unity.tower.day` / `.dawn` / `.bright` | sRGB (1,0.97,0.92) / (0.86,0.90,1.0) / 1 | 塔的颜色：白天略暖的白，清晨比天亮一档的浅蓝白；亮度 × |
| `unity.tower.min_px` / `.air_k` / `.dawn_layers` / `.shade` | 2.5 / 0.5 / 0.5 / 0.85 | 塔在屏幕上最窄几像素（远了在顶点里按屏幕加粗）、受多少空气、受多少清晨的雾层、背光面 × |
| `unity.light.dawn_colour` | sRGB (0.55,0.60,0.95) | 清晨 Unity 平行光的颜色（只影响 Lulu 这些老着色器的东西：压到蓝紫，让她融进蓝调） |
| `unity.plant.sun_k` / `.sky_k` / `.back_k` | 1/π (0.318) / 1 / 0.3 | 植物受的太阳 / 天光 / 朝太阳那段地平线的亮带（`sky.*.back_col × back × light` 再 × 这个）。太阳是 1/π：Cycles 里强度 S 的太阳把白色漫反射面照成 S/π（用 1 时草是一片发白的黄绿） |
| `unity.plant.shadow` | 1 | 植物收影子的程度（0 = 不收） |
| `unity.plant.back_elev` | 0.2 | 那段亮带的高度（sin） |
| `unity.wind` | [0.05, 1.3, 0.5, 0.5] | 风：幅度（1 米高处，米）、速度、空间尺度、阵风；幅度 0 = 不动 |
| `unity.lulu.shade` / `.dawn_shade` | sRGB (0.56,0.62,0.80) / (0.20,0.23,0.50) | Lulu 的老着色器用的影子颜色（白天 / 清晨） |
| `unity.walk.eye` / `.pitch` / `.fov` | 1.6 / 0 / 49.4 | 环视截图的眼高、俯仰、竖直视场角 |

### 2.2 草和花（unity.flora.*）

默认值来自 JSON `scatter.BL_SCATTER`，被 `scatter.BL_SCATTER_SHOT.start` 覆盖（草甸开场那一套），再被 `unity.flora.<同名>` 覆盖。

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `unity.flora.density` | 1 | 总密度 ×（草和花一起） |
| `unity.flora.grass_density` / `.flower_density` | 1 / 1.1（主管第 1 轮） | 分别 × |
| `unity.flora.far_thin_from` / `.far_thin` | 140 / 0.4 | 从这个距离起（40 米内渐变）草和花的密度 × far_thin，单棵放大 1/√far_thin：远处更少、更大，覆盖不变 |
| `unity.flora.near_grass` / `.near_flower` | 60 / 12 | 近盘里每平方米的草丛 / 花的候选数 |
| `unity.flora.near` | [1.4, 14] | 近盘半径（第二个数 = 近盘外沿，往外按 1/r² 稀下去） |
| `unity.flora.far` / `.max_dist` | [14, 160] / 260 | far 只用来换算远处密度；max_dist 是最远画到哪（Blender 是 160，那里草停得出一条线） |
| `unity.flora.far_grass_density_k` / `.far_flower_density_k` | 按 Blender 远扇算（start：约 1.05 / 1.75） | 近盘外沿处远处密度 / 近盘密度 |
| `unity.flora.flower_base` / `.mask_gain` / `.flower_prob_k` | 0.12 / 3.2 / 1.5 | 撒花概率 = clip((base + R·gain)·prob_k) |
| `unity.flora.flower_scale` / `.flower_pow` / `.head_k` | [0.45,1.2]（主管第 1 轮，不再读 JSON）/ 1.8 / 1.45 | 花的大小：lerp(scale, u^pow)，花头横向再 × head_k |
| `unity.flora.grass_scale` | [0.55, 1] | 草丛大小 |
| `unity.flora.grass_tall` | [6, 0.8, 1.45] | 高矮成片：B 遮罩从第二个数到第三个数 |
| `unity.flora.grass_patch` | [9, 0.85] | 疏密成片：保留概率 = 第二个数 + (1-它)·G |
| `unity.flora.grow` | 220 | 远处放大：× (1 + r/grow) |
| `unity.flora.flower_far_k` | 1 | 近盘外的花再 × 这个大小 |
| `unity.flora.yaw_jitter` | 50 | 花朝太阳的偏角抖动（度） |
| `unity.flora.sun_yaw` / `.sun_yaw_offset` | 太阳方位 / 0 | 花的 +z 转向的方位（度） |
| `unity.flora.weight_<花名>` | BL_FLOWERS | 每种花的配比（coral、rose、crimson、coralrose、white、yellow） |
| `unity.flora.lulu_clear` / `.grass_short` | 2.2 / 0.7 | Lulu 脚边多大范围没有花、草矮成多少（着色器里做，跟着她走） |
| `unity.flora.fade` | [190, 260] | 最远处抖动淡出的起止距离（米） |
| `unity.flora.near_fade` | [0.35, 0.9] | 贴着镜头的植物：按**整株**（实例原点到相机的距离）在顶点里朝根部缩小，比 x 近缩到 0，比 y 远原大；不做像素抖动（截图和走路都生效；0,0 = 关） |
| `unity.flora.fade` 的第三个数 | 0 | 0 = 最远处按整株缩矮到 0；1 = 改回抖动淡出 |
| `unity.flora.cell` | 8 | 格子边长（米） |
| `unity.flora.max_instances` | 600000 | 实例上限（超了就不再填远处的格子） |
| `unity.flora.build_ms` | 4 | 走路时每帧填格子的时间预算（截图模式不限） |
| `unity.flora.height_fallback_from` | 30 | 射线打不到 floor_collider 时，多远以外改用高度图（更近的直接不放） |
| `unity.flora.grass` / `.flowers` | 1 / 1 | 0 = 不画草 / 不画花 |
| `unity.flora.receive_shadows` | 1 | 植物收不收影子 |
| `unity.flora.sink` | 0.01 | 往地里插多少米 |
| `unity.flora.petals_only_from` | 30 | 比这远（米）的格子里的花只画花瓣，不画茎和花萼（省三角形；0 = 都画） |
| `unity.flora.mask_bounds` | JSON | 遮罩范围 [x_min, x_max, z_min, z_max] |

**注意：格子是启动时按这些数填好的，`-alpine-tune` 只在启动时读，改了重新跑 exe 即可，不用重新出包。**

### 2.2a 草甸的边、边外的过渡带、花的调色板（2026-12-01）

三个开关都关（`edge_soft_on`、`edge_on`、`palette_on` 为 0，再加 `unity.petal.val_jitter`/`sat_jitter` 0 和旧的 `unity.floor.grass_*`）就是改之前的样子：`Tools/alpine/ch1_flora_legacy.json`。

- **软边**：遮罩的 A 在启动时变成「到草甸边的有符号距离」（米，里正外负），再加一层低频噪声（`edge_noise` 米，尺度 `edge_noise_scale`）和每点的随机抖动（`edge_dither` 米）。边里 `edge_soft` 米内植株从 `edge_thin` 的数量、`edge_shrink` 的高度长到满。
- **过渡带**（边外，三层，宽 `edge_w`，宽度随噪声变 ±`edge_width_noise`，整体再乘一张成团的噪声 `edge_clump`/`edge_clump_scale`）：① 草甸的延伸，草为主（`edge_l1` = [草在外侧的保留, 花在内侧的保留]）；② 高而深的草丛（`edge_l2`；深色草的比例 `edge_dark.x`、尺度 `edge_scale.x`、高度 `edge_tall.x`，颜色 = 草叶颜色 × `edge_grass_tint`，亮尖 × `edge_grass_tip`）；③ 稀疏草丛和石头（`edge_l3`，`edge_dark.y` 等）。比 `edge_slope_soft` 度陡开始变稀，`edge_slope_max` 度以上不长。地面碰撞体没有地的地方用高度图（双线性）取高：`edge_height_map`。石头：`edge_rock_density`（每平方米，近处）、`edge_rock_l2`、`edge_rock_big`、`edge_rock_size`、`edge_rock_bury`、`edge_rock_shadows`。
- **第二轮加的**（遮罩的边大多在岩石脚下甚至岩石里，只靠遮罩边，过渡带会被岩石盖住）：`edge_inset`（12 米，谷两侧的草甸在遮罩边以内这么多米就结束，过渡带的前两层落在岩石前面；只在路线可走半宽附近生效，往里 `edge_inset_fade` 15 米淡掉）；`edge_slope_band`（1）、`edge_slope_from`（16°）、`edge_slope_jitter`（±5°）：地面从 16° 陡到 `edge_slope_max` 的地方也按坡度分成三层；`meadow_height_map`（1）：草甸里碰撞体没有地的地方（谷两侧的坡，原来近处是光秃的平绿）也用高度图取高。
- **调色板**：粉、白、黄、淡紫。白和黄除了自己的花，还把粉色的几种花形换色（占这个调色板的 `recolor_share`）；淡紫全是换色的。每个调色板乘一张自己的低频噪声场（`patch_scale` 米、`patch_contrast`：0 = 均匀混、`patch_warp` 弯曲、`patch_stretch` 拉成带）。配比沿路线变：`zone_a.<pink|white|yellow|lilac>`（s < `zone_s.x`）到 `zone_b.*`（s > `zone_s.y`）。淡紫的颜色 `unity.petal.lilac.<键>`（键同下面 2.3）。每朵花的明度、饱和度抖动 `unity.petal.val_jitter` / `sat_jitter`。

### 2.2b 地面上「画出来的远草」（unity.floor.grass_*）

草实例铺不到的地方（远处、可走范围外的坡、山壁脚下的绿缓坡），地面着色器自己画草：颜色用草叶同一套「漫反射 + 透射」光照（一片朝着视线、略朝上的叶子，用 `blade.*` 的颜色和同一个 patch 噪声），逆光更亮更黄、顺光更深；再叠一层沿视线方向拉长的条纹当草叶笔触，条纹随距离变淡。烘焙图里的影子保留：烘焙色的亮度除以这张图的平均亮度当影子系数。用在 `floor`（`_GrassLayer` 1）和烘焙岩壁里朝上又是绿色的地方（`_GrassLayer` 2）。

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `unity.floor.grass_amount` | 0.85 | 画上去的草盖住烘焙色多少（0 = 关） |
| `unity.floor.grass_from` | [5, 22]（2026-12-01，原 [12, 45]） | 从多远开始出现（近处有真草，地面保持烘的草脚色）。调小 = 岩脚的绿坡近处也有画上去的草色变化 |
| `unity.floor.grass_mix` | 0.45（主管第 2 轮） | 透射份额 |
| `unity.floor.grass_ground` | 0.5（主管第 2 轮） | 混进去多少「草脚的地面色」（`blade.ground/ground2`） |
| `unity.floor.grass_stroke` / `_stroke_across` / `_stroke_along` / `_stroke_fade` | 0.6 / 2.5 / 0.12 / [150, 450] | 笔触条纹：强度、横向频率（每米）、沿视线频率（每米）、淡出距离 |
| `unity.floor.grass_patch_scale` / `_patch_drop` | `blade.patch_scale` 0.25 / 0.3 | 明暗斑噪声的尺度（每米，和草实例同一个）/ 深斑压暗 |
| `unity.floor.grass_shadow_ref` / `_shadow` | 1.1 / 0.85 | 影子系数 = 烘焙亮度 /（这张图平均亮度 × ref）；影子用多少 |
| `unity.floor.grass_up` | [0.6, 0.72]（2026-12-01，原取 `wall.params.grass_nz` [0.7, 0.77]） | 法线 y 从多少到多少才算朝上的草坡。调小 = 更陡的岩脚坡也画草 |
| `unity.floor.grass_green_only` | 0.5 | floor 上只在烘焙色发绿的地方画的程度（岩壁上总是只画绿的地方） |

### 2.3 草叶、茎、花萼、花瓣的材质

- 草叶：`blade.<键>`（JSON，sRGB）或 `unity.blade.<键>` 覆盖：`base trans trans2 mix shadow_pass shadow_tint foot foot_amt foot_len base_foot patch_scale patch_amt patch_col patch_lo patch_hi tip_col tip_amt tip_from ground ground2 ground_amt ground_len ground_emit tip_fade tip_fade_from`，另有 `unity.blade.bright`（亮度 ×）。
- 茎：`unity.stem.<base trans mix shadow_pass shadow_tint dark top_dark top_len band band_scale bright>`。
- 花萼：`unity.calyx.<base trans mix bright>`。
- 花瓣（JSON 里没有，默认是 FORMAT §5 的数）：`unity.petal.<调色板>.<键>`（调色板 `pink`、`white`、`yellow`），对所有调色板一起的写 `unity.petal.<键>`。颜色键：`trans_coral trans_rose trans_crimson base_coral base_rose base_crimson tip root rim rim_crimson thick_col shadow_tint`（sRGB）；数值键：`tip_amt tip_from rim_amt rim_w root_amt root_len mix crimson_pale rim_glow var_jitter var_offset under rim_boost shadow_pass bright`。
  - 叠层的台阶（导出包里没有 `under`，FORMAT §5）：每朵花头的中心（花瓣子网格包围盒的中心）到这一点的水平方向，和太阳水平方向比，越在背着太阳的一侧，光就要多穿过几片花瓣。`under_a`（0.15）以后多一层、`under_b`（0.6）以后再多一层，台阶的软硬 `under_soft`（0.08），每多一层透射色 × `under_pass`（默认 0.55）× `shadow_tint`；`under`（0..1，默认 0.45）是总量，0 = 不分层。`mix`（透射份额）默认 0.62。这三个是主管第 1 轮的值。
  - 主管第 4 轮改的默认：粉花 `trans_coral` (0.97,0.40,0.46)、`trans_rose` (0.94,0.22,0.38)、`base_coral` (0.90,0.40,0.46)，所有花瓣 `bright` 1.12。
  - `var_offset`：整体往绛红（+）或珊瑚（-）偏。

## 3. 怎么搭的（给要改代码的人）

| 文件 | 做什么 |
| --- | --- |
| `Assets/Lulu/Editor/SceneBuilder.Alpine.cs` | `BuildAlpine`：拷文件（只拷变了的）→ 导入 → 建材质 → 建场景；`AlpineImport` 是导入规则 |
| `Assets/Lulu/Editor/BuildTools.cs` | `BuildAlpine` 出包 |
| `Assets/Lulu/Scripts/Prototype/AlpineDirector.cs` | 读 JSON 和覆盖文件，每帧设全局着色器量、太阳、天空、后处理；截图和环视；`-alpine*` 时切场景 |
| `Assets/Lulu/Scripts/Prototype/AlpineParams.cs` | JSON 读取和拍扁 |
| `Assets/Lulu/Scripts/Chapters/AlpineFlora.cs`、`AlpineFloraSet.cs` | 草和花：格子、遮罩、射线、`Graphics.RenderMeshInstanced` |
| `Assets/Lulu/Shaders/Alpine.hlsl` | 共用：空气、HAZE、清晨 grade / peak / shade / mist / fog（FORMAT §4、§7 的公式） |
| `Assets/Lulu/Shaders/AlpineStatic.shader` | 静态块：不受光，贴图即颜色；`_Kind` 0 画的块、1 烘焙的岩壁和地面、2 塔 |
| `Assets/Lulu/Shaders/AlpineSky.shader` | 天空：三色渐变 + 太阳一侧的辉光 + 天空板（积云） |
| `Assets/Lulu/Shaders/AlpinePlant.hlsl`、`AlpineBlade.shader`、`AlpinePetal.shader` | 草叶 / 茎 / 花萼和花瓣：手算的「漫反射 + 透射」，收太阳影子，不投影 |
| `Assets/Lulu/Scripts/Core/TimeOfDay.cs` | `external` 开关（默认关，别的场景不受影响）：开着时它什么都不做；`ApplyNow()`：草甸交还时立刻重画；`Start` 不再因为 `external` 提前返回（星星照样建好，交还后要用） |
| `Assets/Lulu/Scripts/Player/LuluCamera.cs` | 只加了 `basePoseOverride`（空时行为不变）：第一章的跟随镜头挂在这里，剧本的 override / focus 叠在上面 |
| `Assets/Lulu/Editor/SceneBuilder.Chapter1.cs`、`Scripts/Chapters/Chapter1Wasteland.cs`、`AlpineRoute.cs`、`AlpineBloom.cs`、`CloudVeil.cs`、`FluffBall.cs`；`Shaders/AlpineBloomStamp.shader`、`AlpineFluff.shader`、`AlpineFluffHalo.shader` | 第一章（见「接入第一章」） |

- **导入按名字驱动**：`alpine_static.fbx` 里有什么物体就建什么，每个物体一份材质 `static_<物体名>.mat`，贴图按物体名找 `tex/<物体名>_day|_dawn|_dawnpaint|_dawncov`（同名先 .png 后 .jpg）。归类：`floor`、`tower` 按名字；JSON `pieces[].rock` 为真、或名字是某个 rock 块加 `_` 后缀（`wall_L_near`）、或有 `_dawn` 贴图的，算烘焙岩壁；其余算画的块。没有 `_dawn` 的岩壁，清晨用 `_day` 过 grade。物体拆分、改名、贴图覆盖以后，只要重跑 `BuildAlpine`。
- `alpine_near_displaced.fbx` 默认不接；`BuildAlpine` 加 `-alpineDisplaced` 才拷进来并替换同名块（同名材质）。
- 导入的东西在 `Assets/Art/Alpine/`（模型、`tex/`、`sky_plate.png`），遮罩、高度图和 JSON 在 `Assets/Lulu/Resources/Alpine/`，材质在 `Assets/Lulu/Resources/Materials/Alpine/`（都开了实例化）。
- 地面碰撞体在第 8 层；草的射线只打这一层。
- 白天 / 清晨是两套结果按 `_AlpineDawn` 交叉淡化，不是参数插值（除了太阳、天空、植物受的光，它们是插值）。

## 接入第一章 · 参数

都能在 `alpine_scene.json` 或 `-alpine-tune` 的覆盖文件里改（扁平的名字）。位置类（s、side）在 `BuildWasteland` 时读，改了要重建 `10_Wasteland`；其余在第一章开始时读。

**放在哪（`unity.ch1.*`，表在 `Chapter1Wasteland.cs` 的 `Ch1Params`；s = 沿路线的米数，side = 路线右边的米数，左为负）**

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `startS` | 12 | 出生点（实际用 JSON `shots.start` 的 Lulu 位置和朝向，它正好在 s 12） |
| `grassBack` / `openingBack` / `openingSide` | 15 / 16 / 0.3 | 开场镜头先看的那丛草、镜头起点（出生点后面多少米、偏右多少） |
| `humS` / `humSide` | 45 / 1.5 | 地下嗡鸣的裂缝（周围不长花、草矮） |
| `humClearR` / `humClearGrass` | 3 / 0.35 | 裂缝周围那片的半径、草的高度比例 |
| `orangeS` / `orangeSide` | 46 / 6.5 | 橘色萤火虫出现的点 |
| `gullyS` / `gullySide` / `gullyLength` / `gullyWidth` / `gullyHeight` | 30 / −28 / 30 / 20 / 30 | 可选浅沟（区域盒子）。建场景时检查：遮罩 A ≥ 0.6、最陡 ≤ 24°、整个盒子在可走宽度里；不合格就在左侧 s 12–90 找最近的合格处，种荚和裂石跟着平移。**这次实际放在 s 21、side −30**（原处最陡 26°） |
| `gullyFlowerKeep` | 0.3 | 沟里花留下的比例 |
| `shrubS` / `shrubSide`，`stoneS` / `stoneSide` | 30 / −30，20 / −22 | 种荚、裂石（随沟平移） |
| `crestS` | 300 | 坡顶区域（整个宽度），进去出 `LULU` |

**事件的数（`unity.ch1.*`）**

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `openingShot` / `openingAfter` | 17 / 4 | 开场长镜头的秒数；交出控制前再自动走几秒 |
| `openingWalkTo` / `openingStep` | 40 / 4 | 开场自动走到 s 多少；每段几米（S 弯分段走） |
| `windRise` | 3 | 起风：高山的风从 0 升到默认的秒数（之前草花完全不动） |
| `sandWind` | 0 | 旧的沙风（场景里已经没有，留开关） |
| `fluffLost` / `fluffMargin` / `fluffRollAway` / `fluffFade` | 14 / 4 / 60 / 2 | 绒球：离多远算跟丢；离可走边缘至少几米；调完沿路线再滚多远；淡出秒数 |
| `guideSideK` | 0.5 | 引路：橘色在路线前方约 4 m（`Tuning.orangeGuideAhead`），侧向取 Lulu 当前侧向的这个比例 |
| `crestBack` / `crestUp` / `crestIn` / `crestHold` / `crestOut` | 9 / 3.5 / 2.5 / 4 / 3 | 坡顶镜头往后、往上多少米，进、停、出的秒数（`LuluCamera.extraDistance/extraHeight`，跟随镜头会加上它） |
| `endBefore` | 4 | 走到 s ≥ 路线长 − 4 就是结尾区 |
| `edgeSearch` | 30 | 从路线终点往前最多找多远的落差（地面比上一步低 1.5 m 以上或没有地面就是边） |
| `parasolBefore` / `parasolClearR` | 2 / 3 | 崖尖的大花立在真正的落差前 2 m、路线中线上；周围 3 m 不长别的花（建场景时读） |
| `parasolStem` / `parasolHead` / `parasolFaceTilt` | 1.7 / 1.05 / 15 | 大花的茎长、花头宽（m，建好后按实测花瓣包围盒再校一次：实测花头 0.84 × 0.86 × 1.05 m，中心在茎脚上方 1.80 m，整朵高 2.24 m）、花头从朝天往后右方倾的角度；茎脚以下埋土的那段切掉；建 Prefab 时烘进网格 |
| `parasolStand` / `parasolBeat` / `parasolLook` | 0.55 / 0.8 / 0.9 | 他停在离花多远；停一拍、抬头看它的秒数 |
| `grabTime` | 0.6 | 花从地上移到他手里的秒数 |
| `gripX` / `gripY` / `gripZ` / `gripAlongStem` / `holdTilt` | 0 / 0.85 / 0.2 / 0.55 / 18 | 握持挂点 `ParasolGrip`（Lulu 根节点下的偏移，m）；握在茎上离茎脚多高；茎前倾几度 |
| `descentSpeed` / `descentForward` / `descentEase` | 2.2 / 1 / 1.2 | 下降：竖直 m/s、向前漂 m/s、离开崖沿后几秒稳下来 |
| `swayPeriod` / `swayAmp` / `swayLean` | 3 / 0.4 / 8 | 左右摆的周期 s、幅度 m、花头和身体的倾斜度数 |
| `descentCamBack` / `descentCamUp` / `descentCamFollow` | 4.5 / 6 / 1.6 | 迈出崖沿时镜头在他斜后方（开阔的一侧）多远、高多少（要越过土丘顶），跟得多快 |
| `descentCamOut` / `descentCamOutUp` | 8 / 2 | 离开崖沿后镜头移到他身侧开阔的一侧多远、高多少，朝前下方看（他在画面上三分之一，下面是云海） |
| `descentCamSwingFrom` / `descentCamSwing` / `descentCamRound` | 1 / 2.5 / 8 | 离开崖沿后多久、用几秒移到身侧；再用几秒慢慢绕到他侧前上方（哪一侧开阔，演出开始时向两侧往下打射线比出来） |
| `focusDist` / `focusUp` / `focusAim` / `focusFov` | 2.4 / 0.55 / 0.6 / 42 | 第一章的调音特写（`CalibrationManager.FocusPoseOverride`）：镜头离「手心—声源」连线多远、多高，看向连线上哪一点，视角；他在画面三分之一处，声源也在画面里 |
| `descentLookAhead` / `descentLookUp` | 5 / 1.2 | 镜头看他前方多远、高出他多少（他在画面中下） |
| `fallMax` | 40 | 下降最长秒数（兜底） |
| `cloudTop` / `veilAbove` / `veilIn` / `veilHold` / `veilOut` | −85 / 6 / 1.5 / 0.6 / 1.5 | 云海顶的高度；低于它 + 6 m 开始盖屏；盖满用几秒；（临时交接）盖满后停几秒、散开几秒 |
| `veil_flow` | 0.35 | 云幕里明暗往上流的速度 |
| `handoverTime` | 0.22 | （临时交接）旧 TimeOfDay 的钟点，和第二章跳入时一样 |

**地面裙边（`unity.ch1.floorSkirt*`，2026-12-01 夜，`Chapter1Wasteland.BuildFloorSkirt`）**

`floor_collider` 只铺到可走走廊附近，草和过渡带在它外面用高度图（`AlpineFlora.GroundHeight`）取高，所以看得见草却踩不上去，空气墙（`WallReach`）也只能停在碰撞体边上。第一章开场、建空气墙之前，在路线两侧碰撞体以外按**同一张高度图**补一张只有碰撞体的网格（第 8 层，不渲染）；角点落在原碰撞体上的取原碰撞体的高度，接缝处往原碰撞体上多搭 `floorSkirtSeam` 格，两层在那里重合、没有台阶。比路线（同一个 s）低 `wallDropTol` 以上的格子（悬崖一侧）、比 `floorSkirtMaxSlope` 陡的三角形（岩壁）、高度图外面，不铺；四面都有地的单个空格补上。草花之后按射线落在它上面，高度和以前一样（就是那张高度图）。日志搜 `the floor's skirt`；`-ch1-walltest` 的 `walltest.txt` 第 4 行是它的统计。

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `floorSkirt` | 1 | 1 铺，0 不铺（和加它之前完全一样） |
| `floorSkirtGrid` | 2 | 格距（米）。小 = 更贴高度图，三角形和耗时 ×(2/格距)² |
| `floorSkirtFrom` / `floorSkirtPad` | 25 / 4 | 从路线可走半宽往里 25 米开始（再往里是原碰撞体的地盘，里面的洞不补），铺到半宽 + `wallOut` + 4 米（要大于 `wallFloorSafe`，墙往外多看的那一段） |
| `floorSkirtMaxSlope` | 40 | 比这陡（度）的三角形不铺；不要大于 `unity.flora.edge_slope_max`（40），否则那里会长出原来被坡度挡掉的草 |
| `floorSkirtSeam` | 1 | 接缝处往原碰撞体上多搭几格（0–4） |
| `floorSkirtEndBack` | 20 | 路线最后这么多米（崖尖的墙往回算）不铺：崖尖和它的悬崖保留原来的地和墙 |

**花路（`unity.bloom.*`，`AlpineBloom`）**

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `radius_start` / `radius_end` / `grow_over` / `soft_edge` | 3 / 6 / 200 / 1.5 | 脚下开花的半径从 3 m 长到 6 m，走满 200 m 到顶，只增不减；外面再有 1.5 m 软边，越往外开的花越少（贴图 G 通道） |
| `open_time` / `overshoot` / `rim_delay` | 1.2 / 0.12 / 1.5 | 一朵花开放的秒数、开过头再回来的幅度；开花从他走过的线往外推到边缘用几秒（涟漪） |
| `sea_s` | 150, 200 | 花海：从路线 s 150 到 200 自己渐渐全开（按这两点的世界 z） |
| `closed` / `bud_lift` | 0.35, 0.6, 0.9 / 0.6 | 花苞：花瓣横向收到几成、竖向几成、颜色几成；花瓣按自己张开的幅度往上折成竖着的尖苞（`bud_lift`）；颜色往深玫红偏一档 |
| `road` | 1.15, 0.15, 0.15 | 花路上开着的花：大几成、亮几成、饱和高几成 |
| `calyx_closed` | 0.55 | 花苞时花萼的大小 |
| `grass_on_road` | 0.15, 0.1 | 花路上的草高出、亮出几成 |
| `metres_per_pixel` | 0.25 | 记录贴图的精度（x −140..140，z −30..410） |

**导演（`unity.chapter.*`）**：`wake_box`（−220, 220, −120, 372：尾声和 `-explore` 时镜头 / Lulu 在这个 x、z 范围里才接管）、`epilogue_top`（260）、`epilogue_dawn`（1）。

**做法要点**
- 草甸只在第一章（和它前面的标题）期间接管画面；`TimeOfDay.external` 只在这时为真。跳进云里以后 `Release(true)`：全局量还原、`external = false` 并立刻 `ApplyNow`、草甸隐藏（图书馆在 z 354–476、y 8，和崖尖重叠）。第三章卸载场景时 `OnDestroy` 也会还原（已经还过就不再做）。第五章为尾声重新载入时，导演先睡着、草甸隐藏；尾声的镜头进入 `wake_box` 时醒来接管，离开时再还原并隐藏。
- 花路：一张浮点贴图记「这里的花几点开始开」，Lulu 走过的地方盖上当前时间（取最早）；花和花萼的着色器在根部采样它算开放程度。贴图是静态的，场景卸载再载入还在（尾声里花路还在）；新游戏（`SetupStart`）清空。`91_AlpineLab` 里不开（全开），旧截图不变。
- 落脚处的「清空」：实验场景照旧把 Lulu 脚下的花去掉；第一章只把草压矮，花留着（花路）。
- 跟随镜头：第一章里挂在 `LuluCamera.basePoseOverride`，所以剧本的 `SetOverride`、`SetFocus`（调音特写）、`extraDistance/extraHeight` 都照常叠在上面。实验场景仍用 `SetOverride`。
- 干草绒球 `prop_fluffball`：`Assets/Lulu/Prefabs/prop/prop_fluffball.prefab`，结构 root > Bounce（`FluffBall`：跳动、淡出）> Ball（滚动）> Core + Fuzz_0、Fuzz_1；Bounce 下还有 Wisps（被风扯出的几缕草屑粒子，最多 6 个，滚得越快越多）。**2026-11-21 第二轮改过，以这一句为准**：去掉了透明球壳（像玻璃泡）；核心顶点色只提亮 0.12、不去饱和（暖的淡麦色，清晨走同一套 grade）；绒感 = 核心网格沿法线外推 2 cm、4 cm 的两层，只在掠射角（边缘）出现、中间全透明，用噪声打散成毛边（`_Keep` 0.82 / 0.95），暖白，逆光更亮。下面这段是上一版的记录。核心网格取 `Assets/Art/Generated/prop/` 下**最高版本**的 `prop_fluffball_vN.fbx`（现在 v2，0.73×0.73×0.64 m，轴心在球心，原尺寸不缩放；略扁，滚起来自然颠），没有就用旧风滚草的网格顶着。核心材质 `Lulu/AlpineFluff`：顶点色当固有色，`_Desat` 0.25 去饱和、`_Lift` 0.35 往米白 `_OffWhite` 提，`_SelfLit` 0.3 不受光处也是淡的；顶点色里接近白、低饱和的那几颗小球（本该是蒲公英绒团）按 `_Puff` 做软、做亮，边缘更亮；逆光边缘光 `_Rim`、`_Back`；清晨走草甸同一套 grade 和雾（`_DawnKeep` 0）。外面两层软绒边 `Lulu/AlpineFluffHalo`（透明，朝向眼睛处几乎不见、靠近轮廓处最浓、轮廓本身淡出，逆光时发白），大小按网格 85% 顶点所在的「球身」量出来再放大 1.12、1.32 倍。试过的：裁剪的发丝壳层（6 层）近看成了颗粒和纸片，弃用。拍照：`LuluLab.exe -alpineshots "<绝对路径>" -alpine-only fluff -alpine-time day|dawn`（近 2.2 m、默认跟随镜头、远 20 m，太阳在前方，都是逆光）。注意 Unity 内置球网格半径是 1 不是 0.5。**`BuildWasteland` 每次都整个重建这个 Prefab**；`AssetTool.Sync` 看到同名 FBX 会往这个 Prefab 里塞一个 toon 材质的 `Model`，所以 Sync 之后要再跑一次 `BuildWasteland`（它会把 Prefab 重写回来）。
- **临时（TEMPORARY）**：`Chapter1Wasteland.UseTemporaryHandover = true` 时，云盖满屏后（`OnEnteredClouds` 事件之后）在云里加载第二章、把 Lulu 放到它的门口、恢复旧的天和塔，再用约 1.5 s 散开云。这是藏在云里的换位，和 CLAUDE.md §4「不传送」冲突，Roma 知道并暂时接受。同事做的落地接上 `OnEnteredClouds` 后，把它设为 false。

## 接入第一章 · 进度

第一章「草甸」（场景名、类名、枚举名不改：`10_Wasteland`、`Chapter1Wasteland`、`Chapter.Wasteland`）。Roma 2026-11-21 定的接法；参数见「接入第一章 · 参数」。

- **阶段 1（场景和导演脱离实验室）· 完成。** `SceneBuilder.Alpine.cs` 拆成 `AlpineImport` + `BuildAlpineWorld(p, chapter)`（不含 BuildCore）；实验场景 `BuildAlpine` = BuildCore + 它；新文件 `SceneBuilder.Chapter1.cs` 的 `BuildWasteland` = 它（chapterMode）+ 第一章的东西。旧的沙地、沙丘、WorldEdge、SandWind、GreenTrail 不再建（代码留着）。`AlpineDirector.chapterMode`：不设章节、不管出生和流程；接管时记下它要改的每一个全局量，`Release` 原样还回去，并 `TimeOfDay.external = false` + `ApplyNow()`。跟随镜头挂在新加的 `LuluCamera.basePoseOverride`（空时行为不变），不占唯一的 override 槽。检查：编译 0 error 0 warning；`BuildAlpine`、`BuildWasteland` 通过；实验场景 `-alpineshots -alpine-time dawn -alpine-only start,edge` 和 alpine16 逐像素比：start 平均差 0.24/255，edge 2.4/255（只在随风摆动的草花上），实例数相同（`Logs/run_20261121_alpine_lab1/`）。
- **阶段 2（事件搬到路线上）· 完成。** `AlpineRoute`（PointAt / TangentAt / RightAt / HalfWidthAt / At / Project）；`Chapter1Wasteland` 重写：位置表 `Ch1Params`，开场沿路线分段走，嗡鸣 s 45、橘色 s 46，起风 3 s，干草绒球沿路线且留在可走宽度内、调完滚 60 m 淡出，引路沿切线，浅沟自动检查后放在 s 21 / −30，花路 `AlpineBloom`，坡顶 s 300 全宽。`AlpineFlora` 加了「空地」（裂缝周围无花、浅沟花少）。
- **阶段 3（结尾：抱着大花飘下去）· 完成，带一个临时措施。** （先做过「跳出去往下掉」，主管按 Roma 给的同事动作改成了这一版。）结尾区 s ≥ 路线长 − 4；路线终点在崖尖土丘上，往前找真正的落差（s 407.5）。崖尖长着一朵大花 `plant_alpine_parasol`（s 405.5，路线中线，周围 3 m 无花；从片名那一下就能看见，很小）。演出（不可打断、不切镜头、输入锁住、掉崖兜底关掉）：走到花旁 → 停一拍、转向它、手抬起（身体没有看向某点的接口，见下）→ 0.6 s 里花从地上进到他手里（`HandPose.Reach` 再 `Raised`）→ 抱着花走过崖沿 → 缓缓下降（2.2 m/s 下、1 m/s 前、3 s 周期 0.4 m 的摆、花头和身体轻轻倾）；镜头先在身后略高处，0.8 s 后用 4 s 转到他右侧（一直在正后方会钻进崖壁）→ 低于云顶 + 6 m 时 `CloudVeil` 1.5 s 盖满 → `DescentHandoff` → `OnEnteredClouds` → **TEMPORARY** 交接（花隐藏、不销毁）。

  **给同事的三个接入点：**
  a) 动画：`Chapter1Wasteland.PlayAnim` 在 Lulu 的 Animator 有 `Parasol_Grab`（拔花时）、`Parasol_Descend`（离开崖沿时）这两个状态时 CrossFade 过去；没有就用现在的站姿（日志写「no animator state … yet」）。
  b) 握持挂点：`ParasolGrip`，演出开始时建在 Lulu 根节点下，偏移 `gripX/Y/Z`（0, 0.85, 0.2），花是它的子物体（茎上离茎脚 `gripAlongStem` 处在挂点上）。以后改挂到手的骨骼：把 `grip.SetParent(Lulu.transform)` 换成手骨。
  c) 交给下一个场景：`Chapter1Wasteland.DescentHandoff`（`DescentState { Transform lulu; Transform parasol; Vector3 velocity; }`），在 `OnEnteredClouds` 之前设好。花挂在 Lulu 下面，已经在 Boot 场景里，草甸卸载时不会被销毁；下一个场景接手时把它拿走、关掉 `UseTemporaryHandover`。
  大花 Prefab：`Assets/Lulu/Prefabs/plant/plant_alpine_parasol.prefab`，网格 `Assets/Art/Alpine/plant_alpine_parasol.asset`（`plants.fbx` 的 coral 花：茎拉长到 1.6 m 并加粗，花头放大到 0.9 m 宽、转成朝上偏后右；三个子网格和原来的花瓣 / 花萼 / 茎材质，所以逆光透亮、随风摆、受花路控制）。同事的模型来了只换 Model 的网格。第三章卸载、第五章为尾声重新载入都验证过（导演日志：接管 / 还原各成对出现，尾声里在草甸上方醒来、离开时还原）。标题和尾声的坐标改到新起点（`GameFlow.TitlePose` 照 `shots.start` 构图；尾声落点在路线 s 18，倒数第二个航点在 s 175 上空 25 m）。
- **阶段 4（自动通关、探索、测试、出包）· 完成。** `Autopilot.Wasteland` 沿路线前方 8 m 走，先收最近的声源；坡顶关键帧在进入坡顶区域、镜头拉开后拍；第一章的节点各拍一张（开场、教学、橘色、绒球、回看花路、崖尖、跳、云、落到第二章）；`-autopilot-stop ch1` 落地后退出。`ExploreDirector` 三个地点和地图条改到新坐标。EditMode 测试 18/18 通过（新增 3 个：路线单调、事件在可走范围内、花海范围有效）。出包 0 error；出包前旧包复制到 `Builds/Lulu_before_alpine`。

| 运行 | 结果 |
| --- | --- |
| `Logs/run_20261121_alpine_ch1_1`（`-chapter 1`，1600×900，一路跑完） | 无 STUCK / ERROR / Exception / Fail；第一章 4.99 分钟；`route complete` |
| `Logs/run_20261121_alpine_full1`（从标题开始五章，1920×1080） | `route complete`；第一章 4.99 分钟、平均 105 fps、最差一帧 48 ms；全程 23.84 分钟 |
| `Logs/run_20261121_alpine_ch1_human1`（`-autopilot-human`，1920×1080） | 走通；第一章 9.00 分钟，平均 78 fps；崖前约 5 秒连着 4 个 200–450 ms 的卡顿（原因没查到，别的两次没有） |
| `Logs/run_20261121_alpine_ch1_2`（修跳崖之后，1920×1080） | 第一章 5.07 分钟，106 fps；跳的那张能看到他在云海上方半空 |
| `Logs/run_20261121_alpine_ch1_opt1`（`-autopilot-optional`） | 两个可选声音都 Success；第一章 6.41 分钟 |
| 绒球 `Logs/run_20261121_alpine_fluff6`（近 / 默认 / 远 × 白天 / 清晨） | 见上「做法要点」 |
| `Logs/run_20261121_alpine_full2`（**最终的包**，大花结尾，从标题五章，1920×1080） | `route complete`，无 STUCK / ERROR / Exception / Fail；第一章 5.31 分钟、平均 102 fps、最差一帧 48 ms；全程 24.18 分钟。第三章划船时有 0.8–0.9 s 的卡顿（第一章以外，原因没查） |
