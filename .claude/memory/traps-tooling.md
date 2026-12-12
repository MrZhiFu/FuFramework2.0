# 工具链诊断表

规范见 `rules/tooling/`。本文件只做**症状 → 先查什么**。

| 症状 | 先查 |
|---|---|
| 读控制台第一次有数据，第二次全空 | 控制台读取是消费式的（读完即清零） |
| Play 中改代码/刷新资源报阻断 | 资源库操作在 Play 下被阻断，需先停 Play |
| 探针日志轮询一直空转 | 探针输出的实际级别被抬升（不是普通日志）；优先改用结果文件轮询 |
| 资源加载时序问题在编辑器里复现不出 | 编辑器模拟模式下加载恒约 1 帧，需切真实 PlayMode |
| 反射调用带可变参数的方法抛参数个数异常 | 可变参数需显式传空数组 |
| 新增菜单的排序不如预期 | 是否绕过优先级常量直接写了数字 |
| 批量改名后出现莫名的类型名缺失 | `-replace` 大小写不敏感；改用 `-creplace` 并立即编译验证 |
| 脚本里的中文变成乱码 | 无 BOM 脚本按 ANSI 读；字面量保持纯 ASCII |
| 文件末尾反复出现无换行 diff | Rider 保存会删末尾换行；约定是**保留**换行（`insert_final_newline = true`），不要把它当事故去改 |
| 网络异常逃过 `is SocketException` 判断，冒成未知错误 | `Task.Wait(ms)` 在任务故障时**抛 `AggregateException`** 而非返回 false；先 catch 再 `GetBaseException()` |
| 错误消息尾部跟一大串不可见字符 | Unity Mono 的 `SocketException.Message` 尾部带 237 个 NUL（与文本长度无关）；嵌入消息前 `TrimEnd('\0')` |
| bridge 里新加的处理器被 CLI 报 Unknown tool，或自定义工具注册被静默跳过 | 工具名清单由 bridge 提供给 CLI；自定义工具需 `[UnityCliTool]` + `public static` **同步**方法，名字须匹配 `[a-z][a-z0-9_]*` 且不得与路由表重名（见 `rules/tooling/unity-cli.md`） |
| 编辑器里 HTTP 接口正常，**真机/模拟器**上点了没反应，日志 `Curl error 7` / `Cannot connect to destination host` | 设备上的 `127.0.0.1` 指设备自己，不是 PC。`bash .claude/fu-device-probe.sh reverse` 把端口映射回本机，或把 `GameSetting` 的「本地调试服地址」改成 PC 局域网 IP。地址来源见 `Hotfix/Game/Network/GameApiUrl.cs` |
| MonoBehaviour 新增 `[SerializeField]` 字段后，Inspector 里看不到（编译却是 0 错误） | 该类有自定义 `[CustomEditor]`，面板是**手写逐字段绘制**的。新字段必须同步加到 Inspector 的 `FindProperty` + `PropertyField`，否则永远不显示。找 `Editor/**/*Inspector.cs` 里 `CustomEditor(typeof(该类))` |
| `CopyHotfixCode` 报热更DLL源目录/文件不存在 | 取源是 `HybridCLRData/HotUpdateDlls/{当前平台}`：先跑构建窗口底部「热更工具（排障）」的「更新热更代码产物 -> Bundle目录」（内部 CompileDll）或 `HybridCLR/Compile/*`。编辑器可编译（`Library/ScriptAssemblies` 新鲜）**不等于**该目录新鲜——两条链路不同 |
| 编辑器编译通过，**打 Player 包**却报 `CS0234 命名空间不存在` | 该命名空间整目录在某个 `#if` 里（如 `#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD`），而文件顶部的 `using` 在 `#if` 外。Player 编译时符号没定义、目录被剔除，`using` 就悬空了。**必须把引用写成 `#if` 块内的全限定名**，不要靠顶部 using |
| 打包报 `MethodBridge.cpp DEVELOPMENT flag:0 is inconsistent with EditorUserBuildSettings.development:1` | 打开/关闭了 Development Build 但没重跑生成。`HybridCLR/Generate/All`（后台跑，别等 CLI 响应） |
| 设备启动崩 `Default constructor not found for type YooAsset.BuiltinFileSystem`（反射构造被裁），或 `Assembly.Load` 抛 `TypeLoadException` | Managed 裁剪砍掉"热更 TypeRef 表里没有的类型"。正式解法：重跑 `HybridCLR/Generate/All` + 把反射创建的类型**手补进 `Assets/link.xml`**（生成器只收集热更直接引用面，YooAsset 内部工厂、编译器优化掉的调用都收集不到，10 包对照实验已实证 Low 下必崩、补名单后消失）。Stripping=Disabled 可整体绕开——仅限临时验证包，正式包不要关 |
| 真机/模拟器启动崩 `il2cpp::os::CpuInfo::Create()`（native SIGABRT/CpuInfo） | **Debug 编译 + 模拟器 x86 转译 arm64 的组合问题，非业务代码**。换 Master/Release 编译（正式包配置）即消失；真机 arm64 原生无此问题。排查时先看 IL2CPP 编译等级 |
| 热更代码改了、包也重装了，设备上行为没变 | 出包顺序反了：资源包早于 `Hotfix.dll.bytes` 复制 → 包里是旧 DLL。见 `skills/fu-device-build` |
| 打不出可调试包（裁剪/资源模式不对） | 用构建窗口（`FuFramework/Build`）选择「开发版」：模式设置由 `BuildModeConfig` 自动应用并在构建后还原，资源模式按平台自动（编辑器 EditorSimulate / 设备 OfflinePlay / WebGL WebPlay），见下节「构建模式配置」；手改 PlayerSettings 的临时补丁已废弃 |
| EditorWindow 的样式改了但表现像"代码没生效"（跨 domain reload/重启后回退旧值） | GUIStyle 字段会被 EditorWindow **序列化持久化**——恢复的是首次的旧值。样式字段必须 `[NonSerialized]` |
| Play 中改代码编译完成后行为没变 | 项目是 Recompile After Finished Playing：编译完成但**推迟到退出 Play 才 reload**。改代码后必须 stop_game→play_game 完整循环 |
| 调试面板正常显示但功能（如录制）永不生效 | DebugWindowBase.OnEnable 早于 Hotfix 程序集加载，OnPanelEnabled 里依赖反射的初始化**静默跳过**。凡迁移 DebugWindowBase 的窗口，OnRefresh 开头必须补应用一次（SetDebugRecording 幂等） |
| 面板点击"清空记录"等同帧切换空/非空列表报 Invalid GUILayout state | 空/非空两分支的 **GUILayout 组序列必须一致**（两分支统一先 GetRect 再分支，空提示用 GUI.Label 画在 Rect 内）。只报一帧、无法从 console 堆栈定位 |
| 反射调用带 `params` 的方法抛参数个数异常 | `Invoke` 参数个数必须与签名完全一致，`params` 不会自动补：`GetLanguageText(key, params object[])` 需 `new object[] { key, new object[0] }` |
| 打 Android 包时 Unity 弹出 "Active Input Handling is set to Both" 模态框，**编辑器整个卡住、所有 CLI 命令超时**（非拒绝连接） | 模态框阻塞主循环，脚本无法关闭，只能人工点一次。根因：Both 在 Android 不受支持。本项目输入链路只用旧版 Input（FGUI 未启用 FAIRYGUI_INPUT_SYSTEM、SRDebugger 读 `Input.*`），`activeInputHandler` 应为 0（Input Manager Old）——`ProjectSettingEditor` 启动强制 + `BuildProductHelper` 构建前预检（Both 时直接报错中止） |
| 改了 Active Input Handling（`activeInputHandler`）后脚本 define 未变、行为照旧 | 该设置**不触发即时重编译**；define 切换要等下一次脚本编译或编辑器重启。验证前强制 `CompilationPipeline.RequestScriptCompilation()` 或重启编辑器 |
| 编辑器明明在线，CLI 却全部超时；`~/.unity-cli/editors/<pid>.json` 的 `port` 不是 6400 | 长构建/域重载后 bridge 回退到新端口（如 6401），旧 6400 监听残留仍接受连接但不响应——表现为**超时而非拒绝**。用 `UNITY_CLI_PORT=<发现文件里的 port>` 显式指定；重启编辑器通常恢复 6400 |
| 打的 APK 没有 Development Build 水印 / 设备探针 6500 端口不起 / `#if DEVELOPMENT_BUILD` 代码整段缺失 | `BuildPipeline.BuildPlayer` **不会**自动把 `EditorUserBuildSettings.development` 转成构建选项——只传 `BuildOptions.None` 就是非 Development 包。API 构建必须显式传 `BuildOptions.Development`（`BuildProductHelper` 已自动转换 `development/allowDebugging`） |
| 设置 `PlayerSettings.SplashScreen.show = false` 后读回仍是 true；仓库里 Splash 开关反复 0↔1 | **Unity Personal 许可证强制显示 Splash**，关闭写入被静默忽略（Pro 才有效），且每次保存/重载都可能改写序列化值。不是代码问题；`ProjectSettingEditor` 已不再强制 Splash（避免反复 diff），提交时保留 Unity 强制后的值 |
| 一次 `execute_menu_item` 却产生两次构建 / 两份产物（相邻两份 APK、双份资源包） | CLI 的 unityd 连接超时后会回退直连并**重发命令**（日志 `unityd unavailable; falling back to direct TCP`）。长菜单操作会被执行两次；按产物时间/版本号可识别重复 |
| 构建失败（签名弹窗、keystore 缺失等）之后，「仅复制补充元数据AotDLL -> Bundle目录」报清单内程序集在裁剪池中缺失 | HybridCLR 构建**前**会 `RecreateDir` 清空裁剪池、成功构建后才回填——中途失败或被强杀/重启中断则池为空。回填方式：**在编辑器菜单手动**执行 `HybridCLR/Generate/AOTDlls`，或用池备份/一次成功构建回填；**池为空时不要经 CLI 触发 AOTDlls**（见下一条死锁） |
| 通过 CLI 调 `HybridCLR/Generate/AOTDlls` / `Generate/All` 后，编辑器卡在 Unity 窗口 "Checking prerequisites (busy for …)"、进程 CPU 空转、所有 CLI 超时 | 长生成任务经 CLI 驱动会超时断连并让编辑器主线程死锁，**必须强杀编辑器**。这类任务只在编辑器菜单手动跑，不要经 CLI 等待响应 |
| 编辑器或 headless（`-batchmode`）构建卡在 "Checking prerequisites" / 日志停在 `Detecting Android SDK`、CPU 空转 | 环境缺少 `JAVA_HOME` / `ANDROID_HOME`：Unity 自带 SDK 与 JDK 在 `Editor/Data/PlaybackEngines/AndroidPlayer/{SDK,OpenJDK}`，显式设置后构建通过。不要先怀疑构建代码或 CLI |
| 构建卡在 `Detecting Android SDK` 数分钟以上，Unity 标题显示 `Detecting Android SDK (busy for XX:XX)`，桥全部超时；进程列表有 `java.exe ... SdkManagerCli --list`，其 TCP 连接 ESTABLISHED 到 Google 仓库 IP 但无数据 | 与缺环境变量无关：`sdkmanager --list` 远程抓清单时 JVM 默认超时为无限，网络到 `dl.google.com` 黑洞时永久等待。设**用户级** `SDKMANAGER_OPTS=-Dsun.net.client.defaultConnectTimeout=3000 -Dsun.net.client.defaultReadTimeout=5000` 并重启 Unity；该变量只作用于 `sdkmanager.bat`（含 `%SDKMANAGER_OPTS%`），不影响 Gradle/其它 JVM。实测 `Detecting Android SDK` 从挂死变为 5.3s 通过，远程失败自动回退 `%USERPROFILE%\.android\cache` 本地清单。可手动跑 `java.exe ... SdkManagerCli --list` 复现/验证 |
| `eval_csharp` 里用 `EditorApplication.delayCall` 调度后台执行，CLI 返回成功但事后毫无动静 | Unity 的 `delayCall` 在编辑器失去焦点时会等待聚焦（bridge 源码 `EvalCompiler.WarmUpWhenIdle` 的注释亦说明此点）；后台自动化改用 `EditorApplication.update` 一次性回调（回调内先 `-=` 再执行），update 在后台仍会 tick |
| 构建停在「已应用变体设置，等待域重载后续跑」很久不动，点一下 Unity 才继续 | `Pending` 续跑与 `ProjectSettingEditor` 的 Input 设置曾用 `EditorApplication.delayCall`（等窗口聚焦）；已统一改为 `EditorApplication.update` 一次性回调（`SchedulePendingTick` / `ScheduleEnsureLegacyInputHandler`）。`fu-unity-compile.sh` 现在会检查 Editor.log 新增 `Reloading assemblies`，未出现则 exit 5，避免把「未生效」误判为通过 |
| headless（`-batchmode`）构建请求第一次运行只应用宏并退出、没有出包 | 改宏触发域重载，batchmode 不会自动续跑。两遍法：第一遍应用变体设置，第二遍用相同请求再跑；或构建前把变体宏/编译器/Development 预先落盘 |
| 点击 Debug/Release 构建菜单后 CLI 立刻返回、似乎没开始构建 | 构建为**两阶段**设计：先改脚本宏触发域重载并立即返回，重载后由 `BuildProductHelper.Pending.cs` 自动续跑。以 `Editor.log` 与 `Builds/<平台>/<模式>/` 产物为准，勿判定失败 |
| 按旧文档或旧模板手动把 Unity 安装目录的 `libil2cpp` 替换为 HybridCLR 版 | 当前 HybridCLR 版本全平台**本地安装即可**，官方明确不需要建立该引用（仅全局安装特殊场景保留）；手动替换会给后续升级带来"先还原原目录"的负担。旧模板里的"打印替换命令"工具应删除 |
| 编辑器反复弹 "native platform backends for the new input system are not enabled ... RESTART" | Input System 包已安装但 `Active Input Handling = Old`：该提示每次域重载都弹（包内 `InputSystem.ShowRestartWarning`，`s_SystemObject` 不持久）。本项目输入走旧版 Input，包仅为 bridge 输入工具而装——把 bridge 对包的依赖一并剥离、移除包即根除 |
| 移除/未安装某包后，第三方插件报 `CS0103`（如 `MMNVRumble` 不存在） | 插件把可选能力绑定在"包存在"上：NiceVibrations 的 Rumble 程序集用 `defineConstraints: MOREMOUNTAINS_INPUTSYSTEM_INSTALLED` 绑定 Input System，且调用处由项目宏 `MOREMOUNTAINS_NICEVIBRATIONS_RUMBLE` 开启。项目未用手柄震动时，**去掉平台宏即可**，无需删插件或改厂商代码 |
| 手动改了包名 / 应用名 / 图标 / keystore，下次域重载或重启又被改回 | `ProjectSettingEditor` 现在会在资源库就绪后调用 `BuildChannelIdentity.ApplyDefaultIdentity()`，default 渠道是唯一基线；要改身份改 `BuildBaseConfig.asset` 的 default 渠道 |
| 生产渠道包名正确但编辑器里被重置为 default | 身份在 player 步骤前应用、构建结束恢复；域重载会重新应用 default，这是预期。检查是否在 player 步骤之外读包名 |
| 构建在 player 前失败，state.json 写 `缺少签名密码环境变量` | 本机未设 `FU_KEYSTORE_PASS` / `FU_KEYALIAS_PASS`（User 级设置后需重启 Unity）；密码不落仓库 |
| 设置 Android 图标后没有生效或残留旧图标 | `BuildChannelIdentity` 用 `PlayerSettings.GetIconSizesForTargetGroup` 取槽位数再 `SetIconsForTargetGroup`；空路径写入全 null 清空。修改后需 `AssetDatabase.SaveAssets` 并重新出包 |
| 上一个渠道的 CHANNEL_* 宏残留到下一个渠道 | `BuildProductHelper.Symbols.cs` 会先移除 `BuildBaseConfig.GetAllChannelDefines()` 中的全部渠道宏再追加当前渠道；新增渠道记得把宏填进 `m_defines` |
| 菜单直出包后 versionCode 比上一次大 | `OnPostProcessBuild` 每次成功构建 Android 全局 +1（菜单直出包路径）；请求路径在结束时抵消自增，见下条 |
| 请求构建后 `ProjectSettings.asset` 的 versionCode 等于请求值或构建前值（未 +1） | 默认锁定策略：`buildNumber > 0` 用锁定值；`buildNumber = 0` 也恢复为构建前值，不再自增，发版/CI 必须显式给号。manifest 的 `buildNumber` 记录实际参与构建的值 |
| 编辑器 Play 的服务器分类/列表与预期不符 | `Resources/EnvironmentConfig/EnvironmentConfig.asset` 是构建期生成物（gitignore）；上次构建中断未删会覆盖编辑器分类。`BuildEnvironmentConfigWriter` 的 `[InitializeOnLoadMethod]` 会在非构建的域重载时自动清理，也可手动删目录；正常构建在 player 后删除。编辑器分类以 GameSetting 面板（EditorPrefs）为准 |
| batchmode 构建立即退出 / 只跑了 prepare | batchmode 不能带 `-quit`：方法返回即被 Unity 杀掉，域重载续跑不会发生。入口检测到 `-quit` 会报错并 exit 2；正确做法是不带 `-quit`，由 Pending 续跑完成后写 0/1 |
| ResOnly 构建后 `StreamingAssets/yoo` 无改动、`channelSdk`/`player` 步骤显示 `skipped` | 预期行为：ResOnly 用 `EBundledCopyOption.None` 不写内置资源，两步标 skipped；manifest 写在 `Bundles/{平台}/DefaultPackage/{版本}` 内，`artifactPath` 指向该目录；manifest 的 `appVersion/buildNumber` 为空属预期（无 player） |
| PkgOnly 构建后 `Bundles/{平台}/DefaultPackage/{版本}` 目录消失 | 预期：PkgOnly 出包后删除 CDN 版本目录、保留 `OutputCache`；要保留资源目录请用 PkgAndRes |
| PkgAndRes/ResOnly 的 CDN 版本目录在下一次资源构建后消失 | 请求路径应显式 `ClearBuildCacheFiles=false`（显式 copyOption 时）；YooAsset `TaskPrepare` 默认会删除整个 package 根目录。若仍消失，查 `BuildProductHelper.Resource.cs` 的条件与 `Bundles/.../OutputCache/buildInfo.log` 的 `Delete package root directory` |
| 回滚面板「资源版本」下拉看不到某个本地版本 | 预期：只列构建状态里 `upload` 步骤 = done 的版本（`ListUploadedVersions` 读 `Unity/Logs/*/state.json`）。未勾上传、`Logs` 被删或更早期无 upload 步骤记录的版本会被隐藏；确认当年构建勾了上传，或点「刷新本地版本列表」重扫（平台切换也会重扫） |
| 请求 `buildNumber>0` 但构建在 player 前失败后，工程 versionCode 变成请求值 | 已修复：预写入时打 `buildNumberApplied` 标记；失败路径在 finally 还原原值。若复现，检查该分支 |
| `eval_csharp` 里给 `EditorApplication.update` 挂回调报 CS0029 | 委托类型必须写 `UnityEditor.EditorApplication.CallbackFunction`，不能写 `System.Action` |
| 注入渠道 SDK 后 `Assets/Plugins/Android/ChannelSDK/` 或 `Unity/Logs/channel-sdk-active.json` 残留 | 三道防线：构建 `finally`、`EditorApplication.quitting`、`[InitializeOnLoadMethod]` 启动清理；启动清理会写一条 warning。强杀后下次启动自动清 |
| 渠道 `m_sdkPackages` 写了相对路径却找不到 zip | 路径相对**仓库根**（`Application.dataPath` 上推两级），不是 Unity 工程根 |
| 渠道 SDK 残留被提交进 git | `Unity/.gitignore` 忽略 `Assets/Plugins/Android/ChannelSDK/` 与 `.meta`；根 `.gitignore` 只放行 `Tools/ChannelSdk/README.md` 与 `TestSdk/` |
| 换了渠道 SDK 的 zip，构建却照常通过 / 报「哈希与锁定值不符」 | `m_sdkPackageHashes` 空=不锁定，填了=构建前比对 SHA-256；换包后到渠道编辑窗口点「按 SDK 包计算并填入哈希」显式重算并保存。不要把重算做成选包/保存时自动执行，否则锁定形同虚设 |
| EmptyPkg 构建后 APK 里仍有 bundle / 内置 catalog 的 Entries 非空 | 有人给资源收集组打了哨兵 tag `__EMPTY_PKG__`（`BuildRunner.Scope.cs`）。该 tag 的唯一用途是“命中零 bundle”，任何收集组都不得使用 |
| EmptyPkg 包启动报「CDN 根地址为空」 | 构建环境的 `BuildBaseConfig.CdnRoot` 为空；`BuildEnvironmentConfigWriter` 与 `BuildProductHelper.TryValidateEmptyPkgRuntimeConfig` 会拦截。当前 test/pre/production 的 CDN 均为占位地址，上线前替换 |
| EmptyPkg 包启动报无法连接 / 一直转圈 | 设备上的 `127.0.0.1` 指设备自己；先 `adb reverse tcp:8080 tcp:8080`，再确认 PC 的 miniserve 在 8080 提供 `Tools/HttpCDN/CDN` |
| EmptyPkg 出包后 ProjectSettings 残留 `BUILD_SCOPE_EMPTY_PKG` | 该宏必须在 `BuildProductHelper.sr_managedSymbols`；残留会让后续所有 Player 包强制 HostPlay |
| EmptyPkg CDN 请求 404 | 资源必须扁平放到 `CDN/{platform}/v{major.minor}/`；`RemoteUpdateConfig.ResDownloadUrl` 以 `/` 结尾，`{0}` 被替换成 `v1.0` |
| AOT 里 Newtonsoft 反序列化的 DTO 真机全默认值（如 `ResDownloadUrl == null`，随后 `string.Format` 抛 `Parameter name: format`） | IL2CPP 裁剪把只有反射调用点的属性 setter 删了（类级 `[UnityEngine.Scripting.Preserve]` 实测保不住成员）。必须在 `Unity/Assets/link.xml` 给该类型 `preserve="all"`；验收：解包 APK 在 `global-metadata.dat` 里能搜到 `set_Xxx` |
| 菜单构建中途编辑器被杀掉后，脚本宏 / IL2CPP / Development 永久停留在构建时的值 | 续跑路径不能在构建前清 EditorPrefs 原设置备份：只清 SessionState，构建结束 `finally` 恢复设置后再清 prefs（与请求路径一致）。否则下次启动没有备份可恢复 |
| 停靠或拉窄的 EditorWindow 里字段标签、长摘要被截断 | 固定 `labelWidth` + `LabelField` 不会自动收缩/换行；按 `EditorGUIUtility.currentViewWidth` 计算标签列宽，长值用 `EditorStyles.wordWrappedLabel`，底部按钮用带 `ExpandHeight(true)` 的 ScrollView 与内容区分开 |
| 构建产物目录跑到错误位置（尤其工程路径含 `Assets` 子串时） | 不要用 `Application.dataPath.Replace("Assets", string.Empty)` 求工程根目录，它会删掉路径中所有 `Assets` 子串；用 `Directory.GetParent(Application.dataPath)` 或已有 `BuildStateStore.ProjectRoot` |
| `git add` / `git commit` 报 `Unable to create '.git/index.lock': File exists` | 先确认没有 git 进程（`Get-Process git`）；本仓库出现过隔夜残留锁，确认无进程后可删除 `.git/index.lock` 再重试，不要在有进程时强删 |
| 每次打开 Unity 都打印「已创建 XXX 资产」，且该 `.asset` 的 `m_Script` 变成 `{fileID: 0}` | `[InitializeOnLoadMethod]` 等最早启动阶段调用了 SO 的 `EnsureXxx`：AssetDatabase 未就绪，`LoadAssetAtPath` 读不到已有资产 → 走 `CreateAsset`，而当时 MonoScript 也解析不到类型，写出 `m_Script: 0`，下次启动继续重建。改为资源库就绪（`!isCompiling && !isUpdating` 且资产可读）后再调用 |
| `EnsureXxx` 把「磁盘上存在但暂时读不到」的资产当缺失，直接 `CreateAsset` 覆盖 | `LoadAssetAtPath` 返回 null 不等于文件不存在。先判断 `File.Exists`：已存在则 `ImportAsset(ForceUpdate)` 重试；仍读不到且脚本不可解析时**不要落盘**（返回内存默认值或明确报错），只有文件确实缺失/已损坏且脚本可解析时才重建 |
| 手动保存的编辑窗口把值改回旧值后仍显示「未保存」 | 不能用 `m_dirty = true` 这种一次性布尔：每次变化后用 `EditorJsonUtility.ToJson` 与打开/保存时的快照比较；同时监听 `Undo.undoRedoPerformed`，撤销回旧值也要刷新脏状态并 `ClearDirty` |
| 关闭 EditorWindow 时弹保存确认，在脚本编译/域重载时也弹出或卡住 | `OnDestroy` 里弹模态框前必须判断 `EditorApplication.isCompiling \|\| EditorApplication.isUpdating` 并直接返回；这类模态框会阻塞主循环与 CLI，无法自动化点击 |
| 编辑窗口做了“手动保存”，但未点保存的修改仍被写盘 | 编辑直接改真实 SO 时，任何全局 `AssetDatabase.SaveAssets()`（构建、启动、Ctrl+S）都会把 dirty 修改一并落盘。必须 `Instantiate` 内存副本编辑，保存时 `CopySerialized(副本, 真实资产)`；副本要设 `name = asset.name`，否则会把 `(Clone)` 写进资产名 |
| EditorWindow 里用 `SerializedObject` 画的字段全部变灰、无法输入 | 编辑对象（常见是 `Instantiate` 出来的副本）的 `hideFlags` 含 `HideFlags.NotEditable`，例如 `HideAndDontSave`。改用不含该位的 `HideFlags.DontSave`，并验证 `SerializedProperty.editable == true` |
| 资产里有 X 类数据，编辑窗口只显示其中几类 | 通常不是“显示失败”，而是窗口从未实现这些字段的绘制。用 `grep "\[SerializeField\]"` 对照窗口的 `FindProperty` 清单；新增 SO 字段必须同步窗口，否则按缺陷处理 |
| 点“打开某目录”后资源管理器只把文件夹选中（蓝色高亮），没有进入 | `EditorUtility.RevealInFinder(path)` 的语义是**在父目录中定位**目标，传文件夹也只选中它；要直接进入文件夹用 `OpenFolder.Open(path)`（`Common/Misc/OpenFolder.cs`，内部按平台调 `Explorer.exe` / `open`） |
| 界面截图只拍了默认态，改动相关的边界问题没发现 | 边界态必须能触发本次改动（如列表空数据、长文本溢出、被改语言、禁用/错误态），不能随便选一个；真机适配、安全区、输入相关改动按 `rules/tooling/unity-cli.md`「界面截图验收」的最低设备矩阵用 `adb exec-out screencap`，不能只用编辑器截图 |
| 改了渠道的 CDN 子目录但资源下载地址没变 | 本项目不消费渠道级 CDN 子目录，资源 CDN 按环境 `CdnRoot` 统一；原 `cdnSubdir` 字段已从 `BuildChannelDefinition` 移除 |
| 修改渠道 `Channel Id` 后，历史构建请求/清单找不到渠道 | `Channel Id` 是请求、state、manifest 的唯一锚点；编辑器窗口已改为只读，新建渠道自动分配 ID，禁止在界面改 |
| 编辑窗口子类编译报 CS0114，提示其 `SaveChanges`/`DiscardChanges` 隐藏继承成员 | Unity 2022.3 起 `EditorWindow` 自带 public virtual 的 `SaveChanges()`/`DiscardChanges()`（供未保存变更机制调用，`hasUnsavedChanges` 默认为 false 不会触发）。子类同名私有方法**加 `new` 有意遮蔽**，或改名；不要 `override`——会接入 Unity 的保存确认流程 |
| 自绘窗口打开后控制台每次重绘都刷「Unable to find style '0'/'1' in skin」 | 字符串实参落到了 GUIStyle 位置：字符串被隐式转成样式名去皮肤查找。典型：`EditorGUILayout.LabelField(GUIContent, string)` 没有“值文本”重载，第二个字符串被当样式名；要显示值必须包成 `new GUIContent(value)` |

## 构建模式配置（无需手改，由 `BuildModeConfig` 统一应用与还原）

| 对象 | 现状 |
|---|---|
| `BuildModeConfig.asset`（构建窗口「构建模式配置（BuildModeConfig.asset）」） | Debug：Development + AllowDebugging、IL2CPP Debug、Stripping Medium、Test 宏组；Release：IL2CPP Master、Release 宏组。`BuildProductHelper` 构建前应用、构建后还原，**不用再手改** `ProjectSettings.asset` 的 stripping/编译器配置 |
| Android 签名 | 由 default 渠道身份 / 渠道签名档案在 player 步骤前应用；密码从环境变量 `FU_KEYSTORE_PASS` / `FU_KEYALIAS_PASS` 读取，keystore 仍用工程相对路径 `../Tools/...` |
| `EditorUserBuildSettings.development/allowDebugging` | 已自动转成 `BuildOptions.Development/AllowDebugging`；直接走构建窗口（开发版/正式版） |
| `Launcher.unity` 的 `m_playModeOverride` | 保持 `None`：编辑器 `EditorSimulate`、设备 `OfflinePlay`（StreamingAssets 内置资源）、WebGL `WebPlay`；只有需要联机热更时才临时设为 `HostPlay` |

**切换 Debug/Release 后**若构建报 `DEVELOPMENT flag ... inconsistent`，在编辑器**手动**重跑 `HybridCLR/Generate/All` 再打包。
