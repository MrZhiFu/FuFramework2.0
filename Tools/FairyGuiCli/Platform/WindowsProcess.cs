using System.Runtime.Versioning;
using FairyGuiCli.Platform;

namespace FairyGuiCli.Platform;

/// <summary>
/// 编辑器运行检测 — 统一用 EditorWindow（窗口检测比进程名更准确）。
/// </summary>
public static class WindowsProcess
{
    /// <summary>检查 FairyGUI 编辑器是否在运行（通过窗口存在性判断）</summary>
    [SupportedOSPlatform("windows")]
    public static bool IsEditorRunning() => EditorWindow.IsRunning();
}
