// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Abstractions;

/// <summary>
/// 消息编码器接口定义
/// </summary>
public interface IMessageEncoderHandler
{
	/// <summary>
	/// 超过多少字节长度才启用压缩
	/// </summary>
	uint LimitCompressLength { get; }

	/// <summary>
	/// 消息包头长度
	/// </summary>
	ushort PackageHeaderLength { get; }

	/// <summary>
	/// 按连接约定编码消息，超过阈值且配置压缩器时才压缩。
	/// </summary>
	/// <param name="message">消息对象</param>
	/// <returns>带帧头的完整消息，类型不匹配时为空。</returns>
	byte[] Handler(IMessage message);

	/// <summary>
	/// 内部消息
	/// </summary>
	/// <param name="message">包含协议头和已序列化消息体的内部消息。</param>
	/// <returns>包含帧长、变长协议头和消息体的内部帧。</returns>
	byte[] Handler(IInnerNetworkMessage message);

	/// <summary>
	/// 设置压缩消息处理器
	/// </summary>
	/// <param name="compressHandler">压缩消息处理器</param>
	void SetCompressionHandler(IMessageCompressHandler compressHandler = null);
}
