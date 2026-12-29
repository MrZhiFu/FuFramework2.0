// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Apps.Player.Bag.Component;
using FuFramework.Apps.Player.Bag.Entity;
using FuFramework.Apps.Player.Player.Entity;
using FuFramework.Core.Abstractions.Attribute;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Player.Bag;

/// <summary>
/// 在角色队列内检查整批道具，写入成功后才向在线玩家发送最终数量。
/// </summary>
public class BagComponentAgent : StateComponentAgent<BagComponent, BagState>
{
	/// <summary>
	/// 增加背包物品。
	/// </summary>
	/// <param name="netWorkChannel">当前角色连接。</param>
	/// <param name="message">本次增加的数量。</param>
	/// <param name="rsp">成功后返回各物品的最终数量。</param>
	/// <returns>写入和通知任务。</returns>
	public async Task OnAddBagItem(INetWorkChannel netWorkChannel, ReqAddItem message, RspAddItem rsp)
	{
		rsp.ErrorCode = (int)await ChangeAsync(netWorkChannel, message.ItemDic, true, rsp.ItemDic);
	}

	/// <summary>
	/// 跨角色调用时由生成的服务代理将发放操作投递到所属角色队列。
	/// </summary>
	/// <param name="netWorkChannel">当前连接，玩家离线时为空。</param>
	/// <param name="itemDic">本次发放的数量。</param>
	/// <returns>校验失败或写入失败时抛出异常。</returns>
	[Service]
	public virtual async Task UpdateChanged(INetWorkChannel netWorkChannel, Dictionary<int, long> itemDic)
	{
		var result = await ChangeAsync(netWorkChannel, itemDic, true, null);
		if (result != OperationStatusCode.Ok)
			throw new InvalidOperationException($"[BagComponentAgent] 道具发放失败，错误码 {result}");
	}

	/// <summary>
	/// 移除背包物品。
	/// </summary>
	/// <param name="netWorkChannel">当前角色连接。</param>
	/// <param name="message">本次移除的数量。</param>
	/// <param name="rsp">成功后返回最终数量，用尽的物品返回零。</param>
	/// <returns>写入和通知任务。</returns>
	public async Task OnRemoveBagItem(INetWorkChannel netWorkChannel, ReqRemoveItem message, RspRemoveItem rsp)
	{
		rsp.ErrorCode = (int)await ChangeAsync(netWorkChannel, message.ItemDic, false, rsp.ItemDic);
	}

	/// <summary>
	/// 使用道具时与移除请求执行相同的余量检查。
	/// </summary>
	/// <param name="netWorkChannel">当前角色连接。</param>
	/// <param name="message">要使用的道具和数量。</param>
	/// <param name="rsp">使用后剩余的数量。</param>
	/// <returns>写入和通知任务。</returns>
	public async Task OnUseBagItem(INetWorkChannel netWorkChannel, ReqUseItem message, RspUseItem rsp)
	{
		var result = PlanChange(ConfigComponent.Instance.GetConfig<TbItem>(), message.ItemId, message.Count, false, out var change);
		rsp.ErrorCode = (int)result;
		if (result != OperationStatusCode.Ok) return;

		var notification = new NotifyBagInfoChanged();
		notification.ItemDic.Add(message.ItemId, change);
		await CommitAsync(netWorkChannel, notification);
		rsp.ItemId = message.ItemId;
		rsp.Count = change.Count;
	}

	/// <summary>
	/// 检查全部道具后统一变更，避免后续物品不足时留下部分扣减。
	/// </summary>
	/// <param name="channel">当前连接，玩家离线时为空。</param>
	/// <param name="items">各道具的正数变更量。</param>
	/// <param name="add">增加时为真，扣减时为假。</param>
	/// <param name="counts">用于返回最终数量，发放接口无需填写。</param>
	/// <param name="receipt">仅管理操作携带，所有物品校验成功后与库存一起保存。</param>
	/// <returns>整批操作结果。</returns>
	internal async ValueTask<OperationStatusCode> ChangeAsync(INetWorkChannel channel, Dictionary<int, long> items, bool add,
		Dictionary<int, long> counts, KeyValuePair<string, AdminReceipt> receipt = default)
	{
		if (items == null || items.Count == 0) return OperationStatusCode.ParamErr;

		var table = ConfigComponent.Instance.GetConfig<TbItem>();
		var notification = new NotifyBagInfoChanged();
		foreach (var item in items)
		{
			var result = PlanChange(table, item.Key, item.Value, add, out var change);
			if (result != OperationStatusCode.Ok) return result;
			notification.ItemDic.Add(item.Key, change);
		}

		if (receipt.Value != null) State.AdminReceipts.Add(receipt.Key, receipt.Value);
		await CommitAsync(channel, notification);
		if (counts != null)
		{
			foreach (var item in notification.ItemDic) counts[item.Key] = item.Value.Count;
		}

		return OperationStatusCode.Ok;
	}

	/// <summary>
	/// 计算单项的最终数量和带正负号的变化值，不修改背包。
	/// </summary>
	/// <param name="table">本次请求使用的物品配置。</param>
	/// <param name="id">道具编号。</param>
	/// <param name="amount">请求中的正数数量。</param>
	/// <param name="add">增加时为真，扣减时为假。</param>
	/// <param name="change">校验成功时生成的变更信息。</param>
	/// <returns>参数、配置或余量的检查结果。</returns>
	private OperationStatusCode PlanChange(TbItem table, int id, long amount, bool add, out NotifyBagItem change)
	{
		change = null;
		if (State == null) return OperationStatusCode.InternalServerError;
		if (amount <= 0) return OperationStatusCode.ParamErr;
		if (table == null) return OperationStatusCode.ConfigErr;
		if (table.Get(id) == null) return OperationStatusCode.NotFound;

		if (!State.List.TryGetValue(id, out var item) && !add) return OperationStatusCode.NotFound;
		var stock = item?.Count ?? 0;
		if (stock < 0 || (add ? stock > long.MaxValue - amount : stock < amount))
			return OperationStatusCode.Unprocessable;

		var delta = add ? amount : -amount;
		change = new NotifyBagItem { ItemId = id, Count = stock + delta, Value = delta };
		return OperationStatusCode.Ok;
	}

	/// <summary>
	/// 写入失败保留待保存状态。写入后断线只影响推送，不能让发奖方误以为需要再发一次。
	/// </summary>
	/// <param name="channel">当前连接，玩家离线时为空。</param>
	/// <param name="notification">全部已通过检查的道具变化。</param>
	/// <returns>保存和推送任务。</returns>
	private async ValueTask CommitAsync(INetWorkChannel channel, NotifyBagInfoChanged notification)
	{
		foreach (var pair in notification.ItemDic)
		{
			if (pair.Value.Count == 0) State.List.Remove(pair.Key);
			else if (State.List.TryGetValue(pair.Key, out var item)) item.Count = pair.Value.Count;
			else State.List.Add(pair.Key, new BagItemState { ItemId = pair.Key, Count = pair.Value.Count });
		}

		await OwnerComponent.WriteStateAsync();
		if (channel == null) return;
		try
		{
			await channel.WriteAsync(notification, channel.ClosedToken);
		}
		catch (Exception exception)
		{
			LogHelper.Warn($"背包已保存，推送未送达，角色 {ActorId}，异常类型 {exception.GetType().Name}");
		}
	}

	/// <summary>
	/// 读取背包，未成功加载状态时返回错误以免客户端误清空缓存。
	/// </summary>
	/// <param name="netWorkChannel">本次查询连接，由处理器负责发送响应。</param>
	/// <param name="message">背包查询请求。</param>
	/// <param name="rsp">当前背包中全部物品的数量。</param>
	public void OnReqBagInfoAsync(INetWorkChannel netWorkChannel, ReqBagInfo message, RspBagInfo rsp)
	{
		if (State == null)
		{
			rsp.ErrorCode = (int)OperationStatusCode.InternalServerError;
			return;
		}

		foreach (var item in State.List) rsp.ItemDic[item.Key] = item.Value.Count;
	}
}
