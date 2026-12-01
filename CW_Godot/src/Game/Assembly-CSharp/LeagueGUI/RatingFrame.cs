using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class RatingFrame : AbstractFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private bool _showDropDown;

	private bool _playerInTop;

	private bool _ratingLoaded;

	private int _scrollTo;

	private string _current;

	private string _past;

	private string _future;

	private List<string> scroll = new List<string>();

	private string _btnTitle = string.Empty;

	private Twister _twister;

	private float refreshCD = 10f;

	private Timer refreshTimer = new Timer();

	private Color tempColor;

	private bool RefreshAvailable
	{
		get
		{
			if (!refreshTimer.IsStarted)
			{
				return true;
			}
			return refreshTimer.Time > refreshCD;
		}
	}

	private Rect RatingFrameRect => new Rect((float)CW.Port.Display.width * 0.5f + 4f, (float)(CW.Port.Display.height - 600) * 0.5f + 120f, 395f, 470f);

	public override void OnStart()
	{
		_current = Language.LeagueCurrent.ToUpper();
		_past = Language.LeaguePast.ToUpper();
		_future = Language.LeagueFuture.ToUpper();
		_showDropDown = false;
		scroll.Clear();
		_btnTitle = ((!LeagueWindow.I.LeagueInfo.Offseason) ? _current : _past);
		scroll.Add(_current);
		scroll.Add(_past);
		scroll.Add(_future);
		if (LeagueWindow.I.LeagueInfo.Offseason)
		{
			LoadPasRating();
		}
		else
		{
			LoadRating();
		}
		_twister = new Twister();
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.GuiBeginGroup(RatingFrameRect);
		ui.DrawTexture(new Rect(0f, 0f, RatingFrameRect.width, 20f), LeagueWindow.I.Textures.Black);
		ui.DrawTexture(new Rect(0f, 20f, RatingFrameRect.width - 4f, RatingFrameRect.height - 20f), LeagueWindow.I.Textures.Gray);
		LeagueWindow.I.Styles.BrownLabel.alignment = TextAnchor.MiddleLeft;
		ui.Label(new Rect(5f, 4f, 50f, 14f), (LeagueWindow.I.SeasonState != SeasonState.past) ? Language.LeagueRating : Language.LeagueWinners, LeagueWindow.I.Styles.BrownLabel);
		if (!LeagueWindow.I.LeagueInfo.Offseason)
		{
			tempColor = ui.GuiColor;
			if (refreshTimer.IsStarted)
			{
				ui.GuiColor = new Color(1f, refreshTimer.Time / refreshCD, refreshTimer.Time / refreshCD);
			}
			if (ui.Button(new Rect(373f, 21f, 17f, 16f), string.Empty, LeagueWindow.I.Styles.RefreshBtnStyle) && RefreshAvailable)
			{
				refreshTimer.Start();
				Main.AddDatabaseRequestCallBack<LoadProfileInfo>(() =>
				{
					TopFrame.RefreshPlayerData = true;
				}, () =>
				{
				}, new object[0]);
				LoadRating();
			}
			ui.GuiColor = tempColor;
			if (ui.Button(new Rect(277f, 1f, 20f, 15f), string.Empty, LeagueWindow.I.Styles.SmallBtnStyle))
			{
				LeagueRatingInfo[] leagueRatingInfo = LeagueWindow.I.LeagueRatingInfo;
				foreach (LeagueRatingInfo leagueRatingInfo2 in leagueRatingInfo)
				{
					if (leagueRatingInfo2.uid == Main.UserInfo.userID)
					{
						_playerInTop = true;
						_scrollTo = leagueRatingInfo2.place;
					}
				}
				if (!_playerInTop)
				{
					LoadRating(loadPlayerPosition: true);
				}
				else
				{
					LeagueWindow.I.Lists.RatingList.ScrollPosition.y = LeagueWindow.I.Lists.RatingList.FillDensity * (float)(_scrollTo - 1);
				}
			}
		}
		ui.DrawTexture(new Rect(285f, 3f, 5f, 11f), LeagueWindow.I.Textures.MyPositionIcon);
		if (ui.Button(new Rect(300f, 1f, 88f, 15f), _btnTitle, LeagueWindow.I.Styles.LongBtnStyle))
		{
			_showDropDown = !_showDropDown;
		}
		ui.DrawTexture(new Rect(375f, 4f, LeagueWindow.I.Textures.Arrows[0].width, LeagueWindow.I.Textures.Arrows[0].height), LeagueWindow.I.Textures.Arrows[0]);
		LeagueWindow.I.Styles.BrownLabel.alignment = TextAnchor.MiddleCenter;
		ui.Label(LeagueWindow.I.Rects.RatingHeaderRects[0], "#", LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.RatingHeaderRects[1], Language.LeagueRank, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.RatingHeaderRects[2], Language.LeagueRatingHeaderLvl, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.RatingHeaderRects[3], Language.LeagueRatingHeaderNameNick, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.RatingHeaderRects[4], Language.LeagueRatingHeaderLP, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.RatingHeaderRects[5], Language.LeagueRatingHeaderWins, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.RatingHeaderRects[6], Language.LeagueRatingHeaderDefeats, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.RatingHeaderRects[7], Language.LeagueRatingHeaderLeaves, LeagueWindow.I.Styles.DarkGrayLabel);
		UiState.enabled = !_showDropDown;
		if (_ratingLoaded)
		{
			if (_btnTitle == _past)
			{
				LeagueWindow.I.Lists.RatingPastList.Draw(ui);
			}
			else if (_btnTitle == _future)
			{
				LeagueWindow.I.Lists.RatingFutureList.Draw(ui);
			}
			else
			{
				LeagueWindow.I.Lists.RatingList.Draw(ui);
			}
		}
		else
		{
			_twister.DrawAt(170f, 180f, 180f);
			LeagueWindow.I.Styles.GrayLabel.alignment = TextAnchor.MiddleCenter;
			ui.Label(new Rect(0f, 235f, RatingFrameRect.width, 14f), Language.CWMainLoadRating.ToLower(), LeagueWindow.I.Styles.GrayLabel);
			LeagueWindow.I.Styles.GrayLabel.alignment = TextAnchor.MiddleLeft;
		}
		UiState.enabled = true;
		if (_showDropDown)
		{
			ShowDropDownScroll();
		}
		ui.GuiEndGroup();
	}

	private void ShowDropDownScroll()
	{
		float width = LeagueWindow.I.Styles.LongBtnStyle.normal.background.width;
		float height = LeagueWindow.I.Styles.LongBtnStyle.normal.background.height;
		for (byte b = 0; b < scroll.Count; b++)
		{
			if (scroll[b] == _btnTitle)
			{
				scroll.Remove(scroll[b]);
				scroll.Add(_btnTitle);
			}
			else
			{
				if (LeagueWindow.I.LeagueInfo.Offseason && scroll[b] == _current)
				{
					UiState.enabled = false;
				}
				if (!LeagueWindow.I.LeagueInfo.Offseason && scroll[b] == _future)
				{
					UiState.enabled = false;
				}
				if (ui.Button(new Rect(300f, 20 + 20 * b, width, height), scroll[b], LeagueWindow.I.Styles.LongBtnStyle))
				{
					_btnTitle = scroll[b];
					if (_btnTitle == _current)
					{
						LeagueWindow.I.SeasonState = SeasonState.current;
					}
					else if (_btnTitle == _past)
					{
						LeagueWindow.I.SeasonState = SeasonState.past;
					}
					else
					{
						LeagueWindow.I.SeasonState = SeasonState.future;
						LoadFutureRating();
					}
					_showDropDown = !_showDropDown;
				}
				UiState.enabled = true;
			}
		}
		// Event.current.isMouse: once per mouse event the IMGUI pass saw this frame
		for (int me = 0; me < ui.MouseEventCount; me++)
		{
			_showDropDown = !_showDropDown;
		}
	}

	private void GenerateList()
	{
		LeagueWindow.I.Lists.RatingList.Clear();
		for (int i = 0; i < LeagueWindow.I.LeagueRatingInfo.Length; i++)
		{
			LeagueWindow.I.Lists.RatingList.Add(new RatingBar(LeagueWindow.I.LeagueRatingInfo[i]));
		}
		_ratingLoaded = true;
	}

	private void GeneratePastList()
	{
		LeagueWindow.I.Lists.RatingPastList.Clear();
		for (int i = 0; i < LeagueWindow.I.LeagueRatingInfo.Length; i++)
		{
			LeagueWindow.I.Lists.RatingPastList.Add(new ExtendedRatingBar(LeagueWindow.I.LeagueRatingInfo[i]));
		}
		_ratingLoaded = true;
	}

	private void GenerateFutureList()
	{
		LeagueWindow.I.Lists.RatingFutureList.Clear();
		for (int i = 0; i < LeagueWindow.I.LeagueRatingInfo.Length; i++)
		{
			LeagueWindow.I.Lists.RatingFutureList.Add(new RatingBar(LeagueWindow.I.LeagueRatingInfo[i]));
		}
		_ratingLoaded = true;
	}

	private void LoadRating(bool loadPlayerPosition = false)
	{
		_ratingLoaded = false;
		Main.AddDatabaseRequestCallBack<LoadLeagueRating>(() =>
		{
			GenerateList();
		}, () =>
		{
		}, new object[1] { loadPlayerPosition });
	}

	private void LoadPasRating()
	{
		Main.AddDatabaseRequestCallBack<LoadLeagueRating>(() =>
		{
			GeneratePastList();
		}, () =>
		{
		}, new object[0]);
	}

	private void LoadFutureRating()
	{
		Main.AddDatabaseRequestCallBack<LoadLeagueRating>(() =>
		{
			GenerateFutureList();
		}, () =>
		{
		}, new object[0]);
	}
}
