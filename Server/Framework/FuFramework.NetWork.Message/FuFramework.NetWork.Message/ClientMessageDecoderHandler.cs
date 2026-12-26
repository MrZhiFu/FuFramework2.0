using System;
using System.Buffers;
using FuFramework.Foundation.Logger;
using FuFramework.NetWork.Abstractions;
using FuFramework.NetWork.Messages;
using FuFramework.SuperSocket.ProtoBase;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Message;

/// <summary>
/// 对外部客户端的消息解码处理器
/// </summary>
public sealed class ClientMessageDecoderHandler : DefaultMessageDecoderHandler
{
	/// <summary>
	/// 消息头长度
	/// </summary>
	public override int PackageHeaderLength => ClientMessageEncoderHandler.HEADER_LENGTH;

	/// <summary>
	/// 检查完整客户端帧的长度，解压后按协议编号查找消息类型。
	/// </summary>
	/// <param name="sequence">单条完整消息，包含帧头。</param>
	/// <returns>可供业务解码的消息，帧不合法时记录错误并返回空。</returns>
	public override IMessage Handler(ref ReadOnlySequence<byte> sequence)
	{
		SequenceReader<byte> reader = new SequenceReader<byte>(sequence);
		try
		{
			if (!reader.TryReadBigEndian(out uint value) || value != sequence.Length ||
			    value < PackageHeaderLength || value > MessageObjectPipelineFilter.MAX_FRAME_LENGTH)
			{
				throw new System.IO.InvalidDataException("客户端消息长度与帧不匹配");
			}
			MessageObjectHeader messageObjectHeader = new MessageObjectHeader();
			// OperationType 按 1 字节读，与客户端头布局一致（14 字节：Length4 + Op1 + ZipFlag1 + UniqueId4 + MessageId4）
			reader.TryReadBigEndian(out byte value2);
			reader.TryReadBigEndian(out byte value3);
			reader.TryReadBigEndian(out int value4);
			reader.TryReadBigEndian(out int value5);
			messageObjectHeader.OperationType = (EMessageOperationType)value2;
			messageObjectHeader.ZipFlag = value3;
			messageObjectHeader.UniqueId = value4;
			messageObjectHeader.MessageId = value5;
			reader.TryReadBytes((int)(value - PackageHeaderLength), out var value6);
			if (messageObjectHeader.ZipFlag > 0)
			{
				base.DecompressHandler.CheckNotNull("DecompressHandler");
				value6 = base.DecompressHandler.Handler(value6);
			}
			Type messageTypeById = MessageProtoHelper.GetMessageTypeById(messageObjectHeader.MessageId);
			if (messageObjectHeader.MessageId >= 0)
			{
				return OuterNetworkMessage.Create(messageObjectHeader, value6, messageTypeById);
			}
			throw new Exception("不支持的消息类型,消息ID:" + messageObjectHeader.MessageId);
		}
		catch (Exception exception)
		{
			LogHelper.Fatal(exception);
			return null;
		}
	}
}
