using System;
using System.Text;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 提供 StringBuilder 的缓存可重用实例
/// </summary>
public static class StringBuilderCache
{
	/// <summary>
	/// 只保留容量不超过此上限的构建器，避免长期占用大数组。
	/// </summary>
	private const int MAX_BUILDER_SIZE = 360;

	/// <summary>
	/// 当前线程最近归还的构建器，借出期间必须置空。
	/// </summary>
	[ThreadStatic]
	private static StringBuilder s_cachedInstance;

	/// <summary>
	/// 获取指定大小的 StringBuilder
	/// </summary>
	/// <param name="capacity">长度,默认为 16</param>
	/// <returns>StringBuilder 对象</returns>
	public static StringBuilder Acquire(int capacity = 16)
	{
		if (capacity <= MAX_BUILDER_SIZE)
		{
			var cachedInstance = s_cachedInstance;
			if (cachedInstance != null && capacity <= cachedInstance.Capacity)
			{
				s_cachedInstance = null;
				cachedInstance.Clear();
				return cachedInstance;
			}
		}
		return new StringBuilder(capacity);
	}

	/// <summary>
	/// 如果指定的构建器不是太大，则将其放在缓存中
	/// </summary>
	/// <param name="sb">StringBuilder 对象</param>
	public static void Release(StringBuilder sb)
	{
		if (sb.Capacity <= MAX_BUILDER_SIZE)
		{
			s_cachedInstance = sb;
		}
	}

	/// <summary>
	/// 取出拼好的文本后，把构建器归还给当前线程。
	/// </summary>
	/// <param name="sb">StringBuilder 对象</param>
	/// <returns>返回其生成的字符串</returns>
	public static string GetStringAndRelease(StringBuilder sb)
	{
		var result = sb.ToString();
		Release(sb);
		return result;
	}
}
