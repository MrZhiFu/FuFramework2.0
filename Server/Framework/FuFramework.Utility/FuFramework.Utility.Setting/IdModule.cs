// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Setting;

/// <summary>
/// 标识生成唯一编号的业务模块，1000 及以上留作服务器编号。
/// </summary>
public enum EIdModule
{
	/// <summary>
	/// 最小值
	/// </summary>
	Min = 0,

	/// <summary>
	/// 为宠物实例分配编号。
	/// </summary>
	Pet = 101,

	/// <summary>
	/// 为装备实例分配编号。
	/// </summary>
	Equip = 102,

	/// <summary>
	/// 为不指定编号的串行工作队列分配编号。
	/// </summary>
	WorkerActor = 103,

	/// <summary>
	/// 账号
	/// </summary>
	Account = 104,

	/// <summary>
	/// 最大值
	/// </summary>
	Max = 999
}
