# 交接文档（2026-11-11）

写给接手的 Claude Code CLI。读完这份，再读 `CLAUDE.md`（规则）和 `Docs/PROGRESS.md` 顶上的几段（细节），就可以开工。

这份文档里凡是我没有亲自验证的，都写了「未验证」。

---

## 1. 现在在哪

- 分支 `cli/build`，工作区干净，已推送。最后一次提交 `03534e0`（河按 Roma 第三次意见重做）。
- tag 只有 `m1`、`m2`。PR #6（`cli/build` → `main`）开着，**正文从第十批以后没更新过**。
- `Docs/PROGRESS.md` 第一行是 `IN_PROGRESS …`，写交接文档时已改成当前状态。
- 提交截止：2026-12-10 23:59（美东）。

**2026-11-12 补充：Roma 让先回到第一幕，画风改成绘本式厚涂（说明在 `Docs/art/reference/target_dawn_brief.txt`）。第一步做完了，等他看，细节在 `Docs/PROGRESS.md` 最上面一段和 DECISIONS_LOG 44。下面关于荒原「通过」的描述指的是 11 日的金色版，现在它只是第一幕的后半段。**

**正在等的一件事：Roma 还没看河的最新一版**（提交 `03534e0`）。他的上一句话是让我写交接文档，没有对这一版给意见。

---

## 2. 工作方式变了：不再是整夜无人值守

`CLAUDE.md` §8 和 `Tools/cli/kickoff.md` 写的是「整夜跑、不要停下来等人」。那是最初的做法。**从 Roma 第二次看画面起，实际做法是下面这样**，他在场、逐个场景看：

1. 一次只做一个场景。
2. Roma 给目标图（放在 `Docs/art/reference/target_*.png`），我对着目标图做。
3. 先做氛围（光、空气、颜色、水、地面），再做资产。
4. 做完一步就出包、截图、告诉他，等他说话再做下一步。
5. 他认可了才进下一个场景。

`CLAUDE.md` 里「绝对不做」的那几条（§8 末尾）和 Git 规则（§7）照旧有效。

Roma 对画面的要求，按他说话的先后：

| 时间 | 他说的 | 结果 |
| --- | --- | --- |
| 第一次看 | 没有《风之旅人》的感觉，没有层次，不好看；让我看他的 Blender 场景 `../blender_river/lotus_river.blend`（仓库外，只读） | 写了 `Docs/art/LOOK_STUDY.md`，重做了光影 |
| 第二次看 | 「很糟糕」；美术要做到极限；给了参考视频 `../../01_source/reference-for-claude/art-reference.mp4`（仓库外，只读）；给「最大的自由度」，叙事和美术方向冲突时可以改叙事 | 写了 `Docs/art/ART_DIRECTION.md` 和 12 张概念图 |
| 看概念图 | 「非常糟糕」；改成一次一个场景、对着他给的目标图做 | 概念图作废，只留下「每个场景一个色系」这一条 |
| 荒漠 | 「OK 这个过了，后面我们再回来添加细节」 | **通过** |
| 河：清水 | 「看起来还可以，我很想看看加了层次是什么感觉」 | 继续 |
| 河：层次 | 「没问题，继续」 | 继续 |
| 河：水下的东西 | 「总体来说还是没有达到我预期的效果」，四点意见（见 §4） | 重做了，**他还没看** |

他的意见我存成了三条记忆（`C:\Users\romal\.claude-work\projects\D--harvard-ADV-9672-w12-lulu-04-script-lulu\memory\`），新会话会自动读到索引。

---

## 3. 各场景的状态

| 场景 | 状态 | 说明 |
| --- | --- | --- |
| 荒原（第一章） | **Roma 通过**，细节以后回来加 | 只有氛围，没有草石资产（故意的）。目标图 `target_desert.png` |
| 坡顶到图书馆 | 没按新做法做过 | 坡顶附近能看到旧图书馆的灰墙和柏树剪影 |
| 图书馆（第二章） | 没按新做法做过 | 第十三批加过柏树排、深色书架；地面仍然偏白，原因没查清 |
| 河（第三章） | **进行中，等 Roma 看** | 见 §4 |
| 塔脚盘面、音乐厅（第四章） | 没按新做法做过 | 上岸处有一条深青色的带子，水面上有方块状亮斑 |
| 塔、塔顶（第五章） | 没按新做法做过 | |
| 尾声 | 没按新做法做过 | |

---

## 4. 河：做到哪了

目标图（`Docs/art/reference/`）：`target_river_1_painting.png`、`_2_giant_leaves.png`、`_3_canopy.png`（巨大荷叶下的层次和透光）、`_4_clear_water.png`（清澈见底的水）、`_5_bank.png`（岸：泥、石、草、水互相渗进去）。

Roma 对河的要求：非常有层次感；水清澈见底，能看到鱼、石子、隐约的水草和苔藓；颜色仍然像《风之旅人》那样克制，不要太复杂。

### 他最近一次的四点意见（DECISIONS_LOG 43）

1. 水下应该是贴图。玩家进不去的地方不必都用 3D 模型。
2. 浮叶和鱼要铺开（populated），不要成团。
3. 两岸太等距。要有宽有窄，旁边有的是石头、有的是泥土或草，草和陆地的边界要很模糊。
4. 上岸前是一长条直通塔，不好看。应该弯弯曲曲，像摸索进一个后花园。

### 我按这四点做了什么（提交 `03534e0`）

- **`Assets/Lulu/Shaders/LuluRiverGround.shader`**（`Lulu/RiverGround`，材质 `Assets/Lulu/Art/Materials/river_ground.mat`）：一张按世界坐标、按相对水面的高度画出来的地面，用在 `river_valley` 这一个网格上。水下是沙、成片的平石、散石子、两种绿的苔藓；水线处不画线；水上由慢噪声决定这段岸是石、泥还是草。
- **`Assets/Lulu/Scripts/Core/RiverCourse.cs`**：河的形状都在这一个文件里。
  - `SideWidth(z, side)`：两岸各有自己的线。`HalfWidth(z)` 是两岸里近的那一边。
  - `At(z, u)`：按 u（−1 左岸水线，+1 右岸水线）取河面上的点，港湾里也能撒到东西。
  - `GroundHeight`：岸坡 1.3 到 7.5 米不等，岸后的地面起伏。
  - `CenterX`：全程蜿蜒，到 `PoolZ`（1620）才直。河的后半段宽约 12 米，最后放宽到 25 米接盘面。
  - 码头（z < 500）和水池（z > 1620）保持原来的规则形状，因为闸门、栈桥、盘面是按那个形状建的。
- **`Assets/Lulu/Scripts/Chapters/RiverLife.cs`**：河里所有成批画的东西（GPU instancing，不是 GameObject）。浮叶、鱼、水草改成全河面铺开；3D 石头只留大的；草丛长进浅水。
- **`SceneBuilder.BuildRiver`**：后半段两岸种柏树（`GardenTrees`，约 500 棵，是 Prefab 实例）；河谷两边的墙改成深绿。
- 船可以划进港湾（`Boat.cs` 按所在一侧的宽度限位）。

### 之前几步留下的（都还在）

- `Lulu/Water`（`LuluWater.shader`）：真的透明的水。读管线的深度图和不透明贴图。
- **`ProjectSetup` 里把渲染器的 `copyDepthMode` 设成 `AfterOpaques`。** Unity 6 默认是 `AfterTransparents`，那样水读不到深度，会变成一张不透明的面。我为这个错判过三版。
- 荷叶第三版（`Tools/blender/river/lotus_leaf.py`，五种变体），分三层高度。
- 浮叶、水草、河石、鱼的模型；船加了高过水面的底板（`boat.py` 的 `floorboards`）。

### 我自己看到的问题（Roma 还没说）

- 河床的石头是规则的多边形格子，还有点像铺地。
- 「后花园」现在只是弯河加柏树，没有花园本身的东西。
- 开阔段的花在太阳下过曝（白底橘边）；岸上石头的几段偏白。
- 鱼在截图里是深色短条，认不出是鱼。动态我看不到。
- 斜光柱加了，截图里看不出来。
- 岸上的苔藓包还是光滑的大圆包。
- 河的帧率 195（做水之前约 270）。
- 手动划进港湾、过弯的手感，自动漂流段在弯道上的感觉：**未验证**，只有自动通关走通了。
- `plant_bed_moss`、`_b` 两个模型现在闲置。

### 一件要让 Roma 知道的事

第 4 点改了叙事里「飞驰冲向塔」那一段的空间：原来是 25 米宽的直河，塔一直在正前方。现在是弯河，塔只从树顶上露出来。这是他直接要求的，但叙事文档（`Docs/source/Lulu_Final_Narrative.md`，不归我们改）还是旧的。

---

## 5. 每一步怎么验证

每条 Bash 命令单独跑，不要用 `;`、`&&`、`|`、`$(...)`（`.claude/settings.json` 的白名单会整条拒绝）。

| 做什么 | 命令 | 看什么 |
| --- | --- | --- |
| 生成模型 | `python Tools/build_assets.py <id> …` | 每行 `ok`；预览图在 `Logs/previews/<id>_v1_sheet.png` |
| 导入模型 | `bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.AssetTool.Sync -logFile Logs/assets.log` | 没有 `error CS` |
| 测试 | `bash Tools/cli/unity.sh -runTests -testPlatform EditMode -testResults Logs/tests.xml -logFile Logs/tests.log` | `Logs/tests.xml` 第二行 `result="Passed"`，现在是 15/15 |
| 重建场景 | `bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.SceneBuilder.BuildAll -logFile Logs/scenes.log` | `[Lulu] all scenes built` |
| 出包 | `bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.BuildTools.BuildGame -logFile Logs/build.log` | `[Lulu] build … 0 errors` |
| 自动通关 | `Builds/Lulu/Lulu.exe -autopilot "Logs/run_<名字>" -autopilot-speed 4 -autopilot-novsync [-chapter 3]` | `autopilot.log` 里搜 `STUCK`、`ERROR`、`Exception`、`-> Fail`、`route complete`、`fps` |

- 自动通关全程约 6 分钟，从第三章起约 4 分钟。放后台跑。
- 只改着色器或运行时脚本：直接出包。改了 `SceneBuilder`、`RiverCourse` 或材质参数：先重建场景再出包。
- 新增 `.cs` 文件后第一次编译可能报一条过时的 `error CS0103`，再跑一次就好。
- 截图在 `Logs/run_<名字>/*.png`，每张都要用 Read 打开看。要留给 Roma 的复制到 `Docs/shots/<场景>/`。
- 提交：`git add -A`，提交信息写进 `Logs/commit_msg.txt`，`git commit -q -F Logs/commit_msg.txt`，`git fsck --no-dangling`，`git push origin cli/build`。提交信息结尾按会话里的署名要求写。

**最后一次完整跑五章的自动通关是 `Logs/run_20261111_river7`（河第二步）。之后三次都是从第三章起跑的，荒原和图书馆没重跑。**

---

## 6. 这台机器的坑

- **git 会写坏对象。** Unity 退出后的几分钟里，默认压缩的 git 写出的场景文件对象有一到两成是坏的。原因没完全查清（DECISIONS_LOG 36）。规避办法已经设好：`git config --local core.compression 0`，我刚确认过还在。**每次提交后跑 `git fsck --no-dangling`。** 想撤掉：`git config --local --unset core.compression`。
- **Roma 故意用 Intel XTU 把 CPU 降频了**（不降会蓝屏）。不要建议他恢复。
- Unity 编辑器开着这个工程时，batchmode 会因为工程锁失败。
- 仓库外有一个我留下的文件 `C:\Logs\previews\ref_lotus_river_camera.png`。按规则我不删仓库外的文件，留给 Roma。

---

## 7. 文档哪些是新的，哪些过时了

| 文件 | 状态 |
| --- | --- |
| `Docs/PROGRESS.md` | 第一行和顶上几段是新的；越往下越旧 |
| `Docs/DECISIONS_LOG.md` | 新的，到第 43 条。我的每个决定和「想改回来动哪里」都在这里 |
| `Docs/art/ASSETS.md` | 自动表是新的（56 个资产）；手写表这一轮补过 |
| `Docs/art/ART_DIRECTION.md` | **被 Roma 否了**。里面的四处叙事改动和「聆听」交互提案是否还算数，没问过他 |
| `Docs/art/concepts/round1/` | 作废 |
| `Docs/art/STYLE.md`、`LOOK_STUDY.md` | 早于 Roma 的目标图。和目标图冲突时以目标图为准（这是我的判断，Roma 没明说） |
| `Docs/MORNING.md`、各章 `*_flow.jpg` 联系表、试玩包 zip | 过时 |
| `Docs/TECH_PLAN.md` §3 | 河的 Z 范围没变，但「970 以后是直河」的描述过时了 |
| PR #6 正文 | 过时 |
| `Docs/DECISIONS.md`、`Docs/source/*` | Roma 的，不改 |

---

## 8. 留给 Roma 决定的事

- 河的最新一版对不对（最急）。
- 时长：自动通关约 24 分钟，目标 38 分钟。
- 片尾名单的写法。
- `Docs/PLAYTEST_ASKS.md` 里的试玩问题。
- `ART_DIRECTION.md` 里的叙事改动和「聆听」交互是否保留。
- 仓库外的那个文件删不删。
- M3、M4 里程碑和 tag：改成逐场景做以后，里程碑怎么算没和他对过。

---

## 9. 接手后建议的第一步

1. 问 Roma 河的最新一版怎么样。截图在 `Docs/shots/river/h_game_painted_bed.png`、`i_game_garden.png`、`j_game_garden_bank.png`，或让他运行 `Builds/Lulu/Lulu.exe`（`Builds/` 不进 Git；如果不在，先出包）。
2. 按他的话改。如果他认可方向，我原本打算接着做的是：让河床的石头更像石头；给后花园段加花园自己的东西；然后回到我原计划的第四步（花和船）。
3. 河通过以后，下一个场景由 Roma 定，并等他给目标图。
4. 找个时间跑一次完整的五章自动通关，更新 PR #6 正文。
