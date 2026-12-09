namespace FairyGuiCli;

/// <summary>
/// 帮助文本集中管理 — 全局帮助 + 各子命令专属帮助。
/// 调用方按命令路径（如 "packages info"）查找，未命中则回退全局帮助。
/// </summary>
public static class HelpTexts
{
    /// <summary>全局帮助（fairygui-cli --help 或无参时显示）</summary>
    public const string Global = """
        FairyGUI CLI - 操作 FairyGUI 编辑器的命令行工具

        用法: fairygui-cli <命令> [选项]
              fairygui-cli <命令> --help    查看子命令详细帮助

        实例 & 状态:
          instances list                  列出在线实例（心跳检测）
          status                          编辑器/插件健康度诊断（进程/通信/心跳/积压）

        包/资源查询（只读，直接解析 package.xml，无需编辑器运行）:
          packages list                   列出所有 UI 包
          packages info <包名>            包详情（组件/图片/字体数）
          resources list <包名> [--type]  列出包内资源（component|image|font|folder）
          components search <模式>        跨包模糊搜索组件（大小写不敏感）
          components read <包> <组件>     读取组件原始 XML
          components parse <包> <组件>    解析组件为结构化描述
          components validate <包> <组件> 验证组件规范

        编辑器交互（需编辑器运行 + MCPBridge 插件加载）:
          editor activate                激活编辑器窗口
          editor reload [包名]           刷新项目或指定包资源
          editor open <包> <组件>        打开组件进行编辑
          editor preview <包> <组件>     预览组件
          editor screenshot [--target]   截图（--target editor|preview，默认 editor）
          editor start-test <包> <组件>  启动 F5 预览（--device 指定设备）
          editor capture-preview         截取预览截图（--device/--name 可选）
          editor stop-test               停止预览
          editor list-controllers        列出当前组件控制器
          editor switch-controller <名>  切换控制器页（--index 或 --page）
          editor select-element <名>     选中元素
          editor save                    保存当前组件
          editor close                   关闭当前组件

        发布 & 插件:
          publish package <包名>         发布指定 UI 包
          publish all                    发布所有 UI 包
          plugin reload                  热重载 command_handler.lua

        全局选项（所有命令可用）:
          --project <路径>   指定 UI 项目根（默认用 exe 所在目录）
          --timeout <毫秒>   覆盖命令超时（编辑器类默认 15s，发布类 60s/300s）
          -h, --help         显示帮助（加在子命令后查看其专属帮助）

        输出格式: 统一 JSON（stdout），错误走 stderr。
        """;

    /// <summary>按命令路径获取专属帮助，未命中返回 null（由调用方回退全局）</summary>
    public static string? ForCommand(string command) => command switch
    {
        "instances" or "instances list" => Instances,
        "status" => Status,
        "packages" or "packages list" => PackagesList,
        "packages info" => PackagesInfo,
        "resources" or "resources list" => ResourcesList,
        "components" or "components search" => ComponentsSearch,
        "components read" => ComponentsRead,
        "components parse" => ComponentsParse,
        "components validate" => ComponentsValidate,
        "editor" or "editor activate" => EditorActivate,
        "editor reload" => EditorReload,
        "editor open" => EditorOpen,
        "editor preview" => EditorPreview,
        "editor screenshot" => EditorScreenshot,
        "editor start-test" => EditorStartTest,
        "editor capture-preview" => EditorCapturePreview,
        "editor stop-test" => EditorStopTest,
        "editor list-controllers" => EditorListControllers,
        "editor switch-controller" => EditorSwitchController,
        "editor select-element" => EditorSelectElement,
        "editor save" => EditorSave,
        "editor close" => EditorClose,
        "publish" or "publish package" => PublishPackage,
        "publish all" => PublishAll,
        "plugin" or "plugin reload" => PluginReload,
        _ => null
    };

    private const string Instances = """
        instances list - 列出在线的 FairyGUI 实例

        用法: fairygui-cli instances list [--root <搜索根目录>]

        机制: 每个 MCPBridge 插件每约 5 秒向 bridge/.alive 写时间戳。
              本命令扫描候选 ui_project 目录，检测哪些 bridge 的心跳新鲜（<15s）。

        选项:
          --root <目录>   搜索根（默认从 exe 上两级目录扫描）

        输出: 在线实例列表（项目路径/心跳时间/bridge 路径）。

        提示: 若已知目标项目，直接用 --project <路径> 操作，不依赖心跳发现。
        """;

    private const string Status = """
        status - 编辑器与插件健康度诊断

        用法: fairygui-cli status

        检查项（每项给出 ok/warn/error + 修复建议）:
          1. 编辑器进程/窗口是否运行
          2. bridge 目录是否完整（commands/results/screenshots）
          3. 心跳新鲜度（.alive 文件年龄，>15s 视为异常）
          4. 命令积压（commands/ 残留待处理文件数）
          5. 结果残留（results/ 未清理的旧结果数）
          6. 插件通信探活（发送 list_packages 验证 Lua 端响应）

        输出: 结构化 JSON，含 overall（healthy/degraded/down）+ 各项 detail。
        """;

    private const string PackagesList = """
        packages list - 列出所有 UI 包

        用法: fairygui-cli packages list

        直接解析 assets/*/package.xml，无需编辑器运行。
        输出每包的 name / id / resources（资源总数）。
        """;

    private const string PackagesInfo = """
        packages info - 查看包详情

        用法: fairygui-cli packages info <包名>

        参数:
          <包名>   UI 包名（assets/ 下的目录名，如 common、Bag）

        输出: 包 id / 资源统计（组件/图片/字体/文件夹数）/ 完整组件列表
              （name / id / exported / path）。

        说明: 输出完整不截断。如需按类型筛选，用 resources list --type。
        """;

    private const string ResourcesList = """
        resources list - 列出包内资源

        用法: fairygui-cli resources list <包名> [--type <类型>]

        参数:
          <包名>            UI 包名
          --type <类型>     筛选资源类型: component | image | font | folder

        不指定 --type 则列出全部资源。
        输出每项的 type / id / name / path / exported。
        """;

    private const string ComponentsSearch = """
        components search - 跨包模糊搜索组件

        用法: fairygui-cli components search <模式>

        参数:
          <模式>   组件名子串，大小写不敏感（如 "Button" 可匹配 button01、MyButton等）

        遍历所有包的 package.xml，返回 package / name / id / exported。
        """;

    private const string ComponentsRead = """
        components read - 读取组件原始 XML

        用法: fairygui-cli components read <包> <组件名>

        参数:
          <包>        UI 包名
          <组件名>    组件名（不含 .xml 后缀，如 BagMain）

        输出该组件 .xml 文件的原始内容。
        """;

    private const string ComponentsParse = """
        components parse - 解析组件结构

        用法: fairygui-cli components parse <包> <组件名>

        参数:
          <包>        UI 包名
          <组件名>    组件名

        输出结构化描述: 尺寸/控制器/显示列表树（含元素类型/名称/位置）。
        """;

    private const string ComponentsValidate = """
        components validate - 验证组件规范

        用法: fairygui-cli components validate <包> <组件名>

        参数:
          <包>        UI 包名
          <组件名>    组件名

        检查项: XML 合法性/属性规范/ID 唯一性等。
        输出问题列表（severity + message），无问题则返回通过。
        """;

    private const string EditorActivate = """
        editor activate - 激活编辑器窗口

        用法: fairygui-cli editor activate

        将 FairyGUI 编辑器窗口置前台（Win32 SetForegroundWindow）。
        超时: 15s。
        """;

    private const string EditorReload = """
        editor reload - 刷新资源

        用法: fairygui-cli editor reload [包名]

        参数:
          [包名]   指定则刷新单个包，省略则全量刷新项目

        内部多策略: pkg:Touch / pkg:Reload / item:Touch / RefreshPackage。
        超时: 15s。
        """;

    private const string EditorOpen = """
        editor open - 打开组件

        用法: fairygui-cli editor open <包> <组件名>

        参数:
          <包>        UI 包名
          <组件名>    组件名（支持 "Folder/Comp" 路径格式）

        在编辑器中打开文档，返回 url / path。
        超时: 15s。
        """;

    private const string EditorPreview = """
        editor preview - 预览组件

        用法: fairygui-cli editor preview <包> <组件名>

        参数:
          <包>        UI 包名
          <组件名>    组件名

        显示组件预览。配合 editor screenshot --target preview 截图。
        超时: 15s。
        """;

    private const string EditorScreenshot = """
        editor screenshot - 截图

        用法: fairygui-cli editor screenshot [--target editor|preview] [--name <名称>]

        选项:
          --target   editor（默认，Win32 PrintWindow 全屏）/ preview（Lua GetScreenShot 组件画布）
          --name     文件名（不含 .png 后缀），默认 screenshot_<时间戳>

        保存到 bridge/screenshots/<name>.png。
        超时: 15s。
        """;

    private const string EditorStartTest = """
        editor start-test - 启动 F5 预览

        用法: fairygui-cli editor start-test <包> <组件名> [--device "<设备名>"]

        参数:
          <包>           UI 包名
          <组件名>       组件名
          --device       模拟设备名（如 "iPhone X"，见 Adaptation 配置）

        配合 editor capture-preview 截图，editor stop-test 停止。
        超时: 15s。
        """;

    private const string EditorCapturePreview = """
        editor capture-preview - 截取预览截图

        用法: fairygui-cli editor capture-preview [--name <名称>] [--device "<设备名>"]

        选项:
          --name     文件名（不含 .png），默认 preview_<时间戳>
          --device   截图前切换到指定设备

        需先 editor start-test 启动预览。
        超时: 15s。
        """;

    private const string EditorStopTest = """
        editor stop-test - 停止预览

        用法: fairygui-cli editor stop-test

        停止 F5 预览并恢复 testView 原始尺寸。
        超时: 15s。
        """;

    private const string EditorListControllers = """
        editor list-controllers - 列出当前组件控制器

        用法: fairygui-cli editor list-controllers

        列出当前打开文档的所有控制器: name / selectedIndex / pageCount。
        超时: 15s。
        """;

    private const string EditorSwitchController = """
        editor switch-controller - 切换控制器页

        用法: fairygui-cli editor switch-controller <控制器名> --index <页号>
              fairygui-cli editor switch-controller <控制器名> --page <页名>

        参数:
          <控制器名>   控制器名称
          --index      目标页索引（从 0 开始）
          --page       目标页名（从 XML pages 解析）

        --index 与 --page 二选一。
        超时: 15s。
        """;

    private const string EditorSelectElement = """
        editor select-element - 选中元素

        用法: fairygui-cli editor select-element <元素名>

        参数:
          <元素名>   画布中元素的 name

        更新 selection（画布选中框）。
        限制: 检查器面板 inspectingTarget 是 FairyEditor 私有 setter，
              外部 Lua 无法写入，属性面板不会自动跟随。
        超时: 15s。
        """;

    private const string EditorSave = """
        editor save - 保存当前组件

        用法: fairygui-cli editor save

        保存编辑器中当前打开的文档。
        超时: 15s。
        """;

    private const string EditorClose = """
        editor close - 关闭当前组件

        用法: fairygui-cli editor close

        关闭编辑器中当前打开的文档。
        超时: 15s。
        """;

    private const string PublishPackage = """
        publish package - 发布指定 UI 包

        用法: fairygui-cli publish package <包名>

        参数:
          <包名>   要发布的 UI 包名

        发布到 Unity 客户端资源目录。
        超时: 60s（发布耗时较长）。
        """;

    private const string PublishAll = """
        publish all - 发布所有 UI 包

        用法: fairygui-cli publish all

        发布项目内所有 UI 包到 Unity 客户端。
        超时: 300s（全量发布耗时较长）。
        """;

    private const string PluginReload = """
        plugin reload - 热重载命令处理器

        用法: fairygui-cli plugin reload

        触发 MCPBridge 插件重新加载 command_handler.lua（无需重启编辑器）。
        用于修改 Lua 插件代码后即时生效。
        超时: 15s。
        """;
}
