// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	public static partial class Utility
	{
		/// <summary>
		/// 类型转换相关的实用函数：浮点型与字节数组相互转换。
		/// </summary>
		public static partial class BitConverter
		{
			#region 字节数组转Float

			/// <summary>
			/// 返回由字节数组中前四个字节转换来的单精度浮点数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>由四个字节构成的单精度浮点数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0x00, 0x80, 0x41 }; // 小端序 16.0f
			/// float num = Utility.BitConverter.Bytes2Float(bytes); // 返回 16.0f
			/// </example>
			public static float Bytes2Float(byte[] value) => System.BitConverter.ToSingle(value, 0);

			/// <summary>
			/// 返回由字节数组中指定位置的四个字节转换来的单精度浮点数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <returns>由四个字节构成的单精度浮点数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0x00, 0x00, 0x80, 0x41 };
			/// float num = Utility.BitConverter.Bytes2Float(bytes, 1); // 从索引1开始
			/// </example>
			public static float Bytes2Float(byte[] value, int startIndex) => System.BitConverter.ToSingle(value, startIndex);

			#endregion

			#region Float转字节数组

			/// <summary>
			/// 以字节数组的形式获取指定的单精度浮点值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.Float2Bytes(3.14f); // 返回 4 字节数组
			/// </example>
			public static unsafe byte[] Float2Bytes(float value)
			{
				var buffer = new byte[4];
				Int2Bytes(*(int*)&value, buffer, 0);
				return buffer;
			}

			/// <summary>
			/// 以字节数组的形式获取指定的单精度浮点值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Float2Bytes(3.14f, buffer);
			/// </example>
			public static void Float2Bytes(float value, byte[] buffer) => Float2Bytes(value, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定的单精度浮点值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <example>
			/// byte[] buffer = new byte[10];
			/// Utility.BitConverter.Float2Bytes(3.14f, buffer, 2); // 从索引2开始写入
			/// </example>
			public static unsafe void Float2Bytes(float value, byte[] buffer, int startIndex) => Int2Bytes(*(int*)&value, buffer, startIndex);

			#endregion

			#region 字节数组转Double

			/// <summary>
			/// 返回由字节数组中前八个字节转换来的双精度浮点数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <returns>由八个字节构成的双精度浮点数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x30, 0x40 }; // 16.0
			/// double num = Utility.BitConverter.Bytes2Double(bytes); // 返回 16.0
			/// </example>
			public static double Bytes2Double(byte[] value) => System.BitConverter.ToDouble(value, 0);

			/// <summary>
			/// 返回由字节数组中指定位置的八个字节转换来的双精度浮点数。
			/// </summary>
			/// <param name="value">字节数组。</param>
			/// <param name="startIndex">value 内的起始位置。</param>
			/// <returns>由八个字节构成的双精度浮点数。</returns>
			/// <example>
			/// byte[] bytes = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x30, 0x40, 0x00 };
			/// double num = Utility.BitConverter.Bytes2Double(bytes, 1); // 从索引1开始，返回 16.0
			/// </example>
			public static double Bytes2Double(byte[] value, int startIndex) => System.BitConverter.ToDouble(value, startIndex);

			#endregion

			#region Double转字节数组

			/// <summary>
			/// 以字节数组的形式获取指定的双精度浮点值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <returns>用于存放结果的字节数组。</returns>
			/// <example>
			/// byte[] bytes = Utility.BitConverter.Double2Bytes(3.14159); // 返回 8 字节数组
			/// </example>
			public static unsafe byte[] Double2Bytes(double value)
			{
				var buffer = new byte[8];
				Long2Bytes(*(long*)&value, buffer, 0);
				return buffer;
			}

			/// <summary>
			/// 以字节数组的形式获取指定的双精度浮点值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <example>
			/// byte[] buffer = new byte[16];
			/// Utility.BitConverter.Double2Bytes(3.14159, buffer);
			/// </example>
			public static void Double2Bytes(double value, byte[] buffer) => Double2Bytes(value, buffer, 0);

			/// <summary>
			/// 以字节数组的形式获取指定的双精度浮点值。
			/// </summary>
			/// <param name="value">要转换的数字。</param>
			/// <param name="buffer">用于存放结果的字节数组。</param>
			/// <param name="startIndex">buffer 内的起始位置。</param>
			/// <example>
			/// byte[] buffer = new byte[16];
			/// Utility.BitConverter.Double2Bytes(3.14159, buffer, 4); // 从索引4开始写入
			/// </example>
			public static unsafe void Double2Bytes(double value, byte[] buffer, int startIndex) => Long2Bytes(*(long*)&value, buffer, startIndex);

			#endregion
		}
	}
}
