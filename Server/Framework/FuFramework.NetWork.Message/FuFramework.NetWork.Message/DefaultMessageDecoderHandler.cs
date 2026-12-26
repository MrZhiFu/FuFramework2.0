using System;
using System.Buffers;
using System.IO;
using FuFramework.Foundation.Logger;
using FuFramework.NetWork.Abstractions;
using FuFramework.NetWork.Messages;
using FuFramework.ProtoBuf.Net;
using FuFramework.SuperSocket.ProtoBase;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Message;

/// <summary>
/// 基础消息解码处理器
/// </summary>
public class DefaultMessageDecoderHandler : BaseMessageDecoderHandler
{
	/// <summary>
	/// 消息解码
	/// </summary>
	/// <param name="sequence">含四字节帧长和两字节协议头长度的完整帧。</param>
	/// <returns>按消息编号区分内外部消息，解码异常时返回空。</returns>
	public override IMessage Handler(ref ReadOnlySequence<byte> sequence)
	{
		SequenceReader<byte> reader = new SequenceReader<byte>(sequence);
		try
		{
			if (!reader.TryReadBigEndian(out int length) || length != sequence.Length ||
			    length > MessageObjectPipelineFilter.MAX_FRAME_LENGTH ||
			    !reader.TryReadBigEndian(out ushort headerLength) ||
			    !reader.TryReadBytes(headerLength, out var header))
			{
				throw new InvalidDataException("内部消息帧长度与实际内容不符");
			}
			if (reader.Remaining > MessageObjectPipelineFilter.MAX_BODY_LENGTH)
				throw new InvalidDataException("内部消息体长度超过上限");

			var networkMessageHeader = (INetworkMessageHeader)ProtoBufSerializerHelper.Deserialize(header, typeof(MessageObjectHeader));
			reader.TryReadBytes((int)reader.Remaining, out var body);
			if (networkMessageHeader.ZipFlag > 0)
			{
				base.DecompressHandler.CheckNotNull("DecompressHandler");
				body = base.DecompressHandler.Handler(body);
			}
			Type messageTypeById = MessageProtoHelper.GetMessageTypeById(networkMessageHeader.MessageId);
			if (networkMessageHeader.MessageId >= 0)
			{
				return OuterNetworkMessage.Create(networkMessageHeader, body, messageTypeById);
			}
			return InnerNetworkMessage.Create(networkMessageHeader, body, messageTypeById);
		}
		catch (Exception exception)
		{
			LogHelper.Fatal(exception);
			return null;
		}
	}
}
