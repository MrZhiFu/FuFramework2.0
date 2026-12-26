// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Player.Bag;

/// <summary>
/// 处理玩家读取背包请求。
/// </summary>
[MessageMapping(typeof(ReqBagInfo))]
internal sealed class ReqBagInfoHandler : BagRequestHandler<RspBagInfo>
{
	/// <summary>
	/// 读取背包，失败时仍按原请求编号回复错误。
	/// </summary>
	/// <returns>处理请求及发送响应的任务。</returns>
	protected override Task ActionAsync()
	{
		var rsp = new RspBagInfo();
		try
		{
			ComponentAgent.OnReqBagInfoAsync(NetWorkChannel, Message as ReqBagInfo, rsp);
		}
		catch (Exception e)
		{
			LogHelper.Fatal(e);
			rsp.ErrorCode = (int)OperationStatusCode.InternalServerError;
		}

		rsp.SetUniqueId(Message.UniqueId);
		return NetWorkChannel.WriteAsync(rsp, NetWorkChannel.ClosedToken).AsTask();
	}
}
