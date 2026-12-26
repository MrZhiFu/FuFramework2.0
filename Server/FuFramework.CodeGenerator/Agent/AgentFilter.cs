using System.Collections.Generic;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// ReSharper disable once CheckNamespace
namespace FuFramework.CodeGenerator.Agent;

/// <summary>
/// 从编译器遍历的语法节点中收集组件代理及其分部声明。
/// </summary>
public class AgentFilter : ISyntaxReceiver
{
	/// <summary>
	/// 记录已经找到代理基类的类名，用于识别其他分部。
	/// </summary>
	private readonly HashSet<string> m_agentNames = new();

	/// <summary>
	/// 暂存未直接声明代理基类的分部，等待类名匹配。
	/// </summary>
	private readonly List<ClassDeclarationSyntax> m_partialList = new();

	/// <summary>
	/// 按发现顺序收集、交给生成器处理的代理声明。
	/// </summary>
	public List<ClassDeclarationSyntax> AgentList { get; } = new();

	/// <summary>
	/// 区分代理声明和需要稍后匹配的分部声明。
	/// </summary>
	/// <param name="syntaxNode">编译器当前访问的语法节点。</param>
	public void OnVisitSyntaxNode(SyntaxNode syntaxNode)
	{
		if (syntaxNode is not ClassDeclarationSyntax syntax)
		{
			return;
		}

		if (IsCompAgent(syntax))
		{
			AgentList.Add(syntax);
			m_agentNames.Add(syntax.Identifier.Text);
		}
		else if (syntax.Modifiers.Any(SyntaxKind.PartialKeyword))
		{
			m_partialList.Add(syntax);
		}
	}

	/// <summary>
	/// 把同名代理的其他分部合入生成列表，再清除候选项。
	/// </summary>
	public void ClearPartialList()
	{
		foreach (var p in m_partialList)
		{
			if (m_agentNames.Contains(p.Identifier.Text))
			{
				AgentList.Add(p);
			}
		}

		m_partialList.Clear();
	}

	/// <summary>
	/// 检查类声明中是否直接写出了支持的代理基类。
	/// </summary>
	/// <param name="source">待检查的类声明。</param>
	/// <returns>基类列表包含任一支持的代理类型名称时返回真。</returns>
	private static bool IsCompAgent(ClassDeclarationSyntax source)
	{
		if (source.BaseList == null)
		{
			return false;
		}

		foreach (var baseType in source.BaseList.Types)
		{
			var baseName = baseType.ToString();
			if (baseName.Contains("StateComponentAgent") || baseName.Contains("FuncComponentAgent") ||
				baseName.Contains("QueryComponentAgent") || baseName.Contains("BaseComponentAgent"))
			{
				return true;
			}
		}

		return false;
	}
}
