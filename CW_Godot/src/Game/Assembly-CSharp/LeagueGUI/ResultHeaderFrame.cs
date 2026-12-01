using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class ResultHeaderFrame : AbstractFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private class ShowPoints
	{
		private CurveEval _alpha;

		private Timer _timer;

		private Color _tempColor;

		public string Points = string.Empty;

		public void Awake()
		{
			_alpha = new CurveEval(LeagueWindow.I.AlphaCurve);
			_timer = new Timer();
			_tempColor = ui.GuiColor;
		}

		public void Draw(CW.UI.UiDraw ui)
		{
			if (!_timer.IsStarted)
			{
				_timer.Start();
			}
			if (_timer.Time > 5f)
			{
				if (_alpha.Value >= 1f)
				{
					_alpha.Start(invert: true);
				}
				else
				{
					_alpha.Start();
				}
				_timer.Start();
			}
			ui.GuiColor = new Color(1f, 1f, 1f, _alpha.Value);
			ui.Label(new Rect(0f, -10f, 792f, 78f), Points, LeagueWindow.I.Styles.WhiteKorataki34);
			ui.Label(new Rect(0f + ui.CalcWidth("1", MainGUI.Instance.fontMicra, 34) / 2f, 15f, 792f, 78f), "LEAGUE POINTS", LeagueWindow.I.Styles.WhiteLabel14);
			ui.GuiColor = new Color(1f, 1f, 1f, 1f - _alpha.Value);
			string text = (LeagueHelpers.GetNextRank(LeagueWindow.I.LeagueInfo.UserLp) - LeagueWindow.I.LeagueInfo.UserLp).ToString();
			ui.Label(new Rect(0f, -10f, 792f, 78f), text, LeagueWindow.I.Styles.WhiteKorataki34);
			ui.Label(new Rect(-11f, 15f, 792f, 78f), Language.LeaguePointLeft, LeagueWindow.I.Styles.WhiteLabel14);
			LeagueHelpers.DrawRank(430f, 43f, LeagueHelpers.GetNextRank(LeagueWindow.I.LeagueInfo.UserLp), 1f - _alpha.Value);
			ui.GuiColor = _tempColor;
		}
	}

	private bool win;

	private bool tie;

	private ShowPoints _points = new ShowPoints();

	private Texture2D _glow;

	private Rect HeaderRect => new Rect((float)(CW.Port.Display.width - 800) * 0.5f + 4f, (float)(CW.Port.Display.height - 600) * 0.5f + 112f, 792f, 78f);

	public override void OnStart()
	{
		InitRect();
		if ((bool)Peer.ClientGame)
		{
			if (Peer.ClientGame.LocalPlayer.IsBear)
			{
				win = Peer.ClientGame.BearWinCount > Peer.ClientGame.UsecWinCount;
			}
			else
			{
				win = Peer.ClientGame.BearWinCount < Peer.ClientGame.UsecWinCount;
			}
			CW.Port.Log.Info(Peer.ClientGame.BearWinCount + " " + Peer.ClientGame.UsecWinCount);
			tie = Peer.ClientGame.BearWinCount == Peer.ClientGame.UsecWinCount;
		}
		_points.Awake();
		_glow = LeagueWindow.I.Textures.BlueGlow;
		if (!win || tie)
		{
			_glow = LeagueWindow.I.Textures.RedGlow;
		}
		if (win)
		{
			_points.Points = LeagueWindow.I.LeagueInfo.WinPoint.ToString();
			if (Main.UserInfo.skillUnlocked(Skills.lp_gain))
			{
				_points.Points = "+" + (LeagueWindow.I.LeagueInfo.WinPoint + 5);
			}
		}
		else
		{
			_points.Points = LeagueWindow.I.LeagueInfo.LosePoint.ToString();
			if (Main.UserInfo.skillUnlocked(Skills.lp_protect))
			{
				_points.Points = "-" + (LeagueWindow.I.LeagueInfo.LosePoint + 5);
			}
		}
		if (tie)
		{
			_points.Points = "0";
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		string text = ((!win) ? Language.LeagueYourTeamLose : Language.LeagueYourTeamWon);
		if (tie)
		{
			text = Language.LeagueTie;
		}
		UiStyle style = ((!win) ? LeagueWindow.I.Styles.RedLabel28 : LeagueWindow.I.Styles.BlueLabel28);
		if (tie)
		{
			style = LeagueWindow.I.Styles.RedLabel28;
		}
		ui.GuiBeginGroup(HeaderRect);
		LeagueWindow.I.Styles.BrownLabel.alignment = TextAnchor.MiddleLeft;
		ui.Label(LeagueWindow.I.Rects.ResultHeaderRects[1], Language.LeagueGoneGameResult, LeagueWindow.I.Styles.BrownLabel);
		ui.Label(LeagueWindow.I.Rects.ResultHeaderRects[2], text, style);
		LeagueWindow.I.Styles.BrownLabel.alignment = TextAnchor.MiddleRight;
		ui.Label(LeagueWindow.I.Rects.ResultHeaderRects[5], Language.LeagueMap, LeagueWindow.I.Styles.BrownLabel);
		ui.Label(LeagueWindow.I.Rects.ResultHeaderRects[6], Language.LeagueMode, LeagueWindow.I.Styles.BrownLabel);
		LeagueWindow.I.Styles.BrownLabel.alignment = TextAnchor.MiddleCenter;
		ui.Label(LeagueWindow.I.Rects.ResultHeaderRects[3], ClientLeagueSystem.Map, LeagueWindow.I.Styles.WhiteLabel14L);
		ui.Label(LeagueWindow.I.Rects.ResultHeaderRects[4], ClientLeagueSystem.Mode, LeagueWindow.I.Styles.WhiteLabel14L);
		if (ui.Button(LeagueWindow.I.Rects.ResultHeaderRects[8], Language.LeagueNext, LeagueWindow.I.Styles.LongBtnStyle))
		{
			LeagueWindow.I.controller.SetState(LeagueWindow.I.controller.MainWindow);
		}
		ui.DrawTexture(new Rect(775f, 48f, LeagueWindow.I.Textures.Arrows[1].width, LeagueWindow.I.Textures.Arrows[1].height), LeagueWindow.I.Textures.Arrows[1]);
		ui.DrawTexture(new Rect((HeaderRect.width - (float)_glow.width) / 2f, 0f, _glow.width, _glow.height), _glow);
		_points.Draw(ui);
		ui.GuiEndGroup();
	}

	private void InitRect()
	{
		LeagueWindow.I.InitRect(ref LeagueWindow.I.Rects.ResultHeaderRects[7], LeagueWindow.I.Styles.LongBtnStyle);
		LeagueWindow.I.InitRect(ref LeagueWindow.I.Rects.ResultHeaderRects[8], LeagueWindow.I.Styles.LongBtnStyle);
	}
}
