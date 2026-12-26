using FairyGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.Rendering
{
	/// <summary>
	/// 常驻相机只绑定一次，独立维护场景是否存在和界面是否遮挡两个条件。
	/// </summary>
	public static class RenderService
	{
		/// <summary>
		/// 启动器持有的主相机。
		/// </summary>
		private static Camera s_camera;

		/// <summary>
		/// 补拍时使用启动器绑定的原始相机栈。
		/// </summary>
		internal static Camera MainCamera => s_camera;

		/// <summary>
		/// 主相机的管线设置。
		/// </summary>
		private static UniversalAdditionalCameraData s_data;

		/// <summary>
		/// 运行时实际使用的管线。
		/// </summary>
		private static UniversalRenderPipelineAsset s_pipeline;

		/// <summary>
		/// 启动时的画质与场景配置。
		/// </summary>
		private static RenderConfig s_config;

		/// <summary>
		/// 当前画质参数。
		/// </summary>
		private static RenderTier s_tier;

		/// <summary>
		/// 启动时的全局参数，在停止运行时恢复，避免污染编辑器。
		/// </summary>
		private static RenderTier s_original;

		/// <summary>
		/// 主相机未加载业务场景时的参数。
		/// </summary>
		private static SceneRenderProfile s_default;

		/// <summary>
		/// 最上层场景的可见参数，空值表示当前只有启动和登录界面。
		/// </summary>
		private static SceneRenderProfile s_scene;

		/// <summary>
		/// 界面完全覆盖场景时仍保留主相机对 UI 相机的调度。
		/// </summary>
		private static bool s_occluded;

		/// <summary>
		/// 预先排除界面层，避免主相机额外绘制一遍界面。
		/// </summary>
		private static int s_worldMask;

		/// <summary>
		/// 当前实际使用的画质。
		/// </summary>
		public static ERenderQuality Quality { get; private set; }

		/// <summary>
		/// 获取启动相机和画质设置。
		/// </summary>
		/// <param name="camera">主相机。</param>
		/// <param name="config">画质和场景配置。</param>
		internal static void Initialize(Camera camera, RenderConfig config)
		{
			s_config    = config;
			s_camera    = camera;
			s_data      = camera.GetUniversalAdditionalCameraData();
			s_pipeline  = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
			s_worldMask = ~(1 << LayerMask.NameToLayer(StageCamera.LayerName));
			s_original  = new RenderTier
			{
				m_RenderScale    = s_pipeline.renderScale,
				m_ShadowDistance = s_pipeline.shadowDistance,
				m_LodBias        = QualitySettings.lodBias
			};
			s_default = new SceneRenderProfile
			{
				m_Layers      = camera.cullingMask,
				m_FieldOfView = camera.fieldOfView,
				m_ClearFlags  = camera.clearFlags,
				m_CameraPose  = new Pose(camera.transform.position, camera.transform.rotation)
			};
			SetQuality(ERenderQuality.Auto);
		}

		/// <summary>
		/// 切换画质时只更新需要变化的参数，保留场景的视角和当前遮挡状态。
		/// </summary>
		/// <param name="quality">指定画质或自动判断。</param>
		public static void SetQuality(ERenderQuality quality)
		{
			if (!s_config) return;
			if (quality == ERenderQuality.Auto)
				quality = s_config.Detect(SystemInfo.systemMemorySize, SystemInfo.processorCount);

			if (s_scene != null && !s_occluded) CaptureVisibility();
			s_tier  = s_config.GetTier(quality);
			Quality = quality;
			ApplyTier(s_tier);
			RefreshVisibility();
		}

		/// <summary>
		/// 只在切档、退出时写入全局画质属性。
		/// </summary>
		/// <param name="tier">目标画质参数。</param>
		private static void ApplyTier(RenderTier tier)
		{
			s_pipeline.renderScale    = tier.m_RenderScale;
			s_pipeline.shadowDistance = tier.m_ShadowDistance;
			QualitySettings.lodBias   = tier.m_LodBias;
		}

		/// <summary>
		/// 在场景切换时查找一次对应的覆盖项，未配置的场景继承主相机默认视角。
		/// </summary>
		/// <param name="path">场景资产路径。</param>
		/// <returns>该场景的渲染参数。</returns>
		public static SceneRenderProfile GetSceneProfile(string path)
		{
			if (!s_config) return null;
			foreach (var profile in s_config.m_Scenes)
			{
				if (profile != null && profile.m_Path == path) return profile.CreateSnapshot(s_default.m_CameraPose);
			}

			return s_default.CreateSnapshot(s_default.m_CameraPose);
		}

		/// <summary>
		/// 切换或卸载场景时恢复对应视角。
		/// </summary>
		/// <param name="profile">当前生效的参数，空值表示只显示 UI。</param>
		public static void ApplyScene(SceneRenderProfile profile)
		{
			if (!s_camera) return;
			if (s_scene != null)
			{
				s_scene.m_FieldOfView = s_camera.fieldOfView;
				s_scene.m_CameraPose  = new Pose(s_camera.transform.position, s_camera.transform.rotation);
				if (!s_occluded) CaptureVisibility();
			}

			s_scene = profile;
			var target = profile ?? s_default;
			s_camera.transform.SetPositionAndRotation(target.m_CameraPose.position, target.m_CameraPose.rotation);
			s_camera.fieldOfView = target.m_FieldOfView;
			RefreshVisibility();
		}

		/// <summary>
		/// 遮挡前保存业务动态修改的参数，遮挡期间不再读回临时的空遮罩。
		/// </summary>
		private static void CaptureVisibility()
		{
			s_scene.m_Layers       = s_camera.cullingMask;
			s_scene.m_ClearFlags   = s_camera.clearFlags;
			s_scene.m_DepthTexture = s_data.requiresDepthTexture;
			if (s_tier.m_ShadowDistance > 0f) s_scene.m_Shadows = s_data.renderShadows;
		}

		/// <summary>
		/// 冻结背景就绪后暂停场景绘制，恢复时使用此刻的场景设置。
		/// </summary>
		/// <param name="occluded">是否已被不透明的界面完全遮挡。</param>
		public static void SetSceneOccluded(bool occluded)
		{
			if (s_occluded == occluded || !s_camera) return;
			if (occluded && s_scene != null) CaptureVisibility();
			s_occluded = occluded;
			RefreshVisibility();
		}

		/// <summary>
		/// 场景不可见时跳过天空盒、深度纹理和阴影绘制。
		/// </summary>
		private static void RefreshVisibility()
		{
			var visible = !s_occluded && s_scene != null;
			s_camera.cullingMask       = visible ? s_scene.m_Layers.value & s_worldMask : 0;
			s_camera.clearFlags        = visible ? s_scene.m_ClearFlags : CameraClearFlags.SolidColor;
			s_data.renderShadows       = visible && s_scene.m_Shadows && s_tier.m_ShadowDistance > 0f;
			s_data.requiresDepthOption = visible && s_scene.m_DepthTexture ? CameraOverrideOption.On : CameraOverrideOption.Off;
		}

		/// <summary>
		/// 归还全局画质设置和常驻相机引用。
		/// </summary>
		internal static void Shutdown()
		{
			if (s_pipeline) ApplyTier(s_original);
			s_camera   = null;
			s_data     = null;
			s_pipeline = null;
			s_config   = null;
			s_tier     = null;
			s_original = null;
			s_default  = null;
			s_scene    = null;
			s_occluded = false;
			Quality    = ERenderQuality.Auto;
		}
	}
}
