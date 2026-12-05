using System.Threading;
using Cysharp.Threading.Tasks;
using AOT.Framework.Core.Log;
using AOT.Launch;
using UnityEngine;

namespace AOT
{
	/// <summary>
	/// AOT 入口类：启动极简启动流程，完成后由 GameDriven 接管进入热更逻辑。
	/// </summary>
	public class Launcher : MonoBehaviour
	{
		/// <summary>
		/// 启动链的取消源（进程级生命周期所有者）：Launcher 销毁时取消，使在途启动流程中止。
		/// AOT 不能引用 Hotfix 的 CancellationTokenIssuer，故直接用原生 CancellationTokenSource。
		/// </summary>
		private CancellationTokenSource m_launchCts = new();

		private void Awake()
		{
			DontDestroyOnLoad(gameObject);

#if ENABLE_SRDEBUGGER
			SRDebug.Init();
#endif

			FuLogger.LogInfo($"游戏版本号: {Application.version}, Unity版本号: {Application.unityVersion}");
		}

		private void Start()
		{
			// 启动流程：传入进程级令牌，Launcher 销毁时随取消源一并中止
			LaunchProcess.RunAsync(m_launchCts.Token).Forget();
		}

		/// <summary>
		/// 销毁回调：取消并释放启动取消源，使在途启动链中止（幂等，防重复进入）。
		/// </summary>
		private void OnDestroy()
		{
			m_launchCts?.Cancel();
			m_launchCts?.Dispose();
			m_launchCts = null;
		}
	}
}