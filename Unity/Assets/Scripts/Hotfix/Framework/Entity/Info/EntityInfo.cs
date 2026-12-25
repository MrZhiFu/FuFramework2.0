using System;
using System.Collections.Generic;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Entity
{
	/// <summary>
	/// 实体信息：管理实体状态与其子实体（添加/移除）。
	/// </summary>
	public sealed class EntityInfo : IReference
	{
		/// <summary>
		/// 实体。
		/// </summary>
		public Entity Entity { get; private set; }

		/// <summary>
		/// 父实体。
		/// </summary>
		private Entity m_parentEntity;

		/// <summary>
		/// 父实体。
		/// </summary>
		public Entity ParentEntity
		{
			get => m_parentEntity;
			set
			{
				m_parentEntity = value;
				AttachmentVersion++;
			}
		}

		/// <summary>
		/// 挂接关系版本。回池时继续递增，防止复用后命中旧关系。
		/// </summary>
		internal long AttachmentVersion { get; private set; }

		/// <summary>
		/// 实体状态。
		/// </summary>
		public EEntityStatus Status { get; set; } = EEntityStatus.Unknown;

		/// <summary>
		/// 子实体列表。
		/// </summary>
		private readonly List<Entity> m_childEntities = new();


		/// <summary>
		/// 获取子实体数量。
		/// </summary>
		public int ChildEntityCount => m_childEntities.Count;

		/// <summary>
		/// 创建实体信息。
		/// </summary>
		/// <param name="entity">实体。</param>
		/// <exception cref="InvalidOperationException"></exception>
		public static EntityInfo Create(Entity entity)
		{
			if (entity is null) throw new InvalidOperationException("[EntityInfo] 创建实体信息失败，实体显示对象为空!");
			var entityInfo = ReferencePool.Acquire<EntityInfo>();
			entityInfo.Entity = entity;
			entityInfo.Status = EEntityStatus.WillInit;
			return entityInfo;
		}

		/// <summary>
		/// 清空实体信息。
		/// </summary>
		public void Clear()
		{
			Entity       = null;
			Status       = EEntityStatus.Unknown;
			ParentEntity = null;
			m_childEntities.Clear();
		}

		/// <summary>
		/// 获取第一个子实体。
		/// </summary>
		public Entity GetChildEntity() => m_childEntities.Count > 0 ? m_childEntities[0] : null;

		/// <summary>
		/// 获取指定位置的子实体。
		/// </summary>
		/// <param name="index">子实体索引。</param>
		internal Entity GetChildEntity(int index) => m_childEntities[index];

		/// <summary>
		/// 获取所有子实体。
		/// </summary>
		public Entity[] GetChildEntities()
		{
			var results = new Entity[m_childEntities.Count];
			m_childEntities.CopyTo(results, 0);
			return results;
		}

		/// <summary>
		/// 获取所有子实体。
		/// </summary>
		/// <param name="results">结果列表。</param>
		/// <exception cref="InvalidOperationException"></exception>
		public void GetChildEntities(List<Entity> results)
		{
			if (results is null) throw new InvalidOperationException("[EntityInfo] 结果列表为空!");
			results.Clear();
			results.AddRange(m_childEntities);
		}

		/// <summary>
		/// 添加子实体。
		/// </summary>
		/// <param name="childEntity">要附加的子实体。</param>
		/// <exception cref="InvalidOperationException"></exception>
		public void AddChildEntity(Entity childEntity)
		{
			if (m_childEntities.Contains(childEntity)) throw new InvalidOperationException("[EntityInfo]添加子实体失败, 子实体已存在, 不能重复添加!");
			m_childEntities.Add(childEntity);
		}

		/// <summary>
		/// 移除子实体。
		/// </summary>
		/// <param name="childEntity">要附加的子实体。</param>
		/// <exception cref="InvalidOperationException"></exception>
		public void RemoveChildEntity(Entity childEntity)
		{
			if (m_childEntities.Remove(childEntity)) return;
			throw new InvalidOperationException("[EntityInfo]移除子实体失败, 子实体不存在, 不能移除!");
		}
	}
}