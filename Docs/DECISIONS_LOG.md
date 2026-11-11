# DECISIONS_LOG · CLI 自己做的决定

`Docs/DECISIONS.md` 是 Roma 的，这里是 CLI 按 CLAUDE.md §8 自己定的。每条：日期、问题、选了什么、为什么、想改回来动哪里。Roma 不同意哪一条，写进 DECISIONS.md，下一次会话会先处理。

| # | 日期 | 问题 | 选了什么 | 为什么 | 想改回来动哪里 |
| --- | --- | --- | --- | --- | --- |
| 1 | 2026-11-11 | 河：叙事写「约 1.2 公里、宽约 25 米、笔直通向白塔、两岸 2–3 米的高花」，DECISIONS 写「短而弯的溪流，被 4–6 米的大荷叶封顶，看不到塔」 | 按 DECISIONS。Z 范围不动（470–1680，TECH_PLAN §3 是架构不变量）。划船段（前约 500 米水路）改成在 X 方向来回弯的窄溪，宽约 8–10 米，荷叶封顶；飞驰段逐渐放宽到约 25 米、荷叶渐稀。「两岸的高花」换成荷花、荷叶和香蒲；风来时弯腰的是它们 | DECISIONS 优先。「短」按「看起来短」处理：弯道和荷叶挡住视线，一次只看得到几十米；水路长度留着，否则划船段到不了叙事的 3.5 分钟 | `SceneBuilder.BuildRiver` 里的河道中心线函数和宽度；`RiverLife` |
| 2 | 2026-11-11 | 叙事「每个空间都看得见塔」对河的前半段不成立 | 按 DECISIONS：划船段不保证看得见塔。引路靠水流方向、鱼、小狗的耳朵和漏下来的光 | DECISIONS 明说这是有意的例外 | 同上 |
| 3 | 2026-11-11 | 塔脚：叙事、TECH_PLAN 和代码都是「四根巨柱」，DECISIONS 是「一整圈约 16 根细高白柱、穹顶、浅水盘面」 | 按 DECISIONS：16 根。Boot 里常驻的远景塔一起改，这样从荒原看过去和走到脚下是同一个东西 | DECISIONS 优先 | `SceneBuilder.BuildTower` 的柱数和半径 |
| 4 | 2026-11-11 | 第四章「身后的河谷被高墙隔绝」和 `LULU-tower.jpg`（水和荷叶漫上盘面，柱间是蓝天白云）怎么并存 | 两个都留，分先后：进场那一眼按参考图，没有墙；Lulu 走进音乐厅、八音盒清楚起来以后，身后的墙才慢慢升起来，把河谷关在外面 | 进场是 STYLE 的定调画面 4，要和参考图对得上；「隔绝」是这一章压迫感的一部分，叙事原文也在，放在吸走开始之前效果更好 | `Chapter4Hall.RaiseWall` 的触发时机 |
| 5 | 2026-11-11 | 调音方式：叙事正文是 A 和 C 两个原型，代码默认 A 而且读每台机器上次在实验室选的方式，DECISIONS 定了 F + A | F + A 写成第五个方式 `FA_CloseTune`，在代码里设为默认，正式游戏不再读 PlayerPrefs；A、C、F、H 留在实验室里（数字键 1–5 切换） | DECISIONS 优先；它写明「其他方式保留在实验室里」 | `CalibrationManager.DefaultMethod` |
| 6 | 2026-11-11 | F + A 的失败规则：叙事 0.4 的 A 是「偏离累计约 6 秒」，DECISIONS 只写「合得太快，声音从指缝挤出去」 | 只保留「挤出去」一种：合拢太快，或者没对上节拍时硬往里合。没对上时声音会胀大、把手顶开，不计时、不失败。移动声源离开约 3 米滑走照旧 | DECISIONS 说的就是这一种；一个失败原因比两个好懂（§10 不惩罚）；「顶开」本身就在告诉玩家还没对上 | `MethodCloseTune` 里的 `squeeze` 判定；阈值在 `Tuning` 资产 |
| 7 | 2026-11-11 | 多余的灰盒提示文字（调音时的一行操作说明、`Tab · Sound Book`）违反叙事 0.9 和 CLAUDE §4 | 正式游戏里关掉，只在实验室里可以打开 | 方式已经定了，代码注释里写的就是「定了以后永久关闭」。玩家不看字能不能懂，写进 PLAYTEST_ASKS | `CalibrationManager.GreyboxHints` |
| 8 | 2026-11-11 | Plan v4 的分工（Eva 做全部美术）和里程碑（11/22 音乐和人声进游戏）与 DECISIONS 不一致 | 按 DECISIONS：模型全部由 CLI 在 Blender 里做；这一轮不做音乐。Plan 的日期照旧用 | DECISIONS 优先 | — |
| 9 | 2026-11-11 | 片尾名单现在写「Eva — art, worlds, characters / Roma — engine, sound, systems」，和现在的实际分工不一样 | 不改，留给 Roma | 署名是人的事，不是 CLI 该定的 | `EpilogueScript.credits` |
| 10 | 2026-11-11 | CLAUDE §3 要跑 EditMode 测试，但工程里没有任何测试，也没有程序集定义 | 测试放在 `Assets/Lulu/Editor/Tests/`，用 Unity 自带的 Test Framework（manifest 里已有，不算新增 package）。不为此把游戏代码拆成 asmdef | 拆 asmdef 要改所有脚本的编译方式，风险大、收益小 | 删掉这个文件夹 |
| 11 | 2026-11-11 | CLAUDE §4「实体萤火虫同屏不超过约 500」，代码的缓冲区上限是 900 | 上限改成 500。现在实际最多一百多只，不影响画面 | 让不变量由代码保证，而不是靠运气 | `FireflySwarm.MaxEntities` |
