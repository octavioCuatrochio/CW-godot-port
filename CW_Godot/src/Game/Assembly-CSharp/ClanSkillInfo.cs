using System.Collections.Generic;

internal class ClanSkillInfo : cwNetworkSerializable, Convertible
{
	public Cl_Skills Type;

	private int _index;

	private ELanguage _cachedLanguage;

	private string _cachedName;

	private string _cachedFunction;

	private string _cachedbonus;

	public int Class;

	public Int PriceCR = new Int(0);

	public Int PriceGP = new Int(0);

	public Cl_Skills[] Requirements;

	public int[] RentPrice;

	public int[] RentTime;

	public bool IsPremium;

	private bool isUnlocked;

	public int RentEnd;

	public string Name
	{
		get
		{
			RecacheStringsIfNeeded();
			return _cachedName;
		}
	}

	public string Function
	{
		get
		{
			RecacheStringsIfNeeded();
			return _cachedFunction;
		}
	}

	public string Bonus
	{
		get
		{
			RecacheStringsIfNeeded();
			return _cachedbonus;
		}
	}

	public bool IsUnlocked
	{
		get
		{
			int num = RentEnd - HtmlLayer.serverUtc;
			if (RentEnd != 0 && num < 0)
			{
				isUnlocked = false;
			}
			return isUnlocked;
		}
		set
		{
			isUnlocked = value;
		}
	}

	public ClanSkillInfo()
	{
	}

	public ClanSkillInfo(Dictionary<string, object> dict, int index)
	{
		_index = index;
		JSON.ReadWriteEnum(dict, "type", ref Type, isWrite: false);
		JSON.ReadWrite(dict, "CR", ref PriceCR, isWrite: false);
		JSON.ReadWrite(dict, "GP", ref PriceGP, isWrite: false);
		JSON.ReadWrite(dict, "class", ref Class, isWrite: false);
		JSON.ReadWriteEnum(dict, "requirements", ref Requirements, isWrite: false);
		JSON.ReadWrite(dict, "rentPrice", ref RentPrice, isWrite: false);
		JSON.ReadWrite(dict, "rentTime", ref RentTime, isWrite: false);
		JSON.ReadWrite(dict, "isPremium", ref IsPremium, isWrite: false);
	}

	private void RecacheStringsIfNeeded()
	{
		if (string.IsNullOrEmpty(_cachedName) || string.IsNullOrEmpty(_cachedFunction) || string.IsNullOrEmpty(_cachedbonus) || _cachedLanguage != Language.CurrentLanguage)
		{
			_cachedName = Globals.I.ClanSkills[_index]["name"] as string;
			_cachedFunction = Globals.I.ClanSkills[_index]["function"] as string;
			_cachedbonus = Globals.I.ClanSkills[_index]["bonus"] as string;
			_cachedLanguage = Language.CurrentLanguage;
		}
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "unlocked", ref isUnlocked, isWrite);
		JSON.ReadWrite(dict, "rentEnd", ref RentEnd, isWrite);
	}

	public void Serialize(eNetworkStream stream)
	{
		stream.Serialize(ref isUnlocked);
	}

	public void Deserialize(eNetworkStream stream)
	{
		stream.Serialize(ref isUnlocked);
	}
}
