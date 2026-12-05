using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Cysharp.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 时间防作弊工具类：NTP 网络校时（多服务器串行尝试）。
	/// </summary>
	public static partial class TimeAntiCheating
	{
		#region 多NTP服务器地址获取全球时间方法

		/// <summary>
		/// NTP 异步请求的令牌签发器（静态类自持）。
		/// 发起请求时透传其 Token；OnApplicationQuit 取消并释放，避免脱离生命周期的裸异步链。
		/// </summary>
		private static readonly CancellationTokenIssuer sr_ntpIssuer = new();

		/// <summary>
		/// NTP 协议的时间纪元：1900-01-01 00:00:00 UTC（NTP 时间戳从此刻起算，比 Unix 纪元早 70 年）
		/// </summary>
		private static readonly DateTime sr_ntpEpochStart = new(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);

		/// <summary>
		/// NTP 服务器候选列表：串行逐个尝试，取第一个成功者（国内外混布，兼顾各地区可达性）
		/// </summary>
		private static readonly string[] sr_ntpServers =
		{
			"time.google.com",  // Google 提供的 NTP 服务
			"time.windows.com", // 微软提供的 NTP 服务
			"time.apple.com",   // 苹果提供的 NTP 服务
			"time1.aliyun.com", // 中国区 阿里云提供的 NTP 服务
			"ntp.ntsc.ac.cn",   // 中国区 中国科学院国家授时中心
			"ntp1.inrim.it",    // 意大利国家计量研究所
			"ntp.nict.jp",      // 日本国立信息通信研究所
			"time.nist.gov",    // 美国国家标准与技术研究院
			"us.pool.ntp.org",  // 美国地区的 NTP 服务器池
		};

		/// <summary>
		/// 多地址获取网络时间方法（fire-and-forget）。
		/// 生命周期由 sr_ntpIssuer 持有：其 Token 被取消时，在途 UDP 收发立即中止
		/// （DNS 解析没有取消接口，受系统自身超时约束）。
		/// </summary>
		/// <param name="cancellationToken">生命周期取消令牌（必传，由持有方 sr_ntpIssuer 提供）。</param>
		private static async UniTaskVoid MultipleNtpGetTimeAsync(CancellationToken cancellationToken)
		{
			try
			{
				var time = await GetFirstAvailableTimestampAsync(sr_ntpServers, cancellationToken);
				SetOnlineTime(time);
			}
			catch (OperationCanceledException)
			{
				Log("未能获取网络时间: 请求已取消（生命周期结束）");
			}
			catch (Exception ex)
			{
				Log($"Error:未能获取网络时间: {ex.Message}");
			}
		}

		/// <summary>
		/// 获取第一个可用的 NTP 服务器的时间戳
		/// </summary>
		/// <param name="servers"></param>
		/// <param name="cancellationToken">生命周期取消令牌（必传）。</param>
		/// <param name="sendTimeout"></param>
		/// <param name="receiveTimeout"></param>
		/// <returns></returns>
		/// <exception cref="Exception"></exception>
		private static async UniTask<DateTimeOffset> GetFirstAvailableTimestampAsync(string[] servers, CancellationToken cancellationToken, int sendTimeout = 3000, int receiveTimeout = 3000)
		{
			foreach (var server in servers)
			{
				cancellationToken.ThrowIfCancellationRequested();

				try
				{
					Log($"正在尝试从服务器 {server} 获取时间...");
					var result = await ReqTimestampFromNtpAsync(server, sendTimeout, receiveTimeout, cancellationToken);

					if (result.error == null)
					{
						Log($"成功从服务器 {server} 获取时间");
						return result.timestamp;
					}

					Log($"服务器 {server} 获取时间失败: {result.error.Message}");
				}
				catch (OperationCanceledException)
				{
					throw; // 生命周期取消不是"这个服务器失败"，原样上抛结束整条链
				}
				catch (Exception ex)
				{
					Log($"服务器 {server} 请求异常: {ex.Message}");
				}

				// 服务器之间短暂歇一口气再试下一个（随生命周期令牌取消）
				await UniTask.Delay(100, cancellationToken: cancellationToken);
			}

			throw new Exception("无法从任何提供的 NTP 服务器获取时间");
		}

		/// <summary>
		/// 向 NTP 服务器请求时间戳
		/// </summary>
		/// <param name="server"></param>
		/// <param name="sendTimeout"></param>
		/// <param name="receiveTimeout"></param>
		/// <param name="cancellationToken"></param>
		/// <returns></returns>
		/// <exception cref="Exception"></exception>
		private static async UniTask<(DateTimeOffset timestamp, Exception error)> ReqTimestampFromNtpAsync(string server, int sendTimeout, int receiveTimeout, CancellationToken cancellationToken)
		{
			try
			{
				var ntpData = new byte[48];
				ntpData[0] = 0x1B; // LI = 0 (no warning), VN = 3 (IPv4 only), Mode = 3 (Client Mode)

				// DNS 解析没有取消接口（.NET 限制），断网/解析失败由它自身的系统超时约束
				var addresses = await Dns.GetHostAddressesAsync(server);

				// 取第一个 IPv4 地址即可（NTP 走 UDP 单播）
				IPAddress ipv4Address = null;
				foreach (var a in addresses)
				{
					if (a.AddressFamily == AddressFamily.InterNetwork)
					{
						ipv4Address = a;
						break;
					}
				}

				if (ipv4Address == null) throw new Exception("无法解析 NTP 服务器地址");

				var ipEndPoint = new IPEndPoint(ipv4Address, 123); // NTP 默认端口

				using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
				await socket.ConnectAsync(ipEndPoint); // UDP 的 Connect 只是绑定默认远端，不真正发握手包

				// Socket.SendTimeout/ReceiveTimeout 只对同步收发有效——异步收发的超时必须用取消令牌实现，
				// 否则 UDP 丢包时 ReceiveAsync 会一直挂着，整条 NTP 链卡死在一个服务器上
				using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
				timeoutCts.CancelAfter(sendTimeout);
				await socket.SendAsync(new ArraySegment<byte>(ntpData), SocketFlags.None, timeoutCts.Token);

				timeoutCts.CancelAfter(receiveTimeout);
				var received = await socket.ReceiveAsync(new ArraySegment<byte>(ntpData), SocketFlags.None, timeoutCts.Token);

				// NTP 报文固定 48 字节：短包继续解析会把数组里的 0 当时间戳，得到 1900 年的假时间
				if (received < ntpData.Length) throw new Exception($"NTP 响应长度不足: {received}/{ntpData.Length}");

				// 解析 NTP 时间戳
				var iPart        = (ulong)ntpData[40] << 24 | (ulong)ntpData[41] << 16 | (ulong)ntpData[42] << 8 | ntpData[43];
				var fPart        = (ulong)ntpData[44] << 24 | (ulong)ntpData[45] << 16 | (ulong)ntpData[46] << 8 | ntpData[47];
				var milliseconds = iPart * 1000L + fPart * 1000L / 0x100000000L;

				var now        = sr_ntpEpochStart.AddMilliseconds(milliseconds); //DateTime
				var timeOffset = new DateTimeOffset(now);                        //转化为DateTImeOffset
				Log($"获取网络Utc时间成功:server:{server}, DateTime:{now}");
				return (timeOffset, null);
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				throw; // 生命周期取消（区别于单个请求的超时取消），原样上抛
			}
			catch (Exception e)
			{
				Log($"Error:server:{server} msg:{e.Message}");
				return (default, e);
			}
		}

		/// <summary>
		/// 设置为在线网络时间
		/// </summary>
		/// <param name="offTime"></param>
		private static void SetOnlineTime(DateTimeOffset offTime)
		{
			if (s_gotNetTime) return;

			s_nowOnlineDateTime = offTime.UtcDateTime;
			s_gotNetTime        = true;

			// 拿到权威网络时间是关键节点：更新内存记录并马上写进本地存档
			s_savedUtcTime  = Time2Timestamp(s_nowOnlineDateTime);
			s_savedTickTime = TickCount;
			FlushSavedTimes();

			// 重置重查状态
			ResetRecheckState();
			Log("成功获取网络时间，重置重查状态");
		}

		#endregion
	}
}
