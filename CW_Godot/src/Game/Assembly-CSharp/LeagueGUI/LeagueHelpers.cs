using CW.Port;
using CW.UI;

namespace LeagueGUI;

public static class LeagueHelpers
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private static readonly string[] RankLabels = new string[13]
	{
		"L", "D-", "D", "D+", "C-", "C", "C+", "B-", "B", "B+",
		"A-", "A", "A+"
	};

	private static readonly int[] DefaultRanks = new int[14]
	{
		399, 899, 1999, 2999, 3999, 4999, 5999, 6999, 7999, 8999,
		10499, 11999, 14999, 18499
	};

	private static int[] _ranks;

	public static int[] Ranks
	{
		private get
		{
			if (_ranks == null || _ranks.Length != DefaultRanks.Length)
			{
				return DefaultRanks;
			}
			return _ranks;
		}
		set
		{
			_ranks = value;
		}
	}

	public static void DrawRank(float x, float y, int lp_points, float colorAlpha = 1f, bool skipLeagueAlpha = false)
	{
		if (lp_points >= Ranks[Ranks.Length - 1])
		{
			ui.DrawTexture(new Rect(x, y, LeagueWindow.I.Textures.Champion.width, LeagueWindow.I.Textures.Champion.height), LeagueWindow.I.Textures.Champion);
			return;
		}
		Color color = ui.GuiColor;
		ui.GuiColor = LeagueWindow.I.RankColor[GetRankColorIndex(lp_points)];
		if (!skipLeagueAlpha)
		{
			ui.GuiColor = Colors.alpha(ui.GuiColor, LeagueWindow.I.LeagueAlpha.visibility * colorAlpha);
		}
		ui.DrawTexture(new Rect(x, y, LeagueWindow.I.Textures.Rank.width, LeagueWindow.I.Textures.Rank.height), LeagueWindow.I.Textures.Rank);
		ui.GuiColor = color;
		ui.Label(new Rect(x, y + 1f, LeagueWindow.I.Textures.Rank.width, LeagueWindow.I.Textures.Rank.height), GetRankLabel(lp_points), LeagueWindow.I.Styles.WhiteLabel14);
	}

	private static string GetRankLabel(int lp_points)
	{
		for (byte b = 0; b < Ranks.Length; b++)
		{
			if (lp_points < Ranks[b])
			{
				return RankLabels[b];
			}
		}
		return RankLabels[0];
	}

	private static int GetRankColorIndex(int lp_points)
	{
		int result = 0;
		if (lp_points > Ranks[0])
		{
			result = 1;
		}
		if (lp_points > Ranks[3])
		{
			result = 2;
		}
		if (lp_points > Ranks[6])
		{
			result = 3;
		}
		if (lp_points > Ranks[9])
		{
			result = 4;
		}
		if (lp_points > Ranks[11])
		{
			result = 5;
		}
		return result;
	}

	public static void Twister()
	{
		float x = LeagueWindow.I.Rects.TwisterTextureRect.xMin + (float)LeagueWindow.I.Textures.Twister.width * 0.5f;
		float y = LeagueWindow.I.Rects.TwisterTextureRect.yMin + (float)LeagueWindow.I.Textures.Twister.height * 0.5f;
		ui.GuiRotateAroundPivot(180f * LeagueWindow.Timer.Time, new Vector2(x, y));
		ui.DrawTexture(LeagueWindow.I.Rects.TwisterTextureRect, LeagueWindow.I.Textures.Twister);
		ui.GuiRotateAroundPivot(-180f * LeagueWindow.Timer.Time, new Vector2(x, y));
	}

	public static int GetNextRank(int currentRank)
	{
		for (int i = 0; i < Ranks.Length; i++)
		{
			if (currentRank < Ranks[i])
			{
				return Ranks[i];
			}
		}
		return 0;
	}
}
