using System;
using System.Linq;
using Assets.Scripts.Game.Foundation;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanManagment : AbstractClanPage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private ShortClanInfo _shortClanInfo;

	private DetailClanInfo yourClan = new DetailClanInfo();

	private eTimer expTimer = new eTimer();

	private float expPreviousState;

	private float _reupdateTimer;

	public static bool UpdateByChangeRole;

	private readonly CreepingLine _creepingLine = new CreepingLine();

	private void GenerateListForLead()
	{
		ClanSystemWindow.I.Lists.LeadMemberList.Clear();
		for (int i = 0; i < yourClan.RequestList.Length; i++)
		{
			((LeadMemberList)ClanSystemWindow.I.Lists.LeadMemberList).AddRequests(new RequestInfoBar((LeadMemberList)ClanSystemWindow.I.Lists.LeadMemberList, yourClan.RequestList[i]));
		}
		for (int j = 0; j < yourClan.MemberList.Length; j++)
		{
			ClanSystemWindow.I.Lists.LeadMemberList.Add(new CurrentInfoBar(ClanSystemWindow.I.Lists.LeadMemberList, yourClan.MemberList[j]));
		}
		((LeadMemberList)ClanSystemWindow.I.Lists.LeadMemberList).RefreshTitles();
	}

	private void GenereteListForMember()
	{
		ClanSystemWindow.I.Lists.LeadMemberList.Clear();
		for (int i = 0; i < yourClan.MemberList.Length; i++)
		{
			ClanSystemWindow.I.Lists.LeadMemberList.Add(new PlayerInfoBar(yourClan.MemberList[i]));
		}
	}

	public void DrawLabelOverButton(float x, float y1, float y2, float width, float heigth, string upperStr, string lowerStr)
	{
		ui.Label(new Rect(x, y1 + 0.5f, width, heigth), upperStr, ClanSystemWindow.I.Styles.styleBtnLabel);
		ui.Label(new Rect(x - 2f, y2 + 0.5f, width, heigth), lowerStr, ClanSystemWindow.I.Styles.styleBtnLabel);
		ui.Label(new Rect(x, y1, 80f, 20f), upperStr, ClanSystemWindow.I.Styles.styleBlackLabel);
		ui.Label(new Rect(x - 2f, y2, 80f, 20f), lowerStr, ClanSystemWindow.I.Styles.styleBlackLabel);
	}

	public void DrawInformation()
	{
		ui.TextLabel(new Rect(35f, 55f, 100f, 25f), yourClan.clanTag, 12, "#" + ((yourClan.clanTagColor.Length >= 6) ? (yourClan.clanTagColor + "_Micra") : "ffffff_Micra"), TextAnchor.MiddleLeft);
		ui.Label(new Rect(35f + ui.CalcWidth(yourClan.clanTag, MainGUI.Instance.fontMicra, 12), 56f, 300f, 25f), yourClan.clanName, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		if (Main.UserInfo.IsClanLeader && ui.Button(new Rect(255f, 56f, 34f, 24f), string.Empty, ClanSystemWindow.I.Styles.ClanEditBtn))
		{
			EventFactory.Call("ShowPopup", new Popup(args: new object[3] { yourClan.clanURL, yourClan.clanTagColor, yourClan.clanGP }, ID: WindowsID.EditClanInfo, Title: Language.ClansEditPopupHeader, Desc: string.Empty, action: () =>
			{
			}, pState: PopupState.editClanInfo));
		}
		ui.DrawTexture(new Rect(25f, 110f, 230f, 73f), ClanSystemWindow.I.Textures.clanLeadBG);
		ui.DrawTexture(new Rect(265f, 115f, 25f, 12f), ClanSystemWindow.I.Textures.exp);
		ClanSystemWindow.I.Styles.styleWhiteLabel14.fontSize = 16;
		ClanSystemWindow.I.Styles.styleGrayLabel14Left.fontSize = 16;
		ui.Label(new Rect(292f, 113f, 150f, 18f), Helpers.SeparateNumericString(yourClan.clanExp.ToString("F0")), ClanSystemWindow.I.Styles.styleWhiteLabel14);
		ui.Label(new Rect(287f + ui.CalcWidth(Helpers.SeparateNumericString(yourClan.clanExp.ToString("0")), MainGUI.Instance.fontDNC57, 16), 113f, 150f, 18f), "/" + Helpers.SeparateNumericString(yourClan.nextLevelExp.ToString("F0")), ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ClanSystemWindow.I.Styles.styleWhiteLabel14.fontSize = 14;
		ClanSystemWindow.I.Styles.styleGrayLabel14Left.fontSize = 14;
		_creepingLine.DrawAt(new Rect(25f, 191f, 658f, 30f), Main.UserInfo.ClanRole > Role.officer);
		ui.DrawTexture(new Rect(25f, 225f, 660f, 25f), ClanSystemWindow.I.Textures.narrowStripe);
		if (ClanSystemWindow.I.controller.SelectedTab == ClanSystemWindow.I.controller.TabManagment)
		{
			if (Main.UserInfo.ClanRole > Role.contractor)
			{
				ui.Label(new Rect(5f, 225f, 100f, 25f), Language.CarrPlace, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(50f, 225f, 100f, 25f), Language.CarrLVL, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(80f, 225f, 100f, 25f), Language.CarrItemName, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(200f, 225f, 100f, 25f), Language.ClansTableContribution, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(275f, 225f, 100f, 25f), Language.CarrKills, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(348f, 225f, 100f, 25f), Language.ClansTableDiff, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(440f, 225f, 100f, 25f), Language.CarrReputation, ClanSystemWindow.I.Styles.ListHeaderLabel);
			}
			else
			{
				ui.Label(new Rect(5f, 225f, 100f, 25f), Language.CarrPlace, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(50f, 225f, 100f, 25f), Language.CarrLVL, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(100f, 225f, 100f, 25f), Language.CarrItemName, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(240f, 225f, 100f, 25f), Language.ClansTableContribution, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(315f, 225f, 100f, 25f), Language.CarrKills, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(425f, 225f, 100f, 25f), Language.ClansTableDiff, ClanSystemWindow.I.Styles.ListHeaderLabel);
				ui.Label(new Rect(560f, 225f, 100f, 25f), Language.CarrReputation, ClanSystemWindow.I.Styles.ListHeaderLabel);
			}
		}
		if (ClanSystemWindow.I.controller.SelectedTab != ClanSystemWindow.I.controller.TabInfo)
		{
			if (_reupdateTimer < (CW.Port.GameTime.realtimeSinceStartup) && ui.Button(new Rect(653f, 227f, 28f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleJoinRefreshBtn))
			{
				_reupdateTimer = (CW.Port.GameTime.realtimeSinceStartup) + 5f;
				ReloadInfo(force: true);
			}
			if (UpdateByChangeRole)
			{
				UpdateByChangeRole = false;
				ReloadInfo(force: true);
			}
			ui.DrawTexture(new Rect(658f, 229f, ClanSystemWindow.I.Textures.refreshIcon.width, ClanSystemWindow.I.Textures.refreshIcon.height), ClanSystemWindow.I.Textures.refreshIcon);
		}
		int currentMemberCount = yourClan.currentMemberCount;
		int maxMemberCount = yourClan.maxMemberCount;
		ui.Label(new Rect(368f, 128f, 50f, 25f), currentMemberCount.ToString("F0"), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ClanSystemWindow.I.Styles.styleGrayLabel.fontSize = 16;
		ui.Label(new Rect(368f + ui.CalcWidth(currentMemberCount.ToString("F0"), MainGUI.Instance.fontDNC57, 12), 128f, 50f, 25f), "/" + maxMemberCount.ToString("F0"), ClanSystemWindow.I.Styles.styleGrayLabel);
		ClanSystemWindow.I.Styles.styleGrayLabel.fontSize = 18;
		ui.Label(new Rect(368f, 164f, 50f, 25f), yourClan.raceWins.ToString("0"), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		float num = Math.Max(2f, Godot.Mathf.Floor(currentMemberCount / 10));
		string text = yourClan.MemberList.Count((ClanMemberInfo info) => info.role == 2).ToString("0") + " /" + num.ToString("0");
		ui.Label(new Rect(368f, 146f, 50f, 25f), text, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.DrawTexture(new Rect(27f, 112f, 50f, 50f), ClanSystemWindow.I.Textures.avatar);
		ui.DrawTexture(new Rect(85f, 115f, 29f, 38f), MainGUI.Instance.rank_icon[yourClan.leaderLevel]);
		if (yourClan.leaderClass != 0)
		{
			ui.DrawTexture(new Rect(110f, 110f, 31f, 32f), ClanSystemWindow.I.Textures.statsClass[yourClan.leaderClass - 1]);
			ui.TextField(new Rect(135f, 115f, 200f, 20f), yourClan.leaderNick, 16, yourClan.leaderNickColor, TextAnchor.MiddleLeft);
		}
		else
		{
			ui.TextField(new Rect(118f, 115f, 200f, 20f), yourClan.leaderNick, 16, yourClan.leaderNickColor, TextAnchor.MiddleLeft);
		}
		ui.Label(new Rect(118f, 133f, 200f, 20f), MainGUI.Instance.FormatedUserName(yourClan.leaderFName, yourClan.leaderLName), ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		if (yourClan.leaderID != Main.UserInfo.userID)
		{
			ui.VoteWidget(new Vector2(43f, 162f), yourClan.leaderID, yourClan.leaderReputation);
			if (ui.Button(new Rect(124f, 164f, 23f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleInfoBtn))
			{
				CarrierGUI.I.LoadInfo(yourClan.leaderID);
			}
			if (ui.Button(new Rect(144f, 164f, 23f, 23f), string.Empty, (!Main.UserInfo.WatchlistUsersId.Contains(yourClan.leaderID)) ? CWGUI.p.NotFavoriteButton : CWGUI.p.FavoriteButton))
			{
				object[] args = new object[7] { yourClan.leaderID, yourClan.leaderLevel, yourClan.leaderClass, yourClan.clanTag, yourClan.leaderNick, yourClan.leaderFName, yourClan.leaderLName };
				WatchlistManager.AddRemovePlayer(args);
			}
		}
		ui.DrawTexture(new Rect(175f, 168f, 20f, 12f), ClanSystemWindow.I.Textures.kd);
		ui.Label(new Rect(200f, 162f, 50f, 25f), ((yourClan.leaderDeath != 0) ? ((float)yourClan.leaderKills / (float)yourClan.leaderDeath) : ((float)yourClan.leaderKills)).ToString("F2"), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.DrawTexture(new Rect(290f, 55f, 47f, 25f), ClanSystemWindow.I.Textures.yellowBack);
		ui.Label(new Rect(290f, 55f, 47f, 25f), yourClan.clanLevel.ToString("F0"), ClanSystemWindow.I.Styles.styleLevelLabel);
		ui.Label(new Rect(290f, 65f, 47f, 10f), Language.Level.ToLower(), ClanSystemWindow.I.Styles.styleLevel);
		ui.DrawTexture(new Rect(340f, 55f, 47f, 25f), ClanSystemWindow.I.Textures.blueBack);
		string text2 = (yourClan.place + 1).ToString("F0");
		int fontSize = ClanSystemWindow.I.Styles.stylePositionLabel.fontSize;
		if (text2.Length == 5)
		{
			ClanSystemWindow.I.Styles.stylePositionLabel.fontSize = (int)((float)fontSize / 1.5f);
		}
		else if (text2.Length > 5)
		{
			ClanSystemWindow.I.Styles.stylePositionLabel.fontSize = fontSize / 2;
		}
		ui.Label(new Rect(340f, 55f, 47f, 25f), text2, ClanSystemWindow.I.Styles.stylePositionLabel);
		ClanSystemWindow.I.Styles.stylePositionLabel.fontSize = fontSize;
		ui.Label(new Rect(340f, 65f, 47f, 10f), Language.CarrPlace.ToLower(), ClanSystemWindow.I.Styles.stylePosition);
		ui.Label(new Rect(25f, 85f, 100f, 25f), Language.ClansLead, ClanSystemWindow.I.Styles.styleGrayLabel);
		if (yourClan.leaderID == Main.UserInfo.userID)
		{
			ui.Label(new Rect(95f, 85f, 100f, 25f), Language.ClansLeadYou, ClanSystemWindow.I.Styles.styleGrayLabel);
		}
		if (ClanSystemWindow.I.controller.SelectedTab == ClanSystemWindow.I.controller.TabInfo)
		{
			ui.Label(new Rect(265f, 85f, 100f, 25f), Language.ClansStats, ClanSystemWindow.I.Styles.styleGrayLabel);
		}
		else
		{
			ui.Label(new Rect(265f, 85f, 200f, 25f), Language.ClansYourStats, ClanSystemWindow.I.Styles.styleGrayLabel);
		}
		if (ClanSystemWindow.I.controller.SelectedTab != ClanSystemWindow.I.controller.TabInfo)
		{
			ui.Label(new Rect(485f, 85f, 200f, 25f), Language.ClansYourContribution, ClanSystemWindow.I.Styles.styleGrayLabel);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleRight;
			ui.Label(new Rect(597f, 86f, 50f, 25f), (Main.UserInfo.ClanEarnProc * 100f).ToString("F0") + "%", ClanSystemWindow.I.Styles.styleWhiteLabel16);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
			ui.DrawTexture(new Rect(653f, 92f, 25f, 12f), ClanSystemWindow.I.Textures.exp);
			expPreviousState = Main.UserInfo.ClanEarnProc;
			if (Main.IsGameLoaded || Main.UserInfo.currentLevel < 10)
			{
				bool enabled = UiState.enabled;
				UiState.enabled = false;
				Main.UserInfo.ClanEarnProc = ui.FloatSlider0dot00(new Vector2(488f, 115f), Main.UserInfo.ClanEarnProc, 0.1f, 0.75f);
				UiState.enabled = enabled;
				if (new Rect(483f, 114f, 195f, 13f).Contains(ui.MousePosition))
				{
					ShowExpSliderHint();
				}
			}
			else
			{
				Main.UserInfo.ClanEarnProc = ui.FloatSlider0dot00(new Vector2(488f, 115f), Main.UserInfo.ClanEarnProc, 0.1f, 0.75f);
			}
			ui.Label(new Rect(430f, 125f, 300f, 10f), Language.ClansYourContributionHint, ClanSystemWindow.I.Styles.stylePosition);
			if (Main.UserInfo.ClanEarnProc != expPreviousState)
			{
				expTimer.Start();
			}
			if (expTimer.Elapsed > 2f)
			{
				expTimer.Stop();
				Main.AddDatabaseRequestCallBack<SaveRatio>(() =>
				{
				}, () =>
				{
				}, new object[1] { Main.UserInfo.ClanEarnProc.ToString("F2") });
				Main.UserInfo.CurrentProc = Main.UserInfo.ClanEarnProc;
			}
		}
		ui.Label(new Rect(265f, 128f, 100f, 25f), Language.ClansSize, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ui.Label(new Rect(265f, 164f, 100f, 25f), Language.ClansVictory, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ui.Label(new Rect(265f, 146f, 100f, 25f), Language.Officers, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
	}

	private void ShowExpSliderHint()
	{
		Rect position = new Rect(500f, 95f, 170f, 22f);
		ui.DrawTexture(position, MainGUI.Instance.black);
		ClanSystemWindow.I.Styles.styleWhiteLabel14.alignment = TextAnchor.MiddleCenter;
		ui.Label(position, (!Main.IsGameLoaded) ? Language.ClansExpSliderHint : Language.ClansExpSliderInGameHint, ClanSystemWindow.I.Styles.styleWhiteLabel14);
		ClanSystemWindow.I.Styles.styleWhiteLabel14.alignment = TextAnchor.MiddleLeft;
	}

	public override void OnStart()
	{
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (_shortClanInfo == null)
		{
			_shortClanInfo = new ShortClanInfo();
			_shortClanInfo.clanID = Main.UserInfo.clanID;
			ReloadInfo();
		}
		if (yourClan.clanTagColor.Length < 6)
		{
			return;
		}
		DrawInformation();
		ui.DrawTexture(new Rect(473f, 70f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		if (Main.UserInfo.ClanRole > Role.contractor)
		{
			if (Main.UserInfo.ClanRole != Role.lt)
			{
				if (CWGUI.Button(new Rect(440f, 150f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
				{
					if (CVars.IsStandaloneRealm)
					{
						Godot.OS.ShellOpen(yourClan.clanURL);
					}
					else
					{
					}
				}
				DrawLabelOverButton(440f, 152f, 164f, 80f, 20f, Language.ClansHeadquarters1, Language.ClansHeadquarters2);
			}
			if (CWGUI.Button(new Rect(520f, 150f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
			{
				EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.ClansPopupDiscard, Main.UserInfo.clanID.ToString(), () =>
				{
					((LeadMemberList)ClanSystemWindow.I.Lists.LeadMemberList).ClearRequests();
				}, PopupState.discardAllRequest, false, true));
			}
			DrawLabelOverButton(520f, 152f, 164f, 80f, 20f, Language.ClansManagmentDiscard1, Language.ClansManagmentDiscard2);
			if (Main.UserInfo.ClanRole > Role.officer)
			{
				if (CWGUI.Button(new Rect(600f, 150f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
				{
					EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.ClansPopupExtend, Main.UserInfo.clanID.ToString(), () =>
					{
						ReloadInfo(force: true);
						ClanSkills.requestSended = false;
					}, PopupState.extendClan, false, true, yourClan.clanGP));
				}
				DrawLabelOverButton(600f, 152f, 164f, 80f, 20f, Language.ClansManagmentExtend, Language.ClansName);
			}
			ClanSystemWindow.I.Lists.LeadMemberList.Draw(ui);
		}
		if (Main.UserInfo.ClanRole < Role.leader)
		{
			if (CWGUI.Button(new Rect((Main.UserInfo.ClanRole != Role.lt) ? 600 : 440, 150f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
			{
				EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.ClansPopupLeave, Main.UserInfo.clanID.ToString(), () =>
				{
					CarrierGUI.I.Hide();
					CarrierGUI.I.SetCarrerState(CarrierState.OVERVIEW);
				}, PopupState.leaveClan, false, true));
			}
			DrawLabelOverButton((Main.UserInfo.ClanRole != Role.lt) ? 600 : 440, 152f, 164f, 80f, 20f, Language.ClansManagmentLeave, Language.ClansName);
			ClanSystemWindow.I.Lists.LeadMemberList.Draw(ui);
		}
		else
		{
			if (Main.UserInfo.ClanRole >= Role.officer)
			{
				return;
			}
			if (CWGUI.Button(new Rect(520f, 150f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
			{
				if (CVars.IsStandaloneRealm)
				{
					Godot.OS.ShellOpen(yourClan.clanURL);
				}
				else
				{
				}
			}
			DrawLabelOverButton(520f, 152f, 164f, 80f, 20f, Language.ClansHeadquarters1, Language.ClansHeadquarters2);
		}
	}

	private void ReloadInfo(bool force = false)
	{
		_shortClanInfo.ReloadAdditionInfo(() =>
		{
			yourClan = _shortClanInfo.DetailInfo;
			if (yourClan.leaderID == Main.UserInfo.userID || Main.UserInfo.ClanRole == Role.lt || Main.UserInfo.ClanRole == Role.officer)
			{
				GenerateListForLead();
			}
			else
			{
				GenereteListForMember();
			}
		}, () =>
		{
		}, force);
	}

	public override void OnUpdate()
	{
	}
}
