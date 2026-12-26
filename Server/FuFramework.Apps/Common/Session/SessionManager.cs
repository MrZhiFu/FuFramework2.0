using System.Threading;
using FuFramework.SuperSocket.Server.Abstractions.Session;
using FuFramework.Foundation.Logger;

// ReSharper disable once CheckNamespace
namespace FuFramework.Apps.Common.Session;

/// <summary>
/// 连接容量按已登记的连接统计，在线人数和分页只统计绑定角色的会话。
/// </summary>
public static class SessionManager
{
	/// <summary>
	/// 连接容量、角色索引和分页顺序在同一把锁内更新。
	/// </summary>
	private static readonly object sr_gate = new();

	/// <summary>
	/// 全部已接纳的连接，包含还没登录的玩家。
	/// </summary>
	private static readonly Dictionary<string, Session> sr_connections = new();

	/// <summary>
	/// 每个已登录角色仅指向当前有效连接。
	/// </summary>
	private static readonly Dictionary<long, Session> sr_roles = new();

	/// <summary>
	/// 按连接时间和编号排序，分页不需要复制和排序全部连接。
	/// </summary>
	private static readonly SortedSet<Session> sr_online = new(Comparer<Session>.Create(static (left, right) =>
	{
		var order = left.CreateTime.CompareTo(right.CreateTime);
		return order != 0 ? order : string.CompareOrdinal(left.Id, right.Id);
	}));

	/// <summary>
	/// 在登记连接时同时检查容量和编号，避免并发接入超额。
	/// </summary>
	/// <param name="session">新建的游戏会话。</param>
	/// <param name="maxCount">包括未登录连接在内的数量上限。</param>
	/// <returns>接纳新连接时返回真，已断开、重复或满员时返回假。</returns>
	public static bool TryAdd(Session session, int maxCount)
	{
		lock (sr_gate)
		{
			if (sr_connections.Count >= maxCount || session.WorkChannel.IsClosed() || sr_connections.ContainsKey(session.Id))
				return false;

			session.WorkChannel.SetData(GlobalConst.SessionIdKey, session.Id);
			sr_connections.Add(session.Id, session);
			return true;
		}
	}

	/// <summary>
	/// 统计已成功绑定角色的连接。
	/// </summary>
	/// <returns>可在在线列表中查询的玩家数量。</returns>
	public static int Count()
	{
		lock (sr_gate)
			return sr_roles.Count;
	}

	/// <summary>
	/// 按连接时间和编号顺序摘取一页当前在线玩家。
	/// </summary>
	/// <param name="pageSize">每页最多返回的玩家数。</param>
	/// <param name="pageIndex">从零开始的页码。</param>
	/// <returns>指定页的会话快照，参数无效或超出范围时返回空列表。</returns>
	public static List<Session> GetPageList(int pageSize, int pageIndex)
	{
		var skip = (long)pageSize * pageIndex;
		lock (sr_gate)
		{
			if (pageSize <= 0 || pageIndex < 0 || skip >= sr_online.Count)
				return new List<Session>();

			var result = new List<Session>(Math.Min(pageSize, sr_online.Count));
			foreach (var session in sr_online)
			{
				if (skip-- > 0)
					continue;
				result.Add(session);
				if (result.Count == pageSize)
					break;
			}
			return result;
		}
	}

	/// <summary>
	/// 根据角色直接查当前连接。
	/// </summary>
	/// <param name="roleId">角色编号。</param>
	/// <returns>当前绑定会话，离线时为空。</returns>
	public static Session GetByRoleId(long roleId)
	{
		lock (sr_gate)
			return sr_roles.GetValueOrDefault(roleId);
	}

	/// <summary>
	/// 查询指定连接的登记记录。
	/// </summary>
	/// <param name="sessionId">底层连接编号。</param>
	/// <returns>仍登记的会话，移除后为空。</returns>
	public static Session Get(string sessionId)
	{
		lock (sr_gate)
			return sr_connections.GetValueOrDefault(sessionId);
	}

	/// <summary>
	/// 查询当前可以接收业务消息的频道。
	/// </summary>
	/// <param name="sessionId">消息来源的会话编号。</param>
	/// <returns>对应的频道，旧连接已被替换时为空。</returns>
	public static INetWorkChannel GetChannel(string sessionId) => Get(sessionId)?.WorkChannel;

	/// <summary>
	/// 在锁内完成换端，锁外发送顶号通知并关闭旧连接。
	/// </summary>
	/// <param name="channel">请求登录的实际频道。</param>
	/// <param name="roleId">已加载的角色编号。</param>
	/// <param name="sign">用于标记会话的登录信息。</param>
	/// <param name="cancellationToken">当前登录请求的取消令牌。</param>
	/// <returns>新连接仍拥有该角色时返回真，连接已失效或绑定了其他角色时返回假。</returns>
	public static async ValueTask<bool> UpdateSessionAsync(INetWorkChannel channel, long roleId, string sign, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		Session session;
		Session previous;
		lock (sr_gate)
		{
			if (!sr_connections.TryGetValue(channel.GameAppSession.SessionID, out session) ||
				session.WorkChannel != channel || channel.IsClosed() || roleId <= 0)
				return false;
			if (session.RoleId != 0)
				return session.RoleId == roleId;

			if (sr_roles.TryGetValue(roleId, out previous))
				Detach(previous);

			session.SetRoleId(roleId);
			session.SetSign(sign);
			channel.SetData(GlobalConst.ActorIdKey, roleId);
			sr_roles.Add(roleId, session);
			sr_online.Add(session);
		}

		if (previous != null)
			await DisconnectPreviousAsync(previous, cancellationToken);

		return GetByRoleId(roleId) == session && !channel.IsClosed();
	}

	/// <summary>
	/// 换端时优先发出提示，通知失败也要清除旧频道。
	/// </summary>
	/// <param name="previous">已从索引移出的旧会话。</param>
	/// <param name="cancellationToken">触发换端的新登录请求令牌。</param>
	/// <returns>旧连接关闭处理完成时返回，底层关闭错误只记录到日志。</returns>
	private static async ValueTask DisconnectPreviousAsync(Session previous, CancellationToken cancellationToken)
	{
		try
		{
			await previous.WriteAsync(new NotifyPrompt { Type = 5, Content = "你的账号已在其他设备上登录" }, cancellationToken);
		}
		catch (Exception exception)
		{
			LogHelper.Warn($"顶号通知未送达，仍将关闭旧连接: {exception.GetType().Name}");
		}
		finally
		{
			try
			{
				await previous.WorkChannel.CloseAsync();
			}
			catch (Exception exception)
			{
				// 新会话已登记，旧连接的底层异常不应打断新玩家的上线流程。
				LogHelper.Error(exception);
			}
		}
	}

	/// <summary>
	/// 持有会话锁时移除同一会话的所有索引，锁外再触发回调。
	/// </summary>
	/// <param name="session">当前仍在表中的会话。</param>
	private static void Detach(Session session)
	{
		sr_connections.Remove(session.Id);
		if (session.RoleId == 0)
			return;
		sr_roles.Remove(session.RoleId);
		sr_online.Remove(session);
	}

	/// <summary>
	/// 只通知已登录且仍有角色实例的玩家执行退出。
	/// </summary>
	/// <param name="session">已经从会话表中移除的连接。</param>
	private static void NotifyLogout(Session session)
	{
		if (session.RoleId != 0 && ActorManager.HasActor(session.RoleId))
			EventDispatcher.Dispatch(session.RoleId, (int)EventId.SessionRemove);
	}

	/// <summary>
	/// 处理网络断开回调，忽略已被新连接替换的旧会话。
	/// </summary>
	/// <param name="connection">实际断开的底层连接。</param>
	public static void Disconnected(IGameAppSession connection)
	{
		Session session;
		lock (sr_gate)
		{
			if (!sr_connections.TryGetValue(connection.SessionID, out session) || session.WorkChannel.GameAppSession != connection)
				return;
			Detach(session);
		}
		session.WorkChannel.Close();
		NotifyLogout(session);
	}

	/// <summary>
	/// 移除在线角色并关闭其实际连接。
	/// </summary>
	/// <param name="roleId">要踢下线的角色编号。</param>
	/// <returns>离线处理已派发且底层关闭完成，角色不在线时直接返回。</returns>
	public static async ValueTask KickOffLineByUserIdAsync(long roleId)
	{
		Session session;
		lock (sr_gate)
		{
			if (!sr_roles.TryGetValue(roleId, out session))
				return;
			Detach(session);
		}
		await DisconnectAsync(session);
	}

	/// <summary>
	/// 断开底层连接，即使关闭失败也通知角色清理在线标记。
	/// </summary>
	/// <param name="session">已经移出会话表的连接。</param>
	/// <returns>底层关闭结束时完成，关闭失败会抛出异常。</returns>
	private static async ValueTask DisconnectAsync(Session session)
	{
		try
		{
			await session.WorkChannel.CloseAsync();
		}
		finally
		{
			NotifyLogout(session);
		}
	}

	/// <summary>
	/// 停服时摘除全部会话并逐一请求关闭。
	/// </summary>
	/// <returns>全部连接均已处理后完成，失败时汇总抛出异常。</returns>
	public static async ValueTask RemoveAllAsync()
	{
		List<Session> sessions;
		lock (sr_gate)
		{
			sessions = new List<Session>(sr_connections.Values);
			sr_connections.Clear();
			sr_roles.Clear();
			sr_online.Clear();
		}
		List<Exception> failures = null;
		foreach (var session in sessions)
		{
			try
			{
				await DisconnectAsync(session);
			}
			catch (Exception exception)
			{
				(failures ??= new()).Add(exception);
			}
		}
		if (failures != null)
			throw new AggregateException(failures);
	}
}
