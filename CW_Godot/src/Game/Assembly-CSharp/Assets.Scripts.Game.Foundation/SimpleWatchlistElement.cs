using System.Collections.Generic;

namespace Assets.Scripts.Game.Foundation;

internal class SimpleWatchlistElement : Convertible
{
	public int UserId;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, string.Empty, ref UserId, isWrite);
	}
}
