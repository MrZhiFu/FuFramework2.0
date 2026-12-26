using System;
using System.Buffers.Binary;
using System.Text;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 读写连续内存中的网络字节序字段。
/// </summary>
public static class SpanExtension
{
	/// <summary>
	/// 按大端顺序写入无符号 32 位整数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteUInt(this Span<byte> buffer, uint value, ref int offset)
	{
		if (offset <= buffer.Length - sizeof(uint))
		{
			BinaryPrimitives.WriteUInt32BigEndian(buffer[offset..], value);
		}

		offset = checked(offset + sizeof(uint));
	}

	/// <summary>
	/// 按大端顺序写入无符号 16 位整数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteUShort(this Span<byte> buffer, ushort value, ref int offset)
	{
		if (offset <= buffer.Length - sizeof(ushort))
		{
			BinaryPrimitives.WriteUInt16BigEndian(buffer[offset..], value);
		}

		offset = checked(offset + sizeof(ushort));
	}

	/// <summary>
	/// 按大端顺序写入有符号 32 位整数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">写入开始的下标，只有成功时才向后移动。</param>
	public static void WriteInt(this Span<byte> buffer, int value, ref int offset)
	{
		BinaryPrimitives.WriteInt32BigEndian(buffer[offset..], value);
		offset += sizeof(int);
	}

	/// <summary>
	/// 按大端顺序写入有符号 64 位整数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">写入开始的下标，只有成功时才向后移动。</param>
	public static void WriteLong(this Span<byte> buffer, long value, ref int offset)
	{
		BinaryPrimitives.WriteInt64BigEndian(buffer[offset..], value);
		offset += sizeof(long);
	}

	/// <summary>
	/// 直接复制字节，不写入长度。空引用沿用旧格式的四字节零标记。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要复制的原始字节。</param>
	/// <param name="offset">复制起点，复制成功后指向下一字段。</param>
	public static void WriteBytesWithoutLength(this Span<byte> buffer, byte[] value, ref int offset)
	{
		if (value == null)
		{
			buffer.WriteInt(0, ref offset);
			return;
		}

		value.AsSpan().CopyTo(buffer[offset..]);
		offset += value.Length;
	}

	/// <summary>
	/// 以大端顺序读取有符号 32 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的有符号 32 位整数值。</returns>
	public static int ReadInt(this Span<byte> buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadInt(ref offset);

	/// <summary>
	/// 以大端顺序读取有符号 16 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的有符号 16 位整数值。</returns>
	public static short ReadShort(this Span<byte> buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadShort(ref offset);

	/// <summary>
	/// 以大端顺序读取无符号 32 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的无符号 32 位整数值。</returns>
	public static uint ReadUInt(this Span<byte> buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadUInt(ref offset);

	/// <summary>
	/// 以大端顺序读取无符号 64 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的无符号 64 位整数值。</returns>
	public static ulong ReadULong(this Span<byte> buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadULong(ref offset);

	/// <summary>
	/// 以大端顺序读取有符号 64 位整数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的有符号 64 位整数值。</returns>
	public static long ReadLong(this Span<byte> buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadLong(ref offset);

	/// <summary>
	/// 以大端顺序读取单精度浮点数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的单精度浮点数值。</returns>
	public static float ReadFloat(this Span<byte> buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadFloat(ref offset);

	/// <summary>
	/// 以大端顺序读取双精度浮点数。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前字段的双精度浮点数值。</returns>
	public static double ReadDouble(this Span<byte> buffer, ref int offset) => ((ReadOnlySpan<byte>)buffer).ReadDouble(ref offset);

	/// <summary>
	/// 读取一个字节。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>当前位置的无符号字节值。</returns>
	public static byte ReadByte(this Span<byte> buffer, ref int offset)
	{
		var value = buffer[offset];
		offset++;
		return value;
	}

	/// <summary>
	/// 先读取四字节长度，再复制指定范围内的字节。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>独立的字节数组，长度为零或负数时返回空数组。</returns>
	public static byte[] ReadBytes(this Span<byte> buffer, ref int offset)
	{
		var length = buffer.ReadInt(ref offset);
		if (length <= 0) return Array.Empty<byte>();

		var result = buffer.Slice(offset, length).ToArray();
		offset += length;
		return result;
	}

	/// <summary>
	/// 按补码解释当前位置的字节。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>对应的有符号字节值。</returns>
	public static sbyte ReadSByte(this Span<byte> buffer, ref int offset) => unchecked((sbyte)buffer.ReadByte(ref offset));

	/// <summary>
	/// 按两字节长度前缀解码后续 UTF-8 字节。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>解码后的文本，长度非正时返回空字符串。</returns>
	public static string ReadString(this Span<byte> buffer, ref int offset)
	{
		var length = buffer.ReadShort(ref offset);
		if (length <= 0) return string.Empty;

		var result = Encoding.UTF8.GetString(buffer.Slice(offset, length));
		offset += length;
		return result;
	}

	/// <summary>
	/// 读取一个字节表示的布尔值。
	/// </summary>
	/// <param name="buffer">提供网络字节序数据的缓冲区。</param>
	/// <param name="offset">起始下标，读取完成后移至下一个字段。</param>
	/// <returns>字节为零时返回假，其余值返回真。</returns>
	public static bool ReadBool(this Span<byte> buffer, ref int offset) => buffer.ReadByte(ref offset) != 0;
}
