using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using FuFramework.Foundation.Logger;
using FuFramework.NetWork.Abstractions;
using FuFramework.ProtoBuf.Net;
using FuFramework.NetWork.Messages;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork;

/// <summary>
/// 外部消息
/// </summary>
public sealed class OuterNetworkMessage : IOuterNetworkMessage, IMessage
{
	/// <summary>
	/// 随当前消息传递的本地附加数据，不写入协议帧。
	/// </summary>
	private readonly ConcurrentDictionary<string, object> m_data = new();

	/// <summary>
	/// 消息类型
	/// </summary>
	[JsonIgnore]
	public Type MessageType { get; private set; }

	/// <summary>
	/// 消息数据
	/// </summary>
	public byte[] MessageData { get; private set; }

	/// <summary>
	/// 消息头对象
	/// </summary>
	public INetworkMessageHeader Header { get; private set; }

	/// <summary>
	/// 消息唯一ID
	/// </summary>
	public string UniqueId { get; private set; }

	/// <summary>
	/// 转换消息数据为消息对象
	/// </summary>
	/// <returns>从协议字节还原的业务对象。</returns>
	public INetworkMessage DeserializeMessageObject()
	{
		INetworkMessage obj = (INetworkMessage)ProtoBufSerializerHelper.Deserialize(MessageData, MessageType);
		obj.SetUniqueId(Header.UniqueId);
		return obj;
	}

	/// <summary>
	/// 设置消息数据
	/// </summary>
	/// <param name="messageData">已解压的协议消息体字节。</param>
	public void SetMessageData(byte[] messageData)
	{
		MessageData = messageData;
	}

	/// <summary>
	/// 获取格式化后的消息字符串
	/// </summary>
	/// <returns>包含协议头与业务正文的日志文本，格式化失败时返回空字符串。</returns>
	public string ToFormatMessageString()
	{
		try
		{
			var message = DeserializeMessageObject();
			return MessageObject.FormatLog(message.GetType().Name, Header.MessageId, Header.OperationType, Header.UniqueId,
				message.ToJsonString());
		}
		catch (Exception exception)
		{
			LogHelper.Error(exception);
		}
		return string.Empty;
	}

	/// <summary>
	/// 设置自定义数据
	/// </summary>
	/// <param name="key">当前消息附带的数据键。</param>
	/// <param name="value">仅供本地处理使用的附加数据。</param>
	public void SetData(string key, object value)
	{
		m_data[key] = value;
	}

	/// <summary>
	/// 获取自定义数据
	/// </summary>
	/// <param name="key">当前消息附带的数据键。</param>
	/// <returns>该键保存的值，找不到时返回空。</returns>
	public object GetData(string key)
	{
		m_data.TryGetValue(key, out var value);
		return value;
	}

	/// <summary>
	/// 清除自定义数据
	/// </summary>
	public void ClearData()
	{
		m_data.Clear();
	}

	/// <summary>
	/// 设置消息头
	/// </summary>
	/// <param name="header">用于分发和匹配请求的协议头。</param>
	public void SetMessageHeader(INetworkMessageHeader header)
	{
		Header = header;
	}

	/// <summary>
	/// 设置唯一消息ID
	/// </summary>
	/// <param name="uniqueId">用于外部消息跟踪的序列号文本。</param>
	public void SetUniqueId(string uniqueId)
	{
		UniqueId = uniqueId;
	}

	/// <summary>
	/// 设置消息类型
	/// </summary>
	/// <param name="messageType">反序列化消息体所需的业务类型。</param>
	public void SetMessageType(Type messageType)
	{
		MessageType = messageType;
	}

	/// <summary>
	/// 创建外部消息
	/// </summary>
	/// <param name="message">提供消息体及序列号的业务对象。</param>
	/// <param name="messageObjectHeader">由本方法补齐操作类型、协议编号和序列号的协议头。</param>
	/// <returns>带协议头和已序列化消息体的网络消息。</returns>
	public static IOuterNetworkMessage Create(INetworkMessage message, INetworkMessageHeader messageObjectHeader)
	{
		OuterNetworkMessage outerNetworkMessage = new OuterNetworkMessage();
		outerNetworkMessage.SetMessageType(message.GetType());
		outerNetworkMessage.SetUniqueId(message.UniqueId.ToString());
		byte[] messageData = ProtoBufSerializerHelper.Serialize(message);
		outerNetworkMessage.SetMessageData(messageData);
		messageObjectHeader.OperationType = MessageProtoHelper.GetMessageOperationType(message.GetType());
		messageObjectHeader.MessageId = MessageProtoHelper.GetMessageIdByType(message.GetType());
		messageObjectHeader.UniqueId = message.UniqueId;
		outerNetworkMessage.SetMessageHeader(messageObjectHeader);
		return outerNetworkMessage;
	}

	/// <summary>
	/// 获取自定义数据
	/// </summary>
	/// <returns>当前附加数据的副本，修改副本不会增删原有键。</returns>
	public Dictionary<string, object> GetData()
	{
		return new Dictionary<string, object>(m_data);
	}

	/// <summary>
	/// 删除自定义数据
	/// </summary>
	/// <param name="key">当前消息附带的数据键。</param>
	/// <returns>找到并移除指定键时返回真。</returns>
	public bool RemoveData(string key)
	{
		return m_data.TryRemove(key, out _);
	}

	/// <summary>
	/// 创建外部消息
	/// </summary>
	/// <param name="messageObjectHeader">消息头</param>
	/// <param name="messageData">消息体</param>
	/// <param name="messageType">消息体的类型</param>
	/// <returns>包装给定消息头、字节数组和业务类型的网络消息。</returns>
	public static OuterNetworkMessage Create(INetworkMessageHeader messageObjectHeader, byte[] messageData, Type messageType)
	{
		OuterNetworkMessage outerNetworkMessage = new OuterNetworkMessage();
		outerNetworkMessage.SetMessageHeader(messageObjectHeader);
		outerNetworkMessage.SetMessageData(messageData);
		outerNetworkMessage.SetMessageType(messageType);
		return outerNetworkMessage;
	}
}
