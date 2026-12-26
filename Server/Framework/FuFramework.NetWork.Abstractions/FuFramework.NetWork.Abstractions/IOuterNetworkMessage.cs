// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Abstractions;

/// <summary>
/// 外部消息
/// </summary>
public interface IOuterNetworkMessage : IMessage
{
	/// <summary>
	/// 消息数据
	/// </summary>
	byte[] MessageData { get; }

	/// <summary>
	/// 消息头对象
	/// </summary>
	INetworkMessageHeader Header { get; }

	/// <summary>
	/// 消息唯一ID
	/// </summary>
	string UniqueId { get; }

	/// <summary>
	/// 转换消息数据为消息对象
	/// </summary>
	/// <returns>按消息类型还原的业务对象。</returns>
	INetworkMessage DeserializeMessageObject();

	/// <summary>
	/// 设置消息数据
	/// </summary>
	/// <param name="messageData">已解压的协议消息体字节。</param>
	void SetMessageData(byte[] messageData);

	/// <summary>
	/// 保存本地附加数据，同名键会被覆盖。
	/// </summary>
	/// <param name="key">当前消息附带的数据键。</param>
	/// <param name="value">仅供本地处理使用的附加数据。</param>
	void SetData(string key, object value);

	/// <summary>
	/// 按键读取本地附加数据。
	/// </summary>
	/// <param name="key">当前消息附带的数据键。</param>
	/// <returns>该键保存的值，找不到时返回空。</returns>
	object GetData(string key);

	/// <summary>
	/// 清除本地附加数据，保留原始消息体。
	/// </summary>
	void ClearData();
}
