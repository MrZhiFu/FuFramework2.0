using System;
using ProtoBuf;
using System.Collections.Generic;
using Hotfix.Framework.Network;

namespace Hotfix.Game.LocalData
{
	/// <summary>
	/// 红点已读存档
	/// </summary>
	[ProtoContract]
	public sealed class RedDotSave
	{
		/// <summary>
		/// 已读枚举值列表
		/// </summary>
		[ProtoMember(1)]
		public List<int> ReadKeys { get; set; } = new List<int>();

	}

}
