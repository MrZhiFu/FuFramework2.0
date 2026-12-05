using System;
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
				// 解除之前的附加关系
				DetachEntity(childEntity.Id, attachEntityInfo);

				// 附加到新的父实体
				childEntityInfo.ParentEntity = parentEntity;
				parentEntityInfo.AddChildEntity(childEntity);

				// 通知父实体有新子实体附加进来
				parentEntity.OnAttached(childEntity, attachEntityInfo);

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
			parentEntity.OnDetached(childEntity, userData);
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

			while (parentEntityInfo.ChildEntityCount > 0)
			{
				var childEntity = parentEntityInfo.GetChildEntity();
				DetachEntity(childEntity.Id, userData);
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
