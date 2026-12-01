using System;
using System.Collections.Generic;

namespace LeagueSystem;

[Serializable]
internal class MatchJsonData
{
	public int result;

	public string match_id = string.Empty;

	public string ip = string.Empty;

	public int port;

	public int bear_points;

	public int usec_points;

	public List<PlayerJsonData> players = new List<PlayerJsonData>();

	public string[] CancelledPlayers;

	public void SetRemoteData(RemoteMatchenddData data)
	{
		if (data.data == null)
		{
			return;
		}
		foreach (PlayerJsonData player in players)
		{
			if (data.data.TryGetValue(player.uid, out var value))
			{
				player.SetRemoteData(value);
			}
		}
	}

	public void AddUserStats(string uid, Stats stats)
	{
		for (int i = 0; i < players.Count; i++)
		{
			if (players[i].uid == uid)
			{
				players[i].SetPlayerStats(stats);
				break;
			}
		}
	}
}
