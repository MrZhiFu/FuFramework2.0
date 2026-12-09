namespace FairyGuiCli;

/// <summary>
/// 项目上下文 — 定位 FairyGUI UI 项目根、bridge 目录、assets 目录。
///
/// exe 放置位置: client/ui_project/fairygui-cli.exe
/// 因此 exe 自身所在目录就是 UI 项目根，无需搜索。
/// </summary>
public sealed class ProjectContext
{
    /// <summary>UI 项目根目录（exe 所在目录）</summary>
    public string ProjectRoot { get; }

    /// <summary>FairyGUI assets 目录（UI 包根）</summary>
    public string AssetsPath { get; }

    /// <summary>MCPBridge 插件目录</summary>
    public string PluginPath { get; }

    /// <summary>bridge 通信目录（与 Lua 侧 PluginPath/../bridge 对齐）</summary>
    public string BridgePath { get; }

    /// <summary>显式 --project 覆盖的项目根（null 表示用 exe 自身目录）</summary>
    private readonly string? _explicitProject;

    public ProjectContext(string? explicitProject = null, bool ignoreValidation = false)
    {
        _explicitProject = explicitProject;

        ProjectRoot = ResolveProjectRoot(explicitProject, ignoreValidation);

        AssetsPath = Path.Combine(ProjectRoot, "assets");
        PluginPath = Path.Combine(ProjectRoot, "plugins", "MCPBridge");
        BridgePath = Path.Combine(PluginPath, "bridge");
    }

    /// <summary>
    /// 解析 UI 项目根目录。
    /// 优先级：--project 参数 > exe 自身目录。
    /// </summary>
    private static string ResolveProjectRoot(string? explicitProject, bool ignoreValidation)
    {
        string root;

        if (!string.IsNullOrEmpty(explicitProject))
        {
            root = Path.GetFullPath(explicitProject);
        }
        else
        {
            // exe 自身所在目录就是 UI 项目根（部署在 client/ui_project/ 下）
            root = AppContext.BaseDirectory;
            // 开发阶段（dotnet run）BaseDirectory 是 bin/Debug/net8.0/，
            // 向上查找直到找到 plugins/MCPBridge 标记
            root = FindProjectRootFromDir(root);
        }

        // 验证：必须是有效的 UI 项目（含 plugins/MCPBridge 或 assets）
        if (!ignoreValidation && !IsValidProject(root))
        {
            throw new DirectoryNotFoundException(
                $"无效的 FairyGUI UI 项目目录: {root}\n" +
                $"期望包含 plugins/MCPBridge/ 或 assets/ 子目录。\n" +
                $"提示：将 fairygui-cli.exe 放置到 UI 项目根目录（含 assets/ 的目录），或用 --project 指定。");
        }

        return root;
    }

    /// <summary>
    /// 从指定目录向上查找 UI 项目根（找 plugins/MCPBridge 标记）。
    /// 用于开发阶段（dotnet run 时 exe 在 bin 目录）。
    /// </summary>
    private static string FindProjectRootFromDir(string startDir)
    {
        var dir = startDir;
        for (int i = 0; i < 10; i++)
        {
            if (Directory.Exists(Path.Combine(dir, "plugins", "MCPBridge")) ||
                Directory.Exists(Path.Combine(dir, "assets")))
            {
                return dir;
            }
            var parent = Directory.GetParent(dir);
            if (parent == null) break;
            dir = parent.FullName;
        }
        return startDir; // 找不到就返回原目录，由 IsValidProject 报错
    }

    /// <summary>
    /// 验证是否为有效的 FairyGUI UI 项目目录。
    /// </summary>
    private static bool IsValidProject(string root)
    {
        return Directory.Exists(Path.Combine(root, "plugins", "MCPBridge")) ||
               Directory.Exists(Path.Combine(root, "assets"));
    }

    /// <summary>
    /// 获取指定包的目录路径。
    /// </summary>
    public string GetPackageDir(string packageName) => Path.Combine(AssetsPath, packageName);

    public override string ToString() => $"ProjectRoot={ProjectRoot}, Bridge={BridgePath}";
}
