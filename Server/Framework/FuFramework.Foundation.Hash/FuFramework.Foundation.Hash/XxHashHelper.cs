using System;
using System.Text;
using Standart.Hash.xxHash;

// ReSharper disable once CheckNamespace
namespace FuFramework.Foundation.Hash;

/// <summary>
/// xxHash 哈希算法工具类。
/// 提供32位、64位和128位哈希值计算功能。
/// xxHash是一种非加密型哈希算法，专注于高性能和高质量的哈希计算。
/// </summary>
public static class XxHashHelper
{
	/// <summary>
	/// 计算给定字节数组的32位哈希值。
	/// </summary>
	/// <param name="buffer">要计算哈希值的字节数组</param>
	/// <returns>用 64 位无符号整数承载的 32 位结果。</returns>
	public static ulong Hash32(byte[] buffer)
	{
		return xxHash32.ComputeHash(buffer);
	}

	/// <summary>
	/// 计算给定文本的32位哈希值。
	/// 沿用 xxHash 库的字符串编码约定。
	/// </summary>
	/// <param name="text">要计算哈希值的文本</param>
	/// <returns>32位无符号整数形式的哈希值</returns>
	public static uint Hash32(string text)
	{
		return xxHash32.ComputeHash(text);
	}

	/// <summary>
	/// 计算给定类型的32位哈希值。
	/// 使用类型全名的 UTF-8 字节，保持已有标识不变。
	/// </summary>
	/// <param name="type">要计算哈希值的类型</param>
	/// <returns>32位无符号整数形式的哈希值</returns>
	public static uint Hash32(Type type)
	{
		return (uint)Hash32(Encoding.UTF8.GetBytes(type.FullName));
	}

	/// <summary>
	/// 计算给定泛型类型参数的32位哈希值。
	/// 使用类型全名的 UTF-8 字节，保持已有标识不变。
	/// </summary>
	/// <typeparam name="T">要计算哈希值的泛型类型参数</typeparam>
	/// <returns>32位无符号整数形式的哈希值</returns>
	public static uint Hash32<T>()
	{
		return Hash32(typeof(T));
	}

	/// <summary>
	/// 计算给定字节数组的64位哈希值。
	/// </summary>
	/// <param name="buffer">要计算哈希值的字节数组</param>
	/// <returns>64位无符号整数形式的哈希值</returns>
	public static ulong Hash64(byte[] buffer)
	{
		return xxHash64.ComputeHash(buffer, 0uL);
	}

	/// <summary>
	/// 计算给定文本的64位哈希值。
	/// 沿用 xxHash 库的字符串编码约定。
	/// </summary>
	/// <param name="text">要计算哈希值的文本</param>
	/// <returns>64位无符号整数形式的哈希值</returns>
	public static ulong Hash64(string text)
	{
		return xxHash64.ComputeHash(text);
	}

	/// <summary>
	/// 计算给定类型的64位哈希值。
	/// 使用类型全名的 UTF-8 字节，保持已有标识不变。
	/// </summary>
	/// <param name="type">要计算哈希值的类型</param>
	/// <returns>64位无符号整数形式的哈希值</returns>
	public static ulong Hash64(Type type)
	{
		return Hash64(Encoding.UTF8.GetBytes(type.FullName));
	}

	/// <summary>
	/// 计算给定泛型类型参数的64位哈希值。
	/// 使用类型全名的 UTF-8 字节，保持已有标识不变。
	/// </summary>
	/// <typeparam name="T">要计算哈希值的泛型类型参数</typeparam>
	/// <returns>64位无符号整数形式的哈希值</returns>
	public static ulong Hash64<T>()
	{
		return Hash64(typeof(T));
	}

	/// <summary>
	/// 计算给定字节数组的128位哈希值。
	/// 使用数组的全部长度进行计算。
	/// </summary>
	/// <param name="buffer">要计算哈希值的字节数组</param>
	/// <returns>128位无符号整数形式的哈希值</returns>
	public static uint128 Hash128(byte[] buffer)
	{
		return xxHash128.ComputeHash(buffer, buffer.Length, 0uL);
	}

	/// <summary>
	/// 判断128位哈希值是否为默认值(全0)。
	/// </summary>
	/// <param name="self">要判断的128位哈希值</param>
	/// <returns>如果高64位和低64位都为0则返回true，否则返回false</returns>
	public static bool IsDefault(uint128 self)
	{
		if (self.high64 == 0L)
		{
			return self.low64 == 0;
		}
		return false;
	}

	/// <summary>
	/// 计算给定字节数组的128位哈希值。
	/// 使用指定的长度进行计算。
	/// </summary>
	/// <param name="buffer">要计算哈希值的字节数组</param>
	/// <param name="length">要参与计算的字节长度</param>
	/// <returns>128位无符号整数形式的哈希值</returns>
	public static uint128 Hash128(byte[] buffer, int length)
	{
		return xxHash128.ComputeHash(buffer, length, 0uL);
	}

	/// <summary>
	/// 计算给定文本的128位哈希值。
	/// 沿用 xxHash 库的字符串编码约定。
	/// </summary>
	/// <param name="text">要计算哈希值的文本</param>
	/// <returns>128位无符号整数形式的哈希值</returns>
	public static uint128 Hash128(string text)
	{
		return xxHash128.ComputeHash(text, 0uL);
	}
}
