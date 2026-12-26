using System;
using System.Buffers.Binary;
using System.Text;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 按网络字节序写入数组，并按编码所需长度移动偏移量。
/// </summary>
public static partial class ByteExtension
{
	/// <summary>
	/// 按大端顺序写入无符号 32 位整数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteUInt(this byte[] buffer, uint value, ref int offset)
	{
		buffer.AsSpan().WriteUInt(value, ref offset);
	}

	/// <summary>
	/// 按大端顺序写入有符号 32 位整数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteInt(this byte[] buffer, int value, ref int offset)
	{
		if (offset <= buffer.Length - sizeof(int))
		{
			BinaryPrimitives.WriteInt32BigEndian(buffer.AsSpan(offset), value);
		}

		offset = checked(offset + sizeof(int));
	}

	/// <summary>
	/// 写入一个无符号字节。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteByte(this byte[] buffer, byte value, ref int offset)
	{
		if (offset < buffer.Length) buffer[offset] = value;
		offset = checked(offset + 1);
	}

	/// <summary>
	/// 按大端顺序写入有符号 16 位整数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteShort(this byte[] buffer, short value, ref int offset)
	{
		if (offset <= buffer.Length - sizeof(short))
		{
			BinaryPrimitives.WriteInt16BigEndian(buffer.AsSpan(offset), value);
		}

		offset = checked(offset + sizeof(short));
	}

	/// <summary>
	/// 按大端顺序写入无符号 16 位整数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteUShort(this byte[] buffer, ushort value, ref int offset)
	{
		buffer.AsSpan().WriteUShort(value, ref offset);
	}

	/// <summary>
	/// 按大端顺序写入有符号 64 位整数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteLong(this byte[] buffer, long value, ref int offset)
	{
		if (offset <= buffer.Length - sizeof(long))
		{
			BinaryPrimitives.WriteInt64BigEndian(buffer.AsSpan(offset), value);
		}

		offset = checked(offset + sizeof(long));
	}

	/// <summary>
	/// 按大端顺序写入无符号 64 位整数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteULong(this byte[] buffer, ulong value, ref int offset)
	{
		if (offset <= buffer.Length - sizeof(ulong))
		{
			BinaryPrimitives.WriteUInt64BigEndian(buffer.AsSpan(offset), value);
		}

		offset = checked(offset + sizeof(ulong));
	}

	/// <summary>
	/// 按大端顺序写入单精度浮点数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteFloat(this byte[] buffer, float value, ref int offset)
	{
		if (offset <= buffer.Length - sizeof(float))
		{
			BinaryPrimitives.WriteSingleBigEndian(buffer.AsSpan(offset), value);
		}

		offset = checked(offset + sizeof(float));
	}

	/// <summary>
	/// 按大端顺序写入双精度浮点数。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteDouble(this byte[] buffer, double value, ref int offset)
	{
		if (offset <= buffer.Length - sizeof(double))
		{
			BinaryPrimitives.WriteDoubleBigEndian(buffer.AsSpan(offset), value);
		}

		offset = checked(offset + sizeof(double));
	}

	/// <summary>
	/// 先写入四字节的数组长度，再复制原始字节。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要复制的数组，空引用按长度零写入。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteBytes(this byte[] buffer, byte[] value, ref int offset)
	{
		var length = value?.Length ?? 0;
		var end = checked(offset + length + sizeof(int));
		if (end <= buffer.Length)
		{
			buffer.WriteInt(length, ref offset);
			value.AsSpan().CopyTo(buffer.AsSpan(offset));
		}

		offset = end;
	}

	/// <summary>
	/// 直接复制字节，不写入长度。空引用沿用旧格式的四字节零标记。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要复制的原始字节。</param>
	/// <param name="offset">复制起点，复制成功后指向下一字段。</param>
	public static void WriteBytesWithoutLength(this byte[] buffer, byte[] value, ref int offset)
	{
		if (value == null)
		{
			buffer.WriteInt(0, ref offset);
			return;
		}

		buffer.AsSpan().WriteBytesWithoutLength(value, ref offset);
	}

	/// <summary>
	/// 保留有符号字节的补码位模式。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteSByte(this byte[] buffer, sbyte value, ref int offset)
	{
		buffer.WriteByte(unchecked((byte)value), ref offset);
	}

	/// <summary>
	/// 写入 UTF-8 字节数及文本，长度必须能用有符号短整数表示。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">待编码的文本，空引用与空串使用相同编码。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteString(this byte[] buffer, string value, ref int offset)
	{
		value ??= string.Empty;
		var length = Encoding.UTF8.GetByteCount(value);
		if (length > short.MaxValue) throw new ArgumentException("[ByteExtension] 文本字节数超过短整数上限。", nameof(value));

		var end = checked(offset + length + sizeof(short));
		if (end <= buffer.Length)
		{
			buffer.WriteShort((short)length, ref offset);
			Encoding.UTF8.GetBytes(value, buffer.AsSpan(offset));
		}

		offset = end;
	}

	/// <summary>
	/// 将布尔值写为一个字节，真为一、假为零。
	/// </summary>
	/// <param name="buffer">接收网络字节序数据的缓冲区。</param>
	/// <param name="value">要写入的字段值。</param>
	/// <param name="offset">起始下标，空间不足时也按所需长度推进。</param>
	public static void WriteBool(this byte[] buffer, bool value, ref int offset)
	{
		buffer.WriteByte(value ? (byte)1 : (byte)0, ref offset);
	}
}
