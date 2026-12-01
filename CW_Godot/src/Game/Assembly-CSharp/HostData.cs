using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class HostData : Convertible
{
	private string comment;

	private int connectedPlayers;

	private string gameName;

	private string gameType;

	private string guid;

	public string ip = string.Empty;

	private int playerLimit;

	public int port = 27015;

	private bool useNat;

	public int Port
	{
		get
		{
			return port;
		}
		set
		{
			port = value;
		}
	}

	public string Ip => ip;

	public string GUID => guid;

	public HostData()
	{
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "comment", ref comment, isWrite);
		JSON.ReadWrite(dict, "connectedPlayers", ref connectedPlayers, isWrite);
		JSON.ReadWrite(dict, "gameName", ref gameName, isWrite);
		JSON.ReadWrite(dict, "gameType", ref gameType, isWrite);
		JSON.ReadWrite(dict, "guid", ref guid, isWrite);
		JSON.ReadWrite(dict, "playerLimit", ref playerLimit, isWrite);
		JSON.ReadWrite(dict, "useNat", ref useNat, isWrite);
	}
}
