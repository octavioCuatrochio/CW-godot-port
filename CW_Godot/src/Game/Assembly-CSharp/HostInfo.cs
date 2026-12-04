using System;
using System.Collections;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class HostInfo : HostData, Convertible
{
	private string _name = "New Game";

	/// LegacyServers.Protocol on this port's own servers, empty on the original ones (and on a port server speaking RakNet)
	private string _proto = string.Empty;

	public string Proto => _proto;

	public bool IsLegacy => CW.Port.LegacyServers.IsLegacyProto(_proto);

	private string _debug = string.Empty;

	private float _currentTime;

	private bool _ranked = true;

	private bool _hardcore;

	private bool _hidden;

	private bool _forceNat;

	private bool _password;

	private bool _skipInQuickGame;

	private bool _testVip;

	private int _friendsCount;

	private int _playerCount;

	private int _spectactorCount;

	private int _loadPlayerCount;

	private int _maxPlayers = 30;

	private int _minLevel;

	private int _maxLevel = 70;

	private int _mapIndex;

	private IEnumerator _etr;

	private GameMode _gameMode = GameMode.dontKnow;

	private Realms _platform = Realms.WrongRealm;

	private List<string> _ipList = new List<string>();

	public List<string> FriendsList = new List<string>();

	public PingSample ping;

	public string ExternalIp = string.Empty;

	public bool IsProtected => _platform == Realms.Standalone;

	public int RealPing { get; private set; }

	public bool SkipInQuickGame
	{
		get
		{
			return _skipInQuickGame;
		}
		set
		{
			_skipInQuickGame = value;
		}
	}

	public bool TestVip
	{
		get
		{
			return _testVip;
		}
		set
		{
			_testVip = value;
		}
	}

	public float ExpCoef
	{
		get
		{
			if (Globals.I.maps.Length <= _mapIndex || _mapIndex < 0)
			{
				return 1f;
			}
			return Globals.I.maps[_mapIndex].GameModes[_gameMode].GetExpCoefByRealm(_platform);
		}
	}

	public string Name
	{
		get
		{
			return _name;
		}
		set
		{
			_name = value;
		}
	}

	public int PlayerCount
	{
		get
		{
			return _playerCount;
		}
		set
		{
			_playerCount = value;
		}
	}

	public int SpectactorCount
	{
		get
		{
			return _spectactorCount;
		}
		set
		{
			_spectactorCount = value;
		}
	}

	public int LoadPlayerCount
	{
		get
		{
			return _loadPlayerCount;
		}
		set
		{
			_loadPlayerCount = value;
		}
	}

	public int ConnectionsCoint => _playerCount + _spectactorCount + _loadPlayerCount;

	public bool IsFullByConnections => ConnectionsCoint >= _maxPlayers;

	public int MaxPlayers
	{
		get
		{
			return _maxPlayers;
		}
		set
		{
			if (value > 30)
			{
				value = 30;
			}
			_maxPlayers = value;
		}
	}

	public bool IsFull => _playerCount >= _maxPlayers;

	public int MinLevel
	{
		get
		{
			return _minLevel;
		}
		set
		{
			_minLevel = value;
		}
	}

	public int MaxLevel
	{
		get
		{
			return _maxLevel;
		}
		set
		{
			_maxLevel = value;
		}
	}

	public int MapIndex
	{
		get
		{
			return _mapIndex;
		}
		set
		{
			_mapIndex = value;
		}
	}

	public string MapName
	{
		get
		{
			return Globals.I.maps[_mapIndex].Name;
		}
		set
		{
			for (int i = 0; i < Globals.I.maps.Length; i++)
			{
				if (Globals.I.maps[i].Name == value)
				{
					_mapIndex = i;
				}
			}
		}
	}

	public GameMode GameMode
	{
		get
		{
			return _gameMode;
		}
		set
		{
			_gameMode = value;
		}
	}

	public bool Ranked
	{
		get
		{
			return _ranked;
		}
		set
		{
			_ranked = value;
		}
	}

	public bool Hardcore
	{
		get
		{
			return _hardcore;
		}
		set
		{
			_hardcore = value;
		}
	}

	public bool Friends => FriendsList.Count > 0;

	public string FriendNick => (FriendsList.Count <= 0) ? string.Empty : FriendsList[0];

	public int FriendsCount => FriendsList.Count;

	public int Ping => ping.Ping;

	public bool ForceNAT
	{
		get
		{
			return _forceNat;
		}
		set
		{
			_forceNat = value;
		}
	}

	public bool IsHidden
	{
		get
		{
			return _hidden;
		}
		set
		{
			_hidden = value;
		}
	}

	public bool PasswordProtected
	{
		get
		{
			return _password;
		}
		set
		{
			_password = value;
		}
	}

	public string Debug
	{
		get
		{
			return _debug;
		}
		set
		{
			_debug = value;
		}
	}

	public new void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "name", ref _name, isWrite);
		JSON.ReadWrite(dict, "playerCount", ref _playerCount, isWrite);
		JSON.ReadWrite(dict, "spectatorCount", ref _spectactorCount, isWrite);
		JSON.ReadWrite(dict, "loadPlayerCount", ref _loadPlayerCount, isWrite);
		JSON.ReadWrite(dict, "maxPlayers", ref _maxPlayers, isWrite);
		JSON.ReadWrite(dict, "minLevel", ref _minLevel, isWrite);
		JSON.ReadWrite(dict, "maxLevel", ref _maxLevel, isWrite);
		JSON.ReadWrite(dict, "mapIndex", ref _mapIndex, isWrite);
		JSON.ReadWriteEnum(dict, "gameMode", ref _gameMode, isWrite);
		JSON.ReadWrite(dict, "ranked", ref _ranked, isWrite);
		JSON.ReadWrite(dict, "hardcore", ref _hardcore, isWrite);
		JSON.ReadWrite(dict, "skip", ref _skipInQuickGame, isWrite);
		JSON.ReadWrite(dict, "testVip", ref _testVip, isWrite);
		JSON.ReadWrite(dict, "hidden", ref _hidden, isWrite);
		JSON.ReadWrite(dict, "forceNAT", ref _forceNat, isWrite);
		JSON.ReadWrite(dict, "password", ref _password, isWrite);
		JSON.ReadWrite(dict, "debug", ref _debug, isWrite);
		JSON.ReadWrite(dict, "ip", ref ip, isWrite);
		JSON.ReadWrite(dict, "port", ref port, isWrite);
		if (isWrite)
		{
			if (!CW.Net.GameNet.Raknet)
			{
				string proto = CW.Port.LegacyServers.Protocol;
				JSON.ReadWrite(dict, "proto", ref proto, isWrite: true);
			}
		}
		else
		{
			JSON.ReadWrite(dict, "proto", ref _proto, isWrite: false);
		}
		if (isWrite)
		{
			int obj = Utility.IntPlatform();
			JSON.ReadWrite(dict, "platform", ref obj, isWrite: true);
		}
		else
		{
			JSON.ReadWriteEnum(dict, "platform", ref _platform, isWrite: false);
		}
		if (!dict.ContainsKey("friends"))
		{
			return;
		}
		foreach (KeyValuePair<string, object> item in (Dictionary<string, object>)dict["friends"])
		{
			FriendsList.Add(item.Value.ToString());
		}
	}

	public bool MyLevelRange(int level, bool isHardcore = false)
	{
		if (level < _minLevel && !isHardcore)
		{
			return false;
		}
		if (level > _maxLevel)
		{
			return false;
		}
		return true;
	}

	public string OnlineInfo()
	{
		Dictionary<string, object> dict = new Dictionary<string, object>();
		Convert(dict, isWrite: true);
		base.Convert(dict, true);
		return ArrayUtility.ToJSON(dict);
	}

	public async CW.Port.Routine GetPing()
	{
		if (this == null)
		{
			await CW.Port.Wait.Frame;
		}
		if (!_ipList.Contains(ip))
		{
			_ipList.Add(ip);
		}
		_etr = _ipList.GetEnumerator();
		while (_etr.MoveNext())
		{
			Ping p = new Ping(ip);
			while (p.isDone)
			{
				await CW.Port.Wait.Frame;
			}
			RealPing = p.time;
			await CW.Port.Wait.EndOfFrame;
		}
		if (_currentTime + 1f < (CW.Port.GameTime.realtimeSinceStartup))
		{
			_etr.Reset();
			_currentTime = (CW.Port.GameTime.realtimeSinceStartup);
		}
	}
}
