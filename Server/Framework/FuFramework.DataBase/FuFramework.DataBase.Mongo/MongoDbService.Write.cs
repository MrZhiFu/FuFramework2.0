using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Monitor.DataBase;
using FuFramework.Utility;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

// ReSharper disable once CheckNamespace
namespace FuFramework.DataBase.Mongo;

/// <summary>
/// 按数据库确认的版本更新缓存，插入冲突和更新未命中都不能冒充成功。
/// </summary>
public sealed partial class MongoDbService
{
	/// <summary>
	/// 插入新记录，已有相同编号时拒绝覆盖。
	/// </summary>
	/// <typeparam name="TState">需要保存的数据类型。</typeparam>
	/// <param name="state">待创建的数据。</param>
	/// <returns>插入确认任务。</returns>
	public async Task AddAsync<TState>(TState state) where TState : BaseCacheState, new()
	{
		await WriteAsync(state, true, m_lifetimeIssuer.Token);
	}

	/// <summary>
	/// 逐条插入并确认，失败时未提交的对象仍保留待保存状态。
	/// </summary>
	/// <typeparam name="TState">需要保存的数据类型。</typeparam>
	/// <param name="states">待创建的数据。</param>
	/// <returns>插入确认任务。</returns>
	public async Task AddListAsync<TState>(IEnumerable<TState> states) where TState : BaseCacheState, new()
	{
		foreach (var state in new List<TState>(states)) await AddAsync(state);
	}

	/// <summary>
	/// 仅对没有快照的对象按编号判断新增或更新，旧快照不能复活已删除记录。
	/// </summary>
	/// <typeparam name="TState">需要保存的数据类型。</typeparam>
	/// <param name="state">待保存的数据。</param>
	/// <returns>已确认的状态。</returns>
	public async Task<TState> AddOrUpdateAsync<TState>(TState state) where TState : BaseCacheState, new()
	{
		if (!state.HasSnapshot && !await ReadMetadataAsync(state))
		{
			await AddAsync(state);
			return state;
		}

		return await UpdateAsync(state);
	}

	/// <summary>
	/// 保存单个状态，只有查询时确认不存在的新状态允许首次插入。
	/// </summary>
	/// <typeparam name="TState">需要保存的数据类型。</typeparam>
	/// <param name="state">需要写回的状态。</param>
	/// <returns>已确认的状态。</returns>
	public async Task<TState> UpdateAsync<TState>(TState state) where TState : BaseCacheState, new()
	{
		if (!await TryUpdateAsync(state, m_lifetimeIssuer.Token))
		{
			throw new InvalidOperationException($"[MongoDbService] 更新未命中或版本冲突，类型 {typeof(TState).Name}，编号 {state.Id}");
		}
		return state;
	}

	/// <summary>
	/// 逐条确认，批次部分命中时只清除已成功对象的待写标记。
	/// </summary>
	/// <typeparam name="TState">需要保存的数据类型。</typeparam>
	/// <param name="stateList">需要写回的状态。</param>
	/// <returns>实际命中或插入的数量，不含未修改的对象。</returns>
	public async Task<long> UpdateAsync<TState>(IEnumerable<TState> stateList) where TState : BaseCacheState, new()
	{
		var count = 0L;
		foreach (var state in new List<TState>(stateList))
		{
			if (state.IsModify() && await TryUpdateAsync(state, m_lifetimeIssuer.Token)) count++;
		}
		return count;
	}

	/// <summary>
	/// 读取独立构造的对象所缺少的创建信息和版本。
	/// </summary>
	/// <typeparam name="TState">需要保存的数据类型。</typeparam>
	/// <param name="state">独立构造的对象。</param>
	/// <returns>是否找到原记录。</returns>
	private async ValueTask<bool> ReadMetadataAsync<TState>(TState state) where TState : BaseCacheState, new()
	{
		var current = await FindAsync<TState>(state.Id, null, false);
		if (current == null) return false;

		state.CreateTime  = current.CreateTime;
		state.CreateId    = current.CreateId;
		state.UpdateCount = current.UpdateCount;
		state.UpdateTime  = current.UpdateTime;
		state.LoadFromDbPostHandler();
		state.MarkDirty();
		return true;
	}

	/// <summary>
	/// 区分查询生成的新状态、已加载记录和独立构造的更新请求。
	/// </summary>
	/// <typeparam name="TState">需要保存的数据类型。</typeparam>
	/// <param name="state">待写入的状态。</param>
	/// <param name="token">数据库关闭时取消。</param>
	/// <returns>是否已经保存或无需写入。</returns>
	private async ValueTask<bool> TryUpdateAsync<TState>(TState state, CancellationToken token) where TState : BaseCacheState, new()
	{
		if (!state.HasSnapshot && !await ReadMetadataAsync(state))
		{
			MetricsDataBaseHelper.WriteErrorCounter.Inc();
			return false;
		}
		return !state.IsModify() || await WriteAsync(state, state.IsNew, token);
	}

	/// <summary>
	/// 固定本次提交的文档。写入完成前对业务字段的新修改仍须保留。
	/// </summary>
	/// <typeparam name="TState">需要保存的数据类型。</typeparam>
	/// <param name="state">组件当前的数据。</param>
	/// <param name="insert">是否为首次插入。</param>
	/// <param name="token">数据库关闭时取消。</param>
	/// <returns>数据库是否确认成功。</returns>
	private async ValueTask<bool> WriteAsync<TState>(TState state, bool insert, CancellationToken token) where TState : BaseCacheState, new()
	{
		if (state.HasDefaultID()) throw new InvalidOperationException("[MongoDbService] 未分配文档编号");
		var collection = GetCollection(typeof(TState).Name);
		if (collection.Settings.WriteConcern?.IsAcknowledged == false)
			throw new InvalidOperationException("[MongoDbService] 业务写入必须启用数据库确认");

		var now      = TimeHelper.UnixTimeMilliseconds();
		var document = BsonSerializer.Deserialize<BsonDocument>(state.ToBytes());
		var version  = state.UpdateCount;
		if (insert && state.CreateTime == 0) document[nameof(state.CreateTime)] = now;
		document[nameof(state.UpdateTime)]  = now;
		document[nameof(state.UpdateCount)] = checked(version + 1);
		var saved = document.ToBson();
		try
		{
			if (insert)
			{
				await collection.InsertOneAsync(document, cancellationToken: token);
				MetricsDataBaseHelper.CreateCounterOptions.Inc();
			}
			else
			{
				var update = BuildUpdate<TState>(document);
				var result = await collection.UpdateOneAsync(UpdateFilter(state.Id, version), update, cancellationToken: token);
				if (!result.IsAcknowledged || result.MatchedCount != 1)
				{
					MetricsDataBaseHelper.WriteErrorCounter.Inc();
					return false;
				}
				MetricsDataBaseHelper.UpdateCounterOptions.Inc();
			}
		}
		catch
		{
			MetricsDataBaseHelper.WriteErrorCounter.Inc();
			throw;
		}

		state.CreateTime  = document[nameof(state.CreateTime)].AsInt64;
		state.UpdateTime  = now;
		state.UpdateCount = version + 1;
		state.Commit(saved);
		return true;
	}

	/// <summary>
	/// 只写当前版本已映射的字段，避免抹掉旧服的扩展数据。空集合和迁移后省略的旧口令必须从原文档移除。
	/// </summary>
	/// <typeparam name="TState">当前存档类型。</typeparam>
	/// <param name="document">已按驱动映射完成序列化并写入新版本号的文档。</param>
	/// <returns>与原版本条件一起执行的单次原子更新。</returns>
	private static UpdateDefinition<BsonDocument> BuildUpdate<TState>(BsonDocument document)
	{
		var map            = BsonClassMap.LookupClassMap(typeof(TState));
		var set            = new BsonDocument();
		BsonDocument unset = null;
		foreach (var member in map.AllMemberMaps)
		{
			if (member == map.IdMemberMap || member == map.ExtraElementsMemberMap) continue;
			var name = member.ElementName;
			if (document.TryGetValue(name, out var value)) set.Add(name, value);
			else (unset ??= new BsonDocument()).Add(name, 1);
		}

		var update = new BsonDocument("$set", set);
		if (unset != null) update.Add("$unset", unset);
		return update;
	}

	/// <summary>
	/// 校验原版本，兼容旧文档尚未写入更新次数的情况。
	/// </summary>
	/// <param name="id">文档编号。</param>
	/// <param name="version">读取时的版本。</param>
	/// <returns>仅匹配未删除且版本相同的文档。</returns>
	private static FilterDefinition<BsonDocument> UpdateFilter(long id, int version)
	{
		var filter = Builders<BsonDocument>.Filter;
		var match  = filter.Eq(nameof(BaseCacheState.UpdateCount), version);
		if (version == 0) match |= filter.Exists(nameof(BaseCacheState.UpdateCount), false);
		return filter.Eq("_id", id) & filter.Ne(nameof(BaseCacheState.IsDeleted), true) & match;
	}
}
