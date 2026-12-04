using System.Collections.Generic;
using System.Reflection;
using CW.Net;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/SearchGamesGUI")]
internal class SearchGamesGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private class CurrentSortOrder
	{
		public bool complete;

		public GameSortOrder order = GameSortOrder.players;

		public bool inverse = true;
	}

	private class AssembleParams
	{
		public bool showProtected;

		public bool showFriends;

		public bool showHardcore;

		public bool showClan;

		public bool showFull;

		public bool showEmpty = true;

		public bool bshowOnlyMyLevel = true;

		public int MapIndex;

		public int gameTypeIndex;

		private bool changed;

		public bool ParamsChanged(AssembleParams currntParams)
		{
			changed = false;
			if (showProtected != currntParams.showProtected || showFriends != currntParams.showFriends || showHardcore != currntParams.showHardcore || showClan != currntParams.showClan || showFull != currntParams.showFull || showEmpty != currntParams.showEmpty || bshowOnlyMyLevel != currntParams.bshowOnlyMyLevel || MapIndex != currntParams.MapIndex || gameTypeIndex != currntParams.gameTypeIndex)
			{
				changed = true;
				showProtected = currntParams.showProtected;
				showFriends = currntParams.showFriends;
				showHardcore = currntParams.showHardcore;
				showClan = currntParams.showClan;
				showFull = currntParams.showFull;
				showEmpty = currntParams.showEmpty;
				bshowOnlyMyLevel = currntParams.bshowOnlyMyLevel;
				MapIndex = currntParams.MapIndex;
				gameTypeIndex = currntParams.gameTypeIndex;
			}
			return changed;
		}
	}

	private bool canShowSortingCaution = true;

	private bool sortingCautionHided;

	public Texture2D krutilka;

	private bool gameListAssembled;

	private float blink;

	private bool blinkUp = true;

	private bool isSortedByPingAndPlayers;

	private bool sorting;

	private bool gameNotFound;

	private float ctime;

	private float startGameSearchingTime;

	private bool _showFriend;

	private int _index;

	private Rect friendsRect = default;

	private CurrentSortOrder currentSortOrder = new CurrentSortOrder();

	private bool assembleOrderComplete;

	private int assembleIndex;

	private AssembleParams lastParams = new AssembleParams();

	private AssembleParams currentParams = new AssembleParams();

	private eTimer refreshTimer = new eTimer();

	private float reconnectTimer;

	private ServerGUI serverGUI;

	private Vector2 mapScrollPos = Vector2.zero;

	private bool mapDropDown;

	private bool typeDropDown;

	private Vector2 typeScrollPos = Vector2.zero;

	private string[] gameModesNames = new string[5]
	{
		Language.anyMale,
		"Deathmatch",
		"TeamElimination",
		"TargetDesignation",
		"TacticalConquest"
	};

	private string[] mapNames;

	public UiStyle headersStyle = new UiStyle();

	public UiStyle headerGameNameStyle = new UiStyle();

	public UiStyle gameItemStyle = new UiStyle();

	public UiStyle gameServerNameStyle = new UiStyle();

	public UiStyle gameItemButtonStyle = new UiStyle();

	public UiStyle gameItemButtonStyleFr = new UiStyle();

	public UiStyle gameItemJoinButton = new UiStyle();

	public UiStyle gameItemJoinButtonFr = new UiStyle();

	public UiStyle friendNicknameStyle = new UiStyle();

	public int FillDensity = 30;

	private int selectedGame = -1;

	private HostInfo selectedHostInfo;

	private float gameDoubleClick;

	public Color green = default;

	public Color red = default;

	public Color orange = default;

	private Color yellow = Color.yellow;

	public Rect icolF = default;

	public Rect icolR = default;

	public Rect icolHC = default;

	public Rect icolServerName = default;

	public Rect icolLevel = default;

	public Rect icolMap = default;

	public Rect icolExpCoef = default;

	public Rect icolPlayers = default;

	public Rect icolMode = default;

	public Rect icolPing = default;

	public Rect ScrollRect1 = default;

	public Rect ScrollRect2 = default;

	private Vector2 scrollPosition = Vector2.zero;

	private List<HostInfo> array = new List<HostInfo>();

	private byte reloadCounter;

	private float reloadTimer;

	public override int Width => gui.Width;

	public override int Height => gui.Height;

	[Obfuscation(Exclude = true)]
	private void ShowSearchGames(object obj)
	{
		gameModesNames[0] = Language.anyMale;
		Show(0.5f, 0f);
		BeginAssemble();
		canShowSortingCaution = true;
		sortingCautionHided = false;
	}

	[Obfuscation(Exclude = true)]
	private void HideSearchGames(object obj)
	{
		Hide();
	}

	private void SetSort(GameSortOrder order)
	{
		if (currentSortOrder.order != order)
		{
			currentSortOrder.complete = false;
			currentSortOrder.inverse = false;
			currentSortOrder.order = order;
		}
		else
		{
			currentSortOrder.inverse = !currentSortOrder.inverse;
			currentSortOrder.complete = false;
		}
	}

	public override void MainInitialize()
	{
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--kg"))
		{
			lastParams.showFull = true;
			currentParams.showFull = true;
		}
		FillDensity = 30;
		isRendering = true;
		isUpdating = true;
		base.MainInitialize();
	}

	public override void Show(float time = 0.5f, float delay = 0f)
	{
		Peer.ForceUpdateServers();
		reloadCounter = 0;
		reloadTimer = 0f;
		serverGUI = gui.GetComponent<ServerGUI>();
		mapNames = new string[Globals.I.maps.Length + 1];
		mapNames[0] = Language.anyFemale;
		for (int i = 0; i < Globals.I.maps.Length; i++)
		{
			mapNames[i + 1] = Globals.I.maps[i].Name;
		}
		base.Show(time, delay);
		gameListAssembled = false;
		SmartPingManager.Refresh();
		isSortedByPingAndPlayers = false;
	}

	public override void Clear()
	{
	}

	public override void Register()
	{
		EventFactory.Register("ShowSearchGames", this);
		EventFactory.Register("HideSearchGames", this);
	}

	public override void OnUpdate()
	{
		if (assembleOrderComplete && !sortingCautionHided && !sorting && ctime <= 0f)
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.SearchGamesGUI, string.Empty, Language.Sorting, PopupState.progress, isError: false, Closable: false, "StopConnection", string.Empty));
			sortingCautionHided = true;
			canShowSortingCaution = true;
		}
		if (windowID != gui.FocusedWindow && sortingCautionHided)
		{
			return;
		}
		if (!currentSortOrder.complete && assembleOrderComplete)
		{
			SortServers();
		}
		if (!assembleOrderComplete && !gameNotFound)
		{
			sorting = true;
		}
		else
		{
			sorting = false;
		}
		if (!isSortedByPingAndPlayers && assembleOrderComplete)
		{
			currentSortOrder.order = GameSortOrder.ping;
			SortServers();
			currentSortOrder.order = GameSortOrder.pingPlayers;
			SortServers();
			SortByFriends(array);
			isSortedByPingAndPlayers = true;
		}
		if (array.Count == 0 && startGameSearchingTime == 0f)
		{
			startGameSearchingTime = (CW.Port.GameTime.realtimeSinceStartup);
		}
		if (startGameSearchingTime != -1f && startGameSearchingTime + 3f < (CW.Port.GameTime.realtimeSinceStartup))
		{
			if (array.Count != 0)
			{
				gameNotFound = false;
			}
			else
			{
				gameNotFound = true;
			}
			startGameSearchingTime = -1f;
		}
		if (startGameSearchingTime == -1f && array.Count == 0)
		{
			gameNotFound = true;
		}
		else
		{
			gameNotFound = false;
		}
		if (ctime == 0f && gameListAssembled)
		{
			ctime = (CW.Port.GameTime.realtimeSinceStartup);
		}
		if (gameListAssembled && ctime != -1f && ctime + 2f < (CW.Port.GameTime.realtimeSinceStartup))
		{
			isSortedByPingAndPlayers = !isSortedByPingAndPlayers;
			ctime = -1f;
		}
		if (lastParams.ParamsChanged(currentParams))
		{
			BeginAssemble();
			isSortedByPingAndPlayers = false;
		}
		if (Peer.games.Count <= 0 || assembleOrderComplete)
		{
			return;
		}
		for (int i = 0; i < 14; i++)
		{
			if (!assembleOrderComplete)
			{
				if (assembleIndex >= Peer.games.Count)
				{
					assembleOrderComplete = true;
					assembleIndex = 0;
					gameListAssembled = true;
					break;
				}
				HostInfo hostInfo = Peer.games[assembleIndex];
				bool flag = true;
				if (!hostInfo.IsProtected && currentParams.showProtected)
				{
					flag = false;
				}
				if (!hostInfo.Hardcore && currentParams.showHardcore)
				{
					flag = false;
				}
				if (!hostInfo.Friends && currentParams.showFriends)
				{
					flag = false;
				}
				if ((!hostInfo.PasswordProtected && currentParams.showClan) || (hostInfo.PasswordProtected && !currentParams.showClan))
				{
					flag = false;
				}
				if ((!currentParams.showFull && hostInfo.ConnectionsCoint >= hostInfo.MaxPlayers) || (!currentParams.showEmpty && hostInfo.PlayerCount == 0))
				{
					flag = false;
				}
				if (currentParams.bshowOnlyMyLevel && (hostInfo.MinLevel > Main.UserInfo.currentLevel || hostInfo.MaxLevel < Main.UserInfo.currentLevel))
				{
					flag = false;
				}
				if ((currentParams.MapIndex != 0 && hostInfo.MapIndex + 1 != currentParams.MapIndex) || (currentParams.gameTypeIndex != 0 && hostInfo.GameMode + 1 != (GameMode)currentParams.gameTypeIndex))
				{
					flag = false;
				}
				if (flag)
				{
					hostInfo.ping = SmartPingManager.GetPing1(hostInfo.ip);
					array.Add(hostInfo);
				}
				assembleIndex++;
			}
		}
	}

	private void BeginAssemble()
	{
		array.Clear();
		assembleOrderComplete = false;
		currentSortOrder.complete = false;
		assembleIndex = 0;
	}

	private void ReassembleList()
	{
		array.Clear();
		assembleOrderComplete = false;
		assembleIndex = 0;
	}

	private void Krutilka(Vector2 center)
	{
		float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
		ui.RotateGUI(angle, new Vector2(center.x + (float)(krutilka.width / 2), center.y + (float)(krutilka.height / 2)));
		ui.Picture(new Vector2(center.x, center.y), krutilka);
		ui.RotateGUI(0f, Vector2.zero);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.BeginGroup(Rect, windowID != gui.FocusedWindow);
		ui.color = new Color(1f, 1f, 1f, visibility);
		ui.Picture(new Vector2(50f, 40f), gui.games_bg);
		ui.BeginGroup(new Rect(50f, 40f, gui.games_bg.width, gui.games_bg.height));
		if (typeDropDown || mapDropDown || windowID != gui.FocusedWindow)
		{
			UiState.enabled = false;
		}
		if (ui.Button(icolHC, "HC", headersStyle))
		{
			SetSort(GameSortOrder.hardcore);
		}
		if (ui.Button(icolServerName, Language.SGServer, headerGameNameStyle))
		{
			SetSort(GameSortOrder.gameName);
		}
		if (ui.Button(icolMap, Language.SGMap, headersStyle))
		{
			SetSort(GameSortOrder.map);
		}
		if (ui.Button(icolPlayers, Language.SGPlayers, headersStyle))
		{
			SetSort(GameSortOrder.players);
		}
		if (ui.Button(icolMode, Language.SGMode, headersStyle))
		{
			SetSort(GameSortOrder.mode);
		}
		if (ui.Button(icolPing, Language.TabPing, headersStyle))
		{
			SetSort(GameSortOrder.ping);
		}
		if (ui.Button(icolLevel, Language.CarrLVL, headersStyle))
		{
			SetSort(GameSortOrder.level);
		}
		if (ui.Button(icolExpCoef, Language.SGRate, headersStyle))
		{
			SetSort(GameSortOrder.expCoef);
		}
		ScrollRect2.Set(ScrollRect2.x, ScrollRect2.y, ScrollRect2.width, FillDensity * array.Count);
		if (ScrollRect2.height < ScrollRect1.height)
		{
			ScrollRect2.Set(ScrollRect2.x, ScrollRect2.y, ScrollRect2.width, ScrollRect1.height);
		}
		scrollPosition = ui.GuiBeginScrollView(ScrollRect1, scrollPosition, ScrollRect2, alwaysShowHorizontal: false, alwaysShowVertical: false);
		if (scrollPosition.y < 0f)
		{
			scrollPosition.y = 0f;
		}
		if (gameListAssembled && !gameNotFound)
		{
			for (int i = (int)(scrollPosition.y / (float)FillDensity); (float)i < (scrollPosition.y + ScrollRect1.height) / (float)FillDensity; i++)
			{
				if (i < array.Count)
				{
					GameListItem(i, array[i]);
				}
			}
			if (_showFriend)
			{
				friendNicknameStyle.alignment = TextAnchor.UpperLeft;
				if (_index >= 0 && _index < array.Count)
				{
					Helpers.HintList(friendsRect, array[_index].FriendsList, friendNicknameStyle, left: false, -150f, 0f);
				}
				friendNicknameStyle.alignment = TextAnchor.MiddleLeft;
			}
		}
		else if (gameNotFound)
		{
			ui.TextLabel(new Rect(0f, 150f, gui.games_bg.width, 22f), Language.GamelistIsNotAvailable, 18, "#FFFFFF_D", TextAnchor.MiddleCenter);
		}
		else
		{
			ui.TextLabel(new Rect(0f, 150f, gui.games_bg.width, 22f), Language.GettingServerList, 18, "#FFFFFF_D", TextAnchor.MiddleCenter);
			Krutilka(new Vector2((gui.games_bg.width - krutilka.width) / 2, 180f));
		}
		ui.GuiEndScrollView();
		UiState.enabled = true;
		if (CVars.IsStandaloneRealm)
		{
			currentParams.showProtected = ui.ProtectedToggle(new Vector2(30f, 25f), currentParams.showProtected, ref currentParams.bshowOnlyMyLevel, ref currentParams.showFull);
			currentParams.showFriends = ui.FriendsToggle(new Vector2(65f, 25f), currentParams.showFriends, ref currentParams.bshowOnlyMyLevel, ref currentParams.showFull);
			currentParams.showHardcore = ui.HardcoreToggle(new Vector2(100f, 25f), currentParams.showHardcore, ref currentParams.bshowOnlyMyLevel, ref currentParams.showFull);
			currentParams.showClan = ui.ClanToggle(new Vector2(135f, 25f), currentParams.showClan);
			int num = 175;
			ui.TextField(new Rect(num, 25f, 200f, 50f), Language.Map.ToUpper());
			ui.TextField(new Rect((Language.CurrentLanguage != ELanguage.RU) ? 392 : 412, 25f, 200f, 50f), Language.Mode.ToUpper());
			ui.BeginGroup(new Rect((Language.CurrentLanguage != ELanguage.RU) ? (num + 30) : (num + 40), 25f, 220f, 300f), windowID != gui.FocusedWindow || typeDropDown);
			serverGUI.DropDown(new Vector2(0f, 0f), ref mapScrollPos, ref mapDropDown, mapNames, ref currentParams.MapIndex);
			ui.EndGroup();
			ui.BeginGroup(new Rect(458f, 25f, 220f, 300f), windowID != gui.FocusedWindow || mapDropDown);
		}
		else
		{
			currentParams.showFriends = ui.FriendsToggle(new Vector2(30f, 25f), currentParams.showFriends, ref currentParams.bshowOnlyMyLevel, ref currentParams.showFull);
			currentParams.showHardcore = ui.HardcoreToggle(new Vector2(65f, 25f), currentParams.showHardcore, ref currentParams.bshowOnlyMyLevel, ref currentParams.showFull);
			currentParams.showClan = ui.ClanToggle(new Vector2(100f, 25f), currentParams.showClan);
			ui.TextField(new Rect(145f, 25f, 200f, 50f), Language.Map.ToUpper());
			ui.TextField(new Rect((Language.CurrentLanguage != ELanguage.RU) ? 380 : 400, 25f, 200f, 50f), Language.Mode.ToUpper());
			ui.BeginGroup(new Rect((Language.CurrentLanguage != ELanguage.RU) ? 180 : 190, 25f, 220f, 300f), windowID != gui.FocusedWindow || typeDropDown);
			serverGUI.DropDown(new Vector2(0f, 0f), ref mapScrollPos, ref mapDropDown, mapNames, ref currentParams.MapIndex);
			ui.EndGroup();
			ui.BeginGroup(new Rect(450f, 25f, 220f, 300f), windowID != gui.FocusedWindow || mapDropDown);
		}
		serverGUI.DropDown(new Vector2(0f, 0f), ref typeScrollPos, ref typeDropDown, gameModesNames, ref currentParams.gameTypeIndex);
		ui.EndGroup();
		if (Peer.PeerType == NetPeerType.Disconnected)
		{
			if ((sorting || ctime > 0f) && !gameNotFound && startGameSearchingTime <= 0f)
			{
				if (blinkUp)
				{
					blink += 0.05f;
					if (blink > 1f)
					{
						blinkUp = false;
					}
				}
				else
				{
					blink -= 0.05f;
					if (blink < 0f)
					{
						blinkUp = true;
					}
				}
				Color color = ui.color;
				ui.color = new Color(1f, 1f, 1f, blink);
				ui.TextLabel(new Rect(255f, 501f, 150f, 22f), Language.Sorting, 16, "#9d9d9d", TextAnchor.UpperRight);
				Krutilka(new Vector2(410f, 500f));
				ui.color = color;
				if (canShowSortingCaution)
				{
					EventFactory.Call("ShowPopup", new Popup(WindowsID.SearchGamesGUI, string.Empty, Language.Sorting, PopupState.progress, isError: false, Closable: false, "StopConnection", string.Empty));
					canShowSortingCaution = false;
					sortingCautionHided = false;
				}
			}
			if (ui.Button(new Vector2(492f, 500f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SGConnect, 15, "#adb0af").Clicked && reconnectTimer < (CW.Port.GameTime.realtimeSinceStartup))
			{
				reconnectTimer = (CW.Port.GameTime.realtimeSinceStartup) + 3f;
				Peer.JoinGame(selectedHostInfo);
			}
			ButtonState buttonState = default;
			buttonState.Clicked = false;
			if (refreshTimer.Elapsed == 0f)
			{
				buttonState = ui.Button(new Vector2(458f, 500f), gui.server_window[1], gui.server_window[2], gui.server_window[17], string.Empty);
				ui.Picture(new Vector2(464f, 504f), gui.server_window[9]);
			}
			else
			{
				ui.Picture(new Vector2(458f, 500f), gui.server_window[1]);
				ui.BeginGroup(new Rect(464f, 504f, 20f, 20f));
				ui.color = new Color(1f, refreshTimer.Elapsed / 5f, refreshTimer.Elapsed / 5f);
				ui.Picture(new Vector2(0f, 0f), gui.server_window[9]);
				ui.EndGroup();
				if (refreshTimer.Elapsed >= 5f)
				{
					refreshTimer.Stop();
				}
			}
			if (buttonState.Clicked)
			{
				SmartPingManager.Refresh();
				isSortedByPingAndPlayers = false;
				refreshTimer.Start();
				Peer.ForceUpdateServers();
				ReassembleList();
				currentSortOrder.complete = false;
				gameListAssembled = false;
				ctime = 0f;
				startGameSearchingTime = 0f;
			}
		}
		currentParams.showEmpty = ui.CheckBox(new Vector2(23f, 500f), currentParams.showEmpty, null, string.Empty);
		ui.TextField(new Rect(58f, 498f, 270f, 30f), Language.SGEmpty, 18, "#9d9d9d", TextAnchor.MiddleLeft);
		currentParams.showFull = ui.CheckBox(new Vector2(107f, 500f), currentParams.showFull, null, string.Empty);
		ui.TextField(new Rect(139f, 498f, 270f, 30f), Language.SGFull, 18, "#9d9d9d", TextAnchor.MiddleLeft);
		currentParams.bshowOnlyMyLevel = ui.CheckBox(new Vector2(190f, 500f), currentParams.bshowOnlyMyLevel, null, string.Empty);
		ui.TextField(new Rect(224f, 498f, 270f, 30f), Language.SGLevel, 18, "#9d9d9d", TextAnchor.MiddleLeft);
		float width = CWGUI.p.closeButtonSmall.normal.background.width;
		float height = CWGUI.p.closeButtonSmall.normal.background.height;
		if (ui.Button(new Rect(656f, 25f, width, height), string.Empty, CWGUI.p.closeButtonSmall) || CW.Port.GameInput.GetKeyUp(KeyCode.Escape))
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.SearchGamesGUI, string.Empty, Language.Sorting, PopupState.progress, isError: false, Closable: false, "StopConnection", string.Empty));
			Peer.Info = null;
			Hide();
			Peer.Disconnect(unloadAll: true);
			EventFactory.Call("ShowInterface");
		}
		ui.EndGroup();
		ui.EndGroup();
	}

	private void GameListItem(int i, HostInfo info)
	{
		int num = FillDensity * i;
		Color textColor = gameItemStyle.normal.textColor;
		if (info == selectedHostInfo)
		{
			if (ui.Button(new Rect(icolR.xMin, num, gui.server_window[11].width, gui.server_window[11].height), string.Empty, (!info.Friends) ? gameItemJoinButton : gameItemJoinButtonFr))
			{
				if ((CW.Port.GameTime.realtimeSinceStartup) - gameDoubleClick < 1f && reconnectTimer < (CW.Port.GameTime.realtimeSinceStartup))
				{
					reconnectTimer = (CW.Port.GameTime.realtimeSinceStartup) + 3f;
					Peer.JoinGame(info);
				}
				gameDoubleClick = (CW.Port.GameTime.realtimeSinceStartup);
			}
		}
		else if (ui.GuiToggle(new Rect(icolR.xMin, num, gui.server_window[11].width, gui.server_window[11].height), selectedGame == i, string.Empty, (!info.Friends) ? gameItemButtonStyle : gameItemButtonStyleFr))
		{
			if (selectedHostInfo != info)
			{
				gameDoubleClick = (CW.Port.GameTime.realtimeSinceStartup);
			}
			selectedHostInfo = info;
		}
		if (info.Friends)
		{
			ui.DrawTexture(new Rect(icolF.xMin + 7f, num + (FillDensity - CWGUI.p.FavoriteIcon.height) / 2, CWGUI.p.FavoriteIcon.width, CWGUI.p.FavoriteIcon.height), CWGUI.p.FavoriteIcon);
		}
		if (CVars.IsStandaloneRealm && info.IsProtected)
		{
			ui.DrawTexture(new Rect(icolHC.xMin - (float)gui.server_window[38].width * 1.5f, num + (FillDensity - gui.server_window[38].height) / 2, gui.server_window[38].width, gui.server_window[38].height), gui.server_window[38]);
		}
		if (info.Hardcore)
		{
			ui.DrawTexture(new Rect(icolHC.xMin, num + (FillDensity - gui.server_window[6].height) / 2, gui.server_window[6].width, gui.server_window[6].height), gui.server_window[6]);
		}
		else
		{
			ui.DrawTexture(new Rect(icolHC.xMin, num + (FillDensity - gui.server_window[5].height) / 2, gui.server_window[5].width, gui.server_window[5].height), gui.server_window[5]);
		}
		ui.Label(new Rect(icolServerName.x, (!info.Friends) ? num : (num - 7), icolServerName.width, FillDensity), info.IsLegacy ? ((SpanishText.Active ? "[Heredado] " : "[Legacy] ") + info.Name) : info.Name, gameServerNameStyle);
		if (info.Friends)
		{
			string text = info.FriendNick;
			Rect rect = new Rect(icolServerName.x, num + 16, icolServerName.width, 10f);
			if (info.FriendsCount > 1)
			{
				text = info.FriendNick + " + " + (info.FriendsCount - 1) + " " + ((info.FriendsCount <= 2) ? Language.FriendsOne : Language.FriendsSeveral);
			}
			ui.Label(new Rect(icolServerName.x, num + 6, icolServerName.width, FillDensity), text, friendNicknameStyle);
			if (rect.Contains(ui.MousePosition) && info.FriendsList.Count > 1)
			{
				_showFriend = true;
				_index = i;
				friendsRect = new Rect(icolServerName.x, num + 16, icolServerName.width, 10f);
			}
		}
		if (info.MinLevel > Main.UserInfo.currentLevel || info.MaxLevel < Main.UserInfo.currentLevel)
		{
			gameItemStyle.normal.textColor = red;
		}
		ui.Label(new Rect(icolLevel.x, num, icolLevel.width, FillDensity), info.MinLevel + "-" + info.MaxLevel, gameItemStyle);
		gameItemStyle.normal.textColor = textColor;
		ui.Label(new Rect(icolMap.x, num, icolMap.width, FillDensity), info.MapName, gameItemStyle);
		float num2 = ((!info.Hardcore) ? info.ExpCoef : (info.ExpCoef * CVars.g_hardcorexpCoef));
		ui.Label(new Rect(icolExpCoef.x, num, icolExpCoef.width, FillDensity), num2.ToString(), gameItemStyle);
		ui.Label(new Rect(icolMode.x, num, icolMode.width, FillDensity), info.GameMode.ToString(), gameItemStyle);
		gameItemStyle.normal.textColor = green;
		if (info.PlayerCount >= info.MaxPlayers)
		{
			gameItemStyle.normal.textColor = red;
		}
		ui.Label(new Rect(icolPlayers.x, num, icolPlayers.width, FillDensity), info.PlayerCount + "/" + info.MaxPlayers, gameItemStyle);
		gameItemStyle.normal.textColor = textColor;
		if (info.Ping > 100)
		{
			gameItemStyle.normal.textColor = red;
		}
		else
		{
			gameItemStyle.normal.textColor = yellow;
		}
		if (info.Ping < 20)
		{
			gameItemStyle.normal.textColor = green;
		}
		if (info.Ping >= 999)
		{
			gameItemStyle.normal.textColor = orange;
			ui.Label(new Rect(icolPing.x, num, icolPing.width, FillDensity), "---", gameItemStyle);
		}
		else
		{
			ui.Label(new Rect(icolPing.x, num, icolPing.width, FillDensity), info.Ping.ToString(), gameItemStyle);
		}
		gameItemStyle.normal.textColor = textColor;
	}

	private void SortServers()
	{
		if (currentSortOrder.order == GameSortOrder.ranked)
		{
			array.Sort((HostInfo user1, HostInfo user2) => currentSortOrder.inverse ? user1.Ranked.CompareTo(user2.Ranked) : user2.Ranked.CompareTo(user1.Ranked));
		}
		else if (currentSortOrder.order == GameSortOrder.friends)
		{
			array.Sort((HostInfo user1, HostInfo user2) => currentSortOrder.inverse ? user2.Friends.CompareTo(user1.Friends) : user1.Friends.CompareTo(user2.Friends));
		}
		else if (currentSortOrder.order == GameSortOrder.hardcore)
		{
			array.Sort((HostInfo user1, HostInfo user2) => currentSortOrder.inverse ? user2.Hardcore.CompareTo(user1.Hardcore) : user1.Hardcore.CompareTo(user2.Hardcore));
		}
		else if (currentSortOrder.order == GameSortOrder.gameName)
		{
			array.Sort((HostInfo user1, HostInfo user2) => currentSortOrder.inverse ? user2.Name.CompareTo(user1.Name) : user1.Name.CompareTo(user2.Name));
		}
		else if (currentSortOrder.order == GameSortOrder.map)
		{
			array.Sort((HostInfo user1, HostInfo user2) => currentSortOrder.inverse ? user2.MapName.CompareTo(user1.MapName) : user1.MapName.CompareTo(user2.MapName));
		}
		else if (currentSortOrder.order == GameSortOrder.players)
		{
			array.Sort((HostInfo user1, HostInfo user2) => currentSortOrder.inverse ? user2.PlayerCount.CompareTo(user1.PlayerCount) : user1.PlayerCount.CompareTo(user2.PlayerCount));
		}
		else if (currentSortOrder.order == GameSortOrder.mode)
		{
			array.Sort((HostInfo user1, HostInfo user2) => currentSortOrder.inverse ? user1.GameMode.CompareTo(user2.GameMode) : user2.GameMode.CompareTo(user1.GameMode));
		}
		else if (currentSortOrder.order == GameSortOrder.ping)
		{
			array.Sort((HostInfo user1, HostInfo user2) => currentSortOrder.inverse ? user1.Ping.CompareTo(user2.Ping) : user2.Ping.CompareTo(user1.Ping));
		}
		else if (currentSortOrder.order == GameSortOrder.level)
		{
			array.Sort((HostInfo user1, HostInfo user2) => currentSortOrder.inverse ? user1.MaxLevel.CompareTo(user2.MaxLevel) : user2.MaxLevel.CompareTo(user1.MaxLevel));
		}
		else if (currentSortOrder.order == GameSortOrder.expCoef)
		{
			array.Sort((HostInfo user1, HostInfo user2) => user2.ExpCoef.CompareTo(user1.ExpCoef));
		}
		else if (currentSortOrder.order == GameSortOrder.pingPlayers)
		{
			// The decompiled comparer returned -1 for every pair whose pings differ (Compare(a,b) and Compare(b,a) both -1), which Mono's
			// sort tolerated and .NET's throws on (this default sort ran every update: hundreds of exceptions per session). Same intent,
			// consistent: servers in the same 50 ms ping band together, the most populated first.
			array.Sort((HostInfo user1, HostInfo user2) =>
			{
				int band = (user1.Ping / 50).CompareTo(user2.Ping / 50);
				return band != 0 ? band : user2.PlayerCount.CompareTo(user1.PlayerCount);
			});
		}
		currentSortOrder.complete = true;
	}

	private void SortByFriends(List<HostInfo> list)
	{
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].Friends)
			{
				HostInfo item = list[i];
				list.Remove(list[i]);
				list.Insert(0, item);
			}
		}
	}
}
