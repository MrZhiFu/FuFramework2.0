// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Abstractions;

/// <summary>
/// 网络消息接口
/// </summary>
public interface INetworkMessage : IMessage
{
	/// <summary>
	/// 消息的唯一ID
	/// </summary>
	int UniqueId { get; }

	/// <summary>
	/// 设置消息ID
	/// </summary>
	/// <param name="messageId">由模块号和操作码组成的协议编号。</param>
	void SetMessageId(int messageId);

	/// <summary>
	/// 更新唯一消息ID
	/// </summary>
	void UpdateUniqueId();

	/// <summary>
	/// 设置唯一消息ID
	/// </summary>
	/// <param name="uniqueId">用于匹配请求和响应的序列号。</param>
	void SetUniqueId(int uniqueId);

	/// <summary>
	/// 获取JSON格式化后的消息字符串
	/// </summary>
	/// <returns>用于日志展示的 JSON 消息体。</returns>
	string ToJsonString();
}
