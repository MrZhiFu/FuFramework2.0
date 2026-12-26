using System;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 时间防作弊工具类。
	/// 功能：
	///     1. 防止用户修改系统时间导致的时间作弊。
	///
	/// 【防作弊核心原理】
	/// 1. 双时间源验证：对比"系统运行时间(TickCount)"和"实际系统时间(DateTime.UtcNow)"
	///    - 系统运行时间：从开机到现在经过的时间，用户难以修改
	///    - 实际系统时间：系统显示的UTC时间，用户可以随意修改
	///
	/// 2. 作弊检测逻辑：
	///    - 正常情况：系统运行时间增量 ≈ 实际系统时间增量
	///    - 作弊情况：用户修改系统时间后，两个时间增量出现巨大差异
	///
	/// 3. 时间纠正机制：
	///    - 检测到作弊时，基于系统运行时间自动纠正返回的时间
	///    - 保证游戏逻辑使用的时间不受用户修改系统时间的影响
	///
	/// 【工作模式】
	/// 1. 在线模式：优先使用NTP网络时间，完全可靠
	/// 2. 离线模式：使用双时间源验证，检测并纠正时间作弊
	///
	/// 【已知漏洞和限制】
	/// 1. 断网用户重启电脑后修改时间，无法判断是否作弊（核心漏洞）
	///    - 原因：系统重启后TickCount重置，失去时间验证基准
	///    - 攻击方法：退出游戏 → 重启电脑 → 修改时间 → 启动游戏
	///
	/// 2. 断网用户如果超过49.8天没关机，会每49.8天有一次作弊机会
	///    - 原因：Environment.TickCount 32位溢出周期为49.8天
	///    - 攻击方法：等待TickCount溢出重置时修改时间
	///
	/// 3. 极端情况下可能出现误判
	///    - 系统时钟精度误差、线程调度延迟等可能触发误报
	///    - 通过60秒容差机制缓解此问题
	/// 说明：NTP 网络校时见 Utility.Time.AntiCheating.Ntp.cs，各平台秒表实现见 Utility.Time.AntiCheating.TickCount.cs。
	/// </summary>
	public static partial class TimeAntiCheating
	{
		#region 常量

		private const string LAST_TICK_TIME_KEY   = "LastTickTime"; // 最后一次存储的系统启动时间记录key
		private const string LAST_UTC_TIME_KEY    = "LastUtcTime";  // 最后一次存储在本地的Utc时间戳记录key
		private const int    MAX_RECHECK_ATTEMPTS = 3;              // 每轮（重查间隔内）NTP 最大尝试次数

		/// <summary>
		/// 时间记录校验和混淆盐：防止随手篡改记录数值（配合 GetSavedTime/SaveTime 的 "秒|校验和" 格式）。
		/// 注意：盐随代码可被逆向，这是"提高门槛"而非"加密保险"——单机防作弊的合理上限。
		/// </summary>
		private const string TIME_RECORD_SALT = "FuFramework.TimeAntiCheating.v1";

		/// <summary>
		/// 每隔多少秒才真正把时间记录写进本地存档(秒)。
		/// 这个记录只在下次打开游戏时用来检测时间作弊，平时没必要每秒都写 PlayerPrefs
		/// </summary>
		private const float SAVE_FLUSH_INTERVAL_SEC = 30f;

		/// <summary>
		/// "钟走了多久"和"秒表走了多久"对不上多少秒以内算正常(秒)。
		/// 不能太小：NTP网络校时、电脑睡眠唤醒、虚拟机挂起恢复都会让钟一次跳几秒~几十秒，太小会误伤正常玩家（时间被强行纠正、倒计时跳变）；
		/// 不能太大：超过它的部分就是"改了也不被抓"的免费额度，60秒下改1小时必被抓、改几十秒没有油水——不建议随意调小
		/// </summary>
		private const long CLOCK_CHECK_TOLERANCE_SEC = 60;

		/// <summary>
		/// 作弊纠正日志的节流间隔(秒)：纠正分支不更新时间记录，玩家改表不还原时会每秒重复触发，
		/// 不节流的话这条日志会一直刷屏
		/// </summary>
		private const float CHEAT_LOG_INTERVAL_SEC = 10f;

		#endregion

		#region 静态字段

		private static bool     s_forbidCheck;                              // 禁止检测（方便测试）
		private static DateTime s_cachedTime;                               // 缓存的时间结果
		private static long     s_lastTickCount;                            // 上次计算时的系统启动时间（秒）
		private static bool     s_gotNetTime;                               // 是否得到了在线时间
		private static DateTime s_nowOnlineDateTime;                        // 当前在线时间
		private static float    s_lastRecheckTime;                          // 上次重查网络时间时的时间
		private static int      s_recheckAttemptCount;                      // 重查网络时间的尝试次数
		private static bool     s_benchmarksLoaded;                         // 是否已从本地存档读出上次的时间记录（只读一次，之后都用内存值）
		private static long     s_savedTickTime;                            // 上次保存的"系统已运行秒数"，用来和当前值对比检测时间作弊（0=还没记录）
		private static long     s_savedUtcTime;                             // 上次保存的"UTC时间戳(秒)"，作用同上（0=还没记录）
		private static float    s_lastFlushTime = -SAVE_FLUSH_INTERVAL_SEC; // 上次把记录写进本地存档的时刻（初始值保证首次必定写入）
		private static bool     s_ntpEverAttempted;                         // 是否发起过 NTP 请求（首次发起不受重查间隔限制）
		private static bool     s_quitting;                                 // 应用退出流程中（阻止退出时再发起 NTP 访问已释放的签发器）
		private static float    s_lastCheatLogTime = -CHEAT_LOG_INTERVAL_SEC; // 上次记录作弊纠正日志的时刻（初始值保证第一条必打）

		#endregion

		#region 属性

		/// <summary>
		/// 获取系统启动后经过的毫秒数，如果返回零则获取失败（概率约等于0）。
		/// 内部是一次系统调用（安卓为一次 JNI），每帧调用也无性能压力——但业务取时间请走 GetUtcNow（自带秒级缓存）
		/// </summary>
		/// <returns>系统启动后经过的毫秒数</returns>
		public static long TickCountMs
		{
			get
			{
#if UNITY_ANDROID && !UNITY_EDITOR
				return GetAndroidTickCount();
#else
				// Editor/iOS/PC 独立包等全部走系统级秒表（Environment.TickCount / mach_continuous_time）。
				// 非安卓平台绝不能落入 Android JNI——JNI 会失败导致秒表恒为 0，防作弊链失效返回 0001-01-01
				return GetTickCount();
#endif
			}
		}

		/// <summary>
		/// 获取系统启动后经过的秒数（= <see cref="TickCountMs"/> / 1000）
		/// </summary>
		/// <returns>系统启动后经过的秒数</returns>
		public static long TickCount => TickCountMs / 1000;

		/// <summary>
		/// 是否需要在未获得网络时间时重新查找网络时间（用于在未获取到在线时间时判断是否需要重新获取）
		/// </summary>
		public static bool NeedRecheckNetTime { get; set; } = true;

		/// <summary>
		/// 网络时间重查间隔(秒)，默认 5 分钟
		/// </summary>
		public static float NetTimeRecheckInterval { get; set; } = 300f;

		#endregion

		#region 外部调用

		/// <summary>
		/// 获取当前时间(本地时间)
		/// </summary>
		/// <returns></returns>
		public static DateTime GetLocalNow()
		{
			var utcTime  = GetUtcNow();
			var tempTime = TimeZoneInfo.ConvertTimeFromUtc(utcTime, TimeZoneInfo.Local);
			return tempTime;
		}

		/// <summary>
		/// 获取当前时间(UTC)
		/// </summary>
		/// <returns></returns>
		public static DateTime GetUtcNow()
		{
			if (s_forbidCheck) return DateTime.UtcNow;

			var currentTick = TickCount;

			// 拿不到系统启动时间（返回0，如JNI失败/平台不支持）就没有对比依据，
			// 直接用系统时间兜底，避免返回错误的纪元时间
			if (currentTick <= 0) return DateTime.UtcNow;

			// 同一秒内直接复用缓存
			if (currentTick == s_lastTickCount) return s_cachedTime;

			DateTime result;

			// 上次的时间记录只在首次调用时从本地存档读一次，之后都用内存里的值（见 FlushSavedTimesThrottled）
			LoadBenchmarksIfNeeded(currentTick);

			if (s_gotNetTime)
			{
				// 秒表基准缺失（SetOnlineTime 时秒表瞬时失败存了 0）时以当前秒表读数重新配对，
				// 否则 AddSeconds(currentTick - 0) 会把网络时间推进整个开机时长
				if (s_savedTickTime <= 0) s_savedTickTime = currentTick;

				// 已经获得过网络时间：结果 = 网络时间 + 系统启动时间差
				s_nowOnlineDateTime = s_nowOnlineDateTime.AddSeconds(currentTick - s_savedTickTime);
				s_savedUtcTime      = Time2Timestamp(s_nowOnlineDateTime);
				s_savedTickTime     = currentTick;
				result              = s_nowOnlineDateTime;
			}
			else
			{
				// 未获得过网络时间：
				var now          = DateTime.UtcNow;
				var nowTimestamp = Time2Timestamp(now);

				// 上次保存的UTC时间戳（0 表示没有记录：首次运行/清存档/重装——
				// 此时拿本次真实时间当起点，避免时间差算出天文数字而误判作弊返回 1970 年）
				var lastTimestamp = s_savedUtcTime > 0 ? s_savedUtcTime : nowTimestamp;

				// 获取当前时间戳和上次记录的时间戳差值
				var timestampDelta = nowTimestamp - lastTimestamp;

				// 获取本次和上次的系统启动经过的时间差值
				var tickTimeDelta = currentTick - s_savedTickTime;

				var delta = Math.Abs(timestampDelta - tickTimeDelta);

				// 差值在容差内=钟正常；秒表倒退(<=0)=电脑重启过、秒表归零，没有对比意义，直接信任钟
				if (delta < CLOCK_CHECK_TOLERANCE_SEC || tickTimeDelta <= 0)
				{
					s_savedUtcTime  = nowTimestamp;
					s_savedTickTime = currentTick;
					result          = now;
				}
				else
				{
					// 说明时间不可靠,返回纠正后的时间：结果 = 当前Utc时间 + (时间戳差值 - 系统启动时间差值)
					result = now.AddSeconds(-(timestampDelta - tickTimeDelta));

					// 纠正分支不更新时间记录，玩家改表不还原时这里每秒都会重复触发——节流防日志刷屏
					var currentTime = Time.realtimeSinceStartup;
					if (currentTime - s_lastCheatLogTime >= CHEAT_LOG_INTERVAL_SEC)
					{
						s_lastCheatLogTime = currentTime;
						Log($"时间不可靠，纠正后的当前时间：{result}");
					}
				}

				// 尝试重新获取下网络时间
				TryRecheckNetTime();
			}

			// 时间记录攒够间隔才写进本地存档（见 FlushSavedTimesThrottled）
			FlushSavedTimesThrottled();

			// 更新缓存
			s_lastTickCount = currentTick;
			s_cachedTime    = result;

			return result;
		}

		/// <summary>
		/// 应用退出时调用(需要自行设置位置)
		/// </summary>
		public static void OnApplicationQuit()
		{
			// 先置退出标志（下方 GetUtcNow 会经过 TryRecheckNetTime，退出时不能再发起 NTP 去访问已释放的签发器），
			// 再取消并释放 NTP 异步链的生命周期所有者，避免退出后仍有裸异步任务在跑
			s_quitting = true;
			try
			{
				sr_ntpIssuer.Dispose();

				var now          = GetUtcNow();
				var nowTimestamp = Time2Timestamp(now);
				SaveTime(LAST_UTC_TIME_KEY,  nowTimestamp);
				SaveTime(LAST_TICK_TIME_KEY, TickCount);
				FuLogger.LogInfo($"TimeAntiCheating: 离开游戏最后保存在本地的Utc时间：{now}, 时间戳：{nowTimestamp}, 系统启动时间：{TickCount}");
			}
			finally
			{
#if UNITY_ANDROID && !UNITY_EDITOR
				ReleaseAndroidClock();
#endif
			}
		}

		/// <summary>
		/// 禁止时间检测（方便测试用，正式版请不要调用）
		/// </summary>
		/// <param name="forbid"></param>
		public static void ForbidCheck(bool forbid) => s_forbidCheck = forbid;

		#endregion

		#region 内部方法

		/// <summary>
		/// 尝试重新获取网络时间（带频率限制和轮次重试机制）
		/// </summary>
		private static void TryRecheckNetTime()
		{
			if (s_quitting || !NeedRecheckNetTime || s_gotNetTime) return;

			var currentTime = Time.realtimeSinceStartup;

			// 首次直接发起：s_lastRecheckTime 初始 0 与 realtimeSinceStartup 起算点重合，
			// 若也受间隔限制，游戏启动后前 5 分钟永远不会尝试 NTP；之后按间隔节流
			if (s_ntpEverAttempted && currentTime - s_lastRecheckTime < NetTimeRecheckInterval) return;
			s_ntpEverAttempted = true;

			// 达到本轮最大尝试次数：清零进入下一轮——即每 5 分钟最多 3 次。
			// 不能永久封顶，否则"开局断网、中途恢复网络"的玩家永远等不到 NTP
			if (s_recheckAttemptCount >= MAX_RECHECK_ATTEMPTS)
			{
				s_recheckAttemptCount = 0;
			}

			s_lastRecheckTime = currentTime;
			s_recheckAttemptCount++;

			Log($"第{s_recheckAttemptCount}次尝试重新获取网络时间");

			// 异步链的生命周期由 sr_ntpIssuer 持有：Token 透传给所有在途 UDP 收发，OnApplicationQuit 取消释放
			MultipleNtpGetTimeAsync(sr_ntpIssuer.Token).Forget();
		}

		/// <summary>
		/// 重置网络时间重查状态（在成功获取网络时间后调用）
		/// </summary>
		private static void ResetRecheckState()
		{
			s_recheckAttemptCount = 0;
			s_lastRecheckTime     = 0f;
		}

		/// <summary>
		/// 只在首次调用时从本地存档读出上次保存的时间记录，之后都用内存里的值——
		/// 每次都读 PlayerPrefs（还要算校验和）太浪费
		/// </summary>
		private static void LoadBenchmarksIfNeeded(long currentTick)
		{
			if (s_benchmarksLoaded) return;

			s_savedTickTime = GetSavedTime(LAST_TICK_TIME_KEY);
			if (s_savedTickTime <= 0)
			{
				Log($"首次运行或记录的数据被删除了，重新保存系统启动后经过的秒数{currentTick}s");
				s_savedTickTime = currentTick;
			}

			// 0 表示没有可用记录（首次运行/清存档/记录被篡改），调用方会拿当前时间当起点重新记
			s_savedUtcTime = GetSavedTime(LAST_UTC_TIME_KEY);

			s_benchmarksLoaded = true;
		}

		/// <summary>
		/// 马上把内存里的时间记录写进本地存档（只在关键节点调用：拿到网络时间/游戏退出）
		/// </summary>
		private static void FlushSavedTimes()
		{
			SaveTime(LAST_UTC_TIME_KEY,  s_savedUtcTime);
			SaveTime(LAST_TICK_TIME_KEY, s_savedTickTime);
			s_lastFlushTime = Time.realtimeSinceStartup;
		}

		/// <summary>
		/// 距上次写入超过 <see cref="SAVE_FLUSH_INTERVAL_SEC"/> 才真正写一次本地存档。
		/// 这个记录只在下次打开游戏时用来检测时间作弊，没必要每秒都写；
		/// 游戏崩溃时最多丢 30 秒记录，对防作弊没有影响
		/// </summary>
		private static void FlushSavedTimesThrottled()
		{
			if (Time.realtimeSinceStartup - s_lastFlushTime < SAVE_FLUSH_INTERVAL_SEC) return;
			FlushSavedTimes();
		}

		/// <summary>
		/// 获取本地记录的时间(秒)。格式为 "秒|校验和"（旧版纯数字格式兼容读取，下次保存自动升级）。
		/// 校验和不匹配 = 记录被篡改 → 回退为无基准(0)，由 <see cref="GetUtcNow"/> 的无基准分支重建。
		/// 记录为非法数据时同样回退为无基准(0)，不打崩时间链。
		/// </summary>
		/// <param name="key"></param>
		/// <returns></returns>
		private static long GetSavedTime(string key)
		{
			try
			{
				var resStr = PlayerPrefs.GetString(key, "0");

				// 旧格式兼容：纯数字为校验和机制启用前的记录，按秒读取
				if (long.TryParse(resStr, out var legacyValue)) return legacyValue;

				// 新格式：秒|校验和
				var separatorIndex = resStr.IndexOf('|');
				if (separatorIndex <= 0) return 0;

				var secondsPart  = resStr[..separatorIndex];
				var checksumPart = resStr[(separatorIndex + 1)..];
				if (!long.TryParse(secondsPart, out var seconds)) return 0;

				var expectedChecksum = Utility.Hash.XxHash.Hash64(key + seconds + TIME_RECORD_SALT).ToString();
				return checksumPart == expectedChecksum ? seconds : 0;
			}
			catch (Exception e)
			{
				Log($"读取本地时间记录 '{key}' 失败（数据被篡改？），已回退为无基准：{e.Message}");
				return 0;
			}
		}

		/// <summary>
		/// 保存时间记录(秒)。格式为 "秒|校验和"（校验和由 key+秒值+盐 计算出，防随手篡改记录数值）
		/// </summary>
		/// <param name="key"></param>
		/// <param name="seconds"></param>
		private static void SaveTime(string key, long seconds)
		{
			var checksum = Utility.Hash.XxHash.Hash64(key + seconds + TIME_RECORD_SALT).ToString();
			PlayerPrefs.SetString(key, $"{seconds}|{checksum}");
		}

		/// <summary>
		/// 获取时间戳(秒)
		/// </summary>
		/// <param name="time"></param>
		/// <returns></returns>
		private static long Time2Timestamp(DateTime time)
		{
			var ts = time - Utility.Time.sr_UtcEpoch;
			return Convert.ToInt64(ts.TotalSeconds);
		}

		/// <summary>
		/// 显示日志
		/// </summary>
		/// <param name="str"></param>
		private static void Log(string str) => FuLogger.LogInfo($"TimeAntiCheating: {str}");

		#endregion
	}
}
