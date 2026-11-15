# PAINTERLY_RECIPE · 绘本式厚涂在 Unity 里怎么做

目标（`CLAUDE.md`「美学」）：绘本式的数字厚涂，接近水粉和不透明水彩。
这份文档是调研笔记加做法清单。**第一版写于 2026-11-14，只做了一轮检索，没有在游戏里验证过任何一条。** 每条都标了来历：

- 〔来源〕有出处，链接在文末。
- 〔通行做法〕行业里常见、但这一轮没有找到可引用的出处，用之前要自己再查一次。
- 〔本项目〕仓库里已经有的东西。

按 `CLAUDE.md` §0.5：Roma 说「不够绘本」「不够唯美」时，先回到这份文档，查资料、补一节，再改参数。每试过一条，就在第 5 节写下结果。

---

## 1. 水粉画本身是什么样的

要模仿一种画，先知道它的物理特性。

- 水粉是**不透明、快干、平而哑光**的，天然形成硬边。〔来源 1〕
- 它靠**一块一块的色片**塑形：每一片是一个明确的明度，片与片拼出体积。想要软的过渡，是在色片之间轻轻刷一下，不是整片渐变。〔来源 1〕
- 大面积的平滑渐变是水粉不擅长的。〔来源 1〕这一点对我们很重要：**屏幕上出现大片光滑的渐变，就不像水粉了。**
- 颜色上通行的是有限的调色板，几种颜色互相调出来，所以整张画是一个色系。〔来源 1〕

翻译成画面上的要求：

| 水粉的特性 | 画面上要有的 | 画面上不能有的 |
| --- | --- | --- |
| 色片塑形 | 3 到 5 级明确的明度，每级是一块平的颜色 | 连续光滑的明暗渐变 |
| 不透明 | 颜色盖住下面的东西，暗部是纯色 | 半透明的脏灰、叠加出来的灰雾 |
| 哑光 | 没有高光，或只有一小块平的亮色 | 镜面高光、金属反射、PBR |
| 硬边加偶尔的软边 | 形的边是清楚的，只有空气和远处是软的 | 所有边都糊，或所有边都锐 |
| 笔触 | 色块里有方向一致的刷痕和轻微的色差 | 均匀的噪点、胶片颗粒 |
| 有限调色板 | 一个场景一个色系 | 每个物体自己的固有色 |

---

## 2. 实时渲染里的常规手段

### 2.1 全屏的「重画一遍」：Kuwahara 滤镜

- 原理：每个像素周围取几个区域，用最平静（方差最小）的那个区域的平均色代替它。平滑的渐变会碎成平的色块，边缘保持清楚，细碎的细节被抹掉。
- **各向异性 Kuwahara**（Kyprianidis、Kang、Döllner，2009）让取样区域的形状和方向跟着画面的局部结构走，色块会顺着形体的方向拉长，看起来像顺着形刷出来的笔触，比方形的基础版更像画。有 GPU 实现，能实时处理视频。〔来源 2〕
- 2010 年的后续工作用多项式权重代替预先算好的贴图，可以在着色器里直接算。〔来源 3〕
- 〔本项目〕`Assets/Lulu/Shaders/LuluPainterly.shader` 是基础版（四个重叠方块），全片都开着，排在天空之后、透明物体之前，所以萤火虫、水面、尘雾不被抹掉。
- **下一步值得试的**：把它升级成各向异性版。预期效果是笔触有方向，而不是均匀的方块感。〔通行做法〕要注意的是性能（多一遍结构张量的计算）和镜头移动时笔触会不会闪。

### 2.2 物体表面的笔触

- 一种做法是在物体表面按世界坐标贴一层笔触色块。已知的毛病：色块固定在世界坐标里，**物体一动，笔触就在它身上滑**。〔来源 4〕所以这种做法只适合不动的东西（地面、建筑、远景），会动的角色要换成按物体坐标或 UV 贴。
- 〔本项目〕`LuluSand` 和 `LuluSky` 已经有 `_Paint` 参数（沙地的深浅色块、云的三阶平涂）。
- 〔通行做法〕用一张笔触法线贴图去扰动光照的法线，让明暗交界线变成刷出来的不规则边，而不是一条光滑的线。

### 2.3 明暗：色阶，不是渐变

- 〔本项目〕`LuluToon` 是 2 到 3 阶的色阶着色（`STYLE.md` 第 2 节）。
- 〔本项目，来自 Roma 的 Blender 场景，见 `LOOK_STUDY.md`〕他满意的那个场景里，每个材质是：漫反射 → 一条 3 到 7 级的硬边色带，色带的输入上加噪声（这就是笔触），叶子再加一层透光，最后按到相机的距离混进空气色。**这是已经被他认可的配方，Unity 里的着色器应该照这个结构做。**
- 阴影的颜色不是灰，是天空色往蓝紫偏、饱和度比亮部高一点（`STYLE.md` 第 2 节）。

### 2.4 植物

- 把叶子的法线改成朝外（按叶丛而不是整棵树），光照会变成一团一团的柔和体积，而不是每片叶子各反各的光。〔来源 5〕
- 另一种办法：做一个闭合的、法线平滑的代理网格，把它的顶点法线传给叶子。〔来源 5〕
- 叶子的透光（从背面看被照亮）是 URP 植物着色器里的常规项。〔来源 6〕Roma 的 Blender 场景里也有，他明确说过「荷叶的感觉是对的」。

### 2.5 沙和大块的地面

- 《风之旅人》的沙不追求写实：漫反射用的是自己调出来的「漫反射对比」模型，高光借的是海面在落日下的反光，再加闪粒。每一关只用一组有限的颜色。〔来源 7〕
- 对我们的提醒：Roma 已经否掉了颗粒感。**闪粒要非常克制，或者不要。** 〔本项目〕`LuluSand` 里闪粒已经调低，只在有太阳时出现。

### 2.6 空气和雾

- 〔通行做法〕远处的东西融进一种颜色（等于地平线的天色），而不是变淡变灰。距离雾加高度雾，按层分色。
- Roma 的要求：风沙、尘、光尘用色团和色带，不用点状粒子（`TASTE.md` 第 3 节）。做法是用大的、软边的、半透明的面片或者屏幕空间的色带，而不是粒子系统发小点。

### 2.7 生成的资产怎么融进来

- AI 生成的模型，贴图里常常带着烘焙进去的光影，会和引擎的光照打架。常规做法是去掉贴图里的光照信息，只留平的固有色。〔来源 8〕
- 在不打光的着色器下看模型，检查固有色本身对不对。〔来源 8〕
- AI 模型的尺寸是随意的，后处理第一步先统一尺寸。〔来源 8〕
- 对风格化和低面数的东西，可以用顶点色当主要的颜色来源，避免贴图重复。〔来源 8〕
- Tripo 的接口里有一个 `delight`（去光照）选项，文档说只在贴图版本 v3.5 下生效。〔Tripo 文档，见 `Tools/tripo.py` 开头〕用网页版时找对应的开关。
- **对我们最稳的办法**〔推断，未验证〕：生成的模型不用它自带的材质，一律换成 `LuluToon` 这类自己的着色器，贴图只当固有色用，明暗由我们的色阶和全屏滤镜来画。这样所有资产的画风由着色器统一，而不是由各自的贴图决定。

---

## 3. 推荐的搭法（从底到顶）

这是把上面的手段排成一个顺序。**是提案，不是结论**，每一层做完都要截图对着目标图看。

1. **固有色层**：每个资产一张平的固有色贴图或顶点色，没有烘焙的光影，颜色取自这个场景的调色板（`PROMPT_KIT.md`）。
2. **色阶层**：统一的色阶着色器，3 到 5 级，色带输入加笔触噪声；植物加透光；阴影带天空色。
3. **空气层**：按距离混进空气色；色团的雾和光束。
4. **重画层**：全屏 Kuwahara（先基础版，再试各向异性版），透明的东西和萤火虫排在它后面。
5. **调色层**：每个场景一张 LUT，把所有东西拉进一个色系；很淡的暗角；不要颗粒、色差、镜头脏污（`STYLE.md` 第 3 节）。

顺序的道理：前三层决定「画的是什么」，后两层决定「像不像画」。前三层不对，靠滤镜救不回来。

---

## 4. 还没查的（下一次调研从这里开始）

- 绘本和概念设计领域的系统方法：明度分组、色彩脚本（color script）、冷暖关系。这一轮没有找到可靠的一手来源，James Gurney 的《Color and Light》和他本人的网站是公认的出处，没有读到原文。
- 镜头移动时笔触闪烁（时间一致性）的常规解决办法。
- 《风之旅人》《ABZÛ》《Sable》《Dordogne》《Alba》这几款绘本感游戏各自的做法，有没有公开的技术分享。
- Unity 6 URP 里实现各向异性 Kuwahara 的现成例子和性能数据。
- 近景虚化（Roma 提到「近景的植被和细节是模糊掉的」）：是用景深，还是在画前景的时候就画成糊的。
- 「收集音符」这一刻的画面怎么设计，这是全片最重要的美学时刻，目前没有任何方案。

---

## 5. 试过的结果

每试一条，写一行：日期、试了什么、截图在哪、Roma 怎么说。

| 日期 | 试了什么 | 截图 | 结果 |
| --- | --- | --- | --- |
| 2026-11-12 | 全屏基础版 Kuwahara（`Lulu/Painterly`），全片开启 | `Docs/shots/` | Roma 看过第一幕第一步，没有单独评价滤镜，问题先搁置 |

---

## 6. 干笔触的边缘（2026-11-14）

问题：河的扁平画法 Roma 认可了，和目标图 `reference/target_river_final.png` 并排看，差得最多的是**边缘**。我们的色块边是 3D 轮廓，干净、锋利、处处一样；目标图里色块的边**大部分也是干净的**，但有一些边带一圈干笔触：

- 叶子顶边对着浅色天空的地方，深色被刷出去一排很细、很短的齿（齿约 2 到 4 像素宽、10 到 20 像素长，按 2752 宽算），齿和齿之间露出浅色，像平头笔快干的时候拖过去；
- 岸上土黄和泥、土黄和苔藓的交界，有一排横向的梳齿，边缘被「拖」出去；
- 同一张图里也有很多边完全干净：细的叶脉、茎、深色窄叶片的长边。也就是说**毛边是一段一段出现的，不是每条边都毛**；
- 色块内部还有很淡的刷痕方向（土黄里有更浅的横刷），这一项这次没有做（见 6.6）。

`TASTE.md` 第 3 节的约束：点状颗粒、整幅的噪点或纸纹麻点是被否的。所以要的是**只在边上、有方向、成段出现的齿**，色块内部保持平。

### 6.1 常规做法

**A. 屏幕空间位移（整幅推一下）**
- 原理：用一张噪声把整幅画的取样坐标推几个像素。平的色块被推了还是同一个颜色，所以**只有边会变**，直线变成手画的微微起伏的线。水彩渲染里叫 hand tremor / wobbling，Montesdeoca 等人的实时水彩系统里就有这一项，用纸的纹理或噪声推。〔来源 9、10〕
- 好处：一个节点（Blender 的 Displace）或一次采样就能做，便宜；内部天然干净。
- 坏处：低频的推只能做出「起伏」，做不出「毛」；噪声一细，整幅的细线（叶脉）也会被抖断。
- Blender：`ImageCoordinates → Noise → Displace`（5.2 的 Displace 位移单位是像素，已用 `Tools/diag/probe_compositor_units.py` 验证）。Unity：全屏 pass 里 `uv += (noise(uv) - 0.5) * amount / screenSize` 后再采样颜色。
- 运动：噪声固定在屏幕上，镜头一动，边从噪声里穿过去，边的起伏会「游」。这就是淋浴门效应：画面像隔着一块毛玻璃在动。〔来源 11〕

**B. 只在轮廓附近扰动（边缘遮罩）**
- 原理：先找边（颜色梯度、深度或法线的不连续），只在边附近施加位移或别的效果，内部不碰。Softimage 时代的 Dry Brush 滤镜就是「边用干笔、内部化成平的色块」。〔来源 12〕
- 好处：内部保证干净；可以按边的强弱分级，弱边不动。
- 坏处：一条细线（叶脉、茎）也是两条很近的强边，会被当成边处理而抖断，要另外排除；遮罩是一条有宽度的带，带里的细东西也会被波及。
- Blender：模糊后的颜色梯度（`Blur → Translate ±1 像素 → 相减`）做遮罩。Unity：一次 Sobel 或中心差分，可以在半分辨率上算。
- 运动：遮罩本身跟着画面走，不游；游的是施加在遮罩上的噪声（同 A）。

**C. 沿边缘法线的鬃毛齿（各向异性噪声 + 方向场）**
- 原理：在 B 的遮罩里，位移的方向取「横跨这条边」的方向，位移的大小取一张「沿这个方向拉长、横着很细」的噪声。相邻的几列像素被推的距离不同，边就变成一排梳齿，每个齿是一根拉直的笔毛痕。方向场用颜色的结构张量（Di Zenzo 的多通道梯度）求，和各向异性 Kuwahara 用的是同一种东西。〔来源 2〕 Montesdeoca 等人 2017 年专门做了实时的 dry-brush 和 gaps & overlaps（色块之间的缝和叠），思路相同：效果只在边上，由笔触方向和纸的高低决定哪里断开。〔来源 10〕
- 好处：最接近目标图的「拖出去的齿」，而且有方向；齿可以稀疏（只让最强的几根笔毛动），所以边是「一段干净一段毛」。
- 坏处：节点多；噪声不能每个像素各转一个角度，要做几个固定方向再按方向加权（这里做了 0、45、90、135 度四个）；齿太细会变成像素级的锯齿。
- Blender：见 6.3。Unity：一个全屏 pass 能做完；四个方向的噪声换成一张预先烘好的「笔毛」贴图采样四次，便宜。
- 运动：和 A 一样，齿是屏幕空间的，镜头一动齿会沿边爬。见 6.4。

**D. 各向异性 Kuwahara 和它的方向场**
- 原理：见 2.1。它沿局部结构方向把颜色抹平，色块会顺着形拉长。〔来源 2、3〕
- 好处：已经在用（`scene_layers.py` 的 Kuwahara，Anisotropic，size 3）。
- 坏处：**它只会让边更干净、更平，不会让边毛**。它是「把色块刷平」的那一半，干笔触是另一半。它的方向场节点里不露出来，要用就得自己再算一遍（C 里就是自己算的）。
- 运动：Kuwahara 本身逐帧稳定，但小尺寸下边上会有轻微闪动。

**E. 在边上叠纸纹或露底**
- 原理：在边缘遮罩里乘一张纸纹或刷痕贴图，让边上露出底色。水彩渲染里的 edge darkening、granulation 是这一类。〔来源 9、10〕
- 坏处：纸纹在画面上就是点和麻，Roma 否过（`TASTE.md` 第 3 节）。**不做。**

**F. 物体空间或世界空间的扰动（避开淋浴门）**
- 原理：让笔触粘在物体上，而不是粘在屏幕上。几种办法：
  - 在着色器里，用物体自己的 UV 或物体空间坐标的噪声去咬它的轮廓（alpha clip 掉叶子边缘的一圈），齿就长在叶子上，镜头怎么动都不会爬。
  - 全屏 pass 里用深度重建世界坐标，在世界坐标上取噪声。缺点是远近的齿大小不一样，要按深度调频率。
  - Bénard 等人的 dynamic solid textures：物体空间的三维纹理加「无限缩放」，让笔触在屏幕上大小不变、又跟着物体走，能放进游戏引擎，几乎不掉帧。〔来源 13〕
  - Bousseau 等人把颜料纹理沿光流平流（advection），视频里用；实时游戏里要运动矢量。〔来源 11〕
- 好处：没有淋浴门，笔触属于物体。
- 坏处：每种材质都要改；物体空间的齿在近处会变大、远处变成一像素，要处理；Blender 的静帧用不上它的好处。

**G. 别的游戏和工具里的做法**
- Unity 6 URP 的全屏后处理走 Full Screen Pass Renderer Feature：一个全屏材质（Fullscreen Shader Graph 或手写 Blit 着色器），可选读颜色缓冲、深度缓冲，注入点可以选在透明物体之前或后处理之后。〔来源 14〕
- 商业的 Unreal 画风包在笔触层上加噪声遮罩，并提醒它放在 TSR 之后会抖。〔来源 15〕 对我们的提醒：位移要排在 TAA 之后，否则 TAA 会把齿当成噪声抹掉或拖影。
- 一个 Unity 全屏「梵高」着色器在采样邻域时用噪声偏移邻点，让色块边不均匀。〔来源 15〕

### 6.2 推荐的组合和理由

**A + B + C，外加 F 留给 Unity。** 也就是：
1. 整幅的慢起伏（A）：1 到 2 像素、周期 60 像素左右，让所有直边变成手画的线。幅度小，不会抖断细线。
2. 只在强边上的鬃毛齿（B 定在哪、C 定什么样）：方向横跨这条边，齿稀疏、成段出现，远处淡掉。
3. 细线不当边（B 的补丁）：找边之前先在每个颜色通道上做一次开运算加一次闭运算（先 min 再 max，再先 max 再 min），把比一定宽度窄的亮线（叶脉）和暗线（茎、芦苇）抹掉，它们就不会被当成边、不会长毛。方向仍然从原图算。
4. Lulu、小狗、船、桨整个排除，花、花苞、莲蓬只排除齿（Blender 里用 Cryptomatte；Unity 里画一张遮罩）。

为什么不是别的：D 已经有了，它只管平不管毛；E 被否；F 是对的方向，但静帧里看不出差别，代价是改每一个材质，留到 Unity 阶段（见 6.4）。

### 6.3 Blender 合成器里怎么做的

`Tools/blender/river/scene_layers.py`，函数 `brush_edges()`，接在 Kuwahara 后面、泛光之前；参数在 LOOK 块的 `BRUSH_*`。`BRUSH = 0` 时一个节点都不建，画面和以前完全一样。所有长度按 1920 宽的像素写，乘 `--size / 1920`，噪声在「1920 宽的像素坐标」上取，所以 1280 和 1920 的齿在画面里的位置、大小都一样。

节点链：`ImageCoordinates.Pixel ÷ k` → 两张噪声（慢起伏一张；鬃毛四个方向各一张，按方向加权）。找边：原图 `Blur` → `Translate ±k` 相减 → 结构张量 (Jxx, Jyy, Jxy) → 方向 = ½·atan2(2Jxy, Jxx−Jyy)；强度用「去掉细线以后的图」的同一个量。遮罩 = smoothstep(强度) × 成段的低频噪声 × (1 − 距离 × `BRUSH_FAR`) × (1 − 花)。位移 = 慢起伏 + 方向 × 鬃毛 × 遮罩，再乘 (1 − 人物和船)。`Displace`（像素单位，边界 Extend）→ `AntiAliasing`（SMAA，把齿的像素台阶磨圆）。

| 参数 | 默认 | 管什么 | 建议范围 |
| --- | --- | --- | --- |
| `BRUSH` | 1.0 | 总强度，同时乘两种位移；0 = 关 | 0.5 到 1.7 |
| `BRUSH_WOBBLE` | 1.5 | 慢起伏的幅度，像素 | 0 到 3；大于 4 线开始晃 |
| `BRUSH_WOBBLE_SIZE` | 60 | 一个起伏的长度，像素 | 40 到 150 |
| `BRUSH_FRAY` | 8 | 齿能伸多远，像素 | 4 到 12；大于 12 像刮出来的 |
| `BRUSH_BRISTLE` | 2.5 | 一根齿多宽，像素 | 2 到 4；小于 2 变成像素噪点，4 像撕纸 |
| `BRUSH_STRETCH` | 4 | 齿的长宽比 | 3 到 6；1 = 不规则的毛团 |
| `BRUSH_SPARSE` | 0.2 | 多少根笔毛不动；越大越稀，边越多干净段 | 0 到 0.5 |
| `BRUSH_HAND` | 0 | 齿的方向：0 = 横跨每条边（像目标图），1 = 全画面一个手势方向 | 0 到 1 |
| `BRUSH_ANGLE` | 25 | 那个手势方向，度 | 随意 |
| `BRUSH_PATCH` | 0.5 | 有多少边长出齿（其余是干净段） | 0.3 到 1 |
| `BRUSH_PATCH_SIZE` | 110 | 一段毛、一段净的长度，像素 | 60 到 250 |
| `BRUSH_EDGE` | 0.12 | 边要多强才长齿（线性 RGB 的颜色距离） | 0.06 到 0.3 |
| `BRUSH_EDGE_BLUR` | 8 | 找边前的模糊，像素；决定齿出现在边两侧多宽的带里 | 4 到 14 |
| `BRUSH_THIN` | 14 | 宽度小于它两倍的线不当边（叶脉、茎、芦苇），像素；0 = 关 | 7 到 18 |
| `BRUSH_FAR` | 0.8 | 齿随距离淡掉多少（和空气同一个距离量） | 0.5 到 1 |
| `BRUSH_KEEP_PROPS` | 1 | Lulu、小狗、船、桨完全不动 | 保持 1 |
| `BRUSH_KEEP_FLOWERS` | 1 | 花、花苞、莲蓬不长齿（仍有慢起伏） | 0 到 1 |
| `BRUSH_AA` | True | 齿上的像素台阶用 SMAA 磨圆 | — |
| `BRUSH_DEBUG` | False | 出遮罩图：青 = 齿的遮罩，红 = 排除的人物和船 | 调 `BRUSH_EDGE` 时用 |

### 6.4 搬进 Unity 要注意的

- **会游。** 这次的齿和起伏都是屏幕空间的。镜头一转，边从固定的噪声里穿过，齿会沿着边爬、起伏会像隔着水看。办法按推荐顺序：(1) 叶子这种不动的大东西，把齿做进它自己的着色器（F 的第一种，用 UV 噪声咬掉叶缘一圈），全屏 pass 只留慢起伏；(2) 全屏 pass 里噪声用深度重建的世界坐标取，并按深度调频率；(3) 风格上接受它，但把噪声按 8 到 12 帧每秒跳一次（手绘动画的 line boil），比连续地游舒服。三种都要在游戏里录一段转镜头看过才算数。
- **性能。** 贵的是找边：模糊加 12 次单通道的 min/max（半径 14 像素）。Unity 里：在半分辨率上算遮罩和方向，RGB 三个通道放在一张图里一起做，开加闭一共 4 次 min/max，每次拆成横、竖两遍（方形的结构元素可以分离），共 8 遍；鬃毛噪声换成一张预烘的笔毛贴图，四个方向采样四次；位移和 SMAA 各一次全分辨率采样。估计在 1080p 上 1 毫秒上下，**没有测过**。
- **排在哪。** 在 TAA 之后（否则齿会被时域抗锯齿当成噪声抹掉或拖出残影），在 UI 之前；透明物体（萤火虫、水面的光）最好排在它后面，和 2.1 的 Kuwahara 同一个位置。
- **排除。** Cryptomatte 在 Unity 里没有，改成一个 Renderer Feature 把 Lulu、小狗、船（以及花）画进一张 R8 的遮罩；距离淡出直接读深度（`copyDepthMode` 已经是 `AfterOpaques`，§4）。
- **分辨率。** 参数按「1920 宽的像素」写，Unity 里用 `_ScreenParams.x / 1920` 换算，不同分辨率下齿一样大。

### 6.5 Blender 5.2 合成器里查到的事实

- 5.2 的合成器里能用的纹理节点：Noise、Voronoi、Wave、Gabor、Magic、White Noise、Brick、Checker、Gradient（`ShaderNodeTex*`），坐标用 `CompositorNodeImageCoordinates`（`Pixel` 是整数像素，`Normalized` 是 0..1，`Uniform` 是 −1..1 按宽度）。清单脚本：`Tools/diag/list_compositor_nodes.py`。
- `Displace` 的 `Displacement` 是像素；`Translate` 的 X、Y 是像素；`Blur` 的 `Size` 是半径（像素）。验证脚本：`Tools/diag/probe_compositor_units.py`。
- `MapUV` 拿 `Normalized` 坐标加偏移的结果全黑，没有查原因，这次没用它。
- 现有的 Kuwahara `--brush 3` 是绝对像素，不随 `--size` 缩放：1280 和 1920 的抹平程度不一样（这次没改，记一笔）。

### 6.6 试验结果

| 日期 | 试了什么 | 图 | 结果 |
| --- | --- | --- | --- |
| 2026-11-14 | 第一版：亮度梯度做遮罩，各向同性的细噪声沿梯度推 | `Logs/previews/brush/try1_*` | 齿是一像素的锯齿和麻点，像数码噪声，不像笔；叶脉被抖断。否 |
| 2026-11-14 | 噪声沿齿的方向拉长（四个方向加权） | `try2_*` | 出现了真正的梳齿，像干笔拖过；叶脉仍断 |
| 2026-11-14 | 找边前用 min/max 去掉细线；SMAA | `try3_*` | 叶脉完整了；土黄和苔藓的交界没有齿（亮度差太小） |
| 2026-11-14 | 改成颜色的结构张量（RGB 一起） | `try4_*` | 岸上颜色交界也长齿了；整体像锯齿叶，太规则；茎和远处都毛 |
| 2026-11-14 | 远处淡出、花不长齿、笔毛稀疏化、成段出现、细线阈值加大到 14 | `try5_*`、`try6_*`、`mid_*`、`thin14_*` | 茎干净了，叶缘一段毛一段净，花和 Lulu 不变。定为默认 |
| 2026-11-14 | `BRUSH = 0` 和改动前的渲图逐像素比 | `zero_diff_*` | 四个机位最大差 1/255（渲染噪声），证明没碰别的 |
| 2026-11-14 | 弱（0.5）、中（1.0）、强（1.7）三档，boat 和 side | `weak_*`、`mid_*`、`strong_*`，局部放大 `zoom_side_levels.png`、`zoom_boat_levels.png` | 弱几乎看不出；中是默认；强的叶缘接近目标图叶顶对天的那种毛边，但更多边一起毛 |
| 2026-11-14 | 1280 和 1920 同位置并排 | `zoom_1280_vs_1920_side.png` | 齿的位置和大小一致 |
| 2026-11-14 | 宽笔毛的变体（`BRISTLE 4, STRETCH 3, SPARSE 0.1, FRAY 7`） | `varB_1920_side.png`、`zoom_default_vs_varB.png` | 齿更粗更像撕纸；目标图的齿更细，所以默认留在 2.5 |

和目标图比还差的（按明显程度）：
1. 目标图的毛边是「一片」细齿，齿的末端是碎的、断续的（笔快干时颜料断开），我们的齿是一根根干净的细刺，整体看上去偏「毛茸茸」而不是「干刷」。要更像，可能要在齿的末端再加一层断续（沿齿方向的第二张噪声把齿切成几段），这次没做。
2. 目标图里哪条边毛、哪条边净是画家挑的（对着天的叶顶、岸的交界毛，窄叶片的长边净），我们是噪声随机挑的，所以有些不该毛的边也毛了（比如顶上几片浅叶互相的交界）。
3. 色块内部没有刷痕方向（目标图的土黄里有更浅的横刷，大叶面上有很淡的笔痕）。这一项要在材质里做（2.2 的笔触），不该在全屏位移里做，因为位移在平色里看不出来。

副作用：叶脉不断（细线排除生效）；花、Lulu、小狗、船的轮廓没有变；没有颗粒，色块内部逐像素不变（差异图上的变化全在边上，叶脉只被慢起伏整体挪了一两个像素）；没有新的颜色出现（位移只是重新取样已有的像素，SMAA 只在两个已有颜色之间混）。宽于 28 像素的粗茎在强档下仍会长一点毛。

**没有验证的**：Roma 还没看；只看了静帧，镜头运动时游不游没有试（Blender 里也可以渲一段转镜头的序列来看，这次没做）；Unity 里的性能估计没有测。

---

## 7. 叶子里面的晕染（2026-11-14）

问题：Roma 看了带「深、本、亮」过渡的叶子：「reference 图片的细节不仅仅是荷叶颜色的渐变，而是有点油画颜色晕染的感觉」（放大图 `reference/target_river_colour_leaves.png`）。我们的过渡是一个连续的软渐变，读起来像喷枪。参考图放大以后看到的：

- 一片叶里是好几块颜色叠起来，色相也在变：深青蓝 (0.12,0.56,0.55)、青绿 (0.18,0.63,0.56)、翠绿 (0.24,0.77,0.58)、鲜绿 (0.36,0.78,0.47)，上层叶是鲜绿 (0.45,0.87,0.33)、黄绿 (0.61,0.87,0.37) 和柠檬 (0.85,0.97,0.60)，个别地方有暖的赭黄 (0.76,0.64,0.28)；
- 每一块像一笔湿的颜料：**一侧的边化开，另一侧的边看得见**。大叶上常见的是脐上方一块深青的扇面，它的一条边顺着一根叶脉，是清楚的，另一条边往外化开；
- 色块顺着叶子的结构走：两根叶脉之间的一瓣（扇面）、绕脐的一圈、横压过去的一大笔；
- 朝上、朝光那段叶缘常有一条更浅的黄绿边，宽窄不匀，会断开；
- 被上面的叶子压住的地方更深更青，边是化开的，不是投影的硬边；
- 浮叶：橄榄、黄绿、暖黄像云一样晕在一起，局部有一道清楚的边。

约束（`TASTE.md` 第 3 节）：碎的影子、点状颗粒、迷彩都是被否的。所以色块要**大、少（一片叶两到四块）、有结构**，不是一张均匀的噪声图。

### 7.1 常规做法

**A. 分层的笔触噪声（fBm 叠几层）**
- 原理：低频噪声定大块，高频噪声只在边上起作用。用阈值把噪声切成色块，比直接拿噪声当颜色更像「一笔一笔」。
- 好处：便宜，一个 Noise 节点就有。
- 坏处：单用它就是均匀的云，没有结构，看上去像迷彩，正是要避开的。只适合当别的场的扰动。
- Blender：`ShaderNodeTexNoise`（Detail 是叠的层数）。Unity：一张可平铺的噪声贴图采样两三次，或者程序化的 value noise。

**B. 域扭曲（domain warping）**
- 原理：f(p) 换成 f(p + k·q(p))，q 本身也是噪声（两个通道用不同的偏移，比如 (5.2, 1.3)）。规则的形（扇面、环、直的笔）的边界被推成流动的、像颜料淌开的曲线。k 小时轻轻流动，k 大时变成大理石纹。〔来源 16〕
- 好处：保住了大形的结构（扇面还是扇面），只是边在「流」。这是从「几何的块」到「湿颜料」最省的一步。
- 坏处：k 太大，扇面就认不出来；每多扭一层就多两次噪声采样。
- Blender：两个 Noise（偏移不同）→ Combine XYZ → Vector Math 加到坐标上。Unity：`p += k * (tex2D(noise, p*s).rg - 0.5)`，一张 RG 噪声贴图采样一次就有两个通道。

**C. 一侧软一侧硬的边（不对称的 smoothstep）**
- 原理：湿画法里一笔颜料落下，起笔那一侧的边是颜料堆起的清楚的边（wet-on-dry），另一侧接到还湿的地方就化开（wet-in-wet）。实时水彩的文献把这两种边分开处理：湿碰干是硬边，湿碰湿是羽毛状的软边。〔来源 17、10〕 着色器里的做法：对场 t 用两段不同宽度的过渡，进来的那侧过渡窄（0.02 到 0.05），出去的那侧宽（0.3 到 0.6）。
- 好处：一下子就从「喷枪」变成「一笔一笔」。和喷枪最大的差别就在这条边上。
- 坏处：要有一个「方向」：哪一侧是起笔。扇面用角度（每一瓣从一条叶脉开始），环用半径（内硬外软，或者反过来），宽笔用横跨它的方向。
- Blender：两个 Map Range（Smoothstep）相乘：`ramp(t, 0, hard) × ramp(t, 1, 1 − bleed)`。Unity：`smoothstep(0, hard, t) * smoothstep(1, 1 - bleed, t)`。

**D. 沿物体自身方向拉伸的各向异性噪声**
- 原理：在叶子自己的极坐标（角度、脐到叶缘）里取噪声，沿径向拉长、沿角度方向压窄，就是顺着叶脉的刷痕；沿某个方向拉长，就是横压过去的一笔。〔来源 18〕
- 好处：色块顺着叶子的结构走，不会像贴上去的图案。
- 坏处：极坐标在脐附近会收拢，要么在脐附近淡掉，要么用笛卡尔坐标（v·cos 角度, v·sin 角度）取噪声，再在里面算角度。
- Blender：UV 的 u（绕脐，0 到 1）和 v（脐到叶缘），已经在叶子的网格上了。Unity：生成的叶子没有这种 UV，要在物体空间里算 atan2 和到脐的距离，或者导入时烘进 UV2。

**E. Voronoi / 细胞噪声做成块的色斑**
- 原理：每个细胞一个 ID，用 ID 去查一张色表，就得到一块一块的平色；细胞拉长、转向就成了笔触。Blender 里很多「厚涂着色器」都是这个结构。〔来源 18、4〕
- 好处：天然成块，每块一个颜色。
- 坏处：细胞的边是直线拼成的多边形，太「碎」，而且和叶子的结构无关，放到一片叶上很容易变成迷彩。这里只借它「ID 查色表」的思路，细胞换成扇面的瓣、环和宽笔（每一块的 ID 来自瓣的序号或者每叶的哈希）。
- Blender：`ShaderNodeTexVoronoi`（Color 输出就是每格一个随机色）。Unity：`voronoi()` 函数或一张 ID 贴图。

**F. 色相抖动和有限的色表**
- 原理：每一块从这一层的一张 4 到 6 个颜色的小色表里取色，再加一点点色相偏移。水粉本来就是有限调色板加色片叠出形（第 1 节）。
- 好处：颜色的种类可控，不会出现色表以外的脏色；色相在变，不只是明度在变（参考图正是这样）。
- 坏处：抖得太多就花。
- Blender：Color Ramp 用 Constant 插值当色表，后面接 Hue/Saturation/Value。Unity：一张 1×N 的色表贴图，点采样。

**G. 被压住处的深色（来自光照，但要软）**
- 原理：读出这一点受了多少直射光（被别的叶子挡住的地方少），把颜色往深色推。EEVEE 的阴影边很硬（太阳角 1.5°），直接用会是碎的硬投影，Roma 否过。软的办法：(1) 给叶子单独一盏角度很大的太阳（光照链接，只照叶子），它的半影宽；(2) 用 AO（环境光遮蔽）节点，天然是软的，但它是屏幕空间的，画面外的叶子挡不住；(3) Unity 里可以用阴影贴图做 PCF 宽核，或者烘一张模糊的「遮挡」贴图投到叶子上。
- 坏处：任何方式都会让叶面上出现别的叶子的形状，做得不软就是迷彩。默认要轻。

### 7.2 选了什么组合，为什么

**D 定结构（扇面、环、宽笔，在叶子自己的坐标里）→ B 把边推成流动的 → C 让每块一侧硬一侧化开 → F 每块从这一层的色表取色加一点色相抖动；A 只用作扭曲用的噪声；E 只借「ID 查色表」；G 用单独一盏软太阳（光照链接），默认很轻，做不软就关。**

理由：参考图里的色块是有结构的（扇面顺着叶脉、深色绕着脐、横的一大笔），所以结构必须来自叶子自己的坐标，不能来自世界空间的噪声（那样就是迷彩）。湿颜料感主要来自两件事：边在流（B）和边不对称（C），喷枪感正是因为我们的边两侧对称、处处一样软。色表（F）保证颜色干净。

### 7.3 Blender 里怎么做的

`Tools/blender/river/scene_layers.py`，函数 `wash()`，在 `leaf_material()` 扁平分支里「深、本、亮」过渡之后、叶脉之前调用；参数在 LOOK 块的 `WASH*`、`WASH_PALETTES`、`RIM_LIGHT*`、`SHADE*`。`WASH = 0`、`RIM_LIGHT = 0`、`SHADE = 0` 时一个节点都不建，画面和以前逐像素一致（四个机位最大差 1/255）。

做法：
- 坐标：叶子自己的圆盘，(v·cos 2πu, v·sin 2πu)，u 是绕脐的 UV，v 是脐到叶缘。用笛卡尔坐标取噪声，脐附近不收拢、u 的接缝处连续。
- 域扭曲：两张低频 Noise（Detail 1，偏移 (5.2, 1.3) 加每叶偏移）把坐标推 `WASH_WARP` 个叶半径，再在推过的坐标里算角度和半径。
- 三类色块，每块一个「清楚的边」和一个「化开的边」（`ramp(t, 0, HARD) × ramp(t, 1, 1 − BLEED)`）：
  - 环：绕脐，半径每叶不同；化开的宽度随角度变（朝每叶一个方向那侧宽，另一侧几乎是硬边）；颜色取色表最深的两个；
  - 扇面：每叶 `WASH_FANS` 到 +3 瓣，只画其中 `WASH_FAN_FILL`；每瓣从一侧的叶脉位置清楚地起，往另一侧化开，往外超过它的长度后软软地收；颜色推向色表两端（深或亮）；
  - 宽笔：每叶一个方向的一条带，两侧被一张只沿着笔走向变化的噪声推成不齐的边；少数叶（`WASH_WARM_SHARE`）是暖赭黄。
- 每块的颜色从 Constant 插值的 Color Ramp（色表）里取，过一个 Hue/Saturation 节点做 ±`WASH_HUE` 的色相抖动。
- 每片叶用哪几类、几瓣、哪种颜色、硬边朝哪边，全部由 `LeafC` 的两个每叶哈希算出，不抽随机数。**坑**：每叶的数经过 UV 插值会带 1e-7 的误差，常见的 `fract(sin(x)·43758)` 把它放大成逐像素的噪声，叶面上出现一层细的波纹（t4 那一轮）。改成温和的 `fract(x·37.7 + 常数)` 就没了。Unity 里同样要注意：每叶的数如果从顶点属性来，哈希要温和，或者先量化。
- `WASH_REPLACE` 把十二步的平滑过渡调淡一部分（它的柔光带就是喷枪感的来源）。
- 叶缘亮边（`RIM_LIGHT`）：朝 `LEAF_LIGHT_DIR` 那一段叶缘，宽度和断口只随绕叶缘的角度慢慢变（噪声只取角度的 cos、sin），所以内侧是一条长的平滑线，不是碎点（第一版用了二维噪声，是一串斑点）。
- 被压住处（`SHADE`）：默认读 EEVEE 的 AO 节点（3 米以内），本来就是软的。另一种做法，给叶子单开一盏 30° 的宽太阳（光照链接只照叶子，`Tools/diag/eevee_light_link_probe.py` 证明 EEVEE 5.2 支持光照链接和软阴影）也做了，但这片荷叶林里几乎每片叶都在影子里，读数只有 0.45 和 1 两档，出来的是大块的光斑，不是「被压住」，所以不是默认。

| 参数 | 默认 | 管什么 | 建议范围 |
| --- | --- | --- | --- |
| `WASH` | 0.9 | 色块的不透明度（0 = 关） | 0.4 到 1.0 |
| `WASH_LAYER` | NEAR 0.25、FAR 0.4、TALL 0.9、其余 1 | 每层的倍数（暗框和远墙几乎不动） | — |
| `WASH_REPLACE` | 0.2 | 平滑过渡在色块下面调淡多少 | 0 到 0.5 |
| `WASH_WARP` / `WASH_WARP_SCALE` | 0.18 / 1.5 | 扭曲的幅度（叶半径）和涡的大小 | 0.1 到 0.3 / 1 到 2.5 |
| `WASH_HARD` | 0.05 | 清楚那条边的宽度（占一块的比例） | 0.01 到 0.15 |
| `WASH_BLEED` | 0.75 | 化开那条边的宽度 | 0.4 到 1.0 |
| `WASH_FANS` / `WASH_FAN_FILL` / `WASH_FAN_REACH` | 7 / 0.35 / (0.55, 1.0) | 瓣数、画几瓣、往外伸多远 | 5 到 10 / 0.2 到 0.5 |
| `WASH_RING` / `WASH_RING_R` | 0.8 / 0.42 | 有环的叶占多少、环的半径 | 0.5 到 1 / 0.3 到 0.55 |
| `WASH_STROKE` / `WASH_STROKE_W` / `WASH_RAGGED` | 0.6 / 0.55 / 0.5 | 有宽笔的叶占多少、宽度、边有多不齐 | 0.3 到 0.8 / 0.4 到 0.8 / 0 到 1 |
| `WASH_HUE` | 0.02 | 每块的色相抖动 | 0 到 0.05 |
| `WASH_WARM` / `WASH_WARM_SHARE` | (0.76, 0.64, 0.28) / 0.07（0.12 时近景几片青叶上横着一笔橘黄，偏脏） | 暖赭黄、带它的叶占多少 | 0 到 0.2 |
| `WASH_PALETTES` | 每层 4 到 6 色 | 从 `target_river_colour_leaves.png` 取样 | — |
| `RIM_LIGHT` / `_W` / `_FROM` / `_GAPS` / `_COLOUR` | 0.55 / 0.07 / 0.15 / 0.35 / (0.88, 0.96, 0.56) | 朝光那段叶缘的浅边：强度、宽、占叶缘多少、断口、颜色 | 0.3 到 0.8 / 0.04 到 0.12 |
| `SHADE` / `SHADE_SOURCE` / `SHADE_AO_DIST` / `SHADE_RANGE` | 0.5 / "ao" / 3.0 / (0.80, 0.98) | 被压住处往深色推多少、读什么、AO 的距离、读数的范围 | 0 到 0.6 |
| `SHADE_ANGLE` / `SHADE_DEBUG` | 30 / False | "sun" 模式的太阳大小；出灰度读数图 | — |

### 7.4 试验结果

| 日期 | 试了什么 | 图（`Logs/previews/wash/`） | 结果 |
| --- | --- | --- | --- |
| 2026-11-14 | 三个开关都为 0，和改动前逐像素比 | `eq0_*`、`eq0_diff_*` | 四个机位最大差 1/255 |
| 2026-11-14 | 第一版：扇面、环、宽笔，扭曲 0.22，亮边用二维噪声断开 | `t1_*`、`t1_zoom.jpg` | 有了一侧硬一侧化开的块；亮边碎成一串淡色斑点，像脏 |
| 2026-11-14 | 亮边的宽度和断口只随角度变；平滑过渡调淡 | `t2_*`、`t2_zoom.jpg` | 亮边成了一条长的软线；脐周围的深色变弱了 |
| 2026-11-14 | 「sun」模式的阴影读数 | `shdbg_*` | 几乎全在影子里，亮的是大块光斑，读数两档。不用 |
| 2026-11-14 | 「ao」模式的读数 | `aodbg_*` | 大部分 0.95 到 1，叶子相叠处 0.75 到 0.9，软。用它 |
| 2026-11-14 | 环更常出现、更深；AO 加上 | `t3_*`、`t3_zoom.jpg` | 像湿颜料叠的；个别块偏蓝，有小的碎块（扭曲太细） |
| 2026-11-14 | 扭曲调粗、色相抖动减小、扇面颜色推向两端 | `t4_*` | 近景大叶上出现一层细波纹：两个原因，宽笔的边噪声有横跨笔的分量（变成木纹），和哈希放大了插值误差（逐像素噪声） |
| 2026-11-14 | 边噪声只沿笔的走向；温和的哈希 | `t8_*`、`ripple_fix.png` | 波纹没了，块是干净的平色，清楚的边上还会被干笔触长出齿 |
| 2026-11-14 | 弱、中、强三档 | `levels_boat.jpg`、`levels_side.jpg`、`levels_zoom.jpg` | 见交回的报告 |
| 2026-11-14 | 默认值四个机位 1920 | `river_wash_*.png`、`sheet.jpg`、`zoom.jpg` | 见交回的报告 |

| 2026-11-14 | 第十五步：五项新参数全为 0，和晕染那一版逐像素比 | `Logs/previews/wash2/eq0_*` | 四个机位最大差 1/255 |
| 2026-11-14 | 1. 每片大叶一块主要的深青扇面（`WASH_MAIN`，朝上、略朝远处，每叶偏转，一侧硬一侧化开，其余色块调弱 45%） | `wash2/i1_main_*`、`i1_zoom.png` | 大叶脐上方出现一块清楚的深青楔形，从脐清楚地起；整片叶的主次比以前清楚，不那么花 |
| 2026-11-14 | 2. 浅边按层（`RIM_LAYERED`）：第一版几乎看不出 | `wash2/i2_*`、`dbg_rim_boat.png` | 原因：从船上看，上层叶大多是背面，而浅边只画在正面；另外 0.15 的朝向阈值只留下很短一段。加到背面（`RIM_UNDER`）、放宽到 -0.3 以后，上层叶顶上出现宽的柠檬黄带；全圈（-1.5）会变成描边，不要 |
| 2026-11-14 | 3. 色相抖动只往绿偏，最深色往参考图的深青收 | `wash2/i3_hue_*`、`i3_zoom.png` | 偏蓝的块回到青绿；整体平均往绿偏了约 7°，上层叶的翠绿带更黄绿一些 |
| 2026-11-14 | 4. 浮叶自己的色表和设置（`PAD_WASH`） | `wash2/i4_pad_*` | 浮叶上出现橄榄、黄绿、暖黄几块，接近参考图；暖色比例 0.4 时个别浮叶偏赭，定为 0.3 |
| 2026-11-14 | 5. 颜料的厚薄不匀（`WASH_TEXTURE` 0.045） | `wash2/i5_tex_*`、`i5_zoom*.png` | 放大才看得出从脐放射的很淡的深浅，缩小看不出；没有颗粒感，也不脏。默认 0.05 |

和参考图比还差的、副作用、搬进 Unity 怎么对应：见同一天交回主管的报告。

---

## 来源

1. 水粉的特性（不透明、快干、平、哑光、硬边；用色片塑形；有限调色板）：[Introduction to Gouache](https://athanart.deviantart.com/journal/Introduction-to-Gouache-606752873)、[Gouache landscape painting](https://finearttutorials.com/?p=10133)、[How to paint with gouache](https://www.gathered.how/arts-crafts/art/how-to-paint-with-gouache)、[Getting started with watercolor and gouache](https://site.creativelive.com/class/getting-started-with-watercolor-gouache-paints-mary-jane-begin/lessons/demo-gouache-and-watercolor-ball-and-cube)。这几篇是教程级的二手资料，不是权威出处。
2. Kyprianidis, Kang, Döllner，《Image and Video Abstraction by Anisotropic Kuwahara Filtering》，2009：[论文 PDF](https://umsl.edu/~kangh/Papers/kang_cgf09.pdf)、[Eurographics 数字图书馆](https://diglib.eg.org/items/4cdcfa3c-afe3-4fd8-acaf-dbccce2ff216)；GPU 实现的概述：[hgpu.org](https://hgpu.org/?p=3169)。
3. 《Anisotropic Kuwahara Filtering with Polynomial Weighting Functions》，2010：[Eurographics 数字图书馆](https://diglib.eg.org/items/9865e5fe-3d23-470e-8cf6-e571bebafb9b)。
4. 在 Unity URP 里重做一个 Blender 的厚涂着色器，以及笔触在运动物体上滑动的问题：[Recreating a painterly shader in Unity URP](https://d34kmbgkaszffl.cloudfront.net/blog/recreating-a-painterly-shader-in-unity-urp)。只读到了检索摘要，没有读全文。
5. 风格化植物的法线处理：[Stylized nature, vegetation, animation, shaders（80.lv）](https://origin.80.lv/articles/stylized-nature-vegetation-animation-shaders)、[Enhancing tree shading（Reddit r/Unity3D）](https://redlib.hbubli.cc/r/Unity3D/comments/13s8s9f/enhancing_tree_shading_for_assets_made_with)。
6. URP 植物着色器（漫反射、高光、透光）：[Translucent Foliage Shader Graph（Ned Makes Games）](https://nedmakesgames.github.io/blog/foliage-shader-graph)。
7. 《风之旅人》的沙：John Edwards 的 GDC 2013 演讲 [Sand Rendering in Journey](https://gdcvault.com/play/1017742/Sand-Rendering-in)；Alan Zucconi 的解读 [A Journey Into Journey's Sand Shader](https://www.alanzucconi.com/2019/10/08/journey-sand-shader-1/)。演讲本身没有看到，结论来自解读文章的检索摘要。
8. AI 生成模型的风格化处理：[Vertex Color Workflows for AI-Generated 3D Assets（Tripo）](https://www.tripo3d.ai/blog/explore/vertex-color-workflows-for-ai-generated-assets)、[AI 3D Model Generator: Stylized Shading and Hand-Painted Textures（Tripo）](https://www.tripo3d.ai/blog/explore/ai-3d-model-generator-stylized-shading-and-hand-painted-textures)、[PBR 贴图指南（Hitem3D）](https://www.hitem3d.ai/blog/en-Texturing-3D-Models-A-Complete-Guide-to-PBR-Texturing-for-Artists)、[3D game assets with Meshy](https://www.meshy.ai/blog/3d-game-assets-with-meshy)。都是厂商博客，当作起点，不当作结论。
9. Montesdeoca, Seah, Rall（2016），《Art-directed Watercolor Rendered Animation》，Expressive / NPAR：手抖（hand tremor）、颜料扰动、边缘加深、纸的扭曲，Maya 里实时：[Eurographics 数字图书馆](https://diglib.eg.org/handle/10.2312/exp20161063)；期刊版（加入了手抖）：[NTU 存档](https://dr.ntu.edu.sg/server/api/core/bitstreams/81a53675-526a-4be8-bb80-34bea86e872b/content)。只读到摘要和检索摘要，手抖的具体做法没有读到原文。
10. Montesdeoca, Seah, Bénard, Vergne, Thollot, Rall, Benvenuti（2017），《Edge- and substrate-based effects for watercolor stylization》，NPAR 2017：实时的 dry-brush 和 gaps & overlaps，物体空间连贯：[Eurographics 数字图书馆](https://diglib.eg.org/handle/10.2312/npar2017a02)、[HAL](https://hal.archives-ouvertes.fr/LJK/hal-01539599v1)。只读到摘要。
11. 淋浴门效应和纹理平流：Bousseau, Kaplan, Thollot, Sillion（2006），《Interactive watercolor rendering with temporal coherence and abstraction》，NPAR 2006：[HAL](https://hal-univ-tlse3.archives-ouvertes.fr/IMAG/inria-00510223)；Bousseau, Neyret, Thollot, Salesin（2007），视频水彩，颜料纹理沿光流正反两向平流（检索摘要）。
12. Softimage 的 Dry Brush 预设（边用干笔、内部化成色块）：[Autodesk 文档](https://download.autodesk.com/global/docs/softimage2014/en_us/files/fxpresets73.htm)。离线滤镜，只当思路。
13. Bénard, Bousseau, Thollot（2009），《Dynamic Solid Textures for Real-Time Coherent Stylization》，I3D 2009：[项目页](https://artis.inrialpes.fr/Publications/2009/BBT09)；后续的 dynamic noise primitive（EGSR 2010）：[项目页](https://artis.inrialpes.fr/Publications/2010/BLVLDT10/)。
14. Unity 6 URP 的 Full Screen Pass Renderer Feature：[Unity 手册](https://docs.unity3d.com/Manual/urp/renderer-features/renderer-feature-full-screen-pass.html)。
15. 游戏和工具里的笔触后处理：一个 Unity 全屏「梵高」着色器（噪声偏移邻域采样，让色块边不均匀）[作者页](https://siwel-cg.github.io/siwel.cg_websiteV1/projects/StyleShader.html)；Unreal 的商业画风包（笔触噪声遮罩，提醒和 TSR 的抖动）见检索结果里的 Fab 商品页。都只读到检索摘要。
16. 域扭曲：Iñigo Quilez，[Domain warping](https://iquilezles.org/articles/warp)（f(p) → f(p + 4·q)，q 用 fBm，两个通道偏移 (5.2, 1.3) 等常数）；[The Book of Shaders 第 13 章](https://thebookofshaders.com/13/)；[GameDev.net 的 domain-warped noise 示例](https://gamedev.net/shaderlab/23-domain-warped-noise/)。原文这次没打开成功（重定向后 404），结论来自检索摘要，公式和我记得的一致。
17. 湿碰干是硬边、湿碰湿是羽毛状的软边：Luft, Deussen，《Interactive Watercolor Animations》，[海报 PDF](https://graphics.uni-konstanz.de/publikationen/Luft2005InteractiveWatercolorAnimations/Luft2005InteractiveWatercolorAnimations_Poster.pdf)；颜色渗化（color bleeding）的物体空间和图像空间混合做法：Montesdeoca 等，[NTU 存档](https://dr.ntu.edu.sg/server/api/core/bitstreams/39c56447-f3b8-43cd-892e-e18313d78fdb/content)。都只读到检索摘要。
18. Blender 里用 Voronoi 做笔触色块：[Sketchfab：Blender illustration shader](https://sketchfab.com/blogs/community/art-spotlight-blender-illustration-shader)、[alias_sqbr 的 nodegroup 笔记](https://alias-sqbr.dreamwidth.org/890545.html)、[Maxime Heckel，On Crafting Painterly Shaders](https://blog.maximeheckel.com/posts/on-crafting-painterly-shaders)。只读到检索摘要。
