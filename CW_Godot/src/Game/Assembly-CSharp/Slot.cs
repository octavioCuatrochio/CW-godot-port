using System;
using System.Collections.Generic;

[Serializable]
internal class Slot
{
	private List<int> groups = new List<int>();

	public bool HaveSlot => groups.Count != 0;

	public Slot()
	{
		for (int i = 1; i <= 30; i++)
		{
			groups.Add(i);
		}
	}

	public int Spawn()
	{
		int result = groups[0];
		groups.RemoveAt(0);
		return result;
	}

	public void Despawn(int group)
	{
		groups.Add(group);
	}
}
