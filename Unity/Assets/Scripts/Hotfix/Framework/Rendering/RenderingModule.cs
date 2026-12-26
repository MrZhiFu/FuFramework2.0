using System.Collections.Generic;
using AOT.Framework.Rendering;
using Hotfix.Framework.Core;
using UnityEngine.SceneManagement;
using UnityScene = UnityEngine.SceneManagement.Scene;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Rendering
{
	/// <summary>
	/// 按加载顺序维护业务场景的渲染设置，卸载上层场景恢复下层。
	/// </summary>
	public sealed class RenderingModule : ModuleBase
	{
		/// <summary>
		/// 用场景实例区分重复加载的同名场景，最后一项控制相机。
		/// </summary>
		private readonly List<(UnityScene scene, SceneRenderProfile profile)> m_scenes = new();

		/// <summary>
		/// 设备当前实际使用的画质。
		/// </summary>
		public ERenderQuality Quality => RenderService.Quality;

		/// <summary>
		/// 动态切换画质后，已显示的场景立即使用新的设置。
		/// </summary>
		/// <param name="quality">指定档位或恢复自动分级。</param>
		public void SetQuality(ERenderQuality quality)
		{
			if (IsAlive) RenderService.SetQuality(quality);
		}

		/// <summary>
		/// 热重启后按场景实例重建列表。
		/// </summary>
		protected internal override void OnInit()
		{
			m_scenes.Clear();
			RenderService.SetQuality(ERenderQuality.Auto);
			for (var i = 0; i < SceneManager.sceneCount; i++)
				OnSceneLoaded(SceneManager.GetSceneAt(i), LoadSceneMode.Additive);

			SceneManager.sceneLoaded   += OnSceneLoaded;
			SceneManager.sceneUnloaded += OnSceneUnloaded;
		}

		/// <summary>
		/// 启动场景只负责界面，首个业务场景加载后才绘制场景物体。
		/// </summary>
		/// <param name="scene">刚加载的场景。</param>
		/// <param name="_">加载方式不影响场景参数选择。</param>
		private void OnSceneLoaded(UnityScene scene, LoadSceneMode _)
		{
			if (scene.buildIndex == 0 || !scene.isLoaded) return;
			for (var i = 0; i < m_scenes.Count; i++)
			{
				if (m_scenes[i].scene == scene) return;
			}

			var profile = RenderService.GetSceneProfile(scene.path);
			m_scenes.Add((scene, profile));
			RenderService.ApplyScene(profile);
		}

		/// <summary>
		/// 移除旧实例时不覆盖较晚加载的场景设置。
		/// </summary>
		/// <param name="scene">刚卸载的场景。</param>
		private void OnSceneUnloaded(UnityScene scene)
		{
			for (var i = m_scenes.Count - 1; i >= 0; i--)
			{
				if (m_scenes[i].scene != scene) continue;
				m_scenes.RemoveAt(i);
				if (i == m_scenes.Count) RenderService.ApplyScene(i > 0 ? m_scenes[i - 1].profile : null);
				return;
			}
		}

		/// <summary>
		/// 取消场景监听，回到启动界面的渲染状态。
		/// </summary>
		protected internal override void OnDispose()
		{
			SceneManager.sceneLoaded   -= OnSceneLoaded;
			SceneManager.sceneUnloaded -= OnSceneUnloaded;
			m_scenes.Clear();
			RenderService.ApplyScene(null);
			RenderService.SetSceneOccluded(false);
		}
	}
}
