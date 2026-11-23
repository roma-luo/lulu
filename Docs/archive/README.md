# archive · 已经不用的文档

这里的东西只留作记录，**不要按它们做事**。现行的规则在仓库根目录的 `CLAUDE.md`。

| 文件 | 是什么 | 为什么归档 | 还有用的内容去了哪 |
| --- | --- | --- | --- |
| `HANDOVER_2026-11-11.md` | 11 月 11 日写给下一个会话的交接文档 | 工作方式、做模型的方法都变了 | Roma 的画面意见 → `Docs/art/TASTE.md`；机器的坑、验证命令 → `CLAUDE.md` §2、§3、§7；各场景状态 → `Docs/PROGRESS.md`「现状」 |
| `MORNING_2026-11-11.md` | 整夜运行后的早报 | 整夜运行的做法不再是常态，内容已过时 | 无 |
| `ART_DIRECTION.md` | 11 月 11 日定的美术方向（每章一个色系、四处叙事改动、「聆听」交互提案） | Roma 否了由它出的概念图 | 「一个场景一个色系」→ `Docs/art/TASTE.md`、`Docs/art/STYLE.md` 第 4 节。四处叙事改动和「聆听」提案没有被采纳，也没有被明确否掉，要用先问 Roma |
| `concepts/round1/` | 12 张概念图和提示词 | Roma：「非常糟糕」 | 作为反例保留。新的出图写法在 `Docs/art/PROMPT_KIT.md` |
| `shots_2026-11-11/` | 11 月 11 日各章的联系表、评语（`FLOW_NOTES.md`）和五张定调画面（`keyframes/`） | 画面全部换过，2026-11-14 清理 `Docs/shots/` 时移过来 | `LOOK_STUDY.md` 还引用 `keyframes/NOTES.md` |

代码注释和旧的 `PROGRESS.md` 段落里还会提到 `Docs/HANDOVER.md`、`Docs/art/ART_DIRECTION.md`、`Docs/MORNING.md`，指的就是这里的文件。
`Tools/cli/kickoff.md`、`resume.md`、`run_overnight.*` 是整夜无人值守用的脚本，没有归档，因为 Roma 明说要整夜跑的时候还会用到；用之前先对照 `CLAUDE.md` 更新它们。
