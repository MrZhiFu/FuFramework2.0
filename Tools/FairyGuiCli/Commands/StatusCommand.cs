using System.Text.Json;
using System.Text.Json.Nodes;
using FairyGuiCli.Bridge;
using FairyGuiCli.Platform;

namespace FairyGuiCli.Commands;

/// <summary>
/// status 命令 — 编辑器与插件的健康度诊断。
/// 检查链路：编辑器进程/窗口 → bridge 目录完整性 → 心跳新鲜度 → 命令积压 → 结果残留 → 插件通信探活。
/// 输出结构化 JSON：overall（healthy/degraded/down）+ checks 数组（每项 name/status/detail/hint）。
/// </summary>
public static class StatusCommand
{
    /// <summary>心跳新鲜度阈值（秒），超过则视为插件不活跃</summary>
    private const int HeartbeatStaleSec = 15;

    /// <summary>命令积压告警阈值（commands/ 残留文件超过此数视为积压）</summary>
    private const int BacklogWarnThreshold = 3;

    public static int Run(ProjectContext ctx, CommandQueue queue, OutputWriter output, int timeoutOverride)
    {
        var checks = new JsonArray();
        bool editorOk = false;
        bool commOk = false;

        // 检查 1: 编辑器进程/窗口
        var (editorStatus, editorDetail) = CheckEditor();
        editorOk = editorStatus == "ok";
        checks.Add(MakeCheck("editor_process", editorStatus, editorDetail,
            editorOk ? null : "启动 FairyGUI 编辑器（需打开含 ui_project 的窗口）"));

        // 检查 2: bridge 目录完整性
        var (dirStatus, dirDetail) = CheckBridgeDirs(ctx.BridgePath);
        checks.Add(MakeCheck("bridge_dirs", dirStatus, dirDetail,
            dirStatus == "ok" ? null : "确认 MCPBridge 插件已加载（编辑器控制台应有 [MCPBridge] 插件已启动）"));

        // 检查 3: 心跳新鲜度
        var (hbStatus, hbDetail, _) = CheckHeartbeat(ctx.BridgePath);
        checks.Add(MakeCheck("heartbeat", hbStatus, hbDetail,
            hbStatus == "ok" ? null : "插件未写入心跳，可能 MCPBridge 未加载或轮询已停止"));

        // 检查 4: 命令积压（commands/ 残留文件）
        var (backlogStatus, backlogDetail) = CheckBacklog(ctx.BridgePath);
        checks.Add(MakeCheck("command_backlog", backlogStatus, backlogDetail,
            backlogStatus == "ok" ? null : "插件未消费命令，检查 command_handler.lua 是否有错误或编辑器是否卡死"));

        // 检查 5: 结果残留（results/ 未清理的旧结果）
        var (residueStatus, residueDetail) = CheckResultResidue(ctx.BridgePath);
        checks.Add(MakeCheck("result_residue", residueStatus, residueDetail,
            residueStatus == "ok" ? null : "旧结果文件未清理，不影响功能但建议清理"));

        // 检查 6: 插件通信探活（发送 list_packages）
        string overall;
        if (!editorOk || dirStatus == "down")
        {
            // 编辑器未运行或目录不存在，通信探活必然失败，跳过避免误导
            checks.Add(MakeCheck("plugin_comm", "skipped",
                "编辑器未运行或 bridge 目录缺失，跳过通信探活", null));
            commOk = false;
        }
        else
        {
            var (commStatus, commDetail) = CheckPluginComm(queue, timeoutOverride);
            commOk = commStatus == "ok";
            checks.Add(MakeCheck("plugin_comm", commStatus, commDetail,
                commOk ? null : "插件未响应 list_packages，检查 MCPBridge 是否加载、Lua 是否有语法错误"));
        }

        overall = ResolveOverall(editorOk, commOk, hbStatus, dirStatus);

        var result = new JsonObject
        {
            ["overall"] = overall,
            ["bridge_path"] = ctx.BridgePath,
            ["checks"] = checks
        };

        return output.Data(result);
    }

    /// <summary>综合判定总体健康度</summary>
    private static string ResolveOverall(bool editorOk, bool commOk, string heartbeatStatus, string dirStatus)
    {
        // down: 编辑器未运行 或 bridge 目录缺失 或 通信完全不通
        if (!editorOk || dirStatus == "down" || !commOk)
            return "down";
        // degraded: 心跳异常 或 积压
        if (heartbeatStatus != "ok")
            return "degraded";
        return "healthy";
    }

    // ========== 各检查项 ==========

    private static (string status, string detail) CheckEditor()
    {
        if (WindowsProcess.IsEditorRunning())
            return ("ok", "FairyGUI 编辑器窗口已检测到");
        return ("down", "未检测到 FairyGUI 编辑器进程/窗口");
    }

    private static (string status, string detail) CheckBridgeDirs(string bridgePath)
    {
        if (!Directory.Exists(bridgePath))
            return ("down", $"bridge 目录不存在: {bridgePath}");

        string[] required = { "commands", "results", "screenshots" };
        var missing = new List<string>();
        foreach (var d in required)
        {
            if (!Directory.Exists(Path.Combine(bridgePath, d)))
                missing.Add(d);
        }

        if (missing.Count > 0)
            return ("warn", $"缺少子目录: {string.Join(", ", missing)}");
        return ("ok", "bridge 目录结构完整");
    }

    private static (string status, string detail, int ageSec) CheckHeartbeat(string bridgePath)
    {
        var aliveFile = Path.Combine(bridgePath, ".alive");
        if (!File.Exists(aliveFile))
            return ("warn", "心跳文件 .alive 不存在", -1);

        try
        {
            var content = File.ReadAllText(aliveFile).Trim();
            DateTime lastBeat;
            if (long.TryParse(content, out var unixTs))
                lastBeat = DateTimeOffset.FromUnixTimeSeconds(unixTs).LocalDateTime;
            else if (!DateTime.TryParse(content, out lastBeat))
                lastBeat = File.GetLastWriteTime(aliveFile);

            int ageSec = (int)(DateTime.Now - lastBeat).TotalSeconds;
            if (ageSec <= HeartbeatStaleSec)
                return ("ok", $"心跳新鲜（{ageSec}秒前）", ageSec);
            return ("warn", $"心跳过期（{ageSec}秒前，阈值{HeartbeatStaleSec}s）", ageSec);
        }
        catch (Exception e)
        {
            return ("warn", $"读取心跳失败: {e.Message}", -1);
        }
    }

    private static (string status, string detail) CheckBacklog(string bridgePath)
    {
        var commandsDir = Path.Combine(bridgePath, "commands");
        if (!Directory.Exists(commandsDir))
            return ("ok", "commands 目录不存在（无积压）");

        try
        {
            var files = Directory.GetFiles(commandsDir, "*.json");
            if (files.Length == 0)
                return ("ok", "无待处理命令");
            if (files.Length <= BacklogWarnThreshold)
                return ("ok", $"{files.Length} 个待处理命令（正常范围）");
            return ("warn", $"{files.Length} 个待处理命令（超过阈值{BacklogWarnThreshold}，疑似积压）");
        }
        catch (Exception e)
        {
            return ("warn", $"检查积压失败: {e.Message}");
        }
    }

    private static (string status, string detail) CheckResultResidue(string bridgePath)
    {
        var resultsDir = Path.Combine(bridgePath, "results");
        if (!Directory.Exists(resultsDir))
            return ("ok", "results 目录不存在");

        try
        {
            var files = Directory.GetFiles(resultsDir, "*.json");
            if (files.Length == 0)
                return ("ok", "无残留结果文件");
            return ("ok", $"{files.Length} 个残留结果文件（不影响功能）");
        }
        catch (Exception e)
        {
            return ("warn", $"检查残留失败: {e.Message}");
        }
    }

    private static (string status, string detail) CheckPluginComm(CommandQueue queue, int timeoutOverride)
    {
        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Diagnostic);
        var result = queue.Send("list_packages", null, timeout);

        if (result.IsSuccess && result.Data != null)
        {
            var pkgCount = ToInt(result.Data.GetValueOrDefault("count"));
            return ("ok", $"插件通信正常，已加载 {pkgCount} 个 UI 包");
        }
        if ((result.Error ?? "").Contains("超时", StringComparison.OrdinalIgnoreCase))
            return ("down", "插件通信超时（list_packages 无响应）");
        return ("down", $"插件通信异常: {result.Error}");
    }

    // ========== 辅助 ==========

    private static JsonObject MakeCheck(string name, string status, string detail, string? hint)
    {
        var node = new JsonObject
        {
            ["name"] = name,
            ["status"] = status,
            ["detail"] = detail
        };
        if (hint != null) node["hint"] = hint;
        return node;
    }

    private static int ToInt(object? v) => v switch
    {
        int i => i,
        long l => (int)l,
        double d => (int)d,
        JsonElement je => je.ValueKind switch
        {
            JsonValueKind.Number => je.TryGetInt32(out var i) ? i : (int)je.GetDouble(),
            _ => 0
        },
        _ => 0
    };
}
