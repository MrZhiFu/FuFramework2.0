using System;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Entity
{
	/// <summary>
	/// 实体管理模块隐藏流程：实体隐藏接口与内部隐藏逻辑。
	/// </summary>
	public sealed partial class EntityModule
	{
		#region 隐藏实体

		/// <summary>
		/// 隐藏实体。
		/// </summary>
		/// <param name="entityId">实体编号。</param>
		public void HideEntity(int entityId) => HideEntity(entityId, null);

		/// <summary>
		/// 隐藏实体。
		/// </summary>
		/// <param name="entityId">实体编号。</param>
		/// <param name="userData">用户自定义数据。</param>
		public void HideEntity(int entityId, object userData)
		{
			if (IsLoadingEntity(entityId))
			{
				m_loadingToReleaseSet.Add(m_loadingEntityDict[entityId]);
				m_loadingEntityDict.Remove(entityId);
				return;
			}

			var entityInfo = GetEntityInfo(entityId);
			if (entityInfo is null) throw new InvalidOperationException($"[EntityModule] 隐藏实体失败, 实体{entityId}不存在.");

			InternalHideEntity(entityInfo, userData);
		}

		/// <summary>
		/// 隐藏实体。
		/// </summary>
		/// <param name="entity">实体。</param>
		public void HideEntity(Entity entity) => HideEntity(entity, null);

		/// <summary>
		/// 隐藏实体。
		/// </summary>
		/// <param name="entity">实体。</param>
		/// <param name="userData">用户自定义数据。</param>
		public void HideEntity(Entity entity, object userData)
		{
			if (entity is null) throw new InvalidOperationException($"[EntityModule] 隐藏实体失败, 实体不存在.");
			HideEntity(entity.Id, userData);
		}

		/// <summary>
		/// 隐藏所有已加载的实体。
		/// </summary>
		/// <param name="userData">用户自定义数据。</param>
		public void HideAllLoadedEntities(object userData = null)
		{
			while (m_entityDict.Count > 0)
			{
				EntityInfo pending = null;
				foreach (var (_, entityInfo) in m_entityDict)
				{
					if (entityInfo.Status >= EEntityStatus.WillHide) continue;

					pending = entityInfo;
					break;
				}

				if (pending is null) return;
				InternalHideEntity(pending, userData);
			}
		}

		/// <summary>
		/// 隐藏所有正在加载的实体。
		/// </summary>
		public void HideAllLoadingEntities()
		{
			foreach (var (_, entityId) in m_loadingEntityDict)
			{
				m_loadingToReleaseSet.Add(entityId);
			}

			m_loadingEntityDict.Clear();
		}

		#endregion

		#region private方法

		/// <summary>
		/// 隐藏实体(内部使用)
		/// </summary>
		/// <param name="entityInfo">实体信息。</param>
		/// <param name="userData">用户自定义数据。</param>
		private void InternalHideEntity(EntityInfo entityInfo, object userData)
		{
			if (entityInfo.Status >= EEntityStatus.WillHide) return;

			var entity         = entityInfo.Entity;
			var previousStatus = entityInfo.Status;
			entityInfo.Status = EEntityStatus.WillHide;
			try
			{
				ProcessChildEntities(entityInfo, userData, true);
				DetachEntity(entity.Id, userData);
				entity.OnHide(m_isShutdown, userData);
			}
			catch
			{
				// 允许调用方在回调异常后重新发起隐藏。
				entityInfo.Status = previousStatus;
				throw;
			}

			entityInfo.Status = EEntityStatus.Hidden;

			entity.EntityGroup.RemoveEntity(entity);
			if (!m_entityDict.Remove(entity.Id)) throw new InvalidOperationException("[EntityModule] 隐藏实体失败，实体字典中不存在该实体!");

			// 发送隐藏实体成功事件
			var hideEntityCompleteEventArgs = HideEntityCompleteEventArgs.Create(entity.Id, entity.EntityAssetName, entity.EntityGroup, userData);
			m_eventModule.Broadcast(hideEntityCompleteEventArgs);

			// 加入待回收队列
			m_waitRecycleQueue.Enqueue(entityInfo);
		}

		#endregion
	}
}
