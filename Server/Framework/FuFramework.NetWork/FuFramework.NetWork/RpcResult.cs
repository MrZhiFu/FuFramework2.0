using System;
using FuFramework.NetWork.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork;

/// <summary>
/// RPC请求结果
/// </summary>
public sealed class RpcResult : IRpcResult, IDisposable
{
	/// <summary>
	/// 是否成功
	/// </summary>
	public bool IsSuccess => Error == string.Empty;

	/// <summary>
	/// 错误信息
	/// </summary>
	public string Error { get; private set; }

	/// <summary>
	/// 返回消息
	/// </summary>
	public IResponseMessage Message { get; private set; }

	/// <summary>
	/// 创建消息结果对象
	/// </summary>
	/// <param name="message">已与请求序列号匹配的响应。</param>
	internal RpcResult(IResponseMessage message)
	{
		Message = message;
		Error = string.Empty;
	}

	/// <summary>
	/// 创建消息结果对象
	/// </summary>
	/// <param name="error">错误信息</param>
	internal RpcResult(string error)
	{
		Error = error;
	}

	/// <summary>
	/// 解除对响应消息的引用并清空错误说明。
	/// </summary>
	public void Dispose()
	{
		if (Message != null)
		{
			GC.SuppressFinalize(Message);
		}
		Error = string.Empty;
		Message = null;
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// 析构函数
	/// </summary>
	~RpcResult()
	{
		Dispose();
	}
}
