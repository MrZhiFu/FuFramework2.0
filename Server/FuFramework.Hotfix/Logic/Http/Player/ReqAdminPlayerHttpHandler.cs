using System.Globalization;
using FuFramework.Apps.Common.Session;
using FuFramework.Apps.Player.Player.Entity;
using FuFramework.Hotfix.Logic.Player.Bag;
using FuFramework.Hotfix.Logic.Role.Login;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Http.Player;

/// <summary>
/// 按角色串行读取快照和执行受控变更。资料与背包各自使用现有持久化版本。
/// </summary>
[HttpMessageMapping(typeof(ReqAdminPlayerHttpHandler))]
[HttpMessageRequest(typeof(ReqAdminPlayerRequest))]
[Description("查询角色、修改等级或头像、按工单增减背包")]
public sealed class ReqAdminPlayerHttpHandler : BaseHttpHandler
{
	/// <summary>
	/// shortcut: 单种角色存档保留 1024 张工单，达限拒绝写入，扩展前需提供带唯一索引的归档机制。
	/// </summary>
	private const int RECEIPT_LIMIT = 1024;

	/// <summary>
	/// 在目标角色的队列中协调当前连接、角色资料和背包。
	/// </summary>
	/// <param name="ip">管理服务来源。</param>
	/// <param name="url">已验证的路径。</param>
	/// <param name="request">角色查询或单张工单。</param>
	/// <param name="token">HTTP 断开后不再投递尚未开始的操作。</param>
	/// <returns>当前快照或业务错误。</returns>
	public override async ValueTask<string> HandleJsonAsync(string ip, string url, HttpMessageRequestBase request, CancellationToken token)
	{
		if (request is not ReqAdminPlayerRequest command || !command.TryValidate(out var roleId))
			return HttpJsonResult.ErrorString(400, "请检查角色、版本、工单和变更范围");
		if (!await GameDb.AnyAsync<PlayerState>(state => state.Id == roleId)) return HttpJsonResult.NotFoundString();

		var result = HttpJsonResult.ServerErrorString();
		await ActorManager.ExecuteAsync<PlayerComponentAgent>(roleId, async player =>
		{
			if (player.State == null || player.State.Id != roleId || player.State.IsDeleted)
			{
				result = HttpJsonResult.NotFoundString();
				return;
			}
			var bag = await player.GetComponentAgent<BagComponentAgent>();
			token.ThrowIfCancellationRequested();
			GlobalSettings.CurrentSetting.ShutdownToken.ThrowIfCancellationRequested();
			if (!command.ReadOnly)
			{
				var error = await ApplyAsync(command, player, bag);
				if (error != null)
				{
					result = error;
					return;
				}
			}

			result = Snapshot(player, bag);
		}, token);
		return result;
	}

	/// <summary>
	/// 同一角色不能跨资料与背包复用工单号。旧单优先于版本比较，避免网络重试重复发放。
	/// </summary>
	/// <param name="command">一张已通过字段检查的工单。</param>
	/// <param name="player">角色队列的玩家代理。</param>
	/// <param name="bag">同一队列的背包代理。</param>
	/// <returns>成功或同一工单重试返回空，否则返回业务错误。</returns>
	private static async ValueTask<string> ApplyAsync(ReqAdminPlayerRequest command, PlayerComponentAgent player, BagComponentAgent bag)
	{
		var profile = player.State;
		var stock   = bag.State;
		var key     = command.OperationId;
		var isItem  = command.ItemId.HasValue;
		if (profile.AdminReceipts.TryGetValue(key, out var existing) || stock.AdminReceipts.TryGetValue(key, out existing))
		{
			if (existing.Command != command.Command || existing.Operator != command.Operator || existing.Reason != command.Reason)
				return HttpJsonResult.ErrorString(409, "工单号已用于其他操作");

			// 上次写入未获确认时仍然是脏状态，不得只凭内存中的工单报告成功。
			if (isItem && stock.IsModify()) await bag.OwnerComponent.WriteStateAsync();
			if (!isItem && profile.IsModify()) await SaveProfileAsync(player);
			return null;
		}

		if (command.Version != (isItem ? stock.UpdateCount : profile.UpdateCount))
			return HttpJsonResult.ErrorString(409, "存档已更新，请刷新后重新确认");
		if ((isItem ? stock.AdminReceipts.Count : profile.AdminReceipts.Count) >= RECEIPT_LIMIT)
			return HttpJsonResult.ErrorString(409, "已达工单容量上限，请联系管理员");

		var receipt = new AdminReceipt
		{
			CreatedUtc = DateTime.UtcNow,
			Operator   = command.Operator,
			Reason     = command.Reason,
			Command    = command.Command
		};

		if (isItem)
		{
			var result = await ChangeItemAsync(profile.Id, bag, command, receipt);
			if (result != OperationStatusCode.Ok)
				return HttpJsonResult.ErrorString((int)result, "请检查物品配置、当前库存和变动数量");
		}
		else
		{
			receipt.Before = FormattableString.Invariant($"level={profile.Level};avatar={profile.Avatar}");
			profile.AdminReceipts.Add(key, receipt);
			profile.Level  = command.Level ?? profile.Level;
			profile.Avatar = command.Avatar ?? profile.Avatar;
			await SaveProfileAsync(player);
		}

		LogHelper.Info($"管理工单已保存，角色 {profile.Id}，工单 {key}");
		return null;
	}

	/// <summary>
	/// 先保存资料再通知当前连接。推送失败不改变已保存的工单结果，重连时会重新读取资料。
	/// </summary>
	/// <param name="player">持有本次资料变更的角色代理。</param>
	/// <returns>资料保存和在线通知处理完成。</returns>
	private static async ValueTask SaveProfileAsync(PlayerComponentAgent player)
	{
		await player.OwnerComponent.WriteStateAsync();
		var profile = player.State;
		var channel = SessionManager.GetByRoleId(profile.Id)?.WorkChannel;
		if (channel == null) return;

		try
		{
			var notice = new NotifyPlayerProfileChanged { Id = profile.Id, Level = profile.Level, Avatar = profile.Avatar };
			await channel.WriteAsync(notice, channel.ClosedToken);
		}
		catch (Exception exception)
		{
			LogHelper.Warn($"角色资料已保存，推送未送达，角色 {profile.Id}，异常类型 {exception.GetType().Name}");
		}
	}

	/// <summary>
	/// 记录变更前的数量，由背包组件一并保存工单和库存并通知在线角色。
	/// </summary>
	/// <param name="roleId">目标角色的会话索引。</param>
	/// <param name="bag">角色队列持有的背包代理。</param>
	/// <param name="command">已验证物品编号和变动数量的工单。</param>
	/// <param name="receipt">随本次库存变更保存的凭据。</param>
	/// <returns>背包组件的操作结果。</returns>
	private static ValueTask<OperationStatusCode> ChangeItemAsync(long roleId, BagComponentAgent bag, ReqAdminPlayerRequest command, AdminReceipt receipt)
	{
		var id    = command.ItemId.Value;
		var delta = command.Delta.Value;
		bag.State.List.TryGetValue(id, out var old);
		receipt.Before = (old?.Count ?? 0).ToString(CultureInfo.InvariantCulture);
		var channel = SessionManager.GetByRoleId(roleId)?.WorkChannel;
		var items   = new Dictionary<int, long> { { id, Math.Abs(delta) } };
		return bag.ChangeAsync(channel, items, delta > 0, null, new KeyValuePair<string, AdminReceipt>(command.OperationId, receipt));
	}

	/// <summary>
	/// 在离开角色队列前复制页面所需字段。长整数以十进制字符串传输，避免浏览器舍入。
	/// </summary>
	/// <param name="player">当前资料。</param>
	/// <param name="bag">当前库存。</param>
	/// <returns>不包含密码、密钥和系统内部存档的 JSON。</returns>
	private static string Snapshot(PlayerComponentAgent player, BagComponentAgent bag)
	{
		var profile = player.State;
		var items   = new Dictionary<int, string>(bag.State.List.Count);
		foreach (var pair in bag.State.List)
			items.Add(pair.Key, pair.Value.Count.ToString(CultureInfo.InvariantCulture));

		var data = new
		{
			roleId        = profile.Id.ToString(CultureInfo.InvariantCulture),
			name          = profile.Name,
			online        = SessionManager.GetByRoleId(profile.Id) != null,
			level         = profile.Level,
			avatar        = profile.Avatar,
			playerVersion = profile.UpdateCount,
			bagVersion    = bag.State.UpdateCount,
			items
		};
		return JsonHelper.Serialize(new { code = 0, message = string.Empty, data });
	}
}
