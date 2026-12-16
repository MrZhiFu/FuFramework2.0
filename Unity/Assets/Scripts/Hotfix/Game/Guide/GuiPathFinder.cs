using FairyGUI;

// ReSharper disable once CheckNamespace
namespace Hotfix.Game.Guide
{
	/// <summary>FairyGUI 组件路径查找工具：/ 分段，数字段按组件索引（GList 先滚动到可见）。</summary>
	public static class GuiPathFinder
	{
		/// <summary>
		/// 从根组件按路径查找子对象；路径不存在返回 null。
		/// 示例：list_default/0/btn_collect。
		/// </summary>
		public static GObject Find(GComponent root, string path)
		{
			if (root == null || string.IsNullOrEmpty(path)) return null;
			var segments = path.Split('/');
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
