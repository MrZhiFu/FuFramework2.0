using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading.Tasks;
using FuFramework.DataBase.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.DataBase;

/// <summary>
/// 游戏数据库静态工具类,提供对数据库的基本操作封装
/// </summary>
public static class GameDb
{
	/// <summary>
	/// 数据库服务实现实例
	/// </summary>
	private static IDatabaseService s_dbServiceImplementation;

	/// <summary>
	/// 初始化GameDb
	/// </summary>
	/// <typeparam name="T">数据库服务的具体实现类型,必须实现IDatabaseService接口且有无参构造函数</typeparam>
	/// <param name="dbOptions">数据库配置选项</param>
	/// <exception cref="T:System.ArgumentNullException">当  ConnectionString 或 Name 为null时抛出</exception>
	/// <returns>返回数据库是否初始化成功</returns>
	public static async Task<bool> Init<T>(DbOptions dbOptions) where T : IDatabaseService, new()
	{
		ArgumentNullException.ThrowIfNull(dbOptions, "dbOptions");
		ArgumentNullException.ThrowIfNull(dbOptions.ConnectionString, "ConnectionString");
		ArgumentNullException.ThrowIfNull(dbOptions.Name, "Name");
		s_dbServiceImplementation = new T();
		return await s_dbServiceImplementation.Open(dbOptions);
	}

	/// <summary>
	/// 以指定类型获取数据库服务实例
	/// </summary>
	/// <typeparam name="T">要转换的数据库服务类型,必须实现IDatabaseService接口</typeparam>
	/// <returns>转换后的数据库服务实例</returns>
	/// <exception cref="T:System.InvalidCastException">当类型转换失败时抛出</exception>
	public static T As<T>() where T : IDatabaseService
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return (T)s_dbServiceImplementation;
	}

	/// <summary>
	/// 关闭数据库连接
	/// </summary>
	public static void Close()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		s_dbServiceImplementation.Close();
	}

	/// <summary>
	/// 查找与指定过滤器匹配的文档列表
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="filter">用于筛选文档的Lambda表达式</param>
	/// <returns>匹配的文档列表</returns>
	public static Task<List<TState>> FindListAsync<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.FindListAsync(filter);
	}

	/// <summary>
	/// 计算与指定过滤器匹配的文档数量
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="filter">用于筛选文档的Lambda表达式</param>
	/// <returns>匹配的文档数量</returns>
	public static Task<long> CountAsync<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.CountAsync(filter);
	}

	/// <summary>
	/// 以升序方式查找符合条件的第一个元素
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="filter">用于筛选文档的Lambda表达式</param>
	/// <param name="sortExpression">用于指定排序字段的Lambda表达式</param>
	/// <returns>符合条件的第一个元素,如果没有匹配项则返回null</returns>
	public static Task<TState> FindSortAscendingFirstOneAsync<TState>(Expression<Func<TState, bool>> filter, Expression<Func<TState, object>> sortExpression) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.FindSortAscendingFirstOneAsync(filter, sortExpression);
	}

	/// <summary>
	/// 以降序方式查找符合条件的第一个元素
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="filter">用于筛选文档的Lambda表达式</param>
	/// <param name="sortExpression">用于指定排序字段的Lambda表达式</param>
	/// <returns>符合条件的第一个元素,如果没有匹配项则返回null</returns>
	public static Task<TState> FindSortDescendingFirstOneAsync<TState>(Expression<Func<TState, bool>> filter, Expression<Func<TState, object>> sortExpression) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.FindSortDescendingFirstOneAsync(filter, sortExpression);
	}

	/// <summary>
	/// 以降序方式查找符合条件的元素并进行分页
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="filter">用于筛选文档的Lambda表达式</param>
	/// <param name="sortExpression">用于指定排序字段的Lambda表达式</param>
	/// <param name="pageIndex">页码,从0开始</param>
	/// <param name="pageSize">每页数量,默认为10</param>
	/// <returns>分页后的文档列表</returns>
	public static Task<List<TState>> FindSortDescendingAsync<TState>(Expression<Func<TState, bool>> filter, Expression<Func<TState, object>> sortExpression, int pageIndex = 0, int pageSize = 10) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.FindSortDescendingAsync(filter, sortExpression, pageIndex, pageSize);
	}

	/// <summary>
	/// 以升序方式查找符合条件的元素并进行分页
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="filter">用于筛选文档的Lambda表达式</param>
	/// <param name="sortExpression">用于指定排序字段的Lambda表达式</param>
	/// <param name="pageIndex">页码,从0开始</param>
	/// <param name="pageSize">每页数量,默认为10</param>
	/// <returns>分页后的文档列表</returns>
	public static Task<List<TState>> FindSortAscendingAsync<TState>(Expression<Func<TState, bool>> filter, Expression<Func<TState, object>> sortExpression, int pageIndex = 0, int pageSize = 10) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.FindSortAscendingAsync(filter, sortExpression, pageIndex, pageSize);
	}

	/// <summary>
	/// 根据ID加载指定的文档
	/// 找不到时仅在允许创建的情况下返回待插入的文档。
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState且有无参构造函数</typeparam>
	/// <param name="id">要查找的文档ID</param>
	/// <param name="filter">可选的附加过滤条件</param>
	/// <param name="isCreateIfNotExists">是否创建不存在的文档</param>
	/// <returns>命中时返回文档，未命中时根据创建选项返回空文档或空引用。</returns>
	public static Task<TState> FindAsync<TState>(long id, Expression<Func<TState, bool>> filter = null, bool isCreateIfNotExists = true) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.FindAsync(id, filter, isCreateIfNotExists);
	}

	/// <summary>
	/// 查找与指定过滤器匹配的单个文档
	/// 找不到时仅在允许创建的情况下返回待插入的文档。
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="filter">用于筛选文档的Lambda表达式</param>
	/// <param name="isCreateIfNotExists">是否创建不存在的文档</param>
	/// <returns>匹配的文档，未命中时根据创建选项返回空文档或空引用。</returns>
	public static Task<TState> FindAsync<TState>(Expression<Func<TState, bool>> filter, bool isCreateIfNotExists = true) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.FindAsync(filter, isCreateIfNotExists);
	}

	/// <summary>
	/// 更新指定的文档
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="state">要更新的文档实例</param>
	/// <returns>更新后的文档</returns>
	public static Task<TState> UpdateAsync<TState>(TState state) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.UpdateAsync(state);
	}

	/// <summary>
	/// 保存单个文档。已有记录保留创建信息，新记录采用插入。
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="state">要保存的文档实例</param>
	/// <returns>保存操作的结果</returns>
	public static Task SaveOneAsync<TState>(TState state) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.AddOrUpdateAsync(state);
	}

	/// <summary>
	/// 添加或更新文档(如果存在则更新,不存在则添加)
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState且有无参构造函数</typeparam>
	/// <param name="state">要保存或更新的文档实例</param>
	/// <returns>保存或更新后的文档</returns>
	public static Task<TState> AddOrUpdateAsync<TState>(TState state) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.AddOrUpdateAsync(state);
	}

	/// <summary>
	/// 批量保存多个文档到数据库
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="states">要保存的文档集合</param>
	/// <returns>保存操作的任务</returns>
	public static Task AddListAsync<TState>(IEnumerable<TState> states) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.AddListAsync(states);
	}

	/// <summary>
	/// 批量更新多个文档
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="stateList">要更新的文档集合</param>
	/// <returns>成功更新的文档数量</returns>
	public static Task<long> UpdateAsync<TState>(IEnumerable<TState> stateList) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.UpdateAsync(stateList);
	}

	/// <summary>
	/// 检查是否存在符合条件的文档
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="filter">用于筛选文档的Lambda表达式</param>
	/// <returns>如果存在匹配的文档则返回true,否则返回false</returns>
	public static Task<bool> AnyAsync<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.AnyAsync(filter);
	}

	/// <summary>
	/// 删除符合条件的文档
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="filter">用于筛选要删除文档的Lambda表达式</param>
	/// <returns>成功删除的文档数量</returns>
	public static Task<long> DeleteAsync<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.DeleteAsync(filter);
	}

	/// <summary>
	/// 删除指定的文档
	/// </summary>
	/// <typeparam name="TState">文档的类型,必须继承自BaseCacheState</typeparam>
	/// <param name="state">要删除的文档实例</param>
	/// <returns>成功删除的文档数量</returns>
	public static Task<long> DeleteAsync<TState>(TState state) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return s_dbServiceImplementation.DeleteAsync(state);
	}

	/// <summary>
	/// 根据条件批量删除数据(软删除)
	/// </summary>
	/// <param name="filter">查询条件表达式</param>
	/// <typeparam name="TState">数据类型,必须继承自BaseCacheState</typeparam>
	/// <returns>返回修改的记录数</returns>
	public static async Task<long> DeleteListAsync<TState>(Expression<Func<TState, bool>> filter) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return await s_dbServiceImplementation.DeleteListAsync(filter);
	}

	/// <summary>
	/// 根据ID列表批量删除数据(软删除)
	/// </summary>
	/// <param name="ids">要删除的ID列表</param>
	/// <typeparam name="TState">数据类型,必须继承自BaseCacheState</typeparam>
	/// <returns>返回修改的记录数</returns>
	public static async Task<long> DeleteListIdAsync<TState>(IEnumerable<long> ids) where TState : BaseCacheState, new()
	{
		ArgumentNullException.ThrowIfNull(s_dbServiceImplementation, "s_dbServiceImplementation");
		return await s_dbServiceImplementation.DeleteListIdAsync<TState>(ids);
	}
}
