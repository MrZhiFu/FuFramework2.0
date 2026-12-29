---
name: fu-build-debug
description: 打 Debug/开发版（Development）包：构建窗口选开发版、判断要不要重跑 HybridCLR 生成、热更 DLL → 资源包 → APK 顺序与门禁、构建排障。真机验证 / 探针 / 性能分析前需要 Development 包时使用。触发词：开发版包、Debug 包、Development 包、热更出包、装机包、构建窗口热更工具、出个包装到设备上。
---

# 打 Debug / 开发版（Development）包

对应 `BuildModeConfig` 的 **Debug 模式**（构建请求变体 ID `dev`）。热更 DLL 是**单独复制进 `Assets/Bundles/Code/`** 再由 YooAsset 分发的，和 APK 打包是两条独立链路。顺序错了、前置没检查，症状都很像"代码没生效"。

## 适用

- 改了 `Assets/Scripts/Hotfix/**`，要出一个装到设备验证的包
- 真机探针（`fu-device-probe`）、性能分析（`fu-perf-analyzer`）前需要 Development 包

**不适用**：正式包 / 上传 / 发布 → `fu-build-release`；装包后的验证 → `fu-device-verify`。

## 前置检查（两条，任一不满足先修）

```bash
# ① 编辑器在线（bridge 端口可能因回退不是 6400，实际值见 ~/.unity-cli/editors/<pid>.json）
Tools/UnityCli/unity-cli.exe system ping

# ② 编译干净
python .claude/run-bash.py .claude/fu-unity-compile.sh
```

## 配置注意

- **构建模式（Debug 模式：Development/AllowDebugging、宏、IL2CPP、裁剪）**：构建窗口底部「打开构建模式配置」→ `BuildModeWindow`；改动后必须重新出包。
- **平台/环境/渠道定义**：构建窗口底部「打开构建基础配置」→ `BuildBaseConfigWindow`；字段语义见 `Unity/Assets/Editor/FuFramework/Common/Build/README.md`。**不要手改 PlayerSettings**（`ProjectSettingEditor` 启动会重置）。
- 平台与当前 `activeBuildTarget` 不一致 → 窗口底部点「切换到目标平台」。

## 第 0 步：判断要不要重跑 `HybridCLR/Generate/All`

**这是最耗时的步骤之一（约 20–40 分钟），先判断再决定。**

| 这次改了什么 | 要不要重跑 |
|---|---|
| 已有 AOT 类型加字段/属性（如给 `GameSetting` 加配置） | ❌ |
| **新增 AOT 类型**，且只被热更代码引用 | ✅ |
| 热更里用了新的**泛型实例化** | ✅ |
| 改了 `EditorUserBuildSettings.development` 或宏定义 | ✅ |
| 改了 HybridCLR 保留配置本身 | ✅ |

判断依据：看已生成的 `Unity/Assets/HybridCLRData/Generated/link.xml`——目标是"AOT 类型有没有被 `preserve` 覆盖"。已有类型的新成员天然被 `preserve="all"` 覆盖。

> ⚠️ `Generate/All` 必须**后台跑 + 轮询产物**，不能在 CLI 里等响应：它超时断连会让 bridge 主线程死锁；此时只能强杀编辑器，随后重启并清理残留。

## 第 1–3 步：顺序不能反

```
① 复制热更 DLL   → ② 重建资源包 → ③ 打 APK
```

**先 DLL 后 bundle**。反了的话包里装的是旧 DLL，装上后表现就是"改了没生效"。

### ① 复制热更 DLL（推荐窗口一键代替手调）

菜单 `FuFramework/Build` 打开构建窗口 → 展开最底部「热更工具（排障）」→ 点「更新热更代码产物 -> Bundle目录」：
内部依次执行 `CompileDllCommand.CompileDll(当前平台)` → `CopyHotfixCode` → `CopyAOTCode`，产物新鲜度由 Compile 保证。

只需复制、不想重编译时也可手调（`public static` 可直接 eval）：

```csharp
FuFramework.Core.Editor.BuildHotfixHelper.CopyHotfixCode();
FuFramework.Core.Editor.BuildHotfixHelper.CopyAOTCode();
```

**取源**：热更 DLL 来自 `Unity/HybridCLRData/HotUpdateDlls/{当前平台}/HotFix.Framework.dll` 与 `HotFix.Game.dll`（Player 规则编译，`UNITY_EDITOR` 未定义）；
AOT 元数据按 `AOTGenericReferences.PatchedAOTAssemblyList` 清单从 `Unity/HybridCLRData/AssembliesPostIl2CppStrip/{当前平台}/` 复制。
**不再是** `Library/ScriptAssemblies`——编辑器可编译不等于 HotUpdateDlls 新鲜。

**门禁**：源与产物必须同 MD5

```bash
md5sum Unity/HybridCLRData/HotUpdateDlls/Android/HotFix.Framework.dll Unity/Assets/Bundles/Code/HotFix.Framework.dll.bytes
md5sum Unity/HybridCLRData/HotUpdateDlls/Android/HotFix.Game.dll Unity/Assets/Bundles/Code/HotFix.Game.dll.bytes
```

### ② 重建资源包

构建窗口把「构建范围」选「只出资源包(ResOnly)」，点「开始构建」；或直接 eval：

```csharp
FuFramework.Core.Editor.BuildProductHelper.BuildResourceBundle();
```

参数复用 Bundle Builder 窗口的持久化设置，版本号自动取时间戳。

**门禁**：

```bash
ls -la --time-style=+"%m-%d %H:%M" Unity/Assets/StreamingAssets/yoo/DefaultPackage/BuiltinCatalog.bytes
# 时间必须晚于 ① 复制的 HotFix.Framework.dll.bytes / HotFix.Game.dll.bytes
find Unity/Assets/StreamingAssets -name "*.bundle" -newermt "-30 minutes" | wc -l
```

### ③ 打 APK

构建窗口选择 `Android / 开发版(Dev) / 测试环境(test) / 渠道 default / 安装包+资源包(PkgAndRes) / APK`，点「开始构建」：
应用 Debug 模式设置 → 编译热更 → 复制 → 资源包 → APK 一步到底；
开发版默认使用 **test 环境**。`EnvironmentConfig` 写入所选环境的 CDN 和网关根地址，登录时向网关查询区服。默认本机入口为 `http://127.0.0.1:28100`，真机使用前先检查端口转发和区服开放状态。
**必须是开发版（Development）构建**，否则设备侧探针等服务（`#if DEVELOPMENT_BUILD`）整段被剔除。

> 两阶段构建（实测）：改脚本宏会触发域重载并**立即返回窗口**，构建在重载后自动续跑。
> CLI 调用秒返回属正常，若需通过 CLI 驱动，以 `Editor.log` 与产物为准，勿判定失败。

> 资源模式：编辑器 `EditorSimulateMode`；native 设备 `OfflinePlayMode`（构建资源包已拷入 StreamingAssets，不依赖 CDN）；
> WebGL / 小游戏 `WebPlayMode`。需要联机热更（HostPlay）时，临时设置 Launcher 上 `GameSetting` 的 `m_playModeOverride`（Inspector 的 Play Mode Override）。

**门禁**：`Unity/Builds/Android/PkgAndRes/dev/<包名>/<版本>/*.apk`（正式版为 `.../release/...`）出现新时间戳的文件。

出完包后装机和验证走 `fu-device-verify`。

## 故障对照

| 症状 | 原因 | 处理 |
|---|---|---|
| `CopyHotfixCode` 报热更DLL源目录/文件不存在 | 取源是 `HybridCLRData/HotUpdateDlls/{平台}`，未跑 Compile（或平台子目录缺失） | 跑构建窗口最底部「热更工具（排障）」→「更新热更代码产物 -> Bundle目录」或 `HybridCLR/Compile/*` |
| 打 Player 包报 `CS0234 命名空间不存在` | 命名空间整目录在 `#if` 里，文件顶部 `using` 在 `#if` 外 | 引用改成 `#if` 块内全限定名 |
| 打包报 `MethodBridge.cpp DEVELOPMENT flag ... inconsistent` | 改了 Development 开关没重跑生成 | `HybridCLR/Generate/All` |
| 启动崩 `Default constructor not found for type YooAsset.BuiltinFileSystem` | IL2CPP 裁剪掉反射创建的类型 | `HybridCLR/Generate/All` 刷新保留清单；仍崩把类型手补进 `Assets/link.xml` |
| `Assembly.Load` 抛 `TypeLoadException: Could not load type '...'` | 该 AOT 类型只被热更引用、没被保留 | 同上；确认 `link.xml` 含该类型 |
| 改了代码但设备上行为没变 | ①顺序反了（bundle 比 DLL 旧）②包不是 Development ③装的还是旧包 | 逐条核门禁 |
| 设备探针 6500 端口不起 / 启动画面无 Development Build 水印 | API 构建只传了 `BuildOptions.None`，没有 Development 标志（`EditorUserBuildSettings.development` 不会自动转换） | 用构建窗口（`FuFramework/Build`）选「开发版」；`BuildProductHelper` 已自动转换，手写构建脚本时须显式传 `BuildOptions.Development` |
| 构建菜单点击后立刻返回、似乎没反应 | 改脚本宏触发域重载，构建被设计为"重载后续跑" | 正常现象；看 `Editor.log` 与 `Builds/<平台>/<模式>/` 产物 |
| 编辑器卡在 "Checking prerequisites (busy for …)"、CPU 空转 | 经 CLI 驱动 `HybridCLR/Generate/AOTDlls`/`Generate/All` 导致主线程死锁 | 强杀编辑器；这类任务**只在编辑器菜单手动跑**，不要经 CLI 等待响应 |

## 三条铁律

1. **顺序**：DLL → 资源包 → APK，每步用 MD5/时间戳核过再进下一步
2. **长任务不等待**：`Generate/All`、打包一律后台 + 轮询产物，不要等 CLI 响应
3. **不随意强杀编辑器**：强杀会留下 bridge 孤儿 socket 等残留；仅在 `Generate/All` 已死锁、CLI 全部超时且无法恢复时强杀，随后重启编辑器并清理残留

## 环境状态提醒

出包前确认这几项没有被临时改动残留：`EditorUserBuildSettings.development`、Android Managed Stripping Level、签名密钥守卫。改动过就还原，别让临时状态混进后面的构建。

<!-- Generated by .claude/sync-codex.py -->
