using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanSkills : AbstractClanPage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public static int Rent_price;

	public static int Rent_end;

	private bool showHint;

	private int hintXpos;

	private int hintYpos;

	private int onHoverSkillID;

	private int[] selectedSkill = new int[2] { -1, -1 };

	private ButtonState btnState;

	private int currentSkill = -1;

	private float refreshTimer;

	public static bool requestSended;

	private DetailClanInfo clanInfo = new DetailClanInfo();

	private ShortClanInfo _shortClanInfo;

	private UiStyleState tmpStyle = new UiStyleState();

	private int[,] clanSkills = new int[9, 7]
	{
		{ 30, -1, 3, 6, 24, -1, -1 },
		{ 0, -1, 4, 7, 25, -1, -1 },
		{ -1, -1, 5, 8, 26, -1, -1 },
		{ -1, -1, -1, -1, 27, -1, -1 },
		{ 1, -1, -1, -1, -1, -1, -1 },
		{ 2, 9, 12, 15, 18, 21, -1 },
		{ 31, 10, 13, 16, 19, 22, -1 },
		{ 29, 11, 14, 17, 20, 23, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 }
	};

	public override void OnStart()
	{
		requestSended = false;
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (_shortClanInfo == null || !requestSended)
		{
			_shortClanInfo = new ShortClanInfo();
			_shortClanInfo.clanID = Main.UserInfo.clanID;
			_shortClanInfo.ReloadAdditionInfo(() =>
			{
				clanInfo = _shortClanInfo.DetailInfo;
			}, () =>
			{
			}, forceReload: true);
			requestSended = true;
		}
		DrawGrid(ref clanSkills, ref ClanSystemWindow.I.Textures.clanSkillsGrid);
		DrawBalanceInfo(445f, 80f);
		DrawSkillInfo(385f, 300f, currentSkill);
	}

	public override void OnUpdate()
	{
	}

	private void DrawGrid(ref int[,] grid, ref Texture2D TextureGrid)
	{
		ui.DrawTexture(new Rect(50f, 100f, TextureGrid.width, TextureGrid.height), TextureGrid);
		DrawClanSkills(ref grid, ref selectedSkill);
	}

	private void DrawClanSkills(ref int[,] grid, ref int[] selectedSkill)
	{
		showHint = false;
		int num = 0;
		int num2 = 0;
		int num3 = 50;
		int num4 = 100;
		int width = ClanSystemWindow.I.Textures.clanSkills[0].width;
		int height = ClanSystemWindow.I.Textures.clanSkills[0].height;
		for (int i = 0; i < 9; i++)
		{
			for (int j = 0; j < 7; j++)
			{
				if (grid[i, j] == -1 || grid[i, j] >= ClanSystemWindow.I.Textures.clanSkills.Length)
				{
					continue;
				}
				num = num3 - 24 + (height + 10) * j;
				num2 = num4 - 24 + height * i;
				ui.DrawTexture(new Rect(num, num2, width, height), ClanSystemWindow.I.Textures.clanSkills[grid[i, j]]);
				if ((selectedSkill[0] != i || selectedSkill[1] != j) && !isMayUnlock(grid[i, j]) && !isSkillUnlock(grid[i, j]))
				{
					ui.DrawTexture(new Rect(num, num2 + 1, CarrierGUI.I.Class_skill_button[4].width, CarrierGUI.I.Class_skill_button[4].height), CarrierGUI.I.Class_skill_button[4]);
				}
				else if (!Main.UserInfo.ClanSkillsInfos[grid[i, j]].IsUnlocked && isMayUnlock(grid[i, j]))
				{
					ui.color = Colors.alpha(Color.white, CarrierGUI.I.visibility * Godot.Mathf.Abs(Godot.Mathf.Sin((CW.Port.GameTime.realtimeSinceStartup))));
					ui.DrawTexture(new Rect(num, num2 + 1, CarrierGUI.I.Class_skill_button[7].width, CarrierGUI.I.Class_skill_button[7].height), CarrierGUI.I.Class_skill_button[7]);
					ui.color = Colors.alpha(Color.white, CarrierGUI.I.visibility);
				}
				if (Main.UserInfo.ClanSkillsInfos[grid[i, j]].IsPremium)
				{
					ui.DrawTexture(new Rect(num, num2 + 1, CarrierGUI.I.Class_skill_button[2].width, CarrierGUI.I.Class_skill_button[2].height), CarrierGUI.I.Class_skill_button[2]);
				}
				if (Main.UserInfo.ClanSkillsInfos[grid[i, j]].IsUnlocked)
				{
					ui.DrawTexture(new Rect(num, num2 + 1, CarrierGUI.I.Class_skill_button[5].width, CarrierGUI.I.Class_skill_button[5].height), CarrierGUI.I.Class_skill_button[5]);
				}
				btnState = ui.Button(new Vector2(num, num2), null, CarrierGUI.I.Class_skill_button[1], null, string.Empty);
				if (btnState.Clicked)
				{
					selectedSkill[0] = i;
					selectedSkill[1] = j;
					currentSkill = grid[i, j];
				}
				if (btnState.Hover)
				{
					if (!Main.UserInfo.ClanSkillsInfos[grid[i, j]].IsUnlocked)
					{
						ui.DrawTexture(new Rect(num + 28, num2 + 24, CarrierGUI.I.Class_skill_button[6].width, CarrierGUI.I.Class_skill_button[6].height), CarrierGUI.I.Class_skill_button[6]);
					}
					if (Main.UserInfo.ClanSkillsInfos[grid[i, j]].RentEnd > 0)
					{
						onHoverSkillID = (int)Main.UserInfo.ClanSkillsInfos[grid[i, j]].Type;
						hintXpos = num;
						hintYpos = num2;
						showHint = true;
					}
				}
			}
		}
		if (selectedSkill[0] != -1 && selectedSkill[1] != -1)
		{
			ui.DrawTexture(new Rect(num3 - 58 + (width + 10) * selectedSkill[1], num4 - 58 + height * selectedSkill[0], CarrierGUI.I.Class_skill_button[3].width, CarrierGUI.I.Class_skill_button[3].height), CarrierGUI.I.Class_skill_button[3]);
		}
		if (showHint)
		{
			ShowHint(MainGUI.Instance.SecondsToStringHHHMMSS(Main.UserInfo.ClanSkillsInfos[onHoverSkillID].RentEnd - HtmlLayer.serverUtc));
		}
	}

	private bool isMayUnlock(int i)
	{
		if (Main.UserInfo.ClanSkillsInfos[i].Requirements == null)
		{
			return true;
		}
		if (Main.UserInfo.ClanSkillsInfos[i].Requirements.Length > 0)
		{
			for (int j = 0; j < Main.UserInfo.ClanSkillsInfos[i].Requirements.Length; j++)
			{
				if (Main.UserInfo.ClanSkillsInfos[(int)Main.UserInfo.ClanSkillsInfos[i].Requirements[j]].IsUnlocked)
				{
					return true;
				}
			}
		}
		return false;
	}

	private bool isSkillUnlock(int i)
	{
		if (i < Main.UserInfo.ClanSkillsInfos.Length)
		{
			return Main.UserInfo.ClanSkillsInfos[i].IsUnlocked;
		}
		return false;
	}

	private bool isMayBuy(int i)
	{
		if ((int)Main.UserInfo.ClanSkillsInfos[i].PriceCR <= (int)Main.UserInfo.CR && (int)Main.UserInfo.ClanSkillsInfos[i].PriceGP <= (int)Main.UserInfo.GP)
		{
			return true;
		}
		return false;
	}

	private void ShowHint(string str)
	{
		ui.DrawTexture(new Rect(hintXpos + 48, hintYpos + 5, ui.CalcWidth(str, MainGUI.Instance.fontTahoma, 9) - 3f, 11f), MainGUI.Instance.black);
		ui.Label(new Rect(hintXpos + 48, hintYpos + 5, 100f, 10f), str, ClanSystemWindow.I.Styles.styleWhiteTahomaLable);
	}

	private void DrawBalanceInfo(float xPos, float yPos)
	{
		ui.DrawTexture(new Rect(xPos, yPos, ClanSystemWindow.I.Textures.clanBalanceBack.width, ClanSystemWindow.I.Textures.clanBalanceBack.height), ClanSystemWindow.I.Textures.clanBalanceBack);
		ui.Label(new Rect(xPos + 40f, yPos + 5f, 200f, 20f), Language.ClansBalance, ClanSystemWindow.I.Styles.styleWhiteLabel14);
		if (refreshTimer < (CW.Port.GameTime.realtimeSinceStartup) && ui.Button(new Rect(xPos + 177f, yPos + 3.5f, 28f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleJoinRefreshBtn))
		{
			refreshTimer = (CW.Port.GameTime.realtimeSinceStartup) + 10f;
			requestSended = false;
		}
		ui.DrawTexture(new Rect(xPos + 182f, yPos + 5.5f, ClanSystemWindow.I.Textures.refreshIcon.width, ClanSystemWindow.I.Textures.refreshIcon.height), ClanSystemWindow.I.Textures.refreshIcon);
		if (Main.IsGameLoaded || Main.UserInfo.currentLevel < 20)
		{
			UiState.enabled = false;
		}
		if (ui.Button(new Rect(xPos + 202f, yPos + 3f, 37f, 26f), string.Empty, ClanSystemWindow.I.Styles.styleAddBalanceBtn))
		{
			if (!PopupGUI.IsAnyPopupShow)
			{
				ClanSystemWindow.I.crToClan = 0;
				ClanSystemWindow.I.gpToClan = 0;
			}
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.ClansPopupBalance, string.Empty, () =>
			{
				clanInfo.clanCR += ClanSystemWindow.I.crToClan;
				clanInfo.clanGP += ClanSystemWindow.I.gpToClan;
				ClanSystemWindow.I.crToClan = 0;
				ClanSystemWindow.I.gpToClan = 0;
			}, PopupState.fillUpClanBalance, false, true));
		}
		UiState.enabled = true;
		ClanSystemWindow.I.Styles.styleWhiteLabel16.fontSize = 18;
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleRight;
		ui.Label(new Rect(xPos, yPos + 32f, 95f, 20f), Helpers.SeparateNumericString(clanInfo.clanCR.ToString()), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.DrawTexture(new Rect(xPos + 100f, yPos + 30f, MainGUI.Instance.crIcon.width, MainGUI.Instance.crIcon.height), MainGUI.Instance.crIcon);
		ui.Label(new Rect(xPos, yPos + 56f, 95f, 20f), Helpers.SeparateNumericString(clanInfo.clanGP.ToString()), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.DrawTexture(new Rect(xPos + 101f, yPos + 54f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.fontSize = 38;
		ui.Label(new Rect(xPos + 77f, yPos + 33f, 100f, 38f), Helpers.SeparateNumericString(clanInfo.clanBG.ToString()), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.DrawTexture(new Rect(xPos + 180f, yPos + 35f, MainGUI.Instance.bgIcon.width, MainGUI.Instance.bgIcon.height), MainGUI.Instance.bgIcon);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.fontSize = 16;
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
		if (Main.IsGameLoaded)
		{
			Helpers.Hint(new Rect(xPos + 202f, yPos + 3f, 37f, 26f), Language.ClansExpSliderInGameHint, ClanSystemWindow.I.Styles.styleWhiteLabel14MC, Helpers.HintAlignment.Rigth, 0f, 40f);
		}
		else if (Main.UserInfo.currentLevel < 20)
		{
			Helpers.Hint(new Rect(xPos + 202f, yPos + 3f, 37f, 26f), Language.ClansBalanceHint, ClanSystemWindow.I.Styles.styleWhiteLabel14MC, Helpers.HintAlignment.Rigth, 0f, 40f);
		}
	}

	private void DrawSkillInfo(float xPos, float yPos, int currentSkill)
	{
		int width = ClanSystemWindow.I.Textures.clanSkills[0].width;
		int height = ClanSystemWindow.I.Textures.clanSkills[0].height;
		ui.DrawTexture(new Rect(xPos, yPos, ClanSystemWindow.I.Textures.clanSkillsDescriptionBack.width, ClanSystemWindow.I.Textures.clanSkillsDescriptionBack.height), ClanSystemWindow.I.Textures.clanSkillsDescriptionBack);
		if (currentSkill == -1)
		{
			return;
		}
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleCenter;
		ui.Label(new Rect(xPos + 70f, yPos + 2f, 215f, 20f), Main.UserInfo.ClanSkillsInfos[currentSkill].Name, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
		ClanSystemWindow.I.Styles.styleWhiteLabel14.fontSize = 12;
		tmpStyle.textColor = ClanSystemWindow.I.Styles.styleWhiteLabel14.normal.textColor;
		ClanSystemWindow.I.Styles.styleWhiteLabel14.normal.textColor = Colors.RadarGreen;
		ui.Label(new Rect(xPos + 70f, yPos + 95f, 50f, 20f), Language.CarrBonus.ToUpper(), ClanSystemWindow.I.Styles.styleWhiteLabel14);
		ClanSystemWindow.I.Styles.styleWhiteLabel14.normal.textColor = Colors.RadarBlue;
		ui.Label(new Rect(xPos + 70f, yPos + 155f, 50f, 20f), Language.Cost.ToUpper(), ClanSystemWindow.I.Styles.styleWhiteLabel14);
		ClanSystemWindow.I.Styles.styleWhiteLabel14.fontSize = 14;
		ClanSystemWindow.I.Styles.styleWhiteLabel14.normal.textColor = tmpStyle.textColor;
		ClanSystemWindow.I.Styles.styleWhiteLabel14.wordWrap = true;
		ClanSystemWindow.I.Styles.styleWhiteLabel14.alignment = TextAnchor.UpperLeft;
		ui.Label(new Rect(xPos + 70f, yPos + 25f, 210f, 100f), Main.UserInfo.ClanSkillsInfos[currentSkill].Function, ClanSystemWindow.I.Styles.styleWhiteLabel14);
		ui.Label(new Rect(xPos + 70f, yPos + 115f, 175f, 40f), Main.UserInfo.ClanSkillsInfos[currentSkill].Bonus, ClanSystemWindow.I.Styles.styleWhiteLabel14);
		ClanSystemWindow.I.Styles.styleWhiteLabel14.wordWrap = false;
		ClanSystemWindow.I.Styles.styleWhiteLabel14.alignment = TextAnchor.MiddleLeft;
		ui.DrawTexture(new Rect(xPos + 245f, yPos + 104f, width, height), ClanSystemWindow.I.Textures.clanSkills[currentSkill]);
		if (!Main.UserInfo.ClanSkillsInfos[currentSkill].IsUnlocked)
		{
			if (Main.UserInfo.ClanSkillsInfos[currentSkill].IsPremium)
			{
				if (Main.UserInfo.ClanSkillsInfos[currentSkill].RentPrice == null)
				{
					ui.Label(new Rect(xPos + 65f, yPos + 187f, 100f, 25f), Helpers.SeparateNumericString(Main.UserInfo.ClanSkillsInfos[currentSkill].PriceGP.Value.ToString("F0")), ClanSystemWindow.I.Styles.styleGoldLabel);
				}
				else
				{
					ui.Label(new Rect(xPos + 65f, yPos + 187f, 100f, 25f), Helpers.SeparateNumericString(Main.UserInfo.ClanSkillsInfos[currentSkill].RentPrice[0].ToString("F0")), ClanSystemWindow.I.Styles.styleGoldLabel);
				}
				ui.DrawTexture(new Rect(xPos + 170f, yPos + 188f, MainGUI.Instance.crIcon.width, MainGUI.Instance.crIcon.height), MainGUI.Instance.gldIcon);
			}
			else
			{
				ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleRight;
				ClanSystemWindow.I.Styles.styleWhiteLabel16.fontSize = 20;
				if (Main.UserInfo.ClanSkillsInfos[currentSkill].RentPrice == null)
				{
					ui.Label(new Rect(xPos + 65f, yPos + 187f, 100f, 25f), Helpers.SeparateNumericString(Main.UserInfo.ClanSkillsInfos[currentSkill].PriceCR.Value.ToString("F0")), ClanSystemWindow.I.Styles.styleWhiteLabel16);
				}
				else
				{
					ui.Label(new Rect(xPos + 65f, yPos + 187f, 100f, 25f), Helpers.SeparateNumericString(Main.UserInfo.ClanSkillsInfos[currentSkill].RentPrice[0].ToString("F0")), ClanSystemWindow.I.Styles.styleWhiteLabel16);
				}
				ui.DrawTexture(new Rect(xPos + 170f, yPos + 188f, MainGUI.Instance.crIcon.width, MainGUI.Instance.crIcon.height), MainGUI.Instance.crIcon);
				ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
				ClanSystemWindow.I.Styles.styleWhiteLabel16.fontSize = 16;
			}
		}
		if (!Main.UserInfo.ClanSkillsInfos[currentSkill].IsUnlocked && isMayUnlock(currentSkill) && (Main.UserInfo.IsClanLeader || Main.UserInfo.ClanRole == Role.lt))
		{
			if (!Main.IsGameLoaded)
			{
				if (!ui.Button(new Rect(xPos + 192f, yPos + 176f, 104f, 48f), Language.Unlock, ClanSystemWindow.I.Styles.styleUnlockSkillBtn))
				{
					return;
				}
				EventFactory.Call("ShowPopup", new Popup(args: new object[2] { currentSkill, clanInfo }, ID: WindowsID.Invite, Title: Main.UserInfo.ClanSkillsInfos[currentSkill].Name, Desc: string.Empty, action: () =>
				{
					if (Main.UserInfo.ClanSkillsInfos[currentSkill].RentPrice != null)
					{
						if (Main.UserInfo.ClanSkillsInfos[currentSkill].IsPremium)
						{
							clanInfo.clanGP -= Rent_price;
						}
						else
						{
							clanInfo.clanCR -= Rent_price;
						}
					}
					clanInfo.clanCR -= (int)Main.UserInfo.ClanSkillsInfos[currentSkill].PriceCR;
					DetailClanInfo detailClanInfo = clanInfo;
					detailClanInfo.clanGP -= Main.UserInfo.ClanSkillsInfos[currentSkill].PriceGP;
				}, pState: PopupState.unlockClanSkill));
			}
			else if (isMayUnlock(currentSkill))
			{
				ClanSystemWindow.I.Styles.styleRedLabel.alignment = TextAnchor.MiddleCenter;
				ui.Label(new Rect(xPos + 200f, yPos + 180f, 80f, 40f), Language.CarrYouInTheBattle, ClanSystemWindow.I.Styles.styleRedLabel);
				ClanSystemWindow.I.Styles.styleRedLabel.alignment = TextAnchor.MiddleLeft;
			}
		}
		else if (Main.UserInfo.ClanSkillsInfos[currentSkill].IsUnlocked && Main.UserInfo.ClanSkillsInfos[currentSkill].RentTime == null)
		{
			ui.Label(new Rect(xPos + 70f, yPos + 190f, 100f, 20f), Language.CarrUnlocked, ClanSystemWindow.I.Styles.styleWhiteLabel14);
		}
		else if (Main.UserInfo.ClanSkillsInfos[currentSkill].RentTime != null && Main.UserInfo.ClanSkillsInfos[currentSkill].IsUnlocked)
		{
			int seconds = Main.UserInfo.ClanSkillsInfos[currentSkill].RentEnd - HtmlLayer.serverUtc;
			ui.Label(new Rect(xPos + 70f, yPos + 190f, 100f, 20f), Language.CarrRentTime, ClanSystemWindow.I.Styles.styleWhiteLabel14);
			ui.DrawTexture(new Rect(xPos + 165f, yPos + 185f, CarrierGUI.I.stats[1].width, CarrierGUI.I.stats[1].height), CarrierGUI.I.stats[1]);
			ui.Label(new Rect(xPos + 200f, yPos + 190f, 100f, 20f), MainGUI.Instance.SecondsToStringHHHMMSS(seconds), ClanSystemWindow.I.Styles.styleWhiteLabel14);
		}
		else if (Main.UserInfo.IsClanLeader)
		{
			UiState.enabled = false;
			ui.Button(new Rect(xPos + 192f, yPos + 176f, 104f, 48f), Language.Unlock, ClanSystemWindow.I.Styles.styleUnlockSkillBtn);
			UiState.enabled = true;
		}
		else
		{
			ClanSystemWindow.I.Styles.styleRedLabel.alignment = TextAnchor.MiddleCenter;
			ClanSystemWindow.I.Styles.styleRedLabel.fontSize = 12;
			ui.Label(new Rect(xPos + 200f, yPos + 180f, 80f, 40f), Language.ClansSkillAccess, ClanSystemWindow.I.Styles.styleRedLabel);
			ClanSystemWindow.I.Styles.styleRedLabel.fontSize = 14;
			ClanSystemWindow.I.Styles.styleRedLabel.alignment = TextAnchor.MiddleLeft;
		}
	}
}
