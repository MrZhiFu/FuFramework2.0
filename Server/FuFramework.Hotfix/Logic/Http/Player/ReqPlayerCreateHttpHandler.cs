// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Apps.Player.Player.Entity;
using FuFramework.DataBase.Mongo;
using FuFramework.Monitor.Player;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Http.Player;

/// <summary>
/// 为指定账号创建新角色，编号冲突时不得覆盖旧角色。
/// </summary>
[HttpMessageMapping(typeof(ReqPlayerCreateHttpHandler))]
[Description("角色创建,仅限前端调用")]
public sealed class ReqPlayerCreateHttpHandler : ProtoBufHttpHandler
{
	/// <summary>
	/// 仅在数据库确认插入后返回角色信息。
	/// </summary>
	/// <param name="ip">请求来源。</param>
	/// <param name="url">请求地址。</param>
	/// <param name="paramMap">附加查询参数。</param>
	/// <param name="messageObject">包含账号编号与角色名的请求。</param>
	/// <returns>新角色信息，创建失败时仅返回错误码和请求编号。</returns>
	public override async Task<MessageObject> Action(string ip, string url, Dictionary<string, object> paramMap, MessageObject messageObject)
	{
		var request = messageObject as ReqPlayerCreate;
		var response = new RspPlayerCreate { UniqueId = request?.UniqueId ?? 0 };
		if (request == null || request.Id <= 0 || string.IsNullOrWhiteSpace(request.Name))
		{
			MetricsPlayerHelper.CreateFailureCounter.Inc();
			response.ErrorCode = (int)OperationStatusCode.ParamErr;
			return response;
		}

		try
		{
			var state = await CreatePlayerAsync(request);
			response.PlayerInfo = new PlayerInfo
			{
				Id     = state.Id,
				Name   = state.Name,
				Level  = state.Level,
				State  = state.State,
				Avatar = state.Avatar,
			};
			MetricsPlayerHelper.CreateCounterOptions.Inc();
		}
		catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
		{
			MetricsPlayerHelper.DuplicateCreateCounter.Inc();
			MetricsPlayerHelper.CreateFailureCounter.Inc();
			response.ErrorCode = (int)OperationStatusCode.HasExist;
		}
		catch (Exception exception)
		{
			MetricsPlayerHelper.CreateFailureCounter.Inc();
			LogHelper.Error($"创建角色失败，异常类型 {exception.GetType().Name}");
			response.ErrorCode = (int)OperationStatusCode.InternalServerError;
		}
		return response;
	}

	/// <summary>
	/// 为新角色分配编号并初始化等级和头像。
	/// </summary>
	/// <param name="request">账号编号与角色名。</param>
	/// <returns>新建角色的完整记录。</returns>
	private static async ValueTask<PlayerState> CreatePlayerAsync(ReqPlayerCreate request)
	{
		var state = new PlayerState
		{
			Id        = ActorIdGenerator.GetActorId(GlobalConst.ActorTypePlayer),
			AccountId = request.Id,
			Name      = request.Name,
			Level     = (uint)RandomHelper.Next(1, 50),
			Avatar    = (uint)RandomHelper.Next(1, 50),
		};
		await GameDb.As<MongoDbService>().AddAsync(state);
		return state;
	}
}
