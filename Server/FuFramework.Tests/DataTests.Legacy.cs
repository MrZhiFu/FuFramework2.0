using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Apps.Common.Session;
using FuFramework.Apps.Player.Bag.Entity;
using FuFramework.Apps.Player.Player.Entity;
using FuFramework.Apps.Server.Entity;
using FuFramework.Core.Actors;
using FuFramework.Core.Components;
using FuFramework.Core.Utility;
using FuFramework.DataBase;
using FuFramework.DataBase.Mongo;
using FuFramework.NetWork.Abstractions;
using FuFramework.Proto.Proto;
using FuFramework.Utility.Setting;
using MongoDB.Bson;
using MongoDB.Driver;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 在真实存档中加入当前版本不认识的字段，检查登录、回存与独立构造更新。
/// </summary>
public static partial class DataTests
{
	/// <summary>
	/// 旧服写入的扩展字段，当前业务实体没有对应属性。
	/// </summary>
	private const string LEGACY_NOTE = "LegacyNote";

	/// <summary>
	/// 用已被拒绝过的连接登录合法角色，读取背包并执行关服时的强制保存。
	/// </summary>
	/// <param name="stream">仍未绑定角色的游戏连接。</param>
	/// <param name="sequence">上一次请求的编号。</param>
	/// <param name="token">本轮测试的超时令牌。</param>
	/// <returns>角色、背包和世界存档的旧字段均保留后完成。</returns>
	private static async ValueTask CheckLegacyAsync(NetworkStream stream, int sequence, CancellationToken token)
	{
		var roleId   = ActorIdGenerator.GetActorId(GlobalConst.ActorTypePlayer);
		var database = GameDb.As<MongoDbService>().CurrentDatabase;
		var players  = database.GetCollection<BsonDocument>(nameof(PlayerState));
		var bags     = database.GetCollection<BsonDocument>(nameof(BagState));
		var filter   = Builders<BsonDocument>.Filter.Eq("_id", roleId);
		var bag      = new BagState { Id = roleId };
		bag.List.Add(ITEM_ID, new BagItemState { ItemId = ITEM_ID, Count = 1 });
		await GameDb.SaveOneAsync(new PlayerState { Id = roleId, AccountId = 1, Name = "旧角色" });
		await GameDb.SaveOneAsync(bag);
		var note = Builders<BsonDocument>.Update.Set(LEGACY_NOTE, "保留");
		await players.UpdateOneAsync(filter, note, cancellationToken: token);
		await bags.UpdateOneAsync(filter, note.Set($"{nameof(BagState.List)}.0.v.{LEGACY_NOTE}", 42), cancellationToken: token);

		var login = new ReqPlayerLogin { Id = roleId, UniqueId = ++sequence };
		await stream.WriteAsync(MessageHelper.EncoderHandler.Handler(login), token);
		var reply = await ReadGameFrameAsync(stream, token) as RspPlayerLogin;
		Check(reply?.PlayerInfo?.Id == roleId && reply.ErrorCode == 0, "旧角色登录失败");
		var query = new ReqBagInfo { UniqueId = ++sequence };
		await stream.WriteAsync(MessageHelper.EncoderHandler.Handler(query), token);
		var info = await ReadGameFrameAsync(stream, token) as RspBagInfo;
		Check(info?.ErrorCode == 0 && info.ItemDic[ITEM_ID] == 1, "旧背包读取失败");

		await StateComponent<PlayerState>.SaveAll(true, true);
		await StateComponent<BagState>.SaveAll(true, true);
		var player = await players.Find(filter).SingleAsync(token);
		var saved  = await bags.Find(filter).SingleAsync(token);
		Check(player[nameof(PlayerState.UpdateCount)] > 1 && saved[nameof(BagState.UpdateCount)] > 1, "未执行强制回存");
		Check(player.GetValue(LEGACY_NOTE, "") == "保留" && saved.GetValue(LEGACY_NOTE, "") == "保留",
			$"强制回存丢失旧字段，角色 {player.Contains(LEGACY_NOTE)}，背包 {saved.Contains(LEGACY_NOTE)}");
		Check(saved[nameof(BagState.List)][0]["v"].AsBsonDocument.GetValue(LEGACY_NOTE, 0) == 42, "回存丢失道具旧字段");
		await SessionManager.KickOffLineByUserIdAsync(roleId);
		await ActorManager.Remove(roleId);
		await CheckLegacyUpdateAsync(roleId, token);
	}

	/// <summary>
	/// 清空物品时保留读取后更新的旧字段，独立构造世界存档时也不能抹掉数据库中的扩展数据。
	/// </summary>
	/// <param name="id">本轮隔离测试分配的文档编号。</param>
	/// <param name="token">查询及修改测试文档的超时令牌。</param>
	/// <returns>已知字段更新和未知字段保留断言。</returns>
	private static async ValueTask CheckLegacyUpdateAsync(long id, CancellationToken token)
	{
		var database = GameDb.As<MongoDbService>().CurrentDatabase;
		var filter   = Builders<BsonDocument>.Filter.Eq("_id", id);
		var bags     = database.GetCollection<BsonDocument>(nameof(BagState));
		var bag      = await LoadBagAsync(id);
		Check(!bag.ToString().Contains(nameof(BagItemState.ExtraFields)), "道具附加字段进入 JSON 输出");
		await bags.UpdateOneAsync(filter, Builders<BsonDocument>.Update.Set(LEGACY_NOTE, "读取后更新"), cancellationToken: token);
		bag.List.Clear();
		await GameDb.UpdateAsync(bag);
		var saved = await bags.Find(filter).SingleAsync(token);
		Check(saved[LEGACY_NOTE] == "读取后更新" && !saved.Contains(nameof(BagState.List)) && !bag.IsModify(), "空背包回存未清空物品或还原了旧字段");

		var servers = database.GetCollection<BsonDocument>(nameof(ServerState));
		await GameDb.SaveOneAsync(new ServerState { Id = id, WorldLevel = 1 });
		await servers.UpdateOneAsync(filter, Builders<BsonDocument>.Update.Set(LEGACY_NOTE, 42), cancellationToken: token);
		await GameDb.SaveOneAsync(new ServerState { Id = id, WorldLevel = 2 });
		var server = await servers.Find(filter).SingleAsync(token);
		Check(server[LEGACY_NOTE] == 42 && server[nameof(ServerState.WorldLevel)] == 2, "独立构造更新丢失旧字段或未更新世界等级");
	}
}
