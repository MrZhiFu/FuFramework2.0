using Hotfix.Framework.Config;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Sound
{
	/// <summary>
	/// 声音组配置（框架侧契约）：由 Game 层从配置表映射后经 <see cref="ISoundConfigProvider"/> 提供。
	/// </summary>
	public interface ISoundGroupConfig
	{
		/// <summary>
		/// 声音组标识（同时用作组名与持久化键）。
		/// </summary>
		ESoundGroup Id { get; }

		/// <summary>
		/// 默认是否静音。
		/// </summary>
		bool Mute { get; }

		/// <summary>
		/// 默认音量。
		/// </summary>
		float Volume { get; }

		/// <summary>
		/// 声音代理数量。
		/// </summary>
		int AgentCount { get; }

		/// <summary>
		/// 是否允许被同优先级声音替换。
		/// </summary>
		bool AllowBeReplacedBySamePriority { get; }
	}
}
