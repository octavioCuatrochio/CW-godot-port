using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class SuitInfo : Convertible
{
	private Int _chosenSecondary = 127;

	private Int _chosenPrimary = 127;

	private bool[] _wtaskStates;

	public bool Unlocked;

	public string SuitName = Language.SUITE;

	public bool[] WtaskModeStates = new bool[6];

	public Vector2 ScrollPos = Vector2.zero;

	public int secondaryIndex
	{
		get
		{
			if (_chosenSecondary == -1)
			{
				_chosenSecondary = 127;
			}
			if (_chosenSecondary != 127)
			{
				return _chosenSecondary;
			}
			return 0;
		}
		set
		{
			if (value == -1)
			{
				value = 127;
			}
			_chosenSecondary = value;
		}
	}

	public int primaryIndex
	{
		get
		{
			if (_chosenPrimary == -1)
			{
				_chosenPrimary = 127;
			}
			if (_chosenPrimary != 127)
			{
				return _chosenPrimary;
			}
			return 127;
		}
		set
		{
			if (value == -1)
			{
				value = 127;
			}
			_chosenPrimary = value;
		}
	}

	public bool secondaryMod
	{
		get
		{
			if (_chosenSecondary == -1)
			{
				_chosenSecondary = 127;
			}
			if (_chosenSecondary != 127)
			{
				return _wtaskStates[(int)_chosenSecondary];
			}
			return false;
		}
		set
		{
			if (!(_chosenSecondary == -1) && _chosenSecondary != 127)
			{
				_wtaskStates[(int)_chosenSecondary] = value;
			}
		}
	}

	public bool primaryMod
	{
		get
		{
			if (_chosenPrimary == -1)
			{
				_chosenPrimary = 127;
			}
			if (_chosenPrimary != 127)
			{
				return _wtaskStates[(int)_chosenPrimary];
			}
			return false;
		}
		set
		{
			if (!(_chosenPrimary == -1) && _chosenPrimary != 127)
			{
				_wtaskStates[(int)_chosenPrimary] = value;
			}
		}
	}

	public SuitInfo()
	{
	}

	public SuitInfo(bool forceInit)
	{
		if (forceInit)
		{
			_wtaskStates = new bool[Globals.I.weapons.Length];
		}
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "unlocked", ref Unlocked, isWrite);
		JSON.ReadWrite(dict, "suitName", ref SuitName, isWrite);
		JSON.ReadWrite(dict, "chosenPistol", ref _chosenSecondary, isWrite);
		JSON.ReadWrite(dict, "chosenGun", ref _chosenPrimary, isWrite);
		if (_chosenSecondary == -1)
		{
			_chosenSecondary = 127;
		}
		if (_chosenPrimary == -1)
		{
			_chosenPrimary = 127;
		}
		ArrayUtility.AdjustArraySize(ref _wtaskStates, Globals.I.weapons.Length);
		JSON.ReadWrite(dict, "WtaskStates", ref _wtaskStates, isWrite);
	}

	public void SetWtask(int index, bool state)
	{
		if (_wtaskStates.Length >= index)
		{
			_wtaskStates[index] = state;
			if (Main.UserInfo.weaponsStates[index].CurrentWeapon.IsMod != state)
			{
				Main.UserInfo.weaponsStates[index].UpdateWeapon();
			}
		}
	}

	public bool GetWtask(int index)
	{
		if (_wtaskStates.Length > index)
		{
			return _wtaskStates[index];
		}
		return false;
	}
}
