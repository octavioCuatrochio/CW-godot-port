using System.Collections.Generic;

internal class MasteringSuitsInfo
{
	private static readonly MasteringSuitsInfo _instance = new MasteringSuitsInfo();

	public Dictionary<int, Suit> Suits;

	public static MasteringSuitsInfo Instance => _instance;

	private MasteringSuitsInfo()
	{
	}

	public void Initialize(string json)
	{
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(json, string.Empty);
		Suits = new Dictionary<int, Suit>();
		foreach (KeyValuePair<string, object> item in dictionary)
		{
			int num = int.Parse(item.Key);
			Suits.Add(num, new Suit(num, (Dictionary<string, object>)item.Value));
		}
	}
}
