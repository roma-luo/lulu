# 夜沙漠（`50_NightDesert`）搬进 Unity · 计划

写于 2026-11-25（只读调研，没改任何代码、没跑 Unity / Blender / 游戏）。照峡谷那一套（`Docs/GORGE_UNITY.md`）做：Blender 里导出网格、贴图、JSON → `SceneBuilder.NightDesert.cs` 搭场景 → 导演脚本按 JSON 管光和天 → 第五章脚本接在峡谷口后面。

**主管 2026-11-25 定了（覆盖下文里的「推荐」和「需要定的」）**：`join_s` = 760；星星第一版接受在峡谷口跳一下，但沙漠的四层星写成可被 `LuluGorgeSky` 复用的独立 hlsl 函数（主管之后自己接）；时长照做，记在 §6.7「已知偏差」；镜面给 `GorgeReflection.cs` 加字段（第二阶段）；**`Chapter4Gorge.cs` 一行不改**，第五章自己接棒（§4.3 已按这个改写）。第一阶段（只做 Blender 导出）的落地位置也改了：脚本在 `Tools/blender/nightdesert/`（`Tools/blender/ending/*` 只读、只 import），FBX 和 EXR 直接写进 `Assets/Art/NightDesert/`，JSON 是 `Assets/Lulu/Resources/NightDesert/nightdesert_scene.json`，中间产物在 `Logs/previews/nightdesert/`；下文 §4.1 里的旧路径以这一段为准。

下面的数字是我用 `desert_terrain.py`（纯 Python）和 `gorge_scene.json` 现算的（脚本在会话草稿区，算法都写在本文里，照着能重算）。峡谷根的位姿取 PROGRESS 记的 (7.69, 5.0, 970)、yaw +21.63°，实现时以 `GorgeAnchor.Matrix()` 的真值为准。

**三个最关键的决定（详细理由在各节）**
1. **夜沙漠挂在峡谷的局部坐标上，不直接定世界坐标**：`世界 = GorgeAnchor.Matrix × NightDesertAnchor(yaw −14°, t)`。yaw 由「两边的月亮在世界里是同一个方向」定死（峡谷 MOON_AZ 8°，沙漠 22°），平移由「沙漠起点落在峡谷线 s 760 上」定（可调）。
2. **接缝放在峡谷地面第 07 行的起点（峡谷局部 z = 680.84，约峡谷 s 695）**：峡谷那边 `floor_07*`–`floor_13*` 和三道 `night_ridge_*` 在沙漠载入后藏掉（运行时由沙漠场景藏，不改峡谷文件）；沙漠地面在接缝外 80 米内把高度从峡谷地面渐变到沙漠自己的高度（在 Blender 导出时做，读峡谷导出的 `gorge_ground.fbx`）。
3. **云不做卡片，做「烘好的高度场 + Unity 里光线步进」**：Blender 的四种云在水平方向上本来就是一张高度场（`top(x, y)`），把它用 Cycles 的 Emission 烘焙原样烘成一张 EXR，Unity 只在竖直方向步进。堆云、岸边云带的位置和形状和批准的画面一模一样；Unity 只补体积的光。

---

## 1. Blender 夜沙漠由什么组成

来源：`Tools/blender/ending/scene_night_lake.py`（LOOK 块，`TERRAIN_MODE "desert"`）+ `desert_terrain.py`（高度函数）。**以脚本为准，不以 `.blend` 为准**：`blender_ending/night_desert.blend` 是某一轮存的，之后星星、天色又改过（PROGRESS 108、124），不保证是最新。

### 1.1 坐标

- Blender：x 横向，y 朝湖，z 向上，湖面 z = 0。1 单位 = 1 米。转 Unity 局部：`(x, y, z)_Unity = (x, z, y)_Blender`（和峡谷 FORMAT §0 同一条，FBX 的做法也照搬：先绕 Z 转 180°，`axis_forward='-Z'`、`axis_up='Y'`、`bake_space_transform=True`）。
- 方位角：从 +y 往 +x 量（右为正）；Unity 局部里就是从 +z 往 +x 量。

### 1.2 组成表

| 东西 | Blender 里怎么做的 | 尺寸 / 坐标（Blender） |
| --- | --- | --- |
| **地形** | 一张网格 `ground`，每个顶点调 `Desert.height(x, y)`：趋势面 `trend` + 3 层 FBM + 沙丘（各向异性高斯，154 个随机 + 9 个手摆 + 1 个盖在上面的）+ 沿路线压出的谷（距路线的栅格 2 米一格）+ 湖的碗（`basin`：水边坡 0.035，到 80 米外的脊顶 34 米，`RIM_POW` 2.2，脊顶倒圆 5 米）+ 碗外 26 个环形大沙丘。顶点属性只有 `shore`（离水 22 米内由 1 到 0） | 网格格子：路线 ±90 米内 1 米，湖 ±280 米内 2.5 米，往外每米加 0.06 米到 30 米封顶，铺到路线中点 ±2600 米：**597 × 921 = 55 万顶点，110 万三角形**。高度 −1.0 到 97.7 米 |
| **路线** | 14 个控制点的 Catmull-Rom，每 1 米重采样 | **412.5 米**，从 (−36, −210) 到水边 (2, 150)；起点朝向 34.7°；s 0–250 在谷里高 3–10 米，s 250–335 爬上脊（32.8 米），s 335–412 直线下坡到水边 |
| **湖** | 正圆盘，512 段，半径 R + 3，z 0；材质是暗镜子 | 圆心 (−38, 366.33)，**R 220 米**，深 1 米（只用来出暗） |
| **机位**（7 个） | 站在路线上方 2.2 米，看路线前方 25 米处，24 mm（水平 73.7°），画幅 735:441 | start s 3、mid1 95、mid2 185、crest 335.5（俯 7°）、descent 362.5（俯 4°）、lake 403.5（仰 5°，离水 9 米）、back 398.5（转 180°） |
| **天** | 世界着色器 `world()` + `sky_colour()`：顶到地平线的渐变、左侧压暗偏紫、月下的地平光、天顶压暗、低处偏青、沿星带的淡紫光、酒红色的星云斑 | 全部是方向的函数（Blender 世界坐标） |
| **星** | `star_layers()`：4 层 Voronoi 圆点（尘、小、中、大），沿一条倾斜的星带和几团松散的云里多；一部分偏暖；左上一团暖橘色（`WARM_*`）；近地平线变少 | `STAR_LAYERS`、`STAR_BAND_*`、`WARM_AZ` −27° / `WARM_EL` 21° |
| **月** | 世界里画的月牙（圆盘咬掉一块）+ 一盏太阳灯 | 方位 22°、仰角 16.6°；灯 2.6 − 0.1 = 2.5，颜色 (0.6, 0.74, 1.0)，**灯的大小 14°（软影）** |
| **补光** | 一盏不投影的弱太阳灯，从月亮对面低处来 | 0.4，方位 202°，仰角 8°，(0.45, 0.52, 1.0) |
| **天光** | 世界的颜色当环境光（×`SKY_LIGHT` 1.9 × 归一化的 `SKY_LIGHT_COLOUR`） | |
| **沙** | `ground_material()` + `sand_surface()`：两色大斑（噪声 0.09/米）偏紫；水边变暗；两层风纹（0.55 米细纹 10–45 米淡出，2.6 米宽纹 15–380 米）+ 不规则 + 大块出没；沙粒凹凸；朝月的柔光 `SAND_SHINE`；三层闪粒 `GLITTER_LAYERS`（按距离分层）；两层碎点 `SPARK*`（朝月的坡和画面底部一条）；坡顶剪影上的细亮线 `GROUND_RIM`；principled 的 sheen 0.2；左下一小块卵石 `PEBBLE_REGION`（在 s≈250 附近的路上） | 全部按 Blender 世界坐标的噪声 |
| **空气** | 地面和水面按视距混进「这个方向的天色 × 1.15」，低处浓 | `FOG_START` 300、`FOG_DIST` 1100、`FOG_LOW` 0.5、`FOG_BASE` 2、`FOG_HEIGHT` 40；`WATER_FOG` 0、`FOG_BANKS` 0 |
| **水** | 漫反射底色 (0.016, 0.018, 0.09) + Fresnel(1.333) × 0.38 的镜面（静水，不起波）；水里有星（`WATER_STARS`，低处的淡出比天上更低）；**月光路是画的**：`moon_path()` 按视线方向算的一条碎银（宽 = 2 × 16° × tan(俯角)，远窄近宽，从地平线到月亮镜像点再淡出 9°），碎纹是固定在水面上的拉长噪声 | |
| **云** | 一个体积盒子（地面 −6 到 700 米）。密度 = 四个带的最大值，每个带是「顶高 `top(x, y)` 以下满、上沿软」：**LOW** 远处沙丘间的低云（离路线 140–420 米长出来，离湖岸 150 米外），**SHORE** 对岸的一条低云带（会倒映在水里），**HEAP** 远处天上的大堆云（离路线 350–1300 米），**STREAK** 200 米高的细长条。顶高由 Voronoi 圆顶、大块噪声、`cloud_map`（地面高、模糊过的地面高、离路线距离）组成；侧面再用 3D 噪声鼓出包（`CLOUD_PUFF`）；内部有团块（`CLOUD_INNER`）。散射色 `CLOUD_LIT`、自发光 `CLOUD_GLOW`、吸收 `CLOUD_DARK`、前向散射 0.7；离路线 80 米内没有云 | `cloud_map` 768 像素铺满 5200 米 |
| **后期** | 合成器：亮点周围的柔光（Fog Glow，阈值 0.4，强度 0.5，不含灯）；**没有 Kuwahara**（`KUWAHARA` 0）；视图变换 Standard，曝光 0 | |
| **关掉的** | 小岛、灯、两条臂、石板路、路两边的沟、右边的小台阶（`BUILD_*` 全是 False） | |
| **没有的** | Lulu、任何资产、萤火虫、脚印 | |

### 1.3 和峡谷 t = 1 的关系

峡谷的 Blender 脚本开头就把这个脚本的 LOOK 全读进去了（`scene_gorge.py` `ending_look()`），所以峡谷 t = 1 的天、月光、补光、空气、沙的参数**就是这里的数**，只有一处被峡谷改了：`MOON_AZ` 8°（「月亮在门的上方」）。`gorge_scene.json` 的 `time.sampled[100]` 核对过：月光 2.5、补光 0.4、天顶 (0.042, 0.06, 0.305)、曝光 0、夜空气 (300, 1100, 1.15)、`paint` 0（夜里不开滤镜）、白天的层 `day_layers_k` 0（远峰和白天的云在 t = 1 全没了）。这是两边能无缝交接的前提。

---

## 2. 每样东西怎么搬

| 东西 | 办法 | 理由 |
| --- | --- | --- |
| 地形 | **Blender 导出网格（FBX，切块）**，带接缝渐变（§3.3） | 和峡谷一致；110 万三角形不算多；高度函数含 Mersenne Twister 摆的沙丘，C# 重算对不上（`desert_terrain.py` 末尾 PORTING 自己也建议导出） |
| 地面的纹理（风纹、沙粒、闪粒、碎点、柔光、亮线、色斑） | **着色器里重做**：`NightSand.hlsl`（另一个 agent 在写）+ 本场景的 `LuluNightGround.shader`（§5 列了还缺的） | 全是程序的、看视角的，不能烘 |
| 水边变暗 | 顶点色 R（导出时按 `shore` 算） | Blender 就是顶点属性 |
| 碰撞 | 导出一个减过面的可走走廊 `floor_collider`（≤ 3 万三角形，layer 8） | 同峡谷 |
| 湖 | 导出圆盘 FBX（512 段，半径 223）；**`LuluNightWater.shader`** 重做；镜面用平面反射相机（§2.2） | |
| 天、星、月 | **着色器里重做**：`NightSky.hlsl`（`sky_colour`、`star_layers`、暖星团、月牙）+ `LuluNightSky.shader`（skybox） | 方向函数，直接移植；节点的 Voronoi/Noise 换成 HLSL 的同类函数（不会逐点一样，星星的「哪颗在哪」会变，分布、大小、颜色的规律照搬） |
| 月光、补光、天光、影子 | Boot 的那盏太阳灯当月光（方向、颜色、强度、软影），补光和天光走 `Gorge.hlsl` 的全局量（`_GorgeSunDir`、`_GorgeFill*`、`_GorgeSkyUp/Side/Down` …） | 峡谷的 `GZDirect`、`GZSkyLight`、`GZShadow`、`GZHaze` 夜里那一支已经是这套光；沙漠的材质直接用它们，交接时光不会跳 |
| 空气 | `Gorge.hlsl` `GZHaze` 的夜里那一支（`_GorgeNightAir`），**补一个低处浓的高度项**（`FOG_LOW`，§5） | |
| 云 | **烘成高度场贴图 + 光线步进的体积**（§2.1） | |
| 亮点的柔光 | 导演自己的 Volume 上开 URP Bloom（阈值、强度看着调） | 对应 Fog Glow |
| 卵石 | 先不做（只在 s≈250 一小块，Blender 里也几乎看不到）；要的话放进地面着色器，区域按沙漠局部坐标 | |

### 2.1 云：烘焙 + 步进（不用卡片）

峡谷白天的云是 `GorgeCard` 的成团卡片：形状由 C# 的随机数生成，和 Blender 那朵不是同一朵（`GorgeCard.MakeMass` 的注释自己说了）。夜沙漠的云 Roma 是专门要过「有体积、看得到形状」的（TASTE 11-22），批准的湖那一帧的构图靠的是「月亮左边那一大堆」和「对岸那条云带在水里的倒影」，位置换了就不是那张画。所以：

**Blender 侧（导出脚本做）**
- 四个带的 `top` 都只是 (x, y) 的函数（`cloud_material()` 里 `domes()`、`env`、`gb`、`rd`、`ld`、`far` 都只读 x、y；z 只出现在 `cover(top − z)` 和侧面的鼓包噪声里）。STREAK 用了 3D 噪声，但 z 方向的尺度是 90 米，在 200 米高那一片里近似 2D。
- 做法：一张铺满云盒范围（5200 米见方）的平面，给它一个 Emission 材质，输出某个带的 `top`（用 `cloud_material()` 里同一串节点，见 §4.2 对 `scene_night_lake.py` 的小改动），Cycles `bake(type='EMIT')` 到一张 32 位浮点图；四个带各烘一次（STREAK 那次把平面抬到 `STREAK_Z` 200 米，输出它的包络 `st × slab=1 × dist × patch`）。`clear`（离路线 80 米内没有云）和 `CLOUD_AMOUNT` 一起乘进去：没有云的地方顶高写 −1000。
- 输出 `cloud_tops.exr`：**2048²**（2.54 米一像素；LOW 的圆顶 70 米、SHORE 45 米，都在 18 像素以上），RGBA = LOW 顶高、SHORE 顶高、HEAP 顶高、STREAK 包络，**沙漠局部 Unity 坐标的米**（y 向上）。另外在 JSON 里写这张图覆盖的矩形（`x0, z0, size`）。

**Unity 侧（`LuluNightCloud.shader` + `NightCloud.hlsl`）**
- 一个盒子网格（就是 Blender 的云盒），透明队列，`Cull Front`、`ZTest Always`，片元里从相机往外步进到「盒子的远面」和「深度图里的场景」之间较近的那个（主相机有深度图：`copyDepthMode AfterOpaques`）。
- 每步：`d = max_band( ramp(top_band(xz) + puff(p) − y, 0, soft_band) × dens_band ) × inner(p)`；`puff`、`inner` 用 HLSL 的 3D 值噪声（`Gorge.hlsl` 的 `GZfbm`），尺寸取 JSON 里的 `*_LUMP × 0.4`、`CLOUD_PUFF × 厚度 × 0.5`。
- 光：单次散射，朝月亮再走 4–6 步算透过率；HG 相函数 g = `CLOUD_ANISO` 0.7；散射色 `CLOUD_LIT` × 月光；自发光 `CLOUD_GLOW` × 0.8 × 密度（背光面保持深蓝）；吸收 `CLOUD_DARK` 0.45。天光项给一个很小的常数（Blender 是 0 次反弹）。
- 起步：32 步 + 4 步朝月，蓝噪声抖动起点。**超过 2.5 ms 就改成半分辨率的全屏 pass**（像 `GorgePaintPass` 那样 `EnqueuePass`，再双边上采样），盒子方案留作对照。
- 镜面相机也要画它（对岸云带的倒影是那一帧的一半）：镜面相机要开深度图（§2.2）。

**退路**（步进看起来不对、或者太贵）：Blender 按烘出来的顶高找出每一团（连通块），每团用 Cycles 只渲云、带透明，存成一张张贴图，Unity 里当朝相机转的卡片摆在那一团的位置。代价：形状只在一个视角对，412 米走下来有视差的地方（LOW 那几团在 140–420 米）会露馅。

### 2.2 湖的镜面能不能用 `GorgeReflection.cs`

**能，但要加三个可设的字段。** 它本身是通用的（镜像平面高度 `waterY`、按层剔除水、斜近裁面、跟着主相机），不读峡谷的 JSON。问题只有两个：
1. 它写的全局量名字是写死的 `_GorgeReflTex` / `_GorgeReflOn`。峡谷那一份在 `GorgeDirector` 放手后 `on = false`，它的 `LateUpdate` **每帧把 `_GorgeReflOn` 设成 0**；沙漠再放一份同名的，两份谁后跑谁赢（同一个 `DefaultExecutionOrder`），镜面会时有时无。
2. 它把镜面相机的深度图关了（`requiresDepthOption Off`），云的体积要读深度。

改法（`GorgeReflection.cs`，向后兼容，峡谷那份不受影响）：把两个 `static readonly` 的 ID 改成实例字段，加 `public string texName = "_GorgeReflTex", onName = "_GorgeReflOn"; public bool depth;`，在 `Awake` 里 `Shader.PropertyToID`、按 `depth` 设 `requiresDepthOption`。沙漠的那份 `texName = "_NightReflTex"`、`onName = "_NightReflOn"`、`depth = true`、`waterY` = 湖面世界高度（§3.2 的取法下约 6.28）。如果不想碰峡谷的文件，就复制一份成 `NightMirror.cs`（约 110 行），效果一样。

镜面只在看得到湖的时候开（沙漠 s ≥ 320，脊顶前），省一遍地面和云的绘制。镜子里不画碎点、闪粒（Blender 里它们只给相机光线），用一个全局量 `_NightMirrorPass` 告诉地面着色器走便宜的那支。

---

## 3. 怎么和峡谷口接上

### 3.1 现在挡路的东西

- **空气墙**：`SceneBuilder.Gorge.cs` 的 `GorgeBounds()`（:923–963）：沿 `route.samples` 从 s 144 到 **652** 每 4 米两侧各一块隐形墙（layer 2），再加两端各一块横墙；**`end_front`** 是在 s 652 往前 6 米横着的那块（:960），就是 Roma 撞到的墙。`Gorge/Bounds/end_front`。
- **流程上**：`Chapter4Gorge.ReachMouth()`（:329–339）走到 `walk` 的终点（`GorgeLane.Make` 的 `walkEndS` 650 减 `gorgeMouthRadius` 3 米）就 `Done = true` 并让自动通关结束；没有第五章可交。
- `GameFlow.cs:42` 把 `-chapter 5` 改成从第四章开始。

### 3.2 原点、朝向、缩放

**定义**：沙漠的导出保留自己的原点（Blender 的 (0, 0, 0)，湖面 y 0），不烘任何偏移。放进游戏是一次刚体变换，**不缩放**，而且**挂在峡谷的局部坐标上**：

```
World(p_desert) = GorgeAnchor.Matrix(gorgeP) · M_dg · p_desert
M_dg = TRS(t_dg, Euler(0, yaw_dg, 0), 1)          (desert_scene.json anchor.*)
```

理由：峡谷的根位姿是 Unity 从 `RiverCourse` 算的（`GorgeAnchor`），以后河动一点峡谷跟着动，沙漠也跟着动；Blender 导出时只需要峡谷导出包里的东西（峡谷局部坐标），不需要知道世界坐标。

- **yaw_dg = 峡谷的 `MOON_AZ` − 沙漠的 `MOON_AZ` = 8° − 22° = −14°**。这样月亮在两边的世界方向完全一样（世界方位 29.63°、仰角 16.6°），走出峡谷口月亮不跳。沙漠在世界里的朝向是 21.63 − 14 = 7.63°。批准的七张图里月亮和沙丘、湖的相对位置一点不变（整个沙漠和它的天一起转）。
  - 代价：沙漠起点的走向在世界里是 34.7 − 14 + 21.63 = 42.3°，峡谷口出来的走向是 21.6°，中间要拐 21°。这一段在接缝的渐变带里，地是新的，拐得开。
  - 补光（方位 202°）和天的「左侧压暗」是相对各自画面定的，两边差 14°。交接时直接用沙漠自己的（批准的那份）；看得出跳就在第五章前 60 米里插值（`nd.frame_blend_m`）。
- **t_dg**：沙漠路线起点（局部 (−36, 7.36, −210)）落在峡谷线 `join_s` 处，高度对峡谷 s 700 的地面（8.64）：
  - `t_dg.xz = gorgeRoute.pos(join_s).xz − Rot(yaw_dg)·(−36, −210)`，`t_dg.y = 8.643 − 7.36 = 1.28`。
  - **推荐 `join_s` = 760**（接缝外 64 米）：t_dg = **(−15.67, 1.28, 957.12)**（峡谷局部）。

| 点 | 峡谷局部 | 世界 |
| --- | --- | --- |
| 峡谷口（s 650，第四章终点） | (0.6, 11.9, 634.7) | (242.2, 16.9, 1559.7) |
| 接缝（峡谷局部 z 680.84，≈ s 695） | — | ≈ (259, 14, 1601) |
| 沙漠起点（s 0） | (0.2, 8.6, 744.6) | (282.4, 13.6, 1662.1) |
| 脊顶（s 335） | (−31.3, 31.8, 1027.9) | (357.5, 36.8, 1937.1) |
| 水边（s 412.5） | (−50.0, 1.3, 1103.1) | (367.8, 6.3, 2013.9) |
| 湖心 / 湖的远岸 | (−141.2, 1.3, 1303.4) / … 1516.8 | (356.9, 6.3, 2233.6) / (386.1, 6.3, 2451.7) |

  - 湖面世界高度 = 5.0 + 1.28 = **6.28**（峡谷水面 5.0，河 4.95）。
  - `join_s` 720 时沙漠整体往回 40 米（起点离接缝 24 米，渐变带不够用，起点身后 20–40 米那道 10–22 米高的沙墙会冒出来）；800 时多走 40 米。`--join-s` 做成导出参数。
- **缩放**：1，不缩。
- **TECH_PLAN §3 的范围要更新**：夜沙漠实际是世界 z 约 1600（接缝）到 2014（水边）、湖到 2452，地形铺到 ±2600 米。原来写的「约 1570–2200」。这是导出定下来的事实（TECH_PLAN 自己说「exact offsets are fixed when the two Blender scenes are exported」），只改数字。

### 3.3 接缝处的地形

**问题**：峡谷的地面网格本来就铺过了峡谷口：`floor_07*` 到 `floor_13*`（峡谷局部 z 680.84 到 1632，±980 米宽）是峡谷自己做的「门外的夜沙丘」（`DUNE_S` 660–1550），三道 `night_ridge_*` 是更远的沙脊（局部 z −310 到 9880）。沙漠的地形也铺 ±2600 米，而且**沙漠起点身后 40–160 米是一道 22–55 米高的沙丘墙、两侧 40 米外是 26–37 米的沙丘**（起点在一个窝里）。两张地直接叠在一起会互相穿。

**做法**（全部在 Blender 导出里算好，Unity 只藏峡谷那几块）：
1. **接缝线** = 峡谷局部 `z = 680.84`（第 06 行和第 07 行的分界，恰好就是一条网格边；峡谷线在这里是 s≈695，岩壁在 s 660 后已经转开，`rock_*` 为 null）。
2. **峡谷那边**：保留 `floor_00*`–`floor_06*`；`floor_07*`–`floor_13*`（21 块）和 `night_ridge_100..102` 在 `50_NightDesert` 载入后藏掉（§4 `NightDesertSeam`）。`massif_*` 夜里本来就是 0（`day_layers_k`），不用管；`peaks_5..7`、`wall_left_09..13`、`wall_right_09..11`（崖壁转开后沿崖延伸的部分，局部 z 到 725、x 到 ±590）留着，它们的脚埋在 y −5，渐变带让沙漠在那里等于峡谷的地面高，脚仍然埋着。
3. **沙漠那边**，每个地面顶点 v（沙漠局部）：
   - `g = M_dg · v`（峡谷局部），`zl = g.z − 680.84`。
   - 三角形三个顶点都 `zl < −2` 的丢掉（沙漠在接缝后面的部分全不要；多留 2 米压在第 06 行下面防裂缝）。
   - `hg` = 峡谷地面在 (g.x, g.z) 的高度：用 `check_gorge_export.py` 里的 FBX 字节解析器（`fbx_nodes` / `readback` 那一套）把 `blender_gorge/unity_export/gorge_ground.fbx` 的 `floor_06*`–`floor_09*` 读成 Unity 局部坐标的三角形，建 `mathutils.bvhtree.BVHTree`，竖直往下打。打不到（±980 米以外）就 `hg = 沙漠高`。
   - `w = sstep(0, BAND, zl)`，`BAND` = 80 米（`--seam-band`）；`y = lerp(hg − t_dg.y, h_desert, w)`；`zl < 0` 的那 2 米：`y = hg − t_dg.y − 0.05`（埋在峡谷地面下 5 厘米）。
   - 法线在改完高度以后重算。顶点色 G 存 `1 − w`（「这里是峡谷的地」），着色器可以用它把峡谷的沙色带过来；不过峡谷在 s ≥ 660 用的已经是沙漠的沙（`SAND_KEYS` 660 起为 None），大概率用不上。
4. **碰撞体**：沙漠的 `floor_collider` 用同一份改过的高度，从接缝前 10 米开始；峡谷的碰撞体（s 140–700，局部 z 到 686）和它在接缝处重叠 5–15 米，两边高度一样。
5. 导出时打印并在检查图里画一条「沿第五章走线的剖面」：峡谷 s 640 → 接缝 → 沙漠起点 → 水边，标坡度；**走线上任何一段超过 15° 就报出来**（Lulu 走不上去或镜头会抖）。

### 3.4 边界（空气墙）

- 峡谷的 `end_front`：沙漠场景载入后由 `NightDesertSeam` 关掉它的 BoxCollider（运行时找 `Gorge/Bounds/end_front`），卸载时恢复。没有沙漠时它照旧挡着，不会走进虚空。峡谷两侧的墙（到 s 652）不动。
- 沙漠自己的墙（`SceneBuilder.NightDesert` 的 `DesertBounds()`，照 `GorgeBounds` 写）：沿第五章的走线（§4 `NightDesertWalk`）从峡谷 s 640 起每 4 米两侧各一块，距离 = `clamp(min(steep_left, 离走线的谷沿 + 25), 8, 45)` 米；`steep_*` 由 Blender 导出时算（横向坡度第一次超过 30° 的距离，抄 `export_gorge_unity.walk_limits`）。终点：一道圆弧墙在离水 8 米（r = 228）、走线左右各 40 米，对应〔R04〕「站在离水 8 到 12 米的岸上」。起点和峡谷两侧墙在 s 640–652 重叠 12 米。

### 3.5 光、天、流程的交接

- **谁管光**：`GorgeDirector.LateUpdate` 在 `Game.chapter != Gorge` 时 `Release()`：把天空盒、雾、阴影设置、太阳、`TimeOfDay.external` 都还回去，还把星星粒子关成 0。`NightDesertDirector`（执行顺序 2200，比峡谷的 2100 晚）在同一帧的 `LateUpdate` 里看到 `chapter == NightDesert` 就 `Activate()`，在渲染之前把夜里的光全设回来，所以不会闪一帧白天。要核对的就是这一帧：自动通关在交接那一帧前后各截一张（`nd_handover_a/b`）。
- **峡谷 t = 1 的值 = 沙漠的值**（§1.3），所以交接时只有三样会变：月亮不变（§3.2）；补光和天的左侧压暗转 14°；**星星从 `TimeOfDay` 的粒子换成 `NightSky` 的四层星**（会跳）。
  - 第一版接受星星跳一下（在峡谷口，玩家走出那道门的那一刻）。
  - 去掉它要动峡谷：`LuluGorgeSky.shader` include `NightSky.hlsl`，夜里（`_GorgeSkyNight.x` = nf）画同一套星（方向先转进沙漠的坐标，全局 `_NightSkyFrame` 由 `NightDesertSeam` 设）；`GorgeDirector` 的 `gorge.stars_k` 设 0。这两处是峡谷的文件，**留给管峡谷的会话**，见 §4.3。
- **流程**：第五章自己接棒，`Chapter4Gorge` 不改（§4.3）。第五章从峡谷 s 646 接着走，不切镜头。
- **卸载峡谷**：先不卸。第五章里峡谷在身后，被视锥剔掉；回头看能看到峡谷口和崖，本来就该在。量过帧时间再说：如果峡谷在背后还要几毫秒（主要是阴影），在沙漠 s ≥ 300 且峡谷的包围盒不在视锥里时 `Unload(SpaceStreamer.Gorge)`（船已经被第四章移进常驻场景了）。

---

## 4. 文件清单

### 4.1 新建

**Blender（`Tools/blender/ending/`）**

| 文件 | 干什么 |
| --- | --- |
| `export_desert_unity.py` | 由 `scene_night_lake.py --export <dir> [--export-opts ...]` 调（`run(globs, out, opts)`，照 `export_gorge_unity.run`）。只读场景，不改 LOOK。步骤：① 读 `blender_gorge/unity_export/gorge_scene.json` 的 `look.MOON_AZ`、`route.samples`、`anchor`，算 `M_dg`（§3.2）；② 读 `gorge_ground.fbx` 的 `floor_06*–09*` 建 BVH；③ 用场景的 `GROUND_GRID`、`DESERT.height` 重算一遍地面（不从 Blender 网格里读：要加接缝），做接缝渐变和裁剪（§3.3）；④ 切块写 `desert_ground.fbx`；⑤ 湖盘 `desert_water.fbx`；⑥ 走廊碰撞体（路线 ±(谷宽 + 45) 米、接缝前 10 米起、湖岸到水下 1 米，Decimate 到 ≤ 3 万）`desert_collider.fbx`；⑦ 烘云 `cloud_tops.exr`（§2.1）；⑧ `desert_scene.json`；⑨ 逐字节读回，`_readback.json`。**FBX 的写法、`make_obj`、`fbx`、`U`、`jsonable`、`walk_limits` 直接 `import export_gorge_unity` 复用，不抄。** |
| `check_desert_export.py` | 读回 + 检查图（照 `check_gorge_export.py`）：俯视图（接缝线、渐变带、走线、机位、湖、墙的位置、峡谷第 06 行的边）、走线剖面图（标坡度）、七个机位的受光几何图（EEVEE，几张，不是批量渲染）。 |
| `blender_ending/unity_export/FORMAT.md`（仓库外）+ 同内容的 `Docs/NIGHTDESERT_UNITY.md` | 格式说明，照 `GORGE_UNITY.md` 的结构 |

**导出包的格式**（`D:/harvard/ADV 9672/w12-lulu/04_script/blender_ending/unity_export/`）

| 文件 | 内容 |
| --- | --- |
| `desert_ground.fbx` | 物体 `ground_r<行>_c<列>`，按网格下标切成 ≤ 6 万顶点一块（约 40 块，16 位索引就够）。顶点色（线性原值）：R `shore`，G 「峡谷地」`1 − w`，B 1（风纹、闪粒的权重，留给以后按区域减），A 1。UV0 = (x, z) 沙漠局部（米，给噪声和风纹）；UV1 = (s, d)：最近的路线里程和到路线的距离；UV2 = (r − R, θ)：离水边多远（米，+ 在岸上）和绕湖的角（弧度，0 = 来的方向）。法线：Import（平滑） |
| `desert_water.fbx` | `lake_water`：圆盘，UV0 = (x, z) |
| `desert_collider.fbx` | `floor_collider`：只有三角形 |
| `cloud_tops.exr` | §2.1；2048²，RGBA 32 位浮点（Unity 里导成 RGBAHalf） |
| `desert_scene.json` | `format`、`made`、`coords`、`colours`（同峡谷：`{srgb, linear}` 或键名带后缀）；`anchor` {`frame`: "gorge_local", `yaw_deg` −14.0, `t` [x, y, z], `join_gorge_s` 760, `seam_gorge_z` 680.84, `band_m` 80, `gorge_moon_az` 8.0, `desert_moon_az` 22.0}；`route` {`length` 412.5, `samples`（每 1 米：`s`、`pos`（地面上，沙漠局部 Unity）、`tangent`、`ground_y`、`half_width`、`steep_left`、`steep_right`）}；`lake` {`centre`, `r` 220, `water_y` 0, `depth` 1, `shore_reach` 22}；`shots`（7 个：`pos`、`rot`（`LookRotation(forward, up)`）、`forward`、`vfov_deg` 48.46、`hfov_deg` 73.74、`aspect` 1.6667、`s`）；`night`（月、补光、天光的方向（沙漠局部单位向量）、强度、颜色）；`sky`、`stars`、`moon`、`sand`、`air`、`water`、`path`、`clouds`（每个带的 `dens`、`soft`、`lump`、`lump_h`、`puff`，`CLOUD_*`，`cloud_tops` 的覆盖矩形 `x0, z0, size` 和每个通道是什么）；`look`（全部大写字面量，同峡谷）；`objects`、`files`；`seam_profile`（§3.3 第 5 条） |

**Unity**

| 文件 | 干什么 |
| --- | --- |
| `Assets/Lulu/Editor/SceneBuilder.NightDesert.cs` | `BuildNightDesertOnly()`（batch 入口）/ `[MenuItem("Lulu/Build/50 Night Desert")] BuildNightDesert()`。照 `BuildGorge()`：`NightDesertImportFiles()`（从 `-ndSrc` 或默认 `../blender_ending/unity_export` 复制改过的文件到 `Assets/Art/NightDesert/`，JSON 到 `Assets/Lulu/Resources/NightDesert/desert_scene.json`）→ 新空场景 → 根 `NightDesert` 设 `NightDesertAnchor.Matrix(gorgeP, ndP)`（`gorgeP` 读 `Resources/Gorge/gorge_scene.json`）→ `NightDesertMaterials()`（`nd_ground`、`nd_water`、`nd_sky`、`nd_cloud`，初值全从 JSON；`enableInstancing`；把根的 `worldToLocal` 写进材质的 `_NDWorldToLocal`）→ `NightDesertModels()`（给地面块、水、碰撞体挂材质 / MeshCollider，layer 8 / 水在 layer 4）→ 云盒 → `DesertBounds()`（§3.4）→ `NightDesertDirector`、`NightDesertSeam`、`Chapter5NightDesert`（`walk = NightDesertWalk.Make(...)`）→ 预览相机放在 `crest` 机位 → `GB.Save(scene, SpaceStreamer.NightDesert)` → `SetBuildList()` → 写 `Tools/nightdesert/nd_tune.example.json`。 |
| 同文件里的 `NightDesertImport : AssetPostprocessor` | `Assets/Art/NightDesert/` 下：FBX 一律 Scale 1、**Mesh Compression Off**、Read/Write 只给 collider、Normals **Import**、Generate Lightmap UVs 关、Material Creation None、Animation / Rig 关（同 `GORGE_UNITY.md` §2）；`cloud_tops.exr`：sRGB 关、**不压缩**（压缩会把高度量化坏）、RGBAHalf、Clamp、Bilinear、不要 mipmap |
| `Assets/Lulu/Scripts/Chapters/NightDesertData.cs` | `NightDesertAnchor`（`Matrix(AlpineParams gorgeP, AlpineParams ndP)`：`GorgeAnchor.Matrix(gorgeP) * TRS(anchor.t, Euler(0, anchor.yaw_deg, 0))`）；`NightDesertRoute`（读 `route.samples`，`Project(local)` → s、`At(s)`，照 `GorgeRoute`）；`NightDesertWalk.Make(gorgeP, ndP, gorgeM, ndM)`：第五章的走线（世界坐标，每 2 米）：峡谷 s 646 → 700（峡谷线）+ 一段三次 Hermite（从峡谷 s 700 的切向到沙漠 s 15 的切向）+ 沙漠 s 15 → **403.5**（离水 9 米，〔R04〕）；高度在 build 时打 layer 8 |
| `Assets/Lulu/Scripts/Chapters/NightDesertDirector.cs` | 照 `GorgeDirector`，但没有 t（固定是夜）：`[DefaultExecutionOrder(2200)]`；读 JSON 和 `-nd-tune "<abs>.json"`（`nd.*` 键 + `mat.<材质>.<_Prop>` + `global.<_Name>`，每秒查一次改动）；`Activate()` / `Release()`（存、还：天空盒换 `nd_sky`、雾关、`TimeOfDay.external`、藏白塔、相机远裁面 `nd.camera_far` 7000、阴影距离 `nd.shadow_distance` 500 / 4 级 / 4096、自己的 Volume：Tonemapping None、Bloom（星和月的柔光）、ColorAdjustments 曝光 0）；每帧 `Apply()`：太阳灯 = 月光（方向 = `RootRot × night.moon_dir`，强度、颜色、软影），设 `Gorge.hlsl` 要的全局量（`_GorgeSunDir/Col`、`_GorgeFillDir/Col`、`_GorgeNightKeyCol` 0、`_GorgeSky*`、`_GorgeMoon*`、`_GorgeSkyUp/Side/Down`（对 `NightSky` 的天色在半球上取样算）、`_GorgeShadow`、`_GorgeHazeB.w` = 1（夜的空气）、`_GorgeNightAir`、`_GorgeLayers` = (0, 1, 1, 0)、`_LuluPainterly` 0、`_LuluShadeColor`、`_LuluSunDir`）。**公式照 `GorgeDirector.Apply()` t = 1 的那一支抄**，数从 `desert_scene.json` 的 `night` 来。镜面（§2.2）在 s ≥ `nd.mirror_from_s` 320 开。`Shots(dir, only)`：`-ndshot` 用（下面）。 |
| `Assets/Lulu/Scripts/Chapters/NightDesertSeam.cs` | 放在 `50_NightDesert`：`Start` 和 `SceneManager.sceneLoaded`（峡谷后载入时）里找 `40_Gorge` 的根 `Gorge`，关掉 `floor_07*`–`floor_13*`、`night_ridge_*` 的 Renderer 和 `Bounds/end_front` 的 Collider，记下来，`OnDestroy` 里恢复。设全局 `_NightSkyFrame`（沙漠根的旋转，给天的着色器转方向用）。不改峡谷的任何文件 |
| `Assets/Lulu/Scripts/Chapters/Chapter5NightDesert.cs` | `ChapterScript`，`Id => Chapter.NightDesert`。`Run()`：`NightDesertDirector.Current.Activate()` → `Walk()`〔R01〕（自由走，`Beat = "walk"`，沿 `walk` 的进度给自动通关；s 过 `nd_shots` 各机位时 `BeatShot`）→ `Crest()`〔R02〕（沙漠 s ≥ 333 时镜头混入一个姿态覆盖：Lulu 在画面下方很小、湖占大半，参照 Blender `crest` 机位（俯 7°、24 mm），给足时间（`Tuning.ndCrestHold`），玩家继续往前推就混出）→ `Descent()`〔R03〕→ `End()`〔R04〕（到 `walk` 终点：Lulu 停下（`MoveMode.Scripted` 站定），镜头混到 Blender `lake` 机位那样的平视，〔R04〕之后怎么收还没定，先 `Done = true`、自动通关 `RouteComplete("night desert: the water's edge")`）。`PrepareJumpIn()`（`-chapter 5`）：Lulu 放在 `walk[0]`（峡谷 s 646），朝走线；`JumpInPosition/Yaw`。参数放 `Tuning` 新的一节「Chapter 5 · the night desert」 |
| `Assets/Lulu/Shaders/NightSky.hlsl` | `NSSky(d)`（`sky_colour` 全部：顶、地平线、左侧、月下地平光、天顶压暗、低处、星带光、星云）、`NSStarLayers(d)`、`NSWarm(d)`、`NSMoon(d)`；`d` 是沙漠局部方向（`_NightSkyFrame` 转过来）。Blender 的 `dots()`（Voronoi 圆点，带每点随机数）用 HLSL 的 3D Voronoi 重写 |
| `Assets/Lulu/Shaders/LuluNightSky.shader` | skybox：`NSSky` + 星 + 月；地平线以下取地平线色；镜面相机里（`_WorldSpaceCameraPos.y < _NDWaterY`）星星换成 `WATER_STAR_LOW_FADE` 的淡出、不画月牙（`MOON_IN_WATER` 0） |
| `Assets/Lulu/Shaders/LuluNightGround.shader` | 地面：`NightSand.hlsl`（§5）+ `Gorge.hlsl` 的光、影、天光、夜空气；位置用 UV0（沙漠局部 xz）和 `_NDWorldToLocal` 算出的局部高度；ShadowCaster、DepthOnly、DepthNormals pass |
| `Assets/Lulu/Shaders/LuluNightWater.shader` | 不透明（湖深 1 米、只出暗，不需要透明）：底色 + Fresnel × 0.38 × `_NightReflTex`（屏幕坐标 (1 − u, v)）+ `moon_path()` 的移植（`PATH_*`，碎纹噪声用沙漠局部 xz）+ 夜空气。Water 层 |
| `Assets/Lulu/Shaders/NightCloud.hlsl`、`LuluNightCloud.shader` | §2.1 |
| `Tools/nightdesert/nd_tune.example.json` | builder 写的，全部可调的键和默认值（同 `gorge_tune.example.json`） |
| `GameFlow.cs` 里新加 `NightDesertShot(dir)` | `-ndshot "<abs dir>" [-ndshot-only crest,lake] [-ndshot-size 960x576] [-nd-tune ...]`：载入 `40_Gorge` 和 `50_NightDesert`、设第五章、藏 Lulu，按 JSON 的七个机位（加 `handover`：峡谷 `mouth` 机位分别用峡谷导演 t = 1 和沙漠导演各拍一张）拍图、写 `done.txt`（帧时间、三角形数）、退出。画幅 960×576 = Blender 的 735:441 |

**测试**（加在 `Assets/Lulu/Editor/Tests/LuluTests.cs`）：`NightDesert_JsonReads`；`NightDesert_MoonMatchesTheGorge`（两边月亮的世界方向差 < 0.1°：沙漠 `M · night.moon_dir` 对峡谷 `gorgeM · time.sampled[100].moon.to_moon`）；`NightDesert_WalkStartsAtTheGorgeMouth`（`walk[0]` 离峡谷 s 646 < 0.5 米，走线连续、相邻点 < 3 米）；`NightDesert_WalkEndsByTheWater`（终点离湖岸 8–12 米）；`NightDesert_WalkIsNeverSteep`（走线相邻两点坡度 < 15°，用 JSON 的 `seam_profile` 和 `route.samples`）；`Chapter_KeepsItsNumbers` 不变。

### 4.2 要改的现有文件（不归别的会话的）

| 文件 | 改什么 |
| --- | --- |
| `Tools/blender/ending/scene_night_lake.py` | ① 加 `--export`、`--export-opts` 两个参数，建完场景（`build_clouds` 之后、渲染之前）`if args.export: import export_desert_unity; export_desert_unity.run(globals(), args.export, args.export_opts)`；不带 `--export` 时行为一字不变。② `cloud_material()` 加一个可选参数 `tops_only=None`（"low" / "shore" / "heap" / "streak"）：给了就不建体积，把那个带的 `top`（或 STREAK 的包络）接到 Emission 上返回，供烘焙用。LOOK 一个数都不改 |
| `Assets/Lulu/Scripts/Chapters/GorgeReflection.cs` | §2.2：全局名和深度做成字段（默认值就是现在的行为）。不想碰就新建 `NightMirror.cs` |
| `Assets/Lulu/Scripts/Core/GameFlow.cs` | `Start` 里起 `NightDesertPreload()`（§4.3 第 1 条）；`:42` 删掉「第五章没建好就从第四章开始」，改成：`50_NightDesert` 不在包里才退回第四章；`:63` 跳章时第五章载入 `40_Gorge` + `50_NightDesert`（不载河）；`:68–75` 的 switch 加 `Chapter.NightDesert => FindAnyObjectByType<Chapter5NightDesert>()`；加 `-ndshot` |
| `Assets/Lulu/Scripts/Prototype/Autopilot.cs` | `:426` 的 switch 加 `case Chapter.NightDesert: NightDesert(l); break;`；新方法照 `Gorge(Vector3 l)`（:663）：`c5.Walking` 时 `target = c5.WalkAhead(l, 6f)`；交接那一帧前后各截一张 |
| `Assets/Lulu/Scripts/Core/Tuning.cs` | 新的一节「Chapter 5 · the night desert（R01–R04）」：`ndPreloadGorgeS` 450、`ndHandOverGorgeS` 640（§4.3）、`ndCrestS` 333、`ndCrestHold` 6 秒、`ndEndRadius` 1.5、镜头覆盖的姿态参数 |
| `Assets/Lulu/Scripts/Prototype/ExploreDirector.cs` | `:35` 的分区表加 `("NightDesert", 1600, 2460, …)` |
| `Assets/Lulu/Editor/SceneBuilder.cs` | `BuildAll` 里加 `BuildNightDesert()`（在 `BuildGorge` 之后；它要读峡谷的 JSON） |
| `Docs/TECH_PLAN.md` §3 | 夜沙漠的 z 范围改成实测（§3.2），写明它挂在峡谷局部坐标上 |
| `Docs/GORGE_UNITY.md` | 加一行：s 695 以后的地面行和夜沙脊在第五章载入后由 `NightDesertSeam` 藏掉 |

`BuildTools.GameScenes`、`SpaceStreamer.NightDesert`、`Chapter` 枚举都已经有 `50_NightDesert` / `NightDesert = 5`，不用改。

### 4.3 交棒：`Chapter4Gorge.cs` 一行不改（主管 11-25 定）

第五章自己看 Lulu 的位置和峡谷的进度来预载和开始。难点是 `Chapter4Gorge` 走到走线终点会调 `ReachMouth()`，它会 `Autopilot.RouteComplete(...)`（自动通关随后退出），所以**第五章必须在那之前接棒，并停掉第四章的协程**：

1. **预载**（`50_NightDesert` 还没载入时它里面的脚本跑不了，所以放在常驻场景）：`GameFlow.cs` 在 `Start` 里多起一个协程 `NightDesertPreload()`：每 0.5 秒看一次，`G.chapter == Chapter.Gorge && GorgeDirector.Current != null && GorgeDirector.Current.MaxS >= Tuning.I.ndPreloadGorgeS`（默认 450，峡谷口前约 200 米 ≈ 2 分钟）就 `G.streamer.Load(SpaceStreamer.NightDesert)`，然后结束。`-chapter 4` 跳进来、`-gorgeshot` 时一样适用（`-gorgeshot` 不需要，可以跳过）。
2. **接棒**：`Chapter5NightDesert.Update()`（在 `50_NightDesert` 里）：`!Running && G.chapter == Chapter.Gorge`，找 `Chapter4Gorge c4`，`c4.Walking && GorgeDirector.Current.MaxS >= Tuning.I.ndHandOverGorgeS`（默认 640；第四章的走线终点是 s 650 减 `gorgeMouthRadius` 3 = 647，所以 640 一定在 `ReachMouth` 之前）就：`c4.StopAllCoroutines()`（`MonoBehaviour` 的公开方法，不用改那个文件；第四章的 `Update` 只剩拍站点图和 `boat.SyncRower`，无害），然后 `Begin()`。`Begin()` 设 `Game.chapter = NightDesert`，峡谷导演同一帧放手、沙漠导演接手（§3.5）。
3. 第四章的 `Done` 留 false、`Running` 留 true；没有任何代码读第四章的 `Done` 来推进流程（`GameFlow` 只在开始时 `Begin` 一次），所以这样留着没有副作用。第二阶段要 grep 一遍 `\.Done` 确认。
4. 没有 `50_NightDesert`（场景没建、或不在包里）时，上面两步都不发生，第四章照旧走到 `ReachMouth` 结束。
5. 自动通关：`Autopilot` 的第五章分支（§4.2）在 `G.chapter == NightDesert` 后接着跟第五章的走线；`gorge_mouth` 那张 BeatShot 不会再拍（`ReachMouth` 不跑了），由第五章在接棒时补拍一张 `nd_handover`。

（`Tuning` 里两个数：`ndPreloadGorgeS` 450、`ndHandOverGorgeS` 640，替代上一版的 `ndPreloadBeforeMouth`。）

另外留给管峡谷的（不是第一版必需）：`LuluGorgeSky.shader` 夜里画 `NightSky.hlsl` 的星、`GorgeDirector` 的 `gorge.stars_k` 设 0（§3.5，消掉星星在峡谷口的跳）。

---

## 5. `NightSand.hlsl` 之外夜沙漠还要的东西

`NightSand.hlsl`（另一个 agent 写的，沙纹、月光明暗、闪粒）还没进仓库，下面按 Blender 的 `ground_material()` + `sand_surface()` 列全，写的时候对一遍它有没有：

**接口上要的**
1. **函数吃「位置 + 权重」，不自己读峡谷的数据**：位置用调用者给的局部坐标（峡谷给峡谷局部、沙漠给沙漠局部，Blender 的噪声和风纹方向都是在各自的世界坐标里定的：`SAND_RIPPLE_DIR` 70° 是沙漠局部的方向），风纹 / 闪粒的强度当参数（峡谷用 `ripk`、`glit` 按 s 的权重，沙漠恒为 1）。不要在里面写死 `_GorgeWorldToLocal` 或顶点色通道。
2. 月亮方向、视线方向用世界的（光照），纹理用局部的，函数参数里分开。
3. 一个「镜面相机里走便宜分支」的开关（不画碎点、闪粒、亮线：Blender 里它们只给相机光线）。

**画面上要的（Blender 有、它可能没有的）**
4. **两层风纹**：细纹 0.55 米（10–45 米淡出）+ 宽纹 2.6 米（15–40 米淡入、150–380 米淡出），各自方向（70°、58°）、`SAND_RIPPLE_WAVY`、**`SAND_RIPPLE_CONTOUR` 1.6（纹顺着坡的等高线弯：要高度）**、不规则 `SAND_RIPPLE_IRREG`（第二道短的扭 + 沿线断开）、45 米的大块出没 `SAND_RIPPLE_PATCH_*`。
5. 沙粒凹凸 `SAND_GRAIN`（60/米，3–30 米淡出）。
6. 朝月柔光 `SAND_SHINE`（半角向量，pow 40，只在朝月的面上）。
7. 三层闪粒 `GLITTER_LAYERS`（每层：每米几粒、亮度、四个距离：淡入起、满、满到、没）、`GLITTER_SPREAD` 0.7、`GLITTER_POW` 120、`GLITTER_SIZE` 0.3。
8. **两层碎点 `SPARK*`**（和闪粒不是一回事：柔的圆点，在比平地更朝月的坡上 + 离相机 6.5 米内的一条，6–24 米淡出；第二层 6/米，14–220 米）。
9. **坡顶剪影上的细亮线 `GROUND_RIM`**（掠射角的 facing，只在坡上不在平地，8–20 米内不画）。
10. 地的颜色：两色大斑（噪声 0.09/米、3 层，ramp 0.38–0.65，× 0.6）、`GROUND_PURPLE` 0.25 往紫偏（`violet()`）、`shore` 压暗 0.85。
11. Principled 的 sheen 0.2（掠射角提亮，tint (0.45, 0.55, 1.0)）。
12. 空气的**低处浓**：`FOG_LOW` 0.5、`FOG_BASE` 2、`FOG_HEIGHT` 40（`Gorge.hlsl` 夜里的空气没有高度项，要补；可以加在 `NightSand` 或 `LuluNightGround` 里）。
13. 月光是 14° 的软影：`GZShadow` 的 `_GorgeShadow` 软度要调大，或者在地面着色器里多取几个点。

---

## 6. 风险、要跑什么、三角形和帧时间

### 6.1 要跑 Blender 的（都是导出，不是渲染）

1. `bash Tools/cli/blender.sh --python "<abs>/Tools/blender/ending/scene_night_lake.py" -- --out "<abs>/Logs/previews/ending" --shots "" --export "D:/harvard/ADV 9672/w12-lulu/04_script/blender_ending/unity_export" [--export-opts join_s=760,band=80,bake=2048]`
   - 搭场景：地面 55 万个点逐个调纯 Python 的 `height()`（估 1–3 分钟），云图 768² 的 numpy（几秒）；导出：重算地面 + 接缝 BVH（再 1–3 分钟）、FBX 约 50–80 MB、四次 2048² 的 Emission 烘焙（GPU，各几秒到几十秒）。**算「批量导出」，按磁盘负载的规矩排队，开始前先清 `Logs\`**。
   - 先加 `--export-opts trial=1`（地面格子放大 4 倍、烘焙 512²）试一遍，几十秒，输出到 `Logs\`。
2. `check_desert_export.py`：读回 + 几张检查图（EEVEE，十张以内）。

### 6.2 要跑 Unity 的

编译 → 测试 → `BuildNightDesertOnly`（导入 FBX 和 EXR、搭场景）→ 出包 → `-ndshot` 七个机位 + 交接两张，和 Blender 的 `current_*` 并排 → 自动通关 `-chapter 5` 和从 `-chapter 4` 一路走到水边（两次都要 `route complete`）。每一步一次只跑一个 Unity。

### 6.3 三角形和帧时间（估的，没量）

- **几何不是问题**：地面 110 万三角形 + 湖 512 + 云盒 12，**没有任何道具**（Blender 的沙漠一个资产都没放；峡谷卡的是 1751 个各 2.4 万面、各自一次 draw call 的道具，这里没有这个问题）。主相机 + 4 级阴影 + 镜面 ≈ 600–700 万三角形 / 帧、约 50 次 draw call，4080 上 1–2 ms。远处的格子本来就粗（30 米），不用另做 LOD。
- **像素是要盯的**：地面着色器（两层风纹、三层 3D Voronoi 闪粒、两层碎点、色斑 fbm、软影）铺满半个屏幕，估 2–4 ms；云的步进全分辨率估 2–5 ms（超过 2.5 就改半分辨率）；镜面（0.75 分辨率、只在看得到湖时开、地面走便宜分支）估 1–3 ms。**合计估 8–14 ms**，和峡谷修完后差不多（10.7–14.6）。
- 量法照峡谷 §8e：`-ndshot` 的 `done.txt` 写每个机位的帧时间；做一个 `-ndperf` 变体文件（关云 / 关镜面 / 关闪粒 / 半分辨率）。
- 峡谷在身后不卸：视锥剔掉了主相机，但阴影级联可能还画它的岩壁（133 万三角形），量一下；多于 2 ms 就按 §3.5 卸。

### 6.4 风险和拿不准的地方

1. **云的观感**（最大的风险）：烘焙保证了「哪里有云、多高、什么形」，但 Blender 的 Cycles 体积散射在 Unity 里是单次散射的近似，「月光照亮的顶、深蓝的腹、对着月亮的银边」要看着调；调不出来退到卡片（§2.1 退路），代价是视差。
2. **接缝**（第二大）：渐变带里地是「新」的，Blender 里没人看过；峡谷口那张批准的图（`mouth` 机位）里门外的沙丘是峡谷自己的第 07 行以后 + 夜沙脊，换成沙漠的地以后门外的样子会变。要拿 `-ndshot` 的 `handover` 和 Blender 的 `current_mouth` 比，不像就调 `join_s`、`band`，或者沙漠在门外那一片再加一两座手摆的沙丘（`DUNES_OVER`，会动到批准的沙漠，属于先问）。
3. **星星在峡谷口跳**：§3.5，第一版接受，要消掉得动峡谷的天空着色器。
4. **补光和天的左侧压暗转 14°**：估计看不出，看出来就插值。
5. **噪声对不上 Blender**：星星、闪粒、碎点、风纹的「哪一颗在哪」都会和批准的图不同，规律一样。天上的星最容易被 Roma 看出来（「左上那团暖橘色」的位置是方向函数，不变；每颗星的位置会变）。
6. **时长**：第五章走线 ≈ 峡谷 s 646→760 的 115 米 + 沙漠 403 米 ≈ 520 米，`walkSpeed` 1.6 米/秒 ≈ **5.4 分钟**；叙事 0.10 写的是约 4 分钟（〔R01〕2 + 〔R03〕1 + 脊顶）。超了 1 分多，按 §3 记下来、提怎么调（`join_s` 720 能省 40 米；或者沙漠路线的前段走快些），不自己砍。
7. **地面的生成速度**：55 万个点的纯 Python 高度函数，导出要再算一遍（加接缝）。慢就用 numpy 向量化 `Desert.height`（只是加速，结果不变，要和原函数逐点比）。
8. **`night_desert.blend` 不是最新的**：导出一律从脚本重建，不打开那个 `.blend`。
9. **EXR 导入**：Unity 默认会压缩 HDR 贴图（BC6H），高度会坏；`NightDesertImport` 一定要设成不压缩。另外 `cloud_tops.exr` 是新的二进制类型，`.gitattributes` 里先确认 `*.exr` 走 LFS。
10. **Boot 的太阳灯被两个导演先后接管**：交接那一帧的顺序靠 `DefaultExecutionOrder`（2100 → 2200），要用自动通关的前后两张截图证明没有白一帧。
11. **〔R04〕之后怎么收没定**（片名、名单、停多久）：第一版到水边站定、镜头平视湖、自动通关结束。

### 6.5 照着做的顺序

1. Blender：改 `scene_night_lake.py`（两个参数 + `tops_only`）、写 `export_desert_unity.py`、`check_desert_export.py`；试跑 `trial=1`；正式导出；看检查图（俯视、剖面、受光几何），剖面上没有 > 15° 的段。
2. Unity 骨架：`NightDesertData.cs`、`SceneBuilder.NightDesert.cs`（先只放地面、水、碰撞体、墙，材质先用 `Lulu/GorgeGround` 顶着）、`NightDesertSeam.cs`、`Chapter5NightDesert.cs`、`GameFlow`、`Autopilot`、`Tuning`、测试。出包，`-chapter 5` 和 `-chapter 4` 两次自动通关都走到水边（接棒按 §4.3，不改 `Chapter4Gorge`）。
3. 天和光：`NightSky.hlsl`、`LuluNightSky.shader`、`NightDesertDirector`；`-ndshot` 七个机位和 Blender 并排（先看构图、月亮位置、明暗大关系）。
4. 地面：`LuluNightGround.shader` 接 `NightSand.hlsl`，补 §5 缺的。
5. 水和镜面：`GorgeReflection` 的三个字段（或 `NightMirror`）、`LuluNightWater.shader`。
6. 云：`LuluNightCloud.shader`，量帧时间。
7. 镜头：〔R02〕脊顶和〔R04〕水边的两个姿态覆盖。
8. 主管调：每一步的截图和 `Docs/shots/ending/current_*.png` 并排，按 TASTE 自评。

### 6.6 需要主管定的（11-25 已定）

1. `join_s` = 760。
2. 星星：第一版接受跳变。`NightSky.hlsl` 里的四层星写成独立函数 `NSStarLayers(float3 dirDesertFrame)`、暖星团 `NSWarm(d)`，只依赖它自己的参数（`_NSStar*` 常量 / 材质属性）和传入的方向，不读任何 `_Gorge*` 或沙漠导演的全局量，`LuluGorgeSky` 可以直接 include 复用；接入由主管做。
3. 时长照做，记在 §6.7。
4. 云先上步进（未改）。
5. 镜面：给 `GorgeReflection.cs` 加字段（第二阶段）。
6. `Chapter4Gorge.cs` 不改（§4.3）。

### 6.7 已知偏差

- **第五章时长**：走线 ≈ 峡谷 s 646→760 的约 115 米 + 沙漠 s 0→403.5，共约 520 米；`walkSpeed` 1.6 米/秒 ≈ 5.4 分钟。叙事 0.10 写的是约 4 分钟。超了约 1.4 分钟，主管 11-25 定先照做，不为它收 `join_s`；第二阶段自动通关量出实际时长后补在这里。导出量出的走线长度是 523.3 米。
- **走线坡度**（第一阶段导出量出的，`nightdesert_scene.json` `walk.over_15deg`）：接缝和起点一带都在 15° 以下；超过 15° 的只有翻脊那两段，都是批准的 Blender 地形本来的样子：上坡（走线 361–425 米，沙漠 s≈250–315）最陡 22.9°，下坡是脊顶背水那一面（走线 451–503 米）最陡 **35.7°**（`RIM_POW` 2.2 有意做成「从脊顶往下脚下一空」）。第二阶段要确认 Lulu 的控制器能走下 36° 的坡（坡度上限、贴地），镜头在这一段不抖；不行就先问主管，不改地形。

### 6.8 第一阶段（Blender 导出）做完的（2026-11-25）

- 脚本：`Tools/blender/nightdesert/export_nightdesert.py`（导出）、`check_nightdesert_export.py`（读回）、`nd_lib.py`（两者共用；借 `ending/scene_night_lake.py` 的 LOOK 和函数、`gorge/check_gorge_export.py` 的 FBX 读取器，都只读、不运行它们的模块层）。没改 `scene_night_lake.py`：云的四个顶高是从 `cloud_material()` 建出的节点树里按结构找到对应的节点再烘的（§4.2 里打算加的 `tops_only` 参数不需要了）。
- 产物：`Assets/Art/NightDesert/nightdesert_ground.fbx`（12 块，88.4 万三角形，35.8 MB）、`nightdesert_water.fbx`、`nightdesert_collider.fbx`（3 万三角形）、`cloud_tops.exr`（2048²，半精度，4.0 MB）、`cloud_map.exr`（768²，1.2 MB）；`Assets/Lulu/Resources/NightDesert/nightdesert_scene.json`。和 §4.1 的差别：文件名前缀是 `nightdesert_`；多了 `cloud_map.exr`（Blender 的 cloud_map 加一个 `clear` 通道）；接缝后面（峡谷那一侧）的云已经在导出时去掉。
- 接缝核对（读回导出的 FBX，对峡谷导出的地面，十个点）：接缝前 1 米平均 −0.052 米（设计 −0.05），接缝后 0.5 米平均 +0.003、最大 0.011 米。

---

## 7. 实际做成的样子（2026-11-25，第二阶段）

### 7.1 文件

| 文件 | 干什么 |
| --- | --- |
| `Assets/Lulu/Editor/SceneBuilder.NightDesert.cs` | `BuildNightDesertOnly()`（batch）/ 菜单 `Lulu/Build/50 Night Desert`。读两份 JSON，根 `NightDesert` 放在 `NightDesertAnchor.Matrix`，建四个材质（初值全从 JSON）、三个 FBX、云盒、隐形墙，挂导演、接缝、第五章；写 `Tools/nightdesert/nd_tune.example.json` |
| `Assets/Lulu/Editor/NightDesertImport.cs` | `Assets/Art/NightDesert` 的导入规则：FBX 同峡谷；两张 EXR 线性、不压缩、Standalone RGBAHalf、无 mipmap、Clamp |
| `Assets/Lulu/Scripts/Chapters/NightDesertData.cs` | `NightDesertAnchor`（world = GorgeAnchor.Matrix · TRS(anchor.t, yaw)）、`NightDesertRoute`（沙漠 s）、`NightDesertWalk`（第五章走线，世界坐标）、`NightSkyCpu`（天色在 CPU 上算，给天光） |
| `Assets/Lulu/Scripts/Chapters/NightDesertDirector.cs` | 光、天、空气、镜面、`-ndshot`、`-ndperf`、`-nd-tune`（下面 7.2、7.3） |
| `Assets/Lulu/Scripts/Chapters/Chapter5NightDesert.cs` | 第五章：自己接棒（峡谷 s ≥ 640 时停掉第四章的协程再 Begin）、〔R01〕走、〔R02〕脊顶镜头（拉远拉高、俯 7°、至少停 6 秒、走出 6 米后放开）、〔R04〕水边站定、镜头平视，打一行日志（之后怎么收没定） |
| `Assets/Lulu/Scripts/Chapters/NightDesertLoader.cs` | 常驻（`RuntimeInitializeOnLoadMethod`）：第四章、峡谷 s ≥ 450 时预载 `50_NightDesert` |
| `Assets/Lulu/Scripts/Chapters/NightDesertSeam.cs` | 沙漠载入时藏峡谷 `floor_07*–13*`、`night_ridge_*`，关 `Bounds/end_front`；第五章时藏峡谷的云片；卸载时还原。峡谷的文件没改 |
| `Assets/Lulu/Shaders/NightSky.hlsl` | 天色 `NKSkyColour`、四层星和暖星团 `NKStarField`、月牙 `NKMoon`；不读全局量（结构体 `NKSky`、`NKStars`），`LuluGorgeSky` 可以直接 include 复用（方向用沙漠的 Blender 帧：x 右、y 前、z 上） |
| `Assets/Lulu/Shaders/NightDesert.hlsl` | 沙漠的全局量（`_NDWorldToLocal`、`_NDAir*`、`_NDWaterY`、`_NightReflOn`）、`NDAir`（FOG_* 含低处浓） |
| `Assets/Lulu/Shaders/LuluNightDesertGround.shader` | `Lulu/NightDesertGround`：两色大斑偏紫 + 水边压暗 + `NightSand.hlsl`（沙纹、沙粒、柔光、闪粒、碎点、亮线、掠射 sheen）+ `Gorge.hlsl` 的月光、影、补光、天光 + `NDAir` |
| `Assets/Lulu/Shaders/LuluNightDesertSky.shader` | `Lulu/NightDesertSky`：天空盒；镜面相机（在水面下）里星星按 WATER_STAR_LOW_FADE、不画月牙 |
| `Assets/Lulu/Shaders/LuluNightDesertWater.shader` | `Lulu/NightDesertWater`：WATER_COLOUR × 光 + Fresnel × WATER_REFLECT × 平面镜（无镜时天色）+ 月光路（`moon_path()` 移植） |
| `Assets/Lulu/Shaders/LuluNightDesertCloud.shader` | `Lulu/NightDesertCloud`：云盒从里面画，按烘好的四个顶高步进到场景深度；单次散射 + 朝月 4 步透过率 + HG 前向散射 + 补光 + 天光 + 自发光 + 吸收 |
| 改：`GorgeReflection.cs` | 加 `Configure(texName, onName, depth)`；峡谷那份不调用，行为不变 |
| 改：`GameFlow.cs` | `-ndshot`；`-chapter 5` 直接进第五章（载峡谷 + 沙漠） |
| 改：`Autopilot.cs` | 第五章的走法（沿走线往前 6 米）；每 5 秒记一次位置和是否着地；分段帧率也记沙漠 s |
| 改：`LuluTests.cs` | `NightDesert_JsonReads`、`_MoonMatchesTheGorge`、`_WalkStartsAtTheGorgeMouth`、`_WalkEndsByTheWater` |

### 7.2 命令

```
# 重建场景（改了 SceneBuilder.NightDesert 或导出以后）
bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.SceneBuilder.BuildNightDesertOnly -logFile "<abs>/Logs/nd_scene.log"
# 拍图：7 个 Blender 机位 + handover_fwd / handover_back（接缝处往前、往回），960×576 = Blender 的 735:441
Builds/Lulu/Lulu.exe -ndshot "<abs>/Logs/ndshot_N" [-ndshot-only crest,lake,handover] [-ndshot-size 960x576] [-nd-tune "<abs>/Tools/nightdesert/nd_tune.json"] [-ndperf]
#   -ndperf：每站再量四个变体（关云、关镜面、关影子、藏峡谷）各 60 帧，写进 done.txt
# 只玩第五章
Builds/Lulu/Lulu.exe -chapter 5 [-nd-tune ...]
```

调参文件 `-nd-tune`：平的 `{"键": 值}`，可写 `nd.*`（导演的键）、`mat.<材质>.<属性>`（材质 `nd_ground`、`nd_water`、`nd_sky`、`nd_cloud`）、`global.<名>`，以及 JSON 里的任何键（展平：`night.moon.strength`）。全部键和默认值在 `Tools/nightdesert/nd_tune.example.json`。我现在的 `Tools/nightdesert/nd_tune.json` 只有一行：`_NSMaster` 1（Blender 的闪粒、碎点强度；峡谷用的是收着的 0.4 / 0.35）。

### 7.3 导演的键（`nd.*`）

月光 `nd.moon_k`、Lulu 身上的灯 `nd.light_k`、补光 `nd.fill_k`、天光 `nd.sky_k`、地面向上的反光 `nd.ground_k`；影子 `nd.shadow_distance` 600、`_cascades` 4、`_split`、`_res` 4096、`_strength`、`_offset`、`_soft` 0.6 米（月光 14° 的软影）、`_taps` 6；曝光 `nd.exposure`、色调 `nd.tonemap` 0（Standard）、`nd.bloom`（强度 0.6、阈值 0.9、扩散 0.5：星星和月亮的柔光）；远裁面 `nd.camera_far` 7000；镜面 `nd.refl`、`_res` 0.6、`_shadows` 0、`_clip`、`nd.mirror_from_s` 300（沙漠 s 300 以后才开）；空气 `nd.air_k`；云 `nd.clouds`；Lulu 的暗面 `nd.lulu_shade_k`；TimeOfDay 的星星粒子 `nd.stars_particles` 0；峡谷天空里月晕 `nd.moon_glow`。

### 7.4 材质参数

- `nd_ground`（`Lulu/NightDesertGround`）：`_Ground1/2` 两色（已偏紫）、`_Patch` 斑的多少、`_PatchScale` 斑的尺度、`_ShoreDark` 水边多暗；`_NS*` 全是 `NightSand.hlsl` 的（含义同 `GORGE_UNITY.md` §8f），`_NSMaster` 是克制（x 柔光 + 闪粒，y 碎点，z 亮线，w 掠射 sheen；1 = Blender）；`_Wrap`、`_ShadowK`、`_Bright`、`_Air`；`_Debug` 1 顶点色、2 只看光、3 月影、4 法线、5 起伏后的法线、6 只看闪光、7 不加空气。
- `nd_sky`（`Lulu/NightDesertSky`）：`_NKLayerA/B0..3`（四层星：每层格数、密度、半径、大小幂、亮度、贴星带的程度、暖色比例）、`_NKStarColour`、`_NKStarBright`、`_NKWarmTint`、`_NKClumps`（星团、尺度、近地平线淡出）、`_NKWarm/_NKWarm2/_NKWarmSize/_NKWarmColour`（左上暖橘色那一团）、`_NKWater`（水里的星）、`_NKMoon/_NKMoon2/_NKMoonColour`（月牙）、`_SkyK/_StarK/_MoonK`。天色本身不在材质里，在导演的 `_NDSky*` 全局量（来自 JSON `sky.*`）。
- `nd_water`（`Lulu/NightDesertWater`）：`_WaterColour`、`_Reflect`（WATER_REFLECT 0.38）、`_MirrorK`、`_GlintColour`、`_PathA/B/C/Fill`（月光路的 PATH_*）、`_Moon`（月亮方位、仰角）、`_PathK`、`_Air`。
- `nd_cloud`（`Lulu/NightDesertCloud`）：`_Low/_Shore/_Heap`（密度、上沿软度、鼓包尺度、鼓包幅度）、`_Streak`、`_Inner`（内部团块、尺度、总量）、`_Lit` 散射色、`_Glow` 自发光、`_K`（自发光倍数、吸收、前向散射、天光份额）、`_March`（步数、第一步、每步放大、最远）、`_StepSoft`（上沿至少按步长的多少软化：消掉一层层的台阶）、`_LightMarch`（朝月几步、步长、月光倍数、自发光倍数）。

### 7.5 检查的结果（2026-11-25）

- 编译 0 错；`BuildNightDesertOnly` 建出 `50_NightDesert`；出包 0 错（1666 MB）；EditMode 测试 39/39 过（新增四条）。
- `-ndshot`（`Logs/ndshot_03`，960×576）七个机位 + `handover_fwd` / `handover_back`；拷到 `Docs/shots/ending/current_game_*.png`。
- 帧时间（`Logs/ndshot_04_1376`，1376×768，静帧）：start 13.2（第一站，含着色器首次编译的热身）、mid1 6.3、mid2 6.1、crest 10.6、descent 10.1、lake 9.4、back 5.7、handover 7.0 / 6.9 ms。`-ndperf`（960×576）：关云省 1.3–2.2 ms，关镜面省 0.5–1 ms，藏峡谷省 1 ms 左右。
- 自动通关 `Logs/run_20261125_nightdesert2`（`-chapter 4`）：峡谷 s 452 预载、s 640 交棒、一路走到水边，`route complete (night desert: the water's edge (R04))`，没有 STUCK / ERROR / Exception / Fail；第五章 5.48 分钟（游戏时间）；分段帧率 138–321 fps。脊顶背水那面 36° 的下坡走下来了，一直着地。
- 第一次自动通关（`Logs/run_20261125_nightdesert1`）卡过一次：峡谷自己的 floor_collider 在 s 664 的走线上有一个 1 米高的尖（减面造成；第四章从没走到过那里）。修法在沙漠这边：沙漠的碰撞体带上峡谷 s 600 到接缝的**渲染地面**（精确），第五章时 `NightDesertSeam` 关掉峡谷的碰撞体。另一处修过的：第五章 `Run()` 里提前调 `Activate()`，会让峡谷导演随后的 `Release()` 把 TimeOfDay 的白天天空放回来（第一次的截图天是浅色卡通云），改成只由导演的 `LateUpdate` 接手。

### 7.6 没做 / 已知的

- 地面的闪粒：Blender 128 采样把亚像素的闪粒平均成一片细碎的亮；Unity 里 `NightSand.hlsl` 让小于两像素的颗粒淡出，所以中景（10–40 米）朝月的柔光读成一块平滑的亮斑（`current_game_mid1.png` 右下），细碎感不如 Blender。没改 `NightSand.hlsl`。
- 镜面：远处倒影的边上有一级级的横纹（0.6 分辨率的镜面纹理 + 云的步进），`nd.refl_res` 调高能减轻。
- 云：形和位置对上了，光是单次散射的近似；对岸那条低云带比 Blender 略亮、略硬。全部参数在 `nd_cloud`。
- 星星在峡谷口那一刻会从 TimeOfDay 的粒子换成沙漠的四层星（主管已接受；`NightSky.hlsl` 的 `NKStarField` 可给 `LuluGorgeSky` 复用）。
- 回头看峡谷（`handover_back`）有几块崖面是偏暖的米色，是峡谷自己的岩石在 t = 1 的颜色，Blender 从没拍过这个方向。
- 〔R04〕到水边后只打一行日志；收尾没定。

### 7.7 第三轮：沙、倒影、硬边（2026-11-25，主管退回三处）

- **沙读成湿地板**：原因是 `NightSand.NSMoonGlints` 让小于两像素的闪粒和碎点淡出成零，中景只剩解析的一整块柔光。新加 `NSMoonGlintsAgg`（峡谷仍调旧的 `NSMoonGlints`，一行没变）：每层格子在一格小于 `agg.y`² 像素时按 2 的幂变粗（世界坐标锚定、相邻两级混合），一格代表 4^级 粒沙，光瓣放宽、亮度同比降低，平均亮度保持 Blender 的；每粒画成屏幕上的圆点（用屏幕到地面的雅可比逆矩阵量像素距离，不再是掠射角下的横向长划）；柔光按最细一层闪粒的格子逐面元倾斜法线，被打碎。材质 `nd_ground._NSAgg` (1, 2, 0.25, 1)。沙纹成片消失：我们的斑块噪声和 Blender 的不是一张，start 机位前正好是一块空的，`_NSRippleK.x` 取 Blender 的 0.55 倍（处处有纹，斑块里更满）。
- **倒影里一级级的横纹**：不是镜面分辨率，也不是斜裁面（关掉、加 MSAA 都没变）。关云后横纹消失，所以在云上：主相机看远处水面时，光线穿过贴在对岸水面上的那条低云带，步进到场景深度为止，最后一步被整步丢掉，每行像素丢的不一样，就成了台阶。改成最后一步只积分到深度为止（`seg = min(dt, t1 − t)`，取步中点采样）；镜面相机里不用深度图（不是它自己的视角），改为在地面高度图上判断遮挡，同样按插值截断。云的逐像素抖动也去掉了（`_Jitter` 0；有 `_StepSoft` 以后层面本来就是软的，抖动只会读成点状花纹）。顺带加了 `nd.refl_oblique`（默认 0）、`nd.refl_msaa`（默认 1）、`nd.refl_blur`（水的粗糙度，6 点采样）。
- **start 正中偏左的竖直硬边**：是左边沙丘投在谷底的月影边。URP 的阴影图 + 0.6 米的 PCF 太硬，Blender 的月亮灯是 14°，离投影物 50 米处半影有十几米。地面改为在最终地面的高度图（`cloud_map.exr` R 通道，导出时写入，接缝后面为 −100）上朝月亮步进，按经典软高度场阴影（`k = 1 / tan(7°)`）算半影，随离投影物的距离变宽；URP 阴影图只在离镜头 15–30 米内起作用（Lulu 自己的影子、峡谷的岩壁）。材质 `_TerrainShadow`、`_ShadowNear`、`_Map`、`_Rect`。
- 峡谷回归（`Logs/gorgeshot_120` 对 `gorgeshot_118`，同一调参文件）：sink 平均差 0.004/255；mouth 平均差 3.5/255，差别全在门外：夜沙漠已经被预载，门外看到的是沙漠自己的地和云（以前是峡谷自己做的沙丘和夜沙脊），峡谷的沙和岩壁没变。
- 帧时间（`Logs/ndshot_07_1376`，1376×768）：start 12.6（第一站，含热身）、mid1 6.9、mid2 6.1、crest 11.6、descent 11.2、lake 10.5、back 6.0、handover 7.0 / 6.9 ms。

### 7.8 第四轮：下坡镜头陷进沙里；沙对走路有反应（2026-11-25）

**镜头（Roma：「下坡那段主要是它的镜头会陷到那个场景里面去」，按要求办）**
- 原因：`LuluCamera` 只对碰撞体做球形扫描。沙漠的碰撞体是 3 万面的走廊简化网格，凸的坡顶处比画出来的地低到 1 米；36° 的背风坡上，Lulu 身后的坡比镜头高，镜头被碰撞体拉近后贴着碰撞体走（离碰撞体 0.2 米），离画出来的沙更近，近裁面切进沙里，画面底下是一条沙的切面。坡顶的定格镜头（`Chapter5NightDesert.crestPose`：身后 14 米、高 6 米、方向固定）在她往下走的那几米里整个钻到坡顶里面（修前最低 −2.2 米）。复现：`-ndshot-seq down`，修前 `Logs/ndshot_09_before`（`nd.cam_ground 0`），修后 `Logs/ndshot_09_after`（另有 `up/`、`seam/`）。
- 做法：`LuluCamera` 加两个可选的钩子，平时都是 null，null 时这台镜头的代码路径和以前完全一样（`groundLift` 归零，pose 原样返回；碰撞循环多一个 null 判断）。只在 `NightDesertDirector` 接管灯光时（第五章）挂上，`Release()` 摘掉，所以其他章节不受影响。
  - `groundHeight`（世界坐标下某点的地面高度）：最终镜头姿态（焦点和覆盖都混完以后）以及镜头到 Lulu 肩部连线上的四个点都要在地面以上留 `groundMargin`（连线上按比例），不够就把镜头抬起来；抬的量平滑跟随（被地顶起时 10/s，放下时 2.5/s，不颠），镜头本身则硬性不低于地面 + margin（地面是双线性插值的高度图，连续，不会跳）。抬起后镜头保持原来的俯仰（湖在画面里的位置不变），只在 Lulu 的肩部低于画面中心 `groundMaxBelow`（12°）以上时才往下压，所以她一直在画面里。
  - `collisionIgnore`：这个 transform 下的碰撞体不再把镜头拉近（沙漠自己的地由上一条管，平滑）。峡谷的岩壁仍然照常挡镜头。
  - 地面高度 `NightDesertDirector.GroundY`：`cloud_map.exr` R 通道（最终地面，6.8 米一格，双线性；导入改成 CPU 可读，`NightDesertImport` 版本 2）和第 8 层碰撞体向下射线取高的那个。
- 参数：`nd.cam_ground`（1 开 / 0 关）、`nd.cam_margin`（0.8 米，最多抬 10 米）、`nd.cam_rate`（10, 2.5 /s）、`nd.cam_frame`（12°）。
- 结果（`done.txt` 里逐帧统计，GroundY 计）：下坡镜头离地最低 0.80 米、近裁面下角最低 0.78 米（修前 −2.19 / −2.20）；上坡 0.80 / 0.78；峡谷口 1.19 / 1.15。单帧最大位移：上坡 0.047 米、峡谷口 0.052 米、下坡 0.21 米（坡顶定格镜头混入时，截图那一帧的长帧）。

**沙对走路有反应（Roma：「走动的时候，它可以稍微的有一些凹陷……让它变得更生动」，当作建议采纳）**
- 现有系统：`GreenTrail`（第一章的草粒子）、`HallTracks`（音乐厅的光轨）、`LuluFootsteps`（脚步声），没有能用的，新写。小狗第五章不在（`Run()` 里关掉），没有爪印。
- (a) 脚印：`NightSandTrail.cs`（导演物体上，只在接管时工作）听 `LuluController.Footstep`，每一步往一张跟着 Lulu 走的纹理（64 米见方，2048²，3 厘米一格，沙漠本地 x z；Lulu 离中心六分之一时整张平移，`Hidden/Lulu/NightSandTrail` 的 Shift 通道）里按一个脚印：R 凹坑、G 坑边被挤起的沙（坡上下坡那边更多，脚印往下坡拖长一点）、B 被踩平的一圈。每 0.25 秒整张减 `0.25 / nd.trail_fill`（150 秒填平，一分钟时还清楚）。地面着色器 `NightSand.hlsl NSTrail` 五次采样得到高度的斜率去转法线（真光：坑的远壁受月光，近壁在影里），踩过的地方沙纹抹平、闪粒熄掉（闪粒远大于 1，减半在屏幕上不变，所以按踩的程度直接熄掉），读成一串暗而钝的脚印。
- (b) 陡坡上带下一点沙：坡度过 20°（34° 满）每一步放一团，2.6 m/s 起速往下坡滑、逐渐停，2.6 秒消失，半径 0.4→1.1 米，最多 6 团（`_NDSlide*` 全局数组，`NSSlides`）：头部稍亮（翻起的沙对着月亮），整团闪粒熄掉、沙纹抹平；走过的地方在纹理里留一道浅而平的痕。都是色团，没有粒子。
- (c) 风：`NSWindDrift`，26 米大小的低频明暗顺着沙纹方向（70°）以 1.4 m/s 移动，颜色 ±4.5%，盖掉 30% 的闪粒，沙纹软 15%。默认很轻：`flat` 定格 9 秒前后的格子亮度变化 0–5%，左右不一致（在动），肉眼要并排才看得出。
- 三个函数都是 `NightSand.hlsl` 末尾新加的，各有开关，峡谷的地面不调用，没变。
- 参数：材质 `nd_ground._NSTrail`（开、坑深 0.045 米、坑边 0.4、40 米内显示）、`_NSTrailLook`（抹纹 0.85、熄闪粒 1、坑变暗 0）、`_NSSlideK`（开、头部亮 0.5、抹纹 0.8、熄闪粒 1）、`_NSWind`（开、方向 = SAND_RIPPLE_DIR、1.4 m/s、26 米）、`_NSDrift`（±0.045、变形 0.04/s、抹纹 0.15、盖闪粒 0.3）；导演 `nd.trail`、`nd.trail_window`、`nd.trail_fill`、`nd.trail_foot`（半长 0.12、半宽 0.08、左右 0.1、坑边 0.8）、`nd.trail_dent`、`nd.slide`、`nd.slide_motion`、`nd.slide_streak`。调试：`mat.nd_ground._Debug` 8 用假色看脚印和滑沙。
- 序列：`Logs/ndshot_10_seq/flat`、`Logs/ndshot_10_seq/steep`（`-ndshot-seq flat|steep`：镜头转到侧后方看她留下的东西，走完再定格几张）。
- 帧时间（960×576，同一调参）：start 12.8、mid1 7.3、mid2 6.4、crest 12.7、descent 12.2、lake 11.5、back 7.4、handover 6.5 / 9.0 ms；把这三样全关掉是 13.2、7.5、6.3、12.6、12.1、11.3、7.4、6.5 / 9.6，新东西在噪声以内（≤ 0.2 ms）。crest 和 descent 本来就过了 12 ms（这台机器今天比 `ndshot_07` 那次慢）。云的步数 64→48 能降到 8 ms，但对岸上方的大云团整片没了，不采用；`_March (52, 4, 1.08, 4500)` 的云团还在，descent 11.6、lake 10.3，没定，留给主管。
