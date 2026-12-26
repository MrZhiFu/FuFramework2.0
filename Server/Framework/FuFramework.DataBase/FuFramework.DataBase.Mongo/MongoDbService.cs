using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.DataBase.Abstractions;
using FuFramework.Foundation.Logger;
using FuFramework.Utility;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Entities;

// ReSharper disable once CheckNamespace
namespace FuFramework.DataBase.Mongo;

/// <summary>
/// MongoDB 数据库连接及索引管理。
/// </summary>
public sealed partial class MongoDbService : IDatabaseService
{
	/// <summary>
	/// 供外部批量写入时使用，允许彼此独立的文档并行提交。
	/// </summary>
	public static readonly BulkWriteOptions BulkWriteOptions = new BulkWriteOptions
	{
		IsOrdered = false
	};

	/// <summary>
	/// 关闭连接时中止尚未完成的数据库写入。
	/// </summary>
	private readonly CancellationTokenSource m_lifetimeIssuer = new();

	/// <summary>
	/// 负责过滤已软删除的文档。
	/// </summary>
	private MongoDbContext m_mongoDbContext;

	/// <summary>
	/// 已成功打开的数据库。
	/// </summary>
	public IMongoDatabase CurrentDatabase { get; private set; }

	/// <summary>
	/// 连接数据库，失败日志只记录异常类型。
	/// </summary>
	/// <param name="dbOptions">数据库配置选项</param>
	/// <returns>返回数据库是否初始化成功</returns>
	public async Task<bool> Open(DbOptions dbOptions)
	{
		try
		{
			ArgumentNullException.ThrowIfNull(dbOptions.ConnectionString, "ConnectionString");
			ArgumentNullException.ThrowIfNull(dbOptions.Name, "Name");
			var settings = MongoClientSettings.FromConnectionString(dbOptions.ConnectionString);
			await DB.InitAsync(dbOptions.Name, settings);
			m_mongoDbContext = new MongoDbContext();
			CurrentDatabase = DB.Database(dbOptions.Name);
			LogHelper.Info("初始化MongoDB服务完成");
			return true;
		}
		catch (Exception exception)
		{
			LogHelper.Error($"初始化MongoDB服务失败，异常类型 {exception.GetType().Name}");
			return false;
		}
	}

	/// <summary>
	/// 关闭MongoDB连接。
	/// </summary>
	public void Close()
	{
		m_lifetimeIssuer.Cancel();
		m_mongoDbContext?.Session?.Dispose();
	}

	/// <summary>
	/// 在首次写入前等待唯一索引就绪。已有数据冲突时拒绝继续写入。
	/// </summary>
	/// <typeparam name="TState">需要建立约束的文档类型。</typeparam>
	/// <param name="field">文档中的唯一字段名。</param>
	/// <returns>索引创建或确认任务。</returns>
	public async ValueTask EnsureUniqueIndexAsync<TState>(string field) where TState : BaseCacheState
	{
		var collection = CurrentDatabase.GetCollection<TState>(typeof(TState).Name);
		var model = new CreateIndexModel<TState>(Builders<TState>.IndexKeys.Ascending(field), new CreateIndexOptions { Unique = true });
		await collection.Indexes.CreateOneAsync(model, cancellationToken: m_lifetimeIssuer.Token);
	}

	/// <summary>
	/// 获取指定类型的MongoDB集合。
	/// </summary>
	/// <typeparam name="TState">文档的类型。</typeparam>
	/// <param name="settings">集合的设置。</param>
	/// <returns>指定类型的MongoDB集合。</returns>
	private IMongoCollection<TState> GetCollection<TState>(MongoCollectionSettings settings = null) where TState : class, ICacheState, new()
	{
		return CurrentDatabase.GetCollection<TState>(typeof(TState).Name, settings);
	}

	/// <summary>
	/// 获取指定类型的MongoDB集合。
	/// </summary>
	/// <param name="collectionName">集合名称。</param>
	/// <param name="settings">集合的设置。</param>
	/// <returns>指定类型的MongoDB集合。</returns>
	private IMongoCollection<BsonDocument> GetCollection(string collectionName, MongoCollectionSettings settings = null)
	{
		return CurrentDatabase.GetCollection<BsonDocument>(collectionName, settings);
	}

	/// <summary>
	/// 根据条件删除单条数据(软删除)
	/// </summary>
	/// <param name="filter">查询条件表达式</param>
	/// <typeparam name="TState">数据类型,必须继承自BaseCacheState</typeparam>
	/// <returns>返回修改的记录数</returns>
	public async Task<long> DeleteAsync<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState, new()
	{
		var state = await FindAsync(filter, false);
		if (state == null) return 0;
		state.DeleteTime = TimeHelper.UnixTimeMilliseconds();
		state.IsDeleted = true;
		return (await m_mongoDbContext.Update<TState>().Match((TState m) => m.Id == state.Id).Modify((TState x) => x.IsDeleted, state.IsDeleted)
			.Modify((TState x) => x.DeleteTime, state.DeleteTime)
			.ExecuteAsync(m_lifetimeIssuer.Token)).ModifiedCount;
	}

	/// <summary>
	/// 根据条件批量删除数据(软删除)
	/// </summary>
	/// <param name="filter">查询条件表达式</param>
	/// <typeparam name="TState">数据类型,必须继承自BaseCacheState</typeparam>
	/// <returns>返回修改的记录数</returns>
	public async Task<long> DeleteListAsync<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState, new()
	{
		var bulkUpdate = m_mongoDbContext.Update<TState>();
		var obj = await FindListAsync(filter);
		var deleteTime = TimeHelper.UnixTimeMilliseconds();
		foreach (var item in obj)
		{
			item.DeleteTime = deleteTime;
			item.IsDeleted = true;
			bulkUpdate.MatchID(item.Id).Modify((TState x) => x.IsDeleted, item.IsDeleted).Modify((TState x) => x.DeleteTime, item.DeleteTime)
				.AddToQueue();
		}
		return (await bulkUpdate.ExecuteAsync(m_lifetimeIssuer.Token)).ModifiedCount;
	}

	/// <summary>
	/// 根据ID列表批量删除数据(软删除)
	/// </summary>
	/// <param name="ids">要删除的ID列表</param>
	/// <typeparam name="TState">数据类型,必须继承自BaseCacheState</typeparam>
	/// <returns>返回修改的记录数</returns>
	public async Task<long> DeleteListIdAsync<TState>(IEnumerable<long> ids) where TState : BaseCacheState, new()
	{
		var update = m_mongoDbContext.Update<TState>();
		var value = TimeHelper.UnixTimeMilliseconds();
		foreach (var id in ids)
		{
			update.MatchID(id).Modify((TState x) => x.IsDeleted, value: true).Modify((TState x) => x.DeleteTime, value)
				.AddToQueue();
		}
		return (await update.ExecuteAsync(m_lifetimeIssuer.Token)).ModifiedCount;
	}

	/// <summary>
	/// 删除指定对象(软删除)
	/// </summary>
	/// <param name="state">要删除的对象</param>
	/// <typeparam name="TState">数据类型,必须继承自BaseCacheState</typeparam>
	/// <returns>返回修改的记录数</returns>
	public async Task<long> DeleteAsync<TState>(TState state) where TState : BaseCacheState, new()
	{
		state.DeleteTime = TimeHelper.UnixTimeMilliseconds();
		state.IsDeleted = true;
		return (await m_mongoDbContext.Update<TState>().Match((TState m) => m.Id == state.Id).Modify((TState x) => x.IsDeleted, state.IsDeleted)
			.Modify((TState x) => x.DeleteTime, state.DeleteTime)
			.ExecuteAsync(m_lifetimeIssuer.Token)).ModifiedCount;
	}

	/// <summary>
	/// 按索引名称判断是否已经创建。
	/// </summary>
	/// <param name="indexes">服务器返回的索引列表。</param>
	/// <param name="name">目标索引名称。</param>
	/// <returns>是否已有同名索引。</returns>
	private static bool ContainsIndex(IEnumerable<BsonDocument> indexes, string name)
	{
		foreach (var index in indexes)
		{
			if (index["name"].AsString.StartsWith(name, StringComparison.Ordinal)) return true;
		}
		return false;
	}

	/// <summary>
	/// 创建索引
	/// </summary>
	/// <param name="collectionName">集合名</param>
	/// <param name="index">索引键</param>
	/// <param name="asc">升序为真，降序为假。</param>
	/// <returns>创建的索引名，已有匹配项时返回空字符串。</returns>
	public string CreateIndex(string collectionName, string index, bool asc = true)
	{
		var indexes = GetCollection(collectionName).Indexes;
		using var asyncCursor = indexes.List();
		while (asyncCursor.MoveNext())
		{
			if (!ContainsIndex(asyncCursor.Current, index))
			{
				return indexes.CreateOne(new CreateIndexModel<BsonDocument>(asc ? Builders<BsonDocument>.IndexKeys.Ascending((BsonDocument doc) => doc[index]) : Builders<BsonDocument>.IndexKeys.Descending((BsonDocument doc) => doc[index])));
			}
		}
		return string.Empty;
	}

	/// <summary>
	/// 创建索引
	/// </summary>
	/// <param name="collectionName">集合名</param>
	/// <param name="index">索引键</param>
	/// <param name="asc">升序为真，降序为假。</param>
	/// <returns>创建的索引名，已有匹配项时返回空字符串。</returns>
	public async Task<string> CreateIndexAsync(string collectionName, string index, bool asc = true)
	{
		var mgr = GetCollection(collectionName).Indexes;
		using var list = await mgr.ListAsync(m_lifetimeIssuer.Token);
		while (await list.MoveNextAsync())
		{
			if (!ContainsIndex(list.Current, index))
			{
				return await mgr.CreateOneAsync(new CreateIndexModel<BsonDocument>(asc ? Builders<BsonDocument>.IndexKeys.Ascending((BsonDocument doc) => doc[index]) : Builders<BsonDocument>.IndexKeys.Descending((BsonDocument doc) => doc[index])));
			}
		}
		return string.Empty;
	}

	/// <summary>
	/// 更新索引
	/// </summary>
	/// <param name="collectionName">集合名</param>
	/// <param name="index">索引键</param>
	/// <param name="asc">升序为真，降序为假。</param>
	/// <returns>创建的索引名，已有匹配项时返回空字符串。</returns>
	public string UpdateIndex(string collectionName, string index, bool asc = true)
	{
		return GetCollection(collectionName).Indexes.CreateOne(new CreateIndexModel<BsonDocument>(asc ? Builders<BsonDocument>.IndexKeys.Ascending((BsonDocument doc) => doc[index]) : Builders<BsonDocument>.IndexKeys.Descending((BsonDocument doc) => doc[index])));
	}

	/// <summary>
	/// 更新索引
	/// </summary>
	/// <param name="collectionName">集合名</param>
	/// <param name="index">索引键</param>
	/// <param name="asc">升序为真，降序为假。</param>
	/// <returns>创建的索引名，已有匹配项时返回空字符串。</returns>
	public async Task<string> UpdateIndexAsync(string collectionName, string index, bool asc = true)
	{
		return await GetCollection(collectionName).Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(asc ? Builders<BsonDocument>.IndexKeys.Ascending((BsonDocument doc) => doc[index]) : Builders<BsonDocument>.IndexKeys.Descending((BsonDocument doc) => doc[index])));
	}

	/// <summary>
	/// 删除索引
	/// </summary>
	/// <param name="collectionName">集合名</param>
	/// <param name="index">索引键</param>
	public void DropIndex(string collectionName, string index)
	{
		GetCollection(collectionName).Indexes.DropOne(index);
	}

	/// <summary>
	/// 删除索引
	/// </summary>
	/// <param name="collectionName">集合名</param>
	/// <param name="index">索引键</param>
	/// <returns>索引删除确认任务。</returns>
	public Task DropIndexAsync(string collectionName, string index)
	{
		return GetCollection(collectionName).Indexes.DropOneAsync(index, m_lifetimeIssuer.Token);
	}

	/// <summary>
	/// 创建索引
	/// </summary>
	/// <param name="index">索引键</param>
	/// <param name="key">指定索引字段的表达式。</param>
	/// <param name="asc">升序为真，降序为假。</param>
	/// <returns>创建的索引名，已有匹配项时返回空字符串。</returns>
	public string CreateIndex<TState>(string index, Expression<Func<TState, object>> key, bool asc = true) where TState : class, ICacheState, new()
	{
		var indexes = GetCollection<TState>().Indexes;
		using var asyncCursor = indexes.List();
		while (asyncCursor.MoveNext())
		{
			if (!ContainsIndex(asyncCursor.Current, index))
			{
				return indexes.CreateOne(new CreateIndexModel<TState>(asc ? Builders<TState>.IndexKeys.Ascending(key) : Builders<TState>.IndexKeys.Descending(key)));
			}
		}
		return string.Empty;
	}

	/// <summary>
	/// 创建索引
	/// </summary>
	/// <param name="index">索引键</param>
	/// <param name="key">指定索引字段的表达式。</param>
	/// <param name="asc">升序为真，降序为假。</param>
	/// <returns>创建的索引名，已有匹配项时返回空字符串。</returns>
	public async Task<string> CreateIndexAsync<TState>(string index, Expression<Func<TState, object>> key, bool asc = true) where TState : class, ICacheState, new()
	{
		var mgr = GetCollection<TState>().Indexes;
		using var list = await mgr.ListAsync(m_lifetimeIssuer.Token);
		while (await list.MoveNextAsync())
		{
			if (!ContainsIndex(list.Current, index))
			{
				return await mgr.CreateOneAsync(new CreateIndexModel<TState>(asc ? Builders<TState>.IndexKeys.Ascending(key) : Builders<TState>.IndexKeys.Descending(key)));
			}
		}
		return string.Empty;
	}

	/// <summary>
	/// 更新索引
	/// </summary>
	/// <param name="key">指定索引字段的表达式。</param>
	/// <param name="asc">升序为真，降序为假。</param>
	/// <returns>创建的索引名，已有匹配项时返回空字符串。</returns>
	public string UpdateIndex<TState>(Expression<Func<TState, object>> key, bool asc = true) where TState : class, ICacheState, new()
	{
		return GetCollection<TState>().Indexes.CreateOne(new CreateIndexModel<TState>(asc ? Builders<TState>.IndexKeys.Ascending(key) : Builders<TState>.IndexKeys.Descending(key)));
	}

	/// <summary>
	/// 更新索引
	/// </summary>
	/// <param name="key">指定索引字段的表达式。</param>
	/// <param name="asc">升序为真，降序为假。</param>
	/// <returns>创建的索引名，已有匹配项时返回空字符串。</returns>
	public async Task<string> UpdateIndexAsync<TState>(Expression<Func<TState, object>> key, bool asc = true) where TState : class, ICacheState, new()
	{
		return await GetCollection<TState>().Indexes.CreateOneAsync(new CreateIndexModel<TState>(asc ? Builders<TState>.IndexKeys.Ascending(key) : Builders<TState>.IndexKeys.Descending(key)));
	}
}
