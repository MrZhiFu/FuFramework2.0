using FuFramework.Foundation.Logger;
using FuFramework.NetWork.Abstractions;
using FuFramework.NetWork.Messages;
using FuFramework.ProtoBuf.Net;
using Microsoft.Extensions.ObjectPool;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Message;

/// <summary>
/// 基础消息编码处理器
/// </summary>
public sealed class DefaultMessageEncoderHandler : BaseMessageEncoderHandler
{
	/// <summary>
	/// 编码结束后回收协议头，供后续发送复用。
	/// </summary>
	private readonly ObjectPool<MessageObjectHeader> m_headerPool;

	/// <summary>
	/// 默认消息编码处理器
	/// </summary>
	public DefaultMessageEncoderHandler()
	{
		m_headerPool = new DefaultObjectPoolProvider().Create<MessageObjectHeader>();
	}

	/// <summary>
	/// 压缩消息体后写入实际的压缩标记，再按内部帧格式拼接。
	/// </summary>
	/// <param name="message">待发送的业务消息对象。</param>
	/// <returns>包含变长协议头的完整帧，类型不匹配时返回空。</returns>
	public override byte[] Handler(IMessage message)
	{
		if (message is not MessageObject payload)
		{
			LogHelper.Error("消息类型不符合编码要求");
			return null;
		}

		MessageProtoHelper.SetMessageId(payload);
		payload.SetOperationType(MessageProtoHelper.GetMessageOperationType(payload));
		var bytes = ProtoBufSerializerHelper.Serialize(payload);
		byte zipFlag = 0;
		BytesCompressHandler(ref bytes, ref zipFlag);

		var header = m_headerPool.Get();
		try
		{
			header.OperationType = payload.OperationType;
			header.UniqueId      = payload.UniqueId;
			header.MessageId     = payload.MessageId;
			header.ZipFlag       = zipFlag;
			var headerData = ProtoBufSerializerHelper.Serialize(header);
			return InnerBufferHandler(bytes, ref headerData);
		}
		finally
		{
			m_headerPool.Return(header);
		}
	}
}
