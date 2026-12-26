using System.Collections.Generic;
using System.Text;

// ReSharper disable once CheckNamespace
namespace FuFramework.CodeGenerator.Agent;

/// <summary>
/// 保存生成单个服务方法所需的签名和调度信息。
/// </summary>
public class MthInfo
{
	/// <summary>
	/// 方法名
	/// </summary>
	public string Name { get; set; }

	/// <summary>
	/// 返回类型
	/// </summary>
	public string ReturnType { get; set; }

	/// <summary>
	/// 函数签名
	/// </summary>
	public string Declare
	{
		get
		{
			var sb = new StringBuilder();
			sb.Append(Modify);
			sb.Append(ReturnType);
			sb.Append(" ");
			sb.Append(Name);
			sb.Append(Typeparams);
			sb.Append(ParamDeclare);
			return sb.ToString();
		}
	}

	/// <summary>
	/// 是否是Api
	/// </summary>
	public bool IsApi { get; set; }

	/// <summary>
	/// 生成方法签名中的访问权限、重写及异步修饰符。
	/// </summary>
	public string Modify { get; set; }

	/// <summary>
	/// 是否公开
	/// </summary>
	public bool IsPublic { get; set; }

	/// <summary>
	/// 是否静态
	/// </summary>
	public bool IsStatic { get; set; }

	/// <summary>
	/// 是否虚方法
	/// </summary>
	public bool IsVirtual { get; set; }

	/// <summary>
	/// 是否异步
	/// </summary>
	public bool IsAsync { get; set; }

	/// <summary>
	/// 值类型异步返回值需要转换到现有队列接口，避免被当作同步结果。
	/// </summary>
	public bool IsValueTask { get; set; }

	/// <summary>
	/// 代理是否需要返回异步调用产生的结果。
	/// </summary>
	public bool HasResult { get; set; }

	/// <summary>
	/// 调用基类时按原声明顺序传入的参数名。
	/// </summary>
	public List<string> Params { get; } = new();

	/// <summary>
	/// 属性标记列表
	/// </summary>
	public List<string> AttributeList { get; private set; } = new();

	/// <summary>
	/// 调用方是否只负责投递，由队列处理执行错误。
	/// </summary>
	public bool Discard { get; set; }

	/// <summary>
	/// 是否有超时
	/// </summary>
	public bool HasTimeout { get; set; }

	/// <summary>
	/// 超时时间
	/// </summary>
	public int TimeOut { get; set; } = int.MaxValue;

	/// <summary>
	/// 是否线程安全
	/// </summary>
	public bool IsThreadSafe { get; set; }

	/// <summary>
	/// 约束
	/// </summary>
	public string Constraint { get; set; }

	/// <summary>
	/// 泛型参数
	/// </summary>
	public string Typeparams { get; set; }

	/// <summary>
	/// 参数声明
	/// </summary>
	public string ParamDeclare { get; set; }

	/// <summary>
	/// 参数字符串
	/// </summary>
	public string ParamString => string.Join(",", Params);
}

/// <summary>
/// 汇总一个代理类的名称、引用和待生成方法。
/// </summary>
public class AgentInfo
{
	/// <summary>
	/// 命名空间
	/// </summary>
	public string Space { get; set; }

	/// <summary>
	/// 分部类
	/// </summary>
	public string Partial { get; set; } = "";

	/// <summary>
	/// 类名
	/// </summary>
	public string Name { get; set; }

	/// <summary>
	/// 父类
	/// </summary>
	public string Super { get; set; }

	/// <summary>
	/// 方法列表
	/// </summary>
	public List<MthInfo> Methods { get; set; } = new();

	/// <summary>
	/// 用到的命名空间
	/// </summary>
	public List<string> UsingSpaces { get; set; } = new();
}
