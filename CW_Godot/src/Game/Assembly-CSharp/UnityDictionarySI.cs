using System;
using System.Collections.Generic;

[Serializable]
internal class UnityDictionarySI
{
	private List<string> keys = new List<string>();

	private List<int> values = new List<int>();

	public string this[int i]
	{
		get
		{
			if (i >= keys.Count)
			{
				return string.Empty;
			}
			return keys[i];
		}
	}

	public int this[string key]
	{
		get
		{
			if (keys.IndexOf(key) != -1)
			{
				return values[keys.IndexOf(key)];
			}
			return -13;
		}
		set
		{
			if (keys.IndexOf(key) == -1)
			{
				keys.Add(key);
				values.Add(value);
			}
			else
			{
				values[keys.IndexOf(key)] = value;
			}
		}
	}

	public int Count => keys.Count;

	public bool ContainsKey(string key)
	{
		return keys.IndexOf(key) != -1;
	}

	public void Clear()
	{
		keys.Clear();
		values.Clear();
	}
}
