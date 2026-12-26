using System;
using System.Runtime.InteropServices;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 获取只读字节内存底层的数组及有效区间。
/// </summary>
public static class ReadOnlyMemoryExtension
{
	/// <summary>
	/// 尝试从只读内存中获取数组段，如果不成功则抛出异常。
	/// </summary>
	/// <param name="memory">源只读内存。</param>
	/// <returns>返回对应的数组段。</returns>
	public static ArraySegment<byte> GetArray(this ReadOnlyMemory<byte> memory)
	{
		if (!MemoryMarshal.TryGetArray(memory, out var segment))
		{
			throw new InvalidOperationException("[ReadOnlyMemoryExtension] 指定内存未使用数组存储。");
		}
		return segment;
	}
}
