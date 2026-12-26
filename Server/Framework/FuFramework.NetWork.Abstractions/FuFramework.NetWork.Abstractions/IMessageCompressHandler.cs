// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Abstractions;

/// <summary>
/// 消息压缩器接口定义，用于压缩消息数据
/// </summary>
public interface IMessageCompressHandler
{
	/// <summary>
	/// 压缩处理
	/// </summary>
	/// <param name="message">消息未压缩内容</param>
	/// <returns>压缩后的消息体字节。</returns>
	byte[] Handler(byte[] message);
}
