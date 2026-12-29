using System.Text.Json.Serialization;

namespace FuFramework.Gateway;

/// <summary>
/// 玩家入口和内部端点分开，目录不得序列化内部配置。
/// </summary>
internal sealed record Settings(string HttpUrl, string SocketUrl, string WsUrl, Zone[] Zones);

/// <summary>
/// 内部路由使用配置文件给出的精确端点，玩家只能提交区服编号。
/// </summary>
internal sealed record Zone(int Id, string Name, string Status, string HttpUrl, string SocketUrl,
                            bool IsDefault = false, int Sort = 0, string? ClientConfig = null);

/// <summary>
/// 对外只提供网关地址，不暴露 Game 内部端点。
/// </summary>
internal sealed record PublicZone(int Id, string Name, string Status, string HttpUrl, string SocketUrl,
                                  string WsUrl, bool IsDefault, int Sort,
                                  [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ClientConfig);

/// <summary>
/// 返回当前网关的区服及其开放状态。
/// </summary>
internal sealed record DirectoryReply(List<PublicZone> Zones);

/// <summary>
/// 角色编号用十进制字符串传输，避免浏览器端截断精度。
/// </summary>
internal sealed record TicketRequest(int ZoneId, string RoleId, string AccessToken);

/// <summary>
/// 返回一次性凭证和最新入口，重连时必须重新申请。
/// </summary>
internal sealed record TicketReply(string Ticket, string SocketUrl, string WsUrl);

/// <summary>
/// 编译期生成 JSON 类型信息。
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(DirectoryReply))]
[JsonSerializable(typeof(TicketRequest))]
[JsonSerializable(typeof(TicketReply))]
internal sealed partial class GatewayJson : JsonSerializerContext
{
}
