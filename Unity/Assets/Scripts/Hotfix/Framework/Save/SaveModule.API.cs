// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Save
{
	/// <summary>
	/// 存档模块——运行时 API 分部。
	/// </summary>
	public sealed partial class SaveModule
	{
		/// <summary>
		/// 存档服务。
		/// </summary>
		public SaveService Service => m_service;

		/// <summary>
		/// 立即同步落盘所有脏数据。
		/// </summary>
		public void FlushAllSync() => m_service?.SaveSyncAll();
	}
}
