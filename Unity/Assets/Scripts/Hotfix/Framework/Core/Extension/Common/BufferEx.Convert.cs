using System;
using System.Text;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 字节数组相关的扩展方法：转换。
	/// 不使用共享静态缓冲，全部用局部 StringBuilder，保证扩展方法无状态且可并发调用。
	/// </summary>
	public static partial class BufferEx
	{
		/// <summary>
		/// 将字节数组转换为字符串
		/// </summary>
		/// <param name="bytes"></param>
		/// <returns></returns>
		public static string ToArrayString(this byte[] bytes)
		{
			var sb = new StringBuilder();
			foreach (var b in bytes)
			{
				sb.Append(b + " ");
			}

			return sb.ToString();
		}

		/// <summary>
		/// 将字节转换为十六进制字符串。
		/// </summary>
		/// <param name="b">要转换的字节。</param>
		/// <returns>表示字节的十六进制字符串。</returns>
		public static string ToHex(this byte b)
		{
			return b.ToString("X2");
		}

		/// <summary>
		/// 将字节数组转换为十六进制字符串。
		/// </summary>
		/// <param name="bytes">要转换的字节数组。</param>
		/// <returns>表示字节数组的十六进制字符串。</returns>
		public static string ToHex(this byte[] bytes)
		{
			var sb = new StringBuilder();
			foreach (var b in bytes)
			{
				sb.Append(b.ToString("X2"));
			}

			return sb.ToString();
		}

		/// <summary>
		/// 使用指定格式将字节数组转换为十六进制字符串。
		/// </summary>
		/// <param name="bytes">要转换的字节数组。</param>
		/// <param name="format">十六进制格式。</param>
		/// <returns>表示字节数组的十六进制字符串。</returns>
		public static string ToHex(this byte[] bytes, string format)
		{
			var sb = new StringBuilder();
			foreach (var b in bytes)
			{
				sb.Append(b.ToString(format));
			}

			return sb.ToString();
		}

		/// <summary>
		/// 将字节数组中指定范围的字节转换为十六进制字符串。
		/// </summary>
		/// <param name="bytes">要转换的字节数组。</param>
		/// <param name="offset">起始偏移量。</param>
		/// <param name="count">要转换的字节数。</param>
		/// <returns>表示指定范围内字节的十六进制字符串。</returns>
		/// <exception cref="ArgumentOutOfRangeException">起始偏移量为负、数量为负或范围越界。</exception>
		public static string ToHex(this byte[] bytes, int offset, int count)
		{
			if (offset < 0 || count < 0 || offset > bytes.Length || count > bytes.Length - offset)
			{
				throw new ArgumentOutOfRangeException(nameof(offset), "字节范围越界");
			}

			var sb = new StringBuilder(count * 2);
			for (var i = offset; i < offset + count; ++i)
			{
				sb.Append(bytes[i].ToString("X2"));
			}

			return sb.ToString();
		}

		/// <summary>
		/// 将字节数组转换为字符串，使用默认编码。
		/// </summary>
		/// <param name="bytes">要转换的字节数组。</param>
		/// <returns>转换后的字符串。</returns>
		public static string ToDefaultString(this byte[] bytes) => Encoding.Default.GetString(bytes);

		/// <summary>
		/// 将字节数组的一部分转换为字符串，使用默认编码。
		/// </summary>
		/// <param name="bytes">要转换的字节数组。</param>
		/// <param name="index">起始位置。</param>
		/// <param name="count">要转换的字节数。</param>
		/// <returns>转换后的字符串。</returns>
		public static string ToDefaultString(this byte[] bytes, int index, int count) => Encoding.Default.GetString(bytes, index, count);

		/// <summary>
		/// 将字节数组转换为字符串，使用UTF-8编码。
		/// </summary>
		/// <param name="bytes">要转换的字节数组。</param>
		/// <returns>转换后的字符串。</returns>
		public static string ToUtf8String(this byte[] bytes) => Encoding.UTF8.GetString(bytes);

		/// <summary>
		/// 将字节数组的一部分转换为字符串，使用UTF-8编码。
		/// </summary>
		/// <param name="bytes">要转换的字节数组。</param>
		/// <param name="index">起始位置。</param>
		/// <param name="count">要转换的字节数。</param>
		/// <returns>转换后的字符串。</returns>
		public static string ToUtf8String(this byte[] bytes, int index, int count) => Encoding.UTF8.GetString(bytes, index, count);
	}
}
