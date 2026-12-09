using System.Text.Json;
using System.Text.Json.Nodes;
using FairyGuiCli.Bridge;

namespace FairyGuiCli.Commands;

/// <summary>
/// 发布命令 — 发布 UI 包到 Unity 项目。
/// 超时较长（单包 60s，全量 300s）。
/// </summary>
public static class PublishCommands
{
    /// <summary>publish package — 发布指定 UI 包</summary>
    public static int PublishPackage(CommandQueue queue, OutputWriter output, string? packageName, int timeoutOverride)
    {
        if (string.IsNullOrEmpty(packageName))
            return output.Error("用法: publish package <包名>");

        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.PublishPackage);
        var result = queue.Send("publish_package", new() { ["package_name"] = packageName }, timeout);

        if (result.IsSuccess && result.Data != null)
        {
            var published = GetBool(result.Data, "published");
            if (published)
            {
                var node = new JsonObject
                {
                    ["published"] = true,
                    ["package"] = GetStr(result.Data, "package", packageName!),
                    ["path"] = GetStr(result.Data, "path"),
                    ["method"] = GetStr(result.Data, "method")
                };
                var warning = GetStr(result.Data, "warning");
                if (!string.IsNullOrEmpty(warning)) node["warning"] = warning;
                return output.Data(node);
            }
            var reason = GetStr(result.Data, "reason", "未知原因");
            return output.Error($"发布失败: {reason}\n请尝试在编辑器中手动发布");
        }
        return output.Error($"发布失败: {result.Error}");
    }

    /// <summary>publish all — 发布所有 UI 包</summary>
    public static int PublishAll(CommandQueue queue, OutputWriter output, int timeoutOverride)
    {
        int timeout = CommandTimeouts.Resolve(timeoutOverride, CommandTimeouts.PublishAll);
        var result = queue.Send("publish_all", null, timeout);

        if (result.IsSuccess && result.Data != null)
        {
            var total = GetInt(result.Data, "total");
            var published = GetInt(result.Data, "published");
            var failed = GetInt(result.Data, "failed");

            if (published > 0)
            {
                var node = new JsonObject
                {
                    ["published"] = published,
                    ["total"] = total,
                    ["failed"] = failed,
                    ["method"] = GetStr(result.Data, "method")
                };
                // 包列表
                if (result.Data.TryGetValue("packages", out var pkgsObj) && pkgsObj is JsonElement je && je.ValueKind == JsonValueKind.Array)
                {
                    var arr = new JsonArray();
                    foreach (var p in je.EnumerateArray())
                    {
                        // 禁用泛型 Add(string)：NativeAOT 下 JsonArray.Add<T> 走 ConvertFromValue
                        // 反射路径抛 NotSupportedException，必须经 JsonValue.Create 的基本类型快路径
                        var name = p.GetString();
                        if (name != null) arr.Add(JsonValue.Create(name));
                    }
                    node["packages"] = arr;
                }
                return output.Data(node);
            }
            var reason = GetStr(result.Data, "reason", "未知原因");
            return output.Error($"发布失败: {reason}\n请尝试在编辑器中手动发布（菜单: 项目 > 发布）");
        }
        return output.Error($"发布失败: {result.Error}");
    }

    // 辅助方法
    private static string GetStr(Dictionary<string, object?> d, string key, string defaultValue = "") =>
        d.TryGetValue(key, out var v) ? v switch
        {
            string s => s,
            JsonElement je => je.ValueKind == JsonValueKind.String ? (je.GetString() ?? defaultValue) : je.GetRawText(),
            _ => v.ToString() ?? defaultValue
        } : defaultValue;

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
}
