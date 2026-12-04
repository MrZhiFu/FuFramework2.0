using System;
using System.Buffers.Binary;
using System.Text;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 字节数组相关的扩展方法：写入。
	/// 所有写入方法在偏移量为负或写入越界时抛 <see cref="ArgumentOutOfRangeException"/>，不再静默跳过。
	/// </summary>
	public static partial class BufferEx
	{
		#region Write

		/// <summary>
		/// 将整数写入字节数组中的指定偏移量处。
		/// </summary>
		/// <param name="buffer">要写入的字节数组。</param>
		/// <param name="value">要写入的整数值。</param>
		/// <param name="offset">写入操作的偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static void WriteInt(this byte[] buffer, int value, ref int offset)
		{
			if (offset < 0 || offset + INT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			BinaryPrimitives.WriteInt32BigEndian(buffer.AsSpan(offset, INT_SIZE), value);
			offset += INT_SIZE;
		}

		/// <summary>
		/// 将无符号整数写入字节数组中的指定偏移量处。
		/// </summary>
		/// <param name="buffer">要写入的字节数组。</param>
		/// <param name="value">要写入的整数值。</param>
		/// <param name="offset">写入操作的偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static void WriteUInt(this byte[] buffer, uint value, ref int offset)
		{
			if (offset < 0 || offset + U_INT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			BinaryPrimitives.WriteUInt32BigEndian(buffer.AsSpan(offset, U_INT_SIZE), value);
			offset += U_INT_SIZE;
		}

		/// <summary>
		/// 将一个16位无符号整数写入指定的缓冲区，并更新偏移量。
		/// </summary>
		/// <param name="buffer">要写入的缓冲区。</param>
		/// <param name="value">要写入的值。</param>
		/// <param name="offset">要写入值的缓冲区中的偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static void WriteUShort(this byte[] buffer, ushort value, ref int offset)
		{
			if (offset < 0 || offset + U_SHORT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(offset, U_SHORT_SIZE), value);
			offset += U_SHORT_SIZE;
		}

		/// <summary>
		/// 将短整数写入字节数组中的指定偏移量处。
		/// </summary>
		/// <param name="buffer">要写入的字节数组。</param>
		/// <param name="value">要写入的短整数值。</param>
		/// <param name="offset">写入操作的偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static void WriteShort(this byte[] buffer, short value, ref int offset)
		{
			if (offset < 0 || offset + SHORT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			BinaryPrimitives.WriteInt16BigEndian(buffer.AsSpan(offset, SHORT_SIZE), value);
			offset += SHORT_SIZE;
		}

		/// <summary>
		/// 将长整数写入字节数组中的指定偏移量处。
		/// </summary>
		/// <param name="buffer">要写入的字节数组。</param>
		/// <param name="value">要写入的长整数值。</param>
		/// <param name="offset">写入操作的偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static void WriteLong(this byte[] buffer, long value, ref int offset)
		{
			if (offset < 0 || offset + LONG_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			BinaryPrimitives.WriteInt64BigEndian(buffer.AsSpan(offset, LONG_SIZE), value);
			offset += LONG_SIZE;
		}

		/// <summary>
		/// 将单精度浮点数写入字节数组中的指定偏移量处。
		/// </summary>
		/// <param name="buffer">要写入的字节数组。</param>
		/// <param name="value">要写入的单精度浮点数值。</param>
		/// <param name="offset">字节数组中的偏移量，传递引用以便更新偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static void WriteFloat(this byte[] buffer, float value, ref int offset)
		{
			if (offset < 0 || offset + FLOAT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			BinaryPrimitives.WriteInt32BigEndian(buffer.AsSpan(offset, FLOAT_SIZE), BitConverter.SingleToInt32Bits(value));
			offset += FLOAT_SIZE;
		}

		/// <summary>
		/// 将双精度浮点数写入字节数组中的指定偏移量处。
		/// </summary>
		/// <param name="buffer">要写入的字节数组。</param>
		/// <param name="value">要写入的双精度浮点数值。</param>
		/// <param name="offset">字节数组中的偏移量，传递引用以便更新偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static void WriteDouble(this byte[] buffer, double value, ref int offset)
		{
			if (offset < 0 || offset + DOUBLE_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			BinaryPrimitives.WriteInt64BigEndian(buffer.AsSpan(offset, DOUBLE_SIZE), BitConverter.DoubleToInt64Bits(value));
			offset += DOUBLE_SIZE;
		}

		/// <summary>
		/// 将字节写入字节数组中的指定偏移量处。
		/// </summary>
		/// <param name="buffer">要写入的字节数组。</param>
		/// <param name="value">要写入的字节值。</param>
		/// <param name="offset">字节数组中的偏移量，传递引用以便更新偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static unsafe void WriteByte(this byte[] buffer, byte value, ref int offset)
		{
			if (offset < 0 || offset + BYTE_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			fixed (byte* ptr = buffer)
			{
				*(ptr + offset) =  value;
				offset          += BYTE_SIZE;
			}
		}

		/// <summary>
		/// 在给定的偏移量位置，向缓冲区中写入字节序列，不写入长度信息。
		/// 与 <see cref="WriteBytes"/> 不同，本方法不写前缀长度，仅原样拷贝字节。
		/// </summary>
		/// <param name="buffer">目标缓冲区。</param>
		/// <param name="value">要写入的字节数组，不能为 null。</param>
		/// <param name="offset">偏移量。</param>
		/// <exception cref="ArgumentNullException"><paramref name="value"/> 为 null。</exception>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static unsafe void WriteBytesWithoutLength(this byte[] buffer, byte[] value, ref int offset)
		{
			if (value == null)
			{
				throw new ArgumentNullException(nameof(value));
			}

			if (offset < 0 || offset + value.Length > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			fixed (byte* ptr = buffer, valPtr = value)
			{
				Buffer.MemoryCopy(valPtr, ptr + offset, value.Length, value.Length);
				offset += value.Length;
			}
		}

		/// <summary>
		/// 将字节数组写入到缓冲区中，同时更新偏移量。写入内容为「长度前缀(4 字节) + 字节序列」。
		/// </summary>
		/// <param name="buffer">目标缓冲区。</param>
		/// <param name="value">要写入的字节数组；为 null 时写入长度 0。</param>
		/// <param name="offset">偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static void WriteBytes(this byte[] buffer, byte[] value, ref int offset)
		{
			if (value == null)
			{
				buffer.WriteInt(0, ref offset);
				return;
			}

			if (offset < 0 || offset + value.Length + INT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			buffer.WriteInt(value.Length, ref offset);
			Array.Copy(value, 0, buffer, offset, value.Length);
			offset += value.Length;
		}

		/// <summary>
		/// 将有符号字节写入到缓冲区中，同时更新偏移量。
		/// </summary>
		/// <param name="buffer">目标缓冲区。</param>
		/// <param name="value">要写入的有符号字节。</param>
		/// <param name="offset">偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static unsafe void WriteSByte(this byte[] buffer, sbyte value, ref int offset)
		{
			if (offset < 0 || offset + SBYTE_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			fixed (byte* ptr = buffer)
			{
				*(sbyte*)(ptr + offset) =  value;
				offset                  += SBYTE_SIZE;
			}
		}

		/// <summary>
		/// 将字符串写入到缓冲区中，同时更新偏移量。写入内容为「长度前缀(2 字节) + UTF-8 字节序列」。
		/// </summary>
		/// <param name="buffer">目标缓冲区。</param>
		/// <param name="value">要写入的字符串；为 null 时按空字符串写入。</param>
		/// <param name="offset">偏移量。</param>
		/// <exception cref="ArgumentException">字符串 UTF-8 长度超过 <see cref="short.MaxValue"/>。</exception>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static unsafe void WriteString(this byte[] buffer, string value, ref int offset)
		{
			if (value == null)
			{
				value = string.Empty;
			}

			var len = Encoding.UTF8.GetByteCount(value);

			if (len > short.MaxValue)
			{
				throw new ArgumentException($"字符串长度超过了 short.MaxValue {len}, {short.MaxValue}");
			}

			if (offset < 0 || offset + len + SHORT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			// ReSharper disable once UnusedVariable
			fixed (byte* ptr = buffer)
			{
				Encoding.UTF8.GetBytes(value, 0, value.Length, buffer, offset + SHORT_SIZE);
				buffer.WriteShort((short)len, ref offset);
				offset += len;
			}
		}

		/// <summary>
		/// 将布尔值写入到缓冲区中，同时更新偏移量。
		/// </summary>
		/// <param name="buffer">目标缓冲区。</param>
		/// <param name="value">要写入的布尔值。</param>
		/// <param name="offset">偏移量。</param>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或写入越界。</exception>
		public static unsafe void WriteBool(this byte[] buffer, bool value, ref int offset)
		{
			if (offset < 0 || offset + BOOL_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区写入越界");
			}

			fixed (byte* ptr = buffer)
			{
				*(bool*)(ptr + offset) =  value;
				offset                 += BOOL_SIZE;
			}
		}

		#endregion
	}
}
