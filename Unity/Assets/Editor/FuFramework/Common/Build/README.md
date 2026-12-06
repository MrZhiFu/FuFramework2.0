# FuFramework 构建打包工具（Common/Build）

## 1. 简介

一句话：**把「选平台 / 渠道 / 环境 → 编译热更 → 打资源包 → 出 APK」串成一条可重复的链路。**

本目录是 Unity **编辑器专用**（`Unity.Editor` 程序集）的打包工具，不参与运行时。日常出包、CI 出包、渠道包、EmptyPkg 空包都由这里驱动。

## 2. 特性

- **两种入口**：菜单一键出包（日常）与 JSON 构建订单（CI / 自动化）。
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

菜单出包走的是同一条 Player 管线，只是入口不同。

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
2. `FuFramework/Build/<平台>/{Debug,Release}` 出包；
3. 菜单路径会自动映射环境：**Debug → test，Release → production**。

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

## 6. 目录结构

```text
Build/
├── Catalog/            # 构建数据与编辑窗口（BuildCatalog*、BuildCatalogWindow）
├── Orders/             # 构建订单、Runner、状态、产物清单、入口（BuildRequest/BuildRunner*/BuildState*/BuildManifest/BuildEntry）
├── ProductHelper/      # 菜单出包管线（BuildProductHelper 及其 Player/Resource/Menus/... 分部）
├── Channel/            # 渠道身份、渠道 SDK 注入、SDK 数据模型
├── Config/             # BuildProfile、构建设置窗口、环境配置烘焙
├── Hotfix/             # 热更 DLL / AOT 元数据复制
├── Data/               # BuildCatalog.asset、BuildProfile.asset、ChannelIcons
└── FuMenuPriority.Build.cs   # Build 菜单 priority 常量
```

## 7. 常见问题（按症状）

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

## 8. 注意事项

- **不要手写 `.meta`**：移动 `.cs` / `.asset` 时把对应 `.meta` 一起移动；新目录的 meta 由 Unity 生成。
- **菜单 priority** 用 `FuMenuPriority.Build.cs` 的常量，不写数字。
- **优先用构建订单**：菜单路径保留兼容，不要新增第三条出包流程。
- **热更构建顺序**：DLL → 资源包 → Player，反了会出现“热更行为与代码不符”。
- **签名密码**只存环境变量名（`FU_KEYSTORE_PASS` / `FU_KEYALIAS_PASS`），不落仓库。

## 9. 验证

```bash
bash .claude/fu-unity-compile.sh          # .cs 改动后 0 错误
```

出包后看：

- `Logs/{buildId}/state.json`：六步状态；
- 产物旁 `manifest.json`：版本、产物路径、资源信息；
- 真机按 `.claude/skills/fu-device-build` 的流程安装并看日志。

## 10. 相关文档

- `Unity/Assets/Editor/README.md`：Editor 目录总览；
- `.claude/memory/feature-map/build.md`：功能 → 路径索引；
- `Docs/打包与代码裁剪学习笔记/`：裁剪、清单、APK 结构；
- `.claude/skills/fu-device-build/SKILL.md`：真机/模拟器出包验证；
- `.claude/plans/2026-12-06-build-roadmap.md`、`2026-12-06-runtime-server-selection-design.md`：构建里程碑与 B1 记录。
