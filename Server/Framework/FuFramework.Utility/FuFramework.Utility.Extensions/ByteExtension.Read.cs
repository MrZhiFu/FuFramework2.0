using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 按网络字节序从数组中读取字段，读取时保留原始字节。
/// </summary>
public static partial class ByteExtension
{
	/// <summary>
	/// 以大端顺序读取无符号 16 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的无符号 16 位整数值。</returns>
	public static ushort ReadUShort(this byte[] buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadUShort(ref offset);

	/// <summary>
	/// 以大端顺序读取有符号 16 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的有符号 16 位整数值。</returns>
	public static short ReadShort(this byte[] buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadShort(ref offset);

	/// <summary>
	/// 以大端顺序读取无符号 32 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的无符号 32 位整数值。</returns>
	public static uint ReadUInt(this byte[] buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadUInt(ref offset);

	/// <summary>
	/// 以大端顺序读取有符号 32 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的有符号 32 位整数值。</returns>
	public static int ReadInt(this byte[] buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadInt(ref offset);

	/// <summary>
	/// 以大端顺序读取无符号 64 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的无符号 64 位整数值。</returns>
	public static ulong ReadULong(this byte[] buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadULong(ref offset);

	/// <summary>
	/// 以大端顺序读取有符号 64 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的有符号 64 位整数值。</returns>
	public static long ReadLong(this byte[] buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadLong(ref offset);

	/// <summary>
	/// 以大端顺序读取单精度浮点数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的单精度浮点数值。</returns>
	public static float ReadFloat(this byte[] buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadFloat(ref offset);

	/// <summary>
	/// 以大端顺序读取双精度浮点数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的双精度浮点数值。</returns>
	public static double ReadDouble(this byte[] buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadDouble(ref offset);

	/// <summary>
	/// 读取一个字节。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前位置的无符号字节值。</returns>
	public static byte ReadByte(this byte[] buffer, ref int offset)
	{
		var value = buffer[offset];
		offset++;
		return value;
	}

	/// <summary>
	/// 复制指定起点和长度的字节，不读取长度前缀。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">要复制的首字节下标。</param>
	/// <param name="len">要复制的字节数。</param>
	/// <returns>独立的字节数组，长度为零或负数时返回空数组。</returns>
	public static byte[] ReadBytes(this byte[] buffer, int offset, int len) => len > 0 ? buffer.AsSpan(offset, len).ToArray() : Array.Empty<byte>();

	/// <summary>
	/// 复制指定起点和长度的字节，不读取长度前缀。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <param name="len">要复制的字节数。</param>
	/// <returns>独立的字节数组，长度为零或负数时返回空数组。</returns>
	public static byte[] ReadBytes(this byte[] buffer, ref int offset, int len)
	{
		var result = buffer.ReadBytes(offset, len);
		offset += result.Length;
		return result;
	}

	/// <summary>
	/// 先读取四字节长度，再复制指定范围内的字节。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>独立的字节数组，长度为零或负数时返回空数组。</returns>
	public static byte[] ReadBytes(this byte[] buffer, ref int offset) => buffer.AsSpan().ReadBytes(ref offset);

	/// <summary>
	/// 按补码解释当前位置的字节。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>对应的有符号字节值。</returns>
	public static sbyte ReadSByte(this byte[] buffer, ref int offset) => unchecked((sbyte)buffer.ReadByte(ref offset));

	/// <summary>
	/// 按两字节长度前缀解码后续 UTF-8 字节。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>解码后的文本，长度非正时返回空字符串。</returns>
	public static string ReadString(this byte[] buffer, ref int offset) => buffer.AsSpan().ReadString(ref offset);

	/// <summary>
	/// 读取一个字节表示的布尔值。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>字节为零时返回假，其余值返回真。</returns>
	public static bool ReadBool(this byte[] buffer, ref int offset) => buffer.ReadByte(ref offset) != 0;
}
