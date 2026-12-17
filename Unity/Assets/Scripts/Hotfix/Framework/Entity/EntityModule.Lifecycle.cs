using System;
using UnityEngine;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Event;
using Hotfix.Framework.ObjectPool;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Entity
{
	/// <summary>
	/// 实体管理模块生命周期：初始化、帧更新与释放。
	/// </summary>
	public sealed partial class EntityModule
	{
		/// <summary>
		/// 初始化。
		/// </summary>
		protected internal override void OnInit()
		{
			m_barrier      = new CancellationBarrier(); // 新生命周期 = 新 Token
			m_isShutdown = false;                   // 重启时重置关闭标记（OnDispose 曾置位）

			m_assetModule      = ModuleManager.GetModule<AssetModule>();
			m_eventModule      = ModuleManager.GetModule<EventModule>();
			m_objectPoolModule = ModuleManager.GetModule<ObjectPoolModule>();

			if (m_assetModule == null)
			{
				FuLogger.LogFatal("资源管理模块不存在!");
				return;
			}

			if (m_eventModule == null)
			{
				FuLogger.LogFatal("事件模块不存在!");
				return;
			}

			if (m_objectPoolModule == null)
			{
				FuLogger.LogFatal("对象池模块不存在!");
				return;
			}

			// 创建实体对象根节点
			m_entityRoot            = new GameObject("EntityObject").transform;
			m_entityRoot.localScale = Vector3.one;

			// 创建实体辅助器
			var entityHelperGo = new GameObject("Entity Helper");
			entityHelperGo.transform.localScale = Vector3.one;
			var entityHelper = entityHelperGo.AddComponent<EntityHelper>();
			m_entityHelper = entityHelper;
		}

		/// <summary>
		/// 注入实体组配置提供者并添加全部实体组（HotfixLauncher 在模块注册后调用）。
		/// </summary>
		/// <param name="provider">Game 层注入的配置提供者。</param>
		public void SetConfigProvider(IEntityConfigProvider provider)
		{
			var allRows = provider?.All;
			if (allRows == null || allRows.Length == 0)
			{
				FuLogger.LogFatal("实体组配置不存在或为空，EntityModule 初始化失败!");
				return;
			}

			foreach (var row in allRows)
			{
				if (AddEntityGroup(row)) continue;
				FuLogger.LogWarning($"添加实体组 '{row.Id}' 失败.");
			}
		}

		/// <summary>
		/// 帧更新。
		/// 1.回收待回收的实体
		/// 2.驱动每个实体组轮询
		/// </summary>
		/// <param name="deltaTime">帧间隔时间（秒）。</param>
		/// <param name="unscaledDeltaTime">无缩放的帧间隔时间（秒）。</param>
		/// <exception cref="InvalidOperationException"></exception>
		protected internal override void OnUpdate(float deltaTime, float unscaledDeltaTime)
		{
			// 回收待回收的实体
			while (m_waitRecycleQueue.Count > 0)
			{
				EntityInfo entityInfo = m_waitRecycleQueue.Dequeue();

				// ObjectPoolModule.Recycle 在池中找不到目标时会抛异常；若让其逃逸会中断模块帧循环，
				// 且 entityInfo 会因跳过回收而泄漏，故逐项 try/catch/finally 兜底。
				try
				{
					Entity      entity      = entityInfo.Entity;
					EntityGroup entityGroup = entity.EntityGroup;

					if (entityGroup is null) throw new InvalidOperationException($"[EntityModule] 回收实体失败, 实体{entity.EntityAssetName}所属的实体组为空.");

					entityInfo.Status = EEntityStatus.WillRecycle;
					entity.OnRecycle();
					entityInfo.Status = EEntityStatus.Recycled;
					entityGroup.RecycleEntity(entity);
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"回收实体 '{entityInfo.Entity?.EntityAssetName}' 出现异常: {e.Message}");
				}
				finally
				{
					ReferencePool.Recycle(entityInfo);
				}
			}

			// 遍历每个实体组，驱动每个实体组轮询
			foreach (var (_, entityGroup) in m_entityGroupDict)
			{
				entityGroup.Update(deltaTime, unscaledDeltaTime);
			}
		}

		/// <summary>
		/// 释放
		/// </summary>
		protected internal override void OnDispose()
		{
			m_isShutdown = true;
			m_barrier.Cancel(); // 随模块销毁取消在途实体加载
			HideAllLoadedEntities();

			// 先排空待回收队列，再销毁各实体组对象池：顺序不可颠倒。
			// 排空时 RecycleEntity → 对象池 Recycle 要求目标仍登记在池中；若先销毁池，
			// 这里必定抛“找不到目标对象”并被 catch 降级为告警，回收实际失效（实体未被登记回收）。
			while (m_waitRecycleQueue.Count > 0)
			{
				var entityInfo = m_waitRecycleQueue.Dequeue();
				try
				{
					var entity = entityInfo.Entity;
					if (entity?.EntityGroup != null)
					{
						entity.OnRecycle();
						entity.EntityGroup.RecycleEntity(entity);
					}
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"释放时回收实体 '{entityInfo.Entity?.EntityAssetName}' 出现异常: {e.Message}");
				}
				finally
				{
					ReferencePool.Recycle(entityInfo);
				}
			}

			// 显式销毁各实体组对象池（含其中所有实体对象持有的句柄），句柄释放收敛到本模块，
			// 不依赖 ObjectPoolModule 逆序销毁的隐式顺序（否则单独 Dispose 或注册顺序变化时句柄永久泄漏）
			// 逐组 try/catch：任一组的 DisposeEntityPool 抛异常不得中断 teardown（否则本组之后的实体组
			// 对象池永久残留、异常还会逃逸到 ModuleManager 的销毁循环影响后续模块）。
			foreach (var (_, entityGroup) in m_entityGroupDict)
			{
				if (entityGroup == null) continue;

				try
				{
					entityGroup.DisposeEntityPool(m_objectPoolModule);
				}
				catch (Exception e)
				{
					FuLogger.LogWarning($"销毁实体组 '{entityGroup.Name}' 的对象池时出现异常: {e.Message}");
				}
			}

			m_entityGroupDict.Clear();
			m_loadingEntityDict.Clear();
			m_loadingToReleaseSet.Clear();

			// 销毁实体根节点与辅助器（OnInit 会重建），避免重启后重复对象泄漏
			if (m_entityRoot != null)
			{
				UnityEngine.Object.Destroy(m_entityRoot.gameObject);
				m_entityRoot = null;
			}

			if (m_entityHelper != null)
			{
				UnityEngine.Object.Destroy(m_entityHelper.gameObject);
				m_entityHelper = null;
			}
		}
	}
}
