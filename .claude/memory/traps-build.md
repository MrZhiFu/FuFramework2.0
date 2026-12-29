# 构建系统诊断表

规范见 `rules/`。本文件只做**症状 → 先查什么**。相关实现见 `Docs/Client/技术教程/构建打包工具链/` 与 `Unity/Assets/Editor/FuFramework/Common/Build/README.md`。

| 症状 | 先查 |
|---|---|
| 同一源码在不同暂存目录构建，宿主程序集摘要不同 | 对照生成器和编译器输入中的源目录绝对路径。用 PathMap 固定构建路径后在两个全新目录复算，保留对真实依赖变化的校验 |
| 停机脚本显示成功，子进程却已报告保存失败 | 释放文件锁仅能证明持锁方退出。核对本次运行标识、每个子进程退出码与结束状态，分别验证正常、非零退出和父进程中断 |
| Editor 正常，Android 热更调用新增 AOT 入口时出现 MethodNotFind | 检查 GenerateAll 期间首次 Player 脚本编译是否失败。后续编译成功仍可能留下按旧 DLL 生成的 link.xml。核对当前热更 DLL 的引用、保留名单与 ManagedStripped 中的方法签名，重新生成并构建后再装机 |
| 条件构建的 NuGet 包列表未报问题，但还原出现 NU1903 | 对齐还原与列包使用的 MSBuild 属性和包源。每套开关分别执行 `dotnet restore --force -p:NuGetAudit=true -p:NuGetAuditMode=all`，检查还原日志中的 NU 告警，再核对发布目录的 `.deps.json` |
| CI 参数含引号或反斜杠时，请求 JSON 解析失败或值改变 | 检查是否把输入直接插值到 JSON 文本。按接收端字段类型构造 Map，使用 `JsonOutput.toJson` 序列化，再用含引号、反斜杠和换行的输入验证解析后的内容与类型 |
| CI 写出请求后 Unity 找不到文件，或日志路径在空格处截断 | 比对代理工作区、写入位置和命令解析后的参数。启动时分别传入加引号的工程、请求和日志绝对路径。用带空格的工作区验证从仓库根和工程根读取同一请求 |
| 资源包构建后 bundle 文件名不带内容哈希，新版本直接覆盖旧文件 | `BuildProductHelper.Resource.cs` 的 `FileNameStyle` 必须是显式 `BundleName_HashName`；不要读本机 EditorPrefs（`BundleBuilderSetting.GetPackageFileNameStyle` 的 key 按机器存），否则不同机器 / CI 产物命名不一致 |
| 回滚后客户端校验失败或反复重新下载 | 回滚依赖旧 bundle 文件仍在 CDN。稳定名命名（`BundleName`）会被新版本覆盖；必须内容寻址（`BundleName_HashName`），且上传不得清空目标目录 |
| 改了 AOT 代码或 `link.xml` 后，资源包里的 AOT 补充元数据与主包不一致 | AOT 补充元数据（裁剪池）只在 Player 构建后更新，而资源构建在 Player 之前。构建管线 `aot` 步骤会自动检查（对比 `Assets/link.xml`、`Assets/Scripts/AOT/**/*.cs`、`ProjectSettings/HybridCLRSettings.asset` 的 mtime）并在缺失/过期时执行 `HybridCLR/Generate/All` |
| 外部命令发布后，远端线上版本号文件名变成了临时名 | 指针文件必须以 `DefaultPackage.version` 文件名上传；`BuildUploader` 用唯一临时目录保持原文件名。命令模板需用 `{file}`，目标以 `/` 结尾 |
| 上传成功但玩家没更新 | 只上传没发布：`DefaultPackage.version` 指针未变。勾选「上传后发布」，或请求 `publish=true` |
| 上传把 report / buildlog / link.xml 也传上去了 | 上传白名单只含 `*.bundle`、`DefaultPackage_*.bytes`、`DefaultPackage_*.hash`；其余文件不应上传 |
| 构建请求勾了上传却被拦下 | 当前环境的 `BundleUploadMode` 为 `None`；到构建基础配置给该环境设置上传方式与目标 |
| 构建报「资源收集器缺少包 DefaultPackage」/ 想改资源包名 | 包名唯一来源是 `GameSetting.DEFAULT_PACKAGE_NAME`（AOT 常量，Inspector 字段已删）；YooAsset 收集器的 `PackageName` 必须与之一致。改包名要同时改常量与收集器，并重新生成首包/CDN（旧 `{包名}.version` 指针不兼容）；收集器配了多个包时只构建这一个并打警告 |
| 验收脚本报 `CDN config missing` | 构建时没勾「上传+发布」，或环境未配置上传方式；`RemoteUpdateConfig.json` 由发布步骤按环境配置的更新策略字段生成，不随资源上传自动产生 |
| 下拉选择的构建范围和实际产出对不上 | 显示标签数组与内部值数组必须同序（按下标一一对应）；只改标签顺序、不改值数组会整体错位（选空包实际出资源包） |
| `CopyHotfixCode` 报热更DLL源目录/文件不存在 | 取源是 `HybridCLRData/HotUpdateDlls/{当前平台}`：先跑构建窗口底部「热更工具（排障）」的「更新热更代码产物 -> Bundle目录」（内部 CompileDll）或 `HybridCLR/Compile/*`。编辑器可编译（`Library/ScriptAssemblies` 新鲜）**不等于**该目录新鲜——两条链路不同 |
| 设备启动崩 `Default constructor not found for type YooAsset.BuiltinFileSystem`（反射构造被裁），或 `Assembly.Load` 抛 `TypeLoadException` | Managed 裁剪砍掉"热更 TypeRef 表里没有的类型"。正式解法：重跑 `HybridCLR/Generate/All` + 把反射创建的类型**手补进 `Assets/link.xml`**（生成器只收集热更直接引用面，YooAsset 内部工厂、编译器优化掉的调用都收集不到，10 包对照实验已实证 Low 下必崩、补名单后消失）。Stripping=Disabled 可整体绕开——仅限临时验证包，正式包不要关 |
| 真机/模拟器启动崩 `il2cpp::os::CpuInfo::Create()`（native SIGABRT/CpuInfo） | **Debug 编译 + 模拟器 x86 转译 arm64 的组合问题，非业务代码**。换 Master/Release 编译（正式包配置）即消失；真机 arm64 原生无此问题。排查时先看 IL2CPP 编译等级 |
| 热更代码改了、包也重装了，设备上行为没变 | 出包顺序反了：资源包早于热更 DLL（`HotFix.Framework.dll.bytes` / `HotFix.Game.dll.bytes`）复制 → 包里是旧 DLL。见 `skills/fu-build-debug` |
| 真机/IL2CPP 下引导行为树资产加载失败 `Unknown managed type referenced: Kurisu.AkiBT.Sequence`（Editor 正常） | 行为树节点用 `[SerializeReference]` 存于 `.asset`，`Sequence` 等内置节点只出现在资产数据、热更代码未直接引用 → `link.xml` 未保留被 IL2CPP 裁剪。修法：在 `Unity/Assets/link.xml` 加 `<assembly fullname="Kurisu.AkiBT" preserve="all" />`（整程序集保留，后续新增内置节点不会再漏）→ 跑 `HybridCLR/Generate/All` 刷新裁剪池 → 重出包验证 |
| 拆分/重命名热更程序集后，行为树等 `[SerializeReference]` 资产在真机报 `Unknown managed type referenced: Hotfix ...`（Editor 正常） | 资产中的类型描述符记录的是**旧程序集名**：AkiBT 行为树 `.asset` 的 `nodeData.nodeType._asm` 与 `references[].type` 的 `asm` 仍写 `Hotfix`，Unity/运行时按旧名解析不到类型。改程序集名必须同步迁移资产里的 `asm` 字段（本项目改为 `HotFix.Game`）并重建资源包；其它 `[SerializeReference]` 资产同理 |
| 打不出可调试包（裁剪/资源模式不对） | 用构建窗口（`FuFramework/Build`）选择「开发版」：模式设置由 `BuildModeConfig` 自动应用并在构建后还原，资源模式按构建范围宏自动（编辑器 EditorSimulate；PkgAndRes / EmptyPkg → HostPlay；PkgOnly → OfflinePlay；WebGL → WebPlay）；手改 PlayerSettings 的临时补丁已废弃 |
| PkgAndRes / EmptyPkg 包断网启动失败、一直弹「重试/退出」 | 预期：两者走 HostPlay，启动第一步就要请求 `RemoteUpdateConfig.json`，失败没有回退内置资源的兜底；纯离线只能用 PkgOnly。PkgAndRes 只是首启下载量小（内置首包为基线、只下差量），并非离线包 |
| 打 Android 包弹 "Active Input Handling is set to Both" 模态框并卡死编辑器（CLI 全超时）；或改了 `activeInputHandler` 后脚本 define 未变、行为照旧 | 模态框阻塞主循环，脚本无法关闭只能人工点一次；Both 在 Android 不受支持——本项输入链路只用旧版 Input（FGUI 未启用 FAIRYGUI_INPUT_SYSTEM、SRDebugger 读 `Input.*`），`activeInputHandler` 应为 0（Input Manager Old），`ProjectSettingEditor` 启动强制 + `BuildProductHelper` 构建前预检；该设置**不触发即时重编译**，define 切换要等下一次脚本编译或重启（验证前强制 `CompilationPipeline.RequestScriptCompilation()`） |
| 打的 APK 没有 Development Build 水印 / 设备探针 6500 端口不起 / `#if DEVELOPMENT_BUILD` 代码整段缺失 | `BuildPipeline.BuildPlayer` **不会**自动把 `EditorUserBuildSettings.development` 转成构建选项——只传 `BuildOptions.None` 就是非 Development 包。API 构建必须显式传 `BuildOptions.Development`（`BuildProductHelper` 已自动转换 `development/allowDebugging`） |
| 打包报 `MethodBridge.cpp DEVELOPMENT flag:0 is inconsistent with EditorUserBuildSettings.development:1` | 打开/关闭了 Development Build 但没重跑生成。在编辑器**手动**重跑 `HybridCLR/Generate/All` 后再打包（长任务不要经 CLI 等待响应，见 AOT 池一行） |
| 构建失败/被中断后「仅复制补充元数据AotDLL -> Bundle目录」报裁剪池缺程序集；或经 CLI 调 `HybridCLR/Generate/AOTDlls`/`Generate/All` 后编辑器卡在 "Checking prerequisites (busy for …)"、CPU 空转、CLI 全超时 | HybridCLR 构建**前** `RecreateDir` 清空裁剪池、成功后回填，中途失败/强杀则池为空——在编辑器菜单手动跑 `HybridCLR/Generate/AOTDlls`，或用池备份/一次成功构建回填；但这类长生成任务经 CLI 驱动会超时断连并让主线程死锁（**必须强杀编辑器**），只在编辑器菜单手动跑，不要经 CLI 等待响应 |
| 编辑器或 headless（`-batchmode`）构建卡在 "Checking prerequisites" / 日志停在 `Detecting Android SDK`、CPU 空转 | 环境缺少 `JAVA_HOME` / `ANDROID_HOME`：Unity 自带 SDK 与 JDK 在 `Editor/Data/PlaybackEngines/AndroidPlayer/{SDK,OpenJDK}`，显式设置后构建通过。不要先怀疑构建代码或 CLI |
| 构建卡在 `Detecting Android SDK` 数分钟以上，Unity 标题显示 `Detecting Android SDK (busy for XX:XX)`，桥全部超时；进程列表有 `java.exe ... SdkManagerCli --list`，其 TCP 连接 ESTABLISHED 到 Google 仓库 IP 但无数据 | 与缺环境变量无关：`sdkmanager --list` 远程抓清单时 JVM 默认超时为无限，网络到 `dl.google.com` 黑洞时永久等待。设**用户级** `SDKMANAGER_OPTS=-Dsun.net.client.defaultConnectTimeout=3000 -Dsun.net.client.defaultReadTimeout=5000` 并重启 Unity；该变量只作用于 `sdkmanager.bat`（含 `%SDKMANAGER_OPTS%`），不影响 Gradle/其它 JVM。实测 `Detecting Android SDK` 从挂死变为 5.3s 通过，远程失败自动回退 `%USERPROFILE%\.android\cache` 本地清单。可手动跑 `java.exe ... SdkManagerCli --list` 复现/验证 |
| 构建停在「已应用变体设置，等待域重载后续跑」很久不动，点一下 Unity 才继续 | `Pending` 续跑与 `ProjectSettingEditor` 的 Input 设置曾用 `EditorApplication.delayCall`（等窗口聚焦）；已统一改为 `EditorApplication.update` 一次性回调（`SchedulePendingTick` / `ScheduleEnsureLegacyInputHandler`）。`fu-unity-compile.sh` 现在会检查 Editor.log 新增 `Reloading assemblies`，未出现则 exit 5，避免把「未生效」误判为通过 |
| 点击 Debug/Release 构建菜单后 CLI 立刻返回、似乎没开始构建；headless（`-batchmode`）第一次运行只应用宏并退出 | 构建为**两阶段**：先改脚本宏触发域重载并立即返回，重载后由 `BuildProductHelper.Pending.cs` 自动续跑（以 `Editor.log` 与 `Builds/<平台>/<模式>/` 产物为准，勿判定失败）；batchmode 不会自动续跑，用两遍法：第一遍应用变体设置，第二遍相同请求再跑，或构建前把变体宏/编译器/Development 预先落盘 |
| 按旧文档或旧模板手动把 Unity 安装目录的 `libil2cpp` 替换为 HybridCLR 版 | 当前 HybridCLR 版本全平台**本地安装即可**，官方明确不需要建立该引用（仅全局安装特殊场景保留）；手动替换会给后续升级带来"先还原原目录"的负担。旧模板里的"打印替换命令"工具应删除 |
| 手动改了包名/应用名/图标/keystore，下次域重载或重启又被改回；或生产渠道构建时包名在编辑器里被重置为 default | `ProjectSettingEditor` 在资源库就绪后调用 `BuildChannelIdentity.ApplyDefaultIdentity()`，default 渠道是唯一基线——要改身份改 `BuildBaseConfig.asset` 的 default 渠道；渠道身份只在 player 步骤前应用、构建结束恢复、域重载重新应用 default，这是预期，检查读包名是否发生在 player 步骤之外 |
| 构建在 player 前失败，state.json 写 `缺少签名密码环境变量` | 本机未设 `FU_KEYSTORE_PASS` / `FU_KEYALIAS_PASS`（User 级设置后需重启 Unity）；密码不落仓库 |
| 设置 Android 图标后没有生效或残留旧图标 | `BuildChannelIdentity` 用 `PlayerSettings.GetIconSizesForTargetGroup` 取槽位数再 `SetIconsForTargetGroup`；空路径写入全 null 清空。修改后需 `AssetDatabase.SaveAssets` 并重新出包 |
| 上一个渠道的 CHANNEL_* 宏残留到下一个渠道 | `BuildProductHelper.Symbols.cs` 会先移除 `BuildBaseConfig.GetAllChannelDefines()` 中的全部渠道宏再追加当前渠道；新增渠道记得把宏填进 `m_defines` |
| versionCode 与预期不符：菜单直出包后比上次大 / 请求构建后等于请求值或构建前值 / 构建在 player 前失败后变成请求值 | 菜单直出包路径经 `OnPostProcessBuild` 全局 +1、请求路径结束时抵消；请求路径默认锁定策略：`buildNumber > 0` 用锁定值、`= 0` 恢复构建前值不自增（发版/CI 必须显式给号），manifest 的 `buildNumber` 记录实际值；失败路径靠预写入的 `buildNumberApplied` 标记在 finally 还原，若复现查该分支 |
| 编辑器 Play 的网关环境或区服与预期不符 | `Resources/EnvironmentConfig/EnvironmentConfig.asset` 是构建期生成物（gitignore）；上次构建中断未删会覆盖编辑器所选环境。`BuildEnvironmentConfigWriter` 的 `[InitializeOnLoadMethod]` 会在非构建的域重载时自动清理，也可手动删目录；正常构建在 player 后删除。检查 GameSetting 的编辑器环境（EditorPrefs）和开发进程的 `FU_DIRECTORY_URL` 覆盖。同一网关返回全部区服；仅有一个区且开放时，自动选中并隐藏列表 |
| batchmode 构建立即退出 / 只跑了 prepare | batchmode 不能带 `-quit`：方法返回即被 Unity 杀掉，域重载续跑不会发生。入口检测到 `-quit` 会报错并 exit 2；正确做法是不带 `-quit`，由 Pending 续跑完成后写 0/1 |
| ResOnly 构建后 `StreamingAssets/yoo` 无改动、`channelSdk`/`player` 步骤显示 `skipped` | 预期行为：ResOnly 用 `EBundledCopyOption.None` 不写内置资源，两步标 skipped；manifest 写在 `Bundles/{平台}/DefaultPackage/{版本}` 内，`artifactPath` 指向该目录；manifest 的 `appVersion/buildNumber` 为空属预期（无 player） |
| PkgOnly 出包后 `Bundles/{平台}/DefaultPackage/{版本}` 目录消失，或 PkgAndRes/ResOnly 的 CDN 版本目录在下一次资源构建后消失 | PkgOnly 删 CDN 版本目录、保留 `OutputCache` 属预期（要留目录用 PkgAndRes）；请求路径需显式 `ClearBuildCacheFiles=false`（显式 copyOption 时）——YooAsset `TaskPrepare` 默认删整个 package 根目录；仍消失时查 `BuildProductHelper.Resource.cs` 的条件与 `OutputCache/buildInfo.log` 的 `Delete package root directory` |
| 回滚面板「资源版本」下拉看不到某个本地版本 | 预期：只列构建状态里 `upload` 步骤 = done 的版本（`ListUploadedVersions` 读 `Unity/Logs/*/state.json`）。未勾上传、`Logs` 被删或更早期无 upload 步骤记录的版本会被隐藏；确认当年构建勾了上传，或点「刷新本地版本列表」重扫（平台切换也会重扫） |
| 改了构建基础配置里的下载并发/重试/时间切片，编辑器里行为没变 | 预期：这三项按**平台**在出包时烘焙进 `EnvironmentConfig`，编辑器 Play（无烘焙配置）用默认 10/3/30。验证真机需重新出包；改完窗口记得保存 BuildBaseConfig |
| 手改平台编号 / 新增同 BuildTarget 平台（微信/抖音）后 CDN 资源 404 | `PlatformId` 由 `BuildTarget` 自动派生且窗口只读，必须等于运行时 `UtilityAOT.Application.PlatformName`（Android/iOS/Windows/WebGL/MacOs）；产物目录、上传目录、`RemoteUpdateConfig` 地址都按它拼。做多小游戏平台前必须先扩展运行时 PlatformName，再改「BuildTarget + Adapter」派生规则 |
| 构建窗口放行后构建才失败，或窗口误拦合法请求 | 窗口 `BuildWindow.CollectErrors` 与 `BuildRunner.ValidateRequest` 是**两套校验**，新增请求约束必须两处同步；已出现过的偏差：自定义模式（窗口只认 dev/release）、上传目标为空（跑到 upload 才失败）、收集器包名校验只在 Runner |
| PkgAndRes 选了「部分首包」后，首包 bundle 数不是预期的子集（0 个或多出很多） | 首包标签必须与 YooAsset **收集组 AssetTags** 完全一致（区分大小写，分号分隔）；`ClearAndCopyByTags` 是 bundle 级命中，未打 tag 的 bundle 不会拷。先在 Bundle Collector 给目标组打 tag（如 `core`），再在窗口/请求填同一串；选了「部分」但标签为空会在窗口校验与资源步骤双重报错 |
| 注入渠道 SDK 后 `Assets/Plugins/Android/ChannelSDK/` 或 `Unity/Logs/channel-sdk-active.json` 残留 | 三道防线：构建 `finally`、`EditorApplication.quitting`、`[InitializeOnLoadMethod]` 启动清理；启动清理会写一条 warning。强杀后下次启动自动清 |
| 渠道 `m_sdkPackages` 写了相对路径却找不到 zip | 路径相对**仓库根**（`Application.dataPath` 上推两级），不是 Unity 工程根 |
| 渠道 SDK 残留被提交进 git | `Unity/.gitignore` 忽略 `Assets/Plugins/Android/ChannelSDK/` 与 `.meta`；根 `.gitignore` 只放行 `Tools/ChannelSdk/README.md` 与 `TestSdk/` |
| 换了渠道 SDK 的 zip，构建却照常通过 / 报「哈希与锁定值不符」 | `m_sdkPackageHashes` 空=不锁定，填了=构建前比对 SHA-256；换包后到渠道编辑窗口点「按 SDK 包计算并填入哈希」显式重算并保存。不要把重算做成选包/保存时自动执行，否则锁定形同虚设 |
| EmptyPkg 构建后 APK 里仍有 bundle / 内置 catalog 的 Entries 非空 | 有人给资源收集组打了哨兵 tag `__EMPTY_PKG__`（`BuildRunner.Scope.cs`）。该 tag 的唯一用途是“命中零 bundle”，任何收集组都不得使用 |
| EmptyPkg 包启动报「CDN 根地址为空」 | 构建环境的 `BuildBaseConfig.CdnRoot` 为空；`BuildEnvironmentConfigWriter` 与 `BuildProductHelper.TryValidateEmptyPkgRuntimeConfig` 会拦截。当前 test/pre/production 的 CDN 均为占位地址，上线前替换 |
| EmptyPkg 出包后 ProjectSettings 残留 `BUILD_SCOPE_EMPTY_PKG` | 该宏必须在 `BuildProductHelper.sr_managedSymbols`；残留会让后续所有 Player 包强制 HostPlay |
| EmptyPkg CDN 请求 404 | 资源必须扁平放到 `CDN/{platform}/v{major.minor}/`；`RemoteUpdateConfig.ResDownloadUrl` 以 `/` 结尾，`{0}` 被替换成 `v1.0` |
| AOT 里 Newtonsoft 反序列化的 DTO 真机全默认值（如 `ResDownloadUrl == null`，随后 `string.Format` 抛 `Parameter name: format`） | IL2CPP 裁剪把只有反射调用点的属性 setter 删了（类级 `[UnityEngine.Scripting.Preserve]` 实测保不住成员）。必须在 `Unity/Assets/link.xml` 给该类型 `preserve="all"`；验收：解包 APK 在 `global-metadata.dat` 里能搜到 `set_Xxx` |
| 菜单构建中途编辑器被杀掉后，脚本宏 / IL2CPP / Development 永久停留在构建时的值 | 续跑路径不能在构建前清 EditorPrefs 原设置备份：只清 SessionState，构建结束 `finally` 恢复设置后再清 prefs（与请求路径一致）。否则下次启动没有备份可恢复 |
| 改了渠道的 CDN 子目录但资源下载地址没变 | 本项目不消费渠道级 CDN 子目录，资源 CDN 按环境 `CdnRoot` 统一；原 `cdnSubdir` 字段已从 `BuildChannelDefinition` 移除 |
| 修改渠道 `Channel Id` 后，历史构建请求/清单找不到渠道 | `Channel Id` 是请求、state、manifest 的唯一锚点；编辑器窗口已改为只读，新建渠道自动分配 ID，禁止在界面改 |
| 每次 Play 的 EditorSimulate 构建报「The referenced script ... is missing」并回退默认配置 | `Assets/Resources/YooAssetSettings.asset` 的 `m_Script` 被清成了 `{fileID: 0}`（历史上曾被提交成 0）。恢复为 `{fileID: 11500000, guid: 5bd1afdce9715f84eb4cbc901922afc2, type: 3}`——GUID 以 `Packages/com.tuyoogame.yooasset/Runtime/Settings/YooAssetSettings.cs.meta` 实况为准（当前 3.0.5 为该值）；验收看 Editor.log 出现 `YooAssetSettings loaded successfully.` |
| 在 YooAsset Bundle Builder 窗口选了 Bundle/Manifest Encryptor，构建出来的资源仍是明文 | 加密器选择存在 `BundleBuilderSetting`（EditorPrefs），只有 Bundle Builder 窗口自己的构建路径会读取；本项目 `BuildProductHelper.Resource.cs` 自己构造 `ScriptableBuildParameters`，必须显式给 `BundleEncryptor / ManifestEncryptor` 赋值。当前由构建基础配置的平台「资源加密」开关 + AES/XOR 加密器实现，不要依赖窗口里的 EditorPrefs 选择 |
| WebGL 包开启资源加密后加载失败 / `Aes.Create()` 返回 null 或抛 `PlatformNotSupportedException` | WebGL 没有可用的 BCL AES。构建期按 `BuildTarget.WebGL` 自动切到纯托管 `XorStream`，运行期按烘焙算法解密；不要在 WebGL 上强行用 AES。XOR 属混淆级，不是密码学安全 |
| 改了资源加密密钥 / 开关后，旧包能启动但资源 404、清单解析失败 | 加密改变包格式与清单文件名内容，旧包与旧资源不兼容。必须同一轮重新出包 + 重新上传整套资源；密钥变更也会使旧资源无法解密 |
| 改了存档加密密钥/开关后旧存档全部被判损坏（隔离为 `.corrupt`） | 存档加密密钥在构建期通过平台开关 `EncryptSaves` + 环境变量 `FU_SAVE_ENCRYPTION_KEY` 烘焙进 `EnvironmentConfig`；旧密文只能用旧密钥解密，换密钥等于重置旧存档。密钥放构建机/CI 环境变量，`BuildBaseConfig` 只存变量名 |
| 资源加密构建报「环境变量 FU_RESOURCE_ENCRYPTION_KEY 未设置或为空」 | 密钥值只放构建机/CI 环境变量，`BuildBaseConfig` 只存变量名；User 级设置后需重启 Unity（或当前会话用进程级变量兜底），CI 用 Secret 注入。窗口只显示已设置/无效，不显示密钥 |
| 首包标签拼写错误，构建“成功”但首包实际 0 个 bundle | 现在资源步骤会拿标签与 `AssetBundleCollectorSetting` 的实际 `AssetTags` 比对，不存在即失败；但仍要保证标签区分大小写、与收集组完全一致 |
| CLI 回滚把指针切到了 CDN 上不存在的版本 | `PublishVersionById` 现在校验 `ListUploadedVersions`（`Unity/Logs/*/state.json` 的 upload=done）；没上传记录会拒绝。CI 临时工作区没有历史 Logs 时，回滚需在保留 Logs 的机器上执行 |
| 发布成功但 `versions.json` 没记录 / 记录与线上不一致 | 发布改为先写记录再切指针，指针切换失败会恢复旧记录；记录写入失败会让发布失败。外部命令模式没有本地 `versions.json`，发布状态只在本地目录模式可见 |
| 上传日志成功但 CDN 目标缺文件 | 本地目录模式上传后会回读校验（数量、长度、清单/哈希 SHA-256）；外部命令模式无法回读，以命令退出码为准，需要更强校验时在外部命令后自行校验或改用本地挂载目录 |
| 切换环境后备用下载地址仍指向主地址 | `RemoteUpdateConfig.json` 的 `ResDownloadBackupUrl` 现在取环境的 `m_resDownloadBackupCdnRoot`；为空才回落到主地址。填了独立备用根地址后需重新发布才会更新配置 |
| 选了 gray 发布，结果全量玩家都更新了 | 旧实现 gray 仍会切主指针。现在 gray 只写 `RemoteUpdateConfig` 的 `GrayResVersion/GrayRatio/GraySalt/GrayWhitelist`，不动 `DefaultPackage.version`；转正必须用 `release` 发布同版本，急停把 `GrayRatio` 改成 0（白名单设备仍可进入灰度） |
| 灰度比例改了，客户端还是旧比例 | `RemoteUpdateConfig.json` 客户端请求已追加 `?t=<ticks>`；若自有 CDN 忽略 query，仍需对配置文件设短缓存或发布后刷新 |
| 同一设备一会灰度一会正式 / 灰度名单用户被随机分走 | 分流是 `Hash(salt + SystemInfo.deviceUniqueIdentifier) % 10000`，salt 在灰度周期内不能改；白名单优先于比例。重装/系统变更可能导致设备 ID 变化，需要稳定身份时改用账号 ID |
| PkgOnly 包收不到灰度 | 预期：PkgOnly/Offline 不请求 `RemoteUpdateConfig.json`，灰度只对 PkgAndRes / EmptyPkg / WebPlay 生效 |
| 灰度清单缺失或损坏导致启动失败 | 客户端会先尝试灰度清单，失败自动回退正式版本并记录日志；灰度清单成功后下载失败仍按现有重试/退出处理，不混用两版本缓存 |
