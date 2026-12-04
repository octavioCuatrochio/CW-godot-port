using System;
using System.Collections.Generic;
using JsonFx.Json;
using LeagueGUI;
using LeagueSystem;
using CW.Port;
using CW.UI;

internal class ClientLeagueSystem : MonoBehaviour
{
	private class ConnectionInfo
	{
		public string IP = string.Empty;

		public int Port = 27000;

		public ConnectionInfo(string ip, int port)
		{
			IP = ip;
			Port = port;
		}
	}

	public delegate void LegueAction();

	public static int PlayersInQueue = 0;

	public static int PlayersInMatches = 0;

	public static int PlayersTotal = 0;

	public static int PlayersExpected = 0;

	public static bool IsLeagueGame = false;

	public static string Map = string.Empty;

	public static string Mode = string.Empty;

	private static float _timeout = 30f;

	private static float _time = 0f;

	private static bool _inQueue = false;

	private float _heartBeatTimeot = 10f;

	private float _heartBeatTime;

	private static bool _inAction = false;

	private static Timer _testTimer = new Timer();

	private bool _emulate;

	private DoOnce _loadMapDo = new DoOnce();

	private static DoOnce _readyGameDo = new DoOnce();

	private static MatchJsonData _jsonMatchData = new MatchJsonData();

	public static LegueAction OnSendRequest = () =>
	{
	};

	public static LegueAction OnCancelRequest = () =>
	{
	};

	public static LegueAction OnReadyGame = () =>
	{
	};

	public static LegueAction OnMapLoding = () =>
	{
	};

	public static LegueAction OnWaitingPlayers = () =>
	{
	};

	public static LegueAction OnMatchStating = () =>
	{
	};

	public static LegueAction OnJoinGame = () =>
	{
	};

	public static LegueAction OnMatchEnd = () =>
	{
	};

	public static LegueAction OnCanelGame = () =>
	{
	};

	private static ConnectionInfo _connectTo = null;

	private static DoOnce[] debugEvents = new DoOnce[15];

	public static List<PlayerJsonData> ListWaitingPlayers => _jsonMatchData.players;

	public static MatchJsonData MatchEndData => _jsonMatchData;

	public static event Action SetMatchDataEvent;

	private static void OnRequestSuccess(string text, string url)
	{
		if (OnSendRequest != null)
		{
			OnSendRequest();
		}
		_time = CW.Port.GameTime.time + _timeout;
		_inQueue = true;
	}

	private static void OnRequestFailed(Exception e, string url)
	{
		_inQueue = false;
	}

	private static void OnCancelRequestSuccess(string text, string url)
	{
		if (OnCancelRequest != null)
		{
			OnCancelRequest();
		}
		_time = 0f;
		_inQueue = false;
	}

	public static void SendRequest()
	{
		for (int i = 0; i < debugEvents.Length; i++)
		{
			debugEvents[i] = new DoOnce();
		}
		_readyGameDo.Clear();
		_testTimer.Start();
		HtmlLayer.RequestCompressed("adm.php?q=ladder/join", OnRequestSuccess, OnRequestFailed, string.Empty, string.Empty);
	}

	public static void CancelRequest()
	{
		for (int i = 0; i < debugEvents.Length; i++)
		{
			debugEvents[i] = new DoOnce();
		}
		_testTimer.Stop();
		SendCancelRequest();
		_connectTo = null;
	}

	public static void SendCancelRequest()
	{
		HtmlLayer.RequestCompressed("adm.php?q=ladder/exit", OnCancelRequestSuccess, null, string.Empty, string.Empty);
	}

	private static void Stop()
	{
		_time = 0f;
	}

	public static void SetMatchData(string json)
	{
		_jsonMatchData = JsonReader.Deserialize<MatchJsonData>(json);
		if (SetMatchDataEvent != null)
		{
			SetMatchDataEvent();
		}
	}

	public static void CancelGame()
	{
		if (OnCanelGame != null)
		{
			OnCanelGame();
		}
	}

	public static void MatchStarting()
	{
		if (OnMatchStating != null)
		{
			OnMatchStating();
		}
		SingletoneForm<Loader>.Instance.IsGameLoadedAndClicked = true;
		SpectactorGUI.I.timeFirstSpawn = (CW.Port.GameTime.realtimeSinceStartup) + 0.3f;
		EventFactory.Call("HideInterface");
		EventFactory.Call("HideTeamChoose", 0.5f);
		SpectactorGUI.I.teamChoosing = false;
		LeagueWindow.I.Enabled = false;
		if (Main.IsTacticalConquest)
		{
			SpectactorGUI.I.spawnWindow.SelectDefaultPoint(Main.LocalPlayer.IsBear);
			SpectactorGUI.I.spawnWindow.Enabled = true;
		}
	}

	public static void MatchEnd(string json)
	{
		_jsonMatchData = JsonReader.Deserialize<MatchJsonData>(json);
		LeagueWindow.I.Enabled = true;
		EventFactory.Call("ShowInterface");
		if (OnMatchEnd != null)
		{
			OnMatchEnd();
		}
	}

	private void SendHeartBeat()
	{
		HtmlLayer.RequestCompressed("adm.php?q=ladder/heartbeat", OnHeartBeatSuccess, OnHeartBeatFailed, string.Empty, string.Empty);
	}

	private void OnHeartBeatSuccess(string text, string url)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		_inAction = false;
		_time = CW.Port.GameTime.time + _timeout;
		try
		{
			Dictionary<string, object> dictionary = (Dictionary<string, object>)JsonReader.Deserialize(text);
			if (dictionary.ContainsKey("result"))
			{
				switch ((int)dictionary["result"])
				{
				case 1:
					Stop();
					OnCancelRequest();
					EventFactory.Call("ShowPopup", new Popup(WindowsID.SearchGamesGUI, string.Empty, Language.NoSeats, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
					break;
				case 0:
					ParseHeartbeatResponse(dictionary);
					break;
				}
			}
		}
		catch (Exception innerException)
		{
			Stop();
			CW.Port.Log.Error(new Exception(url + "\n" + text, innerException));
		}
	}

	private void ParseHeartbeatResponse(Dictionary<string, object> data)
	{
		if (data.TryGetValue("stats", out var value))
		{
			Dictionary<string, object> dictionary = (Dictionary<string, object>)value;
			if (dictionary.TryGetValue("queued", out var value2))
			{
				PlayersInQueue = (int)value2;
			}
			if (dictionary.TryGetValue("matched", out var value3))
			{
				PlayersInMatches = (int)value3;
			}
		}
		if (data.TryGetValue("status", out var value4))
		{
			Dictionary<string, object> dictionary2 = (Dictionary<string, object>)value4;
			if (dictionary2.TryGetValue("players_total", out var value5))
			{
				PlayersTotal = (int)value5;
			}
			if (dictionary2.TryGetValue("players_expected", out var value6))
			{
				PlayersExpected = (int)value6;
			}
			if (_readyGameDo.Do() && OnReadyGame != null)
			{
				OnReadyGame();
			}
		}
		if (data.TryGetValue("map_index", out var value7))
		{
			Map = ((Maps)(int)value7).ToString().ToUpper();
		}
		if (data.TryGetValue("mode", out var value8))
		{
			switch ((int)value8)
			{
			case 1:
				Mode = SpanishText.Active ? "ELIM. POR EQUIPOS" : Language.TEHeader;   // Spanish: the full name does not fit the league's mode label
				break;
			case 2:
				Mode = SpanishText.Active ? "DESIG. DE OBJETIVO" : Language.TDSHeader;   // Spanish: the full name does not fit the league's mode label
				break;
			case 3:
				Mode = SpanishText.Active ? "CONQUISTA TÁCTICA" : Language.TCHeader;   // Spanish: the full name does not fit the league's mode label
				break;
			}
		}
		int num = 0;
		if (data.TryGetValue("port", out var value9))
		{
			num = (int)value9;
		}
		string text = string.Empty;
		if (data.TryGetValue("ip", out value9))
		{
			text = (string)value9;
		}
		if (!string.IsNullOrEmpty(text) && num > 0)
		{
			Stop();
			_connectTo = new ConnectionInfo(text, num);
			JoinGame();
		}
	}

	private void OnHeartBeatFailed(Exception e, string url)
	{
		_inAction = false;
	}

	public static void MapLoading()
	{
		if (OnMapLoding != null)
		{
			OnMapLoding();
		}
	}

	public static void WaitPlayers()
	{
		if (OnWaitingPlayers != null)
		{
			OnWaitingPlayers();
		}
	}

	public static void JoinGame()
	{
		if (_connectTo != null)
		{
			Peer.JoinGame(_connectTo.IP, _connectTo.Port, league: true);
		}
	}

	private void Update()
	{
		if (_time > CW.Port.GameTime.time && _heartBeatTime < CW.Port.GameTime.time && !_inAction)
		{
			_heartBeatTime = CW.Port.GameTime.time + _heartBeatTimeot;
			_inAction = true;
			SendHeartBeat();
		}
		if (_emulate)
		{
			if (_testTimer.Time > 3f && debugEvents[0].Do())
			{
				CW.Port.Log.Info("OnSendRequest");
				OnSendRequest();
			}
			if (_testTimer.Time > 5f && debugEvents[1].Do())
			{
				CW.Port.Log.Info("OnCancelRequest");
				OnCancelRequest();
			}
			if (_testTimer.Time > 8f && debugEvents[2].Do())
			{
				CW.Port.Log.Info("OnSendRequest");
				OnSendRequest();
			}
			if (_testTimer.Time > 12f && debugEvents[4].Do())
			{
				CW.Port.Log.Info("OnReadyGame");
				OnReadyGame();
			}
			if (_testTimer.Time > 15f && debugEvents[5].Do())
			{
				CW.Port.Log.Info("OnMapLoding");
				OnMapLoding();
			}
			if (_testTimer.Time > 18f && debugEvents[6].Do())
			{
				CW.Port.Log.Info("OnWaitingPlayers");
				OnWaitingPlayers();
			}
			if (_testTimer.Time > 21f && debugEvents[7].Do())
			{
				CW.Port.Log.Info("OnMatchStating");
				OnMatchStating();
			}
			if (_testTimer.Time > 24f && debugEvents[8].Do())
			{
				CW.Port.Log.Info("OnMatchEnd");
				OnMatchEnd();
			}
			if (_testTimer.Time > 27f && debugEvents[9].Do())
			{
				CW.Port.Log.Info("OnCanelGame");
				OnCanelGame();
			}
		}
	}
}
