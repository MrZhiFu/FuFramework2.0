using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FuFramework.Core.Config;
using FuFramework.Foundation.Http.Normalization;
using FuFramework.StartUp.Options;
using FuFramework.Utility;
using FuFramework.Utility.Extensions;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 以固定输入复验工具库边界，任一断言失败都会终止测试进程。
/// </summary>
public static partial class UtilityTests
{
	/// <summary>
	/// 验证配置读写、工具容器、时间转换和数学运算。
	/// </summary>
	/// <returns>全部断言通过时完成。</returns>
	public static async ValueTask RunAsync()
	{
		CheckLaunchPorts();
		CheckLaunchSettings();
		CheckRandomWeights();
		CheckShuffle();
		CheckByteBuf();
		CheckDictionary();
		CheckQueue();
		CheckJson();
		CheckTime();
		await CheckParallelAsync();
		await CheckLookupAsync();
		CheckExpression();
		CheckWords();
		CheckCrc();
		CheckDigest();
		CheckFloatingPoint();
		CheckDispose();
		CheckComparison();
		CheckRounding();
		CheckQuaternion();
		CheckVectors();
		CheckScale();
		CheckDivision();
		CheckRandom();
	}

	/// <summary>
	/// 所有端口都按同一范围检查。拒绝 10000，接受 10001 和 65535。
	/// </summary>
	private static void CheckLaunchPorts()
	{
		var options = new LauncherOptions();
		var checks = new Action[]
		{
			options.CheckApmPort, options.CheckInnerPort, options.CheckOuterPort,
			options.CheckHttpPort, options.CheckHttpsPort, options.CheckWsPort,
			options.CheckWssPort, options.CheckDiscoveryCenterPort, options.CheckDbPort
		};

		foreach (var port in new ushort[] { 10000, 10001, 65535 })
		{
			options.APMPort = options.InnerPort = options.OuterPort = port;
			options.HttpPort = options.HttpsPort = options.WsPort = options.WssPort = port;
			options.DiscoveryCenterPort = options.DBPort = port;
			foreach (var check in checks)
			{
				if (port == 10000) ExpectArgumentError(check);
				else check();
			}
		}
	}

	/// <summary>
	/// 每次遍历时才复制最新输入，打乱顺序后仍保留全部重复项。
	/// </summary>
	private static void CheckShuffle()
	{
		var source = new List<int> { 2, 1 };
		var shuffled = source.OrderByRandom();
		Check(new List<int>(shuffled).Count == 2, "随机排序遗漏元素");
		source.Add(1);

		var result = new List<int>(shuffled);
		result.Sort();
		Check(result.Count == 3 && result[0] == 1 && result[1] == 1 && result[2] == 2, "随机排序丢失重复项或复用了旧输入");
		Check(source[0] == 2 && source[1] == 1 && source[2] == 1, "随机排序改写原列表");
	}

	/// <summary>
	/// 保留失败项编号，便于回查对应输入。
	/// </summary>
	/// <param name="success">实际结果是否符合预期。</param>
	/// <param name="message">失败时显示的输入或错误内容。</param>
	private static void Check(bool success, string message)
	{
		if (!success) throw new InvalidOperationException($"[UtilityTests] {message}");
	}

	/// <summary>
	/// 验证参数非法时立即拒绝操作。
	/// </summary>
	/// <param name="action">触发参数校验的操作。</param>
	private static void ExpectArgumentError(Action action)
	{
		try
		{
			action();
		}
		catch (ArgumentException)
		{
			return;
		}

		throw new InvalidOperationException("[UtilityTests] 非法参数被接受");
	}

	/// <summary>
	/// 固定长度长整数的低位不应污染高位，文本格式使用点分十六进制。
	/// </summary>
	private static void CheckByteBuf()
	{
		var buf = new ByteBuf();
		foreach (var value in new[] { 2147483648L, 0x12345678FFFFFFFFL, -1L, long.MinValue, long.MaxValue })
		{
			buf.WriteFlong(value);
			Check(buf.ReadFlong() == value, $"U01 固定宽度长整数 {value}");
		}

		Check(ByteBuf.FromString(buf.ToString()).Empty, "U01 空缓冲");
		buf.WriteByte(16);
		Check(buf.ToString() == "10" && ByteBuf.FromString("10").Equals(buf), "U01 单字节十六进制");
		buf.WriteByte(255);
		buf.WriteByte(0);
		Check(buf.ToString() == "10.FF.00" && ByteBuf.FromString(buf.ToString()).Equals(buf), "U01 多字节文本往返");
	}

	/// <summary>
	/// 核对空字典、分隔符和双向写入的冲突处理。
	/// </summary>
	private static void CheckDictionary()
	{
		var data = new Dictionary<int, string>();
		Check(StringUtil.CollectionToString(data) == "{}", "U02 空字典");
		data.Add(1, "A");
		Check(StringUtil.CollectionToString(data) == "{1:A}", "U02 单条记录");
		data.Add(2, "B");
		Check(StringUtil.CollectionToString(data) == "{1:A,2:B}", "U02 两条记录");

		var map = new BidirectionalDictionary<int, string>();
		Check(map.TryAdd(1, "A") && !map.TryAdd(2, "A") && !map.TryAdd(1, "B"), "U03 拒绝重复键值");
		ExpectArgumentError(() => map.TryAdd(2, null));
		Check(!map.TryGetValue(2, out _) && map.TryGetKey("A", out var key) && key == 1, "U03 失败后保持原状");
		Check(map.TryAdd(2, "B"), "U03 失败后重试");
		map.Clear();
		Check(!map.TryGetKey("A", out _) && map.TryAdd(2, "A"), "U03 清空后重新登记");
	}

	/// <summary>
	/// 验证空集合不能构造无限循环，两名生产者共用一个容量上限。
	/// </summary>
	private static void CheckQueue()
	{
		ExpectArgumentError(() => new ConcurrentLimitedQueue<int>(Array.Empty<int>()));
		ExpectArgumentError(() => new ConcurrentLimitedQueue<int>(0));
		var queue = new ConcurrentLimitedQueue<int>(1);
		ExpectArgumentError(() => queue.Limit = -1);
		Parallel.For(0, 2, producer =>
		{
			for (var i = 0; i < 1000; i++) queue.Enqueue(producer);
		});
		Check(queue.Count == 1, "U04 并发入队超出容量");
		queue.Enqueue(3);
		Check(queue.TryDequeue(out var value) && value == 3 && queue.IsEmpty, "U04 队列应只保留最新元素");
	}

	/// <summary>
	/// 外层响应码成功时仍需检查内层数据是否可用。
	/// </summary>
	private static void CheckJson()
	{
		var invalid = HttpJsonResult.SuccessString("{").ToHttpJsonResultData<Dictionary<string, int>>();
		Check(!invalid.IsSuccess && invalid.Data == null, "U05 内层数据截断");
		var valid = HttpJsonResult.SuccessString("{\"n\":12}").ToHttpJsonResultData<Dictionary<string, int>>();
		Check(valid.IsSuccess && valid.Data["n"] == 12, "U05 响应数据丢失");
		var failure = HttpJsonResult.ErrorString(403, "拒绝").ToHttpJsonResultData<Dictionary<string, int>>();
		Check(!failure.IsSuccess && failure.Code == 403, "U05 响应码丢失");
	}

	/// <summary>
	/// 直接对照系统纪元，避免本地时区偏移在往返中相互抵消。
	/// </summary>
	private static void CheckTime()
	{
		foreach (var n in new[] { 0L, -1L, 1700000123L })
		{
			var seconds = TimeHelper.TimestampToDateTime(n, true);
			var millis  = TimeHelper.MillisecondsTimeStampToDateTime(n, true);
			Check(seconds.Kind == DateTimeKind.Utc && seconds == DateTime.UnixEpoch.AddSeconds(n), "U06 秒纪元");
			Check(millis.Kind == DateTimeKind.Utc && millis == DateTime.UnixEpoch.AddMilliseconds(n), "U06 毫秒纪元");
			Check(TimeHelper.TimeToSecond(seconds, true) == n && TimeHelper.TimeToMilliseconds(millis, true) == n, "U06 时间往返");
			Check(TimeHelper.TimestampToDateTime(n) == seconds.ToLocalTime(), "U06 本地时间");
		}
	}
}
