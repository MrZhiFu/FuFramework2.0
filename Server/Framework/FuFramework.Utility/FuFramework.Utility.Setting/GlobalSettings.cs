using System;
using System.Collections.Generic;
using System.IO;
using FuFramework.Foundation.Json;
using FuFramework.Foundation.Logger;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Utility.Setting;

/// <summary>
/// 全局设置
/// </summary>
public static class GlobalSettings
{
	/// <summary>
	/// 存储应用设置的列表
	/// </summary>
	private static readonly List<AppSetting> sr_settings = new(16);

	/// <summary>
	/// 获取当前应用程序设置
	/// </summary>
	/// <remarks>
	/// 只能通过SetCurrentSetting方法设置，确保配置的安全性。
	/// 存储当前正在使用的应用程序配置信息。
	/// </remarks>
	public static AppSetting CurrentSetting { get; private set; }

	/// <summary>
	/// 是否运行中
	/// </summary>
	public static bool IsAppRunning { get; set; }

	/// <summary>
	/// 启动时间
	/// </summary>
	public static DateTime LaunchTime { get; set; }

	/// <summary>
	/// 加载启动配置
	/// </summary>
	/// <param name="path">配置文件路径</param>
	/// <exception cref="T:System.InvalidOperationException">当配置文件解析失败时抛出</exception>
	/// <exception cref="T:System.InvalidOperationException">当服务器ID不在合法范围内时抛出</exception>
	public static void Load(string path)
	{
		sr_settings.Clear();
		if (!File.Exists(path))
		{
			LogHelper.WarnConsole("未找到配置文件，尝试使用启动选项");
			return;
		}
		foreach (AppSetting item in JsonHelper.Deserialize<List<AppSetting>>(File.ReadAllText(path)) ?? throw new InvalidOperationException())
		{
			if (item.ServerId < GlobalConst.MinServerId || item.ServerId > GlobalConst.MaxServerId)
			{
				throw new InvalidOperationException($"[GlobalSettings] 服务器编号 {item.ServerId} 须在 {GlobalConst.MinServerId} 到 {GlobalConst.MaxServerId} 之间。");
			}
			sr_settings.Add(item);
		}
	}

	/// <summary>
	/// 设置当前应用程序设置
	/// </summary>
	/// <param name="setting">要设置的应用程序配置对象</param>
	/// <remarks>
	/// 此方法用于更新全局的当前设置。
	/// 通常在应用程序启动时或需要切换配置时调用。
	/// 该方法具有以下特点:
	/// 1. 运行中不能更换配置实例，停服后可重新设置
	/// 2. 不允许传入null值
	/// 3. 会自动校正SaveDataInterval的值，如果小于5000毫秒则使用默认值
	/// </remarks>
	/// <exception cref="T:System.ArgumentNullException">当传入的setting参数为null时抛出此异常</exception>
	public static void SetCurrentSetting(AppSetting setting)
	{
		if (CurrentSetting.IsNotNull() && !CurrentSetting.ShutdownToken.IsCancellationRequested)
		{
			if (!ReferenceEquals(CurrentSetting, setting)) throw new InvalidOperationException("[GlobalSettings] 运行中不能切换服务器配置");
			return;
		}
		ArgumentNullException.ThrowIfNull(setting);
		if (setting.SaveDataInterval < 5000)
		{
			setting.SaveDataInterval = GlobalConst.SaveIntervalInMilliSeconds;
		}
		CurrentSetting = setting;
	}

	/// <summary>
	/// 获取所有设置
	/// </summary>
	/// <returns>返回所有设置的列表</returns>
	public static List<AppSetting> GetSettings()
	{
		return new List<AppSetting>(sr_settings);
	}

	/// <summary>
	/// 根据服务器类型获取设置
	/// </summary>
	/// <param name="serverType">服务器类型</param>
	/// <returns>返回匹配的设置列表</returns>
	public static List<AppSetting> GetSettings(EServerType serverType)
	{
		var list = new List<AppSetting>();
		foreach (AppSetting setting in sr_settings)
		{
			if (Matches(setting.ServerType, serverType))
			{
				list.Add(setting);
			}
		}
		return list;
	}

	/// <summary>
	/// 根据服务器名称获取特定类型的设置
	/// </summary>
	/// <param name="serverName">服务器名称，用于匹配AppSetting中的ServerName属性</param>
	/// <typeparam name="T">设置类型，用于类型安全检查，确保返回正确的设置类型</typeparam>
	/// <returns>返回匹配的设置，如果没有找到则返回null。返回的设置可以被转换为类型T</returns>
	/// <exception cref="T:System.ArgumentNullException">当serverName为null时抛出此异常</exception>
	public static AppSetting GetSettingByServerName<T>(string serverName)
	{
		ArgumentNullException.ThrowIfNull(serverName, "serverName");
		foreach (AppSetting setting in sr_settings)
		{
			if (setting.ServerName == serverName)
			{
				return setting;
			}
		}
		return null;
	}

	/// <summary>
	/// 根据服务器Id获取特定类型的设置
	/// </summary>
	/// <param name="tagName">服务器Id，用于匹配AppSetting中的ServerId属性</param>
	/// <typeparam name="T">设置类型，用于类型安全检查，确保返回正确的设置类型</typeparam>
	/// <returns>返回匹配的设置，如果没有找到则返回null。返回的设置可以被转换为类型T</returns>
	/// <remarks>此方法不会对传入的serverId进行有效性验证，请确保传入的值在有效范围内</remarks>
	public static AppSetting GetSettingByServerId<T>(int tagName)
	{
		foreach (AppSetting setting in sr_settings)
		{
			if (setting.ServerId == tagName)
			{
				return setting;
			}
		}
		return null;
	}

	/// <summary>
	/// 根据服务器标签名称获取特定类型的设置
	/// </summary>
	/// <param name="tagName">服务器标签名称，用于匹配AppSetting中的TagName属性</param>
	/// <typeparam name="T">设置类型，用于类型安全检查，确保返回正确的设置类型</typeparam>
	/// <returns>返回匹配的设置，如果没有找到则返回null。返回的设置可以被转换为类型T</returns>
	/// <exception cref="T:System.ArgumentNullException">当tagName为null时抛出此异常</exception>
	public static AppSetting GetSettingByTagName<T>(string tagName)
	{
		ArgumentNullException.ThrowIfNull(tagName, "tagName");
		foreach (AppSetting setting in sr_settings)
		{
			if (setting.TagName == tagName)
			{
				return setting;
			}
		}
		return null;
	}

	/// <summary>
	/// 根据服务器类型获取特定类型的设置
	/// </summary>
	/// <param name="serverType">服务器类型</param>
	/// <typeparam name="T">设置类型</typeparam>
	/// <returns>返回匹配的设置，如果没有找到则返回null</returns>
	public static AppSetting GetSetting<T>(EServerType serverType)
	{
		foreach (AppSetting setting in sr_settings)
		{
			if (Matches(setting.ServerType, serverType))
			{
				return setting;
			}
		}
		return null;
	}

	/// <summary>
	/// 保持旧配置中的枚举数值，单独解释非位掩码的特殊值。
	/// </summary>
	/// <param name="role">配置声明的角色。</param>
	/// <param name="filter">希望查找的角色。</param>
	/// <returns>配置是否命中。</returns>
	private static bool Matches(EServerType role, EServerType filter)
	{
		if (role == EServerType.None || filter == EServerType.None) return false;
		if (role == EServerType.Client || filter == EServerType.Client) return role == filter;
		return role == EServerType.All || filter == EServerType.All || (role & filter) != 0;
	}
}
