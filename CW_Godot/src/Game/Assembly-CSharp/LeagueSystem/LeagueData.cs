using System;
using System.Collections.Generic;
using JsonFx.Json;
using CW.Port;
using CW.UI;

namespace LeagueSystem;

internal class LeagueData
{
	public string MatchID = string.Empty;

	public MatchJsonData _jsonData = new MatchJsonData();

	private Timer _updateReadyTimer = new Timer();

	public int PlayersCount => _jsonData.players.Count;

	public void AddUserStats(string uid, Stats stats)
	{
		_jsonData.AddUserStats(uid, stats);
	}

	public void AddWinPoints(int usecPoints, int bearPoints)
	{
		_jsonData.usec_points = usecPoints;
		_jsonData.bear_points = bearPoints;
	}

	public bool NeedRestart()
	{
		int num = 0;
		int num2 = 0;
		foreach (PlayerJsonData player in _jsonData.players)
		{
			if (player.status == PlayerStatus.connected)
			{
				if (player.team == 1)
				{
					num2++;
				}
				if (player.team == 2)
				{
					num++;
				}
			}
		}
		return num2 == 0 || num == 0;
	}

	public bool AllPlayersReady()
	{
		foreach (PlayerJsonData player in _jsonData.players)
		{
			if (player.status != PlayerStatus.connected)
			{
				return false;
			}
		}
		return _jsonData.players.Count > 0;
	}

	public void OnDisconnect(int ID)
	{
		SetStatus(ID, PlayerStatus.disconnected);
		SetDisconnectTime(ID, CW.Port.GameTime.time);
	}

	public void OnLeave(int ID)
	{
		SetDisconnectTime(ID, CW.Port.GameTime.time);
		SetStatus(ID, PlayerStatus.leaver);
	}

	public void AddRemoteData(RemoteMatchenddData data)
	{
		_jsonData.SetRemoteData(data);
	}

	public bool CanConnect(int ID)
	{
		foreach (PlayerJsonData player in _jsonData.players)
		{
			if (player.uid == ID.ToString())
			{
				return true;
			}
		}
		return false;
	}

	public void Connect(int ID)
	{
		SetStatus(ID, PlayerStatus.connected);
		SetDisconnectTime(ID, 0f);
	}

	public int Team(int ID)
	{
		foreach (PlayerJsonData player in _jsonData.players)
		{
			if (player.uid == ID.ToString())
			{
				return player.team;
			}
		}
		return 0;
	}

	private void SetStatus(int ID, PlayerStatus status)
	{
		foreach (PlayerJsonData player in _jsonData.players)
		{
			if (player.uid == ID.ToString())
			{
				player.status = status;
			}
		}
	}

	public PlayerJsonData GetPlayerData(string uid)
	{
		for (int i = 0; i < _jsonData.players.Count; i++)
		{
			if (_jsonData.players[i].uid == uid)
			{
				return _jsonData.players[i];
			}
		}
		return null;
	}

	private void SetDisconnectTime(int ID, float disconnectTime)
	{
		foreach (PlayerJsonData player in _jsonData.players)
		{
			if (player.uid == ID.ToString())
			{
				player.disconnect_time = disconnectTime;
			}
		}
	}

	public string ToJSON()
	{
		_jsonData.port = Peer.Info.Port;
		_jsonData.ip = Peer.Info.Ip;
		return JsonWriter.Serialize(_jsonData);
	}

	public void FromJSON(string json)
	{
		_jsonData = JsonReader.Deserialize<MatchJsonData>(json);
		if (string.IsNullOrEmpty(MatchID))
		{
			MatchID = _jsonData.match_id;
		}
		else if (MatchID != _jsonData.match_id)
		{
			CW.Port.Log.Error("trying to set wrong match id to match with already existing id!");
		}
	}

	public Dictionary<string, object> GetSaveData()
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary.Add("match_id", MatchID);
		dictionary.Add("ip", Peer.Info.Ip);
		dictionary.Add("port", Peer.Info.Port);
		Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
		foreach (PlayerJsonData player in _jsonData.players)
		{
			Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
			dictionary3.Add("disconnect_time", player.disconnect_time);
			dictionary3.Add("isWinner", player.isWinner);
			try
			{
				foreach (ServerNetPlayer serverNetPlayer in Peer.ServerGame.ServerNetPlayers)
				{
					if (serverNetPlayer.UserID.ToString() == player.uid)
					{
						dictionary3.Add("profile", serverNetPlayer.UserInfo.ToDict(WPAK: true));
						break;
					}
				}
			}
			catch (Exception)
			{
			}
			dictionary2.Add(player.uid, dictionary3);
		}
		dictionary.Add("players", dictionary2);
		return dictionary;
	}
}
