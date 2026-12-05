using System;
using System.Threading;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using AOT.Framework.Core.Log;
using EntityGroupCfg = Hotfix.Game.Config.EntityGroup;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Entity
{
	/// <summary>
	/// 实体管理模块公共 API：实体组查询/添加，实体查询（按编号/资源名/父子关系）、
	/// 异步显示/隐藏、依附/解除；实现 ICancelAsync（Token 观察生命周期取消，CancelAsync 供重启排水）。
	/// 内部实现见 EntityModule.cs。
	/// </summary>
	public sealed partial class EntityModule
	{
		/// <summary>
		/// 取消令牌：模块销毁（OnDispose）后触发，在途操作观察它并中止。
		/// </summary>
		public CancellationToken Token => m_barrier.Token;

		/// <summary>
		/// 触发取消并等待在途操作完成清理后才返回。供框架重启取消清理。
		/// </summary>
		public UniTask CancelAsync() => m_barrier.CancelAsync();

		/// <summary>
		/// 获取实体数量。
		/// </summary>
		public int EntityCount => m_entityDict.Count;

		/// <summary>
		/// 获取实体组数量。
		/// </summary>
		public int EntityGroupCount => m_entityGroupDict.Count;

		#region 实体组相关方法

		/// <summary>
		/// 是否存在实体组。
		/// </summary>
		/// <param name="entityGroupName">实体组名称。</param>
		/// <returns>是否存在实体组。</returns>
		public bool HasEntityGroup(string entityGroupName)
		{
			if (string.IsNullOrEmpty(entityGroupName)) throw new InvalidOperationException("[EntityModule] 实体组名称不能为空.");
			return m_entityGroupDict.ContainsKey(entityGroupName);
		}

		/// <summary>
		/// 获取实体组。
		/// </summary>
		/// <param name="entityGroupName">实体组名称。</param>
		/// <returns>要获取的实体组。</returns>
		public EntityGroup GetEntityGroup(string entityGroupName)
		{
			if (string.IsNullOrEmpty(entityGroupName)) throw new InvalidOperationException("[EntityModule] 实体组名称不能为空.");
			return m_entityGroupDict.GetValueOrDefault(entityGroupName);
		}

		/// <summary>
		/// 获取所有实体组。
		/// </summary>
		/// <returns>所有实体组。</returns>
		public EntityGroup[] GetAllEntityGroups()
		{
			var index   = 0;
			var results = new EntityGroup[m_entityGroupDict.Count];
			foreach (var (_, entityGroup) in m_entityGroupDict)
			{
				results[index++] = entityGroup;
			}

			return results;
		}

		/// <summary>
		/// 获取所有实体组。
		/// </summary>
		/// <param name="results">所有实体组。</param>
		public void GetAllEntityGroups(List<EntityGroup> results)
		{
			if (results is null) throw new InvalidOperationException("[EntityModule] 结果列表不能为空.");

			results.Clear();
			foreach (var (_, entityGroup) in m_entityGroupDict)
			{
				results.Add(entityGroup);
			}
		}

		/// <summary>
		/// 添加实体组。
		/// </summary>
		/// <param name="row">实体组信息配置行</param>
		/// <returns>是否增加实体组成功。</returns>
		public bool AddEntityGroup(EntityGroupCfg row)
		{
			if (m_objectPoolModule is null) throw new InvalidOperationException("[EntityModule] 增加实体组失败, 请先设置对象池管理模块.");

			var groupName = row.Id.ToString();
			if (HasEntityGroup(groupName))
			{
				FuLogger.LogWarning($"添加实体组'{groupName}'失败, 实体组已存在.");
				return false;
			}

			var entityGroupGo = new GameObject($"Entity Group - {groupName}");
			entityGroupGo.transform.SetParent(m_entityRoot);
			entityGroupGo.transform.localScale = Vector3.one;
			var entityGroup = new EntityGroup(row, entityGroupGo, m_objectPoolModule);
			m_entityGroupDict.Add(groupName, entityGroup);

			return true;
		}

		#endregion

		#region 实体Get

		/// <summary>
		/// 是否存在实体。
		/// </summary>
		/// <param name="entityId">实体编号。</param>
		/// <returns>是否存在实体。</returns>
		public bool HasEntity(int entityId)
		{
			return m_entityDict.ContainsKey(entityId);
		}

		/// <summary>
		/// 是否存在实体。
		/// </summary>
		/// <param name="entityAssetName">实体资源名称。</param>
		/// <returns>是否存在实体。</returns>
		public bool HasEntity(string entityAssetName)
		{
			if (string.IsNullOrEmpty(entityAssetName)) throw new InvalidOperationException("[EntityModule] 实体资源名称不能为空.");
			foreach (var (_, entityInfo) in m_entityDict)
			{
				if (entityInfo.Entity.EntityAssetName == entityAssetName)
					return true;
			}

			return false;
		}

		/// <summary>
		/// 获取实体。
		/// </summary>
		/// <param name="entityId">实体编号。</param>
		/// <returns>要获取的实体。</returns>
		public Entity GetEntity(int entityId) => GetEntityInfo(entityId)?.Entity;

		/// <summary>
		/// 获取实体。
		/// </summary>
		/// <param name="entityAssetName">实体资源名称。</param>
		/// <returns>要获取的实体。</returns>
		public Entity GetEntity(string entityAssetName)
		{
			if (string.IsNullOrEmpty(entityAssetName)) throw new InvalidOperationException("[EntityModule] 实体资源名称不能为空.");

			foreach (var (_, entityInfo) in m_entityDict)
			{
				if (entityInfo.Entity.EntityAssetName != entityAssetName) continue;
				return entityInfo.Entity;
			}

			return null;
		}

		/// <summary>
		/// 获取实体。
		/// </summary>
		/// <param name="entityAssetName">实体资源名称。</param>
		/// <returns>要获取的实体。</returns>
		public Entity[] GetEntities(string entityAssetName)
		{
			if (string.IsNullOrEmpty(entityAssetName)) throw new InvalidOperationException("[EntityModule] 实体资源名称不能为空.");

			var results = new List<Entity>();
			foreach (var entityInfo in m_entityDict)
			{
				if (entityInfo.Value.Entity.EntityAssetName != entityAssetName) continue;
				results.Add(entityInfo.Value.Entity);
			}

			return results.ToArray();
		}

		/// <summary>
		/// 获取实体。
		/// </summary>
		/// <param name="entityAssetName">实体资源名称。</param>
		/// <param name="results">要获取的实体。</param>
		public void GetEntities(string entityAssetName, List<Entity> results)
		{
			if (string.IsNullOrEmpty(entityAssetName)) throw new InvalidOperationException("[EntityModule] 实体资源名称不能为空.");
			if (results is null) throw new InvalidOperationException("[EntityModule] 结果列表不能为空.");

			results.Clear();
			foreach (var (_, entityInfo) in m_entityDict)
			{
				if (entityInfo.Entity.EntityAssetName != entityAssetName) continue;
				results.Add(entityInfo.Entity);
			}
		}

		/// <summary>
		/// 获取所有已加载的实体。
		/// </summary>
		/// <returns>所有已加载的实体。</returns>
		public Entity[] GetAllLoadedEntities()
		{
			var index   = 0;
			var results = new Entity[m_entityDict.Count];
			foreach (var (_, entityInfo) in m_entityDict)
			{
				results[index++] = entityInfo.Entity;
			}

			return results;
		}

		/// <summary>
		/// 获取所有已加载的实体。
		/// </summary>
		/// <param name="results">所有已加载的实体。</param>
		public void GetAllLoadedEntities(List<Entity> results)
		{
			if (results is null) throw new InvalidOperationException("[EntityModule] 结果列表不能为空.");

			results.Clear();
			foreach (var (_, entityInfo) in m_entityDict)
			{
				results.Add(entityInfo.Entity);
			}
		}

		/// <summary>
		/// 获取所有正在加载实体的编号。
		/// </summary>
		/// <returns>所有正在加载实体的编号。</returns>
		public int[] GetAllLoadingEntityIds()
		{
			var index   = 0;
			var results = new int[m_loadingEntityDict.Count];
			foreach (var (entityId, _) in m_loadingEntityDict)
			{
				results[index++] = entityId;
			}

			return results;
		}

		/// <summary>
		/// 获取所有正在加载实体的编号。
		/// </summary>
		/// <param name="results">所有正在加载实体的编号。</param>
		public void GetAllLoadingEntityIds(List<int> results)
		{
			if (results is null) throw new InvalidOperationException("[EntityModule] 结果列表不能为空.");
			results.Clear();
			foreach (var (entityId, _) in m_loadingEntityDict)
			{
				results.Add(entityId);
			}
		}

		/// <summary>
		/// 是否正在加载实体。
		/// </summary>
		/// <param name="entityId">实体编号。</param>
		/// <returns>是否正在加载实体。</returns>
		public bool IsLoadingEntity(int entityId) => m_loadingEntityDict.ContainsKey(entityId);

		/// <summary>
		/// 是否是合法的实体。
		/// </summary>
		/// <param name="entity">实体。</param>
		/// <returns>实体是否合法。</returns>
		public bool IsValidEntity(Entity entity) => entity != null && HasEntity(entity.Id);

		#endregion

		#region 父实体/子实体Get

		/// <summary>
		/// 获取父实体。
		/// </summary>
		/// <param name="childEntityId">要获取父实体的子实体的实体编号。</param>
		/// <returns>子实体的父实体。</returns>
		public Entity GetParentEntity(int childEntityId)
		{
			var childEntityInfo = GetEntityInfo(childEntityId);
			if (childEntityInfo is null) throw new InvalidOperationException($"[EntityModule] 获取父实体失败, 实体{childEntityId}信息不存在.");
			return childEntityInfo.ParentEntity;
		}

		/// <summary>
		/// 获取父实体。
		/// </summary>
		/// <param name="childEntity">要获取父实体的子实体。</param>
		/// <returns>子实体的父实体。</returns>
		public Entity GetParentEntity(Entity childEntity)
		{
			if (childEntity is null) throw new InvalidOperationException("[EntityModule] 获取父实体失败, 实体不存在.");
			return GetParentEntity(childEntity.Id);
		}

		/// <summary>
		/// 获取其下的子实体数量。
		/// </summary>
		/// <param name="parentEntityId">要获取子实体数量的父实体的实体编号。</param>
		/// <returns>子实体数量。</returns>
		public int GetChildEntityCount(int parentEntityId)
		{
			var parentEntityInfo = GetEntityInfo(parentEntityId);
			if (parentEntityInfo is null) throw new InvalidOperationException($"[EntityModule] 获取子实体数量失败, 父实体{parentEntityId}信息不存在.");
			return parentEntityInfo.ChildEntityCount;
		}

		/// <summary>
		/// 获取其下的子实体。
		/// </summary>
		/// <param name="parentEntityId">要获取子实体的父实体的实体编号。</param>
		/// <returns>子实体。</returns>
		public Entity GetChildEntity(int parentEntityId)
		{
			var parentEntityInfo = GetEntityInfo(parentEntityId);
			if (parentEntityInfo is null) throw new InvalidOperationException($"[EntityModule] 获取子实体失败, 父实体{parentEntityId}信息不存在.");
			return parentEntityInfo.GetChildEntity();
		}

		/// <summary>
		/// 获取其下的子实体。
		/// </summary>
		/// <param name="parentEntity">要获取子实体的父实体。</param>
		/// <returns>子实体。</returns>
		public Entity GetChildEntity(Entity parentEntity)
		{
			if (parentEntity is null) throw new InvalidOperationException("[EntityModule] 获取子实体数量失败, 父实体不存在.");
			return GetChildEntity(parentEntity.Id);
		}

		/// <summary>
		/// 获取其下的所有子实体。
		/// </summary>
		/// <param name="parentEntityId">要获取所有子实体的父实体的实体编号。</param>
		/// <returns>所有子实体。</returns>
		public Entity[] GetChildEntities(int parentEntityId)
		{
			var parentEntityInfo = GetEntityInfo(parentEntityId);
			if (parentEntityInfo is null) throw new InvalidOperationException($"[EntityModule] 获取所有子实体失败, 父实体{parentEntityId}信息不存在.");
			return parentEntityInfo.GetChildEntities();
		}

		/// <summary>
		/// 获取其下的所有子实体。
		/// </summary>
		/// <param name="parentEntityId">要获取所有子实体的父实体的实体编号。</param>
		/// <param name="results">所有子实体。</param>
		public void GetChildEntities(int parentEntityId, List<Entity> results)
		{
			var parentEntityInfo = GetEntityInfo(parentEntityId);
			if (parentEntityInfo is null) throw new InvalidOperationException($"[EntityModule] 获取所有子实体失败, 父实体{parentEntityId}信息不存在.");
			parentEntityInfo.GetChildEntities(results);
		}

		/// <summary>
		/// 获取其下的所有子实体。
		/// </summary>
		/// <param name="parentEntity">要获取所有子实体的父实体。</param>
		/// <returns>所有子实体。</returns>
		public Entity[] GetChildEntities(Entity parentEntity)
		{
			if (parentEntity is null) throw new InvalidOperationException("[EntityModule] 获取所有子实体失败, 父实体不存在.");
			return GetChildEntities(parentEntity.Id);
		}

		/// <summary>
		/// 获取所有子实体。
		/// </summary>
		/// <param name="parentEntity">要获取所有子实体的父实体。</param>
		/// <param name="results">所有子实体。</param>
		public void GetChildEntities(Entity parentEntity, List<Entity> results)
		{
			if (parentEntity is null) throw new InvalidOperationException("[EntityModule] 获取所有子实体失败, 父实体不存在.");
			GetChildEntities(parentEntity.Id, results);
		}

		#endregion
	}
}
