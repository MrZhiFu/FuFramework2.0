# FuFramework Localization Module

## 1. 简介

FuFramework Localization 模块是游戏框架的本地化/多语言管理系统，语种清单配置化（当前 6 语种）。该模块通过 Luban 配置表管理多语言文本，支持运行时语言切换并自动广播事件通知所有监听者刷新文本。

## 2. 核心特性

- **多语言支持**：语种由 `ELanguage` 枚举配置生成（`__enums__.xlsx` 语言 sheet）；扩/删语种只改数据（枚举成员 + LanguageDef 行 + 本地化表列），运行时零代码改动
- **配置表驱动**：本地化文本存储在 Luban 配置表 `TbLocalization` 中，策划可独立维护
- **按语种拆分**：产物拆成每语种一个文件（`Bundles/Config/Localization/tblocalization_<语言>.bytes`，文件数随语种清单自动增减），切换语言只加载目标语种，避免全部语种同时驻留内存
- **英语兜底懒加载**：目标语种译文为空时二段查询英语表（首次 miss 触发异步加载，加载完成后后续查询生效，不阻塞当前调用）
- **运行时切换**：通过 `SetLanguageAsync` 异步切换语言（加载目标语种 → 校验候选表 → 同步提交译文和语言 → 更新偏好 → 广播 `LanguageChangeEventArgs`）
- **持久化存储**：语言设置通过注入的 `ILocalizationPersistence`（Game 层实现 `LanguagePersistence`，存档键 `SaveKeys.Language`）保存到 `LocalData/Language.data`，下次启动自动恢复
- **系统语言检测**：系统语言取自 `Application.systemLanguage`，由私有 `FromSystemLanguage()` 经配置生成的语言注册表 `LaunchLanguageRegistry.FromSystemLanguage` 映射为 `ELanguage`

## 3. 核心概念

### 3.1 本地化架构

```
┌─────────────────────────────────────────────────────────────┐
│                  LocalizationModule                          │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  Language (ELanguage)                               │   │
│  │  - 当前语言设置（读/写属性）                          │   │
│  └─────────────────────────────────────────────────────┘   │
│  ┌─────────────────────────────────────────────────────┐   │
│  │  GetL10nText（模块内取词实现）                        │   │
│  │  - 当前语种表直读 → 空则二段查询英语兜底表             │   │
│  └─────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
                              │
            语言切换时广播 LanguageChangeEventArgs
                              │
                              ▼
              ┌───────────────────────────┐
              │  所有监听者刷新 UI 文本    │
              └───────────────────────────┘
```

### 3.2 语言类型（ELanguage 枚举，配置生成）

命名空间：`Hotfix.Framework.Config`（`fw,aot` 分组；热更侧生成到 `Framework/Config/AutoGen/ELanguage.cs`，AOT 侧另有 `AOT.Launch.Localization.ELanguage`；**由 Luban 配置生成，禁止手写**）

定义源：`Config/Excels/__enums__.xlsx` 语言 sheet。当前 7 成员：`Unspecified=0` + 6 语言成员（`ChineseSimplified=1`、`ChineseTraditional=2`、`English=3`、`Japanese=8`、`Korean=9`、`Spanish=13`，value 非连续编号）。语种清单的运行时事实源是 AOT 程序集的配置生成类 `LaunchLanguageRegistry`（语种条目/系统语言映射/兜底常量），本枚举与它由同一份数据生成。

**扩语言/删语种（纯数据操作，零代码改动）**：枚举 sheet 追加/删除成员（新增成员取未占用值）→ `TbLocalization` 加/删语言列 → `TbLanguageDef`（`Config/Excels/Tables/L-LanguageDef-c-语言定义.xlsx`）加/删行（`system_language` 填 Unity 系统语言映射）→ 重跑 `gen-client-bin`。取词为 key+value 直读（拆分产物统一两字段，语言维度消失）；系统语言映射由 `LaunchLanguageRegistry.FromSystemLanguage` 数据驱动；**English 兜底语种不可删除**。语言元数据（显示名/旗帜 icon/分隔符/是否可见）由语言定义表管理。

**LanguageDef 字段级变更**：加列零改动（注册表 Entry 为字段包，新列自动进 `Entry.Fields`，取值 `GetField("列名")` 返回原字符串，bool/int 由消费端解析）；删/改必需列（language/name/system_language）生成期报错，其余列缺失无害退化。

## 4. 核心类说明

### 4.1 LocalizationModule

本地化管理模块，继承自 `ModuleBase`。通过 `ModuleManager.GetModule<LocalizationModule>()` 获取实例。

**核心属性：**

| 属性 | 类型 | 说明 |
|------|------|------|
| `Language` | `ELanguage` | 获取当前语言（只读；切换走 `SetLanguageAsync`） |

系统语言映射私有方法 `FromSystemLanguage()`（初始化时无持久化记录时使用）内部委托配置生成的 `LaunchLanguageRegistry.FromSystemLanguage`（AOT 程序集），与 AOT 侧同一事实源；跨程序集返回值按枚举名转换（Framework 的 `Hotfix.Framework.Config.ELanguage` 与 AOT 的 `AOT.Launch.Localization.ELanguage` 数值一致但类型不同）。

**核心方法：**

```csharp
// 获取本地化文本（使用当前语言）
string GetL10nText(string key, params object[] args)

// 注入语言存档实现并加载已保存语言（模块初始化后、配置表加载前由 HotfixLauncher 调用）
void SetPersistence(ILocalizationPersistence persistence)
```

`SetLanguageAsync` 成功（内部 `ApplyLanguageChangeAsync`）后会：
1. 调用 `ILocalizationPersistence.MarkDirty` 标记语言设置待保存
2. **同步语言偏好到 PlayerPrefs**（`LaunchLocalization.LANGUAGE_PREF_KEY`，字符串名）——AOT 启动阶段从 PlayerPrefs 读偏好，两源不同步会导致下次启动 AOT 界面语言与本侧不一致（见第 12 节）
3. 通过 `EventModule` 广播 `LanguageChangeEventArgs` 事件
4. 令牌仍有效时尝试 `FlushAsync` 落盘。保存失败或取消不会回滚已经提交的语言和译文。

`OnInit` 先读取 PlayerPrefs，将选定的规范语言名称写回偏好。随后 `SetPersistence` 读取语言存档，只有有效的存档语言才会覆盖当前选择并同步偏好。

### 4.2 取词实现（模块内私有）

取词逻辑内联在 `LocalizationModule` 的 `GetL10nText` 单入口中（无独立 Provider 类与接口，也无双层转发）；跨程序集边界仅抽表数据契约 `ILocalizationTable`（`GetValue(key)`，Game 层 `LocalizationTableAdapter` 包装 `TbLocalization`，经 `LocalizationModule.SetLocalizationTable` 注入；`EnglishTableLoader` 返回 `ILocalizationTable`）。

按语种拆分后，`TbLocalization` 由 `TableManager` 随语言切换加载**目标语种文件**（文件内只含 `key` + 该语种）；`HotfixLauncher.InitDependenciesAsync` 在配置表加载后把 `LocalizationTableAdapter` 注入 `LocalizationModule` 缓存为当前语言表。

文本查找逻辑：
1. 从当前语种表按 key 查找配置行（行缺失记错误日志并返回 `[key]` 占位）
2. 取该行 `Value`（拆分产物每文件只含当前语种，语言维度已消失）；为空（未翻译）时进入**二段查询**：查英语兜底表
3. 英语兜底表为**懒加载**：首次 miss 触发异步加载（`HotfixLauncher` 注入的 `EnglishTableLoader` 直取英语文件，不走语言路由）；加载未就绪时本次同步返回 `[key]` 占位符（不会返回空串），加载完成后后续查询生效。并发 miss 通过 `UniTaskCompletionSource` 共享同一次加载，失败/取消后允许重试
4. 若有 `args` 参数，使用 `string.Format` 格式化
5. 当前语种与英语兜底都缺失时返回 `[key]` 占位符

> 英语兜底加载的取消令牌由 **`LocalizationModule` 传入 `m_barrier.Token`**，注入的加载器（`HotfixLauncher.LoadEnglishTableAsync`）仅透传该令牌、不自持也不读 `AssetModule.Token`，因此随本模块生命周期取消。

### 4.3 LanguageChangeEventArgs

语言变更事件参数，语言切换时通过 `EventModule.Broadcast` 广播。

命名空间：`Hotfix.Framework.Localization`

**核心成员：**

| 成员 | 类型 | 说明 |
|------|------|------|
| `Id` | `string`（继承自 `BaseEventArgs`，只读） | 事件编号：`GetType().FullName` |
| `ELanguage` | `ELanguage` | 切换后的当前语言 |
| `OldELanguage` | `ELanguage` | 切换前的旧语言 |

```csharp
// 创建事件参数（通过引用池）
public static LanguageChangeEventArgs Create(ELanguage oldELanguage, ELanguage eLanguage)

// 清理（归还引用池）
public override void Clear()
```

## 5. 使用示例

### 5.1 获取本地化文本

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.Localization;

public class LocalizationExample
{
    public string GetUIText()
    {
        var localizationModule = ModuleManager.GetModule<LocalizationModule>();

        // 获取当前语言下的本地化文本（无参数；key 建议使用 L10nKey 常量类字段，避免硬编码）
        return localizationModule.GetL10nText(L10nKey.common_continue_game);

        // 获取当前语言下的本地化文本（带参数格式化）
        // return localizationModule.GetL10nText(L10nKey.xxx_gold_count, 1000);
        // 对应配置表中的文本如: "金币: {0}" → 输出 "金币: 1000"
    }
}
```

> **适用边界**：`GetL10nText` 是查询型消费——适合 UI 固定文案与一次性/海量文本（任务对话、公告正文）。跟随数据行走的文本（物品名、成就描述等）应放进配置表 text 字段由重译链维护（业务代码 `config.Name` 直读、零本地化感知），两种机制的完整分工见 5.2「两种文本消费机制的分工」。

### 5.2 切换语言

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.Localization;

// 切换到英语（准备失败返回 false，保留原译文，提交前取消抛出 OperationCanceledException）
var ok = await ModuleManager.GetModule<LocalizationModule>().SetLanguageAsync(ELanguage.English, token);

// 切换到简体中文
await ModuleManager.GetModule<LocalizationModule>().SetLanguageAsync(ELanguage.ChineseSimplified, token);

// token 由调用方生命周期所有者提供（窗口/模块的 CancellationToken）
```

**只有最后一次有效选择能提交。** `HotfixLauncher` 注入的 `LocalizationReloader` 按目标语言和取消令牌加载资源，调用 `TableManager.PrepareLocalizationAsync` 解析独立候选表。空表、解析异常和提交前取消都保留原表。模块在主线程复核请求序号和取消状态，再以 `CommitFrom` 同步更新原表内容和索引，随后更新当前语言。原表和适配器引用保持不变。

例如当前中文，选择英文后又选中文，重选会使在途英文请求失效。即使英文数据晚到，也不会改写偏好或广播。

**配置表自动重译**　`TableManager` 在手写分部 `TableManager.Localization.cs` 订阅 `LanguageChangeEventArgs`。收到广播后，`RefreshTranslateText` 对全部含 text 字段的表执行全量同步重译。生成层为**条件生成**：无 text 字段的表不生成 `TranslateText` 链（无空转）；重译单次调用是 `TryGetValue + Value 直读`（**无 string.Format**——Format 仅在带 args 的查询时发生，配置表重译不带 args），成本与 text 字段规模线性相关（万行级约 1~2ms，十万行级约 20ms 才有掉帧风险，淹没在切语言本身的 bundle 下载+表重填耗时里）。业务侧取配置表文本是**读时快照**——切语言后已打开的窗口靠监听语言事件重新 SetData 刷新，bean 字段直读的组件在下次读取时自动拿到新译文。

**两种文本消费机制的分工（勿混用，勿互相替代）**：

| | `GetL10nText(key)`（查询型） | 配置表 text 字段 + 重译链（数据型） |
|---|---|---|
| 消费方 | UI/框架层，消费方自己持有 key（FGUI 绑定、固定文案） | 任意业务逻辑，把行当普通数据用（`config.Name` 与读 `config.Attack` 同形，零本地化感知） |
| 文本存在形态 | 只在读的瞬间存在 | 常驻 bean 字段 |
| 跟进语言切换 | 读时天然是当前语言 | 重译链维护"字段恒为当前语言"不变量 |

- **行挂载的元数据**（物品名/成就描述等"跟着数据行走"的文本）→ text 字段 + 重译链。这是业务侧能写 `config.Name` 的前提；且非显示场景（按本地化名排序/搜索、名字拼进邮件/日志）依赖字段恒为当前语言，查询型模型覆盖不了。
- **一次性/海量/不挂行的文案**（任务对话、公告正文等）→ 走 `GetL10nText(key)` 查询，不进 bean、不给重译链加量。**text 上量时的第一个动作是把这类文案移出配置表，而不是给重译加脏标记/延迟**——延迟重译会引入"表已新、译文旧"的混合语言窗口，省的毫秒与切换链路耗时不在一个量级。
- `RefreshTranslateText` 的存在意义即此：**维护不变量换消费模型**——删掉它省毫秒级重译，赔进去的是整个"业务代码零本地化感知"的读法（本地化调用泄漏进 N 处业务点 + 非显示场景静默拿到旧语言快照）。

### 5.3 监听语言变更

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;
using Hotfix.Framework.Localization;

public class UITextUpdater
{
    private EventModule m_eventModule;

    public void Init()
    {
        m_eventModule = ModuleManager.GetModule<EventModule>();

        m_eventModule.Subscribe<LanguageChangeEventArgs>(OnLanguageChanged);
    }

    private void OnLanguageChanged(GameEventArgs e)
    {
        var args = e as LanguageChangeEventArgs;
        UnityEngine.Debug.Log($"语言已切换: {args.OldELanguage} → {args.ELanguage}");

        // 刷新所有 UI 文本
        RefreshAllUIText();
    }

    private void RefreshAllUIText() { /* ... */ }
}
```

## 6. 目录结构

```text
Localization/
├── LanguageChangeEventArgs.cs        # 语言变更事件
├── ILocalizationPersistence.cs       # 语言持久化接口（Game 层实现并注入）
├── LocalizationModule.cs             # 模块生命周期与内部实现（取词/英语兜底懒加载/存档/广播）
├── LocalizationModule.API.cs         # 模块公共 API（语言读写/GetL10nText/SetLanguageAsync）
└── README.md                         # 本文档
```

> 语言枚举 `ELanguage` 为配置生成（`Framework/Config/AutoGen/ELanguage.cs`，`Hotfix.Framework.Config`），多语言 key 常量类 `L10nKey` 在 `Game/AutoGen/Tables/Extension/` 下（`is_code=true` 的 key）。

## 7. 依赖

- **Hotfix.Framework.Core**：提供 `ModuleBase` 基类、`ModuleManager`
- **Hotfix.Framework.Config**：配置表系统（`ConfigModule`、语言枚举 `ELanguage` 为 `fw` 分组生成到本命名空间；`TbLocalization`/`TbLanguageDef` 仍在 `Hotfix.Game.Config`，经 `ILocalizationTable` 注入取词；语言定义表 `TbLanguageDef` 由 AOT `LaunchLanguageRegistry` 消费）
- **Hotfix.Framework.Event**：事件系统（`EventModule`、`GameEventArgs`）
- **ILocalizationPersistence**（本模块接口）：语言存档抽象；Game 层实现 `LanguagePersistence` 并经组合根注入，模块不直接依赖 `SaveModule`
- **AOT.Framework.Core.Log**：日志（`FuLogger`）

## 8. 最佳实践

1. **Key 命名规范**：使用 `模块_功能_元素` 格式，如 `UI_Shop_BuyBtn`
2. **避免硬编码**：所有用户可见文本都应通过 `GetL10nText` 获取
3. **缓存文本**：频繁使用的文本可在初始化时缓存，避免重复查询
4. **语言变更时刷新**：UI 界面应监听 `LanguageChangeEventArgs` 事件，及时刷新文本
5. **兜底语言**：目标语种译文为空时二段查询英语兜底表（懒加载：首次 miss 触发加载，加载完成后后续查询生效；首次 miss 若英语表尚未就绪则返回 `[key]` 占位符）
6. **参数格式化**：需要动态内容的文本使用 `params object[] args` 参数，配置表中使用 `{0}`、`{1}` 等占位符

## 9. 注意事项

1. 语言切换后的文本刷新：FGUI 声明式绑定（第 11 节）与业务数据绑定（`WinBase._OnLanguageChanged` 的 `OnOpen`）自动执行；仅自管文本的界面需要自行订阅 `Subscribe<LanguageChangeEventArgs>(...)` 手动刷新
2. 本地化文本 Key 在配置表中必须唯一
3. 取不到译文（key 在表中不存在，或目标语种与英语兜底皆为空）时，`GetL10nText` 返回 `[key]` 占位符并输出错误日志
4. 语言设置存储在本地，卸载游戏后不会丢失
5. `SetLanguageAsync` 对 `Unspecified`、未定义或未注册的语种记录错误并返回 false。例如英文加载中传入 `(ELanguage)999`，不会取消英文请求，也不会发起额外下载。

## 10. 扩展：新增多语言资源类型

体系当前仅覆盖**文本**。未来要按语言区分其他资源（图片 / 音频 / 字体等）时，参照本模块的取词实现：

1. **数据侧**：在 `Config/Excels/Tables/` 新建资源表（如 `TbLocalizationImage`：`key` + `is_code` + 各语言列存资源路径）。**不能放 `Excels/Local/`**（该目录是文本校验专用通道）；表名加入 `CsharpL10NKeyCodeTarget.CollectKeys` 筛选后 key 常量随 `L10nKey` 生成。完整数据侧步骤见 `Config/README.md` 的「扩展：新增多语言资源类型」。
2. **运行时侧**：新增取词扩展（独立的资源取词类或本模块内扩展方法），取值模式与本模块一致：查表 → 取当前语种值 → 空值回退英语兜底 → 参数格式化；返回的资源路径交由 `AssetModule` 加载。
3. **联动**：新增类型表后，未来"扩语言"时须同步加语言列（与 `TbLocalization` / `TbLanguageDef` / 枚举 sheet 联动）。

## 11. FGUI 声明式多语言（L10n 插件）

除代码取文本（`GetL10nText`）外，FGUI 界面还支持**声明式**多语言：编辑器插件把 key 写进组件 `customData`，运行时自动应用，业务代码零参与。

### 11.1 链路

```
编辑器（L10nKeyBind 插件）选中组件绑定 key → customData 的 "L10n:<key>"（或控制器模式 "L10n:<ctrl>,0=k1,1=k2"）段 → 随包发布
  → FairyGUI 包构造时（Setup_AfterAdd 锚点）只做解析 + 控制器订阅（不应用文本）
  → UIPackage.CreateObject 出口 GObject.FlushL10n(g)：整棵树构建完成后统一解析取文本写入 text/title
    （叶子类与祖先组件的 Setup 会回填包默认文本，统一应用必须发生在其后）
  → 语言切换时 WinBase._OnLanguageChanged：OnOpen() + FairyGUI.GObject.RefreshAllL10n(WinUI) 遍历重应用
  → 窗口池化复用/暂停恢复/遮挡恢复（_OnOpen/_OnResume/_OnReveal）：补一次 RefreshAllL10n（隐藏期间语言可能已切换）
```

### 11.2 委托两阶段注入

| 阶段 | 注入 | 文本源 |
|---|---|---|
| AOT（启动期） | `LaunchLocalization.InitializeAsync`（**必须先于加载界面创建**，声明式绑定构建时即取文本） | AOT 表（`LaunchLocalizationText/tblocalizationaot`） |
| 热更后 | `HotfixLauncher.InitDependenciesAsync`（覆盖式） | 热更表 `TbLocalization` |

### 11.3 约定与坑

- **可绑组件**：GTextField（text）/ GButton（title）/ GLabel（title）；`INPUTTEXT` 等动态输入禁止绑定
- **动态文本禁止绑 L10n**：代码每次 `SetText`/`Refresh` 的组件与 L10n 声明是两套来源，会互相覆盖——单一文本来源；业务 `OnOpen` 在 L10n 刷新**之后**执行，动态赋值可覆盖
- **应用时机在 FlushL10n**：Setup 锚点只解析 + 订阅控制器；叶子类/祖先组件的 Setup 会回填包默认文本，统一应用在 `UIPackage.CreateObject` 出口——**新增"Setup 后写 text/title 的组件类型"无需再打补丁**
- **隐藏窗口刷新**：`_OnLanguageChanged` 只刷可见窗口；池化复用/暂停/遮挡的窗口由 `_OnOpen/_OnResume/_OnReveal` 补 `RefreshAllL10n`
- **控制器模式**：绑定格式 `L10n:<ctrl>,<pageId>=<key>,...`；控制器切页（onChanged）自动重应用；插件面板可视化绑定（下拉选控制器 + 逐页 key + None 首项）
- **key 查不到**：热更侧显示 `[key]`；AOT 侧（表缺 key 返回空串）回退显示 key 原文（`ResolveL10nText` 空串回退，避免空白）

### 11.4 相关文件

| 文件 | 说明 |
|---|---|
| `3rdPlugins/FairyGUI/Scripts/UI/CustomExt/*.L10n.cs` | FairyGUI 运行时钩子（解析/订阅/应用/遍历，partial 分部；`FlushL10n` 统一应用） |
| `3rdPlugins/FairyGUI/Scripts/UI/UIPackage.cs` | `CreateObject` 出口调用 `FlushL10n`（L10n：统一应用锚点） |
| `FairyGUIProject/plugins/L10nKeyBind/` | 编辑器插件（Lua），见其 README |
| 设计文档 | `Docs/superpowers/specs/2026-09-19-fgui-l10n-design.md` |

## 12. 语言偏好持久化（AOT/Hotfix 双源同步）

语言偏好存在两处，语义为"同一次安装内保持一致"：

| 阶段 | 存储 | 读取方 |
|---|---|---|
| AOT（启动期） | PlayerPrefs 键 `AOT_Localization_Language`（**字符串名**，常量 `LaunchLocalization.LANGUAGE_PREF_KEY`） | `LaunchLocalization.LoadLanguagePreference`（字符串名 → 注册表校验；无偏好回落系统语言） |
| 热更期 | `ILocalizationPersistence` / `LanguagePersistence`（`LanguageSave`，`LocalData/Language.data`，枚举名字符串） | `LocalizationModule.SetPersistence`（名称缺失或无效时保留当前选择） |

偏好和存档只接受 `LaunchLanguageRegistry` 中的单个名称，忽略大小写。例如 `english` 解析为 `English`，字符串 `"3"` 和逗号组合均无效。运行时枚举 `(ELanguage)3` 仍表示英语。偏好无效时按系统语言映射，未支持的系统语言回退英语。无效存档不主动改写。

**同步契约**（违反会导致下次启动 AOT 界面语言与本侧不一致）：
1. 热更侧切换语言（`SetLanguageAsync` 成功后的 `ApplyLanguageChangeAsync`）：标记存档后**必须同步写 PlayerPrefs**
2. `OnInit` 启动收敛：把最终语言回写 PlayerPrefs，修正旧版本漂移
3. 模块 `OnDispose` 释放注入的持久化实现；Game 层 `LanguagePersistence.Dispose` 会先同步落盘未确认变更再注销
3. 热更框架引用 AOT 本地化用 `using AOT.Launch.Localization;`，并给框架侧枚举起别名 `using ELanguage = Hotfix.Framework.Config.ELanguage;`（`LocalizationModule.cs`；两份生成的 `ELanguage` 同名会 CS0104）

## 13. 多语言表健康检查工具（CleanL10nKeys）

`Tools/CleanL10nKeys/`：五项检查一次运行，完整报告写 `Tools/CleanL10nKeys/多语言配置报告.txt`（gitignore），控制台/Unity 对话框只输出带色摘要。

| # | 检查 | 说明 |
|---|---|---|
| 1 | 未引用 key（可清理） | 代码/配置数据/FGUI 三类引用源都不含的 key；`--apply` 删除 Excel 行（**不导表**，导表手动） |
| 2 | 缺失 key | 已被引用（代码/FGUI）但表中不存在 → 运行时会显示 `[key]` |
| 3 | 翻译覆盖率 | 逐表逐语言空列统计 |
| 4 | FGUI 硬编码文本 | 未绑定 L10n 的静态中文（推动声明式化） |
| 5 | key 命名规范 | `^[a-z][a-z0-9_]*$` |

**Unity 菜单**（`FuFramework/多语言检查/`）：`生成现存问题报告`(1010) → `打开现存问题报告`(1011) → `清理多语言配置表`(1012，确认对话框后删行)。

**自引用排除**（检查正确性的关键）：生成的 `L10nKey.cs`/`LaunchL10nKey.cs`（含全部 is_code key 字面量）不作为引用源；配置数据扫描范围为 `Bundles/Config/Data/*.bytes`，本地化拆分产物在 `Bundles/Config/Localization/tblocalization_*.bytes`，天然不在扫描范围内（否则所有 key 永远"被引用"）。

**盲区**：动态拼接 key（`"common_" + x`）双向静态分析均不可检测，清理/缺失清单须人工核对。

## 14. 改造历程索引（2026-09 ~ 2026-11）

| 提交 | 内容 |
|---|---|
| `f700f494` `1b16b4a9` `4c7a21a2` `da87d6de` `fec3d904` | 体系主体：gen 脚本英文化 / cs-bean / AOT 前置本地化 / FGUI 声明式 / EventPool 多 handler 修复 |
| `743f6d7f` `e7b9a2ed` `8da575f2` | 二次解析修复 / AOT 启动时序 + 偏好双源 / 插件文档 |
| `c6e0cb5a` `6f1a7060` | CleanL10nKeys 初版 / 删除一次性迁移脚本 |
| `d5e0c1ec` | 健康检查五项升级（批1） |
| `9ab48d06` | FlushL10n 统一应用 + 隐藏窗口刷新（批2，演进替代 `743f6d7f` 的逐叶子补丁） |
| `361ac543` `2fc26efa` `d6761b7b` | 插件控制器模式交互 / 面板自适应 / None 首项（批4） |
| `fee02235` | 产物按语种拆分（Luban PostProcess）+ is_code 三端剥离 + 英语兜底二段查询 |
| `71c8978c` | 服务端配置生成修复 + 表/枚举分组接线 + 客户端专属表排除（多语言表重命名 `-c-`） |
| `96c9fbe5` `331a8df9` `a6fc0648` `81d27834` | 热更侧产物/bean 切 key+value；注册表 Entry 字段包化；必需列收缩至 language/name/system_language；运维口径文档化 |
| `06261030` `41039ddf` `c34d8e51` | 配置数据格式收敛单 bin（删 json 生成链路与模板/宏），本地化拆分产物恒 `.bytes` |
| `a489c6c4` `e4ac68e3` | Provider 接口/类并入模块 + 抽 `LocalizationModule.API.cs`；取词双层合并为单入口 `GetL10nText` |
| `fd825dc6` | AOT LaunchLocalization 收敛单文件（合并 Parse 分部/去假异步/删死迁移分支） |
| `d1a1dc66` | 补挂 `ICancelAsync`：热重启排水此前跳过本模块在途切语言 |

详细设计：`Docs/superpowers/specs/2026-09-17-aot-localization-design.md`、`Docs/superpowers/specs/2026-09-19-fgui-l10n-design.md`。
