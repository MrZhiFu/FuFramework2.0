using System;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Core;
using Kurisu.AkiBT;
using UnityEngine;
using YooAsset;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Guide
{
	/// <summary>
	/// 单个引导步骤的行为树运行时宿主：加载资产、创建 Runner GameObject、手动 Tick、释放资源。
	/// </summary>
	internal sealed class GuideRunner : IDisposable
	{
		/// <summary>
		/// Runner GameObject。
		/// </summary>
		private GameObject m_go;

		/// <summary>
		/// 行为树组件（Manual 模式）。
		/// </summary>
		private BehaviorTreeComponent m_component;

		/// <summary>
		/// 行为树资产加载句柄。
		/// </summary>
		private AssetHandle m_handle;

		/// <summary>
		/// 行为树资产路径。
		/// </summary>
		private string m_assetPath;

		/// <summary>
		/// 是否已就绪。
		/// </summary>
		public bool IsReady => m_component != null;

		/// <summary>
		/// 加载行为树资产并创建运行中的行为树实例。
		/// </summary>
		/// <param name="assetPath">行为树资产路径。</param>
		/// <param name="token">取消令牌。</param>
		/// <returns>加载并创建行为树成功返回 true。</returns>
		public async UniTask<bool> InitAsync(string assetPath, System.Threading.CancellationToken token)
		{
			if (string.IsNullOrEmpty(assetPath))
			{
				FuLogger.LogError("引导行为树路径为空");
				return false;
			}
			m_assetPath = assetPath;
			var assetModule = ModuleManager.GetModule<AssetModule>();
			if (assetModule == null) return false;
			m_handle = await assetModule.LoadAssetAsync<BehaviorTreeAsset>(assetPath, token);
			if (token.IsCancellationRequested)
			{
				Dispose();
				return false;
			}
			if (m_handle == null || m_handle.Status != EOperationStatus.Succeeded)
			{
				FuLogger.LogError($"引导行为树资产加载失败：{assetPath}");
				Dispose();
				return false;
			}
			var asset = m_handle.GetAssetObject<BehaviorTreeAsset>();
			if (asset == null)
			{
				FuLogger.LogError($"引导行为树资产类型不符：{assetPath}");
				Dispose();
				return false;
			}
			var tree = asset.GetBehaviorTree();
			if (tree == null)
			{
				FuLogger.LogError($"创建引导行为树实例失败：{assetPath}");
				Dispose();
				return false;
			}
			m_go = new GameObject("[GuideRunner]");
			m_component = m_go.AddComponent<BehaviorTreeComponent>();
			m_component.updateType = BehaviorTreeComponent.UpdateType.Manual;
			m_component.SetRuntimeBehaviorTree(tree);
			return true;
		}

		/// <summary>
		/// 手动 Tick 一次并返回当前状态。
		/// </summary>
		/// <returns>行为树本次 Tick 的状态。</returns>
		public Status Tick()
		{
			if (m_component == null) return Status.Failure;
			return m_component.GetBehaviorTree().TickWithStatus();
		}

		/// <summary>
		/// 销毁 Runner 并释放资产句柄。
		/// </summary>
		public void Dispose()
		{
			if (m_go != null)
			{
				UnityEngine.Object.Destroy(m_go);
				m_go = null;
			}
			m_component = null;
			if (m_handle != null)
			{
				m_handle.Release();
				m_handle = null;
			}
			if (!string.IsNullOrEmpty(m_assetPath))
			{
				ModuleManager.GetModule<AssetModule>()?.UnloadAsset(m_assetPath);
				m_assetPath = null;
			}
		}
	}
}
