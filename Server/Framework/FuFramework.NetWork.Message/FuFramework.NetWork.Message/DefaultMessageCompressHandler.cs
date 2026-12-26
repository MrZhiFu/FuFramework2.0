using FuFramework.NetWork.Abstractions;
using FuFramework.Utility;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Message;

/// <summary>
/// 默认消息压缩器
/// </summary>
public sealed class DefaultMessageCompressHandler : IMessageCompressHandler
{
	/// <summary>
	/// 压缩处理
	/// </summary>
	/// <param name="message">消息未压缩内容</param>
	/// <returns>使用 Zlib 压缩的消息体。</returns>
	public byte[] Handler(byte[] message)
	{
		return CompressionHelper.Compress(message);
	}
}
