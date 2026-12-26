using System.Buffers;
using System.IO;
using FuFramework.NetWork.Abstractions;
using FuFramework.SuperSocket.ProtoBase;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Message;

/// <summary>
/// 消息对象流水线过滤处理器
/// </summary>
public sealed class MessageObjectPipelineFilter : PipelineFilterBase<IMessage>
{
	/// <summary>
	/// 接收缓冲包含整帧时只消费这一帧，保留后续消息。
	/// </summary>
	/// <param name="reader">从上次未消费的位置继续读取的缓冲区。</param>
	/// <returns>消息不完整时返回空且不移动读指针，长度超出协议范围时抛出异常。</returns>
	public override IMessage Filter(ref SequenceReader<byte> reader)
	{
		if (!reader.TryPeekBigEndian(out uint length))
		{
			return null;
		}
		var decoder = MessageHelper.DecoderHandler;
		if (length < decoder.PackageHeaderLength || length > MAX_FRAME_LENGTH)
		{
			throw new InvalidDataException($"消息帧长度无效: {length}");
		}
		if (reader.Remaining < length)
		{
			return null;
		}
		var frame = reader.UnreadSequence.Slice(0, length);
		reader.Advance(length);
		return decoder.Handler(ref frame);
	}

	/// <summary>
	/// 发送前和解压后的原始消息体都不能超过 1 MiB。
	/// </summary>
	public const int MAX_BODY_LENGTH = 1024 * 1024;

	/// <summary>
	/// 完整客户端帧的上限额外包含固定长度的业务帧头。
	/// </summary>
	public const int MAX_FRAME_LENGTH = MAX_BODY_LENGTH + ClientMessageEncoderHandler.HEADER_LENGTH;

	/// <summary>
	/// WebSocket 的扩展长度和掩码最多再占 14 字节。
	/// </summary>
	public const int MAX_WEB_SOCKET_FRAME_LENGTH = MAX_FRAME_LENGTH + 14;
}
