using System;

[Serializable]
internal class KillGUIState
{
	public bool kill;

	public Weapons killMethod;

	public int playerRank;

	public string playerName = "name";

	public string playerNameColor = "#ffffff";

	public string killMethodName = "name";

	public string clanTag = string.Empty;

	public bool wtask;
}
