# FuFramework 构建工具（Common/Build）

## 1. 简介

一句话：**把「选平台 / 渠道 / 环境 → 编译热更 → 打资源包 → 出 APK」串成一条可重复的链路。**

本目录是 Unity **编辑器专用**（`Unity.Editor` 程序集）的构建工具，不参与运行时。日常出包、CI 出包、渠道包、EmptyPkg 空包都由这里驱动。

## 2. 特性

- **三种入口**：单窗口构建（日常新入口）、平台菜单一键出包（保留兼容）、JSON 构建订单（CI / 自动化）。
- **平台 × 模式**：Android / iOS / Windows / WebGL；Debug / Release 两套构建设置。
- **范围可选**：PkgOnly（只出包）、PkgAndRes（包 + 资源）、ResOnly（只出资源）、EmptyPkg（空包，资源从 CDN 拉）。
- **渠道支持**：包名 / 应用名 / 图标 / 签名、渠道 SDK 注入与回滚、SDK 哈希锁定。
- **热更链**：编译热更 DLL → 复制 AOT 元数据 → 重建资源包 → Player。
- **环境与选服（B1）**：构建期烘焙 CDN / 当前分类 / 选服策略；服务器列表由 Luban 表维护。

## 3. 先看一张图

```
构建订单（BuildRequest）
        │
        ▼
BuildRunner 六步
  prepare → channelSdk → hotfix → resource → player → manifest
        │                                       │
        │                                       └─ 生成 EnvironmentConfig，随包打进 Player
        └─ 产物 + Logs/{buildId}/state.json + manifest.json
```

单窗口、旧平台菜单与 JSON 订单都汇入同一条 Player 管线，只是入口不同。

## 4. 两个核心概念

### 4.1 构建订单（BuildRequest）

构建订单是一份 JSON，描述“这次要出什么包”。常用字段：

| 字段 | 含义 |
|---|---|
| `platform` | `Android` / `iOS` / `Windows` / `WebGL` |
| `scope` | `PkgOnly` / `PkgAndRes` / `ResOnly` / `EmptyPkg` |
| `variant` | `dev` / `release`（决定构建模式与宏） |
| `channelId` | 渠道编号（`0` 为 default） |
| `environmentId` | 环境：`test` / `pre` / `production`；决定烘焙的服务器分类与 CDN |
| `version` / `buildNumber` | 版本号 / versionCode；`buildNumber=0` 表示不自增、沿用构建前值 |
| `outputKind` | `Apk` / `Aab` / `Exe` / `Directory`；为空时按平台默认（Android 跟随 `BuildProfile.AndroidBuildAab`） |
| `outputRoot` | 产物根目录（默认 `Builds`） |

示例：

```json
{
  "platform": "Android",
  "scope": "PkgOnly",
  "variant": "dev",
  "channelId": 0,
  "environmentId": "test",
  "version": "1.0.0",
  "buildNumber": 0,
  "outputKind": "Apk",
  "outputRoot": "Builds"
}
```

### 4.2 构建数据（BuildCatalog / BuildProfile）

- **BuildCatalog**：平台、渠道、签名档案、环境（环境 ID / 显示名 / CDN / 选服策略）。
- **BuildProfile**：Debug / Release 的宏、IL2CPP 编译配置、裁剪级别、Android APK/AAB 等。

> 两者的 `.asset` 在 `Build/Data/`，路径写死在代码常量里；移动资产要同步改常量。

## 5. 怎么用

### 5.1 日常出包（菜单）

1. `FuFramework/Build/构建设置…` 配好模式；
2. `FuFramework/Build/<平台>/{Debug,Release}` 出包（完整链已包含热更编译/复制与资源包，见 6.4）；
3. 菜单路径会自动映射环境：**Debug → test，Release → production**。

> **单窗口入口（Phase 1）**：`FuFramework/Build/构建…` 打开窗口，选好平台 / 变体 / 环境 / 渠道 / 范围 / 产物后点「开始构建」；窗口把选择拼成 `BuildRequest` 交给 `BuildRunner`，产物、`state.json`、`manifest.json` 与订单路径一致。旧的平台菜单暂保留，验证稳定后再收敛入口。

> 菜单点击后“秒返回”是正常的：先改宏触发域重载，构建在重载后自动续跑。

### 5.2 CI / 自动化（构建订单）

```bash
Unity.exe -batchmode \
  -executeMethod FuFramework.Core.Editor.BuildEntry.BuildFromCommandLine \
  -buildRequest request.json
```

注意：

- **不要带 `-quit`**。方法返回就退出会让域重载续跑来不及发生；入口检测到 `-quit` 会直接报错退出。
- 结果看 `Logs/{buildId}/state.json` 与产物旁的 `manifest.json`。

### 5.3 加一台服务器（B1）

1. 编辑 `Config/Excels/Tables/S-Server-c-服务器表.xlsx`，加一行，例如：

   | Id | Category | Name | HttpApiUrl | TcpSocketUrl | IsDefault | Sort |
   |---|---|---|---|---|---|---|
   | 1003 | Test | 测试3服 | https://game3.test.fu | tcp://game3.test.fu:29100 | false | 3 |

2. 跑 `Config/gen-client-bin.bat`；
3. 重新出包，或发 Config 资源热更（取决于服务器列表是否随资源更新）。

> 每个分类恰好一个 `IsDefault=true`；`Category` 使用 `EServerCategory` 枚举（Local/Test/Pre/Production）。

### 5.4 改 CDN

改 `BuildCatalog` 对应环境的 `CdnRoot`。构建时 `BuildEnvironmentConfigWriter` 会把它烘焙进 `EnvironmentConfig`，AOT 在 YooAsset 初始化前读取。

> 当前 test 环境指向本机 `http://127.0.0.1:8080/CDN/`（本地 staging）；pre / production 为占位地址，上线前替换。

## 6. 菜单与产物对照

本节把 `FuFramework/Build` 下全部 **25 个菜单项**、Debug/Release 完整链、订单六步与落盘位置放在一起。路径中的 `{...}` 为占位。

### 6.1 配置与订单入口（4 项）

| 菜单 | 入口方法 | 实际逻辑 | 产物 / 副作用 |
|---|---|---|---|
| `FuFramework/Build/构建设置…` | `BuildSettingsWindow.Open` | 打开窗口，编辑 Debug / Release 两套设置 | 只改 `Build/Data/BuildProfile.asset` |
| `FuFramework/Build/渠道与签名…` | `BuildCatalogWindow.Open` | 打开窗口，编辑平台 / 渠道 / 签名 / 环境 | 只改 `Build/Data/BuildCatalog.asset` |
| `FuFramework/Build/构建订单（JSON）…` | `BuildEntry.OpenRequestFile` → `BuildRunner.Run` | 选择 JSON → 校验 → 六步管线 | Player + 资源目录 + `manifest.json` + `Logs/{buildId}/state.json`，见 6.5 |
| `FuFramework/Build/构建…` | `BuildWindow.Open` | 单窗口选择平台 / 变体 / 环境 / 渠道 / 范围 / 产物等，拼成 `BuildRequest` 后调 `BuildRunner.Run` | 与订单路径相同的产物、`state.json`、`manifest.json`；旧平台菜单保留 |

### 6.2 热更菜单（3 项）

| 菜单 | 实际逻辑 | 产物 / 落点 |
|---|---|---|
| `Compile And Copy Hotfix(编译热更DLL并复制产物)` | 编译热更 DLL → 复制 Hotfix → 复制 AOT（见下） | `Assets/Bundles/Code/Hotfix.dll.bytes`、`Assets/Bundles/AOTCode/*.bytes` |
| `Copy Hotfix Code(复制热更新代码DLL到Assets>Bundles>Code)` | 只复制 `Hotfix.dll`；源目录 / 文件缺失直接报错 | `Assets/Bundles/Code/Hotfix.dll.bytes` |
| `Copy AOT Code(复制AOT代码DLL到Assets>Bundles>AOTCode)` | 按 `PatchedAOTAssemblyList` 从裁剪池复制；清单内缺任一文件即中止 | `Assets/Bundles/AOTCode/*.bytes` |

`Compile And Copy Hotfix` 内部固定三步（`BuildProductHelper.CompileAndCopyHotfixInternal`）：

1. `CompileDllCommand.CompileDll(当前 activeBuildTarget)`：编译热更程序集 → `HybridCLRData/HotUpdateDlls/{平台}/Hotfix.dll`；
2. `CopyHotfixCode()`：复制到 `Assets/Bundles/Code/Hotfix.dll.bytes`，并清理不在清单里的旧 `*.bytes*`；
3. `CopyAOTCode()`：按清单从 `HybridCLRData/AssembliesPostIl2CppStrip/{平台}/` 复制到 `Assets/Bundles/AOTCode/`。

> **AOT 是复制，不是编译。** 裁剪池由一次 Player 构建或 `HybridCLR/Generate/All` 生成；池子缺失 / 过期时第 3 步会中止。
>
> **完整出包已内置这三步**：平台 `Debug/Release` 与订单的 `hotfix` 步骤都会调用同一个方法。这个合并菜单只在“只更新热更产物、不出包”时需要；单独点时使用当前工程宏，不会自动套用 `BuildProfile` 的 Debug/Release 设置。

### 6.3 平台组（6 平台 × 3 项）

> 所有 Debug/Release 的公共前置，以及热更、资源、Player 步骤见 6.4；表中的“完整链”即指 6.4。

| 平台 | `构建资源包` | `Debug` | `Release` |
|---|---|---|---|
| Android | `Bundles/Android/DefaultPackage/{版本}` | 完整链 → APK（当前 `AndroidBuildAab=false`）<br>`Builds/Android/Debug/{包名}/{版本}/{时间戳}_v_{版本}_code_{versionCode}.apk`<br>环境 `test` | 同左，目录改为 `Release`；环境 `production`；成功后 `versionCode + 1` |
| iOS | `Bundles/iOS/DefaultPackage/{版本}` | 完整链 → Xcode 工程目录<br>`Builds/iOS/Debug/{包名}/{版本}/{时间戳}_v_{版本}_code_{buildNumber}/`<br>环境 `test` | 同左，目录改为 `Release`；环境 `production`；成功后 `buildNumber + 1` |
| Windows | `Bundles/StandaloneWindows64/DefaultPackage/{版本}` | 完整链 → `Builds/StandaloneWindows64/Debug/{包名}/{版本}/{时间戳}_v_{版本}/{productName}.exe`<br>环境 `test` | 同左，目录改为 `Release`；环境 `production` |
| WebGL | `Bundles/WebGL/DefaultPackage/{版本}` | 完整链 → 目录<br>`Builds/WebGL/Debug/{包名}/{版本}/{时间戳}_v_{版本}/`<br>环境 `test` | 同左，目录改为 `Release`；环境 `production` |
| 微信小游戏 | **与 WebGL 完全相同**（守卫 WebGL）<br>`Bundles/WebGL/DefaultPackage/{版本}` | 骨架：依赖检查 `WeChatWASM` + `WechatFileSystemCreater` → 只计算 WebGL 输出路径 → 转换固定报“未接入”<br>**无产物** | 同左，**无产物** |
| 抖音小游戏 | **与 WebGL 完全相同**（守卫 WebGL）<br>`Bundles/WebGL/DefaultPackage/{版本}` | 骨架：依赖检查 `TTSDK` + `TiktokFileSystemCreater` → 只计算 WebGL 输出路径 → 转换固定报“未接入”<br>**无产物** | 同左，**无产物** |

`构建资源包` 只做一件事：守卫当前 `activeBuildTarget` → YooAsset `ScriptableBuildPipeline` 构建 `DefaultPackage`，版本号为 `yyyy-MM-dd-HHmmssfff`。它**不编译热更、不出 Player**；按 Bundle Builder 窗口的持久化设置决定是否同步到 `Assets/StreamingAssets/yoo`。

### 6.4 Debug/Release 完整链

平台守卫（当前 `activeBuildTarget` 必须匹配）通过后：

1. **应用模式设置**：写入 `BuildProfile` 对应模式的宏、IL2CPP 编译配置、裁剪级别、Development / AllowDebugging。宏串变化会触发域重载，构建由 Pending 机制在重载后续跑；
2. **热更链**：`CompileDll(当前平台)` → `Assets/Bundles/Code/Hotfix.dll.bytes` → `Assets/Bundles/AOTCode/*.bytes`；
3. **资源包**（`m_buildResourceBundleBeforePlayer = 1` 时）：`Bundles/{当前平台}/DefaultPackage/{版本}`，按窗口设置同步 StreamingAssets；
4. **Player**：写入 `Assets/Resources/EnvironmentConfig/EnvironmentConfig.asset`（Debug → `test`，Release → `production`；含 CDN 根与选服策略）→ `BuildPlayer` → 构建结束删除该临时配置；
5. **收尾**：Android `versionCode + 1`，iOS `buildNumber + 1`；渠道身份使用编辑器启动时应用的 `default` 渠道（菜单路径不切渠道）。

当前 `BuildProfile.asset` 的实际值：

| 设置 | Debug | Release |
|---|---|---|
| Development / AllowDebugging | 开 / 开 | 关 / 关 |
| IL2CPP 编译配置 | Debug | Master |
| 托管裁剪 | Medium | Medium |
| 额外宏 | `ENABLE_LOG`、`ENABLE_NETWORK_REQ_LOG`、`ENABLE_NETWORK_RSP_LOG`、`ENABLE_SRDEBUGGER`、`BUILD_ENV_TEST` | `ENABLE_ERROR_AND_ABOVE_LOG`、`BUILD_ENV_RELEASE` |

> `AndroidBuildAab = false`（出 APK）；`BuildResourceBundleBeforePlayer = true`。

### 6.5 构建订单六步与产物

| 步骤 | 逻辑 | 产物 / 落点 |
|---|---|---|
| `prepare` | 校验平台 / 渠道 / 环境，应用变体宏，创建状态 | `Logs/{buildId}/state.json` |
| `channelSdk` | 把渠道 `sdkPackages` 的 zip 解压到 `Assets/Plugins/Android/ChannelSDK/` | 包内 SDK 文件；构建结束回滚 |
| `hotfix` | 同 6.2 的热更链 | `Assets/Bundles/Code/Hotfix.dll.bytes`、`Assets/Bundles/AOTCode/*.bytes` |
| `resource` | YooAsset 构建，按范围决定拷贝 | `Bundles/{BuildTarget}/DefaultPackage/{版本}`；`PkgAndRes` 同步 StreamingAssets；`ResOnly` 不拷贝；`EmptyPkg` 按哨兵 tag 拷贝空集；`PkgOnly` 构建后删除 CDN 版本目录 |
| `player` | 应用渠道身份 → 烘焙 `EnvironmentConfig`（取订单 `environmentId`）→ 构建 Player → 恢复 default 身份 | `Builds/{PlatformId}/{Scope}/{Variant}/{包名}/{版本}/{时间戳}` + `.apk/.aab`，或 `/{productName}.exe`，或目录 |
| `manifest` | 写产物清单 | 产物旁 `manifest.json`（`ResOnly` 写在资源目录内） |

**订单路径与菜单路径的差异**

| 维度 | 菜单路径 | 订单路径 |
|---|---|---|
| 平台目录 | `BuildTarget.ToString()`（Windows 为 `StandaloneWindows64`） | `BuildCatalog.PlatformId`（`Windows`） |
| 环境 | 固定 Debug → `test`、Release → `production` | 取订单 `environmentId` |
| 渠道 | 固定 default（启动时应用） | 按 `channelId` 切换并回滚 |
| 版本号 | 构建后自增 | `buildNumber > 0` 锁定；`0` 不自增并恢复原值 |
| 平台范围 | Android / iOS / Windows / WebGL / 微信 / 抖音 | Android / iOS / Windows / WebGL（`BuildCatalog` 无小游戏平台） |

### 6.6 现状与边界

- 6 个平台资源包入口中，**WebGL / 微信 / 抖音三个是完全相同的调用**（同一 `BuildTarget.WebGL`）。
- 微信 / 抖音的 Debug/Release 仍是骨架：不产出 WebGL Player，也不执行转换。
- 单窗口构建（Phase 1）已加入，旧平台菜单暂保留；窗口与订单路径都走 `BuildRunner`，产物与状态一致。
- 旧菜单路径没有 Play 模式守卫；在 Play 中点出包会触发宏变更 / 域重载，属于已知缺口；单窗口已禁用 Play / 编译 / 导入期间的构建按钮。
- APK / AAB 的 `manifest.json` 写在时间戳文件的父目录（`.../{版本}/`），同包名同版本多次构建会覆盖；目录 / EXE 产物写在各自时间戳目录内。
- `FuMenuPriority.Build.cs` 的 ASMDEF 段（400+）常量当前没有菜单使用。

## 7. 目录结构

```text
Build/
├── Catalog/            # 构建数据与编辑窗口（BuildCatalog*、BuildCatalogWindow）
├── Orders/             # 构建订单、Runner、状态、产物清单、入口（BuildRequest/BuildRunner*/BuildState*/BuildManifest/BuildEntry）
├── ProductHelper/      # 菜单出包管线（BuildProductHelper 及其 Player/Resource/Menus/... 分部）
├── Window/             # 单窗口构建入口（BuildWindow 参数、摘要、持久化）
├── Channel/            # 渠道身份、渠道 SDK 注入、SDK 数据模型
├── Config/             # BuildProfile、构建设置窗口、环境配置烘焙
├── Hotfix/             # 热更 DLL / AOT 元数据复制
├── Data/               # BuildCatalog.asset、BuildProfile.asset、ChannelIcons
└── FuMenuPriority.Build.cs   # Build 菜单 priority 常量
```

## 8. 常见问题（按症状）

| 症状 | 先看这里 |
|---|---|
| 菜单点了立刻返回 | 正常：两阶段构建，等域重载后续跑 |
| batchmode 只跑到 prepare 就退出 | 命令里带了 `-quit`，去掉 |
| versionCode 比预期大 | 菜单路径会自增；订单路径用 `buildNumber` 锁定/恢复 |
| 渠道 SDK 目录残留 | 构建结束/编辑器退出/启动会自动清理；强杀后下次启动清理 |
| 编辑器 Play 分类不对 | 多半是 `Resources/EnvironmentConfig` 构建残留；编辑器重载会自动清，也可手动删 |
| 服务器列表没更新 | 改了 xlsx 但没跑 `gen-client-bin.bat` |
| EmptyPkg 启动报 CDN 为空 | 检查 `BuildCatalog` 对应环境的 `CdnRoot` |
| release 包里能看到 test/pre 地址 | B1 已知边界：客户端表包含全部分类；需要隐藏则构建期裁剪 |

## 9. 注意事项

- **不要手写 `.meta`**：移动 `.cs` / `.asset` 时把对应 `.meta` 一起移动；新目录的 meta 由 Unity 生成。
- **菜单 priority** 用 `FuMenuPriority.Build.cs` 的常量，不写数字。
- **优先用构建订单**：菜单路径保留兼容，不要新增第三条出包流程。
- **热更构建顺序**：DLL → 资源包 → Player，反了会出现“热更行为与代码不符”。
- **签名密码**只存环境变量名（`FU_KEYSTORE_PASS` / `FU_KEYALIAS_PASS`），不落仓库。

## 10. 验证

```bash
bash .claude/fu-unity-compile.sh          # .cs 改动后 0 错误
```

出包后看：

- `Logs/{buildId}/state.json`：六步状态；
- 产物旁 `manifest.json`：版本、产物路径、资源信息；
- 真机按 `.claude/skills/fu-device-build` 的流程安装并看日志。

## 11. 相关文档

- `Unity/Assets/Editor/README.md`：Editor 目录总览；
- `.claude/memory/feature-map/build.md`：功能 → 路径索引；
- `Docs/打包与代码裁剪学习笔记/`：裁剪、清单、APK 结构；
- `.claude/skills/fu-device-build/SKILL.md`：真机/模拟器出包验证；
- `.claude/plans/2026-12-06-build-roadmap.md`、`2026-12-06-runtime-server-selection-design.md`：构建里程碑与 B1 记录。
