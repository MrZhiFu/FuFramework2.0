# Editor — Unity 编辑器扩展

FuFramework 的编辑器专用代码：构建出包、热更管线、脚本宏、调试面板、资源导入规则等。
由 `Unity.Editor.asmdef` 统一编译为**仅 Editor 平台**生效的程序集，不参与运行时构建。

## 目录结构

```
Editor/
├── Unity.Editor.asmdef             # 程序集定义（引用 YooAsset / HybridCLR / AOT，仅 Editor）
└── FuFramework/                    # 框架编辑器工具
    ├── Common/
    │   ├── BuildProduct/           # 统一出包核心与各平台菜单（Windows / MacOS / Apk / AAB / WebGL / Xcode）、资源包重建、一键热更链、签名自动填入、HotFix.asmdef 标记助手
    │   ├── BuildHotfix/            # 热更 DLL / AOT 补充元数据复制（清单驱动，取源 HybridCLR 平台化产物）
    │   ├── BuildWebGLTools/        # WebGL + HybridCLR il2cpp 目录设置命令行生成
    │   ├── Cropping/               # 代码防裁剪工具窗口
    │   ├── MiniGame/               # 微信 / 抖音小游戏宏定义开关
    │   ├── Misc/                   # 杂项：打开目录、删除本地数据、启动 HttpCDN、批处理 / 可执行文件执行
    │   ├── Symbol/                 # 脚本宏定义：日志级别、网络日志、网络类型、SRDebugger
    │   ├── Toolbar/                # 编辑器顶部工具栏扩展（快速切场景、打开 C# 工程）
    │   ├── Debug/                  # 调试面板基础设施：DebugWindowBase 基类（工具栏/Play 守卫/自动刷新骨架）、HotfixReflection（Hotfix 类型全名集中登记）
    │   ├── FuMenuPriority.cs       # 所有菜单项 priority 集中定义（新增菜单必须在此登记）
    │   ├── ProjectSettingEditor.cs         # 编辑器启动时自动统一 PlayerSettings 关键项，并创建 Bundle 所需目录
    │   └── UITextureAssetPostprocessor.cs  # UI 纹理导入自动设置（平台压缩格式、关 Mipmap、关可读）
    ├── Config/                     # 配置表导出（Json / Bin）、配置调试面板
    ├── Network/                    # 网络编辑器工具：ProtoImporter（Proto 导出 + 推送注册表重生成/校验菜单）、NotifyRegistryGuard（推送注册表编译期过期守卫）
    ├── Localization/               # 多语言 key 清理（生成报告 / 查看报告 / 清理表）
    ├── ModuleSetting/              # GameSetting 资源 Inspector
    ├── Timer/                      # 计时器调试面板（partial 拆分：窗口主体 + Reflection 反射访问）
    └── ObjectPool|RedDot|ReferencePool|Web|Event/  # 各模块调试面板
```

## 菜单入口

编辑器顶部菜单 `FuFramework`，分组与顺序由 `FuMenuPriority` 统一管理：

| 分组 | 内容 |
| --- | --- |
| MiniGame | 微信 / 抖音小游戏宏开关 |
| Build | 各平台出包、Compile And Copy Hotfix（编译热更并复制产物）、Resource Bundle（重建 YooAsset 资源包）、Android Dev Full（全链一键）、热更 DLL / AOT 复制、asmdef 标记、HybridCLR 命令行 |
| 打开文件夹 | Data / Persistent / StreamingAssets / TempCache / ConsoleLog |
| 日志设置 | 日志总开关、级别宏开关、网络请求 / 响应日志 |
| SRDebugger工具 | SRDebugger 开关 |
| 配置表 | 导出 Json / Bin |
| 多语言检查 | 报告生成 / 查看 / 清理 |
| 网络 | 导出 Proto（客户端 / 服务端 / 全部）、重新生成 / 校验推送注册表、网络类型设置（WebSocket 强制开关） |
| 工具类（顶级菜单项） | 代码防裁剪工具、删除本地游戏数据、启动 HttpCDN 服务器 |
| 调试 | 配置 / 对象池 / 红点 / 引用池 / 事件 / 计时器 / Web 调试面板（仅 Play 模式） |

## 注意事项

- **新增 / 调整菜单**：priority 一律引用 `FuMenuPriority` 常量，禁止写字面量；整组调序只改分组基准值。
- **跨命名空间引用常量 / 基类**：使用 using 别名（`using FuMenuPriority = FuFramework.Core.Editor.FuMenuPriority;`、`using DebugWindowBase = FuFramework.Core.Editor.DebugWindowBase;`、`using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;`），不写裸 `using FuFramework.Core.Editor;`——既有惯例，避免 `FuFramework.Core.Editor` 命名空间后续新增类型时产生二义性。
- **ProjectSettingEditor**：每次编辑器启动强制覆盖包名、Splash、屏幕方向、Active Input Handling（强制 Input Manager (Old)，避免 Android 构建弹 Both 警告框阻塞自动化）等关键设置，手动修改会被重置（有意为之的安全网）。
- **调试面板**（配置 / 对象池 / 红点 / 引用池 / 事件 / 计时器 / Web）仅在 Play 模式下可用，通过反射访问 Hotfix 程序集中的模块实例。新增调试面板继承 `DebugWindowBase`；Hotfix 类型全名一律登记到 `Common/Debug/HotfixReflection.cs` 的 `TypeNames`，禁止在窗口内写字面量 `"XXX, Hotfix"`（改热更类型名 / 命名空间时只需同步 `HotfixReflection` 一处）。