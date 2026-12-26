using System;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Apps;
using FuFramework.Apps.Player.Bag.Component;
using FuFramework.Apps.Player.Bag.Entity;
using FuFramework.Apps.Player.Player.Component;
using FuFramework.Apps.Player.Player.Entity;
using FuFramework.Config;
using FuFramework.Config.Tables;
using FuFramework.Core.Actors;
using FuFramework.Core.Components;
using FuFramework.DataBase;
using FuFramework.DataBase.Abstractions;
using FuFramework.DataBase.Mongo;
using FuFramework.Hotfix.Logic.Http.Bag;
using FuFramework.Hotfix.Logic.Http.Player;
using FuFramework.Hotfix.Logic.Player.Bag;
using FuFramework.Foundation.Http.Normalization;
using FuFramework.NetWork;
using FuFramework.NetWork.Abstractions;
using FuFramework.Proto.Proto;
using FuFramework.Utility.Setting;
using MongoDB.Driver;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 玩家状态与背包回归用例。只在独立进程和本地空测试库运行。
/// </summary>
public static partial class DataTests
{
	/// <summary>
	/// 背包测试的第一种道具。
	/// </summary>
	private const int ITEM_ID = 10001;

	/// <summary>
	/// 批量扣减时用于制造第二项失败。
	/// </summary>
	private const int SECOND_ID = 10002;

	/// <summary>
	/// 构造测试用道具配置，避免依赖部署目录和线上配置。
	/// </summary>
	private sealed class TestItems : TbItem
	{
		/// <summary>
		/// 两项都存在于配置，确保库存不足与缺失道具的测试不被配置检查提前挡住。
		/// </summary>
		public TestItems() : base(null)
		{
			foreach (var id in new[] { ITEM_ID, SECOND_ID })
				LongDataMaps.Add(id, new Item(id, "测试", "", "", "", default, default, default, default));
		}
	}

	/// <summary>
	/// 记录发给客户端的真实变更消息，不打开网络连接。
	/// </summary>
	private sealed class TestChannel : BaseNetWorkChannel
	{
		/// <summary>
		/// 最近一条背包通知。
		/// </summary>
		public NotifyBagInfoChanged Last { get; private set; }

		/// <summary>
		/// 观察失败请求是否发出了通知。
		/// </summary>
		public int Sent { get; private set; }

		/// <summary>
		/// 测试连接不使用真实会话或远程调用。
		/// </summary>
		public TestChannel() : base(null, new AppSetting(), null, false) { }

		/// <summary>
		/// 截获背包通知，拒绝取消后的写入。
		/// </summary>
		/// <param name="messageObject">待发送的消息。</param>
		/// <param name="cancellationToken">当前连接的取消令牌。</param>
		/// <param name="errorCode">预期为零的通知错误码。</param>
		/// <returns>已完成的发送任务。</returns>
		public override ValueTask WriteAsync(INetworkMessage messageObject, CancellationToken cancellationToken, int errorCode = 0)
		{
			cancellationToken.ThrowIfCancellationRequested();
			Check(errorCode == 0, "通知携带错误码");
			Last = (NotifyBagInfoChanged)messageObject;
			Sent++;
			return ValueTask.CompletedTask;
		}
	}

	/// <summary>
	/// 无数据库时验证未知快照、未加载的背包和账号空参错误。
	/// </summary>
	/// <returns>断言失败时抛出异常。</returns>
	public static async ValueTask RunAsync()
	{
		var state = new PlayerState { Id = 1, Level = 2 };
		Check(state.IsModify(), "D11 未建立快照时跳过首次写入");
		state.LoadFromDbPostHandler();
		Check(!state.IsModify(), "D13 刚加载就判定为修改");
		state.Level++;
		Check(state.IsModify(), "D11 首次修改未识别");
		state.SaveToDbPostHandler();
		Check(!state.IsModify(), "D13 确认后仍判定为修改");

		var bag = new BagComponentAgent();
		bag.SetOwner(new BagComponent());
		var empty = new RspBagInfo();
		bag.OnReqBagInfoAsync(null, new ReqBagInfo(), empty);
		Check(empty.ErrorCode != 0, "D09 读取失败却回空背包成功");

		var login = new ReqUserLoginHttpHandler();
		var invalid = await login.Action("", "", null, new ReqUserLogin()) as RspUserLogin;
		Check(invalid != null && invalid.ErrorCode != 0 && invalid.Id == 0, "N12 无效账号请求未返回失败响应");
	}

	/// <summary>
	/// 在专用测试库检查首次保存、并发写入、错误传播与账号迁移。
	/// </summary>
	/// <param name="uri">本地独立测试实例地址。</param>
	/// <param name="dbName">以 fu_b_ 开头的新测试库名。</param>
	/// <returns>全部数据库断言通过时完成。</returns>
	public static async ValueTask RunMongoAsync(string uri, string dbName)
	{
		var server = new MongoUrl(uri);
		Check(server.Server.Host == "127.0.0.1" && dbName.StartsWith("fu_b_", StringComparison.Ordinal), "测试需使用本地独立库");
		BsonClassMapHelper.SetConvention();
		if (GlobalSettings.CurrentSetting == null) GlobalSettings.SetCurrentSetting(new AppSetting { ServerId = 1234 });
		ConfigComponent.Instance.Add(nameof(TbItem), new TestItems());
		var component = new BagComponent { Actor = new Actor(20001, GlobalConst.ActorTypePlayer) };
		try
		{
			await component.Active();
			throw new InvalidOperationException("D09 未初始化数据库时激活成功");
		}
		catch (ArgumentNullException)
		{
			Check(!component.IsActive && component.State == null, "D09 首读失败仍被标记为激活");
		}

		Check(await GameDb.Init<MongoDbService>(new DbOptions { ConnectionString = uri, Name = dbName }), "测试库初始化失败");
		try
		{
			using var collections = await GameDb.As<MongoDbService>().CurrentDatabase.ListCollectionNamesAsync();
			while (await collections.MoveNextAsync())
			{
				using var names = collections.Current.GetEnumerator();
				Check(!names.MoveNext(), "测试必须使用全新的空库");
			}
			await component.Active();
			Check(component.IsActive && component.State != null, "D09 读库恢复后未重试");
			await CheckAccountAsync();
			await CheckPlayerAsync();
			await CheckBagAsync(component);
			await CheckWritesAsync(component);
			await CheckGameServerAsync();
		}
		finally
		{
			GameDb.Close();
		}
	}

	/// <summary>
	/// 验证缺失角色没有空状态，已有角色删除后不能沿用旧缓存。
	/// </summary>
	/// <returns>登录和强制保存验证任务。</returns>
	private static async ValueTask CheckPlayerAsync()
	{
		const long ID = 30001;
		var player = new PlayerComponent { Actor = new Actor(ID, GlobalConst.ActorTypePlayer) };
		var request = new ReqPlayerLogin { Id = ID };
		await player.Active();
		Check(await player.OnPlayerLogin(request) == null && player.State == null, "D06 为不存在的角色生成了编号");
		await StateComponent<PlayerState>.SaveAll(true, true);
		Check(await GameDb.FindAsync<PlayerState>(ID, null, false) == null, "D06 写入了空角色");

		var send = new ReqPlayerSendItemHttpHandler();
		var grant = new ReqPlayerSendItemRequest { RoleId = ID, Items = { [ITEM_ID] = 1 } };
		var response = await send.Action("", "", grant);
		Check(response == HttpJsonResult.NotFoundString() && await LoadBagAsync(ID) == null, "D03 不存在的角色仍能收到发奖成功回执");

		await GameDb.SaveOneAsync(new PlayerState { Id = ID, AccountId = 1 });
		Check((await player.OnPlayerLogin(request))?.Id == ID, "D06 已有角色登录编号不一致");
		Check(await player.OnPlayerLogin(new ReqPlayerLogin { Id = ID + 1 }) == null, "D06 接受了其他角色的编号");
		await GameDb.DeleteAsync(player.State);
		Check(await player.OnPlayerLogin(request) == null && player.State == null, "D06 已删除角色仍能登录");
	}

	/// <summary>
	/// 检查扣减、用尽和批量失败时的缓存、回包、推送、立即回读。
	/// </summary>
	/// <param name="component">第一次查询没有文档的背包。</param>
	/// <returns>背包操作验证任务。</returns>
	private static async ValueTask CheckBagAsync(BagComponent component)
	{
		var agent = new BagComponentAgent();
		agent.SetOwner(component);
		var channel = new TestChannel();
		var add = new RspAddItem();
		await agent.OnAddBagItem(channel, new ReqAddItem { ItemDic = { [ITEM_ID] = 2 } }, add);
		Check(add.ErrorCode == 0 && add.ItemDic[ITEM_ID] == 2 && channel.Last.ItemDic[ITEM_ID].Count == 2, "D08 添加最终数量不一致");
		Check((await LoadBagAsync(component.State.Id)).List[ITEM_ID].Count == 2 && !component.State.IsModify(), "D12 首次写入不能立即读回");

		var missing = new RspRemoveItem();
		await agent.OnRemoveBagItem(channel, new ReqRemoveItem { ItemDic = { [ITEM_ID] = 1, [SECOND_ID] = 1 } }, missing);
		Check(missing.ErrorCode != 0 && component.State.List[ITEM_ID].Count == 2, "D01 第二项不存在仍部分扣减");

		await agent.UpdateChanged(channel, new() { [SECOND_ID] = 1 });
		var shortfall = new RspRemoveItem();
		await agent.OnRemoveBagItem(channel, new ReqRemoveItem { ItemDic = { [ITEM_ID] = 1, [SECOND_ID] = 2 } }, shortfall);
		Check(shortfall.ErrorCode != 0 && component.State.List[ITEM_ID].Count == 2 && component.State.List[SECOND_ID].Count == 1, "D01 第二项不足仍部分扣减");
		await CheckRejectedAsync(agent, channel);

		var remove = new RspRemoveItem();
		await agent.OnRemoveBagItem(channel, new ReqRemoveItem { ItemDic = { [SECOND_ID] = 1 } }, remove);
		Check(remove.ErrorCode == 0 && remove.ItemDic[SECOND_ID] == 0 && channel.Last.ItemDic[SECOND_ID].Value == -1, "D08 扣减回包或推送错误");
		var use = new RspUseItem();
		await agent.OnUseBagItem(channel, new ReqUseItem { ItemId = ITEM_ID, Count = 1 }, use);
		Check(use.ErrorCode == 0 && use.Count == 1 && channel.Last.ItemDic[ITEM_ID].Count == 1, "D02 使用一件的余量错误");
		await agent.OnUseBagItem(channel, new ReqUseItem { ItemId = ITEM_ID, Count = 1 }, use);
		var query = new RspBagInfo();
		agent.OnReqBagInfoAsync(channel, new ReqBagInfo(), query);
		Check(use.Count == 0 && channel.Last.ItemDic[ITEM_ID].Count == 0 && query.ItemDic.Count == 0, "D02 用尽后服务端仍有零值");
		Check((await LoadBagAsync(component.State.Id)).List.Count == 0, "D02 最后一件物品未从数据库删除");
		channel.Close();
	}

	/// <summary>
	/// 检查无效数量没有修改库存、发出成功推送或发生整数溢出。
	/// </summary>
	/// <param name="agent">库存为二的背包。</param>
	/// <param name="channel">测试通知记录器。</param>
	/// <returns>异常边界验证任务。</returns>
	private static async ValueTask CheckRejectedAsync(BagComponentAgent agent, TestChannel channel)
	{
		var before = channel.Sent;
		foreach (var count in new[] { -1L, 0L, 3L, long.MaxValue })
		{
			var remove = new RspRemoveItem();
			await agent.OnRemoveBagItem(channel, new ReqRemoveItem { ItemDic = { [ITEM_ID] = count } }, remove);
			var use = new RspUseItem();
			await agent.OnUseBagItem(channel, new ReqUseItem { ItemId = ITEM_ID, Count = count }, use);
			Check(remove.ErrorCode != 0 && use.ErrorCode != 0, "D01/D02 错误数量被接受");
		}

		var add = new RspAddItem();
		await agent.OnAddBagItem(channel, new ReqAddItem { ItemDic = { [ITEM_ID] = long.MaxValue } }, add);
		Check(add.ErrorCode != 0 && channel.Sent == before && agent.State.List[ITEM_ID].Count == 2, "D01 错误请求修改了库存或发送推送");
	}

	/// <summary>
	/// 直接从数据库读取，避免误用角色缓存作为实际保存的证据。
	/// </summary>
	/// <param name="id">背包所属角色编号。</param>
	/// <returns>数据库中的现有文档。</returns>
	private static async ValueTask<BagState> LoadBagAsync(long id)
	{
		return await GameDb.FindAsync<BagState>(id, null, false);
	}

	/// <summary>
	/// 将具体失败条件报告给测试宿主。
	/// </summary>
	/// <param name="condition">业务结果是否符合预期。</param>
	/// <param name="message">审计编号及失败原因。</param>
	private static void Check(bool condition, string message)
	{
		if (!condition) throw new InvalidOperationException(message);
	}
}
