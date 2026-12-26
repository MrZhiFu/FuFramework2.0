using System;
using FuFramework.DataBase.Abstractions;
using FuFramework.DataBase.Storage;
using FuFramework.Foundation.Json;
using MongoDB.Entities;

// ReSharper disable once CheckNamespace
namespace FuFramework.DataBase;

/// <summary>
/// 缓存数据对象
/// </summary>
public abstract class BaseCacheState : ICacheState, ISafeDelete, ISafeCreate, ISafeUpdate, IEntity
{
	/// <summary>
	/// 未通过数据库加载的对象没有快照，显式更新仍须提交。
	/// </summary>
	private StateHash m_stateHash;

	/// <summary>
	/// 是否来自可创建的查询且此前未找到记录。
	/// </summary>
	internal bool IsNew => m_stateHash?.IsNew == true;

	/// <summary>
	/// 是否已经从数据库获知记录的状态。
	/// </summary>
	internal bool HasSnapshot => m_stateHash != null;

	/// <summary>
	/// 唯一ID
	/// </summary>
	public virtual long Id { get; set; }

	/// <summary>
	/// 是否删除
	/// </summary>
	public virtual bool IsDeleted { get; set; }

	/// <summary>
	/// 删除时间
	/// </summary>
	public virtual long DeleteTime { get; set; }

	/// <summary>
	/// 创建人
	/// </summary>
	public virtual long CreateId { get; set; }

	/// <summary>
	/// 创建时间
	/// </summary>
	public virtual long CreateTime { get; set; }

	/// <summary>
	/// 更新次数
	/// </summary>
	public virtual int UpdateCount { get; set; }

	/// <summary>
	/// 更新时间
	/// </summary>
	public virtual long UpdateTime { get; set; }

	/// <summary>
	/// 获取数据对象是否修改
	/// </summary>
	/// <returns>是否仍需写入数据库。</returns>
	public virtual bool IsModify()
	{
		return IsChanged().isChanged;
	}

	/// <summary>
	/// 将允许输出的字段转换为便于排查问题的文本。
	/// </summary>
	/// <returns>当前状态的 JSON 表示。</returns>
	public override string ToString()
	{
		return JsonHelper.Serialize(this);
	}

	/// <summary>
	/// 用于在对象从数据库加载后进行一些特定的处理，如初始化数据或设置状态。
	/// </summary>
	/// <param name="isNew">是否是新创建的实例，true表示是新创建的实例，false表示不是</param>
	public virtual void LoadFromDbPostHandler(bool isNew = false)
	{
		m_stateHash = new StateHash(this, isNew);
	}

	/// <summary>
	/// 核对数据库上次确认的内容。
	/// </summary>
	/// <returns>是否待写及当前序列化数据。</returns>
	public virtual (bool isChanged, byte[] data) IsChanged()
	{
		return m_stateHash == null ? (true, ToBytes()) : m_stateHash.IsChanged();
	}

	/// <summary>
	/// 批次检查时同时返回记录编号。
	/// </summary>
	/// <returns>是否待写、记录编号和当前序列化数据。</returns>
	public virtual (bool isChanged, long stateId, byte[] data) IsChangedWithId()
	{
		var tuple = IsChanged();
		return (isChanged: tuple.Item1, stateId: Id, data: tuple.Item2);
	}

	/// <summary>
	/// 兼容旧版数据库写入前的扩展入口。
	/// </summary>
	public virtual void BeforeSaveToDb() { }

	/// <summary>
	/// 兼容同步写入后直接确认当前状态的调用。异步写入应确认实际提交的快照。
	/// </summary>
	public void SaveToDbPostHandler()
	{
		Commit(ToBytes());
	}

	/// <summary>
	/// 强制保存时即使内容没变，失败也必须允许下次重试。
	/// </summary>
	public void MarkDirty()
	{
		if (m_stateHash != null) m_stateHash.Pending = true;
	}

	/// <summary>
	/// 按实际入库的快照更新摘要。
	/// </summary>
	/// <param name="data">本次写入内容。</param>
	internal void Commit(byte[] data)
	{
		m_stateHash ??= new StateHash(this, true);
		m_stateHash.Commit(data);
	}

	/// <summary>
	/// 将对象序列化转换为字节数组
	/// </summary>
	/// <returns>用于保存和比较的内容。</returns>
	public abstract byte[] ToBytes();

	/// <summary>
	/// 编号由业务层分配，本类型不能自动生成编号。
	/// </summary>
	/// <returns>未提供业务编号时抛出异常。</returns>
	public object GenerateNewID()
	{
		throw new NotSupportedException("[BaseCacheState] 必须先分配业务编号");
	}

	/// <summary>
	/// 供数据库判断是否还需分配编号。
	/// </summary>
	/// <returns>编号未设置时为真。</returns>
	public bool HasDefaultID() => Id == 0;
}
