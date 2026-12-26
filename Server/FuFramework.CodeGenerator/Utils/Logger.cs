using Microsoft.CodeAnalysis;

// ReSharper disable once CheckNamespace
namespace FuFramework.CodeGenerator.Utils;

/// <summary>
/// 把代理生成失败的原因交给编译器显示。
/// </summary>
public static class Logger
{
	/// <summary>
	/// 报告一条会阻止编译通过的代理生成错误。
	/// </summary>
	/// <param name="context">当前编译器的诊断接收方。</param>
	/// <param name="msg">包含出错方法及失败原因的说明。</param>
	public static void LogError(this GeneratorExecutionContext context, string msg)
	{
		var diagnostic = new DiagnosticDescriptor("Error",
														 "代理生成失败",
														 "{0}",
														 "CodeGenerator",
														 DiagnosticSeverity.Error,
														 true);
		context.ReportDiagnostic(Diagnostic.Create(diagnostic, Location.None, msg));
	}
}
