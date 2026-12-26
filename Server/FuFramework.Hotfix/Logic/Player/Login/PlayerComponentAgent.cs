// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Apps.Common.Session;
using FuFramework.Apps.Player.Player.Component;
using FuFramework.Apps.Player.Player.Entity;
using FuFramework.Hotfix.Logic.Server;
using FuFramework.Monitor.Player;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Role.Login;

/// <summary>
/// 在玩家自己的队列中维护登录、在线标记和离线回收状态。
/// </summary>
public class PlayerComponentAgent : StateComponentAgent<PlayerComponent, PlayerState>
{
	/// <summary>
	/// 处理已断开的玩家，新会话已经登录时忽略旧的退出事件。
	/// </summary>
	/// <returns>完成离线清理或确认事件已过期时返回。</returns>
	public async Task OnLogout()
	{
		// 旧连接断开时排队的退出事件可能晚于新连接登录。
		if (SessionManager.GetByRoleId(ActorId) != null)
			return;

		var serverComp = await ActorManager.GetComponentAgent<ServerComponentAgent>();
		await serverComp.RemoveOnlineRole(ActorId);
		SetAutoRecycle(true);
		QuartzTimer.Remove(ScheduleIdSet);
	}

	/// <summary>
	/// 加载角色，确认连接有效后上线并回复原请求编号。
	/// </summary>
	/// <param name="workChannel">发起登录的频道。</param>
	/// <param name="reqLogin">指定角色的登录请求。</param>
	/// <returns>登录回包已写出时完成，发送中断时关闭失败会话。</returns>
	public async Task OnPlayerLogin(INetWorkChannel workChannel, ReqPlayerLogin reqLogin)
	{
		var playerState = await OwnerComponent.OnPlayerLogin(reqLogin);
		if (playerState == null)
		{
			await workChannel.WriteAsync(new RspPlayerLogin { UniqueId = reqLogin.UniqueId }, workChannel.ClosedToken, (int)OperationStatusCode.NotFound);
			return;
		}

		// 更新连接会话数据
		if (!await SessionManager.UpdateSessionAsync(workChannel, playerState.Id, playerState.Id.ToString(), workChannel.ClosedToken))
		{
			if (!workChannel.IsClosed())
				await workChannel.WriteAsync(new RspPlayerLogin { UniqueId = reqLogin.UniqueId }, workChannel.ClosedToken, (int)OperationStatusCode.Forbidden);
			return;
		}

		var rspPlayerLogin = new RspPlayerLogin
		{
			UniqueId = reqLogin.UniqueId,
			Code = playerState.State,
			CreateTime = playerState.CreateTime,
			PlayerInfo = new PlayerInfo
			{
				Id = playerState.Id,
				Name = playerState.Name,
				Level = playerState.Level,
				State = playerState.State,
				Avatar = playerState.Avatar,
			},
		};
		await CompleteLoginAsync(workChannel, rspPlayerLogin, workChannel.ClosedToken);
		MetricsPlayerHelper.LoginCounterOptions.Inc();
	}

	/// <summary>
	/// 先完成在线登记再回包，异常时主动断开并撤销会话。
	/// </summary>
	/// <param name="workChannel">当前玩家绑定的连接。</param>
	/// <param name="response">包含已加载角色信息的响应。</param>
	/// <param name="cancellationToken">玩家连接关闭时取消发送。</param>
	/// <returns>在线登记和回包全部完成时返回。</returns>
	private async ValueTask CompleteLoginAsync(INetWorkChannel workChannel, RspPlayerLogin response, CancellationToken cancellationToken)
	{
		try
		{
			var serverComp = await ActorManager.GetComponentAgent<ServerComponentAgent>();
			await serverComp.AddOnlineRole(ActorId);
			SetAutoRecycle(false);
			await workChannel.WriteAsync(response, cancellationToken);
		}
		catch
		{
			try
			{
				await workChannel.CloseAsync();
			}
			finally
			{
				SessionManager.Disconnected(workChannel.GameAppSession);
			}
			throw;
		}
	}
}
