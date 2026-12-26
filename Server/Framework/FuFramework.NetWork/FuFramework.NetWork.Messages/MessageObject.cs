using System;
using System.Text.Json.Serialization;
using FuFramework.Foundation.Json;
using FuFramework.Foundation.Logger;
using FuFramework.NetWork.Abstractions;
using FuFramework.Utility;
using FuFramework.Utility.Extensions;
using ProtoBuf;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Messages;

/// <summary>
/// 消息对象
/// </summary>
[ProtoContract]
public abstract class MessageObject : INetworkMessage, IMessage
{
	/// <summary>
	/// 消息ID
	/// </summary>
	[JsonIgnore]
	public int MessageId { get; private set; }

	/// <summary>
	/// 消息业务类型
	/// </summary>
	[JsonIgnore]
	public EMessageOperationType OperationType { get; private set; }

	/// <summary>
	/// 消息的唯一ID
	/// </summary>
	[JsonIgnore]
	public int UniqueId { get; set; }

	/// <summary>
	/// 创建消息时分配用于请求与响应配对的序列号。
	/// </summary>
	protected MessageObject()
	{
		UpdateUniqueId();
	}

	/// <summary>
	/// 设置消息ID
	/// </summary>
	/// <param name="messageId">由模块号和操作码组成的协议编号。</param>
	public void SetMessageId(int messageId)
	{
		MessageId = messageId;
	}

	/// <summary>
	/// 更新唯一消息ID
	/// </summary>
	public void UpdateUniqueId()
	{
		UniqueId = IdGenerator.GetNextUniqueIntId();
	}

	/// <summary>
	/// 设置唯一消息ID
	/// </summary>
	/// <param name="uniqueId">用于匹配请求和响应的序列号。</param>
	public void SetUniqueId(int uniqueId)
	{
		UniqueId = uniqueId;
	}

	/// <summary>
	/// 获取格式化后的消息字符串
	/// </summary>
	/// <returns>含消息类型、编号和正文的日志文本，格式化失败时返回空字符串。</returns>
	public string ToFormatMessageString()
	{
		try
		{
			return FormatLog(GetType().Name, MessageId, OperationType, UniqueId, ToJsonString());
		}
		catch (Exception exception)
		{
			LogHelper.Error(exception);
		}
		return string.Empty;
	}

	/// <summary>
	/// 统一业务对象和收发消息的日志列宽，保留内部消息较窄的模块号与操作码列。
	/// </summary>
	/// <param name="typeName">日志中展示的消息类型名称。</param>
	/// <param name="messageId">用于拆出模块号与操作码的协议编号。</param>
	/// <param name="operation">协议头标记的业务类型。</param>
	/// <param name="uniqueId">本次请求与响应共用的序列号。</param>
	/// <param name="body">已转换为 JSON 的消息正文。</param>
	/// <param name="isInner">内部消息沿用三字符宽度，其他消息使用六字符。</param>
	/// <returns>包含上下分隔线的完整消息日志。</returns>
	internal static string FormatLog(string typeName, int messageId, EMessageOperationType operation, int uniqueId, string body, bool isInner = false)
	{
		const int LINE_WIDTH = 140;
		var codeWidth = isInner ? 3 : 6;
		var mainId = MessageIdUtility.GetMainId(messageId).ToString().CenterAlignedText(codeWidth);
		var subId = MessageIdUtility.GetSubId(messageId).ToString().CenterAlignedText(codeWidth);
		var builder = StringBuilderCache.Acquire();
		builder.AppendLine().Append('↓', LINE_WIDTH).AppendLine();
		builder.Append($"---MessageType:[{typeName.CenterAlignedText(30)}]");
		builder.Append($"--MsgId:[{messageId.ToString().CenterAlignedText(11)}]({mainId},{subId})");
		builder.Append($"--OpType:[{operation.ToString().CenterAlignedText(20)}]");
		builder.AppendLine($"--UniqueId:[{uniqueId.ToString().CenterAlignedText(13)}]---");
		builder.AppendLine(body).Append('↑', LINE_WIDTH).AppendLine().AppendLine();
		return StringBuilderCache.GetStringAndRelease(builder);
	}

	/// <summary>
	/// 获取 JSON 格式的消息字符串。
	/// </summary>
	/// <returns>带缩进的 JSON 消息体。</returns>
	public string ToJsonString()
	{
		return JsonHelper.SerializeFormat(this);
	}

	/// <summary>
	/// 设置消息业务类型
	/// </summary>
	/// <param name="messageOperationType">消息业务类型 </param>
	public void SetOperationType(EMessageOperationType messageOperationType)
	{
		OperationType = messageOperationType;
	}

	/// <summary>
	/// 转换为字符串
	/// </summary>
	/// <returns>不含协议头字段的 JSON 消息体。</returns>
	public override string ToString()
	{
		return JsonHelper.Serialize(this);
	}
}
