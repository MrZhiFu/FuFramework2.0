using System;
using ProtoBuf;
using System.Collections.Generic;
using Hotfix.Framework.Network;

namespace Hotfix.Game.LocalData
{
	/// <summary>
	/// 音效存档
	/// </summary>
	[ProtoContract]
	public sealed class SoundSave
	{
		/// <summary>
		/// 音效组设置
		/// </summary>
		[ProtoMember(1)]
		public List<SoundGroupSetting> Groups { get; set; } = new List<SoundGroupSetting>();

	}

	/// <summary>
	/// 音效组设置
	/// </summary>
	[ProtoContract]
	public sealed class SoundGroupSetting
	{
		/// <summary>
		/// 音效组 ID
		/// </summary>
		[ProtoMember(1)]
		public int GroupId { get; set; }

		/// <summary>
		/// 音量
		/// </summary>
		[ProtoMember(2)]
		public float Volume { get; set; }

		/// <summary>
		/// 是否静音
		/// </summary>
		[ProtoMember(3)]
		public bool Mute { get; set; }

	}

}
