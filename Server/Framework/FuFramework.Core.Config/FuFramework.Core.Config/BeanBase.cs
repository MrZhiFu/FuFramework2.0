// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Config;

/// <summary>
/// 供生成的配置数据类实现类型编号查询。
/// </summary>
public abstract class BeanBase : ITypeId
{
	/// <summary>
	/// 获取类型ID
	/// </summary>
	/// <returns>配置生成器分配给当前数据类型的编号。</returns>
	public abstract int GetTypeId();
}
