using System;
using System.Collections.Concurrent;
using System.Reflection;
using FuFramework.NetWork.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Hotfix;

/// <summary>
/// 在加载热更程序集时登记请求与响应类型，防止同一请求被重复定义。
/// </summary>
internal sealed partial class HotfixModule
{
	/// <summary>
	/// RPC请求类型到响应类型的映射。
	/// </summary>
	private readonly ConcurrentDictionary<Type, Type> m_rpcHandlerMap = new();

	/// <summary>
	/// 添加RPC处理器。
	/// </summary>
	/// <param name="type">处理器类型。</param>
	/// <returns>有映射时返回真，未标记时返回假，重复请求抛出异常。</returns>
	private bool AddRpcHandler(Type type)
	{
		MessageRpcMappingAttribute messageRpcMappingAttribute = (MessageRpcMappingAttribute)type.GetCustomAttribute(typeof(MessageRpcMappingAttribute), inherit: true);
		if (messageRpcMappingAttribute == null)
		{
			return false;
		}
		var request = messageRpcMappingAttribute.RequestMessage;
		if (!m_rpcHandlerMap.TryAdd(request, messageRpcMappingAttribute.ResponseMessage))
		{
			throw new InvalidOperationException($"重复注册 RPC 请求 {request}，已有响应 {m_rpcHandlerMap[request]}，新响应 {messageRpcMappingAttribute.ResponseMessage}");
		}
		return true;
	}
}
