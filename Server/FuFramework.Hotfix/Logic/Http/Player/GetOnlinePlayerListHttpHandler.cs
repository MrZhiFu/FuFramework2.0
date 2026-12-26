// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Apps.Common.Session;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Http.Player;

/// <summary>
/// 获取在线玩家列表
/// http://localhost:20001/game/api/GetOnlinePlayerList
/// </summary>
[HttpMessageMapping(typeof(GetOnlinePlayerListHttpHandler))]
[HttpMessageRequest(typeof(GetOnlinePlayerListRequest))]
[HttpMessageResponse("在线会话的 JSON 数组字符串，空页返回字符串 []。")]
[Description("获取在线玩家列表")]
public sealed class GetOnlinePlayerListHttpHandler : BaseHttpHandler
{
	/// <summary>
	/// 按连接创建时间返回一页已经登录的角色。
	/// </summary>
	/// <param name="ip">请求来源地址。</param>
	/// <param name="url">调用的接口路径。</param>
	/// <param name="request">包含每页数量和页码的查询条件。</param>
	/// <returns>沿用原数据格式，响应的数据字段为会话数组的 JSON 字符串。</returns>
	public override Task<string> Action(string ip, string url, HttpMessageRequestBase request)
	{
		GetOnlinePlayerListRequest parameters = (GetOnlinePlayerListRequest)request;
		var response = SessionManager.GetPageList(parameters.PageSize, parameters.PageIndex);
		var res = HttpJsonResult.SuccessString("当前在线玩家", JsonHelper.Serialize(response));
		return Task.FromResult(res);
	}
}

/// <summary>
/// 查询在线角色列表使用的分页参数。
/// </summary>
public sealed class GetOnlinePlayerListRequest : HttpMessageRequestBase
{
	/// <summary>
	/// 当前页
	/// </summary>
	[Required, Range(0, int.MaxValue)]
	public int PageIndex { get; set; }

	/// <summary>
	/// 每页显示数量
	/// </summary>
	[Required, Range(1, 100)]
	public int PageSize { get; set; }
}
