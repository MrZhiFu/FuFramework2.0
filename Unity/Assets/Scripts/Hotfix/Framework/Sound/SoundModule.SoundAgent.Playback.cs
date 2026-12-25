using System;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace Hotfix.Framework.Sound
{
	public partial class SoundModule
	{
		/// <summary>
		/// 播放控制与暂停状态。
		/// </summary>
		public sealed partial class SoundAgent : MonoBehaviour
		{
			/// <summary>
			/// 当前声音的播放阶段。
			/// </summary>
			private enum EPlaybackState
			{
				/// <summary>
				/// 空闲。
				/// </summary>
				Idle,

				/// <summary>
				/// 已受理，等待首次播放。
				/// </summary>
				Pending,

				/// <summary>
				/// 已开始播放。
				/// </summary>
				Playing,

				/// <summary>
				/// 已请求暂停，包含暂停前的淡出。
				/// </summary>
				Paused,

				/// <summary>
				/// 正在淡出，结束后释放声音。
				/// </summary>
				Stopping
			}

			/// <summary>
			/// 当前播放阶段。
			/// </summary>
			private EPlaybackState m_playbackState;

			/// <summary>
			/// 当前声音的手动暂停请求。
			/// </summary>
			private bool m_isManuallyPaused;

			/// <summary>
			/// 应用暂停状态，切换声音时保留。
			/// </summary>
			private bool m_isAppPause;

			/// <summary>
			/// 下一次首播或恢复时使用的淡入时长。
			/// </summary>
			private float m_fadeInSeconds;

			/// <summary>
			/// 播放目标音量，不受渐变中间值影响。
			/// </summary>
			private float m_targetVolume;

			/// <summary>
			/// 正常播放完成的回调。
			/// </summary>
			private Action m_onPlayEnd;

			/// <summary>
			/// 暂停和待播期间仍占用代理，自然播完后允许复用。
			/// </summary>
			internal bool IsOccupied => m_playbackState is EPlaybackState.Pending or EPlaybackState.Paused or EPlaybackState.Stopping || IsPlaying;

			/// <summary>
			/// 播放声音，应用暂停时仅记录首播参数。
			/// </summary>
			/// <param name="assetPath">声音资源路径。</param>
			/// <param name="fadeInSeconds">声音淡入时间，以秒为单位。</param>
			/// <param name="onPlayEnd">正常播放完成回调。</param>
			public void Play(string assetPath, float fadeInSeconds, Action onPlayEnd = null)
			{
				CancelFade();
				SoundAssetPath     = assetPath;
				m_onPlayEnd        = onPlayEnd;
				m_fadeInSeconds    = fadeInSeconds;
				m_targetVolume     = m_audioSource.volume;
				m_isManuallyPaused = false;
				m_playbackState    = EPlaybackState.Pending;

				TryStartPlayback();
			}

			/// <summary>
			/// 首播和续播共用暂停检查，续播保留原采样位置。
			/// </summary>
			private void TryStartPlayback()
			{
				if (m_isAppPause || m_isManuallyPaused) return;
				if (m_playbackState != EPlaybackState.Pending && m_playbackState != EPlaybackState.Paused) return;

				CancelFade();
				m_audioSource.volume = m_fadeInSeconds > 0f ? 0f : m_targetVolume;
				if (m_playbackState == EPlaybackState.Pending)
					m_audioSource.Play();
				else
					m_audioSource.UnPause();

				m_playbackState = EPlaybackState.Playing;
				if (m_fadeInSeconds > 0f)
				{
					FadeInAsync(m_targetVolume, m_fadeInSeconds, BeginFade()).Forget();
					m_fadeInSeconds = 0f;
				}
			}

			/// <summary>
			/// 停止声音。未发声的代理直接释放。
			/// </summary>
			/// <param name="fadeOutSeconds">淡出秒数。</param>
			public void Stop(float fadeOutSeconds)
			{
				if (fadeOutSeconds > 0f && m_playbackState == EPlaybackState.Playing && IsPlaying && gameObject.activeInHierarchy)
				{
					m_playbackState = EPlaybackState.Stopping;
					FadeOutThenStopAsync(fadeOutSeconds, BeginFade()).Forget();
					return;
				}

				m_audioSource.Stop();
				Reset();
			}

			/// <summary>
			/// 手动暂停当前声音。
			/// </summary>
			/// <param name="fadeOutSeconds">淡出秒数。</param>
			public void Pause(float fadeOutSeconds)
			{
				if (!IsOccupied || m_isManuallyPaused || m_playbackState == EPlaybackState.Stopping) return;

				m_isManuallyPaused = true;
				if (m_playbackState != EPlaybackState.Playing) return;

				m_playbackState = EPlaybackState.Paused;
				if (fadeOutSeconds > 0f && gameObject.activeInHierarchy)
				{
					FadeOutThenPauseAsync(fadeOutSeconds, BeginFade()).Forget();
					return;
				}

				CancelFade();
				m_audioSource.Pause();
			}

			/// <summary>
			/// 解除手动暂停，待播声音沿用首播参数。
			/// </summary>
			/// <param name="fadeInSeconds">续播淡入秒数。</param>
			public void Resume(float fadeInSeconds)
			{
				if (!m_isManuallyPaused) return;

				m_isManuallyPaused = false;
				if (m_playbackState == EPlaybackState.Paused) m_fadeInSeconds = fadeInSeconds;

				TryStartPlayback();
			}

			/// <summary>
			/// 切后台时立即结束停止淡出，或将正在播放和淡出暂停的声音挂起。
			/// </summary>
			/// <param name="paused">应用是否暂停。</param>
			internal void SetApplicationPaused(bool paused)
			{
				if (m_isAppPause == paused) return;

				m_isAppPause = paused;
				if (!paused)
				{
					TryStartPlayback();
					return;
				}

				if (m_playbackState == EPlaybackState.Stopping)
				{
					Stop(0f);
					return;
				}

				if (m_playbackState != EPlaybackState.Playing && m_playbackState != EPlaybackState.Paused) return;

				CancelFade();
				m_playbackState = EPlaybackState.Paused;
				m_audioSource.Pause();
			}

			/// <summary>
			/// 释放当前声音的控制状态，保留代理所在应用的暂停状态。
			/// </summary>
			private void ResetPlayback()
			{
				CancelFade();
				m_playbackState    = EPlaybackState.Idle;
				m_isManuallyPaused = false;
				m_fadeInSeconds    = 0f;
				m_onPlayEnd        = null;
			}
		}
	}
}
