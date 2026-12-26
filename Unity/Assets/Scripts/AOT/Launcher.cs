using System.Threading;
using Cysharp.Threading.Tasks;
using AOT.Framework.Core.Log;
using AOT.Framework.Rendering;
using AOT.Launch;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace AOT
{
	/// <summary>
	/// AOT 入口类：启动极简启动流程，完成后由 GameDriven 接管进入热更逻辑。
	/// </summary>
	public class Launcher : MonoBehaviour
	{
		/// <summary>
		/// 始终调度界面相机的场景主相机。
		/// </summary>
		[SerializeField] private Camera m_mainCamera;

		/// <summary>
		/// 各设备画质档位与场景配置。
		/// </summary>
		[SerializeField] private RenderConfig m_renderConfig;

		/// <summary>
		/// 随首包加载的界面变体集合。
		/// </summary>
		[SerializeField] private ShaderVariantCollection m_uiVariants;

		/// <summary>
		/// 启动链的取消源（进程级生命周期所有者）：Launcher 销毁时取消，使在途启动流程中止。
		/// AOT 不能引用 Hotfix 的 CancellationTokenIssuer，故直接用原生 CancellationTokenSource。
		/// </summary>
		private CancellationTokenSource m_launchCts = new();

		/// <summary>
		/// 初始化常驻相机及画质。
		/// </summary>
		private void Awake()
		{
			DontDestroyOnLoad(gameObject);
			RenderService.Initialize(m_mainCamera, m_renderConfig);

#if ENABLE_SRDEBUGGER
			SRDebug.Init();
#endif

			FuLogger.LogInfo($"游戏版本号: {Application.version}, Unity版本号: {Application.unityVersion}");
		}

		/// <summary>
		/// 启动过程与逐帧预热共享启动器的取消令牌。
		/// </summary>
		private void Start()
		{
			WarmupAsync(m_launchCts.Token).Forget();
			// 启动流程：传入进程级令牌，Launcher 销毁时随取消源一并中止
			LaunchProcess.RunAsync(m_launchCts.Token).Forget();
		}

		/// <summary>
		/// 按每帧变体数上限预热，避免阻塞启动界面。
		/// </summary>
		/// <param name="token">启动器销毁时中止。</param>
		/// <returns>预热任务。</returns>
		private async UniTask WarmupAsync(CancellationToken token)
		{
			while (!m_uiVariants.WarmUpProgressively(m_renderConfig.WarmupBudget))
				await UniTask.NextFrame(cancellationToken: token);

			FuLogger.LogInfo($"界面着色器预热完成 {m_uiVariants.warmedUpVariantCount}/{m_uiVariants.variantCount}");
		}

		/// <summary>
		/// 销毁回调：取消并释放启动取消源，使在途启动链中止（幂等，防重复进入）。
		/// </summary>
		private void OnDestroy()
		{
			m_launchCts?.Cancel();
			m_launchCts?.Dispose();
			m_launchCts = null;
			RenderService.Shutdown();
		}
	}
}
