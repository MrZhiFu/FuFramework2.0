using System;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Apps.Common.Session;
using FuFramework.Core.Actors;
using FuFramework.Core.Hotfix;
using FuFramework.NetWork.Abstractions;
using FuFramework.Proto.Proto;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 在真实游戏连接和临时库上检查断线前已排队的角色请求。
/// </summary>
public static partial class DataTests
{
	/// <summary>
	/// 先完成角色绑定再阻塞队列，使旧连接的扣减请求只能在踢线后出队。
	/// </summary>
	/// <param name="session">已登录且背包中存在测试道具的原会话。</param>
	/// <param name="token">本轮游戏服回归的总超时令牌。</param>
	/// <returns>请求以取消结束且库存和数据库写入次数都未变化时完成。</returns>
	private static async ValueTask CheckQueuedDisconnectAsync(Session session, CancellationToken token)
	{
		var roleId  = session.RoleId;
		var before  = await LoadBagAsync(roleId);
		var request = new ReqRemoveItem { UniqueId = 3, ItemDic = { [ITEM_ID] = 1 } };
		var handler = HotfixManager.GetTcpHandler(MessageProtoHelper.GetMessageIdByType(request));
		await handler.Init(request, session.WorkChannel);
		var closed = session.WorkChannel.ClosedToken;
		using var entered = new SemaphoreSlim(0);
		using var release = new SemaphoreSlim(0);
		// 同一关闭令牌只应阻止尚未出队的扣减，已经开始的工作仍须完成。
		var blocker = ActorManager.SendAsync(roleId, async () =>
		{
			entered.Release();
			await release.WaitAsync(token);
		}, closed);

		await entered.WaitAsync(token);
		var pending = handler.InnerAction(Timeout.Infinite, closed);
		try
		{
			Check(!pending.IsCompleted && !closed.IsCancellationRequested, "Q01 扣减未在有效连接上排队");
			await SessionManager.KickOffLineByUserIdAsync(roleId);
			Check(closed.IsCancellationRequested, "Q01 踢线没有取消原连接令牌");
		}
		finally
		{
			release.Release();
			Check(await blocker, "Q01 断线前已开始的角色工作未完成");
		}

		try
		{
			await pending.WaitAsync(token);
		}
		catch (OperationCanceledException) when (!token.IsCancellationRequested)
		{
			// 发送阶段也会抛出取消异常，必须独立读库才能判断是否错误扣减。
		}
		var after = await LoadBagAsync(roleId);
		Check(after.List[ITEM_ID].Count == before.List[ITEM_ID].Count && after.UpdateCount == before.UpdateCount,
			$"Q01 旧连接排队请求写入了背包，库存 {before.List[ITEM_ID].Count} -> {after.List[ITEM_ID].Count}，写入次数 {before.UpdateCount} -> {after.UpdateCount}");
		Check(pending.IsCanceled, "Q01 旧连接排队请求未返回取消");
	}
}
