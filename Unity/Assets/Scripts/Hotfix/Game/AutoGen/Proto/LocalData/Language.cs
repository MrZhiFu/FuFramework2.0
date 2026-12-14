using System;
using ProtoBuf;
using System.Collections.Generic;
using Hotfix.Framework.Network;

namespace Hotfix.Game.LocalData
{
	/// <summary>
	/// 语言存档
	/// </summary>
	[ProtoContract]
	public sealed class LanguageSave
	{
		/// <summary>
		/// 当前语言标识
		/// </summary>
		[ProtoMember(1)]
		public string Language { get; set; }

	}

}
