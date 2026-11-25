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

## 9. MVP 通过版搬进游戏（2026-11-16）：圆叶子、叶下的暗、摆放时避开穿插

目标是 Blender 的 MVP 通过版（`Docs/shots/river/approved_20261116_*.png`，TASTE 11-16）：翠绿带晕染的亮叶、叶下和远处压成深森林绿、
圆润干净的叶缘、叶子互不穿插、蓝天（`TimeOfDay.canopySky = 2` 没动）。

### 9.1 圆叶子

- `Tools/blender/river/export_river_assets.py` 改成和 `scene_layers.leaf()` 同一个公式（采样数可调，`LEAF_ROUND`、`LEAF_NOTCH_ROUND`、
  `LEAF_FOLD_SOFT` 从 LOOK 块读；`--check` 每次导出前抠出 `leaf()` 原样跑一遍逐顶点比，差 6e-8 m）。一圈 96 点、5 圈（往叶缘加密），
  每片 864 三角形（v1 440，场景 2280）。`plant_lotus_disc*_v2.fbx`，`AssetTool.Sync` 按版本号取 v2。没有分远近两套（帧率没掉，见 9.4）。
- 浮叶缺口两侧各有 1 个折回的小三角（场景公式里就有，ρ > 0.89 时外圈收得比内圈多）。游戏截图里没看到闪烁，没有专门拍到缺口的近景。

### 9.2 叶下的暗（DARK*）和远处的深色（LIGHT_DEPTH*）

- **做法**照 Blender 的 `build_dark_map()` / `dark_apply()`：`RiverLife` 摆完叶子后，把每片立叶（不含浮叶、立着的）当作它自己倾斜平面上
  的圆盘，从上往下投到一张图上：R = 每个点上方最高的叶面离水面多高，G = 只算叶脐低于 5 m 的叶；空的地方 -2 m；三遍盒式模糊。
  在工作线程上画（约 1.6–3 秒，不卡帧），画好以后传成 RGHalf 贴图。整条河约 907 × 11036 像素、0.106 m 一格（`maxTexels` 1200 万封顶，
  比 Blender 的 0.08 粗一点），约 40 MB。
- **着色器**（`LuluRiver.hlsl`：`LRDarkAmount`、`LRDark`、`LRDepth`）：一个表面比它上方的叶面低过 margin，就按 soft 渐进地压向深色，
  留 keep 的本色；叶子只被离它 reach 以内的上方叶子压（低处 lowZ 以下不管多远都压）；高处按 zFade 压得轻一点（high）；
  亮的赭黄茎在暗里变成一条亮黄绿线（stemLit）。各采样一次：`Lulu/Leaf`（反射相机里也压）、`Lulu/Flat`（茎、草、花头）、
  `Lulu/RiverGround` 的 `_Painted`、`Lulu/Water` 的 `_Painted`（只按低叶，压向深青，放在倒影和横纹之后、颗粒之前，同 Blender）。
  船、桨、Lulu、小狗是 `Lulu/Toon`，不采样，不压暗。
- **远处的深色**：Blender 在合成器里按 Z 通道把 6–30 m 的东西压向 (0.07, 0.27, 0.19)，强度 0.75，天不算。游戏里原来没有这一步，
  远处的叶子只进了很淡的空气（`canopyAir` 0.007/m），所以远墙是亮的青灰。现在加在每个河的着色器最后（空气之后，`LRDepth`），
  地面和水按 `_Painted` 混。天不受影响。
- **颜色的坑**：`Shader.SetGlobalColor` 在这台工程里不做 sRGB→线性的转换（实测 run_20261116_river3：远处变成把 sRGB 数当线性数的
  淡青灰）。全局颜色一律用 `color.linear` 走 `SetGlobalVector`（`TimeOfDay` 原来就是这样做的）。
- 只在第三章生效，进出 1.5 秒渐变；河卸载时归零。别的章不受影响。

### 9.3 摆放时避开穿插

- `RiverLife.Untangle()`：摆完以后按摆放顺序逐片检查（圆盘模型，算法同 `Tools/diag/leaf_untangle.py`），和之前摆的叶子相交就按
  顺序试：上下挪、往对方叶面方向转（更平行）再稍抬、缩小、横向挪；不消耗随机数，布局其余不变。不往河中间挪、靠近船道的不往下
  挪、叶缘不降低（第一版没有这条，叶子挪进镜头前，河段掉了约 10 帧，run river9–11）。TALL、FAR 可以挪两倍远。远墙对远墙不管。
- 结果：检查 8562 片，挪了 1697 片，去掉 11 片小叶，还有 1082 片和之前的叶相交（大叶，不去掉；多数在画面里被别的叶挡着，没有逐个查）。
  算一次约 0.7–1.1 秒。放在主线程时图书馆结尾把河流进来那一帧卡了 1.07 秒（`run_20261116_full1`，原来 0.2 秒），所以改到工作线程：
  先按原布局画，算完再换进来、重做分桶、再画暗图（`run_20261116_full2`：图书馆最差一帧 183 ms）。结果存在静态缓存里，
  同一次游戏里再加载河（塔、尾声）直接用。
- **没做游戏里的 ID 图验证**（第 2 条），只用截图肉眼查。
- 茎穿叶没处理。

### 9.4 参数（这一节新增）

| 在哪 | 参数 | 默认 | 管什么 |
| --- | --- | --- | --- |
| `RiverLook.cs`（写进 `Resources/River/dark_look.asset`） | `DARK` / `DARK_COLOUR` / `DARK_KEEP` | 1 / (0.03, 0.19, 0.14) / 0.04 | 叶下的暗：总强度、颜色、留多少本色 |
| 同上 | `DARK_REACH` / `DARK_LOW_Z` / `DARK_MARGIN` / `DARK_SOFT` | 2.6 / (0.6, 1.2) / 0.45 / 0.35 | 叶子只被多近的上方叶压；多低以下不管远近；高出多少才算被盖；边多软（米） |
| 同上 | `DARK_Z_FADE` / `DARK_HIGH` | (2.5, 7) / 0.85 | 高处压得轻一点 |
| 同上 | `DARK_STEM_LIT` / `DARK_GROUND` / `DARK_WATER` / `DARK_WATER_COLOUR` / `DARK_LOW_CUT` | (0.40, 0.60, 0.20) / 0.9 / 0.7 / (0.22, 0.48, 0.44) / 5 | 亮茎在暗里的颜色；岸和水的份额、水压向的颜色；水和浮叶只算多低的叶 |
| 同上 | `DARK_EDGE_BLUR` / `DARK_OCC_SCALE` / `DARK_MAP_RES` / `maxTexels` | 0.12 m / 1 / 0.08 m / 1200 万 | 图的模糊、圆盘半径比例、分辨率和上限 |
| 同上 | `DARK_K`（每个材质的 `_DarkK`） | 叶 NEAR/LOW/MID 1、TALL 0.8、FAR 0.6、PAD 0.7、OLD 0.8；茎 1、草 0.9、花 0.15、花苞 0.2、莲蓬 0.6 | 每种东西被压的份额（`DARK_LAYER`、`DARK_MAT`） |
| 同上 | `LIGHT_DEPTH` / `LIGHT_DEPTH_COLOUR` / `LIGHT_DEPTH_RANGE` | 0.75 / (0.07, 0.27, 0.19) / (6, 30) m | 远处的深色 |
| `RiverLife` | `untangle` 和 `untangleMinCut` / `RimK` / `Bowl` / `MaxLift` / `MaxShift` / `MinScale` / `SkipBelow` / `FarWall` | on；0.08 / 0.92 / 0.05 / 0.4 m / 0.5 m / 0.75 / 1.2 m / off | 摆放时避开穿插，见 9.3 |
| 命令行（测试用） | `-perf-dark off`、`-perf-untangle off`、`-autopilot-compare dark` | — | 关掉暗（和远处深色）；关掉避让；同一帧拍有暗和没暗 |

### 9.5 记录（2026-11-16）

- 检查：编译 0 error（新文件第一次编译的过时 CS0246，第二次就好）；BuildAll（`all scenes built`，`RiverLook` 写了 `dark_look`）；
  测试 15/15；出包 0 error（唯一 shader warning 是原来的 Painterly pow）；第三章 `run_20261116_river14`、五章 `run_20261116_full1`
  和最终包的五章 `run_20261116_full2`：都没有 STUCK/ERROR/Exception/Fail，有 `route complete`，河 4.70 分钟。
- 帧率（河段，`-autopilot-stop river`，同一个包前后连跑，机器越跑越热，同一配置也差 ±8）：换圆叶子后 115；加暗 112；避让第一版 90–93
  （关掉避让 100–105）；限制避让方向后 106（同时关掉避让 98）；最终第三章 98；五章跑里的河段 100（3b 的五章跑也是 100）。
  别的章：荒原 344、图书馆 279、音乐厅 216、塔 200、尾声 346。
- 对比图：`Logs/previews/round/game_vs_approved.jpg`（左通过版、右游戏最接近的截图）、`Logs/previews/round/dark_onoff.jpg`（同一帧有暗和没暗）。

## 10. 游戏里的河第二趟（2026-11-16）：水、远墙、穿插、挡船的近叶、香蒲

对照的还是 `Docs/shots/river/approved_20261116_*.png`。起点是 `run_20261116_river14`。

### 10.1 水偏白

- **原因**（按取样排除）：游戏的叶顶比 Blender 漏的天多，倒影里浅色（天）的份额大；倒影的「浅端」`_ReflLight` 和水的底色本身就是
  Blender 里最淡的那档；倒影在河中间（`_ReflOpenFade` 0.55）和镜头前（`_ReflNearFade` 0.5）还被削掉一半，削掉的地方露出的是
  更白的底色。`LIGHT_DEPTH` 是作用到水上的（`LuluWater` 在空气之后 `lerp(col, LRDepth(col, dist), painted)`，9.2），叶下的暗在水上
  的份额（`DARK_WATER` 0.7）没动。反射相机里的叶子是压过暗的（`Lulu/Leaf` 的反射分支也调 `LRDark`），没有逐像素核对。
- **改了什么**（`SceneBuilder.Spaces.cs` 的水材质，重建场景生效）：`_ReflMonoRange` (0.42, 0.9) → (0.5, 0.95)（叶子的中间调更多地归到深绿）；
  `_ReflLight` (0.86, 0.96, 0.93) → (0.66, 0.82, 0.74)；`_PaintBase` (0.78, 0.93, 0.89) → (0.68, 0.85, 0.77)、`_PaintStroke` → (0.80, 0.92, 0.86)、
  `_PaintDeep` → (0.36, 0.63, 0.53)（略暗、偏绿，原来偏青）；`_ReflNearFade` 0.5 → 0.3、`_ReflOpenFade` 0.55 → 0.2。
- **取样**（水面区域的中位色和明度中位数，去掉橙色的船和鱼；`Tools` 外的一次性脚本，区域见报告）：

| | 中位 RGB | 明度中位 | 明度 10% / 90% |
| --- | --- | --- | --- |
| 通过版 boat | (120, 165, 140) | 153 | 61 / 223 |
| 通过版 low | (106, 149, 126) | 138 | 54 / 181 |
| 游戏 river14 划船（key3） | (144, 181, 163) | 172 | 88 / 208 |
| 游戏 river14 开阔段（t0206） | (146, 184, 171) | 176 | 97 / 229 |
| 游戏 新 划船（key3，river25） | (103, 143, 120) | 133 | 91 / 190 |
| 游戏 新 开阔段（t0205，river25） | (107, 147, 126) | 136 | 91 / 209 |

  明度和色相（绿压过青）到了两张通过版之间。还差的：通过版的水暗部更深（10% 分位 54–61，游戏约 90–100），是大块深绿倒影；
  游戏的倒影深色块还是少，要再压就得动倒影里叶子的量（反射相机看到的东西），这一趟没动。

### 10.2 远墙的「尖塔」

- `RiverLife.farFace`（默认 0.3，对应 Blender `LEAF_FAR_FACE`）：FAR 层立叶的朝向在随机转过以后，再往「迎着上游、对着镜头」的方向
  转这么多（`Slerp(face, -t, farFace)`），不多抽随机数。
- **但开阔段那一排尖塔不是远叶**：把 `river_cams.txt` 的镜头和 `-river-dump` 的布局投回截图（FAR 叶画圈）对过，尖的灰绿锥形是
  `SceneBuilder.Spaces.cs` 的 `GardenTrees`（`plant_cypress`、Lulu/Toon），是 2026-11-11 Roma 要的「后花园」柏树。远叶本身在那里是
  深绿的圆片，没有尖。柏树要不要换、换成什么，属于改 Roma 定过的场景内容，留给主管问。

### 10.3 穿插：游戏里的 ID 图验证和第二遍避让

- **验证工具**：`Lulu.exe -river-dump <文件>` 把最终布局（每片叶：叶脐、法线、半径、网格、层、茎号；每根茎：脚、顶）写成文本；
  autopilot 在河里每拍一张图，就往 `river_cams.txt` 记下这一帧的镜头（位置、朝向、视角）。`python Tools/diag/game_seams.py <布局> <run 文件夹>
  [--over] [--json]` 按每个镜头把叶子当圆盘画成「实例号 + 距离」图（640 宽），用 `leaf_seams.py` 同样的判据找相邻像素同深度的
  两片叶（浮叶对浮叶不算），再拿每根茎（直线）去穿每片圆盘，交点没被更近的叶挡住就算看得见。`--over` 在截图上画框和圈。
  茎在着色器里还会弯一点，所以茎的数是近似的。
- **第二遍**（`RiverLife.UntangleMore`，在第一遍之后、同一个工作线程）：
  - 叶对叶：还有交的叶，一次只解一对：缩小（到 `untangleMinScale` 0.75）、往对方叶面转（一半或完全平行）、抬高，组合着试，
    再试缩小加横挪；**新位置只要清掉这一对、又不新增它原来没有的交就收**（要求一次清掉所有交的版本，挤在一起的叶几乎找不到
    位置，run river16/17）。自己挪不动就挪对方，同一规则。远墙对远墙也算（`untangleSecondFarWall`，开头那段远墙离镜头近，看得见）。
  - 茎穿叶：先挪茎脚（最多 `untangleStemFoot` 1 m，不往河中间），不行挪被穿的叶，再不行挪茎自己的叶（茎顶跟着走）。
    远茎穿远墙不管。试过把被穿的叶顺着离开茎的方向直接推开（最多 1.2 m，run river20）：纸面上多清了 350 根，看得见的一根没少，
    关键帧里反而新增了叶对叶的交，没留。
  - 规则和第一遍一样：不往河中间挪，船道上方的叶缘不降低。
  - 为了快，每片叶、每根茎的邻居先算好一次，叶的位置法线放平数组（按格子查、用 List 里的结构体时一趟 11–16 秒）。现在两遍加起来
    `-chapter 3` 时约 5–6 秒，五章跑里和图书馆同时算是 8.6 秒，全在工作线程上（图书馆最差一帧 190 ms，上一趟 183）。正常玩的时候
    河在图书馆末尾流进来，到进第三章 4 倍速下还有 24 秒（游戏时间一分半），看不到；用 `-chapter 3` 直接进河时，开头约 6 秒是没避让
    的布局，然后换掉（会跳一下）。
- **看得见的穿插**（第三章 11 张河段截图合计，640 宽的 ID 图）：

| | 叶对叶（对数 / 像素） | 茎穿叶 |
| --- | --- | --- |
| 之前（river15，只有第一遍） | 235 / 4187 | 408 |
| 之后（river25，最终的包） | 74 / 866 | 223 |

  剩下的叶对叶大多是两片都靠船道的近叶（不能往下、不能往河中间），茎穿叶大多从叶子半径一半处穿过（要挪 1 m 以上才清得掉）。
  茎里约 24 根是远茎穿远墙、约 40 根是花和莲蓬的茎（没有自己的叶，顶不能挪）。

### 10.4 挡住船的近叶

- **原来**：只有材质上的 `_NearFade` (0.9, 1.15) m，全画面一样，像素哈希抖动 clip。船在镜头前 5.4 m（划船）/ 3.8 m（坐船飘），
  1.2–4.5 m 里的叶子整片挡住船（river14 t0125）。
- **现在**：`LRNearFade` 在画面中间（船和 Lulu 所在的椭圆，`nearCentre` (0.5, 0.42)、`nearHalf` (0.28, 0.36)、`nearSoft` 0.35）用更远的一档
  a..b，画面边上还是材质自己的 0.9–1.15 m，叶子在边上做前景框。三档（`RiverLife.nearTier`，`nearTiers`）：1 = 1.5–2.3 m，**2 = 2.2–3.2 m（默认）**，
  3 = 3.0–4.2 m。中间那一块溶解改成 24 px 的两层值噪声（`nearGrain`），原来一粒一粒的像素在大面积上是一片沙。
- 同一帧比较：`-autopilot-compare nearfade` 每张河段截图拍四档，并且在「镜头到 Lulu 之间 1.2–4.5 m 有叶」的时刻多拍（`RiverLife.LeafInTheWay`，
  最多 6 次）。联系表 `Logs/previews/round/nearfade_settings.jpg`（run river24，四行四档）。3 档会把 4 m 外的花苞也吃出洞，所以默认 2。

### 10.5 香蒲

- 河里的 `BankCattails` 和水声处的香蒲（`plant_cattail*` 的旧草模）改用 `Resources/Materials/River/cattail`（`Lulu/Flat`，`RiverLife.PaintCattails` 运行时换材质，
  关投影）：按顶点色的三个键色重映射成通过版取样的颜色：头 (0.15, 0.055, 0.024) 深褐、茎和叶 (0.13, 0.26, 0.07) / (0.09, 0.21, 0.06) 深绿；
  参与叶下的暗（`_DarkK` 0.9，不走亮茎那条）。464 个渲染器。
- **方块感在模型本身**：114 / 132 个面，头是 4–6 边的棱柱，平涂以后颜色对了，近看轮廓还是方的。要圆的得换资产（花钱），这一趟没做。

### 10.6 其他

- **38_ch3 那张全褐的图**：`-chapter N` 跑到尾声回标题以后，标题按测试入口又开了第 N 章，autopilot 在退出前 3 秒里照常拍了「换章」
  那一张，那时河还没流进来，镜头看到的是一片泥地。现在路线走完以后不再拍换章图（`Autopilot.cs` 一行），回标题那张 `ch0` 也一起没了。
- 新的测试开关：`-river-dump`、`river_cams.txt`、`-autopilot-compare nearfade`。

### 10.7 参数（这一节新增或改动）

| 在哪 | 参数 | 默认 | 管什么 |
| --- | --- | --- | --- |
| `RiverLife` | `farFace` | 0.3 | FAR 层转向镜头多少（Blender `LEAF_FAR_FACE`） |
| 同上 | `untangleSecond` / `untangleStems` / `untangleStemFoot` / `untangleSecondFarWall` | on / on / 1 m / on | 第二遍避让，见 10.3 |
| 同上 | `nearTier` / `nearTiers` / `nearCentre` / `nearHalf` / `nearSoft` / `nearGrain` | 2 / (0, 1.5–2.3, 2.2–3.2, 3.0–4.2) / (0.5, 0.42) / (0.28, 0.36) / 0.35 / (24 px, 0.05, 0.8) | 画面中间的近叶溶解，见 10.4 |
| 同上 | `flatCattails` | on | 香蒲换平涂 |
| 水材质（`SceneBuilder.Spaces.cs`） | `_ReflMonoRange` / `_ReflLight` / `_PaintBase` / `_PaintStroke` / `_PaintDeep` / `_ReflNearFade` / `_ReflOpenFade` | 见 10.1 | 水的明度和色相 |
| `RiverLook.cs` | `CattailHead` / `CattailStem` / `CattailStemDark` | 见 10.5 | 香蒲的颜色 |

### 10.8 记录（2026-11-16）

- 检查：编译 0 error 0 warning；BuildAll（`all scenes built`）；测试 15/15；出包 0 error；第三章 `run_20261116_river25`、五章
  `run_20261116_full3`：都没有 STUCK/ERROR/Exception/Fail，有 `route complete`，河 4.70 分钟，最后不再有全褐的图。
- 帧率：五章跑里的河段 105（上一趟 100），第三章 105；中间几次第三章 102–116（同一配置差 ±8）。别的章：荒原 345、图书馆 264（最差一帧
  190 ms）、音乐厅 231、塔 210、尾声 363。
- 图：`Logs/previews/round/game_vs_approved.jpg`（左通过版、右 river25）、`Logs/previews/round/game_before_after.jpg`（左 river14、右 river25，
  同样的时刻；t0045 那张两次拍到的不是同一个镜头）、`Logs/previews/round/nearfade_settings.jpg`（近叶的四档，同一帧）。

## 11. 真光（2026-11-22）

Roma 否了溪流的渲染、颜色、光影（不受光的平涂），要第一章那样的真光；形、资产、摆放、流程不动。主管在 Blender（Cycles）里定了「真光的溪流」
（`Tools/blender/river/scene_underwater.py --stream`：`STREAM` 盖在 LOOK 块上；材质是 `cycles_kit.py` 的 `thin()`、`solid()`、`fog()`），
Roma 说可以进 Unity。这一节是 U1：把游戏里的溪流换成这套光。岸的起伏（U2）、真的鱼（U3）、落水（U4）不在这一节。

### 11.1 做法

- **总开关是一个全局数 `_LuluRiverLit`**（0 = 平涂，和以前完全一样；1 = 真光；中间混合），不是 shader keyword，包里不会剥掉变体。
  由 `RiverLight` 每帧设：只在第三章里升到 1（`fade` 1.5 秒进出），别的章、河卸载以后都是 0。
- **平涂算出来的颜色当 albedo**（Blender 里也是：`cycles_kit.convert()` 拿 `scene_layers` 的平涂色当底色，`DARK=0` 等画出来的暗关掉），
  再手算光照，不走 URP 的光照（同第一章 `AlpinePlant.hlsl ALThin`）：
  - 薄片（叶、浮叶、枯叶、茎、草、香蒲、花、花苞）：`(1 − trans) × albedo × (看得见那一面的太阳 + 天光) + trans × (albedo 往 tint 混 mix) × gain × (背面来的太阳 + 背面的天光)`；
    叶子的透光里有 `LEAF_VEINS` 的深色叶脉。在影子里太阳还剩 `pass × pass_tint`（Cycles 里阴影射线上带颜色的透过）。
  - 实体（岸、莲蓬）：`albedo × (太阳 + 天光)`，可留 `own` 份不受光的固有色。
  - 水：平涂的水（倒影、笔触、横纹、颗粒都保留）当作「玻璃」，在叶影里压到 `water.shadow`、在叶顶下压到 `water.cover`；上面盖 `water.matte`
    份被太阳和天光照的哑光水色 `water.murk`（Blender `DESC_WATER_SCATTER` / `DESC_WATER_MURK`），叶影完整地落在这一份上。`copyDepthMode` 没动。
  - 鱼（`fish_*`，`_LitKind` 0）不变（U3 的事）。涟漪不变。
- **落影**：URP 主光阴影（4 级级联，4096，硬阴影：工程没开软阴影）。查找点沿薄片朝太阳的一面挪 `shadow.offset` 米，薄片不自己挡自己。
  投影的叶层：NEAR、LOW、MID、TALL、枯叶（`shadow.*` 可开关），镜头前后 `shadow.range` 米的桶。
- **天光被叶顶挡掉**：Cycles 的叶顶自己会挡天光，游戏里没有。用 §9 的暗图（每个点上方最高的叶面）判断头上有没有叶，有就把天光乘
  `sky.cover × sky.cover_tint`。暗图照画（`dark.keep` 0 时它只给天光用，不再压色）。
- **空气**：Blender 的 `fog()`：离眼睛 `air.start` 米以外按 `(1 − exp(−(d − start)/dist)) × amount` 混进空气色，空气色从水面的 `air.low`（深青绿）
  到 `air.low_top` 米高的 `air.colour`（暖黄绿）。在片元里算（`LuluRiver.hlsl LRAir`），不用体积雾。旧的荷叶下空气（TimeOfDay）留 `air.old_k`（默认 0），
  §9 的远处深色（LIGHT_DEPTH）留 `depth.keep`（默认 0）。
- **太阳（调查结果）**：全片只有一个太阳，`00_Boot` 的平行光，挂在 `TimeOfDay.sun`。`TimeOfDay.Apply()` 每帧（`Update`）按钟点设它的方向、颜色、强度、
  `shadowStrength`（第三章钟点目标 0.45）。它本来就有实时阴影（URP 阴影距离 90 米），但河的着色器不受光，以前影子只落在船、Lulu、小狗上（MID/TALL 叶 35 米内投影）。
  第一章是 `AlpineDirector` 接管（`TimeOfDay.external = true`，自己设太阳，`Release` 时还原）。**这一趟没动 `TimeOfDay`，也没加光**：`RiverLight` 在 `LateUpdate`
  （TimeOfDay 的 `Update` 之后、渲染之前）把同一个太阳转到溪流的方向（仰角 40°，方位从前进方向 +z 往 +x 偏 25°），按 `Lit` 混合；`Lit` 回到 0 后 TimeOfDay
  下一帧自己设回去。§4 没碰。
- **后处理**（照第一章，RECIPE 9.7）：`RiverLight` 自己的 Volume（priority 60，权重 = `Lit`）：不做色调映射、泛光 0、曝光 +0.15 档（`BOATCAM_EXPOSURE`）。
  暗角不在 Volume 里盖（会盖掉调音特写的暗角），而是把 `PostFX.vignetteBase` 在河上降到 `post.vignette`（默认 0），离开时还原。厚涂半径 `post.kuwahara_radius` 2.4
  （Blender 1600 宽上 2 px）。看得见的天换成 Blender 的浅蓝（`sky.seen_*`）。原来河上已经关色调映射（`PostFX.riverPaint`）、泛光阈值 8，这些没动。
- **船、Lulu、小狗**（`Lulu/Toon`，材质没动）：真光里受光、收叶子的影子；每个 renderer 的 `_Hero` 当作「不受光的固有色份额」：船和桨 `boat.own` 0.4
  （Blender `BOAT_OWN`），Lulu `lulu.own` 0、小狗 `dog.own` 0；全局 `_LuluHero` = (1, 1)。Toon 的影子色 `_LuluShadeColor` 在河上换成 `toon.shade`。
  平涂模式还是原来的 `heroFlat` / `heroShade`。

### 11.2 文件

| 文件 | 做什么 |
| --- | --- |
| `Assets/Lulu/Scripts/Chapters/RiverLight.cs`（新） | 默认参数表（Blender 的数）、读覆盖文件（启动时读，之后每秒看一次文件改没改，改了重读）、每帧设全局量、转太阳、Volume、暗角、天、Toon 影子色；Flat 材质的 `_LitKind` 表 |
| `Assets/Lulu/Shaders/LuluRiverLight.hlsl`（新） | `LRShadow`、`LRThin`、`LRSolid`、`LRVeinLine`（要阴影图的部分，只在 forward pass 里 include） |
| `Assets/Lulu/Shaders/LuluRiver.hlsl` | 真光的全局量、`LRSkyAt`、`LRSkyCover`、`LRAir`；`LRFinish` 在真光里换成 Blender 的空气 |
| `LuluLeaf.shader`、`LuluFlat.shader` | 加法线、主光阴影的 multi_compile、真光分支；Flat 加 `_LitKind`（0 不变 = 鱼，1 茎/草/香蒲，2 花瓣，3 实体 = 莲蓬） |
| `LuluWater.shader`、`LuluRiverGround.shader` | 真光分支和空气（只在 `_Painted` 的部分） |
| `RiverLife.cs` | 建 `RiverLight`；真光里按 `shadow.*` 投影；暗图和远处深色按 `dark.keep` / `depth.keep` 缩；英雄的 `_Hero` |
| `Assets/Lulu/Editor/RiverLook.cs` | 把 `_LitKind` 也写进材质（运行时 `RiverLight` 也设，同一张表） |
| `Tools/river/river_tune.json`（新） | 默认覆盖文件：全部参数，值等于默认值 |

### 11.3 怎么用

- 带覆盖文件启动：`Builds/Lulu/Lulu.exe -chapter 3 -river-tune "D:/harvard/ADV 9672/w12-lulu/04_script/lulu/Tools/river/river_tune.json"`。
  扁平 JSON（可写 `//` 注释），删掉一行就回到默认。**游戏开着时改文件、存盘，一秒内生效**（Player.log 里有 `RiverLight: re-read`）。不认识的名字在 Player.log 里警告。
- 切回平涂：覆盖文件里 `"realLight": 0`，或命令行 `-river-light flat`（优先于文件）；`-river-light real` 强制真光。
- 列出所有名字和当前值：`-river-tune-dump "<绝对路径>.txt"`（带 `*` 的是覆盖文件给的）。
- 改默认值：改 `RiverLight.cs` 的 `Defaults` 表并同步 `river_tune.json`，要重新出包。

### 11.4 参数

颜色都是屏幕上的颜色（sRGB，同 LOOK 块），`RiverLight` 转成线性。Cycles 里强度 S 的太阳把白色漫反射面照成 S/π：`sun.strength` 写 Blender 的数，代码里除以 π。

| 名字 | 默认 | 管什么（Blender 出处） |
| --- | --- | --- |
| `realLight` / `fade` | 1 / 1.5 | 总开关；进出第三章的过渡秒数 |
| `sun.elevation` / `sun.azimuth` | 40 / 25 | `STREAM SUN_ELEV / SUN_AZ`。方位：从前进方向 +z 往 +x 的度数（Blender 从 +y 往 +x，+y 是镜头看的方向 = Unity +z） |
| `sun.strength` / `sun.colour` | 4.5 / (1, 0.95, 0.80) | `SUN_STRENGTH`、`SUN_COLOUR`；着色器拿 strength/π ≈ 1.43 |
| `sun.plant_k` / `sun.unity_k` | 1 / 1 | 河自己的着色器受的太阳 ×；URP 平行光（Toon：Lulu、船、小狗）强度 = strength/π × 它 |
| `sky.top` / `sky.horizon` / `sky.light` / `sky.up_mix` | (0.50,0.72,0.95) / (0.80,0.90,0.95) / 1.2 / 0.6 | `DESC_SKY_TOP`、`DESC_SKY_HORIZON`、`STREAM DESC_SKY_LIGHT`。朝上的面 = lerp(地平线, 头顶, up_mix) × light；侧面 = 地平线 × light/2 + 地面光/2；朝下 = 地面光 |
| `sky.ground` / `sky.ground_light` | (0.30,0.50,0.45) / 0.35 | 从下面来的光（水和岸的反光）。估的：Cycles 路径追踪自带 |
| `sky.cover_on` / `sky.cover` / `sky.cover_tint` / `sky.cover_margin` / `sky.cover_soft` | 1 / 0.3 / (0.55,0.85,0.75) / 0.45 / 0.6 | 叶顶下天光剩多少、什么颜色；上方的叶高出多少米才算、多少米内渐进。估的 |
| `sky.seen_on` / `sky.seen_top` / `sky.seen_horizon` | 1 / 同 sky.top / 同 sky.horizon | 镜头看到的天 |
| `shadow.strength` / `shadow.offset` / `shadow.along` | 1 / 0.06 / 0.02 | 落影算多少；查找点挪出薄片多少米、沿太阳挪多少米（防自阴影） |
| `shadow.range` / `shadow.near,low,mid,tall,far,old,pad` / `shadow.stems` / `shadow.heads` | 45 / 1,1,1,1,0,1,0 / 0 / 0 | 投影的范围和叶层；叶茎；花头和花茎 |
| `shadow.distance` | 90 | 河上的 URP 阴影距离（0 = 工程的） |
| `leaf.trans` / `leaf.mix` / `leaf.gain` / `leaf.tint` | 0.72 / 0.35 / 1.5 / (0.80,0.92,0.22) | `LEAF_TRANS`、`STREAM LEAF_TRANS_MIX`、`LEAF_TRANS_GAIN`、`LEAF_TRANS_TINT` |
| `leaf.pass` / `leaf.pass_tint` | 0.15 / (0.40,0.85,0.70) | 影子里透下来的光：`LEAF_SHADOW_PASS`、`STREAM LEAF_SHADOW_TINT`（影子的深浅主要靠它和 `sky.cover`） |
| `leaf.own` | 0 | 叶子画的颜色不受光的份额 |
| `leaf.veins` / `leaf.vein_dark` / `leaf.vein_width` | 18 / 0.55 / 0.06 | `LEAF_VEINS`、`LEAF_VEIN_DARK`、`LEAF_VEIN_WIDTH` |
| `stem.trans` / `stem.mix` / `stem.gain` / `stem.pass` / `stem.own` | 0.45 / 0.35 / 1.5 / 0.075 / 0 | `STEM_TRANS`；颜色同叶子；pass = `LEAF_SHADOW_PASS` × 0.5（`convert()` 里这样写）。草、香蒲、码头高草也用这一组 |
| `flower.trans` / `flower.mix` / `flower.gain` / `flower.tint` | 0.80 / 0.5 / 1.6 / (1,0.66,0.70) | `FLOWER_TRANS`、`FLOWER_TRANS_MIX`、`STREAM FLOWER_TRANS_GAIN`、`STREAM FLOWER_TRANS_TINT` |
| `flower.pass` / `flower.pass_tint` / `flower.own` | 0.55 / (1,0.55,0.55) / 0 | `FLOWER_SHADOW_PASS`、`FLOWER_SHADOW_TINT` |
| `bank.albedo_k` / `bank.own` / `seed.albedo_k` | 1 / 0 / 1 | 岸的画色当 albedo 的倍数、不受光份额（莲蓬共用）；莲蓬的倍数 |
| `air.amount` / `air.start` / `air.dist` | 0.45 / 7 / 22 | `STREAM AIR`、`AIR_START`、`AIR_DIST` |
| `air.colour` / `air.low` / `air.low_top` | (0.72,0.92,0.66) / (0.20,0.46,0.44) / 3 | `AIR_COLOUR`、`STREAM AIR_LOW`、`AIR_LOW_TOP` |
| `air.old_k` / `air.water_k` | 0 / 1 | 旧的荷叶下空气留多少；水上的空气份额 |
| `water.matte` / `water.murk` | 0.3 / (0.45,0.74,0.70) | `STREAM DESC_WATER_SCATTER`、`STREAM DESC_WATER_MURK` |
| `water.shadow` / `water.cover` / `water.tint` | 0.55 / 0.8 / (1,1,1) | 平涂的水在叶影里、叶顶下的亮度；乘的颜色（估的：Blender 的水是玻璃，没有对应的数） |
| `boat.own` / `lulu.own` / `dog.own` | 0.4 / 0 / 0 | 不受光的固有色份额（`BOAT_OWN`） |
| `toon.shade_on` / `toon.shade` | 1 / (0.42,0.55,0.55) | Toon 的影子色（Lulu、船、小狗的背光面和影子） |
| `dark.keep` / `depth.keep` | 0 / 0 | §9 画出来的叶下暗、远处深色在真光里留多少 |
| `post.exposure` / `post.tonemap` / `post.bloom` / `post.vignette` / `post.kuwahara_radius` | 0.15 / 0 / 0 / 0 / 2.4 | `BOATCAM_EXPOSURE`；0 无、1 Neutral、2 ACES；泛光；基础暗角；厚涂半径（0 = 不管，用 TimeOfDay 的 3） |

### 11.5 记录（2026-11-22）

- 检查：编译 0 error、无新 warning；测试 18/18；出包 0 error（第一次出包时 `Lulu/Leaf`、`Lulu/Flat` 报 `LerpWhiteTo` 未定义：`LuluRiverLight.hlsl` 先 include
  `CommonMaterial.hlsl` 修好；新 `.cs` 的过时 CS0246 在同一次出包里重跑后消失）。
- 自动通关（1920×1080，4 倍速，`-chapter 3`）：`run_20261122_river1`（真光，一路跑到尾声）：无 STUCK/ERROR/Exception/Fail，有 `route complete`；
  `run_20261122_river3`（改了法线朝向以后的最终包，`-autopilot-stop river`）干净；`run_20261122_river2`（`-river-light flat`）的划船关键帧和改之前的包
  （`run_20261122_river0`）看上去一样。`run_20261122_river4` 是诊断：阴影和叶顶挡天光都关掉，确认前景浮叶发暗是落影不是法线。
- 帧率（河段平均）：改之前的包 169；新包平涂 154；新包真光 149（river1）/ 150（river3）。真光最差一帧 river1 297 ms（第一次进河，新变体编译或避让换布局，没查），river3 76 ms。
- 看图发现、留给调的：水在叶影里压得比浮叶轻（浮叶整片深绿，水只暗一点）；花偏奶白、逆光时一片瓣发红，不够珊瑚粉；码头高草逆光是很亮的柠檬绿；
  开阔段水偏薄荷白。

### 11.6 第二趟：光影的质地（2026-11-22）

Roma 看了第一趟：「整体的光影感觉跟 blender 你给我看的对不上」。结构不变，改质地。逐条查到的原因和做法：

1. **影子是硬剪影**。工程没开 URP 软阴影（`m_SoftShadowsSupported: 0`），每个像素查一次阴影图，边缘是阴影图的像素边。没去动 URP 资产（开软阴影要
   重编所有着色器的变体，而且是全片的开关）：在 `LRShadow` 里自己做软阴影：垂直于太阳方向的圆盘上取 `shadow.taps` 个点（Vogel 螺旋，每个点按世界坐标的哈希转一下，
   颗粒被厚涂滤镜化开），半径 = `shadow.soft` + `shadow.soft_k` × 这一点上方叶面有多高（取自 §9 暗图），上限 `shadow.soft_max`：贴着浮叶的叶子投的影子清楚，
   4 米高的叶顶投到水上的影子又宽又软。水上的影子半径再乘 `water.shadow_soft`，深浅乘 `water.shadow_k`。阴影查找自己写（`LRShadowTap`，等于 URP 的硬查找），
   因为在循环里调 URP 的 `MainLightRealtimeShadow` 会报除零的 shader warning。对别的章节没有影响（URP 资产和 Boot 都没动）。Lulu、船、小狗（`Lulu/Toon`）收的还是 URP 的硬影子。
2. **一片叶子被切成几块明暗分明的面**。叶子 FBX 是平滑法线（`export_river_assets.py` `use_smooth = True`，导入设置是读文件里的法线），不是硬法线。原因有三个，
   都在着色器里：
   - 硬阴影落在叶子上（第 1 条）；
   - 第一趟最后加的「法线转向眼睛那一面」（`LRFaceEye`，后来改成按三角形面判断的 `LRSheetNormal`）：弯的叶子、卷的花瓣把背面转向眼睛的地方，一个三角形一个三角形地
     在「受光面的光」和「透射的光」之间跳，成了一条锯齿状的硬边（花瓣尖上最明显：阴影全关掉以后照样有，`run_20261122_river11`）；
   - 受光到背光是 Lambert，过渡窄。
   做法：`LRThinSoft`：不再把法线翻向眼睛，「看见法线这一面」和「看见另一面」的光各算一次（同两项，互换），按平滑法线对眼睛的朝向在 `*.face_soft` 宽的带里混合；
   受光和透射都用 wrap（`*.wrap`，half-lambert 式的柔过渡）；叶子的法线往自己的平均朝向拉 `leaf.flatten`（花瓣往花头的上方拉 `flower.flatten`）。没改 FBX 和 Prefab。
   叶子画出来的晕染色块（`WASH_HARD` 0.05）本来就是硬边，那是平涂版的画法，属于 albedo，没动。
3. **叶顶下要么全亮要么全暗**。天光遮挡原来过了 margin 就是满的。现在按「上方叶面高出多少」连续加深（`sky.cover_depth` 米到约 63%），越往下、越靠茎和岸越暗；
   加两项便宜的反弹光（`LRAmbient`）：叶顶下来自上方亮叶的黄绿（`bounce.leaf` × 遮挡程度，朝上的面多），水面附近来自水的青绿（`bounce.water`，按离水面高度
   `bounce.water_height` 衰减，朝下的面多）。
4. **水**：真光里颗粒乘 `water.grain`（默认 0.1），倒影乘 `water.refl`，水自己的颜色在倒影之下往深青绿 `water.deep` 拉 `water.deep_k`，叶影的深浅 `water.shadow_k`、软硬 `water.shadow_soft`。倒影保留。
5. **空气**：查过，所有河的着色器都走 `LRFinish` 或同样的规则：叶（含浮叶、枯叶，`Lulu/Leaf`）、茎、草、香蒲、花、花苞、莲蓬、码头高草、金鱼（`Lulu/Flat`，`_LitKind` 0 也走）、
   涟漪和尾迹（`Lulu/Ripple`）、水和岸（只在 `_Painted` 的部分；码头小池以外的水和岸都是 `_Painted`）。**没有走的**：`Lulu/Toon` 的东西（船、Lulu、小狗、花园段的柏树
   `plant_cypress`、岸上的 `env_rock`），它们只吃旧的 `_LuluAerial`，开阔段远处的柏树会显得实；不在这一趟的范围（Toon 不动）。
6. **花瓣一瓣亮一瓣暗、有条纹**：主要是第 2 条的面翻转（锯齿边）。另一个原因是花的顶点色按三个键色「最近的赢」重映射，奶白和珊瑚之间是硬边：真光里改成按距离软混合（`flower.key_soft`）。
   花的网格本身是低面数的平面瓣，瓣和瓣之间的明暗差还在（软了）。

**新增参数**（`RiverLight.cs` 的 `Defaults` 和 `Tools/river/river_tune.json` 都有）：

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `shadow.soft` / `shadow.soft_k` / `shadow.soft_max` / `shadow.taps` | 0.04 / 0.12 / 0.6 / 8 | 半影半径（m）= soft + soft_k × 上方叶面的高度（m），上限 soft_max；每像素查几次（1 = 第一趟的硬影子，最多 16） |
| `leaf.wrap` / `stem.wrap` / `flower.wrap` / `bank.wrap` | 0.5 / 0.4 / 0.6 / 0.2 | 受光到背光的过渡有多柔（0 = Lambert） |
| `leaf.flatten` / `flower.flatten` | 0.35 / 0.6 | 法线往叶子自己的平均朝向 / 花头的上方拉多少（一片叶一个柔的渐变） |
| `leaf.face_soft` / `stem.face_soft` / `flower.face_soft` | 0.3 / 0.3 / 0.4 | 薄片把另一面转向眼睛时，光在多宽的带里（对眼睛的 cos）渐变过去（0 = 逐三角形硬切） |
| `flower.key_soft` | 0.4 | 花瓣三个键色（内面奶白、外面珊瑚、花心黄）软混合的程度（0 = 平涂版的硬色块） |
| `sky.cover_depth` | 0.4 | 叶顶下多少米遮挡到约 63%（暗往里越来越深；0 = 第一趟的一下全满） |
| `bounce.leaf` / `bounce.leaf_k` | (0.70,0.90,0.35) / 0.15 | 叶顶下来自上方亮叶的反弹光颜色和强度 |
| `bounce.water` / `bounce.water_k` / `bounce.water_height` | (0.30,0.62,0.58) / 0.15 / 1.5 | 来自水面的反弹光颜色、强度，离水面多高衰减到约 37% |
| `water.grain` / `water.refl` | 0.1 / 1 | 真光里水上的白颗粒、倒影（乘平涂版自己的） |
| `water.deep` / `water.deep_k` | (0.12,0.42,0.40) / 0.5 | 水自己的颜色往这个深青绿拉多少（在倒影下面） |
| `water.shadow_soft` / `water.shadow_k` | 1.0 / 0.85 | 水上叶影的半影 ×、深浅 |

主管调过的值（`sky.cover` 0.55、`shadow.strength` 0.88、`leaf.pass` 0.25、`leaf.own` 0.10、花的 4 个、`water.matte` 0.45、`water.murk`、`post.exposure` 0.05）没动。

**记录**：编译 0 error 0 warning；测试 18/18；出包 0 error，河的着色器 0 warning。自动通关（`-chapter 3 -autopilot-stop river`，带覆盖文件）`run_20261122_river12`
（最终包）无 STUCK/ERROR/Exception/Fail；`run_20261122_river13`（`-river-light flat`）的划船关键帧和第一趟的平涂跑（river2）一样。帧率（河段平均）：改之前 169，
第一趟真光 149–150，第二趟真光 138（river12；river6–10 在 132–142 之间），平涂 151。最差一帧 river12 242 ms（第一次进河时，第一趟也有，没查）。
中间的试跑：river6（第二趟第一版，叶下太亮）、river7、river8、river10（参数试调）、river11（诊断：阴影关掉，花瓣尖的锯齿还在，确认是面翻转）。

### 11.7 第三趟：近叶、水上的浅带、Toon 接进软影和空气、岸的起伏（2026-11-22）

Roma 认可了第二趟的光影（「对的」）。主管之后把 `river_tune.json` 整体压深过，这一趟只往里加行。

**第一段：光的收尾**（开关见各参数）

- **A · 近叶淡出的蚀洞**。原因：近处的叶子（RiverLife 的近处桶用的 `_NEARFADE_ON` 材质副本）按 `LRNearFade` 淡出：用 24 px 的两层值噪声当阈值
  `clip()`（§10.4），叶子在镜头前 2.2–3.2 m（画面中间）里被一块块噪声蚀掉，深色叶子上是一个个洞。不透明的叶子没法真的半透明（也不能挪进透明队列：
  会跳过厚涂滤镜）。做法：真光里不再 clip，改成几何上的退：整片叶（花头同理）按「叶缘最近点到眼睛的距离」围着叶脐平滑地缩小，茎按每个顶点到眼睛的距离往
  茎轴收细，所以边永远是干净的画出来的边。和原来一样分两档：画面中间（船所在）`near.centre`，画面边上 `near.edge`（边上的叶子留着做前景框）。
  `near.smooth` 0 = 回到原来的蚀洞淡出；平涂模式不变。只在顶点着色器里（`LuluRiver.hlsl LRNearScale`），影子不跟着缩（叶子的影子还在）。
- **B · 水面左侧的浅色横带**。原因：平涂水的 `_Streaks`（`WATER_STREAKS`，沿世界 x 的浅色横条纹，`_StreakLen` 8 × 0.6 m，§7 起就有），镜头朝 +z 看时正好是
  横的。真光里乘 `water.streaks`（默认 0 = 去掉）；顺流的浅色笔触 `_Strokes` 也露成 `water.strokes`（默认 1，不变）。
- **C · Lulu/Toon 的硬影子和空气**。`LuluToon.shader` 加全局 `_LuluToonRiver`（x 软影权重、y 空气权重、z 软影半径 ×），由 `RiverLight` 在第三章真光时设
  `toon.soft × Lit`、`toon.air × Lit`，`Lit` 为 0、河卸载（`OnDisable`）时设回 0；从没设过的全局量也是 0。权重为 0 时两段代码都被 `if (w > 0.001)` 跳过，
  输出逐像素和原来一样（别的章节、第一章不受影响；第一章的文件没碰）。权重为 1 时：主光阴影换成 `LRShadow`（同河里的多点软影），`LuluAerial` 之后换成
  `LRAir`（同河里的空气）。船、Lulu、小狗、花园段的柏树、岸上的石头都是 Toon。

**第二段：岸的起伏（U2）**

- 函数照 Blender `scene_layers.py ground_z()` 的 `BANK_ROLL`（Blender (x, y) → Unity (x, z)）：离岸线 `roll.from` 米以外，`roll.size` 尺度的慢起伏，鼓包满高、
  凹处只到五分之一（没有水坑），往岸里略增高；水边的泥滩不动。沿河在码头和水池里不起（`RiverCourse.Wild` 的 z 渐变：z 500–530 进、PoolZ−40 到 PoolZ 出）。
  `RiverCourse.BankRoll` / `BankRollAt`（C#）和 `LuluRiver.hlsl LRBankRoll`（着色器）是同一个公式、同一组数。
- **不用重建场景**：地面网格（`river_valley`）在 `Lulu/RiverGround` 的顶点着色器里按同一函数抬起（`uv2.x` 本来就存着离岸线的米数），法线按坡度改，阴影和深度 pass
  也一样抬（水读深度判断浅水，船和叶子的影子落在起伏上）。`RiverCourse.GroundHeight` = 原来的（改名 `GroundHeightFlat`）+ `BankRoll`，所以 RiverLife 运行时
  摆的东西（叶茎的脚、草、花、莲蓬、立叶随地抬起的 70%）自动跟着地面；场景里 SceneBuilder 摆在平岸上的道具（`BankCattails`、`BankRocks`、`GardenTrees` 里
  的香蒲、石头、柏树）由 `RiverLife.RollProps` 在载入时按各自位置的起伏抬起（日志：`banks' humps 1.1 m; 714 props lifted`）。编辑器里 `RollAmp` 是 0，
  所以烘出来的网格和道具位置都和原来一样，重建场景也不会把起伏烘进去。
- 水面、河道内、船的航线、Z 范围、交互不变（起伏只在岸线 0.5 m 以外）。地面的碰撞体没跟着抬（玩家在河段不上岸）。
- `roll.*` 在河载入、摆放之前读一次（`RiverLight.ApplyGeometry`，RiverLife.Awake 调），**游戏开着时改它们不生效，重启或重新进这一章才行**（叶子的避让和暗图
  都按摆放时的高度算过）。`roll.on` 0 = 回到平的。

**新增参数**（`RiverLight.cs` `Defaults`、`Tools/river/river_tune.json`）

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `near.smooth` | 1 | 1 = 近叶 / 花头围着中心缩小、茎收细（干净的边）；0 = 原来的噪声蚀洞淡出 |
| `near.centre` | [1.6, 3.4] | 画面中间：叶缘离眼睛 x 米时完全退掉，y 米时完整 |
| `near.edge` | [0.5, 1.3] | 画面边上同上（边上的叶子留作前景框） |
| `near.min_scale` / `near.reach` / `near.soft` | 0 / 0.9 / 1 | 最小缩到多少；叶半径算进「最近点」的份额；缓动形状（1 = smoothstep，大 = 先撑住再快退） |
| `water.streaks` / `water.strokes` | 0 / 1 | 真光里平涂水的浅色横条纹（就是那几道浅带）/ 顺流浅笔触，乘它们自己的量 |
| `toon.soft` / `toon.soft_k` / `toon.air` | 1 / 1 | Toon 在溪流里用河的软影的程度、软影半径 ×；用河的空气的程度 |
| `roll.on` / `roll.height` / `roll.size` / `roll.from` | 1 / 1.1 / 3.2 / 0.5 | 岸的起伏开关；高度（m，`BANK_ROLL`，Blender `--stream` 1.1）；尺度（m，`BANK_ROLL_SIZE`）；离岸线多远开始（m，`BANK_ROLL_FROM`） |

**记录**：编译 0 error 0 warning（第一次出包有一条 `pow` 负数的 shader warning，已改）；测试 18/18；出包 0 error，河和 Toon 的着色器 0 warning。
没有重建场景（`30_River` 不在手工场景里，但这一趟不需要）。
自动通关（`-chapter 3 -autopilot-stop river`，带覆盖文件）：第一段 `run_20261122_river15`、第二段 `run_20261122_river16` 都没有 STUCK/ERROR/Exception/Fail。
`run_20261122_river17` 是起伏关掉（`roll.on` 0）的对照，`run_20261122_river18` 是起伏关掉 + `-river-light flat`：和第二趟的平涂跑（river13）同一时刻的
三张图（近景 Lulu、划船、换章）看上去一样，平均灰度差 4–11/255，来自镜头和桨的时机。帧率（河段平均）：第二趟 138；第一段 143；第二段 138；平涂 148。
最差一帧 river16 377 ms、river17 1073 ms（都在进河的头几秒，避让在工作线程上算完换布局的那一下；这一趟没查）。

### 11.8 第四趟：真的金鱼进溪流（U3，2026-11-22）

Roma 否了贴在水面上的平面鱼（「完全都不是真正的在水中渲染出来的感觉，完全是扁平的」），要成群的、真的在水里的立体鱼；Blender 里的立体金鱼他说「好多了」。

- **资产**：`Tools/blender/river/prep_goldfish.py`（共用 `lotus_prep.py`）把 `01_source/generated/assets/fish_goldfish/fish_goldfish_a.glb`、`_c.glb`（Tripo，约 139 万面）
  先焊缝，再按整模记下贴图颜色，collapse 减到 **2400 三角形**（a：1203 顶点，6 条开边；c：1200 顶点，0 开边），头朝向按形状判断（长轴上最粗的一端，同 `scene_underwater.py`），
  转到 Blender −Y（= Unity +Z，同 `boat.py` 的约定），鼻到尾 1 单位，轴心在包围盒中心；贴图颜色写成每个角的顶点色（sRGB），贴图和 UV 丢掉（项目的模型都用顶点色，
  `AssetTool`）。出 `Assets/Art/Generated/river/river_goldfish_a_v1.fbx`、`_c_v1.fbx`；`AssetTool.Sync` 建了 `Prefabs/river/river_goldfish_a/_c.prefab`、AssetLibrary 和
  ASSETS.md 的自动表。预览：`Logs/previews/river_goldfish_a_v1_sheet.png`、`_c_v1_sheet.png`（圆胖身体、大尾鳍都在，没有折角）。
  （Sync 顺带把所有 Prefab 重新序列化了一遍、还往 `prop_fluffball` 里塞了 toon 的 Model（ALPINE_UNITY 写过这个坑）；这些文件已按 HEAD 原样写回，只留了新的鱼。）
- **着色**（`Lulu/RiverFish`，`LuluRiverFish.shader` + `LuluRiverFishWag.hlsl`）：真光里 `LRSolid`（受光面、背光面、软影、叶顶下的天光），留 `fish.own`（Blender `FISH3D_OWN` 0.7）
  份固有色；按在水面下多深（`fish.water_depth`）和多远（`fish.water_dist`）融进水色 `fish.water`（最多 `fish.water_k`）；然后空气（`fish.air_k`）。平涂模式：固有色 + 同样的水色 + 平涂的空气。
  尾巴：顶点着色器里沿身体往后的正弦波（`fish.wag*`），相位按每条鱼的位置错开。材质 `Resources/Materials/River/fish3d`（`RiverLook.SetupFish`），开实例化。
- **水下可见怎么做的**：原来的平面鱼画在水之后（队列 3001）、贴在水面上，所以水的不透明平涂盖不住它。立体鱼改成**不透明、画在水之前**（Geometry+10，在 Water 层，不进倒影，
  有 DepthOnly pass，水的深度图里有它），再让平涂的水**按水下那一点有多深**透出它：`LuluWater` 在真光块之后 `paint = lerp(paint, below, water.see × exp(−深 / water.see_depth))`
  （`below` 是水本来就采的不透明画面、带折射扰动）。所以鱼在水面以下、被水色吃掉、上面还盖着倒影和涟漪；深处的河床仍是平涂的水。代价：离水面 0.3 m 以内的东西都会
  透出来一点（船体水下那截、浅岸的泥、桨叶），这是「清水」的样子，`water.see` 0 = 回到完全不透的平涂水。只在真鱼开着时生效（`RiverLight.realFishOn`），平涂模式也透。
- **群游**（`RiverLife`）：90 群（`fish.schools`），每群 14–26 条（`fish.count`，按「不挤在一起」的条件放，实际 1423 条），一群一种鱼、一个大小（`fish.length` 0.34–0.46 m，个体 ±12%），
  队形按 Blender `FISH3D_SPREAD`（沿路线 ±1.6 m、横向 ±0.55 m，中间密两头窄），整群沿原来那套缓缓弯的循环路线游（`fish.speed`），头朝游的方向，个体在队形里有小的漂移和转向；
  深度 0.05–0.4 m（`fish.depth`，每条自己的，不进河床、太浅就不画）；离船 `fish.avoid` 米内被推开（原来的避让）。实例化绘制，只画镜头前后 75 m 内的群。
  跳鱼（声源 Leaping Fish 的 `FishLeap`，原来是 `prop_fish`）的网格在载入时换成 `river_goldfish_a`（0.4 m，Toon 材质显示顶点色）。
- `fish.real` 0 = 回到原来的平面鱼（重启生效）；旧的平面鱼资产没删。
- **顺手改的**：Toon 的软影在第三趟是 8 个点、每个像素转一下，Toon 的分级光照把那点颗粒变成了 Lulu 和船上的白点（04 特写里看得到）：Toon 改用 `toon.taps` 16 个点、
  `toon.jitter` 0（固定的点阵，没有颗粒）。

**查的两件事（只查、加了参数，默认不变）**
- a. 船周围水面上一格格的白色短线：是船的尾迹（`Lulu/Ripple` 的 `wake` 材质，`RiverLife` 在船速 > 0.2 时画的 V 形，按 Blender `wake_line()` 由一段段短划组成）。加了 `water.wake`（乘它的
  `_WakeAlpha`，默认 1；0 = 不画）。
- b. 上船前在岸上走的两帧：那段是码头的高草（`Thicket`：草、枯叶、香蒲用 `Lulu/Flat` 的 `thicket_*` 材质，真光里按薄片受光；花头用 `flower` / `bud`），脚下是图书馆后门的台阶和
  地面（`GB.Box`，`GreyLit` = `Lulu/Toon`，浅石色）。都吃真光（Toon 也吃河的软影和空气）。比船上亮、平，是因为那里在荷叶区之外（z 461–470，荷叶从 476 起）：头顶没有叶子
  投影、暗图不覆盖那里所以天光不被挡（`sky.cover` 不起作用），草又是逆光透亮的薄片。

**新增参数**（`RiverLight.cs`、`river_tune.json`）

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `fish.real` | 1 | 1 = 立体金鱼；0 = 原来的平面鱼（载入时读） |
| `fish.schools` / `fish.count` | 90 / [14, 26] | 群数、每群条数（载入时读） |
| `fish.length` / `fish.depth` / `fish.spread` | [0.34, 0.46] / [0.05, 0.4] / [1.6, 0.55] | 一群的大小（m，鼻到尾）；在水面下的深浅（m）；队形沿路线和横向的散布（m）（载入时读） |
| `fish.speed` / `fish.avoid` / `fish.face` | 1 / 2.2 / 0 | 游速 ×；离船多远被推开（m）；所有鱼再绕上轴转几度（头朝错时修） |
| `fish.wag` / `fish.wag_freq` / `fish.wag_wave` / `fish.wag_from` | 0.06 / 2.2 / 0.8 / 0.15 | 摆尾幅度（鱼长的份额）、每秒几下、沿身体几个波、从哪开始摆（鼻 +0.5、尾 −0.5） |
| `fish.own` | 0.7 | 不受光的固有色份额（`FISH3D_OWN`） |
| `fish.water` / `fish.water_k` / `fish.water_depth` / `fish.water_dist` | (0.10, 0.40, 0.40) / 0.75 / 0.3 / 30 | 融进的水色（sRGB）、最多多少、按深度（m 到约 63%）、按距离（m 到约 63%） |
| `fish.air_k` | 1 | 鱼吃空气的份额 |
| `water.see` / `water.see_depth` | 0.85 / 0.35 | 平涂水透出水面下东西的程度；按深度多少米淡到约 37%（0 = 不透） |
| `water.wake` | 1 | 船尾迹的强度 ×（0 = 不画） |
| `toon.taps` / `toon.jitter` | 16 / 0 | Toon 软影的点数、每处转动的程度（0 = 固定点阵，没有颗粒） |

**记录**：编译 0 error 0 warning；`AssetTool.Sync` 64 个资产；测试 18/18；出包 0 error，河、Toon、鱼的着色器 0 warning。自动通关（`-chapter 3 -autopilot-stop river`，带覆盖文件）：
`run_20261122_river22` 是第一版（透明的鱼画在水之后：鱼像浮在水面上、挤成一团，作废）；`run_20261122_river23` 是最终包，没有 STUCK/ERROR/Exception/Fail，日志「1423 goldfish in 90 schools」
「2 leaping fish are goldfish now」；`run_20261122_river24` 是 `-river-light flat`，鱼照样在水下看得见。帧率（河段平均）：第三趟 138；最终真光 146；平涂 157。

### 11.9 第五趟：鱼有深有浅、两种锦鲤（2026-11-22）

Roma：「鱼似乎永远在差不多的水里面的高度？应该有一些看起来在更深一点点的海域；新增一点相同画风，不同种类的，颜色的鱼群（比如黄色的锦鲤）」。

- **河道深度（没挖）**：`RiverCourse.GroundHeightFlat` 的河床 = `BedY 3.6 − 1.2 × smoothstep(离河心的比例)` ± 约 0.6 m 噪声，最高 `WaterY − 0.35`；水面顶 `WaterY + 0.05 = 5.0`。
  划船段（半宽约 2.75 m）河心约 2–2.6 m 深，往岸边很快浅到 0.35–0.5 m；深层的鱼只在河心那一条。鱼的高度在 `RiverLife` 里按河床收（离床 0.3 × 鱼长），太浅就不画。
- **深浅层**：每群一个深度层、层里自己的一段：浅 `fish.depth`、中 `fish.depth_mid` 0.4–0.8、深 `fish.depth_deep` 0.9–1.6 m；金鱼按 `fish.layers`（0.5/0.3/0.2）、锦鲤按 `koi.layers`
  （0.15/0.45/0.4）分；个体再上下 `fish.depth_jitter`。最终 128 群：浅 53、中 51、深 24。
- **深的读得出是深的**：鱼自己的着色器里按深度先压暗（`fish.deep_dark`），再融进水色（`fish.water*`），所以深的鱼暗、偏青绿、对比低；水里再按深度加一点模糊（`fish.see_blur`）。
- **鱼的可见度和别的水下东西分开**：鱼的不透明 pass 写模板位 64；水分成两个 pass（`LuluWater.shader` + 共用的 `LuluWaterPass.hlsl`）：模板位 64 以外照旧
  `water.see` / `water.see_depth`（浅岸、船体），模板位 64 上走鱼自己的曲线 `fish.see` × exp(−深度/`fish.see_depth`)（1.2 m）和模糊。浅岸的泥不会因为鱼要看得深而透出来。
- **折射**：真鱼开着时水的折射扰动乘 `water.see_refract`（0.35），离眼睛 `water.see_refract_near` 米内再按距离减小；04 特写里鱼形完整。
- **两种锦鲤**：`prep_goldfish.py` 加了 `--src` / `--id`，同一流程出 `river_koi_a_v1.fbx`（黄，2400 三角形，1211 顶点）、`river_koi_b_v1.fbx`（白底黑橙斑，2399 三角形，1203 顶点）；
  头朝向判断对锦鲤也对（最粗在第 4–5/12 片，头在 −Y = Unity +Z），预览 `Logs/previews/river_koi_a_v1_sheet.png`、`river_koi_b_v1_sheet.png`。Sync 建 Prefab；Sync 改乱的其他 Prefab 已按 HEAD 写回。
  四种鱼各一份材质副本（`_WagK`：锦鲤的摆尾 × `koi.wag`、频率 × `koi.wag_freq`、颜色随深度变化的尺度 × `koi.deep_k`——锦鲤在中深层，0.5 让它们的黄和斑保留到两倍深）。
  一群一种，比例 `fish.mix`（金鱼 a 0.30、c 0.30、黄锦鲤 0.25、花锦鲤 0.15）；锦鲤 0.55–0.8 m、每群 5–10 条、游速 × `koi.speed` 0.6。
- **声源旁的群**（`fish.hero` 2）：每个声源一群金鱼（浅）一群锦鲤（中层顶部），种类轮流；特写和船慢下来的地方一定有鱼可看、能认出种类。
- **鱼的影子**：没做。要让鱼投影就得给它加 ShadowCaster 并进河的阴影贴图（每帧多画 1500 条鱼进 4 级级联），帧率已经贴着 125，代价不值。

**新增参数**

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `fish.depth_mid` / `fish.depth_deep` | [0.4, 0.8] / [0.9, 1.6] | 中层、深层的深度（m）；浅层仍是 `fish.depth` |
| `fish.layers` / `koi.layers` | [0.5, 0.3, 0.2] / [0.15, 0.45, 0.4] | 金鱼群、锦鲤群在浅/中/深三层的比例 |
| `fish.depth_jitter` | 0.08 | 个体离本群深度的上下（m） |
| `fish.mix` | [0.30, 0.30, 0.25, 0.15] | 金鱼 a、金鱼 c、黄锦鲤、花锦鲤的群比例 |
| `fish.hero` | 2 | 每个声源旁加的群数（第一群金鱼浅层，第二群锦鲤中层顶） |
| `koi.length` / `koi.count` / `koi.speed` | [0.55, 0.8] / [5, 10] / 0.6 | 锦鲤大小（m）、每群条数、游速 × |
| `koi.wag` / `koi.wag_freq` / `koi.deep_k` | 0.6 / 0.6 / 0.5 | 锦鲤摆尾幅度 ×、频率 ×、颜色随深度变化的尺度 × |
| `fish.deep_dark` | 0.55 | 鱼在完全深处的亮度 |
| `fish.see` / `fish.see_depth` / `fish.see_blur` | 1 / 1.2 / 4 | 鱼透过水看得见的程度、按深度衰减（m 到约 63%）、每米深度的模糊（1080 行的 px） |
| `water.see_refract` / `water.see_refract_near` | 0.35 / 4 | 透视用的折射扰动 ×；离眼睛多少米内再减小 |

**记录**：编译 0 error 0 warning；Sync 66；测试 18/18；出包 0 error，水、鱼着色器 0 warning。自动通关：`river26`（锦鲤在深处几乎看不见：可见度和颜色都随深度掉）、`river27`、`river28`（加声源旁的群）、
`river29` / `river30`（诊断：锦鲤占 85%，`river30` 加了 `koi.deep_k`）、`river31` 最终（带覆盖文件），都没有 STUCK/ERROR/Exception/Fail；`river32` 是 `-river-light flat`，能用。
帧率（河段平均）：第四趟 146；最终 128（1564 条、128 群）；平涂 136。

### 11.10 第六趟：散鱼和松一点的队形（2026-11-22）

Roma：「鱼群大部分都是成群的，也有一些需要散落一点点的。」

- **散鱼**（`RiverLife`）：成群的不变，另加 `fish.strays` 条散鱼（默认 120），按 `fish.stray_group` [1, 3] 分成单条和两三条的松散小组，每组一个"群"：自己的缓弯循环路线、自己的速度和方向（一半逆着走）、
  深浅三层随机、四种鱼都有，锦鲤占 `fish.stray_koi`（0.5）；小组里的鱼前后错开 1.2–2.5 倍身长、左右散开。散鱼会停一停再游：它的时间按 `t − pause·sin(0.35t)/0.35` 走，
  `pause` 取 `fish.stray_pause`（[0.3, 1]，1 = 每圈停一会儿）。沿用避船、按河床收深度、实例化。
- **队形的边**：每群约 `fish.loose`（0.1）的鱼落在队形外，往一侧偏 `fish.loose_dist.x`、往后 `fish.loose_dist.y`（[0.8, 1.2] m，锦鲤按身长放大）。
- 这六个都是载入时读（重启生效）。

| 名字 | 默认 | 管什么 |
| --- | --- | --- |
| `fish.strays` | 120 | 散鱼总条数 |
| `fish.stray_group` | [1, 3] | 一个散鱼小组几条 |
| `fish.stray_koi` | 0.5 | 散鱼里锦鲤的比例 |
| `fish.stray_pause` | [0.3, 1.0] | 散鱼停顿的程度 |
| `fish.loose` / `fish.loose_dist` | 0.1 / [0.8, 1.2] | 群里落在队形外的比例；往侧、往后落多远（m） |

**记录**：编译 0 error；测试 18/18；出包 0 error。`run_20261122_river34`（75 条散鱼）、`run_20261122_river35`（120 条，最终）都没有 STUCK/ERROR/Exception/Fail；`run_20261122_river36` 是 `-river-light flat`，能用。
帧率（河段平均，80 群）：散鱼 75 条 143、120 条 140；平涂见 river36。

### 11.11 第七趟：河道挖深、落水段和头顶的缺口（2026-11-22）

Roma：「河道挖深」。

- **河床是什么**：`river_valley` 网格（`GB.Ground`，x −80..80、1 m 一格，高度 = `RiverCourse.GroundHeight`，`SceneBuilder.BuildRiver` 时烘进网格和碰撞体），着色器 `Lulu/RiverGround`
  的 `_Painted`：水下的部分画成 `_UnderColour`（乳青），岸上按离岸线的距离画泥、赭土、苔。从水上看，河床是通过平涂水的 `water.see`（浅处）透出来的，深处就是水自己的颜色。
- **原来**：河床 = 3.6 − 1.2×（离河心的比例）± 0.6 m 噪声，最高到水面下 0.35 m：河心约 2–2.6 m、靠岸 0.35–0.5 m。
- **现在**（`RiverCourse`，重建场景时烘进网格、运行时摆放和鱼也读它；改了要重建 30_River）：碗形，深度 = `BedShore` + (`BedDeep` − `BedShore`) × (离岸米数 / 半宽)^`BedPow` ± `BedNoise`，
  取它和原来河床里更深的那个；塔脚的水池不挖（`Pool`）。默认 `BedShore` 0.35、`BedDeep` 3.5、`BedPow` 1.2、`BedNoise` 0.3：划船段（半宽 2.75 m）离岸 1 m 约 1.05 m 深、2 m 约 2.4 m、河心 3.5 m。
  `BedDig` 0 = 原来的河床。
- **落水段**（DECISIONS_LOG 66：Lulu 从天上落进水里、下沉、游向船）：z **478–516**（两头各 `DropRamp` 8 m 的坡，所以 470–524 都在变深），中间挖到 `DropDeep` 5 m（碗形 `DropPow` 0.8，更平的底）。
  落点 `RiverCourse.DropPoint` = 河心线上 z **496**（x = CenterX(496) ≈ 2.5）。码头在 z 468–474、船起始在 z 476（`Boat` 物体 (0, 5, 476)，没动），正好在落水段上游的坡上；上船的交互、航线、Z 范围都没动，
  自动通关照常走通。
- **头顶的缺口**：`RiverLife.CutDropGap()`（摆放和避让之前、不用随机数，所以别处的布局一片不变）：落点周围一圈参差的圆（`drop.gap_r` 7.5 m、`drop.gap_irreg` 0.38、`drop.gap_reach` 0.35，同 Blender `GAP_*`）
  里、离水面高于 `drop.gap_min_z` 1 m 的叶子和花头去掉，茎留成零长（索引不动）；浮叶留着。这次 35 片叶、11 个花头。载入时读。
- **深处更深更暗**：真光里平涂水按深度（深度图）往 `water.abyss`（深青绿 0.04, 0.22, 0.24）拉 `water.abyss_k` × (1 − exp(−深/`water.abyss_depth`))，放在倒影和受光之后
  （放在倒影之前时，落水段头顶开了缺口、倒影是亮天，最深的水反而最浅）。
- 叶茎的脚原来最低到水面下 0.6 m，在挖深、透明的水里看得见它悬在水里：改到 1.5 m（`RiverLife.Ground`，不用随机数）。
- 鱼的深层 `fish.depth_deep` 没改（[0.9, 1.6]），现在河道里够深，可以调大。

| 名字 | 在哪 | 默认 | 管什么 |
| --- | --- | --- | --- |
| `BedDig` / `BedShore` / `BedDeep` / `BedPow` / `BedNoise` | `RiverCourse`（重建场景） | 1 / 0.35 / 3.5 / 1.2 / 0.3 | 挖不挖；岸线和河心的深度（m）；碗的形状；不平（m） |
| `DropZ0` / `DropZ1` / `DropRamp` / `DropDeep` / `DropPow` / `DropAt` | 同上 | 478 / 516 / 8 / 5 / 0.8 / 496 | 落水段的 z、两头的坡、中间深度、碗形、落点的 z |
| `drop.gap` / `drop.gap_r` / `drop.gap_irreg` / `drop.gap_reach` / `drop.gap_min_z` | `river_tune.json`（载入时读） | 1 / 7.5 / 0.38 / 0.35 / 1.0 | 头顶的缺口 |
| `water.abyss` / `water.abyss_k` / `water.abyss_depth` | `river_tune.json` | (0.04, 0.22, 0.24) / 0.6 / 2.5 | 深水的颜色、程度、深度尺度（m） |

**记录**：编译 0 error 0 warning；`BuildRiver` 重建了 30_River（只重建了它）；测试 18/18；出包 0 error。`run_20261122_river38`、`river40`（带 `-autopilot-shots 6`，拍到落水段）都没有 STUCK/ERROR/Exception/Fail；
`river41`（`-river-light flat`）能用。帧率：river38 126、river40 139（同一配置差得多：river38 那次 197 群、1747 条鱼，`fish.schools` 95）；平涂 154。

### 11.12 拉花滑翔包的共用部分（2026-11-22，Eva）

照 `01_source/Flower glide HANDOFF.md` 第 2–6 节，只做共用的基础，**第一章的部分（第 7 节，改 `Chapter1Wasteland.Leap()`）还没接**，由别的会话做。

- 文件：`Assets/Art/Glide/Lulu_FlowerGlide.fbx`、`Flower_Petal.png`（LFS 已覆盖 fbx、png）；`Assets/Lulu/Resources/Glide/Glide_Jump_root_path.csv`、`Glide_Land_root_path.csv`；
  `Assets/Lulu/Editor/LuluGlideImport.cs`（Eva 的导入脚本，逻辑没改；加了 `EnsureConfigured()`：`ArtPipeline.Controller()` 在 `ConfigureRigid` 之后调，按游戏 Lulu 的路径和导入哈希盖章在 importer.userData，
  换了新的 `char_lulu_vN` 才重跑；和 batchmode 入口 `-executeMethod LuluGlideImport.ApplyFromBatch`）。
- `ArtPipeline.Controller()`：`sm.defaultState = stand` 之后加 `Glide_Jump`、`Glide_Loop`、`Glide_Land` 三个状态（Jump 播完无缝进 Loop；Land 播完回 Stand）；`ArtSlots.luluGlide` 指向滑翔 FBX。
- `Assets/Lulu/Scripts/Core/GlideFlower.cs`、`GlidePath.cs`：HANDOFF 第 5、6 节的代码，加了空值检查，逻辑没改。**没有人调用它们**：第一章的行为和以前完全一样（它只播 `Parasol_*`，那两个状态不存在）。
- 结果（`Logs/slots.log`）：滑翔 FBX 是 Humanoid（Avatar valid、human），参考姿势取自 `char_lulu_v03`（65 根骨头）；五段动画都在：Glide_Jump 4.767 s、Glide_Loop 6 s（loop=True）、Glide_Land 3.6 s、
  Glide_Full、Glide_Full_RootMotion；`Lulu.controller` 状态：Stand、Walk、Sit、Glide_Jump、Glide_Loop、Glide_Land、Run。第三章自动通关里 Lulu 的走路、划船、近景姿势和以前一样。
- **没验证**：Lulu 播 Glide_Loop、花在右手上的样子。工程里的 `-explore -artshot`（`ArtShot.cs`）只拍固定的几个姿势，没有现成办法播动画状态，所以没做。
- **以后落水段用 `Glide_Land`**（HANDOFF 第 8 节）：Lulu 从缺口（`RiverCourse.DropPoint`）落下来时，`Glide_Loop` 在整周期处（normalizedTime 为整数那一帧，0 s 淡入）切到 `Glide_Land`，`GlideFlower.Play("Glide_Land", 0)`
  同时切；开始时下降 1.0 m/s、前进 1.2 m/s；位移 = 进入时位置 + face × `GlidePath.Load("Glide_Land_root_path").At(t)`，全程下降 1.263 m、前进 1.176 m，所以在离水面 1.263 m、水平离落点 1.176 m 处开始切。
  不过 Glide_Land 是落在地上（脚落到 y = 0、蹦两下），落进 5 m 深的水里要在脚碰水时接下沉（U4 的事），不一定播完整段。

### 11.13 第八趟：水下的画面和落水到上船的骨架（2026-11-22，U4 第一段）

**水下怎么做的**（不加后处理，不加 package）：`RiverLight` 每帧（`[DefaultExecutionOrder(2000)]`，在镜头之后）按 `Camera.main` 的 y 和 `RiverCourse.WaterTop` 算全局 `_RiverUnder`（0..1，水面上 2 cm 到水面下 10 cm 过渡；只在第三章、`under.on` 为 1 时）。
- `LuluRiver.hlsl` 的 `LRUnder(col, pos)`：只对视线在水下的那一段加水雾（`under.visibility`），按深度从浅色到深色（`under.fog_depth`、`under.depth_darken`），朝太阳一侧加一层亮雾（`under.glow*`），再沿太阳方向在水面点上用暗图 `LRCoverOver` 取 4 个样点出光束，乘一层慢噪声（`under.beam_scale`），所以是一条条宽的软光带，不是一整片。`LRFinish` 的末尾调用它，所以荷叶、茎、花都有；`LuluToon`（Lulu、船、机器人）、`LuluRiverFish`、`LuluRiverGround`（河床颜色往 `under.bed` 靠）也接了。
- `LuluWaterPass.hlsl`：镜头在水下、看到的是水面的下面时，取屏幕颜色加水纹的偏折（`under.refract`），窗口内（`under.window`，|cos| 阈值）是水上的东西 ×`under.surface_gain`，天空（深度 > 300 m）换成 `under.opening` ×`opening_k`，窗口外是深水色，再过 `LRUnder`。
- 水上的画面不变：`_RiverUnder` 是 0 时这些分支都不走（river43 没开关跑过，截图和第七趟一样）。

**`under.*`**（`river_tune.json`，运行时可调）：on 1；shallow [0.02,0.32,0.42]；deep [0.004,0.07,0.14]；visibility 7；fog_depth 5；depth_darken 0.65；glow [0.40,0.90,0.88]、glow_k 0.5、glow_width 0.28；sun_elev 63、sun_az 8（水下太阳，水上仍是 sun.*）；shaft [0.45,1,0.92]、shaft_k 0.5、shaft_reach 8、shaft_fall 3、shaft_open 1.5、beam_scale 0.45；opening [0.82,0.98,0.95]、opening_k 1.6；surface_gain 1.25；window 0.66；refract 0.015；bed [0.30,0.38,0.26]。

**落水流程**（`-river-fall` 打开，`Chapter3River.Fall.cs`；不加开关开场照旧）：从落点上方 `fall.height` 25 m、往回退一段开始，花在右手，`Glide_Loop`，下降 `fall.descent` 1.0 m/s、前进 `fall.forward` 1.2 m/s → 脚到水面「enter」：`GlideFlower.Release()`（花脱手、停掉它自己的 Animator，留在原处浮着）→ 下沉 `fall.sink` 2.5 m / `sink_time` 3 s 悬住 → 花浮 `flower_float` 2 s 后以 `flower_sink` 0.6 m/s 从他身边沉下去，镜头 yaw 被花拉 `flower_pull` 0.6 →「flower」：花在脚下时发 S04 钩子 → 游：W 朝镜头方向（三维），A/D 横移，`swim_speed` 1.4、`swim_accel` 1.8（惯性）、`buoyancy` 0.12，倾斜 `swim_lean` 35°；不会淹，软边界（床上 0.35 m、水面下 1 m、落水段前后、两岸）→ 到船底 1.5 m 内发 E02–E04 钩子 → 离船舷 `board_dist` 1 m 内、离水面 2 m 内：`board_time` 1.2 s 补间到座位，坐下，接回原有的划船镜头和流程。船放在落点下游 `boat_ahead` 5 m。下落时把水面那块的碰撞关掉（不然镜头的球形检测撞水面），上船后开回。镜头：`fall.cam_dist` 6 / `cam_pitch` 25；水下 `swim_cam_dist` 3.6 / `swim_cam_pitch` -40。
- 事件：`Chapter3River.FlowerBelow`（S04）、`Chapter3River.UnderBoat`（E02–E04），都打一行 `[Lulu] river fall: hook …`。
- **动画接口**（同事的动作按状态名接，`PlayRiverAnim`；状态不存在就用占位并打 `no animator state … yet`）：`AnimHooks.Drift = Glide_Loop`（有）、`Enter = Water_Enter`、`Hang = Water_Hang`、`Swim = Water_Swim`（占位 Stand，身体由脚本倾斜和起伏）、`Board = Boat_Climb`（占位 Sit）。
- 自动通关：`Autopilot.River()` 在 `FallActive` 时交给 `Chapter3River.AutoSwim()`（先游到船底，再上到船舷），每个节拍 `Autopilot.BeatShot("fall_<名字>")`：fall、enter、sink、flower、swim、under_boat、board。
- 小狗：`river.dog` 0，第三章里只关它的 Renderer，对象和逻辑不动（第四章照常找得到），离开第三章打开。

**还不对的（下一段要调）**：船底读成浅橙色，不是暗的橄榄色（船走 `LuluToon`，水下雾没有压住它的亮度）；深处比 Blender 浅、整体偏一层青灰，缺 Blender 那种深蓝的底和亮顶的反差；花沉下去时看起来是暗红的一团，花瓣张开没看出来；进水那一下镜头穿过 0.1 m 的水面板可能有一帧没上雾，没逐帧查。

**第八趟退回一（同日）**，按退回的七条改：
- **落水段成了一个池**：`RiverCourse.DropWideHalf` 6.75（水面约 13.5 m 宽）、`DropWideRamp` 9，`DropWideAmount(z)` 在 z 478–487 放宽、512–520 收回；码头（< 470）、码头的门、船的航线不变。池底改成 smoothstep 的剖面（平底、缓壁）。`BuildRiver` 只重建了 30_River（`river_valley.asset` 和场景变了）。
- **池里的茎**：`RiverLife.Ground()` 在池里一直到底；另加 `PoolStems()`（自己的随机序列，别处的布局不动）：`under.pool_stems` 70 根，大多顶着一片浮叶，其余是光杆。
- **水的颜色按视线方向**：往上看 `under.up`、平视 `under.shallow`、往下看 `under.deep`（近黑的深蓝），朝缺口方向一层亮雾；水下的东西先只留 `under.obj_k` 的自身光，再被水吃掉；河床和池壁的雾 ×`under.bed_fog`（几米外就融进水里，`LRUnderBed`）。
- **LuluToon 的水下分支**：按水下的光重新算：四周光 `under.toon_amb`、上方光 `under.toon_top`（乘往上看的水色，所以橙色的船底成了暗的橄榄色）、贴着亮顶的轮廓光 `under.toon_rim`、对着光看时薄的部分透光 `under.toon_through` ×材质的 `_Translucency`。
- **花**：脱手后 `GlideFlower.Underwater()` 把它的材质换成 Lulu/Toon、花瓣透光（`fall.flower_through` 1.2，珊瑚色 `fall.flower_tint`）；`Bloom()` 找到 `Flower_Head` 下的 8 片花瓣，沉的时候各自往外张开 `fall.flower_bloom` 55°，用 `fall.flower_bloom_time` 3 s。
- **从下面看水面**：5 个样点柔化（`under.surface_blur` 5 px），缺口周围一圈柔和的亮（`under.gap_glow_w` 1.6 ×缺口半径、`under.gap_glow_k` 0.35）。
- **光束**：每个像素 2 个样点，用两道交叉的慢波纹代替噪声（4 个样点加噪声在水下要掉约 25 fps）。
- **提示**：`-river-fall` 测试入口里把 `CalibrationManager.HintShown` 设为已出过，正式流程不变。
- **水下帧率**：落水流程里单独记（相机在水面下 0.1 m 以下的帧），打一行 `under-water fps`。

**还不像的**：光束读成一块块柔的亮斑，不是从缺口斜着扇开的光柱；从下面看，缺口一带是一条乳白的带子，缺口里叶子透亮的黄绿色读不出来；池壁在镜头边上仍是一大块平的形；水面上浮叶从下面看是灰的圆影，缺 Blender 里亮黄绿的那一面。另外，不带开关的第三章帧率从 137 降到 107（去掉池里的茎回到 115，其余原因没查）。

### 11.14 第九趟：水下的四处修补、橘色萤火虫和船底的回忆（2026-11-22）

**A1 帧率**：自动通关加了分段帧率（`Autopilot`：第三章里每 5 s 真实时间一行 `fps stretch z … : N`）。这一版不带开关的第三章 141（river57）、142（river59），带开关 141、140（river58、river60），水下 140–154（只量了下沉和游泳两段，回忆那 45 s 没计入）。第八趟末尾量到的 106–108 没有复现；同一版本、同一条件下前后差到 30 多，那几次跑的时候机器上应该还有别的负载，没能确认。唯一低的一段是开头 5 s（73，z 501）：里面有场景流入、一次 169 ms 的卡顿和后台线程算暗图（2.3 s），不是池子造成的，第七趟之前的版本这一段没有分段数据可比。水上时：各着色器的水下分支都用全局的 `_RiverUnder` 判断（同一帧所有像素走同一边，GPU 上近乎零成本），`LRUnder` 在 0 时直接返回，RiverLight 只在水下时设那些全局量，光柱只在水下时画。
**A2 涟漪和尾迹**：`LuluRipple` 在水下时只在水面的窗口里画成很淡的亮线（`under.ripple_k` 0.25），窗口外不画。
**A3 光柱**：新着色器 `Lulu/UnderRay`（加色、横向钟形、纵向渐隐、碰到物体软化、离镜头近时消失、随水的能见度变淡）+ `RiverUnderRays`（RiverLight 加上；`under.ray_count` 条，从缺口沿水下太阳方向往下，各自宽度、亮度、慢摆）。材质 `Resources/Materials/River/under_ray.mat`（`RiverLook.SetupUnder`，`BuildRiver` 时也会写）。参数 `under.ray_*`。
**A4 从下面看水面**：水面下侧只给天空加水雾（叶子在自己的着色器里已经加过一次，原来是加了两次）；水面以上的东西雾 ×`under.top_fog`；`LuluLeaf` 在水下从下往上看时换成透光的黄绿（`under.leaf_through`、`under.leaf_mix`，叶脉略深、上面有叶子的地方略暗）。花：Lulu/Toon 加 `_PetalHead`（`GlideFlower.PetalLight` 每帧设），水下时瓣根深、透光少，瓣尖亮、透光多（`fall.flower_petal_len`）。

**B. 橘色萤火虫（〔S04〕〔I05〕）**：用的是 FireflySwarm 自己的橘色实体（`AddOrange` / `OrangeMode`），不另写：落水开始时把跳章时 `Persist.AfterLibrary` 给的 14 只调暗（`brightness` 0），花到他脚下时就是它们从花心出来（不够才补，`fire.count`），所以实体数不增加。花心先亮（一盏点光，`fire.heart_*`），一只接一只从花瓣之间出来（`fire.emerge_*`），同向绕他一圈（`fire.orbit_time`），再聚到船底下（`fire.gather_*`），船底下的一盏暖光渐亮（`fire.light_*`）；LuluToon 的水下分支保留了点光的贡献，所以船底被照暖。回忆结束后、上船后它们回到 Orbit 围着他（I05），不进队列。自动通关等它们聚好再游。
**B. 船底的回忆（〔E02–E04〕）**：`Chapter3River.Memory.cs` 的 `UnderBoatMemory()`，是 `Chapter2Library.Memory()` 的照搬：同样的女孩的手、同样的「敲一下，停很久，再敲一下」（1.9 s，每三下多停 0.6 s）、按住左键她带着敲、鼠标只能拉开一点、6 s 后松开或 45 s（`memory.seconds`）结束、8 s 不按也会开始、每敲一下的 `Synth.Da` 和 20 s 时的笑声（声音的触发点）、`PostFX.memory`、`Music.Set("theme")`。投影铺在船底木板上（朝下，敲是往木头里敲），他漂到船底下抬手，镜头从侧下方推近（`memory.cam_*`，`Cam.SetOverride` 姿态覆盖，结束时 `ClearOverride`）。没有桌角的小狗。**图书馆的代码没动**（第二章逐字节不变），共用部分没有抽出来：抽出来就要改第二章。
**第五章**：不读任何「回忆已发生」的标记（它的敲击节奏在 `Chapter5Tower.TapAir` 里，自己定的），所以这里没有要置的标记。

**还不对的**：船底在橘光里是一大片平的红橙（`fire.light_k` 已从 2.2 降到 0.8，还是太满，木板读不出来）；橘色萤火虫本身太小，几乎看不见，暖色主要来自灯；投影的那块光的边是硬的；水下还有几道细的白色短线（不确定是什么，可能是尾迹）；从下面看到的涟漪没有单独截图确认。

### 11.15 第九趟退回一：船底、投影、萤火虫、花、光柱、白针（2026-11-22）

- **船底**：去掉了两盏点光（它把整条船照成平的红）。改成两个只有 LuluToon 水下分支读的暖斑（`LuluRiver.hlsl` `_RiverUnderSpotA/B`，`Chapter3River.SpotA/SpotB` 设）。A 在萤火虫聚着的地方：高斯衰减（`fire.glow_r` 0.55 m）、朝向，按船的局部横向画板缝（`fire.plank_w`、`fire.seam_dark`），沿船长方向画木纹深浅，琥珀色（`fire.glow_colour`、`fire.glow_k`）。B 在花心（`fire.heart_glow_r`），从里面透出来。暖斑的中心从萤火虫的平均位置渐渐移到船底下，让光读成是它们发的。
- **投影**：原来的方块和图元换成运行时生成的柔边圆斑贴图（`memory_blot`），用加色四边形平铺在木板上。洗色是两块交叠的大圆斑；她的手是一块柔的掌心、四根柔的手指和一点手腕。参数 `memory.warm/hand_alpha/wash/wash_alpha`。
- **萤火虫**：`OrangeFly` 加了 `halo/haloK/steady`，默认值和以前一样，别的章节不变。水下时用 `fire.size` 1.8、`fire.halo` 4、`fire.halo_k` 0.22，并且常亮、不闪；上船后恢复原样。
- **花**：瓣根亮度占比 `fall.petal_root` 0.15，透光按 g³ 走（瓣尖才透亮）；侧着对光的瓣透光少；`fall.flower_petal_len` 0.35、`fall.flower_through` 0.45，色调 [1,0.62,0.5]。
- **光柱**：7 条，更窄（半宽 0.35 m，每条 ×0.4–1.6），往下变宽 ×2.2，各自偏开 ±7°（`under.ray_fan`），亮度 0.22。原来那几条直边的竖带来自 `LRUnderCore` 里的旧光束（`under.shaft_k`），已设为 0。那块直边的浅色斜面是池子靠码头一端的河床：`_Painted` 为 0 的地方原来没有加水雾，现在加了。
- **水下的亮度上限**：水下的东西只保留 `under.obj_cap` 0.3 的亮度（按亮度柔和地压）。伸出水面的茎和芦苇从下面看时乘 `under.stem_above` 0.35。
- **白针没找到**：确认不是涟漪和尾迹（`under.ripple_k` 0 时还在），不是鱼（去掉散鱼、只剩最少的鱼群时还在），不是 Flat 的茎和芦苇（压暗以后还在），也不走 `LRUnderCore`（加了亮度上限以后还在）。在 under_boat 那一刻把 30 m 内所有 Renderer 和所有在画的粒子系统都列了出来，没有可疑的（只有 Stars 和萤火虫这两个粒子系统，都是圆点）。剩下的可能是不经过 Renderer 的实例化绘制。

### 11.16 第十一趟：第一章的结尾接到溪流的落水段（2026-11-22）

正式流程：崖尖拔花 → `Glide_Jump`（按 GlidePath 位移）→ `Glide_Loop` 飘进云海 → 云盖满 → 溪流接手 → 现有的 `Fall()` → 河照旧。图书馆跳过，它的代码、场景和 `-chapter 2` 都没删。
- **`Chapter1Wasteland.Leap()`**（按滑翔包 HANDOFF 第 7 节改）：拔花之前不变；之后不再走两步、不再脚本摇摆、不再倾斜花，直接 `Glide_Jump`，接 `Glide_Loop`。`descentT` 从起跳 2.0 s 算，镜头那段覆盖原样保留。云的遮罩 `CloudVeil` 放到它自己的物体上，挪进 Boot（`Persist.Keep`），草甸卸载以后溪流还要用它来散云。`DescentHandoff` 多带两样东西：同一个 `GlideFlower` 实例和云的遮罩。
- **花离崖沿的距离**：没有重建 `10_Wasteland`。它没登记成手工场景，但别的会话在做草甸，重建可能冲掉他们的工作。改为第一章开始时（在花能被看到之前）把花挪到落差前 `unity.ch1.parasolRuntimeBefore` = 1.0 m 处，日志里有一行 `the big flower moved`。
- **云里的交接**：`EnteredClouds` 默认走 `ToStream()`：加载溪流空间 → 草甸交还世界并隐藏 → `Chapter3River.BeginFromClouds()`。它把 Lulu 连同队列放到落水段上空 `fall.height_from_clouds`，交还输入，开始这一章。`Run` 开头照旧卸载草甸。旧的图书馆交接还在，开关是 `-ch1-to-library`（`TemporaryLanding` 补上了 HANDOFF 说的那两行）。
- **`Fall()` 收到交接时**：沿用交接来的花和正在播的 `Glide_Loop`，什么都不重新开始；清掉第一章的镜头覆盖，接上下落镜头；速度在 `fall.from_clouds_blend` 秒内从第一章的速度过渡到 `fall.descent / fall.forward`；`fall.cloud_hold` 秒后云用 `fall.cloud_clear` 秒散开；不再把 `HintShown` 设成已出过（只有测试入口才设）。
- **「Hold RMB · Listen」**：唯一的一次本来就在第一章，草甸里第一个声音（嗡鸣）走近时出现，按下后 `HintShown` 置为已出过。跳过图书馆不影响它。
- **第一章一进场就掉穿地面**：`AlpineDirector.Start()` 里一个悬空的 else。从标题或第一章进来时，它刚 `Activate()` 完就立刻把草甸连同地面碰撞体隐藏掉了。`-explore` 走的是 `ChapterWake`，所以没出问题。改成 `else if (!ours)`。另外加了测试入口 `-chapter 1 -ch1-end`：直接站到路线尽头，从拔花那一拍开始。
- 参数（`river_tune.json`）：`fall.height_from_clouds` 25、`fall.from_clouds_blend` 2.5、`fall.cloud_hold` 0.6、`fall.cloud_clear` 1.5。

### 11.18 第十二趟：落水段挖到 8.5 m，拿掉亮口正中的大荷叶（2026-11-23）

- **挖深**：`RiverCourse.DropDeep` 从 5 改成 8.5，和 Blender 的 `DIG_DEPTH` 一致。`DropRamp` 8、`DropWideHalf/Ramp` 和碗形剖面都没改（平底、缓壁，池壁大约 45°）。只重建了 30_River（`river_valley.asset`、`30_River.unity`）。
- 跟着池底一起变、不用改的：池里的茎（`RiverLife.Ground()` 在池里一直到底，`PoolStems` 的茎脚 = 床面 − 0.2）、游泳的软边界（床面 + 0.35）、花沉到的床面（`GroundHeight` + 0.3）、萤火虫出生点（花经过他脚下那一刻的位置）、AutoSwim（目标是船底和船舷）。这些都是按 `GroundHeight` 现算的。
- 水下的雾和变暗：深处变暗按 `under.fog_depth` 4 m 封顶，8.5 m 处和 4 m 处一样暗，不会全黑；河床的雾按 `under.bed_fog` 加倍，所以几米外的底融进水色，不会露出没雾的底。从水上看，`water.abyss_*` 按指数饱和：5 m 深时约 0.90，8.5 m 深时约 0.98，只深一点。这些值都没改。
- **那片大荷叶**：是一片「盖子」高叶（MTall，`RiverLife.Generate` 里的 lid），在 (4.5, 14.0, 501.3)，半径 4.9 m，离水面 9 m，中心离落点 5.7 m，就在他前上方。缺口的判断是「中心距 + 半径 × reach(0.35) < 参差的缺口半径」，这片 5.7 + 1.7 = 7.4，正好压在 7.5 的边上，加上参差就留下来了。它的叶面盖过亮口，从水下透过水面看，正好在仰视画面中间。旁边还有一片 (3.8, 15.3, 501.8)、半径 4.3 的同类。新参数 `drop.gap_tall_r` 默认 7：中心离落点 7 m 以内的 MTall 叶连同茎一起拿掉，这次拿掉了 2 片（日志 `2 great high leaves taken out`）。
- **船旁边的暗椭圆**：就是那条船，从下面看到的暗船底；它上面浅色的一圈是船舷，弯的那根是桨。

### 11.19 第十三趟：从水下看水面的涟漪，细而多的光束（2026-11-23）

- **涟漪**（`LuluRiver.hlsl` 的 `LRRipples` / `LRRipLayer`，在 `LuluWaterPass.hlsl` 的水面背面分支里用）：在水面的世界 xz 上铺两层顺着一个方向拉长的柔和噪声块，第二层转一个角度（`under.rip_turn`），随时间漂移（`rip_drift`）。按阈值（`rip_thr`、`rip_soft`）切成边缘干净的色块；把同一层沿波的方向错开 `rip_bite` 米再减掉自己，得到月牙形。三种用法：
  - 缺口边上一圈（中心在 `rip_ring` × 缺口半径，宽 `rip_ring_w`）：深色月牙，强度 `rip_edge`；同时让它扭一扭透过水面看到的东西（`rip_warp`），把亮口的边咬得参差。
  - 圈里面：淡的暗纹，强度 `rip_in`；正中 `rip_mid` 以内没有。
  - 圈外的暗水面上：淡的亮月牙，强度 `rip_out`；到 `rip_far` 处消失，水面几乎是侧着看的地方也不画（原来那里会挤成一张网）。
  - 只在 `_RiverUnder > 0.5` 时才算，水上的画面不受影响。
- **光束**：`RiverUnderRays` 的上限从 16 提到 48。起点均匀分布在缺口边上一圈（`under.ray_ring` 1，`ray_ring_jitter` 0.18），每束朝外偏 `under.ray_fan` 度，往下呈扇形散开。每束的宽、长、亮度在 `ray_vary_w / ray_vary_len / ray_vary_k` 的范围里随机取。可以选择在束内加几道细的明暗条（`ray_stripes`，默认 0）。原来的键（count、k、width、spread、len、from、sway、colour、fan）意思都没变，只有 fan 从「随机歪」改成了「朝外偏」。
- **原来左边看不到光束的原因**：8 束的起点是在缺口圆盘里随机取的（种子 83），碰巧大多落在一侧；而且所有光束方向都一样（沿水下太阳的反方向，往 −z 斜下，朝着镜头），落在镜头这一侧的不是在镜头后面，就是贴着镜头被淡掉了。
- 推荐的光束取值写在 `Logs/tune_rip.json` 里，主文件没改：`ray_count` 32、`ray_width` 0.14、`ray_k` 0.22。

### 11.20 浮叶从水下看得见；11.21 去掉剪影外的重影（2026-11-23，主会话）

- **浮叶（11.20）**：浮叶在水面下 5 毫米，从水下看是直接画的；8 米外被水下的雾冲到「往上看的水色」，融进亮口。LuluLeaf.shader 的水下分支里，贴着水面的叶子（高出水面 0.55 米以内）改成固定的深橄榄绿（under.pad_through），并在 LRFinish 之后再拉回七成，不被雾冲掉。LuluWaterPass.hlsl 里缺口的光晕在叶子上只加 0.35 倍。RiverLife.PoolStems 末尾加一圈带茎的小浮叶（under.ring_pads、ring_pads_r、ring_pads_size；下游的船道不放；自己的随机序列）。under.rip_warp 0.008 -> 0.0025。
- **重影（11.21）**：水面背面取场景颜色时，被折射或柔化偏移的取样点落到水面前面的东西上（Lulu、鱼、水下的茎），就把它的颜色带过来，成了剪影外的一圈。现在取样点的深度比水面近就改取本像素正对的位置。
- **涟漪**：under.rip_scale 3.6 -> 5.5，rip_thr 0.6 -> 0.57。
- **调参文件进包**：Editor/RiverTuneBake 出包前把 Tools/river/river_tune.json 复制到 Resources/River；没有 -river-tune 时 RiverLight 读这份。测试用 python Tools/river/make_test_tune.py 生成 Logs/tune_test.json（fall.up_in 0.5 等只在测试里用的值），不要改主文件。
- 已知：码头入口划过落点上游时，船会压过一两片新加的小浮叶（正式流程船从落点往下游走，不经过）。从云里下来的路线，仰视镜头前有几根很粗的暗茎和一根尖刺。

### 11.23 第十四趟：沉下去的花、花心、从花里出来的萤火虫、光束左右（2026-11-23）

- **花瓣**（`LuluToon` 水下分支，只对带 `_PetalHead` 的材质生效）：
  - 原因：花瓣原来是「贴图色 × 水的光」，水的光是青绿色，红花瓣在它下面几乎变黑；又被水下亮度上限 `under.obj_cap` 0.3 和 8 米的雾压住，所以读成一片平的暗红。
  - 现在的做法：
    - 用自己的颜色：`fall.petal_col` 珊瑚红，混入比例 `petal_col_mix`。
    - 只按水光的亮度来照（`fall.petal_light`），不再乘它的青绿色。
    - 瓣根深、瓣尖亮。
    - 逆光时边缘和薄处透亮：`fall.petal_through_col` 橘，强度 `petal_through_k`。
    - 雾只受 `fall.petal_fog` 那一部分，亮度上限用它自己的 `fall.petal_cap`（新增 `LRUnderCoreCap`）。
- **花心**（`HeartGlow()`，从脱手一直到上船）：
  - 亮度随深度变：`fall.heart_top` → `fall.heart_deep`，在 `fall.heart_depth` 米处到最亮；萤火虫出来时再加 `fire.heart_boost`。
  - 照亮周围的花瓣，朝花心那一面多（SpotB，半径 `fall.heart_r`，强度 `fall.heart_on_petals`）。
  - 花心本身是一颗小的暖光，用的是群里的一只橘色光点（`fall.heart_dot*`）。
  - 花在他游泳的时候继续沉到底。
- **萤火虫**（`FireflyBirth()`）：
  - 先后顺序：花心先亮起来（`fire.heart_time`），然后一只接一只从花心冒出来（间隔 `fire.emerge_gap`，每只用 `fire.emerge_out` 秒出来、离花心 `fire.emerge_r`）。
  - 接着绕着花和她转（半径 `fire.orbit_r`、`fire.orbit_turns` 圈、`fire.orbit_time` 秒），同时上升 `fire.rise`。
  - 最后一只接一只离开，游向船底（间隔 `fire.chain_gap`）。
  - 水下的大小和光晕：`fire.size_under`、`fire.halo_under`。
  - 自动通关等它们开始离开才游，所以仰视镜头一直能拍到它们；截图节拍 `fall_fireflies_out`、`fall_fireflies_round`、`fall_fireflies`。
- **光束左侧弱**：镜头不在亮口的正中，偏右 0.8 m（`fall.up_side`）、后退 3 m，还转了 −8°。所以右边（近侧）的光束离镜头近，在画面上更宽更亮；左边的远一截，又窄又暗，压在左侧暗的池壁和茎前面就看不出来。现在每束按它离镜头的距离和整圈的平均距离之比放宽、加亮，比例由 `under.ray_dist_comp` 控制（1 = 全补）。

### 11.24 第十五趟：仰视画面里悬在水中的断茎（2026-11-23）

**查到的原因**：在仰视镜头那一刻打日志，列出画面里所有下端高出床面 0.25 m 以上的茎，以及离镜头 1 m 以内的茎（`RiverLife.LogHanging`，只在自动通关时跑）。
- **5 根池里的茎悬空 0.39–0.44 m**，全是落水段池子里自己生成的茎（`PoolStems` 3 根、`ring_pads` 2 根）。茎脚的高度是在浮叶正下方取的床面，但茎脚本身又往旁边随机偏了 0.3 m（ring_pads 偏 0.6 m）。池壁很陡，偏 0.3 m 高度就差 0.4 m，脚就悬在壁外。例子：
  - 脚 (−0.88, −0.39, 497.31)，当地床面 −0.81，在画面左下 (0.01, 0.04)；
  - 脚 (6.05, 0.77, 493.82)，床面 0.37，在右边 (0.97, 0.50)；
  - 脚 (6.93, 2.89, 493.62)，床面 2.50，在右上 (0.89, 0.69)；
  - 另外两根（ring_pads）：脚 2.93 / 床面 2.51、脚 3.09 / 床面 2.65。
  - 改法：茎脚的高度改在偏移之后的位置上取床面 − 0.2。
- **岸边的香蒲**（SceneBuilder 的 `BankCattails`）：底在水下 0.35 m，池子挖深以后在画面里有 3 丛浮在比床面高 0.7–1.1 m 的地方。不挪 prop（水上不变），而是给每丛站在深水里的香蒲从床面长 3 根茎进它的脚（`CattailRoots`，`under.cattail_roots`），一共 95 丛、285 根。
- 排除的：
  - 你猜的 `Ground()` 里 1.5 m 的夹限：只影响了 1 根茎，而且移动了 0.14 m，不是原因。改成落水段前后 `under.stem_root_zone` 40 m 内的茎都长到底，留着无害。
  - 近处变细（`near.*`）：在水下关掉，画面上没区别。默认关闭（`under.near_off` 0），开关保留。
- 修好以后多出一个问题：一根池里的茎正好从仰视镜头旁 0.8 m 处穿过，近处变细都压不住，左上角成了一大块暗楔。加了 `ClearUpCam`：离仰视镜头位置 `under.stem_cam_clear`（1.6 m）以内的池茎把脚挪开，不删茎；这次挪了 3 根。
- 修完以后，同一机位下画面里悬空的茎是 0 根。

### 11.25 第十六趟：Lulu 身前的细茎，右边那块平的暗池壁（2026-11-23）

**A. 她身前那根细茎**
- 是哪根：池里一根带浮叶的茎（PoolStems），脚在 (2.37, −3.82, 500.15)，顶在 (2.28, 4.97, 500.41)，长 8.8 m，在她身后约 4 m。按直线算，它离「镜头看她」那条视线还有 1.6 m（换算到她所在的距离），所以之前那几种按直线的检查（离镜头的球、诊断列表）都没找到它。
- 原因：茎的着色器会把每根茎往它自己的随机方向弯，最多弯 (_Bow 0.09 + _Bow2 0.035) × 长度（`Lulu/Flat` 的 `BendStem`）。8.8 m 的茎能弯开 1 m 左右，这根正好弯进了她的轮廓。
- 新增 `ClearLuluSight()`：视线走廊是从仰视机位看她整段下沉路径（从入水点到悬停点，身高 0–1 m）的那一束视线，往她身后延伸，用「在她那个距离上隔开多少米」来量，所以身后的茎在画面上压到她也算。每根茎按「可能弯开的量（0.8 × 弯曲系数 × 水下长度）」算得更近一些。距离小于 `under.stem_lulu_clear` 的，把脚沿垂直于视线的方向往它本来那一侧挪，挪到的位置照旧量池底、扎进 0.2 m。
- 这根茎的顶由水面上的浮叶拿着，压在她身上的正是靠顶的那一段，只挪脚挪不开。所以加了 `under.stem_lulu_pads`：设 1 时连浮叶一起在水面上横挪。这会让水面上看到的浮叶位置有一点变化，所以默认是 0，由你决定。
- 诊断：`[Lulu] RiverLife: the sight of her: N pool stems in it, M moved out (K with their pads), S still in`，以及自动通关时的 `corridor:` 和 `over her:` 两行。
**B. 右边那块平的暗色**
- 查实是河谷地面 `river_valley`（`Lulu/RiverGround`），也就是落水池右侧的池壁，离镜头 5.7–6.7 m，在水面下 2.1–4.9 m。仰视机位偏右 0.8 m，正对着这面壁。
- 平的原因：河床在水下的雾按 `under.bed_fog` 3.5 倍算，这个距离上已经混进约 96 % 的水色；而水色只跟视线方向有关，这片壁上视线方向几乎一样，所以整块是同一个颜色。
- 直边：是池壁的轮廓。池子在落水段是直的，壁的截面是 smoothstep，从镜头看过去是一条直的斜线。
- 新参数（默认值都等于原来的样子）：
  - `under.ground_fog_min`：壁上至少混进多少水色。
  - `under.ground_lift`、`under.ground_lift_h`：离水面越近越亮，颜色取亮口的青绿。
  - `under.ground_deep`：往下沉进深色。
  - `under.ground_mottle`、`under.ground_mottle_scale`：给这两项加一层慢的不均匀，把亮的部分的边打碎。
- 直边也可以从几何上解决，但这一项我没动：
  - 镜头往池中心挪：把 `fall.up_side` 从 0.8 减到 0 左右，壁就远了约 0.8 m，镜头离 Lulu 的角度也会变（这个参数由你调）。
  - 或者把池子在那一侧放宽：调 `RiverCourse.DropWideHalf`，要重建 30_River。整个池子都会变宽，水上看到的落水段也会更宽。
- 结果（join24，默认值）：走廊里有 2 根池茎，2 根都只挪脚就挪开了，0 根挪不开，所以 `under.stem_lulu_pads` 用不上，保持 0。离镜头太近的茎还是 0 根，悬空的茎还是 0 根。水下 112 fps。
- B 试过的值（`Logs/previews/lulu_wall_params.jpg`，左上默认，右上 `fog_min 0.5`，左下 `lift 0.6 / h 3 / mottle 0.35 / fog_min 0.2`，右下 `lift 0.3 / h 2 / mottle 0.5 / deep 0.3`）：
  - `fog_min` 几乎看不出变化：壁上本来就已经混进约 96 % 的水色。
  - `lift` 让右壁上部有了从亮到暗的过渡，但同时把左边池壁照亮了，露出河谷网格一段段的折面和硬边，比原来更难看。`mottle` 打不碎这些折面。
  - 结论：直边和平块是几何造成的（池壁的轮廓，加上网格太粗），光靠着色器解决不了。参数全部保持默认（也就是原来的样子）。

### 11.26 第十七趟：船底回忆在玩家流程里卡住，查因、修好、重新打开（2026-11-24）

**卡住的原因**（用 `-autopilot-human` 加 `-river-swim-side 2.5` 复现：像玩家那样直接游到船边 2.5 m 的地方，记录在 `Logs/run_20261124_join36`）
- 回忆只在一种情况下触发：离船中心水平 1.5 m 以内、并且在水面下 0.5 m 以下，也就是在叶子船的正下方，玩家看不到这个位置。
- 回忆开着的时候，「LMB · Board」要等回忆播过才出现。
- 玩家游到船边 2–3 m、水下 1.2 m，正好在提示本该出现的范围里（3.2 m 以内、3 m 以内），却什么也不会发生：提示不出，回忆也不触发。在 join36 里，她在游戏时间约 990 s 里一直绕着船转（距离 2.1–2.9 m），直到碰巧漂进 1.5 m 才触发。没有输入被锁，也没有位置被钉住，是在等一个玩家很难满足的条件。
- 第二点：回忆触发以后，她被拉到船底，然后被钉在那里，最长 45 s。期间 WASD 不起作用，只有「按住左键、6 s 后松开」能提前结束，而且没有任何提示告诉玩家。
- 自动通关为什么不卡：它的目标点就设在船底下 1.8 m，所以一定会进 1.5 m 触发回忆；回忆结束后它按距离上船，不走提示和点击这一步。

**改了什么**
- 回忆在提示本该出现的地方就触发（船底下 1.5 m 的老条件也保留）。她漂到船底的速度不超过 `memory.drift_speed`（1.2 m/s，至少 1.2 s）。
- 回忆的结束：
  - 播满 `memory.seconds`（45 s，没改）；
  - 或者 6 s 后松开左键（原来就有）；
  - 或者 `memory.leave_after`（6 s）之后，重新按下 WASD 并游 `memory.leave_hold`（1 s）。只算回忆开始后重新按下的键，游进来时一直按着的那一下不算。
  - 结束时：画面后处理、音乐、镜头、手的姿势全部复原，她回到可以游的状态。回忆结束 1.5 s 以后才出提示。
- 自动通关也改成玩家这条路：回忆的开关看 `fall.under_boat_memory`，上船也是等提示出来以后点击（自动通关在提示出来 0.4 s 后算作点击）。剩下的差别只有两处：怎么游（自动通关直接朝目标游，玩家用 WASD 加镜头俯仰），和什么时候开始游（自动通关不等镜头绕完）。
- `-autopilot-human` 现在完全走玩家这条路：按真实的按键、用镜头俯仰调深浅、用设备事件点左键。为此在 `Autopilot.cs` 加了一行：`FallWantsLmb` 为真时按左键。
- 测试用的参数：`-river-swim-side <m>`（直接游到船边这个距离），`-river-memory-leave`（回忆开始 8 s 后游走）。
- `fall.under_boat_memory` 的默认值改成 1，`RiverLight.cs` 和 `Tools/river/river_tune.json` 两处都改了。

**结果**（都设了 300 s 超时，没有一次超时）

| 运行 | 回忆开始 | 回忆结束 | 上船 |
| --- | --- | --- | --- |
| join37 自动通关，`-chapter 1 -ch1-end`，用包里烘好的 tune | 22.5 s | 34.3 s（播满 45 s） | 35.4 s |
| join38 真人输入，`-river-fall`，游到船边 2.5 m | 19.2 s | 30.9 s（播满 45 s） | 31.7 s（提示出来后点击） |
| join39 真人输入，`-river-fall`，回忆中途游走 | 18.9 s | 21.6 s（游走，回忆播了 9.0 s） | 22.5 s |

**那 3 根茎为什么挪不开**（`under.stem_lulu_clear` 现在是 1.0）
- 3 根茎是 10261、10266、10297，10266 和 10297 就是上一趟压在她身上的那两根。
- 它们的脚往左挪满 12 步（4.2 m）后，已经爬上了池子左边的壁：池底的高度从 −3.6 m 升到 +2.9～+3.3 m，离水面只剩 1.7～2.1 m。这时候和视线的距离只有 0.55、0.85、0.96 m，都还不到 1.0。
- 在两边各 6 m 范围内找最好的位置，也只能到 0.74、1.15、1.09 m。
- 只量靠顶的那 0.3 m（被浮叶拿着的那一段），距离是 0.57、0.82、1.01 m。所以 10297 和 10266 是顶本身就在走廊里，只挪脚怎么都挪不开，要连浮叶一起挪（`under.stem_lulu_pads 1`），或者把 clear 调小。
- 另外：挪不开的茎，脚还是停在挪到的最后那个位置（壁上，水面下 2 m 左右），茎会斜着拉 4 m 左右。这个没改。

### 11.27 第十八趟：仰视画面里斜穿全画的近茎、左边断在亮口里的梢头（2026-11-24）

**怎么查的**：`LogHanging` 里加了 `LogDrawnStems`：按着色器的样子（`BendStem` 的弯，在 CPU 上照抄 `LRhash3`；花茎用这一帧被风吹弯的顶）算每根茎画出来的线，列出离镜头 4 m 以内或在画面上跨度超过 0.6 的茎（`drawn near/long stem`），以及每根梢头落在画面里、在水面下或刚出水的茎、是谁托着它（`stem top in view ... held by`）。另外在下沉时每 0.25 s 记一次镜头位置（`river fall: camera at`）。诊断跑在 `Logs/run_20261124_join42`（带测试 tune）。

**A. 斜穿画面的近茎**
- 是哪根：**池茎 10255**，一根光茎（没有浮叶，PoolStems 的 else 分支）。日志：`drawn near/long stem 10255 (pool): nearest 4.47 m drawn (4.13 straight) ... screen box (0.51,-0.02)..(0.95,1.05) span 1.16; foot (5.66, -2.32, 495.92) ... top (1.27, 5.31, 493.07) screen (0.50,1.09)`。
- 原因：它本来是一根直立的茎，正好立在仰视镜头头顶（脚 (1.41, −3.63, 493.17)，顶 (1.27, 5.31, 493.07)；镜头在 (1.27, −1.90, 492.95)）。旧的 `ClearUpCam` **只挪脚**，而且最近点靠近顶时挪的量是差值的 5 倍，于是把脚挪开了 5 m，顶还留在镜头正上方 7 m 处：茎从她右下方一直斜到镜头头顶，横穿整幅画。挪完它离镜头 4.1 m，已经在 3.2 m 之外，没有任何检查再看它。
- 你的三个猜测：① `ClearLuluSight` 挪脚把它推过来：不是主因（是 `ClearUpCam` 自己挪的），但修完第一版以后确实发生了，见下；② 按直线算、没算弯：对这根影响很小（弯后 4.47 m，直线 4.13 m）；③ 不是池茎：不对，它是池茎。
- 镜头在下沉时动不动：动。`fall.up_in` 那几秒里从跟随镜头混进来（join42 测试 tune 下，水上 (0.45, 8.28, 490.87) 一路下到 (1.27, −1.90, 492.95)，大约每往上 1 m 往后 0.22 m）；之后到开始绕之前不动。实际机位和 RiverLife 算的差 0.10 m。
- 改了什么：
  - `ClearUpCam` 整根挪：脚、顶、它的浮叶一起水平挪开（茎保持直立），每步 0.25 m，最多 12 m；距离按画出来的样子算（`DrawnStemGap`，照抄着色器的弯）。机位按 `Chapter3River.Fall` 的做法再加「离床面至少 0.45 m」。
  - 要避开的不只是静止的机位，还有镜头混进来那一段水下的路（`UpCamPoints`）：从机位往上到水面，每 0.5 m 一个点，要求的距离从 `under.stem_cam_clear` 过渡到 `under.stem_cam_path_clear`。
  - `ClearLuluSight` 挪茎时，落在镜头避让范围里的位置不算数，接着往前挪。光茎（没浮叶托着的）整根挪，不再只挪脚：第一版修完以后，10255 被整根挪开，又被 `ClearLuluSight` 只挪了脚 1.5 m，变成一根从她右边斜到镜头旁的长线（join45 的 `fall_sink` 右侧）。
  - 两道清理之后再跑一次 `ClearUpCam`，然后 `CheckUpCam` 检查全部茎（不只池茎），日志 `the look-up camera (after the clears): N stems inside its clearances; the nearest as drawn is stem i at d m`。
  - 解缠（untangle）会在这之后再挪茎脚（最多 1 m），所以解缠完（包括从缓存取的那次）再跑一次 `ClearUpCam` 和检查（`AfterUntangle`，日志 `(after the untangle)`）。
  - 落水缺口拿掉池子里的浮叶时，浮叶下面那根池茎也一起拿掉（池子的浮叶不按下标连着茎，`stem = -1`）。这次 0 片浮叶被拿掉，所以没起作用，是防以后浮叶被挪进缺口。日志 `0 pads (0 pool stems with them)`。
- 没做：绕到左侧的那一段（orbit）的路线不在避让范围里。join45 的 `fall_orbit_3` 左上角有一根很粗的近茎。

**B. 左边断在亮口里的梢头**
- 是哪根：**池茎 10272**，也是一根光茎。日志：`stem top in view 10272 (pool): top (1.34, 4.53, 496.11) (-0.47 m to the top) screen (0.46,0.67) 7.0 m ... held by none; pad there -`。
- 原因：不是落水缺口留下的茎（缺口拿掉叶子时本来就把茎一起收掉了，日志里缺口那几根茎都是零长度）。是 PoolStems 有意做的「光茎」：顶在 `WaterY + R(−0.6, 0.4)`，大约六成停在水面下 0–0.6 m，上面什么也没有。画面里能看到的这种梢头有十来根（10219、10220、10229、10239、10240、10244、10260、10265、10272、10273、10280），落在亮口里的就读成断茎。另外顶高出水面的那几根，在水上能看到一截没有叶子的茎露出水面。
- 新参数 `under.pool_bare_top`（默认 0，就是现在的样子）：
  - 0：照旧；
  - 1：光茎一直长到水面（顶在水面上 0.02 m）。从水下看，它伸进亮的水面；从水上看几乎看不到；
  - 2：每根光茎顶上加一片小浮叶（最大 0.45 m），变成浮叶茎；在船道里的那几根照 1 处理。这样水面上会多出十几片小浮叶。
  - 三种都不改随机数序列，别的东西的位置不变。
- 建议用 1。

**新参数**

| 参数 | 默认 | 管什么 |
| --- | --- | --- |
| `under.stem_cam_path_clear` | 1.0 m | 镜头混进仰视机位那一段水下的路上，茎至少离开多远 |
| `under.pool_bare_top` | 0 | 池子里的光茎：0 照旧，1 长到水面，2 顶上加小浮叶 |
| `under.stem_lulu_pads` | **1**（原来 0） | 你定的，`RiverLight.cs` 和 `river_tune.json` 两处都改了 |

**自动通关截图**：加了 `fall_drift_a`、`fall_drift_b`（船底回忆把她带到船底那段漂移的 1/3、2/3 处，时长照 `Chapter3River.Memory` 的算法再算一遍）；`fall_orbit_1`…`fall_orbit_4`（绕到左侧那段的每 1/5 处）。不加 `-autopilot-human` 时，自动通关在第 2 张以后就开始游，镜头不再绕，日志 `orbit shots stopped at 2 of 4 (he swims)`。四张都要的话用 `-autopilot-human`。

**`Autopilot.cs` 的一处修补**：`-autopilot-human` 的 join44 一开局打开声音册后，关册的 Tab 没有被读到，游戏一直暂停到超时。现在关不上就再按一次 Tab，最多 3 次。原因没查（join45 和 join46 都一次就关上了）。

**结果**：
- join43（默认 tune，修 `ClearLuluSight` 光茎整根挪之前的包）：9 根池茎被整根挪开，0 根挪不开；清理和解缠之后，镜头避让范围里 0 根茎，最近的是 10277，3.25 m；她的视线里 0 根茎。跑完全程，`route complete`。
- join45（`-autopilot-human` 加测试 tune，`under.pool_bare_top 1`，同一个包）：左边的断梢没有了，画面顶部中间那根斜线没有了，但 10255 又斜在右边（原因见上，已修）。
- join46（最后的包，`-autopilot-human` 加测试 tune，`under.pool_bare_top 1`）：9 根光茎整根挪开；清理和解缠之后，镜头避让范围里 0 根茎；她的视线里 0 根茎；`corridor: 0 stems`；跑完全程，`route complete`；`fall_drift_a/b` 和 `fall_orbit_1`…`4` 都截到了。
- **还没解决的**：10255 现在是直立的，离镜头 3.35 m，在 3.2 m 之外，但脚几乎和镜头在同一个深度（在镜头前方 0.2 m），从下往上看，它从右下角一直伸到 (0.66, 0.80)，画面右边仍然有一根长线，比原来细，已经不压船的剪影。可以把 `under.stem_cam_clear` 调到 4–4.5 m 试试（只用测试 tune，没有跑过），或者再加一条「在仰视画面上跨度不超过多少」的检查。
- `under.pool_bare_top 1` 的代价：从水上看（`fall_enter`），长到水面的光茎在水下显出几根浅色的细线（画面下方 3–4 根）。默认 0 时也有 1 根（join43）。

### 11.28 第十九趟：绕行后的近茎、黄色的环、漂移时的提示、船底回忆那一帧（2026-11-24）

**怎么查的**：加了 `DiagFrame`（`Chapter3River.Fall.cs`，只在自动通关时跑）：在 `fall_orbit_2`、`fall_orbit_4`、`fall_drift_b`、`fall_memory` 那一帧记下镜头、她的头和朝向、离她头 1.2 m 内的萤火虫（在头前还是头后）、镜头附近和她附近的每个 renderer（着色器、材质、屏幕范围）、几个屏幕点上盖着的东西，以及 RiverLife 在那附近画的实例。RiverLife 加了 `LogInstancesNear`、`LogLayoutNear`、`LogStemsAlong`。诊断跑在 join48（真人输入，测试 tune 只有 `fall.up_in`）。

**1. 默认值**：`under.pool_bare_top` 2、`under.stem_cam_clear` 4.5，`RiverLight.cs` 和 `river_tune.json` 两处。现在落水池里有 16 根池茎被整根挪开（原来 9 根），最远的 10254 挪了 8.75 m。

**2. 绕到左侧以后的近茎**
- 固定的路：`UpCamPoints` 加了镜头绕行的整条路（照 `Chapter3River.Fall` 的算法：绕她下沉处那条竖线，`fall.orbit_deg`，半径过渡到 `fall.orbit_r`，高度同仰视机位，离床面至少 0.45 m），取 16 个点，一直到停下的位置（也就是开始游泳时镜头所在的位置）。避让距离用新参数 `under.stem_orbit_clear`（1.5 m），不用 4.5 m，否则池子中间会被挪空。`ClearUpCam` 现在朝着离茎最近的那个点的反方向挪。
- 自由的镜头：`Lulu/Flat` 加了 `StemNearThin`：只在镜头在水下时（`_RiverStemNear.z`，由 RiverLight 在水下设 1、水上设 0），一根茎离镜头最近的地方（直线距离减去一半的弯）近于 y 米就整根变细，近于 x 米就不画。整根一起变，不会断成两截。新参数 `under.stem_near_fade`（1.0, 1.8）。水上不受影响：水上 z 是 0，函数直接返回。
- 结果：join47 的 orbit_4 那根粗茎在 join48 以后变成离镜头 2.6 m 的 10282，是一根细线，不再贴着镜头。`fall_memory` 里两根绿色楔形（10267 离镜头 0.65 m，10228 离镜头 1.0 m）在 join49 以后不见了。

**3. 黄色的「C」**
- 它不跟着她：用 join48 的 orbit_2 和 orbit_4 两个机位三角定位，两条视线在 (9.03, 4.78, 495.28) 交汇，误差 1.6 cm。这个点在池子右岸，水面下 0.2 m，离镜头约 11.5 m。在 drift_b、swim 里看起来离她近，是因为那几帧她正好在它前面。
- 查实是 RiverLife 的**叶子 325**：`mesh 5`，`leaf_old`，就是 Blender 场景里「合拢垂下的老叶」，位置 (9.35, 5.68, 495.14)，半径 0.98 m，长在茎 317（`stem_old`）上。它垂下来的边沉进水里大约 0.2 m，水下那一截用的是水上那种被晒黄的赭色，所以从水下看是一个亮黄的卷边。它是在 `Generate()` 里按图层生成的老叶（`LayerDef.old`），画它的是 `FastDraw` 的 bucket（`leafMatsNear[MOld]`，`Lulu/Leaf`）。
- 是有意放的东西，按要求没动。顺带排除的：第一次以为是岸边香蒲的脚，加了 `under.cattail_clip`（水下不画香蒲在水面以下的部分，根茎长到水面），join49 里 C 还在，说明不是它，这个参数默认改回 0。

**4. 漂移时的「WASD · Swim」**：回忆一触发（开始漂移），`swimHint.show = false`，ClickPrompt 按真实时间淡出，游戏时间 0.35 s 后整个关掉，回忆结束后也不再出现。「LMB · Board」照旧。

**5. 船底回忆那一帧**
- 先查到的结构问题：船底在 y 4.95，水面在 5.00，船只有 5 cm 在水下。回忆镜头在船底下 1 m，看到的几乎全是隔着水面看到的船。水面从下面看会按涟漪把后面的东西扭成条（`under.refract`、`under.rip_warp`），再按「水面以上的东西」的雾（`under.top_fog`）变灰；萤火虫的暖光（`SpotA`）只照得到水面以下的东西，所以船上一点暖色也没有。
- a. 右边的白色虚线：
  - 排除了三样：水面上的涟漪和尾迹线（`memory.ripples` 0，join49 还在）、白萤火虫的队列（`memory.queue` 0，join50 还在）、右桨（回忆镜头正好在右桨下方 1.3 m，`memory.oars` 0，join51 还在）。这三个参数都留着，`memory.ripples` 默认 0，另外两个默认 1（和原来一样）。
  - 从线的走向看，它是镜头右前方 4–6 m 一根竖直的细东西，被涟漪折成一段一段。最像是一根伸出水面的茎，隔着水面看到的。
  - 试的改法：回忆期间把隔着水面看到的东西调暗（`memory.above` 0.5），把涟漪的弯折调小（`memory.refract` 0.2，同时作用于 `under.refract` 和 `under.rip_warp`）。join52 里线一点没变，所以也不是隔着水面看到的东西。`LogStemsAlong` 在那条线上找到 0 根 RiverLife 的茎；尾迹只在船走动时才画，也排除。
  - **没修好**。还没排除的：在水下、不透明或在透明队列靠后的东西，比如 LineRenderer、某个粒子系统（`Lulu/BodyRoot/Dust` 等）、bucket 里的涟漪面片。下一步：在那一帧不封顶地列出这条线上所有的 renderer（包括 LineRenderer 和粒子），逐个关掉对比。`memory.above` 和 `memory.refract` 留着，默认值就是上面的数（它们本身让回忆那一帧上方的叶子暗一点、直一点）。
- b. 两根绿色楔形：就是上面第 2 条的 10267 和 10228，近处淡出以后没有了。回忆镜头的位置跟着船走，没有并进避让，靠近处淡出。
- c. 后脑勺上的「黑洞」和橘色亮斑：黑洞是她后脑勺上本来就有的圆形格栅，join48 那帧上面没压萤火虫时看得很清楚。亮斑是聚在船底下的萤火虫：有一只离头中心只有 0.12 m，在头里面，光晕的面片穿过头，画在了脸前面。改了两处：`FireflyAdditive` 加 `_Soft`（软粒子：光晕快碰到后面的面时淡出，回忆期间设 `memory.fly_soft` 0.3 m）；回忆期间每一帧把离头中心近于 `memory.fly_head`（0.35 m）的萤火虫推开。
- d. 船底：新增一层 `Lulu/MemoryUnder`（`Resources/River/memory_under.shader`，放在 Resources 里，所以会打进包）。回忆开始时在船的轮廓下面、水面下 6 cm 铺一块面，尺寸按船的网格（不算桨）在船自己的坐标轴上量。
  - 这块面的着色：
    - 木板沿船身方向排列，板缝颜色暗一些，每块板的深浅略有不同；
    - 每只萤火虫按实际位置照亮它，用高斯衰减：离得近的地方亮，远一点就落回暗色；
    - 再叠一层水下的雾，边缘是软的；
    - 失焦的量越大，板缝越模糊。
  - 透明，排在水面之后（queue 3005）、萤火虫之前；不写深度，所以她的手和头仍然挡在它前面；水上的船完全不改。
  - 回忆期间另外：`RiverLight.MemoryK` = 1（涟漪线、隔水面看到的东西、折射三个参数生效）；景深 `PostFX.focus` = `memory.defocus`。
  - 回忆结束，在 `memory.boat_fade` 秒内淡出后删掉，所有改动复原。

| 参数 | 默认 | 管什么 |
| --- | --- | --- |
| `memory.boat_under` | 1 | 1 用这一层；0 照旧 |
| `memory.boat_base` | (0.10, 0.065, 0.045) | 船底在没有光的地方的底色（sRGB） |
| `memory.boat_wood` | (0.75, 0.62, 0.50) | 被光照到时木头的颜色（sRGB） |
| `memory.boat_light_col` | (1.0, 0.72, 0.45) | 萤火虫照在它上面的光色（sRGB） |
| `memory.boat_light_k` | 0.6 | 照亮的强度 |
| `memory.boat_light_r` | 0.3 m | 每只萤火虫的光照多远（范围） |
| `memory.boat_planks` | (0.13, 0.45, 0.12) | 板宽（m）、板缝的暗、板与板的深浅差 |
| `memory.boat_fog` | (0.25, 5) | 回忆期间水下雾对船底的影响：多少（0..1）、能见度（m） |
| `memory.defocus` | 0.6 | 失焦：板缝和纹理化开的量，以及景深（`PostFX.focus`；0.6 = 原来回忆就有的量，更低不起作用） |
| `memory.boat_size` | (0.95, 0.06, 0.3) | 这一层的大小（乘船的轮廓）、在水面下多深、边缘多软 |
| `memory.boat_fade` | 1.2 s | 回忆开始和结束时淡入、淡出的时间 |
| `memory.ripples` | 0 | 回忆期间从下面看到的涟漪和尾迹线（乘 `under.ripple_k`） |
| `memory.above` | 0.5 | 回忆期间隔着水面看到的东西的亮度（乘 `under.surface_gain`） |
| `memory.refract` | 0.2 | 回忆期间涟漪对水面以上东西的弯折（乘 `under.refract` 和 `under.rip_warp`） |
| `memory.fly_soft` | 0.3 m | 回忆期间萤火虫光晕的软粒子距离 |
| `memory.fly_head` | 0.35 m | 回忆期间萤火虫离她头中心的最近距离 |
| `memory.queue` | 1 | 回忆期间白萤火虫队列的亮度（1 = 照旧） |
| `memory.oars` | 1 | 0 = 回忆期间不画桨（1 = 照旧） |
| `under.stem_orbit_clear` | 1.5 m | 镜头绕行的整条路上，茎要离开多远 |
| `under.stem_near_fade` | (1.0, 1.8) m | 镜头在水下时茎的近处淡出：近于 1.8 m 开始变细，近于 1.0 m 不画 |
| `under.cattail_clip` | 0 | 1 = 水下不画香蒲在水面以下的部分 |

- 第一版（join49）照得太亮：整块面是饱和的红色，因为用的是 `fire.glow_colour`，它的线性值红得很重。改成单独的光色，强度降到 0.6，范围 0.3 m 以后（join50 起），读得出是一块暗暖色的木板面，板缝也看得出来，离萤火虫近的地方亮一些。不过亮暗的差别还小，萤火虫自己的大光晕比它们照出来的光斑更显眼。
- 这一层的软边在水的青色上显出一圈更暗的环：暗棕和青色混在一起是暗的。可以把 `memory.boat_size` 的第三个数调大，或者把 `memory.boat_base` 调亮。
- 默认值是我按叙事（暖橘色、轻微失焦、船底被橘光照亮）估的，颜色由你调。

**运行和结果**（都设了 `timeout 360`，没有一次超时）

| 运行 | 包 | 参数 | 结果 |
| --- | --- | --- | --- |
| join48 | 诊断 + 第 1、2、4 条 | 真人输入，测试 tune | 查原因；`route complete` |
| join49 | + 船底那一层、香蒲、软粒子、涟漪线 | 同上 | 那一层太亮；C 还在（不是香蒲）；`route complete` |
| join50 | + 调暗、白萤火虫队列淡出 | 同上 | 虚线还在（不是队列）；`route complete` |
| join51 | + 桨隐藏、叶子探测 | 不带 tune | C 是老叶 325；虚线还在（不是桨）；`route complete`，无 STUCK、ERROR、Exception、-> Fail |
| join52 | 最后的包：加 `memory.above`、`memory.refract`、`memory.fly_head`，桨和队列恢复默认 | 真人输入，测试 tune | 头上干净了；虚线还在；`route complete` |

- 不带 tune 的那次（join51）用的不是最后的包：最后的包多了 `memory.above`、`memory.refract`、`memory.fly_head`，并把 `memory.oars`、`memory.queue` 恢复为 1。
