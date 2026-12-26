using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Config;

/// <summary>
/// 读取或写入二进制配置时遇到的格式错误。
/// </summary>
public class SerializationException : Exception
{
	/// <summary>
	/// 以默认提示报告配置格式错误。
	/// </summary>
	public SerializationException() { }

	/// <summary>
	/// 说明当前配置无法读写的原因。
	/// </summary>
	/// <param name="msg">配置格式错误的说明。</param>
	public SerializationException(string msg)
		: base(msg) { }

	/// <summary>
	/// 报告配置读写失败并保留原始异常。
	/// </summary>
	/// <param name="message">配置读写失败的说明。</param>
	/// <param name="innerException">引发本次失败的原始异常。</param>
	public SerializationException(string message, Exception innerException)
		: base(message, innerException) { }
}
