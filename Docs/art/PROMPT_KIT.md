# PROMPT_KIT · 出图用的固定写法

所有用 Nano Banana（`Tools/gemini_image.py`）出的图都从这份文档取词，这样荷叶、机器人、船、场景概念图是同一种画风。
规则：**风格块原样照抄，不要每次重写。** 想改风格块，改这份文档，并在第 7 节记一行原因。

提示词用英文写（图像模型对英文更稳）。提示词里不放姓名、邮箱、本机路径（`CLAUDE.md` §2）。

这份文档第一版写于 2026-11-14，**还没有用它出过一张图**。第一轮出图以后，按 Roma 的打分回来改。

---

## 1. 风格块（每条提示词都带）

**2026-11-19 改（Roma：「prompt 里面的，你改吧」）。** 上一版写的是「扁平、像剪纸、几乎不塑体积、不要光线、不要雾」，Roma 在荒原上连着否了：「过于卡通」「没有任何影子，没有任何渲染，非常扁平」「一点都不像」。现在的风格块要的是**真的光**：受光和背光、看得见的影子、透光、空气。

```
STYLE: painterly digital illustration, opaque gouache, like a background painting from a
hand-painted animated film. Simple, rounded, stylised shapes with clean edges and soft gradients
inside them, a few broad brush strokes visible. THE LIGHT IS REAL AND IT IS THE SUBJECT: one clear
light direction; every form has a lit side and a shadow side; cast shadows are visible and have
shapes; thin things (petals, leaves, grass) are translucent and glow, bright and saturated, when
the light is behind them, and go one step deeper wherever two layers overlap or a shadow falls on
them. Bright things are set against dark things: deep, pure, cool darks (ink green, deep crimson,
blue-violet), never grey or black, frame the luminous middle of the picture. Air and depth: far
things grow paler and melt into the colour of the light. Few hues, clear and saturated. Matte
surfaces, no specular highlights, no outlines, no photorealism, no 3D-render look, no flat
cut-paper or cartoon look. Sacred, meditative, quiet mood. Emotion carried by a few shapes and
colours, not by piled-up detail.
```

- **画风样本**：每条提示词带这个场景自己的目标图当参考；这个场景还没有目标图时，带 `Docs/art/reference/target_desert_material_style.png`（逆光的花，管光和质感）。只取画法和光，不取构图和内容，写法见下面那段 `STYLE SAMPLE`（把里面描述河的那几个词换成当前样本的特点）。
- **河是例外**：河的锚点图 `target_river_final.png` 是 Roma 点名喜欢的扁平画法，河自己的出图继续带它，用本节末尾「上一版风格块」里 11-14 那一版。别的场景不要再把河的锚点图当画风样本。
- 第 2 节禁用块里没有禁「光线」和「雾」，不用改；但提示词正文里不要再写 `no light rays`、`no haze`、`flat`、`cut paper`。

**2026-11-14 到 11-18 用过的扁平风格块（只留给河）：**

```
STYLE: painterly digital illustration in the manner of a picture book, opaque gouache and
body-colour watercolour, flat and graphic. Every object is one large flat shape of matte colour
with only two or three values inside it, with crisp edges that show a little dry brush, almost
like cut paper. Fine detail is drawn as thin pale lines on the flat shape (the veins of a leaf),
never modelled. Hardly any shading of form, no soft airbrushed gradients, no glow, no light rays,
no haze effects: depth comes from overlap and from clear colour steps between layers. Matte
surfaces, no specular highlights, no photorealism, no 3D-render look. Large simple shapes,
softened corners. Bright, saturated but harmonious colour, with at most two small accent colours.
Deep, pure darks, never grey. Sacred, meditative, quiet mood. Emotion carried by a few shapes and
colours, not by piled-up detail.
```

**画风样本的写法（河用的原文，别的场景照着改词）：** 把样本图当参考图传进去，并在提示词最前面写：

```
STYLE SAMPLE: the reference image named as the style sample shows the manner to paint in: its
flat shapes, its crisp dry-brush edges, its two or three values per shape, its thin pale lines.
Take only its brushwork and its way of using colour. Do NOT copy its composition, its subject,
its leaves, its flower or its palette unless the text below asks for them.
```

不这么写，模型会连构图一起抄（河的第 3 轮，6 张里 5 张照抄，见 `../../01_source/generated/scenes/river/round_3/scores.md`）。别的场景有了自己的锚点图以后，那个场景改用自己的锚点图当样本。

上一版风格块（到 2026-11-14 为止，河的三轮概念图和荷花设定图用的）：

```
STYLE: painterly digital illustration in the manner of a picture book, opaque gouache and
body-colour watercolour. Flat, confident brush shapes with visible dry-brush edges. Three to five
clear value steps, no smooth airbrushed gradients. Matte surfaces, no specular highlights, no
photorealism, no 3D-render look. Stylised low-poly sense of form: large simple planes, softened
corners. Saturated but harmonious colour held inside one colour family, with at most two small
accent colours. Deep, pure shadows tinted by the sky, never grey. Sacred, meditative, quiet mood.
Emotion carried by a few shapes and colours, not by piled-up detail.
```

## 2. 禁用块（每条提示词都带）

```
AVOID: photorealism, PBR materials, metallic reflections, glossy plastic, lens flare, film grain,
chromatic aberration, dust specks, floating particles, sparkles, noise texture, hard black
outlines, cel-shaded anime look, text, logos, watermarks, UI, borders, frames, human figures
other than the child robot described.
```

「dust specks, floating particles, sparkles」是因为 Roma 否掉了颗粒感（`TASTE.md` 第 3 节）。萤火虫的光是例外，要画的时候在正文里明确写出来。

---

## 3. 每个场景的调色板

来自 `STYLE.md` 第 4 节和 Roma 的目标图。写提示词时把对应的一行放在风格块后面。**橘色是保留色**，只给橘色萤火虫、小禾的回忆、小狗醒来后的眼睛。

| 场景 | 时间 | 放进提示词的调色板 |
| --- | --- | --- |
| 一 · 荒原（进场） | 日出前 | `PALETTE: pre-dawn blue hour, one family of dusty blues from deep indigo ground to pale periwinkle sky, no direct sunlight, far hills as flat blue silhouettes.` |
| 一 · 荒原（坡顶） | 黎明 | `PALETTE: a single pale gold hue from sand to sky, very high key, a white tower as a faint ghost in the haze.` |
| 二 · 图书馆 | 上午 | `PALETTE: warm white stone and vine green, pale blue sky through the dome, pale cyan shadows, shafts of light.` |
| 三 · 河（荷叶下） | 中午 | `PALETTE: one family of greens from deep blue-green in the shade to glowing yellow-green where leaves are backlit, turquoise clear water, cream and coral lotus flowers as the only warm accents.` |
| 三 · 河（开阔段） | 中午 | `PALETTE: golden river surface, high bright sky blue, the white tower growing ahead.` |
| 四 · 音乐厅 | 黄昏 | `PALETTE: pure white shallow-water plaza and columns, blue sky draining to pale violet-grey dusk, pale blue-violet shadows.` |
| 五 · 塔 | 夜 | `PALETTE: deep blue-teal fog and night sky, silhouettes only, near-black shadows, the only light from fireflies.` |
| 尾声 | 黎明 | `PALETTE: the first wasteland again, now green, dawn light, pale violet-grey shadows.` |

---

## 4. 两种模板

### 4.1 场景概念图（给 Roma 打分用）

```
<一句话：这是哪个场景的哪个时刻，镜头在哪>

SHOT: third-person camera low and level behind a small child robot (1.1 m tall, red-brown curly
hair, ochre coat, satchel), <机位、焦段、Lulu 在画面里占多大>. Foreground <什么> soft and out of
focus, framing the view. Midground <什么>. Background <什么> dissolving into the air colour.
One brightest area only: <在哪>.

<风格块>
<这个场景的调色板>
<禁用块>

FORMAT: 16:9 wide frame.
```

写正文的要点（来自 `TASTE.md`）：
- 明暗结构写清楚：暗的框住亮的，只有一处最亮。
- 三层纵深各写一句，远处融进空气色。
- 岸、边界写「soft, irregular, interpenetrating」，不要写会产生硬线的词。
- 排布写「irregular, varied spacing」，不要等距。
- 一轮里的每张图要**在某一个维度上真的不同**（机位、时间、层次的多少、主色的深浅、Lulu 的大小），不要八张几乎一样的图。每张图的文件名和 `scores.md` 里写明它在试什么。

### 4.2 单个资产的设定图（给图生 3D 用）

```
A single <物体>, <造型描述：比例、主要的面、特征>.

Three-quarter view from slightly above, the whole object in frame with margin on every side,
centred. Plain flat mid-grey background, no ground, no shadow on the background, no environment,
no effects, no glow, no atmosphere. Even, neutral lighting so the colours read as flat local colour.

<风格块>
<这个资产所属场景的调色板>
<禁用块>

FORMAT: 1:1 square.
```

要点（`CLAUDE.md` §0.2）：**单个物体、纯色背景、无特效。** 光要平，因为烘焙进贴图的光影会和游戏里的光打架（`PAINTERLY_RECIPE.md` 2.7）。薄的东西（荷叶、花瓣）在描述里写出厚度和朝向，图生 3D 才不会把它做成一坨。

---

## 5. 锚点图

风格块只是文字，**真正让一批图画风一致的是锚点图**：每条提示词都把它当参考图传进去（`gemini_image.py` 的 `--ref`，或批量文件里每个 shot 的 `refs`）。

- 每个场景的锚点图 = Roma 打分通过的那张概念图，存成 `Docs/art/reference/target_<场景>_final.png`。
- 这个场景所有资产的设定图都带上它，并在正文里写：`Match the painting style and palette of the reference image, but show only the single object described.`
- **还没有任何场景有锚点图。** 第一个场景的第一轮出图只能靠风格块，这一轮的目的之一就是选出锚点。

---

## 6. 怎么跑、放哪、怎么打分

**放哪**（都在仓库外，不进 Git；Roma 通过的那张才复制进 `Docs/art/reference/`）：

```
../../01_source/generated/
  scenes/<场景>/round_<N>/      <编号>_<在试什么>.png 和同名 .txt（提示词）
                               sheet.jpg（联系表）  scores.md（打分）
  assets/<资产 ID>/             设定图、提示词、GLB、任务记录
```

**怎么跑**：

- 先 `python Tools/gemini_image.py --list` 看能用的模型。
- 一轮写成一个批量文件 `Tools/concepts/<场景>_round<N>.json`（格式见 `Tools/gemini_image.py` 开头）：`style` 填风格块加调色板加禁用块，`shots` 里每张图一条，`refs` 填参考图和锚点图。
- `python Tools/gemini_image.py --batch Tools/concepts/<场景>_round<N>.json`
- 用 `python Tools/contact_sheet.py` 把这一轮拼成一张带编号的联系表。
- 出图前按 `CLAUDE.md` §0.4 报这一轮的张数和预计花费。
- **分辨率：打分用的图一律 1K**（Roma 2026-11-14）。批量文件里不写 `size`，或者写 `"size": "1K"`；`gemini_image.py` 不指定时默认就是 1K。**只有 Roma 选定的那一张才出 2K**：把选定的 1K 图当参考图传进去（`--ref`），提示词用原来那条，加一句 `Reproduce the reference image faithfully at higher resolution; keep the composition, shapes and colours unchanged.`，`--size 2K`。出来以后和 1K 那张并排看，构图或颜色变了就重出，不要把变了样的图当成 Roma 选的那张。单个资产的设定图也是 1K，图生 3D 用 1K 就够。

**怎么打分**（`CLAUDE.md` §8 第 2 步）：

1. 你先按 `TASTE.md` 第 5 节的自评表给每张图打分，写进 `scores.md` 的「自评」一列。**在 Roma 打分之前写完，写完不改。**
2. 把联系表给 Roma，请他给每张打 1 到 5 分，愿意的话每张说一句。
3. 把他的分和话记进 `scores.md`。和你的分差 2 分以上的，记进 `TASTE.md` 第 6 节。
4. 下一轮从他打分最高的一两张出发，按他的话改，其余方向放弃。
5. 直到他说「可以了」。把那张图按上面的办法出一张 2K，2K 那张就是这个场景的目标图和锚点图。

`scores.md` 的格式：

```
| 编号 | 在试什么 | 自评 /24 | 自评最弱项 | Roma /5 | Roma 的话 |
```

---

## 7. 改动记录

| 日期 | 改了什么 | 为什么 |
| --- | --- | --- |
| 2026-11-19 | 第 1 节的风格块从「扁平、像剪纸、不要光线和雾」改成「真的光：受光背光、看得见的影子、透光、暗衬亮、空气」；画风样本改成各场景自己的目标图，没有时用 `target_desert_material_style.png`；河保留扁平那一版当例外。第 3 节「一 · 荒原」两行调色板已经过时（第一章改成高山草甸、花海、雪山），用的时候按 `TASTE.md` 11-18 的记录写，表还没改 | Roma 11-18、11-19 在荒原上三次否掉扁平的结果，并说「prompt 里面的，你改吧……按照你的理解去改」。**会话 A 正在按旧风格块给图书馆、音乐厅、塔出图，下一轮起要换** |
| 2026-11-14 | 第一版 | 按 Roma 的美学总纲、`STYLE.md` 第 4 节、`TASTE.md` 写成，未经出图验证 |
| 2026-11-14 | **已改**（同一天晚些时候）：第 1 节的风格块换成扁平画法，加了「画风样本」一段；旧风格块留在第 1 节末尾。原因：Roma 看了换上生成荷花的 Blender 河，说「看起来不错，继续」，我把它当作下面这条待办的条件满足了。去掉的词：`Three to five clear value steps`（改成两三个）、`Stylised low-poly sense of form: large simple planes`（改成 large simple shapes，不提体积）、`held inside one colour family`（他接受黄绿到蓝的跨度，`TASTE.md` 第 6 节）、`shadows tinted by the sky`。想改回来：把旧风格块挪回去 | 见下一行 |
| 2026-11-14 | 待办的原文（已完成，留作记录）：把第 1 节的风格块改成扁平画法，用到所有场景以后的出图上（场景概念图和资产设定图） | Roma：「这个扁平效果要是 blender 模型也好的话，也 apply 到别的图上（后续的生成），先做个记录」。**条件**：Blender 里的河做出扁平效果，Roma 看过说好。条件满足之前风格块不动。到时候要做的：① 风格块里加扁平的写法（现成的一版在 `Tools/concepts/river_round3.json` 的 `THE MANNER` 一段：每个形一大块哑光平色、里面两三个明度、边缘清楚带一点干笔触、叶脉是细的浅色线、不塑体积、不要渐变、光柱和雾都不要），去掉和它冲突的词；② 每个场景出图时把 `Docs/art/reference/target_river_final.png` 当画风样本传进去，并明说只取笔触和颜色、不取构图（不这么写模型会连构图一起抄，见 `01_source/generated/scenes/river/round_3/scores.md`）；③ 在这张表里记一行「已改」 |
