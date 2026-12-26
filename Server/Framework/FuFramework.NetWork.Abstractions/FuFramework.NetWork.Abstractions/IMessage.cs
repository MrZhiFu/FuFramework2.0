// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Abstractions;

/// <summary>
/// 网络消息
/// </summary>
public interface IMessage
{
	/// <summary>
	/// 获取格式化后的消息字符串
	/// </summary>
	/// <returns>日志中展示的消息类型、编号和正文。</returns>
	string ToFormatMessageString();
}
