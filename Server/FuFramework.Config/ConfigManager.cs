using System.Collections.Concurrent;
using FuFramework.Core.Config;

// ReSharper disable once CheckNamespace
namespace FuFramework.Config;

/// <summary>
/// 保存同一批读入的配置表，按生成的类型名查找。
/// </summary>
internal sealed class ConfigManager : IConfigManager
{
	/// <summary>
	/// 已登记的表，表名区分大小写。
	/// </summary>
	private readonly ConcurrentDictionary<string, IDataTable> m_configDatas = new(StringComparer.Ordinal);

	/// <summary>
	/// 当前批次是否已全部读完且没有手动移除过表。
	/// </summary>
	internal bool IsLoaded { get; set; }

	/// <summary>
	/// 已登记的表数量。
	/// </summary>
	public int Count => m_configDatas.Count;

	/// <summary>
	/// 检查指定名称的表是否存在。
	/// </summary>
	/// <param name="configName">要查询的表名。</param>
	/// <returns>已登记时返回真。</returns>
	public bool HasConfig(string configName)
	{
		return m_configDatas.ContainsKey(configName);
	}

	/// <summary>
	/// 登记一张表，保留首次登记的同名表。
	/// </summary>
	/// <param name="configName">生成的表类型名。</param>
	/// <param name="configValue">要登记的表实例。</param>
	public void AddConfig(string configName, IDataTable configValue)
	{
		m_configDatas.TryAdd(configName, configValue);
	}

	/// <summary>
	/// 按名称移除一张表并标记本批配置不再齐全。
	/// </summary>
	/// <param name="configName">要移除的表名。</param>
	/// <returns>确实移除一张表时返回真。</returns>
	public bool RemoveConfig(string configName)
	{
		if (!m_configDatas.TryRemove(configName, out _)) return false;
		IsLoaded = false;
		return true;
	}

	/// <summary>
	/// 按生成的表名查询。
	/// </summary>
	/// <param name="configName">要查询的表名。</param>
	/// <returns>已登记的表，找不到时返回空引用。</returns>
	public IDataTable GetConfig(string configName)
	{
		return m_configDatas.TryGetValue(configName, out var value) ? value : null;
	}

	/// <summary>
	/// 移除本批所有表，允许下次重新加载。
	/// </summary>
	public void RemoveAllConfigs()
	{
		m_configDatas.Clear();
		IsLoaded = false;
	}
}
