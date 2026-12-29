using System.Diagnostics;
using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>只允许运行宿主配置的 Git/Luban 构建器。来自网页的字段不进入命令行解释器。</summary>
internal static class SourceBuild
{
	/// <summary>单机同时只运行一次检出或构建，避免构建挤占 Game 资源。</summary>
	private static readonly SemaphoreSlim sr_worker = new(1, 1);

	/// <summary>在独立目录生成配置或编译指定提交的游戏包。</summary>
	/// <param name="config">运行目录。</param>
	/// <param name="user">请求人。</param>
	/// <param name="action">已知构建动作。</param>
	/// <param name="body">选择的引用和提交。</param>
	/// <param name="stage">宿主确定的预览目录。</param>
	/// <param name="token">请求断开或宿主关闭信号。</param>
	/// <returns>分支、历史、配置元数据或已发布版本号。</returns>
	internal static async ValueTask<JsonObject> RunAsync(Configuration config, Account user, string action, JsonObject body,
		string? stage, CancellationToken token)
	{
		if (!user.Writer || action == "build" && !user.Admin) throw new ApiError(403, "只有管理员可编译并发布服务器程序。");
		if (action is not ("refs" or "history" or "fetch" or "prepare" or "build")) throw new ApiError(404, "未知构建动作。");
		var tools = Environment.GetEnvironmentVariable("FU_OPS_TOOLS");
		if (string.IsNullOrEmpty(tools)) throw new ApiError(503, "请通过新版 ServerOps 启动本机构建服务。");
		var reference = body["ref"]?.GetValue<string>() ?? "";
		var commit = body["commit"]?.GetValue<string>() ?? "";
		if (action is "build" or "prepare" &&
		    (commit.Length != 40 || commit.AsSpan().IndexOfAnyExcept("0123456789abcdef") >= 0))
			throw new ApiError(400, "请选择完整提交。");
		if (action is "build" or "prepare" or "history" && !reference.StartsWith("refs/", StringComparison.Ordinal))
			throw new ApiError(400, "请从列表选择分支或标签。");
		var version = action == "build" ? $"git-{commit[..10]}-{Guid.NewGuid().ToString("N")[..10]}" : "";
		var start = new ProcessStartInfo
		{
			WorkingDirectory = tools, CreateNoWindow = true, UseShellExecute = false,
			RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
		};
		if (action == "build")
		{
			start.FileName = Environment.GetEnvironmentVariable("FU_OPS_PWSH") ?? "pwsh";
			foreach (var arg in new[] { "-NoProfile", "-NonInteractive", "-File", Path.Combine(tools, "Build.ps1"),
				         "-Root", Directory.GetParent(config.Root)!.FullName, "-Version", version, "-GitReference", reference,
				         "-Commit", commit, "-GameOnly" }) start.ArgumentList.Add(arg);
		}
		else
		{
			start.FileName = "python";
			start.ArgumentList.Add("-B");
			start.ArgumentList.Add(Path.Combine(tools, "Source.py"));
			start.ArgumentList.Add("run");
		}
		if (!await sr_worker.WaitAsync(0, token)) throw new ApiError(409, "构建器忙，请稍后重试。");
		try
		{
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
			timeout.CancelAfter(TimeSpan.FromMinutes(8));
			using var child = Process.Start(start) ?? throw new ApiError(503, "无法启动构建器。");
			try
			{
				var output = child.StandardOutput.ReadToEndAsync(timeout.Token);
				var errors = child.StandardError.ReadToEndAsync(timeout.Token);
				if (action != "build")
				{
					var input = new JsonObject { ["op"] = action, ["ref"] = reference, ["commit"] = commit, ["stage"] = stage };
					await child.StandardInput.WriteAsync(input.ToJsonString().AsMemory(), timeout.Token);
				}
				child.StandardInput.Close();
				await child.WaitForExitAsync(timeout.Token);
				var result = await output;
				var diagnostics = await errors;
				if (child.ExitCode != 0)
				{
					if (action == "build")
					{
						var logRoot = Directory.CreateDirectory(Path.Combine(config.Root, "build-logs"));
						await File.WriteAllTextAsync(Path.Combine(logRoot.FullName, version + ".log"), result + diagnostics, token);
						throw new ApiError(409, $"Git 构建失败，请检查宿主 state/build-logs/{version}.log。");
					}
					if (action == "fetch") throw new ApiError(502, "拉取 origin 失败，请检查宿主的只读 Git 凭据和网络。");
					if (diagnostics.Contains("merge-base", StringComparison.Ordinal)) throw new ApiError(400, "提交不属于该分支。");
					throw new ApiError(409, "生成或构建失败，请检查所选提交、宿主 Luban 与发行包兼容性。");
				}
				return action == "build" ? new JsonObject { ["version"] = version } : JsonNode.Parse(result)!.AsObject();
			}
			finally
			{
				if (!child.HasExited) child.Kill(true);
			}
		}
		finally
		{
			sr_worker.Release();
		}
	}
}
