using System;
using ProtoBuf;
using System.Collections.Generic;
using Hotfix.Framework.Network;

namespace Hotfix.Game.LocalData
{
	/// <summary>
	/// 新手引导进度存档
	/// </summary>
	[ProtoContract]
	public sealed class GuideSave
	{
		/// <summary>
		/// 已完成的引导组 Id 列表
		/// </summary>
		[ProtoMember(1)]
		public List<int> CompletedGuideIds { get; set; } = new List<int>();

		/// <summary>
		/// 已完成的步骤 Id 列表
		/// </summary>
		[ProtoMember(2)]
		public List<int> FinishedSteps { get; set; } = new List<int>();

	}

}
