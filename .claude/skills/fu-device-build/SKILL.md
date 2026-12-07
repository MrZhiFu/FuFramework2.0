---
name: fu-device-build
description: 热更代码改动后出 Development 包、部署到真机/模拟器验证的流程：判断要不要重跑 HybridCLR 生成 → 复制热更 DLL → 重建资源包 → 打 APK → 装机验证。当需要在设备（而非编辑器）上验证刚改的热更逻辑时使用。触发词：真机验证、热更出包、装机、Development 包、Copy Hotfix Code、设备上试一下。
---

# 热更改动 → 真机验证

热更 DLL 是**单独复制进 `Assets/Bundles/Code/`** 再由 YooAsset 分发的，和 APK 打包是两条独立链路。顺序错了、前置没检查，症状都很像"代码没生效"。

## 适用

- 改了 `Assets/Scripts/Hotfix/**`，要在设备上验证
- 需要在设备上跑探针（`fu-device-probe`）

**不适用**：纯 Editor 改动、纯资源改动（不走热更链路）。

## 前置检查（两条，任一不满足先修）

```bash
# ① 编辑器在线（bridge 端口可能因回退不是 6400，实际值见 ~/.unity-cli/editors/<pid>.json）
Tools/UnityCli/unity-cli.exe system ping

# ② 编译干净
bash .claude/fu-unity-compile.sh
```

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

### ① 复制热更 DLL（推荐一键菜单代替手调）

菜单 `FuFramework/Build/Compile And Copy Hotfix(编译热更DLL并复制产物)`：内部依次执行
`CompileDllCommand.CompileDll(当前平台)` → `CopyHotfixCode` → `CopyAOTCode`，产物新鲜度由 Compile 保证。

只需复制、不想重编译时也可手调（`public static` 可直接 eval）：

```csharp
FuFramework.Core.Editor.BuildHotfixHelper.CopyHotfixCode();
FuFramework.Core.Editor.BuildHotfixHelper.CopyAOTCode();
```

**取源**：热更 DLL 来自 `Unity/HybridCLRData/HotUpdateDlls/{当前平台}/Hotfix.dll`（Player 规则编译，`UNITY_EDITOR` 未定义）；
AOT 元数据按 `AOTGenericReferences.PatchedAOTAssemblyList` 清单从 `Unity/HybridCLRData/AssembliesPostIl2CppStrip/{当前平台}/` 复制。
**不再是** `Library/ScriptAssemblies`——编辑器可编译不等于 HotUpdateDlls 新鲜。

**门禁**：源与产物必须同 MD5

```bash
md5sum Unity/HybridCLRData/HotUpdateDlls/Android/Hotfix.dll Unity/Assets/Bundles/Code/Hotfix.dll.bytes
```

### ② 重建资源包

菜单 `FuFramework/Build/Android/构建资源包`（`BuildProductHelper.BuildResourceBundle`，
参数复用 Bundle Builder 窗口的持久化设置，版本号自动取时间戳）。其它平台同理（`<平台>/构建资源包`）。

**门禁**：

```bash
ls -la --time-style=+"%m-%d %H:%M" Unity/Assets/StreamingAssets/yoo/DefaultPackage/BuiltinCatalog.bytes
# 时间必须晚于 ① 复制的 Hotfix.dll.bytes
find Unity/Assets/StreamingAssets -name "*.bundle" -newermt "-30 minutes" | wc -l
```

### ③ 打 APK

菜单 `FuFramework/Build/Android/Debug`（`BuildProductHelper.BuildPlatform`）：应用 Debug 模式设置 → 编译热更 → 复制 → 资源包 → APK 一步到底；
Debug 包默认使用 **test 分类**（构建订单 `environmentId=test`，启动配置 `EnvironmentConfig` 烘焙；服务器列表来自 `TbServer`）。
**必须是 Debug/Development 构建**，否则设备侧探针等服务（`#if DEVELOPMENT_BUILD`）整段被剔除。

> 两阶段构建（实测）：Debug/Release 会先改脚本宏，触发域重载并**立即返回菜单**，构建在重载后自动续跑。
> CLI 调用秒返回属正常，若需通过 CLI 驱动，以 `Editor.log` 与产物为准，勿判定失败。

> 资源模式：编辑器 `EditorSimulateMode`；native 设备 `OfflinePlayMode`（构建资源包已拷入 StreamingAssets，不依赖 CDN）；
> WebGL / 小游戏 `WebPlayMode`。需要联机热更（HostPlay）时，临时设置 Launcher 上 `GameSetting` 的 `m_playModeOverride`（Inspector 的 Play Mode Override）。

**门禁**：`Unity/Builds/Android/Debug/<包名>/<版本>/*.apk`（Release 为 `.../Release/...`）出现新时间戳的文件。

## 第 4 步：装机验证

```bash
adb -s <serial> install -r <apk>
adb -s <serial> shell "monkey -p <包名> -c android.intent.category.LAUNCHER 1"

# 探针服务是否起来（设备端 6500 = 0x1964）
adb -s <serial> shell "grep -c ':1964 ' /proc/net/tcp"

# 端到端
bash .claude/fu-device-probe.sh check
```

**启动画面右下角应有 "Development Build" 水印**——没有水印说明构建没带 Development 标志（见故障对照）。
**热更日志核对**：`补充 AOT 元数据` 的条数应与 `PatchedAOTAssemblyList` 一致，末尾有 `Hotfix 程序集加载完成`。

**探针 check 通过 ≠ 业务正确**，还要看 logcat 的实际错误。

## 故障对照

| 症状 | 原因 | 处理 |
|---|---|---|
| `CopyHotfixCode` 报热更DLL源目录/文件不存在 | 取源是 `HybridCLRData/HotUpdateDlls/{平台}`，未跑 Compile（或平台子目录缺失） | 跑 `Compile And Copy Hotfix` 或 `HybridCLR/Compile/*` |
| 打 Player 包报 `CS0234 命名空间不存在` | 命名空间整目录在 `#if` 里，文件顶部 `using` 在 `#if` 外 | 引用改成 `#if` 块内全限定名 |
| 打包报 `MethodBridge.cpp DEVELOPMENT flag ... inconsistent` | 改了 Development 开关没重跑生成 | `HybridCLR/Generate/All` |
| 启动崩 `Default constructor not found for type YooAsset.BuiltinFileSystem` | IL2CPP 裁剪掉反射创建的类型 | `HybridCLR/Generate/All` 刷新保留清单 |
| `Assembly.Load` 抛 `TypeLoadException: Could not load type '...'` | 该 AOT 类型只被热更引用、没被保留 | 同上；确认 `link.xml` 含该类型 |
| 改了代码但设备上行为没变 | ①顺序反了（bundle 比 DLL 旧）②包不是 Development ③装的还是旧包 | 逐条核门禁 |
| 设备探针 6500 端口不起 / 启动画面无 Development Build 水印 | API 构建只传了 `BuildOptions.None`，没有 Development 标志（`EditorUserBuildSettings.development` 不会自动转换） | 用 `FuFramework/Build/Android/Debug` 菜单；`BuildProductHelper` 已自动转换，手写构建脚本时须显式传 `BuildOptions.Development` |
| 构建菜单点击后立刻返回、似乎没反应 | 改脚本宏触发域重载，构建被设计为"重载后续跑" | 正常现象；看 `Editor.log` 与 `Builds/<平台>/<模式>/` 产物 |
| 编辑器卡在 "Checking prerequisites (busy for …)"、CPU 空转 | 经 CLI 驱动 `HybridCLR/Generate/AOTDlls`/`Generate/All` 导致主线程死锁 | 强杀编辑器；这类任务**只在编辑器菜单手动跑**，不要经 CLI 等待响应 |

## 四条铁律

1. **顺序**：DLL → 资源包 → APK，每步用 MD5/时间戳核过再进下一步
2. **长任务不等待**：`Generate/All`、打包一律后台 + 轮询产物，不要等 CLI 响应
3. **不随意强杀编辑器**：强杀会留下 bridge 孤儿 socket 等残留；仅在 `Generate/All` 已死锁、CLI 全部超时且无法恢复时强杀，随后重启编辑器并清理残留
4. **验证落到设备**：设备端 `6500` 监听 + `device-probe check` + logcat，三者都看

## 环境状态提醒

出包前确认这几项没有被临时改动残留：`EditorUserBuildSettings.development`、Android Managed Stripping Level、签名密钥守卫。改动过就还原，别让临时状态混进正式包。
