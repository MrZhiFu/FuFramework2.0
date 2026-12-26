using FuFramework.Foundation.Logger;
using FuFramework.NetWork.Abstractions;
using FuFramework.NetWork.Messages;
using FuFramework.ProtoBuf.Net;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Message;

/// <summary>
/// 基础消息编码处理器
/// </summary>
public sealed class ClientMessageEncoderHandler : BaseMessageEncoderHandler
{
	/// <summary>
	/// 写入消息体之前的固定头长度。
	/// </summary>
	public override ushort PackageHeaderLength => HEADER_LENGTH;

	/// <summary>
	/// 客户端固定头包含总长、操作、压缩标记、请求编号和协议编号。
	/// </summary>
	internal const ushort HEADER_LENGTH = 14;

	/// <summary>
	/// 按客户端帧布局写入头部和可选压缩的消息体。
	/// </summary>
	/// <param name="message">待发送的游戏消息。</param>
	/// <returns>完整消息帧，未收到业务消息对象时返回空。</returns>
	public override byte[] Handler(IMessage message)
	{
		if (message is MessageObject messageObject)
		{
			MessageProtoHelper.SetMessageId(messageObject);
			messageObject.SetOperationType(MessageProtoHelper.GetMessageOperationType(messageObject));
			byte[] bytes = ProtoBufSerializerHelper.Serialize(messageObject);
			bool flag = MessageProtoHelper.IsHeartbeat(messageObject.GetType());
			byte zipFlag = 0;
			BytesCompressHandler(ref bytes, ref zipFlag);
			byte[] array = AllocateFrame(checked(PackageHeaderLength + bytes.Length));
			int offset = 0;
			array.WriteUInt((uint)array.Length, ref offset);
			array.WriteByte((byte)(flag ? 1 : 4), ref offset);
			array.WriteByte(zipFlag, ref offset);
			array.WriteInt(messageObject.UniqueId, ref offset);
			array.WriteInt(messageObject.MessageId, ref offset);
			array.WriteBytesWithoutLength(bytes, ref offset);
			return array;
		}
		LogHelper.Error("消息对象为空，编码异常");
		return null;
	}
}
