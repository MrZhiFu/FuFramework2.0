using System;
using System.Buffers.Binary;
using System.Text;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 字节数组相关的扩展方法：读取。
	/// </summary>
	public static partial class BufferEx
	{
		#region Read

		/// <summary>
		/// 从字节数组中读取一个整数值。
		/// </summary>
		/// <param name="buffer">包含整数值的字节数组。</param>
		/// <param name="offset">从字节数组中读取整数值的偏移量。</param>
		/// <returns>从字节数组中读取的整数值。</returns>
		public static int ReadInt(this byte[] buffer, ref int offset)
		{
			if (offset < 0 || offset + INT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区读取越界");
			}

			var value = BinaryPrimitives.ReadInt32BigEndian(buffer.AsSpan(offset, INT_SIZE));
			offset += INT_SIZE;
			return value;
		}

		/// <summary>
		/// 从字节数组中读取一个无符号整数值。
		/// </summary>
		/// <param name="buffer">包含整数值的字节数组。</param>
		/// <param name="offset">从字节数组中读取整数值的偏移量。</param>
		/// <returns>从字节数组中读取的无符号整数值。</returns>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或读取越界。</exception>
		public static uint ReadUInt(this byte[] buffer, ref int offset)
		{
			if (offset < 0 || offset + U_INT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区读取越界");
			}

			var num = BinaryPrimitives.ReadUInt32BigEndian(buffer.AsSpan(offset, U_INT_SIZE));
			offset += U_INT_SIZE;

			return num;
		}

		/// <summary>
		/// 从字节数组中读取一个短整数值。
		/// </summary>
		/// <param name="buffer">包含短整数值的字节数组。</param>
		/// <param name="offset">从字节数组中读取短整数值的偏移量。</param>
		/// <returns>从字节数组中读取的短整数值。</returns>
		public static short ReadShort(this byte[] buffer, ref int offset)
		{
			if (offset < 0 || offset + SHORT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区读取越界");
			}

			var value = BinaryPrimitives.ReadInt16BigEndian(buffer.AsSpan(offset, SHORT_SIZE));
			offset += SHORT_SIZE;
			return value;
		}

		/// <summary>
		/// 从字节数组中读取16位无符号整数，并将偏移量向前移动。
		/// </summary>
		/// <param name="buffer">要读取的字节数组。</param>
		/// <param name="offset">引用偏移量。</param>
		/// <returns>返回读取的16位无符号整数。</returns>
		/// <exception cref="ArgumentOutOfRangeException">偏移量为负或读取越界。</exception>
		public static ushort ReadUShort(this byte[] buffer, ref int offset)
		{
			if (offset < 0 || offset + U_SHORT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区读取越界");
			}

			var num = BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(offset, U_SHORT_SIZE));
			offset += U_SHORT_SIZE;

			return num;
		}

		/// <summary>
		/// 从字节数组中读取一个长整型数值。
		/// </summary>
		/// <param name="buffer">字节数组。</param>
		/// <param name="offset">偏移量。</param>
		/// <returns>长整型数值。</returns>
		public static long ReadLong(this byte[] buffer, ref int offset)
		{
			if (offset < 0 || offset + LONG_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区读取越界");
			}

			var value = BinaryPrimitives.ReadInt64BigEndian(buffer.AsSpan(offset, LONG_SIZE));
			offset += LONG_SIZE;
			return value;
		}

		/// <summary>
		/// 从字节数组中读取一个单精度浮点数值。
		/// </summary>
		/// <param name="buffer">字节数组。</param>
		/// <param name="offset">偏移量。</param>
		/// <returns>单精度浮点数值。</returns>
		public static float ReadFloat(this byte[] buffer, ref int offset)
		{
			if (offset < 0 || offset + FLOAT_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区读取越界");
			}

			// 大端序解码，不原地改写源数组（保证读操作幂等，同一 buffer 可重复解析）
			var raw = BinaryPrimitives.ReadInt32BigEndian(buffer.AsSpan(offset, FLOAT_SIZE));
			offset += FLOAT_SIZE;
			return BitConverter.Int32BitsToSingle(raw);
		}

		/// <summary>
		/// 从字节数组中读取一个双精度浮点数值。
		/// </summary>
		/// <param name="buffer">字节数组。</param>
		/// <param name="offset">偏移量。</param>
		/// <returns>双精度浮点数值。</returns>
		public static double ReadDouble(this byte[] buffer, ref int offset)
		{
			if (offset < 0 || offset + DOUBLE_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区读取越界");
			}

			// 大端序解码，不原地改写源数组（保证读操作幂等，同一 buffer 可重复解析）
			var raw = BinaryPrimitives.ReadInt64BigEndian(buffer.AsSpan(offset, DOUBLE_SIZE));
			offset += DOUBLE_SIZE;
			return BitConverter.Int64BitsToDouble(raw);
		}

		/// <summary>
		/// 从字节数组中读取一个字节。
		/// </summary>
		/// <param name="buffer">字节数组。</param>
		/// <param name="offset">偏移量。</param>
		/// <returns>字节值。</returns>
		public static unsafe byte ReadByte(this byte[] buffer, ref int offset)
		{
			if (offset < 0 || offset + BYTE_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区读取越界");
			}

			fixed (byte* ptr = buffer)
			{
				var value = *(ptr + offset);
				offset += BYTE_SIZE;
				return value;
			}
		}

		/// <summary>
		/// 从字节数组中读取一定长度的字节。
		/// </summary>
		/// <param name="buffer">字节数组。</param>
		/// <param name="offset">偏移量。</param>
		/// <param name="len">数据长度。</param>
		/// <returns>读取的字节数组。</returns>
		public static byte[] ReadBytes(this byte[] buffer, int offset, int len)
		{
			//数据不可信：len 极大时 len * BYTE_SIZE 会整数溢出，改为「剩余可读长度」上界判断
			if (len <= 0 || offset < 0 || offset > buffer.Length || len > buffer.Length - offset)
			{
				return Array.Empty<byte>();
			}

			var data = new byte[len];
			Array.Copy(buffer, offset, data, 0, len);
			return data;
		}

		/// <summary>
		/// 从字节数组中读取一定长度的字节。
		/// </summary>
		/// <param name="buffer">字节数组。</param>
		/// <param name="offset">偏移量。</param>
		/// <param name="len">数据长度。</param>
		/// <returns>读取的字节数组。</returns>
		public static byte[] ReadBytes(this byte[] buffer, ref int offset, int len)
		{
			//数据不可信：len 极大时 len * BYTE_SIZE 会整数溢出，改为「剩余可读长度」上界判断
			if (len <= 0 || offset < 0 || offset > buffer.Length || len > buffer.Length - offset)
			{
				return Array.Empty<byte>();
			}

			var data = new byte[len];
			Array.Copy(buffer, offset, data, 0, len);
			offset += len;
			return data;
		}

		/// <summary>
		/// 从字节数组中读取一定长度的字节。
		/// </summary>
		/// <param name="buffer">字节数组。</param>
		/// <param name="offset">偏移量。</param>
		/// <returns>读取的字节数组。</returns>
		public static byte[] ReadBytes(this byte[] buffer, ref int offset)
		{
			var len = ReadInt(buffer, ref offset);

			//数据不可信：len 极大时 len * BYTE_SIZE 会整数溢出，改为「剩余可读长度」上界判断
			if (len <= 0 || offset < 0 || offset > buffer.Length || len > buffer.Length - offset)
			{
				return Array.Empty<byte>();
			}

			var data = new byte[len];
			Array.Copy(buffer, offset, data, 0, len);
			offset += len;
			return data;
		}

		/// <summary>
		/// 从字节数组中读取有符号字节。
		/// </summary>
		/// <param name="buffer">字节数组。</param>
		/// <param name="offset">偏移量。</param>
		/// <returns>读取的有符号字节。</returns>
		public static unsafe sbyte ReadSByte(this byte[] buffer, ref int offset)
		{
			if (offset < 0 || offset + BYTE_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区读取越界");
			}

			fixed (byte* ptr = buffer)
			{
				var value = *(sbyte*)(ptr + offset);
				offset += BYTE_SIZE;
				return value;
			}
		}

		/// <summary>
		/// 从字节数组中读取字符串。
		/// </summary>
		/// <param name="buffer">字节数组。</param>
		/// <param name="offset">偏移量。</param>
		/// <returns>读取的字符串。</returns>
		public static unsafe string ReadString(this byte[] buffer, ref int offset)
		{
			// ReSharper disable once UnusedVariable
			fixed (byte* ptr = buffer)
			{
				var len = ReadShort(buffer, ref offset);

				//数据不可信：len 为 short 但长度上界判断同样不能用乘法（offset 可能已被前序解析推到非法值）
				if (len <= 0 || offset < 0 || offset > buffer.Length || len > buffer.Length - offset)
					return "";

				var value = Encoding.UTF8.GetString(buffer, offset, len);
				offset += len;
				return value;
			}
		}

		/// <summary>
		/// 从字节数组中读取布尔值。
		/// </summary>
		/// <param name="buffer">字节数组。</param>
		/// <param name="offset">偏移量。</param>
		/// <returns>读取的布尔值。</returns>
		public static unsafe bool ReadBool(this byte[] buffer, ref int offset)
		{
			if (offset < 0 || offset + BOOL_SIZE > buffer.Length)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "缓冲区读取越界");
			}

			fixed (byte* ptr = buffer)
			{
				var value = *(bool*)(ptr + offset);
				offset += BOOL_SIZE;
				return value;
			}
		}

		#endregion
	}
}
