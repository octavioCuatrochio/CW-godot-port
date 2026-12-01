using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using JsonFx.Json;
using CW.Port;
using CW.UI;

namespace LeagueSystem;

internal static class ServerLeagueSystem
{
	public static Action<int> PlayerListChangedCallback;

	public static bool Enabled = false;

	private static int RestartTime = 120;

	private static LeagueData _data = new LeagueData();

	private static Timer _restartTimer = new Timer();

	private static Dictionary<int, int> _playerToID = new Dictionary<int, int>();

	private static readonly Dictionary<int, bool> DataListeners = new Dictionary<int, bool>();

	private static float _dataRefreshTime;

	public static List<PlayerJsonData> Players => _data._jsonData.players;

	public static int PlayersCount => _data.PlayersCount;

	public static float TimeTilNewDataRefresh => Godot.Mathf.Clamp(Peer.RepeatRegisterEverySeconds - (CW.Port.GameTime.time - _dataRefreshTime), 0f, Peer.RepeatRegisterEverySeconds);

	public static string MatchID => _data.MatchID;

	public static void AddPlayerStats(string uid, Stats stats)
	{
		_data.AddUserStats(uid, stats);
	}

	public static void AddWinPoints(int usecPoints, int bearPoints)
	{
		_data.AddWinPoints(usecPoints, bearPoints);
	}

	public static void Connect(int ID)
	{
		_data.Connect(ID);
		PlayerListChangedCallback(-1);
	}

	public static void OnLeave(int ID)
	{
		_data.OnLeave(ID);
		SendLeaver(ID);
	}

	public static int Team(int ID)
	{
		return _data.Team(ID);
	}

	public static bool AllPlayersReady()
	{
		return _data.AllPlayersReady();
	}

	public static void OnDisconnect(int player)
	{
		if (_playerToID.TryGetValue(player, out var value))
		{
			_data.OnDisconnect(value);
			SendLeaver(value);
		}
	}

	private static void SendLeaver(int userId)
	{
		if (string.IsNullOrEmpty(_data.MatchID))
		{
			CW.Port.Log.Error("trying to send leaver on match with no id! " + Environment.StackTrace);
			return;
		}
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary.Add("match_id", _data.MatchID);
		dictionary.Add("user_id", userId);
		dictionary.Add("disconnect_time", CW.Port.GameTime.time);
		Dictionary<string, object> value = dictionary;
		string data = JsonWriter.Serialize(value);
		HtmlLayer.SendCompressed("adm.php?q=ladder/server/leave", data);
		PlayerListChangedCallback(userId);
	}

	public static bool CanConnect(int ID)
	{
		bool flag = _data.CanConnect(ID);
		Debug(ID + " Can Connect = " + flag + " " + Peer.ServerGame.MatchState);
		return flag;
	}

	public static void SaveAtMatchEnd()
	{
		Debug("Match end");
		try
		{
			string text = JsonWriter.Serialize(_data.GetSaveData());
		}
		catch (Exception message)
		{
			CW.Port.Log.Error(message);
		}
	}

	public static void Register(Dictionary<string, object> dict)
	{
		if (!string.IsNullOrEmpty(_data.MatchID))
		{
			JSON.ReadWrite(dict, "match_id", ref _data.MatchID, isWrite: true);
		}
	}

	public static bool IsDataRefreshedFor(int listenerUid)
	{
		if (!DataListeners.ContainsKey(listenerUid))
		{
			DataListeners.Add(listenerUid, value: false);
		}
		bool result = DataListeners[listenerUid];
		DataListeners[listenerUid] = false;
		return result;
	}

	private static void OnResponceRegister(string text, string url)
	{
		if (!string.IsNullOrEmpty(text))
		{
			try
			{
				int playersCount = PlayersCount;
				if (!string.IsNullOrEmpty(text))
				{
					_data.FromJSON(text);
				}
				_dataRefreshTime = CW.Port.GameTime.time;
				foreach (int item in DataListeners.Keys.ToList())
				{
					DataListeners[item] = true;
				}
				foreach (PlayerJsonData player in _data._jsonData.players)
				{
					Debug("OnResponceRegister players: " + player.uid);
				}
				if (!string.IsNullOrEmpty(_data.MatchID) && Peer.ServerGame.MatchState == MatchState.stoped)
				{
					Peer.ServerGame.DelayedMatchStart(CVars.LeagueLoadMapTimeout);
				}
				bool flag = _data._jsonData.CancelledPlayers != null && _data._jsonData.CancelledPlayers.Length > 0;
				if (flag)
				{
					RemovePlayersFromListByUid(_data._jsonData.CancelledPlayers);
				}
				if (flag || playersCount != PlayersCount)
				{
					PlayerListChangedCallback(-1);
				}
			}
			catch (Exception ex)
			{
				Debug("url = " + url + "\n" + ex);
			}
		}
		if (!string.IsNullOrEmpty(_data.MatchID))
		{
			RestartMatchCheck();
		}
	}

	private static void RemovePlayersFromListByUid(string[] uids)
	{
		List<int> list = new List<int>(uids.Count());
		int i;
		for (i = 0; i < Players.Count; i++)
		{
			list.AddRange(from uid in uids
				where Players[i].uid == uid
				select i);
		}
		foreach (int item in list)
		{
			Players.RemoveAt(item);
		}
	}

	private static void OnResponceMatchEnd(string text, string url)
	{
		try
		{
			RemoteMatchenddData data = JsonReader.Deserialize<RemoteMatchenddData>(text);
			_data.AddRemoteData(data);
		}
		catch (Exception ob)
		{
			Debug(ob);
		}
		Peer.ServerGame.MatchEndLeague(GetMatchData());
	}

	private static void OnFailedMachEnd(Exception e, string url)
	{
		Peer.ServerGame.MatchEndLeague(GetMatchData());
	}

	private static void Debug(object ob)
	{
		CW.Port.Log.Info("LeagueSystem --> " + ob);
	}

	private static void RestartMatchCheck()
	{
		if (_data.NeedRestart())
		{
			if (!_restartTimer.IsStarted)
			{
				_restartTimer.Start();
			}
		}
		else
		{
			_restartTimer.Stop();
		}
		if (_restartTimer.Time > (float)RestartTime && _data != null && _data.NeedRestart())
		{
			_restartTimer.Stop();
			Debug("Need to restart = true");
			Peer.ServerGame.RoundEnd();
			Peer.ServerGame.MatchEnd();
		}
	}

	public static string GetMatchData()
	{
		return _data.ToJSON();
	}

	public static void Clear()
	{
		_playerToID.Clear();
		_restartTimer.Stop();
		Debug("Clear");
		_data = new LeagueData();
	}

	public static async CW.Port.Routine ServerLogic()
	{
		while (string.IsNullOrEmpty(_data.MatchID))
		{
			await CW.Port.Wait.Seconds(1f);
		}
		while (Peer.ServerGame.ServerNetPlayers.Count < _data.PlayersCount)
		{
			await CW.Port.Wait.Seconds(1f);
		}
	}
}
