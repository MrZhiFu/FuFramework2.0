---
paths:
  - "{FairyGUIProject/**,**/UI/**}"
---

# FairyGUI 工作流

## 查 API 签名

编辑器本体是 IL2CPP 打包（无托管 DLL 可查），网络文档常受限。本地两处是权威：

- `Tools/FairyGUI-Editor-master/plugin/LuaAPI/`——每类型一个文件（813 个类型）
- `Tools/FairyGUI-Editor-master/plugin/TsAPI/editor.d.ts`——全量 TS 版

## 验证方式

- 插件在 FairyGUI 编辑器中运行。用 MCPBridge 验证可观察的插件行为（见下文「插件隔离自测」），仅将无法自动覆盖的交互或视觉判断交给用户。Unity 运行时验收由主会话另做。
- 产物验证用「发布后 `git diff` 对照」。

## 运行时截图验收

FGUI 运行时界面改动必须截图，完整范围与边界态选择见 `rules/tooling/unity-cli.md` 的「界面截图验收」。

- 编辑器验证：`play_game` → 打开目标界面 → Game 视图截图；至少覆盖默认态 + 一个能触发本次改动的边界态。
- 真机相关（适配、安全区、输入）：Development 包部署后按 canonical 规则的最低设备矩阵用 `adb exec-out screencap` 截图。
- 截图路径与状态说明写入验收报告；发布产物的 `*.Gen.cs` diff 不能替代运行时截图。

## 发布与查询：fairygui-cli（已接入）

CLI 与插件已随项目提供：`FairyGUIProject/fairygui-cli.exe` + `FairyGUIProject/plugins/MCPBridge/`（编辑器插件，通信目录在 `bridge/`，已 gitignore）。

**发布（全自动，推荐）**：

```bash
bash .claude/fu-fgui-publish.sh              # 发布全部包
bash .claude/fu-fgui-publish.sh Login Main   # 只发布指定包
bash .claude/fu-fgui-publish.sh --check      # 只自检编辑器链路
```

脚本会拉起或复用编辑器，等工程就绪后发布，待落盘稳定后自检产物（FGUI 魔数 + mtime）。成功收尾时核对本次启动的 PID、启动时间和 bridge 所有权，仅请求正常关闭。复用实例、失败现场和保存提示均保留。

**只读查询（不需要编辑器）**：

```bash
FairyGUIProject/fairygui-cli.exe packages list                    # 包列表
FairyGUIProject/fairygui-cli.exe resources list Login             # 包内资源
FairyGUIProject/fairygui-cli.exe components read Login WinLogin   # 读组件原始 XML
FairyGUIProject/fairygui-cli.exe components validate Login WinLogin
```

**编辑器内操作（需编辑器在线，脚本会自动拉起）**：

```bash
fairygui-cli editor open <包> <组件>      # 打开组件预览
fairygui-cli editor screenshot            # 编辑器/预览截图
fairygui-cli editor start-test <包> <组件> --device <设备>
```

**命令行约定**：

- **`--project` 默认取 exe 所在目录**——所以 `fairygui-cli.exe` 必须留在 `FairyGUIProject/` 下，挪走就找不到工程。
- **输出统一 JSON 走 stdout，错误走 stderr**——脚本里 `2>&1` 会把错误文本混进 JSON，判成败要 `grep '"error"'`，不能只看退出码。
- 命令表与参数以 `fairygui-cli <命令> --help` 为准（每个子命令都有专属帮助）；本文件不抄命令表，避免漂移。

**已知坑**：

- `fairygui-cli status` 的 `editor_process` 对 `Game.fairy` 恒报 down（它按特定窗口特征匹配），**但插件实际正常**——判断在线要用实际命令探测，不要依赖 `status.overall`。
- 同一工程开多个编辑器实例会互相抢 bridge 命令，发布结果不可信；脚本会检测并拒绝。
- 发布后插件内部状态若卡在 `previous publish still in progress`，重启编辑器即可清除。

## bridge 命令队列的可靠性契约

`bridge/` 是一次性文件队列：CLI 写 `commands/<id>.json`，插件轮询执行，写 `results/<id>.json`，再删命令文件。三条不变量由 `command_handler.lua` 的 `poll` 保证：

- **结果文件的存在性 = 「已执行」标记**：poll 见同名 `results/*.json` 已存在，只补删命令文件、**不重跑**（防崩溃/热重载后重复执行）。
- **结果文件原子写**：先落 `.tmp` 再 `File.Move`，CLI 不会读到写了一半的 JSON。
- **读失败 / JSON 解析失败都回 `status:"error"`**，不静默删命令（否则 CLI 白等到超时）。

排查队列问题前**别手动删 `results/`**：结果被清掉后，若同名命令文件还在，会被重新执行。自动清理周期是 10 分钟（`cleanupBridgeArtifacts`），这条保护的有效窗口同样是 10 分钟。

## 编辑器插件开发

改 / 扩展 `FairyGUIProject/plugins/` 下的插件（含 `MCPBridge`）时：

| 资源 | 位置 |
|---|---|
| **编辑器完整 API 签名**（813 个类型，每类一文件）| `Tools/FairyGUI-Editor-master/plugin/LuaAPI/` |
| 最小插件示例 | `Tools/FairyGUI-Editor-master/plugin/HelloWorld/`（`main.lua` + `package.json`）|
| 完整插件示例（自定义属性面板）| `Tools/FairyGUI-Editor-master/plugin/CustomInspector/` |
| TS 声明（全量）| `Tools/FairyGUI-Editor-master/plugin/TsAPI/editor.d.ts` |
| 编辑器自身界面工程 | `Tools/FairyGUI-Editor-master/ui/FairyGUI-Editor.fairy`（只有改编辑器 UI 才动）|

改完插件必须**重开 FairyGUI 编辑器**才加载新版；`fu-fgui-publish.sh` 拉起编辑器时自然用的是最新版。

### 插件隔离自测（编辑器内跑真实逻辑）

1. **记录基线**。在自测前记录 `git status --short -- FairyGUIProject/`，保留受影响文件（含 `package.xml`、未跟踪文件）的当前内容和暂存状态。若测试会写入用户正在编辑的包，使用独立工程副本。
2. **隔离执行**。优先用 MCPBridge 现有命令。若需临时改 `plugins/MCPBridge/src/command_handler.lua`，只在独立工程副本中加入固定测试入口。打开副本的 `Game.fairy`，核对 `bridge/bridge_owner` 与新实例 PID，用 `list_components` 确认就绪。无法确认目标时停止写入。
3. **验证与清理**。在本次新建的唯一路径（如 `__atlas_selftest__/<本次标识>/`）导入临时资源，执行生产逻辑并断言。无论成功或失败，仅清理本次创建的条目、文件和空目录。只逆向撤销本次临时补丁，对照基线核实原改动仍在。若出现并发修改或补丁冲突，保留现场并报告，禁止整文件回退。
4. **退出**。仅对可确认由本次启动且无未保存改动的实例请求正常关闭。用户实例、保存提示或关闭超时均保留窗口并报告，禁止强杀。

测试数据与包状态相关的坑（追加标记字节改 MD5、唯一临时文件名、包加载集合可能小于磁盘目录）见 `.claude/memory/traps-ui.md`。

## CSharpCodeGen 架构决策（已定案，勿反向）

- **`InitUIEvent` 归手写层**：首次生成自动填注册代码，之后开发自管。Gen 层 `ConstructFromXML` 保留调用（与 `OnInit` 同模式）。
  **不能放回 Gen 层**——存量手写 `WinXxx.cs` 的 `OnInit` 调用它，Gen 层条件生成会让新增控件静默漏接线。
- **事件白名单**在 `GenCommon.lua` 的 `COMP_EVENT_CONFIG`（数据驱动，加类型 = 加一行）。未收录类型（GImage 等纯展示）不生成事件。
- 包级开关：未勾选「为本包生成代码」（`publishSettings.genCode`）则跳过生成。
- 手写文件只在首次生成时创建，插件之后不覆盖、不删除。`CleanupOrphanedFiles` 仅在本包生成目录清理已失效的窗口和组件 `.Gen.cs` 及配套 `.meta`。清单读取失败时跳过清理。手写候选只记录路径。
- AI 执行发布或接手发布结果时，按 `fu-fgui-edit` 对照快照、日志和磁盘清单，主动迁移有效逻辑、更新引用，确认废弃后清理失效手写文件与配套 `.meta`。有歧义时保留现场并确认。AI 负责修复发布导致的编译问题并验证行为。
- **控制器 Set/Get 命名规则**（详见 `FairyGUIProject/plugins/CSharpCodeGen/README.md`）：控制器页名转方法遵循去重规则（如 `BtnCtrl` → `SetBtnCtrl`、`CtrlSelected` → `SetCtrlSelectedCtrl`），以实际生成产物为准，勿凭名字猜。
- **包依赖校验**：发布链要求被引用包必须在 Common 包或当前发布包内，发布前自动检查。
- **自定义组件/Loader 注册必须用构造委托，禁止 `typeof`**：`SetPackageItemExtension(X.URL, () => new X())`、`SetLoaderExtension(() => new CustomLoader())`；`Type` 重载已标 `[Obsolete("反射方法已废弃")]`，创建时走 `Activator`。注册模板在 `GenBinder.lua` 的 `GenBindMethod`，改模板后必须跑一次 `fu-fgui-publish.sh <包>` 验证生成产物幂等（`CustomCompBind.cs` 不应再出现 diff）。

## customData 约定（跨插件共用）

- **分段格式**：`段名:内容|段名:内容`（如 `L10n:common_ok|red_dot:Bag_Item`），各插件读写自己的段互不干扰。
- **写属性必须用 `docElement:SetProperty()`**——直接改 XML 属性会绕过撤销/重做栈（Ctrl+Z 失效或撤销错乱）。

## GetChild 不做索引化

**不要改 `GetChild(name)` 为 `GetChildAt(index)`**——层级调整会静默错位，收益纳秒级。百级子对象的巨型界面正解是**拆 Comp 组件**（项目已有 `CompXXX` 体系）。

## 手写 XML 的陷阱

修改包内已有 XML（如 `SetL10nKey.xml`）后编辑器重发布会生效；但**新增组件 XML 编辑器不会自动导入**（即使 `package.xml` 手动注册了 id），除非重开工程。否则发布产物缺资源 → `defaultItem` URL 解析为 null → `GList.AddItemFromPool` 内部 NRE（不返回 nil）。

诊断：用脚本扫 `Xxx_fui.bytes` 确认组件名字符串出现次数。修复：重开工程 → 确认资源库出现 → 重新发布。

## 被引用的组件必须标 exported="true"

**`GList` 的 `defaultItem`、`GearIcon` 的引用组件，必须在包 `package.xml` 里声明 `exported="true"`**：

```xml
<component id="l50q5" name="CompBagItem.xml" path="/Comp/" exported="true"/>
```

违反：组件不进发布产物 → 运行时 `AddItemFromPool` 取不到项（空白项或 NRE），而且**发布不会报任何错**。

## XML 属性软规范（RuleCheck 插件自动检查）

- **不要显式设置 `font="Microsoft YaHei"`**：字体在 Unity 侧 ConfigSetting 统一设置，编辑器内只需保留标记供生成/发布链识别——显式设置会被 `FairyGUIProject/plugins/RuleCheck/` 记录为错误。
- **文本组件必须设 `autoClearText="true"`**：未设置会被 RuleCheck 记录为错误。

手工编辑 XML 后跑 RuleCheck（编辑器菜单）自查；这两条是软规范，插件会尝试自动修复。

为什么必须标：FairyGUI 发布时**只导出 `exported="true"` 的组件**；`defaultItem`/`GearIcon` 引用的组件不会被自动带入产物，也没有任何提示。

检查方法：`grep -o 'defaultItem="ui://[^"]*"' <组件>.xml` 拿到引用，再到 `package.xml` 确认对应 `id` 带 `exported="true"`，最后 `grep -ac <组件名> Xxx_fui.bytes` 确认进了产物。

## 菜单优先级

新增 Editor 菜单**必须先在 `Unity/Assets/Editor/FuFramework/Common/FuMenuPriority.cs` 登记常量**，禁止写数字字面量。按组分段（组基准间隔 ≥ 11，Unity 自动加分隔线）。跨命名空间引用该目录类型时沿用 using 别名惯例。

## 已裁决、勿重提

- **交互事件处理器桩不拆独立文件、插件不改**：现状手写层平均 <100 行，问题不存在；机制化（常驻 Lua 解析器）为不存在的问题引入常驻组件。将来拆分 = 手工 partial（命名避开 `.Gen.cs`，用 `WinXxx.Interaction.cs`），**触发条件 = 某文件真实交互逻辑 ~300+ 行**。

## 运行时 UI 约定

- `WinBase` 是界面基类（`Framework/UI/View/WinBase*.cs`）。
- 层级 `EUILayer`：`SceneUI=0` / `MainUI=1500` / `Normal=2000` / `Window=2500` / `Tips=3000` / `Guide=3500` / `Loading=4000`（值越大越靠前）。
- UI 包经 `FuiPkgManager` 加载，支持引用计数与依赖自动加载。
- 生命周期拆分：`InitUIComp → InitUIEvent → InitEvent`（红点由 `CompRedDot` 自动解析订阅，无 `InitRedDot`）。
- 声明式多语言绑定见 `framework/localization.md`。
- **Relation 禁绑定可能被隐藏的目标**——目标一旦 `visible=false`，relation 跟随失效，布局偏移且难排查。代码里用 `AddRelation` 的现有两处（`UIModule.UIGroup.cs`、`GObjectSafeAreaExt.cs`）都绑 `GRoot.inst`（永不隐藏），是正确形态；绑定普通子对象前先确认它不会被显隐控制。
