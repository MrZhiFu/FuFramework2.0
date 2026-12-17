---
paths:
  - "{Config/**,**/Localization/**}"
---

# 本地化（L10N）

## 体系

- **语种数据化**：6 个语种（简中/繁中/英/日/韩/西），增删语种**零代码改动**——加一列 Excel + 重跑生成即可。
- **语种清单事实源**：`Config/Excels/Tables/L-LanguageDef-c-语言定义.xlsx`，生成物 `AOT/Launch/Localization/AutoGen/LaunchLanguageRegistry.cs`（`cs-language-registry` 目标，禁手改）。`Entry` 为数据驱动字段包（主键 Name + `GetField("列名")` 字典，LanguageDef 加列零改动），含系统语言映射 switch、语种排序与英语兜底（`Fallback` 固定 English）。删/增语种只改配置数据（LanguageDef 行 + 各本地化表语言列 + `ELanguage` 枚举成员），本类随生成自动更新。
- **产物按语种拆分**：`Unity/Assets/Bundles/Config/Data`（业务表）与 `Unity/Assets/Bundles/Config/Localization`（`tblocalization_<语种>.bytes`）。
- **API 统一入口**：`GetL10nText`。取词双层合并已收敛为单入口，勿再分散调用。
- **英语兜底二段查询**：当前语种缺 key → 回退英语 → 再缺回退 key 本身。

## 本地化表

- 位置：`Config/Excels/Local/*.xlsx`。
- **必须有 `is_code`（bool）列**（缺列 Luban 报错终止）。`is_code=true` 的 key 才导出到 `L10nKey.cs`（代码引用用），false 只进数据产物供表间引用。
- key 为代号式；bean 的 `_Localization_Key` 在反序列化时固化，改 key 名需同步。

## AOT 前置本地化（热更进度条文本）

- 表：`Config/Excels/Local/L-LocalizationAOT-aot-热更前.xlsx`。**第 2 段必须连写 `LocalizationAOT` 成独立表名**，第 3 段 `aot` 是分组；**key 列头必须是 `key`**。
- aot 段**只生成 L10nKey + 数据**（不生成表代码——表代码硬依赖 Hotfix 基类，AOT 不能反向引用）。
- 生成静态类：Hotfix 侧 `L10nKey`，AOT 侧 `LaunchL10nKey`。
- **两段 cs-l10n-key 都必须带 `-x outputSaver.cs-l10n-key.cleanUpOutputDir=false`**——Luban 的 FileCleaner 默认会删掉输出目录中非本 target 的手写文件。
- 运行时：`AOT/Launch/Localization/LaunchLocalization.cs` 自包含解析（`ParseBin` 把行读进字典）。**bin 解析按 Excel 列序硬约定——改表列必须同步 `ParseBin` 的读列顺序**。数据在 `Assets/Resources/LaunchLocalizationText/`。
- `LaunchLocalization.InitializeAsync` **必须先于** `LaunchView.CreateAsync`（声明式 L10n 绑定在构建时即解析）。

## TableManager 接线（定案）

`TableManager.Localization.cs` 提供实例级 `SubscribeLanguageChange()` / `UnsubscribeLanguageChange()` / `OnLanguageChanged` / `RefreshTranslateText()`。`HotfixLauncher.s_tableManager` 只做生命周期簿记：加载前退订旧实例 → 加载 → 订阅新实例并登记。

**关键契约**：退订旧实例与覆盖 `s_tableManager` 必须在**固定次序**中完成，否则热重启泄漏订阅。

**已否决方案（勿再提）**：TableManager 静态单例、HotfixLauncher 静态 handler、放进 ConfigModule。

## 已裁决、勿重提

- **Provider 不抽接口**：`ILocalizationProvider` 已并入 `LocalizationModule`（a489c6c4，对齐 13 模块分部惯例）。接第二种数据源（第三方翻译 SDK 等）时**再抽接口**——按"机制等真实热点出现再加"原则。注：跨程序集后为表数据单独定义了 `ILocalizationTable`（Game 适配器包装 `TbLocalization`，经 `LocalizationModule.SetLocalizationTable` 注入；`EnglishTableLoader` 返回 `ILocalizationTable`），不是恢复 `ILocalizationProvider`。
- **`ELanguage` 枚举维持现状**（编译期投影，字符串化已否，写入 Config/README）；现由 `fw` 分组生成到 `Hotfix.Framework.Config.ELanguage`（同时保留 AOT 的 `AOT.Launch.Localization.ELanguage`）。
- **重译成本模型**：单次=TryGetValue+Value 直读，万行 1~2ms/十万行 20ms。text 上量时第一动作是把一次性文案分流到 `GetL10nText` 查询，**不是加脏标记/延迟重译**（会引入"表已新、译文旧"混合窗口）。

## 语言偏好双源（必须同步）

- AOT 侧：`PlayerPrefs` 键 `AOT_Localization_Language`（字符串，常量 `LaunchLocalization.LANGUAGE_PREF_KEY`）。
- 热更侧：`ILocalizationPersistence`（Game 层实现 `Game/Save/LanguagePersistence.cs`，存档键 `SaveKeys.Language`，数据 `LanguageSave`，位于 `LocalData/Language.data`；早先的 `StorageModule` 已删除）。
- **热更侧切语言时必须同步写 PlayerPrefs**（`SetLanguageAsync` 成功路径 `ApplyLanguageChangeAsync` 内），`OnInit` 启动时收敛回写——否则下次启动 AOT 界面语言与本侧不一致。

## FGUI 声明式多语言

- 编辑器插件 `FairyGUIProject/plugins/L10nKeyBind/` 把 key 写进组件 customData 的 `L10n:` 段。
- 运行时钩子在 `3rdPlugins/FairyGUI/Scripts/UI/CustomExt/*.L10n.cs`（partial）。
- **可绑定类型白名单**：`TEXT` / `RICHTEXT` / `EXT_BUTTON` / `EXT_LABEL`（二级判别：先按 objectType，component 再按 extentionId）。`INPUTTEXT`（输入框）运行时动态输入，**禁绑**。
- **动态文本禁绑**（两套来源互覆）：代码每次打开会 `SetText` 的组件（数字/时间/进度）不要绑 L10n。
- **控制器模式**（逐页 key）与普通绑定互斥，后提交者覆盖。
- 切语言刷新：`WinBase._OnLanguageChanged`（业务绑定）+ `GObject.RefreshAllL10n(WinUI)`。
- 叶子类（GTextField/GButton/GLabel）的 `Setup_AfterAdd` 会在基类解析 L10n 后又从包数据回填默认文本。因此 **L10n 文本应用不在 `Setup_AfterAdd` 做**：基类只解析 key 并订阅控制器页，文本统一由 `UIPackage.CreateObject` 完成后的 `GObject.FlushL10n` 应用。新增叶子类型只需覆写 `ShouldHandleL10nGear()` / `OnApplyL10nText()`。
