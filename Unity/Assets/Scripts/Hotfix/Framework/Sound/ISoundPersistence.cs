using System;
using System.Threading;
using Cysharp.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Sound
{
	/// <summary>
	/// 音效设置持久化抽象。
	/// </summary>
	public interface ISoundPersistence : IDisposable
	{
		/// <summary>
		/// 读取音效组音量。
		/// </summary>
		/// <param name="groupId">音效组 ID。</param>
		/// <param name="defaultValue">未保存时返回的默认音量。</param>
		/// <returns>音效组音量。</returns>
		float GetVolume(int groupId, float defaultValue);

		/// <summary>
		/// 设置音效组音量。
		/// </summary>
		/// <param name="groupId">音效组 ID。</param>
		/// <param name="value">音量。</param>
		void SetVolume(int groupId, float value);

		/// <summary>
		/// 读取音效组静音状态。
		/// </summary>
		/// <param name="groupId">音效组 ID。</param>
		/// <param name="defaultValue">未保存时返回的默认静音状态。</param>
		/// <returns>是否静音。</returns>
		bool GetMute(int groupId, bool defaultValue);

		/// <summary>
		/// 设置音效组静音状态。
		/// </summary>
		/// <param name="groupId">音效组 ID。</param>
		/// <param name="value">是否静音。</param>
		void SetMute(int groupId, bool value);

		/// <summary>
		/// 立即异步落盘。
		/// </summary>
		/// <param name="token">取消令牌。</param>
		/// <returns>落盘任务。</returns>
		UniTask FlushAsync(CancellationToken token);
	}
}
