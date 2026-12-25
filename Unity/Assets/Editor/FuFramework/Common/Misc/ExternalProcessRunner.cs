using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
#if UNITY_EDITOR_WIN
using Microsoft.Win32.SafeHandles;
#endif

// ReSharper disable once CheckNamespace
namespace FuFramework.Core.Editor
{
	/// <summary>
	/// 在同一时限内等待外部命令退出并读完两路输出。
	/// </summary>
	internal static class ExternalProcessRunner
	{
		/// <summary>
		/// 终止命令和确认退出共用的额外时限，单位为毫秒。
		/// </summary>
		private const int CLEANUP_TIMEOUT_MS = 1000;

		/// <summary>
		/// 每路最多保留的 UTF-16 代码单元数。
		/// </summary>
		private const int OUTPUT_CAPACITY = 65_536;

		/// <summary>
		/// 单次最多读取的字符数。
		/// </summary>
		private const int READ_BLOCK_SIZE = 4_096;

		/// <summary>
		/// 需要保留文本的输出管道。
		/// </summary>
		internal enum EOutputMode
		{
			/// <summary>
			/// 同时保留标准输出和标准错误。
			/// </summary>
			Both,

			/// <summary>
			/// 仅保留标准输出。
			/// </summary>
			StandardOutput,

			/// <summary>
			/// 两路均读取后丢弃。
			/// </summary>
			Discard
		}

		/// <summary>
		/// 进程执行状态。
		/// </summary>
		internal enum EStatus
		{
			/// <summary>
			/// 已取得退出码并读完两路输出，业务是否成功由调用方根据退出码判断。
			/// </summary>
			Completed,

			/// <summary>
			/// 进程或输出管道超时。
			/// </summary>
			TimedOut,

			/// <summary>
			/// 启动或执行异常。
			/// </summary>
			Failed
		}

		/// <summary>
		/// 本次执行结束时的输出快照。
		/// </summary>
		internal readonly struct Result
		{
			/// <summary>
			/// 执行状态。
			/// </summary>
			public EStatus Status { get; }

			/// <summary>
			/// 正常结束时取得的退出码。
			/// </summary>
			public int? ExitCode { get; }

			/// <summary>
			/// 标准输出。
			/// </summary>
			public string StandardOutput { get; }

			/// <summary>
			/// 标准错误。
			/// </summary>
			public string StandardError { get; }

			/// <summary>
			/// 标准输出是否已截断。
			/// </summary>
			public bool OutputTruncated { get; }

			/// <summary>
			/// 标准错误是否已截断。
			/// </summary>
			public bool ErrorTruncated { get; }

			/// <summary>
			/// 超时或执行异常时的原因。
			/// </summary>
			public string ErrorMessage { get; }

			/// <summary>
			/// 保存执行结果。
			/// </summary>
			/// <param name="status">执行状态。</param>
			/// <param name="exitCode">退出码。</param>
			/// <param name="output">标准输出。</param>
			/// <param name="error">标准错误。</param>
			/// <param name="message">异常或超时说明。</param>
			/// <param name="outputTruncated">标准输出是否已截断。</param>
			/// <param name="errorTruncated">标准错误是否已截断。</param>
			internal Result(EStatus status, int? exitCode, string output, string error, string message, bool outputTruncated = false, bool errorTruncated = false)
			{
				Status          = status;
				ExitCode        = exitCode;
				StandardOutput  = output;
				StandardError   = error;
				ErrorMessage    = message;
				OutputTruncated = outputTruncated;
				ErrorTruncated  = errorTruncated;
			}
		}

		/// <summary>
		/// 读取线程独占写入环形数组，结束后由调用方按时间顺序取出尾部。
		/// </summary>
		private sealed class OutputBuffer
		{
			/// <summary>
			/// 首次收到内容时才分配。
			/// </summary>
			private char[] m_chars;

			/// <summary>
			/// 下次写入位置。
			/// </summary>
			private int m_next;

			/// <summary>
			/// 已保存的字符数。
			/// </summary>
			private int m_length;

			/// <summary>
			/// 是否覆盖过头部内容。
			/// </summary>
			public bool Truncated { get; private set; }

			/// <summary>
			/// 追加一个读取块，越过数组末尾时从头继续写入。
			/// </summary>
			/// <param name="block">读取缓冲。</param>
			/// <param name="count">本次读到的字符数。</param>
			public void Append(char[] block, int count)
			{
				m_chars ??= new char[OUTPUT_CAPACITY];
				var first = Math.Min(count, OUTPUT_CAPACITY - m_next);
				Array.Copy(block, 0, m_chars, m_next, first);
				if (first < count) Array.Copy(block, first, m_chars, 0, count - first);

				Truncated |= m_length + count > OUTPUT_CAPACITY;
				m_next    = (m_next + count) % OUTPUT_CAPACITY;
				m_length  = Math.Min(OUTPUT_CAPACITY, m_length + count);
			}

			/// <summary>
			/// 取出完整尾部，截断处不保留孤立的低代理字符。
			/// </summary>
			/// <returns>按原顺序排列的文本。</returns>
			public override string ToString()
			{
				if (m_length == 0) return string.Empty;
				if (!Truncated) return new string(m_chars, 0, m_length);

				var start = m_next;
				if (char.IsLowSurrogate(m_chars[start])) start++;
				return new StringBuilder(m_length).Append(m_chars, start, m_length - start).Append(m_chars, 0, m_next).ToString();
			}
		}

		/// <summary>
		/// 一条输出管道的读取线程。只丢弃文本的管道也要持续读取，避免子进程写满后阻塞。
		/// </summary>
		private sealed class PipeReader
		{
			/// <summary>
			/// 两路读取共用的完成通知。
			/// </summary>
			private readonly object m_gate;

			/// <summary>
			/// 读取线程。
			/// </summary>
			private readonly Thread m_thread;

			/// <summary>
			/// 超时后不再发起新读取。
			/// </summary>
			private volatile bool m_stopping;

			/// <summary>
			/// 是否已经结束读取。
			/// </summary>
			public volatile bool m_Done;

			/// <summary>
			/// 读取失败时的错误码。
			/// </summary>
			public int? ErrorCode { get; private set; }

			/// <summary>
			/// 仅在读取结束后使用。
			/// </summary>
			public OutputBuffer Buffer { get; }

			/// <summary>
			/// 准备独立读取线程。
			/// </summary>
			/// <param name="gate">本次调用的完成通知。</param>
			/// <param name="reader">输出流。</param>
			/// <param name="capture">是否保留文本。</param>
			public PipeReader(object gate, StreamReader reader, bool capture)
			{
				m_gate   = gate;
				m_thread = new Thread(() => Read(reader)) { IsBackground = true };
				Buffer   = capture ? new OutputBuffer() : null;
				m_thread.Start();
			}

			/// <summary>
			/// 按固定大小分块读取，不等待换行。
			/// </summary>
			/// <param name="reader">输出流。</param>
			private void Read(StreamReader reader)
			{
				int? error = null;
				try
				{
#if UNITY_EDITOR_WIN
					m_threadId = GetCurrentThreadId();
#endif
					using var stream = reader;
					var block = new char[READ_BLOCK_SIZE];
					while (!m_stopping)
					{
						var count = stream.Read(block, 0, block.Length);
						if (count == 0) break;
						Buffer?.Append(block, count);
					}
				}
				catch (Exception exception)
				{
					error = exception.HResult;
				}
				finally
				{
					lock (m_gate)
					{
						ErrorCode = error;
						m_Done    = true;
						Monitor.Pulse(m_gate);
					}
				}
			}

			/// <summary>
			/// 在清理预算内停止读取。外壳退出后其他进程仍可能持有管道写端。
			/// </summary>
			/// <param name="timer">清理计时器。</param>
			/// <returns>读取线程是否已退出。</returns>
			public bool Stop(Stopwatch timer)
			{
				const int RETRY_MILLISECONDS = 20;
				m_stopping = true;
				while (m_thread.IsAlive)
				{
#if UNITY_EDITOR_WIN
					CancelRead();
#endif
					var remaining = Remaining(timer, CLEANUP_TIMEOUT_MS);
					if (remaining == 0) return false;
					if (m_thread.Join(Math.Min(remaining, RETRY_MILLISECONDS))) return true;
				}

				return true;
			}

#if UNITY_EDITOR_WIN
			/// <summary>
			/// Windows 同步读取所属的系统线程号。
			/// </summary>
			private volatile uint m_threadId;

			/// <summary>
			/// 只取消本次读取线程的阻塞操作，线程退出前必须先在同一把锁内发布完成。
			/// </summary>
			private void CancelRead()
			{
				lock (m_gate)
				{
					if (m_Done || m_threadId == 0) return;
					const uint THREAD_TERMINATE = 0x0001;
					using var handle = OpenThread(THREAD_TERMINATE, false, m_threadId);
					if (!handle.IsInvalid) CancelSynchronousIo(handle);
				}
			}

			/// <summary>
			/// 取得当前读取线程号。
			/// </summary>
			/// <returns>系统线程号。</returns>
			[System.Runtime.InteropServices.DllImport("kernel32.dll")]
			private static extern uint GetCurrentThreadId();

			/// <summary>
			/// 打开读取线程句柄。
			/// </summary>
			/// <param name="access">访问权限。</param>
			/// <param name="inherit">是否允许继承。</param>
			/// <param name="id">线程号。</param>
			/// <returns>线程句柄。</returns>
			[System.Runtime.InteropServices.DllImport("kernel32.dll")]
			private static extern SafeWaitHandle OpenThread(uint access, bool inherit, uint id);

			/// <summary>
			/// 请求取消阻塞的同步读取。
			/// </summary>
			/// <param name="handle">线程句柄。</param>
			/// <returns>是否发出请求。</returns>
			[System.Runtime.InteropServices.DllImport("kernel32.dll")]
			private static extern bool CancelSynchronousIo(SafeWaitHandle handle);
#endif
		}

		/// <summary>
		/// 同时读取两路输出，重定向的标准输入在启动后立即关闭。
		/// </summary>
		/// <param name="startInfo">关闭外壳执行并重定向两路输出的启动参数。</param>
		/// <param name="timeoutMilliseconds">从启动成功开始计算的时限，单位为毫秒。</param>
		/// <param name="mode">保留文本的管道。</param>
		/// <returns>执行状态、输出和可用的退出码。</returns>
		internal static Result Run(ProcessStartInfo startInfo, int timeoutMilliseconds, EOutputMode mode = EOutputMode.Both)
		{
			if (startInfo == null || startInfo.UseShellExecute || !startInfo.RedirectStandardOutput || !startInfo.RedirectStandardError || timeoutMilliseconds <= 0)
				return new Result(EStatus.Failed, null, string.Empty, string.Empty, "外部命令启动参数或时限无效。");

			using var process = new Process { StartInfo = startInfo };
			PipeReader output = null;
			PipeReader error  = null;
			var started = false;
			var status  = EStatus.Failed;
			var message = string.Empty;
			int? exitCode = null;
			try
			{
				started = process.Start();
				if (!started) return new Result(EStatus.Failed, null, string.Empty, string.Empty, "外部命令启动失败。");

				var timer = Stopwatch.StartNew();
				var gate  = new object();
				output = new PipeReader(gate, process.StandardOutput, mode != EOutputMode.Discard);
				error  = new PipeReader(gate, process.StandardError, mode == EOutputMode.Both);
				if (startInfo.RedirectStandardInput) process.StandardInput.Close();

				lock (gate)
				{
					while ((!output.m_Done || !error.m_Done) && !output.ErrorCode.HasValue && !error.ErrorCode.HasValue)
					{
						if (!Monitor.Wait(gate, Remaining(timer, timeoutMilliseconds))) break;
					}

					var code = output.ErrorCode ?? error.ErrorCode;
					if (code.HasValue) message = $"外部命令读取异常（错误码 0x{code.Value:X8}）。";
					else if (output.m_Done && error.m_Done && process.WaitForExit(Remaining(timer, timeoutMilliseconds)))
					{
						exitCode = process.ExitCode;
						status   = EStatus.Completed;
					}
					else
					{
						status  = EStatus.TimedOut;
						message = $"外部命令执行超时（{timeoutMilliseconds} 毫秒）。";
					}
				}
			}
			catch (Win32Exception exception)
			{
				// Mono 的异常消息可能包含完整命令行，诊断只保留系统错误码。
				message = $"外部命令执行异常（系统错误码 {exception.NativeErrorCode}）。";
			}
			catch (Exception exception)
			{
				message = $"外部命令执行异常（错误码 0x{exception.HResult:X8}）。";
			}
			finally
			{
				if (started && status != EStatus.Completed)
				{
					var cleanup = Stopwatch.StartNew();
					if (!TryStop(process)) message += "后代进程清理未确认，请检查执行结果。";
					if ((output?.Stop(cleanup) == false) | (error?.Stop(cleanup) == false)) message += "输出管道清理未确认。";
				}
			}

			var stdout = output?.m_Done == true ? output.Buffer : null;
			var stderr = error?.m_Done == true ? error.Buffer : null;
			return new Result(status, exitCode, stdout?.ToString() ?? string.Empty, stderr?.ToString() ?? string.Empty, message,
			                  stdout?.Truncated == true, stderr?.Truncated == true);
		}

		/// <summary>
		/// 计算剩余等待时间，避免负值被解释为无限等待。
		/// </summary>
		/// <param name="timer">本轮计时器。</param>
		/// <param name="limit">时限，单位为毫秒。</param>
		/// <returns>可用的等待毫秒数。</returns>
		private static int Remaining(Stopwatch timer, int limit) => (int)Math.Max(0L, limit - timer.ElapsedMilliseconds);

		/// <summary>
		/// 仅终止本次启动的进程，外壳已退出时不再使用旧进程号。
		/// </summary>
		/// <param name="process">当前命令。</param>
		/// <returns>是否确认进程树清理成功。</returns>
		private static bool TryStop(Process process)
		{
			var timer = Stopwatch.StartNew();
			try
			{
#if UNITY_EDITOR_WIN
				if (process.HasExited) return false;
				var stopped = TryStopTree(process, timer);
#else
				const bool stopped = false;
#endif
				if (!process.HasExited) process.Kill();
				return process.WaitForExit(Remaining(timer, CLEANUP_TIMEOUT_MS)) && stopped;
			}
			catch (Exception)
			{
				// 无法确认进程是否已退出，交给调用方提示。
				return false;
			}
		}

#if UNITY_EDITOR_WIN
		/// <summary>
		/// 使用系统工具终止仍由本次命令持有的进程树。
		/// </summary>
		/// <param name="process">当前命令。</param>
		/// <param name="timer">清理计时器。</param>
		/// <returns>系统工具是否报告成功。</returns>
		private static bool TryStopTree(Process process, Stopwatch timer)
		{
			try
			{
				var tool = System.IO.Path.Combine(Environment.SystemDirectory, "taskkill.exe");
				var info = new ProcessStartInfo(tool, "/F /T /PID " + process.Id)
				{
					UseShellExecute = false,
					CreateNoWindow  = true,
				};

				if (process.HasExited) return false;
				using var killer = Process.Start(info);
				if (killer == null) return false;
				if (killer.WaitForExit(Remaining(timer, CLEANUP_TIMEOUT_MS))) return killer.ExitCode == 0;

				if (!killer.HasExited) killer.Kill();
				return false;
			}
			catch (Exception)
			{
				// 系统工具不可用时由上层继续尝试终止主进程。
				return false;
			}
		}
#endif
	}
}
