// ReSharper disable once CheckNamespace
namespace FuFramework.Apps.Common.Event;

/// <summary>
/// 分发角色及服务器事件时使用的固定编号。
/// </summary>
public enum EventId
{
	/// <summary>
	/// 玩家会话已移除。
	/// </summary>
	SessionRemove = 1000,

	/// <summary>
	/// 玩家等级提升
	/// </summary>
	RoleLevelUp = 1001,

	/// <summary>
	/// 玩家 VIP 等级变化
	/// </summary>
	RoleVipChange,

	/// <summary>
	/// 玩家上线
	/// </summary>
	OnRoleOnline,

	/// <summary>
	/// 玩家下线
	/// </summary>
	OnRoleOffline,

	/// <summary>
	/// 玩家获得新宠物。
	/// </summary>
	GotNewPet,

	/// <summary>
	/// 玩家事件分割点
	/// </summary>
	RoleSeparator = 8000,

	/// <summary>
	/// 世界等级改变
	/// </summary>
	WorldLevelChange,
}
