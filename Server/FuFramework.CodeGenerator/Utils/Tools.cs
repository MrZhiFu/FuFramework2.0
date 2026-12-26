using System;

// ReSharper disable once CheckNamespace
namespace FuFramework.CodeGenerator.Utils;

/// <summary>
/// 整理生成源码需要的类型名称和签名文本。
/// </summary>
public static class Tools
{
	/// <summary>
	/// 从完整类型名中取出生成文件需要引用的命名空间。
	/// </summary>
	/// <param name="fullName">以点分隔命名空间和类名的完整名称。</param>
	/// <returns>最后一个点之前的文本，找不到点时返回原值。</returns>
	public static string GetNameSpace(string fullName)
	{
		if (string.IsNullOrEmpty(fullName))
		{
			return fullName;
		}

		var i = fullName.LastIndexOf('.');
		if (i < 0)
		{
			return fullName;
		}

		return fullName.Substring(0, i);
	}

	/// <summary>
	/// 移除签名中的空格、制表符及换行符。
	/// </summary>
	/// <param name="str">含排版空白的源文本。</param>
	/// <returns>按原顺序拼接的非空白字符。</returns>
	public static string RemoveWhitespace(this string str)
	{
		return string.Join("", str.Split(default(string[]), StringSplitOptions.RemoveEmptyEntries));
	}
}
