using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Text.RegularExpressions;
using UnityEditor;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 批处理执行工具类。
	/// 功能：
	///     1. 执行批处理命令(.bat或.sh)。
	///     2. 标准输出逐行镜像到 Unity Console（按行内容分级：警告黄/错误红/普通白），进度条同步展示最近一行。
	///     3. 支持超时终止（默认 10 分钟），进程卡死时杀掉整棵进程树并报错。
	/// </summary>
	public static class BatchRunner
	{
		/// <summary>
		/// 默认超时时间（毫秒），导表/导协议等长任务一般 1~3 分钟，留足 10 分钟余量
		/// </summary>
		private const int DEFAULT_TIMEOUT_MS = 10 * 60 * 1000;

		/// <summary>
		/// 轮询进程退出状态的间隔（毫秒）
		/// </summary>
		private const int POLL_INTERVAL_MS = 100;

		/// <summary>
		/// 发出 Kill 后等待进程退出 / taskkill 收尾的最长时间（毫秒）
		/// </summary>
		private const int WAIT_AFTER_KILL_MS = 5000;

		/// <summary>
		/// 每次轮询进度条的增量
		/// </summary>
		private const float PROGRESS_STEP = 0.01f;

		/// <summary>
		/// 进度条上限（留出收尾空间，真正结束时由 ClearProgressBar 关闭）
		/// </summary>
		private const float PROGRESS_MAX = 0.9f;

		/// <summary>
		/// 0 ~ 0.1 表示模拟执行前的准备时间(视觉效果，不影响功能)
		/// </summary>
		private const float READY_TIME = 0.1f;

		/// <summary>
		/// ANSI 转义序列（颜色码等）——子进程输出里混入会导致 Console 显示乱码标记，转发前剥离
		/// </summary>
		private static readonly Regex s_ansiRegex = new(@"\x1B\[[0-9;]*[A-Za-z]", RegexOptions.Compiled);

		/// <summary>
		/// Unity Console rich text 黄色标记（警告行内嵌用；Debug.Log 文本支持 &lt;color&gt; 标签，需 Console 开启 rich text——默认开启）
		/// </summary>
		private const string WARNING_COLOR_OPEN  = "<color=#FFD54F>";
		private const string WARNING_COLOR_CLOSE = "</color>";

		/// <summary>
		/// 执行批处理命令(.bat或.sh)
		/// </summary>
		/// <param name="cmdPath">命令路径</param>
		/// <param name="workDir">工作目录</param>
		/// <param name="timeoutMs">超时时间（毫秒），超时会杀掉进程并抛 TimeoutException</param>
		/// <returns>是否执行成功</returns>
		public static bool RunBatch(string cmdPath, string workDir, int timeoutMs = DEFAULT_TIMEOUT_MS)
		{
			EditorUtility.DisplayProgressBar("执行批处理", "准备执行: " + cmdPath, READY_TIME);

			try
			{
				// 获取平台对应的命令执行工具和前缀参数
				var (runner, preArg) = GetPlatformCommand();

				// 执行进程（完整输出已在 RunProcess 内合并为一条 Log 级日志，此处不再重复打完成日志）
				ExecuteProcess(cmdPath, workDir, runner, preArg, timeoutMs);

				return true;
			}
			catch (Exception ex)
			{
				FuLogger.LogError($"[批处理执行异常] {ex.Message}\n命令: {cmdPath}");
				return false;
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
		}

		/// <summary>
		/// 获取平台相关的命令执行工具
		/// </summary>
		/// <returns>
		/// runner: 命令执行工具路径；
		/// preArg: 前缀参数，Windows 用 /C 执行后自动退出。
		/// Unix 不再用 bash -c（-c 的字符串会被 bash 二次分词，含空格路径会被拆开），
		/// 直接把脚本文件作为 bash 的参数，路径只作为单个 argv 传入，空格安全。
		/// </returns>
		private static (string runner, string preArg) GetPlatformCommand()
		{
			var os = Environment.OSVersion;

			if (os.Platform is PlatformID.Win32NT or PlatformID.Win32Windows)
			{
				return ("cmd.exe", "/C ");
			}

			return ("/bin/bash", string.Empty);
		}

		/// <summary>
		/// 执行进程
		/// </summary>
		/// <param name="cmdPath">命令路径</param>
		/// <param name="workDir">工作目录</param>
		/// <param name="runner">命令执行工具</param>
		/// <param name="preArg">前缀参数</param>
		/// <param name="timeoutMs">超时时间（毫秒）</param>
		private static void ExecuteProcess(string cmdPath, string workDir, string runner, string preArg, int timeoutMs)
		{
			using var process = CreateProcess(cmdPath, workDir, runner, preArg);
			RunProcess(process, timeoutMs);
		}

		/// <summary>
		/// 创建并配置进程
		/// </summary>
		/// <param name="cmdPath">命令路径</param>
		/// <param name="workDir">工作目录</param>
		/// <param name="runner">命令执行工具</param>
		/// <param name="preArg">前缀参数</param>
		/// <returns>配置好的进程实例</returns>
		private static Process CreateProcess(string cmdPath, string workDir, string runner, string preArg)
		{
			// 工作目录不存在时明确报错，不再静默忽略（否则脚本会在 Unity 当前目录下跑，产出错位）
			if (!string.IsNullOrEmpty(workDir) && !Directory.Exists(workDir))
			{
				throw new DirectoryNotFoundException($"[批处理执行] 工作目录不存在: {workDir}");
			}

			var process = new Process();

			process.StartInfo.FileName               = runner;
			process.StartInfo.Arguments              = preArg + QuoteArgument(cmdPath);
			process.StartInfo.UseShellExecute        = false;
			process.StartInfo.CreateNoWindow         = true;
			process.StartInfo.RedirectStandardOutput = true;
			process.StartInfo.RedirectStandardError  = true;

			// 管道统一按 UTF-8 解码：Luban/ProtoExport 等 dotnet 工具本身已按 UTF-8 输出，
			// 普通 Python 脚本在管道下默认走系统 GBK(936)，靠下面环境变量强制成 UTF-8，
			// 否则中文日志乱码、"警告" 关键词判定失效。
			process.StartInfo.StandardOutputEncoding = Encoding.UTF8;
			process.StartInfo.StandardErrorEncoding  = Encoding.UTF8;
			process.StartInfo.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

			if (!string.IsNullOrEmpty(workDir))
			{
				process.StartInfo.WorkingDirectory = workDir;
			}

			return process;
		}

		/// <summary>
		/// 运行进程并等待完成
		/// </summary>
		/// <param name="process">进程实例</param>
		/// <param name="timeoutMs">超时时间（毫秒），超时会杀掉进程并抛 TimeoutException</param>
		private static void RunProcess(Process process, int timeoutMs)
		{
			var logBuilder   = new StringBuilder();
			var errorBuilder = new StringBuilder();
			var outputState  = new OutputState();
			var syncRoot     = new object();

			// 异步读取标准输出：主线程只轮询退出状态，进程卡死时也能按超时杀掉（旧实现同步 ReadLine 会被卡死）
			process.OutputDataReceived += (_, e) =>
			{
				if (e.Data == null) return;

				// ANSI 转义码剥离后收集；警告行内嵌 rich text 黄色标记（Console 中该行黄色显示，日志级别不变）
				var cleanLine = s_ansiRegex.Replace(e.Data, string.Empty);
				lock (syncRoot)
				{
					if (!string.IsNullOrWhiteSpace(cleanLine))
					{
						logBuilder.AppendLine(ContainsWarning(cleanLine) ? WARNING_COLOR_OPEN + cleanLine + WARNING_COLOR_CLOSE : cleanLine);
					}
				}

				outputState.LatestLine = cleanLine;
			};

			// 异步读取错误输出，避免死锁
			process.ErrorDataReceived += (_, e) =>
			{
				if (e.Data == null) return;

				lock (syncRoot)
				{
					errorBuilder.AppendLine(e.Data);
				}
			};

			process.Start();
			process.BeginOutputReadLine();
			process.BeginErrorReadLine();

			try
			{
				var stopwatch = Stopwatch.StartNew();
				var fProgress = READY_TIME;

				while (!process.WaitForExit(POLL_INTERVAL_MS))
				{
					if (stopwatch.ElapsedMilliseconds > timeoutMs)
					{
						KillProcessTree(process);
						process.WaitForExit(WAIT_AFTER_KILL_MS);
						throw new TimeoutException($"[批处理执行超时] 已运行超过 {timeoutMs / 1000} 秒，进程已终止");
					}

					// 模拟视觉上的进度感，每次轮询进度条增加 PROGRESS_STEP 并展示最近一行输出
					fProgress = Math.Min(fProgress + PROGRESS_STEP, PROGRESS_MAX);
					EditorUtility.DisplayProgressBar("执行批处理", outputState.LatestLine ?? string.Empty, fProgress);
				}

				// 无参 WaitForExit 会等待异步输出回调排空，避免合并日志被截断
				process.WaitForExit();
			}
			finally
			{
				StopReading(process);
			}

			string fullLog;
			string errorLog;
			lock (syncRoot)
			{
				fullLog  = logBuilder.ToString().TrimEnd();
				errorLog = errorBuilder.ToString();
			}

			// 完整输出合并为一条 Log 级日志；警告行已内嵌黄色 rich text，不改变日志级别
			if (fullLog.Length > 0)
			{
				FuLogger.LogInfo(fullLog);
			}

			if (process.ExitCode != 0)
			{
				throw new Exception("[执行批处理错误]: " + errorLog);
			}
		}

		/// <summary>
		/// 终止进程及其派生的整棵进程树。
		/// cmd /C 会派生出 dotnet/python 子进程，只杀 cmd 会留下仍在写管道的孤儿；
		/// .NET Standard 2.1 没有 Process.Kill(bool) 重载，Windows 用 taskkill /T 连树一起杀。
		/// </summary>
		/// <param name="process">要终止的进程</param>
		private static void KillProcessTree(Process process)
		{
			try
			{
				if (process.HasExited) return;
			}
			catch (Exception)
			{
				return;
			}

#if UNITY_EDITOR_WIN
			try
			{
				using var killer = Process.Start(new ProcessStartInfo("taskkill", "/F /T /PID " + process.Id)
				{
					UseShellExecute = false,
					CreateNoWindow  = true,
				});
				killer?.WaitForExit(WAIT_AFTER_KILL_MS);
			}
			catch (Exception)
			{
				// 忽略：下面还有单进程兜底
			}
#endif

			// 兜底：taskkill 不可用或非 Windows 时至少结束主进程
			try
			{
				if (!process.HasExited)
				{
					process.Kill();
				}
			}
			catch (Exception)
			{
				// 进程可能刚好自行退出，忽略
			}
		}

		/// <summary>
		/// 停止异步读取（进程已退出或已取消时调用会抛异常，统一吞掉），确保 Dispose 前读取线程不再持有流
		/// </summary>
		/// <param name="process">进程实例</param>
		private static void StopReading(Process process)
		{
			try
			{
				process.CancelOutputRead();
			}
			catch (Exception)
			{
			}

			try
			{
				process.CancelErrorRead();
			}
			catch (Exception)
			{
			}
		}

		/// <summary>
		/// 给命令路径加双引号，保证含空格的路径（如安装目录带空格）能被 cmd /C 与 bash -c 正确解析
		/// </summary>
		/// <param name="value">命令路径</param>
		/// <returns>加引号后的路径</returns>
		private static string QuoteArgument(string value)
		{
			return "\"" + value + "\"";
		}

		/// <summary>
		/// 判断行是否为警告特征（命中则该行在 Console 中以黄色显示，日志级别不变）。
		/// 判定基于中英文关键词（与 gen 脚本/Luban/同步工具的输出约定对齐），不追求完备——漏判只是普通白色显示。
		/// </summary>
		/// <param name="line">待判定的输出行</param>
		/// <returns>是否为警告行</returns>
		private static bool ContainsWarning(string line)
		{
			return line.Contains("警告") || line.Contains("WARNING") || line.Contains("Warning");
		}

		/// <summary>
		/// 异步输出回调与主线程共享的状态
		/// </summary>
		private sealed class OutputState
		{
			/// <summary>
			/// 最近一行输出（回调线程写、主线程读，volatile 保证可见性；未产生输出时为 null）
			/// </summary>
			public volatile string LatestLine;
		}
	}
}
