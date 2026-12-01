using System;
using System.Text.RegularExpressions;
using Assets.Scripts.Game.Foundation;
using ClanSystemGUI;
using CW.Port;
using CW.UI;

namespace CarrierGUINamespace;

internal class TopRatingBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Rating ratingInfo = new Rating();

	private WatchlistItem watchlistItem = new WatchlistItem();

	private float classIconWidth = 10f;

	private float clanTagWidth;

	private float firstNameWidth;

	private bool _isSeasonRating;

	private bool _isHardcore;

	private Rect _awardRectangle = default;

	private Rect _hintRectangle = default;

	public float barWidth => ClanSystemWindow.I.Textures.statsBack.width;

	public float barHeight => ClanSystemWindow.I.Textures.statsBack.height;

	public float Width => barWidth;

	public float Height => barHeight;

	public TopRatingBar()
	{
	}

	public TopRatingBar(Rating info, bool isSeason, bool isHardcore)
	{
		ratingInfo = info;
		_isSeasonRating = isSeason;
		_isHardcore = isHardcore;
	}

	public TopRatingBar(WatchlistItem item)
	{
		watchlistItem = item;
	}

	public int CompareTo(object obj)
	{
		if (ratingInfo.exp > ((TopRatingBar)obj).ratingInfo.exp)
		{
			return -1;
		}
		if (ratingInfo.exp < ((TopRatingBar)obj).ratingInfo.exp)
		{
			return 1;
		}
		return 0;
	}

	public void DrawBar(float x, float y, int index)
	{
		if (ratingInfo.SocialNet > 0)
		{
			int num = ((ratingInfo.SocialNet != 2) ? 11 : 3);
			int num2 = ratingInfo.SocialNet - 1;
			if (num2 > MainGUI.Instance.SocialNetIcons.Length - 1)
			{
				num2 = 2;
			}
			Texture2D texture2D = MainGUI.Instance.SocialNetIcons[num2];
			ui.DrawTexture(new Rect(x + 8f, y + (float)num, texture2D.width / 2, texture2D.height / 2), texture2D);
		}
		x += 30f;
		if (ratingInfo.class_int > 0)
		{
			classIconWidth = 31f;
		}
		if (!string.IsNullOrEmpty(ratingInfo.clanTag))
		{
			clanTagWidth = ui.CalcWidth(ratingInfo.clanTag, MainGUI.Instance.fontDNC57, 16);
		}
		if (ratingInfo.first_name != string.Empty)
		{
			firstNameWidth = ui.CalcWidth(ratingInfo.first_name, MainGUI.Instance.fontDNC57, 14);
		}
		ui.DrawTexture(new Rect(x, y, CarrierGUI.I.ratingRecord[0].width, CarrierGUI.I.ratingRecord[0].height), CarrierGUI.I.ratingRecord[0]);
		ui.DrawTexture(new Rect(x + 57f, y, MainGUI.Instance.rank_icon[ratingInfo.level].width, MainGUI.Instance.rank_icon[ratingInfo.level].height), MainGUI.Instance.rank_icon[ratingInfo.level]);
		if (ratingInfo.class_int > 0)
		{
			ui.DrawTexture(new Rect(x + 85f, y - 5f, 31f, 32f), CarrierGUI.I.Class_small_ICON[ratingInfo.class_int - 1]);
		}
		ui.Label(new Rect(x, y + 10f, 60f, 20f), (index + 1).ToString(), CarrierGUI.I.RatingStyles.RatingLabel);
		if (!string.IsNullOrEmpty(ratingInfo.clanTag))
		{
			ui.TextField(new Rect(x + 85f + classIconWidth, y + 1f, 100f, 20f), ratingInfo.clanTag, 16, "#D40000", TextAnchor.MiddleLeft);
		}
		CarrierGUI.I.RatingStyles.RatingLabel.alignment = TextAnchor.MiddleLeft;
		CarrierGUI.I.RatingStyles.RatingLabel.fontSize = 16;
		UiStyle gUIStyle = new UiStyle(CarrierGUI.I.RatingStyles.RatingLabel);
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		if (Regex.IsMatch(ratingInfo.nameColor.Substring(1, 6), "^[0-9,A-F,a-f]+$"))
		{
			num3 = Convert.ToInt32(ratingInfo.nameColor.Substring(1, 2), 16);
			num4 = Convert.ToInt32(ratingInfo.nameColor.Substring(3, 2), 16);
			num5 = Convert.ToInt32(ratingInfo.nameColor.Substring(5, 2), 16);
		}
		gUIStyle.normal.textColor = new Color((float)num3 / 256f, (float)num4 / 256f, (float)num5 / 256f);
		ui.Label(new Rect(x + 85f + classIconWidth + clanTagWidth, y + 1f, 200f, 20f), ratingInfo.name, gUIStyle);
		CarrierGUI.I.RatingStyles.RatingLabel.fontSize = 20;
		CarrierGUI.I.RatingStyles.RatingLabel.alignment = TextAnchor.MiddleCenter;
		ui.Label(new Rect(x + 95f, y + 18f, 200f, 20f), ratingInfo.first_name, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ui.Label(new Rect(x + 95f + firstNameWidth, y + 18f, 200f, 20f), ratingInfo.last_name, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ui.Label(new Rect(x + 220f, y + 10f, 100f, 20f), Helpers.SeparateNumericString(ratingInfo.exp.ToString("F0")), CarrierGUI.I.RatingStyles.RatingLabel);
		ui.Label(new Rect(x + 305f, y + 10f, 100f, 20f), Helpers.SeparateNumericString(ratingInfo.kills.ToString()), CarrierGUI.I.RatingStyles.RatingLabel);
		if (!_isSeasonRating)
		{
			ui.Label(new Rect(x + 370f, y + 10f, 100f, 20f), Helpers.SeparateNumericString(ratingInfo.deaths.ToString()), CarrierGUI.I.RatingStyles.RatingLabel);
		}
		float left = ((!_isSeasonRating) ? (x + 430f) : (x + 370f));
		ui.Label(new Rect(left, y + 10f, 100f, 20f), ratingInfo.kd.ToString("F2"), CarrierGUI.I.RatingStyles.RatingLabel);
		if (_isSeasonRating)
		{
			Award(x, y);
		}
		else
		{
			Reputation(x, y, index);
		}
	}

	private void Award(float x, float y)
	{
		float num = x + 440f;
		ui.Label(new Rect(num, y + 10f, 100f, 20f), ratingInfo.SeasonReward.ToString(), CarrierGUI.I.RatingStyles.RatingLabel);
		Texture2D gldIcon = MainGUI.Instance.gldIcon;
		float num2 = num + (float)gldIcon.width + 48f;
		ui.DrawTexture(new Rect(num2, y + 9f, gldIcon.width, gldIcon.height), gldIcon, ScaleMode.ScaleToFit);
		Texture2D awardIconByPlace = CarrierGUI.I.AwardsManager.GetAwardIconByPlace(ratingInfo.place, _isHardcore);
		float num3 = num2 + 35f;
		float top = y - 6f;
		if (!(awardIconByPlace == null))
		{
			_awardRectangle.Set(num3, top, (float)awardIconByPlace.width * 1f, (float)awardIconByPlace.height * 1f);
			ui.DrawTexture(_awardRectangle, awardIconByPlace, ScaleMode.ScaleToFit);
			_hintRectangle.Set(num3 + 10f, top, (float)awardIconByPlace.width * 0.6f, (float)awardIconByPlace.height * 0.65f);
			Helpers.Hint(_hintRectangle, Language.CarrSpecialBadge, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Rigth, 0f, 15f);
		}
	}

	private void Reputation(float x, float y, int index)
	{
		ui.VoteWidget(new Vector2(x + 485f, y + 7f), ratingInfo.userID, ratingInfo.repa, index);
		if (ratingInfo.userID != Main.UserInfo.userID)
		{
			if (ui.Button(new Rect(x + 565f, y + 9f, 23f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleInfoBtn))
			{
				CarrierGUI.I.voteIndex = index;
				CarrierGUI.I.idCached = ratingInfo.userID;
				CarrierGUI.I.ratingPlaceCached = ratingInfo.place;
				CarrierGUI.I.LoadInfo(ratingInfo.userID);
			}
			if (new Rect(x + 565f, y + 9f, 23f, 23f).Contains(ui.MousePosition))
			{
				float yOffset = ((index == 0) ? 37 : 0);
				Helpers.Hint(new Rect(x + 565f, y + 9f, 23f, 23f), Language.HintRatingBtnInfo, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 0f, yOffset);
			}
			if (ui.Button(new Rect(x + 585f, y + 9f, 23f, 23f), string.Empty, (!Main.UserInfo.WatchlistUsersId.Contains(ratingInfo.userID)) ? CWGUI.p.NotFavoriteButton : CWGUI.p.FavoriteButton))
			{
				Rating rating = ratingInfo;
				object[] args = new object[7] { rating.userID, rating.level, rating.class_int, rating.clanTag, rating.name, rating.first_name, rating.last_name };
				WatchlistManager.AddRemovePlayer(args);
			}
			if (new Rect(x + 585f, y + 9f, 23f, 23f).Contains(ui.MousePosition))
			{
				float yOffset = ((index == 0) ? 37 : 0);
				Helpers.Hint(new Rect(x + 585f, y + 9f, 23f, 23f), Language.HintRatingBtnAddToFavorites, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Rigth, 0f, yOffset);
			}
		}
		if (ratingInfo.online)
		{
			if (ratingInfo.onlineType == 2 && !Main.IsGameLoaded && ui.Button(new Rect(x + 607f, y + 7f, 32f, 24f), string.Empty, CarrierGUI.I.RatingStyles.RatingOnlineBtn))
			{
				Peer.JoinGame(ratingInfo.ip, ratingInfo.port);
			}
			ui.DrawTexture(new Rect(x + 612f, y + 10f, 22f, 22f), CarrierGUI.I.ratingRecord[14]);
		}
	}

	public void DrawAt(float x, float y, int index)
	{
		DrawBar(x, y, index);
	}
}
