using System.Collections.Generic;
using System.Text;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Config;

/// <summary>
/// 提供字符串处理的静态方法。
/// </summary>
public static class StringUtil
{
	/// <summary>
	/// 将公开字段和属性按声明的名称输出，供检查配置内容。
	/// </summary>
	/// <param name="o">要转换的对象。</param>
	/// <returns>对象的字符串表示形式。</returns>
	public static string ToStr(object o)
	{
		return ToStr(o, new StringBuilder());
	}

	/// <summary>
	/// 在现有文本后追加对象的公开字段和属性，每项末尾保留逗号。
	/// </summary>
	/// <param name="o">要转换的对象。</param>
	/// <param name="sb">用于构建字符串的StringBuilder。</param>
	/// <returns>包含原有前缀及新追加成员值的完整文本。</returns>
	public static string ToStr(object o, StringBuilder sb)
	{
		var type = o.GetType();
		foreach (var field in type.GetFields())
		{
			sb.Append($"{field.Name} = {field.GetValue(o)},");
		}

		foreach (var property in type.GetProperties())
		{
			sb.Append($"{property.Name} = {property.GetValue(o)},");
		}

		return sb.ToString();
	}

	/// <summary>
	/// 将数组转换为字符串表示形式。
	/// </summary>
	/// <param name="arr">要转换的数组。</param>
	/// <typeparam name="T">数组元素的类型。</typeparam>
	/// <returns>数组的字符串表示形式。</returns>
	public static string ArrayToString<T>(T[] arr)
	{
		return "[" + string.Join(",", arr) + "]";
	}

	/// <summary>
	/// 将集合转换为字符串表示形式。
	/// </summary>
	/// <param name="arr">要转换的集合。</param>
	/// <typeparam name="T">集合元素的类型。</typeparam>
	/// <returns>集合的字符串表示形式。</returns>
	public static string CollectionToString<T>(IEnumerable<T> arr)
	{
		return "[" + string.Join(",", arr) + "]";
	}

	/// <summary>
	/// 将字典转换为字符串表示形式。
	/// </summary>
	/// <param name="dic">要转换的字典。</param>
	/// <typeparam name="TK">字典键的类型。</typeparam>
	/// <typeparam name="TV">字典值的类型。</typeparam>
	/// <returns>字典的字符串表示形式。</returns>
	public static string CollectionToString<TK, TV>(IDictionary<TK, TV> dic)
	{
		var builder = new StringBuilder().Append('{');
		foreach (var item in dic)
		{
			if (builder.Length > 1) builder.Append(',');
			builder.Append(item.Key).Append(':').Append(item.Value);
		}

		return builder.Append('}').ToString();
	}
}
