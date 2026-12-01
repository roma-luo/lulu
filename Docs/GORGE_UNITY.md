# 峡谷（gorge）Unity 导出包 · 格式说明

（本文件在 `04_script/blender_gorge/unity_export/FORMAT.md`，仓库里有一份相同的 `lulu/Docs/GORGE_UNITY.md`。两份内容一样，改一份就同步另一份。）

导出时间 2026-11-25。生成脚本：`lulu/Tools/blender/gorge/export_gorge_unity.py`，由 `scene_gorge.py --export <目录>` 调用；读回和检查图：`lulu/Tools/blender/gorge/check_gorge_export.py`。场景的画面（`scene_gorge.py`、`scenery_kit.py`、`lotus_kit.py` 的 LOOK 值）一个都没改，导出只读场景、做自己的拷贝。

```
# 导出（约 25 s 搭场景 + 70 s 导出，峰值内存 4.2 GB；不渲染、不建体积云、不存 .blend）
bash Tools/cli/blender.sh --python "D:/harvard/ADV 9672/w12-lulu/04_script/lulu/Tools/blender/gorge/scene_gorge.py" -- \
    --out "D:/harvard/ADV 9672/w12-lulu/04_script/lulu/Logs/previews/gorge" \
    --export "D:/harvard/ADV 9672/w12-lulu/04_script/blender_gorge/unity_export"
#   可选 --export-opts ao=32,aodist=18,aoblur=1,chunk=120,massif_tris=10000,collider_tris=20000
#   试跑（低密度，几秒）：加 --set WALL_STEP=4 --set FLOOR_CELL=6 --set M_FACE=60 --export-opts ao=2,trial=1，输出到 Logs\
# 读回 + 检查图（空 Blender，约 15 s）
bash Tools/cli/blender.sh --python "D:/harvard/ADV 9672/w12-lulu/04_script/lulu/Tools/blender/gorge/check_gorge_export.py" -- \
    --src "D:/harvard/ADV 9672/w12-lulu/04_script/blender_gorge/unity_export" \
    --out "D:/harvard/ADV 9672/w12-lulu/04_script/lulu/Logs/previews/gorge_export" [--no-render]
```

---

## 0. 坐标、单位、颜色（所有文件都一样）

- **Unity 坐标：x 向右，y 向上，z 沿路线起点的方向往前。1 单位 = 1 米。Unity (x, y, z) = Blender (x, z, y)。**
- 「左」「右」不变：Blender 里路线左侧的墙（`wall_left`，u > 0）在 Unity 里也在左侧（沿 +z 看，−x 一侧）。这个换算是一次镜像（y、z 互换），但 Unity 本身是左手系，两者抵消，画面不左右翻。
- FBX 的做法和第一章一样（`Tools/blender/desert/export_unity.py`，已核对）：网格先绕 Blender Z 转 180°，再用 `axis_forward='-Z'`、`axis_up='Y'`、`bake_space_transform=True`、`apply_scale_options='FBX_SCALE_ALL'` 导出。Unity 导入时把 FBX 的 x 取负，和预转的 180° 抵消，就是上面那条。导入后每个物体的 Transform 应为位置 0、旋转 0、缩放 1，网格顶点就是世界坐标。
  - 读回核对（不经过 Blender 的导入器，直接解析 FBX 字节）：文件版本 7400，`UnitScaleFactor` = 100（1 单位 = 100 cm = 1 m），`Model` 节点没有平移、旋转、缩放；按「Unity = (−x_fbx, y_fbx, z_fbx)」算出的每个物体的包围盒，和导出时按「Unity = (x, z, y)_Blender」算的一致到 5 cm 以内（全部 102 个物体）。
- **峡谷保留自己的原点**：s 0（溪流出口）在 x 0、z 0，荷叶静水的水面在 y 0，路线从这里沿约 +z 出发。没有把世界偏移烘进顶点。放进游戏时整个包做**一次刚体变换**（不缩放）：`anchor.s0_pos` 对到 `RiverCourse.Center(970)`，`anchor.s0_tangent` 对到河在那里的切向（`Docs/TECH_PLAN.md` §3「Changed 2026-11-25」）。水面高度不同（河是 y 4.95）也在这次变换里抬。
- JSON 里所有位置和方向都已经是 Unity 坐标；角度用度（个别注明弧度的除外）。
- 颜色：JSON 里每个颜色要么给 `{srgb, linear}` 两份，要么键名带 `_srgb` / `_linear`，要么在旁边的 `colour_spaces` 里写明。**脚本里写的颜色大多是「屏幕上的颜色」（sRGB），Blender 用 `lin()` / `S()` 转成线性**；灯光颜色（太阳、月光、补光）是线性原值；`SLAB_COLOURS`、`BRUSH_WARM/COOL`、`RECESS_TINT`、`JOINT_TINT`、`PEAK_TINT` 是乘在线性颜色上的倍数。URP 用 Linear 色彩空间，着色器里用线性那份。
- 公式里 `sstep(a, b, x)`：`t = clamp((x − a)/(b − a), 0, 1); t·t·(3 − 2t)`（a > b 时自然反向）。

## 1. 文件清单

| 文件 | 大小 | 物体 | 三角形 | 是什么 |
| --- | --- | --- | --- | --- |
| `gorge_rock.fbx` | 74.3 MB | 36 | 1,329,372 | 岩石：两面墙（`wall_left_00..13`、`wall_right_00..13`，每块沿墙 120 米）、落石 `boulders`（11 块合成一个物体）、峡谷自己的后壁 `backwall_0..3`、墙顶后面的高原 `upland_00..02` |
| `gorge_ground.fbx` | 18.6 MB | 42 | 421,040 | 地面（沙、河床、沙丘、干河床的堤）：`floor_<行><w/c/e>`，沿 z 每 150 米一行，每行分西 / 中 / 东三块（中块是路线 ±150 米） |
| `gorge_far.fbx` | 3.8 MB | 19 | 110,377 | 远景：远峰 `massif_0..7`、夜里的三道沙脊 `night_ridge_100..102`（每块减到 ≤ 1 万三角形），高原上的峰列 `peaks_0..7` |
| `gorge_water.fbx` | 0.5 MB | 2 | 13,198 | `open_water`：开阔水面（s ≥ 100 的那部分水面网格），`thread`：干河床上那条细水的水带 |
| `gorge_lotus.fbx` | 11.9 MB | 2 | 441,011 | 荷叶区：`lotus_stems`（所有弯过的茎，合成一个网格）、`lotus_pads`（所有浮叶，合成一个网格；它们另外也作为实例列在 JSON 里） |
| `floor_collider.fbx` | 0.5 MB | 1 | 19,399 | `floor_collider`：可走的走廊，给 MeshCollider（§4.6） |
| `gorge_scene.json` | 1.4 MB | — | — | 路线、五站、搁浅点、航道、机位、全部随 t 变化的键表、着色参数、资产摆放表、云和雾片、整份 LOOK（§5） |
| `_readback.json` | 0.2 MB | — | — | 自检：逐字节读回 FBX 的结果（§7）。Unity 用不到 |
| `FORMAT.md` | — | — | — | 本文件 |

每个物体的三角形数、顶点数、Unity 包围盒、每个 UV 层和颜色的数值范围，在 `gorge_scene.json` 的 `objects` 里（按物体名）。

**没有导出的**：体积云 `SC_VCLOUD_*`（之后单独渲成天空板）、Kuwahara 绘画滤镜（Unity 有自己的 `Lulu/Painterly`）、谷内的体积雾带只导出了摆放和密度公式（`mist_volumes`，没有网格）、荷叶区那一段的水面网格（只给范围和高度，`lotus_water`）、夜里的卡片云 `SC_NIGHT_CLOUDS`（批准的渲染里它们被体积云代替了，不建）、萤火虫只给位置。没有烘任何光：顶点色 A 的遮蔽只是几何上的凹（§2.1），不含太阳。

## 2. Unity 导入设置（每个 FBX 都这样设）

| 选项 | 设成 | 为什么 |
| --- | --- | --- |
| Scale Factor | 1 | |
| Convert Units | 开（默认） | 文件的 UnitScaleFactor 是 100（米） |
| Bake Axis Conversion | 关（默认） | |
| **Mesh Compression** | **Off** | 压缩会把 UV 量化成半精度：UV 里存的是几百到上万的米数（w 到 1万多），半精度在 4096 附近一格就是 4 米 |
| Read/Write | 只给 `floor_collider` 开 | |
| Optimize Mesh | 默认 | 只改顶点顺序 |
| Keep Quads | 关 | 文件里本来就全是三角形 |
| Weld Vertices | 默认（开） | 硬边处法线不同，不会被焊在一起 |
| Index Format | Auto | `lotus_stems`、`lotus_pads` 超过 65535 个顶点，要 32 位索引 |
| **Normals** | **Import** | 硬边（岩板之间 13° 以上的折线）就在文件的法线里。用 Calculate 会按 Unity 自己的角度重算，折线会变 |
| Tangents | None（不用法线贴图时）/ Calculate Mikktspace | |
| Blend Shapes、Animation、Rig | 关 / None | |
| **Generate Lightmap UVs** | **关** | 会覆盖 UV1，而 UV1 里存的是数据 |
| Material Creation Mode | None | FBX 里的材质只是占位名（`gorge_rock`、`gorge_sand`、`gorge_massif`、`gorge_peaks`、`gorge_water`、`lotus_stem`、`lotus_pad`、`collider`），按名字换成项目自己的着色器 |

Unity 读 FBX 的 UV 层是按文件里的顺序：第 1 层 → `uv`（TEXCOORD0，下文的 UV0），第 2 层 → `uv2`（TEXCOORD1，UV1），以此类推。层名（`uv1_w_hf` 这类）Unity 不用，只是帮人认。顶点色在文件里按**线性原值**写（`colors_type='LINEAR'`），着色器里读到的就是下面表里的数，不做 gamma。Unity 把顶点色存成 8 位，所以每格 1/255。

## 3. 每类网格的顶点数据

所有网格：只有三角形；法线是逐角的（`ByPolygonVertex`），写的是 Blender 算好的那份（岩壁有硬边，地面、水面是平滑的），作为自定义法线带出去，跨块的接缝两边法线一致（每块是从同一张完整网格上切下来的，法线在切之前算）。

### 3.1 岩石：`wall_*`、`boulders`、`backwall_*`、`upland_*`、`peaks_*`

这是 `PAINTERLY_RECIPE.md` 10.1 那张表规定的布局，五类物体用同一套，着色器（`Lulu/GorgeRock`）一套代码读：

| 通道 | 内容 | 单位、范围（本次导出实测，墙） |
| --- | --- | --- |
| 颜色 RGB | 岩板色 `slabc` **除以 2**（着色器里 ×2 还原）：每块平面的色族和明度的倍数，乘在岩石固有色上；交界落在真的折线上（`SLAB_BAND` 2.5 米内和邻板 50/50 混） | 原值 0.61–1.36（存的是 0.305–0.681）；`backwall`、`peaks`、`upland` 没有岩板，存 0.5（= 1.0，中性） |
| 颜色 A | 几何遮蔽（§3.1.1）：1 = 敞开，0 = 被围住 | 0–1 |
| UV0 | (w, y)：w = 沿墙的米数，y = 世界高度（米）。给笔触和裂线用的墙面坐标（Blender 里是 (w, 世界 z)） | 左墙 w 2500–4084，右墙 0–1568，y −15–139 |
| UV1 | (w, hf)：hf = 离这个 s 处路线地面基准（`BASE(s)`）的高度，米 | hf −12–139 |
| UV2 | (s, edge)：s = 这一点所在剖面的路线里程（米，过了 600 是绕山肩、沿崖壁继续量的）；edge = 离两块大平面交界多近（0 = 在面中间，0.5 = 正在折线上，`FACET_EDGE_ZONE` 6 米内） | s −330–1211，edge 0–0.5 |
| UV3 | (recess, dip)：recess = 这一点比平均面往岩里退了多少米（正 = 凹进，负 = 凸出：扶壁、挑檐、碎石坡）；dip = 这块板的笔触方向，**弧度** | recess −15.2–23.7，dip −0.611–0.611（= ±`BRUSH_DIP` 35°） |

- **左墙的 w 多加了 2500**（Blender 里就是这样，`build_wall`），所以两面墙的裂线、笔触噪声不重复。
- `boulders`：每块石头一个 w（随机常数）、一个 dip、一个 s，edge、recess 为 0，平面着色（硬边）。
- `backwall_i`（`PEAK_BACK_RANKS`）和 `peaks_i`（`PEAK_RANKS`）：w = s + 7000 + 1000·i（后壁）/ s + 20000 + 1000·i（峰列），s 是它在路线上的投影；edge、recess、dip 为 0；遮蔽为 1。Blender 里它们用 `peak_material`：固有色是 `ROCK_COL(s)` × `PEAK_TINT`，加空气，没有岩板、笔触、裂线。
- `upland_*`（高原，Blender 里是地面网格里用岩石材质的那些面）：w = 0、edge、recess、dip = 0，岩板存 0.5。**Blender 里这些面没有 `slabc` 属性**（地面网格上没有建），按 Cycles 的规则读到的是 0（黑），这里给的是中性 1.0；从任何机位都看不到高原的顶面，所以 Blender 里没人发现，Unity 里如果看得到，按中性处理（我推断，没有渲染验证 Blender 那边读到的是不是 0）。
- 法线：墙的硬边按 `WALL_SHARP_ANGLE` 13°。读回统计：墙的顶点里 11–23%（平均 17%）的各角法线互相差 10° 以上（= 这一点在硬折线上）；地面是 0%。墙的各块平均面法线指向谷内（左墙 +x，右墙 −x）。墙里约 18% 的三角形朝下，是挑檐的下沿、埋在沙下的部分和山肩背后，正常。

#### 3.1.1 遮蔽（颜色 A）怎么算的

- 只算几何：从每个顶点沿法线的半球射 32 条余弦分布的光线，18 米内碰到墙、地面（峡谷附近那部分）或落石就算挡住；A = 没挡住的比例。然后在网格的行列上做一次 3×3 平均（去光线的颗粒）。**不含太阳，不含天光的颜色**。
- 18 米只收得到裂隙（深 5–11 米）、挑檐下、墙脚和沙交界这种尺度的凹，收不到对面墙（60–120 米外）的遮挡；所以整体偏亮（`check_overview_a.png` 上大部分接近白），只有凹处明显变暗。着色器里用 `_AO` 控制它乘在天光上的份额（10.1）。
- 墙埋在沙下的部分（hf < −12 的不算，A = 1；−12 以上、仍在沙里的那些顶点射线全挡，A ≈ 0），反正看不见。
- 地面：只算路线附近（s −340–750、离路线不超过半宽 + 60 米）的顶点，其余 A = 1。

### 3.2 地面：`floor_*`

Blender 的地面是一张世界网格：路线两侧 115 米内 1.5 米一格，往外每米格子大 0.06 米，最大 24 米，一直到 ±950 米；导出就是这张网格（沙丘的脊线和 Blender 渲染时一样细，没有另加密）。高原那部分（`upland`）拆到了岩石里。

| 通道 | 内容 | 范围 |
| --- | --- | --- |
| 颜色 R | `wet`：水边湿沙（水面上 `WET_BAND` 0.25 米内）和细水的河槽 | 0–1 |
| 颜色 G | `mossy`：水面以上、s < 110 的地面上可以长苔的份额（Blender 再乘一张噪声） | 0–1 |
| 颜色 B | `ripk`：夜沙漠风纹的强度，沿 s（`RIPPLE_S_KEYS`） | 0–1 |
| 颜色 A | 几何遮蔽（同 3.1.1） | 0–1 |
| UV0 | (x, z)：世界平面坐标（米） | |
| UV1 | (s, u)：路线里程、离走线的横向距离（米，**+ = 左**） | 离路线远的地方 s 会超出 −330–1150（投影到路线两端之外），u 到 ±990 |
| UV2 | (hf, depth)：hf = 离 `BASE(s)` 的高度；depth = 水深（米，> 0 在水下：s < 300 的静水面下，或细水水带下；水面以上是 0） | hf −3–139，depth 0–3.41 |
| UV3 | (chan, glit)：chan = 细水河槽挖下去多深（米，只在细水那段有）；glit = 夜沙漠闪光和光泽的强度，沿 s（`GLITTER_S_KEYS`） | chan 0–0.63，glit 0–1 |

沙的固有色沿 s 变：用 JSON `profiles.sand_colour_linear`（就是 Blender 里的 `SAND_COL(s)`，已经是线性、已经按 `PROFILE_BLUR` 14 米模糊过）。

### 3.3 远景：`massif_*`、`night_ridge_*`

- 原来每块是 260×260 的格子（13–13.4 万三角形），用 Blender 的 Decimate（Collapse）减到 ≤ 1 万（实际 9,800 / 9,799），然后按 25° 标硬边：这些山是「平面在脊线和沟上相交」，减面后如果还整片平滑着色，大三角形会把折线抹圆。
- 只有 UV0 = (x, z) 世界平面坐标；没有顶点色。着色器（`Lulu/GorgeMassif`）要的东西都在 JSON：`far.massifs[i]` 的 `spec`（位置、高、半径、种类、种子、脊的方位、哪些机位看得到）、`top`（最高点）、`fade_into_horizon`（夜沙脊融进地平线色的份额）、`shots_only`；颜色和空气参数在 `materials.far_and_clouds`（`SC_FAR_COLOUR`、`SC_FAR_FORM*`、`SC_FAR_HAZE*`、`SC_BRUSH_FAR` 等）。
- **`massif_2` 是浅水沙洲那一站看到的主峰，是一个大三角（已知不足，10.5）**。这次没改形，单独成一个物体，JSON 里标了 `replace_me`，之后换掉它不影响别的。

### 3.4 水：`open_water`、`thread`

- `open_water`：Blender 水面网格（2 米一格，y 0）里 s ≥ 100、且至少一个角的水深 > −0.3 米的面（地面高出水面很多的地方没有导）。UV0 = (x, z)；UV1 = (s, depth)，depth = 水面减地面（米，负 = 地面在水面以上，被地面挡住）；UV2 = (u, 0)。Blender 里 s 150–175 从峡谷的老水过渡到「映天的浅水」（`SC_WATER_S`），参数在 `materials.water`。
- `thread`：干河床上那条细水，沿它的中心线一条 24 米宽的水带，水面比旁边的地面低 `CH_BELOW`。UV 同上（depth = 水带面减地面，边上是负的，被地面盖住）。**Blender 场景里这条水带的面是朝下的**（Cycles 两面都渲，看不出来），导出时翻成了朝上（读回：`open_water`、`thread`、地面、碰撞体都没有朝下的三角形）。
- 荷叶区（s < 110）的水没有网格，见 §5.11。

### 3.5 荷叶区：`lotus_stems`、`lotus_pads`

- 茎是把茎资产沿一条抛物线弯过去的拷贝（`lotus_kit.stem_into`），每根都不一样，不能做实例，所以合成一个网格给出：UV0 = 茎资产原来的 UV（逐角，保留接缝）。
- 浮叶也合成了一个网格（UV0 原样，颜色 R = 每片叶的随机数 `pad_rand`，Blender 的叶色噪声用它）；同时每片浮叶的变换也从网格里反求出来了，列在 JSON `lotus.pads`（最大误差 0.00001 米），Unity 想用实例就用 JSON 那份，两份二选一。
- 立叶、花、苞、香蒲、鱼、萤火虫：都在 JSON（§5.8），没有网格。

### 3.6 `floor_collider`

- 地面高度函数（`floor_eval`，渲染网格就是用它生成的）在一张沿路线的格子上取：s 140–700 每 1.5 米一行，每行 121 个点，横向从右侧岩脚外 10 米到左侧岩脚外 10 米（最多 ±160 米），再用 Decimate 减到 19,399 个三角形。全部朝上，没有 UV、没有颜色。
- 高度误差（在可走带内随机 6000 个点，竖直方向和 `floor_eval` 比）：

| 范围 | 平均 | 95% | 最大 |
| --- | --- | --- | --- |
| 离走线 6 米内 | 0.009 m | 0.027 m | 0.20 m |
| 缓的地面（横向坡度 < 40°） | 0.016 m | 0.053 m | 1.0 m |
| 墙脚的陡沙坡 | 0.07 m | 0.22 m | 3.65 m |

  最大误差在墙脚的沙坡（坡陡到 40° 以上，本来就不可走）和沙丘的滑落面上。走线附近很准。要更准就加 `collider_tris`（规定上限 2 万，所以没加）。
- 碰撞体只管「脚下」。岩壁本身没有碰撞体：可走的边界见 JSON `route.samples[*].rock_*` / `steep_*`（§5.3），Unity 侧可以沿这条边界放隐形墙，或者给减过面的墙另做碰撞体（没做）。

## 4. 实例的转角和缩放怎么换算（给 Unity 的 Prefab）

JSON 里每个实例给的 `pos`（Unity 坐标）、`rot`（Unity 四元数 [x, y, z, w]）、`scale`（均匀缩放）、`yaw`（绕 y 的角度，度，只是方便看）是**直接给 Unity 里那个 Prefab 用的**：`Instantiate(prefab, pos, rot)` 再 `localScale = scale × (1,1,1)`。Prefab 的根是单位变换、FBX 模型在根下也是单位变换（核对过 `plant_gorge_shrub_low.prefab`）。

换算（导出脚本 `mat_to_unity`）：设 M 是 Blender 里把「资产网格（在 Blender 导入这个资产的 Unity FBX 时得到的坐标里）」放到世界的 4×4 矩阵，

```
T_unity = P · M · Qᵀ
P = [[1,0,0],[0,0,1],[0,1,0]]      Blender 世界 → Unity 世界
Q = [[-1,0,0],[0,0,1],[0,-1,0]]    资产在 Blender 导入器里的坐标 → Unity 读同一个 FBX 时的网格坐标
                                    （导出用 axis -Z / Y、bake_space_transform；Unity 导入时 x 取负）
```

从 T_unity 拆出平移、均匀缩放 k = det^(1/3)、旋转 = 剩下的部分转成四元数。只绕竖轴转 θ（Blender 里逆时针为正）时，Unity 的 yaw = 180° − θ。

**六个峡谷资产**（`plant_gorge_shrub_low / shrub_round / cliff_tree / dead_bush / reeds`、`env_gorge_river_rock`）：Blender 场景里用的是 `01_source/generated/assets/<id>/<id>_clean.glb`（Tripo 原始的约 1 单位大小），Unity 的 FBX 是 `export_clean_fbx.py` 做的：先统一缩放到代表尺寸，再绕竖轴转 −90°（正面从 Blender +X 改到 −Y = Unity +Z），再把包围盒中心对回原点。所以 M = 场景里实例的矩阵 × A，A 把 Unity FBX 的网格对回场景里那份网格：

```
A = Translate(off) · RotZ(+90°) · Scale(1/k_fbx)
```

A 不是照说明写死的，是**实测拟合**的（`asset_fit`）：把 Unity FBX 读进 Blender，试 0/90/180/270° 四个转角，等比缩放到和场景那份一样高、包围盒对齐，取两张表面最近点距离最小的那个。六个资产全部是 +90°，最近点距离 0.0000 米（两份网格是同一张三角网，完全重合；其它转角明显更大，例如矮灌丛 0.04–0.09 米，见 `asset_fit.*.mean_nn_by_turn`），三个方向的尺寸比都是 1.000。k_fbx：灌丛 0.417（FBX 宽 2.4 米）、圆灌丛 0.417、树 0.318（高 2.8 米）、枯灌木 0.834（高 1.2 米）、芦苇 0.589（高 1.4 米）、石头 1.0006（宽 1.0 米）。所以 JSON 里这些实例的 `scale` 是相对 Prefab（代表尺寸）的：例如墙脚的 `sc_bush_f0` 在场景里宽 8.3 米、高 5.4 米，对 2.4 米宽的圆灌丛 Prefab 是 `scale` 3.32（场景里墙脚的灌丛本来就按 `SC_VEG_FOOT_SCALE` 放大过）。导出时又把每个实例的 Unity FBX 按 JSON 的变换放好，和场景里的那份比包围盒：最大差 0.0（`scenery_fit_check`）。

**荷叶区的资产**（立叶 `plant_lotus_disc*_v2`、浮叶 `plant_lotus_disc_pad_v2`、花 `plant_lotus_flower_v2`、苞 `plant_lotus_bud_v2`、香蒲 `plant_cattail*_v1`、船 `prop_boat_v1`、桨 `prop_oar_v1`）：Blender 里用的就是 Unity 里这几个 FBX（`lotus_kit` 从 `Assets/Art/Generated/` 读进来），A = 单位矩阵。JSON 里的 `fbx` 是 FBX 名，Prefab 名去掉 `_vN`（`Assets/Lulu/Prefabs/plant/plant_lotus_disc_c.prefab` 等，船和桨在 `prefab/prop/`）。

**还没有 Unity FBX 的资产**（`plant_alpine_grass_tuft` 152 个、`plant_alpine_broadleaf` 16、`plant_alpine_shrub` 40、`env_alpine_stones` 200、`env_alpine_boulder_b` 31，共 439 个实例，`prefab: null`）：变换是按「将来用 `export_clean_fbx.py` 从它的 clean GLB 一比一导出（不加 `--height/--width/--rot-z`）」算的（A = 单位）。如果做的时候加了缩放或转角，要像上面那样再乘一次。另外每个实例都给了它在场景里的实际 `height_m`、`width_m`。

**Lulu 和小狗**（`shots.<机位>.props`）：给了 `feet`（脚底中心的世界位置）、`yaw`，和相对 FBX 的 `scale`（Lulu 1.088，小狗 0.435：Blender 里把它们缩到 1.1 米和 0.42 米）。游戏里角色有自己的缩放，用 `feet` 和 `yaw` 就够了。

## 5. `gorge_scene.json`

顶层：`format`、`made`、`by`、`coords`、`colours`、`options`（导出参数）、`trial`（试跑为 true，正式包为 false），然后下面这些块。

### 5.1 `anchor`

`s0_pos` [0, 0, 0]、`s0_tangent` [0.0516, 0, 0.9987]（路线在 s 0 的方向）、`s0_floor_y` −0.707（s 0 处的河床）、`water_y` 0、`path_points_blender_xy`（路线的 Catmull-Rom 控制点，Blender 的 (x, y)）、`path_origin_index`。

### 5.2 `profiles`

Blender 里沿 s 的函数，从 s −330 每 2 米一个，到 2000（下标 = (s + 330)/2）：`base`（路线上的地面基准高度）、`hw`（谷的半宽）、`dish`、`top`（墙顶高度）、`ramp_h`、`ramp_w`（墙脚沙坡）、`drift`（沙丘高度）、`ripk`、`glitk`、`talus`，以及 **`rock_colour_linear`、`sand_colour_linear`：岩石和沙的固有色沿 s（`ROCK_COL(s)`、`SAND_COL(s)`，线性，已模糊），着色器的 `_RockRamp`、`_SandRamp` 用它们生成**。

### 5.3 `route`

- `samples`（741 个，s −330–1150，每 2 米）：`s`；`pos`（路线上地面的点，Unity）；`tangent`；`ground_y`（地面高）；`water_y`（这里有水时的水面高，静水 0 或细水的水面；没有水是 null）；`depth`（路线上的水深）；`rock_left` / `rock_right`（从路线往左 / 往右，第一个「墙的岩石比地面高出 0.25 米」的点有多远，米，都是正数；每 0.5 米从上往下打一条射线，查到 150 米为止；null = 150 米内没有）；`steep_left` / `steep_right`（横向坡度第一次超过 40° 的距离）；`half_width`（`HW(s)`）。
- **不可走的**：岩脚（`rock_*`）以外；坡度超过 40°（`steep_*`）以外；水深超过约 0.3 米的地方（路线上看 `depth`，横向看地面网格 UV2.y 或 `open_water` 的 UV1.y）；落石（`rock.boulders`，位置和尺寸）。Lulu 1.1 米高，这些阈值是我定的起点，按手感调。
- `stations`：pool [0, 150]、shallows [150, 300]、dry [300, 430]、sink [430, 570]、mouth [570, 650]。前四个是脚本开头注释的分段；mouth 的门在 `S_MOUTH` 600，650 是我取的终点（过了它就是夜沙漠场景）。
- `boat`：`draft_m` 0.16（船吃水 = −`BOAT_SINK`，船底在水下 0.16 米）；**`grounds_on_line_s` 206**：沿走线（u 0）从 s 0 往前每 2 米看，第一个水深小于吃水的点；`channel_ends_s` 296：第一个「整个谷宽（u −120–120，每 0.5 米）都没有这么深的水」的 s；`shallows_shot_boat`：浅水沙洲那张图里船停的位置（s 213、u −1.2，搁在登岸的沙舌 `LANDING` 上，已经在沙上）。
- `channel`（s 0–294，148 个）：航道。每 2 米：在谷宽上找水深 ≥ 吃水的连续一段（走线那点够深就取包含走线的那段，否则取包含最深点的那段），给中心 `centre`（Unity，水面上）、`u_centre`、`half_width`、`max_depth`。
- `thread`（s 285–435，76 个）：细水的中心线 `centre`（水面上）、`u`、`channel_half_width`（河槽半宽，含末端几个小水洼）、`level_y`（水面高）。
- `walk_notes`：上面这些的文字说明。

### 5.4 `collider`

§3.6 的做法和误差表。

### 5.5 `shots`、`s_to_t`

- `shots.<名>`（overview、pool、shallows、dry、sink、mouth）：`pos`、`forward`、`up`（Unity 单位向量）、`rot`（Unity 四元数，相机的 +z 朝 `forward`，等于 `Quaternion.LookRotation(forward, up)`）、`lens_mm`、`sensor_mm` 36、`sensor_fit` horizontal、`aspect` 1.7917（1376:768）、`hfov_deg`、**`vfov_deg`（Unity 相机的 FOV 填这个）**、`fstop`（只有 pool 有，4.0，焦点在 Lulu）、`t`、`s`（相机所在的里程）、`spec`（脚本里的原始写法），`props`（这一站的 Lulu、小狗、船：§4）。
- `s_to_t.keys`：[[−12, 0], [184, 0.25], [328, 0.45], [425, 0.76], [574, 1.0]]：各站机位的 s 和 t。走路时按 Lulu 走到过的最远 s 在这几点之间插值（10.2：分段平滑、只进不退）。overview（t 0）不在路线上。

### 5.6 `time`：所有随 t 变化的东西

- 原样的键表：`SUN_KEYS`（t, 方位°, 仰角°, 强度, 颜色线性）、`SKY_TOP_KEYS`、`SKY_HORIZON_KEYS`（sRGB）、`SKY_LIGHT_KEYS`、`SKY_LIGHT_COLOUR_KEYS`（线性倍数，世界着色器里先除以自己的最大分量）、`SUN_GLOW_KEYS`（sRGB）、`EXPOSURE_KEYS`（档）、`AIR_KEYS`（夜里的空气：起始米, 距离米, 亮度倍数）、`HAZE_KEYS`（t, 起始米, 距离米, 份额, 背阳的冷色 sRGB, 朝阳的暖色 sRGB, 低处份额, 变薄高度米）、`MIST_KEYS`（sRGB）。键里写 None 的（t 1）是夜沙漠自己的值，在 `NIGHT` 里。还有 `NIGHT_FADE`、`STAR_FADE`、`MOON_SHOW`、`MOONLIGHT_FADE`、`HAZE_NIGHT_T`、`HAZE_SUN_SHARP`、`HAZE_LOW_BELOW`、`MOON_AZ`、`MOON_EL`、`SUN_ANGLE`、`PAINT_*`、`SC_NIGHT_FADE`、`SC_NIGHT_T`、`SC_NIGHT_KEY`、月光和补光（`MOON_LIGHT*`、`FILL_*`）、`T_<机位>`，和 `colour_spaces`。
- **`sampled`：t 从 0 到 1 每 0.01 一行（101 行），是 Blender 的 `time_of_day(t)` 和灯光函数真算出来的值**，Unity 的导演可以直接查表插值，不用自己实现键表：
  `nf`（夜里才有的天空项的份额）、`stars`、`moon_vis`、`moonf`、`sun`{`az`, `el`, `strength`（太阳下去了是 0）, `colour_linear`, `to_sun`（Unity 单位向量，**方向光的 forward = −to_sun**）}、`moon`{`to_moon`, `strength`}、`fill`{`strength`, `to_light`}、`night_key`{`strength`, `to_light`}（只照岩壁的冷补光；Blender 里只在 sink 那张图里开，这里按 t 连续给）、`sky_top_srgb`、`sky_horizon_srgb`、`sky_light`、`sky_light_colour`、`sky_left_amount`、`sky_zenith_dark`、`sky_glow_srgb`、`sky_low_srgb`、`sky_band_srgb`、`sky_nebula_srgb`、`sun_glow_srgb`、`sun_glow_az`、`exposure_stops`、`mist_srgb`、`haze`{…}、`night_air`{…}、`use_night_air`（t ≥ 0.9）、`day_layers_k`（远峰、白天的云、谷内雾片还剩多少，= 1 − sstep(`SC_NIGHT_FADE`, t)）、`night_layers_k`（夜沙脊、夜雾、月晕，= sstep(`SC_NIGHT_T`, t)）、`paint`（绘画滤镜强度）、`star_glow`。
- `formulas`：空气（haze 和夜里的 air）、太阳方向、月光、各个份额的公式，原文写在 JSON 里。空气公式：

```
t < HAZE_NIGHT_T:  f = amount·(1 − exp(−max(d − start, 0)/reach))
                   up = max(y − (cam_y − HAZE_LOW_BELOW), 0);  f *= (1 − low) + low·exp(−up/height)
                   colour = lerp(cool, warm, max(dot(view_h, sun_h), 0)^HAZE_SUN_SHARP)   （水平方向的单位向量）
                   c = lerp(c, linear(colour), f)
t ≥ HAZE_NIGHT_T:  f = 1 − exp(−max(d − start, 0)/dist);  colour = 视线方向的天色（y 截到 ≥ 0）× bright
```

- **已知的坑**：`SUN_KEYS` 在 t 0.40 是方位 −140°、t 0.42 是 60°，连续走的时候太阳会在 0.02 的 t 里横穿天空，所有影子一起甩（10.6，要主管定怎么处理）。`paint` 照 Blender 的代码是 t < 0.8 就全开，10.3 建议改成 0.78–0.92 淡出。

### 5.7 `materials`、`look`

- `materials.rock`：`PAINTERLY_RECIPE` 10.1 属性表里的全部 Blender 原值（`ROCK_*`、`SLAB*`、`BRUSH_*`、`STRATA*`、`RECESS*`、`JOINT*`、`MOSS_*`、`SAND_NZ`、`SAND_LEDGE_S`、`SUN_ANGLE`、`WALL_SHARP_ANGLE`、`PEAK_TINT`）和 `colour_spaces`，给 `Lulu/GorgeRock` 当初值。
- `materials.ground`（`SAND_*`、`WET_*`、`FLOOR_MOSS_*`、`GROUND_*`、`RIPPLE_S_KEYS`、`GLITTER_*`）、`materials.water`（`WATER_*`、`SC_WATER_*`、`LOTUS_WATER_S`、`CH_BELOW`、夜里的 `night_reflect`）、`materials.far_and_clouds`（`SC_FAR_*`、`SC_BRUSH_*`、`SC_CLOUD*`、`SC_CUMULUS*`、`SC_SKYC*`、`SC_GMIST*`、`SC_NRIDGE*`、`SC_NMIST*`、`SC_NCLOUD*`、`SC_MOON_GLOW`、`SC_NIGHT_KEY`）。
- `look`：导出那一刻 `scene_gorge.py` 全局里所有大写的、能写成 JSON 的值（870 个），包括从夜沙漠脚本读进来的天空、星星、月亮、沙的参数（`SKY_*`、`STAR_*`、`MOON_*`、`GROUND_*`、`SPARK*` …）和 `SC_*`。上面几块没收到的，到这里找。

### 5.8 实例

- `scenery_instances`（1174 个；`scenery_kit` 实际撒出来的每一个，含每一站的前景 `SC_FG`）：`name`、`asset`（资产 ID）、`kind`（bush / tuft / drytuft / stone / boulder / fgstone / tree / dead / reeds）、`prefab`（Unity Prefab 路径，没有就是 null）、`pos`、`rot`、`scale`、`yaw`、`det`（矩阵行列式，= scale³，核对用）、`s`、`u`、`height_m`、`width_m`（它在场景里的实际大小）、`colour`（Blender 的物体颜色，资产材质读它：植物是 (枯黄程度, 0, 0, 1)，石头是 (r, g, b 线性, 苔藓份额)）、`dry`（石头取沙色的份额）、`shot_only`（只在这一站出现的前景，Blender 里别的机位看不到；null = 一直都在）。数量：河石 488、高山碎石 200、草丛 152、矮灌丛 121、圆灌丛 80、高山灌丛 40、高山大石 31、枯灌木 23、芦苇 17、阔叶草 16、小树 6。
  - 注意：Blender 里这些植物和石头在 pool 那张图里是藏起来的（`SC_NEAR_HIDE`，pool 是批准过的画面），它们都在 s 150 以后，连续走的时候本来就该在。
- `asset_fit`：六个峡谷资产的拟合结果（§4）。`scenery_fit_check`：按 JSON 的变换放 Unity FBX，和场景里那份的包围盒差（占尺寸的比例），全是 0.0。
- `lotus`：`leaves`（1367：`asset`、`fbx`、`layer` NEAR/LOW/MID/TALL/FAR、`tone`（这片叶用这一层的第几个色调，`scene_layers.py` 的 `FLAT_TONES`）、`radius_m`、`navel_y`）、`flowers`（214，花和苞，`asset` flower / bud、`size_m`）、`reeds`（65）、`pads`（253，`rand`）、`fish`（57，金鱼 GLB 的拷贝：`mesh`、`length_m`；没有核对 Unity 里的鱼 Prefab，变换按「GLB 一比一导出的 FBX」算）、`fireflies`（25 个位置）、`pads_recovery_max_error_m`、`notes`。
- 船、Lulu、小狗：每个机位的 `shots.<名>.props`（§4）。船分三件：`boat_hull`（`prop_boat_v1`）和两支桨（`prop_oar_v1`），各自的世界变换。

### 5.9 云和雾

- `cards`（22 张）：Blender 里朝相机转的透明片（只绕竖轴转），每张：`name`、`kind`（bank 贴山腰的云带、wisp 高处的薄云、sky 天上的云、gbank 谷内的低雾、nbank 鞍部的月光雾、halo 月晕）、`bottom_centre`（底边中点，Unity）、`width_m`、`height_m`、`seed`、`opacity`、`fade`（白天的 `out` [0.55, 0.75]：这段 t 里淡掉；夜里的 `in` [0.66, 0.74]：这段 t 里出来）、`shots_only`（Blender 里只有这几站看得到：白天的云和远峰只给 shallows/dry/sink/mouth，夜里的只给 sink）。着色参数（亮顶冷腹、软边、鼓包……）在 `materials.far_and_clouds` 的 `SC_CLOUD*`、`SC_CUMULUS*`、`SC_SKYC*`、`SC_GMIST*`、`SC_NMIST*`、`SC_MOON_GLOW`。
- `mist_volumes`（4 个，`MIST_BANDS`）：Blender 里的体积雾盒子：`base_centre`（底面中心）、`along_dir`（盒子沿路线的方向）、`size`{`across`, `along`, `height`}、`density_per_m`（已乘 `MIST_GAIN`）、`low`、`profile`（密度公式）。10.2 建议 Unity 里换成空气公式的高度项加雾片，不做体积。

### 5.10 `rock`、`ground`、`far`、`objects`、`files`

- `rock.walls`：每面墙的剖面数、每个剖面的点数（169）、分块名单、`w_offset`；`rock.boulders`：11 块落石的位置、尺寸、s、包围盒；`rock.back_walls`、`rock.upland`。
- `ground.tiles`、`tile_y_step_m`、`centre_x_band_unity`。
- `far.massifs`（含 `replace_me`）、`far.peak_ranks`。
- `objects.<物体名>`：`verts`、`tris`、`custom_normals`、`turned_up`（为朝上而翻过来的三角形数）、`uv`（每层的 [[min, max], [min, max]]）、`colour`（RGBA 的范围）、`bbox_unity`、`material`、墙块还有 `s_range`。
- `files.<文件名>`：物体名单、字节数、三角形数。

### 5.11 `lotus_water`

荷叶区的水没有网格：`water_y` 0；`s_range` [−330, 110]；`outline_left` / `outline_right`（每 5 米，离路线 ±(半宽 + 40 米)，水面在墙和地面下面一直延伸，那里水深 ≤ 0）；`blend`：s < 55 用溪流的水（Unity 里用河的水着色器），`LOTUS_WATER_S` 55–110 过渡到峡谷的水，`SC_WATER_S` 150–175 过渡到映天的开阔水；`open_water` 从 s 100 开始，和这片水面在 100–110 重叠。

## 6. 第一次导入时先看什么

1. 导入后每个物体的 Transform 是 0 / 0 / 1；`wall_left_*` 在 x < 0，`wall_right_*` 基本在 x > 0（包围盒见 `objects`）；`floor_*` 在 y −3.4 到 136 之间。
2. 用 `shots.pool` 的相机（位置、`rot`、`vfov_deg`）看：左右两侧是大荷叶，中间远处两面崖，近处水面上是船（对照 `lulu/Logs/previews/gorge_export/check_pool.png` 和 `Docs/shots/gorge/current_gorge.jpg` 左上）。
3. 用 `shots.shallows` 看墙是否一块块的硬面（Normals 选了 Calculate 就会变软）。
4. 把 UV1.y、UV2.x 之类的值直接输出成颜色看一眼，和检查图（§7）比；如果是一片常数，多半是 Mesh Compression 没关或 Generate Lightmap UVs 开了。

## 7. 自检做了什么（结果在 `_readback.json`、`lulu/Logs/previews/gorge_export/`）

- **逐字节读回**（自己写的 FBX 二进制解析器，不经过 Blender 导入器）：每个几何体的顶点、三角形数、每个 UV 层的名字和数值范围、颜色层、法线的存法和硬边统计，和导出时记的 `objects` 逐项比：102 个物体全部一致（三角形数相等，UV 和颜色范围差 < 0.1%，包围盒差 < 5 cm）。
- Blender 导入器读回：每个物体 UV 层和颜色层都在，自定义法线都在。
- 路线和地面对得上：741 个路线点往下打射线到读回的地面，和 `ground_y` 的差平均 4 mm、最大 7.8 cm（三角化的差别）。
- 朝向：地面、水、碰撞体没有朝下的三角形；墙的平均面法线朝谷内。
- 实例：Unity FBX 按 JSON 的 Unity 变换放好，和场景里那份比包围盒，差 0；检查图里的荷叶、灌丛、石头、船都是按 JSON 的 Unity 变换、用 Unity 的 FBX 放的，和 Blender 的画面对得上。
- 检查图（EEVEE，`lulu/Logs/previews/gorge_export/`）：`check_top.png`（全程俯视，叠了中心线、各站分界、搁浅点、航道、实例点、机位）、`check_top_shallows_dry.png`（s 140–460 放大）、`check_pool/shallows/dry.png`（真机位，受光几何 + 顶点色 × 遮蔽；橙色是按 JSON 放的峡谷资产，方块是还没有 Unity FBX 的高山资产）、`check_overview_rgb/a/uv0..uv3.png` 和 `check_dry_rgb/uv2/uv3.png`（假彩色：岩石 UV0/1 是 R = frac(w/40)、G = y/130 或 hf/130，UV2 是 R = s/650、G = edge×2，UV3 是 R = recess/8、B = −recess/8、G = dip/1.25 + 0.5；地面 UV1 是 R = s/650、G = u/120 + 0.5，UV2 是 R = hf/30、B = depth/3，UV3 是 R = chan/0.6、G = glit；灰色 = 这个物体没有这一层）。
- **没有在 Unity 里打开过**（Unity 不归这一趟跑）。

## 8. 已知的限制和没做的

- 主峰 `massif_2` 是大三角（没改形）。
- 439 个高山资产实例没有 Unity FBX / Prefab（§4）。
- 体积云、Kuwahara、体积雾带、荷叶区水面、夜里的卡片云没有导出（§1）。
- `upland` 的岩板色在 Blender 里缺属性（§3.1）。
- 碰撞体在陡沙坡上误差到米级（§3.6）；岩壁没有碰撞体。
- 遮蔽只看 18 米内的几何；对面墙的大尺度遮挡要在着色器里另想办法（10.1 的「从下往上的暖反弹」那一项同理，没导出任何烘焙）。
- Blender 里按机位决定谁可见（`SC_NEAR_HIDE`、`SC_FAR_SHOTS`、`SC_NIGHT_SHOTS`、前景的 `shot_only`）：这是一张张静帧的做法，连续走的时候要另定（JSON 里如实标了）。
- 鱼没有核对 Unity Prefab；萤火虫只有位置。
- 地面网格的精度就是 Blender 渲染时的精度（路线附近 1.5 米一格），没有另外加密。

## 8a. Unity 这边为了「清晰」加的东西（2026-11-25，只在仓库这份里；`blender_gorge/unity_export/FORMAT.md` 没同步）

- **Blender 画面清楚的主要原因是合成器里的各向异性 Kuwahara**（`PAINT_SIZE` 4 px@960、`PAINT_SHARP`、`PAINT_ECCENTRICITY` 1）。同一帧不开滤镜（`Logs/previews/gorge/sk_nopaint_shallows.png`）岩面折线上一样有 1 米网格的台阶、笔触一样是软斑；滤镜沿局部边的方向拉长取平均、横向保持硬边，才变成笔直的折线和长条硬边笔触。网格和法线两边一样，不是导出的问题。
- Unity 侧：`Hidden/Lulu/GorgePaint`（`LuluGorgePaint.shader`）+ `GorgePaintPass`（`GorgePaint.cs`），由 `GorgeDirector` 在主相机上 enqueue（不改渲染器资源），键 `gorge.kuwahara*`。旧的方块 Kuwahara（`gorge.paint`）默认关。
- 岩石笔触改用仿 Blender 的 Perlin fBm（`Gorge.hlsl` `GZfbmB` / `GZStrokesB`，材质 `_BrushNoise` 1、`_BrushDetail` 1.5）。
- 水的镜面：`GorgeReflection.cs`（平面反射相机，镜像在 `anchor.water_y`），水着色器 `_ReflTexOn` / `_ReflTexS`（s 270–290 以后退回屏幕空间步进：细水的水面比镜面平面高）。水的 Renderer 运行时放到 Water 层（4）。键 `gorge.refl*`。
- 云片：`LuluGorgeCard.shader` 按 `scenery_kit.cloud_material()` 逐种移植（sky / bank / wisp / gbank），`GorgeCard.MakeMass()` 按种子生成鼓包（随机数不是 Python 的，形状和 Blender 不是同一朵）。Blender 里云底色读的是 `tm["haze"][4]`，即暖色那份，照搬。
- `shots_only`：远峰（`gorge.far_shots_only`）和云片（`gorge.cards_shots_only`）按站的 t 显隐（Blender 只在对应机位放它们）。
- 阴影贴图分辨率 `gorge.shadow_res`。

## 8b. 地层和地上的东西（2026-11-25，Roma：「山脉的感觉应该跟这种第一幕匹配，然后地上的元素还是看起来很低面？」；只在仓库这份里）

**地层（`Gorge.hlsl` `GZStrataEval` / `GZStrataTint`，`Lulu/GorgeRock` 三种 `_Kind` 和 `Lulu/GorgeFar` 都有，键 `mat.<材质>._Strata*`）**
- 第一幕近处的山壁不是 `AlpineRock`（那只是草甸里的石头，不受光），是 `Tools/blender/desert/wall_rock.py` 的 `material()`：一个函数同时出形和色，Cycles 真位移，再把光烘成贴图。这里照搬的是那个函数，逐像素算：
  - 层理坐标 `t = p·tilt + 漂移`（`_StrataTilt`、`_StrataWarp.xy`），再沿 t 拉伸压缩出厚薄不一的层（`_StrataWarp.z`，第一章没有这一项）；两种尺度（`_StrataStep` 大层 / 小层，`_StrataAmp` 凸出米数）；每层一个哈希定软硬（`_StrataShape.x`），硬层是「脚下圆鼓、顶上利落的唇」（`_StrataShape.zw`、`_StrataLipMin`，同 `ledge()`），软层往里收（`_StrataShape.y`）。
  - 冲沟：沿竖直拉长的脊状 Perlin（`_StrataGully`，同 `gully`），扶壁：宽的拉长噪声（`_StrataButtress`）；只在陡面（`_StrataSteep`，同 `steep_nz`、`gentle_k`）。
  - 颜色：每个大层取三种色调之一（`_StrataTintA/B/C`，乘在峡谷自己的岩石色上，所以色系和时间键不变），硬层往浅色带（`_StrataLight`、`_StrataHard.x`），小层各自 ± 一点（`_StrataHard.y`），冲沟变冷变深（`_StrataGullyTint`、`_StrataGullyDark`）。另加每层顶上一条细的深线（`_StrataLine`，第一章是烘出来的唇下阴影，这里画出来），不细于一个像素，小层不到 3 像素宽时淡掉。
  - 体积（不移动顶点）：(1) 高度场的有限差分转法线（`_StrataBump`），唇的上沿朝上受光、圆鼓的下沿朝下背光；(2) 每个像素朝太阳沿层理方向走几步（`_StrataShadow`），上面一层的唇把影子投在下面一层上，随时间键的太阳方向变；(3) 收进去的软层和冲沟的天光乘一个冷色（`_StrataCav`、`_StrataCavTint`）。
  - 笔触和岩板色让位：`_StrataLead`（0.7 时岩板色 × 0.55、笔触 × 0.58；Roma 的 `_BrushValue` 等原值不用改）。
  - 后壁（`_Kind` 1）层厚 × 1.7、峰列（2）× 2.6（`SceneBuilder.Gorge` 的 `Rock()`）；远峰 `GorgeFar` 用自己的大尺度默认值，夜里的沙脊关掉。材质的 `_Strata*` 每次重建都回到着色器默认值（`StrataDefaults`），要改默认值改着色器的 Properties。
  - 调试：`_Debug` 15 高度、16 层的自影、17 颜色、18 只看光 × 自影、19 冲沟。
  - 代价：dry 7.6 → 8.8 ms/帧，pool 15.2 → 16.0（1376×768，同一台机器，前后各一次，`Logs/gorgeshot_35`、`_41`）。
  - 和第一章还差的：**轮廓**。第一章的台阶是真位移，所以山的剪影、两块面的交界、墙顶的边都是一级级的；这里墙还是 Blender 那份 22–60 米的大平面，层只在面里，剪影和折线是直的。看得最清楚的是天际线上的墙顶和近处墙的侧边。要对上这一条只能改网格（Blender 里给 `FacetField` 的墙加同一个地层函数的真位移，再重新导出），本轮没动。

**地上的东西（生成资产）为什么像低面**（`Logs/gorge_prop_diag.txt`，`Lulu.EditorTools.GorgePropDiag.Run` 出的）
- 六个峡谷资产都是 Tripo 的 140 万面减到 8000–12000 面：相邻三角形平均差 16°–37°（圆灌丛 p90 92°），面是皱的；FBX 里带的是减面后的法线，4%–53% 的顶点位置在硬边上（圆灌丛 53%、矮灌丛 21%、芦苇 30%、树 17%、枯灌木 7%、河石 4%）。按面打光，就是一块块带棱的小面。
- **已修**：`GorgePropImport.cs`（排在 `AssetTool` 之后的导入处理，只管 `*_gorge_*`）把法线改成 Unity 按角度重算：灌丛和河石 180°（全平滑），树 120°，芦苇和枯灌木 80°（薄片两面不能平均）。硬边降到 0.1%–3%（芦苇 11%）。`plant_alpine_*`、`env_alpine_*` 五个第一章也在用，导入设置没改（不在本轮范围）。
- **着色器**（`Lulu/GorgeProp`）：`_NormalSphere`（植物 0.5、石头 0.25）把法线往「从物体中心向外」的圆法线拉，整丛读成几团大的明暗，不读每个皱褶；`_OwnFlat`（植物 0.4、石头 0.25）把顶点色里 Tripo 烘进去的上亮下暗压平，让真光来塑形（原来是黄绿的顶、青色的底，像塑料）；`_Rag`（默认 0）在轮廓转开的地方按噪声挖出叶缘，试过 0.7：被各向异性 Kuwahara（5.7 像素）抹掉，看不出来。
- **修不了的**：灌丛、树的设定图本身就是「几个圆球拼成一团」（`01_source/generated/assets/plant_gorge_shrub_round/*_a.jpg`），Tripo 照着出了闭合的光滑球团，减面又把设定图上的毛边全丢了。光照改完它们不再带棱，但还是一团团的球。要像第一章的草那样「有叶子」，要重出设定图（叶簇、枝的剪影、留空隙）或换别的做法，要花钱，本轮没做。
- **沙洲的草**（现在是 `GorgeGround` 里画的平色）换成第一章的真叶片：`AlpineBlade` 读第一章的全局量（`_AlpineSunDir`、风、`ALPlantFinish` 等），`AlpineFlora` 按遮罩贴图和高度图撒。要做：(1) 抄一份 `Lulu/GorgeBlade`，光照换成 `Gorge.hlsl` 的（太阳 / 天光 / 空气 / 阴影），七条草的标准做法保留；(2) 编辑器里把 `GorgeGround` 的草遮罩（`_GrassS`、`_GrassPatch`、`_GrassRag`、`_GrassCut`、离水高度，都是 `GZfbm` 噪声，要在 C# 里重写同一个噪声）烘成一张沙洲范围（s 150–322）的遮罩贴图；(3) 复用 `AlpineFlora`（不改它），高度用 `floor_collider`；(4) 草下的地面改成草脚的颜色（`TASTE.md` 草的第 2 条）。估一个整天的活，加调；本轮没做，等主管定。

## 8c. 沙洲的真草叶、加密的灌丛和石头（2026-11-25，「铺草加密」；只在仓库这份里）

**草叶**（`GorgeGrass.cs` + `Lulu/GorgeBlade`，键 `gorge.grass_*`，全部写在 `GorgeDirector.Keys` 里，也在 `Tools/gorge/gorge_tune.example.json`）
- 叶片网格是第一章的 `grass_tuft_1..4`（`Resources/Alpine/AlpineFloraSet.asset`，只引用）。`AlpineFlora` 没改也没复用：它按世界坐标的遮罩贴图撒，峡谷要的是峡谷自己坐标里的程序遮罩，所以抄了一份精简的（只有草，格子在根节点的本地 x、z 上）。
- 长在哪：和 `GorgeGround` 画草的遮罩是同一个函数（`_GrassS`、`_GrassGone`、`_GrassAbove`、`_GrassPatch`、`_GrassSlope`、`_GrassRag`、`_GrassCut`，每次填格子从地面材质上读；`GZfbm`/`GZnoise` 在 C# 里照抄），只在沙洲的绿地上；水下、沙上、岩壁上没有；地面法线 y 小于 `gorge.grass_min_up` 的陡沙坡没有。边缘：遮罩从 `_GrassCut − edge` 到 `+ edge` 之间按概率稀下去，边上的草矮一半（`gorge.grass_edge`）。高度：射线打 `floor_collider`。
- 七条：叶片是第一章的宽叶；根深尖亮（`grass_foot`、`grass_tip`）；不投影；草的下 55% 就是地面色，地面在草下和草间也换成同一组颜色、同一张斑噪声、同样的光（`Gorge.hlsl` 的 `GZGrassGround`、`GZGrassGroundLight`，两边共用）；镜头周围 14 米内每平方米 55 丛，往外按 1/r² 降、远处是原来的 3 倍（`grass_far`），45 米起再稀、放大；明暗靠 4 米的大斑（`grass_patch`）；矮，0.22–0.42 米（`grass_height`）。颜色是橄榄绿，沿峡谷按地面 `_GrassS` 的 z..w 枯成干草黄（`grass_col_dry_*`）。
- 夜里不发亮：没有自发光，地面那部分是「朝上的面受的太阳 / 月光 + 天光」，只是把影子的暗减掉 `grass_ground_flat`（0.25，第一章是 0.75，那边草叶自己投影）。
- 远处：60–90 米草沉进地里（`grass_fade`），同一段距离上地面的草色转向「整片草看过去的平均色」（`grass_avg`），看不出草在哪停。
- 帧时间（1376×768，shallows，前面先拍 pool 热身）：关 12.7 / 12.9 ms，开 14.1 / 14.0 ms，平均多 1.25 ms；shallows 时 4.3 万丛、视野内 1.07 万丛。要省：降 `grass_density`、降 `grass_far.x`，或把 `grass_dist.x` 收到 60。
- `-gorgeshot` 每站等草填完（最多 10 秒），`done.txt` 里写草的丛数。

**加密**（`SceneBuilder.Gorge` 的 `GorgeSceneryMore`，常量在文件顶上 `GorgeMore*`、`GorgeCross*`、`GorgeGroup*`、`GorgeFg*`，固定种子 4517）
1. 薄的三种（矮灌丛、小树、枯灌木）每株加一株交叉的：同位置，转 70–110°，0.8–1 倍，偏一点。
2. 成组：每个峡谷灌丛 / 树 / 枯灌木旁补 1–3 个（河石、靠水时的芦苇、小一号的矮灌丛；枯灌木旁只配石头或枯灌木），约三分之一的 0.35 米以上的河石旁补 1–2 块小的（大中小）。贴 `floor_collider`，不进水（植物离水面 0.08 米以上，芦苇可到水下 0.12，石头可到水下 0.2），不上陡坡，离走线 1.5 米加自身半径。
3. shallows 机位画面下三分之一、中间以外，在水边补两组（一组大石加芦苇和小石，一组圆灌丛加矮灌丛），限制在画面 x 0.1–0.9、y 0.08–0.36。
- 实例数（导出 → 加密后）：河石 488 → 743，矮灌丛 121 → 400，圆灌丛 80 → 81，小树 6 → 12，枯灌木 23 → 63，芦苇 17 → 20；高山的五种不动；合计 1174 → 1758。

## 8d. 河尾的接缝、草和灌丛的闪（2026-11-25，Roma 试玩：「衔接处的水有一个很明显的接缝」「那些草的渲染似乎在闪烁？」）

**接缝是什么**（`-gorgeshot-only seam,seam_fwd`：船停在航道 s 20，`seam` 从船上方 8 米俯看前方，`seam_fwd` 是船后 7 米、高 2.2 米的跟随高度）
- 硬边是**河水网格的尽头**（z 1000 = s 30）。河的水（`Lulu/Water`，队列 Transparent−10，`Blend Off`）画在峡谷水（Transparent−50）之后，直接盖掉它；到 z 1000 河水没了，后面露出峡谷水。两种水颜色、焦散、亮度都不一样，就成了一条直线。（`_GorgeDebugId` 的检查图 `Logs/gorgeshot_71/seam.png`：白的是峡谷水，从这条线才开始。）
- 硬边旁边的亮带是**河水最后几米**：它的水底从河谷地面换成峡谷地面，焦散没了、颜色变浅，不是网格的侧面，也不是 `_EdgeFade`。
- 峡谷的荷叶区水面原来从 s 25 起（`GorgeLotusWaterFrom` 28），开头那一行就是满透明度，但被河水盖着，看不见。

**怎么修的（只动峡谷这边）**
- 荷叶区水面另用一份材质 `gorge_water_lotus`（同一个着色器、同样的数），**队列 2995，画在河水之后**，网格从 s 0 起；在 s 12–28 从全透明淡到不透明（`_FadeInS`），所以河水那条直的尽头在一整片峡谷水下面。`mat.gorge_water.*` 的键也作用到它（`_FadeInS`、`_Veil*` 除外），也可以单写 `mat.gorge_water_lotus.*`。
- 水底：河的河床在 s 30 结束，峡谷的地面在那里更低、更暗，隔着水还是一条弯的线。水自己的颜色在这一段把水底盖住（`_VeilS` (8, 22, 36, 64)：s 8 起盖、22–36 全盖、64 以后不盖；`_VeilK` 1）。
- 常量在 `SceneBuilder.Gorge` 顶上：`GorgeSeamFadeS`、`GorgeSeamQueue`、`GorgeSeamVeilS`、`GorgeSeamVeilK`。`GorgeReflection.TagWater` 按着色器认水，这份材质也不进镜面。
- 河那边一个都没改。没改的代价：河水在 s 12 以前还是它自己的样子（焦散、彩绘），12–28 是两种水交叉淡化，不是一种水。

**闪**（`-gorgeshot-seq <站>:<帧数>[:<每帧米数>]`：站拍完以后相机沿路线往前，每帧 0.03 米，连拍，最多 24 帧，存 `<站>_seq_NN.png`）。量法：同一块（shallows 右岸草坡，x 900–1376、y 400–640）逐像素的二阶差 |f(t+1) − 2f(t) + f(t−1)|，平滑的移动小、来回跳的大。结果在下面的交回里，做法写在这里：
- 草叶尖的屏幕抖动淡出：换成每片叶在自己的高度切掉（`gorge.grass_tip_mode` 1）。
- 远处一个像素宽的草叶和草间地面的明暗来回跳：12–40 米草叶过渡到整片草的平均色（`gorge.grass_far_flat` [12, 40, 0.8]）。
- 查过不是的：风和水的涟漪、格子换档重填（`gorge.grass_freeze` 1 对比）、平面镜（`gorge.refl` 0）、阴影（`gorge.shadow_strength` 0，差一点点）。
- 数（12 帧，二阶差 > 12 的像素占比）：修前 1.63%（`Logs/gorgeshot_70`）；关 Kuwahara 11.2%（滤镜把原始的锯齿闪压下去了 85%，剩下的是它的扇区在细碎处来回换）；叶尖切法 1.67%（无差）；远处草变平均色 1.04%；`gorge.kuwahara_sharp` 4 是 0.87%（没改，是画面的硬边取舍）；藏掉全部灌丛石头 0.62%；修后 1.05%（`Logs/gorgeshot_83`）。
- 岸的切口（2026-11-25 修，「修切口」）：`seam` 里水上的两块地（左边带深斑和褐带的、右边直边的）都是**河的河谷网格** `30_River/River/river_valley`（`Lulu/RiverGround`；`-gorge-hide river_valley` 一藏两块都没了，`Logs/gorgeshot_91`）：河的岸一直高出水面到 z 1000 戛然而止。修法在河那边、只动 z 970 以后：`RiverCourse.EndSinkZ` (972, 996)、`EndSinkDepth` 1.2：这段的河谷（岸和河床）渐渐沉到水面下 1.2 米（只降不升），岸上的起伏（`BankRoll`，着色器里也抬地面）在同一段淡掉（`RollZ` 改成 (500, 530, 972, 996)，以前是 1580–1620，早已过了河尾）。z ≤ 970 一个数不变（`River_RowingStretch_IsUnchanged` 过；`riverrow` 机位修前修后逐像素平均差 0.48/255）。沉下去的端头在峡谷水的「veil」下面看不见。
- 新的检查手段（`-gorgeshot`）：`-gorge-probe` 列出 z 975–1045 水面附近每个渲染物体（场景、路径、材质、包围盒）写进 `done.txt`；`-gorge-hide a,b,c` 按名字关掉物体；机位 `riverrow`（划船段 z 925→962）。

## 8e. 帧时间（2026-11-25，pool 一站约 28 ms 稳态，加上第一站的热身约 50 ms）

**怎么量**：`-gorgeperf <文件>`：每站拍完以后，文件里每一行（`名字 | 藏的物体 | 渲染缩放 | 键=值;…`）设上、等 20 帧、量两段各 60 帧、撤回，写进 `perf.txt`，带视锥内的渲染器数和三角形数（按场景，峡谷的生成道具单列；有 LOD 以后这个数把三档都算上了，偏大）。新机位 `lane<s>`（船在航道 s 处、跟随相机的高度）。变体文件例子：`Logs/perf_variants.txt`。

**修前（pool，ms，两段，1376×768）**：基线 27.7/27.3；渲染一半分辨率 24.2；藏全部生成道具 10.2；只藏 v2 的五种 11.2；只藏加密补的 19.7；关草 26.8；关镜面 16.2；镜面不画阴影 21.6；阴影图 2048 27.6；两级级联 23.0；阴影距离 150 m 18.4；不要阴影 15.3；关 Kuwahara 25.7；藏峡谷自己的荷叶 26.6；藏 RiverLife / Thicket 25.9；地层不步进 27.4；关地层 26.7；藏岩壁 25.4。视锥里 1751 个道具、3100 万三角形（v2 每个约 2.4 万），每个道具在主相机、4 级阴影、镜面（和镜面的阴影）里各画一次，而且每个都是单独的 draw call（`GorgePropTint` 的属性块 + 着色器里不是实例化属性）。降一半分辨率只省 3 ms：卡在几何和 draw call，不在像素。沿路：lane30 29.1、lane60 27.5、lane100 27.2、lane140 27.2、lane180 24.6、shallows 21.7、dry 7.0。

**修**：
- `GorgePropLod`（编辑器，`SceneBuilder.BuildGorge` 调）：五个 v2 的 Prefab 加 LODGroup（LOD1 约 3500、LOD2 约 700 三角形，LOD2 不投影；`Heights` (0.10, 0.03, 0.004)）。低模由 `Tools/blender/gorge/make_prop_lods.py` 做。
- `Lulu/GorgeProp`：`_InstColour`、`_InstK` 改成实例化属性（`UNITY_INSTANCING_BUFFER`），同一网格的道具合批。
- 加密时量道具大小只看 LOD0（否则补的位置会变）。

**修后**：pool 10.7（第一站热身窗口 25.6，第二段 10.7；第二次跑 10.7/10.6）、lane30 12.2、lane60 11.2、lane100 11.6、lane140 13.5、lane180 14.6、shallows 14.5、dry 6.5。画面：dry 平均像素差 0.07/255，shallows 0.47（草叶），道具放大对比 `Logs/crop103_shallows.png`。

## 8f. 夜里的两站：沙纹、夜岩壁、云和月晕（2026-11-25，Roma 第二次试玩：「沙漠这里沙子感觉做的很粗糙，完全没有之前 Blender 的那种感觉」；只在仓库这份里）

**原则**：夜里的东西全部按 t 淡入，白天的三站（pool t 0、shallows 0.25、dry 0.45）每一项的权重都是 0，代码路径和以前一样。新的全局量 `_GorgeNight` = (夜沙权重 `gorge.night_sand_t`, 夜岩壁权重 `gorge.night_rock_t`, `night_layers_k`, nf)。

**1. 夜沙（`Assets/Lulu/Shaders/NightSand.hlsl`，独立的一段，下一步夜沙漠场景直接 include）**
- 照搬结尾的沙（`scene_night_lake.py` 的 SAND_* / GLITTER* / SPARK* / GROUND_SHEEN / GROUND_RIM，经 `scene_gorge.py` `sand_surface()`、`floor_material()`），参数同名同义。不读任何全局量，全部经 `NSand` 结构体（`NS_FROM_PROPS` 从材质属性填）。坐标：y 朝上的帧，Blender (X, Y, Z) = (p.x, p.z, p.y)，方向角和 Blender 脚本里的意思一样。
- 沙纹：两种尺度（细纹 0.55 m，近处 10–45 m；宽纹 2.6 m，15–380 m），沿等高线弯（CONTOUR），波浪、不规则（断开、合并），按 45 m 的大片出现和消失，再加 60/m 的细颗粒。**不动顶点**：把沙纹的相位 u 的屏幕导数换成表面梯度（Mikkelsen 2010），乘 sin 的解析导数，转法线；月光和天光用转过的法线算，所以每道纹都有受光和背光的一面。一道纹窄于 `_NSRippleK.z`（4）像素就淡掉（不闪，滤镜反正会抹掉）。
- 月光在上面加的：朝眼睛反射的光泽（SAND_SHINE），三层闪粒（GLITTER_LAYERS，2D Voronoi，格子小于约 2 像素就淡掉），朝月的坡和画面下沿的冷色小点（SPARK / SPARK2），脊线轮廓上的淡线（GROUND_RIM），掠射角的提亮（GROUND_SHEEN）。
- 用在哪：`Lulu/GorgeGround`，权重 = `_GorgeNight.x` × 导出的 ripk（顶点色 B）/ glitk（UV3.y）× `_NightSand`。
- 材质属性（`mat.gorge_ground.*`，默认值在着色器 Properties，重建时 `PropDefaults` 回到默认）：

| 属性 | 默认 | 管什么 |
| --- | --- | --- |
| `_NightSand` | 1 | 整个夜沙的总开关 / 倍数 |
| `_NSRipple` | (0.045, 0.55, 70, 1.6) | 细纹：高（m）、波长（m）、行进方向（度，0 = +x，90 = +z）、沿等高线弯 |
| `_NSRippleWavy` | (1.6, 7, 10, 45) | 细纹的横向摆动（m、尺度 m）；全强到 z m、到 w m 消失 |
| `_NSRipple2` | (0.12, 2.6, 58, **5**) | 宽纹：高、波长、方向；**w 是大片的种子**（0 时 sink 的谷底正好是一片没有纹的空地，5 把空地挪开） |
| `_NSRipple2Wavy` / `_NSRipple2Fade` | (5, 22) / (15, 40, 150, 380) | 宽纹的摆动；距离：x 起、y 全、z 起淡、w 消失 |
| `_NSIrreg` | (0.45, 45, 0.43, 0.53) | 不规则程度、大片的尺度（m）、大片的阈值 |
| `_NSRippleK` | (0.7, 1, 4, 1) | x 大片的份额（Blender 1；0.7 = 空地里也留三成纹），y 所有纹高度的倍数，z 最少几像素一道纹，w 颗粒倍数 |
| `_NSGrain` | (0.012, 60, 3, 30) | 颗粒：高、每米几粒、全强到 / 消失 |
| `_NSShine`, `_NSShineCol` | (0.35, 40, 0.2), sRGB (0.42, 0.52, 1) | 光泽强度、集中度、掠射提亮（GROUND_SHEEN） |
| `_NSGlitter`, `_NSGlitA/B`, `_NSGlitR0..2` | Blender 原值 | 闪粒：强度、朝向散布、集中度、粒径；三层的密度、亮度和距离段 |
| `_NSSpark`, `_NSSparkK`, `_NSSparkFade`, `_NSSpark2`, `_NSSpark2R`, `_NSSparkCol` | Blender 原值（`_NSSparkK.w` = 月亮仰角 16.6） | 小点 |
| `_NSRim`, `_NSRimCol` | (0.6, 0.08, 8, 20) | 脊线淡线 |
| `_NSMaster` | **(0.4, 0.35, 1, 1)** | **克制的总闸**：x 光泽 + 闪粒，y 小点，z 脊线，w 掠射提亮（1 = Blender 原样）。光泽在 mouth 是月亮下面的一道竖亮带，1 时太硬 |
| `_Debug` | 10 / 11 / 12 | 沙纹（R 高度、G 显示份额、B ripk）/ 转过的法线 / 只看月光加的那些 |

**2. 主光在日落时交给月亮（`gorge.moon_key_el` [3, 0.5]）**
- 原来：只要太阳仰角 > 0 且强度 > 0.05 就用太阳当唯一的主光。sink（t 0.76）太阳仰角 0.67°、强度 1.0、颜色橙，所以 sink 左边的沙坡是暖棕红色（差距 4 的原因，不是曝光或色彩键，也不是材质）。
- 现在：太阳仰角低于 3° 时开始交接，先把太阳淡到 0，再把月亮从 0 拉上来（中间不转向，影子不甩）；低于 0.5° 全是月亮。只影响 t ≥ 0.70（仰角 3.2°）以后。

**3. 夜岩壁（`Lulu/GorgeRock`，按 `_GorgeNight.y`）**
- 白线是什么：**是「岩台上的落沙」**（`_Sand`，按地层凸起处转过的法线 nb.y 判断「朝上」），每一层的唇都朝上，于是每层画一条沙色的线，夜里沙色比岩面亮，就是一道道白线（`_Sand` 0 时白线全没了，`Logs/gorgeshot_105`）。
- `_NightStrata` (0.4, 0.1, 0.35, 0.1)：全夜时保留多少 x 地层色带、y 层顶的线、z 凸起（唇受光）、w 岩台落沙。
- `_NightLift` (0.8, 0.3)：x 朝下的面像竖直面一样看天（见下），y 折线处的平滑法线带保留多少。
- **mouth 左边的黑色破面**：不是法线错，也不是遮蔽、峡谷遮天或地层凸起（`_Debug` 2 / 13 / 14、`_StrataBump` 0 一一排除，`Logs/gorgeshot_107`–`111`）。那是绕过山肩以后的墙，三角形真的朝下、背着月亮（逐角法线约 (0.78, −0.36, −0.1)），白天有暖反弹和天光，夜里天光只给朝上的面，就成了黑块；上面的白斜线是折线带用了朝上的平滑法线。现在夜里朝下的面按竖直面取天光（`_NightLift.x`），折线带减到 0.3：成了深蓝的大块面，比周围还暗一档。

**4. 远景、云、月晕**
- **白天的远峰退场就退场**（`Lulu/GorgeFar`）：原来 day_layers_k 到 0 时远峰被「推进空气」，画成一块空气色的平面，sink 缺口里那块灰紫的三角平面就是它，挡住了后面的夜沙脊和云。现在退到 0.35 以下时颜色转向它背后天空的颜色，到 0 时不画（ForwardLit 和 DepthOnly 都 discard）。白天各站 vis = 1，不变。
- **月晕**在天空着色器里（`gorge.moon_glow` [0.6, 7, 0.9] = SC_MOON_GLOW 的不透明度、半径度数、亮度；`gorge.moon_glow_colour` sRGB (0.62, 0.72, 1)），exp(−4 (角/半径)²)，× night_layers_k。旧的暖色 halo 卡片默认藏起（`gorge.night_halo_card` 0）。
- **鞍部的月光雾**（nbank 卡片）：原来是旧的软云堆、用太阳（sink 是暖色）照，是缺口里一块紫色板；现在用 Blender 的形（和 gbank 一样薄、羽化）和颜色 `_NMistCol` × `_NMistK`（SC_NMIST_COLOUR × SC_NMIST_K 0.14）。
- **夜里的云堆**（`sc_vheap_0..2`，卡片 kind 6「vheap」）：Blender 的体积云 SC_VCLOUD_HEAPS（方位、距离、底高、宽、高，相对 sink 机位）画成卡片。形：一个宽的半椭圆底堆加 6 个圆顶（`GorgeCard.MakeMass` 的 kind 6 分支），每点有深度和法线（各圆顶之间软最大，没有接缝）；光：云自己的主光 `gorge.heap_key` [-70, 40, 1]（SC_VCLOUD_KEY，左上受光、右下背光）；朝月一侧的边缘一圈银边（月亮在云后）；里面软的团块；边缘薄、透出天空。随 SC_NIGHT_T 淡入。
  - 卡片材质 `mat.gorge_card.*`：`_HeapLit`（SC_VCLOUD_LIT）× `_HeapLitK` 0.55，`_HeapBody`（SC_NCLOUD_BODY）× `_HeapBodyK` 1.6，`_HeapRim`（SC_NCLOUD_RIM）、`_HeapRimK` (1.2, 0.18, 0.35, 0.5)：银边强度、宽、绕多远、最边缘剩多少不透明，`_HeapShape` (0.07, 0.25, 0.09, 0.06)：边的软、团块的明暗、团块大小、轮廓的起伏，`_HeapForm` (0.5, 0.75, 0.6, 0.12)：底堆高、圆顶扁度、光的包裹、轮廓的扭，`_HeapAir` 0.3。
  - 位置和大小不重建就能调：`gorge.heap_size` [1, 1]（宽、高倍数）、`gorge.heap_lift` [0, 0]（抬高米数、绕 sink 机位转的度数）、`gorge.night_heaps` 1。
- `gorge.night_cards_hold` 1：夜里的卡片（雾、云堆）从 sink 一直留到 mouth（Blender 只在 sink 有，mouth 什么都没有）。

**检查**（2026-11-25，1376×768）
- 出包 0 错；EditMode 35/35。
- 帧时间（`-gorgeperf Logs/perf_night.txt`，第二段稳态）：sink 6.4 ms（关夜沙 5.0，关云堆 6.4），mouth 4.7（关夜沙 4.0）。
- 白天三站：同一个包前后两次（`gorgeshot_117`、`_119`）shallows 平均差 0.05/255、dry 0.004/255（pool 每次跑本来就动，0.97）。和 `gorgeshot_103` 比：pool 0.11/255，**shallows 5.4、dry 10.9/255**：差在墙上的投影和 dry 左边沙丘上的雾，不是这次的改动（夜里的每一项权重在这三站的 t 都是 0；重建后的 `40_Gorge.unity` 和 HEAD 除了 3 张云堆卡片完全一样，材质只多了新属性）。103 是 17:24 拍的，比 HEAD 的 f201665（17:27）早，推断是那一次提交前后的差别，没有用 HEAD 的包重拍验证。
- 截图：`Logs/gorgeshot_118/sink.png`、`mouth.png`（最后一版）；调参文件 `Tools/gorge/gorge_tune_night.json`（`gorge_tune.json` 的拷贝加夜里的几行）。

**没做的 / 还差的**
- 夜沙脊（`night_ridge_*`）的形和颜色没动（mouth 的那道近沙脊顶上有一条亮线，是 `GROUND_RIM` 以外的东西，没查）。
- 云堆是卡片，不是体积：形是程序的圆顶，不是 Blender 那几团；sink 里它们大半被两侧的墙挡住，比 Blender 小，要靠 `gorge.heap_size` / `heap_lift` 调。
- 光泽（SAND_SHINE）在 mouth 是月亮正下方的一道竖带，边比 Blender 硬；`_NSMaster.x` 压到了 0.4。
- 走路时 t 0.70–0.76 主光从太阳交给月亮，中间几秒没有主光（只有天光和补光），没在连续走的时候看过。

## 9. 重新导出

改了 `scene_gorge.py` / `scenery_kit.py` / `lotus_kit.py` 的 LOOK 以后，按开头的命令重跑导出（会覆盖同名文件），再跑一次检查脚本，看 `_readback.json` 的 `_compare_with_export` 是否全 ok。导出不改场景，也不影响默认的渲染路径（不带 `--export` 时 `scene_gorge.py` 和以前完全一样）。
