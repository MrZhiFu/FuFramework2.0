using Hotfix.Framework.Core;
using Hotfix.Framework.Event;
using Hotfix.Framework.Network;
using Hotfix.Game.Events;
using Hotfix.Game.Proto;

namespace Hotfix.Game.Manager_ToDelete
{
	/// <summary>
	/// 管理本次登录的角色资料。
	/// </summary>
	public sealed class PlayerManager : Singleton<PlayerManager>
	{
		/// <summary>
		/// 登录响应建立的角色快照，登出时清空。
		/// </summary>
		public PlayerInfo PlayerInfo { get; set; } = new();

		/// <summary>
		/// 只接收当前角色的变更，保留登录时取得的其他字段。
		/// </summary>
		/// <param name="message">服务器保存后的等级和头像。</param>
		[NotifyMessageHandler(typeof(NotifyPlayerProfileChanged), nameof(OnNotifyPlayerProfileChanged))]
		internal void OnNotifyPlayerProfileChanged(NotifyPlayerProfileChanged message)
		{
			var player = PlayerInfo;
			if (player == null || player.Id <= 0 || player.Id != message.Id) return;
			if (player.Level == message.Level && player.Avatar == message.Avatar) return;

			player.Level  = message.Level;
			player.Avatar = message.Avatar;
			ModuleManager.GetModule<EventModule>().Broadcast(PlayerProfileChangedEventArgs.Create());
		}
	}
}
