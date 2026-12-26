using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 调用方重复登记同一个参数时报告的异常。
/// </summary>
public sealed class AlreadyArgumentException : Exception
{
	/// <summary>
	/// 使用调用方提供的重复参数说明。
	/// </summary>
	/// <param name="message">异常消息</param>
	public AlreadyArgumentException(string message)
		: base(message) { }
}
