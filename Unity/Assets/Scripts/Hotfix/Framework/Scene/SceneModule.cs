using System;
using System.Threading;
using YooAsset;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Event;
using System.Collections.Generic;
using AOT.Framework.Core.Utility;
using UnityEngine.SceneManagement;

// ReSharper disable once CheckNamespace
// ReSharper disable NotAccessedField.Local
// ReSharper disable UnusedMember.Global
namespace Hotfix.Framework.Scene
{
	/// <summary>
	/// 场景管理模块：配合资源管理模块加载/卸载场景，广播加载进度与成败事件。
	/// </summary>
	public sealed partial class SceneModule : ModuleBase, ICancelAsync
	{

		/// <summary>
		/// 封装场景加载中的数据
		/// </summary>
		private sealed class SceneHandleData
		{
			/// <summary>
			/// 场景加载句柄
			/// </summary>
			public readonly SceneHandle m_SceneHandle;

			/// <summary>
			/// 用户自定义数据
			/// </summary>
			public readonly object m_UserData;

			public SceneHandleData(SceneHandle sceneHandle, object userData)
			{
				m_SceneHandle = sceneHandle;
				m_UserData    = userData;
			}
		}

		/// <summary>
		/// 已加载场景的实例快照，YooAsset 可能在框架收到卸载通知前释放句柄。
		/// </summary>
		private readonly struct LoadedSceneData
		{
			/// <summary>
			/// 主动卸载使用的场景句柄。
			/// </summary>
			public readonly SceneHandle m_SceneHandle;

			/// <summary>
			/// 用于匹配卸载通知的 Unity 场景实例。
			/// </summary>
			public readonly UnityEngine.SceneManagement.Scene m_Scene;

			/// <summary>
			/// 记录加载成功时的场景实例。
			/// </summary>
			/// <param name="sceneHandle">已完成加载的句柄。</param>
			public LoadedSceneData(SceneHandle sceneHandle)
			{
				m_SceneHandle = sceneHandle;
				m_Scene       = sceneHandle.SceneObject;
			}
		}

		/// <summary>
		/// 正在加载中的场景路径集合（await 前置位）。
		/// m_loadingSceneDict 需在 await 完成后拿到 SceneHandle 才登记，await 期间无法拦截并发同路径加载；
		/// 此集合在 await 前占位，杜绝并发重复加载导致 Dictionary.Add 抛重复 key。
		/// </summary>
		private readonly HashSet<string> m_loadingSceneSet = new();

		/// <summary>
		/// 按场景资源路径登记已加载的句柄和实例。
		/// </summary>
		private readonly Dictionary<string, LoadedSceneData> m_loadedSceneDict = new();

		/// <summary>
		/// 正在加载的场景字典，Key为场景资源路径，Value为场景加载句柄数据
		/// </summary>
		private readonly Dictionary<string, SceneHandleData> m_loadingSceneDict = new();

		/// <summary>
		/// 正在卸载的场景字典，Key为场景资源路径，Value为场景加载句柄
		/// </summary>
		private readonly Dictionary<string, SceneHandle> m_unloadingSceneDict = new();

		/// <summary>
		/// 资源管理模块
		/// </summary>
		private AssetModule m_assetModule;

		/// <summary>
		/// 取消栅栏：内部 CTS + 在途计数 + 全部完成信号。每次 OnInit 重建（新生命周期 = 新 Token）。
		/// OnDispose 时 Cancel，在途场景加载随之取消；框架重启前经 CancelAllAsync 等待取消清理完成。
		/// </summary>
		private CancellationBarrier m_barrier = new();

		/// <summary>
		/// 取消令牌：模块销毁（OnDispose）后触发，在途操作观察它并中止。
		/// </summary>
		public CancellationToken Token => m_barrier.Token;

		/// <summary>
		/// 触发取消并等待在途操作完成清理后才返回。供框架重启取消清理。
		/// </summary>
		public UniTask CancelAsync() => m_barrier.CancelAsync();

		/// 事件订阅器
		private EventRegister EventRegister { get; set; }

		/// <summary>
		/// 初始化
		/// </summary>
		protected internal override void OnInit()
		{
			m_barrier     = new CancellationBarrier(); // 新生命周期 = 新 Token
			EventRegister = EventRegister.Create();
			m_assetModule = ModuleManager.GetModule<AssetModule>();

			SceneManager.activeSceneChanged += OnActiveSceneChanged;
			SceneManager.sceneUnloaded      += OnSceneUnloaded;
		}

		/// <summary>
		/// 释放
		/// </summary>
		protected internal override void OnDispose()
		{
			// 先退订：下方卸载场景会触发 activeSceneChanged，teardown 期间不得再广播业务事件
			SceneManager.activeSceneChanged -= OnActiveSceneChanged;
			SceneManager.sceneUnloaded      -= OnSceneUnloaded;

			m_barrier.Cancel(); // 随模块销毁取消在途场景加载

			// 反向遍历已加载的场景，卸载所有已加载的场景
			var loadedScenePaths = new string[m_loadedSceneDict.Count];
			m_loadedSceneDict.Keys.CopyTo(loadedScenePaths, 0);
			for (var i = loadedScenePaths.Length - 1; i >= 0; i--)
			{
				var loadedScenePath = loadedScenePaths[i];
				if (IsUnloading(loadedScenePath)) continue;
				UnloadScene(loadedScenePath);
			}

			m_loadedSceneDict.Clear();
			m_loadingSceneDict.Clear();
			m_unloadingSceneDict.Clear();
			m_loadingSceneSet.Clear(); // 若不清理，重启后 IsLoading 对旧路径恒 true，LoadSceneAsync 永久拒绝

			EventRegister.Release();
			EventRegister = null;
		}

		#region Get

		/// <summary>
		/// 检查场景资源是否存在。
		/// </summary>
		/// <param name="sceneAssetPath">要检查场景资源的名称。</param>
		/// <returns>场景资源是否存在。</returns>
		public bool HasScene(string sceneAssetPath)
		{
			if (string.IsNullOrEmpty(sceneAssetPath))
			{
				FuLogger.LogError("场景资源路径无效!");
				return false;
			}

			if (!sceneAssetPath.StartsWith("Assets/", StringComparison.Ordinal) || !sceneAssetPath.EndsWith(".unity", StringComparison.Ordinal))
			{
				FuLogger.LogError($"场景资源路径 '{sceneAssetPath}' 格式错误!");
				return false;
			}

			// 仅做资源存在性检查，绝不能用 LoadSceneAsync（会真正触发一次场景加载，且句柄无法释放）
			return m_assetModule.HasAssetPath(sceneAssetPath);
		}

		/// <summary>
		/// 获取场景是否已加载。
		/// </summary>
		/// <param name="sceneAssetPath">场景资源路径。</param>
		/// <returns>场景是否已加载。</returns>
		public bool IsLoaded(string sceneAssetPath)
		{
			if (string.IsNullOrEmpty(sceneAssetPath)) throw new InvalidOperationException("[SceneModule] 场景资源路径无效!");
			return m_loadedSceneDict.ContainsKey(sceneAssetPath);
		}

		/// <summary>
		/// 获取场景是否正在加载。
		/// </summary>
		/// <param name="sceneAssetPath">场景资源路径。</param>
		/// <returns>场景是否正在加载。</returns>
		public bool IsLoading(string sceneAssetPath)
		{
			if (string.IsNullOrEmpty(sceneAssetPath)) throw new InvalidOperationException("[SceneModule] 场景资源路径无效!");
			return m_loadingSceneSet.Contains(sceneAssetPath) || m_loadingSceneDict.ContainsKey(sceneAssetPath);
		}

		/// <summary>
		/// 获取场景是否正在卸载。
		/// </summary>
		/// <param name="sceneAssetPath">场景资源路径。</param>
		/// <returns>场景是否正在卸载。</returns>
		public bool IsUnloading(string sceneAssetPath)
		{
			if (string.IsNullOrEmpty(sceneAssetPath)) throw new InvalidOperationException("[SceneModule] 场景资源路径无效!");
			return m_unloadingSceneDict.ContainsKey(sceneAssetPath);
		}

		/// <summary>
		/// 获取场景名称。
		/// </summary>
		/// <param name="sceneAssetPath">场景资源路径。</param>
		/// <returns>场景名称。</returns>
		public string GetSceneName(string sceneAssetPath)
		{
			if (string.IsNullOrEmpty(sceneAssetPath))
			{
				FuLogger.LogError("场景资源路径无效!");
				return null;
			}

			var sceneNamePosition = sceneAssetPath.LastIndexOf('/');
			if (sceneNamePosition + 1 >= sceneAssetPath.Length)
			{
				FuLogger.LogError($"场景资源路径 '{sceneAssetPath}' 格式错误!");
				return null;
			}

			var sceneName = sceneAssetPath.Substring(sceneNamePosition + 1);
			sceneNamePosition = sceneName.LastIndexOf(".unity", StringComparison.Ordinal);
			if (sceneNamePosition > 0)
			{
				sceneName = sceneName.Substring(0, sceneNamePosition);
			}

			return sceneName;
		}

		/// <summary>
		/// 获取所有已加载场景的资源路径。
		/// </summary>
		/// <returns>已加载场景的资源路径。</returns>
		public string[] GetAllLoadedSceneAssetPaths()
		{
			var results = new string[m_loadedSceneDict.Count];
			m_loadedSceneDict.Keys.CopyTo(results, 0);
			return results;
		}

		/// <summary>
		/// 获取所有已加载场景的资源路径。
		/// </summary>
		/// <param name="results">已加载场景的资源路径。</param>
		public void GetAllLoadedSceneAssetPaths(List<string> results)
		{
			if (results == null)
			{
				FuLogger.LogError("结果列表为空，已忽略本次获取");
				return;
			}
			results.Clear();
			results.AddRange(m_loadedSceneDict.Keys);
		}

		/// <summary>
		/// 获取所有正在加载场景的资源路径。
		/// </summary>
		/// <returns>正在加载场景的资源路径。</returns>
		public string[] GetAllLoadingSceneAssetPaths()
		{
			var results = new string[m_loadingSceneSet.Count];
			m_loadingSceneSet.CopyTo(results);
			return results;
		}

		/// <summary>
		/// 获取所有正在加载场景的资源路径。
		/// </summary>
		/// <param name="results">正在加载场景的资源路径。</param>
		public void GetAllLoadingSceneAssetPaths(List<string> results)
		{
			if (results == null)
			{
				FuLogger.LogError("结果列表为空，已忽略本次获取");
				return;
			}
			results.Clear();
			results.AddRange(m_loadingSceneSet);
		}

		/// <summary>
		/// 获取所有正在卸载场景的资源路径。
		/// </summary>
		/// <returns>正在卸载场景的资源路径。</returns>
		public string[] GetAllUnloadingSceneAssetPaths()
		{
			var results = new string[m_unloadingSceneDict.Count];
			m_unloadingSceneDict.Keys.CopyTo(results, 0);
			return results;
		}

		/// <summary>
		/// 获取所有正在卸载场景的资源路径。
		/// </summary>
		/// <param name="results">正在卸载场景的资源路径。</param>
		public void GetAllUnloadingSceneAssetPaths(List<string> results)
		{
			if (results == null)
			{
				FuLogger.LogError("结果列表为空，已忽略本次获取");
				return;
			}
			results.Clear();
			results.AddRange(m_unloadingSceneDict.Keys);
		}

		#endregion

		#region Set

		/// <summary>
		/// 设置活动场景。Unity 触发 activeSceneChanged 后由 <see cref="OnActiveSceneChanged"/> 转播业务事件。
		/// </summary>
		/// <param name="activeScene">要激活的场景。</param>
		public void SetActiveScene(UnityEngine.SceneManagement.Scene activeScene) => SceneManager.SetActiveScene(activeScene);

		/// <summary>
		/// 活动场景变化回调：转播 <see cref="ActiveSceneChangedEventArgs"/>。
		/// </summary>
		/// <param name="lastActiveScene">上一个活动场景。</param>
		/// <param name="activeScene">新的活动场景。</param>
		private void OnActiveSceneChanged(UnityEngine.SceneManagement.Scene lastActiveScene, UnityEngine.SceneManagement.Scene activeScene)
		{
			EventRegister.Broadcast(ActiveSceneChangedEventArgs.Create(lastActiveScene, activeScene));
		}

		#endregion

	}
}
