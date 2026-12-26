using System;
using System.Text;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 将字节数组转换为十六进制或指定编码的文本。
/// </summary>
public static partial class ByteExtension
{
	/// <summary>
	/// 将字节转换为16进制字符串。
	/// </summary>
	/// <param name="b">要转换的字节。</param>
	/// <returns>16进制字符串。</returns>
	public static string ToHex(this byte b)
	{
		return b.ToString("X2");
	}

	/// <summary>
	/// 将字节数组转换为字符串，每个字节之间用空格分隔。
	/// </summary>
	/// <param name="bytes">要转换的字节数组。</param>
	/// <returns>字符串表示形式。</returns>
	public static string ToArrayString(this byte[] bytes)
	{
		var stringBuilder = new StringBuilder();
		foreach (var b in bytes)
		{
			stringBuilder.Append(b).Append(' ');
		}
		return stringBuilder.ToString();
	}

	/// <summary>
	/// 将字节数组转换为16进制字符串。
	/// </summary>
	/// <param name="bytes">要转换的字节数组。</param>
	/// <returns>16进制字符串。</returns>
	public static string ToHex(this byte[] bytes)
	{
		return Convert.ToHexString(bytes);
	}

	/// <summary>
	/// 将字节数组转换为指定格式的字符串。
	/// </summary>
	/// <param name="bytes">要转换的字节数组。</param>
	/// <param name="format">格式化字符串。</param>
	/// <returns>格式化后的字符串。</returns>
	public static string ToHex(this byte[] bytes, string format)
	{
		var stringBuilder = new StringBuilder();
		foreach (var b in bytes)
		{
			stringBuilder.Append(b.ToString(format));
		}
		return stringBuilder.ToString();
	}

	/// <summary>
	/// 将字节数组的指定范围转换为16进制字符串。
	/// </summary>
	/// <param name="bytes">要转换的字节数组。</param>
	/// <param name="offset">起始偏移量。</param>
	/// <param name="count">要转换的字节数。</param>
	/// <returns>16进制字符串。</returns>
	public static string ToHex(this byte[] bytes, int offset, int count)
	{
		return Convert.ToHexString(bytes, offset, count);
	}

	/// <summary>
	/// 将字节数组转换为默认编码的字符串。
	/// </summary>
	/// <param name="bytes">要转换的字节数组。</param>
	/// <returns>字符串。</returns>
	public static string ToDefaultString(this byte[] bytes)
	{
		return Encoding.Default.GetString(bytes);
	}

	/// <summary>
	/// 将字节数组的指定范围转换为默认编码的字符串。
	/// </summary>
	/// <param name="bytes">要转换的字节数组。</param>
	/// <param name="index">起始偏移量。</param>
	/// <param name="count">要转换的字节数。</param>
	/// <returns>字符串。</returns>
	public static string ToDefaultString(this byte[] bytes, int index, int count)
	{
		return Encoding.Default.GetString(bytes, index, count);
	}

	/// <summary>
	/// 将字节数组转换为UTF8编码的字符串。
	/// </summary>
	/// <param name="bytes">要转换的字节数组。</param>
	/// <returns>UTF8编码的字符串。</returns>
	public static string ToUtf8String(this byte[] bytes)
	{
		return Encoding.UTF8.GetString(bytes);
	}

	/// <summary>
	/// 将字节数组的指定范围转换为UTF8编码的字符串。
	/// </summary>
	/// <param name="bytes">要转换的字节数组。</param>
	/// <param name="index">起始偏移量。</param>
	/// <param name="count">要转换的字节数。</param>
	/// <returns>UTF8编码的字符串。</returns>
	public static string ToUtf8String(this byte[] bytes, int index, int count)
	{
		return Encoding.UTF8.GetString(bytes, index, count);
	}
}
