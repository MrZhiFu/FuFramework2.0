using System;
using ProtoBuf;
using System.Collections.Generic;
using Hotfix.Framework.Network;

namespace Hotfix.Game.LocalData
{
	/// <summary>
	/// 玩家存档
	/// </summary>
	[ProtoContract]
	public sealed class PlayerSave
	{
		/// <summary>
		/// 角色 ID
		/// </summary>
		[ProtoMember(1)]
		public long RoleId { get; set; }

		/// <summary>
		/// 角色名
		/// </summary>
		[ProtoMember(2)]
		public string Name { get; set; }

		/// <summary>
		/// 等级
		/// </summary>
		[ProtoMember(3)]
		public int Level { get; set; }

		/// <summary>
		/// 金币
		/// </summary>
		[ProtoMember(4)]
		public long Gold { get; set; }

		/// <summary>
		/// 背包存档（跨文件组合）
		/// </summary>
		[ProtoMember(5)]
		public InventorySave Inventory { get; set; }

	}

}
