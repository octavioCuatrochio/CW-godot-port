using System.Collections.Generic;

namespace LeagueSystem;

internal class PlayerData
{
	public PlayerStatus Status;

	public int Team;

	public int UserID;

	public float DisconnectTime;

	public bool Leaver => Status == PlayerStatus.leaver;

	public void Read(Dictionary<string, object> data)
	{
		JSON.ReadWrite(data, "team", ref Team, isWrite: false);
		JSON.ReadWrite(data, "uid", ref UserID, isWrite: false);
		int obj = (int)Status;
		JSON.ReadWrite(data, "status", ref obj, isWrite: true);
		Status = (PlayerStatus)obj;
		JSON.ReadWrite(data, "disconnectTime", ref DisconnectTime, isWrite: false);
	}

	public void Write(Dictionary<string, object> data)
	{
		JSON.ReadWrite(data, "team", ref Team, isWrite: true);
		JSON.ReadWrite(data, "uid", ref UserID, isWrite: true);
		int obj = (int)Status;
		JSON.ReadWrite(data, "status", ref obj, isWrite: true);
		JSON.ReadWrite(data, "disconnectTime", ref DisconnectTime, isWrite: true);
	}
}
