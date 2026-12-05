using System;
using System.Text;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	public static partial class Utility
	{
		/// <summary>
		/// 类型转换相关的实用函数：字符/字符串/布尔与字节数组相互转换。
		/// </summary>
		public static partial class BitConverter
		{
			#region 字节数组转字符

			/// <summary>
			/// 返回由字节数组中前两个字节转换来的 Unicode 字符。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>由两个字节构成的字符。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x41, 0x00 }; // 'A' 的 Unicode 编码
			/// char c = Utility.BitConverter.Bytes2Char(bytes); // 返回 'A'
			/// </example>
			public static char Bytes2Char(byte[] value) => System.BitConverter.ToChar(value, 0);

			/// <summary>
			/// 返回由字节数组中指定位置的两个字节转换来的 Unicode 字符。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <returns>由两个字节构成的字符。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0x41, 0x00 }; // 从索引1开始读取
			/// char c = Utility.BitConverter.Bytes2Char(bytes, 1); // 返回 'A'
			/// </example>
			public static char Bytes2Char(byte[] value, int startIndex) => System.BitConverter.ToChar(value, startIndex);

			#endregion

			#region 字符转字节数组

			/// <summary>
			/// 以字节数组的形式获取指定的 Unicode 字符值。
			/// </summary>
			/// <param name="value">要转换的字符。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.Char2Bytes('A'); // 返回 new byte[] { 0x41, 0x00 }
			/// </example>
			public static byte[] Char2Bytes(char value)
			{
				var buffer = new byte[2];
				Char2Bytes(value, buffer, 0);
				return buffer;
			}

			/// <summary>
			/// 以字节数组的形式获取指定的 Unicode 字符值。
			/// </summary>
			/// <param name="value">要转换的字符。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Char2Bytes('A', buffer); // buffer[0]=0x41, buffer[1]=0x00
			/// </example>
			public static void Char2Bytes(char value, byte[] buffer) => Char2Bytes(value, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定的 Unicode 字符值。
			/// </summary>
			/// <param name="value">要转换的字符。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Char2Bytes('A', buffer, 2); // 从索引2开始写入
			/// </example>
			public static void Char2Bytes(char value, byte[] buffer, int startIndex) => Short2Bytes((short)value, buffer, startIndex);

			#endregion

			#region 字节数组转字符串

			/// <summary>
			/// 返回由字节数组使用 UTF-8 编码转换成的字符串。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>转换后的字符串。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x48, 0x65, 0x6C, 0x6C, 0x6F }; // "Hello" 的 UTF-8 编码
			/// string str = Utility.BitConverter.Bytes2String(bytes); // 返回 "Hello"
			/// </example>
			public static string Bytes2String(byte[] value) => Bytes2String(value, Encoding.UTF8);

			/// <summary>
			/// 返回由字节数组使用指定编码转换成的字符串。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="encoding">要使用的编码。</param>
			/// <returns>转换后的字符串。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x48, 0x65, 0x6C, 0x6C, 0x6F };
			/// string str = Utility.BitConverter.Bytes2String(bytes, Encoding.ASCII); // 返回 "Hello"
			/// </example>
			public static string Bytes2String(byte[] value, Encoding encoding) => encoding.GetString(value);

			/// <summary>
			/// 返回由字节数组使用 UTF-8 编码转换成的字符串。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <param name="length">长度。</param>
			/// <returns>转换后的字符串。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0x48, 0x65, 0x6C, 0x6C, 0x6F };
			/// string str = Utility.BitConverter.Bytes2String(bytes, 1, 5); // 从索引1开始取5字节，返回 "Hello"
			/// </example>
			public static string Bytes2String(byte[] value, int startIndex, int length) => Bytes2String(value, startIndex, length, Encoding.UTF8);

			/// <summary>
			/// 返回由字节数组使用指定编码转换成的字符串。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <param name="length">长度。</param>
			/// <param name="encoding">要使用的编码。</param>
			/// <returns>转换后的字符串。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0x48, 0x65, 0x6C, 0x6C, 0x6F };
			/// string str = Utility.BitConverter.Bytes2String(bytes, 1, 5, Encoding.ASCII); // 返回 "Hello"
			/// </example>
			public static string Bytes2String(byte[] value, int startIndex, int length, Encoding encoding) => encoding.GetString(value, startIndex, length);

			#endregion

			#region 字符串转字节数组

			/// <summary>
			/// 以字节数组的形式获取 UTF-8 编码的字符串。
			/// </summary>
			/// <param name="value">要转换的字符串。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.String2Bytes("Hello"); // 返回 UTF-8 编码的字节数组
			/// </example>
			public static byte[] String2Bytes(string value) => String2Bytes(value, Encoding.UTF8);

			/// <summary>
			/// 以字节数组的形式获取 UTF-8 编码的字符串。
			/// </summary>
			/// <param name="value">要转换的字符串。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <returns>buffer 内实际填充了多少字节。</returns>
			/// <example>
			/// byte[] buffer = new byte[100];
			/// int count = Utility.BitConverter.String2Bytes("Hello", buffer); // 返回填充的字节数，这里为 5
			/// </example>
			public static int String2Bytes(string value, byte[] buffer) => String2Bytes(value, Encoding.UTF8, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取 UTF-8 编码的字符串。
			/// </summary>
			/// <param name="value">要转换的字符串。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <returns>buffer 内实际填充了多少字节。</returns>
			/// <example>
			/// byte[] buffer = new byte[100];
			/// int count = Utility.BitConverter.String2Bytes("Hello", buffer, 10); // 从索引10开始写入，返回填充的字节数，这里为 5
			/// </example>
			public static int String2Bytes(string value, byte[] buffer, int startIndex) => String2Bytes(value, Encoding.UTF8, buffer, startIndex);

			/// <summary>
			/// 以字节数组的形式获取指定编码的字符串。
			/// </summary>
			/// <param name="value">要转换的字符串。</param>
			/// <param name="encoding">要使用的编码。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.String2Bytes("Hello", Encoding.ASCII); // 返回 ASCII 编码的字节数组
			/// </example>
			public static byte[] String2Bytes(string value, Encoding encoding)
			{
				if (value    == null) throw new ArgumentNullException(nameof(value));
				if (encoding == null) throw new ArgumentNullException(nameof(encoding));

				return encoding.GetBytes(value);
			}

			/// <summary>
			/// 以字节数组的形式获取指定编码的字符串。
			/// </summary>
			/// <param name="value">要转换的字符串。</param>
			/// <param name="encoding">要使用的编码。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <returns>buffer 内实际填充了多少字节。</returns>
			/// <example>
			/// byte[] buffer = new byte[100];
			/// int count = Utility.BitConverter.String2Bytes("Hello", Encoding.ASCII, buffer);
			/// </example>
			public static int String2Bytes(string value, Encoding encoding, byte[] buffer) => String2Bytes(value, encoding, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定编码的字符串。
			/// </summary>
			/// <param name="value">要转换的字符串。</param>
			/// <param name="encoding">要使用的编码。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <returns>buffer 内实际填充了多少字节。</returns>
			/// <example>
			/// byte[] buffer = new byte[100];
			/// int count = Utility.BitConverter.String2Bytes("Hello", Encoding.ASCII, buffer, 10); // 从索引10开始写入
			/// </example>
			public static int String2Bytes(string value, Encoding encoding, byte[] buffer, int startIndex)
			{
				if (value    == null) throw new ArgumentNullException(nameof(value));
				if (encoding == null) throw new ArgumentNullException(nameof(encoding));

				return encoding.GetBytes(value, 0, value.Length, buffer, startIndex);
			}

			#endregion

			#region 字节数组转布尔值

			/// <summary>
			/// 返回由字节数组中首字节转换来的布尔值。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>如果 value 中的首字节非零，则为 true，否则为 false。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 1, 0, 1 };
			/// bool flag = Utility.BitConverter.Bytes2Bool(bytes); // 返回 true
			/// </example>
			public static bool Bytes2Bool(byte[] value) => System.BitConverter.ToBoolean(value, 0);

			/// <summary>
			/// 返回由字节数组中指定位置的一个字节转换来的布尔值。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <returns>如果 value 中指定位置的字节非零，则为 true，否则为 false。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0, 0, 1 };
			/// bool flag = Utility.BitConverter.Bytes2Bool(bytes, 2); // 返回 true
			/// </example>
			public static bool Bytes2Bool(byte[] value, int startIndex) => System.BitConverter.ToBoolean(value, startIndex);

			#endregion

			#region Bool转字节数组

			/// <summary>
			/// 以字节数组的形式获取指定的布尔值。
			/// </summary>
			/// <param name="value">要转换的布尔值。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.Bool2Bytes(true); // 返回 new byte[] { 1 }
			/// byte[] bytes2 = Utility.BitConverter.Bool2Bytes(false); // 返回 new byte[] { 0 }
			/// </example>
			public static byte[] Bool2Bytes(bool value)
			{
				var buffer = new byte[1];
				Bool2Bytes(value, buffer, 0);
				return buffer;
			}

			/// <summary>
			/// 以字节数组的形式获取指定的布尔值。
			/// </summary>
			/// <param name="value">要转换的布尔值。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Bool2Bytes(true, buffer); // buffer[0] = 1
			/// </example>
			public static void Bool2Bytes(bool value, byte[] buffer) => Bool2Bytes(value, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定的布尔值。
			/// </summary>
			/// <param name="value">要转换的布尔值。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Bool2Bytes(true, buffer, 5); // buffer[5] = 1
			/// </example>
			public static void Bool2Bytes(bool value, byte[] buffer, int startIndex)
			{
				if (buffer == null) throw new ArgumentNullException(nameof(buffer));
				if (startIndex < 0 || startIndex + 1 > buffer.Length) throw new ArgumentOutOfRangeException(nameof(startIndex));
				buffer[startIndex] = value ? (byte)1 : (byte)0;
			}

			#endregion
		}
	}
}
