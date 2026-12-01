using System.Collections.Generic;
using Assets.Scripts.Camouflage;

internal class ModsStorage
{
	private Dictionary<int, MasteringMod> _mods;

	private Dictionary<int, CamouflageInfo> _characterCamouflages;

	private static ModsStorage _instance;

	public Dictionary<int, MasteringMod> Mods => _mods;

	public Dictionary<int, CamouflageInfo> CharacterCamouflages => _characterCamouflages;

	public static ModsStorage Instance()
	{
		if (_instance == null)
		{
			_instance = new ModsStorage();
		}
		return _instance;
	}

	public void FillStorage(string json)
	{
		if (_mods == null)
		{
			_mods = new Dictionary<int, MasteringMod>();
		}
		if (_characterCamouflages == null)
		{
			_characterCamouflages = new Dictionary<int, CamouflageInfo>();
			_characterCamouflages.Add(0, new CamouflageInfo());
		}
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(json, string.Empty);
		Dictionary<string, object> dictionary2 = (Dictionary<string, object>)dictionary["data"];
		foreach (KeyValuePair<string, object> item in dictionary2)
		{
			Dictionary<string, object> dictionary3 = (Dictionary<string, object>)item.Value;
			int key = (int)dictionary3["id"];
			if (!Mods.ContainsKey(key))
			{
				Mods.Add(key, new MasteringMod(dictionary3));
			}
			if (dictionary3.ContainsKey("for_character") && !CharacterCamouflages.ContainsKey(key))
			{
				CharacterCamouflages.Add(key, new CamouflageInfo(dictionary3));
			}
		}
		if (!Peer.Dedicated)
		{
			ModIconsDownloader.Instance.LoadModIcons();
		}
	}

	public MasteringMod GetModById(int id)
	{
		if (Mods != null && Mods.ContainsKey(id))
		{
			return Mods[id];
		}
		return null;
	}

	public MasteringMod GetModByName(string name)
	{
		foreach (KeyValuePair<int, MasteringMod> mod in Mods)
		{
			if (mod.Value.EngShortName == name)
			{
				return mod.Value;
			}
		}
		return null;
	}
}
