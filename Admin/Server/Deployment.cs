using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 发布步骤以网关关停、进程回存、探活和最后提交为界。
/// </summary>
internal sealed class Deployment(Configuration config, Registry registry)
{
	/// <summary>
	/// 重启时优先隔离旧路由，一个版本损坏不应妨碍其他环境恢复。
	/// </summary>
	/// <param name="token">宿主停机信号。</param>
	/// <returns>所有环境恢复完成。</returns>
	internal async ValueTask RecoverAsync(CancellationToken token)
	{
		foreach (var game in registry.Games.Values)
		{
			token.ThrowIfCancellationRequested();
			registry.Register(game, true);
			if (!game.Enabled) continue;
			try
			{
				var directory = Files.Prepare(config, game, game.Version);
				await game.Process.StartAsync(config, game, directory, token);
				registry.Register(game);
			}
			catch (Exception error) when (!token.IsCancellationRequested)
			{
				game.Process.Log(error is ApiError known ? known.Message : "环境恢复失败，请检查产物和状态目录。");
			}
		}
	}

	/// <summary>
	/// 运维入口只有创建者与管理员可以调用。
	/// </summary>
	/// <param name="game">目标环境。</param>
	/// <param name="action">已匹配的运维动作。</param>
	/// <param name="body">参数。</param>
	/// <param name="token">宿主停机信号。</param>
	/// <returns>动作完成后的环境。</returns>
	internal async ValueTask<JsonObject> ManageAsync(Instance game, string action, JsonObject body, CancellationToken token)
	{
		switch (action)
		{
			case "config":
				return await ConfigRelease.SwitchAsync(config, registry, game, body["id"]?.GetValue<string>() ?? "", false, token);
			case "configRollback":
				var previousConfig = game.State["previousConfig"]?.ToString() ?? throw new ApiError(409, "没有可回滚的配置。");
				return await ConfigRelease.SwitchAsync(config, registry, game, previousConfig, true, token);
			case "maintenance":
				game.State["maintenance"] = body["maintenance"]?.GetValue<bool>() ?? throw new ApiError(400, "请明确指定维护状态。");
				break;
			case "share":
				game.State["sharedWith"] = registry.Members(body["sharedWith"]?.AsArray() ?? throw new ApiError(400, "缺少共享名单。"));
				break;
			case "stop":
				registry.Register(game, true);
				game.Process.Stop();
				game.State["enabled"] = false;
				break;
			case "start":
			case "restart":
				if (action == "start" && game.Process.Ready) return game.View();
				var directory = Files.Prepare(config, game, game.Version);
				var branch = Files.Branch(directory);
				registry.Register(game, true);
				game.Process.Stop();
				game.State["enabled"] = true;
				registry.Save(game);
				await game.Process.StartAsync(config, game, directory, token);
				game.State["branch"] = branch;
				break;
			case "rollback":
			case "deploy":
			case "hotfix":
				var version = action == "rollback" ? game.State["previousVersion"]!.ToString() : body["version"]?.GetValue<string>();
				if (string.IsNullOrEmpty(version)) throw new ApiError(400, "缺少目标版本。");
				await SwitchAsync(game, version, action == "hotfix", action == "rollback", token);
				break;
			default:
				throw new ApiError(404, "操作不存在。");
		}
		registry.Save(game);
		game.Process.Log($"完成操作 {action}，当前版本 {game.Version}。");
		return game.View();
	}

	/// <summary>
	/// 新版启动失败时恢复旧版。停服本身失败则立即退出，禁止在回存未确认时启动第二个写入者。
	/// </summary>
	/// <param name="game">目标环境。</param>
	/// <param name="version">目标版本。</param>
	/// <param name="reload">是否仅热更。</param>
	/// <param name="rollback">回滚时一并恢复对应的配置版本。</param>
	/// <param name="token">宿主停机信号。</param>
	/// <returns>切换完成。</returns>
	private async ValueTask SwitchAsync(Instance game, string version, bool reload, bool rollback, CancellationToken token)
	{
		if (reload && !game.Process.Ready) throw new ApiError(409, "请先启动环境。");
		var next = Files.Prepare(config, game, version);
		var branch = Files.Branch(next);
		var prior = game.ConfigVersion;
		if (reload)
		{
			ConfigRelease.Validate(config, game, next, prior);
			var name = Files.StageHotfix(game.Process.Active, next);
			await GameApi.ReloadAsync(game, name, token);
		}
		else
		{
			var target = rollback ? game.State["rollbackConfig"]?.ToString() ?? ConfigRelease.BASE : ConfigRelease.BASE;
			var metadata = ConfigRelease.Validate(config, game, next, target);
			var wasReady = game.Process.Ready;
			var previous = wasReady ? Files.Prepare(config, game, game.Version) : null;
			registry.Register(game, true);
			game.Process.Stop();
			try
			{
				game.State["configVersion"] = target;
				await game.Process.StartAsync(config, game, next, token);
				game.State.Remove("previousConfig");
				game.State["configCommit"] = metadata?["commit"]?.ToString();
			}
			catch
			{
				game.State["configVersion"] = prior;
				if (previous == null || game.Process.Alive || token.IsCancellationRequested) throw;
				game.Process.Log("发布失败，正在恢复原运行版本。");
				await game.Process.StartAsync(config, game, previous, token);
				registry.Register(game);
				throw new ApiError(503, "新版本启动失败，已恢复旧版本。");
			}
		}
		if (version != game.Version)
		{
			game.State["previousVersion"] = game.Version;
			game.State["rollbackConfig"] = prior;
		}
		if (branch.StartsWith("refs/", StringComparison.Ordinal)) game.State["programRef"] = branch;
		game.State["version"] = version;
		game.State["branch"] = branch;
		game.State["enabled"] = true;
	}
}
