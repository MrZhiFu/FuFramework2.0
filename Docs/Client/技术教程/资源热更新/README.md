# 资源热更新

[客户端文档首页](../../README.md) · [技术教程](../../README.md#技术教程)

> 面向小白的系列自学资料。每篇都从 **What（是什么）→ Why（为什么这样设计）→ How（真实代码怎么走）** 三个维度展开，
> 每篇末尾附自测题与答案，方便随学随考。
> 内容基于仓库真实代码，可边读边对照：构建侧在 `Unity/Assets/Editor/FuFramework/Common/Build/`，
> 运行期在 `Unity/Assets/Scripts/AOT/Launch/`，本地 CDN 在 `Tools/HttpCDN/`。

## 它解决什么问题

一句话：**让已经装到玩家手机上的包，不重新安装也能拿到最新的资源**——图片、配置表、界面包，甚至热更代码本身。

和它相对的是"整包更新"：出新 APK → 上架应用商店 → 玩家重新下载安装。资源热更只传变化的部分，玩家下次启动自动拉取，量级从几十 MB 的 APK 降到几百 KB 的差量 bundle。

> **注意**：本项目的 HybridCLR 热更 DLL 也打包在资源包里（`defaultpackage_assets_bundles_code.bundle` 与 `aotcode.bundle`），
> 所以"资源热更链"同时也是"代码热更链"——热更 DLL 更新走的完全是同一套下载与加载流程。

## 篇目导航

| 篇 | 主题 | 关键词 |
|----|------|--------|
| [01 · 资源热更全景](01-资源热更全景.md) | 一条资源从构建到设备的一生 | 构建 → CDN 目录 → 版本指针（线上版本号） → 启动链 → 下载 → 加载 Hotfix |
| [02 · 构建侧：资源目录怎么产出来](02-构建侧-资源目录怎么产出来.md) | 四种构建范围与产物目录 | `BuildRequest`、`BuildRunner`、`Bundles/{平台}/DefaultPackage/{版本}/`、StreamingAssets 首包 |
| [03 · 运行期：启动链怎么拉资源](03-运行期-启动链怎么拉资源.md) | 启动时的完整资源链路 | `RemoteUpdateConfig`、版本、清单、差量下载、3 次重试、错误弹窗 |
| [04 · 资源运行模式](04-资源运行模式.md) | 什么时候走 CDN、什么时候读内置 | `EditorSimulate` / `OfflinePlay` / `HostPlay` / `WebPlay` / `CustomPlay`、文件系统组合 + 启动链分支 |
| [05 · 发布侧：上传与版本指针（线上版本号）](05-发布侧-上传与版本指针.md) | 上传 ≠ 发布 | `DefaultPackage.version`、回滚、环境 CDN 根、构建窗口已内置上传/发布 |
| [06 · 本地 CDN 验证链路](06-本地CDN验证链路.md) | 在自己电脑上模拟一套 CDN | 构建系统上传/发布、miniserve、`adb reverse`、一键验收脚本 |
| [07 · 常见疑问](07-常见疑问.md) | 高频困惑集中答疑 | 编辑器热更、上传了不生效、两个版本的区分、强更、扁平目录 |
| [08 · 首次上线与热更把控](08-首次上线与热更把控.md) | 首发包型选择、上线配置与热更流程把控 | EmptyPkg / PkgAndRes / PkgOnly、上传≠发布、回滚、断网约束 |

## 使用建议

- **学习路线**：01（全景）→ 02（构建侧）→ 03（运行期）→ 04（运行模式）→ 05（发布）→ 06（上手验证）→ 07（查漏）→ 08（上线实战）。
- **先做题再对答案**：答错就回到对应小节重读，别直接看答案。
- **边读边对照代码**：关键实现都给了真实文件路径与行号。
- **想动手**：第 6 篇给了从"出资源"到"真机热更成功"的完整命令序列。

## 术语约定（贯穿全篇）

- **资源包**：YooAsset 的 `DefaultPackage`，由若干 bundle + 清单 + 版本文件组成。
- **CDN 目录**：构建产出的、准备上传到服务器的那个版本目录，形如 `Bundles/Android/DefaultPackage/{版本号}/`。
- **首包（内置包）**：随 APK 打进 `Assets/StreamingAssets/yoo/DefaultPackage/` 的那一份；`PkgOnly` 包由 `OfflinePlayMode` 直接读取，`PkgAndRes` / `EmptyPkg` 由 `HostPlayMode` 当本地基线。
- **版本指针（线上版本号）**：CDN 上的 `DefaultPackage.version` 文件，内容就是当前线上资源版本号；换它 = 发布。
- **清单（Manifest）**：`DefaultPackage_{资源版本}.bytes`，记录每个 bundle 的文件名、哈希、大小，客户端用它和本地账本比对出差量；配套 `.hash` 是清单自身的哈希。
- **HostPlay**：YooAsset 的联机模式，资源从 CDN 下载到沙盒缓存；**OfflinePlay**：只读 APK 内置资源。
- **App 版本**：`ProjectSettings.asset` 的 `bundleVersion`（如 `1.0`），决定 CDN 上的目录名 `v1.0`。
- **资源版本**：构建时生成的时间戳（如 `2026-12-06-215051749`），每次构建都不同。

## 相关文档

- [构建打包工具链](../构建打包工具链/README.md) · [四种构建范围](../构建打包工具链/05-四种构建范围.md) · [上传与发布](../构建打包工具链/10-上传与发布.md)
- [打包与代码裁剪](../打包与代码裁剪/README.md)
- 功能索引：`.claude/memory/feature-map/build.md`、`launch.md`
- 踩坑记录：`.claude/memory/traps-tooling.md`（EmptyPkg 404、`{0}` 替换等）、`.claude/memory/traps-build.md`（命名、AOT 补充元数据、上传发布）
- 出包与验证：开发版出包 `.claude/skills/fu-build-debug/SKILL.md`、真机验证 `.claude/skills/fu-device-verify/SKILL.md`、正式构建发布 `.claude/skills/fu-build-release/SKILL.md`

## 外部参考

- [YooAsset 官方 · 资源构建](https://www.yooasset.com/docs/guide-editor/AssetBundleBuilder)
- [YooAsset 热更新完整流程实战（上传流程与增量上传）](https://juejin.cn/post/7704869487622979627)
- [YooAsset 生态 · UOS CDN 与服务器部署（版本化上传/索引/回滚）](https://juejin.cn/post/7706766580286275638)
- [YooAsset + UOS CDN 云服务部署实战](https://www.cnblogs.com/wgwyanfs/p/20092882)
- [Addressables · 内容更新构建（catalog = 版本指针）](https://docs.unity3d.com/Packages/com.unity.addressables@2.7/manual/content-update-builds-overview.html)
- [Revolution · 腾讯云 COS 热更发布工具（生成 ossutil/coscmd/aws 上传脚本，bundle 先、清单后）](https://github.com/Yokino337088/Revolution/blob/ab2feb9d7e94aa2d697373f106cd4083fbf86322/Revolution.Document/%E7%83%AD%E6%9B%B4%E6%96%B0/RevHotUpdate%E6%8A%80%E6%9C%AF%E6%96%B9%E6%A1%88.md)
