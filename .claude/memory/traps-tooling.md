# 工具链诊断表

规范见 `rules/tooling/`。本文件只做**症状 → 先查什么**。构建/打包/渠道相关见 `traps-build.md`。

| 症状 | 先查 |
|---|---|
| Android Player 重启后远程 Profiler 仍显示连接，采样为空或目标变成 Editor | 核对当前应用的监听端口与 `adb forward --list` 的设备端口，重启后端口可能改变。重新连接后在 Profiler 窗口确认帧号持续递增，核对采样帧的运行平台及有效帧数。空样本不能记作零开销。 |
| 设备显示不支持 GPU 分析，但帧计数器里仍有 GPU 时间 | 查目标的 GPU 分析支持状态和有效 GPU 帧数。报告不支持或没有有效帧时，保留 CPU 与渲染统计，勿用计数器的非零值推断 GPU 耗时。 |
| 外部命令输出量大时编辑器卡住，或超时设置不生效 | 检查是否在限时等待前同步调用 `ReadToEnd`。两路输出应同时读取，进程退出和两路读取结束共用截止时间。父进程退出后，后代仍可能持有管道，需单独确认清理结果。 |
| 已限制日志长度，外部命令仍造成内存持续增长 | 检查是否先按行接收再截断。用两路持续输出无换行文本验证分块读取，分别检查保留长度和累计分配量。只需退出状态时仍要读完两路输出。 |
| 网络异常逃过 `is SocketException` 判断，冒成未知错误 | `Task.Wait(ms)` 在任务故障时**抛 `AggregateException`** 而非返回 false；先 catch 再 `GetBaseException()` |
| 错误消息尾部跟一大串不可见字符 | Unity Mono 的 `SocketException.Message` 尾部带 237 个 NUL（与文本长度无关）；嵌入消息前 `TrimEnd('\0')` |
| 编辑器里 HTTP 接口正常，**真机/模拟器**上点了没反应或 EmptyPkg 包启动一直转圈（日志 `Curl error 7` / `Cannot connect to destination host`） | 设备上的 `127.0.0.1` 指设备自己，不是 PC。`bash .claude/fu-device-probe.sh reverse` 把端口映射回本机，或把 `GameSetting` 的「本地调试服地址」改成 PC 局域网 IP（地址来源见 `Hotfix/Game/Network/GameApiUrl.cs`）；EmptyPkg 联调先 `adb reverse tcp:8080 tcp:8080` 并确认 miniserve 在 8080 提供 `Tools/HttpCDN/CDN` |
| MonoBehaviour 新增 `[SerializeField]` 字段后，Inspector 里看不到（编译却是 0 错误） | 该类有自定义 `[CustomEditor]`，面板是**手写逐字段绘制**的。新字段必须同步加到 Inspector 的 `FindProperty` + `PropertyField`，否则永远不显示。找 `Editor/**/*Inspector.cs` 里 `CustomEditor(typeof(该类))` |
| 编辑器编译通过，**打 Player 包**却报 `CS0234 命名空间不存在` | 该命名空间整目录在某个 `#if` 里（如 `#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD`），而文件顶部的 `using` 在 `#if` 外。Player 编译时符号没定义、目录被剔除，`using` 就悬空了。**必须把引用写成 `#if` 块内的全限定名**，不要靠顶部 using |
| `sh -c` 运行带空格或引号的命令时参数丢失或退出码为 2 | 检查是否把 `-c` 和脚本拼成了 `ProcessStartInfo.Arguments` 字符串。用 `ArgumentList` 分别传入 `-c` 和完整脚本，再用含空格的文件名验证参数边界 |
| EditorWindow 的字段改成自绘状态行后悬停提示消失 | 检查 `EditorGUILayout.LabelField` 是否只传入字符串。标签和状态各用一个 `GUIContent`，分别传入原字段的 `SerializedProperty.tooltip`，收起和展开时都检查 |
| EditorWindow 的样式改了但表现像"代码没生效"（跨 domain reload/重启后回退旧值） | GUIStyle 字段会被 EditorWindow **序列化持久化**——恢复的是首次的旧值。样式字段必须 `[NonSerialized]` |
| Play 中改代码编译完成后行为没变 | 项目是 Recompile After Finished Playing：编译完成但**推迟到退出 Play 才 reload**。改代码后必须 stop_game→play_game 完整循环 |
| 调试面板正常显示但功能（如录制）永不生效 | DebugWindowBase.OnEnable 早于 Hotfix 程序集加载，OnPanelEnabled 里依赖反射的初始化**静默跳过**。凡迁移 DebugWindowBase 的窗口，OnRefresh 开头必须补应用一次（SetDebugRecording 幂等） |
| 非 Play 离线模式的调试面板点了没反应、既不报错也没消息 | 动作方法开头的运行时实例早退守卫（如 `if (m_serviceInstance == null) return;`）也会拦掉离线分支——守卫条件必须限定 `Application.isPlaying &&`；`EnsureReflection` 的短路与最终判定按 `Application.isPlaying` 切换运行时/离线就绪（参考 `SaveModuleWindow` 的 `IsReflectionReady` / `IsOfflineReflectionReady`） |
| 面板点击"清空记录"等同帧切换空/非空列表报 Invalid GUILayout state | 空/非空两分支的 **GUILayout 组序列必须一致**（两分支统一先 GetRect 再分支，空提示用 GUI.Label 画在 Rect 内）。只报一帧、无法从 console 堆栈定位 |
| 编辑器明明在线，CLI 却全部超时；`~/.unity-cli/editors/<pid>.json` 的 `port` 不是 6400 | 长构建/域重载后 bridge 回退到新端口（如 6401），旧 6400 监听残留仍接受连接但不响应——表现为**超时而非拒绝**。用 `UNITY_CLI_PORT=<发现文件里的 port>` 显式指定；重启编辑器通常恢复 6400 |
| 一次 `execute_menu_item` 却产生两次构建 / 两份产物（相邻两份 APK、双份资源包） | CLI 的 unityd 连接超时后会回退直连并**重发命令**（日志 `unityd unavailable; falling back to direct TCP`）。长菜单操作会被执行两次；按产物时间/版本号可识别重复 |
| `eval_csharp` 里用 `EditorApplication.delayCall` 调度后台执行，CLI 返回成功但事后毫无动静；或给 `EditorApplication.update` 挂回调报 CS0029 | `delayCall` 在编辑器失去焦点时会等待聚焦（bridge `EvalCompiler.WarmUpWhenIdle` 注释亦说明）；后台自动化改用 `EditorApplication.update` 一次性回调（回调内先 `-=` 再执行，后台仍会 tick），委托类型必须写 `UnityEditor.EditorApplication.CallbackFunction`，不能写 `System.Action` |
| 编辑器反复弹 "native platform backends for the new input system are not enabled ... RESTART" | Input System 包已安装但 `Active Input Handling = Old`：该提示每次域重载都弹（包内 `InputSystem.ShowRestartWarning`，`s_SystemObject` 不持久）。本项目输入走旧版 Input，包仅为 bridge 输入工具而装——把 bridge 对包的依赖一并剥离、移除包即根除 |
| 移除/未安装某包后，第三方插件报 `CS0103`（如 `MMNVRumble` 不存在） | 插件把可选能力绑定在"包存在"上：NiceVibrations 的 Rumble 程序集用 `defineConstraints: MOREMOUNTAINS_INPUTSYSTEM_INSTALLED` 绑定 Input System，且调用处由项目宏 `MOREMOUNTAINS_NICEVIBRATIONS_RUMBLE` 开启。项目未用手柄震动时，**去掉平台宏即可**，无需删插件或改厂商代码 |
| 停靠或拉窄的 EditorWindow 里字段标签、长摘要被截断 | 固定 `labelWidth` + `LabelField` 不会自动收缩/换行；按 `EditorGUIUtility.currentViewWidth` 计算标签列宽，长值用 `EditorStyles.wordWrappedLabel`，底部按钮用带 `ExpandHeight(true)` 的 ScrollView 与内容区分开 |
| 构建产物目录跑到错误位置（尤其工程路径含 `Assets` 子串时） | 不要用 `Application.dataPath.Replace("Assets", string.Empty)` 求工程根目录，它会删掉路径中所有 `Assets` 子串；用 `Directory.GetParent(Application.dataPath)` 或已有 `BuildStateStore.ProjectRoot` |
| `git add` / `git commit` 报 `Unable to create '.git/index.lock': File exists` | 先确认没有 git 进程（`Get-Process git`）；本仓库出现过隔夜残留锁，确认无进程后可删除 `.git/index.lock` 再重试，不要在有进程时强删 |
| 每次打开 Unity 都打印「已创建 XXX 资产」且 `.asset` 的 `m_Script` 变成 `{fileID: 0}`；或 `EnsureXxx` 把「磁盘上存在但暂时读不到」的资产当缺失、直接 `CreateAsset` 覆盖 | 最早启动阶段 AssetDatabase 未就绪：`LoadAssetAtPath` 读不到已有资产走 `CreateAsset`，MonoScript 也解析不到类型写出 `m_Script: 0`，下次启动继续重建——改为资源库就绪（`!isCompiling && !isUpdating` 且资产可读）后调用；`LoadAssetAtPath` 返回 null 不等于文件不存在：先判 `File.Exists`，存在则 `ImportAsset(ForceUpdate)` 重试，仍读不到且脚本不可解析时**不要落盘**，只有文件确实缺失/损坏且脚本可解析时才重建 |
| EditorWindow 里用 `SerializedObject` 画的字段全部变灰、无法输入 | 编辑对象（常见是 `Instantiate` 出来的副本）的 `hideFlags` 含 `HideFlags.NotEditable`，例如 `HideAndDontSave`。改用不含该位的 `HideFlags.DontSave`，并验证 `SerializedProperty.editable == true` |
| 点“打开某目录”后资源管理器只把文件夹选中（蓝色高亮），没有进入 | `EditorUtility.RevealInFinder(path)` 的语义是**在父目录中定位**目标，传文件夹也只选中它；要直接进入文件夹用 `OpenFolder.Open(path)`（`Common/Misc/OpenFolder.cs`，内部按平台调 `Explorer.exe` / `open`） |
| 编辑窗口子类编译报 CS0114，提示其 `SaveChanges`/`DiscardChanges` 隐藏继承成员 | Unity 2022.3 起 `EditorWindow` 自带 public virtual 的 `SaveChanges()`/`DiscardChanges()`（供未保存变更机制调用，`hasUnsavedChanges` 默认为 false 不会触发）。子类同名私有方法**加 `new` 有意遮蔽**，或改名；不要 `override`——会接入 Unity 的保存确认流程 |
| 自绘窗口打开后控制台每次重绘都刷「Unable to find style '0'/'1' in skin」 | 字符串实参落到了 GUIStyle 位置：字符串被隐式转成样式名去皮肤查找。典型：`EditorGUILayout.LabelField(GUIContent, string)` 没有“值文本”重载，第二个字符串被当样式名；要显示值必须包成 `new GUIContent(value)` |
| 资产文件在、`AssetDatabase.LoadAssetAtPath` 却返回 null；或脚本的 `MonoScript.GetClass()` 返回 null | 脚本/包的导入结果过期（常见于包更新后未重启编辑器；Editor.log 会打 `Importer(...) generated inconsistent result`）。先 `AssetDatabase.ImportAsset("Packages/<包>/…/Xxx.cs", ImportAssetOptions.ForceUpdate)` 重导入脚本，再重导入引用它的资产。典型：包内 internal 脚本过期时，引用它的设置资产会绑不上 |
| 真机/模拟器探针里用 `System.Diagnostics.Stopwatch` 计时抛 `MissingMethodException`（`Restart` / `Stop` 不存在） | IL2CPP 裁剪会移除 `Stopwatch` 的实例方法。探针计时改用 `DateTime.UtcNow.Ticks` 或 `UnityEngine.Time.realtimeSinceStartup`，不要依赖完整 BCL 表面 |
| 每次 Play 刷 `[SRDebugger] No EventSystem found in scene` | 本项目是 FGUI 项目、场景中没有 UGUI EventSystem，SRDebugger 触发器（TapAndHold，UGUI 按钮）依赖它自动创建。本仓库**有意删除了上游 `SRDebugger/Scripts/Internal/Util.cs` 的这条 LogWarning**（保留自动创建逻辑）；升级 SRDebugger 时不要恢复，否则每次 Play 又刷屏 |
| EditorWindow 截图出现混帧或定位到错误窗口 | PrintWindow（PW_RENDERFULLCONTENT）在 Unity 重绘中途可能抓到新旧帧拼接，先 Repaint 并等几百毫秒再截，截完看图确认；按标题查找窗口时用完整标题，避免匹配到标题同含关键词的其它应用窗口 |

## 构建模式配置

Debug/Release 的实际模式值以 `Unity/Assets/Editor/FuFramework/Common/Build/README.md` 6.4 为准，不在此重复誊写。
