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
	/// 场景管理模块的场景卸载部分：卸载场景并广播成败事件。
	/// </summary>
	public sealed partial class SceneModule : ModuleBase, ICancelAsync
	{
		#region 卸载场景

		/// <summary>
		/// 卸载场景。
		/// </summary>
		/// <param name="sceneAssetPath">场景资源路径。</param>
		/// <param name="userData">用户自定义数据。</param>
		public void UnloadScene(string sceneAssetPath, object userData = null)
		{
			if (string.IsNullOrEmpty(sceneAssetPath))
			{
				FuLogger.LogError("场景资源路径为空，已忽略本次卸载");
				return;
			}

			if (IsUnloading(sceneAssetPath))
			{
				FuLogger.LogError($"场景 '{sceneAssetPath}' 正在卸载中，已忽略本次卸载");
				return;
			}

			if (IsLoading(sceneAssetPath))
			{
				FuLogger.LogError($"场景 '{sceneAssetPath}' 正在加载中，已忽略本次卸载");
				return;
			}

			if (!m_loadedSceneDict.TryGetValue(sceneAssetPath, out var loadedScene))
			{
				FuLogger.LogError($"场景 '{sceneAssetPath}' 未加载，已忽略本次卸载");
				return;
			}

			// YooAsset 可能先释放句柄，完成事件必须使用卸载前的名称。
			var capturedToken = Token;
			var sceneHandle   = loadedScene.m_SceneHandle;
			var sceneName     = sceneHandle.SceneName;
			var unloadHandle  = sceneHandle.UnloadSceneAsync();
			m_loadedSceneDict.Remove(sceneAssetPath);
			m_unloadingSceneDict.Add(sceneAssetPath, sceneHandle);

			unloadHandle.Completed += OnUnloadCompleted;

			void OnUnloadCompleted(AsyncOperationBase operation)
			{
				if (capturedToken.IsCancellationRequested || capturedToken != Token)
				{
					if (!operation.Error.IsNullOrEmpty() && sceneHandle.IsValid) sceneHandle.Release();
					return;
				}

				if (!m_unloadingSceneDict.TryGetValue(sceneAssetPath, out var currentHandle) || currentHandle != sceneHandle) return;
				m_unloadingSceneDict.Remove(sceneAssetPath);

				if (operation.Error.IsNullOrEmpty())
				{
					FuLogger.LogInfo($"卸载场景 '{sceneName}' 成功！");
					EventRegister.Broadcast(UnloadSceneSuccessEventArgs.Create(sceneName, userData));
					return;
				}

				// 失败期间也可能发生外部卸载，只恢复仍驻留的原实例。
				if (sceneHandle.IsValid && loadedScene.m_Scene.isLoaded && !IsLoading(sceneAssetPath) && !IsLoaded(sceneAssetPath))
				{
					m_loadedSceneDict.Add(sceneAssetPath, loadedScene);
				}

				FuLogger.LogError($"卸载场景 '{sceneName}' 失败，错误信息 '{operation.Error}'。");
				EventRegister.Broadcast(UnloadSceneFailureEventArgs.Create(sceneName, userData));
			}
		}

		/// <summary>
		/// 同步 Single 切换或外部卸载，句柄释放由 YooAsset 负责。
		/// </summary>
		/// <param name="scene">已卸载的场景实例。</param>
		private void OnSceneUnloaded(UnityEngine.SceneManagement.Scene scene)
		{
			string unloadedPath = null;
			foreach (var pair in m_loadedSceneDict)
			{
				if (pair.Value.m_Scene != scene) continue;

				unloadedPath = pair.Key;
				break;
			}

			if (unloadedPath != null) m_loadedSceneDict.Remove(unloadedPath);
		}

		#endregion

	}
}
