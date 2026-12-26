using System.Linq.Expressions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Extensions;

/// <summary>
/// 表达式访问器的自定义实现。
/// </summary>
public class ExpressionVisitorCustom : ExpressionVisitor
{
	/// <summary>
	/// 只有右侧条件的根参数需要替换，子表达式声明的参数保持原样。
	/// </summary>
	private readonly ParameterExpression m_source;

	/// <summary>
	/// 合并后两个条件共用的参数。
	/// </summary>
	public ParameterExpression Parameter { get; }

	/// <summary>
	/// 初始化 <see cref="T:FuFramework.Utility.Extensions.ExpressionVisitorCustom" /> 类的新实例。
	/// </summary>
	/// <param name="source">需要替换的原始参数。</param>
	/// <param name="param">两个条件共用的参数。</param>
	public ExpressionVisitorCustom(ParameterExpression source, ParameterExpression param)
	{
		m_source  = source;
		Parameter = param;
	}

	/// <summary>
	/// 访问参数表达式。
	/// </summary>
	/// <param name="node">要访问的参数表达式。</param>
	/// <returns>返回访问后的表达式。</returns>
	protected override Expression VisitParameter(ParameterExpression node)
	{
		return ReferenceEquals(node, m_source) ? Parameter : node;
	}
}
