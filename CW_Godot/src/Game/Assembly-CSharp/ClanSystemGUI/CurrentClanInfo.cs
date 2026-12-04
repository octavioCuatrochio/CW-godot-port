using System;
using System.Linq;
using Assets.Scripts.Game.Foundation;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class CurrentClanInfo
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private ShortClanInfo shortClanInfo = new ShortClanInfo();

	private DetailClanInfo selectedClanInfo = new DetailClanInfo();

	private eTimer timer = new eTimer();

	private bool _listRequest;

	private float expPreviousState;

	private float minWidth;

	private float maxWidth;

	private float refreshTimer;

	private PlayerInfoBar infoBar = new PlayerInfoBar();

	private void GenerateList()
	{
		if (selectedClanInfo != null)
		{
			ClanSystemWindow.I.Lists.MemberList.Clear();
			for (int i = 0; i < selectedClanInfo.MemberList.Length; i++)
			{
				ClanSystemWindow.I.Lists.MemberList.Add(new PlayerInfoBar(selectedClanInfo.MemberList[i]));
			}
			ClanSystemWindow.I.Lists.MemberList.Sort();
		}
	}

	public void DrawLabelOverButton(float x, float y1, float y2, float width, float heigth, string upperStr, string lowerStr)
	{
		ui.Label(new Rect(x, y1 + 0.5f, width, heigth), upperStr, ClanSystemWindow.I.Styles.styleBtnLabel);
		ui.Label(new Rect(x - 2f, y2 + 0.5f, width, heigth), lowerStr, ClanSystemWindow.I.Styles.styleBtnLabel);
		ui.Label(new Rect(x, y1, 80f, 20f), upperStr, ClanSystemWindow.I.Styles.styleBlackLabel);
		ui.Label(new Rect(x - 2f, y2, 80f, 20f), lowerStr, ClanSystemWindow.I.Styles.styleBlackLabel);
	}

	public void RefreshButton(float x, float y)
	{
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (shortClanInfo != ClanSystemWindow.I.SelectedClan)
		{
			shortClanInfo = ClanSystemWindow.I.SelectedClan;
			selectedClanInfo = shortClanInfo.DetailInfo;
			GenerateList();
		}
		ClanSystemWindow.I.Lists.MemberList.Draw(ui);
		if (selectedClanInfo.clanTagColor.Length < 6)
		{
			return;
		}
		ui.TextField(new Rect(35f, 55f, 100f, 25f), selectedClanInfo.clanTag, 12, "#" + ((selectedClanInfo.clanTagColor.Length >= 6) ? (selectedClanInfo.clanTagColor + "_Micra") : "ffffff_Micra"), TextAnchor.MiddleLeft);
		ui.Label(new Rect(35f + ui.CalcWidth(selectedClanInfo.clanTag, MainGUI.Instance.fontMicra, 12), 56f, 300f, 25f), selectedClanInfo.clanName, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ui.DrawTexture(new Rect(25f, 110f, 230f, 73f), ClanSystemWindow.I.Textures.clanLeadBG);
		ui.DrawTexture(new Rect(265f, 115f, 25f, 12f), ClanSystemWindow.I.Textures.exp);
		ClanSystemWindow.I.Styles.styleWhiteLabel14.fontSize = 16;
		ClanSystemWindow.I.Styles.styleGrayLabel14Left.fontSize = 16;
		ui.Label(new Rect(292f, 113f, 150f, 18f), Helpers.SeparateNumericString(selectedClanInfo.clanExp.ToString("F0")), ClanSystemWindow.I.Styles.styleWhiteLabel14);
		ui.Label(new Rect(287f + ui.CalcWidth(Helpers.SeparateNumericString(selectedClanInfo.clanExp.ToString("F0")), MainGUI.Instance.fontDNC57, 16), 113f, 150f, 18f), "/" + Helpers.SeparateNumericString(selectedClanInfo.nextLevelExp.ToString("F0")), ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ClanSystemWindow.I.Styles.styleWhiteLabel14.fontSize = 14;
		ClanSystemWindow.I.Styles.styleGrayLabel14Left.fontSize = 14;
		ui.DrawTexture(new Rect(25f, 195f, 660f, 25f), ClanSystemWindow.I.Textures.narrowStripe);
		if (refreshTimer < (CW.Port.GameTime.realtimeSinceStartup) && ui.Button(new Rect(653f, 197f, 28f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleJoinRefreshBtn))
		{
			refreshTimer = (CW.Port.GameTime.realtimeSinceStartup) + 5f;
			Main.AddDatabaseRequestCallBack<ListClan>(GenerateList, () =>
			{
			}, new object[0]);
		}
		ui.DrawTexture(new Rect(658f, 199f, ClanSystemWindow.I.Textures.refreshIcon.width, ClanSystemWindow.I.Textures.refreshIcon.height), ClanSystemWindow.I.Textures.refreshIcon);
		if (selectedClanInfo.leaderID == Main.UserInfo.userID && ClanSystemWindow.I.controller.SelectedTab == ClanSystemWindow.I.controller.TabManagment)
		{
			ui.Label(new Rect(5f, 195f, 100f, 25f), Language.CarrPlace, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(50f, 195f, 100f, 25f), Language.CarrLVL, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(100f, 195f, 100f, 25f), Language.CarrItemName, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(200f, 195f, 100f, 25f), Language.ClansTableContribution, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(275f, 195f, 100f, 25f), Language.CarrKills, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(368f, 195f, 100f, 25f), Language.ClansTableDiff, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(460f, 195f, 100f, 25f), Language.CarrReputation, ClanSystemWindow.I.Styles.ListHeaderLabel);
		}
		else
		{
			ui.Label(new Rect(5f, 195f, 100f, 25f), Language.CarrPlace, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(50f, 195f, 100f, 25f), Language.CarrLVL, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(100f, 195f, 100f, 25f), Language.CarrItemName, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(240f, 195f, 100f, 25f), Language.ClansTableContribution, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(315f, 195f, 100f, 25f), Language.CarrKills, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(425f, 195f, 100f, 25f), Language.ClansTableDiff, ClanSystemWindow.I.Styles.ListHeaderLabel);
			ui.Label(new Rect(560f, 195f, 100f, 25f), Language.CarrReputation, ClanSystemWindow.I.Styles.ListHeaderLabel);
		}
		int currentMemberCount = selectedClanInfo.currentMemberCount;
		ui.Label(new Rect(368f, 128f, 50f, 25f), currentMemberCount.ToString("F0"), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ClanSystemWindow.I.Styles.styleGrayLabel.fontSize = 16;
		ui.Label(new Rect(368f + ui.CalcWidth(currentMemberCount.ToString("F0"), MainGUI.Instance.fontDNC57, 12), 128f, 50f, 25f), "/" + selectedClanInfo.maxMemberCount.ToString("F0"), ClanSystemWindow.I.Styles.styleGrayLabel);
		ClanSystemWindow.I.Styles.styleGrayLabel.fontSize = 18;
		ui.Label(new Rect(368f, 164f, 50f, 25f), selectedClanInfo.raceWins.ToString("0"), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		float num = Math.Max(2f, Godot.Mathf.Floor(currentMemberCount / 10));
		string text = selectedClanInfo.MemberList.Count((ClanMemberInfo info) => info.role == 2).ToString("0") + " /" + num.ToString("0");
		ui.Label(new Rect(368f, 146f, 50f, 25f), text, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.DrawTexture(new Rect(27f, 112f, 50f, 50f), ClanSystemWindow.I.Textures.avatar);
		ui.DrawTexture(new Rect(85f, 115f, 29f, 38f), MainGUI.Instance.rank_icon[selectedClanInfo.leaderLevel]);
		if (selectedClanInfo.leaderClass != 0)
		{
			ui.DrawTexture(new Rect(110f, 110f, 31f, 32f), ClanSystemWindow.I.Textures.statsClass[selectedClanInfo.leaderClass - 1]);
			ui.TextField(new Rect(135f, 115f, 200f, 20f), selectedClanInfo.leaderNick, 16, selectedClanInfo.leaderNickColor, TextAnchor.MiddleLeft);
		}
		else
		{
			ui.TextField(new Rect(118f, 115f, 200f, 20f), shortClanInfo.leaderNick, 16, selectedClanInfo.leaderNickColor, TextAnchor.MiddleLeft);
		}
		ui.Label(new Rect(118f, 133f, 200f, 20f), MainGUI.Instance.FormatedUserName(selectedClanInfo.leaderFName, selectedClanInfo.leaderLName), ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		if (ui.Button(ClanSystemWindow.I.Tabs.infoBtn, string.Empty, ClanSystemWindow.I.Styles.styleInfoBtn))
		{
			CarrierGUI.I.LoadInfo(selectedClanInfo.leaderID);
		}
		ui.DrawTexture(new Rect(175f, 168f, 20f, 12f), ClanSystemWindow.I.Textures.kd);
		ui.Label(new Rect(200f, 162f, 50f, 25f), ((selectedClanInfo.leaderDeath != 0) ? ((float)selectedClanInfo.leaderKills / (float)selectedClanInfo.leaderDeath) : ((float)selectedClanInfo.leaderKills)).ToString("F2"), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.DrawTexture(new Rect(290f, 55f, 47f, 25f), ClanSystemWindow.I.Textures.yellowBack);
		ui.Label(new Rect(290f, 55f, 47f, 25f), selectedClanInfo.clanLevel.ToString("F0"), ClanSystemWindow.I.Styles.styleLevelLabel);
		ui.Label(new Rect(290f, 65f, 47f, 10f), Language.Level.ToLower(), ClanSystemWindow.I.Styles.styleLevel);
		ui.DrawTexture(new Rect(340f, 55f, 47f, 25f), ClanSystemWindow.I.Textures.blueBack);
		ui.Label(new Rect(340f, 55f, 47f, 25f), (selectedClanInfo.place + 1).ToString("F0"), ClanSystemWindow.I.Styles.stylePositionLabel);
		ui.Label(new Rect(340f, 65f, 47f, 10f), Language.CarrPlace.ToLower(), ClanSystemWindow.I.Styles.stylePosition);
		ui.Label(new Rect(25f, 85f, 100f, 25f), Language.ClansLead, ClanSystemWindow.I.Styles.styleGrayLabel);
		if (selectedClanInfo.leaderID == Main.UserInfo.userID)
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
			if (Main.IsGameLoaded)
			{
				bool enabled = UiState.enabled;
				UiState.enabled = false;
				Main.UserInfo.ClanEarnProc = ui.FloatSlider0dot00(new Vector2(488f, 115f), Main.UserInfo.ClanEarnProc, 0f, 1f);
				UiState.enabled = enabled;
			}
			else
			{
				Main.UserInfo.ClanEarnProc = ui.FloatSlider0dot00(new Vector2(488f, 115f), Main.UserInfo.ClanEarnProc, 0f, 1f);
			}
			if (Main.UserInfo.ClanEarnProc != expPreviousState)
			{
				timer.Start();
			}
			if (timer.Elapsed > 2f)
			{
				timer.Stop();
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
		if (Main.UserInfo.clanID == 0 && !shortClanInfo.didRequest)
		{
			if (CWGUI.Button(new Rect(520f, 150f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
			{
				if (CVars.IsStandaloneRealm)
				{
					Godot.OS.ShellOpen(selectedClanInfo.clanURL);
				}
				else
				{
				}
			}
			DrawLabelOverButton(520f, 152f, 164f, 80f, 20f, Language.ClansHeadquarters1, Language.ClansHeadquarters2);
			if (ui.Button(new Rect(600f, 150f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
			{
				Main.AddDatabaseRequestCallBack<SendRequest>(() =>
				{
					shortClanInfo.didRequest = true;
				}, () =>
				{
				}, new object[1] { shortClanInfo.clanID });
			}
			DrawLabelOverButton(600f, 152f, 164f, 80f, 20f, Language.ClansRequest1, Language.ClansRequest2);
		}
		else if (Main.UserInfo.clanID == 0)
		{
			if (ui.Button(new Rect(600f, 150f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
			{
				Main.AddDatabaseRequestCallBack<RevokeRequest>(() =>
				{
					shortClanInfo.didRequest = false;
				}, () =>
				{
				}, new object[1] { shortClanInfo.clanID });
			}
			DrawLabelOverButton(600f, 152f, 164f, 80f, 20f, Language.ClansWithdraw, Language.ClansRequest2);
		}
		else if (Main.UserInfo.clanID != 0)
		{
			if (CWGUI.Button(new Rect(600f, 150f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
			{
				if (CVars.IsStandaloneRealm)
				{
					Godot.OS.ShellOpen(selectedClanInfo.clanURL);
				}
				else
				{
				}
			}
			DrawLabelOverButton(600f, 152f, 164f, 80f, 20f, Language.ClansHeadquarters1, Language.ClansHeadquarters2);
		}
		ui.VoteWidget(new Vector2(3f, 162f), selectedClanInfo.leaderID, selectedClanInfo.leaderReputation);
		if (ui.Button(new Rect(104f, 164f, 23f, 23f), string.Empty, (!Main.UserInfo.WatchlistUsersId.Contains(selectedClanInfo.leaderID)) ? CWGUI.p.NotFavoriteButton : CWGUI.p.FavoriteButton))
		{
			object[] args = new object[7] { selectedClanInfo.leaderID, selectedClanInfo.leaderLevel, selectedClanInfo.leaderClass, selectedClanInfo.clanTag, selectedClanInfo.leaderNick, selectedClanInfo.leaderFName, selectedClanInfo.leaderLName };
			WatchlistManager.AddRemovePlayer(args);
		}
		if (Main.UserInfo.clanID == 0)
		{
			ui.DrawTexture(new Rect(25f, 460f, 660f, 25f), ClanSystemWindow.I.Textures.narrowStripe);
			ui.Label(new Rect(300f, 460f, 100f, 25f), Language.ClansYourWarrior, ClanSystemWindow.I.Styles.styleGrayLabel14);
			infoBar.DrawBar(0f, 480f, 0, yourStats: true);
		}
		else
		{
			ClanSystemWindow.I.Lists.MemberList.OverRect.height = 300f;
		}
	}
}
