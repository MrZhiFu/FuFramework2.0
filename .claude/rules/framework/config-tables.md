---
paths:
  - "{Config/**,Tools/Luban/**}"
---

# 配置表（Luban）

## 目录

| 目录 | 放什么 | 禁则 |
|---|---|---|
| `Config/Excels/Tables/` | 普通配置表**和资源类多语言表**（图片/音频等） | — |
| `Config/Excels/Local/` | **仅**文本类本地化表（必须带 `key` 字段） | 资源类多语言表**不得**放这里 |
| `Config/Excels/` 根 | 仅 `__tables__.xlsx` / `__beans__.xlsx` / `__enums__.xlsx` | **不得**放任何数据表 |

- 生成代码：`Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/`（`Generate/` 表代码、`Extension/` 语言 key）；框架共享枚举（`fw` 分组）生成到 `Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen/`（命名空间 `Hotfix.Framework.Config`）
- 生成脚本：`Config/gen-client-bin.{bat,sh}`、`Config/gen-server-bin.{bat,sh}`

## 文件命名（自动注册）

```
[单字母前缀]-[英文表名]-[组名(可选)]-[中文注释].xlsx
```

- 表名 = `Tb` + 第 1、2 个 `-` 之间的英文段。`C-Achievement-成就表.xlsx` → `TbAchievement`
- **英文段不得含空格或下划线**——importer 按 `-` 和 `_` 双分隔符切名，`C-Achievement_Extra-成就表.xlsx` 会被切成 `TbAchievement`
- 前缀段是**单个**字母或数字（正则 `[a-zA-Z0-9]-`）
- 组名段：`c` / `s` / `aot`（`fw` 仅用于枚举/Bean 的 group 列，不用于表文件名）
- **项目用自定义 importer 按文件名自动注册——不要往 `__tables__.xlsx` 加行**
- 同名表多个文件自动合并（本地化表按模块分文件归并进同一张表）
- 支持 `xlsx` / `xls` / `xlsm` / `csv`

## 主键与 bean 定义

- 表 mode 恒 map、index 恒空 → **每张表第一个真实字段即主键**。
- `#` 开头的列名是注释列，**不导出、不算字段**。
- 数据表行结构一律从表头推导（importer 硬编码）→ **禁止在 `__beans__.xlsx` 定义与数据表同名的 bean**（会重复定义报错）。

## 生成流程

改表后（含脚本批量写表），主会话从仓库根目录执行以下命令。只有修改了 Luban 源码或模板时才先重建工具。

```powershell
# 仅源码或模板改动时执行这两行
.\Tools\Luban\build-luban.bat ci
if ($LASTEXITCODE -ne 0) { throw "Luban build failed" }
```

```bash
# 先生成客户端和服务端，再验证 Unity 编译
bash .claude/fu-unity-compile.sh --config
```

单独排查生成时，可从仓库根运行 `Config/gen-client-bin.bat ci`、`Config/gen-server-bin.bat ci`。两个脚本自行进入 Config 目录，非零退出立即排查，双击仍会暂停。单独生成不代替主会话验收。

**改模板后必须重跑 build-luban**，否则用的还是旧 dll。`gen-client-bin` 依次生成客户端、框架共享枚举、AOT 数据与代码、AOT 语言注册表，最后同步 YooAsset 收集器。框架枚举通过 `-t framework -c cs-enums` 把 `fw` 分组生成到 Framework 程序集。

- **bin 不入库**（gitignore），gen 脚本检测到 `bin/Luban.dll` 缺失时**自动先构建**——换机/新 clone 直接跑 gen 即可，无前置步骤。
- **不要手工改 `bin/Templates`**——build-luban 会先清空 `bin/` 再整体构建，模板随构建（csproj 复制）从 source 重新落入 bin，手工改动会被覆盖。模板以 `Tools/Luban/source/src/.../Templates/` 为准。
- **本项目改了 Luban 源码**（改源码前必读，完整清单见 `Tools/Luban/README.md`「本项目定制」）：管线顺序修正（DefaultPipeline）、自定义表导入器（FuFrameworkTableImporter）、多语言文本提供器（Luban.L10N）、三个自定义 code target（L10nKey/仅枚举/LanguageRegistry）、两个按语种拆分 PostProcess、条件生成模板函数（scriban 嵌套 for 赋值不穿透作用域，判定逻辑必须放 C# 扩展）、cs-bin 跳过 `fw` 组枚举（`CsharpBinCodeTarget.ShouldGenerateEnum`，模板 `bean.sbn` 顶补 `using Hotfix.Framework.Config;`）、服务端 bin 模板。

## 输出目录清理（cleanUpOutputDir）

Luban 的清理模型是「输出目录 = 本轮生成物的集合」：`LocalFileSaver.BeforeSave` 默认开启清理（**未配置时即 true**），`FileCleaner` 递归枚举输出目录，**删光不在本轮写入清单里的非 `.meta` 文件**（`.meta` 唯一豁免）。它没有「同目录共存手写文件」的概念。

- **混居目录必须配 `cleanUpOutputDir=false`**：`Game/AutoGen/Tables/Extension/`（生成 `L10nKey.cs` + 手写 `TableManager.Localization.cs`/`ExternalTypeUtil.cs`）由 `cs-l10n-key` 目标写入，`gen-client-bin.bat` 已显式配 false；AOT 侧 `Launch/Localization/AutoGen/` 三个目标（cs-l10n-key/cs-enums/cs-language-registry）**各自都配了 false**。新目标指向混居目录时同样必须配——漏配一个，该目标一跑就会把目录里其他文件当垃圾删掉（机制见 `Tools/Luban/source/src/Luban.Core/OutputSaver/LocalFileSaver.cs`）。
- **纯生成目录保持默认清理**：`Tables/Generate/`（cs-bin）无手写文件，清理保证删表后旧生成物不残留。
- 对照 `Config/gen-client-bin.bat` 和 `.sh` 中的 `cleanUpOutputDir=false`，包括框架枚举目标。**改输出目录或新增 target 时逐个核对**，目录属性（混居/纯生成）登记在对应目录的 README。

## 表级分组（文件名第 3 段）

文件名格式：`排序编号-表名-分组-描述.xlsx`，如 `U-UIConfig-c-UI配置表.xlsx`。

- 分组段为 `c` → 仅客户端；`aot` → AOT 段。
- **只有脚本传了 `-x tableImporter.target=<target>` 才生效**：不传时所有带分组段的表都会被**静默跳过**（无任何报错）。现有 client/server/AOT 各段已补齐。
- 排除客户端专属表：文件名加 `-c-`。服务端产物由 LocalFileSaver 自动 `[remove]`。

## 枚举/Bean 分组

`Config/Excels/__enums__.xlsx` / `__beans__.xlsx` 的 `group` 列：

- 分组为空且目标含 default 组 → **无条件导出**（与是否被表引用无关）。
- 分组非空 → 仅目标 groups 包含时才导出。
- 被表字段引用到的类型经可达性自动补入。
- `fw` 分组枚举（`EUILayer`、`EUITweenType`、`EGuideType`、`EGuideSaveType`、`EGuideTriggerType`、`ERedDotKey`、`ERedDotDisplayMode`、`ERedDotCleanStrategy`、`ERedDotLogicType`、`ESoundGroup`、`EEntityGroup`、`ELanguage`(=`fw,aot`)）由 `framework` target 生成到 `Hotfix.Framework.Config`；client 的 `cs-bin` 跳过这些枚举（`bean.sbn` 的 `using Hotfix.Framework.Config;` 负责解析类型引用）。表/行 Bean 仍在 Game 程序集，Framework 模块经 `Provider` 接口读取（见 `rules/architecture/project-structure.md`）。

当前服务端仅保留：Achievement / Item / GlobalDefine 三表 + EQuality/EItemType/EItemSubType/EItemUseType 四枚举。

## is_code 列（本地化表）

本地化表的 `is_code`（bool）列：**为 true 的 key 才导出到 `L10nKey.cs`**，供代码引用；false 只进数据产物。

**本地化表缺 `is_code` 列 → Luban 直接报错终止**（`CollectKeysFromTable` 强制）。新增本地化表必须带该列。

## 服务端模板坑（已修，勿回退）

- `LongDataMaps` 是 `SortedDictionary<long,T>`，枚举键必须 `(long)` 强转。
- 服务端不引用 Luban 运行时，集合 ToString 必须用 `FuFramework.Core.Config.StringUtil`。

## 模板与数据格式的坑

- **scriban 嵌套 for 内赋值不穿透作用域**——模板里做条件判定（如 bean_needs_translate_text）必须写成 C# 扩展函数（`CsharpTemplateExtension`），模板内变量赋值不是正解。模板函数避免双重载歧义（单一签名）；`DefTable` 成员是 `value_ttype`；cs-simple-json 的 table.sbn 用 `__value_type`。
- **Excel 嵌套 bean**：`##type` 行只写类型；复杂嵌套用 `#format=lite` 花括号逐层包裹（每层含单字段叶子都要 `{}`）。
- **ref 语法**：`ESoundGroup#ref=Tables.TbSoundGroup`；跨组 bean 引用有限制（client 专属表的 ref 会让 AOT 批报「ref 不存在」）。
- **双变体已收敛为单 bin**（客户端+服务端均只出 bin，json 变体已删）——删模板后先重生成→编译报 CS0407（RED）→改手写 Loader/解析侧转 GREEN，是变体改造的天然 TDD 形态。手写 Loader 与生成代码的委托签名由 `cs-bin` 产物直接配对，无额外宏开关（历史宏 `ENABLE_BINARY_CONFIG` 已移除）。

## 运行时访问

```csharp
using Hotfix.Framework.Core;
using Hotfix.Framework.Config;

ModuleManager.GetModule<ConfigModule>().GetConfig<T>();
```

- Framework 模块**不得直接 `GetConfig<TbXxx>()`** 引用游戏侧生成表/行类型：改为使用 Framework 侧 Provider 接口（`IUIConfigProvider`、`IGuideConfigProvider`、`IRedDotConfigProvider`、`ISoundConfigProvider`、`IEntityConfigProvider`、`ILocalizationTable`），Game 适配器位于 `Hotfix/Game/Config/`，由 `HotfixLauncher` 注入。`ConfigModule` 的 `GetConfig<T>` 供 Game 层业务直接使用。

自定义命名：`L-<表名>.xlsx` → `Tb<表名>`。
