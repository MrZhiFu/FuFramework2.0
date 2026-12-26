using System;
using System.Threading.Tasks;
using FuFramework.Apps.Account.Login.Entity;
using FuFramework.Apps.Player.Bag.Component;
using FuFramework.Apps.Player.Bag.Entity;
using FuFramework.Apps.Player.Player.Entity;
using FuFramework.Core.Components;
using FuFramework.DataBase;
using FuFramework.DataBase.Mongo;
using FuFramework.Hotfix.Logic.Http.Player;
using FuFramework.Hotfix.Logic.Player.Bag;
using FuFramework.Monitor.Account;
using FuFramework.Monitor.DataBase;
using FuFramework.Monitor.Player;
using FuFramework.Proto.Proto;
using FuFramework.Utility;
using MongoDB.Bson;
using MongoDB.Driver;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 使用本次隔离数据库核对登录行为、存量凭据迁移、写入顺序及失败后的重试。
/// </summary>
public static partial class DataTests
{
	/// <summary>
	/// 检查两个并发首次登录共用一个账号，错误口令不能进入注册分支。
	/// </summary>
	/// <returns>账号、唯一索引和登录指标断言。</returns>
	private static async ValueTask CheckAccountAsync()
	{
		var login = new ReqUserLoginHttpHandler();
		var request = new ReqUserLogin { UserName = "并发测试", Password = Guid.NewGuid().ToString() };
		var created = MetricsAccountHelper.RegisterCounterOptions.Value;
		var success = MetricsAccountHelper.LoginCounterOptions.Value;
		var failed = MetricsAccountHelper.LoginFailureCounter.Value;
		var before = IdGenerator.GetNextUniqueId();
		var first = login.Action("", "", null, request);
		var second = login.Action("", "", null, request);
		var one = (RspUserLogin)await first;
		var two = (RspUserLogin)await second;
		Check(one.ErrorCode == 0 && two.ErrorCode == 0 && one.Id > 0 && one.Id == two.Id, "V01 首次并发登录未返回相同账号");
		Check(one.Id > before && one.Id < IdGenerator.GetNextUniqueId(), "V02 注册未使用当前实例的数据库编号序列");
		Check(MetricsAccountHelper.LoginCounterOptions.Value == success + 2 && MetricsAccountHelper.RegisterCounterOptions.Value == created + 1, "O13 并发登录和注册计数不符");

		var other = new ReqUserLogin { UserName = request.UserName, Password = Guid.NewGuid().ToString() };
		var denied = (RspUserLogin)await login.Action("", "", null, other);
		Check(denied.ErrorCode != 0 && denied.Id == 0 && MetricsAccountHelper.LoginFailureCounter.Value == failed + 1, "D07 错误口令仍登录成功");
		var duplicate = MetricsAccountHelper.DuplicateCounter.Value;
		Check(await login.Register(50001, other) == null && MetricsAccountHelper.DuplicateCounter.Value == duplicate + 1, "V01 唯一索引未拦截同名插入");
		Check(await GameDb.CountAsync<LoginState>(state => state.UserName == request.UserName) == 1, "D07 同名多条记录");

		var accounts = GameDb.As<MongoDbService>().CurrentDatabase.GetCollection<BsonDocument>(nameof(LoginState));
		var document = await accounts.Find(Builders<BsonDocument>.Filter.Eq("_id", one.Id)).SingleAsync();
		Check(!document.Contains(nameof(LoginState.Password)) && document[nameof(LoginState.PasswordHash)].AsString != request.Password, "O08 新账号保留了口令原值");
		await CheckMigrationAsync(login, request.Password, accounts);
		await CheckCreationAsync(one.Id);
	}

	/// <summary>
	/// 模拟一个旧账号，确认只有正确口令触发迁移，迁移后仍可登录。
	/// </summary>
	/// <param name="login">真实账号处理器。</param>
	/// <param name="password">仅本轮随机生成的测试口令。</param>
	/// <param name="accounts">隔离库的账号文档集合。</param>
	/// <returns>口令迁移验证任务。</returns>
	private static async ValueTask CheckMigrationAsync(ReqUserLoginHttpHandler login, string password, IMongoCollection<BsonDocument> accounts)
	{
		const long ID = 40001;
		const string NAME = "旧账号测试";
		var filter = Builders<BsonDocument>.Filter.Eq("_id", ID);
		await accounts.InsertOneAsync(new BsonDocument
		{
			{ "_id", ID }, { nameof(LoginState.UserName), NAME }, { nameof(LoginState.IsDeleted), false },
			{ nameof(LoginState.Password), password }, { "PreviousVersionData", 42 }
		});
		var request = new ReqUserLogin { UserName = NAME, Password = "无效测试口令" };
		Check(await login.OnUserLogin(request) == null && (await accounts.Find(filter).SingleAsync()).Contains(nameof(LoginState.Password)), "O08 错误口令触发迁移");
		request.Password = password;
		Check((await login.OnUserLogin(request))?.Id == ID, "O08 存量账号迁移失败");
		var migrated = await accounts.Find(filter).SingleAsync();
		Check(migrated["PreviousVersionData"] == 42, "O08 迁移丢失旧账号字段");
		Check(!migrated.Contains(nameof(LoginState.Password)) && migrated.Contains(nameof(LoginState.PasswordHash)), "O08 未移除旧口令字段");
		Check((await login.OnUserLogin(request))?.Id == ID, "O08 升级后无法登录");
	}

	/// <summary>
	/// 对比成功建角和无效建角各自的指标变化。
	/// </summary>
	/// <param name="accountId">本次测试的新账号编号。</param>
	/// <returns>角色创建与计数验证任务。</returns>
	private static async ValueTask CheckCreationAsync(long accountId)
	{
		var create = new ReqPlayerCreateHttpHandler();
		var created = MetricsPlayerHelper.CreateCounterOptions.Value;
		var failed = MetricsPlayerHelper.CreateFailureCounter.Value;
		var response = (RspPlayerCreate)await create.Action("", "", null, new ReqPlayerCreate { Id = accountId, Name = "测试角色" });
		Check(response.ErrorCode == 0 && response.PlayerInfo.Id > 0, "O13 合法建角失败");
		Check((await GameDb.FindAsync<PlayerState>(response.PlayerInfo.Id, null, false)).AccountId == accountId, "建角未写入正确账号");
		var invalid = (RspPlayerCreate)await create.Action("", "", null, new ReqPlayerCreate());
		Check(invalid.ErrorCode != 0 && MetricsPlayerHelper.CreateCounterOptions.Value == created + 1 && MetricsPlayerHelper.CreateFailureCounter.Value == failed + 1, "O13 建角指标错误");
	}

	/// <summary>
	/// 检查两种查询、写入期间修改、批量部分命中、首次创建冲突与强制保存。
	/// </summary>
	/// <param name="component">已有文档的背包组件。</param>
	/// <returns>数据库写入约束验证任务。</returns>
	private static async ValueTask CheckWritesAsync(BagComponent component)
	{
		const long ID = 60001;
		var inserted = MetricsDataBaseHelper.CreateCounterOptions.Value;
		var updated = MetricsDataBaseHelper.UpdateCounterOptions.Value;
		var first = await GameDb.FindAsync<PlayerState>(ID);
		await GameDb.UpdateAsync(first);
		var loaded = await GameDb.FindAsync<PlayerState>(state => state.Id == ID, false);
		loaded.Level = 2;
		Check(loaded.IsModify(), "D11 按条件查询后首次修改未生效");
		var saving = GameDb.UpdateAsync(loaded);
		loaded.Level = 3;
		await saving;
		Check(loaded.IsModify() && (await GameDb.FindAsync<PlayerState>(ID, null, false)).Level == 2, "D13 保存期间的新变更被错误确认");

		Check(MetricsDataBaseHelper.CreateCounterOptions.Value == inserted + 1 && MetricsDataBaseHelper.UpdateCounterOptions.Value == updated + 1, "O13 插入与更新指标未按实际写入统计");
		var other = new PlayerState { Id = ID + 1, Level = 5 };
		await GameDb.SaveOneAsync(other);
		await GameDb.DeleteAsync(other);
		var confirmed = await GameDb.UpdateAsync<PlayerState>(new[] { loaded, other });
		Check(confirmed == 1 && !loaded.IsModify() && other.IsModify(), "D12 未按实际命中数量确认批写");
		var detached = new PlayerState { Id = ID, Level = 4 };
		await GameDb.UpdateAsync(detached);
		var after = await GameDb.FindAsync<PlayerState>(ID, null, false);
		Check(after.Level == 4 && after.CreateTime == first.CreateTime && !detached.IsModify(), "D11 独立构造的同编号更新未生效");

		var duplicate = await GameDb.FindAsync<PlayerState>(ID + 2);
		await GameDb.SaveOneAsync(new PlayerState { Id = duplicate.Id, Level = 9 });
		try
		{
			await GameDb.UpdateAsync(duplicate);
			throw new InvalidOperationException("D12 首次创建覆盖了另一条记录");
		}
		catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
		{
			Check(duplicate.IsModify(), "D12 插入冲突清除了待保存标记");
		}

		await CheckOrderingAsync(component);
		await CheckFailedSaveAsync(component);
	}

	/// <summary>
	/// 固定两种写入先后顺序，以读回结果验证旧快照不能覆盖新数据。
	/// </summary>
	/// <param name="component">两次操作共用的背包。</param>
	/// <returns>顺序与创建时间断言。</returns>
	private static async ValueTask CheckOrderingAsync(BagComponent component)
	{
		var state = component.State;
		var created = state.CreateTime;
		state.List[ITEM_ID] = new BagItemState { ItemId = ITEM_ID, Count = 10 };
		await StateComponent<BagState>.SaveAll(false);
		var old = await LoadBagAsync(state.Id);
		Check(old.List[ITEM_ID].Count == 10 && !state.IsModify(), "V04 定时保存未写入");
		state.List[ITEM_ID].Count = 9;
		await component.WriteStateAsync();
		old.MarkDirty();
		Check(await GameDb.UpdateAsync<BagState>(new[] { old }) == 0 && old.IsModify(), "V04 旧快照覆盖新库存");
		var persisted = await LoadBagAsync(state.Id);
		Check(persisted.List[ITEM_ID].Count == 9 && persisted.CreateTime == created, "D04/V04 单笔和批写乱序");

		var agent = new BagComponentAgent();
		agent.SetOwner(component);
		state.List[ITEM_ID].Count = 10;
		var one = component.Actor.SendAsync(() => agent.UpdateChanged(null, new() { [ITEM_ID] = 1 }), checkLock: true);
		var two = component.Actor.SendAsync(() => agent.UpdateChanged(null, new() { [ITEM_ID] = 2 }), checkLock: true);
		await one;
		await two;
		await StateComponent<BagState>.SaveAll(true, true);
		persisted = await LoadBagAsync(state.Id);
		Check(state.List[ITEM_ID].Count == 13 && persisted.List[ITEM_ID].Count == 13 && persisted.CreateTime == created && !state.IsModify(), "D04/D05 并发增加丢失或创建时间改变");
	}

	/// <summary>
	/// 在隔离库暂时移除记录，验证单笔和关服错误可见，恢复记录后可以重试。
	/// </summary>
	/// <param name="component">已有背包组件。</param>
	/// <returns>失败及恢复后的写入验证任务。</returns>
	private static async ValueTask CheckFailedSaveAsync(BagComponent component)
	{
		var state = component.State;
		var collection = GameDb.As<MongoDbService>().CurrentDatabase.GetCollection<BsonDocument>(nameof(BagState));
		var filter = Builders<BsonDocument>.Filter.Eq("_id", state.Id);
		var document = await collection.FindOneAndDeleteAsync(filter);
		var errors = MetricsDataBaseHelper.WriteErrorCounter.Value;
		var agent = new BagComponentAgent();
		agent.SetOwner(component);
		var channel = new TestChannel();
		var singleFailed = false;
		try
		{
			await agent.UpdateChanged(channel, new() { [ITEM_ID] = 1 });
		}
		catch (InvalidOperationException)
		{
			singleFailed = true;
		}
		Check(singleFailed && state.IsModify() && channel.Sent == 0, "D10 未命中仍推送成功或清除待保存标记");
		channel.Close();

		var shutdownFailed = false;
		try
		{
			await StateComponent<BagState>.SaveAll(true, true);
		}
		catch (AggregateException)
		{
			shutdownFailed = true;
		}
		Check(shutdownFailed && state.IsModify() && MetricsDataBaseHelper.WriteErrorCounter.Value == errors + 2, "D10 关服保存失败未上报");
		await collection.InsertOneAsync(document);
		await StateComponent<BagState>.SaveAll(false);
		Check((await LoadBagAsync(state.Id)).List[ITEM_ID].Count == 14 && !state.IsModify(), "D10 恢复后未成功重试");
	}
}
