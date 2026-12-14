using System;
using ProtoBuf;
using System.Collections.Generic;
using Hotfix.Framework.Network;

namespace Hotfix.Game.LocalData
{
	/// <summary>
	/// 背包存档
	/// </summary>
	[ProtoContract]
	public sealed class InventorySave
	{
		/// <summary>
		/// 物品列表
		/// </summary>
		[ProtoMember(1)]
		public List<ItemSave> Items { get; set; } = new List<ItemSave>();

		/// <summary>
		/// 容量
		/// </summary>
		[ProtoMember(2)]
		public int Capacity { get; set; }

	}

	/// <summary>
	/// 物品
	/// </summary>
	[ProtoContract]
	public sealed class ItemSave
	{
		/// <summary>
		/// 物品 ID
		/// </summary>
		[ProtoMember(1)]
		public int ItemId { get; set; }

		/// <summary>
		/// 数量
		/// </summary>
		[ProtoMember(2)]
		public int Count { get; set; }

		/// <summary>
		/// 等级
		/// </summary>
		[ProtoMember(3)]
		public int Level { get; set; }

	}

}
