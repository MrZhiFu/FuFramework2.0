using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Foundation.Logger;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Abstractions.Events;
using FuFramework.Core.BaseHandler;
using FuFramework.Core.Components;
using FuFramework.NetWork.HTTP;
using FuFramework.Utility.Extensions;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Hotfix;

/// <summary>
/// 热更新管理器
/// </summary>
public static class HotfixManager
{
	/// <summary>
	/// 标识是否正在进行热更新操作
	/// </summary>
	internal static bool DoingHotfix => !sr_oldModuleMap.IsEmpty;

	/// <summary>
	/// 当前使用的热更新模块
	/// </summary>
	private static volatile HotfixModule s_module;

	/// <summary>
	/// 基础配置信息
	/// </summary>
	private static AppSetting s_baseSetting;

	/// <summary>
	/// 存储旧的热更新模块的映射表，用于处理热更新过渡期间的请求
	/// </summary>
	private static readonly ConcurrentDictionary<int, HotfixModule> sr_oldModuleMap = new ConcurrentDictionary<int, HotfixModule>();

	/// <summary>
	/// 序列化装载和停服，避免两个请求同时替换当前版本。
	/// </summary>
	private static readonly SemaphoreSlim sr_loadGate = new(1, 1);

	/// <summary>
	/// 首次启动的桥持有实际监听端口，最后由同一个实例关闭。
	/// </summary>
	private static HotfixModule s_host;

	/// <summary>
	/// 旧模块延迟释放期间仍可能有业务正在执行。
	/// </summary>
	private static readonly List<ValueTask> sr_pendingUnloads = new();

	/// <summary>
	/// 同一进程内顺序分配旧模块编号，避免对象哈希冲突。
	/// </summary>
	private static int s_version;

	/// <summary>
	/// 最近一次成功发布的版本目录名。
	/// </summary>
	public static string CurrentVersion { get; private set; }

	/// <summary>
	/// 空的事件监听器列表，用于在找不到监听器时返回
	/// </summary>
	private static readonly List<IEventListener> sr_emptyListenerList = new List<IEventListener>();

	/// <summary>
	/// 热更新程序集
	/// </summary>
	public static Assembly HotfixAssembly => s_module?.HotfixAssembly;

	/// <summary>
	/// 最近一次热更新重载的时间
	/// </summary>
	public static DateTime ReloadTime { get; private set; }

	/// <summary>
	/// 加载热更新模块
	/// </summary>
	/// <param name="setting">应用程序配置</param>
	/// <param name="dllPath">热更新程序集路径，默认为hotfix</param>
	/// <param name="hotfixDllName">热更新程序集名称</param>
	/// <param name="dllVersion">Dll版本.当不为空的时候会优先加载指定的Dll.替换 dllPath 参数</param>
	/// <returns>返回是否加载成功</returns>
	public static async Task<bool> LoadHotfixModule(AppSetting setting, string dllVersion = "", string dllPath = "hotfix", string hotfixDllName = "FuFramework.Hotfix.dll")
	{
		dllPath.CheckNotNullOrEmptyOrWhiteSpace("dllPath");
		hotfixDllName.CheckNotNullOrEmptyOrWhiteSpace("hotfixDllName");
		if (!await sr_loadGate.WaitAsync(0)) return false;
		try
		{
			var reload = s_module != null;
			var activeSetting = reload ? s_baseSetting : setting;
			if (activeSetting == null || activeSetting.ShutdownToken.IsCancellationRequested) return false;
			var directory = string.IsNullOrEmpty(dllVersion) ? dllPath : dllVersion;
			var candidate = new HotfixModule(Path.Combine(Environment.CurrentDirectory, directory, hotfixDllName));
			if (!candidate.Init(reload))
			{
				candidate.Unload();
				return false;
			}

			if (!await Load(candidate, activeSetting, reload)) return false;
			CurrentVersion = Path.GetFileName(Path.TrimEndingDirectorySeparator(directory));
			ReloadTime = DateTime.Now;
			LogHelper.InfoConsole($"热更生效版本 {CurrentVersion}");
			return true;
		}
		finally
		{
			sr_loadGate.Release();
		}
	}

	/// <summary>
	/// 初次启动需要先提供组件注册表，热更时则等待候选桥确认后再发布。
	/// </summary>
	/// <param name="candidate">新加载的模块。</param>
	/// <param name="setting">首次启动的配置。</param>
	/// <param name="reload">是否替换已有模块。</param>
	/// <returns>候选模块是否成功接管请求。</returns>
	private static async ValueTask<bool> Load(HotfixModule candidate, AppSetting setting, bool reload)
	{
		if (!reload)
		{
			s_baseSetting = setting;
			s_host = s_module = candidate;
			return await candidate.HotfixBridge.OnLoadSuccess(setting, false);
		}

		try
		{
			if (!await candidate.HotfixBridge.OnLoadSuccess(setting, true) || setting.ShutdownToken.IsCancellationRequested)
			{
				candidate.Unload();
				return false;
			}
		}
		catch (Exception error)
		{
			candidate.Unload();
			LogHelper.Error($"热更入口执行失败，保留 {CurrentVersion}，异常类型 {error.GetType().Name}");
			return false;
		}

		var key = ++s_version;
		sr_oldModuleMap[key] = s_module;
		s_module = candidate;
		Actors.ActorManager.ClearAgent();
		for (var i = sr_pendingUnloads.Count - 1; i >= 0; i--)
		{
			if (!sr_pendingUnloads[i].IsCompleted) continue;
			await sr_pendingUnloads[i];
			sr_pendingUnloads.RemoveAt(i);
		}
		sr_pendingUnloads.Add(RetireAsync(key, setting.ShutdownToken));
		return true;
	}

	/// <summary>
	/// 给旧代理留出退出时间，停服时提前结束等待并由宿主收回所有模块。
	/// </summary>
	/// <param name="key">已退出服务的模块序号。</param>
	/// <param name="token">宿主停止令牌。</param>
	/// <returns>旧注册表已移除，卸载失败会记录日志。</returns>
	private static async ValueTask RetireAsync(int key, CancellationToken token)
	{
		try
		{
			await Task.Delay(TimeSpan.FromMinutes(10), token);
		}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
		{
			return;
		}
		if (sr_oldModuleMap.TryRemove(key, out var old) && old != s_host)
		{
			Unload(old);
		}
	}

	/// <summary>
	/// 记录单个模块卸载失败，继续收回其余模块。
	/// </summary>
	/// <param name="module">已经退出服务的模块。</param>
	private static void Unload(HotfixModule module)
	{
		try
		{
			module.Unload();
		}
		catch (Exception error)
		{
			LogHelper.Error($"热更模块卸载失败，异常类型 {error.GetType().Name}");
		}
	}

	/// <summary>
	/// 由持有端口的原始桥停止接入和保存数据，待清理完成后释放全部注册表。
	/// </summary>
	/// <param name="message">停止原因。</param>
	/// <returns>停服过程，存档失败向上传递。</returns>
	public static async Task Stop(string message = "")
	{
		await sr_loadGate.WaitAsync();
		var host = s_host;
		if (host == null)
		{
			sr_loadGate.Release();
			return;
		}
		try
		{
			s_baseSetting.AppRunning = false;
			await host.HotfixBridge.Stop(message);
		}
		finally
		{
			try
			{
				foreach (var pending in sr_pendingUnloads) await pending;
				sr_pendingUnloads.Clear();
				foreach (var old in sr_oldModuleMap.Values)
				{
					if (old != host) Unload(old);
				}
				sr_oldModuleMap.Clear();
				if (s_module != host) Unload(s_module);
				Unload(host);
				s_host = s_module = null;
				s_baseSetting = null;
				CurrentVersion = null;
			}
			finally
			{
				sr_loadGate.Release();
			}
		}
	}

	/// <summary>
	/// 获取组件对应的代理类型
	/// </summary>
	/// <param name="compType">已登记的组件类型。</param>
	/// <returns>对应的代理类型，未注册时为空。</returns>
	internal static Type GetAgentType(Type compType)
	{
		if (sr_oldModuleMap.IsEmpty)
		{
			return s_module.GetAgentType(compType);
		}
		Assembly assembly = compType.Assembly;
		foreach (KeyValuePair<int, HotfixModule> item in sr_oldModuleMap)
		{
			HotfixModule value = item.Value;
			if (assembly == value.HotfixAssembly)
			{
				return value.GetAgentType(compType);
			}
		}
		return s_module.GetAgentType(compType);
	}

	/// <summary>
	/// 获取代理对应的组件类型
	/// </summary>
	/// <param name="agentType">当前或过渡期的代理类型。</param>
	/// <returns>对应的组件类型，未注册时为空。</returns>
	internal static Type GetComponentType(Type agentType)
	{
		if (sr_oldModuleMap.IsEmpty)
		{
			return s_module.GetComponentType(agentType);
		}
		Assembly assembly = agentType.Assembly;
		foreach (KeyValuePair<int, HotfixModule> item in sr_oldModuleMap)
		{
			HotfixModule value = item.Value;
			if (assembly == value.HotfixAssembly)
			{
				return value.GetComponentType(agentType);
			}
		}
		return s_module.GetComponentType(agentType);
	}

	/// <summary>
	/// 获取组件的代理实例
	/// </summary>
	/// <param name="component">组件实例</param>
	/// <param name="refAssemblyType">引用程序集类型</param>
	/// <typeparam name="T">代理类型</typeparam>
	/// <returns>返回代理实例</returns>
	public static T GetAgent<T>(BaseComponent component, Type refAssemblyType) where T : IComponentAgent
	{
		if (sr_oldModuleMap.IsEmpty)
		{
			return s_module.GetAgent<T>(component);
		}
		Assembly assembly = typeof(T).Assembly;
		Assembly assembly2 = refAssemblyType?.Assembly;
		foreach (KeyValuePair<int, HotfixModule> item in sr_oldModuleMap)
		{
			HotfixModule value = item.Value;
			if (assembly == value.HotfixAssembly || assembly2 == value.HotfixAssembly)
			{
				return value.GetAgent<T>(component);
			}
		}
		return s_module.GetAgent<T>(component);
	}

	/// <summary>
	/// 获取TCP消息处理器
	/// </summary>
	/// <param name="msgId">消息ID</param>
	/// <returns>返回对应的消息处理器</returns>
	public static BaseMessageHandler GetTcpHandler(int msgId)
	{
		return s_module.GetTcpHandler(msgId);
	}

	/// <summary>
	/// 获取HTTP消息处理器
	/// </summary>
	/// <param name="cmd">HTTP命令</param>
	/// <returns>返回对应的HTTP处理器</returns>
	public static BaseHttpHandler GetHttpHandler(string cmd)
	{
		return s_module.GetHttpHandler(cmd);
	}

	/// <summary>
	/// 获取所有HTTP消息处理器列表
	/// </summary>
	/// <returns>返回HTTP处理器列表</returns>
	public static List<BaseHttpHandler> GetListHttpHandler()
	{
		return s_module.GetListHttpHandler();
	}

	/// <summary>
	/// 获取指定Actor类型和事件ID的事件监听器列表
	/// </summary>
	/// <param name="actorType">Actor类型</param>
	/// <param name="eventId">事件ID</param>
	/// <returns>返回监听器列表，如果没有则返回空列表</returns>
	public static List<IEventListener> FindListeners(ushort actorType, int eventId)
	{
		return s_module.FindListeners(actorType, eventId) ?? sr_emptyListenerList;
	}

	/// <summary>
	/// 获取指定事件ID的事件监听器列表
	/// </summary>
	/// <param name="eventId">事件ID</param>
	/// <returns>返回监听器列表，如果没有则返回空列表</returns>
	public static List<IEventListener> FindListeners(int eventId)
	{
		return s_module.FindListeners(eventId) ?? sr_emptyListenerList;
	}

	/// <summary>
	/// 获取指定类型的实例
	/// 主要用于获取Event,Timer, Schedule的Handler实例
	/// </summary>
	/// <typeparam name="T">实例类型</typeparam>
	/// <param name="typeName">类型名称</param>
	/// <param name="refAssemblyType">引用程序集类型</param>
	/// <returns>返回指定类型的实例，如果类型名称为空则返回默认值</returns>
	public static T GetInstance<T>(string typeName, Type refAssemblyType = null)
	{
		if (string.IsNullOrEmpty(typeName))
		{
			return default(T);
		}
		if (sr_oldModuleMap.IsEmpty)
		{
			return s_module.GetInstance<T>(typeName);
		}
		Assembly assembly = refAssemblyType?.Assembly;
		foreach (KeyValuePair<int, HotfixModule> item in sr_oldModuleMap)
		{
			HotfixModule value = item.Value;
			if (assembly == value.HotfixAssembly)
			{
				return value.GetInstance<T>(typeName);
			}
		}
		return s_module.GetInstance<T>(typeName);
	}
}
