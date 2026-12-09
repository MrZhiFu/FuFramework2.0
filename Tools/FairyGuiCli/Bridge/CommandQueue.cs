using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FairyGuiCli.Bridge;

/// <summary>
/// 文件轮询通信层 — CLI 与 FairyGUI Lua 插件之间的进程间通信。
///
/// 通信流程（与 Python 版 _send_command 一致）：
/// 1. CLI 写命令 JSON 到 bridge/commands/&lt;id&gt;.json
/// 2. Lua 插件每 100ms 轮询 commands/ 目录，执行命令
/// 3. Lua 插件写结果 JSON 到 bridge/results/&lt;id&gt;.json
/// 4. CLI 轮询读取结果文件，返回
/// </summary>
public sealed class CommandQueue
{
    private readonly string _commandsDir;
    private readonly string _resultsDir;
    private readonly string _screenshotsDir;

    public string BridgePath { get; }
    public string ScreenshotsDir => _screenshotsDir;

    public CommandQueue(string bridgePath)
    {
        BridgePath = bridgePath;
        _commandsDir = Path.Combine(bridgePath, "commands");
        _resultsDir = Path.Combine(bridgePath, "results");
        _screenshotsDir = Path.Combine(bridgePath, "screenshots");
    }

    /// <summary>
    /// 确保 commands/results/screenshots 目录存在。
    /// </summary>
    public void EnsureDirs()
    {
        Directory.CreateDirectory(_commandsDir);
        Directory.CreateDirectory(_resultsDir);
        Directory.CreateDirectory(_screenshotsDir);
    }

    /// <summary>
    /// 发送命令到 Lua 插件并等待结果（同步阻塞，轮询文件）。
    /// 翻译自 Python editor_tools._send_command。
    /// </summary>
    /// <param name="action">命令类型（如 "list_packages"、"open_component"）</param>
    /// <param name="parameters">命令参数</param>
    /// <param name="timeoutMs">超时毫秒数，默认 5000</param>
    /// <returns>命令结果；超时/出错返回 status=error 的结果</returns>
    public CommandResult Send(string action, Dictionary<string, object?>? parameters = null, int timeoutMs = 5000)
    {
        EnsureDirs();

        var cmdId = "cmd_" + Guid.NewGuid().ToString("N")[..8];
        var command = new Command
        {
            Id = cmdId,
            Action = action,
            Params = parameters ?? new(),
            Timeout = timeoutMs
        };

        var cmdFile = Path.Combine(_commandsDir, $"{cmdId}.json");
        var resultFile = Path.Combine(_resultsDir, $"{cmdId}.json");

        // 写命令文件
        try
        {
            var json = JsonSerializer.Serialize(command, BridgeJsonContext.Default.Command);
            File.WriteAllText(cmdFile, json);
        }
        catch (Exception e)
        {
            return new CommandResult { Id = cmdId, Status = "error", Error = $"无法写入命令文件: {e.Message}" };
        }

        // 轮询等待结果文件
        var sw = Stopwatch.StartNew();
        var timeoutSec = timeoutMs / 1000.0;

        // 先等待一个轮询周期，避免空转
        Thread.Sleep(50);

        while (sw.Elapsed.TotalSeconds < timeoutSec)
        {
            if (File.Exists(resultFile))
            {
                try
                {
                    var content = File.ReadAllText(resultFile);
                    var result = JsonSerializer.Deserialize(content, BridgeJsonContext.Default.CommandResult);
                    if (result != null)
                    {
                        // 清理结果文件
                        TryDelete(resultFile);
                        return result;
                    }
                }
                catch (JsonException)
                {
                    // 文件可能还在写入中，继续等待
                }
                catch (Exception)
                {
                    // 其他异常也继续等待
                }
            }
            Thread.Sleep(100); // 与 Lua 端轮询周期一致
        }

        // 超时，清理命令文件
        TryDelete(cmdFile);

        return new CommandResult
        {
            Id = cmdId,
            Status = "error",
            Error = $"命令超时 ({timeoutMs}ms) - 请检查 FairyGUI 编辑器是否正在运行、MCPBridge 插件是否已加载"
        };
    }

    /// <summary>
    /// 发送一个"即发即忘"命令（不等结果）。用于 reload 等通知类命令。
    /// 翻译自 Python file_tools._send_reload_command。
    /// </summary>
    public void SendFireAndForget(string action, Dictionary<string, object?>? parameters = null)
    {
        EnsureDirs();
        var cmdId = "fnf_" + Guid.NewGuid().ToString("N")[..8];
        var command = new Command
        {
            Id = cmdId,
            Action = action,
            Params = parameters ?? new(),
            Timeout = 5000
        };
        var cmdFile = Path.Combine(_commandsDir, $"{cmdId}.json");
        try
        {
            var json = JsonSerializer.Serialize(command, BridgeJsonContext.Default.Command);
            File.WriteAllText(cmdFile, json);
        }
        catch
        {
            // 即发即忘，忽略错误
        }
    }

    /// <summary>
    /// 获取截图保存目录。
    /// </summary>
    public string GetScreenshotPath(string saveName)
    {
        if (!saveName.EndsWith(".png")) saveName += ".png";
        return Path.Combine(_screenshotsDir, saveName);
    }

    /// <summary>
    /// 检查 bridge 目录是否就绪（目录存在）。
    /// </summary>
    public bool IsReady => Directory.Exists(_commandsDir) && Directory.Exists(_resultsDir);

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { /* 忽略清理失败 */ }
    }
}
