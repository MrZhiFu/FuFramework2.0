using MongoDB.Entities;

// ReSharper disable once CheckNamespace
namespace FuFramework.DataBase.Mongo;

/// <summary>
/// 查询缓存记录时统一过滤已标记删除的数据。
/// </summary>
internal sealed class MongoDbContext : DBContext
{
	/// <summary>
	/// 为缓存记录及其子类设置删除标记过滤条件。
	/// </summary>
	public MongoDbContext()
	{
		SetGlobalFilterForBaseClass((BaseCacheState m) => m.IsDeleted == false);
	}
}
