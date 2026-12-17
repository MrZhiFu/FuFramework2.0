#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// Hotfix 程序集反射工具（仅 Editor 调试面板使用）。
	/// 功能：
	///     1. 集中登记全部 Hotfix 类型全名——改热更类型名 / 命名空间只需修改本文件内对应属性的字面量，勿在各调试窗口写字面量；
	///     2. 统一经 ModuleManager.GetModule&lt;T&gt; 获取模块实例（静态 Instance 已废弃，仅保留转发兼容生成物）；
	///     3. 统一双程序集（`HotFix.Framework` → `HotFix.Game`）限定的类型解析。
	/// 注意：
	///     1. 本命名空间下存在同名工具类 <c>FuFramework.Core.Editor.Type</c>（Common/Misc/Type.cs），
	///        故本文件内 System.Type 一律写全限定名，避免解析到该工具类；
	///     2. 跨命名空间引用本类须用 using 别名（如 using HotfixReflection = FuFramework.Core.Editor.HotfixReflection;）。
	/// </summary>
	public static class HotfixReflection
	{
		/// <summary>
		/// 热更程序集名称（框架程序集在前，游戏程序集在后；类型按此顺序尝试解析）
		/// </summary>
		private static readonly string[] sr_hotfixAssemblyNames = { "HotFix.Framework", "HotFix.Game" };

		#region 类型解析

		/// <summary>
		/// 按类型全名解析热更程序集中的类型（未找到返回 null）
		/// </summary>
		/// <param name="typeFullName">热更类型全名（不含程序集限定）。</param>
		/// <returns>解析到的类型，未找到为 null。</returns>
		private static System.Type Resolve(string typeFullName)
		{
			if (string.IsNullOrEmpty(typeFullName)) return null;
			for (var i = 0; i < sr_hotfixAssemblyNames.Length; i++)
			{
				var type = System.Type.GetType($"{typeFullName}, {sr_hotfixAssemblyNames[i]}");
				if (type != null) return type;
			}
			return null;
		}

		/// <summary>
		/// Hotfix.Framework.Core.ModuleManager
		/// </summary>
		public static System.Type ModuleManager => Resolve("Hotfix.Framework.Core.ModuleManager");

		/// <summary>
		/// Hotfix.Framework.Core.ReferencePool（静态基座）
		/// </summary>
		public static System.Type ReferencePool => Resolve("Hotfix.Framework.Core.ReferencePool");

		/// <summary>
		/// Hotfix.Framework.Core.ReferencePoolInfo
		/// </summary>
		public static System.Type ReferencePoolInfo => Resolve("Hotfix.Framework.Core.ReferencePoolInfo");

		/// <summary>
		/// Hotfix.Framework.Event.EventModule
		/// </summary>
		public static System.Type EventModule => Resolve("Hotfix.Framework.Event.EventModule");

		/// <summary>
		/// Hotfix.Framework.Event.GameEventArgs
		/// </summary>
		public static System.Type GameEventArgs => Resolve("Hotfix.Framework.Event.GameEventArgs");

		/// <summary>
		/// Hotfix.Framework.Config.ConfigModule
		/// </summary>
		public static System.Type ConfigModule => Resolve("Hotfix.Framework.Config.ConfigModule");

		/// <summary>
		/// Hotfix.Framework.RedDot.RedDotModule
		/// </summary>
		public static System.Type RedDotModule => Resolve("Hotfix.Framework.RedDot.RedDotModule");

		/// <summary>
		/// Hotfix.Framework.RedDot.RedDotNode
		/// </summary>
		public static System.Type RedDotNode => Resolve("Hotfix.Framework.RedDot.RedDotNode");

		/// <summary>
		/// Hotfix.Framework.RedDot.RedDotKey
		/// </summary>
		public static System.Type RedDotKey => Resolve("Hotfix.Framework.RedDot.RedDotKey");

		/// <summary>
		/// Hotfix.Framework.ObjectPool.ObjectPoolModule
		/// </summary>
		public static System.Type ObjectPoolModule => Resolve("Hotfix.Framework.ObjectPool.ObjectPoolModule");

		/// <summary>
		/// Hotfix.Framework.ObjectPool.ObjectPoolBase
		/// </summary>
		public static System.Type ObjectPoolBase => Resolve("Hotfix.Framework.ObjectPool.ObjectPoolBase");

		/// <summary>
		/// Hotfix.Framework.ObjectPool.ObjectInfo
		/// </summary>
		public static System.Type ObjectInfo => Resolve("Hotfix.Framework.ObjectPool.ObjectInfo");

		/// <summary>
		/// Hotfix.Framework.Web.WebModule
		/// </summary>
		public static System.Type WebModule => Resolve("Hotfix.Framework.Web.WebModule");

		/// <summary>
		/// Hotfix.Framework.Web.WebModuleDebugInfo
		/// </summary>
		public static System.Type WebModuleDebugInfo => Resolve("Hotfix.Framework.Web.WebModuleDebugInfo");

		/// <summary>
		/// Hotfix.Framework.Web.WebLiveRequestInfo
		/// </summary>
		public static System.Type WebLiveRequestInfo => Resolve("Hotfix.Framework.Web.WebLiveRequestInfo");

		/// <summary>
		/// Hotfix.Framework.Web.WebLogEntry
		/// </summary>
		public static System.Type WebLogEntry => Resolve("Hotfix.Framework.Web.WebLogEntry");

		/// <summary>
		/// Hotfix.Framework.Web.WebJsonDataBase
		/// </summary>
		public static System.Type WebJsonDataBase => Resolve("Hotfix.Framework.Web.WebJsonDataBase");

		/// <summary>
		/// Hotfix.Framework.Web.WebPbData
		/// </summary>
		public static System.Type WebPbData => Resolve("Hotfix.Framework.Web.WebPbData");

		/// <summary>
		/// Hotfix.Framework.Timer.TimerModule
		/// </summary>
		public static System.Type TimerModule => Resolve("Hotfix.Framework.Timer.TimerModule");

		/// <summary>
		/// Hotfix.Framework.Timer.TimerInfo
		/// </summary>
		public static System.Type TimerInfo => Resolve("Hotfix.Framework.Timer.TimerInfo");

		/// <summary>
		/// Hotfix.Framework.Network.NetworkDebug（网络调试面板静态采集器，#if UNITY_EDITOR 条件编译）
		/// </summary>
		public static System.Type NetworkDebug => Resolve("Hotfix.Framework.Network.NetworkDebug");

		/// <summary>
		/// Hotfix.Framework.Network.NetworkModule（网络管理模块，调试分部含触发断线入口）
		/// </summary>
		public static System.Type NetworkModule => Resolve("Hotfix.Framework.Network.NetworkModule");

		/// <summary>
		/// Hotfix.Framework.Network.NetworkMessageRecord（网络调试记录条目）
		/// </summary>
		public static System.Type NetworkMessageRecord => Resolve("Hotfix.Framework.Network.NetworkMessageRecord");

		/// <summary>
		/// Hotfix.Framework.Localization.LocalizationModule（本地化管理模块，调试面板含语言切换验证入口）
		/// </summary>
		public static System.Type LocalizationModule => Resolve("Hotfix.Framework.Localization.LocalizationModule");

		/// <summary>
		/// Hotfix.Framework.Save.SaveModule（存档模块）
		/// </summary>
		public static System.Type SaveModule => Resolve("Hotfix.Framework.Save.SaveModule");

		/// <summary>
		/// Hotfix.Framework.Save.SaveService（存档服务）
		/// </summary>
		public static System.Type SaveService => Resolve("Hotfix.Framework.Save.SaveService");

		/// <summary>
		/// Hotfix.Framework.Save.SaveFileStore（存档文件读写）
		/// </summary>
		public static System.Type SaveFileStore => Resolve("Hotfix.Framework.Save.SaveFileStore");

		/// <summary>
		/// Hotfix.Framework.Save.SaveFileHeader（存档文件头）
		/// </summary>
		public static System.Type SaveFileHeader => Resolve("Hotfix.Framework.Save.SaveFileHeader");

		/// <summary>
		/// Hotfix.Framework.Save.ELoadStatus（存档读取状态枚举）
		/// </summary>
		public static System.Type ELoadStatus => Resolve("Hotfix.Framework.Save.ELoadStatus");

		/// <summary>
		/// Hotfix.Game.Save.SaveKeys（业务存档键常量）
		/// </summary>
		public static System.Type SaveKeys => Resolve("Hotfix.Game.Save.SaveKeys");

		/// <summary>
		/// 按约定解析存档键对应的存档 DTO 类型（Hotfix.Game.LocalData.{Key}Save；未找到返回 null）
		/// </summary>
		/// <param name="key">存档键（如 Player）。</param>
		/// <returns>DTO 类型；未找到为 null。</returns>
		public static System.Type ResolveSaveDto(string key)
		{
			return string.IsNullOrEmpty(key) ? null : Resolve($"Hotfix.Game.LocalData.{key}Save");
		}

		#endregion

		#region 模块实例获取

		/// <summary>
		/// 已记录过获取失败的模块类型（避免面板每个 GUI 事件重复刷屏）
		/// </summary>
		private static readonly HashSet<System.Type> sr_failedModuleTypes = new();

		/// <summary>
		/// 经 ModuleManager.GetModule&lt;T&gt; 泛型方法获取热更模块实例（统一入口，所有模块均适用）。
		/// 面板每帧可能调用：内部捕获异常并返回 null（首次失败每个类型记一条警告），避免中断 OnGUI。
		/// </summary>
		/// <param name="moduleType">模块类型。</param>
		/// <returns>模块实例，获取失败为 null。</returns>
		public static object GetModuleInstance(System.Type moduleType)
		{
			if (moduleType == null) return null;

			try
			{
				var moduleManagerType = ModuleManager;
				var getModuleMethod   = moduleManagerType?.GetMethod("GetModule", BindingFlags.Public | BindingFlags.Static);
				var instance          = getModuleMethod?.MakeGenericMethod(moduleType).Invoke(null, null);
				if (instance != null) sr_failedModuleTypes.Remove(moduleType);
				return instance;
			}
			catch (Exception e)
			{
				if (sr_failedModuleTypes.Add(moduleType))
				{
					FuLogger.LogWarning($"获取热更模块实例失败（{moduleType.Name}）：{e.InnerException?.Message ?? e.Message}");
				}

				return null;
			}
		}

		/// <summary>
		/// 经静态 Instance 属性获取热更模块实例（已废弃：静态 Instance 正在删除，请改用 <see cref="GetModuleInstance"/>）
		/// </summary>
		/// <param name="moduleType">模块类型。</param>
		/// <returns>模块实例，获取失败为 null。</returns>
		[System.Obsolete("静态 Instance 正在删除，请改用 HotfixReflection.GetModuleInstance(moduleType)")]
		public static object GetStaticInstance(System.Type moduleType)
		{
			if (moduleType == null) return null;

			var instanceProperty = moduleType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
			return instanceProperty?.GetValue(null);
		}

		#endregion
	}
}
#endif