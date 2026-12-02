using System;
using System.Collections.Generic;

namespace CW.Port
{
	/// HOTSPOTS (allocation-free replacements of small LINQ OrderBy/OrderByDescending lists): a stable insertion sort, so
	/// equal keys keep their input order exactly as Enumerable.OrderBy does. Meant for short lists (lights, cameras).
	internal static class StableSort
	{
		internal static void Sort<T>(List<T> list, Comparison<T> cmp)
		{
			for (int i = 1; i < list.Count; i++)
			{
				var x = list[i]; int j = i - 1;
				while (j >= 0 && cmp(list[j], x) > 0) { list[j + 1] = list[j]; j--; }
				list[j + 1] = x;
			}
		}
	}
}
