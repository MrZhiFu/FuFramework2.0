# AOT Framework

## 1. 简介

AOT Framework 是框架在 AOT 侧的基础设施层，提供**日志、文件路径、JSON、版本处理**等不依赖 Hotfix 的基础工具。

> **注意**：模块系统（`ModuleBase`、`ModuleManager`）、属性绑定（`BindableProperty`）、高性能数据结构、加密/哈希工具等已迁移至 `Hotfix/Framework/Core`。本目录仅保留 AOT 启动阶段必需的工具。

## 2. 目录结构

```
Framework/
├── Log/                         # 日志系统
│   ├── ELogLevel.cs             # 日志级别枚举
│   ├── FuLogger.cs              # 日志输出封装（条件编译控制）
│   └── LogColorEx.cs            # 日志颜色扩展（富文本染色、类名标签取色）
├── Extension/                   # 扩展方法
│   └── TypeEx.cs                # Type 扩展方法
└── Utility/                     # 静态工具类
    ├── Utility.Application.cs   # 平台判断、打开 URL
    ├── Utility.Asset.Path.cs    # 资源路径处理
    ├── Utility.File.cs          # 文件读写、复制、删除
    ├── Utility.File.WithBSA.cs  # BSA 文件支持
    ├── Utility.Json.cs          # JSON 序列化/反序列化（Newtonsoft.Json）
    ├── Utility.Path.cs          # 路径规范化、平台适配
    └── Utility.Version.cs       # 版本号解析与比较
```

> 系统语言 → ELanguage 映射位于 `AOT/Launch/Localization/AutoGen/LaunchLanguageRegistry.cs`（`FromSystemLanguage`）。

## 3. 日志系统（FuLogger）

封装 `UnityEngine.Debug`，支持多级别日志输出和条件编译控制。

**日志级别：**`LogInfo`、`LogWarning`、`LogError`、`LogFatal`

**自动类名前缀：**所有日志自动携带调用方类名前缀——编译期经 `[CallerFilePath]` 注入调用方源文件路径，剥去扩展名与部分类后缀得到类名（如 `WebModule.Debug.cs` → `WebModule`），按类名 FNV-1a 哈希从调色板稳定取色染色，输出形如 `[WebModule] 初始化完毕`。消息内不要再手写 `[前缀]`；包装方法内部转发调用 FuLogger 时，标签会显示包装方法所在文件。

**条件编译宏：**
- `ENABLE_LOG` — 启用所有日志
- `ENABLE_INFO_LOG` / `ENABLE_DEBUG_AND_ABOVE_LOG` / `ENABLE_INFO_AND_ABOVE_LOG` / `ENABLE_WARNING_AND_ABOVE_LOG` / `ENABLE_ERROR_AND_ABOVE_LOG` / `ENABLE_FATAL_AND_ABOVE_LOG` — 按级别控制

**颜色扩展（LogColorEx）：**
- `color.ToHex()` — Color 转 `#RRGGBB` 色值字符串
- `"文本".Color(color)` — 富文本染色（`<color=#RRGGBB>` 包裹）
- 命名色常量：`Green` / `Teal` / `Red` / `Orange` / `Yellow` / `SkyBlue` / `Blue` / `Purple` / `Pink` / `Lime`（含迁移自历史横幅的 `#43F656` 与模块日志的 `#00FBD5`）
- 注意：颜色拼串应内联进 FuLogger 调用使用，随条件编译宏整体裁剪；勿先赋值给变量再传（会在真机包留存）

## 4. 工具类（Utility）

### 4.1 UtilityAOT.Application

平台判断和 URL 打开：
- `PlatformName` — 平台名称（Android/MacOs/iOS/WebGL/Windows）
- `IsEditor` / `IsAndroid` / `IsWebGL` / `IsWindows` / `IsLinux` / `IsMacOsx` / `IsIOS` — 平台布尔属性
- `OpenURL(string url)` — 打开 URL

### 4.2 UtilityAOT.File

跨平台文件操作：`ReadAllBytes`、`ReadAllText`、`ReadAllLines`、`WriteAllBytes`、`WriteAllText`、`WriteAllLines`、`Copy`、`Delete`、`Move`、`CleanDirectory`、`GetBytesSizeWithUnit` 等。

### 4.3 UtilityAOT.Json

基于 Newtonsoft.Json 的序列化工具：`ToJson`、`ToObject<T>`。

### 4.4 其他

| 类 | 功能 |
|----|------|
| `UtilityAOT.AssetPath` | 资源路径处理，跨平台路径转换 |
| `UtilityAOT.Path` | 拼接路径、规范化路径、获取相对路径 |
| `UtilityAOT.Version` | 版本号解析与比较 |

### 4.5 路径拼接

`UtilityAOT.Path.Combine(params string[] paths)` 按顺序拼接路径段。连接处的正反斜杠合并成一个 `/`，段内字符、协议头和 UNC 前缀保留。例如 `Combine("/data/app", "/foo")` 返回 `/data/app/foo`，`Combine("https://", "example.com", "/ui")` 返回 `https://example.com/ui`。

方法跳过 `null` 元素和空字符串。零参数或没有有效段时返回空字符串。需要尾斜杠时显式传入 `"/"`。例如 `Combine("data", "")` 返回 `data`，`Combine("data", "/")` 返回 `data/`。

### 4.6 目录边界

`UtilityAOT.Path.IsStreamingAssetsPath` 和 `GetRelativeStreamingAssetsPath` 只接受资源根下的有效子路径。按大小写精确匹配根名，保留 Android 安装包的 URI 前缀。假设资源根为 R，`R/UI/old/../icon.png` 的相对路径为 `UI/icon.png`。根本身、`R_backup/x`、`R/../x` 及空输入分别得到 `false` 和 `null`。这两个方法判断路径归属，不检查文件是否存在。

`UtilityAOT.File.CopyDirectory` 按系统目录分隔符比较绝对路径，忽略大小写。允许将 `Data` 复制到 `Data_backup`，会覆盖同名目标文件。目标为源目录自身或其子目录时，在写入前抛出异常。该判断不解析符号链接或目录联接。

## 5. 与 Hotfix Framework Core 的关系

| 功能 | AOT Core | Hotfix Framework Core |
|------|----------|----------------------|
| 日志 | ✅ `FuLogger` | — |
| 平台判断 | ✅ `UtilityAOT.Application` | — |
| 文件操作 | ✅ `UtilityAOT.File` | — |
| JSON | ✅ `UtilityAOT.Json` | — |
| 模块系统 | — | ✅ `ModuleBase`、`ModuleManager` |
| 属性绑定 | — | ✅ `BindableProperty` |
| 数据结构 | — | ✅ `FuLinkedList`、`FuMultiDictionary` 等 |
| 加密/哈希 | — | ✅ `Utility.Encryption.*`、`Utility.Hash.*` |
| 扩展方法 | ✅ `TypeEx` | ✅ 完整集合（String、Collection、GameObject、Transform 等） |
| 单例 | — | ✅ `Singleton<T>`、`MonoSingleton<T>` |
