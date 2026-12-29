#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using AOT.Framework.Core.Log;
using AOT.Framework.ModuleSetting.Runtime;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Core;
using Hotfix.Framework.UI;
using Hotfix.Framework.Web;
using Hotfix.Game.UI;
using Newtonsoft.Json.Linq;

namespace Hotfix.Game.Network
{
	/// <summary>研发客户端从当前区服的同源网关同步配置，不跨区复用快照。</summary>
	internal static class DevelopmentConfig
	{
		/// <summary>在线时只轮询版本，变化后才拉取整包。</summary>
		private const int CHECK_SECONDS = 10;

		/// <summary>与发布工具的客户端快照上限保持一致。</summary>
		private const int MAX_BYTES = 4 * 1024 * 1024;

		/// <summary>登录前核对配置，兼容未托管的本地游戏服。</summary>
		/// <param name="token">登录窗口或当前事务令牌。</param>
		/// <returns>已经使用匹配的配置。</returns>
		internal static async UniTask SyncAsync(CancellationToken token)
		{
			if (string.Equals(GameSetting.Instance.ActiveServerCategory, "production", StringComparison.OrdinalIgnoreCase)) return;
			var server = ServerSelection.SelectedServer ?? throw new InvalidOperationException();
			var tables = HotfixLauncher.GameTables;
			var directory = await GatewaySession.RequestJsonAsync("/directory", null, token);
			token.ThrowIfCancellationRequested();
			if (!ReferenceEquals(server, ServerSelection.SelectedServer)) throw new OperationCanceledException();
			if (directory["zones"] is not JArray zones) throw new InvalidDataException("网关目录异常");
			foreach (var item in zones)
			{
				if ((int)item["id"] != server.Id) continue;
				if ((string)item["status"] != "open") throw new InvalidDataException("当前区服暂未开放");
				var digest = (string)item["clientConfig"];
				if (digest == tables.CurrentDigest) return;
				if (string.IsNullOrEmpty(digest))
				{
					tables.RestoreTables();
					return;
				}

				var web = ModuleManager.GetModule<WebModule>();
				var bytes = await web.SendPrivateAsync(server.HttpApiUrl + "/config", null, null, token);
				token.ThrowIfCancellationRequested();
				if (!ReferenceEquals(server, ServerSelection.SelectedServer)) throw new OperationCanceledException();
				using var sha = SHA256.Create();
				if (bytes.Length > MAX_BYTES ||
				    !string.Equals(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""), digest, StringComparison.OrdinalIgnoreCase))
					throw new InvalidDataException("配置版本已变化，请稍后重试");
				await tables.ApplyAsync(JObject.Parse(Encoding.UTF8.GetString(bytes)), digest, token);
				ModuleManager.GetModule<UIModule>().Get<WinBag>()?.Refresh();
				return;
			}
			throw new InvalidDataException("当前区服已下线");
		}

		/// <summary>更新失败时继续使用上次完整快照，下一周期重试。</summary>
		/// <param name="token">进入游戏事务的生命周期。</param>
		/// <returns>登出或热重启后结束。</returns>
		internal static async UniTask WatchAsync(CancellationToken token)
		{
			using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, ModuleManager.GetModule<AssetModule>().Token);
			token = linked.Token;
			var warned = false;
			while (!token.IsCancellationRequested)
			{
				try
				{
					await UniTask.Delay(TimeSpan.FromSeconds(CHECK_SECONDS), ignoreTimeScale: true, cancellationToken: token);
					await SyncAsync(token);
					warned = false;
				}
				catch (OperationCanceledException) { return; }
				catch (Exception)
				{
					if (!warned) FuLogger.LogWarning("研发服配置同步失败，保留当前版本并稍后重试。");
					warned = true;
				}
			}
		}
	}
}
#endif
