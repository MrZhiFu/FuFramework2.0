// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Apps.Common.Session;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Http.Player;

/// <summary>
/// 获取在线人数
/// http://localhost:20001/game/api/GetOnlinePlayer
/// </summary>
[HttpMessageMapping(typeof(GetOnlinePlayerHttpHandler))]
[HttpMessageResponse(typeof(GetOnlinePlayerResponse))]
[Description("获取在线人数")]
public sealed class GetOnlinePlayerHttpHandler : BaseHttpHandler
{
	/// <summary>
	/// 统计已绑定角色的连接，排除尚未登录的连接。
	/// </summary>
	/// <param name="ip">请求来源地址，此接口不使用。</param>
	/// <param name="url">请求路径，此接口不使用。</param>
	/// <param name="parameters">请求参数，此接口不使用。</param>
	/// <returns>包含在线人数的 JSON 成功响应。</returns>
	public override Task<string> Action(string ip, string url, Dictionary<string, object> parameters)
	{
		var response = new GetOnlinePlayerResponse
		{
			Count = SessionManager.Count(),
		};
		var res = HttpJsonResult.SuccessString($"当前在线人数:{response.Count}", JsonHelper.Serialize(response));
		return Task.FromResult(res);
	}
}

/// <summary>
/// 在线角色数量查询结果。
/// </summary>
public sealed class GetOnlinePlayerResponse : HttpMessageResponseBase
{
	/// <summary>
	/// 当前成功绑定会话的角色数量。
	/// </summary>
	[Description("当前在线人数")]
	public int Count { get; set; }
}
