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

## 来源

1. 水粉的特性（不透明、快干、平、哑光、硬边；用色片塑形；有限调色板）：[Introduction to Gouache](https://athanart.deviantart.com/journal/Introduction-to-Gouache-606752873)、[Gouache landscape painting](https://finearttutorials.com/?p=10133)、[How to paint with gouache](https://www.gathered.how/arts-crafts/art/how-to-paint-with-gouache)、[Getting started with watercolor and gouache](https://site.creativelive.com/class/getting-started-with-watercolor-gouache-paints-mary-jane-begin/lessons/demo-gouache-and-watercolor-ball-and-cube)。这几篇是教程级的二手资料，不是权威出处。
2. Kyprianidis, Kang, Döllner，《Image and Video Abstraction by Anisotropic Kuwahara Filtering》，2009：[论文 PDF](https://umsl.edu/~kangh/Papers/kang_cgf09.pdf)、[Eurographics 数字图书馆](https://diglib.eg.org/items/4cdcfa3c-afe3-4fd8-acaf-dbccce2ff216)；GPU 实现的概述：[hgpu.org](https://hgpu.org/?p=3169)。
3. 《Anisotropic Kuwahara Filtering with Polynomial Weighting Functions》，2010：[Eurographics 数字图书馆](https://diglib.eg.org/items/9865e5fe-3d23-470e-8cf6-e571bebafb9b)。
4. 在 Unity URP 里重做一个 Blender 的厚涂着色器，以及笔触在运动物体上滑动的问题：[Recreating a painterly shader in Unity URP](https://d34kmbgkaszffl.cloudfront.net/blog/recreating-a-painterly-shader-in-unity-urp)。只读到了检索摘要，没有读全文。
5. 风格化植物的法线处理：[Stylized nature, vegetation, animation, shaders（80.lv）](https://origin.80.lv/articles/stylized-nature-vegetation-animation-shaders)、[Enhancing tree shading（Reddit r/Unity3D）](https://redlib.hbubli.cc/r/Unity3D/comments/13s8s9f/enhancing_tree_shading_for_assets_made_with)。
6. URP 植物着色器（漫反射、高光、透光）：[Translucent Foliage Shader Graph（Ned Makes Games）](https://nedmakesgames.github.io/blog/foliage-shader-graph)。
7. 《风之旅人》的沙：John Edwards 的 GDC 2013 演讲 [Sand Rendering in Journey](https://gdcvault.com/play/1017742/Sand-Rendering-in)；Alan Zucconi 的解读 [A Journey Into Journey's Sand Shader](https://www.alanzucconi.com/2019/10/08/journey-sand-shader-1/)。演讲本身没有看到，结论来自解读文章的检索摘要。
8. AI 生成模型的风格化处理：[Vertex Color Workflows for AI-Generated 3D Assets（Tripo）](https://www.tripo3d.ai/blog/explore/vertex-color-workflows-for-ai-generated-assets)、[AI 3D Model Generator: Stylized Shading and Hand-Painted Textures（Tripo）](https://www.tripo3d.ai/blog/explore/ai-3d-model-generator-stylized-shading-and-hand-painted-textures)、[PBR 贴图指南（Hitem3D）](https://www.hitem3d.ai/blog/en-Texturing-3D-Models-A-Complete-Guide-to-PBR-Texturing-for-Artists)、[3D game assets with Meshy](https://www.meshy.ai/blog/3d-game-assets-with-meshy)。都是厂商博客，当作起点，不当作结论。
