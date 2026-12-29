using FuFramework.Core.Config;
using FuFramework.Foundation.Logger;

// ReSharper disable once CheckNamespace
namespace FuFramework.Config;

/// <summary>
/// 对外提供最近一次完整读入的配置表。
/// </summary>
public sealed class ConfigComponent
{
	/// <summary>
	/// 同一时刻只允许一次读表，避免较早发起的请求覆盖新版本。
	/// </summary>
	private readonly SemaphoreSlim m_loadGate = new(1, 1);

	/// <summary>
	/// 一次替换整个注册表，让读取方始终看到完整数据。
	/// </summary>
	private volatile ConfigManager m_configManager = new();

	/// <summary>
	/// 正式配置与加载中的候选配置各自保管自己的注册表。
	/// </summary>
	private ConfigComponent() { }

	/// <summary>
	/// 配置发布只接受宿主分配的快照编号，不接受远端路径。
	/// </summary>
	/// <param name="version">空值或 base 使用当前发行包。</param>
	/// <returns>配置二进制目录。</returns>
	public static string DataDirectory(string version)
	{
		if (string.IsNullOrEmpty(version) || version == "base") return Path.Combine(AppContext.BaseDirectory, "Data");
		var home = Environment.GetEnvironmentVariable("FU_CONFIG_HOME");
		if (!Guid.TryParseExact(version, "N", out _) || string.IsNullOrEmpty(home) || !Path.IsPathFullyQualified(home))
			throw new InvalidDataException("配置版本无效。");
		return Path.Combine(home, version, "Data");
	}

	/// <summary>
	/// 游戏逻辑查询配置的统一入口。
	/// </summary>
	public static ConfigComponent Instance { get; } = new();

	/// <summary>
	/// 首次读表后重复调用会复用已加载的表。显式重载时，只有全部表都成功才替换旧表。
	/// </summary>
	/// <param name="dataDirectory">本次读取的二进制配置目录。</param>
	/// <param name="cancellationToken">服务器停止时取消等待和文件读取。</param>
	/// <param name="reload">是否重新读取已经加载过的配置。</param>
	/// <returns>完整配置可用时完成，读取或解析失败时向调用者报告。</returns>
	public async ValueTask LoadConfigAsync(string dataDirectory, CancellationToken cancellationToken, bool reload = false)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
		await m_loadGate.WaitAsync(cancellationToken);
		try
		{
			if (!reload && m_configManager.IsLoaded) return;

			// 生成代码在读取文件前就会清空并逐张注册，不能把当前生效的注册表交给它。
			var candidate = new ConfigComponent();
			var tables = new TableManager();
			tables.Init(candidate);
			await tables.LoadAsync(async (file, _) =>
			{
				var path = Path.Combine(dataDirectory, file + ".bytes");
				return ByteBuf.Wrap(await File.ReadAllBytesAsync(path, cancellationToken));
			});

			cancellationToken.ThrowIfCancellationRequested();
			candidate.m_configManager.IsLoaded = true;
			m_configManager = candidate.m_configManager;
			LogHelper.Info($"配置加载成功，共 {m_configManager.Count} 张表");
		}
		finally
		{
			m_loadGate.Release();
		}
	}

	/// <summary>
	/// 读取指定类型的配置表。
	/// </summary>
	/// <typeparam name="T">生成的表类型。</typeparam>
	/// <returns>已注册的配置表，尚未注册时返回默认值。</returns>
	public T GetConfig<T>() where T : IDataTable
	{
		return m_configManager.GetConfig(typeof(T).Name) is T table ? table : default;
	}

	/// <summary>
	/// 检查指定类型的配置表是否已注册。
	/// </summary>
	/// <typeparam name="T">生成的表类型。</typeparam>
	/// <returns>已注册时返回真。</returns>
	public bool HasConfig<T>() where T : IDataTable
	{
		return m_configManager.HasConfig(typeof(T).Name);
	}

	/// <summary>
	/// 移除一张表，下次加载时会重新读取全部表。
	/// </summary>
	/// <typeparam name="T">要移除的表类型。</typeparam>
	/// <returns>实际移除了一张表时返回真。</returns>
	public bool RemoveConfig<T>() where T : IDataTable
	{
		return m_configManager.RemoveConfig(typeof(T).Name);
	}

	/// <summary>
	/// 清空当前实例中的所有配置。
	/// </summary>
	public void RemoveAllConfigs()
	{
		m_configManager.RemoveAllConfigs();
	}

	/// <summary>
	/// 供生成的表管理器登记一张配置表。
	/// </summary>
	/// <param name="configName">生成的表类型名。</param>
	/// <param name="dataTable">新建的表实例。</param>
	public void Add(string configName, IDataTable dataTable)
	{
		m_configManager.AddConfig(configName, dataTable);
	}
}
