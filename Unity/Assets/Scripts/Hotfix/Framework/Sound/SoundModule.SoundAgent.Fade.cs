using System;
using System.Threading;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace Hotfix.Framework.Sound
{
	public partial class SoundModule
	{
		public sealed partial class SoundAgent : MonoBehaviour
		{
			/// <summary>
			/// 取消在途音量渐变（若有）并释放其取消源。
			/// </summary>
			private void CancelFade()
			{
				if (m_fadeCts == null) return;

				m_fadeCts.Cancel();
				m_fadeCts.Dispose();
				m_fadeCts = null;
			}

			/// <summary>
			/// 开始一次新的音量渐变：先取消上一次在途渐变，再为其建立独立的取消源。
			/// </summary>
			/// <returns>本次渐变的取消令牌。</returns>
			private CancellationToken BeginFade()
			{
				CancelFade();
				m_fadeCts = new CancellationTokenSource();
				return m_fadeCts.Token;
			}

			/// <summary>
			/// 音量渐变本体：每帧补一档（与原 WaitForEndOfFrame 的节奏一致）。
			/// 被取消时抛 OperationCanceledException，由调用方决定是否改变播放状态。
			/// </summary>
			/// <param name="audioSource">目标音源。</param>
			/// <param name="volume">目标音量。</param>
			/// <param name="duration">渐变时长（秒）。</param>
			/// <param name="token">本次渐变的取消令牌。</param>
			private async UniTask FadeToVolumeAsync(AudioSource audioSource, float volume, float duration, CancellationToken token)
			{
				var time           = 0f;
				var originalVolume = audioSource.volume;
				while (time < duration)
				{
					time               += UnityEngine.Time.deltaTime;
					audioSource.volume =  Mathf.Lerp(originalVolume, volume, time / duration);
					await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate, token);
				}

				audioSource.volume = volume;
			}

			/// <summary>
			/// 播放/恢复时的渐入：被取消则静默结束（由新的渐变/停止/重置接管音量）。
			/// </summary>
			/// <param name="volume">目标音量。</param>
			/// <param name="duration">渐变时长（秒）。</param>
			/// <param name="token">本次渐变的取消令牌。</param>
			private async UniTaskVoid FadeInAsync(float volume, float duration, CancellationToken token)
			{
				try
				{
					await FadeToVolumeAsync(m_audioSource, volume, duration, token);
				}
				catch (OperationCanceledException)
				{
					// 预期路径：被新的渐变/停止/暂停/重置/销毁打断，不做善后
				}
			}

			/// <summary>
			/// 停止时的渐出：淡出完成后停止播放并释放资源句柄；被取消则不改变播放状态。
			/// </summary>
			/// <param name="fadeOutSeconds">淡出时长（秒）。</param>
			/// <param name="token">本次渐变的取消令牌。</param>
			private async UniTaskVoid FadeOutThenStopAsync(float fadeOutSeconds, CancellationToken token)
			{
				try
				{
					await FadeToVolumeAsync(m_audioSource, 0f, fadeOutSeconds, token);
				}
				catch (OperationCanceledException)
				{
					return;
				}

				m_audioSource.Stop();
				Reset(); // 淡出完成后释放资源句柄
			}

			/// <summary>
			/// 暂停时的渐出：淡出完成后暂停；被取消则不改变播放状态。
			/// </summary>
			/// <param name="fadeOutSeconds">淡出时长（秒）。</param>
			/// <param name="token">本次渐变的取消令牌。</param>
			private async UniTaskVoid FadeOutThenPauseAsync(float fadeOutSeconds, CancellationToken token)
			{
				try
				{
					await FadeToVolumeAsync(m_audioSource, 0f, fadeOutSeconds, token);
				}
				catch (OperationCanceledException)
				{
					return;
				}

				m_audioSource.Pause();
			}

			/// <summary>
			/// 组件销毁时取消在途渐变：原协程随对象销毁自动中止，改写为 UniTask 后需显式取消，
			/// 否则续体会在已销毁的 AudioSource 上继续访问。
			/// </summary>
			private void OnDestroy() => CancelFade();
		}
	}
}
