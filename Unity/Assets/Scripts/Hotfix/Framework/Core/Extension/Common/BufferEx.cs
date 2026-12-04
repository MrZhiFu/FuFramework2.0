// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 字节数组相关的扩展方法。
	/// 功能：
	///     1. 字节数组的读写操作。
	///     2. 字节数组的转换操作。
	/// 说明：读写与转换分别拆分在 BufferEx.Write.cs / BufferEx.Read.cs / BufferEx.Convert.cs。
	/// </summary>
	public static partial class BufferEx
	{
		/// <summary>
		/// 整型的大小
		/// </summary>
		public const int INT_SIZE = sizeof(int);

		/// <summary>
		/// 无符号整型的大小
		/// </summary>
		public const int U_INT_SIZE = sizeof(uint);

		/// <summary>
		/// 短整型的大小
		/// </summary>
		public const int SHORT_SIZE = sizeof(short);

		/// <summary>
		/// 无符号短整型的大小
		/// </summary>
		public const int U_SHORT_SIZE = sizeof(ushort);

		/// <summary>
		/// 长整型的大小
		/// </summary>
		public const int LONG_SIZE = sizeof(long);

		/// <summary>
		/// 单精度浮点数的大小
		/// </summary>
		public const int FLOAT_SIZE = sizeof(float);

		/// <summary>
		/// 双精度浮点数的大小
		/// </summary>
		public const int DOUBLE_SIZE = sizeof(double);

		/// <summary>
		/// 字节的大小
		/// </summary>
		public const int BYTE_SIZE = sizeof(byte);

		/// <summary>
		/// 有符号字节的大小
		/// </summary>
		public const int SBYTE_SIZE = sizeof(sbyte);

		/// <summary>
		/// 布尔值的大小
		/// </summary>
		public const int BOOL_SIZE = sizeof(bool);
	}
}
