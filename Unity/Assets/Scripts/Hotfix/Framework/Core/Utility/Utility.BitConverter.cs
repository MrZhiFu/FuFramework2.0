using System;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	public static partial class Utility
	{
		/// <summary>
		/// 类型转换相关的实用函数。
		/// 功能：
		///     1. 字符与字节数组相互转换。
		///     2. 整型与字节数组相互转换。
		///     3. 浮点型与字节数组相互转换。
		///     4. 布尔值与字节数组相互转换。
		///     5. 字符串与字节数组相互转换。
		/// 说明：整数转换在本文件，浮点转换见 Utility.BitConverter.Float.cs，字符/字符串/布尔转换见 Utility.BitConverter.String.cs。
		/// </summary>
		public static partial class BitConverter
		{
			#region 字节数组转Int16

			/// <summary>
			/// 返回由字节数组中前两个字节转换来的 16 位有符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>由两个字节构成的 16 位有符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0xFF, 0x7F }; // 小端序 32767
			/// short num = Utility.BitConverter.Bytes2Int16(bytes); // 返回 32767
			/// </example>
			public static short Bytes2Int16(byte[] value) => System.BitConverter.ToInt16(value, 0);

			/// <summary>
			/// 返回由字节数组中指定位置的两个字节转换来的 16 位有符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <returns>由两个字节构成的 16 位有符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0xFF, 0x7F };
			/// short num = Utility.BitConverter.Bytes2Int16(bytes, 1); // 从索引1开始，返回 32767
			/// </example>
			public static short Bytes2Int16(byte[] value, int startIndex) => System.BitConverter.ToInt16(value, startIndex);

			#endregion

			#region Short转字节数组

			/// <summary>
			/// 以字节数组的形式获取指定的 16 位有符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.Short2Bytes(12345); // 返回 2 字节数组
			/// </example>
			public static byte[] Short2Bytes(short value)
			{
				var buffer = new byte[2];
				Short2Bytes(value, buffer, 0);
				return buffer;
			}

			/// <summary>
			/// 以字节数组的形式获取指定的 16 位有符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Short2Bytes(12345, buffer); // 写入前2字节
			/// </example>
			public static void Short2Bytes(short value, byte[] buffer) => Short2Bytes(value, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定的 16 位有符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Short2Bytes(12345, buffer, 3); // 从索引3开始写入
			/// </example>
			public static unsafe void Short2Bytes(short value, byte[] buffer, int startIndex)
			{
				if (buffer == null) throw new ArgumentNullException(nameof(buffer));
				if (startIndex < 0 || startIndex + 2 > buffer.Length) throw new ArgumentOutOfRangeException(nameof(startIndex));

				fixed (byte* valueRef = buffer)
				{
					*(short*)(valueRef + startIndex) = value;
				}
			}

			#endregion

			#region 字节数组转UInt16

			/// <summary>
			/// 返回由字节数组中前两个字节转换来的 16 位无符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>由两个字节构成的 16 位无符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0xFF, 0xFF }; // 小端序 65535
			/// ushort num = Utility.BitConverter.Bytes2UInt16(bytes); // 返回 65535
			/// </example>
			public static ushort Bytes2UInt16(byte[] value) => System.BitConverter.ToUInt16(value, 0);

			/// <summary>
			/// 返回由字节数组中指定位置的两个字节转换来的 16 位无符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <returns>由两个字节构成的 16 位无符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0xFF, 0xFF };
			/// ushort num = Utility.BitConverter.Bytes2UInt16(bytes, 1); // 从索引1开始，返回 65535
			/// </example>
			public static ushort Bytes2UInt16(byte[] value, int startIndex) => System.BitConverter.ToUInt16(value, startIndex);

			#endregion

			#region UShort转字节数组

			/// <summary>
			/// 以字节数组的形式获取指定的 16 位无符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.UShort2Bytes(60000); // 返回 2 字节数组
			/// </example>
			public static byte[] UShort2Bytes(ushort value)
			{
				var buffer = new byte[2];
				UShort2Bytes(value, buffer, 0);
				return buffer;
			}

			/// <summary>
			/// 以字节数组的形式获取指定的 16 位无符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.UShort2Bytes(60000, buffer);
			/// </example>
			public static void UShort2Bytes(ushort value, byte[] buffer) => UShort2Bytes(value, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定的 16 位无符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.UShort2Bytes(60000, buffer, 2);
			/// </example>
			public static void UShort2Bytes(ushort value, byte[] buffer, int startIndex) => Short2Bytes((short)value, buffer, startIndex);

			#endregion

			#region 字节数组转Int32

			/// <summary>
			/// 返回由字节数组中前四个字节转换来的 32 位有符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>由四个字节构成的 32 位有符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0xFF, 0xFF, 0xFF, 0x7F }; // 小端序 int.MaxValue
			/// int num = Utility.BitConverter.Bytes2Int32(bytes); // 返回 2147483647
			/// </example>
			public static int Bytes2Int32(byte[] value) => System.BitConverter.ToInt32(value, 0);

			/// <summary>
			/// 返回由字节数组中指定位置的四个字节转换来的 32 位有符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <returns>由四个字节构成的 32 位有符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0xFF, 0xFF, 0xFF, 0x7F };
			/// int num = Utility.BitConverter.Bytes2Int32(bytes, 1); // 从索引1开始，返回 2147483647
			/// </example>
			public static int Bytes2Int32(byte[] value, int startIndex) => System.BitConverter.ToInt32(value, startIndex);

			#endregion

			#region Int32转字节数组

			/// <summary>
			/// 以字节数组的形式获取指定的 32 位有符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.Int2Bytes(123456789); // 返回 4 字节数组
			/// </example>
			public static byte[] Int2Bytes(int value)
			{
				var buffer = new byte[4];
				Int2Bytes(value, buffer, 0);
				return buffer;
			}

			/// <summary>
			/// 以字节数组的形式获取指定的 32 位有符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Int2Bytes(123456789, buffer);
			/// </example>
			public static void Int2Bytes(int value, byte[] buffer) => Int2Bytes(value, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定的 32 位有符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Int2Bytes(123456789, buffer, 2); // 从索引2开始写入
			/// </example>
			public static unsafe void Int2Bytes(int value, byte[] buffer, int startIndex)
			{
				if (buffer == null) throw new ArgumentNullException(nameof(buffer));
				if (startIndex < 0 || startIndex + 4 > buffer.Length) throw new ArgumentOutOfRangeException(nameof(startIndex));

				fixed (byte* valueRef = buffer)
				{
					*(int*)(valueRef + startIndex) = value;
				}
			}

			#endregion

			#region 字节数组转UInt32

			/// <summary>
			/// 返回由字节数组中前四个字节转换来的 32 位无符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>由四个字节构成的 32 位无符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }; // 小端序 uint.MaxValue
			/// uint num = Utility.BitConverter.Bytes2UInt32(bytes); // 返回 4294967295
			/// </example>
			public static uint Bytes2UInt32(byte[] value) => System.BitConverter.ToUInt32(value, 0);

			/// <summary>
			/// 返回由字节数组中指定位置的四个字节转换来的 32 位无符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <returns>由四个字节构成的 32 位无符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0xFF, 0xFF, 0xFF, 0xFF };
			/// uint num = Utility.BitConverter.Bytes2UInt32(bytes, 1); // 从索引1开始，返回 4294967295
			/// </example>
			public static uint Bytes2UInt32(byte[] value, int startIndex) => System.BitConverter.ToUInt32(value, startIndex);

			#endregion

			#region UInt32转字节数组

			/// <summary>
			/// 以字节数组的形式获取指定的 32 位无符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.UInt2Bytes(4000000000u); // 返回 4 字节数组
			/// </example>
			public static byte[] UInt2Bytes(uint value)
			{
				var buffer = new byte[4];
				UInt2Bytes(value, buffer, 0);
				return buffer;
			}

			/// <summary>
			/// 以字节数组的形式获取指定的 32 位无符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.UInt2Bytes(4000000000u, buffer);
			/// </example>
			public static void UInt2Bytes(uint value, byte[] buffer) => UInt2Bytes(value, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定的 32 位无符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.UInt2Bytes(4000000000u, buffer, 2);
			/// </example>
			public static void UInt2Bytes(uint value, byte[] buffer, int startIndex) => Int2Bytes((int)value, buffer, startIndex);

			#endregion

			#region 字节数组转Long

			/// <summary>
			/// 返回由字节数组中前八个字节转换来的 64 位有符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>由八个字节构成的 64 位有符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x7F }; // long.MaxValue
			/// long num = Utility.BitConverter.Bytes2Long(bytes); // 返回 9223372036854775807
			/// </example>
			public static long Bytes2Long(byte[] value) => System.BitConverter.ToInt64(value, 0);

			/// <summary>
			/// 返回由字节数组中指定位置的八个字节转换来的 64 位有符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <returns>由八个字节构成的 64 位有符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x7F };
			/// long num = Utility.BitConverter.Bytes2Long(bytes, 1); // 从索引1开始
			/// </example>
			public static long Bytes2Long(byte[] value, int startIndex) => System.BitConverter.ToInt64(value, startIndex);

			#endregion

			#region Long转字节数组

			/// <summary>
			/// 以字节数组的形式获取指定的 64 位有符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.Long2Bytes(1234567890123L); // 返回 8 字节数组
			/// </example>
			public static byte[] Long2Bytes(long value)
			{
				var buffer = new byte[8];
				Long2Bytes(value, buffer, 0);
				return buffer;
			}

			/// <summary>
			/// 以字节数组的形式获取指定的 64 位有符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Long2Bytes(1234567890123L, buffer);
			/// </example>
			public static void Long2Bytes(long value, byte[] buffer) => Long2Bytes(value, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定的 64 位有符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <example>
			/// byte[] buffer = new byte[16];
			/// Utility.BitConverter.Long2Bytes(1234567890123L, buffer, 4); // 从索引4开始写入
			/// </example>
			public static unsafe void Long2Bytes(long value, byte[] buffer, int startIndex)
			{
				if (buffer == null) throw new ArgumentNullException(nameof(buffer));
				if (startIndex < 0 || startIndex + 8 > buffer.Length) throw new ArgumentOutOfRangeException(nameof(startIndex));

				fixed (byte* valueRef = buffer)
				{
					*(long*)(valueRef + startIndex) = value;
				}
			}

			#endregion

			#region 字节数组转ULong

			/// <summary>
			/// 返回由字节数组中前八个字节转换来的 64 位无符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>由八个字节构成的 64 位无符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF }; // ulong.MaxValue
			/// ulong num = Utility.BitConverter.Bytes2ULong(bytes); // 返回 18446744073709551615
			/// </example>
			public static ulong Bytes2ULong(byte[] value) => System.BitConverter.ToUInt64(value, 0);

			/// <summary>
			/// 返回由字节数组中指定位置的八个字节转换来的 64 位无符号整数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <returns>由八个字节构成的 64 位无符号整数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };
			/// ulong num = Utility.BitConverter.Bytes2ULong(bytes, 1); // 从索引1开始
			/// </example>
			public static ulong Bytes2ULong(byte[] value, int startIndex) => System.BitConverter.ToUInt64(value, startIndex);

			#endregion

			#region ULong转字节数组

			/// <summary>
			/// 以字节数组的形式获取指定的 64 位无符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.ULong2Bytes(18446744073709551615UL); // 返回 8 字节数组
			/// </example>
			public static byte[] ULong2Bytes(ulong value)
			{
				var buffer = new byte[8];
				ULong2Bytes(value, buffer, 0);
				return buffer;
			}

			/// <summary>
			/// 以字节数组的形式获取指定的 64 位无符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <example>
			/// byte[] buffer = new byte[16];
			/// Utility.BitConverter.ULong2Bytes(18446744073709551615UL, buffer);
			/// </example>
			public static void ULong2Bytes(ulong value, byte[] buffer) => ULong2Bytes(value, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定的 64 位无符号整数值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <example>
			/// byte[] buffer = new byte[16];
			/// Utility.BitConverter.ULong2Bytes(18446744073709551615UL, buffer, 4); // 从索引4开始写入
			/// </example>
			public static void ULong2Bytes(ulong value, byte[] buffer, int startIndex) => Long2Bytes((long)value, buffer, startIndex);

			#endregion
		}
	}
}
