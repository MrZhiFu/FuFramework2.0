using FuFramework.Foundation.Hash;
using Standart.Hash.xxHash;

// ReSharper disable once CheckNamespace
namespace FuFramework.DataBase.Storage;

/// <summary>
/// 只记录数据库已确认的内容，检查期间不会改写保存中的版本。
/// </summary>
internal sealed class StateHash
{
	/// <summary>
	/// 由组件持有的当前数据。
	/// </summary>
	private readonly BaseCacheState m_state;

	/// <summary>
	/// 上次读入或写入成功的数据摘要。
	/// </summary>
	private uint128 m_savedHash;

	/// <summary>
	/// 首次写入必须使用插入，以免覆盖同编号的并发创建。
	/// </summary>
	internal bool IsNew { get; private set; }

	/// <summary>
	/// 强制保存失败后仍要重试。
	/// </summary>
	internal bool Pending { get; set; }

	/// <summary>
	/// 建立初始快照。
	/// </summary>
	/// <param name="state">当前数据。</param>
	/// <param name="isNew">是否尚未插入。</param>
	internal StateHash(BaseCacheState state, bool isNew)
	{
		m_state = state;
		IsNew = isNew;
		if (!isNew) m_savedHash = XxHashHelper.Hash128(state.ToBytes());
	}

	/// <summary>
	/// 检查当前内容是否已保存。
	/// </summary>
	/// <returns>是否待写及当前内容。</returns>
	internal (bool, byte[]) IsChanged()
	{
		var data = m_state.ToBytes();
		return (IsNew || Pending || !m_savedHash.Equals(XxHashHelper.Hash128(data)), data);
	}

	/// <summary>
	/// 只确认本次实际写入的字节，保留等待期间的新修改。
	/// </summary>
	/// <param name="data">已写入的文档。</param>
	internal void Commit(byte[] data)
	{
		m_savedHash = XxHashHelper.Hash128(data);
		IsNew = false;
		Pending = false;
	}
}
