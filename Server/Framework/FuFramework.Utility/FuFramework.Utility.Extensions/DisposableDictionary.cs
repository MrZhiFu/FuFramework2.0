using System;
using System.Collections.Generic;
using System.Threading;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 值可被Dispose的字典类型
/// </summary>
/// <typeparam name="TKey">键的类型。</typeparam>
/// <typeparam name="TValue">值的类型，必须实现IDisposable接口。</typeparam>
public class DisposableDictionary<TKey, TValue> : NullableDictionary<TKey, TValue>, IDisposable where TValue : IDisposable
{
	/// <summary>
	/// 防止并发或重入的释放操作重复处理同一批值。
	/// </summary>
	private int m_disposed;

	/// <summary>
	/// 初始化一个新的 <see cref="T:FuFramework.Utility.Extensions.DisposableDictionary`2" /> 实例。
	/// </summary>
	public DisposableDictionary() { }

	/// <summary>
	/// 使用指定的默认值初始化一个新的 <see cref="T:FuFramework.Utility.Extensions.DisposableDictionary`2" /> 实例。
	/// </summary>
	/// <param name="fallbackValue">当键不存在时返回的默认值。</param>
	public DisposableDictionary(TValue fallbackValue)
	{
		base.FallbackValue = fallbackValue;
	}

	/// <summary>
	/// 使用指定的初始容量初始化一个新的 <see cref="T:FuFramework.Utility.Extensions.DisposableDictionary`2" /> 实例。
	/// </summary>
	/// <param name="capacity">字典的初始容量。</param>
	public DisposableDictionary(int capacity)
		: base(capacity) { }

	/// <summary>
	/// 使用指定的字典初始化一个新的 <see cref="T:FuFramework.Utility.Extensions.DisposableDictionary`2" /> 实例。
	/// </summary>
	/// <param name="dictionary">用于初始化的字典。</param>
	public DisposableDictionary(IDictionary<NullObject<TKey>, TValue> dictionary)
		: base(dictionary) { }

	/// <summary>
	/// 释放资源。
	/// </summary>
	public void Dispose()
	{
		if (Interlocked.Exchange(ref m_disposed, 1) != 0) return;
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// 仅显式释放时清理托管值，个别值释放失败也继续处理其他值。
	/// </summary>
	/// <param name="disposing">调用方是否明确请求释放托管资源。</param>
	protected virtual void Dispose(bool disposing)
	{
		if (!disposing) return;

		List<Exception> errors = null;
		foreach (var item in Values)
		{
			try
			{
				item?.Dispose();
			}
			catch (Exception error)
			{
				(errors ??= new List<Exception>()).Add(error);
			}
		}

		if (errors != null) throw new AggregateException(errors);
	}
}
