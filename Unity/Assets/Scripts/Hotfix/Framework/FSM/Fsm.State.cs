using System;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.FSM
{
	/// <summary>
	/// 有限状态机的状态切换部分：切换当前状态。
	/// </summary>
	public sealed partial class Fsm : IReference
	{
		/// <summary>
		/// 切换当前有限状态机状态。
		/// </summary>
		/// <typeparam name="TState">要切换到的有限状态机状态类型。</typeparam>
		internal void ChangeState<TState>() where TState : FsmStateBase
		{
			ChangeState(typeof(TState));
		}

		/// <summary>
		/// 切换当前有限状态机状态。
		/// </summary>
		/// <param name="stateType">要切换到的有限状态机状态类型。</param>
		internal void ChangeState(Type stateType)
		{
			if (CurrentStateBase == null)
			{
				FuLogger.LogError("有限状态机当前状态为空，已忽略本次切换");
				return;
			}

			var state = GetState(stateType);
			if (state == null)
			{
				FuLogger.LogError($"有限状态机 '{FullName}' 切换状态 '{stateType.FullName}' 失败，状态不存在，已忽略本次切换");
				return;
			}

			CurrentStateBase.OnLeave(false);
			CurrentStateTime = 0f;
			CurrentStateBase = state;
			CurrentStateBase.OnEnter();
		}
	}
}
