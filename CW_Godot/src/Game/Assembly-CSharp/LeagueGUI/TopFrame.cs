using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class TopFrame : AbstractFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public bool Searching;

	public static bool RefreshPlayerData;

	private bool _isResult;

	private Texture2D _logo;

	private Texture2D _rArrow;

	private Texture2D _lArrow;

	private Player _player;

	private Timer _searchGameCooldown;

	private Rect TopFrameRect => new Rect((float)(CW.Port.Display.width - 800) * 0.5f, (float)(CW.Port.Display.height - 600) * 0.5f, 800f, 120f);

	private bool SearchGameEnabled
	{
		get
		{
			if (LeagueWindow.I.LeagueInfo.Offseason)
			{
				return false;
			}
			if (_searchGameCooldown.IsStarted && _searchGameCooldown.Time < 10f && !Searching)
			{
				return false;
			}
			return true;
		}
	}

	public override void OnStart()
	{
		_player = new Player();
		_logo = SpanishText.Texture("league_logo.png") ?? LeagueWindow.I.Textures.Logo;   // Spanish: "CW LIGA" instead of the Cyrillic word
		_rArrow = LeagueWindow.I.Textures.Arrows[2];
		_lArrow = LeagueWindow.I.Textures.Arrows[3];
		_searchGameCooldown = new Timer();
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.DrawTexture(new Rect(0f, 0f, CW.Port.Display.width, CW.Port.Display.height), LeagueWindow.I.Textures.Black);
		ui.GuiBeginGroup(TopFrameRect);
		ui.DrawTexture(new Rect((TopFrameRect.width - (float)_logo.width) * 0.5f, -15f, _logo.width, _logo.height), _logo);
		ui.DrawTexture(LeagueWindow.I.Rects.LeftStripedBackTextureRect, LeagueWindow.I.Textures.StripedBack);
		ui.DrawTexture(LeagueWindow.I.Rects.RightStripedBackTextureRect, LeagueWindow.I.Textures.StripedBack);
		UiState.enabled = SearchGameEnabled;
		if (SearchFrame.Accepted)
		{
			UiState.enabled = false;
		}
		if (ui.Button(LeagueWindow.I.Rects.SearchGameBtnRect, (!Searching) ? Language.LeagueSearchGame : Language.LeagueCancel, LeagueWindow.I.Styles.SearchGameBtnStyle))
		{
			if (Searching)
			{
				Searching = false;
				LeagueWindow.I.controller.SetState(LeagueWindow.I.controller.MainWindow);
				LeagueWindow.Timer.Stop();
				ClientLeagueSystem.CancelRequest();
			}
			else
			{
				_searchGameCooldown.Start();
				Searching = true;
				ClientLeagueSystem.SendRequest();
			}
		}
		if (SearchGameEnabled && UiState.enabled)
		{
			if (Searching)
			{
				ui.DrawTexture(new Rect(25f, 21f, _lArrow.width, _lArrow.height), _lArrow);
			}
			else
			{
				ui.DrawTexture(new Rect(285f, 21f, _rArrow.width, _rArrow.height), _rArrow);
			}
		}
		UiState.enabled = true;
		if (LeagueWindow.I.LeagueInfo.Offseason)
		{
			ui.Label(LeagueWindow.I.Rects.SeasonEndLabelRect, Language.LeagueSeasonBreak, LeagueWindow.I.Styles.BrownLabel);
			ui.Button(text: (!LeagueWindow.I.LeagueInfo.Offseason) ? MainGUI.Instance.SecondsTostringDDHHMMSS(LeagueWindow.I.LeagueInfo.SeasonCloseDate - HtmlLayer.serverUtc) : MainGUI.Instance.SecondsTostringDDHHMMSS(LeagueWindow.I.LeagueInfo.NextSeasonStart - HtmlLayer.serverUtc), position: LeagueWindow.I.Rects.TimerBackTextureRect, style: LeagueWindow.I.Styles.TimerBreak);
		}
		else
		{
			ui.Label(LeagueWindow.I.Rects.SeasonEndLabelRect, Language.LeagueSeasonEnd, LeagueWindow.I.Styles.BrownLabel);
			string text = MainGUI.Instance.SecondsTostringDDHHMMSS(LeagueWindow.I.LeagueInfo.SeasonCloseDate - HtmlLayer.serverUtc);
			ui.Button(LeagueWindow.I.Rects.TimerBackTextureRect, text, LeagueWindow.I.Styles.Timer);
		}
		ui.DrawTexture(LeagueWindow.I.Rects.BoosterTextureRect, LeagueWindow.I.Textures.Booster);
		ui.Label(LeagueWindow.I.Rects.BoosterLabelRect, Language.LeagueBoosters.ToUpper(), LeagueWindow.I.Styles.BlackLabel);
		float width = CarrierGUI.I.Class_skills[0].width;
		float height = CarrierGUI.I.Class_skills[0].height;
		for (byte b = 0; b < 2; b++)
		{
			ui.DrawTexture(new Rect(130 + b * 80, 57f, width, height), CarrierGUI.I.Class_skills[153 + b]);
			if (Main.UserInfo.skillUnlocked(Skills.lp_gain))
			{
				ui.DrawTexture(new Rect(130f, 57f, width, height), CarrierGUI.I.Class_skill_button[0]);
			}
			if (Main.UserInfo.skillUnlocked(Skills.lp_protect))
			{
				ui.DrawTexture(new Rect(210f, 57f, width, height), CarrierGUI.I.Class_skill_button[0]);
			}
		}
		_player.DrawAvatar(470f, 5f);
		_player.DrawPlayerInfo(470f, 5f);
		_player.DrawPlayerStats(470f, 5f);
		if (SearchFrame.Accepted)
		{
			UiState.enabled = false;
		}
		if (ui.Button(LeagueWindow.I.Rects.CloseBtnRect, string.Empty, LeagueWindow.I.Styles.CloseBtnStyle))
		{
			LeagueWindow.I.Enabled = false;
			if (Searching)
			{
				Searching = false;
				LeagueWindow.Timer.Stop();
				ClientLeagueSystem.CancelRequest();
			}
			LeagueWindow.I.controller.SetState(LeagueWindow.I.controller.MainWindow);
		}
		UiState.enabled = true;
		ui.GuiEndGroup();
	}

	public override void OnUpdate()
	{
		if (LeagueWindow.I.controller.CurrentWindow != LeagueWindow.I.controller.MatchmakeWindow)
		{
			Searching = false;
		}
		if (RefreshPlayerData)
		{
			_player.RefreshData();
			RefreshPlayerData = false;
		}
	}
}
