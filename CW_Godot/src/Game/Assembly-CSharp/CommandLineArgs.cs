using System;
using System.Collections.Generic;

[Serializable]
internal class CommandLineArgs
{
	private Dictionary<string, string> dict = new Dictionary<string, string>();

	private string _cmdline = string.Empty;

	public string CmdLine => _cmdline;

	public CommandLineArgs()
	{
	}

	public CommandLineArgs(string text)
	{
		_cmdline = text;
		string[] array = text.Split(' ', '\n');
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].Contains("--"))
			{
				string[] array2 = array[i].Split('=');
				if (array2.Length == 2)
				{
					dict.Add(array2[0].Replace(" ", string.Empty).Replace("\n", string.Empty), array2[1].Replace(" ", string.Empty).Replace("\n", string.Empty));
				}
				else
				{
					dict.Add(array2[0].Replace(" ", string.Empty).Replace("\n", string.Empty), string.Empty);
				}
			}
		}
	}

	public bool HasValue(string key)
	{
		return dict.ContainsKey(key);
	}

	public string TryGetValue(string key)
	{
		string value = string.Empty;
		dict.TryGetValue(key, out value);
		return value;
	}
}
