using System.Threading;
using System.Threading.Tasks;
using FuFramework.NetWork.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork;

/// <summary>
/// 消息处理器
/// </summary>
public interface IMessageHandler
{
	/// <summary>
	/// 消息对象
	/// </summary>
	INetworkMessage Message { get; }

	/// <summary>
	/// 网络频道对象
	/// </summary>
	INetWorkChannel NetWorkChannel { get; }

	/// <summary>
	/// 初始化
	/// 子类实现必须调用
	/// </summary>
	/// <param name="message">消息对象</param>
	/// <param name="netWorkChannel">网络渠道</param>
	/// <returns>处理器完成消息和连接绑定后结束。</returns>
	Task Init(INetworkMessage message, INetWorkChannel netWorkChannel);

	/// <summary>
	/// 执行已绑定的消息，排队期间随原连接关闭而取消。
	/// </summary>
	/// <param name="timeout">处理超时毫秒数，由消息入口指定。</param>
	/// <param name="cancellationToken">接收请求的连接关闭时，取消尚未开始的业务。</param>
	/// <returns>消息业务处理结束后完成，取消和异常传递给调用方。</returns>
	Task InnerAction(int timeout, CancellationToken cancellationToken);
}
