# 河从 Blender 搬进 Unity：计划

2026-11-14 起。Roma 看了 Blender 的河说「非常不错」「搬」（DECISIONS_LOG 52）。这份文档是搬运的计划和每一阶段做到哪里。
Blender 那边的事实来源是 `Tools/blender/river/scene_layers.py`（文件头十五步说明 + LOOK 参数块）；画面标尺是
`Docs/shots/river/approved_20261114_*.png` 和 `current_*.png`；颜色标尺是 `Docs/art/reference/target_river_colour.jpg`。

---

## 1. 两边各由什么组成，逐项对照

### 1.1 一个关键事实：Blender 的河其实是「不受光」的

LOOK 块里 `LIGHT_LO = LIGHT_HI = 1.0`、`LEAF_LIT_HUE = 0`、`WATER_LIGHT = (1, 1)`、`TOP_WARM = 0`、`PATCHES = 0`：`flatten()` 读到的光被切成一级，
等于没有光。叶子屏幕上的颜色 = 材质算出来的颜色本身，然后合成器里按 Mist 混进空气色、做各向异性 Kuwahara（size 3）、干笔触、水面颗粒。
**所以 Unity 里河的所有表面都可以是不受光的平涂着色器**：叶子、茎、花、莲蓬、岸、水。阴影、色阶、透光这些 `Lulu/Toon` 的东西在河里都不需要。
只剩 Lulu、小狗、船、桨、香蒲这些 `Lulu/Toon` 的角色和道具还是受光的。

另一件影响颜色的事：游戏的后处理是 Neutral 色调映射，它把亮色压暗（线性 0.6 → 0.47，屏幕上 0.80 → 0.72），Blender 用的是 Standard（不映射）。
LOOK 块里的颜色都是「屏幕上的颜色」。原计划是新着色器最后一步做一次 Neutral 曲线的反函数（`_ScreenMatch`），实测亮色顶到白，**改成在河上关掉色调映射**（`PostFX.riverNoTonemap`），见 §5。

### 1.2 对照表

| 项 | Blender（`scene_layers.py`） | 游戏里改之前（`RiverLife`、`SceneBuilder.BuildRiver`、着色器） | 搬法 |
| --- | --- | --- | --- |
| 河道 | `centre_x(y)` 弯得急，水面约 5.5 m 宽（`HALF = 2.7` 加波动和小湾） | `RiverCourse`：划船段约 9 m 宽（`NarrowHalf 4.6`），弯的摆幅 11 m | **中心线和 Z 范围不动**（任务规定）。宽度这一趟也不动：船的夹持、自动通关、声源位置都读 `HalfWidth`。靠浮叶和低层叶站进水里把水面在画面上收窄。要真收窄到 6 m 是阶段 3 的事，见 §4 |
| 岸的形状 | 低平的台地（`BANK_LIFT 0.35`），不规则的硬边 | `RiverCourse.GroundHeight`：3.4–11 m 的缓坡，岸顶高出水面约 1 m，往外再抬 3.5 m；**岸上散着 `plant_moss_mound` 苔藓包**（Roma 否掉的「圆包」就是它们） | 地形不动（坡缓，不是圆包）。苔藓包这一趟关掉（`RiverLife.mossMounds = false`），这是被否的东西，不是新设计 |
| 岸的颜色 | `ground_material()`：离岸线距离 + 两层噪声 → 湿泥、赭黄土、两种苔的硬边色块，苔有的地方伸到水边 | `Lulu/RiverGround`：按「高出水面多少」画六层软过渡，受光 | 着色器加 `_Painted` 模式：离岸线的距离烘进地面网格的 `uv2.x`（`BuildRiver` 里算），按 Blender 的做法画色块，不受光。水下的河床在这个模式下画成水的颜色（水半透明时不会透出沙和石头） |
| 水 | 乳青白平涂 `WATER (0.78,0.93,0.89)` + 顺流的淡色长笔触 + 云状深浅 + 岸边深一档 + 画出来的倒影 + 横向刷痕 + 屏幕空间的细颗粒 | `Lulu/Water`：清澈见底（透过去看河床）、焦散、菲涅耳、白色闪点 | 加 `_Painted` 模式（0..1，和旧的清水混）：底色、笔触、云、岸边深带（按水深从深度图算，不需要知道河道）、横向刷痕（世界坐标，不随镜头游）。**不做倒影和颗粒（阶段 2）**。另加 `_DarkThrough`：水下的深色东西（茎的水下部分）以深青色透出来，像一点廉价的倒影 |
| 荷叶的形 | `leaf()`：很平的圆盘（40 段 × 6 圈），`cup`、`wave`、`fold`、`notch`、`droop`，脐在中心；UV = (绕脐的角度, 脐到叶缘) | `plant_lotus_leaf`…`_e`：旧流程的草模，**叶子连着茎是一个模型**（脚在原点，4.9 m 高，叶半径 2.5 m） | 新写 `Tools/blender/river/export_river_assets.py`，把 `leaf()` 的几何照抄出来导出 6 个 FBX（4 种立叶、浮叶带缺口、垂下的枯叶），半径 1 m，轴心在脐，UV 同 Blender。见 §2 资产 |
| 荷叶的色 | `leaf_material()` 扁平分支 + `wash()`：每层一套「深、本、亮」、按脐到叶缘 + 朝光一侧 + 成块噪声的过渡、晕染（环、扇面、宽笔、主扇面、域扭曲、一侧清楚一侧化开）、按层的叶缘浅边（背面也画）、淡叶脉、深色叶脐、±5% 肌理 | `Lulu/Toon`，每个模型 × 5 种色调乘色，受光、透光、色斑 | 新着色器 `Lulu/Leaf`：上面这些逐项移植，参数名对着 LOOK 块。每叶的随机数从实例的世界坐标算（实例矩阵的平移，对一片叶是常数，不经过插值，所以不会有 PROGRESS 里那种木纹；仍然用整数哈希，不用 `fract(sin)`） |
| 茎 | `stem()`：从水下到叶脐的 S 形管（一个长弓 + 一个反向小弓），一根茎一个平色，立叶的茎一半赭黄一半深绿 | 叶模型自带的茎 | 新资产 `plant_lotus_stem`：一根直的单位管（高 1 m、半径 1、12 节 5 边、往上收细 40%）。S 形在 `Lulu/Flat` 的顶点着色器里按每根的哈希弯出来（弓的大小按茎长算，所以不受实例的非等比缩放影响），两端不动。颜色从 4 个平色里按哈希挑 |
| 五层叶子 | 每 0.45–0.8 m 一步，两岸各：NEAR 24%（岸 −0.8..+1.0 m，高 1.3–2.9，半径 1–2）、LOW 65%、MID 70%、TALL 60%、FAR 每步 2 片（岸外 9–22 m，高 3–15，半径 3–5.5）；屋顶每约 5 m 一片探出河面的大叶；立叶朝河、朝来船的方向倾 | 三层「屋顶」（4.5/6.9/9.8 m）横跨整条河 + 岸后六排立墙 + 低垂的暗叶 | `RiverLife` 按 Blender 的五层和屋顶重写（每层的比例、离岸距离、高度、半径、倾角都照抄，列在 `RiverLife.Layers`），在开阔段按 `RiverCourse.Canopy` 渐稀。另留一个「顶盖」层（`lid`，默认很稀）：DECISIONS 要求划船段看不到塔，Blender 的布局头顶比旧的开，需要的话加密它 |
| 浮叶 | 每步 85%，岸往水里 −0.3..2.6 m，半径 0.35–1（20% 1.1–1.8），留一半 | `plant_lily_pad`、`_b`，全河面铺开约一万片 | 换成导出的 `plant_lotus_disc_pad`，按 Blender 的分布（贴岸），`Lulu/Leaf` 的 PAD 色表 |
| 花 | 生成的花头（`plant_lotus_flower_v2`）、花苞（`plant_lotus_bud_v2`）、莲蓬（`plant_lotus_seed_head_v1`）站在 S 形茎上；颜色按 LOOK 块从资产的顶点色重映射（内面奶油往瓣尖变珊瑚、外面珊瑚、花心黄） | 旧的整朵花（带茎）× 4 种粉色调 | 三个 FBX 走 `AssetTool.Sync`（v2 自动替换 v1 的 Prefab，莲蓬是新 Prefab）。新着色器 `Lulu/Flat`：不受光、顶点色、三色重映射（花），「根到尖」用物体空间的距离算（资产里的 `Tip` 层 Unity 读不到，FBX 只导入第一个颜色层）。茎用 `plant_lotus_stem` |
| 天 | 相机看到的天是深森林绿（`SKY_CAM` 地平线 (0.08,0.30,0.23)、头顶 (0.10,0.35,0.28)） | 荷叶下的天是淡粉色的「透光」（`TimeOfDay.canopyGlare`） | `TimeOfDay` 加 `canopyGlare`/`canopyZenith` 换成 `SKY_CAM`；只在 `underCanopy` 里起作用，别的章节不变 |
| 空气 | 合成器：Mist（10 m 起、90 m 深、二次）× 0.6 → `AIR_COLOUR (0.10,0.34,0.27)` | 荷叶下 `canopyAir (0.66,0.88,0.84)` 密度 0.014，14 m 起，朝太阳发亮 | `canopyAir` 改成深森林绿，密度 0.007，新加 `canopyAirStartsAt = 10`；荷叶下朝太阳的发光关掉。都按 `underCanopy` 混，别的章节不变 |
| 厚涂滤镜 | 各向异性 Kuwahara size 3 | `Lulu/Painterly` 基础版，半径 4.5 | 加全局 `_LuluPainterlyRadius`，`TimeOfDay` 按 `underCanopy` 从 4.5 混到 `canopyPainterlyRadius = 3`。别的章节还是 4.5 |
| 干笔触 | 合成器 `brush_edges()`，屏幕空间 | 无 | 阶段 3 |
| 香蒲、芦苇、草 | `reeds()`、`tuft()` | `BankCattails`（场景里的 Prefab）、`plant_grass`（`RiverLife`） | 留着。草换成不受光的 `Lulu/Flat` |
| 金鱼 | 橙色平涂的鱼群，贴在水面上 | `prop_fish` 深色鱼群在水下游 | 阶段 1 先换颜色（金鱼的四种色），并排在水之后画（水不透明以后鱼还看得见）。真正的金鱼剪影阶段 3 |
| 涟漪 | 断开的同心弧 | 无 | 阶段 2 |
| 蓝紫色的球 | 关掉了（`SHOW_BALLS = False`） | `RiverLife` 的上升的球 | **留着**：叙事 445、466、552 行写了「蓝紫色的圆球，慢慢往上升」。要不要去掉属于改叙事，问 Roma（§4） |
| 石头、光柱、光点、浮萍 | 关掉了 | 河石、岸边大石、光柱 | 河石和光柱关掉（参数，代码留着）。`SceneBuilder` 里岸上的 `env_rock` 这一趟没动 |
| 水下的东西 | 没有（水不透明） | 水草、河床的石头和苔藓、深色鱼群 | 水改成平涂以后看不见，水草不再画（`underwater = false`，省性能）。鱼见上 |
| 镜头 | 船后机位：船后 6 m、离水 2.1 m、几乎平视、竖直视角 44° | 划船镜头：距离 5.4、枢轴 1.35、**俯 12°**、44° | 不在这一趟的范围（镜头是主管定）。俯 12° 比 Blender 多看一大片水、少看叶子，要对齐 Blender 的船后机位建议俯角降到 3–5° |

---

## 2. 资产

| 资产 ID | 文件 | 从哪来 | 用在哪 |
| --- | --- | --- | --- |
| plant_lotus_flower（v2） | `Assets/Art/Generated/plant/plant_lotus_flower_v2.fbx` | 已有（Tripo + `prep_lotus_flower.py`），这一趟只是 Sync | 河两岸；`Thicket`；声源旁边；塔脚的荷塘 |
| plant_lotus_bud（v2） | `..._bud_v2.fbx` | 同上 | 同上 |
| plant_lotus_seed_head（v1，新） | `..._seed_head_v1.fbx` | 同上，新 Prefab | 河两岸 |
| plant_lotus_disc、_b、_c、_d（v1，新） | `export_river_assets.py` 导出 | `scene_layers.leaf()` 的几何，四组 cup/wave/fold | 河的五层立叶和屋顶 |
| plant_lotus_disc_pad（v1，新） | 同上 | `leaf(notch=True, cup=0, wave=0)` | 水面的浮叶 |
| plant_lotus_disc_old（v1，新） | 同上 | `leaf(droop=1)` | 垂下的枯叶 |
| plant_lotus_stem（v1，新） | 同上 | `tube()` 的直管版 | 所有的茎（叶、花、花苞、莲蓬） |

**为什么荷叶是新 ID，不是替换 `plant_lotus_leaf`。** 旧的叶子 ID 是「叶连茎的整株」，轴心在脚，`Thicket`（图书馆后门到码头的高草）和塔脚的荷塘
都按「4.9 m 高、叶半径 2.5 m」去摆它。新的是「只有叶面、轴心在脐」，原地替换会让那两处的叶子全部落到地面上。所以新叶子另起 ID，旧的留给
`Thicket` 和荷塘，等主管决定那两处要不要也换成新叶子（换的话两处都要改成「茎 + 叶」两件摆）。

**花是原地替换（v2 覆盖 v1）**，因为文件已经按 v2 命名了。这意味着所有用 `plant_lotus_flower`/`_bud` 的地方都从「带茎的整朵」变成「只有花头」，
所以这一趟同时改了：`RiverLife`（茎由 `plant_lotus_stem` 画）、`Thicket`（同上）、`SceneBuilder` 里声源旁边的花和塔脚荷塘的花（各加一根茎的 Prefab，花头放在茎顶）。

`CLAUDE.md` §5 说旧流程的单个资产脚本「不再新增」。`export_river_assets.py` 不是新造一个资产的造型，是把 Roma 认可的 Blender 场景里的叶子原样导出来（任务里主管点名要的），记一笔。

---

## 3. 分阶段

### 阶段 1（这一趟）：资产、颜色、摆放、平水

1. 资产：上表的 Sync 和导出。
2. `Lulu/Leaf`：§1.2 的「荷叶的色」逐项移植。**这一趟没做的**：`SHADE`（被别的叶压住处的深色，Blender 用的是屏幕空间的 AO；Unity 可以用 SSAO 或者烘一张遮挡，留阶段 3）；`LEAF_OCHRE`（Blender 默认也是 0）。
3. `Lulu/Flat`：茎（S 形、两种色）、花（三色重映射 + 根到尖）、花苞、莲蓬、草、鱼。
4. 摆放：`RiverLife` 按五层 + 屋顶 + 浮叶 + 花丛 + 莲蓬重写。
5. 颜色和空气：`TimeOfDay` 的荷叶下的空气、天、厚涂半径（只在 `underCanopy` 里）。
6. 岸：`Lulu/RiverGround` 的 `_Painted` 模式 + 网格的 `uv2`（离岸线距离）；苔藓包关掉。
7. 水：`Lulu/Water` 的 `_Painted` 模式。
8. 所有新材质由 `Lulu.EditorTools.RiverLook.Setup`（`BuildRiver` 会调它）写到 `Assets/Lulu/Resources/Materials/River/`，开着实例化（§4 的变体剥离），数值的唯一来源是这个脚本。

### 阶段 2：水的倒影、颗粒、涟漪

- **倒影（平面反射）**：标准做法是第二台相机沿水面镜像，渲到一张 RT（只渲高于水面的层：叶、茎、花；分辨率 1/2，用 `Kuwahara + 竖向模糊 + 往下拖` 简化），水的着色器按屏幕坐标采它，再按 `REFL_MONO` 重画成深青和乳白两色。**要问 Roma**：§4 说「只有一台镜头，全片不切镜头」，辅助相机不给玩家看、不切画面，我理解不算，但要他确认。开销：每帧多渲一遍高于水面的东西（估计河的帧率再掉 25–35%）。
- **不用第二台相机的备选**（按开销从低到高）：
  1. 已经做进阶段 1 的 `_DarkThrough`：茎的水下部分本来就在，水半透明时它以深青透出来、被波纹推歪，读起来像茎的倒影。只有茎，没有叶和天的倒影。
  2. 假倒影几何：每根离岸近的茎、每片低叶在水下镜像画一份（同一个实例矩阵乘一个 y 翻转），只用深青的平色、竖向拉长、往下淡出；`RiverLife` 里多一份列表，开销是多画一遍这些实例（不用 RT）。茎和低叶有倒影，天和高层叶没有。
  3. 屏幕空间反射（SSR，在水的着色器里沿屏幕往上找）：只能反射画面里已有的东西，水面靠近画面底部时会缺，URP 没有内置，要自己写。
- **颗粒**：Roma 选的 F 是屏幕空间的。Unity 里要钉在水面上（世界坐标，按距离在两个二的幂之间混，像 Blender 的 `surface` 模式），否则镜头一动颗粒在水上滑。放在水的着色器里（水排在厚涂滤镜之后，不会被抹掉）。
- **涟漪**：会扩散的面片（每根站在水里的茎的脚下一组，`RiverLife` 记下茎和水面的交点），船尾的 V 形，桨入水处。

### 阶段 3：干笔触、金鱼、主角花、性能

- 干笔触：`PAINTERLY_RECIPE.md` 6.4 的三条路，先试「齿做进叶子自己的着色器（用 UV 噪声咬掉叶缘一圈）+ 全屏只留慢起伏」。
- 金鱼：平涂的剪影面片，贴在水面上，成群游，碰到船散开（替换现在的 `prop_fish`）。
- 主角花：Blender 的 `HERO_FLOWERS` 是对着固定机位摆的，游戏里镜头一直在动，要换成「每隔一段在船的必经之处摆一朵大的」。
- 被压住处的深色（`SHADE`）。
- 性能：叶子的矩阵现在每帧重算（为了摆动），可以改成只算摆动的那一部分；远处的 FAR 层可以合批成几个大网格。
- 河道收窄到 Blender 的 5.5 m：要改 `RiverCourse.BaseHalf`，影响船的夹持、自动通关、声源位置、测试，算「改架构」那一档以前要先评估（不在中心线里，但牵动多）。

---

## 4. 要主管去问 Roma 的（这一趟都没做）

1. **平面反射的第二台相机算不算违反 §4「只有一台镜头」**。推荐：算不违反（不给玩家看、不切画面），做；另一个选项是只做 §3 阶段 2 备选 1+2 的假倒影。
2. **蓝紫色的上升的球**：Blender 版关掉了，叙事里有（445、466、552 行）。推荐：留着，但做成平涂、更少更小，等他看游戏截图再说；去掉属于改叙事。
3. **水下的鱼和清水**：叙事写「水里的鱼都朝着同一个方向游」、叙事第四章开头写「清澈的绿和青」的水下段（那是圆盘下面的水道，不是这条河）；Blender 的水是不透明的乳青白。这一趟水是平涂的，鱼画在水上面。推荐：按 Blender，鱼换成金鱼剪影（阶段 3），但鱼「朝同一个方向」和 Roma 11-12 说的「不同方向游」冲突，叙事要不要跟着改问他一句。
4. 划船镜头的俯角（主管自己定的事，不用问 Roma，只是列在这里）。

不碰的：`RiverCourse` 的中心线和 Z 范围、船的玩法、码头、声源的位置、叙事的交互点、§4 的其他几条、没有新 package。

---

## 5. 阶段 1 做完以后的记录（2026-11-14）

**做了的**（和 §3 阶段 1 一一对应）：

1. 资产：`AssetTool.Sync` 进了 61 个资产；`plant_lotus_flower`、`_bud` 指向 v2（花头），`plant_lotus_seed_head` 新 Prefab；`export_river_assets.py` 导出 `plant_lotus_disc`、`_b`、`_c`、`_d`、`_pad`、`_old`、`plant_lotus_stem`（v1）。
2. `Lulu/Leaf`：「深、本、亮」的过渡、晕染（环、扇面、宽笔、主扇面、域扭曲、一侧清楚一侧化开、色相只往绿抖）、按层的叶缘浅边（背面也画）、淡叶脉、深色叶脐、±5% 肌理。没做：`SHADE`。
3. `Lulu/Flat`：茎的 S 形在顶点着色器里弯（阴影和深度通道同样弯）；花的三色重映射 + 根到尖；花苞、莲蓬、草、鱼。
4. `RiverLife` 重写成 Blender 的五层 + 屋顶 + 浮叶 + 花丛 + 莲蓬 + 深色花苞（整条河约 9900 片叶、9900 根茎、1100 个花头），开阔段按 `Canopy` 渐稀；加了 `lid`（默认 0.35）。苔藓包、河石、光柱、水草关了（参数，代码留着）。鱼换成金鱼四色、画在水面之上。
5. `TimeOfDay`：荷叶下的空气、天、厚涂半径（只在 `underCanopy` 里）。
6. 岸：`Lulu/RiverGround` 的 `_Painted`，网格 `uv2.x` = 离岸线的米数。
7. 水：`Lulu/Water` 的 `_Painted`，加 `_DarkThrough`（茎的水下部分以深青透出来，读起来像茎的倒影）和 `_PaintFadeZ`（到塔脚水池退回清水，和盘面的水接上）。
8. 材质：`Lulu.EditorTools.RiverLook.Setup` 写 `Assets/Lulu/Resources/Materials/River/`，`BuildRiver` 会调。

**和计划不一样的地方：**

- **色调映射**：本来打算在着色器里做 Neutral 的反函数（`_ScreenMatch`）。实际出来暗部对得上，亮色全部顶到白（水 (0.78,0.93,0.89) 测出来 (0.81,1.00,1.00)，run river2），说明我对游戏里那条曲线的理解不对。改成：在河上（`PostFX.riverPaint`，`RiverLife` 每帧设）把色调映射关掉、泛光阈值抬到 8，着色器的 `_ScreenMatch` 全部为 0。改完测出来水 (0.73,0.89,0.85)（暗角压了一点）、浮叶 (0.71,0.84,0.45)、近处的暗叶 (0.07,0.31,0.22)，和 LOOK 块写的数对得上。色调映射是枚举，不能渐变，在码头（相机 z 470 左右，人在高草里）切换。`_ScreenMatch` 和 `LRNeutralInverse` 留着没删。
- 泛光：河上 `PostFX.canopyBloomThreshold = 8`（Blender 里 `BLOOM = 0`）。

**检查**：编译 0 error、无新 warning（`Lulu/Painterly` 那条 pow 的 warning 改之前就有）；Sync 61 个；BuildAll `all scenes built`；测试 15/15；出包 0 errors；自动通关从第三章起 `run_20261114_river3`：无 STUCK/ERROR/Exception/Fail，`route complete`。

| | 改之前（`run_20261114_river_before`） | 改之后（`run_20261114_river3`） |
| --- | --- | --- |
| 河这一章（游戏时间） | 281.6 s（4.69 min） | 281.9 s（4.70 min） |
| 河的平均帧率（2560×1440，降频的 CPU，RTX 4080 Laptop） | 157 | 103 |

完整五章 `run_20261114_full1`（加了 `_PaintFadeZ` 以后的包）：无 STUCK/ERROR/Exception/Fail，`route complete`，共 23.95 分钟（游戏时间）；荒原 336 帧（11-12 的 `run_20261112_dawn5` 是 346）、图书馆 237、河 91、音乐厅 215、塔 197、尾声 265。荒原、坡顶、图书馆的截图和改之前并排看是一样的（`Logs/previews/port/other_chapters.jpg`）。塔脚到达的那一张，除了荷塘里的花变成奶油到珊瑚的花头配茎，和改之前一样（河水在水池里退回清水，和以前一样是那条蓝色的带）。

帧率掉了三分之一。可能的原因（没有用 profiler 查）：叶子的片元着色器很重（每个像素十来次 3D Perlin 噪声），近处的大叶子盖满半屏还互相叠；MID/TALL 的叶子投阴影（4 级级联）；每帧在 C# 里重算两三千片叶子和茎的矩阵。阶段 3 的性能项从这三条查起。

**和 Blender 画面比，最明显的差别**（`Logs/previews/port/sheet.jpg`）：见交回报告，按重要程度：镜头俯角、水上没有倒影、河太宽看不到岸、主角花太少太小、边缘没有干笔触。

