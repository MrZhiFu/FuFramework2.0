// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Abstractions.Exception;

/// <summary>
/// 断言异常
/// </summary>
public abstract class AssertionArgumentException : System.Exception
{
	/// <summary>
	/// 错误码
	/// </summary>
	public int ErrorCode { get; private set; }

	/// <summary>
	/// 保存断言失败时的错误码和说明。
	/// </summary>
	/// <param name="errorCode">错误码</param>
	/// <param name="message">错误信息</param>
	protected AssertionArgumentException(int errorCode, string message)
		: base(message)
	{
		ErrorCode = errorCode;
	}
}
