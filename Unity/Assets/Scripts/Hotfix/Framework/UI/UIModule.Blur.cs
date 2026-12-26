using System;
using System.Collections.Generic;
using System.Threading;
using AOT.Framework.Core.Log;
using AOT.Framework.Rendering;
using Cysharp.Threading.Tasks;
using FairyGUI;
using Hotfix.Framework.Asset;
using Hotfix.Framework.Config;
using Hotfix.Framework.Core;
using UnityEngine;
using YooAsset;
using UtilityAOT = AOT.Framework.Core.Utility.UtilityAOT;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.UI
{
	/// <summary>
	/// 每个模糊窗口保留自己的冻结画面，栈顶共用一张全屏背板。
	/// </summary>
	public sealed partial class UIModule
	{
		/// <summary>
		/// 按界面层级从低到高排列，关闭栈顶可立即还原前一张图。
		/// </summary>
		private readonly List<BlurFrame> m_blurFrames = new();

		/// <summary>
		/// 已登记的模糊窗口数，包含暂被高层挡住、等待重建的窗口。
		/// </summary>
		public int BlurCacheCount => m_blurFrames.Count;

		/// <summary>
		/// 栈顶背景实际使用的降采样级数，尚未生成时为零。
		/// </summary>
		public int BlurLevels => TopBlur?.Levels ?? 0;

		/// <summary>
		/// 当前可见背板所属的冻结画面。
		/// </summary>
		private BlurFrame TopBlur => m_blurFrames.Count == 0 ? null : m_blurFrames[m_blurFrames.Count - 1];

		/// <summary>
		/// 加载、重启及开窗共用的模块生命周期。
		/// </summary>
		private CancellationBarrier m_barrier = new();

		/// <summary>
		/// 模块令牌。
		/// </summary>
		public CancellationToken Token => m_barrier.Token;

		/// <summary>
		/// 取消本轮 UI 操作并等待资源清理。
		/// </summary>
		/// <returns>当前所有在途任务退出的信号。</returns>
		public UniTask CancelAsync() => m_barrier.CancelAsync();

		/// <summary>
		/// 模糊着色器路径，沿用资源包中的原有标识。
		/// </summary>
		private static string BlurShaderPath => UtilityAOT.AssetPath.GetShaderPath($"{BLUR_SHADER_NAME}.shader");

		/// <summary>
		/// 着色器资源句柄。
		/// </summary>
		private AssetHandle m_blurShaderHandle;

		/// <summary>
		/// 首次开窗等待的加载信号。
		/// </summary>
		private UniTaskCompletionSource m_loadShaderTask;

		/// <summary>
		/// 渐变和显示共用材质。
		/// </summary>
		private Material m_blurMat;

		/// <summary>
		/// 只参与显示，不拦截点击。
		/// </summary>
		private GImage m_blurImg;

		/// <summary>
		/// 保留订阅时的舞台，避免退出时重新创建单例。
		/// </summary>
		private Stage m_blurStage;

		/// <summary>
		/// 若关窗晚于本帧舞台更新，需要立即重建背板。
		/// </summary>
		private int m_blurStageFrame;

		/// <summary>
		/// 同时发起多个开窗操作时，保证前一个窗口上屏后再捕获。
		/// </summary>
		private bool m_capturingBlur;

		/// <summary>
		/// 渐入总时长，零表示已切换至稳定显示。
		/// </summary>
		private float m_blurDuration;

		/// <summary>
		/// 当前渐入进度，用于离屏绘制完成后还原显示。
		/// </summary>
		private float m_blurProgress;

		/// <summary>
		/// 确保首次显示时能绘制一次未模糊的背景。
		/// </summary>
		private int m_blurStartFrame;

		/// <summary>
		/// 在首次开窗前异步预热材质。
		/// </summary>
		private void InitBlur()
		{
			m_barrier        = new CancellationBarrier();
			m_loadShaderTask = new UniTaskCompletionSource();
			m_blurStage      = Stage.inst;
			m_blurStageFrame = Time.frameCount - 1;
			m_blurStage.afterUpdate += OnBlurStageUpdated;
			LoadBlurShaderAsync(m_loadShaderTask, Token).Forget();
		}

		/// <summary>
		/// 加载失败时也唤醒等待窗口，允许不带模糊正常打开。
		/// </summary>
		/// <param name="ready">本轮初始化的完成信号。</param>
		/// <param name="token">初始化时的模块令牌。</param>
		/// <returns>材质准备任务。</returns>
		private async UniTaskVoid LoadBlurShaderAsync(UniTaskCompletionSource ready, CancellationToken token)
		{
			using var ticket = m_barrier.Register();
			var assets = ModuleManager.GetModule<AssetModule>();
			AssetHandle handle = null;
			try
			{
				handle = await assets.LoadAssetAsync<Shader>(BlurShaderPath, token);
				if (token.IsCancellationRequested || token != Token) return;

				var shader = handle.GetAssetObject<Shader>();
				if (!shader || !shader.isSupported || shader.passCount <= BLUR_UP_PASS)
				{
					FuLogger.LogWarning($"模糊着色器不可用，跳过背景模糊：{BlurShaderPath}");
					return;
				}

				m_blurMat          = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
				m_blurShaderHandle = handle;
				handle             = null;
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested) { }
			catch (Exception e)
			{
				FuLogger.LogWarning($"加载背景模糊材质失败：{e.Message}");
			}
			finally
			{
				ready.TrySetResult();
				if (handle != null)
				{
					handle.Release();
					assets.UnloadAsset(BlurShaderPath);
				}
			}
		}

		/// <summary>
		/// 仅在窗口入组成功后接管纹理，同层窗口后开者排在前面。
		/// </summary>
		/// <param name="win">已打开的窗口。</param>
		/// <param name="frame">本次开窗前捕获的画面。</param>
		private void OnWinOpened(WinBase win, BlurFrame frame)
		{
			var index = m_blurFrames.Count;
			while (index > 0 && m_blurFrames[index - 1].Layer > frame.Layer) index--;

			m_blurFrames.Insert(index, frame);
			frame.Attached = true;
			if (TopBlur != frame) return;

			var config   = win.UIConfig;
			var duration = frame.IsWindow ? BLUR_WINDOW_DURATION : BLUR_NORMAL_DURATION;
			ShowBlur(config.TweenType == EUITweenType.None || config.TweenDuration <= 0f ? 0f : duration);
		}

		/// <summary>
		/// 以序号区分复用实例的每一轮开窗。
		/// </summary>
		/// <param name="win">正在关闭的窗口。</param>
		private void OnWinClosed(WinBase win) => RemoveBlur(win.SerialId);

		/// <summary>
		/// 顺序关闭直接恢复下层缓存。乱序关闭时上层旧图可能含有已关闭的窗口。
		/// </summary>
		/// <param name="serialId">对应开窗操作的序号。</param>
		private void RemoveBlur(int serialId)
		{
			for (var i = m_blurFrames.Count - 1; i >= 0; i--)
			{
				var frame = m_blurFrames[i];
				if (frame.SerialId != serialId) continue;

				m_blurFrames.RemoveAt(i);
				if (i < m_blurFrames.Count)
				{
					// 更新记录使重拍时的重入关窗也能阻止旧图回写。
					for (var j = i; j < m_blurFrames.Count; j++)
					{
						var upper = m_blurFrames[j];
						m_blurFrames[j] = new BlurFrame(upper.SerialId, upper.Layer) { Attached = true };
						upper.Release();
					}
				}
				ShowBlur(0f);
				frame.Release();
				return;
			}
		}

		/// <summary>
		/// 创建或恢复全屏背板，首张图就绪后才停止绘制被覆盖的场景。
		/// </summary>
		/// <param name="duration">渐入秒数，零表示直接恢复。</param>
		private void ShowBlur(float duration)
		{
			var frame = TopBlur;
			if (frame == null || !frame.IsValid || !frame.MatchesAspect)
			{
				HideBlur();
				if (frame != null && m_blurStageFrame == Time.frameCount) RestoreBlurIfNeeded();
				return;
			}

			if (m_blurImg == null)
			{
				m_blurImg = new GImage
				{
					name           = BLUR_IMAGE_NAME,
					gameObjectName = BLUR_IMAGE_NAME,
					touchable      = false,
					texture        = new NTexture(Texture2D.whiteTexture) { destroyMethod = DestroyMethod.None },
					material       = m_blurMat
				};
				GRoot.inst.AddChild(m_blurImg);
				m_blurImg.IgnoreSafeArea();
			}

			m_blurImg.sortingOrder = (int)frame.Layer - 1;
			m_blurMat.SetFloat(sr_maskPower, frame.IsWindow ? BLUR_WINDOW_MASK : BLUR_NORMAL_MASK);
			m_blurMat.SetTexture(sr_blurRawTex, frame.Original);
			m_blurMat.SetTexture(sr_blurBgTex, frame.Blurred);
			m_blurStartFrame = Time.frameCount;
			m_blurDuration   = duration;
			m_blurProgress   = duration > 0f ? 0f : 1f;
			SetBlurProgress(m_blurProgress);
			m_blurImg.visible = true;
			RenderService.SetSceneOccluded(true);
		}

		/// <summary>
		/// 无可用背板时重新绘制场景，清空材质对缓存的引用。
		/// </summary>
		private void HideBlur()
		{
			RenderService.SetSceneOccluded(false);
			if (m_blurImg != null) m_blurImg.visible = false;
			if (!m_blurMat) return;

			m_blurMat.SetTexture(sr_blurRawTex, null);
			m_blurMat.SetTexture(sr_blurBgTex, null);
			m_blurDuration = 0f;
		}

		/// <summary>
		/// 渐入结束后切换到只采样模糊图的变体。
		/// </summary>
		/// <param name="progress">零为原图，一为压暗后的模糊图。</param>
		private void SetBlurProgress(float progress)
		{
			if (progress < 1f) m_blurMat.EnableKeyword(UICaptureConst.FADE_KEYWORD);
			else m_blurMat.DisableKeyword(UICaptureConst.FADE_KEYWORD);

			m_blurMat.SetFloat(sr_blurProgress, progress);
		}

		/// <summary>
		/// 借用已有的 UI 更新循环推进动画，无需每次开窗创建异步任务。
		/// </summary>
		/// <param name="deltaTime">不受时间缩放影响的帧间隔。</param>
		private void UpdateBlur(float deltaTime)
		{
			if (m_blurDuration <= 0f || m_capturingBlur || Time.frameCount == m_blurStartFrame) return;
			m_blurProgress = Mathf.Min(1f, m_blurProgress + deltaTime / m_blurDuration);
			m_blurMat.SetFloat(sr_blurProgress, m_blurProgress);
			if (m_blurProgress < 1f) return;

			m_blurMat.DisableKeyword(UICaptureConst.FADE_KEYWORD);
			m_blurDuration = 0f;
		}

		/// <summary>
		/// 退出时归还所有纹理，并释放离屏相机、背板、材质和资源句柄。
		/// </summary>
		private void ReleaseBlur()
		{
			if (m_blurStage != null) m_blurStage.afterUpdate -= OnBlurStageUpdated;
			m_blurStage = null;
			m_barrier.Cancel();
			m_loadShaderTask?.TrySetResult();
			m_loadShaderTask = null;
			m_capturingBlur  = false;
			HideBlur();
			m_blurImg?.Dispose();
			m_blurImg = null;

			foreach (var frame in m_blurFrames) frame.Release();
			m_blurFrames.Clear();
			UICapture.Release();

			if (m_blurMat) UnityEngine.Object.Destroy(m_blurMat);
			m_blurMat = null;
			if (m_blurShaderHandle == null) return;

			m_blurShaderHandle.Release();
			m_blurShaderHandle = null;
			ModuleManager.GetModule<AssetModule>()?.UnloadAsset(BlurShaderPath);
		}
	}
}
