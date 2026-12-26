using System.Collections.Generic;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// ReSharper disable once CheckNamespace
namespace FuFramework.CodeGenerator.Utils;

/// <summary>
/// 组合代理的命名空间、外层类与类名，供生成器定位源类型。
/// </summary>
public static class ClassDeclarationSyntaxExt
{
	/// <summary>
	/// 区分外层类与嵌套类的分隔符。
	/// </summary>
	public const string NESTED_CLASS_DELIMITER = "+";

	/// <summary>
	/// 区分命名空间与最外层类名的分隔符。
	/// </summary>
	public const string NAMESPACE_CLASS_DELIMITER = ".";

	/// <summary>
	/// 对文件范围和块范围的命名空间使用相同的完整类型名格式。
	/// </summary>
	/// <param name="source">要定位的类声明。</param>
	/// <returns>包含命名空间的类型名，嵌套类从外到内以加号连接。</returns>
	public static string GetFullName(this ClassDeclarationSyntax source)
	{
		var parent = source.Parent;
		var types = new Stack<string>();
		types.Push(source.Identifier.Text);
		while (parent is ClassDeclarationSyntax outer)
		{
			types.Push(outer.Identifier.Text);
			parent = outer.Parent;
		}

		var name = string.Join(NESTED_CLASS_DELIMITER, types);
		return parent is BaseNamespaceDeclarationSyntax space ? space.Name + NAMESPACE_CLASS_DELIMITER + name : name;
	}

	/// <summary>
	/// 保持旧调用方使用的完整类型名格式。
	/// </summary>
	/// <param name="source">要定位的类声明。</param>
	/// <returns>包含外层类和当前类名的完整类型名。</returns>
	public static string GetNameSpace(this ClassDeclarationSyntax source) => source.GetFullName();
}
