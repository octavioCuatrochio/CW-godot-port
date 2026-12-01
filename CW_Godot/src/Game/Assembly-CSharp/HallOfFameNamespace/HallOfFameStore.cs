using System.Collections.Generic;

namespace HallOfFameNamespace;

internal class HallOfFameStore
{
	private List<List<HallOfFameUnit>> storage = new List<List<HallOfFameUnit>>();

	private List<int> year = new List<int>();

	private List<int> month = new List<int>();

	public void Add(List<HallOfFameUnit> units, int y, int m)
	{
	}

	public List<HallOfFameUnit> GetStore(int y, int m)
	{
		for (int i = 0; i < year.Count; i++)
		{
			if (year[i] == y && month[i] == m)
			{
				return storage[i];
			}
		}
		return null;
	}

	public bool InStorage(int y, int m)
	{
		for (int i = 0; i < year.Count; i++)
		{
			if (year[i] == y && month[i] == m)
			{
				return true;
			}
		}
		return false;
	}
}
