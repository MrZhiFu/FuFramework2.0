using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FuFramework.Core.Abstractions.Agent;
using FuFramework.Core.Abstractions.Events;
using FuFramework.Core.BaseHandler;
using FuFramework.Core.Components;
using FuFramework.Foundation.Logger;
using FuFramework.NetWork.Abstractions;
using FuFramework.NetWork.HTTP;
using FuFramework.Utility.Extensions;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Hotfix;

/// <summary>
/// 热更模块，负责热更新相关的初始化、卸载、解析DLL等工作。
/// </summary>
internal sealed partial class HotfixModule
{
	/// <summary>
	/// 角色类型到事件ID到监听者的映射。
	/// </summary>
	private readonly Dictionary<ushort, Dictionary<int, List<IEventListener>>> m_actorEvtListeners = new(512);

	/// <summary>
	/// 代理类型到代理包装类型的映射。
	/// </summary>
	private readonly Dictionary<Type, Type> m_agentAgentWrapperMap = new(512);

	/// <summary>
	/// 根据组件代理类型查找其所属组件。
	/// </summary>
	private readonly Dictionary<Type, Type> m_agentCompMap = new(512);

	/// <summary>
	/// 组件类型到代理类型的映射。
	/// </summary>
	private readonly Dictionary<Type, Type> m_compAgentMap = new(512);

	/// <summary>
	/// DLL路径。
	/// </summary>
	private readonly string m_dllPath;

	/// <summary>
	/// HTTP命令到处理器的映射。
	/// </summary>
	private readonly ConcurrentDictionary<string, BaseHttpHandler> m_httpHandlerMap = new();

	/// <summary>
	/// 消息ID到处理器类型的映射。
	/// </summary>
	private readonly ConcurrentDictionary<int, Type> m_tcpHandlerMap = new();

	/// <summary>
	/// 消息处理类型列表
	/// </summary>
	private readonly HashSet<Type> m_tcpHandlerTypes = new(512);

	/// <summary>
	/// 类型缓存。
	/// </summary>
	private readonly ConcurrentDictionary<string, object> m_typeCacheMap = new();

	/// <summary>
	/// 是否使用代理包装。
	/// </summary>
	private readonly bool m_useAgentWrapper = true;

	/// <summary>
	/// DLL加载器。
	/// </summary>
	private DllLoader m_dllLoader;

	/// <summary>
	/// 热更程序集。
	/// </summary>
	internal Assembly HotfixAssembly;

	/// <summary>
	/// 热更桥接接口。
	/// </summary>
	internal IHotfixBridge HotfixBridge { get; private set; }

	/// <summary>
	/// 构造函数，接受DLL路径。
	/// </summary>
	/// <param name="dllPath">DLL路径。</param>
	internal HotfixModule(string dllPath)
	{
		m_dllPath = dllPath;
	}

	/// <summary>
	/// 默认构造函数，初始化热更程序集并解析DLL。
	/// </summary>
	internal HotfixModule()
	{
		HotfixAssembly = Assembly.GetEntryAssembly();
		ParseDll();
	}

	/// <summary>
	/// 初始化热更模块。
	/// </summary>
	/// <param name="reload">是否重新加载。</param>
	/// <returns>初始化是否成功。</returns>
	internal bool Init(bool reload)
	{
		bool result = false;
		try
		{
			m_dllLoader = new DllLoader(m_dllPath);
			HotfixAssembly = m_dllLoader.HotfixDll;
			if (!reload)
			{
				LoadRefAssemblies();
			}
			ParseDll();
			if (HotfixBridge == null) throw new InvalidOperationException("没有找到热更启动入口");
			result = true;
		}
		catch (Exception value)
		{
			LogHelper.Error($"热更 DLL 初始化失败，异常类型 {value.GetType().Name}");
			if (!reload)
			{
				throw;
			}
		}
		return result;
	}

	/// <summary>
	/// 卸载热更模块。
	/// </summary>
	public void Unload()
	{
		if (m_dllLoader == null)
		{
			return;
		}
		m_dllLoader.Unload();
		m_dllLoader = null;
	}

	/// <summary>
	/// 加载引用的程序集。
	/// </summary>
	private void LoadRefAssemblies()
	{
		var hashSet = new HashSet<string>();
		foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			hashSet.Add(assembly.GetName().Name);
		}
		AssemblyName[] referencedAssemblies = HotfixAssembly.GetReferencedAssemblies();
		foreach (AssemblyName assemblyName in referencedAssemblies)
		{
			if (!hashSet.Contains(assemblyName.Name))
			{
				string text = Environment.CurrentDirectory + "/" + assemblyName.Name + ".dll";
				if (File.Exists(text))
				{
					Assembly.LoadFrom(text);
				}
			}
		}
	}

	/// <summary>
	/// 解析DLL中的类型并进行注册。
	/// </summary>
	private void ParseDll()
	{
		string fullName = typeof(IHotfixBridge).FullName;
		Type[] types = HotfixAssembly.GetTypes();
		foreach (Type type in types)
		{
			if (!AddAgent(type) && !AddEvent(type) && !AddTcpHandler(type) && !AddHttpHandler(type) && HotfixBridge.IsNull() && type.GetInterface(fullName) != null)
			{
				IHotfixBridge hotfixBridge = (IHotfixBridge)Activator.CreateInstance(type);
				HotfixBridge = hotfixBridge;
			}
			AddRpcHandler(type);
		}
	}

	/// <summary>
	/// 添加HTTP处理器。
	/// </summary>
	/// <param name="type">处理器类型。</param>
	/// <returns>是否添加成功。</returns>
	private bool AddHttpHandler(Type type)
	{
		if (!type.IsSubclassOf(typeof(BaseHttpHandler)))
		{
			return false;
		}
		HttpMessageMappingAttribute httpMessageMappingAttribute = (HttpMessageMappingAttribute)type.GetCustomAttribute(typeof(HttpMessageMappingAttribute));
		if (httpMessageMappingAttribute.IsNull())
		{
			return true;
		}
		BaseHttpHandler value = (BaseHttpHandler)Activator.CreateInstance(type);
		if (!m_httpHandlerMap.TryAdd(httpMessageMappingAttribute.OriginalCmd, value))
		{
			throw new Exception("HTTP处理器命令重复注册，命令:" + httpMessageMappingAttribute.OriginalCmd);
		}
		if (!m_httpHandlerMap.TryAdd(httpMessageMappingAttribute.StandardCmd, value))
		{
			throw new Exception("HTTP处理器命令重复注册，命令:" + httpMessageMappingAttribute.OriginalCmd);
		}
		return true;
	}

	/// <summary>
	/// 添加TCP处理器。
	/// </summary>
	/// <param name="type">处理器类型。</param>
	/// <returns>是否添加成功。</returns>
	private bool AddTcpHandler(Type type)
	{
		MessageMappingAttribute messageMappingAttribute = (MessageMappingAttribute)type.GetCustomAttribute(typeof(MessageMappingAttribute), inherit: true);
		if (messageMappingAttribute == null)
		{
			return false;
		}
		string fullName = type.FullName;
		if (fullName == null)
		{
			return false;
		}
		if (!type.IsSealed)
		{
			throw new InvalidOperationException(fullName + " 必须是标记为sealed的类");
		}
		if (!fullName.EndsWith("Handler"))
		{
			throw new Exception("消息处理器 必须以[Handler]结尾，" + fullName);
		}
		if (m_tcpHandlerTypes.Contains(messageMappingAttribute.MessageType))
		{
			LogHelper.Error("重复注册消息TCP处理器 类型:[" + type.FullName + "]");
			return false;
		}
		MessageIdAttribute MessageIdAttribute = (MessageIdAttribute)messageMappingAttribute.MessageType.GetCustomAttribute(typeof(MessageIdAttribute), inherit: true);
		if (MessageIdAttribute == null)
		{
			return false;
		}
		int messageId = MessageIdAttribute.MessageId;
		if (!m_tcpHandlerMap.TryAdd(messageId, type))
		{
			LogHelper.Error($"重复注册消息TCP处理器:[{messageId}] 消息:[{type}]");
		}
		m_tcpHandlerTypes.Add(messageMappingAttribute.MessageType);
		return true;
	}

	/// <summary>
	/// 添加事件监听者。
	/// </summary>
	/// <param name="type">监听者类型。</param>
	/// <returns>是否添加成功。</returns>
	private bool AddEvent(Type type)
	{
		if (!type.IsImplWithInterface(typeof(IEventListener)))
		{
			return false;
		}
		string fullName = type.FullName;
		if (fullName == null)
		{
			return false;
		}
		if (!type.IsSealed)
		{
			throw new InvalidOperationException(fullName + " 必须是标记为sealed的类");
		}
		if (!fullName.EndsWith("EventListener"))
		{
			throw new Exception("事件处理器 必须以[EventListener]结尾，" + fullName);
		}
		var eventInfo = type.GetCustomAttribute<EventInfoAttribute>();
		if (eventInfo == null)
		{
			throw new InvalidOperationException($"[HotfixModule] 监听器 {type.FullName} 没有指定事件");
		}

		var listener = (IEventListener)Activator.CreateInstance(type);
		var component = listener.AgentType.BaseType.GetGenericArguments()[0];
		var actorType = ComponentRegister.sr_ComponentActorDic[component];
		m_actorEvtListeners.GetOrAdd(actorType).GetOrAdd(eventInfo.EventId).Add(listener);
		return true;
	}

	/// <summary>
	/// 添加组件代理。
	/// </summary>
	/// <param name="type">代理类型。</param>
	/// <returns>是否添加成功。</returns>
	private bool AddAgent(Type type)
	{
		ArgumentNullException.ThrowIfNull(type, "type");
		if (!type.IsImplWithInterface(typeof(IComponentAgent)))
		{
			return false;
		}
		string fullName = type.FullName;
		if (fullName == null)
		{
			return false;
		}
		if (fullName == "FuFramework.Launcher.Logic.Server.ServerComp")
		{
			return false;
		}
		if (fullName.StartsWith("FuFramework.Hotfix.") && fullName.EndsWith("ComponentAgentWrapper"))
		{
			m_agentAgentWrapperMap[type.BaseType] = type;
			return true;
		}
		if (!fullName.EndsWith("ComponentAgent"))
		{
			throw new Exception("组件代理必须以ComponentAgent结尾，" + fullName);
		}
		Type type2 = type.BaseType.GetGenericArguments()[0];
		if (!m_compAgentMap.TryAdd(type2, type))
		{
			throw new MultiAgentImpException($"[HotfixModule] 组件 {type2.FullName} 有多个代理");
		}
		m_agentCompMap[type] = type2;
		return true;
	}

	/// <summary>
	/// 获取TCP处理器。
	/// </summary>
	/// <param name="msgId">消息ID。</param>
	/// <returns>TCP处理器实例。</returns>
	internal BaseMessageHandler GetTcpHandler(int msgId)
	{
		if (!m_tcpHandlerMap.TryGetValue(msgId, out var value))
		{
			return null;
		}
		object obj = Activator.CreateInstance(value);
		if (obj is BaseMessageHandler result)
		{
			return result;
		}
		throw new Exception("错误的TCP处理器类型，" + obj.GetType().FullName);
	}

	/// <summary>
	/// 获取HTTP处理器。
	/// </summary>
	/// <param name="cmd">命令。</param>
	/// <returns>HTTP处理器实例。</returns>
	internal BaseHttpHandler GetHttpHandler(string cmd)
	{
		if (m_httpHandlerMap.TryGetValue(cmd, out var value))
		{
			return value;
		}
		return null;
	}

	/// <summary>
	/// 获取HTTP处理器列表。
	/// </summary>
	/// <returns>HTTP处理器列表。</returns>
	internal List<BaseHttpHandler> GetListHttpHandler()
	{
		ICollection<BaseHttpHandler> values = m_httpHandlerMap.Values;
		List<BaseHttpHandler> list = new List<BaseHttpHandler>(values.Count / 2);
		foreach (BaseHttpHandler item in values)
		{
			if (!list.Contains(item))
			{
				list.Add(item);
			}
		}
		return list;
	}

	/// <summary>
	/// 获取组件代理。
	/// </summary>
	/// <param name="component">组件实例。</param>
	/// <typeparam name="T">代理类型。</typeparam>
	/// <returns>代理实例。</returns>
	internal T GetAgent<T>(BaseComponent component) where T : IComponentAgent
	{
		Type type = component.GetType();
		if (m_compAgentMap.TryGetValue(type, out var value))
		{
			T val = default(T);
			if (m_useAgentWrapper && m_agentAgentWrapperMap.TryGetValue(value, out var value2))
			{
				val = (T)Activator.CreateInstance(value2);
			}
			if (val.IsNull())
			{
				val = (T)Activator.CreateInstance(value);
			}
			if (val.IsNull())
			{
				throw new ArgumentNullException("agent");
			}
			val.SetOwner(component);
			return val;
		}
		throw new KeyNotFoundException("m_compAgentMap ===>type");
	}

	/// <summary>
	/// 查找事件监听者。
	/// </summary>
	/// <param name="actorType">角色类型。</param>
	/// <param name="eventId">事件ID。</param>
	/// <returns>事件监听者列表。</returns>
	internal List<IEventListener> FindListeners(ushort actorType, int eventId)
	{
		if (m_actorEvtListeners.TryGetValue(actorType, out var value) && value.TryGetValue(eventId, out var value2))
		{
			return value2;
		}
		return null;
	}

	/// <summary>
	/// 查找事件监听者。
	/// </summary>
	/// <param name="eventId">事件ID。</param>
	/// <returns>事件监听者列表。</returns>
	internal List<IEventListener> FindListeners(int eventId)
	{
		List<IEventListener> list = new List<IEventListener>(32);
		foreach (KeyValuePair<ushort, Dictionary<int, List<IEventListener>>> actorEvtListener in m_actorEvtListeners)
		{
			if (actorEvtListener.Value.TryGetValue(eventId, out var value))
			{
				list.AddRange(value);
			}
		}
		return list;
	}

	/// <summary>
	/// 获取实例（主要用于获取Event, Timer, Schedule的处理器实例）。
	/// </summary>
	/// <param name="typeName">类型名称。</param>
	/// <typeparam name="T">实例类型。</typeparam>
	/// <returns>实例对象。</returns>
	internal T GetInstance<T>(string typeName)
	{
		return (T)m_typeCacheMap.GetOrAdd(typeName, (string k) => HotfixAssembly.CreateInstance(k));
	}

	/// <summary>
	/// 获取代理类型。
	/// </summary>
	/// <param name="compType">组件类型。</param>
	/// <returns>代理类型。</returns>
	internal Type GetAgentType(Type compType)
	{
		m_compAgentMap.TryGetValue(compType, out var value);
		return value;
	}

	/// <summary>
	/// 获取组件类型。
	/// </summary>
	/// <param name="agentType">代理类型。</param>
	/// <returns>组件类型。</returns>
	internal Type GetComponentType(Type agentType)
	{
		m_agentCompMap.TryGetValue(agentType, out var value);
		return value;
	}
}
