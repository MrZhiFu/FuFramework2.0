using System.Globalization;
using System.Text.Json.Serialization;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Http.Player;

/// <summary>
/// 仅允许编辑已实现的角色属性或单种物品，禁止在同一工单跨文档修改。
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ReqAdminPlayerRequest : HttpMessageRequestBase
{
	/// <summary>
	/// 前端用字符串保留完整角色编号。
	/// </summary>
	public string RoleId { get; set; }

	/// <summary>
	/// 角色内唯一的业务工单。
	/// </summary>
	public string OperationId { get; set; }

	/// <summary>
	/// 管理端登录用户标识。
	/// </summary>
	public string Operator { get; set; }

	/// <summary>
	/// 留存于变更凭据的操作原因。
	/// </summary>
	public string Reason { get; set; }

	/// <summary>
	/// 必须匹配读取时返回的 playerVersion 或 bagVersion。
	/// </summary>
	public int? Version { get; set; }

	/// <summary>
	/// 新等级。
	/// </summary>
	public uint? Level { get; set; }

	/// <summary>
	/// 新头像编号。
	/// </summary>
	public uint? Avatar { get; set; }

	/// <summary>
	/// 物品配置编号。
	/// </summary>
	public int? ItemId { get; set; }

	/// <summary>
	/// 正数发放，负数回收。
	/// </summary>
	public long? Delta { get; set; }

	/// <summary>
	/// 只传角色编号才是只读查询。缺任一变更信封字段都不能降级为查询。
	/// </summary>
	internal bool ReadOnly => OperationId == null && Version == null && Reason == null && Operator == null &&
	                          Level == null && Avatar == null && ItemId == null && Delta == null;

	/// <summary>
	/// 兼容不同机器区域设置，固定字段顺序用于判断同一工单的请求是否一致。
	/// </summary>
	internal string Command => FormattableString.Invariant($"version={Version};level={Level};avatar={Avatar};item={ItemId};delta={Delta}");

	/// <summary>
	/// 在进入角色队列前拒绝非法编号、不完整工单和无法取绝对值的扣减。
	/// </summary>
	/// <param name="roleId">解析后的玩家角色编号。</param>
	/// <returns>请求是否具有明确的读写语义。</returns>
	internal bool TryValidate(out long roleId)
	{
		if (!long.TryParse(RoleId, NumberStyles.None, CultureInfo.InvariantCulture, out roleId) || roleId <= 0 ||
		    ActorIdGenerator.GetActorType(roleId) != GlobalConst.ActorTypePlayer) return false;
		if (ReadOnly) return true;
		if (string.IsNullOrWhiteSpace(Operator) || Operator.Length > 64 ||
		    string.IsNullOrWhiteSpace(Reason) || Reason.Length > 256 ||
		    string.IsNullOrEmpty(OperationId) || OperationId.Length > 64 || Version is null or < 0)
			return false;

		foreach (var c in OperationId)
			if (!char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_') return false;

		if (ItemId != null || Delta != null)
			return ItemId > 0 && Delta is not (null or 0 or long.MinValue) && Level == null && Avatar == null;

		return (Level != null || Avatar != null) && Level != 0 && Avatar != 0;
	}
}
