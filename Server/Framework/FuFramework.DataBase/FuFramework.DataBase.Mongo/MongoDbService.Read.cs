using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading.Tasks;
using FuFramework.Utility;
using FuFramework.Utility.Extensions;
using MongoDB.Entities;

// ReSharper disable once CheckNamespace
namespace FuFramework.DataBase.Mongo;

/// <summary>
/// 查询时建立原始快照，避免第一次修改被当成数据库内容。
/// </summary>
public sealed partial class MongoDbService
{
	/// <summary>
	/// 按角色编号和附加条件查询未删除的记录。
	/// </summary>
	/// <typeparam name="TState">缓存状态的类型，必须是BaseCacheState的子类，并具有无参数构造函数。</typeparam>
	/// <param name="id">要加载的缓存状态的ID。</param>
	/// <param name="filter">可选的过滤器，用于进一步限制查询结果的条件。</param>
	/// <param name="isCreateIfNotExists">是否创建不存在的文档</param>
	/// <returns>查询结果。未命中时按选项返回空引用或使用原编号的新状态。</returns>
	public async Task<TState> FindAsync<TState>(long id, Expression<Func<TState, bool>> filter = null, bool isCreateIfNotExists = true) where TState : BaseCacheState, new()
	{
		var defaultFindExpression = GetDefaultFindExpression(filter);
		var val = await m_mongoDbContext.Find<TState>().Match(defaultFindExpression).OneAsync(id, m_lifetimeIssuer.Token);
		if (!isCreateIfNotExists && val == null) return null;
		var isNew = val == null;
		if (val == null)
		{
			val = new TState
			{
				Id = id,
				CreateTime = TimeHelper.UnixTimeMilliseconds()
			};
		}
		val.LoadFromDbPostHandler(isNew);
		return val;
	}

	/// <summary>
	/// 查找单条记录，禁止创建时不会分配新编号。
	/// </summary>
	/// <typeparam name="TState">缓存状态的类型，必须是BaseCacheState的子类，并具有无参数构造函数。</typeparam>
	/// <param name="filter">查询条件，用于限制查找的结果。</param>
	/// <param name="isCreateIfNotExists">是否创建不存在的文档</param>
	/// <returns>查询结果。未命中时按选项返回空引用或分配新编号。</returns>
	public async Task<TState> FindAsync<TState>(Expression<Func<TState, bool>> filter, bool isCreateIfNotExists = true) where TState : BaseCacheState, new()
	{
		var defaultFindExpression = GetDefaultFindExpression(filter);
		var val = await m_mongoDbContext.Find<TState>().Match(defaultFindExpression).ExecuteSingleAsync(m_lifetimeIssuer.Token);
		if (!isCreateIfNotExists && val == null) return null;
		var isNew = val == null;
		if (val == null)
		{
			val = new TState
			{
				Id = IdGenerator.GetNextUniqueId(),
				CreateTime = TimeHelper.UnixTimeMilliseconds()
			};
		}
		val.LoadFromDbPostHandler(isNew);
		return val;
	}

	/// <summary>
	/// 异步查找满足指定条件的缓存状态列表。
	/// </summary>
	/// <typeparam name="TState">缓存状态的类型。</typeparam>
	/// <param name="filter">查询条件。</param>
	/// <returns>满足条件的缓存状态列表。</returns>
	public async Task<List<TState>> FindListAsync<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState, new()
	{
		var defaultFindExpression = GetDefaultFindExpression(filter);
		var list = await m_mongoDbContext.Find<TState>().Match(defaultFindExpression).ExecuteAsync(m_lifetimeIssuer.Token);
		foreach (var item in list)
		{
			item?.LoadFromDbPostHandler();
		}
		return list;
	}

	/// <summary>
	/// 以升序方式查找符合条件的第一个元素。
	/// </summary>
	/// <typeparam name="TState">实现ICacheState接口的类型。</typeparam>
	/// <param name="filter">过滤表达式。</param>
	/// <param name="sortExpression">排序字段表达式。</param>
	/// <returns>符合条件的第一个元素。</returns>
	public async Task<TState> FindSortAscendingFirstOneAsync<TState>(Expression<Func<TState, bool>> filter, Expression<Func<TState, object>> sortExpression) where TState : BaseCacheState, new()
	{
		var defaultFindExpression = GetDefaultFindExpression(filter);
		var obj = await m_mongoDbContext.Find<TState>().Match(defaultFindExpression).Sort(sortExpression, Order.Ascending)
			.Limit(1)
			.ExecuteSingleAsync(m_lifetimeIssuer.Token);
		obj?.LoadFromDbPostHandler();
		return obj;
	}

	/// <summary>
	/// 以降序方式查找符合条件的第一个元素。
	/// </summary>
	/// <typeparam name="TState">实现ICacheState接口的类型。</typeparam>
	/// <param name="filter">过滤表达式。</param>
	/// <param name="sortExpression">排序字段表达式。</param>
	/// <returns>符合条件的第一个元素。</returns>
	public async Task<TState> FindSortDescendingFirstOneAsync<TState>(Expression<Func<TState, bool>> filter, Expression<Func<TState, object>> sortExpression) where TState : BaseCacheState, new()
	{
		var defaultFindExpression = GetDefaultFindExpression(filter);
		var obj = await m_mongoDbContext.Find<TState>().Match(defaultFindExpression).Sort(sortExpression, Order.Descending)
			.Limit(1)
			.ExecuteSingleAsync(m_lifetimeIssuer.Token);
		obj?.LoadFromDbPostHandler();
		return obj;
	}

	/// <summary>
	/// 以降序方式查找符合条件的元素并进行分页。
	/// </summary>
	/// <typeparam name="TState">实现ICacheState接口的类型。</typeparam>
	/// <param name="filter">过滤表达式。</param>
	/// <param name="sortExpression">排序字段表达式。</param>
	/// <param name="pageIndex">页码，从0开始。</param>
	/// <param name="pageSize">每页数量，默认为10。</param>
	/// <returns>符合条件的元素列表。</returns>
	public async Task<List<TState>> FindSortDescendingAsync<TState>(Expression<Func<TState, bool>> filter, Expression<Func<TState, object>> sortExpression, int pageIndex = 0, int pageSize = 10) where TState : BaseCacheState, new()
	{
		if (pageIndex < 0)
		{
			pageIndex = 0;
		}
		if (pageSize <= 0)
		{
			pageSize = 10;
		}
		var defaultFindExpression = GetDefaultFindExpression(filter);
		var list = await m_mongoDbContext.Find<TState>().Match(defaultFindExpression).Sort(sortExpression, Order.Descending)
			.Skip(pageIndex * pageSize)
			.Limit(pageSize)
			.ExecuteAsync(m_lifetimeIssuer.Token);
		foreach (var item in list)
		{
			item?.LoadFromDbPostHandler();
		}
		return list;
	}

	/// <summary>
	/// 以升序方式查找符合条件的元素并进行分页。
	/// </summary>
	/// <typeparam name="TState">实现ICacheState接口的类型。</typeparam>
	/// <param name="filter">过滤表达式。</param>
	/// <param name="sortExpression">排序字段表达式。</param>
	/// <param name="pageIndex">页码，从0开始。</param>
	/// <param name="pageSize">每页数量，默认为10。</param>
	/// <returns>符合条件的元素列表。</returns>
	public async Task<List<TState>> FindSortAscendingAsync<TState>(Expression<Func<TState, bool>> filter, Expression<Func<TState, object>> sortExpression, int pageIndex = 0, int pageSize = 10) where TState : BaseCacheState, new()
	{
		if (pageIndex < 0)
		{
			pageIndex = 0;
		}
		if (pageSize <= 0)
		{
			pageSize = 10;
		}
		var defaultFindExpression = GetDefaultFindExpression(filter);
		var list = await m_mongoDbContext.Find<TState>().Match(defaultFindExpression).Sort(sortExpression, Order.Ascending)
			.Skip(pageIndex * pageSize)
			.Limit(pageSize)
			.ExecuteAsync(m_lifetimeIssuer.Token);
		foreach (var item in list)
		{
			item?.LoadFromDbPostHandler();
		}
		return list;
	}

	/// <summary>
	/// 统计符合条件且未删除的记录数。
	/// </summary>
	/// <param name="filter">查询条件</param>
	/// <typeparam name="TState">查询的数据类型。</typeparam>
	/// <returns>符合条件的记录数。</returns>
	public async Task<long> CountAsync<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState, new()
	{
		var defaultFindExpression = GetDefaultFindExpression(filter);
		return await m_mongoDbContext.CountAsync(defaultFindExpression, m_lifetimeIssuer.Token);
	}

	/// <summary>
	/// 获取默认的查询表达式。
	/// </summary>
	/// <typeparam name="TState">缓存状态的类型。</typeparam>
	/// <param name="filter">自定义查询表达式。</param>
	/// <returns>默认的查询表达式。</returns>
	private static Expression<Func<TState, bool>> GetDefaultFindExpression<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState
	{
		Expression<Func<TState, bool>> expression = state => !state.IsDeleted;
		if (filter != null)
		{
			expression = expression.And(filter);
		}
		return expression;
	}

	/// <summary>
	/// 判断是否存在符合条件的数据
	/// </summary>
	/// <param name="filter">条件</param>
	/// <returns>存在匹配记录时返回真。</returns>
	public async Task<bool> AnyAsync<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState, new()
	{
		filter = GetDefaultFindExpression(filter);
		return await m_mongoDbContext.Find<TState>().Match(filter).ExecuteAnyAsync(m_lifetimeIssuer.Token);
	}
}
