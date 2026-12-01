using System.Collections.Generic;

public static class RarityColors
{
	public static Dictionary<string, object> Colors;

	public static void Initialize(string json)
	{
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(json, string.Empty);
		Colors = new Dictionary<string, object>(dictionary);
	}
}
