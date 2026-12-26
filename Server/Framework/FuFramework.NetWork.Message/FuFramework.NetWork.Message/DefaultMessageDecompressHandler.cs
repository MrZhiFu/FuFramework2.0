using FuFramework.NetWork.Abstractions;
using FuFramework.Utility;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Message;

/// <summary>
/// 默认消息解压器
/// </summary>
public sealed class DefaultMessageDecompressHandler : IMessageDecompressHandler
{
	/// <summary>
	/// 逐块还原消息体，超出业务正文上限时立即停止。
	/// </summary>
	/// <param name="message">消息压缩内容</param>
	/// <returns>解压后的原始消息体。</returns>
	public byte[] Handler(byte[] message)
	{
		return CompressionHelper.Decompress(message, MessageObjectPipelineFilter.MAX_BODY_LENGTH);
	}
}
