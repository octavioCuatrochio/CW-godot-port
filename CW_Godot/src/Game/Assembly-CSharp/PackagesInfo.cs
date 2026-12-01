using System.Collections.Generic;

internal class PackagesInfo
{
	public List<Packages> package = new List<Packages>();

	public PackagesInfo()
	{
	}

	public PackagesInfo(Dictionary<string, object>[] dict, int setIndex)
	{
		package.Clear();
		for (int i = 0; i < dict.Length; i++)
		{
			if (setIndex == (int)dict[i]["set"])
			{
				package.Add(new Packages(dict[i], i));
			}
		}
	}

	public static int GetSize(Dictionary<string, object>[] dict)
	{
		List<int> list = new List<int>();
		for (int i = 0; i < dict.Length; i++)
		{
			if (!list.Contains((int)dict[i]["set"]))
			{
				list.Add((int)dict[i]["set"]);
			}
		}
		return list.Count;
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
	}
}
