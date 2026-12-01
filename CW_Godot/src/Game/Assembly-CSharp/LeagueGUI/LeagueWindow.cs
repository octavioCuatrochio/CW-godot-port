using System;
using ClanSystemGUI;
using CW.Port;
using CW.UI;

namespace LeagueGUI;

[Serializable]
internal class LeagueWindow
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	[Serializable]
	internal class GroupTexture
	{
		public Texture2D Black;

		public Texture2D LightGray;

		public Texture2D Gray;

		public Texture2D DarkGray;

		public Texture2D Green;

		public Texture2D Logo;

		public Texture2D Booster;

		public Texture2D PrizePlaceBack;

		public Texture2D StripedBack;

		public Texture2D TimerBack;

		public Texture2D Champion;

		public Texture2D Rank;

		public Texture2D Twister;

		public Texture2D BlueGlow;

		public Texture2D RedGlow;

		public Texture2D MyPositionIcon;

		public Texture2D[] OnlineSpot;

		public Texture2D[] PrizePlaceStripes;

		public Texture2D[] TeamIcon;

		public Texture2D[] Arrows;

		public Texture2D[] ResultTextures;
	}

	[Serializable]
	internal class GroupStyle
	{
		public UiStyle ScrollBar;

		public UiStyle SearchGameBtnStyle;

		public UiStyle CloseBtnStyle;

		public UiStyle InfoBtnStyle;

		public UiStyle AcceptBtn;

		public UiStyle ActiveAdBtnStyle;

		public UiStyle InactiveAdBtnStyle;

		public UiStyle LongBtnStyle;

		public UiStyle SmallBtnStyle;

		public UiStyle RefreshBtnStyle;

		public UiStyle Timer;

		public UiStyle TimerBreak;

		public UiStyle WhiteLabel14;

		public UiStyle WhiteLabel14L;

		public UiStyle WhiteLabel15;

		public UiStyle WhiteLabel16;

		public UiStyle WhiteLabel20;

		public UiStyle GrayLabel;

		public UiStyle DarkGrayLabel;

		public UiStyle BrownLabel;

		public UiStyle BrownLabelR;

		public UiStyle BrownLabel28;

		public UiStyle BlackLabel;

		public UiStyle GrayWhiteLabel;

		public UiStyle BlueLabel28;

		public UiStyle RedLabel28;

		public UiStyle WhiteKorataki34;

		public UiStyle GPLabel;

		public UiStyle CRLabel;

		public UiStyle LpGainBtn;

		public UiStyle LpProtectBtn;

		public UiStyle tmpStyle;
	}

	[Serializable]
	internal class GroupRect
	{
		public Rect CloseBtnRect = default;

		public Rect SearchGameBtnRect = default;

		public Rect BoosterTextureRect = default;

		public Rect BoosterLabelRect = default;

		public Rect SeasonEndLabelRect = default;

		public Rect LeftStripedBackTextureRect = default;

		public Rect RightStripedBackTextureRect = default;

		public Rect TimerBackTextureRect = default;

		public Rect TwisterTextureRect = default;

		public Rect AdvertisingHeaderRect = default;

		public Rect AdvertisingBodyRect = default;

		public Rect PlayerCountRect = default;

		public Rect StartTimerRect = default;

		public Rect[] ResultHeaderRects = new Rect[10];

		public Rect[] RatingHeaderRects = new Rect[8];

		public Rect[] RatingBarRects = new Rect[10];

		public Rect[] SearchingRects = new Rect[11];

		public Rect[] GatheringRects = new Rect[5];

		public Rect[] GatheringHeaderRects = new Rect[7];

		public Rect[] TeamIconTextureRects = new Rect[2];

		public Rect[] TeamLabelRects = new Rect[2];
	}

	[Serializable]
	internal class GroupList
	{
		public ScrollList RatingList = new ScrollList();

		public ScrollList RatingPastList = new ScrollList();

		public ScrollList RatingFutureList = new ScrollList();

		public ScrollList RulesList = new ScrollList();

		public ScrollList ResultList = new ScrollList();

		public ScrollList GatheringUsecList = new ScrollList();

		public ScrollList GatheringBearList = new ScrollList();
	}

	[HideInInspector]
	public LeagueRatingInfo[] LeagueRatingInfo;

	public static LeagueWindow I = null;

	public static Timer Timer = new Timer();

	public UiSkin skin;

	public LeagueInfo LeagueInfo;

	public LeagueWindowController controller;

	public TopFrame topFrame = new TopFrame();

	public bool Enabled;

	public GroupTexture Textures = new GroupTexture();

	public GroupStyle Styles = new GroupStyle();

	public GroupRect Rects = new GroupRect();

	public GroupList Lists = new GroupList();

	public Color[] RankColor;

	public AudioClip MatchFound;

	public AudioClip TimerClip;

	public AnimationCurve AlphaCurve;

	[HideInInspector]
	public Alpha LeagueAlpha = new Alpha();

	public SeasonState SeasonState;

	public LeagueWindow()
	{
		I = this;
		controller = new LeagueWindowController();
	}

	public void InitRect(ref Rect rect, UiStyle style)
	{
		rect.Set(rect.x, rect.y, style.normal.background.width, style.normal.background.height);
	}

	public void InitRect(ref Rect rect, Texture2D texture)
	{
		rect.Set(rect.x, rect.y, texture.width, texture.height);
	}

	public void Start()
	{
		Enabled = true;
		InitRect(ref Rects.CloseBtnRect, Styles.CloseBtnStyle);
		InitRect(ref Rects.SearchGameBtnRect, Styles.SearchGameBtnStyle);
		InitRect(ref Rects.BoosterTextureRect, Textures.Booster);
		InitRect(ref Rects.RightStripedBackTextureRect, Textures.StripedBack);
		InitRect(ref Rects.TimerBackTextureRect, Textures.TimerBack);
		InitRect(ref Rects.TimerBackTextureRect, Styles.Timer);
		InitRect(ref Rects.TwisterTextureRect, Textures.Twister);
		InitRect(ref Rects.SearchingRects[6], Styles.AcceptBtn);
		InitRect(ref Rects.TeamIconTextureRects[0], Textures.TeamIcon[0]);
		InitRect(ref Rects.TeamIconTextureRects[1], Textures.TeamIcon[1]);
		InitRect(ref Rects.ResultHeaderRects[0], Textures.BlueGlow);
		topFrame.OnStart();
		controller.OnStart();
		controller.SetState(controller.MainWindow);
		LeagueAlpha = new Alpha();
		ClientLeagueSystem.OnCanelGame = OnCancelGame;
		ClientLeagueSystem.OnJoinGame = OnJoinGame;
		ClientLeagueSystem.OnMatchEnd = OnMatchEnd;
		ClientLeagueSystem.OnReadyGame = OnReadyGame;
		ClientLeagueSystem.OnSendRequest = OnAcceptRequest;
		ClientLeagueSystem.OnCancelRequest = OnCancelRequest;
		ClientLeagueSystem.OnWaitingPlayers = OnWaitingPlayers;
		ClientLeagueSystem.OnMapLoding = OnMapLoading;
		ClientLeagueSystem.OnMatchStating = OnMatchStarting;
		controller.DownloadRankPoints();
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (!LeagueAlpha.Visible && Enabled)
		{
			LeagueAlpha.Show(0.5f, 0f);
		}
		Color color = ui.GuiColor;
		ui.GuiColor = Colors.alpha(ui.GuiColor, LeagueAlpha.visibility);
		topFrame.Draw(ui);
		UiSkin gUISkin = UiState.skin;
		UiState.skin = I.skin;
		controller.Draw(ui);
		UiState.skin = gUISkin;
		ui.GuiColor = color;
	}

	public void OnUpdate()
	{
		topFrame.OnUpdate();
		controller.OnUpdate();
	}

	private void OnReadyGame()
	{
		controller.CurrentWindow.OnReadyGame();
	}

	public void Reset()
	{
		topFrame.Searching = false;
		topFrame.OnStart();
		controller.OnStart();
		controller.SetState(controller.MainWindow);
		LeagueAlpha = new Alpha();
	}

	private void OnCancelGame()
	{
		topFrame.Searching = false;
		controller.CurrentWindow.OnCancelGame();
	}

	private void OnJoinGame()
	{
		I.Enabled = false;
	}

	private void OnMatchEnd()
	{
		controller.SetState(controller.ResultWindow);
		Main.AddDatabaseRequestCallBack<LoadProfileInfo>(() =>
		{
			TopFrame.RefreshPlayerData = true;
		}, () =>
		{
		}, new object[0]);
	}

	private void OnAcceptRequest()
	{
		topFrame.Searching = true;
		controller.SetState(I.controller.MatchmakeWindow);
		controller.MatchmakeWindow.OnStart();
		Timer.Start();
	}

	private void OnCancelRequest()
	{
		if (SearchFrame.Accepted)
		{
			topFrame.Searching = true;
			ClientLeagueSystem.SendRequest();
		}
		else
		{
			topFrame.Searching = false;
			controller.SetState(controller.MainWindow);
		}
		SearchFrame.Accepted = false;
	}

	private void OnWaitingPlayers()
	{
		controller.CurrentWindow.OnWaitingPlayers();
	}

	private void OnMapLoading()
	{
		controller.CurrentWindow.OnMapLoading();
	}

	private void OnMatchStarting()
	{
		controller.CurrentWindow.OnMatchStarting();
	}
}
