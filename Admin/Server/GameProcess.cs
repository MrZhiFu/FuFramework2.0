using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;

namespace FuFramework.Admin;

/// <summary>
/// 托管一份 Game 进程。只有旧进程确认退出后才能启动另一份。
/// </summary>
internal sealed class GameProcess
{
	/// <summary>
	/// 保留进程句柄，避免用复用的系统 PID 接管其他进程。
	/// </summary>
	private Process? m_child;

	/// <summary>
	/// 只有通过认证探活且尚未请求停服的进程才能接入。
	/// </summary>
	private bool m_ready;

	/// <summary>
	/// 只记录运维事件，禁止把子进程的原始输出转交浏览器。
	/// </summary>
	private readonly Queue<string> m_lines = new();

	/// <summary>
	/// 正在运行的完整发行目录。
	/// </summary>
	internal string Active { get; private set; } = string.Empty;

	/// <summary>
	/// 进程是否仍可能写入数据。
	/// </summary>
	internal bool Alive => m_child is { HasExited: false };

	/// <summary>
	/// 是否通过就绪检查。
	/// </summary>
	internal bool Ready => m_ready && Alive;

	/// <summary>
	/// 记录当前实例内的运维状态。
	/// </summary>
	/// <param name="message">不包含秘密的事件。</param>
	internal void Log(string message)
	{
		if (m_lines.Count == Limits.HISTORY_COUNT) m_lines.Dequeue();
		m_lines.Enqueue($"{DateTimeOffset.UtcNow:u} {message}");
	}

	/// <summary>
	/// 最近状态记录，随管理进程重启清空。
	/// </summary>
	/// <returns>事件行。</returns>
	internal JsonObject Logs()
	{
		var lines = new JsonArray();
		foreach (var line in m_lines) lines.Add(JsonValue.Create(line));
		return new JsonObject { ["lines"] = lines };
	}

	/// <summary>
	/// 开服前检查固定的回环端口，实际所有权仍以 Game 成功监听为准。
	/// </summary>
	/// <param name="port">第一个端口。</param>
	/// <returns>是否能绑定全部端口。</returns>
	internal static bool Available(int port)
	{
		try
		{
			for (var i = port; i < port + Limits.PORT_COUNT; i++)
			{
				if (i == 27017) return false;
				using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
				socket.Bind(new IPEndPoint(IPAddress.Loopback, i));
			}
			return true;
		}
		catch (SocketException)
		{
			return false;
		}
	}

	/// <summary>
	/// 使用固定入口、无 shell 和独立数据库，管理配置不会传给游戏进程。
	/// </summary>
	/// <param name="config">受信配置。</param>
	/// <param name="game">目标实例。</param>
	/// <param name="directory">已验证的私有发行目录。</param>
	/// <returns>子进程启动参数。</returns>
	private static ProcessStartInfo Options(Configuration config, Instance game, string directory)
	{
		var info = new ProcessStartInfo("dotnet")
		{
			WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
			RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
		};
		info.ArgumentList.Add(Path.Combine(directory, Limits.LAUNCHER));
		var env = info.Environment;
		env.Clear();
		foreach (var name in new[] { "SystemRoot", "PATH", "HOME", "USERPROFILE", "TEMP", "TMP", "TMPDIR", "DOTNET_ROOT", "LOCALAPPDATA" })
			if (Environment.GetEnvironmentVariable(name) is { } value) env[name] = value;
		env["ServerType"] = "Game";
		env["ServerId"] = game.Zone.ToString();
		env["ServerInstanceId"] = game.Slot.ToString();
		env["InnerIp"] = env["OuterIp"] = Limits.LOOPBACK;
		env["HttpPort"] = game.Port.ToString();
		env["InnerPort"] = (game.Port + 1).ToString();
		env["WsPort"] = (game.Port + 2).ToString();
		env["APMPort"] = (game.Port + 3).ToString();
		env["ASPNETCORE_URLS"] = game.Url;
		env["DataBaseUrl"] = config.MongoUrl;
		env["DataBaseName"] = game.Database;
		env["FU_GAME_ADMIN_TOKEN"] = game.Secret;
		env["FU_GAME_SUPERVISED"] = "1";
		env["FU_CONFIG_HOME"] = ConfigRelease.Home(config, game);
		env["FU_CONFIG_VERSION"] = game.ConfigVersion;
		env["FU_GAME_LEASE"] = Path.Combine(config.Root, game.Id, "game.lock");
		return info;
	}

	/// <summary>
	/// 只在认证探活成功后确认发布成功。
	/// </summary>
	/// <param name="config">受信参数。</param>
	/// <param name="game">目标实例。</param>
	/// <param name="directory">私有发行目录。</param>
	/// <param name="token">宿主停机信号。</param>
	/// <returns>探活结束。</returns>
	internal async ValueTask StartAsync(Configuration config, Instance game, string directory, CancellationToken token)
	{
		if (Alive) throw new ApiError(409, "原进程尚未退出，禁止重复启动。");
		ConfigRelease.Validate(config, game, directory, game.ConfigVersion);
		if (!Available(game.Port)) throw new ApiError(409, "预留端口已被占用。");
		token.ThrowIfCancellationRequested();
		m_ready = false;
		m_child?.Dispose();
		m_child = Process.Start(Options(config, game, directory)) ?? throw new ApiError(503, "无法启动游戏进程。");
		m_child.BeginOutputReadLine();
		m_child.BeginErrorReadLine();
		Active = directory;
		Log("开始启动，等待认证探活。");
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(Limits.POLL_MS));
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
		timeout.CancelAfter(Limits.POLL_MS * Limits.START_POLLS);
		try
		{
			while (Alive && await timer.WaitForNextTickAsync(timeout.Token))
			{
				if (!await GameApi.HealthyAsync(game, timeout.Token) || !Alive) continue;
				m_ready = true;
				Log("游戏进程已就绪。");
				return;
			}
		}
		catch (OperationCanceledException) when (!token.IsCancellationRequested)
		{
			// 统一报告超时。
		}
		finally
		{
			if (!m_ready && Alive) Stop();
		}
		Log("启动失败，请检查私有发布目录内的游戏日志。");
		throw new ApiError(503, "游戏进程启动失败或探活超时。");
	}

	/// <summary>
	/// 先通知 Game 回存再等待退出，超时不会强杀或继续部署。
	/// </summary>
	internal void Stop()
	{
		m_ready = false;
		if (m_child == null) return;
		var requested = Alive;
		if (requested)
		{
			Log("请求回存并关闭游戏进程。");
			try
			{
				m_child.StandardInput.Close();
			}
			catch (IOException)
			{
				// 已经断开的输入管道同样触发停机。
			}
			if (!m_child.WaitForExit(Limits.STOP_MS))
				throw new ApiError(503, "等待回存超时，未继续切换版本。");
		}
		var code = m_child.ExitCode;
		m_child.Dispose();
		m_child = null;
		Log($"游戏进程已退出，返回码 {code}。");
		if (requested && code != 0) throw new ApiError(503, "游戏进程异常退出，请核查回存结果。");
	}
}
