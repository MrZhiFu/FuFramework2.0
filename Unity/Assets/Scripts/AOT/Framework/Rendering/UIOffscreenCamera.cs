using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.Rendering
{
	/// <summary>
	/// 只在叠层开窗时绘制一次下层 UI，独立使用带模板缓冲的目标。
	/// </summary>
	internal static class UIOffscreenCamera
	{
		/// <summary>
		/// 随舞台一起销毁的离屏相机，始终禁止自动渲染。
		/// </summary>
		private static Camera s_camera;

		/// <summary>
		/// 同步绘制，完成后立即断开对目标纹理的所有引用。
		/// </summary>
		/// <param name="source">舞台相机。</param>
		/// <param name="target">窗口持有的原色纹理。</param>
		/// <returns>是否成功完成渲染请求。</returns>
		internal static bool Capture(Camera source, RenderTexture target)
		{
			if (!s_camera) Create(source);

			s_camera.CopyFrom(source);
			s_camera.enabled                = false;
			s_camera.clearFlags             = CameraClearFlags.SolidColor;
			s_camera.backgroundColor        = Color.black;
			s_camera.allowHDR               = false;
			s_camera.allowMSAA              = false;
			s_camera.useOcclusionCulling    = false;
			s_camera.allowDynamicResolution = false;
			s_camera.aspect                 = source.aspect;

			var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
			if (!RenderPipeline.SupportsRenderRequest(s_camera, request)) return false;

			var previous = RenderTexture.active;
			try
			{
				RenderPipeline.SubmitRenderRequest(s_camera, request);
				return target.IsCreated();
			}
			finally
			{
				s_camera.targetTexture = null;
				RenderTexture.active   = previous;
			}
		}

		/// <summary>
		/// 创建不加入主相机栈的独立正交相机。
		/// </summary>
		/// <param name="source">跟随的舞台相机。</param>
		private static void Create(Camera source)
		{
			var go = new GameObject(UICaptureConst.OFFSCREEN_CAMERA_NAME) { hideFlags = HideFlags.DontSave };
			go.transform.SetParent(source.transform, false);
			s_camera         = go.AddComponent<Camera>();
			s_camera.enabled = false;

			var data = s_camera.GetUniversalAdditionalCameraData();
			data.renderType           = CameraRenderType.Base;
			data.requiresColorOption  = CameraOverrideOption.Off;
			data.requiresDepthOption  = CameraOverrideOption.Off;
			data.renderPostProcessing = false;
			data.renderShadows        = false;
			data.volumeLayerMask      = 0;
			data.SetRenderer(UICaptureConst.OFFSCREEN_RENDERER);
		}

		/// <summary>
		/// UI 模块销毁时解除引用，下一次按需新建。
		/// </summary>
		internal static void Release()
		{
			if (s_camera) Object.Destroy(s_camera.gameObject);
			s_camera = null;
		}
	}
}
