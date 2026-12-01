using System;
using System.Collections.Generic;

[Serializable]
internal class WeaponInfo : Convertible
{
	private bool unlocked;

	public float wtaskCurrent;

	public int rentEnd = -1;

	public float repair_info;

	public int market_amount;

	public ButtonState buttonState = default;

	public int cachedIndex;

	private BaseWeapon currentWeapon;

	public bool Unlocked
	{
		get
		{
			return unlocked || CurrentWeapon.unlockBySkill;
		}
		set
		{
			unlocked = value;
		}
	}

	public bool isUndestructable
	{
		get
		{
			if (currentWeapon.isPremium || currentWeapon.isSocial || currentWeapon.isDonate || currentWeapon.type == Weapons.pm || repair_info == -77f)
			{
				return true;
			}
			return false;
		}
	}

	public bool NeedRepair => repair_info > 0f;

	public bool wtaskUnlocked => wtaskCurrent >= (float)CurrentWeapon.wtask.count || wtaskCurrent == -77f;

	public float wtaskProgress
	{
		get
		{
			if (wtaskCurrent == -77f)
			{
				return 1f;
			}
			return wtaskCurrent / (float)CurrentWeapon.wtask.count;
		}
	}

	public int wtaskProgress100
	{
		get
		{
			if (wtaskCurrent == -77f)
			{
				return 100;
			}
			if (Utility.IsModableWeapon(CurrentWeapon.type) && Main.UserInfo.Mastering.WeaponsStats.ContainsKey((int)CurrentWeapon.type) && Main.UserInfo.Mastering.WeaponsStats[(int)CurrentWeapon.type].WtaskMetaUnlocked)
			{
				return 100;
			}
			return (int)(wtaskCurrent / (float)CurrentWeapon.wtask.count * 100f);
		}
	}

	public BaseWeapon GetWeapon => currentWeapon;

	public BaseWeapon CurrentWeapon
	{
		get
		{
			if (this != Main.UserInfo.weaponsStates[cachedIndex])
			{
				currentWeapon = Main.UserInfo.weaponsStates[cachedIndex].CurrentWeapon;
			}
			if (currentWeapon == null || Main.CurrentSuit.GetWtask(cachedIndex) != currentWeapon.IsMod)
			{
				UpdateWeapon();
			}
			return currentWeapon;
		}
	}

	public void Init(bool initWithMain, int index)
	{
		cachedIndex = index;
		if (initWithMain)
		{
			currentWeapon = Main.UserInfo.weaponsStates[index].currentWeapon;
		}
	}

	public void Convert(Dictionary<string, object> dict, bool set)
	{
		JSON.ReadWrite(dict, "unlocked", ref unlocked, set);
		JSON.ReadWrite(dict, "wtaskCurrent", ref wtaskCurrent, set);
		JSON.ReadWrite(dict, "repair_info", ref repair_info, set);
		JSON.ReadWrite(dict, "rentEnd", ref rentEnd, set);
		if (!set)
		{
			JSON.ReadWrite(dict, "market_amount", ref market_amount, set);
		}
	}

	public void UpdateWeapon()
	{
		if ((bool)currentWeapon)
		{
			PoolManager.Despawn(currentWeapon.gameObject);
			currentWeapon = null;
		}
		currentWeapon = SingletoneForm<PoolManager>.Instance["gui_weapon"].Spawn().GetComponent<BaseWeapon>();
		currentWeapon.state.isMod = Main.CurrentSuit.GetWtask(cachedIndex);
		currentWeapon.LoadTable(Globals.I.weapons[cachedIndex]);
	}
}
