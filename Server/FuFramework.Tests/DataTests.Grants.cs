using System;
using System.Buffers.Binary;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.Apps.Common.Session;
using FuFramework.Apps.Player.Player.Entity;
using FuFramework.Core.Actors;
using FuFramework.Core.Components;
using FuFramework.Core.Hotfix;
using FuFramework.Core.Utility;
using FuFramework.DataBase;
using FuFramework.Foundation.Http.Normalization;
using FuFramework.Hotfix.Logic.Http.Bag;
using FuFramework.NetWork;
using FuFramework.NetWork.Abstractions;
using FuFramework.NetWork.Message;
using FuFramework.Proto.Proto;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.Tests;

/// <summary>
/// 在临时库和本机游戏服上，对照后台发奖回执、客户端通知和实际库存。
/// </summary>
public static partial class DataTests
{
	/// <summary>
	/// 在数据库测试末尾启动真实路由，停服后再读一次，避免旧组件回存覆盖新库存。
	/// </summary>
	/// <returns>登录、四次发奖及最终回存验证完成。</returns>
	private static async ValueTask CheckGameServerAsync()
	{
		var setting = GlobalSettings.CurrentSetting;
		ConfigureGameServer(setting);
		MessageProtoHelper.Init(typeof(ReqPlayerLogin).Assembly);
		await ComponentRegister.Init(typeof(PlayerState).Assembly);
		var roleId = ActorIdGenerator.GetActorId(GlobalConst.ActorTypePlayer);
		await GameDb.SaveOneAsync(new PlayerState { Id = roleId, AccountId = 1, Name = "发奖测试" });
		var originalToken = Environment.GetEnvironmentVariable(ADMIN_TOKEN_VARIABLE);
		try
		{
			Environment.SetEnvironmentVariable(ADMIN_TOKEN_VARIABLE, null);
			Check(await HotfixManager.LoadHotfixModule(setting, dllPath: AppContext.BaseDirectory), "D03 热更入口启动失败");
			setting.AppRunning          = true;
			GlobalSettings.IsAppRunning = true;
			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			await CheckLoginGuardAsync(setting, timeout.Token);
			await CheckGrantSessionsAsync(setting, roleId, timeout.Token);
			await CheckAdminAsync(setting, roleId, timeout.Token);
		}
		finally
		{
			Environment.SetEnvironmentVariable(ADMIN_TOKEN_VARIABLE, originalToken);
			await HotfixManager.Stop();
		}

		Check((await LoadBagAsync(roleId))?.List[ITEM_ID].Count == 15, "D05 停服回存覆盖了发奖结果");
	}

	/// <summary>
	/// 同时向系统申请两个不同的临时端口，只在回环地址开放游戏和发奖接口。
	/// </summary>
	/// <param name="setting">当前临时库所属进程的配置。</param>
	private static void ConfigureGameServer(AppSetting setting)
	{
		using var tcp = new TcpListener(IPAddress.Loopback, 0);
		using var http = new TcpListener(IPAddress.Loopback, 0);
		tcp.Start();
		http.Start();
		setting.ServerType                = EServerType.Game;
		setting.InnerIp                   = IPAddress.Loopback.ToString();
		setting.OuterIp                   = IPAddress.Loopback.ToString();
		setting.InnerPort                 = (ushort)((IPEndPoint)tcp.LocalEndpoint).Port;
		setting.HttpPort                  = (ushort)((IPEndPoint)http.LocalEndpoint).Port;
		setting.HttpUrl                   = "/game/api/";
		setting.NetWorkSendTimeOutSeconds = 5;
	}

	/// <summary>
	/// 在回环连接上登录目标角色，确保后续通知传给当前连接。
	/// </summary>
	/// <param name="stream">连接到游戏服的网络流。</param>
	/// <param name="roleId">待验证的角色编号。</param>
	/// <param name="token">本轮测试的超时令牌。</param>
	/// <returns>收到并核对角色登录响应。</returns>
	private static async ValueTask LoginRoleAsync(NetworkStream stream, long roleId, CancellationToken token)
	{
		var login = new ReqPlayerLogin { Id = roleId, UniqueId = 1 };
		await stream.WriteAsync(MessageHelper.EncoderHandler.Handler(login), token);
		var reply = await ReadGameFrameAsync(stream, token) as RspPlayerLogin;
		Check(reply?.PlayerInfo?.Id == roleId && reply.ErrorCode == 0 && reply.UniqueId == login.UniqueId, "D03 角色登录失败");
	}

	/// <summary>
	/// 依次覆盖全离线、在线、会话仍在但角色已移除、连接关闭但角色仍在四种情况。
	/// </summary>
	/// <param name="setting">回环服务器的监听配置。</param>
	/// <param name="roleId">本轮真实创建的角色编号。</param>
	/// <param name="token">本轮连接、发奖和收包的超时令牌。</param>
	/// <returns>每次发奖均读回正确的累计数量。</returns>
	private static async ValueTask CheckGrantSessionsAsync(AppSetting setting, long roleId, CancellationToken token)
	{
		using var http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false });
		http.BaseAddress = new Uri($"http://{setting.OuterIp}:{setting.HttpPort}{setting.HttpUrl}");
		Check(!ActorManager.HasActor(roleId) && SessionManager.GetByRoleId(roleId) == null, "D03 发奖前角色应完全离线");
		await GrantAsync(http, roleId, 1, 1, token);

		using var client = new TcpClient();
		await client.ConnectAsync(IPAddress.Loopback, setting.InnerPort, token);
		using var stream = client.GetStream();
		await LoginRoleAsync(stream, roleId, token);
		var session = SessionManager.GetByRoleId(roleId);
		Check(session != null && ActorManager.HasActor(roleId), "D03 会话或角色未登记");
		await GrantAsync(http, roleId, 2, 3, token);
		await CheckGrantNoticeAsync(stream, 2, 3, token);

		await ActorManager.Remove(roleId);
		Check(!ActorManager.HasActor(roleId) && SessionManager.GetByRoleId(roleId) == session && !session.WorkChannel.IsClosed() &&
			session.WorkChannel.GameAppSession.IsConnected,
			"A07 移除角色后未保留原连接");
		await GrantAsync(http, roleId, 4, 7, token);
		Check(ActorManager.HasActor(roleId) && SessionManager.GetByRoleId(roleId) == session, "A07 发奖未在原会话下重建角色");
		await CheckGrantNoticeAsync(stream, 4, 7, token);

		await CheckQueuedDisconnectAsync(session, token);
		Check(session.WorkChannel.IsClosed() && SessionManager.GetByRoleId(roleId) == null && ActorManager.HasActor(roleId),
			"D05 断开后未保留角色队列");
		await GrantAsync(http, roleId, 8, 15, token);
	}

	/// <summary>
	/// 从发奖接口核对本次增量，再从数据库独立读取最终库存。
	/// </summary>
	/// <param name="http">仅连接本机发奖接口的客户端。</param>
	/// <param name="roleId">收取道具的角色编号。</param>
	/// <param name="amount">本次发放数量。</param>
	/// <param name="expected">本次成功后应有的库存。</param>
	/// <param name="token">发奖请求的超时令牌。</param>
	/// <returns>回执和数据库都包含预期数量。</returns>
	private static async ValueTask GrantAsync(HttpClient http, long roleId, long amount, long expected, CancellationToken token)
	{
		var request = new ReqPlayerSendItemRequest { RoleId = roleId, Items = { [ITEM_ID] = amount } };
		using var response = await http.PostAsJsonAsync("req_player_send_item", request, JsonSerializerOptions.Default, token);
		response.EnsureSuccessStatusCode();
		var text = await response.Content.ReadAsStringAsync(token);
		var receipt = text.ToHttpJsonResultData<ReqPlayerSendItemResponse>();
		Check(receipt.IsSuccess && receipt.Data.Items.TryGetValue(ITEM_ID, out var sent) && sent == amount, $"D03 发放 {amount} 件回执错误，返回 {text}");
		var bag = await LoadBagAsync(roleId);
		Check(bag != null && bag.List.TryGetValue(ITEM_ID, out var stock) && stock.Count == expected, $"D05 发放 {amount} 件后数据库库存应为 {expected}");
	}

	/// <summary>
	/// 在原连接检查推送的变化量与最终数量，拒绝漏发、重复及旧消息。
	/// </summary>
	/// <param name="stream">已登录角色的原始连接。</param>
	/// <param name="amount">本次发奖增加的数量。</param>
	/// <param name="expected">通知中的最终数量。</param>
	/// <param name="token">收包的超时令牌。</param>
	/// <returns>收到与本次发放相符的通知。</returns>
	private static async ValueTask CheckGrantNoticeAsync(NetworkStream stream, long amount, long expected, CancellationToken token)
	{
		// 查询回包必须紧随一条推送，漏发或重复推送都会改变接收次序。
		var query = new ReqBagInfo { UniqueId = 2 };
		await stream.WriteAsync(MessageHelper.EncoderHandler.Handler(query), token);
		var notice = await ReadGameFrameAsync(stream, token) as NotifyBagInfoChanged;
		Check(notice != null && notice.ItemDic.TryGetValue(ITEM_ID, out var item) && item.ItemId == ITEM_ID &&
			item.Value == amount && item.Count == expected, $"A07 发放 {amount} 件时原连接推送错误");
		var bag = await ReadGameFrameAsync(stream, token) as RspBagInfo;
		Check(bag?.ErrorCode == 0 && bag.UniqueId == query.UniqueId && bag.ItemDic[ITEM_ID] == expected, "D05 背包查询数量错误或重复推送");
	}

	/// <summary>
	/// 按帧头长度完整读取一条 TCP 消息，保留后续消息供下一次断言读取。
	/// </summary>
	/// <param name="stream">本机游戏连接。</param>
	/// <param name="token">读取超时后终止等待。</param>
	/// <returns>解码后的业务响应或推送。</returns>
	private static async ValueTask<INetworkMessage> ReadGameFrameAsync(NetworkStream stream, CancellationToken token)
	{
		var header = new byte[sizeof(int)];
		await stream.ReadExactlyAsync(header, token);
		var length = BinaryPrimitives.ReadInt32BigEndian(header);
		var decoder = MessageHelper.DecoderHandler;
		Check(length >= decoder.PackageHeaderLength && length <= MessageObjectPipelineFilter.MAX_FRAME_LENGTH, "游戏连接收到错误的帧长");
		var frame = new byte[length];
		header.CopyTo(frame, 0);
		await stream.ReadExactlyAsync(frame.AsMemory(header.Length), token);
		return ((OuterNetworkMessage)decoder.Handler(frame)).DeserializeMessageObject();
	}
}
