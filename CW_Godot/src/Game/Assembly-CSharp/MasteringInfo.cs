using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class MasteringInfo
{
	internal class MasteringWeaponStats
	{
		public int WeaponExp;

		public int MetaExp;

		public Texture BaseCamouflage;

		private Dictionary<int, Dictionary<string, object>> _unlocked;

		public List<int> Camouflages;

		public bool WtaskMetaUnlocked => _unlocked.ContainsKey(0);

		public MasteringWeaponStats(Dictionary<string, object> dict)
		{
			Initialize(dict);
		}

		public bool MetaUnlocked(int meta)
		{
			return _unlocked.ContainsKey(meta);
		}

		public bool ModUnlocked(int level, int index)
		{
			return _unlocked.ContainsKey(level) && _unlocked[level].ContainsKey(index.ToString()) && (bool)_unlocked[level][index.ToString()];
		}

		public bool MetaInProgress(int meta, bool premium = false)
		{
			if (premium && !_unlocked.ContainsKey(0))
			{
				return meta == _unlocked.Count;
			}
			return meta == _unlocked.Count - 1;
		}

		public void UnlockWtaskMeta()
		{
			if (!WtaskMetaUnlocked)
			{
				_unlocked.Add(0, new Dictionary<string, object>
				{
					{ "1", true },
					{ "2", true },
					{ "3", true },
					{ "4", true }
				});
			}
		}

		public void Initialize(Dictionary<string, object> dict)
		{
			if (dict.TryGetValue("total_exp", out var value))
			{
				WeaponExp = (int)value;
			}
			if (dict.TryGetValue("exp", out var value2))
			{
				MetaExp = (int)value2;
			}
			if (dict.TryGetValue("meta", out var value3))
			{
				Dictionary<string, object> dictionary = (Dictionary<string, object>)value3;
				_unlocked = new Dictionary<int, Dictionary<string, object>>();
				foreach (KeyValuePair<string, object> item2 in dictionary)
				{
					_unlocked.Add(int.Parse(item2.Key), (Dictionary<string, object>)item2.Value);
				}
			}
			if (!dict.TryGetValue("camo", out var value4))
			{
				return;
			}
			Camouflages = new List<int> { BaseCamoIndex };
			Dictionary<string, object> dictionary2 = (Dictionary<string, object>)value4;
			foreach (KeyValuePair<string, object> item3 in dictionary2)
			{
				int item = int.Parse(item3.Key);
				if (!Camouflages.Contains(item))
				{
					Camouflages.Add(item);
				}
			}
		}
	}

	public static int BaseCamoIndex = 60;

	public int MasteringPoints;

	public int CurrentExp;

	public int ExpToNextPoint;

	public Dictionary<int, MasteringWeaponStats> WeaponsStats;

	public Dictionary<int, object> WearStates;

	public Dictionary<int, int> Camouflages;

	public void Initialize(string json)
	{
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(json, string.Empty);
		WearStates = new Dictionary<int, object> { { 0, null } };
		Camouflages = new Dictionary<int, int>
		{
			{ 0, 0 },
			{ 1, 0 },
			{ 2, 0 },
			{ 3, 0 },
			{ 4, 0 }
		};
		ExpToNextPoint = Globals.I.MasteringExpToNextPoint;
		if (dictionary.TryGetValue("mp", out var value))
		{
			MasteringPoints = int.Parse((string)value);
		}
		if (dictionary.TryGetValue("mp_exp", out var value2))
		{
			CurrentExp = int.Parse((string)value2);
			Main.UserInfo.CurrentMpExp = CurrentExp;
		}
		if (dictionary.TryGetValue("mod_states", out var value3))
		{
			Dictionary<string, object> dictionary2 = (Dictionary<string, object>)value3;
			WeaponsStats = new Dictionary<int, MasteringWeaponStats>();
			foreach (KeyValuePair<string, object> item in dictionary2)
			{
				WeaponsStats.Add(int.Parse(item.Key), new MasteringWeaponStats((Dictionary<string, object>)item.Value));
			}
		}
		if (dictionary.TryGetValue("wear_states", out var value4))
		{
			InitWearStates(value4);
		}
	}

	private void InitWearStates(object wearStates)
	{
		Dictionary<string, object> dictionary = (Dictionary<string, object>)wearStates;
		if (dictionary == null)
		{
			return;
		}
		if (dictionary.TryGetValue("camos", out var value))
		{
			foreach (KeyValuePair<string, object> item in (Dictionary<string, object>)value)
			{
				WearStates.Add(int.Parse(item.Key), item.Value);
			}
		}
		if (!dictionary.TryGetValue("wearing", out var value2))
		{
			return;
		}
		Dictionary<string, object> dictionary2 = (Dictionary<string, object>)value2;
		if (!dictionary2.TryGetValue("camos", out value))
		{
			return;
		}
		Dictionary<string, object> dictionary3 = (Dictionary<string, object>)value;
		foreach (KeyValuePair<string, object> item2 in dictionary3)
		{
			string[] array = item2.Key.Split('_');
			if (Camouflages.ContainsKey(int.Parse(array[1])))
			{
				Camouflages[int.Parse(array[1])] = int.Parse(item2.Value.ToString());
			}
		}
	}
}
