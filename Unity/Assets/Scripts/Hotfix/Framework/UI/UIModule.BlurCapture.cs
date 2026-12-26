using System;
using System.Threading;
using AOT.Framework.Core.Log;
using AOT.Framework.Rendering;
using Cysharp.Threading.Tasks;
using FairyGUI;
using Hotfix.Framework.Config;
using UnityEngine;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.UI
{
	/// <summary>
	/// 捕获、生成及恢复窗口的冻结图，所有临时纹理由窗口归还到 Unity 纹理池。
	/// </summary>
	public sealed partial class UIModule
	{
		/// <summary>
		/// 复用降采样各级的引用槽，计算完成后不保留纹理。
		/// </summary>
		private readonly RenderTexture[] m_blurPyramid = new RenderTexture[BLUR_WINDOW_LEVELS];

		/// <summary>
		/// 同一窗口每次打开使用独立的序号，原色图用于叠层截屏和渐入。
		/// </summary>
		private sealed class BlurFrame
		{
			/// <summary>
			/// 所属窗口本次打开的序号。
			/// </summary>
			public int SerialId { get; }

			/// <summary>
			/// 背板跟随的界面组。
			/// </summary>
			public EUILayer Layer { get; }

			/// <summary>
			/// 弹窗及以上层级使用更强的背景模糊。
			/// </summary>
			public bool IsWindow => Layer >= EUILayer.Window;

			/// <summary>
			/// 记录生成当前缓存时实际使用的降采样级数。
			/// </summary>
			public int Levels { get; set; }

			/// <summary>
			/// 所有权是否已从开窗任务移交给显示列表。
			/// </summary>
			public bool Attached { get; set; }

			/// <summary>
			/// 截屏原图。
			/// </summary>
			public RenderTexture Original { get; private set; }

			/// <summary>
			/// 离屏计算出的模糊图。
			/// </summary>
			public RenderTexture Blurred { get; private set; }

			/// <summary>
			/// 切到后台时纹理可能丢失，即使宽高仍然有效。
			/// </summary>
			public bool IsValid => Original && Blurred && Original.IsCreated() && Blurred.IsCreated();

			/// <summary>
			/// 截屏前的原始像素尺寸，避免降采样抹去奇数像素后误判宽高比。
			/// </summary>
			private Vector2Int m_screenSize;

			/// <summary>
			/// 判断分辨率变化后是否需要更新缓存。
			/// </summary>
			public bool MatchesScreen => m_screenSize.x == Screen.width && m_screenSize.y == Screen.height;

			/// <summary>
			/// 仅相同比例的画面可以直接缩放复用。
			/// </summary>
			public bool MatchesAspect => (long)m_screenSize.x * Screen.height == (long)m_screenSize.y * Screen.width;

			/// <summary>
			/// 建立本次开窗独占的背景记录。
			/// </summary>
			/// <param name="serialId">窗口序号。</param>
			/// <param name="layer">背板所属层级。</param>
			public BlurFrame(int serialId, EUILayer layer)
			{
				SerialId = serialId;
				Layer    = layer;
			}

			/// <summary>
			/// 仅重新绘制 UI 时需要模板附件，从相机颜色拷贝时不需要。
			/// </summary>
			/// <param name="drawUI">是否需要相机重新绘制 UI。</param>
			public void Allocate(bool drawUI)
			{
				m_screenSize = new Vector2Int(Screen.width, Screen.height);
				var width  = m_screenSize.x / BLUR_DOWNSAMPLE;
				var height = m_screenSize.y / BLUR_DOWNSAMPLE;
				Original   = Rent(width, height, drawUI ? BLUR_STENCIL_DEPTH : 0);
				Blurred    = Rent(width, height, 0);
			}

			/// <summary>
			/// 从 Unity 纹理池取固定尺寸的双线性纹理，钳制边缘以免采到屏幕另一侧。
			/// </summary>
			/// <param name="width">目标宽度。</param>
			/// <param name="height">目标高度。</param>
			/// <param name="depth">深度缓冲位数。</param>
			/// <returns>由调用方负责归还的临时纹理。</returns>
			public static RenderTexture Rent(int width, int height, int depth)
			{
				var texture = RenderTexture.GetTemporary(width, height, depth, RenderTextureFormat.ARGB32);
				texture.filterMode = FilterMode.Bilinear;
				texture.wrapMode   = TextureWrapMode.Clamp;
				return texture;
			}

			/// <summary>
			/// 归还已申请的原图与模糊图，包括只完成一半的申请。
			/// </summary>
			public void Release()
			{
				if (Original) RenderTexture.ReleaseTemporary(Original);
				if (Blurred) RenderTexture.ReleaseTemporary(Blurred);
				Original = null;
				Blurred  = null;
			}
		}

		/// <summary>
		/// 在窗口上屏之前生成一张冻结图。失败时只放弃本次模糊。
		/// </summary>
		/// <param name="serialId">当前开窗序号。</param>
		/// <param name="layer">即将打开的窗口层级。</param>
		/// <param name="token">启动开窗时取得的模块令牌。</param>
		/// <returns>已捕获或待成为栈顶时重建的背景，失败或被取消时为空。</returns>
		private async UniTask<BlurFrame> OnWinOpeningAsync(int serialId, EUILayer layer, CancellationToken token)
		{
			await m_loadShaderTask.Task;
			if (!m_blurMat || token.IsCancellationRequested || Screen.width < BLUR_DOWNSAMPLE || Screen.height < BLUR_DOWNSAMPLE) return null;

			while (m_capturingBlur)
			{
				if (IsLoadingAborted(serialId)) return null;
				if (await UniTask.NextFrame(cancellationToken: token).SuppressCancellationThrow()) return null;
			}

			if (IsLoadingAborted(serialId)) return null;

			var frame    = new BlurFrame(serialId, layer);
			var previous = TopBlur;
			// 被高层挡住时先登记窗口，等真正露出再取景，防止将高层窗口烘入低层。
			if (previous != null && (previous.Layer > layer || !previous.IsValid || !previous.MatchesAspect || !m_blurImg.visible))
				return frame;

			m_capturingBlur = true;
			try
			{
				frame.Allocate(previous != null);
				var captured = previous != null
					? CaptureStack(frame)
					: await UICapture.CaptureAsync(StageCamera.main, frame.Original, (int)layer, token);

				// 前景不能随主屏颜色一起冻结。只在本次请求仍有效时改为带模板缓冲的独立取景。
				if (!captured && previous == null && TopBlur == null && !token.IsCancellationRequested && !IsLoadingAborted(serialId))
				{
					frame.Release();
					frame.Allocate(true);
					captured = UICapture.CaptureScreen(frame.Original, (int)layer);
				}

				if (captured && !token.IsCancellationRequested && !IsLoadingAborted(serialId) && previous == TopBlur)
				{
					BakeBlur(frame);
					return frame;
				}

				if (!captured) FuLogger.LogWarning("舞台相机未完成截屏，本次窗口跳过背景模糊。");
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested) { }
			catch (Exception e)
			{
				FuLogger.LogWarning($"生成背景模糊失败：{e.Message}");
			}
			finally
			{
				if (token == Token) m_capturingBlur = false;
			}

			frame.Release();
			return null;
		}

		/// <summary>
		/// 离屏绘制时临时切回原色，避免上层再次模糊和压暗下层背景。
		/// </summary>
		/// <param name="frame">目标窗口的层级和原色纹理。</param>
		/// <returns>离屏相机是否成功完成绘制。</returns>
		private bool CaptureStack(BlurFrame frame)
		{
			try
			{
				SetBlurProgress(0f);
				return UICapture.CaptureUI(StageCamera.main, frame.Original, (int)frame.Layer);
			}
			finally
			{
				SetBlurProgress(m_blurProgress);
			}
		}

		/// <summary>
		/// 取得原图后做一次 Dual Kawase 模糊，切换画质后从下一次生成背景开始生效。
		/// </summary>
		/// <param name="frame">本次冻结图。</param>
		private void BakeBlur(BlurFrame frame)
		{
			var levels   = frame.IsWindow && RenderService.Quality != ERenderQuality.Low ? BLUR_WINDOW_LEVELS : BLUR_NORMAL_LEVELS;
			var previous = RenderTexture.active;
			try
			{
				var source = frame.Original;
				for (var i = 0; i < levels; i++)
				{
					var width  = Mathf.Max(1, source.width / BLUR_DOWNSAMPLE);
					var height = Mathf.Max(1, source.height / BLUR_DOWNSAMPLE);
					m_blurPyramid[i] = BlurFrame.Rent(width, height, 0);
					Graphics.Blit(source, m_blurPyramid[i], m_blurMat, BLUR_DOWN_PASS);
					source = m_blurPyramid[i];
				}

				// 升采样回填上一层已经读完的纹理，保留原图用于渐入和叠层取景。
				m_blurMat.SetFloat(sr_blurSaturation, 1f);
				for (var i = levels - 1; i > 0; i--)
				{
					Graphics.Blit(m_blurPyramid[i], m_blurPyramid[i - 1], m_blurMat, BLUR_UP_PASS);
				}

				m_blurMat.SetFloat(sr_blurSaturation, BLUR_SATURATION);
				Graphics.Blit(m_blurPyramid[0], frame.Blurred, m_blurMat, BLUR_UP_PASS);
				frame.Levels = levels;
			}
			finally
			{
				RenderTexture.active = previous;
				for (var i = 0; i < levels; i++)
				{
					if (m_blurPyramid[i]) RenderTexture.ReleaseTemporary(m_blurPyramid[i]);
					m_blurPyramid[i] = null;
				}
			}
		}

		/// <summary>
		/// 等舞台更新布局和排序后再取景，避免分辨率改变时拍到上一帧的布局。
		/// </summary>
		private void OnBlurStageUpdated()
		{
			if (TopBlur == null) return;

			m_blurStageFrame = Time.frameCount;
			RestoreBlurIfNeeded();
		}

		/// <summary>
		/// 只在栈顶画面失效时同步恢复，保证窗口与背板在同一帧内重现。
		/// </summary>
		private void RestoreBlurIfNeeded()
		{
			var previous = TopBlur;
			if (previous == null || m_capturingBlur || (previous.IsValid && previous.MatchesScreen)) return;
			if (Token.IsCancellationRequested || Screen.width < BLUR_DOWNSAMPLE || Screen.height < BLUR_DOWNSAMPLE) return;

			// 被同组窗口临时盖住时保留登记，揭开后才租纹理并补拍。
			var win = GetGroup(previous.Layer)?.Get(previous.SerialId);
			if (win == null)
			{
				RemoveBlur(previous.SerialId);
				return;
			}
			if (!win.Visible) return;

			m_capturingBlur = true;
			var frame = new BlurFrame(previous.SerialId, previous.Layer);
			try
			{
				if (!RestoreOriginal(win, previous, frame))
				{
					FuLogger.LogWarning("补拍背景失败，本次窗口跳过背景模糊。");
					return;
				}
				if (previous != TopBlur || Token.IsCancellationRequested) return;

				BakeBlur(frame);
				m_blurFrames[m_blurFrames.Count - 1] = frame;
				frame.Attached = true;
				previous.Release();
				ShowBlur(0f);
			}
			catch (Exception e)
			{
				FuLogger.LogWarning($"恢复背景失败，重新绘制场景：{e.Message}");
			}
			finally
			{
				try
				{
					if (!frame.Attached) frame.Release();
					if (previous == TopBlur) RemoveBlur(previous.SerialId);
					// 临时隐藏和重新挂回背板后刷新一次排序。ForceUpdate 不派发 afterUpdate。
					if (m_blurStage is { isDisposed: false }) m_blurStage.ForceUpdate();
				}
				finally
				{
					m_capturingBlur = false;
				}
			}
		}

		/// <summary>
		/// 等比缩放可复用原图。取景比例改变、原图缺失或缓存失效时重新捕获场景与下层 UI。
		/// </summary>
		/// <param name="win">当前已可见的栈顶窗口。</param>
		/// <param name="previous">原有画面。</param>
		/// <param name="frame">待接管新纹理的窗口记录。</param>
		/// <returns>新原图是否准备完成。</returns>
		private bool RestoreOriginal(WinBase win, BlurFrame previous, BlurFrame frame)
		{
			var reuse = previous.Original && previous.Original.IsCreated() && previous.MatchesAspect;
			frame.Allocate(!reuse);
			if (reuse)
			{
				var active = RenderTexture.active;
				try
				{
					Graphics.Blit(previous.Original, frame.Original);
					return true;
				}
				finally
				{
					RenderTexture.active = active;
				}
			}

			try
			{
				HideBlur();
				win.WinUI.visible = false;
				return UICapture.CaptureScreen(frame.Original, (int)frame.Layer);
			}
			finally
			{
				if (win.SerialId == previous.SerialId && Has(previous.SerialId) && win.WinUI is { isDisposed: false })
					win.WinUI.visible = true;
			}
		}
	}
}
