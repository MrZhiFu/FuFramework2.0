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

			if (!IsLoaded(sceneAssetPath))
			{
				FuLogger.LogError($"场景 '{sceneAssetPath}' 未加载，已忽略本次卸载");
				return;
			}

			if (!m_loadedSceneDict.TryGetValue(sceneAssetPath, out var sceneOperationHandle)) return;

			var unloadHandle = sceneOperationHandle.UnloadSceneAsync();
			m_loadedSceneDict.Remove(sceneAssetPath);
			m_unloadingSceneDict.Add(sceneAssetPath, sceneOperationHandle);

			unloadHandle.Completed += OnUnloadSceneOperationHandleOnCompleted;
			return;

			// 卸载场景资源完成回调
			void OnUnloadSceneOperationHandleOnCompleted(AsyncOperationBase asyncOperationBase)
			{
				if (asyncOperationBase.Error.IsNullOrEmpty())
				{
					// 卸载成功
					m_unloadingSceneDict.TryGetValue(sceneAssetPath, out var sceneHandle);
					if (sceneHandle == null) return;
					FuLogger.LogInfo($"卸载场景 '{sceneHandle.SceneName}' 成功！");
					var unloadSceneSuccessEventArgs = UnloadSceneSuccessEventArgs.Create(sceneHandle.SceneName, userData);
					m_unloadingSceneDict.Remove(sceneAssetPath);
					m_loadedSceneDict.Remove(sceneAssetPath);
					EventRegister.Broadcast(unloadSceneSuccessEventArgs);
				}
				else
				{
					// 卸载失败：场景仍已加载，恢复登记以便重试卸载（不释放句柄——场景仍存在，YooAsset 的 sceneUnloaded 钩子不会触发，句柄仍有效）
					m_unloadingSceneDict.TryGetValue(sceneAssetPath, out var sceneHandle);
					if (sceneHandle == null) return;
					FuLogger.LogError($"卸载场景 '{sceneHandle.SceneName}' 失败!, 加载状态 '{sceneHandle.Status}', 错误信息 '{sceneHandle.Error}'.");
					m_unloadingSceneDict.Remove(sceneAssetPath);

					// 模块已销毁（OnDispose 已清空登记字典）：不再恢复登记（避免残留），显式释放句柄兜底，防卸载失败句柄泄漏
					if (Token.IsCancellationRequested)
					{
						sceneHandle.Release();
						return;
					}

					m_loadedSceneDict.Add(sceneAssetPath, sceneHandle);
					var unloadSceneFailureEventArgs = UnloadSceneFailureEventArgs.Create(sceneHandle.SceneName, userData);
					EventRegister.Broadcast(unloadSceneFailureEventArgs);
				}
			}
		}

		#endregion

	}
}
