using System.Collections.Generic;
using System.Threading.Tasks;
using FuFramework.CodeGenerator.Utils;
using FuFramework.Core.Abstractions.Attribute;
using FuFramework.Utility.Setting;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// ReSharper disable once CheckNamespace
namespace FuFramework.CodeGenerator.Agent;

/// <summary>
/// 在编译时根据服务特性生成组件的串行代理。
/// </summary>
[Generator]
public class AgentGenerator : ISourceGenerator
{
	/// <summary>
	/// 加载生成代理需要的依赖并收集组件声明。
	/// </summary>
	/// <param name="context">编译器提供的生成上下文。</param>
	public void Initialize(GeneratorInitializationContext context)
	{
		ResLoader.LoadDll();
		context.RegisterForSyntaxNotifications(() => new AgentFilter());
	}

	/// <summary>
	/// 读取方法的特性与返回类型，为每个代理生成转发代码。
	/// </summary>
	/// <param name="context">编译器提供的生成上下文。</param>
	public void Execute(GeneratorExecutionContext context)
	{
		if (context.SyntaxReceiver is not AgentFilter receiver) return;

		receiver.ClearPartialList();
		var partialClassCount = new Dictionary<string, int>();
		foreach (var agent in receiver.AgentList)
		{
			var fullName = agent.GetFullName();
			var info = CreateAgentInfo(agent, fullName);
			var fileName = GetFileName(info, partialClassCount);
			var model = context.Compilation.GetSemanticModel(agent.SyntaxTree);
			foreach (var member in agent.Members)
			{
				if (member is not MethodDeclarationSyntax method) continue;
				if (method.Identifier.Text is "Active" or "Inactive" || method.Modifiers.Any(SyntaxKind.StaticKeyword)) continue;

				var item = ReadMethod(context, model, method, fullName);
				if (item != null) info.Methods.Add(item);
			}

			context.AddSource(fileName, AgentTemplate.Run(info));
		}
	}

	/// <summary>
	/// 为生成的代理保留源文件引用，并引入原组件所在的命名空间。
	/// </summary>
	/// <param name="agent">原组件代理声明。</param>
	/// <param name="fullName">含命名空间的组件代理名称。</param>
	/// <returns>尚未收集服务方法的代理类信息。</returns>
	private static AgentInfo CreateAgentInfo(ClassDeclarationSyntax agent, string fullName)
	{
		var info = new AgentInfo
		{
			Super   = agent.Identifier.Text,
			Name    = agent.Identifier.Text + GlobalConst.WrapperNameSuffix,
			Space   = GlobalConst.HotfixNameSpaceNamePrefix + GlobalConst.WrapperNameSuffix + ".Agent",
			Partial = agent.Modifiers.Any(SyntaxKind.PartialKeyword) ? "partial" : string.Empty
		};

		foreach (var element in agent.SyntaxTree.GetCompilationUnitRoot().Usings)
		{
			info.UsingSpaces.Add(element.Name.ToString());
		}

		info.UsingSpaces.Add(Tools.GetNameSpace(fullName));
		return info;
	}

	/// <summary>
	/// 给同一代理的每个分部编号，避免重复添加同名生成文件。
	/// </summary>
	/// <param name="info">目标代理的类名和分部标记。</param>
	/// <param name="counts">本次编译中各代理已生成的分部数。</param>
	/// <returns>传给编译器的唯一文件名。</returns>
	private static string GetFileName(AgentInfo info, Dictionary<string, int> counts)
	{
		if (info.Partial.Length == 0) return $"{info.Name}.gen.cs";

		counts.TryGetValue(info.Name, out var count);
		counts[info.Name] = count + 1;
		return $"{info.Name}{count}.gen.cs";
	}

	/// <summary>
	/// 提取转发所需的方法签名和参数，跳过不需要代理的成员。
	/// </summary>
	/// <param name="context">用于报告无效声明的生成上下文。</param>
	/// <param name="model">源文件的语义模型。</param>
	/// <param name="method">待分析的实例方法。</param>
	/// <param name="className">诊断消息中的完整类名。</param>
	/// <returns>模板所需的转发信息，不生成时返回空。</returns>
	private static MthInfo ReadMethod(GeneratorExecutionContext context, SemanticModel model, MethodDeclarationSyntax method, string className)
	{
		var returnType = model.GetTypeInfo(method.ReturnType).Type;
		var item = new MthInfo
		{
			Name        = method.Identifier.Text,
			IsVirtual   = method.Modifiers.Any(SyntaxKind.VirtualKeyword),
			IsPublic    = method.Modifiers.Any(SyntaxKind.PublicKeyword),
			IsAsync     = method.Modifiers.Any(SyntaxKind.AsyncKeyword),
			ReturnType  = method.ReturnType.ToString(),
			IsValueTask = returnType?.Name == nameof(ValueTask),
			HasResult   = returnType is INamedTypeSymbol { IsGenericType: true }
		};

		foreach (var modifier in method.Modifiers)
		{
			item.Modify += modifier.IsKind(SyntaxKind.VirtualKeyword) ? "override " : modifier.Text + " ";
		}

		var name = $"{className}.{item.Name}";
		ReadAttributes(context, model, method, item, name);
		if (!ShouldGenerate(context, item, name, returnType?.Name == nameof(Task))) return null;

		if (item.IsValueTask && !item.IsAsync && !item.Discard)
		{
			item.Modify += "async ";
			item.IsAsync = true;
		}

		item.ParamDeclare = method.ParameterList.ToString();
		item.Constraint = method.ConstraintClauses.ToString();
		item.Typeparams = method.TypeParameterList?.ToString();
		foreach (var parameter in method.ParameterList.Parameters)
		{
			item.Params.Add(parameter.Identifier.Text);
		}

		return item;
	}

	/// <summary>
	/// 逐个解析方法特性，同一组方括号内的标记均参与调度判断。
	/// </summary>
	/// <param name="context">用于报告无效超时值的生成上下文。</param>
	/// <param name="model">解析特性类型和常量值的语义模型。</param>
	/// <param name="method">读取特性的源方法。</param>
	/// <param name="item">接收调度标记和超时时间的方法信息。</param>
	/// <param name="name">用于定位错误的完整方法名。</param>
	private static void ReadAttributes(GeneratorExecutionContext context, SemanticModel model, MethodDeclarationSyntax method, MthInfo item, string name)
	{
		foreach (var group in method.AttributeLists)
		{
			foreach (var attribute in group.Attributes)
			{
				switch (model.GetTypeInfo(attribute).Type?.Name)
				{
					case nameof(ServiceAttribute):
						item.IsApi = true;
						break;
					case nameof(DiscardAttribute):
						item.Discard = true;
						item.Modify = item.Modify.Replace("async ", "");
						item.IsAsync = false;
						break;
					case nameof(TimeOutAttribute):
						var argument = attribute.ArgumentList is { Arguments.Count: > 0 } args ? args.Arguments[0].Expression : null;
						if (argument == null || model.GetConstantValue(argument) is not { HasValue: true, Value: int timeout })
						{
							context.LogError($"{name} 的超时时间必须是整数毫秒常量");
							continue;
						}

						item.HasTimeout = true;
						item.TimeOut = timeout;
						break;
					case nameof(ThreadSafeAttribute):
						item.IsThreadSafe = true;
						break;
				}
			}
		}
	}

	/// <summary>
	/// 校验超时、线程安全和返回类型的组合，决定是否需要重写源方法。
	/// </summary>
	/// <param name="context">用于报告声明错误的生成上下文。</param>
	/// <param name="item">包含修饰符和服务特性的方法信息。</param>
	/// <param name="name">用于定位错误的完整方法名。</param>
	/// <param name="isTask">返回类型是否为 Task 或其泛型版本。</param>
	/// <returns>需要由代理重写并转发时返回真。</returns>
	private static bool ShouldGenerate(GeneratorExecutionContext context, MthInfo item, string name, bool isTask)
	{
		if (item.IsThreadSafe && item.HasTimeout)
		{
			context.LogError($"{name} 无法为标记【ThreadSafe】的函数指定超时时间");
		}
		if (!item.IsApi && !item.Discard && item.HasTimeout)
		{
			context.LogError($"{name}【TimeOut】注解只能配合【Service】或【Discard】使用");
		}

		if (!item.Discard && (!item.IsApi || item.IsThreadSafe)) return false;

		if (item.IsApi && !item.IsThreadSafe && !item.IsValueTask && !isTask)
		{
			context.LogError($"{name} 非【ThreadSafe】的服务接口只能是异步函数");
		}
		if (!item.IsVirtual)
		{
			context.LogError($"{name} 需要代理转发的方法必须声明为 virtual");
			return false;
		}
		if (item.Discard && (item.HasResult || (!item.IsValueTask && !isTask)))
		{
			context.LogError($"{name} 只有返回非泛型 Task 或 ValueTask 的方法才能添加【Discard】注解");
		}

		return true;
	}
}
