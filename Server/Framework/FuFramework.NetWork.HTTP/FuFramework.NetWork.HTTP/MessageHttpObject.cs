using System.Text.Json.Serialization;
using FuFramework.Foundation.Json;
using ProtoBuf;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.HTTP;

/// <summary>
/// 为 HTTP 请求和响应提供协议编号与序列号，接收方用协议编号还原消息体。
/// </summary>
[ProtoContract]
public sealed class MessageHttpObject
{
	/// <summary>
	/// 消息类型编号（协议号）。发送侧由 MessageIdRegistry.GetIdByType 反查得到，
	/// 服务器靠它在注册表（MessageProtoHelper）中查出 Body 对应的真实消息类型，之后才能反序列化 Body。
	/// </summary>
	[ProtoMember(1)]
	public int Id { get; set; }

	/// <summary>
	/// 消息序列号（RPC 配对单号）。响应时会按请求值原样返回，客户端据此对上"这封回信对应哪条请求"。
	/// </summary>
	[ProtoMember(2)]
	public int UniqueId { get; set; }

	/// <summary>
	/// 真正的 protobuf 消息体字节（protobuf 序列化业务消息的产物）。
	/// [JsonIgnore]：Body 是二进制，直接进 JSON 会变成乱码，调试用 ToString() 输出 JSON 预览时跳过它。
	/// </summary>
	[JsonIgnore]
	[ProtoMember(3)]
	public byte[] Body { get; set; }

	/// <summary>
	/// 转换为字符串
	/// </summary>
	/// <returns>只包含协议编号和消息序列号的 JSON 字符串。</returns>
	public override string ToString()
	{
		return JsonHelper.Serialize(this);
	}
}
