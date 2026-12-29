// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Apps.Player.Player.Entity;

// ReSharper disable once CheckNamespace
namespace FuFramework.Apps.Player.Bag.Entity;

/// <summary>
/// 单个角色的背包记录，按物品编号查找。
/// </summary>
public sealed class BagState : CacheState
{
	/// <summary>
	/// 与资产变动一起原子保存的管理工单。
	/// </summary>
	public Dictionary<string, AdminReceipt> AdminReceipts { get; set; } = new();

	/// <summary>
	/// 按物品编号保存的堆叠记录。
	/// </summary>
	public Dictionary<int, BagItemState> List { get; set; } = new();
}

/// <summary>
/// 保存一种物品在该角色背包中的剩余数量。
/// </summary>
public sealed class BagItemState
{
	/// <summary>
	/// 背包的物品列表整体写回，须随每种物品保留旧服记录的附加属性。
	/// </summary>
	[BsonExtraElements]
	[JsonIgnore]
	public BsonDocument ExtraFields { get; set; }

	/// <summary>
	/// 物品ID
	/// </summary>
	public long ItemId { get; set; }

	/// <summary>
	/// 物品数量
	/// </summary>
	public long Count { get; set; }
}
