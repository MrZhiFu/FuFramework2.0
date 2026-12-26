using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Config;
using FuFramework.Config.Tables;
using FuFramework.Foundation.Logger;
using FuFramework.Monitor;
using FuFramework.Monitor.Discovery;
using FuFramework.Monitor.NetWork;
using FuFramework.Utility.Extensions;
using Serilog;
using Serilog.Core;
using Serilog.Events;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 检查配置重载、日志路由和指标服务的启停。只在独立测试进程中使用。
/// </summary>
public static class OpsTests
{
	/// <summary>
	/// 把每条事件原样存入内存，避免依赖日志文本中的时间或堆栈格式。
	/// </summary>
	private sealed class CaptureSink : ILogEventSink
	{
		/// <summary>
		/// 此目标实际收到的事件，顺序与写入顺序相同。
		/// </summary>
		public List<LogEvent> Events { get; } = new();

		/// <summary>
		/// 记录一次写入。
		/// </summary>
		/// <param name="logEvent">日志服务送达的完整事件。</param>
		public void Emit(LogEvent logEvent)
		{
			Events.Add(logEvent);
		}
	}

	/// <summary>
	/// 执行运维回归用例，采集请求只发往本机并限制等待时长。
	/// </summary>
	/// <returns>断言全部通过时完成，失败时抛出带审计编号的异常。</returns>
	public static async ValueTask RunAsync()
	{
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
		await CheckConfigAsync(timeout.Token);
		CheckLogs();
		CheckText();
		await CheckMetricsAsync(timeout.Token);
	}

	/// <summary>
	/// 检查连续加载、失败重载、取消和成功切换整批表。
	/// </summary>
	/// <param name="cancellationToken">本轮验证的超时令牌。</param>
	/// <returns>全部读取和断言完成后结束。</returns>
	private static async ValueTask CheckConfigAsync(CancellationToken cancellationToken)
	{
		var directory = Path.Combine(AppContext.BaseDirectory, "Data");
		var config = ConfigComponent.Instance;
		try
		{
			await config.LoadConfigAsync(directory, cancellationToken);
			var items = config.GetConfig<TbItem>();
			var achievements = config.GetConfig<TbAchievement>();
			var constants = config.GetConfig<TbGlobalDefine>();
			Check(items?.Count == 12 && items.Get(10001)?.Id == 10001, "O07 道具表或道具 10001 缺失");
			Check(achievements?.Count == 2 && constants?.Count == 1, "O07 成就或全局表内容不符");

			await config.LoadConfigAsync(directory, cancellationToken);
			Check(ReferenceEquals(items, config.GetConfig<TbItem>()), "O07 重复调用替换或移除了道具表");
			try
			{
				await config.LoadConfigAsync(Path.Combine(directory, "missing"), cancellationToken, reload: true);
				throw new InvalidOperationException("[OpsTests] O07 缺失目录重载成功");
			}
			catch (DirectoryNotFoundException) { }

			try
			{
				await config.LoadConfigAsync(directory, new CancellationToken(true), reload: true);
				throw new InvalidOperationException("[OpsTests] O07 取消后仍替换了配置");
			}
			catch (OperationCanceledException) { }

			Check(ReferenceEquals(items, config.GetConfig<TbItem>()) && items.Get(10001)?.Id == 10001, "O07 重载失败后道具丢失");
			Check(ReferenceEquals(achievements, config.GetConfig<TbAchievement>()), "O07 重载失败后成就表已替换");
			Check(ReferenceEquals(constants, config.GetConfig<TbGlobalDefine>()), "O07 重载失败后全局表已替换");
			await config.LoadConfigAsync(directory, cancellationToken, reload: true);
			Check(!ReferenceEquals(items, config.GetConfig<TbItem>()) && config.GetConfig<TbItem>()?.Get(10001)?.Id == 10001, "O07 未切换新表");
		}
		finally
		{
			config.RemoveAllConfigs();
		}
	}

	/// <summary>
	/// 检查异常对象、格式正确和错误的文本，两个目标必须各自只收到指定事件。
	/// </summary>
	private static void CheckLogs()
	{
		var first = new CaptureSink();
		var second = new CaptureSink();
		using var firstLogger = new LoggerConfiguration().WriteTo.Sink(first).CreateLogger();
		using var secondLogger = new LoggerConfiguration().WriteTo.Sink(second).CreateLogger();
		var original = new InvalidOperationException("原始异常 {");
		LogHelper.Info(firstLogger, original);
		using var output = new StringWriter();
		var previous = Console.Out;
		try
		{
			Console.SetOut(output);
			LogHelper.InfoConsole(secondLogger, original);
		}
		finally
		{
			Console.SetOut(previous);
		}

		Check(output.ToString().Contains(original.Message, StringComparison.Ordinal), "O11 控制台丢失原始消息");
		Check(first.Events.Count == 1 && ReferenceEquals(first.Events[0].Exception, original), "O11 信息异常未写入指定目标");
		Check(second.Events.Count == 1 && ReferenceEquals(second.Events[0].Exception, original), "O11 控制台重载未使用指定目标");

		foreach (var text in new[] { "普通异常", "{\"id\":10001}", "{" })
		{
			var exception = new InvalidOperationException(text);
			LogHelper.Error(firstLogger, exception);
			Check(ReferenceEquals(first.Events[^1].Exception, exception) && first.Events[^1].RenderMessage() == text, "O10 原异常被遮蔽");
			LogHelper.Error(firstLogger, text);
			Check(first.Events[^1].RenderMessage().StartsWith(text + "\n", StringComparison.Ordinal), "O10 原始文本丢失");
			LogHelper.Error(firstLogger, "测试", text, 42);
			Check(first.Events[^1].RenderMessage().StartsWith($"[测试] {text}\n", StringComparison.Ordinal), "O10 带标签的异常文本丢失");
		}

		LogHelper.Error(firstLogger, "数量 {0}", 42);
		Check(first.Events.Count == 11 && first.Events[^1].RenderMessage().StartsWith("数量 42\n", StringComparison.Ordinal), "O10 后续日志写入失败");
		Check(second.Events.Count == 1, "O11 其他目标收到多余事件");
	}

	/// <summary>
	/// 检查奇偶留白、过短行宽及不同种类的空白字符。
	/// </summary>
	private static void CheckText()
	{
		Check("A".CenterAlignedText(4) == " A  ", "O11 奇数个空格未补至右侧");
		Check("AB".CenterAlignedText(4) == " AB ", "O11 偶数个空格未居中");
		Check("ABC".CenterAlignedText(2) == "ABC", "O11 窄行截断了内容");
		Check(" A\t中\u3000B\n".RemoveWhiteSpace() == "A中B", "O11 移除空白字符结果有误");
	}

	/// <summary>
	/// 两次复用同一回环端口，确认停止后端口可重新绑定且无样例指标。
	/// </summary>
	/// <param name="cancellationToken">本轮验证的超时令牌。</param>
	/// <returns>服务已关闭且重复启停检查通过时完成。</returns>
	private static async ValueTask CheckMetricsAsync(CancellationToken cancellationToken)
	{
		MetricsHelper.Stop();
		MetricsHelper.Start(0);
		MetricsHelper.Stop();
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		var port = ((IPEndPoint)listener.LocalEndpoint).Port;
		listener.Stop();
		using var http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false });
		MetricsDiscoveryHelper.ServiceCounterOptions.Set(3);
		MetricsNetWorkHelper.CurrentConnectionsGauge.Set(2);
		for (var index = 0; index < 2; index++)
		{
			try
			{
				MetricsHelper.Start(port);
				MetricsHelper.Start(port);
				var body = await http.GetStringAsync($"http://127.0.0.1:{port}/metrics", cancellationToken);
				Check(body.Contains("service_count 3", StringComparison.Ordinal), "O12 服务数量未导出");
				Check(body.Contains("current_connections 2", StringComparison.Ordinal), "O13 连接数未导出");
				Check(!body.Contains("sample_sleep_seconds_total", StringComparison.Ordinal), "O12 仍在生成样例指标");
			}
			finally
			{
				MetricsHelper.Stop();
				MetricsHelper.Stop();
			}
		}
		using var probe = new TcpListener(IPAddress.Loopback, port);
		probe.Start();
	}

	/// <summary>
	/// 在验证条件不成立时终止本组测试。
	/// </summary>
	/// <param name="condition">实际结果是否符合独立预期。</param>
	/// <param name="description">未满足的条件及对应审计编号。</param>
	private static void Check(bool condition, string description)
	{
		if (!condition) throw new InvalidOperationException($"[OpsTests] {description}");
	}
}
