namespace FairyGuiCli;

/// <summary>
/// 命令超时常量集中管理。
/// 编辑器往返命令（经文件轮询与 Lua 插件通信）默认 15s，留出编辑器响应 + 渲染时间；
/// 发布类命令耗时较长，保持原有长超时。
/// </summary>
public static class CommandTimeouts
{
    /// <summary>普通编辑器命令（activate/open/save/switch-controller 等）</summary>
    public const int Editor = 15000;

    /// <summary>截图类命令（screenshot/capture-preview，含渲染等待）</summary>
    public const int Screenshot = 15000;

    /// <summary>健康度诊断（status，list_packages 探测通信）</summary>
    public const int Diagnostic = 5000;

    /// <summary>发布单个 UI 包</summary>
    public const int PublishPackage = 60000;

    /// <summary>发布所有 UI 包</summary>
    public const int PublishAll = 300000;

    /// <summary>
    /// 解析最终超时：显式 --timeout 优先，否则用默认值。
    /// </summary>
    public static int Resolve(int timeoutOverride, int defaultMs) =>
        timeoutOverride > 0 ? timeoutOverride : defaultMs;
}
