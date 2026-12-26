using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

// ReSharper disable once CheckNamespace
namespace FuFramework.DataBase.Mongo;

/// <summary>
/// 缓存数据对象
/// </summary>
[BsonIgnoreExtraElements(true, Inherited = true)]
public class CacheState : BaseCacheState
{
	/// <summary>
	/// 将对象序列化转换为字节数组
	/// </summary>
	/// <returns>当前记录按 MongoDB 映射规则生成的 BSON 数据。</returns>
	public override byte[] ToBytes()
	{
		return this.ToBson();
	}
}
