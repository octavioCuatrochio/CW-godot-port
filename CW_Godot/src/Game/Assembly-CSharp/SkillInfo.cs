using System;
using System.Collections.Generic;
using cygwin_x32.ObscuredTypes;

[Serializable]
internal class SkillInfo : cwNetworkSerializable, Convertible
{
	private int _index;

	private ELanguage _cachedLanguage;

	private string _cachedName;

	private string _cachedFunction;

	private string _cachedbonus;

	public Int CR = new Int(0);

	public Int GP = new Int(0);

	public Int SP = new Int(0);

	public Int BG = new Int(0);

	public WeaponSpecific classType = WeaponSpecific.none;

	public Skills type;

	public Skills[] requirements;

	public bool isPremium;

	public int[] rentPrice;

	public int[] rentTime;

	private ObscuredBool _encryptedUnlocked = false;

	public int rentEnd;

	public string name
	{
		get
		{
			RecacheStringsIfNeeded();
			return _cachedName;
		}
	}

	public string function
	{
		get
		{
			RecacheStringsIfNeeded();
			return _cachedFunction;
		}
	}

	public string bonus
	{
		get
		{
			RecacheStringsIfNeeded();
			return _cachedbonus;
		}
	}

	public bool rentable => rentEnd != 0;

	public bool Unlocked
	{
		get
		{
			int num = rentEnd - HtmlLayer.serverUtc;
			if (rentEnd != 0 && num < 0)
			{
				_encryptedUnlocked = false;
			}
			return _encryptedUnlocked;
		}
		set
		{
			_encryptedUnlocked = value;
		}
	}

	public SkillInfo()
	{
	}

	public SkillInfo(Dictionary<string, object> dict, int index)
	{
		_index = index;
		JSON.ReadWriteEnum(dict, "type", ref type, isWrite: false);
		JSON.ReadWriteEnum(dict, "class", ref classType, isWrite: false);
		JSON.ReadWrite(dict, "CR", ref CR, isWrite: false);
		JSON.ReadWrite(dict, "GP", ref GP, isWrite: false);
		JSON.ReadWrite(dict, "SP", ref SP, isWrite: false);
		JSON.ReadWrite(dict, "BG", ref BG, isWrite: false);
		JSON.ReadWriteEnum(dict, "requirements", ref requirements, isWrite: false);
		JSON.ReadWrite(dict, "isPremium", ref isPremium, isWrite: false);
		JSON.ReadWrite(dict, "rentPrice", ref rentPrice, isWrite: false);
		JSON.ReadWrite(dict, "rentTime", ref rentTime, isWrite: false);
	}

	private void RecacheStringsIfNeeded()
	{
		if (string.IsNullOrEmpty(_cachedName) || string.IsNullOrEmpty(_cachedFunction) || string.IsNullOrEmpty(_cachedbonus) || _cachedLanguage != Language.CurrentLanguage)
		{
			_cachedName = Globals.I.skills[_index]["name"] as string;
			_cachedFunction = Globals.I.skills[_index]["function"] as string;
			_cachedbonus = Globals.I.skills[_index]["bonus"] as string;
			_cachedLanguage = Language.CurrentLanguage;
		}
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		bool obj = _encryptedUnlocked;
		JSON.ReadWrite(dict, "unlocked", ref obj, isWrite);
		JSON.ReadWrite(dict, "rentEnd", ref rentEnd, isWrite);
		_encryptedUnlocked = obj;
	}

	public void Serialize(eNetworkStream stream)
	{
		bool v = _encryptedUnlocked;
		stream.Serialize(ref v);
	}

	public void Deserialize(eNetworkStream stream)
	{
		bool v = _encryptedUnlocked;
		stream.Serialize(ref v);
		_encryptedUnlocked = v;
	}
}
