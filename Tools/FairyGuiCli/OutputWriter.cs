using System.Text.Json;
using System.Text.Json.Nodes;

namespace FairyGuiCli;

/// <summary>
/// 输出器 — 统一 JSON 输出。
/// 正常结果走 stdout（包成 {"result": ...} 或直接输出对象/数组），错误走 stderr（{"error": ...}）。
/// 使用 JsonNode 手工构建（NativeAOT 友好，不依赖反射式序列化）。
/// </summary>
public sealed class OutputWriter
{
    /// <summary>输出纯文本结果，JSON 模式包成 {"result":"..."}</summary>
    public int Text(string message)
    {
        var node = new JsonObject { ["result"] = message };
        Console.WriteLine(node.ToJsonString());
        return 0;
    }

    /// <summary>输出错误到 stderr，返回非零退出码</summary>
    public int Error(string message)
    {
        var node = new JsonObject { ["error"] = message };
        Console.Error.WriteLine(node.ToJsonString());
        return 1;
    }

    /// <summary>
    /// 输出结构化数据。
    /// jsonObj 支持: JsonNode（直接输出）、string（包成 result）、其他（JsonSerializer 序列化）。
    /// </summary>
    public int Data(object jsonObj)
    {
        if (jsonObj is JsonNode jn)
            Console.WriteLine(jn.ToJsonString());
        else if (jsonObj is string s)
            Console.WriteLine(new JsonObject { ["result"] = s }.ToJsonString());
        else
            Console.WriteLine(JsonSerializer.Serialize(jsonObj));
        return 0;
    }
}
