using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class CWInput : ReusableClass<CWInput>
{
	private int buttons;

	private int updateButtons;

	private int lastbuttons;

	public int Buttons => buttons;

	public void Update()
	{
		buttons = 0;
		UpdateKey(Main.UserInfo.settings.binds.up, UKeyCode.up);
		UpdateKey(Main.UserInfo.settings.binds.down, UKeyCode.down);
		UpdateKey(Main.UserInfo.settings.binds.left, UKeyCode.left);
		UpdateKey(Main.UserInfo.settings.binds.right, UKeyCode.right);
		UpdateKey(Main.UserInfo.settings.binds.sit, UKeyCode.sit);
		UpdateKey(Main.UserInfo.settings.binds.walk, UKeyCode.walk);
		UpdateKey(Main.UserInfo.settings.binds.interaction, UKeyCode.interaction);
		UpdateKey(Main.UserInfo.settings.binds.knife, UKeyCode.knife);
		UpdateKey(Main.UserInfo.settings.binds.pistol, UKeyCode.SecondaryWeapon);
		UpdateKey(Main.UserInfo.settings.binds.weapon, UKeyCode.PrimaryWeapon);
		UpdateKey(Main.UserInfo.settings.binds.support, UKeyCode.sonar);
		UpdateKey(Main.UserInfo.settings.binds.mortar, UKeyCode.mortar);
		UpdateOncedKey(Main.UserInfo.settings.binds.flashlight, UKeyCode.flashlight);
		UpdateOncedKey(Main.UserInfo.settings.binds.teamChoose, UKeyCode.teamChoose);
		if (!CW.Port.GameInput.GetKey(Main.UserInfo.settings.binds.statistics) && (CW.Port.GameInput.GetAxis("Mouse ScrollWheel") > 0.01f || CW.Port.GameInput.GetAxis("Mouse ScrollWheel") < -0.01f || CW.Port.GameInput.GetKey(Main.UserInfo.settings.binds.toggle)))
		{
			updateButtons += 131072;
		}
		UpdateKey(Main.UserInfo.settings.binds.reload, UKeyCode.reload);
		UpdateKey(Main.UserInfo.settings.binds.burst, UKeyCode.auto);
		UpdateKey(Main.UserInfo.settings.binds.fire, UKeyCode.fire);
		UpdateKey(Main.UserInfo.settings.binds.aim, UKeyCode.aim);
		UpdateKey(Main.UserInfo.settings.binds.jump, UKeyCode.jump);
		UpdateKey(Main.UserInfo.settings.binds.grenade, UKeyCode.grenade);
		UpdateKey(Main.UserInfo.settings.binds.radio, UKeyCode.radio);
		UpdateKey(Main.UserInfo.settings.binds.clanSpecialAbility, UKeyCode.clanSpecialAbility);
		UpdateKey(Main.UserInfo.settings.binds.hideInterface, UKeyCode.hideInterface);
		lastbuttons = buttons;
		buttons = updateButtons;
	}

	public void SetKey(UKeyCode ukey)
	{
		updateButtons |= (int)ukey;
	}

	private void UpdateKey(KeyCode key, UKeyCode ukey)
	{
		if (CW.Port.GameInput.GetKey(key))
		{
			updateButtons |= (int)ukey;
		}
	}

	private void UpdateOncedKey(KeyCode key, UKeyCode ukey)
	{
		if (CW.Port.GameInput.GetKeyDown(key))
		{
			updateButtons |= (int)ukey;
		}
	}

	public void FixedUpdate()
	{
	}

	public int Save()
	{
		return buttons;
	}

	public void Load(int buttons)
	{
		lastbuttons = this.buttons;
		this.buttons = buttons;
	}

	public void SetKey(UKeyCode ukey, KeyState state)
	{
		if (state == KeyState.released)
		{
			if (BIT.AND(buttons, (int)ukey))
			{
				buttons -= (int)ukey;
			}
		}
		else if (!BIT.AND(buttons, (int)ukey))
		{
			buttons |= (int)ukey;
		}
	}

	public bool GetKeyDown(UKeyCode ukey, bool changeState = true)
	{
		return BIT.AND(buttons, (int)ukey) && !BIT.AND(lastbuttons, (int)ukey);
	}

	public bool GetKey(UKeyCode ukey, bool changeState = true)
	{
		return BIT.AND(buttons, (int)ukey);
	}

	public bool GetKeyUp(UKeyCode ukey, bool changeState = true)
	{
		return !BIT.AND(buttons, (int)ukey) && BIT.AND(lastbuttons, (int)ukey);
	}

	public void Clone(CWInput obj)
	{
		lastbuttons = buttons;
		buttons = obj.Buttons;
	}

	public void Clear()
	{
		buttons = 0;
		updateButtons = 0;
	}
}
