using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.ObjectPool
{
	/// <summary>
	/// 对象池的销毁顺序筛选分部：按销毁顺序比较与最大堆部分选择算法。
	/// </summary>
	public sealed partial class ObjectPool<T> : ObjectPoolBase where T : ObjectBase
	{
		/// <summary>
		/// 销毁顺序比较（入参是候选集合中的<b>下标</b>，不是对象本身）。
		/// 优先级升序，优先级相同时最后使用时间升序，两者都相同时下标升序——
		/// 下标即“候选集合中的先后次序”，把它作为最终决胜键后该比较构成<b>全序</b>，
		/// 于是“按此全序取前 count 个”与“按(优先级升序,最后使用时间升序)稳定排序后取前 count 个”完全一致，
		/// 并列项的取舍也有了确定答案（靠前者胜出）。
		/// </summary>
		/// <param name="candidates">候选对象集合。</param>
		/// <param name="lhsIndex">左侧下标。</param>
		/// <param name="rhsIndex">右侧下标。</param>
		/// <returns>比较结果，负值表示左侧更先销毁。</returns>
		private static int CompareDisposeOrder(List<T> candidates, int lhsIndex, int rhsIndex)
		{
			var lhs = candidates[lhsIndex];
			var rhs = candidates[rhsIndex];

			var priorityCmp = lhs.Priority.CompareTo(rhs.Priority);
			if (priorityCmp != 0) return priorityCmp;

			var lastUseTimeCmp = lhs.LastUseTime.CompareTo(rhs.LastUseTime);
			return lastUseTimeCmp != 0 ? lastUseTimeCmp : lhsIndex.CompareTo(rhsIndex);
		}

		/// <summary>
		/// 按销毁顺序选出候选集合中最靠前的 count 个对象，追加到 results 末尾（升序，与稳定排序取前 count 个一致）。
		/// 采用大小为 count 的最大堆做单遍部分选择：时间 O(n·log count)、空间 O(count)，
		/// 避免“只需丢弃少量对象”时对大池做一次 O(n·log n) 全量排序（典型场景：超容量 1 个）。
		/// 堆内只存候选下标，比较用 CompareDisposeOrder（含下标决胜键的全序），
		/// 故选中集合与顺序都与“稳定排序取前 count 个”逐位一致，并列项同样确定（不依赖排序实现的不稳定性）。
		/// </summary>
		/// <param name="candidates">候选对象集合（只读，不修改）。</param>
		/// <param name="count">要选取的数量（须为正且小于候选数）。</param>
		/// <param name="results">结果列表，选中的对象按升序追加到其末尾。</param>
		private void SelectSmallestByDisposeOrder(List<T> candidates, int count, List<T> results)
		{
			var heap = m_cachedSelectHeapIndices;
			heap.Clear();
			try
			{
				for (var i = 0; i < candidates.Count; i++)
				{
					// 防御自定义筛选器返回 null 元素（下标无法代表 null 位置）
					if (candidates[i] == null) continue;

					if (heap.Count < count)
					{
						heap.Add(i);
						SiftUpMaxHeap(candidates, heap, heap.Count - 1);
						continue;
					}

					// 堆已满：仅当候选严格靠前于堆顶（保留集合中的最靠后者）时才替换，等值按全序本就不会相等
					if (CompareDisposeOrder(candidates, i, heap[0]) >= 0) continue;

					heap[0] = i;
					SiftDownMaxHeap(candidates, heap, 0);
				}

				// 依次弹出堆顶得到降序，故先按降序追加、再就地反转，得到升序（与稳定排序的前 count 个顺序一致）
				var baseIndex = results.Count;
				while (heap.Count > 0)
				{
					results.Add(candidates[heap[0]]);

					var last = heap.Count - 1;
					heap[0] = heap[last];
					heap.RemoveAt(last);
					if (heap.Count > 0) SiftDownMaxHeap(candidates, heap, 0);
				}

				var left  = baseIndex;
				var right = results.Count - 1;
				while (left < right)
				{
					var tmp        = results[left];
					results[left]  = results[right];
					results[right] = tmp;
					left++;
					right--;
				}
			}
			finally
			{
				heap.Clear();
			}
		}

		/// <summary>
		/// 最大堆上浮：堆顶为“按销毁顺序最靠后”的候选（优先级最高 / 最后使用时间最晚 / 并列时下标最大）。
		/// </summary>
		/// <param name="candidates">候选对象集合。</param>
		/// <param name="heap">堆（存放候选下标）。</param>
		/// <param name="index">待上浮的堆内下标。</param>
		private static void SiftUpMaxHeap(List<T> candidates, List<int> heap, int index)
		{
			while (index > 0)
			{
				var parent = (index - 1) >> 1;
				if (CompareDisposeOrder(candidates, heap[parent], heap[index]) >= 0) return;

				var tmp      = heap[parent];
				heap[parent] = heap[index];
				heap[index]  = tmp;
				index        = parent;
			}
		}

		/// <summary>
		/// 最大堆下沉：维持堆顶为“按销毁顺序最靠后”的候选。
		/// </summary>
		/// <param name="candidates">候选对象集合。</param>
		/// <param name="heap">堆（存放候选下标）。</param>
		/// <param name="index">待下沉的堆内下标。</param>
		private static void SiftDownMaxHeap(List<T> candidates, List<int> heap, int index)
		{
			var count = heap.Count;
			while (true)
			{
				var left = (index << 1) + 1;
				if (left >= count) return;

				var largest = left;
				var right   = left + 1;
				if (right < count && CompareDisposeOrder(candidates, heap[right], heap[left]) > 0) largest = right;

				if (CompareDisposeOrder(candidates, heap[index], heap[largest]) >= 0) return;

				var tmp       = heap[index];
				heap[index]   = heap[largest];
				heap[largest] = tmp;
				index         = largest;
			}
		}
	}
}
