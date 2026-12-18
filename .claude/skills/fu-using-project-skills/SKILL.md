---
name: fu-using-project-skills
description: 会话开始时的元技能——建立"动手前先查项目技能"的纪律。任何回应（包括澄清提问）之前先检查有没有适用的项目技能。
---

<SUBAGENT-STOP>
如果你是被派来执行某个具体任务的子代理，跳过本技能。
</SUBAGENT-STOP>

## 查阅与启动

先查阅可能相关的技能，包括澄清、探索、写计划和改代码前。阅读技能判断适用性不启动流程。项目工作流使用 `fu-*` 技能，遵守宿主指令、用户要求和项目规则。

- 允许自动启动的技能，确认适用后执行。
- 标有 `disable-model-invocation: true` 的技能必须由用户显式选择。Claude Code 使用宿主的斜杠命令。Codex 由用户在对话中点名技能或明确接受已指明的目标流程，再读取对应 `SKILL.md` 执行。未选择时只推荐、等待选择，不替用户调用。
- 例如从轻量流程升级时，先说明剩余工作与升级原因。Codex 中用户回复「放弃轻量流程并切换到 fu-develop-standard」即可，不要求输入 Claude Code 命令。

## 流程互斥

同一时间只允许一个 `fu-develop-*` 流程在走。任何来源（用户或模型）在一个流程未走完时启动另一个（或重复启动同一个）：

1. 先停止，不继续执行任何一套指令
2. 列出原流程已完成 / 未完成的阶段
3. 询问用户：继续原流程 / 明确放弃并切换 / 中止

用户明确要求"放弃并切换"后才进入新流程；**禁止静默混用两套指令**。用户指令永远优先，本规则只负责把冲突摆到桌面上。

## 技能选型

| 场景 | 技能 |
|---|---|
| 小需求 / 小 Bug（≤3 文件、单层、逻辑明确） | `fu-develop-quick` |
| 中等任务（需求基本清晰，不需要完整文档流） | `fu-develop-standard` |
| 全新功能 / 大型任务 | `fu-develop-full` |
| FairyGUI 界面与插件 | `fu-fgui-edit` |
| 需要驱动 Unity Editor | `fu-unity-cli-usage` |
| 真机（Android）上跑 C# 探针 | `fu-device-probe` |
| 出 Debug / 开发版（Development）包 | `fu-build-debug` |
| 装机到真机/模拟器验证（包已打出） | `fu-device-verify` |
| 正式包构建 / 上传 / 发布 / 灰度 / 回滚 / Jenkins | `fu-build-release` |
| 性能排查（掉帧/卡顿/发热/GPU/draw call） | `fu-perf-analyzer` |
| 配置表（Luban） | `fu-config-edit` |
| 提交前同步文档与知识 | `fu-doc-sync` |
| 代码评审自查 | `fu-code-review` |
| 域级存量代码审计（接手前摸底） | `fu-domain-audit` |
| 把发现的规律沉淀成规则/踩坑 | `fu-rules-from-review` |

边界模糊时**宁可走重一档**。

## 反合理化

| 想法 | 事实 |
|---|---|
| "这个问题很简单，不用查技能" | 问题即任务。先查。 |
| "我很熟这个系统" | 熟悉提高设计质量，不是跳过流程的理由。 |
| "用户说直接开始" | "开始"不等于跳过澄清与方案确认。 |
| "我知道技能里写了什么" | 技能会演进。读当前版本。 |
| "这只是个小改动" | 小改动也会踩到准入三问里的坑。先查 traps。 |

## 落地后检查清单

- 改完 `.cs` → `bash .claude/fu-unity-compile.sh`
- 涉及配置表改动（包括脚本批量改表），主会话在上述命令末尾追加 `--config`，两端生成和编译均须成功。
- 提交前 → 列清单问用户确认（见 `rules/coding/git-conventions.md`）
- 踩到新坑 → 按 `.claude/memory/traps-authoring.md` 的准入三问决定是否入库
