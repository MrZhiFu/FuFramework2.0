using System.Collections.Generic;
using FairyGUI;
using UnityEngine;
using Hotfix.Framework.Core;
using Hotfix.Framework.Event;
using Hotfix.Framework.UI;
using Hotfix.Game.Events;

// ReSharper disable once CheckNamespace 禁用命名空间检查
namespace Hotfix.Game.UI
{
	/// <summary>
	/// 飞道具常驻层：监听飞行事件，从池租图标并每帧推进贝塞尔飞行，到达后播放终点脉冲。
	/// </summary>
	public partial class WinFlyItem : WinBase
	{
		/// <summary>
		/// 单个飞行图标的运行时数据
		/// </summary>
		private sealed class FlyItemData
		{
			/// <summary>
			/// 飞行图标对象
			/// </summary>
			public CompFlyItem Item;

			/// <summary>
			/// 飞行轨迹
			/// </summary>
			public FlyItemBezier Curve;

			/// <summary>
			/// 已飞行时间（秒）
			/// </summary>
			public float ElapsedTime;

			/// <summary>
			/// 飞行总时长（秒）
			/// </summary>
			public float Duration;

			/// <summary>
			/// 起飞前等待时间（秒）
			/// </summary>
			public float DelayTime;

			/// <summary>
			/// 是否已起飞
			/// </summary>
			public bool IsFlying;

			/// <summary>
			/// 是否本批最后一个图标（到达时播放终点脉冲）
			/// </summary>
			public bool IsLast;

			/// <summary>
			/// 终点对象（非空时每帧追踪其中心点）
			/// </summary>
			public GObject EndTarget;

			/// <summary>
			/// 残影图标（按延迟依次跟随主图标，越靠后越淡）
			/// </summary>
			public CompFlyItem[] Ghosts;
		}

		/// <summary>
		/// 正在飞行中的图标列表
		/// </summary>
		private readonly List<FlyItemData> m_flyingItems = new();

		/// <summary>
		/// 飞行图标对象池
		/// </summary>
		private GObjectPool m_flyItemPool;

		/// <summary>
		/// 飞道具图标池回收节点物体（GRoot/CachePool/FlyItemPool）
		/// </summary>
		private GameObject m_flyItemPoolNode;

		/// <summary>
		/// 飞道具图标池回收节点名称
		/// </summary>
		private const string FLY_ITEM_POOL_NODE_NAME = "FlyItemPool";

		/// <summary>
		/// 到达脉冲放大完成回调（静态缓存委托，避免每次到达分配）
		/// </summary>
		private static readonly GTweenCallback1 sr_onArrivalPulseUpComplete = OnArrivalPulseUpComplete;

		/// <summary>
		/// 初始化
		/// </summary>
		protected override void OnInit()
		{
			InitUIComp();
			InitUIEvent();
			InitEvent();
		}

		/// <summary>
		/// 界面可交互组件事件初始化
		/// </summary>
		private void InitUIEvent() { }

		/// <summary>
		/// 注册相关逻辑事件
		/// </summary>
		private void InitEvent()
		{
			Subscribe<FlyItemToTargetEventArgs>(OnFlyItemToTarget);
		}

		/// <summary>
		/// 界面打开
		/// </summary>
		protected override void OnOpen()
		{
			// 全屏透明容器不可拦截点击
			WinUI.touchable = false;
			WinUI.opaque   = false;

			EnsurePool();
			PrewarmPool();
		}

		/// <summary>
		/// 界面轮询：推进所有飞行图标
		/// </summary>
		/// <param name="deltaTime">帧间隔时间</param>
		/// <param name="unscaledDeltaTime">无缩放帧间隔时间</param>
		protected override void OnUpdate(float deltaTime, float unscaledDeltaTime)
		{
			if (m_flyingItems.Count == 0) return;

			// 同一批图标共用一次终点坐标换算（本帧内相邻且终点相同的图标直接复用上一条结果）
			GObject trackedTarget = null;
			Vector2 trackedTargetLocalEnd = default;

			for (var i = m_flyingItems.Count - 1; i >= 0; i--)
			{
				var data = m_flyingItems[i];

				// 图标或终点已销毁：立即回收并移除
				if (data.Item == null || data.Item.isDisposed || (data.EndTarget != null && data.EndTarget.isDisposed))
				{
					m_flyingItems.RemoveAt(i);
					ReturnFlyItemData(data);
					continue;
				}

				if (!data.IsFlying)
				{
					data.DelayTime -= deltaTime;
					if (data.DelayTime <= 0f)
					{
						data.IsFlying  = true;
						data.Item.alpha = 1f;
					}
					continue;
				}

				data.ElapsedTime += deltaTime;
				var t     = Mathf.Clamp01(data.ElapsedTime / data.Duration);
				var eased = Mathf.Pow(t, 3f);

				// 终点对象仍在舞台上时每帧追踪其中心点
				if (data.EndTarget != null && data.EndTarget.onStage)
				{
					if (!ReferenceEquals(data.EndTarget, trackedTarget))
					{
						trackedTarget         = data.EndTarget;
						trackedTargetLocalEnd = WinUI.GlobalToLocal(GetGlobalCenter(data.EndTarget));
					}

					data.Curve.End = trackedTargetLocalEnd;
				}

				var pos = data.Curve.GetPosition(eased);
				data.Item.SetXY(pos.x - data.Item.width * 0.5f, pos.y - data.Item.height * 0.5f);
				UpdateGhosts(data, t);

				if (t >= 1f)
				{
					// 先在移除前捕获值，避免移除后读到被换过来的元素
					var isLast    = data.IsLast;
					var endTarget = data.EndTarget;

					m_flyingItems.RemoveAt(i);
					ReturnFlyItemData(data);

					if (isLast && endTarget != null && !endTarget.isDisposed && endTarget.onStage)
						PlayArrivalPulse(endTarget);
				}
			}
		}

		/// <summary>
		/// 更新残影：残影按延迟沿同一条曲线滞后跟随主图标，越靠后越淡
		/// </summary>
		/// <param name="data">飞行数据</param>
		/// <param name="t">主图标当前线性进度（0~1）</param>
		private void UpdateGhosts(FlyItemData data, float t)
		{
			var ghosts = data.Ghosts;
			if (ghosts == null) return;

			var delayT = FlyItemConst.FLY_GHOST_DELAY / data.Duration;

			for (var i = 0; i < ghosts.Length; i++)
			{
				var ghost = ghosts[i];
				if (ghost == null || ghost.isDisposed) continue;

				var ghostT = t - (i + 1) * delayT;
				if (ghostT <= 0f)
				{
					ghost.alpha = 0f;
					continue;
				}

				var ghostEased = Mathf.Pow(Mathf.Clamp01(ghostT), 3f);
				var ghostPos   = data.Curve.GetPosition(ghostEased);
				var ghostScale = Mathf.Max(FlyItemConst.FLY_GHOST_MIN_SCALE, 1f - (i + 1) * FlyItemConst.FLY_GHOST_SCALE_STEP);
				ghost.SetScale(ghostScale, ghostScale);
				// 缩放以左上角为原点，按缩放后的半尺寸偏移，让残影仍以曲线位置为中心
				ghost.SetXY(ghostPos.x - ghost.width * 0.5f * ghostScale, ghostPos.y - ghost.height * 0.5f * ghostScale);
				ghost.alpha = FlyItemConst.FLY_GHOST_BASE_ALPHA * (ghosts.Length - i) / ghosts.Length;
			}
		}

		/// <summary>
		/// 界面关闭：归还全部飞行图标
		/// </summary>
		protected override void OnClose()
		{
			ClearAllFlyingItems();
		}

		/// <summary>
		/// 界面销毁：清空飞行图标与对象池
		/// </summary>
		protected override void OnDispose()
		{
			ClearAllFlyingItems();

			m_flyItemPool?.Clear();
			m_flyItemPool = null;

			if (m_flyItemPoolNode != null)
			{
				Object.Destroy(m_flyItemPoolNode);
				m_flyItemPoolNode = null;
			}
		}

		#region 飞行事件处理

		/// <summary>
		/// 收到飞道具事件：按数量生成图标并加入飞行列表
		/// </summary>
		/// <param name="e">事件参数</param>
		private void OnFlyItemToTarget(GameEventArgs e)
		{
			if (e is not FlyItemToTargetEventArgs args) return;
			if (WinUI == null || WinUI.isDisposed) return;

			var endTarget = args.EndTarget;
			Vector2 endGlobal;
			if (endTarget != null)
			{
				// 明确给了终点对象：对象已销毁或离台则不飞
				if (endTarget.isDisposed || !endTarget.onStage) return;
				endGlobal = GetGlobalCenter(endTarget);
			}
			else
			{
				endGlobal = args.EndScreenPosition;
			}

			EnsurePool();
			if (m_flyItemPool == null) return;

			var localStart = WinUI.GlobalToLocal(args.ScreenPosition);
			var localEnd   = WinUI.GlobalToLocal(endGlobal);
			var count      = CalculateFlyItemCount(args.Num);

			for (var i = 0; i < count; i++)
			{
				var flyItem = RentFlyItem();
				if (flyItem == null) continue;

				if (!string.IsNullOrEmpty(args.IconUrl)) flyItem.RenderByUrl(args.IconUrl);
				else flyItem.Render(args.ItemId);

				// 起点夹到界面范围内，保证整颗图标完整出现在屏幕内（避免传到屏幕边缘时图标被裁掉一半）
				var halfWidth  = flyItem.width * 0.5f;
				var halfHeight = flyItem.height * 0.5f;
				var startX     = Mathf.Clamp(localStart.x, halfWidth, WinUI.width - halfWidth);
				var startY     = Mathf.Clamp(localStart.y, halfHeight, WinUI.height - halfHeight);
				var startPos   = new Vector2(startX, startY);

				// 先挂残影（在主图标之后绘制，保持在主图标下层）；初始隐藏，起飞后按延迟跟随
				var ghosts = new CompFlyItem[FlyItemConst.FLY_GHOST_COUNT];
				for (var g = 0; g < ghosts.Length; g++)
				{
					var ghost = RentFlyItem();
					if (ghost == null) continue;

					if (!string.IsNullOrEmpty(args.IconUrl)) ghost.RenderByUrl(args.IconUrl);
					else ghost.Render(args.ItemId);

					ghost.alpha = 0f;
					WinUI.AddChild(ghost);
					ghost.SetXY(startPos.x - halfWidth, startPos.y - halfHeight);
					ghosts[g] = ghost;
				}

				flyItem.alpha = 0f;
				WinUI.AddChild(flyItem);
				flyItem.SetXY(startPos.x - halfWidth, startPos.y - halfHeight);

				// 控制点在起点周围的圆内随机，让每个图标的弧线各不相同；再夹回界面内，保证弧线不飞出屏幕
				var control = startPos + Random.insideUnitCircle * FlyItemConst.FLY_ITEM_FLY_RADIUS;
				control.x = Mathf.Clamp(control.x, halfWidth, WinUI.width - halfWidth);
				control.y = Mathf.Clamp(control.y, halfHeight, WinUI.height - halfHeight);
				m_flyingItems.Add(new FlyItemData
				{
					Item        = flyItem,
					Curve       = new FlyItemBezier { Start = startPos, Control = control, End = localEnd },
					ElapsedTime = 0f,
					Duration    = FlyItemConst.FLY_ITEM_FLY_TIME,
					DelayTime   = i * FlyItemConst.FLY_ITEM_STEP_TIME,
					IsFlying    = false,
					IsLast      = i == count - 1,
					EndTarget   = endTarget,
					Ghosts      = ghosts,
				});
			}
		}

		/// <summary>
		/// 当帧飞行图标数换算：数量越多飞得越多，结果夹在最少与最多之间
		/// </summary>
		/// <param name="num">数量</param>
		/// <returns>飞行图标个数</returns>
		private static int CalculateFlyItemCount(long num)
		{
			if (num <= 0) return FlyItemConst.FLY_ITEM_MIN;
			var raw = (int)Mathf.Lerp(FlyItemConst.FLY_ITEM_MIN, FlyItemConst.FLY_ITEM_MAX, num / (float)FlyItemConst.FLY_ITEM_NUMBER_MAX);
			return Mathf.Clamp(raw, FlyItemConst.FLY_ITEM_MIN, FlyItemConst.FLY_ITEM_MAX);
		}

		/// <summary>
		/// 取对象中心点的全局坐标
		/// </summary>
		/// <param name="target">目标对象</param>
		/// <returns>中心点全局坐标</returns>
		private static Vector2 GetGlobalCenter(GObject target)
		{
			return target.LocalToGlobal(new Vector2(target.width * 0.5f, target.height * 0.5f));
		}

		#endregion

		#region 图标对象池

		/// <summary>
		/// 确保图标对象池已创建
		/// </summary>
		private void EnsurePool()
		{
			if (m_flyItemPool != null) return;

			var cachePoolRoot = ModuleManager.GetModule<UIModule>()?.CachePoolRoot;
			if (cachePoolRoot == null) return;

			// 只在 UIModule 持有的失活 CachePool 下创建本池的回收节点（GRoot/CachePool/FlyItemPool）
			var flyItemPool = new GameObject(FLY_ITEM_POOL_NODE_NAME);
			flyItemPool.transform.SetParent(cachePoolRoot, false);

			m_flyItemPoolNode = flyItemPool;
			m_flyItemPool     = new GObjectPool(flyItemPool.transform);
		}

		/// <summary>
		/// 预热图标池：预先创建单批最大数量图标及其残影并归还，避免首次飞行时集中分配
		/// </summary>
		private void PrewarmPool()
		{
			if (m_flyItemPool == null) return;

			var prewarmCount = FlyItemConst.FLY_ITEM_MAX * (1 + FlyItemConst.FLY_GHOST_COUNT);
			var rented       = new GObject[prewarmCount];
			var count        = 0;
			for (var i = 0; i < rented.Length; i++)
			{
				var obj = m_flyItemPool.GetObject(CompFlyItem.URL);
				if (obj == null) break;
				rented[i] = obj;
				count++;
			}

			for (var i = 0; i < count; i++)
			{
				m_flyItemPool.ReturnObject(rented[i]);
			}
		}

		/// <summary>
		/// 从池租一个飞行图标并复位状态
		/// </summary>
		/// <returns>飞行图标；取不到时返回 null</returns>
		private CompFlyItem RentFlyItem()
		{
			var obj = m_flyItemPool.GetObject(CompFlyItem.URL);
			if (obj == null) return null;

			var item = obj as CompFlyItem;
			if (item == null)
			{
				// 类型不符也先归还，避免对象泄漏在池外
				m_flyItemPool.ReturnObject(obj);
				return null;
			}

			item.alpha     = 1f;
			item.visible   = true;
			item.touchable = false;
			item.SetScale(1f, 1f);
			item.ClearIcon();
			return item;
		}

		/// <summary>
		/// 归还飞行图标到池
		/// </summary>
		/// <param name="item">飞行图标</param>
		private void ReturnFlyItem(CompFlyItem item)
		{
			if (item == null || item.isDisposed) return;

			GTween.Kill(item);
			var parent = item.parent;
			if (parent != null) parent.RemoveChild(item);

			item.alpha     = 1f;
			item.visible   = true;
			item.touchable = false;
			item.SetScale(1f, 1f);
			m_flyItemPool?.ReturnObject(item);
		}

		/// <summary>
		/// 归还主图标及其残影到池
		/// </summary>
		/// <param name="data">飞行数据</param>
		private void ReturnFlyItemData(FlyItemData data)
		{
			ReturnFlyItem(data.Item);

			var ghosts = data.Ghosts;
			data.Ghosts = null;
			if (ghosts == null) return;

			for (var i = 0; i < ghosts.Length; i++)
			{
				ReturnFlyItem(ghosts[i]);
			}
		}

		/// <summary>
		/// 归还并清空所有飞行图标
		/// </summary>
		private void ClearAllFlyingItems()
		{
			if (m_flyingItems.Count == 0) return;

			for (var i = m_flyingItems.Count - 1; i >= 0; i--)
			{
				ReturnFlyItemData(m_flyingItems[i]);
			}

			m_flyingItems.Clear();
		}

		#endregion

		#region 到达反馈

		/// <summary>
		/// 到达反馈：终点对象放大一下再复原
		/// </summary>
		/// <param name="target">终点对象</param>
		private static void PlayArrivalPulse(GObject target)
		{
			if (target == null || target.isDisposed) return;

			GTween.Kill(target);
			target.SetScale(1f, 1f);
			var upScale = new Vector2(FlyItemConst.ARRIVAL_PULSE_SCALE, FlyItemConst.ARRIVAL_PULSE_SCALE);
			target.TweenScale(upScale, FlyItemConst.ARRIVAL_PULSE_DURATION).OnComplete(sr_onArrivalPulseUpComplete);
		}

		/// <summary>
		/// 到达脉冲放大完成回调：把目标缩放复原为 1
		/// </summary>
		/// <param name="tweener">补间器（target 为被脉冲的目标对象）</param>
		private static void OnArrivalPulseUpComplete(GTweener tweener)
		{
			var target = tweener?.target as GObject;
			if (target == null || target.isDisposed) return;
			target.TweenScale(Vector2.one, FlyItemConst.ARRIVAL_PULSE_DURATION);
		}

		#endregion
	}
}
