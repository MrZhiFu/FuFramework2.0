using FuFramework.NetWork.Abstractions;
using FuFramework.SuperSocket.Server.Abstractions.Session;
using FuFramework.Utility.Setting;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork;

/// <summary>
/// 默认网络通道
/// </summary>
public class DefaultNetWorkChannel : BaseNetWorkChannel
{
	/// <summary>
	/// 初始化
	/// </summary>
	/// <param name="session">实际收发数据的连接会话。</param>
	/// <param name="setting">该连接所在服务器的配置。</param>
	/// <param name="rpcSession">负责匹配请求与响应的会话，可为空。</param>
	/// <param name="isWebSocket">是否通过 WebSocket 发送二进制消息。</param>
	public DefaultNetWorkChannel(IGameAppSession session, AppSetting setting, IRpcSession rpcSession = null, bool isWebSocket = false)
		: base(session, setting, rpcSession, isWebSocket) { }
}
