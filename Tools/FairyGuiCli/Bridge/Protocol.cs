using System.Text.Json.Serialization;

namespace FairyGuiCli.Bridge;

/// <summary>
/// 发送给 Lua 插件的命令（JSON 文件，写入 bridge/commands/&lt;id&gt;.json）
/// </summary>
public sealed class Command
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("action")] public string Action { get; set; } = "";
    [JsonPropertyName("params")] public Dictionary<string, object?> Params { get; set; } = new();
    [JsonPropertyName("timeout")] public int Timeout { get; set; } = 5000;
}

/// <summary>
/// Lua 插件返回的结果（JSON 文件，写入 bridge/results/&lt;id&gt;.json）
/// </summary>
public sealed class CommandResult
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("status")] public string Status { get; set; } = "";
    [JsonPropertyName("error")] public string? Error { get; set; }
    [JsonPropertyName("data")] public Dictionary<string, object?>? Data { get; set; }

    public bool IsSuccess => Status == "success";
}

/// <summary>
/// NativeAOT 友好的 JSON 序列化上下文（源生成器，不依赖反射）。
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Command))]
[JsonSerializable(typeof(CommandResult))]
[JsonSerializable(typeof(Dictionary<string, object?>))]
// Dictionary<string, object?> 的值与数组元素在 NativeAOT 下需要显式 TypeInfo，
// 缺注册时反序列化抛 "JsonTypeInfo metadata for type 'System.String' was not provided"
// （触发命令：publish all，其 data.packages 为字符串数组）
[JsonSerializable(typeof(object))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(string[]))]
public partial class BridgeJsonContext : JsonSerializerContext { }
