// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Config;

/// <summary>
/// 类型ID接口
/// </summary>
public interface ITypeId
{
	/// <summary>
	/// 获取类型ID
	/// </summary>
	/// <returns>配置生成器分配给当前数据类型的编号。</returns>
	int GetTypeId();
}
