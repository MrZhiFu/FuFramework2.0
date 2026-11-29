#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using AOT.Framework.Core.Log;
using Cysharp.Threading.Tasks;
using Hotfix.Framework.Core;
using UnityEngine;

namespace Hotfix.Framework.DeviceProbe
{
	/// <summary>
	/// 真机探针服务：在设备（或编辑器 Play 模式）监听 127.0.0.1:6500，
	/// 接收 PC 侧投递的探针程序集并执行，结果按约定 JSON 回传。
	/// 协议与 PC 侧 DevicescriptExecutionHandler 共用同一份约定：4 字节大端长度前缀 + UTF-8 JSON。
	/// 仅在编辑器与 Development 构建中编译，正式包整段剔除。
	/// </summary>
	internal static class DeviceProbeServer
	{
		/// <summary>
		/// 监听端口，与 PC 侧 DeviceProbeProtocol.ListenPort 保持一致。
		/// </summary>
		private const int LISTEN_PORT = 6500;

		/// <summary>
		/// 帧头长度：4 字节大端长度前缀。
		/// </summary>
		private const int FRAME_HEADER_SIZE = 4;

		/// <summary>
		/// 单帧字节上限，防止异常长度前缀导致巨量分配。
		/// </summary>
		private const int MAX_FRAME_BYTES = 8 * 1024 * 1024;

		/// <summary>
		/// 监听器实例。
		/// </summary>
		private static TcpListener s_listener;

		/// <summary>
		/// 服务生命周期的令牌签发器。
		/// </summary>
		private static CancellationTokenIssuer s_issuer;

		/// <summary>
		/// 是否已启动，防止重复监听。
		/// </summary>
		private static bool s_started;

		/// <summary>
		/// 启动探针服务；已在运行则直接返回。
		/// </summary>
		public static void Start()
		{
			if (s_started)
			{
				return;
			}

			try
			{
				s_listener = new TcpListener(IPAddress.Loopback, LISTEN_PORT);
				s_listener.Start();
			}
			catch (Exception ex)
			{
				FuLogger.LogError($"监听 {LISTEN_PORT} 失败（端口可能被占用）：{ex.Message}");
				s_listener = null;
				return;
			}

			s_issuer = new CancellationTokenIssuer();
			s_started = true;
			// 退出 Play 模式 / 退出游戏时释放监听端口，否则静态 TcpListener 会一直占着 6500：
			// 本项目关闭了 Domain Reload，静态对象跨 Play 会话存活，端口不释放会让
			// `adb forward tcp:6500` 报「每个套接字地址只允许使用一次 (10048)」。
			Application.quitting += Stop;
			FuLogger.LogInfo($"真机探针服务已启动：127.0.0.1:{LISTEN_PORT}");
			AcceptLoopAsync(s_issuer.Token).Forget();
		}

		/// <summary>
		/// 停止探针服务并释放监听端口。
		/// </summary>
		public static void Stop()
		{
			if (!s_started)
			{
				return;
			}

			Application.quitting -= Stop;
			s_started = false;
			s_issuer?.Cancel();
			s_issuer?.Dispose();
			s_issuer = null;

			try
			{
				s_listener?.Stop();
			}
			catch (Exception)
			{
				// 停监听失败不影响后续，端口会随进程结束释放
			}
			s_listener = null;
			FuLogger.LogInfo("真机探针服务已停止");
		}

		/// <summary>
		/// 接受连接的循环。
		/// </summary>
		/// <param name="token">生命周期令牌</param>
		/// <returns>无返回值的异步任务</returns>
		private static async UniTaskVoid AcceptLoopAsync(CancellationToken token)
		{
			while (!token.IsCancellationRequested)
			{
				TcpClient client;
				try
				{
					client = await s_listener.AcceptTcpClientAsync().AsUniTask(useCurrentSynchronizationContext: false);
				}
				catch (ObjectDisposedException)
				{
					return;
				}
				catch (Exception ex)
				{
					if (token.IsCancellationRequested)
					{
						return;
					}
					FuLogger.LogError($"接受连接失败：{ex.Message}");
					continue;
				}

				if (client == null)
				{
					return;
				}

				HandleClientAsync(client, token).Forget();
			}
		}

		/// <summary>
		/// 处理一条客户端连接：读一帧请求、在主线程执行探针、写回一帧响应。
		/// </summary>
		/// <param name="client">已接受的连接</param>
		/// <param name="token">生命周期令牌</param>
		/// <returns>无返回值的异步任务</returns>
		private static async UniTaskVoid HandleClientAsync(TcpClient client, CancellationToken token)
		{
			try
			{
				using (client)
				{
					var stream = client.GetStream();
					var payload = await ReadFrameAsync(stream, token);
					if (payload == null)
					{
						return;
					}

					var request = JsonUtility.FromJson<ProbeRequest>(payload);
					if (request == null || request.type != "probe_execute" || request.@params == null)
					{
						WriteFrame(stream, ErrorJson("BAD_REQUEST", "不支持的请求类型"));
						return;
					}

					var probe = request.@params;
					var logLimit = probe.log_limit > 0 ? probe.log_limit : 500;

					// 探针会访问 Unity API 与各模块，必须回到主线程执行
					await UniTask.SwitchToMainThread(token);
					var response = DeviceProbeExecutor.ExecuteProbe(
						probe.dll_base64, probe.class_name, probe.method_name, probe.capture_logs, logLimit);

					WriteFrame(stream, response);
				}
			}
			catch (OperationCanceledException)
			{
				// 服务停止，静默退出
			}
			catch (Exception ex)
			{
				FuLogger.LogError($"处理连接失败：{ex.Message}");
			}
		}

		/// <summary>
		/// 读取一帧请求负载。
		/// </summary>
		/// <param name="stream">网络流</param>
		/// <param name="token">生命周期令牌</param>
		/// <returns>UTF-8 负载文本，连接异常返回 null</returns>
		private static async UniTask<string> ReadFrameAsync(NetworkStream stream, CancellationToken token)
		{
			var header = new byte[FRAME_HEADER_SIZE];
			if (!await ReadExactlyAsync(stream, header, token))
			{
				return null;
			}

			var length = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
			if (length <= 0 || length > MAX_FRAME_BYTES)
			{
				FuLogger.LogError($"非法帧长度：{length}");
				return null;
			}

			var payload = new byte[length];
			if (!await ReadExactlyAsync(stream, payload, token))
			{
				return null;
			}

			return Encoding.UTF8.GetString(payload);
		}

		/// <summary>
		/// 把缓冲区填满。
		/// </summary>
		/// <param name="stream">网络流</param>
		/// <param name="buffer">目标缓冲区</param>
		/// <param name="token">生命周期令牌</param>
		/// <returns>读满返回 true，连接断开返回 false</returns>
		private static async UniTask<bool> ReadExactlyAsync(NetworkStream stream, byte[] buffer, CancellationToken token)
		{
			var offset = 0;
			while (offset < buffer.Length)
			{
				var read = await stream.ReadAsync(buffer, offset, buffer.Length - offset, token)
					.AsUniTask(useCurrentSynchronizationContext: false);
				if (read <= 0)
				{
					return false;
				}
				offset += read;
			}
			return true;
		}

		/// <summary>
		/// 写一帧响应。
		/// </summary>
		/// <param name="stream">网络流</param>
		/// <param name="message">响应 JSON 文本</param>
		private static void WriteFrame(NetworkStream stream, string message)
		{
			var body = Encoding.UTF8.GetBytes(message);
			var frame = new byte[FRAME_HEADER_SIZE + body.Length];
			frame[0] = (byte)(body.Length >> 24);
			frame[1] = (byte)(body.Length >> 16);
			frame[2] = (byte)(body.Length >> 8);
			frame[3] = (byte)body.Length;
			Array.Copy(body, 0, frame, FRAME_HEADER_SIZE, body.Length);
			stream.Write(frame, 0, frame.Length);
			stream.Flush();
		}

		/// <summary>
		/// 构造一条错误响应 JSON。
		/// </summary>
		/// <param name="code">错误码</param>
		/// <param name="message">错误描述</param>
		/// <returns>响应 JSON</returns>
		private static string ErrorJson(string code, string message)
		{
			var sb = new StringBuilder(128);
			sb.Append("{\"status\":\"error\",\"code\":");
			DeviceProbeJson.WriteString(sb, code);
			sb.Append(",\"error\":");
			DeviceProbeJson.WriteString(sb, message);
			sb.Append('}');
			return sb.ToString();
		}

		/// <summary>
		/// 请求信封。字段名必须与 PC 侧下发的 JSON 键逐字一致，故使用下划线命名。
		/// </summary>
		[Serializable]
		private sealed class ProbeRequest
		{
			/// <summary>
			/// 请求标识。
			/// </summary>
			public string id;

			/// <summary>
			/// 请求类型，固定为 probe_execute。
			/// </summary>
			public string type;

			/// <summary>
			/// 探针参数。
			/// </summary>
			public ProbeParams @params;
		}

		/// <summary>
		/// 探针参数。字段名必须与 PC 侧下发的 JSON 键逐字一致，故使用下划线命名。
		/// </summary>
		[Serializable]
		private sealed class ProbeParams
		{
			/// <summary>
			/// 探针程序集的 Base64 文本。
			/// </summary>
			public string dll_base64;

			/// <summary>
			/// 符号文件 Base64，当前未使用。
			/// </summary>
			public string pdb_base64;

			/// <summary>
			/// 入口类型全名。
			/// </summary>
			public string class_name;

			/// <summary>
			/// 入口方法名。
			/// </summary>
			public string method_name;

			/// <summary>
			/// 是否捕获执行期间的日志。
			/// </summary>
			public bool capture_logs;

			/// <summary>
			/// 日志级别过滤，当前未使用。
			/// </summary>
			public string log_level;

			/// <summary>
			/// 日志条数上限。
			/// </summary>
			public int log_limit;

			/// <summary>
			/// 执行超时毫秒，当前由 PC 侧读取超时兜底。
			/// </summary>
			public int timeout_ms;
		}
	}
}
#endif
