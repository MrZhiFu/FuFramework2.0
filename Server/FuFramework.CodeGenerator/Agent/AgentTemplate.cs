using System.Text;

// ReSharper disable once CheckNamespace
namespace FuFramework.CodeGenerator.Agent;

/// <summary>
/// 根据队列约定生成组件代理源码。
/// </summary>
public static class AgentTemplate
{
	/// <summary>
	/// 生成同链直接调用和跨链排队调用的代码。
	/// </summary>
	/// <param name="info">组件方法与命名空间信息。</param>
	/// <returns>可直接添加到编译结果中的代理源码。</returns>
	public static string Run(AgentInfo info)
	{
		var output = new StringBuilder();

		foreach (var value in info.UsingSpaces)
		{
			output.AppendLine("using " + value + ";");
		}

		output.AppendLine();

		output.AppendLine("namespace " + info.Space);
		output.AppendLine("{");
		output.AppendLine("\tpublic partial class " + info.Name + " : " + info.Super);
		output.AppendLine("\t{");
		foreach (var infoMethod in info.Methods)
		{
			output.AppendLine("\t\t" + infoMethod.Declare);
			output.AppendLine("\t\t{");

			var call = $"base.{infoMethod.Name}{infoMethod.Typeparams}({infoMethod.ParamString})";
			var queuedCall = infoMethod.IsValueTask ? call + ".AsTask()" : call;
			if (infoMethod.Discard)
			{
				output.AppendLine($"\t\t\tbase.Actor.WorkerActor.Tell(() => {queuedCall}, {infoMethod.TimeOut});");
				output.AppendLine($"\t\t\treturn {infoMethod.ReturnType}.CompletedTask;");
			}
			else
			{
				var prefix = infoMethod.IsAsync ? (infoMethod.HasResult ? "return await " : "await ") : "return ";
				output.AppendLine("\t\t\tvar (needEnqueue, chainId) = base.Actor.WorkerActor.IsNeedEnqueue();");
				output.AppendLine("\t\t\tif (!needEnqueue)");
				output.AppendLine("\t\t\t{");
				output.AppendLine($"\t\t\t\t{prefix}{call};");
				if (infoMethod.IsAsync && !infoMethod.HasResult)
				{
					output.AppendLine("\t\t\t\treturn;");
				}
				output.AppendLine("\t\t\t}");
				output.AppendLine($"\t\t\t{prefix}base.Actor.WorkerActor.Enqueue(() => {queuedCall}, chainId, false, {infoMethod.TimeOut});");
			}

			output.AppendLine("\t\t}");
			output.AppendLine();
		}

		output.AppendLine("\t}");
		output.AppendLine("}");

		return output.ToString();
	}
}
