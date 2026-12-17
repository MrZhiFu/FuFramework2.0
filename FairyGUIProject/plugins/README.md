# FairyGUI 编辑器插件

本目录下每个子目录都是 FairyGUI 编辑器的一个 Lua 插件。编辑器启动时扫描 `plugins/`，按各自的 `package.json`（`main` 字段指定入口）加载；退出时调用插件的 `onDestroy`。

**改完任何插件的 Lua 都需要重开编辑器才生效**（MCPBridge 的命令处理器例外，支持热重载）。

## 一览

| 插件 | 版本 | 触发方式 | 作用 |
|---|---|---|---|
| **MCPBridge** | 1.0.0 | 启动即轮询，外部程序驱动 | 文件队列桥：把编辑器的打开/预览/截图/发布能力暴露给命令行工具，41 个 action |
| **CSharpCodeGen** | 1.0 | **发布时自动** | 按组件结构生成 C# 代码：`Win*` 界面、`Comp*` 自定义组件、统一组件绑定 |
| **AtlasOrganizer** | 1.6 | 工具菜单（8 项） | 图集与资源整理：清空文件夹、查重图、查未引用资源、扫大图、图集优化分析 |
| **RuleCheck** | 1.0 | 工具 → 自定义-组件属性规范检查器 | 组件属性规范检查（文本自动清除、字体），支持一键自动修复 |
| **ResNameFormatter** | 1.0 | 工具 → 自定义-资源名称格式化器 | 批量格式化资源名称 |
| **L10nKeyBind** | 1.0 | 选中对象时出现 Inspector 面板 | 给文本/按钮绑多语言 key，写入对象 `customData` |
| **RedDotBind** | 1.0 | 选中对象时出现 Inspector 面板 | 创建红点子节点、编辑红点 ID，写入对象 `customData` |

## 三种插件形态

**① 菜单型**——注册到编辑器「工具」菜单：

```lua
local toolMenu = App.menu:GetSubMenu("tool")
toolMenu:AddItem("自定义-组件属性规范检查器", "自定义-组件属性规范检查器", 0, true, nil)
local tMenu = toolMenu:GetSubMenu("自定义-组件属性规范检查器")
tMenu:AddItem("检查文本属性", "检查文本属性", 0, false, function(_) ... end)

function onDestroy()
    toolMenu:RemoveItem("自定义-组件属性规范检查器")
end
```

适用：AtlasOrganizer、RuleCheck、ResNameFormatter

**② Inspector 型**——选中某个对象时，在属性面板下方追加一块 UI：

- 由 `ConnectInspector(...)` 注册，`forObjectType` 按选中对象的类型过滤
- `forEmptySelection` 决定「什么都没选」时是否显示
- 面板本身是 FairyGUI 包，因此这类插件目录里会带一个 `*_fui.bytes`（如 `L10nKey_fui.bytes`、`RedDot_fui.bytes`）

适用：L10nKeyBind、RedDotBind

**③ 后台型**——无界面，跟着编辑器生命周期跑：

- CSharpCodeGen 挂发布 hook，每次发布自动生成代码
- MCPBridge 注册 `Timers` 定时器轮询命令目录

## 共同约定

**customData 的分段格式**。多个插件的配置都写进对象的 `customData` 字段，格式是 `段名:内容`，多段之间用 `|` 分隔，互不干扰：

```
L10n:common_continue_game|red_dot:1001
```

读写由各插件自己的 `common.lua` 封装。写属性时用 `obj.docElement:SetProperty()` 而不是直接改字段，否则撤销/重做不可用。

**日志**：统一用 `fprint`（输出到编辑器控制台）。

**目录命名**：MCPBridge 的目录名**必须**保持 `MCPBridge`——`fairygui-cli.exe` 硬编码了 `plugins/MCPBridge/bridge` 这个路径，改名会让命令行工具和插件互相找不到对方。

## 与 Unity 侧的接线

| 插件 | 产物/数据 | 运行时由谁消费 |
|---|---|---|
| CSharpCodeGen | `Hotfix/Game/AutoGen/UI/{包名}/` 下的 `*.Gen.cs` | 编译进 `HotFix.Game` 程序集 |
| L10nKeyBind | 对象 `customData` 的 `L10n:` 段 | 包构造时自动解析并应用文案；切语言时经 `WinBase` 遍历重应用 |
| RedDotBind | 对象 `customData` 的 `red_dot:` 段 | 运行时 `CompRedDot` 组件解析 |
| MCPBridge | `bridge/` 下的命令与结果文件 | 空（仅开发期使用，产物是 UI 包本身） |

AtlasOrganizer / ResNameFormatter / RuleCheck 只改编辑器里的工程数据，不产生运行时产物。

## 详细文档

每个插件目录下都有自己的 `README.md`。与工作流相关的约束见 `.claude/rules/ui/fgui-workflow.md`。

## 开发参考

编辑器本体是 IL2CPP 打包，**没有托管 DLL 可查**。API 签名的本地权威：

- `Tools/FairyGUI-Editor-master/plugin/LuaAPI/`——每类型一个文件，813 个类型
- `Tools/FairyGUI-Editor-master/plugin/TsAPI/editor.d.ts`——全量 TS 声明
- 最小插件示例：`Tools/FairyGUI-Editor-master/plugin/HelloWorld/`
- 带自定义属性面板的完整示例：`Tools/FairyGUI-Editor-master/plugin/CustomInspector/`
