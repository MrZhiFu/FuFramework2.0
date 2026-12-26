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
		/// 请求在当前 UI 透明物体画完后拷贝相机颜色，等到下一次主循环才通知业务。
		/// </summary>
		/// <param name="uiCamera">当前舞台相机。</param>
		/// <param name="target">调用方持有的原色纹理。</param>
		/// <param name="token">开窗操作的取消令牌。</param>
		/// <returns>是否确实提交过本次拷贝。</returns>
		public static async UniTask<bool> CaptureAsync(Camera uiCamera, RenderTexture target, CancellationToken token)
		{
			token.ThrowIfCancellationRequested();
			if (Target != null || !uiCamera || !uiCamera.isActiveAndEnabled || uiCamera != StageCamera.main || !target)
				return false;

			// 直接传 RenderTexture 会让 RTHandle.Release 同时销毁业务持有的贴图。
			Target   = RTHandles.Alloc(new RenderTargetIdentifier(target));
			s_camera = uiCamera;
			var before = ScreenCaptures;
			try
			{
				for (var i = 0; i < UICaptureConst.CAPTURE_WAIT_FRAMES; i++)
				{
					await UniTask.NextFrame(cancellationToken: token);
					if (ScreenCaptures != before) return target && target.IsCreated();
					if (!uiCamera || !uiCamera.isActiveAndEnabled || uiCamera != StageCamera.main) break;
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
		/// 在拷贝命令提交成功后消费请求，防止同一帧重复入队。
		/// </summary>
		internal static void Complete()
		{
			s_camera = null;
			ScreenCaptures++;
		}

		/// <summary>
		/// 背景失效时同步补拍整个相机栈，允许调用方在主屏渲染前恢复顶窗。
		/// </summary>
		/// <param name="target">带深度模板附件的原图目标。</param>
		/// <returns>是否完成本次补拍。</returns>
		public static bool CaptureScreen(RenderTexture target)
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
				RenderPipeline.SubmitRenderRequest(camera, request);
				if (!target.IsCreated()) return false;

				ScreenCaptures++;
				return true;
			}
			finally
			{
				if (camera) camera.targetTexture = original;
				RenderTexture.active = active;
			}
		}

		/// <summary>
		/// 将下层 UI 和未压暗的原图合成到带模板缓冲的目标。
		/// </summary>
		/// <param name="uiCamera">同步取景参数用的舞台相机。</param>
		/// <param name="target">叠层背景纹理。</param>
		/// <returns>离屏绘制是否完成。</returns>
		public static bool CaptureUI(Camera uiCamera, RenderTexture target)
		{
			if (!uiCamera || !target || uiCamera != StageCamera.main) return false;
			if (!UIOffscreenCamera.Capture(uiCamera, target)) return false;

			OverlayCaptures++;
			return true;
		}

		/// <summary>
		/// UI 模块退出时销毁离屏相机。
		/// </summary>
		public static void Release() => UIOffscreenCamera.Release();
	}
}
