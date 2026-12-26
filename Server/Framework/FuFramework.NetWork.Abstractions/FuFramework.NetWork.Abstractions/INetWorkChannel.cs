using System;
using System.Threading;
using System.Threading.Tasks;
using FuFramework.SuperSocket.Server.Abstractions.Session;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Abstractions;

/// <summary>
/// 网络通道
/// </summary>
public interface INetWorkChannel
{
	/// <summary>
	/// 应用会话对象
	/// </summary>
	IGameAppSession GameAppSession { get; }

	/// <summary>
	/// RPC 会话
	/// </summary>
	IRpcSession RpcSession { get; }

	/// <summary>
	/// 异步写入消息到网络通道
	/// </summary>
	/// <param name="msg">要发送的网络消息对象,包含消息内容和相关元数据</param>
	/// <param name="cancellationToken">调用方的生命周期。</param>
	/// <param name="errorCode">错误码,默认为0表示无错误。当发生错误时,可以通过此参数传递错误码</param>
	/// <returns>写入完成时返回，连接或调用被取消时抛出取消异常。</returns>
	/// <remarks>
	/// 此方法用于将消息异步发送到网络通道。
	/// 如果errorCode不为0,接收方可以根据错误码进行相应的错误处理。
	/// 调用此方法时需要确保网络通道处于打开状态。
	/// </remarks>
	ValueTask WriteAsync(INetworkMessage msg, CancellationToken cancellationToken, int errorCode = 0);

	/// <summary>
	/// 连接断开时取消，供当前会话的业务请求使用。
	/// </summary>
	CancellationToken ClosedToken { get; }

	/// <summary>
	/// 取消正在写入的消息，并请求底层连接断开。
	/// </summary>
	/// <returns>底层关闭请求处理完毕时完成。</returns>
	ValueTask CloseAsync();

	/// <summary>
	/// 连接已经断开，取消发送并释放本地状态
	/// </summary>
	void Close();

	/// <summary>
	/// 获取用户数据对象.
	/// 可能会发生转换失败的异常。
	/// 未设置的数据返回类型默认值。
	/// </summary>
	/// <param name="key">数据Key</param>
	/// <typeparam name="T">将要获取的数据类型。</typeparam>
	/// <returns>用户数据对象</returns>
	T GetData<T>(string key);

	/// <summary>
	/// 清除自定义数据
	/// </summary>
	void ClearData();

	/// <summary>
	/// 移除用户数据
	/// </summary>
	/// <param name="key">数据Key</param>
	void RemoveData(string key);

	/// <summary>
	/// 设置用户数据
	/// </summary>
	/// <param name="key">数据Key</param>
	/// <param name="value">数据值</param>
	void SetData(string key, object value);

	/// <summary>
	/// 更新接收消息时间
	/// </summary>
	/// <param name="offsetTicks">相对当前时间的偏移刻度。</param>
	void UpdateReceiveMessageTime(long offsetTicks = 0L);

	/// <summary>
	/// 获取最后一次消息的时间
	/// </summary>
	/// <param name="utcTime">UTC时间</param>
	/// <returns>距离上次收到消息的秒数。</returns>
	long GetLastMessageTimeSecond(in DateTime utcTime);

	/// <summary>
	/// 网络是否已经关闭
	/// </summary>
	/// <returns>是否已经关闭</returns>
	bool IsClosed();
}
