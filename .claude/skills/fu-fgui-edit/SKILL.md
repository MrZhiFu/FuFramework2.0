---
name: fu-fgui-edit
description: FairyGUI 界面与插件的编辑操作流：改组件 → 发布 → 代码生成 → Unity 侧验证。用户在 FairyGUIProject 下改界面包、增删组件、调整绑定、或修改 FGUI 编辑器插件时使用。约束细则见 rules/ui/fgui-workflow.md。
---

# FairyGUI 编辑流程

约束细则以 `rules/ui/fgui-workflow.md` 为准，本技能只讲**操作顺序**。

## 1. 动手前

- **查 API 签名**：`Tools/FairyGUI-Editor-master/plugin/LuaAPI/<类型>.lua`（类型清单以该目录实况为准）；全量 TS 版在同目录 `../TsAPI/editor.d.ts`。
  编辑器本体是 IL2CPP 打包，没有托管 DLL 可查；网络文档常受限。
- 读 `rules/ui/fgui-workflow.md` 与 `.claude/memory/traps-ui.md`，确认不踩已知坑。
- **改动前快照**　将涉及包的 `package.xml`、资源 ID 与窗口和组件名的对应关系、输出目录清单、生成及手写代码（含分部文件）和配套 `.meta` 备份到 `Unity/.unity/<任务目录>/`。区分暂存区与工作区，保留未跟踪内容。
- 接手已发布工程时，先备份当前现场，再结合可用快照、版本历史、现有资源和引用重建变化。不能用 `HEAD` 代替未提交的现场。

## 2. 改界面包

| 动作 | 注意 |
|---|---|
| 改已有组件/控件 | 发布即生效 |
| **新增组件 XML** | 编辑器**不会自动导入**——必须重开工程确认资源库出现该组件，否则发布产物缺资源（表现为列表取默认项时空引用，不返回 null） |
| 改绑定的 L10n key | 写在组件 customData 的 `L10n:` 段 |
| 需要事件接线 | 落在**手写层**（Gen 层只生成首次骨架）；事件白名单在 `FairyGUIProject/plugins/CSharpCodeGen/Src/GenCommon.lua` 的 `COMP_EVENT_CONFIG` |
| 纯展示组件（如图片） | 不在白名单内，不生成事件 |

## 3. 发布（命令行，全自动）

```bash
bash .claude/fu-fgui-publish.sh              # 全部包
bash .claude/fu-fgui-publish.sh Login Login  # 指定包（可多个）
```

脚本会自动拉起或复用 FairyGUI 编辑器、等工程就绪、发布、校验产物（FGUI 魔数 + mtime）。仅在成功后请求本次启动的实例正常关闭。若出现保存提示或保留实例的警告，报告给用户并保持窗口打开。

只读查询（连编辑器都不用开）：

```bash
FairyGUIProject/fairygui-cli.exe components read Login WinLogin     # 读组件 XML
FairyGUIProject/fairygui-cli.exe packages list
FairyGUIProject/fairygui-cli.exe resources list Login
```

## 4. 发布后业务处理与验证

单独在编辑器发布不会启动 AI。插件清理失效的生成文件及对应 `.meta`，保留手写文件并记录路径。AI 执行发布或接手发布结果时，必须在编译前逐项处理。

1. **核对**　对照发布日志、前后包清单、磁盘文件和 Git 差异，检查失去生成配对的手写文件、未跟踪文件、遗留分部和引用。即使编译无报错也要核对。
2. **迁移**　例如 Login 包的 `CompPlayerListItem` 同包改名后仍对应 `ui://f011l0h9i3dbs9n`，结合控件、事件、注册和调用入口确认去向。替换、合并或拆分时，逐项将有效逻辑合入新手写骨架，更新注册与调用方，避免重复绑定或覆盖本地修改。按 Unity 资产身份处理 `.meta`，同一资产改名或移动时保留原 GUID。
3. **删除或澄清**　确认功能废弃或有效逻辑已迁完、依赖已处理且无未解释的本地修改后，由 AI 删除失效手写代码及对应 `.meta`。名称消失或编译报错均不足以判定废弃。去向不明或存在多个合理目标时，保留现场，列出具体证据和候选项向用户确认。

### 验收

子代理负责产物检查和插件隔离自测，向主会话提供证据与待验项。以下 Unity 编译、运行时和截图验收由主会话执行。

1. **复核**　逐项记录处置结果与证据，检查生成产物、旧引用及遗留清单。待确认项不得标为完成。
2. **编译**　执行 `bash .claude/fu-unity-compile.sh`。AI 负责修复发布引起的错误并复编至零错误。
3. **运行时验收**：`play_game` → `eval_csharp` 查 FGUI 层级、点按钮、拖拽（见 `rules/tooling/unity-cli.md` 的 FairyGUI 自动化段）。
4. **截图验收（必做）**：按 `rules/tooling/unity-cli.md` 的「界面截图验收」，至少截默认态 + 一个能触发本次改动的边界态；真机相关改动按 canonical 规则的最低设备矩阵用 `adb exec-out screencap`。截图路径与状态说明写入报告。

## 5. 插件开发

- 插件源码：`FairyGUIProject/plugins/`（含 `MCPBridge`）
- 改完插件后用新实例加载，按 `.claude/rules/ui/fgui-workflow.md` 的「插件隔离自测」验证。不得关闭用户实例，报告未覆盖的交互或视觉项。
- 面板源在 `Tools/FairyGUI-Editor-master/plugin/CustomInspector/UIProject/assets/` 时，注意同步

## 边界

- 发布引起的业务迁移、删除、编译修复和行为验证由 AI 在当前流程内完成，不另起开发流程。
- 独立新增业务需求按项目技能选型处理。已有开发流程时遵循流程互斥规则。
