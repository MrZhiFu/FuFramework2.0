#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Config;
using Luban;
using Newtonsoft.Json.Linq;

namespace Hotfix.Game.Config
{
	/// <summary>研发服独立更新双端业务表，其他模块持有的客户端专用表保持原样。</summary>
	public partial class TableManager
	{
		/// <summary>切回未托管区服时恢复安装包中的表。</summary>
		private TableManager m_bundled;

		/// <summary>当前生效的客户端数据摘要。</summary>
		internal string CurrentDigest { get; private set; }

		/// <summary>先在临时对象中解析所有业务表，提交期间不让出主线程。</summary>
		/// <param name="data">仅含客户端导出的业务表。</param>
		/// <param name="digest">已核验的内容摘要。</param>
		/// <param name="token">当前登录或游戏会话生命周期。</param>
		/// <returns>所有表完成切换。</returns>
		internal async UniTask ApplyAsync(JObject data, string digest, CancellationToken token)
		{
			if ((string)data["schema"] != ClientSchema.HASH) throw new InvalidDataException("区服读表结构不匹配，请更新客户端");
			var next = new TableManager
			{
				TbItem         = new TbItem(() => ReadTable(data, "tbitem")),
				TbAchievement  = new TbAchievement(() => ReadTable(data, "tbachievement")),
				TbGlobalDefine = new TbGlobalDefine(() => ReadTable(data, "tbglobaldefine"))
			};
			await next.TbItem.LoadAsync();
			await next.TbAchievement.LoadAsync();
			await next.TbGlobalDefine.LoadAsync();
			token.ThrowIfCancellationRequested();
			m_bundled ??= new TableManager { TbItem = TbItem, TbAchievement = TbAchievement, TbGlobalDefine = TbGlobalDefine };
			CommitTables(next, digest);
		}

		/// <summary>解析一份独立的 Luban 缓冲区。</summary>
		/// <param name="data">区服快照。</param>
		/// <param name="name">表名。</param>
		/// <returns>生成代码所需的二进制数据。</returns>
		private static UniTask<ByteBuf> ReadTable(JObject data, string name) =>
			UniTask.FromResult(ByteBuf.Wrap(Convert.FromBase64String((string)data[name])));

		/// <summary>还原本地数据并按当前语言重新翻译。</summary>
		internal void RestoreTables()
		{
			if (m_bundled == null) return;
			CommitTables(m_bundled, null);
			m_bundled = null;
		}

		/// <summary>同时更新语言切换持有者和各业务模块的查询入口。</summary>
		/// <param name="next">完整的业务表集合。</param>
		/// <param name="digest">客户端快照摘要。</param>
		private void CommitTables(TableManager next, string digest)
		{
			next.TbItem.TranslateText(Translate);
			next.TbAchievement.TranslateText(Translate);
			TbItem         = Replace(next.TbItem);
			TbAchievement  = Replace(next.TbAchievement);
			TbGlobalDefine = Replace(next.TbGlobalDefine);
			CurrentDigest  = digest;
		}

		/// <summary>沿用生成代码的短表名注册方式。</summary>
		/// <typeparam name="T">表类型。</typeparam>
		/// <param name="table">已加载的表。</param>
		/// <returns>已登记的表。</returns>
		private T Replace<T>(T table) where T : IDataTable
		{
			m_configModule.RemoveConfig<T>();
			m_configModule.AddConfig(typeof(T).Name, table);
			return table;
		}
	}
}
#endif
