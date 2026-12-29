// ReSharper disable once CheckNamespace
namespace FuFramework.Apps.Player.Player.Entity;

/// <summary>
/// 管理变更凭据。工单号作为所属角色存档内的键，跨热更及进程重启保留。
/// </summary>
public sealed class AdminReceipt
{
	/// <summary>
	/// 处理操作的 UTC 时间。
	/// </summary>
	public DateTime CreatedUtc { get; set; }

	/// <summary>
	/// 受信管理服务提供的操作者编号。
	/// </summary>
	public string Operator { get; set; }

	/// <summary>
	/// 操作原因。
	/// </summary>
	public string Reason { get; set; }

	/// <summary>
	/// 修改前的字段快照或物品数量。
	/// </summary>
	public string Before { get; set; }

	/// <summary>
	/// 规范化的目标变更，包含期望版本及实际提交的字段。
	/// </summary>
	public string Command { get; set; }
}
