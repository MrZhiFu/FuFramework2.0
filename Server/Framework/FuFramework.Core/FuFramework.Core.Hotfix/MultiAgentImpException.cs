using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Hotfix;

/// <summary>
/// 热更模块为同一组件找到多个代理实现时抛出的异常。
/// </summary>
internal sealed class MultiAgentImpException : Exception
{
	/// <summary>
	/// 记录发生冲突的代理实现。
	/// </summary>
	/// <param name="message">包含代理类型的冲突说明。</param>
	public MultiAgentImpException(string message)
		: base(message) { }
}
