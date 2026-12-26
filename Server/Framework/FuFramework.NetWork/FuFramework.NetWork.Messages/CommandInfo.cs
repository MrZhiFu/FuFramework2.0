using FuFramework.NetWork.Abstractions;

// ReSharper disable once CheckNamespace
namespace FuFramework.NetWork.Messages;

/// <summary>
/// 指令信息
/// </summary>
public sealed class CommandInfo : ICommandInfo
{
	/// <summary>
	/// 合并后的消息ID
	/// </summary>
	public int MessageId { get; }

	/// <summary>
	/// 主消息ID
	/// </summary>
	public int MainId { get; }

	/// <summary>
	/// 次消息ID
	/// </summary>
	public int SubId { get; }

	/// <summary>
	/// 创建指令对象
	/// </summary>
	/// <param name="messageId">由模块号和操作码合成的消息编号。</param>
	public CommandInfo(int messageId)
	{
		MessageId = messageId;
		MainId = MessageIdUtility.GetMainId(MessageId);
		SubId = MessageIdUtility.GetSubId(MessageId);
	}

	/// <summary>
	/// 创建指令对象
	/// </summary>
	/// <param name="mainId">占高 16 位的模块号。</param>
	/// <param name="subId">占低 16 位的操作码。</param>
	public CommandInfo(int mainId, int subId)
	{
		MessageId = MessageIdUtility.GetMessageId(mainId, subId);
		MainId = mainId;
		SubId = subId;
	}

	/// <summary>
	/// 创建指令对象
	/// </summary>
	/// <param name="messageId">由模块号和操作码合成的消息编号。</param>
	/// <returns>同时保留完整编号、模块号和操作码的指令。</returns>
	public static CommandInfo Create(int messageId)
	{
		return new CommandInfo(messageId);
	}

	/// <summary>
	/// 创建指令对象
	/// </summary>
	/// <param name="mainId">占高 16 位的模块号。</param>
	/// <param name="subId">占低 16 位的操作码。</param>
	/// <returns>同时保留完整编号、模块号和操作码的指令。</returns>
	public static CommandInfo Create(int mainId, int subId)
	{
		return new CommandInfo(mainId, subId);
	}
}
