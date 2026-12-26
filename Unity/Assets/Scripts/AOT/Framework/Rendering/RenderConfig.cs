using System;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.Rendering
{
	/// <summary>
	/// 自动模式根据设备选择档位，指定档位时立即更新画质。
	/// </summary>
	public enum ERenderQuality
	{
		/// <summary>
		/// 根据设备配置决定。
		/// </summary>
		Auto,

		/// <summary>
		/// 降低远处物体细节，关闭实时阴影。
		/// </summary>
		Low,

		/// <summary>
		/// 保留近处实时阴影。
		/// </summary>
		Medium,

		/// <summary>
		/// 提高远景细节和阴影距离。
		/// </summary>
		High
	}

	/// <summary>
	/// 各档画质的渲染参数，默认保持原屏幕分辨率，防止 UI 文字变糊。
	/// </summary>
	[Serializable]
	public sealed class RenderTier
	{
		/// <summary>
		/// 场景和 UI 共享颜色目标的缩放比例。
		/// </summary>
		[Range(0.5f, 1f)] public float m_RenderScale = 1f;

		/// <summary>
		/// 距离相机多远的物体还能投射阴影，零表示关闭。
		/// </summary>
		[Min(0f)] public float m_ShadowDistance;

		/// <summary>
		/// 调大后更远的物体也能使用高精度模型。
		/// </summary>
		[Min(0.1f)] public float m_LodBias;
	}

	/// <summary>
	/// 按场景路径覆盖相机参数，同名场景在不同目录下可独立设置。
	/// </summary>
	[Serializable]
	public sealed class SceneRenderProfile
	{
		/// <summary>
		/// 项目中的完整场景路径。
		/// </summary>
		public string m_Path;

		/// <summary>
		/// 主相机绘制的场景层，应用时强制排除 UI。
		/// </summary>
		public LayerMask m_Layers;

		/// <summary>
		/// 透视相机的垂直视野角度。
		/// </summary>
		[Range(1f, 179f)] public float m_FieldOfView;

		/// <summary>
		/// 相机看向场景时使用的背景。
		/// </summary>
		public CameraClearFlags m_ClearFlags = CameraClearFlags.Skybox;

		/// <summary>
		/// 需要采样深度的场景才启用。
		/// </summary>
		public bool m_DepthTexture;

		/// <summary>
		/// 场景是否允许当前画质档位开启阴影。
		/// </summary>
		public bool m_Shadows = true;

		/// <summary>
		/// 场景运行期间保存的相机姿态，不写入配置资产。
		/// </summary>
		[NonSerialized] internal Pose m_CameraPose;

		/// <summary>
		/// 每个场景持有独立副本，以便存入本次离开时的相机状态。
		/// </summary>
		/// <param name="pose">初始相机姿态。</param>
		/// <returns>仅由当前场景实例使用的渲染参数。</returns>
		internal SceneRenderProfile CreateSnapshot(Pose pose)
		{
			var snapshot = (SceneRenderProfile)MemberwiseClone();
			snapshot.m_CameraPose = pose;
			return snapshot;
		}
	}

	/// <summary>
	/// 启动器引用的画质档位、设备阈值和场景覆盖配置。
	/// </summary>
	public sealed class RenderConfig : ScriptableObject
	{
		/// <summary>
		/// 小于这个内存容量的设备使用低画质。
		/// </summary>
		[SerializeField, Min(1)] private int m_mediumMemoryMB = 4096;

		/// <summary>
		/// 达到这个内存容量才允许选择高画质。
		/// </summary>
		[SerializeField, Min(1)] private int m_highMemoryMB = 8192;

		/// <summary>
		/// 中档设备的逻辑核心数下限。
		/// </summary>
		[SerializeField, Min(1)] private int m_mediumCores = 4;

		/// <summary>
		/// 高档设备的逻辑核心数下限。
		/// </summary>
		[SerializeField, Min(1)] private int m_highCores = 8;

		/// <summary>
		/// 低画质。
		/// </summary>
		[SerializeField] private RenderTier m_low = new() { m_LodBias = 0.7f };

		/// <summary>
		/// 中画质。
		/// </summary>
		[SerializeField] private RenderTier m_medium = new() { m_LodBias = 1f, m_ShadowDistance = 25f };

		/// <summary>
		/// 高画质。
		/// </summary>
		[SerializeField] private RenderTier m_high = new() { m_LodBias = 1.5f, m_ShadowDistance = 50f };

		/// <summary>
		/// 每帧最多预热的着色器变体数。
		/// </summary>
		[SerializeField, Min(1)] private int m_warmupBudget = 4;

		/// <summary>
		/// 有专属参数的场景列表。
		/// </summary>
		public SceneRenderProfile[] m_Scenes = Array.Empty<SceneRenderProfile>();

		/// <summary>
		/// 启动预热预算。
		/// </summary>
		internal int WarmupBudget => Mathf.Max(1, m_warmupBudget);

		/// <summary>
		/// 内存或核心数偏低时优先选择更低档，未知设备保守处理。
		/// </summary>
		/// <param name="memoryMB">系统内存大小。</param>
		/// <param name="cores">逻辑核心数。</param>
		/// <returns>对应的设备档位。</returns>
		public ERenderQuality Detect(int memoryMB, int cores)
		{
			if (memoryMB < m_mediumMemoryMB || cores < m_mediumCores) return ERenderQuality.Low;
			return memoryMB >= m_highMemoryMB && cores >= m_highCores ? ERenderQuality.High : ERenderQuality.Medium;
		}

		/// <summary>
		/// 按实际画质选择参数。
		/// </summary>
		/// <param name="quality">已经解析为具体档位的画质。</param>
		/// <returns>该档位的渲染设置。</returns>
		internal RenderTier GetTier(ERenderQuality quality) => quality switch
		{
			ERenderQuality.Low    => m_low,
			ERenderQuality.Medium => m_medium,
			ERenderQuality.High   => m_high,
			_                     => throw new ArgumentOutOfRangeException(nameof(quality))
		};
	}
}
