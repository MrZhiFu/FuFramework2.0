// ReSharper disable once CheckNamespace
namespace FuFramework.GameAnalytics;

/// <summary>
/// 资源流动类型
/// </summary>
public enum EResourceFlowType
{
	/// <summary>
	/// 未定义
	/// </summary>
	Undefined,

	/// <summary>
	/// 玩家获得资源，库存增加。
	/// </summary>
	Source,

	/// <summary>
	/// 玩家丢失或花费资源
	/// </summary>
	Sink
}
