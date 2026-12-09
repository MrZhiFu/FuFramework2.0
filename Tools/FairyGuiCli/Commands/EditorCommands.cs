using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using FairyGuiCli.Bridge;
using FairyGuiCli.Platform;

namespace FairyGuiCli.Commands;

/// <summary>
/// 编辑器交互命令 — 通过文件轮询与 FairyGUI Lua 插件通信。
/// 翻译自 Python editor_tools.py。
/// </summary>
public static class EditorCommands
{
    /// <summary>editor activate — 激活编辑器窗口</summary>
    public static int Activate(CommandQueue queue, OutputWriter output, int timeoutOverride)
    {
        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Editor);
        var result = queue.Send("activate", null, timeout);
        if (result.IsSuccess) return output.Text("编辑器已激活");
        return FormatResult(output, result);
    }

    /// <summary>editor reload [pkg] — 刷新资源</summary>
    public static int Reload(CommandQueue queue, OutputWriter output, string? packageName, int timeoutOverride)
    {
        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Editor);
        var parameters = packageName != null
            ? new Dictionary<string, object?> { ["package_name"] = packageName }
            : new Dictionary<string, object?>();
        var result = queue.Send("reload", parameters, timeout);
        return FormatResult(output, result);
    }

    /// <summary>editor open — 打开组件</summary>
    public static int Open(CommandQueue queue, OutputWriter output, string? pkg, string? comp, int timeoutOverride)
    {
        if (string.IsNullOrEmpty(pkg) || string.IsNullOrEmpty(comp))
            return output.Error("用法: editor open <包> <组件>");

        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Editor);
        var result = queue.Send("open_component", new()
        {
            ["package_name"] = pkg,
            ["component_name"] = comp
        }, timeout);

        if (result.IsSuccess && result.Data != null)
        {
            var url = GetStr(result.Data, "url");
            var path = GetStr(result.Data, "path");
            return output.Text($"已打开组件: {pkg}/{comp}\nURL: {url}\n路径: {path}");
        }
        return FormatResult(output, result);
    }

    /// <summary>editor preview — 预览组件</summary>
    public static int Preview(CommandQueue queue, OutputWriter output, string? pkg, string? comp, int timeoutOverride)
    {
        if (string.IsNullOrEmpty(pkg) || string.IsNullOrEmpty(comp))
            return output.Error("用法: editor preview <包> <组件>");

        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Editor);
        var result = queue.Send("preview", new()
        {
            ["package_name"] = pkg,
            ["component_name"] = comp
        }, timeout);

        if (result.IsSuccess)
            return output.Text($"正在预览组件: {pkg}/{comp}\n提示：使用 editor screenshot --target preview 可以截取预览窗口");
        return FormatResult(output, result);
    }

    /// <summary>editor screenshot — 截图（Win32 PrintWindow 全屏 / Lua 预览）</summary>
    public static int Screenshot(ProjectContext ctx, CommandQueue queue, OutputWriter output, string target, string? saveName, int timeoutOverride)
    {
        saveName ??= $"screenshot_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Screenshot);

        if (target == "editor")
        {
            // 全屏截图：Win32 PrintWindow
            var screenshotPath = Path.Combine(ctx.BridgePath, "screenshots", $"{saveName}.png");

            // 激活窗口并等待渲染
            EditorWindow.Activate(0.3);

            if (EditorWindow.CaptureScreenshot(screenshotPath))
                return output.Text($"截图已保存: {screenshotPath}\n文件名: {saveName}.png");
            return output.Error("截图失败: 无法捕获编辑器窗口，请确认编辑器正在运行");
        }

        // 预览截图：通过 Lua 插件 GetScreenShot
        var result = queue.Send("screenshot", new()
        {
            ["target"] = "preview",
            ["save_name"] = saveName
        }, timeout);

        if (result.IsSuccess && result.Data != null)
        {
            var path = GetStr(result.Data, "path");
            return output.Text($"截图已保存: {path}\n文件名: {saveName}.png");
        }
        return output.Error($"截图失败: {result.Error}");
    }

    /// <summary>editor start-test — 启动 F5 预览</summary>
    public static int StartTest(CommandQueue queue, OutputWriter output, string? pkg, string? comp, string? device, int timeoutOverride)
    {
        if (string.IsNullOrEmpty(pkg) || string.IsNullOrEmpty(comp))
            return output.Error("用法: editor start-test <包> <组件> [--device 设备名]");

        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Screenshot);
        var parameters = new Dictionary<string, object?>
        {
            ["package_name"] = pkg,
            ["component_name"] = comp
        };
        if (device != null) parameters["device_name"] = device;

        var result = queue.Send("start_test", parameters, timeout);

        if (result.IsSuccess && result.Data != null)
        {
            var itemName = GetStr(result.Data, "item_name", comp);
            var deviceName = GetStr(result.Data, "device", "default");
            var resX = GetInt(result.Data, "resolutionX");
            var resY = GetInt(result.Data, "resolutionY");
            var lines = new List<string> { $"预览已启动: {pkg}/{itemName}" };
            if (device != null) lines.Add($"设备: {deviceName} ({resX}x{resY})");
            lines.Add("提示: 使用 editor capture-preview 截图，editor stop-test 停止预览");
            return output.Text(string.Join("\n", lines));
        }
        return FormatResult(output, result);
    }

    /// <summary>editor capture-preview — 截取预览截图</summary>
    public static int CapturePreview(CommandQueue queue, OutputWriter output, string? saveName, string? device, int timeoutOverride)
    {
        saveName ??= $"preview_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Screenshot);

        var parameters = new Dictionary<string, object?> { ["save_name"] = saveName };
        if (device != null) parameters["device_name"] = device;

        var result = queue.Send("capture_preview", parameters, timeout);

        if (result.IsSuccess && result.Data != null)
        {
            var path = GetStr(result.Data, "path");
            var filename = GetStr(result.Data, "screenshot", $"{saveName}.png");
            return output.Text($"预览截图已保存: {path}\n文件名: {filename}");
        }
        return output.Error($"截图失败: {result.Error}");
    }

    /// <summary>editor stop-test — 停止预览</summary>
    public static int StopTest(CommandQueue queue, OutputWriter output, int timeoutOverride)
    {
        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Editor);
        var result = queue.Send("stop_test", null, timeout);
        if (result.IsSuccess && result.Data != null && GetBool(result.Data, "stopped"))
            return output.Text("预览已停止");
        return FormatResult(output, result);
    }

    /// <summary>editor list-controllers — 列出控制器</summary>
    public static int ListControllers(CommandQueue queue, OutputWriter output, int timeoutOverride)
    {
        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Editor);
        var result = queue.Send("list_controllers", null, timeout);

        if (result.IsSuccess && result.Data != null)
        {
            var controllers = result.Data.GetValueOrDefault("controllers");
            var compName = GetStr(result.Data, "component", "unknown");

            if (controllers is JsonElement je && je.ValueKind == JsonValueKind.Array)
            {
                if (je.GetArrayLength() == 0)
                    return output.Text($"组件 '{compName}' 没有控制器");

                var lines = new List<string> { $"组件 '{compName}' 共 {je.GetArrayLength()} 个控制器:\n" };
                foreach (var ctrl in je.EnumerateArray())
                {
                    var name = ctrl.GetProperty("name").GetString() ?? "?";
                    var selected = ctrl.GetProperty("selectedIndex").GetInt32();
                    var pageCount = ctrl.GetProperty("pageCount").GetInt32();
                    lines.Add($"  {name} - 当前页: {selected}, 共{pageCount}页");
                }
                return output.Text(string.Join("\n", lines));
            }
        }
        return FormatResult(output, result);
    }

    /// <summary>editor switch-controller — 切换控制器</summary>
    public static int SwitchController(ProjectContext ctx, CommandQueue queue, OutputWriter output, string? ctrlName, int pageIndex, string? pageName, int timeoutOverride)
    {
        if (string.IsNullOrEmpty(ctrlName))
            return output.Error("用法: editor switch-controller <控制器名> [--index N | --page 页名]");

        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Editor);

        // 如果用 page_name，先解析为 index
        if (pageName != null && pageIndex < 0)
        {
            // 从 list_controllers 获取包名组件名，再从 XML 解析页名映射
            var listResult = queue.Send("list_controllers", null, timeout);
            if (listResult.IsSuccess && listResult.Data != null)
            {
                var pkg = GetStr(listResult.Data, "package_name");
                var comp = GetStr(listResult.Data, "component_name");
                if (!string.IsNullOrEmpty(pkg) && !string.IsNullOrEmpty(comp))
                {
                    pageIndex = ResolvePageNameToIndex(ctx, pkg, comp, ctrlName!, pageName);
                    if (pageIndex < 0)
                        return output.Error($"页面不存在: '{pageName}'（控制器: {ctrlName}）");
                }
            }
        }

        if (pageIndex < 0)
            return output.Error("缺少参数: 需要 --index 或有效的 --page");

        var result = queue.Send("switch_controller", new()
        {
            ["controller_name"] = ctrlName,
            ["page_index"] = pageIndex
        }, timeout);

        if (result.IsSuccess && result.Data != null)
        {
            var oldIdx = GetInt(result.Data, "oldIndex");
            var newIdx = GetInt(result.Data, "newIndex");
            var total = GetInt(result.Data, "totalPages");
            return output.Text($"控制器 '{ctrlName}' 已切换: 页 {oldIdx} → {newIdx}, 共 {total} 页");
        }
        return FormatResult(output, result);
    }

    /// <summary>editor select-element — 选中元素</summary>
    public static int SelectElement(CommandQueue queue, OutputWriter output, string? elemName, int timeoutOverride)
    {
        if (string.IsNullOrEmpty(elemName))
            return output.Error("用法: editor select-element <元素名>");

        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Editor);
        var result = queue.Send("select_element", new() { ["element_name"] = elemName }, timeout);

        if (result.IsSuccess && result.Data != null)
        {
            var verified = GetBool(result.Data, "selection_verified");
            var synced = GetBool(result.Data, "inspector_synced");
            var lines = new List<string> { $"已选中元素: {elemName}" };
            lines.Add($"selection 验证: {(verified ? "通过" : "未通过（请检查元素名）")}");
            lines.Add($"检查器面板同步: {(synced ? "已同步" : "未同步（FairyEditor 私有 API 限制）")}");
            return output.Text(string.Join("\n", lines));
        }
        return output.Error($"选中元素失败: {result.Error}");
    }

    /// <summary>editor save — 保存</summary>
    public static int Save(CommandQueue queue, OutputWriter output, int timeoutOverride)
    {
        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Editor);
        var result = queue.Send("save", null, timeout);
        return FormatResult(output, result);
    }

    /// <summary>editor close — 关闭</summary>
    public static int Close(CommandQueue queue, OutputWriter output, int timeoutOverride)
    {
        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.Editor);
        var result = queue.Send("close", null, timeout);
        return FormatResult(output, result);
    }

    /// <summary>plugin reload — 热重载命令处理器</summary>
    public static int ReloadPlugin(ProjectContext ctx, CommandQueue queue, OutputWriter output, int timeoutOverride)
    {
        var signalPath = Path.Combine(ctx.BridgePath, "reload_signal");
        try
        {
            Directory.CreateDirectory(ctx.BridgePath);
            File.WriteAllText(signalPath, "reload");
        }
        catch (Exception e)
        {
            return output.Error($"创建重载信号失败: {e.Message}");
        }

        // 等待信号被处理（插件每 100ms 轮询）
        Thread.Sleep(1000);

        if (File.Exists(signalPath))
            return output.Text("重载信号已发送，但可能未被处理（编辑器是否在前台？）");

        // 验证插件仍可通信
        var testResult = queue.Send("list_packages", null, CommandTimeouts.Diagnostic);
        if (testResult.IsSuccess)
            return output.Text("命令处理器已热重载成功");
        return output.Text("重载信号已处理，但通信验证失败，请检查 command_handler.lua 是否有语法错误");
    }

    // ========== 辅助方法 ==========

    /// <summary>
    /// 统一格式化命令结果：成功时把 Data 原样输出为 JSON（无 Data 则输出 {"status":"success"}），
    /// 失败时输出错误。
    /// </summary>
    private static int FormatResult(OutputWriter output, CommandResult result)
    {
        if (result.IsSuccess)
        {
            if (result.Data != null && result.Data.Count > 0)
                return output.Data(ResultToJson(result.Data));
            return output.Data(new JsonObject { ["status"] = "success" });
        }
        return output.Error($"操作失败: {result.Error}");
    }

    /// <summary>将命令结果的 Dictionary 转为 JsonObject（AOT 友好，不依赖反射）</summary>
    private static JsonObject ResultToJson(Dictionary<string, object?> data)
    {
        var node = new JsonObject();
        foreach (var kv in data)
        {
            node[kv.Key] = ToJsonValue(kv.Value);
        }
        return node;
    }

    private static JsonNode? ToJsonValue(object? v) => v switch
    {
        null => null,
        string s => JsonValue.Create(s),
        int i => JsonValue.Create(i),
        long l => JsonValue.Create(l),
        double d => JsonValue.Create(d),
        bool b => JsonValue.Create(b),
        JsonElement je => JsonNode.Parse(je.GetRawText()),
        _ => JsonValue.Create(v.ToString())
    };

    private static int ResolvePageNameToIndex(ProjectContext ctx, string pkg, string comp, string ctrlName, string pageName)
    {
        var xml = ComponentXmlReader.ReadComponentXml(ctx, pkg, comp);
        if (xml == null) return -1;
        try
        {
            var doc = System.Xml.Linq.XDocument.Parse(xml);
            foreach (var ctrl in doc.Root!.Elements("controller"))
            {
                if (ctrl.Attribute("name")?.Value != ctrlName) continue;
                var pages = ctrl.Attribute("pages")?.Value ?? "";
                var parts = pages.Split(',', StringSplitOptions.RemoveEmptyEntries);
                for (int i = 1; i < parts.Length; i += 2)
                {
                    if (parts[i] == pageName) return i / 2;
                }
            }
        }
        catch { }
        return -1;
    }

    private static string GetStr(Dictionary<string, object?> d, string key, string defaultValue = "") =>
        d.TryGetValue(key, out var v) ? FormatValue(v) : defaultValue;

    private static int GetInt(Dictionary<string, object?> d, string key) =>
        d.TryGetValue(key, out var v) ? v switch
        {
            int i => i,
            long l => (int)l,
            double db => (int)db,
            JsonElement je => je.ValueKind == JsonValueKind.Number ? (je.TryGetInt32(out var i) ? i : (int)je.GetDouble()) : 0,
            _ => 0
        } : 0;

    private static bool GetBool(Dictionary<string, object?> d, string key) =>
        d.TryGetValue(key, out var v) && v is JsonElement je && je.ValueKind == JsonValueKind.True;

    private static string FormatValue(object? v) => v switch
    {
        null => "",
        string s => s,
        int i => i.ToString(CultureInfo.InvariantCulture),
        bool b => b.ToString().ToLowerInvariant(),
        JsonElement je => je.ValueKind switch
        {
            JsonValueKind.String => je.GetString() ?? "",
            JsonValueKind.Number => je.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => je.GetRawText()
        },
        _ => v.ToString() ?? ""
    };
}
