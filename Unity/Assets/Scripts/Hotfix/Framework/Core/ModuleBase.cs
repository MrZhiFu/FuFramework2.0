// ReSharper disable once CheckNamespace

namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 游戏框架模块抽象基类。
	/// 功能：
	///     1. 定义了模块的相关生命周期。
	///     2. 纯 C# 类，不依赖 MonoBehaviour，由 ModuleManager 统一驱动。
	/// 生命周期契约：
	///     1. OnInit 必须可重复调用：每次进入新生命周期都要清空本模块的静态缓存、注册表、订阅与在途状态，不得假定是首次调用。
	///     2. OnDispose 必须释放本模块资源，并把静态状态置为可重建态，供下一次 OnInit 从头重建。
	///     3. 生命周期只认 IsAlive，不得用静态 Instance 是否为 null 判定存活；模块统一经 ModuleManager.GetModule&lt;T&gt;() 访问。
	///     4. 模块内发起的异步链必须在 OnDispose 中取消（见 uni-task-async.md）。
	/// </summary>
	public abstract class ModuleBase
	{
		/// <summary>
		/// 模块是否处于已初始化（存活）状态。由 ModuleManager 在注册成功时置 true、释放后置 false。
		/// 重启的排水窗口内模块实例仍保留在 ModuleList 中（供重新初始化复用单例）但已释放，
		/// 此时为 false —— 帧驱动据此跳过，避免驱动已销毁的模块。
		/// </summary>
		public bool IsAlive { get; internal set; }

		/// <summary>
		/// 初始化。每次进入生命周期都会调用，实现须可重复执行：先清理本模块的静态状态，再重新建立。
		/// </summary>
		protected internal virtual void OnInit() { }

		/// <summary>
		/// 帧更新
		/// </summary>
		/// <param name="deltaTime">帧间隔时间。</param>
		/// <param name="unscaledDeltaTime">无缩放的帧间隔时间。</param>
		protected internal virtual void OnUpdate(float deltaTime, float unscaledDeltaTime) { }

		/// <summary>
		/// 延迟帧更新
		/// </summary>
		/// <param name="deltaTime">帧间隔时间。</param>
		/// <param name="unscaledDeltaTime">无缩放的帧间隔时间。</param>
		protected internal virtual void OnLateUpdate(float deltaTime, float unscaledDeltaTime) { }

		/// <summary>
		/// 固定帧更新
		/// </summary>
		protected internal virtual void OnFixedUpdate() { }

		/// <summary>
		/// 每秒更新
		/// </summary>
		protected internal virtual void OnSecondUpdate() { }

		/// <summary>
		/// 应用暂停/恢复（由 GameDriven 的 Unity 回调经 ModuleManager 转发）。
		/// </summary>
		/// <param name="pauseStatus">true 表示进入后台/暂停，false 表示恢复。</param>
		protected internal virtual void OnApplicationPause(bool pauseStatus) { }

		/// <summary>
		/// 应用获得/失去焦点（由 GameDriven 的 Unity 回调经 ModuleManager 转发）。
		/// </summary>
		/// <param name="focusStatus">true 表示获得焦点，false 表示失去焦点。</param>
		protected internal virtual void OnApplicationFocus(bool focusStatus) { }

		/// <summary>
		/// 释放。释放本模块资源，并把静态状态置为可重建态，供下一次 OnInit 重新初始化。
		/// </summary>
		protected internal virtual void OnDispose() { }
	}
}