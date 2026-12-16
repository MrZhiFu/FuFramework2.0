using FairyGUI;
using Hotfix.Framework.Core;
using Hotfix.Framework.Guide;
using Hotfix.Framework.UI;
using Hotfix.Game.Guide;
using UnityEngine;
using AOT.Framework.Core.Log;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.UI
{
	/// <summary>
	/// 引导手指界面：支持 Position/GObject/ViewURLPath/ScenePosition/Jump 五种定位；
	/// 强制引导显示镂空遮罩并等待点击目标，弱引导透传任意点击结束，3 秒找不到目标广播目标丢失事件。
	/// </summary>
	public partial class WinGuidance : WinBase
	{
		/// <summary>
		/// 查找目标超时秒数。
		/// </summary>
		private const float FIND_TARGET_TIMEOUT_SECONDS = 3f;

		/// <summary>
		/// 镂空区域相对目标的额外边距。
		/// </summary>
		private const float HOLE_PADDING = 8f;

		/// <summary>
		/// 默认镂空尺寸。
		/// </summary>
		private const float DEFAULT_HOLE_SIZE = 200f;

		/// <summary>
		/// 引导参数。
		/// </summary>
		private GuidanceData m_data;

		/// <summary>
		/// 镂空区域图形。
		/// </summary>
		private GObject m_clickArea;

		/// <summary>
		/// 手指图形。
		/// </summary>
		private GObject m_finger;

		/// <summary>
		/// 遮罩背景。
		/// </summary>
		private GObject m_maskBg;

		/// <summary>
		/// 是否透传模式（弱引导 / Jump）。
		/// </summary>
		private bool m_passive;

		/// <summary>
		/// 当前目标（ViewURLPath/GObject）。
		/// </summary>
		private GObject m_target;

		/// <summary>
		/// 解析后的组件路径分段（打开时解析一次，避免每帧查找目标时 Split 分配垃圾）。
		/// </summary>
		private string[] m_pathSegments;

		/// <summary>
		/// 目标点击是否已绑定。
		/// </summary>
		private bool m_targetBound;

		/// <summary>
		/// 是否已注册 Stage 捕获监听。
		/// </summary>
		private bool m_stageCaptureRegistered;

		/// <summary>
		/// 是否已找到目标。
		/// </summary>
		private bool m_targetFound;

		/// <summary>
		/// 查找目标累计时长。
		/// </summary>
		private float m_findTimer;

		/// <summary>
		/// 是否已广播过目标丢失。
		/// </summary>
		private bool m_timeoutBroadcast;

		/// <summary>
		/// 是否已发起完成关闭。
		/// </summary>
		private bool m_completing;

		/// <summary>
		/// 回调是否已通知。
		/// </summary>
		private bool m_callbackInvoked;

		/// <summary>
		/// 界面初始化。
		/// </summary>
		protected override void OnInit()
		{
			InitUIComp();
			InitUIEvent();
			InitEvent();
		}

		/// <summary>
		/// UI 事件初始化（无）。
		/// </summary>
		private void InitUIEvent() { }

		/// <summary>
		/// 逻辑事件初始化（无）。
		/// </summary>
		private void InitEvent() { }

		/// <summary>
		/// 界面打开：解析参数并按模式初始化遮罩/触摸。
		/// </summary>
		protected override void OnOpen()
		{
			// 语言切换会重入 OnOpen：先清理旧目标监听与 Stage 捕获，避免残留与重复注册
			UnsubscribeAll();
			m_completing = false;
			m_callbackInvoked = false;
			m_target = null;
			m_targetFound = false;
			ResetHoleShapeCache();
			m_findTimer = 0f;
			m_timeoutBroadcast = false;
			m_clickArea = GetChild("_graphClickArea");
			m_finger = GetChild("_imgFinger");
			if (m_finger != null) m_finger.touchable = false;
			m_maskBg = GetChild("maskBg");
			m_data = UserData as GuidanceData;
			if (m_data == null)
			{
				FuLogger.LogError("WinGuidance 缺少 GuidanceData，直接关闭");
				m_completing = true;
				CloseSelf();
				return;
			}
			m_passive = m_data.IsWeak || m_data.Mode == EGuidanceMode.Jump;
			m_targetBound = false;
			m_pathSegments = GuiPathFinder.ParsePath(m_data.ComponentPath);
			var showMask = !m_passive;
			if (m_maskBg != null) m_maskBg.visible = showMask;
			if (m_clickArea != null) m_clickArea.visible = showMask;
			if (m_passive)
			{
				WinUI.touchable = false;
			}
			else
			{
				// 对象池复用：恢复上一次弱引导/Jump 打开时关闭的触摸，避免强制引导点不到目标
				WinUI.touchable = true;
			}
			// 所有模式都捕获 Stage 触摸：弱引导透传完成，强制引导阻断镂空边缘穿透到下层 UI
			Stage.inst.onTouchBegin.AddCapture(OnStageTouchBegin);
			m_stageCaptureRegistered = true;
			SetupImmediateModes();
		}

		/// <summary>
		/// Position 模式立即摆放；GObject 模式建立目标引用。
		/// </summary>
		private void SetupImmediateModes()
		{
			switch (m_data.Mode)
			{
				case EGuidanceMode.Position:
					var local = WinUI.GlobalToLocal(m_data.Position);
					var half = DEFAULT_HOLE_SIZE * 0.5f;
					ApplyHoleRect(new Rect(local.x - half, local.y - half, DEFAULT_HOLE_SIZE, DEFAULT_HOLE_SIZE));
					break;
				case EGuidanceMode.GObject:
					m_target = m_data.Target;
					m_targetFound = m_target != null && !m_target.isDisposed;
					EnsureTargetClickBound();
					break;
			}
		}

		/// <summary>
		/// 每帧定位目标并更新镂空/手指/超时。
		/// </summary>
		/// <param name="deltaTime">本帧缩放时间间隔（秒）。</param>
		/// <param name="unscaledDeltaTime">本帧不受时间缩放影响的时间间隔（秒）。</param>
		protected override void OnUpdate(float deltaTime, float unscaledDeltaTime)
		{
			if (m_data == null || m_completing) return;
			switch (m_data.Mode)
			{
				case EGuidanceMode.Position:
					return;
				case EGuidanceMode.GObject:
					UpdateGObjectTarget(unscaledDeltaTime);
					return;
				case EGuidanceMode.ScenePosition:
					UpdateScenePosition();
					return;
				case EGuidanceMode.ViewURLPath:
					UpdateViewURLPathTarget(unscaledDeltaTime, true);
					return;
				case EGuidanceMode.Jump:
					// Jump 只做被动点击完成，定位失败不触发超时
					UpdateViewURLPathTarget(unscaledDeltaTime, false);
					return;
			}
		}

		/// <summary>
		/// GObject 模式：每帧跟随目标矩形。
		/// </summary>
		/// <param name="unscaledDeltaTime">不受时间缩放影响的帧间隔（秒）。</param>
		private void UpdateGObjectTarget(float unscaledDeltaTime)
		{
			if (m_target == null || m_target.isDisposed)
			{
				m_targetFound = false;
				CheckFindTimeout(unscaledDeltaTime);
				return;
			}
			UpdateTargetRect(m_target);
		}

		/// <summary>
		/// ScenePosition 模式：世界坐标 → 屏幕 → GRoot 全局 → 窗口本地。
		/// </summary>
		private void UpdateScenePosition()
		{
			var cam = Camera.main;
			if (cam == null) return;
			var sp = cam.WorldToScreenPoint(m_data.ScenePosition);
			if (sp.z < 0f) return;
			var screen = new Vector2(sp.x, Screen.height - sp.y);
			var global = screen / Mathf.Max(0.0001f, GRoot.contentScaleFactor);
			var local = WinUI.GlobalToLocal(global);
			var size = m_data.MaskSize.x > 0f && m_data.MaskSize.y > 0f ? m_data.MaskSize : new Vector2(DEFAULT_HOLE_SIZE, DEFAULT_HOLE_SIZE);
			ApplyHoleRect(new Rect(local.x - size.x * 0.5f, local.y - size.y * 0.5f, size.x, size.y));
		}

		/// <summary>
		/// ViewURLPath / Jump 模式：每帧查目标，命中后定位并注册点击。
		/// </summary>
		/// <param name="unscaledDeltaTime">不受时间缩放影响的帧间隔。</param>
		/// <param name="checkTimeout">查找失败是否累计超时并广播目标丢失。</param>
		private void UpdateViewURLPathTarget(float unscaledDeltaTime, bool checkTimeout)
		{
			if (!m_targetFound)
			{
				if (string.IsNullOrEmpty(m_data.TargetWindow))
				{
					if (checkTimeout) CheckFindTimeout(unscaledDeltaTime);
					return;
				}
				var uiModule = ModuleManager.GetModule<UIModule>();
				var win = uiModule?.Get(m_data.TargetWindow);
				if (win != null && win.WinUI != null)
				{
					m_target = GuiPathFinder.Find(win.WinUI, m_pathSegments);
					if (m_target != null)
					{
						m_targetFound = true;
						m_findTimer = 0f;
						EnsureTargetClickBound();
					}
				}
				if (!m_targetFound)
				{
					if (checkTimeout) CheckFindTimeout(unscaledDeltaTime);
					return;
				}
			}
			if (m_target == null || m_target.isDisposed)
			{
				UnbindTargetClick();
				m_targetFound = false;
				if (checkTimeout) CheckFindTimeout(unscaledDeltaTime);
				return;
			}
			UpdateTargetRect(m_target);
		}

		/// <summary>
		/// 按目标矩形更新镂空与手指位置。
		/// </summary>
		/// <param name="target">当前跟随的目标对象。</param>
		private void UpdateTargetRect(GObject target)
		{
			var rect = target.TransformRect(new Rect(0f, 0f, target.width, target.height), WinUI);
			ApplyHoleRect(rect);
		}

		/// <summary>
		/// 强制引导：为目标绑定点击回调（只绑一次）。
		/// </summary>
		private void EnsureTargetClickBound()
		{
			if (m_passive || m_target == null || m_targetBound) return;
			if (m_target.isDisposed) return;
			m_target.onClick.Add(OnTargetClicked);
			m_targetBound = true;
		}

		/// <summary>
		/// 解绑当前目标的点击回调。
		/// </summary>
		private void UnbindTargetClick()
		{
			ResetHoleShapeCache();
			if (!m_targetBound) return;
			// 目标已销毁时 m_target 可能为空：监听随对象销毁失效，仍需复位绑定标记
			if (m_target != null) m_target.onClick.Remove(OnTargetClicked);
			m_targetBound = false;
		}

		/// <summary>
		/// 累计查找时间，超 3 秒广播目标丢失事件。
		/// </summary>
		/// <param name="unscaledDeltaTime">不受时间缩放影响的帧间隔（秒）。</param>
		private void CheckFindTimeout(float unscaledDeltaTime)
		{
			if (m_timeoutBroadcast) return;
			m_findTimer += unscaledDeltaTime;
			if (m_findTimer < FIND_TARGET_TIMEOUT_SECONDS) return;
			m_timeoutBroadcast = true;
			FuLogger.LogError($"手指引导查找目标超时：{m_data.TargetWindow}/{m_data.ComponentPath}");
			Broadcast(GuidanceTargetLostEventArgs.Create());
		}

		/// <summary>
		/// 目标点击回调。
		/// </summary>
		private void OnTargetClicked()
		{
			Complete();
		}

		/// <summary>
		/// Stage 捕获：弱引导透传完成；强制引导放行目标点击并阻断镂空边缘穿透。
		/// </summary>
		/// <param name="context">FairyGUI 事件上下文。</param>
		private void OnStageTouchBegin(EventContext context)
		{
			if (m_completing) return;
			if (m_passive)
			{
				// 弱引导/Jump：透传任意点击完成
				Complete();
				return;
			}
			if (m_data.Mode == EGuidanceMode.Position || m_data.Mode == EGuidanceMode.ScenePosition)
			{
				// 无点击目标的强制模式：阻断下层并完成
				BlockTouch(context);
				Complete();
				return;
			}
			// ViewURLPath / GObject 强制引导
			if (!m_targetFound || m_target == null || m_target.isDisposed)
			{
				BlockTouch(context);
				return;
			}
			// 镂空矩形只是目标的包围盒，任意形状目标（如圆形 GGraph）都按 FGUI 实际命中结果判定：
			// initiator 落在目标或其子对象上则放行，由 target.onClick 回调完成；
			// 未命中目标（如圆形四角实际落在下层 MainUI）一律阻断，防止穿透到下层 UI
			if (IsInitiatorOnTarget(context)) return;
			BlockTouch(context);
		}

		/// <summary>
		/// 本次触摸的起始命中对象是否为目标本身或其子对象（兼容圆形/多边形 GGraph 的精确命中）。
		/// </summary>
		/// <param name="context">FGUI 事件上下文。</param>
		/// <returns>起始命中对象是否属于目标。</returns>
		private bool IsInitiatorOnTarget(EventContext context)
		{
			if (m_target == null || m_target.displayObject == null) return false;
			var node = context.initiator as DisplayObject;
			while (node != null)
			{
				if (node == m_target.displayObject) return true;
				node = node.parent;
			}
			return false;
		}

		/// <summary>
		/// 阻断本次触摸继续向下层 UI 派发并取消点击判定。
		/// </summary>
		/// <param name="context">FairyGUI 事件上下文。</param>
		private void BlockTouch(EventContext context)
		{
			context.StopPropagation();
			if (context.inputEvent != null)
			{
				Stage.inst.CancelClick(context.inputEvent.touchId);
			}
		}

		/// <summary>
		/// 完成：幂等关闭界面（OnClose/OnDispose 触发回调）。
		/// </summary>
		private void Complete()
		{
			if (m_completing) return;
			m_completing = true;
			CloseSelf();
		}

		/// <summary>
		/// 界面关闭：退订并通知回调。
		/// </summary>
		protected override void OnClose()
		{
			UnsubscribeAll();
			InvokeCallback();
		}

		/// <summary>
		/// 界面销毁：兜底退订并通知回调。
		/// </summary>
		protected override void OnDispose()
		{
			UnsubscribeAll();
			InvokeCallback();
			m_data = null;
			m_target = null;
			m_pathSegments = null;
		}

		/// <summary>
		/// 退订点击与 Stage 捕获。
		/// </summary>
		private void UnsubscribeAll()
		{
			UnbindTargetClick();
			if (m_stageCaptureRegistered)
			{
				Stage.inst.onTouchBegin.RemoveCapture(OnStageTouchBegin);
				m_stageCaptureRegistered = false;
			}
		}

		/// <summary>
		/// 幂等通知完成回调。
		/// </summary>
		private void InvokeCallback()
		{
			if (m_callbackInvoked) return;
			m_callbackInvoked = true;
			var callback = m_data?.OnGuidanceCompleted;
			if (m_data != null) m_data.OnGuidanceCompleted = null;
			callback?.Invoke();
		}
	}
}
