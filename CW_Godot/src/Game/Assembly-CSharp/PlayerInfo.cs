using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

[Serializable]
internal class PlayerInfo : cwNetworkSerializable, Convertible, ReusableClass<PlayerInfo>
{
	private ObscuredString _nick = "unknown";

	public string NickColor = "#FFFFFF";

	public string clanTag = string.Empty;

	public bool isHost;

	public ObscuredInt userID = IDUtil.NoID;

	public ObscuredInt playerID = IDUtil.NoID;

	public PlayerType playerType = PlayerType.spectactor;

	public PlayerClass playerClass;

	public int ping;

	public float clientHalfPing;

	public float packetLatency;

	public bool IsSuspected;

	public string Camouflages;

	private ObscuredFloat _health = CVars.g_baseHealthAmount;

	public float armor;

	public int killCount;

	public int deathCount;

	public int level;

	public int points;

	public Buffs buffs = Buffs.none;

	public Buffs temporaryBuff = Buffs.none;

	public int loading;

	public bool dead = true;

	public bool hasMortar;

	public bool hasSonar;

	public bool isModerator;

	public int number = IDUtil.NoID;

	[HideInInspector]
	public bool[] skillsInfos = new bool[0];

	[HideInInspector]
	public bool[] clanSkillsInfos = new bool[0];

	private char cPlayerType;

	private char clevel;

	private char cPing;

	private short sdeathCount;

	private short sKillCount;

	private short sHealth;

	private short sarmor;

	private int cachePoints;

	public float Health
	{
		get
		{
			Assembly callingAssembly = Assembly.GetCallingAssembly();
			if (!callingAssembly.Equals(Assembly.GetExecutingAssembly()))
			{
				CW.Port.Routine.Start(SingletoneComponent<Main>.Instance, SingletoneComponent<Main>.Instance.TakeAndSendScreenshot("gayCheck4", Main.UserInfo.userID));
			}
			return _health;
		}
		set
		{
			_health = value;
		}
	}

	public string Nick
	{
		get
		{
			return _nick;
		}
		set
		{
			_nick = value;
		}
	}

	public override string ToString()
	{
		return string.Concat("Warning!\n UserID: ", userID, " Nick: ", (string)_nick, " Level: ", level);
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		string obj = _nick;
		JSON.ReadWrite(dict, "nick", ref obj, isWrite);
		_nick = obj;
		JSON.ReadWrite(dict, "perk_states", ref NickColor, isWrite);
		if (!NickColor.StartsWith("#"))
		{
			NickColor = "#" + NickColor;
		}
		JSON.ReadWrite(dict, "clanTag", ref clanTag, isWrite);
		JSON.ReadWrite(dict, "isHost", ref isHost, isWrite);
		JSON.ReadWrite(dict, "userID", ref userID, isWrite);
		JSON.ReadWrite(dict, "playerID", ref playerID, isWrite);
		JSON.ReadWriteEnum(dict, "playerType", ref playerType, isWrite);
		JSON.ReadWriteEnum(dict, "playerClass", ref playerClass, isWrite);
		JSON.ReadWrite(dict, "ping", ref ping, isWrite);
		JSON.ReadWrite(dict, "clientHalfPing", ref clientHalfPing, isWrite);
		JSON.ReadWrite(dict, "packetLatency", ref packetLatency, isWrite);
		JSON.ReadWrite(dict, "dead", ref dead, isWrite);
		float obj2 = _health;
		JSON.ReadWrite(dict, "health", ref obj2, isWrite);
		_health = obj2;
		JSON.ReadWrite(dict, "armor", ref armor, isWrite);
		JSON.ReadWrite(dict, "suspectRatio", ref IsSuspected, isWrite);
		JSON.ReadWrite(dict, "killCount", ref killCount, isWrite);
		JSON.ReadWrite(dict, "deathCount", ref deathCount, isWrite);
		JSON.ReadWrite(dict, "level", ref level, isWrite);
		JSON.ReadWrite(dict, "points", ref points, isWrite);
		JSON.ReadWriteEnum(dict, "buffs", ref buffs, isWrite);
		JSON.ReadWrite(dict, "loading", ref loading, isWrite);
		JSON.ReadWrite(dict, "isModerator", ref isModerator, isWrite);
		JSON.ReadWrite(dict, "hasMortar", ref hasMortar, isWrite);
		JSON.ReadWrite(dict, "hasSonar", ref hasSonar, isWrite);
		JSON.ReadWrite(dict, "number", ref number, isWrite);
		JSON.ReadWrite(dict, "skillsInfos", ref skillsInfos, isWrite);
		JSON.ReadWrite(dict, "clan_skills", ref clanSkillsInfos, isWrite);
		JSON.ReadWrite(dict, "Camouflages", ref Camouflages, isWrite);
	}

	public void Serialize(eNetworkStream stream)
	{
		stream.Serialize(ref playerID);
		cPlayerType = (char)playerType;
		stream.Serialize(ref cPlayerType);
		BoolToInt boolToInt = new BoolToInt(0);
		boolToInt.Push(dead);
		boolToInt.Push(hasMortar);
		boolToInt.Push(hasSonar);
		boolToInt.Push(isModerator);
		stream.Serialize(ref boolToInt.Compressed);
		string v = _nick;
		stream.Serialize(UpdateType.FullUpdate, ref v);
		_nick = v;
		stream.Serialize(UpdateType.FullUpdate, ref NickColor);
		stream.Serialize(UpdateType.FullUpdate, ref clanTag);
		stream.Serialize(UpdateType.FullUpdate, ref playerClass);
		stream.Serialize(UpdateType.FullUpdate, ref isHost);
		stream.Serialize(UpdateType.FullUpdate, ref userID);
		stream.Serialize(UpdateType.FullUpdate, ref skillsInfos);
		stream.Serialize(UpdateType.FullUpdate, ref clanSkillsInfos);
		clevel = (char)level;
		stream.Serialize(ref clevel);
		cPing = (char)ping;
		stream.Serialize(ref cPing);
		if (playerType != PlayerType.spectactor)
		{
			sHealth = (short)(float)_health;
			stream.Serialize(ref sHealth);
			sarmor = (short)armor;
			stream.Serialize(ref sarmor);
			sKillCount = (short)killCount;
			stream.Serialize(ref sKillCount);
			sdeathCount = (short)deathCount;
			stream.Serialize(ref sdeathCount);
			cachePoints = points;
			stream.Serialize(ref cachePoints);
			stream.Serialize(ref buffs);
			stream.Serialize(ref number);
		}
		else
		{
			stream.Serialize(ref loading);
		}
		stream.Serialize(UpdateType.FullUpdate, ref IsSuspected);
		stream.Serialize(UpdateType.FullUpdate, ref Camouflages);
	}

	public void Deserialize(eNetworkStream stream)
	{
		stream.Serialize(ref playerID);
		stream.Serialize(ref cPlayerType);
		playerType = (PlayerType)cPlayerType;
		BoolToInt boolToInt = new BoolToInt(4);
		stream.Serialize(ref boolToInt.Compressed);
		isModerator = boolToInt.Pop();
		hasSonar = boolToInt.Pop();
		hasMortar = boolToInt.Pop();
		dead = boolToInt.Pop();
		string v = _nick;
		stream.Serialize(UpdateType.FullUpdate, ref v);
		_nick = v;
		stream.Serialize(UpdateType.FullUpdate, ref NickColor);
		stream.Serialize(UpdateType.FullUpdate, ref clanTag);
		stream.Serialize(UpdateType.FullUpdate, ref playerClass);
		stream.Serialize(UpdateType.FullUpdate, ref isHost);
		stream.Serialize(UpdateType.FullUpdate, ref userID);
		stream.Serialize(UpdateType.FullUpdate, ref skillsInfos);
		stream.Serialize(UpdateType.FullUpdate, ref clanSkillsInfos);
		stream.Serialize(ref clevel);
		level = clevel;
		stream.Serialize(ref cPing);
		ping = cPing;
		if (playerType != PlayerType.spectactor)
		{
			stream.Serialize(ref sHealth);
			_health = sHealth;
			stream.Serialize(ref sarmor);
			armor = sarmor;
			stream.Serialize(ref sKillCount);
			killCount = sKillCount;
			stream.Serialize(ref sdeathCount);
			deathCount = sdeathCount;
			stream.Serialize(ref cachePoints);
			points = cachePoints;
			stream.Serialize(ref buffs);
			stream.Serialize(ref number);
		}
		else
		{
			stream.Serialize(ref loading);
		}
		try
		{
			stream.Serialize(UpdateType.FullUpdate, ref IsSuspected);
			stream.Serialize(UpdateType.FullUpdate, ref Camouflages);
		}
		catch (Exception)
		{
		}
	}

	public void Clear()
	{
		_nick = "unknown";
		NickColor = "#FFFFFF";
		clanTag = string.Empty;
		isHost = false;
		userID = IDUtil.NoID;
		playerID = IDUtil.NoID;
		playerType = PlayerType.spectactor;
		playerClass = PlayerClass.none;
		ping = 0;
		clientHalfPing = 0f;
		packetLatency = 0f;
		dead = true;
		_health = CVars.g_baseHealthAmount;
		armor = 0f;
		IsSuspected = false;
		killCount = 0;
		deathCount = 0;
		level = 0;
		points = 0;
		buffs = Buffs.none;
		loading = 0;
		hasMortar = false;
		hasSonar = false;
		number = IDUtil.NoID;
		skillsInfos = new bool[0];
		clanSkillsInfos = new bool[0];
		Camouflages = string.Empty;
	}

	public void Clone(PlayerInfo i)
	{
		_nick = i._nick;
		NickColor = i.NickColor;
		isModerator = i.isModerator;
		clanTag = i.clanTag;
		playerID = i.playerID;
		userID = i.userID;
		playerClass = i.playerClass;
		ping = i.ping;
		clientHalfPing = i.clientHalfPing;
		packetLatency = i.packetLatency;
		temporaryBuff = i.temporaryBuff;
		dead = i.dead;
		_health = i._health;
		armor = i.armor;
		IsSuspected = i.IsSuspected;
		killCount = i.killCount;
		deathCount = i.deathCount;
		level = i.level;
		points = i.points;
		playerType = i.playerType;
		isHost = i.isHost;
		loading = i.loading;
		buffs = i.buffs;
		hasMortar = i.hasMortar;
		hasSonar = i.hasSonar;
		number = i.number;
		skillsInfos = i.skillsInfos;
		clanSkillsInfos = i.clanSkillsInfos;
		Camouflages = i.Camouflages;
	}

	public void Update(PlayerInfo i)
	{
		_nick = i._nick;
		NickColor = i.NickColor;
		clanTag = i.clanTag;
		playerClass = i.playerClass;
		isHost = i.isHost;
		userID = i.userID;
		skillsInfos = i.skillsInfos;
		clanSkillsInfos = i.clanSkillsInfos;
	}

	public bool skillUnlocked(Skills skill)
	{
		if (skillsInfos.Length < 1)
		{
			return false;
		}
		if (Peer.HardcoreMode)
		{
			if (Peer.Info != null && (skill == Skills.car_block || skill == Skills.att3 || skill == Skills.marks || skill == Skills.uniq_p || skill == Skills.uniq_pp || skill == Skills.spec_mp5 || skill == Skills.uniq_rifle || skill == Skills.uniq_shot || skill == Skills.uniq_mg || skill == Skills.uniq_sni))
			{
				return true;
			}
			return false;
		}
		return skillsInfos[(int)skill];
	}

	public bool clanSkillUnlocked(Cl_Skills clanSkill)
	{
		if (Peer.HardcoreMode || clanSkillsInfos == null || clanSkillsInfos.Length < 1)
		{
			return false;
		}
		return clanSkillsInfos[(int)clanSkill];
	}
}
