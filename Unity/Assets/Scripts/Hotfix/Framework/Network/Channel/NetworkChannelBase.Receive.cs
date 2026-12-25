using System;
using System.Collections.Generic;
using Hotfix.Framework.Core;
using AOT.Framework.Core.Log;
using AOT.Framework.Core.Utility;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Network
{
	/// <summary>
	/// 网络频道基类——接收派发分部：执行链表、主线程派发、包体长度校验与接收调试日志。
	/// </summary>
	internal abstract partial class NetworkChannelBase : INetworkChannel, IDisposable
	{
		/// <summary>
		/// 接收状态
		/// </summary>
		protected ReceiveState m_ReceiveState;

		/// <summary>
		/// 接收消息ID忽略列表
		/// </summary>
		protected List<int> m_IgnoreReceiveIds = new();

		/// <summary>
		/// 待处理消息链表的专用锁对象。
		/// 说明：接收回调运行在线程池线程（AddLast），而主线程会进行 First/RemoveFirst/Clear，
		/// FuLinkedList 并非线程安全，必须加锁互斥。
		/// </summary>
		protected readonly object m_handleMsgLock = new();

		/// <summary>
		/// 待处理消息链表（接收线程投递、主线程派发）
		/// </summary>
		protected readonly FuLinkedList<MessageObject> m_waitingHandleMsgLkList = new();

		/// <summary>
		/// 收包时与关闭互斥，已解析的终止通知必须排在对应的异常断开之前。
		/// </summary>
		/// <param name="source">本次收包的连接</param>
		/// <param name="msgObj">已解析的消息</param>
		protected void EnqueueReceived(INetworkSocket source, MessageObject msgObj)
		{
			lock (m_closeLock)
			{
				if (source == null || !ReferenceEquals(source, m_Socket)) return;
				if (NotifyMessageHandlerRegistry.IsTerminal(msgObj))
				{
					if (m_terminalQueued) return;
					m_terminalQueued = true;
					EnqueueLifecycleEvent(EChannelLifecycleEventType.TerminalNotify, notification: msgObj, generation: m_connectionVersion);
					return;
				}

				lock (m_handleMsgLock) m_waitingHandleMsgLkList.AddLast(msgObj);
			}
		}

		/// <summary>
		/// 处理接收到的消息
		/// </summary>
		private void ProcessReceived()
		{
			var notifyDispatched = 0;
			while (true)
			{
				MessageObject msgObj;

				lock (m_handleMsgLock)
				{
					var first = m_waitingHandleMsgLkList.First;
					if (first == null) break;

					// 派发限流：推送达到每帧定额时停止排水（未出队，留待下帧）；
					// 回包/心跳豁免——否则限流会推迟 RPC 响应唤醒。
					if (notifyDispatched >= NetworkModule.MAX_NOTIFY_DISPATCH_PER_FRAME && first.Value is not (IResponseMessage or IHeartBeatMessage))
						break;

					// 接收回调运行在线程池线程（AddLast），此处与其互斥出队；
					// 同时在锁内校验 First 是否为空，避免链表被清空后 RemoveFirst 抛异常冲出 ModuleManager.Update。
					msgObj = first.Value;
					m_waitingHandleMsgLkList.RemoveFirst();
				}

				try
				{
					// 心跳回包是保活侧信道，不参与业务派发（角色由 IHeartBeatMessage 接口自描述）。
					// 例外：双实现 INotifyMessage 的心跳消息（如 NotifyHeartBeat 校时通知）网开一面走声明即生效派发。
					if (msgObj is IHeartBeatMessage)
					{
						if (msgObj is INotifyMessage) DispatchNotify(msgObj);
						continue;
					}

					// 执行RPC匹配，如果匹配成功，执行RPC响应；否则派发通知消息。
					if (m_rpcState.TryReply(msgObj)) continue;

					// 派发通知消息
					DispatchNotify(msgObj);
					notifyDispatched++;
				}
				catch (Exception e)
				{
					FuLogger.LogFatal(e);
				}
			}
		}

		/// <summary>
		/// 将推送消息派发给已绑定的处理委托（声明即生效，无手动注册；单个委托异常就地隔离）
		/// </summary>
		/// <param name="msgObj">推送消息对象</param>
		private void DispatchNotify(MessageObject msgObj)
		{
			if (!NotifyMessageHandlerRegistry.TryDispatch(msgObj))
			{
				FuLogger.LogWarning($"没有找到消息处理器的消息类型：{msgObj.GetType().Name}");
			}
		}

		/// <summary>
		/// 接收调试日志（仅 ENABLE_NETWORK_RSP_LOG 宏开启时输出）
		/// </summary>
		/// <param name="msgObj">已接收的消息对象</param>
		/// <param name="messageId">本次接收的消息 ID（由包头解析返回）</param>
		protected void DebugReceiveLog(MessageObject msgObj, int messageId)
		{
#if ENABLE_NETWORK_RSP_LOG
			if (!m_IgnoreReceiveIds.Contains(messageId))
			{
				FuLogger.LogInfo($"收到消息:[{msgObj.GetType().Name}({messageId}),{msgObj.UniqueId}] 消息内容:{UtilityAOT.Json.ToJson(msgObj)}");
			}
#endif
		}
	}
}