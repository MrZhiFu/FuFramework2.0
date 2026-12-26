using System;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Abstractions;

/// <summary>
/// RPC 消息属性标记
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public class MessageRpcMappingAttribute : Attribute
{
	/// <summary>
	/// 请求消息
	/// </summary>
	public Type RequestMessage { get; }

	/// <summary>
	/// 响应消息
	/// </summary>
	public Type ResponseMessage { get; }

	/// <summary>
	/// 构建RPC 消息
	/// </summary>
	/// <param name="requestMessage">请求消息类型</param>
	/// <param name="responseMessage">返回消息类型</param>
	public MessageRpcMappingAttribute(Type requestMessage, Type responseMessage)
	{
		requestMessage.CheckNotNull("requestMessage");
		responseMessage.CheckNotNull("responseMessage");
		if (!requestMessage.IsImplWithInterface(typeof(IRequestMessage)) || !responseMessage.IsImplWithInterface(typeof(IResponseMessage)))
		{
			throw new ArgumentException($"RPC 映射需要请求和响应类型: {requestMessage}, {responseMessage}");
		}
		RequestMessage = requestMessage;
		ResponseMessage = responseMessage;
	}
}
