using FuFramework.Apps.Player.Player.Entity;
using FuFramework.Hotfix.Logic.Role.Login;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Player.Login;

/// <summary>
/// 把角色登录安排到对应的玩家队列，连接在角色加载成功后才绑定。
/// </summary>
[MessageMapping(typeof(ReqPlayerLogin))]
internal sealed class ReqPlayerLoginHandler : PlayerComponentHandler<PlayerComponentAgent>
{
	/// <summary>
	/// 未找到角色时仅返回错误码和原请求编号。
	/// </summary>
	protected override IResponseMessage UnboundResponse => new RspPlayerLogin { ErrorCode = (int)OperationStatusCode.NotFound };

	/// <summary>
	/// 在创建角色队列前检查编号和记录，只有登录成功后才能绑定连接。
	/// </summary>
	/// <returns>角色存在时确定目标队列，否则设置登录失败响应。</returns>
	protected override async Task InitActor()
	{
		if (Message is not ReqPlayerLogin request || !IsPlayerId(request.Id)
		    || !await GameDb.AnyAsync<PlayerState>(state => state.Id == request.Id))
		{
			Rejection = UnboundResponse;
			return;
		}

		var bound = NetWorkChannel.GetData<long>(GlobalConst.ActorIdKey);
		if (bound != 0 && bound != request.Id)
		{
			Rejection = new RspPlayerLogin { ErrorCode = (int)OperationStatusCode.Forbidden };
			return;
		}
		ActorId = request.Id;
	}

	/// <summary>
	/// 交给玩家组件完成登录和回包。
	/// </summary>
	/// <returns>玩家组件完成登录处理时返回。</returns>
	protected override async Task ActionAsync()
	{
		await ComponentAgent.OnPlayerLogin(NetWorkChannel, Message as ReqPlayerLogin);
	}
}
