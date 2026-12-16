using FairyGUI;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Guide
{
	/// <summary>
	/// FairyGUI 组件路径查找工具：/ 分段，数字段按组件索引（GList 先滚动到可见）。
	/// </summary>
	public static class GuiPathFinder
	{
		/// <summary>
		/// 把路径字符串按 / 拆成分段数组；空路径返回 null。
		/// </summary>
		/// <param name="path">组件路径，按 / 分段。</param>
		/// <returns>分段数组；路径为空返回 null。</returns>
		public static string[] ParsePath(string path)
		{
			if (string.IsNullOrEmpty(path)) return null;
			return path.Split('/');
		}

		/// <summary>
		/// 从根组件按路径查找子对象；路径不存在返回 null。
		/// 示例：list_default/0/btn_collect。
		/// </summary>
		/// <param name="root">查找起点的根组件。</param>
		/// <param name="path">组件路径，按 / 分段，纯数字段按子对象索引。</param>
		/// <returns>找到的子对象；任意一段缺失返回 null。</returns>
		public static GObject Find(GComponent root, string path)
		{
			return Find(root, ParsePath(path));
		}

		/// <summary>
		/// 用预先解析好的路径分段查找子对象（避免每帧 Split 产生垃圾）。
		/// </summary>
		/// <param name="root">查找起点的根组件。</param>
		/// <param name="segments">已按 / 拆好的路径分段。</param>
		/// <returns>找到的子对象；路径为空或任意一段缺失返回 null。</returns>
		public static GObject Find(GComponent root, string[] segments)
		{
			if (root == null || segments == null || segments.Length == 0) return null;
			GObject current = root;
			for (var i = 0; i < segments.Length; i++)
			{
				if (current is not GComponent comp) return null;
				var segment = segments[i];
				if (int.TryParse(segment, out var index))
				{
					if (index < 0 || index >= comp.numChildren) return null;
					if (comp is GList list)
					{
						if (index >= list.numItems) return null;
						list.ScrollToView(index);
					}
					current = comp.GetChildAt(index);
				}
				else
				{
					current = comp.GetChild(segment);
				}
				if (current == null) return null;
			}
			return current;
		}
	}
}
