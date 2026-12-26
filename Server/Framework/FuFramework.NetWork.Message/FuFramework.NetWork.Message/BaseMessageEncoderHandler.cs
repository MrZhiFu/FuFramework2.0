using System.IO;
using FuFramework.NetWork.Abstractions;
using FuFramework.ProtoBuf.Net;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Message;

/// <summary>
/// 基础消息编码处理器
/// </summary>
public abstract class BaseMessageEncoderHandler : IMessageEncoderHandler
{
	/// <summary>
	/// 压缩消息处理器
	/// </summary>
	protected IMessageCompressHandler CompressHandler { get; private set; }

	/// <summary>
	/// 超过多少字节长度才启用压缩,默认512
	/// </summary>
	public virtual uint LimitCompressLength { get; } = 512u;

	/// <summary>
	/// 长度字段与固定头字段占用的总字节数。
	/// </summary>
	public virtual ushort PackageHeaderLength { get; } = INNER_HEADER_LENGTH;

	/// <summary>
	/// 内部帧保留四字节总长和两字节协议头长度。
	/// </summary>
	private const ushort INNER_HEADER_LENGTH = 6;

	/// <summary>
	/// 将业务消息按当前连接约定编码。
	/// </summary>
	/// <param name="message">待发送的业务消息。</param>
	/// <returns>含帧头的完整字节数组，消息类型不匹配时为空。</returns>
	public abstract byte[] Handler(IMessage message);

	/// <summary>
	/// 更新内部消息的压缩标记并写入变长协议头。
	/// </summary>
	/// <param name="message">已序列化消息体的内部消息。</param>
	/// <returns>写好长度和协议头的内部帧。</returns>
	public byte[] Handler(IInnerNetworkMessage message)
	{
		byte zipFlag = message.Header.ZipFlag;
		byte[] bytes = message.MessageData;
		BytesCompressHandler(ref bytes, ref zipFlag);
		message.Header.ZipFlag = zipFlag;
		message.SetMessageData(bytes);
		byte[] messageHeaderData = ProtoBufSerializerHelper.Serialize(message.Header);
		return InnerBufferHandler(message.MessageData, ref messageHeaderData);
	}

	/// <summary>
	/// 设置压缩消息处理器
	/// </summary>
	/// <param name="compressHandler">压缩消息处理器</param>
	public void SetCompressionHandler(IMessageCompressHandler compressHandler = null)
	{
		CompressHandler = compressHandler;
	}

	/// <summary>
	/// 内部帧总长用四字节，协议头长度仍用两字节。
	/// </summary>
	/// <param name="messageBodyData">编码后的消息体。</param>
	/// <param name="messageHeaderData">已序列化的内部协议头。</param>
	/// <returns>可直接发送的内部帧，协议头过长时抛出溢出异常。</returns>
	protected byte[] InnerBufferHandler(byte[] messageBodyData, ref byte[] messageHeaderData)
	{
		byte[] array = AllocateFrame(checked(INNER_HEADER_LENGTH + messageBodyData.Length + messageHeaderData.Length));
		int offset = 0;
		array.WriteUInt((uint)array.Length, ref offset);
		array.WriteUShort(checked((ushort)messageHeaderData.Length), ref offset);
		array.WriteBytesWithoutLength(messageHeaderData, ref offset);
		array.WriteBytesWithoutLength(messageBodyData, ref offset);
		return array;
	}

	/// <summary>
	/// 确认整帧可被接收端读取后一次性分配缓冲区。
	/// </summary>
	/// <param name="length">包括包头在内的帧长度。</param>
	/// <returns>大小精确匹配的缓冲区，超过接收上限时抛出异常。</returns>
	protected static byte[] AllocateFrame(int length)
	{
		if (length > MessageObjectPipelineFilter.MAX_FRAME_LENGTH)
		{
			throw new InvalidDataException($"消息帧长度超过上限: {length}");
		}
		return new byte[length];
	}

	/// <summary>
	/// 先检查原始正文长度，再按阈值压缩，确保编码与解码使用相同的限制。
	/// </summary>
	/// <param name="bytes">调用前为原始数据，压缩时更新为压缩后的数据。</param>
	/// <param name="zipFlag">实际进行了压缩时设为 1。</param>
	protected void BytesCompressHandler(ref byte[] bytes, ref byte zipFlag)
	{
		if (bytes.Length > MessageObjectPipelineFilter.MAX_BODY_LENGTH)
			throw new InvalidDataException($"原始消息体长度超过上限: {bytes.Length}");

		zipFlag = 0;
		if (CompressHandler == null || bytes.Length <= LimitCompressLength) return;

		var compressed = CompressHandler.Handler(bytes);
		// 接近上限的正文可能因压缩封装变长，此时直接发送合法的原始正文。
		if (compressed.Length > MessageObjectPipelineFilter.MAX_BODY_LENGTH) return;

		zipFlag = 1;
		bytes = compressed;
	}
}
