# Game Hotfix 模块

## 1. 简介

Game Hotfix 模块是游戏的可热更新代码部分，通过 HybridCLR 技术实现代码热修复。该模块包含游戏的核心业务逻辑，可在不重新发布 App 的情况下更新修复。

## 2. 核心类说明

### 2.1 HotfixLauncher - 热更代码入口

热更代码的启动入口。AOT 侧 `LaunchProcess.LoadHotfixAndHandoffAsync()`（`AOT/Launch/LaunchProcess.cs`）完成 AOT 元数据补全并按序加载 `HotFix.Framework.dll`、`HotFix.Game.dll` 后，反射调用 `HotfixLauncher.MainAsync(ILaunchView)` 进入热更逻辑（入口在 `HotFix.Game` 程序集）。

**启动流程**（`HotfixLauncher.cs`）：
1. `InitFGUI()` — 注册 FairyGUI 自定义加载器（`CustomLoader`）与自定义组件绑定（`CustomCompBind`）
2. `HookGameDriven()` — 将 `ModuleManager` 生命周期挂接到 `GameDriven` 帧驱动委托
3. `RegisterBaseModules()` — 依次注册 Config/Fsm/Procedure/Event/ActionScheduler/ObjectPool/Timer/Asset/Rendering/UI/Save/Localization，随后注入 `LanguagePersistence`。[Rendering 模块](Framework/Rendering/README.md) 接管场景切换与画质设置。
4. `InitDependenciesAsync()` — 加载配置表与公共 UI 包，注入 UI 配置提供者（`UIConfigProvider`）、本地化表适配器（`LocalizationTableAdapter`）与多语言取词依赖（英语兜底表加载器 / FGUI 声明式解析委托 / 表重填回调）
5. `RegisterFeatureModules()` — 注册功能模块（配置已加载：RedDot/Guide/Model/Scene/Sound/Entity/Download/Web/Network；各模块注册后经 `SetConfigProvider` 注入 Game 侧配置提供者，并注入各 `Persistence`；`NetworkModule.SetRegistryProvider` 注入生成的 `MessageRegistry`）
6. 编辑器与 Development 构建下启动真机探针服务（`DeviceProbeServer`，正式包整段剔除）
7. `EnterGame()` — 打开登录界面、订阅断线重连、关闭启动界面

**入口方法**：
```csharp
public static async UniTask MainAsync(ILaunchView launchView)
```

### 2.2 协议消息注册（原 HotfixProtoHandler 已移除）

`MessageRegistry.RegisterAll()`（Game 侧生成的注册表实现 `IMessageRegistryProvider`，由 `HotfixLauncher` 经 `NetworkModule.SetRegistryProvider` 注入）**无需程序集参数**：消息 ID ↔ 类型的映射由生成物
`Game/AutoGen/Network/MessageRegistry.gen.cs`（`Hotfix.Game.Network` 命名空间）在**编译期**固化，不再扫描程序集、
不再读取特性（故原先用于「标记协议程序集」的 `HotfixProtoHandler` 已删除）。
proto 变更后请运行 Unity 菜单 **`FuFramework/网络/导出Proto—全部`**（或一键脚本 `Protobuf/Proto2CsExport-All.bat`，Windows；先导出 C#、再生成注册表），macOS/Linux 用 `Protobuf/Proto2CsExport_Client.sh + Proto2CsExport_Server.sh + gen-proto-registry.sh`。
仅新增 `[NotifyMessageHandler]` 方法（未动 proto）时，跑菜单 **`FuFramework/网络/重新生成推送注册表`**（或 `Protobuf/gen-proto-registry.bat`）即可；忘跑也不会静默失效——编译期守卫（`NotifyRegistryGuard`）会自动报错并指出缺失/多余的绑定。

## 3. 使用说明

> 下文示例统一经 `ModuleManager.GetModule<T>()` 访问模块，需 `using Hotfix.Framework.Core;`（`ModuleManager`）与对应模块的命名空间（如 `Hotfix.Framework.Config`、`Hotfix.Framework.Network`、`Hotfix.Framework.RedDot`、`Hotfix.Framework.Event`）。

### 3.1 添加新界面

1. 在 FairyGUI 编辑器中设计界面并发布
2. 生成代码到 `Game/AutoGen/UI/<包名>/WinXxx.Gen.cs`（FGUI 发布链自动产出，禁手改）
3. 在 `Game/UI/<包名>/WinXxx.cs` 手写实现类中写业务逻辑（与 Gen 同名 partial）

### 3.2 添加配置表

1. 在 `Config/Excels/` 下新建 xlsx（命名规则与生成流程见 `Config/README.md`）
2. 跑 `Config/gen-client-bin.bat` 生成代码到 `Game/AutoGen/Tables/`
3. 通过 `ModuleManager.GetModule<ConfigModule>().GetConfig<T>()` 获取（Game 业务直接读取；Framework 模块使用 Provider 接口，见 `Game/Config/` 与 `.claude/rules/architecture/project-structure.md`）

### 3.3 添加协议

1. 在 `Protobuf/Proto/Network/<模块>.proto` 中定义消息：文件头写 `option module = N;`，每条 Req/Rsp/Notify 消息体内写 `option opcode = M;` 显式锚定（取值 [10, 65535]，缺失导出报错；DTO 禁止标注）
2. 运行 Unity 菜单 `FuFramework/网络/导出Proto—全部` 导出两端 C# 与语义常量 `MessageIds.gen.cs`
3. 请求-响应（RPC）：业务侧 `await ModuleManager.GetModule<NetworkModule>().CallAsync(new ReqXxx { ... }, token)`——响应类型自动推断，超时/断线以异常抛出（须捕获）
4. 服务器推送：业务类上标注 `[NotifyMessageHandler(typeof(NotifyXxx), nameof(OnXxx))]` 声明即生效（宿主须继承 `Singleton<T>` 或提供 `static Instance`，方法 `internal` 以上，方法名用 `On` 前缀）；跑一次 `FuFramework/网络/重新生成推送注册表`，之后由编译期守卫保证不漏

### 3.4 添加红点

红点节点由 Luban 配置表 `TbRedDot` 定义（静态节点树在 Game 注入的 `IRedDotConfigProvider` 经 `RedDotModule.SetConfigProvider()` 时构建），业务侧只需注册 Calculator：

1. 在配置表 `TbRedDot` 中定义红点节点（Key 对应 `ERedDotKey` 枚举，由配置生成）
2. 业务模块注册计算函数并声明触发事件：`ModuleManager.GetModule<RedDotModule>().Register(ERedDotKey.Bag_Item, () => GetItemCount(), typeof(BagChangedEventArgs));`——只有叶子节点可注册，触发事件传**项目中真实存在的事件参数类型**（当前为 `BagChangedEventArgs`；注册参数类型是 `RedDotKey` struct，`ERedDotKey` 经隐式转换传入）。
3. 业务数据变更时广播对应事件（`ModuleManager.GetModule<EventModule>().Broadcast(...)`），框架自动重算并批量广播 `RedDotChangedEventArgs` 通知 UI

动态红点（如每封邮件）用 `SyncDynamicNode` 批量同步；已读持久化用 `MarkRead`（仅静态键）。完整 API 与约束见 `Framework/RedDot/README.md`。

## 4. 程序集定义

热更拆为两个程序集（依赖单向 `HotFix.Game → HotFix.Framework`）：

| 程序集 | asmdef | 内容 |
|---|---|---|
| `HotFix.Framework` | `Framework/HotFix.Framework.asmdef` | `Framework/**`（21 个框架模块、`Core/`、`DeviceProbe/` 和 `Config/AutoGen/` 共享枚举等） |
| `HotFix.Game` | 根目录 `HotFix.Game.asmdef` | `HotfixLauncher.cs`、`Game/**`（业务逻辑、`Game/AutoGen/**`、`Game/Config/` 配置 Provider 实现） |

两者均引用（以 GUID 声明）：`AOT`、`FairyGUI`、`ProtoBuffer.Runtime`、`UnityWebSocket.Runtime`、`UniTask`、`YooAsset`、`Luban.Runtime`、`HybridCLR.Runtime`、`Kurisu.AkiBT`；`HotFix.Game.asmdef` 另以程序集名引用 `HotFix.Framework`。`HybridCLR/ProjectSettings/HybridCLRSettings.asset` 的 `hotUpdateAssemblyDefinitions` 同时登记两个 asmdef。

**跨层规则**：Framework 不得编译期引用 Game 或游戏侧生成表/协议类；框架用到的配置行经 `IUIConfigProvider`/`IGuideConfigProvider`/`IRedDotConfigProvider`/`ISoundConfigProvider`/`IEntityConfigProvider`/`ILocalizationTable` 注入，协议注册表经 `IMessageRegistryProvider` 注入。框架共享配置枚举（`EUILayer`/`EUITweenType`/`EGuide*`/`ERedDot*`/`ESoundGroup`/`EEntityGroup`/`ELanguage`）由 Luban `fw` 分组生成到 `Framework/Config/AutoGen/`（`Hotfix.Framework.Config`）。

程序集引用关系完整说明见 `.claude/rules/architecture/project-structure.md`。

## 5. 注意事项

1. **热更限制**：热更代码不能修改 AOT 部分的公共 API
2. **程序集引用**：热更程序集可以引用 AOT 程序集，反之不行
3. **反射注意**：使用反射访问 AOT 类型时需要注意性能
4. **配置表缓存**：`TableManager` 加载后会缓存配置表，避免重复加载
5. **多语言缓存**：`LocalizationModule` 缓存 Game 注入的 `ILocalizationTable`（`LocalizationTableAdapter` 包装 `TbLocalization`）
6. **事件释放**：界面销毁时需要取消订阅事件，避免内存泄漏
7. **红点释放**：界面关闭时会自动释放红点，无需手动处理
