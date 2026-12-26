// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Player.Bag;

/// <summary>
/// 背包查询和变更均要求登录，未绑定角色时使用各请求对应的响应类型。
/// </summary>
/// <typeparam name="TResponse">当前请求对应的响应协议。</typeparam>
internal abstract class BagRequestHandler<TResponse> : PlayerComponentHandler<BagComponentAgent> where TResponse : IResponseMessage, new()
{
	/// <summary>
	/// 拒绝未登录连接访问背包。
	/// </summary>
	protected override IResponseMessage UnboundResponse => new TResponse { ErrorCode = (int)OperationStatusCode.Forbidden };
}
