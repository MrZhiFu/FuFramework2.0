using System;
using System.Buffers.Binary;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 从只读内存按网络字节序读取数值，数据不足时保留偏移量并抛出异常。
/// </summary>
public static class ReadOnlySpanExtension
{
	/// <summary>
	/// 以大端顺序读取无符号 32 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的无符号 32 位整数值。</returns>
	public static uint ReadUInt(this ReadOnlySpan<byte> buffer, ref int offset)
	{
		var result = BinaryPrimitives.ReadUInt32BigEndian(buffer[offset..]);
		offset += sizeof(uint);
		return result;
	}

	/// <summary>
	/// 以大端顺序读取有符号 32 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的有符号 32 位整数值。</returns>
	public static int ReadInt(this ReadOnlySpan<byte> buffer, ref int offset)
	{
		var result = BinaryPrimitives.ReadInt32BigEndian(buffer[offset..]);
		offset += sizeof(int);
		return result;
	}

	/// <summary>
	/// 以大端顺序读取无符号 64 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的无符号 64 位整数值。</returns>
	public static ulong ReadULong(this ReadOnlySpan<byte> buffer, ref int offset)
	{
		var result = BinaryPrimitives.ReadUInt64BigEndian(buffer[offset..]);
		offset += sizeof(ulong);
		return result;
	}

	/// <summary>
	/// 以大端顺序读取有符号 64 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的有符号 64 位整数值。</returns>
	public static long ReadLong(this ReadOnlySpan<byte> buffer, ref int offset)
	{
		var result = BinaryPrimitives.ReadInt64BigEndian(buffer[offset..]);
		offset += sizeof(long);
		return result;
	}

	/// <summary>
	/// 以大端顺序读取无符号 16 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的无符号 16 位整数值。</returns>
	public static ushort ReadUShort(this ReadOnlySpan<byte> buffer, ref int offset)
	{
		var result = BinaryPrimitives.ReadUInt16BigEndian(buffer[offset..]);
		offset += sizeof(ushort);
		return result;
	}

	/// <summary>
	/// 以大端顺序读取有符号 16 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的有符号 16 位整数值。</returns>
	public static short ReadShort(this ReadOnlySpan<byte> buffer, ref int offset)
	{
		var result = BinaryPrimitives.ReadInt16BigEndian(buffer[offset..]);
		offset += sizeof(short);
		return result;
	}

	/// <summary>
	/// 以大端顺序读取单精度浮点数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的单精度浮点数值。</returns>
	public static float ReadFloat(this ReadOnlySpan<byte> buffer, ref int offset)
	{
		var result = BinaryPrimitives.ReadSingleBigEndian(buffer[offset..]);
		offset += sizeof(float);
		return result;
	}

	/// <summary>
	/// 以大端顺序读取双精度浮点数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的双精度浮点数值。</returns>
	public static double ReadDouble(this ReadOnlySpan<byte> buffer, ref int offset)
	{
		var result = BinaryPrimitives.ReadDoubleBigEndian(buffer[offset..]);
		offset += sizeof(double);
		return result;
	}
}
