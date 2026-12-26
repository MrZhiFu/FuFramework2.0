using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using FuFramework.Foundation.Logger;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Abstractions;

/// <summary>
/// 协议消息处理器
/// </summary>
public static class MessageProtoHelper
{
	/// <summary>
	/// 仅收录请求协议，用于检查请求编号。
	/// </summary>
	private static readonly BidirectionalDictionary<int, Type> sr_requests = new BidirectionalDictionary<int, Type>();

	/// <summary>
	/// 全部消息类型与协议编号的双向索引，包含响应和推送。
	/// </summary>
	private static readonly BidirectionalDictionary<int, Type> sr_allMessages = new BidirectionalDictionary<int, Type>();

	/// <summary>
	/// 响应和推送共用的编号索引。
	/// </summary>
	private static readonly BidirectionalDictionary<int, Type> sr_responses = new BidirectionalDictionary<int, Type>();

	/// <summary>
	/// 保存每种协议注册时声明的操作类型。
	/// </summary>
	private static readonly ConcurrentDictionary<Type, EMessageOperationType> sr_operationTypes = new ConcurrentDictionary<Type, EMessageOperationType>();

	/// <summary>
	/// 在编解码时按心跳处理的消息类型。
	/// </summary>
	private static readonly List<Type> sr_heartbeats = new List<Type>();

	/// <summary>
	/// 根据待发送对象查协议编号。
	/// </summary>
	/// <param name="message">已构造的消息。</param>
	/// <returns>协议编号，未注册时返回 -1。</returns>
	public static int GetMessageIdByType(INetworkMessage message)
	{
		message.CheckNotNull("message");
		return GetMessageIdByType(message.GetType());
	}

	/// <summary>
	/// 根据消息类型反查协议编号。
	/// </summary>
	/// <param name="type">协议类。</param>
	/// <returns>协议编号，未注册时返回 -1。</returns>
	public static int GetMessageIdByType(Type type)
	{
		if (sr_allMessages.TryGetKey(type, out var key))
		{
			return key;
		}
		return -1;
	}

	/// <summary>
	/// 按接收到的协议编号查找解码类型。
	/// </summary>
	/// <param name="messageId">帧头中的协议编号。</param>
	/// <returns>注册的协议类型，未注册时为空。</returns>
	public static Type GetMessageTypeById(int messageId)
	{
		sr_allMessages.TryGetValue(messageId, out var value);
		return value;
	}

	/// <summary>
	/// 确定待发送消息在包头使用的操作类型。
	/// </summary>
	/// <param name="message">待发送消息。</param>
	/// <returns>消息对应的操作类型，未登记时返回空操作。</returns>
	public static EMessageOperationType GetMessageOperationType(INetworkMessage message)
	{
		message.CheckNotNull("message");
		return GetMessageOperationType(message.GetType());
	}

	/// <summary>
	/// 优先按心跳协议识别，再查普通消息的操作类型。
	/// </summary>
	/// <param name="type">协议类。</param>
	/// <returns>对应操作类型，未登记时返回空操作。</returns>
	public static EMessageOperationType GetMessageOperationType(Type type)
	{
		if (IsHeartbeat(type))
		{
			return EMessageOperationType.HeartBeat;
		}
		if (sr_operationTypes.TryGetValue(type, out var value))
		{
			return value;
		}
		return EMessageOperationType.None;
	}

	/// <summary>
	/// 设置消息ID和操作类型
	/// </summary>
	/// <param name="message">消息对象</param>
	public static void SetMessageId(INetworkMessage message)
	{
		message.CheckNotNull("message");
		Type type = message.GetType();
		message.SetMessageId(GetMessageIdByType(type));
	}

	/// <summary>
	/// 判断本次发送是否使用心跳标记。
	/// </summary>
	/// <param name="message">待编码的消息。</param>
	/// <returns>属于心跳协议时返回真。</returns>
	public static bool IsHeartbeat(INetworkMessage message)
	{
		message.CheckNotNull("message");
		return IsHeartbeat(message.GetType());
	}

	/// <summary>
	/// 检查协议是否列入心跳类型表。
	/// </summary>
	/// <param name="type">消息类型。</param>
	/// <returns>已列入心跳表时返回真。</returns>
	public static bool IsHeartbeat(Type type)
	{
		return sr_heartbeats.Contains(type);
	}

	/// <summary>
	/// 初始化所有协议对象
	/// </summary>
	/// <param name="assemblies">协议所在程序集集合.将在集合中查找所有的类型进行识别</param>
	/// <exception cref="T:System.Exception">如果ID重复将会触发异常</exception>
	public static void Init(params Assembly[] assemblies)
	{
		assemblies.CheckNotNull("assemblies");
		sr_allMessages.Clear();
		sr_requests.Clear();
		sr_responses.Clear();
		sr_heartbeats.Clear();
		sr_operationTypes.Clear();
		for (int i = 0; i < assemblies.Length; i++)
		{
			Type[] types = assemblies[i].GetTypes();
			foreach (Type type in types)
			{
				if (!(type.GetCustomAttribute(typeof(MessageIdAttribute)) is MessageIdAttribute MessageIdAttribute))
				{
					continue;
				}
				if (!sr_allMessages.TryAdd(MessageIdAttribute.MessageId, type))
				{
					sr_allMessages.TryGetValue(MessageIdAttribute.MessageId, out var value);
					throw new AlreadyArgumentException($"消息Id重复==>当前ID:{MessageIdAttribute.MessageId},已有ID类型:{value?.FullName},冲突类型:{type.FullName}");
				}
				sr_operationTypes.TryAdd(type, MessageIdAttribute.OperationType);
				if (type.IsImplWithInterface(typeof(IHeartBeatMessage)))
				{
					if (sr_heartbeats.Contains(type))
					{
						LogHelper.Error("心跳消息重复==>类型:" + type.FullName);
					}
					else
					{
						sr_heartbeats.Add(type);
					}
				}
				if (type.IsImplWithInterface(typeof(IRequestMessage)))
				{
					if (!sr_requests.TryAdd(MessageIdAttribute.MessageId, type))
					{
						sr_requests.TryGetValue(MessageIdAttribute.MessageId, out var value2);
						throw new AlreadyArgumentException($"请求Id重复==>当前ID:{MessageIdAttribute.MessageId},已有ID类型:{value2.FullName}");
					}
				}
				else if ((type.IsImplWithInterface(typeof(IResponseMessage)) || type.IsImplWithInterface(typeof(INotifyMessage))) && !sr_responses.TryAdd(MessageIdAttribute.MessageId, type))
				{
					sr_responses.TryGetValue(MessageIdAttribute.MessageId, out var value3);
					throw new AlreadyArgumentException($"返回Id重复==>当前ID:{MessageIdAttribute.MessageId},已有ID类型:{value3.FullName}");
				}
			}
		}
	}
}
