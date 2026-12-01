using System.Collections.Generic;

namespace LeagueSystem;

internal class RemoteMatchenddData
{
	public int result;

	public Dictionary<string, RemoteMatchendPlayerData> data = new Dictionary<string, RemoteMatchendPlayerData>();
}
