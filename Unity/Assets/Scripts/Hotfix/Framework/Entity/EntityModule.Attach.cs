using System;
using System.Buffers;
using UnityEngine;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Entity
{
	/// <summary>
	/// 实体管理模块依附关系：附加子实体与解除子实体。
	/// </summary>
	public sealed partial class EntityModule
	{
		#region 附加子实体

		/// <summary>
		/// 附加子实体。
		/// </summary>
		/// <param name="childEntity">要附加的子实体。</param>
		/// <param name="parentEntity">被附加的父实体。</param>
		/// <param name="userData">用户自定义数据。</param>
		/// <param name="parentTransform">被附加的父实体的Transform</param>
		public void AttachEntity(Entity childEntity, Entity parentEntity, object userData, Transform parentTransform = null)
		{
			if (childEntity is null) throw new InvalidOperationException("[EntityModule] 附加子实体失败, 子实体不存在.");
			if (parentEntity is null) throw new InvalidOperationException("[EntityModule] 附加子实体失败, 父实体不存在.");
			AttachEntity(childEntity.Id, parentEntity.Id, userData, parentTransform);
		}

		/// <summary>
		/// 附加子实体。
		/// </summary>
		/// <param name="childEntity">要附加的子实体。</param>
		/// <param name="parentEntity">被附加的父实体。</param>
		/// <param name="userData">用户自定义数据。</param>
		/// <param name="parentTransformPath">被附加的父实体的Transform路径</param>
		public void AttachEntity(Entity childEntity, Entity parentEntity, object userData, string parentTransformPath = "")
		{
			if (childEntity is null) throw new InvalidOperationException("[EntityModule] 附加子实体失败, 子实体不存在.");
			if (parentEntity is null) throw new InvalidOperationException("[EntityModule] 附加子实体失败, 父实体不存在.");
			AttachEntity(childEntity.Id, parentEntity.Id, userData, parentTransformPath);
		}

		/// <summary>
		/// 附加子实体（直接附加到父实体自身的 Transform 上）。
		/// 必须显式提供此三参重载：上面两个四参重载的末参都有默认值，
		/// 三参调用会同时匹配二者且无更优候选，编译期直接报 CS0121（重载歧义）。
		/// </summary>
		/// <param name="childEntity">要附加的子实体。</param>
		/// <param name="parentEntity">被附加的父实体。</param>
		/// <param name="userData">用户自定义数据。</param>
		public void AttachEntity(Entity childEntity, Entity parentEntity, object userData)
		{
			if (childEntity is null) throw new InvalidOperationException("[EntityModule] 附加子实体失败, 子实体不存在.");
			if (parentEntity is null) throw new InvalidOperationException("[EntityModule] 附加子实体失败, 父实体不存在.");
			AttachEntity(childEntity.Id, parentEntity.Id, userData, (Transform)null);
		}

		/// <summary>
		/// 附加子实体。
		/// </summary>
		/// <param name="childEntityId">要附加的子实体的实体编号。</param>
		/// <param name="parentEntityId">被附加的父实体的实体编号。</param>
		/// <param name="parentTransformPath">被附加的父实体的Transform路径</param>
		/// <param name="userData">用户自定义数据。</param>
		public void AttachEntity(int childEntityId, int parentEntityId, object userData, string parentTransformPath = "")
		{
			var parentEntityInfo = GetEntityInfo(parentEntityId);
			if (parentEntityInfo is null)
				throw new InvalidOperationException($"[EntityModule] 附加子实体失败, 父实体{parentEntityId}不存在.");

			if (parentEntityInfo.Status >= EEntityStatus.WillHide)
				throw new InvalidOperationException($"[EntityModule] 附加子实体失败, 父实体{parentEntityId}处于将要隐藏状态.");

			var parentEntity = parentEntityInfo.Entity;

			// 如果相对于父实体的Transform路径为空，则默认直接附加到父实体的Transform上
			Transform parentTransform;
			if (string.IsNullOrEmpty(parentTransformPath))
			{
				parentTransform = parentEntity.Logic.CachedTransform;
			}
			else
			{
				parentTransform = parentEntity.Logic.CachedTransform.Find(parentTransformPath);
				if (parentTransform is null)
				{
					FuLogger.LogWarning($"找不到父实体 '{parentEntity.Logic.Name}' 下的Transform路径 '{parentTransformPath}', 将直接附加到父实体的Transform上.");
					parentTransform = parentEntity.Logic.CachedTransform;
				}
			}

			AttachEntity(childEntityId, parentEntityId, userData, parentTransform);
		}

		/// <summary>
		/// 附加子实体（直接附加到父实体自身的 Transform 上）。
		/// 与上方 Entity 版三参重载同理：两个四参重载末参都有默认值，三参调用会报 CS0121（重载歧义）。
		/// </summary>
		/// <param name="childEntityId">要附加的子实体的实体编号。</param>
		/// <param name="parentEntityId">被附加的父实体的实体编号。</param>
		/// <param name="userData">用户自定义数据。</param>
		public void AttachEntity(int childEntityId, int parentEntityId, object userData)
		{
			AttachEntity(childEntityId, parentEntityId, userData, (Transform)null);
		}

		/// <summary>
		/// 附加子实体。
		/// </summary>
		/// <param name="childEntityId">要附加的子实体的实体编号。</param>
		/// <param name="parentEntityId">被附加的父实体的实体编号。</param>
		/// <param name="parentTransform">相对于被附加的父实体的Transform。</param>
		/// <param name="userData">用户自定义数据。</param>
		public void AttachEntity(int childEntityId, int parentEntityId, object userData, Transform parentTransform = null)
		{
			if (m_isShutdown)
				throw new InvalidOperationException("[EntityModule] 附加子实体失败, 实体模块正在释放.");

			if (childEntityId == parentEntityId)
				throw new InvalidOperationException($"[EntityModule] 附加子实体失败, 子实体{childEntityId}和父实体{parentEntityId}不能相同.");

			var childEntityInfo = GetEntityInfo(childEntityId);
			if (childEntityInfo is null)
				throw new InvalidOperationException($"[EntityModule] 附加子实体失败, 子实体{childEntityId}不存在.");

			if (childEntityInfo.Status >= EEntityStatus.WillHide)
				throw new InvalidOperationException($"[EntityModule] 附加子实体失败, 子实体{childEntityId}处于将要隐藏状态.");

			var parentEntityInfo = GetEntityInfo(parentEntityId);
			if (parentEntityInfo is null)
				throw new InvalidOperationException($"[EntityModule] 附加子实体失败, 父实体{parentEntityId}不存在.");

			if (parentEntityInfo.Status >= EEntityStatus.WillHide)
				throw new InvalidOperationException($"[EntityModule] 附加子实体失败, 父实体{parentEntityId}处于将要隐藏状态.");

			ValidateAttachChain(childEntityId, parentEntityInfo);

			var childEntity  = childEntityInfo.Entity;
			var parentEntity = parentEntityInfo.Entity;

			// 如果指定的相对于于父实体的Transform路径为空，则默认直接附加到父实体的Transform上
			parentTransform ??= parentEntity.Logic.CachedTransform;

			// 创建附加实体信息
			var attachEntityInfo = AttachEntityInfo.Create(parentTransform, userData);

			// attachEntityInfo 的所有权：中间任一步骤抛异常（DetachEntity 失败、AddChildEntity 子实体重复等）都会
			// 跳过 OnAttachTo，导致该池对象永不归还；用 handedOver 标志区分"是否已交接"，
			// 未交接则在 finally 中兜底回收，已交接则由 childEntity.OnAttachTo 内部唯一负责回收（其成功/异常路径均回收）。
			var handedOver = false;
			try
			{
				if (childEntityInfo.ParentEntity is not null)
				{
					// 本次解绑只应改变一次关系，回调重新挂接再解绑也会使外层请求失效。
					var detachedVersion = childEntityInfo.AttachmentVersion + 1;
					DetachEntity(childEntity.Id, attachEntityInfo);

					// 解绑回调可能隐藏实体、重新挂接子实体或改变目标父实体的祖先。
					if (m_isShutdown ||
					    !IsCurrentEntity(childEntityId, childEntityInfo, childEntity) ||
					    !IsCurrentEntity(parentEntityId, parentEntityInfo, parentEntity) ||
					    childEntityInfo.Status >= EEntityStatus.WillHide ||
					    parentEntityInfo.Status >= EEntityStatus.WillHide ||
					    childEntityInfo.AttachmentVersion != detachedVersion ||
					    childEntityInfo.ParentEntity is not null)
					{
						throw new InvalidOperationException($"[EntityModule] 解绑回调改变了实体状态或附加关系，无法将子实体{childEntityId}附加到父实体{parentEntityId}。");
					}

					ValidateAttachChain(childEntityId, parentEntityInfo);
				}

				// 附加到新的父实体
				childEntityInfo.ParentEntity = parentEntity;
				parentEntityInfo.AddChildEntity(childEntity);

				// 通知父实体有新子实体附加进来
				var version = childEntityInfo.AttachmentVersion;
				parentEntity.OnAttached(childEntity, attachEntityInfo);

				// 父实体回调可能已经重挂子实体，旧通知会覆盖新的显示层级。
				if (!IsCurrentEntity(childEntityId, childEntityInfo, childEntity) ||
				    !IsCurrentEntity(parentEntityId, parentEntityInfo, parentEntity) ||
				    childEntityInfo.AttachmentVersion != version ||
				    !ReferenceEquals(childEntityInfo.ParentEntity, parentEntity))
				{
					return;
				}

				// 通知子实体被附加到新的父实体上：OnAttachTo 内部负责回收 attachEntityInfo
				handedOver = true;
				childEntity.OnAttachTo(parentEntity, attachEntityInfo);
			}
			finally
			{
				if (!handedOver)
				{
					ReferencePool.Recycle(attachEntityInfo);
				}
			}
		}

		/// <summary>
		/// 确认回调后实体编号仍对应原来的实体信息和实例。
		/// </summary>
		/// <param name="entityId">回调前的实体编号。</param>
		/// <param name="info">回调前的实体信息。</param>
		/// <param name="entity">回调前的实体实例。</param>
		/// <returns>实体是否仍在使用。</returns>
		private bool IsCurrentEntity(int entityId, EntityInfo info, Entity entity)
		{
			return ReferenceEquals(GetEntityInfo(entityId), info) && ReferenceEquals(info.Entity, entity);
		}

		/// <summary>
		/// 沿父实体向上检查，防止子实体成为自己的祖先。
		/// </summary>
		/// <param name="childEntityId">待附加的子实体编号。</param>
		/// <param name="parentEntityInfo">目标父实体信息。</param>
		private void ValidateAttachChain(int childEntityId, EntityInfo parentEntityInfo)
		{
			var current = parentEntityInfo;
			for (var remaining = EntityCount; remaining > 0; remaining--)
			{
				if (current.Entity.Id == childEntityId)
					throw new InvalidOperationException($"[EntityModule] 子实体{childEntityId}不能附加到自己的后代实体{parentEntityInfo.Entity.Id}。");

				var parent = current.ParentEntity;
				if (parent is null) return;

				current = GetEntityInfo(parent.Id);
				if (current is null || !ReferenceEquals(current.Entity, parent))
					throw new InvalidOperationException($"[EntityModule] 父实体{parent.Id}不存在或已被替换。");
			}

			throw new InvalidOperationException($"[EntityModule] 目标父实体{parentEntityInfo.Entity.Id}的祖先链已成环。");
		}

		#endregion

		#region 解除子实体

		/// <summary>
		/// 解除子实体。
		/// </summary>
		/// <param name="childEntityId">要解除的子实体的实体编号。</param>
		public void DetachEntity(int childEntityId) => DetachEntity(childEntityId, null);

		/// <summary>
		/// 解除子实体。
		/// </summary>
		/// <param name="childEntityId">要解除的子实体的实体编号。</param>
		/// <param name="userData">用户自定义数据。</param>
		public void DetachEntity(int childEntityId, object userData)
		{
			var childEntityInfo = GetEntityInfo(childEntityId);
			if (childEntityInfo is null) throw new InvalidOperationException($"[EntityModule] 解除子实体{childEntityId}失败, 子实体信息不存在.");

			var parentEntity = childEntityInfo.ParentEntity;
			if (parentEntity is null) return;

			var parentEntityInfo = GetEntityInfo(parentEntity.Id);
			if (parentEntityInfo is null) throw new InvalidOperationException($"[EntityModule] 解除子实体{childEntityId}失败, 父实体{parentEntity.Id}信息不存在.");

			var childEntity = childEntityInfo.Entity;
			childEntityInfo.ParentEntity = null;
			parentEntityInfo.RemoveChildEntity(childEntity);

			var version = childEntityInfo.AttachmentVersion;
			parentEntity.OnDetached(childEntity, userData);

			// 仅在子实体仍未挂接时通知它恢复显示层级。
			if (!IsCurrentEntity(childEntityId, childEntityInfo, childEntity) ||
			    childEntityInfo.AttachmentVersion != version ||
			    childEntityInfo.ParentEntity is not null)
			{
				return;
			}

			childEntity.OnDetachFrom(parentEntity, userData);
		}

		/// <summary>
		/// 解除子实体。
		/// </summary>
		/// <param name="childEntity">要解除的子实体。</param>
		public void DetachEntity(Entity childEntity) => DetachEntity(childEntity, null);

		/// <summary>
		/// 解除子实体。
		/// </summary>
		/// <param name="childEntity">要解除的子实体。</param>
		/// <param name="userData">用户自定义数据。</param>
		public void DetachEntity(Entity childEntity, object userData)
		{
			if (childEntity is null) throw new InvalidOperationException("[EntityModule] 解除子实体失败, 子实体不存在.");
			DetachEntity(childEntity.Id, userData);
		}

		/// <summary>
		/// 解除所有子实体。
		/// </summary>
		/// <param name="parentEntityId">被解除的父实体的实体编号。</param>
		public void DetachChildEntities(int parentEntityId) => DetachChildEntities(parentEntityId, null);

		/// <summary>
		/// 解除所有子实体。
		/// </summary>
		/// <param name="parentEntityId">被解除的父实体的实体编号。</param>
		/// <param name="userData">用户自定义数据。</param>
		public void DetachChildEntities(int parentEntityId, object userData)
		{
			var parentEntityInfo = GetEntityInfo(parentEntityId);
			if (parentEntityInfo is null) throw new InvalidOperationException($"[EntityModule] 解除所有子实体失败, 父实体{parentEntityId}信息不存在.");

			ProcessChildEntities(parentEntityInfo, userData, false);
		}

		/// <summary>
		/// 只处理本次调用开始时的子实体关系，回调中新建或重挂的关系留给后续操作。
		/// </summary>
		/// <param name="parentEntityInfo">父实体信息。</param>
		/// <param name="userData">用户自定义数据。</param>
		/// <param name="hide">是否递归隐藏子实体。</param>
		private void ProcessChildEntities(EntityInfo parentEntityInfo, object userData, bool hide)
		{
			var count = parentEntityInfo.ChildEntityCount;
			if (count == 0) return;

			var parentEntity = parentEntityInfo.Entity;
			var parentId     = parentEntity.Id;
			var pool         = ArrayPool<(int Id, EntityInfo Info, long Version)>.Shared;
			var snapshot     = pool.Rent(count);
			try
			{
				var length = 0;
				for (var i = 0; i < count; i++)
				{
					var child = parentEntityInfo.GetChildEntity(i);
					var info  = GetEntityInfo(child.Id);
					if (info is null || !ReferenceEquals(info.Entity, child)) continue;

					snapshot[length++] = (child.Id, info, info.AttachmentVersion);
				}

				for (var i = 0; i < length; i++)
				{
					if (!IsCurrentEntity(parentId, parentEntityInfo, parentEntity)) break;

					var item = snapshot[i];
					if (!ReferenceEquals(GetEntityInfo(item.Id), item.Info)) continue;
					if (item.Info.AttachmentVersion != item.Version || !ReferenceEquals(item.Info.ParentEntity, parentEntity)) continue;

					// 子实体隐藏时可能反过来隐藏祖先，此时只解除关系，原调用负责完成隐藏。
					if (hide && item.Info.Status < EEntityStatus.WillHide) HideEntity(item.Id, userData);
					else DetachEntity(item.Id, userData);
				}
			}
			finally
			{
				pool.Return(snapshot, true);
			}
		}

		/// <summary>
		/// 解除所有子实体。
		/// </summary>
		/// <param name="parentEntity">被解除的父实体。</param>
		public void DetachChildEntities(Entity parentEntity) => DetachChildEntities(parentEntity, null);

		/// <summary>
		/// 解除所有子实体。
		/// </summary>
		/// <param name="parentEntity">被解除的父实体。</param>
		/// <param name="userData">用户自定义数据。</param>
		public void DetachChildEntities(Entity parentEntity, object userData)
		{
			if (parentEntity is null) throw new InvalidOperationException("[EntityModule] 解除所有子实体失败, 父实体不存在.");
			DetachChildEntities(parentEntity.Id, userData);
		}

		#endregion
	}
}
