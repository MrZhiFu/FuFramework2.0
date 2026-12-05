using System;
using System.Collections.Generic;
using AOT.Framework.Core.Log;
using Hotfix.Framework.Core;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.FSM
{
	/// <summary>
	/// 有限状态机：管理状态与数据变量，提供切换状态/设置数据变量等便捷方法。
	/// </summary>
	public sealed partial class Fsm : IReference
	{
		/// <summary>
		/// 记录该有限状态机的所有状态的字典。key为状态类型，value为状态实例。
		/// </summary>
		private readonly Dictionary<Type, FsmStateBase> m_stateDict = new();

		/// <summary>
		/// 有限状态机共享数据表（通用存储：值为任意对象，不绑定具体变量类型）。
		/// 约定：若存入的对象实现 <see cref="IReference"/>（引用池对象），由 Fsm 负责在替换/移除/销毁时回收；
		/// 普通对象则仅丢弃引用，由 GC 回收。
		/// </summary>
		private Dictionary<string, object> m_dataDict;

		/// <summary>
		/// <see cref="Clear"/> 期间用于「同一池对象被挂在多个数据键下」去重的复用集合。
		/// Fsm 自身即池对象，销毁路径不应产生托管分配，故复用实例字段而非每次 new HashSet。
		/// </summary>
		private readonly HashSet<IReference> m_recycledData = new();

		/// <summary>
		/// 名称
		/// </summary>
		public string Name { get; private set; }

		/// <summary>
		/// 获取有限状态机持有者。
		/// </summary>
		public Type Owner { get; private set; }

		/// <summary>
		/// 获取有限状态机是否被销毁。
		/// </summary>
		public bool IsDestroyed { get; private set; } = true;

		/// <summary>
		/// 获取当前有限状态机状态持续时间。
		/// </summary>
		public float CurrentStateTime { get; private set; }

		/// <summary>
		/// 获取当前有限状态机状态。
		/// </summary>
		public FsmStateBase CurrentStateBase { get; private set; }


		/// <summary>
		/// 获取有限状态机完整名称。
		/// </summary>
		public string FullName => new TypeNamePair(Owner, Name).ToString();

		/// <summary>
		/// 获取有限状态机中状态的数量。
		/// </summary>
		public int FsmStateCount => m_stateDict.Count;

		/// <summary>
		/// 获取有限状态机是否正在运行。
		/// </summary>
		public bool IsRunning => CurrentStateBase != null;

		/// <summary>
		/// 获取当前有限状态机状态名称。
		/// </summary>
		public string CurrentStateName => CurrentStateBase?.GetType().FullName;


		/// <summary>
		/// 创建有限状态机。
		/// </summary>
		/// <param name="name">有限状态机名称。</param>
		/// <param name="owner">有限状态机持有者。</param>
		/// <param name="states">有限状态机状态集合。</param>
		/// <returns>创建的有限状态机。</returns>
		public static Fsm Create<T>(string name, T owner, params FsmStateBase[] states) where T : class
		{
			if (owner == null) throw new InvalidOperationException("[Fsm] 有限状态机持有者不能为空.");
			if (states == null || states.Length < 1) throw new InvalidOperationException("[Fsm] 有限状态机状态不能为空.");

			// 校验全部前置到 Acquire 之前：否则 Acquire 之后再抛异常会漏掉回收，使该 Fsm 永久占用引用池的「使用中」计数
			ValidateStates(states, typeof(T), name);

			var fsm = ReferencePool.Acquire<Fsm>();
			fsm.Name        = name;
			fsm.Owner       = owner.GetType();
			fsm.IsDestroyed = false;

			try
			{
				for (var i = 0; i < states.Length; i++)
				{
					var state     = states[i];
					var stateType = state.GetType();
					// 类型唯一性已前置校验，此处不会因重复而失败
					fsm.m_stateDict.Add(stateType, state);

					// 初始化状态(用户代码，可能抛异常)
					state.OnInit(fsm);
				}
			}
			catch
			{
				// OnInit 抛异常时，已 Add 的状态仍留在 fsm.m_stateDict 中；Recycle → Clear 会统一 OnDestroy、清空字典并复位，
				// 既避免半成品 Fsm 漏回收，也不会让已入表的状态残留。
				ReferencePool.Recycle(fsm);
				throw;
			}

			return fsm;
		}


		/// <summary>
		/// 创建有限状态机。
		/// </summary>
		/// <param name="name">有限状态机名称。</param>
		/// <param name="owner">有限状态机持有者。</param>
		/// <param name="states">有限状态机状态集合。</param>
		/// <typeparam name="T">有限状态机持有者类型。</typeparam>
		/// <returns>创建的有限状态机。</returns>
		public static Fsm Create<T>(string name, T owner, List<FsmStateBase> states) where T : class
		{
			if (owner == null) throw new InvalidOperationException("[Fsm] 有限状态机持有者不能为空.");
			if (states == null || states.Count < 1) throw new InvalidOperationException("[Fsm] 有限状态机状态不能为空.");

			// 校验全部前置到 Acquire 之前：否则 Acquire 之后再抛异常会漏掉回收，使该 Fsm 永久占用引用池的「使用中」计数
			ValidateStates(states, typeof(T), name);

			var fsm = ReferencePool.Acquire<Fsm>();
			fsm.Name        = name;
			fsm.Owner       = owner.GetType();
			fsm.IsDestroyed = false;

			try
			{
				for (var i = 0; i < states.Count; i++)
				{
					var state     = states[i];
					var stateType = state.GetType();
					// 类型唯一性已前置校验，此处不会因重复而失败
					fsm.m_stateDict.Add(stateType, state);

					// 初始化状态(用户代码，可能抛异常)
					state.OnInit(fsm);
				}
			}
			catch
			{
				// 同 params 重载：已 Add 的状态交由 Recycle → Clear 统一 OnDestroy、清空字典并复位
				ReferencePool.Recycle(fsm);
				throw;
			}

			return fsm;
		}

		/// <summary>
		/// 校验待创建有限状态机的状态集合：元素非空且状态类型不重复。
		/// 由两个 Create 重载在 Acquire 之前调用，保证校验失败时不会有已获取的 Fsm 漏回收。
		/// </summary>
		/// <param name="states">待校验的状态集合。</param>
		/// <param name="ownerType">有限状态机持有者类型（仅用于异常消息）。</param>
		/// <param name="name">有限状态机名称（仅用于异常消息）。</param>
		private static void ValidateStates(IList<FsmStateBase> states, Type ownerType, string name)
		{
			for (var i = 0; i < states.Count; i++)
			{
				if (states[i] == null) throw new InvalidOperationException("[Fsm] 有限状态机状态不能为空.");
			}

			// 重复状态类型检测：状态数量通常为个位数，用 O(n²) 手写比较即可，无需为此一次性校验引入 LINQ 或分配 HashSet
			for (var i = 0; i < states.Count; i++)
			{
				var stateType = states[i].GetType();
				for (var j = 0; j < i; j++)
				{
					if (states[j].GetType() != stateType) continue;
					throw new InvalidOperationException($"[Fsm] 有限状态机 '{new TypeNamePair(ownerType, name)}' 状态 '{stateType.FullName}' 已经存在，不能重复添加.");
				}
			}
		}

		/// <summary>
		/// 开始有限状态机。
		/// </summary>
		/// <typeparam name="TState">要开始的有限状态机状态类型。</typeparam>
		public void Start<TState>() where TState : FsmStateBase
		{
			if (IsRunning)
			{
				FuLogger.LogError("有限状态机正在运行中，已忽略本次开始");
				return;
			}

			FsmStateBase stateBase = GetState<TState>();
			if (stateBase == null)
			{
				FuLogger.LogError($"有限状态机 '{FullName}' 开始状态 '{typeof(TState).FullName}' 失败，状态不存在，已忽略本次开始");
				return;
			}

			CurrentStateTime = 0f;
			CurrentStateBase = stateBase;
			CurrentStateBase.OnEnter();
		}

		/// <summary>
		/// 开始有限状态机。
		/// </summary>
		/// <param name="stateType">要开始的有限状态机状态类型。</param>
		public void Start(Type stateType)
		{
			if (IsRunning)
			{
				FuLogger.LogError("有限状态机正在运行中，已忽略本次开始");
				return;
			}

			if (stateType == null)
			{
				FuLogger.LogError("需要开始的状态类型为空，已忽略本次开始");
				return;
			}

			if (!typeof(FsmStateBase).IsAssignableFrom(stateType))
			{
				FuLogger.LogError($"状态类型 '{stateType.FullName}' 不是 FsmStateBase 的子类，已忽略本次开始");
				return;
			}

			var state = GetState(stateType);
			if (state == null)
			{
				FuLogger.LogError($"有限状态机 '{FullName}' 开始状态 '{stateType.FullName}' 失败，状态不存在，已忽略本次开始");
				return;
			}

			CurrentStateTime = 0f;
			CurrentStateBase = state;
			CurrentStateBase.OnEnter();
		}

		/// <summary>
		/// 有限状态机轮询。
		/// </summary>
		/// <param name="deltaTime">帧间隔时间。</param>
		/// <param name="unscaledDeltaTime">无缩放的帧间隔时间。</param>
		internal void Update(float deltaTime, float unscaledDeltaTime)
		{
			if (CurrentStateBase == null) return;
			CurrentStateTime += deltaTime;
			CurrentStateBase.OnUpdate(deltaTime, unscaledDeltaTime);
		}

		/// <summary>
		/// 清理有限状态机。
		/// </summary>
		public void Clear()
		{
			// 逐项异常隔离：OnLeave/OnDestroy/Recycle 都是用户代码（OnDestroy 可能回收池对象、抛异常），
			// 任一抛出都不应中断后续状态与数据对象的回收、也不应让本 Fsm 回不了池——
			// 回收语义单调：进入 Clear 就必须把 Fsm 完整复位并归还引用池。
			try
			{
				CurrentStateBase?.OnLeave(true);
			}
			catch (Exception e)
			{
				FuLogger.LogError($"状态 {CurrentStateBase?.GetType().Name} OnLeave 异常: {e.Message}");
			}

			foreach (var (_, state) in m_stateDict)
			{
				try
				{
					state.OnDestroy();
				}
				catch (Exception e)
				{
					FuLogger.LogError($"状态 {state.GetType().Name} OnDestroy 异常: {e.Message}");
				}
			}

			Name  = null;
			Owner = null;
			m_stateDict.Clear();

			if (m_dataDict != null)
			{
				// 同一池对象可能被挂在多个键下，先去重再回收：
				// 否则二次 Recycle 会抛异常并沿 Shutdown→ReferencePool.Recycle(this) 传播，导致整个 Fsm 回不了池。
				// 复用实例字段（Fsm 是池对象，销毁路径不应分配 HashSet）；用后即清，避免闲置在池中的 Fsm 长期持有已回收对象。
				m_recycledData.Clear();
				foreach (var (_, data) in m_dataDict)
				{
					try
					{
						// 仅回收池化对象；普通对象丢弃引用即可
						if (data is IReference reference && m_recycledData.Add(reference))
							ReferencePool.Recycle(reference);
					}
					catch (Exception e)
					{
						FuLogger.LogError($"数据对象回收异常: {e.Message}");
					}
				}
				m_recycledData.Clear();

				m_dataDict.Clear();
			}

			CurrentStateBase = null;
			CurrentStateTime = 0f;
			IsDestroyed      = true;
		}

		/// <summary>
		/// 关闭并清理有限状态机。
		/// </summary>
		internal void Shutdown() => ReferencePool.Recycle(this);

		/// <summary>
		/// 是否存在有限状态机状态。
		/// </summary>
		/// <typeparam name="TState">要检查的有限状态机状态类型。</typeparam>
		/// <returns>是否存在有限状态机状态。</returns>
		public bool HasState<TState>() where TState : FsmStateBase
		{
			return m_stateDict.ContainsKey(typeof(TState));
		}

		/// <summary>
		/// 是否存在有限状态机状态。
		/// </summary>
		/// <param name="stateType">要检查的有限状态机状态类型。</param>
		/// <returns>是否存在有限状态机状态。</returns>
		public bool HasState(Type stateType)
		{
			if (stateType == null) throw new InvalidOperationException("[Fsm] 需要判断的状态不能为空。");
			if (!typeof(FsmStateBase).IsAssignableFrom(stateType))
				throw new InvalidOperationException($"[Fsm] 状态类型 '{stateType.FullName}' 不是 FsmStateBase 的子类。");
			return m_stateDict.ContainsKey(stateType);
		}

		/// <summary>
		/// 获取有限状态机状态。
		/// </summary>
		/// <typeparam name="TState">要获取的有限状态机状态类型。</typeparam>
		/// <returns>要获取的有限状态机状态。</returns>
		public TState GetState<TState>() where TState : FsmStateBase
		{
			return m_stateDict.TryGetValue(typeof(TState), out var state) ? state as TState : null;
		}

		/// <summary>
		/// 获取有限状态机状态。
		/// </summary>
		/// <param name="stateType">要获取的有限状态机状态类型。</param>
		/// <returns>要获取的有限状态机状态。</returns>
		public FsmStateBase GetState(Type stateType)
		{
			if (stateType == null) throw new InvalidOperationException("[Fsm] 需要获取的状态不能为空。");
			if (!typeof(FsmStateBase).IsAssignableFrom(stateType))
				throw new InvalidOperationException($"[Fsm] 状态类型 '{stateType.FullName}' 不是 FsmStateBase 的子类。");
			return m_stateDict.GetValueOrDefault(stateType);
		}

		/// <summary>
		/// 获取有限状态机的所有状态。
		/// </summary>
		/// <returns>有限状态机的所有状态。</returns>
		public FsmStateBase[] GetAllStates()
		{
			var index   = 0;
			var results = new FsmStateBase[m_stateDict.Count];
			foreach (var state in m_stateDict)
			{
				results[index++] = state.Value;
			}

			return results;
		}

		/// <summary>
		/// 获取有限状态机的所有状态。
		/// </summary>
		/// <param name="results">有限状态机的所有状态。</param>
		public void GetAllStates(List<FsmStateBase> results)
		{
			if (results == null)
			{
				FuLogger.LogError("结果列表为空，已忽略本次调用");
				return;
			}

			results.Clear();
			foreach (var (_, state) in m_stateDict)
			{
				results.Add(state);
			}
		}

	}
}
