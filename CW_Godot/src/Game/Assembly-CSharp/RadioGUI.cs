using System;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/RadioGUI")]
internal class RadioGUI : Form, CW.UI.INativeDraw
{
	private System.Random rnd = new System.Random();

	private bool noAmmo;

	private bool radioOn;

	private float currentTime;

	private float delay = 1.5f;

	private eTimer floodTimer = new eTimer();

	private int floodCounter;

	private bool floodTimerOn;

	private int temp;

	public void FloodCounters()
	{
		if (!floodTimerOn)
		{
			floodTimer.Start();
			floodTimerOn = true;
		}
		floodCounter++;
	}

	public void RadioOn()
	{
		radioOn = true;
		currentTime = (CW.Port.GameTime.realtimeSinceStartup);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (!CVars.g_radio || visibility < 0.1f || !Main.IsAlive || !Main.IsTeamGame)
		{
			return;
		}
		if (Peer.ClientGame.LocalPlayer.Ammo.cPrimary != null)
		{
			if (!Peer.ClientGame.LocalPlayer.Ammo.cSecondary.Empty)
			{
				noAmmo = false;
			}
			if (Peer.ClientGame.LocalPlayer.Ammo.cPrimary.Empty && Peer.ClientGame.LocalPlayer.Ammo.cSecondary.Empty && !noAmmo)
			{
				noAmmo = true;
				temp = rnd.Next(2);
				if (temp == 0)
				{
					Peer.ClientGame.LocalPlayer.Chat(Language.RadioEmpty0, ChatInfo.radio_message_at_hit);
					Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_empty1);
				}
				else
				{
					Peer.ClientGame.LocalPlayer.Chat(Language.RadioEmpty1, ChatInfo.radio_message_at_hit);
					Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_empty2);
				}
			}
		}
		else
		{
			if (!Peer.ClientGame.LocalPlayer.Ammo.cSecondary.Empty)
			{
				noAmmo = false;
			}
			if (Peer.ClientGame.LocalPlayer.Ammo.cSecondary.Empty && !noAmmo)
			{
				noAmmo = true;
				temp = rnd.Next(2);
				if (temp == 0)
				{
					Peer.ClientGame.LocalPlayer.Chat(Language.RadioEmpty0, ChatInfo.radio_message_at_hit);
					Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_empty1);
				}
				else
				{
					Peer.ClientGame.LocalPlayer.Chat(Language.RadioEmpty1, ChatInfo.radio_message_at_hit);
					Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_empty2);
				}
			}
		}
		ui.color = new Color(1f, 1f, 1f, visibility);
		ui.BeginGroup(new Rect(CW.Port.Display.width / 2 - 162, CW.Port.Display.height / 2 - 76, 324f, 152f), !Visible);
		ui.Picture(new Vector2(0f, 0f), gui.radioChat[0]);
		if (ui.Button(new Vector2(34f, 4f), null, gui.radioChat[1], null, Language.RadioStart, 15, "#FFFFFF").Clicked)
		{
			FloodCounters();
			RadioOn();
			if (rnd.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioStart0, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_gogogo1);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioStart1, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_gogogo2);
			}
		}
		if (ui.Button(new Vector2(8f, 40f), null, gui.radioChat[2], null, Language.RadioReceived, 15, "#FFFFFF").Clicked)
		{
			FloodCounters();
			RadioOn();
			if (rnd.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioReceived0, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_rogerthat1);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioReceived1, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_rogerthat2);
			}
		}
		if (ui.Button(new Vector2(5f, 65f), null, gui.radioChat[3], null, Language.RadioCover, 15, "#FFFFFF").Clicked)
		{
			FloodCounters();
			RadioOn();
			if (rnd.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioCover0, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_coverme1);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioCover1, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_coverme2);
			}
		}
		if (ui.Button(new Vector2(8f, 92f), null, gui.radioChat[4], null, Language.RadioAttention, 15, "#FFFFFF").Clicked)
		{
			FloodCounters();
			RadioOn();
			if (rnd.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioAttention0, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_eyesopen1);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioAttention1, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_eyesopen2);
			}
		}
		if (ui.Button(new Vector2(38f, 116f), null, gui.radioChat[5], null, string.Empty).Clicked)
		{
			FloodCounters();
			RadioOn();
			if (rnd.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioClear0, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_clear1);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioClear1, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_clear2);
			}
		}
		if (ui.Button(new Vector2(129f, 117f), null, gui.radioChat[6], null, Language.RadioStop, 15, "#FFFFFF").Clicked)
		{
			FloodCounters();
			RadioOn();
			if (rnd.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioStop0, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_stop1);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioStop1, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_stop2);
			}
		}
		if (ui.Button(new Vector2(200f, 116f), null, gui.radioChat[7], null, string.Empty).Clicked)
		{
			FloodCounters();
			RadioOn();
			if (rnd.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioGood0, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_goodwork1);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioGood1, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_goodwork2);
			}
		}
		if (ui.Button(new Vector2(197f, 92f), null, gui.radioChat[8], null, Language.RadioFollowMe, 15, "#FFFFFF").Clicked)
		{
			FloodCounters();
			RadioOn();
			if (rnd.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioFollowMe0, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_followme1);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioFollowMe1, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_followme2);
			}
		}
		if (ui.Button(new Vector2(227f, 65f), null, gui.radioChat[9], null, Language.RadioHelp, 15, "#FFFFFF").Clicked)
		{
			FloodCounters();
			RadioOn();
			if (rnd.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioHelp0, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_needhelp);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioHelp1, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_needhelp2);
			}
		}
		if (ui.Button(new Vector2(195f, 40f), null, gui.radioChat[10], null, Language.RadioCancel, 15, "#FFFFFF").Clicked)
		{
			FloodCounters();
			RadioOn();
			if (rnd.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioCancel0, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_negative1);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Chat(Language.RadioCancel1, ChatInfo.radio_message);
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_negative2);
			}
		}
		ui.Button(new Vector2(60f, 94f), null, null, null, Language.RadioClear, 15, "#FFFFFF");
		ui.Button(new Vector2(194f, 94f), null, null, null, Language.RadioGood, 15, "#FFFFFF");
		ui.EndGroup();
	}

	public override void MainInitialize()
	{
		isGameHandler = true;
		isRendering = true;
		isUpdating = true;
		base.MainInitialize();
	}

	public override void OnUpdate()
	{
		if (CVars.g_radio)
		{
			if (radioOn && currentTime + delay < (CW.Port.GameTime.realtimeSinceStartup))
			{
				radioOn = false;
			}
			if (CW.Port.GameInput.GetKeyDown(Main.UserInfo.settings.binds.radio) && Main.IsTeamGame && !radioOn)
			{
				Show(0.1f, 0f);
			}
			if ((CW.Port.GameInput.GetKeyUp(Main.UserInfo.settings.binds.radio) || CW.Port.GameInput.GetKeyUp(KeyCode.Mouse0)) && visibility > 0.1f)
			{
				Hide(0.1f);
			}
			base.OnUpdate();
		}
	}
}
