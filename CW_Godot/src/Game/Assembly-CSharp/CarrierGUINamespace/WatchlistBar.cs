using System;
using Assets.Scripts.Game.Foundation;
using ClanSystemGUI;
using CW.Port;
using CW.UI;

namespace CarrierGUINamespace;

internal class WatchlistBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private WatchlistItem watchlistItem = new WatchlistItem();

	private float classIconWidth = 10f;

	private float clanTagWidth;

	private float firstNameWidth;

	public float barWidth => ClanSystemWindow.I.Textures.statsBack.width;

	public float barHeight => ClanSystemWindow.I.Textures.statsBack.height;

	public float Width => barWidth;

	public float Height => barHeight;

	public WatchlistBar()
	{
	}

	public WatchlistBar(WatchlistItem item)
	{
		watchlistItem = item;
	}

	public int CompareTo(object obj)
	{
		if (watchlistItem.PlayerExp > ((WatchlistBar)obj).watchlistItem.PlayerExp)
		{
			return -1;
		}
		if (watchlistItem.PlayerExp < ((WatchlistBar)obj).watchlistItem.PlayerExp)
		{
			return 1;
		}
		return 0;
	}

	public void DrawBar(float x, float y, int index)
	{
		if (this.watchlistItem.PlayerClass > 0)
		{
			classIconWidth = 31f;
		}
		if (!string.IsNullOrEmpty(this.watchlistItem.ClanTag))
		{
			clanTagWidth = ui.CalcWidth(this.watchlistItem.ClanTag, MainGUI.Instance.fontDNC57, 16);
		}
		if (this.watchlistItem.PlayerFirstname != string.Empty)
		{
			firstNameWidth = ui.CalcWidth(this.watchlistItem.PlayerFirstname, MainGUI.Instance.fontDNC57, 14);
		}
		ui.DrawTexture(new Rect(x, y, CarrierGUI.I.ratingRecord[0].width, CarrierGUI.I.ratingRecord[0].height), CarrierGUI.I.ratingRecord[0]);
		ui.DrawTexture(new Rect(x + 57f, y, MainGUI.Instance.rank_icon[this.watchlistItem.PlayerLevel].width, MainGUI.Instance.rank_icon[this.watchlistItem.PlayerLevel].height), MainGUI.Instance.rank_icon[this.watchlistItem.PlayerLevel]);
		if (this.watchlistItem.PlayerClass > 0)
		{
			ui.DrawTexture(new Rect(x + 85f, y - 5f, 31f, 32f), CarrierGUI.I.Class_small_ICON[this.watchlistItem.PlayerClass - 1]);
		}
		ui.Label(new Rect(x, y + 10f, 60f, 20f), (index + 1).ToString(), CarrierGUI.I.RatingStyles.RatingLabel);
		if (!string.IsNullOrEmpty(this.watchlistItem.ClanTag))
		{
			ui.TextField(new Rect(x + 85f + classIconWidth, y + 1f, 100f, 20f), this.watchlistItem.ClanTag, 16, "#D40000", TextAnchor.MiddleLeft);
		}
		CarrierGUI.I.RatingStyles.RatingLabel.alignment = TextAnchor.MiddleLeft;
		CarrierGUI.I.RatingStyles.RatingLabel.fontSize = 16;
		ui.Label(new Rect(x + 85f + classIconWidth + clanTagWidth, y + 1f, 200f, 20f), this.watchlistItem.PlayerNickname, CarrierGUI.I.RatingStyles.RatingLabel);
		CarrierGUI.I.RatingStyles.RatingLabel.fontSize = 20;
		CarrierGUI.I.RatingStyles.RatingLabel.alignment = TextAnchor.MiddleCenter;
		ui.Label(new Rect(x + 95f, y + 18f, 200f, 20f), this.watchlistItem.PlayerFirstname, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ui.Label(new Rect(x + 95f + firstNameWidth, y + 18f, 200f, 20f), this.watchlistItem.PlayerLastname, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ui.Label(new Rect(x + 220f, y + 10f, 100f, 20f), Helpers.SeparateNumericString(this.watchlistItem.PlayerExp.ToString("F0")), CarrierGUI.I.RatingStyles.RatingLabel);
		ui.Label(new Rect(x + 305f, y + 10f, 100f, 20f), Helpers.SeparateNumericString(this.watchlistItem.PlayerKills.ToString()), CarrierGUI.I.RatingStyles.RatingLabel);
		ui.Label(new Rect(x + 370f, y + 10f, 100f, 20f), Helpers.SeparateNumericString(this.watchlistItem.PlayerDeaths.ToString()), CarrierGUI.I.RatingStyles.RatingLabel);
		ui.Label(new Rect(x + 430f, y + 10f, 100f, 20f), this.watchlistItem.Kd.ToString("F2"), CarrierGUI.I.RatingStyles.RatingLabel);
		ui.VoteWidget(new Vector2(x + 485f, y + 7f), this.watchlistItem.UserId, this.watchlistItem.PlayerReputation, index);
		if (ui.Button(new Rect(x + 585f, y + 9f, 23f, 23f), string.Empty, (!Main.UserInfo.WatchlistUsersId.Contains(this.watchlistItem.UserId)) ? CWGUI.p.NotFavoriteButton : CWGUI.p.FavoriteButton))
		{
			WatchlistItem watchlistItem = this.watchlistItem;
			object[] args = new object[7] { watchlistItem.UserId, watchlistItem.PlayerLevel, watchlistItem.PlayerClass, watchlistItem.ClanTag, watchlistItem.PlayerNickname, watchlistItem.PlayerFirstname, watchlistItem.PlayerLastname };
			WatchlistManager.AddRemovePlayer(args);
		}
		if (this.watchlistItem.UserId != Main.UserInfo.userID && ui.Button(new Rect(x + 565f, y + 9f, 23f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleInfoBtn))
		{
			CarrierGUI.I.voteIndex = index;
			CarrierGUI.I.idCached = this.watchlistItem.UserId;
			CarrierGUI.I.LoadInfo(this.watchlistItem.UserId);
		}
		if (this.watchlistItem.IsOnline)
		{
			if (this.watchlistItem.OnlineType == 2 && !Main.IsGameLoaded && ui.Button(new Rect(x + 607f, y + 7f, 32f, 24f), string.Empty, CarrierGUI.I.RatingStyles.RatingOnlineBtn))
			{
				Peer.JoinGame(this.watchlistItem.Ip, this.watchlistItem.Port);
			}
			ui.DrawTexture(new Rect(x + 612f, y + 10f, 22f, 22f), CarrierGUI.I.ratingRecord[14]);
		}
	}

	public void DrawAt(float x, float y, int index)
	{
		DrawBar(x, y, index);
	}
}
