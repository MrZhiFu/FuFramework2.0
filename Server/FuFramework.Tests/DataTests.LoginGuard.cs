using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Apps.Common.Session;
using FuFramework.Core.Actors;
using FuFramework.Core.Utility;
using FuFramework.NetWork.Abstractions;
using FuFramework.Proto.Proto;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 通过真实游戏端口检查玩家请求在角色队列创建前就能被拒绝。
/// </summary>
public static partial class DataTests
{
	/// <summary>
	/// 同一条连接先发非法选角和四种未绑定背包请求，再登录旧角色，断线或误创建角色均视为失败。
	/// </summary>
	/// <param name="setting">测试服的本机端口设置。</param>
	/// <param name="token">连接和收发共用的超时令牌。</param>
	/// <returns>拒绝回包、在线人数和角色队列检查任务。</returns>
	private static async ValueTask CheckLoginGuardAsync(AppSetting setting, CancellationToken token)
	{
		using var client = new TcpClient();
		await client.ConnectAsync(IPAddress.Loopback, setting.InnerPort, token);
		using var stream = client.GetStream();

		var before = CountPlayers();
		var missing = ActorIdGenerator.GetActorId(GlobalConst.ActorTypePlayer);
		var sequence = 0;
		foreach (var id in new[] { -1L, 0, 42, 30002, missing })
		{
			var login = new ReqPlayerLogin { Id = id, UniqueId = ++sequence };
			await CheckRejectionAsync<RspPlayerLogin>(stream, login, OperationStatusCode.NotFound, token);
			Check(!ActorManager.HasActor(id), $"D06 无效角色 {id} 创建了队列");
		}

		await CheckRejectionAsync<RspBagInfo>(stream, new ReqBagInfo { UniqueId = ++sequence }, OperationStatusCode.Forbidden, token);
		var add = new ReqAddItem { UniqueId = ++sequence, ItemDic = { [ITEM_ID] = 1 } };
		await CheckRejectionAsync<RspAddItem>(stream, add, OperationStatusCode.Forbidden, token);
		var remove = new ReqRemoveItem { UniqueId = ++sequence, ItemDic = { [ITEM_ID] = 1 } };
		await CheckRejectionAsync<RspRemoveItem>(stream, remove, OperationStatusCode.Forbidden, token);
		var use = new ReqUseItem { UniqueId = ++sequence, ItemId = ITEM_ID, Count = 1 };
		await CheckRejectionAsync<RspUseItem>(stream, use, OperationStatusCode.Forbidden, token);

		Check(CountPlayers() == before && SessionManager.Count() == 0, "D06 未登录请求创建了角色或绑定了连接");
		await CheckLegacyAsync(stream, sequence, token);
	}

	/// <summary>
	/// 核对错误响应类型、原请求编号和错误码。
	/// </summary>
	/// <typeparam name="TResponse">与请求配对的响应协议。</typeparam>
	/// <param name="stream">本机游戏连接。</param>
	/// <param name="request">会被拒绝的请求。</param>
	/// <param name="expected">对应的业务错误码。</param>
	/// <param name="token">调用方的收发超时令牌。</param>
	/// <returns>读取到匹配的拒绝响应后完成。</returns>
	private static async ValueTask CheckRejectionAsync<TResponse>(NetworkStream stream, IRequestMessage request, OperationStatusCode expected, CancellationToken token)
		where TResponse : IResponseMessage
	{
		await stream.WriteAsync(MessageHelper.EncoderHandler.Handler(request), token);
		var reply = await ReadGameFrameAsync(stream, token);
		Check(reply is TResponse response && response.UniqueId == request.UniqueId && response.ErrorCode == (int)expected,
			$"D06/A06 请求 {request.UniqueId} 未收到预期的 {expected} 响应");
	}

	/// <summary>
	/// 统计当前进程的玩家队列，识别未绑定请求意外分配的新编号。
	/// </summary>
	/// <returns>已存在的玩家队列数。</returns>
	private static int CountPlayers()
	{
		var total = 0;
		ActorManager.ActorForEach(actor =>
		{
			if (actor.Type == GlobalConst.ActorTypePlayer) total++;
		});
		return total;
	}
}
