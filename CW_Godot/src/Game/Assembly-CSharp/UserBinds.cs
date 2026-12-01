using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class UserBinds : Convertible
{
	public KeyCode left = KeyCode.A;

	public KeyCode right = KeyCode.D;

	public KeyCode up = KeyCode.W;

	public KeyCode down = KeyCode.S;

	public KeyCode sit = KeyCode.C;

	public KeyCode walk = KeyCode.LeftShift;

	public KeyCode interaction = KeyCode.F;

	public KeyCode knife = KeyCode.V;

	public KeyCode pistol = KeyCode.Alpha1;

	public KeyCode weapon = KeyCode.Alpha2;

	public KeyCode support = KeyCode.Alpha3;

	public KeyCode mortar = KeyCode.Alpha4;

	public KeyCode clanSpecialAbility = KeyCode.B;

	public KeyCode flashlight = KeyCode.L;

	public KeyCode hideInterface = KeyCode.K;

	public KeyCode toggle = KeyCode.Mouse2;

	public KeyCode reload = KeyCode.R;

	public KeyCode burst = KeyCode.Z;

	public KeyCode fire = KeyCode.Mouse0;

	public KeyCode aim = KeyCode.Mouse1;

	public KeyCode jump = KeyCode.Space;

	public KeyCode grenade = KeyCode.G;

	public KeyCode menu = KeyCode.F10;

	public KeyCode statistics = KeyCode.Tab;

	public KeyCode fullscreen = KeyCode.F12;

	public KeyCode teamChoose = KeyCode.M;

	public KeyCode talkTeam = KeyCode.T;

	public KeyCode talkAll = KeyCode.Y;

	public KeyCode radio = KeyCode.Q;

	public KeyCode screenshot = KeyCode.F5;

	public float sens = 1f;

	public bool invertMouse;

	public bool holdAim;

	public bool holdWalk = true;

	public bool holdSit;

	public void Convert(Dictionary<string, object> dict, bool set)
	{
		if (dict != null)
		{
			JSON.ReadWrite(dict, "left", ref left, set);
			JSON.ReadWrite(dict, "right", ref right, set);
			JSON.ReadWrite(dict, "up", ref up, set);
			JSON.ReadWrite(dict, "down", ref down, set);
			JSON.ReadWrite(dict, "sit", ref sit, set);
			JSON.ReadWrite(dict, "walk", ref walk, set);
			JSON.ReadWrite(dict, "interaction", ref interaction, set);
			JSON.ReadWrite(dict, "knife", ref knife, set);
			JSON.ReadWrite(dict, "pistol", ref pistol, set);
			JSON.ReadWrite(dict, "weapon", ref weapon, set);
			JSON.ReadWrite(dict, "support", ref support, set);
			JSON.ReadWrite(dict, "mortar", ref mortar, set);
			JSON.ReadWrite(dict, "thermalVision", ref clanSpecialAbility, set);
			JSON.ReadWrite(dict, "hide_interface", ref hideInterface, set);
			JSON.ReadWrite(dict, "flashlight", ref flashlight, set);
			JSON.ReadWrite(dict, "toggle", ref toggle, set);
			JSON.ReadWrite(dict, "reload", ref reload, set);
			JSON.ReadWrite(dict, "burst", ref burst, set);
			JSON.ReadWrite(dict, "fire", ref fire, set);
			JSON.ReadWrite(dict, "aim", ref aim, set);
			JSON.ReadWrite(dict, "jump", ref jump, set);
			JSON.ReadWrite(dict, "grenade", ref grenade, set);
			JSON.ReadWrite(dict, "menu", ref menu, set);
			JSON.ReadWrite(dict, "statistics", ref statistics, set);
			JSON.ReadWrite(dict, "fullscreen", ref fullscreen, set);
			JSON.ReadWrite(dict, "teamChoose", ref teamChoose, set);
			JSON.ReadWrite(dict, "talkAll", ref talkAll, set);
			JSON.ReadWrite(dict, "talkTeam", ref talkTeam, set);
			JSON.ReadWrite(dict, "radio", ref radio, set);
			JSON.ReadWrite(dict, "screenshot", ref screenshot, set);
			JSON.ReadWrite(dict, "sens", ref sens, set);
			JSON.ReadWrite(dict, "invertMouse", ref invertMouse, set);
		}
	}

	public static KeyCode? getKey()
	{
		for (int i = 0; i < 409; i++)
		{
			if (CW.Port.GameInput.GetKeyDown((KeyCode)i))
			{
				return (KeyCode)i;
			}
		}
		return null;
	}
}
