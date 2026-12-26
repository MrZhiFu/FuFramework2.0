using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using FairyGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.Rendering
{
	/// <summary>
	/// 在界面出现前抓一张背景。主屏请求由下一次 UI 渲染完成，叠层请求由独立相机同步完成。
	/// </summary>
	public static class UICapture
	{
		/// <summary>
		/// 待抓取的 UI 相机。
		/// </summary>
		private static Camera s_camera;

		/// <summary>
		/// 发起主屏请求的窗口排序值。前景可能在开窗请求和实际渲染之间才出现。
		/// </summary>
		private static int s_windowOrder;

		/// <summary>
		/// 复用单个界面组的渲染器查询结果。
		/// </summary>
		private static readonly List<Renderer> sr_renderers = new();

		/// <summary>
		/// 只记录这次离屏取景实际屏蔽的渲染器。
		/// </summary>
		private static readonly List<Renderer> sr_hidden = new();

		/// <summary>
		/// 主屏拷贝目标，渲染通道执行后由发起方释放包装。
		/// </summary>
		internal static RTHandle Target { get; private set; }

		/// <summary>
		/// 实际提交到渲染上下文的主屏抓图次数。
		/// </summary>
		public static int ScreenCaptures { get; private set; }

		/// <summary>
		/// 叠层窗口实际完成的离屏抓图次数。
		/// </summary>
		public static int OverlayCaptures { get; private set; }

		/// <summary>
		/// 兼容旧版热更程序集的全舞台拷贝请求。
		/// </summary>
		/// <param name="uiCamera">当前舞台相机。</param>
		/// <param name="target">原色纹理。</param>
		/// <param name="token">开窗操作的取消令牌。</param>
		/// <returns>是否提交了拷贝。</returns>
		public static UniTask<bool> CaptureAsync(Camera uiCamera, RenderTexture target, CancellationToken token) =>
			CaptureAsync(uiCamera, target, int.MaxValue, token);

		/// <summary>
		/// 请求在当前 UI 透明物体画完后拷贝相机颜色，等到下一次主循环才通知业务。
		/// </summary>
		/// <param name="uiCamera">当前舞台相机。</param>
		/// <param name="target">调用方持有的原色纹理。</param>
		/// <param name="windowOrder">目标窗口组的排序值。</param>
		/// <param name="token">开窗操作的取消令牌。</param>
		/// <returns>是否确实提交过本次拷贝。</returns>
		public static async UniTask<bool> CaptureAsync(Camera uiCamera, RenderTexture target, int windowOrder, CancellationToken token)
		{
			token.ThrowIfCancellationRequested();
			if (Target != null || !uiCamera || !uiCamera.isActiveAndEnabled || uiCamera != StageCamera.main || !target)
				return false;

			// 直接传 RenderTexture 会让 RTHandle.Release 同时销毁业务持有的贴图。
			Target        = RTHandles.Alloc(new RenderTargetIdentifier(target));
			s_camera      = uiCamera;
			s_windowOrder = windowOrder;
			var before = ScreenCaptures;
			try
			{
				for (var i = 0; i < UICaptureConst.CAPTURE_WAIT_FRAMES; i++)
				{
					await UniTask.NextFrame(cancellationToken: token);
					if (ScreenCaptures != before) return target && target.IsCreated();
					if (!s_camera || !uiCamera.isActiveAndEnabled || uiCamera != StageCamera.main) break;
				}

				return false;
			}
			finally
			{
				s_camera = null;
				Target.Release();
				Target = null;
			}
		}

		/// <summary>
		/// 过滤主场景、离屏相机和编辑器预览。
		/// </summary>
		/// <param name="camera">当前正在渲染的相机。</param>
		/// <returns>当前相机是否有未处理的请求。</returns>
		internal static bool IsPending(Camera camera) => s_camera && camera == s_camera && camera == StageCamera.main;

		/// <summary>
		/// 相机即将绘制时再检查前景。已有前景的画面不进拷贝通道，交给开窗方单独取景。
		/// </summary>
		/// <param name="camera">正在准备渲染通道的相机。</param>
		/// <returns>能否直接用本帧的舞台颜色。</returns>
		internal static bool CanCopy(Camera camera)
		{
			if (!IsPending(camera)) return false;
			if (!CheckForeground(s_windowOrder, false)) return true;

			s_camera = null;
			return false;
		}

		/// <summary>
		/// 在拷贝命令提交成功后消费请求，防止同一帧重复入队。
		/// </summary>
		internal static void Complete()
		{
			s_camera = null;
			ScreenCaptures++;
		}

		/// <summary>
		/// 兼容旧版热更程序集的整栈补拍请求。
		/// </summary>
		/// <param name="target">补拍目标。</param>
		/// <returns>是否完成补拍。</returns>
		public static bool CaptureScreen(RenderTexture target) => CaptureScreen(target, int.MaxValue);

		/// <summary>
		/// 背景失效时同步补拍整个相机栈，允许调用方在主屏渲染前恢复顶窗。
		/// </summary>
		/// <param name="target">带深度模板附件的原图目标。</param>
		/// <param name="windowOrder">目标窗口组的排序值。</param>
		/// <returns>是否完成本次补拍。</returns>
		public static bool CaptureScreen(RenderTexture target, int windowOrder)
		{
			var camera = RenderService.MainCamera;
			var stage  = StageCamera.main;
			if (Target != null || !target || !camera || !camera.isActiveAndEnabled || !stage || !stage.isActiveAndEnabled) return false;
			if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) || data.cameraStack?.Contains(stage) != true) return false;

			var request = new RenderPipeline.StandardRequest { destination = target };
			if (!RenderPipeline.SupportsRenderRequest(camera, request)) return false;

			var original = camera.targetTexture;
			var active   = RenderTexture.active;
			try
			{
				CheckForeground(windowOrder, true);
				RenderPipeline.SubmitRenderRequest(camera, request);
				if (!target.IsCreated()) return false;

				ScreenCaptures++;
				return true;
			}
			finally
			{
				if (camera) camera.targetTexture = original;
				RenderTexture.active = active;
				RestoreForeground();
			}
		}

		/// <summary>
		/// 兼容旧版热更程序集的全舞台离屏取景请求。
		/// </summary>
		/// <param name="uiCamera">舞台相机。</param>
		/// <param name="target">叠层背景纹理。</param>
		/// <returns>是否完成离屏绘制。</returns>
		public static bool CaptureUI(Camera uiCamera, RenderTexture target) => CaptureUI(uiCamera, target, int.MaxValue);

		/// <summary>
		/// 将下层 UI 和未压暗的原图合成到带模板缓冲的目标。
		/// </summary>
		/// <param name="uiCamera">同步取景参数用的舞台相机。</param>
		/// <param name="target">叠层背景纹理。</param>
		/// <param name="windowOrder">目标窗口组的排序值。</param>
		/// <returns>离屏绘制是否完成。</returns>
		public static bool CaptureUI(Camera uiCamera, RenderTexture target, int windowOrder)
		{
			if (!uiCamera || !target || uiCamera != StageCamera.main) return false;
			try
			{
				CheckForeground(windowOrder, true);
				if (!UIOffscreenCamera.Capture(uiCamera, target)) return false;

				OverlayCaptures++;
				return true;
			}
			finally
			{
				RestoreForeground();
			}
		}

		/// <summary>
		/// 从最高层向下查找实际绘制的前景。常驻的空飞道具容器不应触发整栈重绘。
		/// </summary>
		/// <param name="windowOrder">目标窗口组的排序值。</param>
		/// <param name="hide">同步取景时屏蔽绘制，主屏渲染时只检测。</param>
		/// <returns>是否存在可绘制的前景。</returns>
		private static bool CheckForeground(int windowOrder, bool hide)
		{
			var root = GRoot.inst;
			try
			{
				for (var i = root.numChildren - 1; i >= 0; i--)
				{
					var child = root.GetChildAt(i);
					if (child.sortingOrder <= windowOrder) break;
					if (!child.visible) continue;

					child.displayObject.gameObject.GetComponentsInChildren(false, sr_renderers);
					foreach (var renderer in sr_renderers)
					{
						if (!renderer.enabled || renderer.forceRenderingOff) continue;
						if (!hide) return true;

						sr_hidden.Add(renderer);
						renderer.forceRenderingOff = true;
					}
				}

				return sr_hidden.Count > 0;
			}
			finally
			{
				sr_renderers.Clear();
			}
		}

		/// <summary>
		/// 同帧恢复前景，不改变 FairyGUI 的可见性、触摸状态和生命周期。
		/// </summary>
		private static void RestoreForeground()
		{
			foreach (var renderer in sr_hidden)
			{
				if (renderer) renderer.forceRenderingOff = false;
			}

			sr_hidden.Clear();
		}

		/// <summary>
		/// UI 模块退出时销毁离屏相机。
		/// </summary>
		public static void Release() => UIOffscreenCamera.Release();
	}
}
