using System;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/HelpersGUI")]
internal class HelpersGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Texture2D background;

	public Texture2D crIcon;

	public Texture2D weaponFrame;

	public Texture2D pistolFrame;

	public Texture2D lowBar;

	public Texture2D lowBarRed;

	public Texture2D yellowStripe;

	public Texture2D[] checkbox;

	public Texture2D[] repairs;

	private int selectIndex;

	private BuyTypes buyType;

	private WeaponInfo buyWeapon;

	private bool repair;

	private bool isTutorial;

	private int statedelta;

	public bool makeUndestructible;

	public bool alreadyClicked;

	public static HelpersGUI I;

	[Obfuscation(Exclude = true)]
	private void ShowBuyPopup(object obj)
	{
		if (!Main.IsGameLoaded)
		{
			Clear();
			alreadyClicked = false;
			object[] array = (object[])obj;
			BuyTypes buyTypes = (BuyTypes)(int)array[0];
			object obj2 = array[1];
			repair = (bool)array[2];
			if (array.Length > 3)
			{
				isTutorial = (bool)array[3];
			}
			buyType = buyTypes;
			BuyTypes buyTypes2 = buyType;
			if (buyTypes2 == BuyTypes.PISTOL || buyTypes2 == BuyTypes.GUN)
			{
				buyWeapon = obj2 as WeaponInfo;
			}
			Show(0.5f, 0f);
		}
	}

	public override void MainInitialize()
	{
		isRendering = true;
		I = this;
		base.MainInitialize();
	}

	public override void Clear()
	{
		makeUndestructible = false;
		selectIndex = 0;
		buyWeapon = null;
		repair = false;
		statedelta = 0;
		alreadyClicked = false;
		if (CVars.realm == "fb" || CVars.realm == "kg")
		{
			selectIndex = 4;
		}
	}

	public override void Register()
	{
		EventFactory.Register("ShowBuyPopup", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.color = new Color(1f, 1f, 1f, visibility);
		Rect rect = new Rect((float)(CW.Port.Display.width - background.width) * 0.5f, (float)(CW.Port.Display.height - background.height) * 0.5f, background.width, background.height);
		ui.BeginGroup(rect, windowID != gui.FocusedWindow);
		ui.Picture(new Vector2(0f, 0f), background);
		string empty = string.Empty;
		string text = Language.HGUnlock + " ";
		string text2 = Language.HGUnlockQuestion;
		bool flag = false;
		int num = 0;
		if (repair)
		{
			int num2 = buyWeapon.CurrentWeapon.durability - (int)buyWeapon.repair_info;
			int durability = buyWeapon.CurrentWeapon.durability;
			int num3 = num2 + statedelta;
			float num4 = (float)num3 / (float)durability;
			ui.Picture(new Vector2(95f, 88f), (!(num4 > 0.2f) || !(buyWeapon.repair_info < (float)buyWeapon.CurrentWeapon.durability)) ? repairs[2] : repairs[1]);
			text = Language.Repair + " - ";
			empty = buyWeapon.CurrentWeapon.Name;
			text2 = Language.RepairQuestion;
			ui.Picture(new Vector2(90f, 56f), repairs[0]);
			ui.TextField(new Rect(25f, 81f, 100f, 20f), Language.HGState + ":", 16, "#ffffff", TextAnchor.MiddleLeft);
			float num5 = 1f;
			float num6 = 1f;
			num5 = ((!(buyWeapon.CurrentWeapon.UnitRepairCost > 0f)) ? ((float)(buyWeapon.CurrentWeapon.price / buyWeapon.CurrentWeapon.durability)) : (buyWeapon.CurrentWeapon.UnitRepairCost / CVars.g_repairCoef));
			if (Main.UserInfo.skillUnlocked(Skills.rep1))
			{
				num6 = 0.9f;
			}
			if (Main.UserInfo.skillUnlocked(Skills.rep2))
			{
				num6 = 0.75f;
			}
			if (Main.UserInfo.skillUnlocked(Skills.rep3))
			{
				num6 = 0.5f;
			}
			if (buyWeapon.repair_info < (float)buyWeapon.CurrentWeapon.durability)
			{
				ui.TextField(new Rect(150f, 81f, 100f, 20f), num3 + "/" + durability, 16, "#ffffff", TextAnchor.MiddleLeft);
				ui.ProgressBar(new Vector2(97f, 90f), repairs[1].width - 4, num4, (!(num4 > 0.2f)) ? repairs[4] : repairs[3], 0f);
				statedelta = (int)(ui.FloatSlider0dot00(new Vector2(215f, 86f), statedelta, 0f, durability - num2) + 0.5f);
				float num7 = 188f / (float)(durability - num2);
				ui.TextField(new Rect(164 + (int)((float)statedelta * num7), 67f, 100f, 20f), statedelta, 16, "#ffffff", TextAnchor.MiddleCenter);
				num = (int)Math.Round(num5 * (float)statedelta * CVars.g_repairCoef * num6);
			}
			else
			{
				ui.TextField(new Rect(150f, 81f, 100f, 20f), "0/" + durability, 16, "#ffffff", TextAnchor.MiddleLeft);
				num = (int)Math.Round(num5 * (float)buyWeapon.CurrentWeapon.durability * CVars.g_repairCoef * num6);
				ui.TextField(new Rect(220f, -9f, 200f, 200f), Language.HGWeaponBrokenNeedRepair, 16, "#ffffff", TextAnchor.MiddleCenter);
				statedelta = buyWeapon.CurrentWeapon.durability;
			}
			ui.TextField(new Rect(218f, 101f, 200f, 20f), Language.HGIndestructible, 16, "#ffffff", TextAnchor.MiddleCenter);
			Texture2D texture2D = ((!makeUndestructible) ? checkbox[0] : checkbox[1]);
			if (ui.Button(new Vector2(209f, 102f), texture2D, texture2D, texture2D, string.Empty).Clicked)
			{
				makeUndestructible = !makeUndestructible;
			}
			if (makeUndestructible)
			{
				num = ((buyWeapon.CurrentWeapon.IndestructiblePrice <= 0) ? ((int)((float)buyWeapon.CurrentWeapon.price * Globals.I.undestructibleModCoef + 0.5f)) : buyWeapon.CurrentWeapon.IndestructiblePrice);
				flag = true;
				text2 = Language.HGPayQuestion;
			}
		}
		else
		{
			num = buyWeapon.CurrentWeapon.price;
			if (buyWeapon.CurrentWeapon.isPremium)
			{
				text = Language.HGRent + " ";
				text2 = Language.HGRentQuestion;
				flag = true;
			}
			else if (Main.UserInfo.skillUnlocked(Skills.car_weap))
			{
				num = (int)Godot.Mathf.Round((float)num * 0.8f);
			}
			empty = Language.HGWeapon;
			if (buyWeapon.CurrentWeapon.isPremium)
			{
				if (buyType == BuyTypes.PISTOL)
				{
					ui.Picture(new Vector2(76f, 58f), pistolFrame);
					ui.TextField(new Rect(82f, 98f, 100f, 20f), buyWeapon.CurrentWeapon.ShortName, 14);
					ui.Picture(new Vector2(108f, 64f), gui.weapon_unlocked[(int)buyWeapon.CurrentWeapon.type]);
					for (int i = 0; i < buyWeapon.CurrentWeapon.rentPrice.Length; i++)
					{
						Texture2D texture2D2 = ((i != selectIndex) ? checkbox[0] : checkbox[1]);
						if (ui.Button(new Vector2(263f, 57 + i * 21), texture2D2, texture2D2, texture2D2, string.Empty).Clicked)
						{
							selectIndex = i;
						}
						ui.TextField(new Rect(293f, 57 + i * 21, 100f, 22f), buyWeapon.CurrentWeapon.rentTime[i] + " " + ((buyWeapon.CurrentWeapon.rentTime[i] != 1) ? Language.Days_dney : Language.Day));
						ui.TextField(new Rect(288f, 57 + i * 21, 100f, 22f), buyWeapon.CurrentWeapon.GetRentPrice(i), 16, "#fbc421", TextAnchor.UpperRight);
						ui.Picture(new Vector2(389f, 57 + i * 21), gui.gldIcon);
						if (selectIndex < 3)
						{
							num = buyWeapon.CurrentWeapon.GetRentPrice(selectIndex);
						}
					}
				}
				else
				{
					ui.Picture(new Vector2(rect.width / 2f - (float)(gui.weapon_unlocked[(int)buyWeapon.CurrentWeapon.type].width / 2) - 79f, rect.height / 2f - (float)(gui.weapon_unlocked[(int)buyWeapon.CurrentWeapon.type].height / 2) - 16f), gui.weapon_unlocked[(int)buyWeapon.CurrentWeapon.type]);
					ui.Picture(new Vector2(25f, 56f), weaponFrame);
					ui.TextField(new Rect(32f, 95f, 100f, 20f), buyWeapon.CurrentWeapon.ShortName, 14);
					for (int j = 0; j < buyWeapon.CurrentWeapon.rentPrice.Length; j++)
					{
						Texture2D texture2D3 = ((j != selectIndex) ? checkbox[0] : checkbox[1]);
						if (ui.Button(new Vector2(263f, 57 + j * 21), texture2D3, texture2D3, texture2D3, string.Empty).Clicked)
						{
							selectIndex = j;
						}
						ui.TextField(new Rect(293f, 57 + j * 21, 100f, 22f), buyWeapon.CurrentWeapon.rentTime[j] + " " + ((buyWeapon.CurrentWeapon.rentTime[j] != 1) ? Language.Days_dney : Language.Day));
						ui.TextField(new Rect(288f, 57 + j * 21, 100f, 22f), buyWeapon.CurrentWeapon.GetRentPrice(j), 16, "#fbc421", TextAnchor.UpperRight);
						ui.Picture(new Vector2(389f, 57 + j * 21), gui.gldIcon);
						if (selectIndex < 3)
						{
							num = buyWeapon.CurrentWeapon.GetRentPrice(selectIndex);
						}
					}
				}
				ui.Picture(new Vector2(26f, 123f), yellowStripe);
				int market_amount = Main.UserInfo.weaponsStates[(int)buyWeapon.CurrentWeapon.type].market_amount;
				ui.TextField(new Rect(32f, 123f, 200f, 22f), (market_amount <= 0) ? Language.HGNotAvaliable : (Language.HGAvaliable + ": " + market_amount), 16, (market_amount <= 0) ? "#FF3333" : "#FFFFFF");
				if (market_amount > 0)
				{
					Texture2D texture2D4 = ((selectIndex != 4) ? checkbox[0] : checkbox[1]);
					if (ui.Button(new Vector2(263f, 125f), texture2D4, texture2D4, texture2D4, string.Empty).Clicked)
					{
						selectIndex = 4;
					}
				}
				else
				{
					ui.Button(new Vector2(263f, 125f), checkbox[2], checkbox[2], checkbox[2], string.Empty);
					if (selectIndex == 4)
					{
						selectIndex = 0;
						num = buyWeapon.CurrentWeapon.GetRentPrice(selectIndex);
					}
				}
				ui.TextField(new Rect(293f, 123f, 100f, 22f), Language.ForeverNormal);
				ui.TextField(new Rect(288f, 123f, 100f, 22f), buyWeapon.CurrentWeapon.getPermanentPrice, 16, "#fbc421", TextAnchor.UpperRight);
				ui.Picture(new Vector2(389f, 123f), gui.gldIcon);
				if (selectIndex == 4)
				{
					num = buyWeapon.CurrentWeapon.getPermanentPrice;
					text = Language.HGPremiumBuy + " ";
					text2 = ((market_amount <= 0) ? string.Empty : Language.HGBuyQuestion);
				}
			}
			else
			{
				ui.Picture(new Vector2(rect.width / 2f - (float)(gui.weapon_unlocked[(int)buyWeapon.CurrentWeapon.type].width / 2), rect.height / 2f - (float)(gui.weapon_unlocked[(int)buyWeapon.CurrentWeapon.type].height / 2) - 10f), gui.weapon_unlocked[(int)buyWeapon.CurrentWeapon.type]);
				if (buyType == BuyTypes.PISTOL)
				{
					ui.Picture(new Vector2(rect.width / 2f - (float)(pistolFrame.width / 2) + 2f, rect.height / 2f - (float)(pistolFrame.height / 2) - 10f), pistolFrame);
					ui.TextField(new Rect(rect.width / 2f - (float)(pistolFrame.width / 2) + 7f, rect.height / 2f, 100f, 20f), buyWeapon.CurrentWeapon.ShortName, 14);
				}
				else
				{
					ui.Picture(new Vector2(rect.width / 2f - (float)(weaponFrame.width / 2) + 2f, rect.height / 2f - (float)(weaponFrame.height / 2) - 10f), weaponFrame);
					ui.TextField(new Rect(rect.width / 2f - (float)(weaponFrame.width / 2) + 7f, rect.height / 2f, 100f, 20f), buyWeapon.CurrentWeapon.ShortName, 14);
				}
			}
		}
		bool flag2 = false;
		if (flag)
		{
			if (Main.UserInfo.GP >= num)
			{
				flag2 = true;
			}
		}
		else if (Main.UserInfo.CR >= num)
		{
			flag2 = true;
		}
		ui.TextField(new Rect(30f, 22f, 300f, 40f), text + empty, 18);
		if (flag)
		{
			if (flag2)
			{
				ui.TextField(new Rect(120f, 140f, 100f, 40f), text2, 15, "#999999", TextAnchor.LowerRight);
			}
		}
		else if (flag2)
		{
			ui.TextField(new Rect(270f, 112f, 100f, 40f), text2, 15, "#999999", TextAnchor.LowerRight);
		}
		if (flag2 && !flag)
		{
			ui.Picture(new Vector2(24f, 130f), lowBar);
		}
		ui.TextField(new Rect(30f, 150f, 100f, 40f), Language.Price, 25, (!flag2) ? "#FF0000" : "#FFFFFF", TextAnchor.MiddleLeft);
		MainGUI mainGUI = gui;
		Rect rect2 = new Rect(85f, 150f, 100f, 40f);
		string text3 = Helpers.SeparateNumericString(num.ToString());
		string textColor;
		if (flag2)
		{
			textColor = ((!flag) ? "#FFFFFF" : "#fbc421");
		}
		else
		{
			textColor = "#FF0000";
		}
		ui.TextField(rect2, text3, 25, textColor, TextAnchor.MiddleLeft);
		ui.Picture(new Vector2(82f + ui.CalcWidth(Helpers.SeparateNumericString(num.ToString()), gui.fontDNC57, 25), (!flag) ? 157 : 158), (!flag) ? crIcon : gui.gldIcon);
		if (flag2)
		{
			if (num > 0 && ui.Button(new Vector2(227f, 151f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.Yes, 15, "#FFFFFF", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, (!repair) ? gui.buy_sound : gui.repair_sound).Clicked && !alreadyClicked)
			{
				alreadyClicked = true;
				if (repair)
				{
					if (makeUndestructible)
					{
						Main.AddDatabaseRequest<MakeUndestructable>(new object[1] { (int)buyWeapon.CurrentWeapon.type });
					}
					else
					{
						Main.AddDatabaseRequest<RepairWeapon>(new object[2]
						{
							(int)buyWeapon.CurrentWeapon.type,
							statedelta
						});
						statedelta = 0;
					}
				}
				else
				{
					Main.AddDatabaseRequest<UnlockWeapon>(new object[2]
					{
						(int)buyWeapon.CurrentWeapon.type,
						(!flag) ? (-1) : selectIndex
					});
				}
				Hide();
			}
			if (isTutorial)
			{
				UiState.enabled = false;
			}
			if (ui.Button(new Vector2(321f, 151f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.No, 15, "#FFFFFF").Clicked)
			{
				Hide();
				statedelta = 0;
			}
			UiState.enabled = true;
		}
		else
		{
			if (ui.Button(new Vector2(200f, 157f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.FillUpBalance, 15, "#FFFFFF").Clicked)
			{
				EventFactory.Call("ShowBankGUI");
			}
			ui.Picture(new Vector2(24f, 130f), lowBarRed);
		}
		if (isTutorial)
		{
			UiState.enabled = false;
		}
		if (ui.Button(new Vector2(333f, 21f), gui.server_window[3], gui.server_window[4], null, string.Empty).Clicked)
		{
			Hide();
			statedelta = 0;
		}
		UiState.enabled = true;
		ui.EndGroup();
	}
}
