// FuFramework 组织下的以及组织衍生的项目的版权、商标、专利和其他相关权利均受相应法律法规的保护。使用本项目应遵守相关法律法规和许可证的要求。
//
// 本项目主要遵循 MIT 许可证和 Apache 许可证（版本 2.0）进行分发和使用。许可证位于源代码树根目录中的 LICENSE 文件。
//
// 不得利用本项目从事危害国家安全、扰乱社会秩序、侵犯他人合法权益等法律法规禁止的活动！任何基于本项目二次开发而产生的一切法律纠纷和责任，我们不承担任何责任！

using FuFramework.Apps.Common.Event;
using FuFramework.Core.Abstractions.Events;
using FuFramework.Hotfix.Logic.Role.Login;

// ReSharper disable once CheckNamespace
namespace FuFramework.Hotfix.Logic.Player.Login;

/// <summary>
/// 角色会话移除后，通知玩家组件检查是否需要下线。
/// </summary>
[Event(EventId.SessionRemove)]
internal sealed class SessionRemoveEventListener : EventListener<PlayerComponentAgent>
{
	/// <summary>
	/// 由玩家组件复核当前会话，避免旧连接的退出事件误清理新登录。
	/// </summary>
	/// <param name="agent">被移除会话所属的玩家组件代理。</param>
	/// <param name="gameEventArgs">会话移除事件无需额外参数。</param>
	/// <returns>下线清理完成或确认已有新会话时结束。</returns>
	protected override Task HandleEvent(PlayerComponentAgent agent, GameEventArgs gameEventArgs)
	{
		return agent.OnLogout();
	}
}
