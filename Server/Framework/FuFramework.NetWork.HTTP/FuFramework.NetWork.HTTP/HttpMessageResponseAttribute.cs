using System;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.HTTP;

/// <summary>
/// HTTP响应消息特性，用于标记HTTP响应消息类型
/// 对已有的字符串数据格式也可直接描述解包后的结构。
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class HttpMessageResponseAttribute : Attribute
{
	/// <summary>
	/// 获取响应消息的类型
	/// 该属性存储HTTP响应消息的具体类型，用于运行时的消息处理和序列化
	/// </summary>
	public Type MessageType { get; }

	/// <summary>
	/// 告知调用者如何解析响应中的数据字符串。
	/// </summary>
	public string DataDescription { get; }

	/// <summary>
	/// 描述没有独立响应类的接口，例如直接序列化的会话数组。
	/// </summary>
	/// <param name="dataDescription">解开字符串后的实际内容。</param>
	public HttpMessageResponseAttribute(string dataDescription)
	{
		DataDescription = dataDescription;
	}

	/// <summary>
	/// 初始化 <see cref="T:FuFramework.NetWork.HTTP.HttpMessageResponseAttribute" /> 的新实例
	/// 构造函数会验证传入的类型是否为有效的HTTP响应消息类型
	/// </summary>
	/// <param name="classType">响应消息的类型，必须继承自HttpMessageResponseBase</param>
	/// <exception cref="T:System.ArgumentNullException">当 classType 为 null 时抛出此异常</exception>
	/// <exception cref="T:System.InvalidCastException">当 classType 未继承自HttpMessageResponseBase时抛出此异常</exception>
	public HttpMessageResponseAttribute(Type classType)
	{
		classType.CheckNotNull("classType");
		if (!classType.IsSubclassOf(typeof(HttpMessageResponseBase)))
		{
			throw new InvalidCastException("消息类型 " + classType.Name + " 必须继承自 HttpMessageResponseBase");
		}
		MessageType = classType;
		DataDescription = $"将字符串按 JSON 解析为 {classType.Name} 对象。";
	}
}
