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

**Roma 的回答（2026-11-14，主管转达）**：1 可以（第二台相机做平面反射，玩家看到的镜头仍只有 `LuluCamera`）；2 去掉（叙事已改，声源「圆球升起」换成「莲蓬里莲子的轻响」）；河收窄到约 5.5 米可以。俯角主管定 5°。见 §6。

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

---

## 6. 第二阶段（2026-11-14）：去掉蓝紫球、河收窄、水的倒影

### 6.1 河收窄到约 5.5 米：先查的影响清单

宽度只在 `RiverCourse` 里定（`BaseHalf` → `SideWidth` → `HalfWidth`、`Edge`、`At`、`GroundHeight`），中心线 `CenterX` 和 Z 范围不动。划船段的基准半宽从 `NarrowHalf 4.6` 改成集中的参数 `RowHalf = 2.75`；岸线的起伏（慢的收放、小湾、细抖）在划船段按 `RowIrregular` 缩小，到花园段恢复原来的幅度；最窄处用软的下限（`RowMinHalf 2.4`），不会被硬切成一段等宽的直岸。码头的小水池（`dock * 3`）、花园段 `GardenHalf 6.2`、水池 `WideHalf 12.5` 都不动。

| 依赖它的地方 | 收窄以后会怎样 | 处理 |
| --- | --- | --- |
| `Boat.Update`：`room = SideWidth − 0.9` | 船能横着走的范围从约 ±3.7 m 变成约 ±1.85 m（最窄处 ±1.5 m）。船 1.3 m 宽，桨伸出去更宽，桨会伸进岸上的叶子（桨不碰撞，只是画面） | 不改逻辑。手感写进 `PLAYTEST_ASKS.md` |
| 船头 ±35° 的夹持、`Autopilot.River` 往河心前方 7 m 瞄、往声源瞄 75% | 河心线不变，所以瞄准点不变；声源离岸 1.2 m，现在离河心约 1.55 m，在船能到的范围里 | 自动通关验证 |
| 声源 `Edge(z, side, 1.2)`（离岸 2 m 以内）、船靠近约 3 m 减速 `NearestUncollected(…, 3.5)` | 声源跟着岸线往河心收，仍是离岸 1.2 m；船离它更近，减速更早开始 | 不改 |
| 飞驰段的 6 个声源 `Center ± min(6, HalfWidth − 1.5)` | 在花园段（z ≥ 1010），宽度不变 | 不改 |
| `RiverLife`：五层叶子、浮叶、花丛、莲蓬按 `Edge(…, −离岸)` 摆 | 自动跟着新岸线往里收；低层叶「给船让道」（`need = 半径×0.9 + 1.9`）在窄河里会把一些贴水的叶推上岸，和 Blender（`HALF 2.7`，同一条规则）一样 | 浮叶加一条：离河心 0.9 m 以内不放（船从上面过） |
| 鱼群 `room = HalfWidth − 0.8` | 鱼群的游动范围变窄（最少 1 m） | 不改 |
| `GroundHeight`：河床深度按 `d / hw`，岸坡从 `hw − 0.4` 开始 | 河床跟着变窄；岸的台地从新的岸线开始 | 重建 `river_valley`（BuildAll） |
| `river_valley` 的 `uv2.x`（离岸米数，画岸的色块） | 按新 `SideWidth` 重算 | BuildAll |
| 码头的拦水门 `gateHalf = HalfWidth(474) + 1.6` | 码头处变窄 1.85 m，门跟着收 | BuildAll |
| `Thicket` 的地面 `GroundHeight`（z ≥ 468） | 码头小池子变窄，草丛里能站的地面多一点 | 不改 |
| 河面回忆 `ReflectionMemory`：画面放在船右侧 2.6 m | 在 70% 处触发（约 z 1222），已经在花园段，宽度不变 | 不改 |
| 测试 `River_KeepsItsZRange_WindsThenOpens`：`HalfWidth > 3.5`（「船 1.3 m 宽要有地方」） | 划船段现在约 2.4–2.9 | 改成 `> 2.3`（船 1.3 m 宽 + 每边 0.9 m 的夹持余量要大于 0），其余断言（Z 范围、蜿蜒、水池 12.5、两岸不对称 > 3）不变 |

### 6.2 去掉蓝紫色的球

只有一处画它：`RiverLife` 的 560 个上升的球（`risingSpheres`，默认关，代码留着）。声源「圆球升起」（`SoundKind.RiverSphere`，两处：z 538、z 766）的位置、交互、音效 cue 不动，名字改成 `Seed Head`，旁边放一个带茎的莲蓬（`plant_lotus_seed_head` + `plant_lotus_stem`，和花一样立在水里）。`SceneBuilder` 和粒子里没有别的球。

### 6.3 水的倒影（平面反射）

`RiverReflection`（`RiverLife` 在河这一章里建、卸载时一起没）：一台不带 `MainCamera` 标签的相机，沿水面镜像（位置和朝向都镜像，按 Blender 的做法让它仍是一台正常的相机，画面左右反过来，水在采样时把 u 翻回去），斜裁剪矩阵切掉水面 0.07 m 以下，渲到一张低分辨率的 `ARGBHalf` 线性 RT（全局 `_LuluReflTex`）。只渲 `Default` 层（叶、茎、花、岸、船、Lulu、小狗），水和鱼在 `Water` 层、萤火虫在 `TransparentFX` 层，不渲；清成 Blender `REFL_SKY` 的亮色；不做阴影和后处理（全屏厚涂滤镜仍会在它上面跑一遍，正好是 Blender 的 `REFL_SIMPLIFY`）。叶子在这台相机里走便宜的路（`_LuluReflPass`：不算晕染和肌理）。水的 `_Painted` 模式里按 Blender `paint_water()` 3 的顺序：涟漪带横推、竖向比横向长的模糊、往下拖、按亮度重画成两种水色、往底色拉、离相机近和河心处淡出（河心用一张 `RiverCourse` 的 1D 贴图 `_LuluRiverCourse` 算离岸比例），混合在 sRGB 值上做。数值取自 `scene_layers.py` LOOK 块 `REFL*`。



### 6.4 参数（第二阶段新增）

| 在哪 | 参数 | 默认 | 管什么 |
| --- | --- | --- | --- |
| `RiverCourse` | `RowHalf` | 2.75 | 划船段的基准半宽（米）。原来是 4.6 |
| `RiverCourse` | `RowIrregular` | 0.45 | 划船段岸线起伏（收放、小湾、细抖）是花园段的多少倍 |
| `RiverCourse` | `RowMinHalf` | 2.4 | 划船段最窄的半宽（软下限，平滑过渡 0.8 米） |
| `RiverLife` | `risingSpheres` | false | 蓝紫色的上升的球（Roma：去掉） |
| `RiverLife` | `padLane` | 0.6 | 浮叶的边离河心至少多远（米）；船从中间过 |
| `RiverLife` | `reflection` | true | 建不建倒影的相机 |
| `RiverReflection` | `resolution` | 0.5 | RT 相对屏幕的大小（每边） |
| `RiverReflection` | `updateEvery` | 1 | 每几帧渲一次（2 = 隔帧） |
| `RiverReflection` | `drawDistance` | 120 | 倒影相机看多远（米） |
| `RiverReflection` | `clipAbove` | 0.07 | 水面以上多高以下的东西不进倒影（浮叶在 +0.045..0.065） |
| `RiverReflection` | `sky` | (0.86, 0.955, 0.93) | 倒影里的天（REFL_SKY），开阔水面因此是乳白的 |
| `RiverReflection` | `strength` | 1 | 总量（乘水的 `_Refl`） |
| `Lulu/Water` | `_Refl`、`_ReflToward`、`_ReflMono`、`_ReflDark`、`_ReflLight`、`_ReflMonoRange`、`_ReflBlur`、`_ReflDrag`、`_ReflDragFade`、`_ReflWobble`、`_ReflWobbleLen`、`_ReflNear`、`_ReflNearFade`、`_ReflOpenFade` | 0.9、0.1、0.65、…（`SceneBuilder.BuildRiver` 里，全照 LOOK 块 `REFL*`） | 见着色器属性的说明；另加 `_ReflWobbleSpeed` 0.15（涟漪带顺流漂） |
| `Lulu/Water` | `_DarkThrough` | 0.35（原 0.6） | 水下的茎透出来的深色；倒影接手了茎的倒影，调淡 |
| `Chapter3River` | `rowPitch` | 5 | 划船镜头的俯角（原 12） |
| 命令行（测试用） | `-river-refl off` | — | 不要倒影（量帧率） |
| 命令行（测试用） | `-autopilot-compare refl` | — | 自动通关每张河的截图同一帧拍「倒影关 / 开」两张 |

### 6.5 第二阶段做完以后的记录（2026-11-14）

- 检查：编译 0 error、无新 warning；Sync 61；BuildAll；测试 15/15（河道那条测试的半宽下限 3.5 → 2.3，见 6.1）；出包 0 errors；`run_20261114_stage2_river`、`run_20261114_stage2_full` 都没有 STUCK/ERROR/Exception/Fail，有 `route complete`。莲蓬声源（`Seed Head`）自动通关照样接上。
- 河的时长 4.69 分钟（281.4 秒；收窄前 281.9 秒）。叙事 0.10 第三章 9.5 分钟（含还没做的水下 1.5 分钟），自动通关一直只有一半左右，这一趟没变。
- 帧率（2560×1440）：完整五章里的河 70；倒影开 75、倒影关 75（同一个包、第三章起，`run_20261114_stage2_river6` 对 `run_20261114_stage2_reflOff`）。倒影相机在这台机器上测不出代价，瓶颈在 CPU（每帧重算叶子和茎的矩阵）。收窄前的河 103–109，掉的这一截来自 5° 的镜头（视野里叶子多了一倍、水少了）、窄河里叶子离镜头更近、叶子近处的抖动消隐（`clip`，关掉了 early-Z），没有逐项拆开量。`run_20261114_stage2_river` 那次河只有 27 帧、音乐厅 80：那段时间机器上另有重负载（同时在跑 Blender 的子 agent），这次的帧率不算数。
- 后来加的（第二阶段）：`RiverLife.sourceClear`（声源 2 米内不放低叶和花，让声源的东西看得见）、`laneClearHeight`（倾斜的叶面低于 3.2 米的不进船道，屋顶叶的边抬到 3.2 米以上）、花头不站在船道上；`Lulu/Leaf`、`Lulu/Flat` 的 `_NearFade`（离眼睛 0.8–2.2 米抖动消隐，花头 0.2–0.6 米）：窄河的弯道上镜头会穿过叶子。

## 7. 阶段 3a（2026-11-14 / 15）：帧率、倒影变软、水的颗粒、涟漪

### 7.1 帧率

拆解表和最后的数在 `Logs/previews/port/stage3a_fps.md`（`Logs` 是草稿纸，结论抄在这里）：第二阶段河 75 → 本轮 107–111
（同一条路线、同一个包、Blender 不在跑）。收益来自叶子和茎**分桶**（沿河 8 米一桶，矩阵只算一次，每桶带包围盒，整桶剔除）、
摆动搬进顶点着色器、近处抖动消隐只给近处的桶、叶子 30 米外走简化着色。5° 的俯角约占 9 %、倒影约占 13 %，都留着。
测试开关：`-perf-path old`、`-perf-nearfade all`、`-perf-shadows all|near|off`、`-perf-cull off`、`-perf-cheapfrom N`、
`-perf-pitch N`、`-autopilot-stop river`（量完河就退出）。

### 7.2 倒影变软

- 横推变小（8 → 4 px），加第二层更细的横推（另一个尺度，两层方向相反地漂），带沿河拉长（1.2 → 3.5 米），一根茎的倒影弯成一条线。
- 往下的模糊 7 个采样（原来 5 个），往下拖得更长（40 → 60 px）。
- **台阶的真正来源**是拖影和模糊的固定采样点：亮的倒影每隔几像素叠一份，叠成一排排台阶。采样点按像素抖动（interleaved
  gradient noise）以后台阶化开了，颗粒盖住了抖动的细噪。同帧对比 `stage3a_refl.jpg`、`stage3a_refl_crop.jpg`。
- 测试开关：`-autopilot-compare reflsoft`（每张河的截图同一帧拍第二阶段的倒影和现在的倒影）。

### 7.3 水的颗粒（GRAIN*）

- 写在水的着色器里：水是透明的，画在 Painterly 全屏处理之后，所以颗粒不会被它抹掉，也只在水上。颜色在屏幕值（sRGB）上提亮。
- 两种模式，`_GrainWhere`：0 = 贴在屏幕上（和 Blender 的 F 一样，3×3 子采样，1920 宽的 0.9 px 一格）；1 = 贴在水面上（世界 xz）。
- **默认用 1（贴在水面）**。理由：镜头一动，贴在屏幕上的颗粒和颗粒带原地不动，水从它们下面滑过去，像镜头前一块脏玻璃
  （`stage3a_grainmotion.jpg`：同一时刻两种模式各一张，连拍三个 1/30 秒）。贴在水面的随水走。
- 贴在水面的做法和 Blender 的「surface」不完全一样：x、z 各按自己方向上的像素跨度选两档 2 的幂的格子（只用一档时，水沿 z 缩短，
  x 方向的格子在屏幕上成了几个像素长的短划）；两档之间**按格子随机挑一档**，不是两档混合（混合以后颗粒成了一层淡淡的雾）。
- 测试开关：`-autopilot-compare grain`（同一帧：没有 / 屏幕 / 水面）、`-autopilot-compare grainmotion`。

### 7.4 涟漪

- `Lulu/Ripple`（实例化的平面小方片，浮在水上 1 厘米）：茎脚的圈（两到三道断开的弧，乳白，越往外越淡，外侧一道深色细线；
  长大、变淡、循环，每个有自己的相位）、开阔水面上零星几个、桨入水的地方（落桨时生一个，0.45 秒最多一个，最多 12 个同时）、
  船尾的 V 形尾迹（船速 > 0.2 时）。
- 只画镜头前 60 米、后 15 米的桶里的涟漪，跟着叶子的桶一起剔除；在最后的帧率里。
- 和 Blender 的不同：Blender 的 `RIPPLE_STEM_SHARE` 0.8，但 Blender 的茎大多站在泥岸上；游戏里几乎都站在水里，0.8 满河都是圈，改 0.45。
  圈的强度 0.8 → 0.6、尾迹 0.85 → 0.5（游戏的水更亮，白圈和白线更跳）。每个圈两道或三道（RIPPLE_RINGS），小圈的笔画更细（照 Blender）。

### 7.5 两件小事

- 莲蓬（`Seed Head` 声源）从划船的镜头看得见：立在水上 1.6 米、放大 1.2 倍（`SceneBuilder` 的 `LotusOnStem`）；近景镜头没动。
  截图 `stage3a_4.png`（自动通关的 `seed_approach` 镜头）。
- 河上荷叶底下的萤火虫：`FireflySwarm` 的 `canopyCloudBrightness` 0.45、`canopyCloudSize` 0.7、`canopyCloudColor` (1, 0.62, 0.28)、
  `canopyWhiteBrightness` 0.55、`canopyWhiteSize` 0.75，只在 `TimeOfDay.underCanopy` 时生效，别的章不变，橙色的不动。

### 7.6 参数（阶段 3a 新增或改动）

| 在哪 | 参数 | 默认 | 管什么 |
| --- | --- | --- | --- |
| `RiverLife` | `nearBehind` / `nearAhead` | 7 / 12 | 镜头后 / 前多少米内的桶用带抖动消隐的材质 |
| `RiverLife` | `shadowRange` | 35 | 多少米内的 MID/TALL 叶投影 |
| `RiverLife` | `cheapFrom` | 30 | 叶子多少米外走简化着色（0 = 从不） |
| `RiverLife` | `rippleStemShare` | 0.45 | 站在水里的茎有涟漪的比例 |
| `RiverLife` | `ripplesOpenPerBucket` | 1 | 每 8 米开阔水面上的零星涟漪 |
| `RiverLife` | `rippleAhead` | 60 | 涟漪画到镜头前多少米 |
| `Lulu/Leaf` | `_Sway` | 1.5（浮叶 0） | 顶点着色器里的摆动幅度（度） |
| `Lulu/Water` | `_ReflWobble` / `_ReflWobbleLen` | 4 / (5, 3.5) | 倒影第一层横推（px）和带的长度（米，横 / 沿河） |
| `Lulu/Water` | `_ReflWobble2` / `_ReflWobbleLen2` | 1.5 / (2.2, 1.4) | 第二层横推，反方向漂 |
| `Lulu/Water` | `_ReflBlur` / `_ReflDrag` | (1.5, 3.5) / 60 | 倒影横 / 竖模糊（px）、往下拖多长（px） |
| `Lulu/Water` | `_Grain` | 1 | 颗粒总量（0 = 没有） |
| `Lulu/Water` | `_GrainWhere` | 1 | 0 = 贴屏幕，1 = 贴水面 |
| `Lulu/Water` | `_GrainDot` / `_GrainDensity` / `_GrainWhite` | 0.9 / 0.45 / 0.38 | 一格多大（1920 宽的 px）、有颗粒的格子占多少、最多提亮到白的多少 |
| `Lulu/Water` | `_GrainBand` / `_GrainBandM` | (450, 18) px / (2.7, 0.4) 米 | 颗粒带的长和高：屏幕模式 / 水面模式 |
| `Lulu/Water` | `_GrainBandGain` / `_GrainBandThr` / `_GrainBandSoft` | 2.2 / 0.48 / 0.14 | 带的对比、从哪开始、边多软 |
| `Lulu/Ripple`（`ripple`、`wake` 两个材质） | `_Alpha` / `_Fade` / `_Width` / `_Gap` / `_Rings` / `_Break` | 0.6 / 0.55 / 0.016 / 0.65 / 3 / 0.3 | 圈的强度、每往外一道留多少、笔画宽（米）、圈距、最多几道、断开的比例 |
| `Lulu/Ripple` | `_Colour` / `_Dark` / `_DarkAlpha` | 乳白 / 深青 / 0.35 | 圈的颜色、外侧深线的颜色和强度 |
| `Lulu/Ripple` | `_Period` / `_Grow` | 3.2 秒 / 1.3 | 一个圈从生到灭多久、长大多少倍 |
| `Lulu/Ripple` | `_WakeAngle` / `_WakeAlpha` / `_WakeSpeed` | 17° / 0.5 / 1.2 | 尾迹张角、强度、断口往后跑的速度 |
| `FireflySwarm` | `canopy*`（见 7.5） | — | 河上荷叶底下的萤火虫 |
| 命令行（测试用） | `-autopilot-compare perf|reflsoft|grain|grainmotion`、`-perf-*`、`-autopilot-stop river` | — | 见 7.1–7.3 |

### 7.7 阶段 3a 做完以后的记录（2026-11-15）

- 检查：BuildAll（`all scenes built`）；编译和出包 0 error，唯一的 shader warning 是原来就有的 `Lulu/Painterly` 的 pow；测试 15/15；
  `run_20261114_stage3a_river`（第三章起）和 `run_20261114_stage3a_full`（五章）都没有 STUCK/ERROR/Exception/Fail，有 `route complete`。
- 河 4.69–4.70 分钟（没变）。河的帧率 107–111（干净的两次）。别的章的帧率见 `stage3a_fps.md` 3b：荒原和图书馆那次被 Blender 拖了，没重量。
- 看图发现、没在这一轮改的：近处抖动消隐（Bayer 4×4）在 2560 宽 1:1 看是一层细网格，离镜头最近的叶子半透明发虚；
  倒影里远处叶子的低多边形块面还是硬的（开阔段最明显）；船在荷叶下是深棕，Blender 是亮橙。
- 自动通关的 `grainmotion` 先跑 6 帧 1/60 秒让镜头跟上，`LuluCamera` 在 `Time.captureDeltaTime > 0` 时用它当步长
  （不然存图那一帧的真实耗时让镜头一下跳很远）。正常游戏 `captureDeltaTime` 是 0，不受影响。

## 8. 阶段 3b（2026-11-15）：把水修干净，船和人提亮，泥岸露出来

主管看 `stage3a_3.png` 原尺寸：水比上一阶段更乱。逐条：

- **颗粒的带像砖**：带的噪声场没有扭曲，梯度噪声的格子直接露成长方形；阈值窄（软边只有 0.14），带的两头齐。
  改成：带场先被一个更慢的噪声推一推（`_GrainBandWarp` 1.6），两个八度，软边 0.4、阈值 0.42，再平方（大部分是淡的）；
  带不再是把每个颗粒压淡（压淡的颗粒是灰的），而是**让颗粒变稀**：一个格子有颗粒的机会 = 密度 × 带。颗粒本身只往白提。
  仍然贴在水面（`_GrainWhere` 1）：新的带在静帧里不脏，贴水面也就不需要退回屏幕。
- **又长又直的白线**：是船尾的 V 形尾迹。5 米长的 V 从船后低低的镜头看，两臂一直伸到画面下角，断口是噪声做的，几乎不断。
  改成照 Blender `wake_line()`：一段一段的短划（每段 0.45–0.9 个格、各自两头尖），宽度 0.02 → 0.065 米，往后按平方淡掉；
  长度 3 米、强度 0.45。
- **倒影里的方块**：往下拖（取上方几个采样的最小值）把叶子的直边拖成竖直的边和平的底，横向模糊只有 1.5 px。
  改成：横向 5 个采样、3.5 px；拖的长度沿水面变化（`_ReflDragVary` 0.5），每个拖的采样左右错开一点。
- **涟漪像圆规画的**：笔画两头不收尖（最细也有 35 %），每圈固定 3 段、每段一样长。改成照 Blender `ripple()`：每圈 2 或 3 段
  （2、3、3 里挑），每段各占不同的弧长（权重 0.6–1.4），两头收到没有（sin^0.6），边是软的；宽 0.028、强度 0.5、断开 0.4。
- **船在荷叶下是深棕**：船、桨、Lulu、小狗用的是受光的 `Lulu/Toon`，荷叶的影子压在它们身上。`Lulu/Toon` 加了 `_Hero`
  （每个 renderer 用 MaterialPropertyBlock 设，`RiverLife.UpdateHeroes`）和全局 `_LuluHero`（只有第三章时为 1，别的章 0，
  进出 1.5 秒渐变）：英雄画成自己的颜色，只留一点受光方向的形体（背光面是本色的 0.8），不受投影。别的章 `_LuluHero` 是 0，
  这段分支不起作用。河上关色调映射，所以船在屏幕上就是它顶点色的橙。
- **最近的叶子发虚、一层细网**：近处消隐的 4×4 Bayer 抖动换成按像素的哈希（不成网格），距离从 0.8–2.2 米收到 0.6–1.4 米。
- **泥岸看不见**：不是叶子盖住，是**地形被水淹了**。泥和赭土是按离岸线（`SideWidth`）多远画的（0–0.9 米泥、到 1.7 米土），
  可老的地面剖面在宽的岸滩上要到岸线外 4–6 米才出水，画好的泥和土全在水下，水一直铺到叶子底下。`RiverCourse.GroundHeight`
  加了「唇」：在岸线外 0.5 米处地面高出水面 0.13 米（水是 0.1 米厚的板，顶在 +0.05），再照原来的岸滩升到岸上；只在岸线
  「野」的地方（码头和水池不变），`BankLip` 0 = 原来的剖面。河道中心线、`SideWidth` 都没动；声源和码头的位置没动。
  结果水面真的只有设计的约 5.5 米宽（以前看上去更宽，是因为水漫过了岸滩），站在水里的茎少了，站在泥上的多了，和 Blender 一样。

### 8.1 参数（阶段 3b 新增或改动）

| 在哪 | 参数 | 默认 | 管什么 |
| --- | --- | --- | --- |
| `Lulu/Water` | `_GrainBandWarp` | 1.6 | 带场被慢噪声推多远（带的两头和边乱一点；0 = 不推） |
| `Lulu/Water` | `_GrainBandSoft` / `_GrainBandThr` | 0.4 / 0.36（原 0.14 / 0.48） | 带的软边、从哪开始 |
| `Lulu/Water` | `_ReflBlur` | (3.5, 3.5)（原 1.5, 3.5） | 倒影横 / 竖模糊 px |
| `Lulu/Water` | `_ReflDragVary` | 0.5 | 往下拖的长度沿水面变多少 |
| `Lulu/Ripple` | `_Width` / `_Alpha` / `_Break` / `_WakeAlpha` | 0.028 / 0.5 / 0.4 / 0.45 | 圈的笔画宽、强度、断开的比例；尾迹强度 |
| `RiverLife` | 尾迹 `len` / `width` | 3 / 2.8 米（原 5 / 4.2） | 尾迹的长和宽（代码常量） |
| `RiverLife` | `heroFlat` / `heroShade` | 1 / 0.8 | 船、桨、Lulu、小狗在河上平涂的程度；背光面是本色的多少 |
| `Lulu/Toon` | `_Hero`（每 renderer）、`_LuluHero`（全局） | 0 / 0 | 见上；别的章不受影响 |
| `Lulu/Leaf`、`Lulu/Flat` | `_NearFade` | (0.9, 1.15)（原 0.8, 2.2） | 叶子消隐的距离；抖动换成哈希 |
| `RiverCourse` | `BankLip` / `LipWidth` / `LipHeight` | 1 / 0.5 / 0.13 | 岸线的「唇」：0 = 原来的剖面 |

### 8.2 阶段 3b 的记录（2026-11-15）

- 检查：BuildAll、编译和出包 0 error、无新 warning（唯一的是原来就有的 Painterly pow）；测试 15/15；
  `run_20261115_stage3b_river2`（第三章起，最终版）和 `run_20261115_stage3b_full`（五章，近处消隐和颗粒阈值最后一次微调之前的包）
  都干净，有 `route complete`。
- 帧率：河 113–118（Blender 不在跑），110（最终版第三章起那次，跑完时 Blender 起来了，河段 0 个 hitch）。别的章 190–310。
- 别的章前后对比（`stage3b_other_chapters.jpg`，四个关键帧）：看不出差别，`Lulu/Toon` 的改动只在第三章生效。
- 还差的（和 Blender 的水比）：颗粒比 Blender 淡、分布匀，Blender 是靠岸和远处几块明显的白霜；没有 Blender 的深色小鱼群和船边的大圈；
  横向的浅色条纹比 Blender 多、规整；靠岸的浅水没有 Blender 的绿色深浅；近景低机位看不到 Blender close 那一大片泥滩。
  离镜头 1–2 米的大叶子（不在消隐范围里）有时挡住半个画面，要靠镜头避让，不是消隐能解决的。
