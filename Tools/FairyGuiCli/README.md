# FairyGUI CLI

通过命令行操作 FairyGUI 编辑器，实现 UI 开发自动化。

> 本目录是 fairygui-cli 的源码工程（随仓库提供）。本项目实际的 exe 在 `FairyGUIProject/fairygui-cli.exe`；
> 构建方法见下，构建产物会复制回 `FairyGUIProject/`。exe 必须留在该目录——CLI 的 `--project` 默认取 exe 所在目录。

## 工作原理

```
外部程序 ──文件队列──► fairygui-cli.exe ──文件轮询──► MCPBridge.lua（FairyGUI 编辑器内）
```

- **CLI ↔ Lua 通信**：文件轮询（commands/results JSON，100ms 周期）
- **多实例隔离**：每个 FairyGUI 项目各一份 MCPBridge 插件副本，bridge 目录天然隔离

## 部署

exe 放置在 UI 项目根目录（自身位置即 UI 项目根），本项目即 `FairyGUIProject/`：

```
FairyGUIProject/
├── fairygui-cli.exe          ← 部署位置（随仓库提供）
├── plugins/MCPBridge/
│   └── bridge/               ← 通信目录（运行时产物，已 gitignore）
└── assets/                   ← UI 包
```

## 构建

需要 .NET 8 SDK + C++ Build Tools（NativeAOT 需要 C++ 链接器）。

```bat
REM 一键构建（编译 AOT + 复制到 ..\..\FairyGUIProject）
build.bat

REM 或手动（在 Tools/FairyGuiCli 下）
dotnet publish -c Release -r win-x64
copy bin\Release\net8.0\win-x64\publish\fairygui-cli.exe ..\..\FairyGUIProject\
```

产物：单文件 exe（约 7.6MB），无 .NET 运行时依赖。

## 命令

```
fairygui-cli status                          # 编辑器+插件状态
fairygui-cli instances list                  # 在线实例（心跳）
fairygui-cli packages list [info <包>]       # 包查询
fairygui-cli components search|read|parse|validate ...
fairygui-cli editor activate|open|preview|screenshot|...
fairygui-cli publish package <包>|all        # 发布
fairygui-cli plugin reload                   # 热重载

全局选项: --project <路径>  --json  --timeout <毫秒>
```

详见 `fairygui-cli --help`。

## 多实例

同时开多个 FairyGUI 项目时，用 `--project` 指定目标：
```
fairygui-cli status --project /path/to/other_proj/FairyGUIProject
```
或先查在线实例：`fairygui-cli instances list --root /path/to/work`（需 Lua 心跳，已内置）。

## 依赖

- .NET 8 SDK（构建）
- Visual Studio C++ Build Tools（NativeAOT 编译）
- FairyGUI 编辑器 + MCPBridge 插件（运行）
- Windows（截图功能依赖 Win32 API）
