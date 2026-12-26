using System;
using System.Buffers;
using System.Buffers.Binary;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 提供对 <see cref="T:System.Buffers.SequenceReader`1" /> 类的扩展方法，用于从只读内存中读取数据。
/// </summary>
public static class SequenceReaderExtension
{
	/// <summary>
	/// 从只读内存中获取一个字节数据。
	/// </summary>
	/// <param name="reader">只读内存读取器。</param>
	/// <param name="value">结果值。</param>
	/// <returns>是否已取得完整字段。</returns>
	public static bool TryReadBigEndian(this ref SequenceReader<byte> reader, out byte value)
	{
		return reader.TryRead(out value);
	}

	/// <summary>
	/// 从只读内存中获取指定长度的字节数据，并移动读取位置。
	/// </summary>
	/// <param name="reader">读取器。</param>
	/// <param name="length">读取的长度。</param>
	/// <param name="value">结果值。</param>
	/// <returns>是否已取得完整字段。</returns>
	public static bool TryReadBytes(this ref SequenceReader<byte> reader, int length, out byte[] value)
	{
		value = Array.Empty<byte>();
		if (length < 0 || reader.Remaining < length) return false;

		value = new byte[length];
		if (!reader.TryCopyTo(value))
		{
			return false;
		}
		reader.Advance(length);
		return true;
	}

	/// <summary>
	/// 从只读内存中获取一个字节数据，但不移动读取位置。
	/// </summary>
	/// <param name="reader">读取器。</param>
	/// <param name="value">结果值。</param>
	/// <returns>是否已取得完整字段。</returns>
	public static bool TryPeekBigEndian(this ref SequenceReader<byte> reader, out byte value)
	{
		return reader.TryPeek(out value);
	}

	/// <summary>
	/// 从只读内存中获取一个无符号短整型数据，但不移动读取位置。
	/// </summary>
	/// <param name="reader">读取器。</param>
	/// <param name="value">结果值。</param>
	/// <returns>是否已取得完整字段。</returns>
	public static bool TryPeekBigEndian(this ref SequenceReader<byte> reader, out ushort value)
	{
		Span<byte> bytes = stackalloc byte[sizeof(ushort)];
		if (!reader.TryCopyTo(bytes))
		{
			value = 0;
			return false;
		}

		value = BinaryPrimitives.ReadUInt16BigEndian(bytes);
		return true;
	}

	/// <summary>
	/// 从只读内存中获取一个无符号整型数据，但不移动读取位置。
	/// </summary>
	/// <param name="reader">读取器。</param>
	/// <param name="value">结果值。</param>
	/// <returns>是否已取得完整字段。</returns>
	public static bool TryPeekBigEndian(this ref SequenceReader<byte> reader, out uint value)
	{
		Span<byte> bytes = stackalloc byte[sizeof(uint)];
		if (!reader.TryCopyTo(bytes))
		{
			value = 0;
			return false;
		}

		value = BinaryPrimitives.ReadUInt32BigEndian(bytes);
		return true;
	}

	/// <summary>
	/// 从只读内存中获取一个无符号长整型数据，但不移动读取位置。
	/// </summary>
	/// <param name="reader">读取器。</param>
	/// <param name="value">结果值。</param>
	/// <returns>是否已取得完整字段。</returns>
	public static bool TryPeekBigEndian(this ref SequenceReader<byte> reader, out ulong value)
	{
		Span<byte> bytes = stackalloc byte[sizeof(ulong)];
		if (!reader.TryCopyTo(bytes))
		{
			value = 0;
			return false;
		}

		value = BinaryPrimitives.ReadUInt64BigEndian(bytes);
		return true;
	}
}
