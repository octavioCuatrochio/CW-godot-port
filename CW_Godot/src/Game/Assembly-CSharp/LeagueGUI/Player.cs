using System.Collections;
using ClanSystemGUI;
using LeagueSystem;
using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class Player
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private const float AvatarDimension = 50f;

	public Texture2D LevelIcon;

	public Texture2D ClassIcon;

	public Texture2D RankIcon;

	public int Level;

	public int Class;

	public int Place;

	public int Points;

	public int Wins;

	public int Defeats;

	public int Leaves;

	public float Ratio;

	public string Rank;

	public string Tag;

	public string Nick;

	public string FirstName;

	public string LastName;

	public float Exp;

	public int Kills;

	public int Deaths;

	public int Assists;

	public float KD;

	public int Headshots;

	public int Longshots;

	public int GrenadeKills;

	public int KnifeKills;

	private int[] ranks = new int[13]
	{
		399, 899, 1999, 2999, 3999, 4999, 5999, 6999, 7999, 8999,
		10499, 11999, 14999
	};

	private static Texture2D _avatar = CarrierGUI.I.avatar;

	private static bool _avatarDownloaded;

	public Player(PlayerJsonData playerData)
		: this()
	{
		Level = playerData.level;
		int.TryParse(playerData.player_class, out Class);
		Tag = playerData.tag;
		Nick = playerData.user_name;
		FirstName = playerData.first_name;
		LastName = playerData.last_name;
		LevelIcon = MainGUI.Instance.rank_icon[Level];
		if (Class != 0)
		{
			ClassIcon = ClanSystemWindow.I.Textures.statsClass[Class - 1];
		}
		Points = playerData.lp;
		Wins = playerData.wins;
		Defeats = playerData.loss;
		Leaves = playerData.leav;
		Exp = playerData.delta_exp;
		Kills = playerData.kills;
		Deaths = playerData.deaths;
		Assists = playerData.assists;
		Headshots = playerData.headShots;
		Longshots = playerData.longShots;
		GrenadeKills = playerData.grenadeKills;
		KnifeKills = playerData.knifeKills;
		int num = playerData.wins + playerData.loss + playerData.leav;
		Ratio = ((num <= 0) ? 100f : ((float)Wins / (float)num * 100f));
		float num2 = 1f;
		if (Deaths > 0)
		{
			num2 = Deaths;
		}
		KD = (float)Kills / num2;
	}

	public Player()
	{
		if (!_avatarDownloaded)
		{
			CoroutineRunner.RunCoroutine(DownloadAvatar());
		}
		Level = Main.UserInfo.currentLevel;
		Class = (int)Main.UserInfo.playerClass;
		Tag = Main.UserInfo.clanTag;
		Nick = Main.UserInfo.nick;
		FirstName = Main.UserInfo.socialInfo.firstName;
		LastName = Main.UserInfo.socialInfo.lastName;
		LevelIcon = MainGUI.Instance.rank_icon[Level];
		if (Class != 0)
		{
			ClassIcon = ClanSystemWindow.I.Textures.statsClass[Class - 1];
		}
		RankIcon = LeagueWindow.I.Textures.Champion;
		Place = LeagueWindow.I.LeagueInfo.UserPLace;
		Rank = LeagueWindow.I.LeagueInfo.UserRank;
		Points = LeagueWindow.I.LeagueInfo.UserLp;
		Wins = LeagueWindow.I.LeagueInfo.UserWins;
		Defeats = LeagueWindow.I.LeagueInfo.UserLoss;
		Leaves = LeagueWindow.I.LeagueInfo.UserLeave;
		int num = LeagueWindow.I.LeagueInfo.UserWins + LeagueWindow.I.LeagueInfo.UserLoss + LeagueWindow.I.LeagueInfo.UserLeave;
		Ratio = ((num <= 0) ? 100f : ((float)Wins / (float)num * 100f));
	}

	private async CW.Port.Routine DownloadAvatar()
	{
		if (!string.IsNullOrEmpty(Main.UserInfo.socialInfo.photo))
		{
			CW.Port.WebRequest www = new CW.Port.WebRequest(Main.UserInfo.socialInfo.photo);
			await www;
			if (www.error == null)
			{
				_avatar = www.texture;
				_avatarDownloaded = true;
				www.Dispose();
			}
		}
	}

	public void RefreshData()
	{
		Place = LeagueWindow.I.LeagueInfo.UserPLace;
		Rank = LeagueWindow.I.LeagueInfo.UserRank;
		Points = LeagueWindow.I.LeagueInfo.UserLp;
		Wins = LeagueWindow.I.LeagueInfo.UserWins;
		Defeats = LeagueWindow.I.LeagueInfo.UserLoss;
		Leaves = LeagueWindow.I.LeagueInfo.UserLeave;
		int num = LeagueWindow.I.LeagueInfo.UserWins + LeagueWindow.I.LeagueInfo.UserLoss + LeagueWindow.I.LeagueInfo.UserLeave;
		Ratio = ((num <= 0) ? 100f : ((float)Wins / (float)num * 100f));
		CW.Port.Log.Info("DATA R");
	}

	public void DrawAvatar(float x, float y)
	{
		ui.DrawTexture(new Rect(x, y, 50f, 50f), _avatar);
	}

	public void DrawPlayerInfo(float x, float y)
	{
		float num = 0f;
		string tag = Helpers.GetTag(Tag);
		ui.DrawTexture(new Rect(x + 55f, y + 5f, LevelIcon.width, LevelIcon.height), LevelIcon);
		if ((bool)ClassIcon)
		{
			ui.DrawTexture(new Rect(x + 80f, y - 1f, ClassIcon.width, ClassIcon.height), ClassIcon);
			num += 50f + (float)LevelIcon.width + (float)ClassIcon.width;
		}
		else
		{
			num += 50f + (float)LevelIcon.width + 10f;
		}
		ui.Label(new Rect(x + num, y + 8f, 100f, 16f), Helpers.ColoredTag(Tag), LeagueWindow.I.Styles.WhiteLabel16);
		if (tag != string.Empty)
		{
			num += ui.CalcWidth(tag, MainGUI.Instance.fontDNC57, 16);
		}
		ui.Label(new Rect(x + num, y + 8f, 100f, 16f), Nick, LeagueWindow.I.Styles.WhiteLabel16);
		num = 50f + (float)((!ClassIcon) ? 31 : ClassIcon.width) + 8f;
		ui.Label(new Rect(x + num, y + 26f, 100f, 14f), FirstName, LeagueWindow.I.Styles.GrayLabel);
		num += ui.CalcWidth(FirstName, MainGUI.Instance.fontDNC57, 14);
		ui.Label(new Rect(x + num, y + 26f, 100f, 14f), LastName, LeagueWindow.I.Styles.GrayLabel);
	}

	public void DrawShortPlayerInfo(float x, float y)
	{
		LeagueHelpers.DrawRank(x + 10f, y + 5f, Points, 1f);
		if ((bool)ClassIcon)
		{
			ui.DrawTexture(new Rect(x + 65f, y - 5f, ClassIcon.width, ClassIcon.height), ClassIcon);
		}
		ui.Label(new Rect(x + (float)((!ClassIcon) ? 75 : 92), y, 50f, 25f), (!(Tag != string.Empty)) ? Nick : (Helpers.ColoredTag(Tag) + " " + Nick), LeagueWindow.I.Styles.WhiteLabel16);
		LeagueWindow.I.Styles.WhiteLabel16.alignment = TextAnchor.MiddleCenter;
		ui.Label(new Rect(x + 28f, y, 50f, 25f), Level.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 213f, y, 50f, 25f), Points.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 250f, y, 50f, 25f), Wins.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 278f, y, 50f, 25f), Defeats.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 302f, y, 50f, 25f), Leaves.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		LeagueWindow.I.Styles.WhiteLabel16.alignment = TextAnchor.MiddleLeft;
	}

	public void DrawFullPlayerInfo(float x, float y)
	{
		LeagueHelpers.DrawRank(x + 10f, y + 5f, Points, 1f);
		if ((bool)ClassIcon)
		{
			ui.DrawTexture(new Rect(x + 65f, y - 5f, ClassIcon.width, ClassIcon.height), ClassIcon);
		}
		ui.Label(new Rect(x + (float)((!ClassIcon) ? 75 : 92), y, 50f, 25f), (!(Tag != string.Empty)) ? Nick : (Helpers.ColoredTag(Tag) + " " + Nick), LeagueWindow.I.Styles.WhiteLabel16);
		LeagueWindow.I.Styles.WhiteLabel16.alignment = TextAnchor.MiddleCenter;
		ui.Label(new Rect(x + 28f, y, 50f, 25f), Level.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 213f, y, 50f, 25f), Points.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 250f, y, 50f, 25f), Wins.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 278f, y, 50f, 25f), Defeats.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 302f, y, 50f, 25f), Leaves.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 362f, y, 50f, 25f), Exp.ToString("F0"), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 412f, y, 50f, 25f), Kills.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 465f, y, 50f, 25f), Deaths.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 522f, y, 50f, 25f), Assists.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 572f, y, 50f, 25f), KD.ToString("F2"), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 618f, y, 50f, 25f), Headshots.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 648f, y, 50f, 25f), Longshots.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 675f, y, 50f, 25f), GrenadeKills.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 702f, y, 50f, 25f), KnifeKills.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		LeagueWindow.I.Styles.WhiteLabel16.alignment = TextAnchor.MiddleLeft;
	}

	public void DrawPlayerStats(float x, float y)
	{
		LeagueHelpers.DrawRank(x + 15f, y + 66f, Points, 1f);
		ui.Label(new Rect(x + 45f, y + 65f, 40f, 20f), Place.ToString(), LeagueWindow.I.Styles.WhiteLabel20);
		ui.Label(new Rect(x + 90f, y + 65f, 40f, 20f), Points.ToString(), LeagueWindow.I.Styles.WhiteLabel20);
		ui.Label(new Rect(x + 135f, y + 65f, 40f, 20f), Wins.ToString(), LeagueWindow.I.Styles.WhiteLabel20);
		ui.Label(new Rect(x + 180f, y + 65f, 40f, 20f), Defeats.ToString(), LeagueWindow.I.Styles.WhiteLabel20);
		ui.Label(new Rect(x + 225f, y + 65f, 40f, 20f), Leaves.ToString(), LeagueWindow.I.Styles.WhiteLabel20);
		ui.Label(new Rect(x + 270f, y + 65f, 40f, 20f), Ratio.ToString("F0") + "%", LeagueWindow.I.Styles.WhiteLabel20);
		ui.Label(new Rect(x + 5f, y + 87f, 40f, 14f), Language.LeagueRank.ToLower(), LeagueWindow.I.Styles.BrownLabel);
		ui.Label(new Rect(x + 45f, y + 87f, 40f, 14f), Language.LeaguePlace, LeagueWindow.I.Styles.BrownLabel);
		ui.Label(new Rect(x + 90f, y + 87f, 40f, 14f), Language.LeagueLP, LeagueWindow.I.Styles.BrownLabel);
		ui.Label(new Rect(x + 135f, y + 87f, 40f, 14f), Language.LeagueWins, LeagueWindow.I.Styles.BrownLabel);
		ui.Label(new Rect(x + 180f, y + 87f, 40f, 14f), Language.LeagueDefeats, LeagueWindow.I.Styles.BrownLabel);
		ui.Label(new Rect(x + 225f, y + 87f, 40f, 14f), Language.LeagueLeaves, LeagueWindow.I.Styles.BrownLabel);
		ui.Label(new Rect(x + 270f, y + 87f, 40f, 14f), Language.LeagueRatio, LeagueWindow.I.Styles.BrownLabel);
	}
}
