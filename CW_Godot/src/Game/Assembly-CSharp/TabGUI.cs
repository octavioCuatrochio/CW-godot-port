using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/TabGUI")]
internal class TabGUI : Form, CW.UI.INativeDraw
{
	/// the native draw target (CW.UI.UiDraw.Current) for helpers drawing outside Draw
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private class ReportPopupData
	{
		public bool IsShowPopup;

		public Vector2 PopupCoords = Vector2.zero;

		public PlayerInfo Suspect;
	}

	public Texture2D bearLogo;

	public Texture2D bearBar;

	public Texture2D usecLogo;

	public Texture2D usecBar;

	public Texture2D spectactorBar;

	public Texture2D Dead;

	public Texture2D[] tab_window;

	public Texture2D[] vipIcons;

	public Texture2D[] classIcons;

	public Texture2D[] enemyClassIcons;

	public Texture2D reportIcon;

	public Texture2D reportIconHover;

	public Texture2D suspectIcon;

	public Texture2D reportButton;

	public int cachedMatchPlace;

	public bool IsMouseClicked;

	private ReportPopupData _reportPopupData = new ReportPopupData();

	public List<PlayerInfo> list = new List<PlayerInfo>();

	private int iterations;

	public PlayerInfo currentLeader;

	public PlayerInfo lastLeader;

	public int myExp;

	private Vector2 scrollPos = Vector2.zero;

	private int delta;

	private float wrongPlayerTimer;

	[Obfuscation(Exclude = true)]
	private void ShowTab(object obj)
	{
		Show(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void HideTab(object obj)
	{
		Hide();
	}

	private int SortPlayers(PlayerInfo p1, PlayerInfo p2)
	{
		if (p1.points > p2.points)
		{
			return -1;
		}
		if (p1.points < p2.points)
		{
			return 1;
		}
		return 0;
	}

	public void GeneratePlayerList(ref List<PlayerInfo> list, PlayerListType listType)
	{
		list.Clear();
		for (int i = 0; i < Peer.ClientGame.AllPlayers.Count; i++)
		{
			if (EntityNetPlayer.IsClientPlayer(Peer.ClientGame.AllPlayers[i].ID))
			{
				continue;
			}
			switch (listType)
			{
			default:
				if (Peer.ClientGame.AllPlayers[i].IsSpectactor || (listType != PlayerListType.AllPlayers && ((!Peer.ClientGame.AllPlayers[i].IsBear && listType == PlayerListType.BearPlayers) || (Peer.ClientGame.AllPlayers[i].IsBear && listType == PlayerListType.UsecPlayers))))
				{
					continue;
				}
				break;
			case PlayerListType.Spectators:
				if (!Peer.ClientGame.AllPlayers[i].IsSpectactor)
				{
					continue;
				}
				break;
			case PlayerListType.All:
				break;
			}
			list.Add(Peer.ClientGame.AllPlayers[i].playerInfo);
		}
		list.Sort(SortPlayers);
	}

	private void DrawPlayer(int delta, PlayerInfo info, bool isBear = false)
	{
		ui.color = new Color(1f, 1f, 1f, visibility);
		ui.BeginGroup(new Rect(18f, delta, tab_window[2].width, tab_window[2].height));
		if (info.level >= 0 && info.level < gui.rank_icon.Length)
		{
			ui.Picture(new Vector2(7f, 2f), gui.rank_icon[info.level]);
		}
		else if (wrongPlayerTimer < CW.Port.GameTime.time)
		{
			wrongPlayerTimer = CW.Port.GameTime.time + 20f;
			Console.WriteLine(info.ToString(), Color.red);
		}
		if (info.playerType != PlayerType.spectactor)
		{
			if (info.dead)
			{
				ui.DrawTexture(new Rect(35f, 10f, Dead.width, Dead.height), Dead);
				ui.color = new Color(Colors.RadarRed.r, Colors.RadarRed.g, Colors.RadarRed.b, visibility);
			}
			else if (info.playerClass > PlayerClass.none)
			{
				if (Main.IsTeamGame && Peer.ClientGame.LocalPlayer.IsBear != isBear)
				{
					ui.Picture(new Vector2(30f, 4f), enemyClassIcons[(int)(info.playerClass - 1)]);
				}
				else
				{
					ui.Picture(new Vector2(30f, 4f), classIcons[(int)(info.playerClass - 1)]);
				}
			}
			int num = 0;
			if (BIT.AND((int)info.buffs, 128))
			{
				ui.Picture(new Vector2(52f, 2f), vipIcons[(isBear != Peer.ClientGame.LocalPlayer.IsBear) ? 1 : 0]);
				num = vipIcons[0].width - 4;
			}
			float num2 = ui.CalcWidth(info.clanTag, gui.fontDNC57, 19);
			ui.TextField(new Rect(56 + num, 0f, 300f, tab_window[2].height), info.clanTag, 19, "#d40000", TextAnchor.MiddleLeft);
			ui.TextField(new Rect((float)(56 + num) + num2, 0f, 150f, tab_window[2].height), info.Nick, 19, info.NickColor, TextAnchor.MiddleLeft);
			ui.color = new Color(1f, 1f, 1f, visibility);
			ui.TextLabel(new Rect(381f, 0f, 300f, tab_window[2].height), info.points.ToString(), 19, "#ffffff", TextAnchor.MiddleLeft);
			ui.TextLabel(new Rect(465f, 0f, 300f, tab_window[2].height), info.killCount, 19, "#ffffff", TextAnchor.MiddleLeft);
			ui.TextLabel(new Rect(552f, 0f, 300f, tab_window[2].height), info.deathCount, 19, "#ffffff", TextAnchor.MiddleLeft);
		}
		else
		{
			if (info.loading < 100)
			{
				ui.TextField(new Rect(0f, 0f, tab_window[2].width, tab_window[2].height), Language.TabLoading + " (" + info.loading + ")", 19, "#ffffff", TextAnchor.MiddleCenter);
			}
			float num3 = ui.CalcWidth(info.clanTag, gui.fontDNC57, 19);
			ui.TextField(new Rect(56f, 0f, 300f, tab_window[2].height), info.clanTag, 19, "#d40000", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(56f + num3, 0f, 300f, tab_window[2].height), info.Nick, 19, info.NickColor, TextAnchor.MiddleLeft);
		}
		if (info.ping == -1)
		{
			info.ping = 0;
		}
		ui.TextField(new Rect(612f, 0f, 300f, tab_window[2].height), info.ping, 19, "#ffffff", TextAnchor.MiddleLeft);
		if (info.IsSuspected && (int)info.playerID != (int)Peer.ClientGame.LocalPlayer.ID && Peer.ClientGame.LocalPlayer.UserInfo.Permission >= EPermission.Moder)
		{
			ui.Picture(new Vector2(625f, 2f), suspectIcon);
		}
		ui.EndGroup();
	}

	private void DrawHoverPlayer(int delta, PlayerInfo info, bool isBear = false)
	{
		ui.color = new Color(1f, 1f, 1f, visibility);
		ui.BeginGroup(new Rect(18f, delta, tab_window[2].width, tab_window[2].height));
		if (info.level >= 0 && info.level < gui.rank_icon.Length)
		{
			ui.Picture(new Vector2(7f, 2f), gui.rank_icon[info.level]);
		}
		else if (wrongPlayerTimer < CW.Port.GameTime.time)
		{
			wrongPlayerTimer = CW.Port.GameTime.time + 20f;
			Console.WriteLine(info.ToString(), Color.red);
		}
		if (info.playerType != PlayerType.spectactor)
		{
			if (info.dead)
			{
				ui.DrawTexture(new Rect(35f, 10f, Dead.width, Dead.height), Dead);
				ui.color = new Color(Colors.RadarRed.r, Colors.RadarRed.g, Colors.RadarRed.b, visibility);
			}
			else if (info.playerClass > PlayerClass.none)
			{
				if (Main.IsTeamGame && Peer.ClientGame.LocalPlayer.IsBear != isBear)
				{
					ui.Picture(new Vector2(30f, 4f), enemyClassIcons[(int)(info.playerClass - 1)]);
				}
				else
				{
					ui.Picture(new Vector2(30f, 4f), classIcons[(int)(info.playerClass - 1)]);
				}
			}
			int num = 0;
			if (BIT.AND((int)info.buffs, 128))
			{
				ui.Picture(new Vector2(52f, 2f), vipIcons[(isBear != Peer.ClientGame.LocalPlayer.IsBear) ? 1 : 0]);
				num = vipIcons[0].width - 4;
			}
			float num2 = ui.CalcWidth(info.clanTag, gui.fontDNC57, 19);
			ui.TextField(new Rect(56 + num, 0f, 300f, tab_window[2].height), info.clanTag, 19, "#d40000", TextAnchor.MiddleLeft);
			if (info.IsSuspected && Peer.ClientGame.LocalPlayer.UserInfo.Permission >= EPermission.Moder)
			{
				ui.TextField(new Rect((float)(56 + num) + num2, 0f, 300f, tab_window[2].height), info.Nick + " " + Language.TabSuspected, 19, info.NickColor, TextAnchor.MiddleLeft);
			}
			else
			{
				ui.TextField(new Rect((float)(56 + num) + num2, 0f, 300f, tab_window[2].height), info.Nick, 19, info.NickColor, TextAnchor.MiddleLeft);
			}
			ui.color = new Color(1f, 1f, 1f, visibility);
			int num3 = (int)Math.Max(Peer.ClientGame.LocalPlayer.SuspectCooldown, Peer.ClientGame.LocalPlayer.StartSuspectCooldown);
			if (num3 <= 0)
			{
				ButtonState buttonState = default;
				buttonState = ui.Button(new Vector2(630f, 5f), reportIcon, reportIconHover, null, string.Empty);
				if (buttonState.Clicked)
				{
					_reportPopupData.IsShowPopup = true;
					_reportPopupData.PopupCoords = new Vector2(690f, delta + 30);
					_reportPopupData.Suspect = info;
				}
				else if (buttonState.Hover)
				{
					ui.TextLabel(new Rect(510f, 0f, 100f, tab_window[2].height), Language.TabSuspectPlayer, 19, "#ffffff", TextAnchor.MiddleLeft);
				}
				else
				{
					ui.TextLabel(new Rect(381f, 0f, 300f, tab_window[2].height), info.points.ToString(), 19, "#ffffff", TextAnchor.MiddleLeft);
					ui.TextLabel(new Rect(465f, 0f, 300f, tab_window[2].height), info.killCount, 19, "#ffffff", TextAnchor.MiddleLeft);
					ui.TextLabel(new Rect(552f, 0f, 300f, tab_window[2].height), info.deathCount, 19, "#ffffff", TextAnchor.MiddleLeft);
					if (info.ping == -1)
					{
						info.ping = 0;
					}
					ui.TextField(new Rect(612f, 0f, 300f, tab_window[2].height), info.ping, 19, "#ffffff", TextAnchor.MiddleLeft);
				}
			}
			else if (ui.HoverPicture(new Vector2(630f, 5f), reportIcon, reportIcon))
			{
				ui.TextLabel(new Rect(510f, 0f, 285f, tab_window[2].height), Language.TabSuspectPlayer + " (" + num3 + ")", 19, "#777777", TextAnchor.MiddleLeft);
			}
			else
			{
				ui.TextLabel(new Rect(381f, 0f, 300f, tab_window[2].height), info.points.ToString(), 19, "#ffffff", TextAnchor.MiddleLeft);
				ui.TextLabel(new Rect(465f, 0f, 300f, tab_window[2].height), info.killCount, 19, "#ffffff", TextAnchor.MiddleLeft);
				ui.TextLabel(new Rect(552f, 0f, 300f, tab_window[2].height), info.deathCount, 19, "#ffffff", TextAnchor.MiddleLeft);
				if (info.ping == -1)
				{
					info.ping = 0;
				}
				ui.TextField(new Rect(612f, 0f, 100f, tab_window[2].height), info.ping, 19, "#ffffff", TextAnchor.MiddleLeft);
			}
		}
		else
		{
			if (info.loading < 100)
			{
				ui.TextField(new Rect(0f, 0f, tab_window[2].width, tab_window[2].height), Language.TabLoading + " (" + info.loading + ")", 19, "#ffffff", TextAnchor.MiddleCenter);
			}
			float num4 = ui.CalcWidth(info.clanTag, gui.fontDNC57, 19);
			ui.TextField(new Rect(56f, 0f, 300f, tab_window[2].height), info.clanTag, 19, "#d40000", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(56f + num4, 0f, 300f, tab_window[2].height), info.Nick, 19, info.NickColor, TextAnchor.MiddleLeft);
			if (info.ping == -1)
			{
				info.ping = 0;
			}
			ui.TextField(new Rect(612f, 0f, 100f, tab_window[2].height), info.ping, 19, "#ffffff", TextAnchor.MiddleLeft);
		}
		ui.EndGroup();
	}

	public override void MainInitialize()
	{
		list = new List<PlayerInfo>();
		isGameHandler = true;
		isRendering = true;
		base.MainInitialize();
	}

	public override void Register()
	{
		EventFactory.Register("ShowTab", this);
		EventFactory.Register("HideTab", this);
	}

	public override void Clear()
	{
		scrollPos = Vector2.zero;
		delta = 0;
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (iterations > 30)
		{
			iterations = 0;
			GeneratePlayerList(ref list, PlayerListType.All);
			for (int i = 0; i < list.Count; i++)
			{
				if ((int)list[i].playerID == (int)Peer.ClientGame.LocalPlayer.playerInfo.playerID)
				{
					cachedMatchPlace = i + 1;
					myExp = list[i].points;
				}
			}
			if (cachedMatchPlace == 0)
			{
				cachedMatchPlace = list.Count;
			}
			if (list.Count == 0)
			{
				return;
			}
			currentLeader = list[0];
			if (lastLeader.Nick == "unknown")
			{
				lastLeader = list[0];
			}
			if (lastLeader.Nick != "unknown" && (int)lastLeader.playerID != (int)currentLeader.playerID)
			{
				lastLeader = currentLeader;
				if (currentLeader.points > 0 && !Main.IsShowingMatchResult)
				{
					EventFactory.Call("ChatMessage", new object[3]
					{
						ChatInfo.gameflow_message,
						currentLeader.Nick,
						Language.TabLeadingOnPoints
					});
				}
			}
		}
		else
		{
			iterations++;
		}
		if (SingletoneForm<Console>.Instance.Visible || LoadingGUI.I.Visible)
		{
			return;
		}
		if (CW.Port.GameInput.GetKeyDown(KeyCode.Tab))
		{
			Show(0.1f, 0f);
		}
		if (CW.Port.GameInput.GetKeyUp(KeyCode.Tab))
		{
			Hide(0.1f);
		}
		if (!Visible)
		{
			IsMouseClicked = false;
			_reportPopupData.IsShowPopup = false;
			return;
		}
		if (CW.Port.GameInput.GetMouseButton(0))
		{
			IsMouseClicked = true;
		}
		ui.color = new Color(1f, 1f, 1f, visibility);
		Rect rect = new Rect(CW.Port.Display.width / 2 - gui.Width / 2, CW.Port.Display.height / 2 - gui.Height / 2, gui.Width, gui.Height);
		ui.BeginGroup(rect, isDisable: false);
		ui.Picture(new Vector2(50f, 15f), tab_window[0]);
		ui.BeginGroup(new Rect(50f, 15f, tab_window[0].width, tab_window[0].height));
		ui.Picture(new Vector2(19f, 20f), tab_window[1]);
		ui.TextField(new Rect(30f, 20f, 270f, 30f), Main.HostInfo.Name, 11, "#c9c9c9_Micra", TextAnchor.MiddleLeft);
		ui.TextField(new Rect(30f, 20f, 670f, 30f), EnumNames.GameModeName(Peer.Info.GameMode), 16, "#ffffff_Micra", TextAnchor.MiddleCenter);
		ui.TextField(new Rect(10f, 20f, 670f, 30f), gui.SecondsToStringMS((int)Peer.ClientGame.ElapsedNextEventTime), 11, "#c9c9c9_Micra", TextAnchor.MiddleRight);
		if (scrollPos.y < (float)(delta - gui.Height) && delta > gui.Height)
		{
			ui.Picture(new Vector2(342f, 523f), tab_window[4]);
		}
		if (ui.WheelThisFrame)
		{
			if (CW.Port.GameInput.GetAxis("Mouse ScrollWheel") < 0f)
			{
				scrollPos.y += CW.Port.GameTime.deltaTime * 3000f;
			}
			if (CW.Port.GameInput.GetAxis("Mouse ScrollWheel") > 0f)
			{
				scrollPos.y -= CW.Port.GameTime.deltaTime * 3000f;
			}
		}
		Texture2D background = UiState.skin.verticalScrollbarThumb.normal.background;
		UiState.skin.verticalScrollbarThumb.normal.background = null;
		scrollPos = ui.BeginScrollView(new Rect(0f, 50f, tab_window[0].width, (float)tab_window[0].height * 0.8f), scrollPos, new Rect(0f, 0f, (float)tab_window[0].width * 0.9f, delta));
		UiState.skin.verticalScrollbarThumb.normal.background = background;
		delta = 0;
		if (Main.IsTeamGame)
		{
			ui.BeginGroup(new Rect(0f, delta, 800f, 600f));
			ui.Picture(new Vector2(18f, 18f), bearBar);
			ui.Picture(new Vector2(22f, 3f), bearLogo);
			ui.TextField(new Rect(568f, 18f, 100f, 50f), Peer.ClientGame.BearWinCount, 20, "#ffffff_Micra", TextAnchor.UpperRight);
			ui.EndGroup();
			delta += 48;
			ui.BeginGroup(new Rect(0f, delta, 800f, 100f));
			Headers();
			ui.EndGroup();
			delta += 27;
			DrawPlayersList(PlayerListType.BearPlayers);
			ui.BeginGroup(new Rect(0f, delta, 800f, 600f));
			ui.Picture(new Vector2(18f, 18f), usecBar);
			ui.Picture(new Vector2(18f, 3f), usecLogo);
			ui.TextField(new Rect(568f, 18f, 100f, 50f), Peer.ClientGame.UsecWinCount, 20, "#ffffff_Micra", TextAnchor.UpperRight);
			ui.EndGroup();
			delta += 48;
			ui.BeginGroup(new Rect(0f, delta, 800f, 100f));
			Headers();
			ui.EndGroup();
			delta += 27;
			DrawPlayersList(PlayerListType.UsecPlayers);
		}
		else
		{
			ui.BeginGroup(new Rect(0f, delta, 800f, 100f));
			Headers();
			ui.EndGroup();
			delta += 27;
			DrawPlayersList(PlayerListType.AllPlayers);
		}
		ui.BeginGroup(new Rect(0f, delta, 800f, 600f));
		ui.Picture(new Vector2(18f, 18f), spectactorBar);
		ui.TextField(new Rect(6f, 18f, spectactorBar.width / 2, spectactorBar.height), Language.Spectators, 14, "#ffffff_Micra", TextAnchor.MiddleCenter);
		ui.EndGroup();
		delta += 48;
		DrawPlayersList(PlayerListType.Spectators);
		if (_reportPopupData.IsShowPopup)
		{
			DrawReportPopup();
		}
		ui.EndScrollView();
		ui.EndGroup();
		ui.EndGroup();
	}

	private void DrawReportPopup()
	{
		int num = 130;
		int num2 = 30;
		if (Main.UserInfo.repa >= CVars.MinReportReputation)
		{
			num = 197;
			num2 = 77;
		}
		ui.BeginGroup(new Rect(_reportPopupData.PopupCoords.x - (float)num, _reportPopupData.PopupCoords.y, num, num2));
		ui.color = new Color(1f, 1f, 1f, 0.8f);
		ui.PictureSized(Vector2.zero, gui.black, new Vector2(num, num2));
		ui.color = new Color(1f, 1f, 1f, visibility);
		if (Main.UserInfo.repa >= CVars.MinReportReputation)
		{
			if (ui.Button(new Vector2(2f, 2f), reportButton, gui.mainMenuButtons[1], null, Language.TabSuspectCheat, 15, "#FFFFFF").Clicked)
			{
				Peer.ClientGame.LocalPlayer.Suspect(_reportPopupData.Suspect.userID, ReportType.Cheating);
				_reportPopupData.IsShowPopup = false;
			}
			if (ui.Button(new Vector2(2f, 28f), reportButton, gui.mainMenuButtons[1], null, Language.TabSuspectBugUse, 15, "#FFFFFF").Clicked)
			{
				Peer.ClientGame.LocalPlayer.Suspect(_reportPopupData.Suspect.userID, ReportType.BugUsage);
				_reportPopupData.IsShowPopup = false;
			}
			if (ui.Button(new Vector2(2f, 53f), reportButton, gui.mainMenuButtons[1], null, Language.TabSuspectAbuse, 15, "#FFFFFF").Clicked)
			{
				Peer.ClientGame.LocalPlayer.Suspect(_reportPopupData.Suspect.userID, ReportType.Abuse);
				_reportPopupData.IsShowPopup = false;
			}
		}
		else
		{
			ui.TextLabel(new Rect(5f, 0f, num, num2), Language.TabNeedReputation, 9, "#FFFFFF_Tahoma", TextAnchor.MiddleLeft);
		}
		if (CW.Port.GameInput.GetMouseButton(0) && !gui.inRect(new Rect(0f, 0f, num, num2), ui.upper, gui.cursorPosition))
		{
			_reportPopupData.IsShowPopup = false;
		}
		ui.EndGroup();
	}

	private void DrawPlayersList(PlayerListType listType)
	{
		GeneratePlayerList(ref list, listType);
		foreach (PlayerInfo item in list)
		{
			bool flag = false;
			if ((listType == PlayerListType.Spectators && ((item.isModerator && item.playerType == PlayerType.spectactor) || (item.isModerator && Main.UserInfo.Permission < EPermission.Admin && (int)item.userID != (int)Main.UserInfo.userID && item.playerType == PlayerType.spectactor))) || EntityNetPlayer.IsClientPlayer(item.playerID))
			{
				continue;
			}
			if (item.isHost)
			{
				if (!_reportPopupData.IsShowPopup)
				{
					flag = ui.HoverPicture(new Vector2(18f, delta), tab_window[5], tab_window[6]);
				}
				else if (_reportPopupData.Suspect != null && (int)_reportPopupData.Suspect.playerID == (int)item.playerID)
				{
					ui.Picture(new Vector2(18f, delta), tab_window[6]);
				}
			}
			if ((int)item.playerID == (int)Peer.ClientGame.LocalPlayer.ID)
			{
				ui.Picture(new Vector2(18f, delta), tab_window[3]);
			}
			else if (!_reportPopupData.IsShowPopup)
			{
				flag = ui.HoverPicture(new Vector2(18f, delta), tab_window[2], tab_window[6]);
			}
			else if (_reportPopupData.Suspect != null && (int)_reportPopupData.Suspect.playerID == (int)item.playerID)
			{
				ui.Picture(new Vector2(18f, delta), tab_window[6]);
			}
			if ((flag && !_reportPopupData.IsShowPopup) || (_reportPopupData.Suspect != null && _reportPopupData.IsShowPopup && (int)_reportPopupData.Suspect.playerID == (int)item.playerID))
			{
				DrawHoverPlayer(delta, item, isBear: true);
			}
			else if (listType == PlayerListType.BearPlayers)
			{
				DrawPlayer(delta, item, isBear: true);
			}
			else
			{
				DrawPlayer(delta, item);
			}
			delta += 42;
		}
	}

	private void Headers()
	{
		ui.TextField(new Rect(75f, 2f, 70f, 25f), Language.CarrItemName, 18, "#9d9d9d", TextAnchor.MiddleLeft);
		ui.TextField(new Rect(400f, 2f, 70f, 25f), Language.CarrPoints, 18, "#9d9d9d", TextAnchor.MiddleLeft);
		ui.TextField(new Rect(470f, 2f, 70f, 25f), Language.CarrKills, 18, "#9d9d9d", TextAnchor.MiddleLeft);
		ui.TextField(new Rect(560f, 2f, 70f, 25f), Language.CarrDeath, 18, "#9d9d9d", TextAnchor.MiddleLeft);
		ui.TextField(new Rect(630f, 2f, 70f, 25f), Language.TabPing, 18, "#9d9d9d", TextAnchor.MiddleLeft);
	}

	public override void OnSpawn()
	{
		Hide();
	}

	public override void OnDie()
	{
		Hide();
	}

	public override void OnRoundEnd()
	{
		Hide();
	}

	public override void OnRoundStart()
	{
		Hide();
	}

	public override void OnMatchStart()
	{
		Hide();
	}

	public override void OnMatchEnd()
	{
		Hide();
	}
}
