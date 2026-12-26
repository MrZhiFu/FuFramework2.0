using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// ReSharper disable once CheckNamespace
namespace AOT.Framework.Rendering
{
	/// <summary>
	/// 仅在模糊窗口申请截屏的帧向舞台相机插入颜色拷贝。
	/// </summary>
	public sealed class UIBlurCaptureFeature : ScriptableRendererFeature
	{
		/// <summary>
		/// 复用同一个拷贝通道。
		/// </summary>
		private CapturePass m_pass;

		/// <summary>
		/// FairyGUI 使用透明队列，等其绘制完成再截屏。
		/// </summary>
		public override void Create()
		{
			m_pass = new CapturePass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
		}

		/// <summary>
		/// 没有请求的帧不占用渲染通道。
		/// </summary>
		/// <param name="renderer">舞台相机渲染器。</param>
		/// <param name="renderingData">本帧渲染参数。</param>
		public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
		{
			if (UICapture.IsPending(renderingData.cameraData.camera))
				renderer.EnqueuePass(m_pass);
		}

		/// <summary>
		/// 将主场景与此前所有 UI 的合成颜色降采样一次。
		/// </summary>
		private sealed class CapturePass : ScriptableRenderPass
		{
			/// <summary>
			/// 通知渲染器本通道切换到了独立目标，后续通道需要重新绑定。
			/// </summary>
			/// <param name="cmd">相机准备命令。</param>
			/// <param name="renderingData">渲染参数。</param>
			public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
			{
				ConfigureTarget(UICapture.Target);
			}

			/// <summary>
			/// 在帧内读取相机栈共享的颜色目标，不采样缺少透明 UI 的不透明贴图。
			/// </summary>
			/// <param name="context">渲染上下文。</param>
			/// <param name="renderingData">渲染参数。</param>
			public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
			{
				var source = renderingData.cameraData.renderer.cameraColorTargetHandle;
				if (source?.rt == null || !UICapture.IsPending(renderingData.cameraData.camera)) return;

				var command = CommandBufferPool.Get(UICaptureConst.SAMPLE_NAME);
				try
				{
					Blitter.BlitCameraTexture(command, source, UICapture.Target, bilinear: true);
					context.ExecuteCommandBuffer(command);
					UICapture.Complete();
				}
				finally
				{
					CommandBufferPool.Release(command);
				}
			}
		}
	}
}
