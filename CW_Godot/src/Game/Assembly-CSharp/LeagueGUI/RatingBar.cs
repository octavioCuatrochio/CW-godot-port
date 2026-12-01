using System;
using ClanSystemGUI;
using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class RatingBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private const float MaxStaticNickLength = 15f;

	private const float CharScrollTime = 0.55f;

	private const float DxMaxDelta = 7f;

	private const int TagColorCodeLength = 9;

	private LeagueRatingInfo _info;

	private Texture2D ClassIcon;

	private Texture2D LevelIcon;

	protected Texture2D[] back = LeagueWindow.I.Textures.PrizePlaceStripes;

	private int _nickStringStartPosition;

	private float _deltaTime;

	private int _step = 1;

	public float BarWidth => 360f;

	public float BarHeigth => 47f;

	public float Width => BarWidth;

	public float Height => BarHeigth;

	protected RatingBar()
	{
	}

	public RatingBar(LeagueRatingInfo info)
	{
		_info = info;
		InitRect();
		if (_info.player_class > 0)
		{
			ClassIcon = ClanSystemWindow.I.Textures.statsClass[_info.player_class - 1];
		}
		LevelIcon = MainGUI.Instance.rank_icon[_info.level];
	}

	public int CompareTo(object obj)
	{
		if (_info.lp > ((RatingBar)obj)._info.lp)
		{
			return -1;
		}
		if (_info.lp < ((RatingBar)obj)._info.lp)
		{
			return 1;
		}
		return 0;
	}

	public void DrawAt(float x, float y, int index)
	{
		DrawBar(x, y, index);
	}

	public void DrawBar(float x, float y, int index)
	{
		LeagueWindow.I.Styles.WhiteLabel16.alignment = TextAnchor.MiddleCenter;
		ui.DrawTexture(new Rect(x, y, BarWidth, BarHeigth), LeagueWindow.I.Textures.DarkGray);
		if (!LeagueWindow.I.LeagueInfo.Offseason && _info.place - 1 < 3)
		{
			ui.DrawTexture(new Rect(x, y, back[_info.place - 1].width, back[_info.place - 1].height), back[_info.place - 1]);
		}
		ui.Label(new Rect(x, 24f + y, 25f, 0f), _info.place.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.DrawTexture(new Rect(30f, 5f + y, LeagueWindow.I.Textures.OnlineSpot[0].width, LeagueWindow.I.Textures.OnlineSpot[0].height), LeagueWindow.I.Textures.OnlineSpot[(!_info.online) ? 1u : 0u]);
		ui.Label(new Rect(242f, 24f + y, 0f, 0f), _info.lp.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(285f, 24f + y, 0f, 0f), _info.wins.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(315f, 24f + y, 0f, 0f), _info.loss.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(345f, 24f + y, 0f, 0f), _info.leav.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		LeagueWindow.I.Styles.WhiteLabel16.alignment = TextAnchor.MiddleLeft;
		LeagueHelpers.DrawRank(x + 31f, y + 26f, _info.lp, 1f);
		DrawPlayerInfo(x, y);
	}

	private void InitRect()
	{
		LeagueWindow.I.InitRect(ref LeagueWindow.I.Rects.RatingBarRects[1], LeagueWindow.I.Textures.OnlineSpot[0]);
		LeagueWindow.I.InitRect(ref LeagueWindow.I.Rects.RatingBarRects[2], LeagueWindow.I.Textures.Rank);
		LeagueWindow.I.InitRect(ref LeagueWindow.I.Rects.RatingBarRects[3], MainGUI.Instance.rank_icon[_info.level]);
		LeagueWindow.I.InitRect(ref LeagueWindow.I.Rects.RatingBarRects[9], LeagueWindow.I.Styles.InfoBtnStyle);
	}

	public void DrawPlayerInfo(float x, float y)
	{
		float num = 0f;
		ui.DrawTexture(new Rect(x + 55f, y + 5f, LevelIcon.width, LevelIcon.height), LevelIcon);
		if ((bool)ClassIcon)
		{
			ui.DrawTexture(new Rect(x + 80f, y - 1f, ClassIcon.width, ClassIcon.height), ClassIcon);
			num += (float)(50 + LevelIcon.width + ClassIcon.width);
		}
		else
		{
			num += (float)(50 + LevelIcon.width + 10);
		}
		LeagueWindow.I.Styles.WhiteLabel16.clipping = TextClipping.Clip;
		DrawNick(x, y, num);
		LeagueWindow.I.Styles.WhiteLabel16.clipping = TextClipping.Overflow;
		num = 50 + ((!ClassIcon) ? 31 : ClassIcon.width) + 8;
		LeagueWindow.I.Styles.GrayLabel.clipping = TextClipping.Clip;
		ui.Label(new Rect(x + num, y + 26f, 120f, 14f), _info.first_name + " " + _info.last_name, LeagueWindow.I.Styles.GrayLabel);
		LeagueWindow.I.Styles.GrayLabel.clipping = TextClipping.Overflow;
	}

	private void DrawNick(float x, float y, float dx)
	{
		int num = _info.tag.Length + _info.user_name.Trim().Length - 9 + 1;
		if ((float)num > 15f)
		{
			DrawMovingNick(x, y, dx, num);
		}
		else
		{
			ui.Label(new Rect(x + dx, y + 8f, 100f, 16f), Helpers.ColoredTag(_info.tag) + " " + _info.user_name, LeagueWindow.I.Styles.WhiteLabel16);
		}
	}

	private void DrawMovingNick(float x, float y, float dx, int realTagAndNickLength)
	{
		string text = _info.tag.Substring(0, 9);
		string text2 = _info.tag.Substring(9);
		string user_name = _info.user_name;
		_deltaTime += CW.Port.GameTime.deltaTime;
		string text4;
		char checkChar;
		if (_nickStringStartPosition < text2.Length)
		{
			string text3 = text2.Substring(_nickStringStartPosition);
			text4 = Helpers.ColoredTag(text + text3) + " " + user_name;
			checkChar = text3[0];
		}
		else
		{
			string text5 = " " + user_name;
			text4 = text5.Substring(_nickStringStartPosition - text2.Length + 1);
			checkChar = text4[0];
		}
		float divisorForChar = GetDivisorForChar(checkChar);
		float num = 7f / divisorForChar;
		float num2 = 0.55f / divisorForChar;
		float num3 = num * _deltaTime / num2;
		ui.Label(new Rect(x + dx - num3 * (float)_step, y + 8f, 100f + num3 * (float)_step, 16f), text4, LeagueWindow.I.Styles.WhiteLabel16);
		if (_deltaTime >= num2)
		{
			_deltaTime = 0f;
			_nickStringStartPosition += _step;
			if ((float)(realTagAndNickLength - _nickStringStartPosition) <= 15f || _nickStringStartPosition < 1)
			{
				_step = -_step;
			}
		}
	}

	private static float GetDivisorForChar(char checkChar)
	{
		if (char.IsUpper(checkChar) || checkChar == '*')
		{
			return 1f;
		}
		return 1.75f;
	}
}
