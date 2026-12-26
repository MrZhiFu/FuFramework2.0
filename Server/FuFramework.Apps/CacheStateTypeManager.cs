// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Foundation.Hash;

// ReSharper disable once CheckNamespace
namespace FuFramework.Apps;

/// <summary>
/// 启动时注册业务存档类型，支持通过类型编号查找实体。
/// </summary>
public static class CacheStateTypeManager
{
	/// <summary>
	/// 按完整类型名算出的哈希值索引存档类型。
	/// </summary>
	private static readonly ConcurrentDictionary<long, Type> sr_types = new();

	/// <summary>
	/// 先配置 BSON 写入规则，再登记业务程序集中的所有缓存实体。
	/// </summary>
	public static void Init()
	{
		var assembly = typeof(AppsHandler).Assembly;
		BsonClassMapHelper.SetConvention();

		var types = assembly.GetTypes();
		foreach (var type in types)
		{
			var isImplWithInterface = type.IsImplWithInterface(typeof(ICacheState));
			if (isImplWithInterface)
			{
				sr_types.TryAdd(XxHashHelper.Hash32(type.ToString()), type);
				BsonClassMapHelper.RegisterClass(type);
			}
		}
	}

	/// <summary>
	/// 根据类型ID获取类型
	/// </summary>
	/// <param name="id">由完整类型名计算的 32 位哈希值。</param>
	/// <returns>已登记的存档类型，未命中时返回空。</returns>
	public static Type GetType(long id)
	{
		sr_types.TryGetValue(id, out var value);
		return value;
	}
}
