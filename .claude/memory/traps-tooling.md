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
| `CopyHotfixCode` 报 `Could not find …Hotfix.dll` | asmdef 的 `excludePlatforms` 含 `Editor`——多为编辑器被强杀后 `finally` 没跑。调 `HotFixEditorCompilerHelper.RemoveEditorInExcludePlatforms()` |
| 打包报 `MethodBridge.cpp DEVELOPMENT flag:0 is inconsistent with EditorUserBuildSettings.development:1` | 打开/关闭了 Development Build 但没重跑生成。`HybridCLR/Generate/All`（后台跑，别等 CLI 响应） |
| 设备启动崩 `Default constructor not found for type YooAsset.BuiltinFileSystem`（反射构造被裁），或 `Assembly.Load` 抛 `TypeLoadException` | Managed 裁剪砍掉"热更 TypeRef 表里没有的类型"。正式解法：重跑 `HybridCLR/Generate/All` + 把反射创建的类型**手补进 `Assets/link.xml`**（生成器只收集热更直接引用面，YooAsset 内部工厂、编译器优化掉的调用都收集不到，10 包对照实验已实证 Low 下必崩、补名单后消失）。Stripping=Disabled 可整体绕开——仅限临时验证包，正式包不要关 |
| 真机/模拟器启动崩 `il2cpp::os::CpuInfo::Create()`（native SIGABRT/CpuInfo） | **Debug 编译 + 模拟器 x86 转译 arm64 的组合问题，非业务代码**。换 Master/Release 编译（正式包配置）即消失；真机 arm64 原生无此问题。排查时先看 IL2CPP 编译等级 |
| 热更代码改了、包也重装了，设备上行为没变 | 出包顺序反了：资源包早于 `Hotfix.dll.bytes` 复制 → 包里是旧 DLL。见 `skills/fu-device-build` |
| 编辑器编译通过，**打 Player 包**却报 `CS0234 命名空间不存在` | 该命名空间整目录在某个 `#if` 里（如 `#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD`），而文件顶部的 `using` 在 `#if` 外。Player 编译时符号没定义、目录被剔除，`using` 就悬空了。**必须把引用写成 `#if` 块内的全限定名**，不要靠顶部 using |
