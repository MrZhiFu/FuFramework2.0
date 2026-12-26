using System.Buffers;
using FuFramework.NetWork.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Message;

/// <summary>
/// 基础消息解码处理器
/// </summary>
public abstract class BaseMessageDecoderHandler : IMessageDecoderHandler
{
	/// <summary>
	/// 解压消息处理器
	/// </summary>
	protected IMessageDecompressHandler DecompressHandler { get; private set; }

	/// <summary>
	/// 消息头长度
	/// </summary>
	public virtual int PackageHeaderLength { get; } = 6;

	/// <summary>
	/// 将连续字节交给相应协议的分段解码器处理。
	/// </summary>
	/// <param name="data">包含帧头的一条完整消息。</param>
	/// <returns>解码得到的消息，解析失败时返回空。</returns>
	public IMessage Handler(byte[] data)
	{
		ReadOnlySequence<byte> sequence = new ReadOnlySequence<byte>(data);
		return Handler(ref sequence);
	}

	/// <summary>
	/// 消息解码
	/// </summary>
	/// <param name="sequence">可以跨多个缓冲区的一条完整消息。</param>
	/// <returns>解码得到的消息，解析失败时返回空。</returns>
	public abstract IMessage Handler(ref ReadOnlySequence<byte> sequence);

	/// <summary>
	/// 设置解压消息处理器
	/// </summary>
	/// <param name="decompressHandler">解压消息处理器</param>
	public void SetDecompressionHandler(IMessageDecompressHandler decompressHandler = null)
	{
		DecompressHandler = decompressHandler;
	}
}
