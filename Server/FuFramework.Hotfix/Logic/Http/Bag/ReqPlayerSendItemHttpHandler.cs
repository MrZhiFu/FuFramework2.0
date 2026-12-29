// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Apps.Common.Session;
using FuFramework.Apps.Player.Player.Entity;
using FuFramework.Hotfix.Logic.Player.Bag;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Http.Bag;

/// <summary>
/// 在线和离线发放共用同一个角色队列，避免绕过断线后仍存活的背包。
/// </summary>
[HttpMessageMapping(typeof(ReqPlayerSendItemHttpHandler))]
[HttpMessageRequest(typeof(ReqPlayerSendItemRequest))]
[HttpMessageResponse(typeof(ReqPlayerSendItemResponse))]
[Description("请求给玩家发送道具")]
public sealed class ReqPlayerSendItemHttpHandler : BaseHttpHandler
{
	/// <summary>
	/// 此旧入口没有工单号，接入独立管理服务后改由 req_admin_player 发放。
	/// </summary>
	public override bool IsLocalOnly => true;

	/// <summary>
	/// 角色存在且整批发放已保存后才返回成功列表。
	/// </summary>
	/// <param name="ip">请求来源。</param>
	/// <param name="url">请求地址。</param>
	/// <param name="requestBase">目标角色及道具列表。</param>
	/// <returns>实际保存的发放量，未投递、校验失败或保存失败时返回错误。</returns>
	public override async Task<string> Action(string ip, string url, HttpMessageRequestBase requestBase)
	{
		if (requestBase is not ReqPlayerSendItemRequest request || request.RoleId <= 0 || request.Items == null || request.Items.Count == 0)
			return HttpJsonResult.ParamErrorString();

		var result = OperationStatusCode.InternalServerError;
		try
		{
			if (await GameDb.FindAsync<PlayerState>(request.RoleId, null, false) == null)
				return HttpJsonResult.NotFoundString();

			await ActorManager.ExecuteAsync<BagComponentAgent>(request.RoleId, async agent =>
			{
				var channel = SessionManager.GetByRoleId(request.RoleId)?.WorkChannel;
				result = await agent.ChangeAsync(channel, request.Items, true, null);
			}, GlobalSettings.CurrentSetting.ShutdownToken);
		}
		catch (Exception exception)
		{
			LogHelper.Error($"道具发放未确认，角色 {request.RoleId}，异常类型 {exception.GetType().Name}");
			return HttpJsonResult.ServerErrorString();
		}

		if (result != OperationStatusCode.Ok) return HttpJsonResult.ErrorString((int)result, "道具发放失败");
		return HttpJsonResult.SuccessString(new ReqPlayerSendItemResponse { Items = request.Items });
	}
}

/// <summary>
/// 管理端发放道具请求。
/// </summary>
public sealed class ReqPlayerSendItemRequest : HttpMessageRequestBase
{
	/// <summary>
	/// 接收道具的角色编号。
	/// </summary>
	[Required]
	[Description("角色ID")]
	[Range(1, long.MaxValue)]
	public long RoleId { get; set; }

	/// <summary>
	/// 道具编号和对应的发放数量。
	/// </summary>
	[Required]
	[Description("道具列表")]
	public Dictionary<int, long> Items { get; set; } = new();
}

/// <summary>
/// 管理端发放回执。
/// </summary>
public sealed class ReqPlayerSendItemResponse : HttpMessageResponseBase
{
	/// <summary>
	/// 数据库确认的发放数量。
	/// </summary>
	[Description("成功的道具列表")]
	public Dictionary<int, long> Items { get; set; } = new();
}
