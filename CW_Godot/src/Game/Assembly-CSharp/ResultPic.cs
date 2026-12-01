using System;
using System.Collections.Generic;

[Serializable]
internal class ResultPic : Convertible
{
	public string name;

	public int priority;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
	}
}
