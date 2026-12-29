using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 每个环境保留独立的只读配置快照，网关只读客户端导出。
/// </summary>
internal static class ConfigRelease
{
	/// <summary>随游戏发行包部署的原始数据。</summary>
	internal const string BASE = "base";

	/// <summary>确定宿主管理的快照位置。</summary>
	/// <param name="config">管理配置。</param>
	/// <param name="game">目标环境。</param>
	/// <returns>环境专属目录。</returns>
	internal static string Home(Configuration config, Instance game) => Path.Combine(config.Root, game.Id, "configs");

	/// <summary>读取当前程序包或指定的配置快照。</summary>
	/// <param name="config">管理配置。</param>
	/// <param name="game">目标环境。</param>
	/// <param name="release">程序包位置。</param>
	/// <param name="version">配置编号。</param>
	/// <returns>已验证结构和文件摘要的配置清单。旧包没有清单。</returns>
	internal static JsonObject? Validate(Configuration config, Instance game, string release, string version)
	{
		var baseline = Path.Combine(release, "schema.json");
		if (!File.Exists(baseline))
		{
			if (version == BASE) return null;
			throw new ApiError(409, "请先整包部署支持配置发布的新版本。");
		}
		var schema = Files.Read(baseline);
		if (version != BASE && !Guid.TryParseExact(version, "N", out _))
			throw new ApiError(400, "无效的配置版本。");
		var path = version == BASE ? release : Path.Combine(Home(config, game), version);
		if (!File.Exists(Path.Combine(path, "schema.json"))) throw new ApiError(404, "配置快照不存在。");
		var info = version == BASE ? schema : Files.Read(Path.Combine(path, "schema.json"));
		if (!JsonNode.DeepEquals(schema["server"], info["server"]) || !JsonNode.DeepEquals(schema["client"], info["client"]))
			throw new ApiError(409, "客户端或服务端读表结构不兼容，请重新生成并整包发布。");
		var hashes = info["hashes"]!.AsObject();
		var expected = schema["hashes"]!.AsObject();
		if (hashes.Count != expected.Count) throw new ApiError(409, "配置表集合变化，请整包发布。");
		foreach (var file in expected)
		{
			if (Path.GetFileName(file.Key) != file.Key || !file.Key.EndsWith(".bytes", StringComparison.Ordinal))
				throw new ApiError(409, "配置清单无效。");
			Check(Path.Combine(path, "Data", file.Key), hashes[file.Key]);
		}
		Check(Path.Combine(path, "client.json"), info["clientHash"]);
		return info;
	}

	/// <summary>核对文件内容，防止预览后替换。</summary>
	/// <param name="path">文件路径。</param>
	/// <param name="hash">预期摘要。</param>
	private static void Check(string path, JsonNode? hash)
	{
		if (!File.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
			throw new ApiError(409, "配置文件缺失或为链接。");
		using var input = File.OpenRead(path);
		if (!Convert.ToHexString(SHA256.HashData(input)).Equals(hash?.ToString(), StringComparison.OrdinalIgnoreCase))
			throw new ApiError(409, "配置摘要不匹配，请重新生成。");
	}

	/// <summary>按内容寻址，先放好公开文件，再更新网关目录。</summary>
	/// <param name="config">管理配置。</param>
	/// <param name="game">目标环境。</param>
	/// <returns>客户端可验证的内容摘要。</returns>
	internal static string? Publish(Configuration config, Instance game)
	{
		var release = Path.Combine(config.Root, game.Id, "release-" + game.Version);
		var path = game.ConfigVersion == BASE ? release : Path.Combine(Home(config, game), game.ConfigVersion);
		if (!File.Exists(Path.Combine(path, "schema.json"))) return null;
		var hash = Files.Read(Path.Combine(path, "schema.json"))["clientHash"]!.GetValue<string>();
		if (hash.Length != 64 || hash.AsSpan().IndexOfAnyExcept("0123456789abcdef") >= 0)
			throw new ApiError(409, "客户端配置标识无效。");
		var folder = Directory.CreateDirectory(Path.Combine(config.Root, "client"));
		var target = Path.Combine(folder.FullName, hash + ".json");
		if (!File.Exists(target))
		{
			var temp = target + "." + Guid.NewGuid().ToString("N");
			File.Copy(Path.Combine(path, "client.json"), temp);
			Check(temp, hash);
			File.Move(temp, target);
		}
		return hash;
	}

	/// <summary>对照正在生效的快照生成差异，并绑定本次预览的基础版本。</summary>
	/// <param name="config">管理配置。</param>
	/// <param name="game">目标实例。</param>
	/// <param name="id">候选版本。</param>
	/// <returns>需要确认的变更。</returns>
	internal static JsonObject Preview(Configuration config, Instance game, string id)
	{
		var release = game.Process.Active;
		var next = Validate(config, game, release, id)!;
		var active = Validate(config, game, release, game.ConfigVersion)!;
		var changed = new JsonArray();
		foreach (var pair in next["hashes"]!.AsObject())
			if (!JsonNode.DeepEquals(pair.Value, active["hashes"]![pair.Key])) changed.Add(JsonValue.Create(pair.Key));
		var client = !JsonNode.DeepEquals(next["clientHash"], active["clientHash"]);
		var preview = new JsonObject
		{
			["id"] = id, ["version"] = game.Version, ["base"] = game.ConfigVersion, ["updated"] = game.State["updatedAt"]?.ToString(),
			["commit"] = next["commit"]?.ToString(), ["ref"] = next["ref"]?.ToString(),
			["changed"] = changed, ["client"] = client
		};
		var folder = Path.Combine(Home(config, game), id);
		preview["fingerprint"] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(folder, "schema.json"))));
		Files.Write(Path.Combine(folder, "preview.json"), preview);
		return preview;
	}

	/// <summary>游戏确认后持久化，失败时恢复原配置。无法确认时关闭入口。</summary>
	/// <param name="config">管理配置。</param>
	/// <param name="registry">状态和网关写入者。</param>
	/// <param name="game">目标实例。</param>
	/// <param name="id">快照版本。</param>
	/// <param name="rollback">是否回滚。</param>
	/// <param name="token">宿主生命周期。</param>
	/// <returns>配置切换结果。</returns>
	internal static async ValueTask<JsonObject> SwitchAsync(Configuration config, Registry registry, Instance game,
		string id, bool rollback, CancellationToken token)
	{
		if (!game.Open) throw new ApiError(409, "请先启动环境并解除维护。");
		var next = Validate(config, game, game.Process.Active, id)!;
		if (!rollback)
		{
			if (id == BASE) throw new ApiError(400, "缺少预览编号。");
			var file = Path.Combine(Home(config, game), id, "preview.json");
			if (!File.Exists(file)) throw new ApiError(409, "请先预览配置。");
			var preview = Files.Read(file);
			Check(Path.Combine(Home(config, game), id, "schema.json"), preview["fingerprint"]);
			if (preview["updated"]?.ToString() != game.State["updatedAt"]?.ToString() ||
			    preview["base"]?.ToString() != game.ConfigVersion || preview["version"]?.ToString() != game.Version)
				throw new ApiError(409, "环境版本已变化，请重新预览。");
		}
		var old = game.ConfigVersion;
		var prior = game.State.DeepClone().AsObject();
		try
		{
			await GameApi.ConfigAsync(game, id, token);
			game.State["previousConfig"] = old;
			game.State["configVersion"] = id;
			game.State["configCommit"] = next?["commit"]?.ToString();
			if (next?["ref"] != null) game.State["sourceRef"] = next["ref"]!.ToString();
			registry.Save(game);
			game.Process.Log($"配置切换成功 {id}，程序版本 {game.Version}。");
			return game.View();
		}
		catch
		{
			game.State.Clear();
			foreach (var pair in prior) game.State[pair.Key] = pair.Value?.DeepClone();
			try
			{
				await GameApi.ConfigAsync(game, old, token);
				registry.Save(game);
			}
			catch
			{
				game.State["maintenance"] = true;
				registry.Save(game);
				throw new ApiError(503, "配置状态未确认，已进入维护，请重启恢复。");
			}
			throw;
		}
	}
}
