using System.Diagnostics;
using System.Text.Json.Nodes;

namespace FairyGuiCli.Commands;

/// <summary>
/// instances 命令 — 列出在线的 FairyGUI 实例（通过心跳检测）。
///
/// 机制：每个 MCPBridge 插件每 ~5 秒向 bridge/.alive 写时间戳。
/// instances list 扫描已知的 ui_project 位置，检测哪些 bridge 的心跳新鲜。
/// </summary>
public static class InstancesCommand
{
    /// <summary>心跳文件最大年龄（秒），超过则认为实例离线</summary>
    private const int HeartbeatMaxAgeSec = 15;

    /// <summary>
    /// 列出在线实例。扫描候选项目路径（从父目录向下找 ui_project）。
    /// </summary>
    public static int List(OutputWriter output, string? searchRoot = null)
    {
        // 候选搜索根：默认从 exe 上两级开始扫描所有项目的 ui_project
        // 用户可通过 --project 的父目录指定，或从 cwd 向上找 work 目录
        var candidates = FindCandidateProjects(searchRoot);

        var online = new JsonArray();

        foreach (var (projectPath, bridgePath) in candidates)
        {
            var status = CheckInstance(bridgePath);
            if (status.IsOnline)
            {
                online.Add(new JsonObject
                {
                    ["project"] = projectPath,
                    ["bridge"] = bridgePath,
                    ["last_heartbeat"] = status.LastHeartbeat?.ToString("yyyy-MM-dd HH:mm:ss") ?? "",
                    ["age_sec"] = status.AgeSec
                });
            }
        }

        if (online.Count == 0)
        {
            return output.Text(
                "未发现在线的 FairyGUI 实例。\n\n" +
                "可能原因:\n" +
                "  - 没有打开 FairyGUI 编辑器\n" +
                "  - MCPBridge 插件未加载\n" +
                "  - 心跳功能未启用（需 Lua 插件写入 bridge/.alive）\n\n" +
                "提示：用 --project <项目路径> 直接指定目标项目，不依赖心跳发现。");
        }

        return output.Data(new JsonObject
        {
            ["count"] = online.Count,
            ["instances"] = online
        });
    }

    /// <summary>查找候选的 FairyGUI 项目（含 plugins/MCPBridge/bridge 的 ui_project 目录）</summary>
    private static List<(string projectPath, string bridgePath)> FindCandidateProjects(string? searchRoot)
    {
        var results = new List<(string, string)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 候选根目录列表
        var roots = new List<string>();
        if (searchRoot != null)
        {
            roots.Add(searchRoot);
        }
        else
        {
            // 从 exe 所在目录向上找，再加常见位置
            var exeDir = AppContext.BaseDirectory;
            for (int i = 0; i < 5; i++)
            {
                var parent = Directory.GetParent(exeDir);
                if (parent == null) break;
                exeDir = parent.FullName;
            }
            roots.Add(exeDir);
        }

        foreach (var root in roots.Distinct())
        {
            if (!Directory.Exists(root)) continue;
            try
            {
                // 搜索 root 下最多 4 层深度的 ui_project 目录
                foreach (var dir in EnumerateDirectoriesSafe(root, maxDepth: 4))
                {
                    if (!dir.EndsWith("ui_project", StringComparison.OrdinalIgnoreCase)) continue;
                    var bridgePath = Path.Combine(dir, "plugins", "MCPBridge", "bridge");
                    if (Directory.Exists(bridgePath))
                    {
                        var fullProject = Path.GetFullPath(dir);
                        if (seen.Add(fullProject))
                        {
                            results.Add((fullProject, Path.GetFullPath(bridgePath)));
                        }
                    }
                }
            }
            catch { }
        }

        return results;
    }

    /// <summary>安全枚举目录（忽略无权限的）</summary>
    private static IEnumerable<string> EnumerateDirectoriesSafe(string root, int maxDepth)
    {
        var stack = new Stack<(string path, int depth)>();
        stack.Push((root, 0));
        while (stack.Count > 0)
        {
            var (path, depth) = stack.Pop();
            yield return path;
            if (depth >= maxDepth) continue;
            string[] subdirs;
            try { subdirs = Directory.GetDirectories(path); }
            catch { continue; }
            foreach (var s in subdirs)
            {
                // 跳过 .git, node_modules 等
                var name = Path.GetFileName(s);
                if (name.StartsWith('.') || name is "node_modules" or "bin" or "obj" or "Temp") continue;
                stack.Push((s, depth + 1));
            }
        }
    }

    /// <summary>检查单个实例的在线状态（心跳文件新鲜度）</summary>
    private static (bool IsOnline, DateTime? LastHeartbeat, int AgeSec) CheckInstance(string bridgePath)
    {
        var aliveFile = Path.Combine(bridgePath, ".alive");
        if (!File.Exists(aliveFile)) return (false, null, -1);

        try
        {
            var content = File.ReadAllText(aliveFile).Trim();
            // 心跳内容是 Unix 时间戳（Lua os.time）或 ISO 时间
            DateTime lastBeat;
            if (long.TryParse(content, out var unixTs))
            {
                lastBeat = DateTimeOffset.FromUnixTimeSeconds(unixTs).LocalDateTime;
            }
            else if (!DateTime.TryParse(content, out lastBeat))
            {
                // 用文件修改时间兜底
                lastBeat = File.GetLastWriteTime(aliveFile);
            }

            var ageSec = (int)(DateTime.Now - lastBeat).TotalSeconds;
            return (ageSec <= HeartbeatMaxAgeSec, lastBeat, ageSec);
        }
        catch
        {
            return (false, null, -1);
        }
    }
}
