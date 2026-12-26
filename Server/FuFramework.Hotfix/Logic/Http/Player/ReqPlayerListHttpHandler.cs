// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Apps.Player.Player.Entity;
using FuFramework.Monitor.Player;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Http.Player;

/// <summary>
/// 获取角色列表
/// </summary>
[HttpMessageMapping(typeof(ReqPlayerListHttpHandler))]
[Description("获取角色列表,仅限前端调用")]
public sealed class ReqPlayerListHttpHandler : ProtoBufHttpHandler
{
	/// <summary>
	/// 查询账号下所有未删除的角色。
	/// </summary>
	/// <param name="ip">请求来源。</param>
	/// <param name="url">请求地址。</param>
	/// <param name="paramMap">附加查询参数。</param>
	/// <param name="messageObject">账号角色列表请求。</param>
	/// <returns>角色摘要列表。</returns>
	public override async Task<MessageObject> Action(string ip, string url, Dictionary<string, object> paramMap, MessageObject messageObject)
	{
		var request = (ReqPlayerList)messageObject;

		var rspPlayerList = new RspPlayerList
		{
			UniqueId = request.UniqueId,
			PlayerList = new List<PlayerInfo>(),
		};
		if (request.Id == default)
		{
			return rspPlayerList;
		}

		var playerList = await GameDb.FindListAsync<PlayerState>(state => state.AccountId == request.Id);
		MetricsPlayerHelper.GetPlayerListCounterOptions.Inc();

		if (playerList != null)
		{
			foreach (var playerState in playerList)
			{
				var playerInfo = new PlayerInfo
				{
					Id = playerState.Id,
					Name = playerState.Name,
					Level = playerState.Level,
					State = playerState.State,
					Avatar = playerState.Avatar,
				};
				rspPlayerList.PlayerList.Add(playerInfo);
			}
		}

		return rspPlayerList;
	}
}
