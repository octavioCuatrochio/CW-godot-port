using System;
using Assets.Scripts.Game.Foundation;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class PlayerInfoBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public static int position;

	private ClanMemberInfo info = new ClanMemberInfo();

	public float barHeight => ClanSystemWindow.I.Textures.statsBack.height;

	public float barWidth => ClanSystemWindow.I.Textures.statsBack.width;

	public float Width => barWidth;

	public float Height => barHeight;

	public PlayerInfoBar()
	{
	}

	public PlayerInfoBar(ClanMemberInfo info)
	{
		this.info = info;
	}

	public int CompareTo(object obj)
	{
		if (info.earnExp > ((PlayerInfoBar)obj).info.earnExp)
		{
			return -1;
		}
		if (info.earnExp < ((PlayerInfoBar)obj).info.earnExp)
		{
			return 1;
		}
		return 0;
	}

	public void DrawBar(float x = 0f, float y = 0f, int index = 0, bool yourStats = false)
	{
		if (!yourStats)
		{
			if (info.memberClass != 0f)
			{
				ui.DrawTexture(new Rect(x + 110f, y, 31f, 32f), ClanSystemWindow.I.Textures.statsClass[(int)info.memberClass - 1]);
				ui.TextField(new Rect(x + 135f, y + 6f, 200f, 20f), info.memberNick, 16, info.memberNickColor, TextAnchor.MiddleLeft);
			}
			else
			{
				ui.TextField(new Rect(x + 118f, y + 6f, 200f, 20f), info.memberNick, 16, info.memberNickColor, TextAnchor.MiddleLeft);
			}
			ui.DrawTexture(new Rect(x + 25f, y + 5f, 643f, 38f), ClanSystemWindow.I.Textures.statsBack);
			ClanSystemWindow.I.Styles.styleGrayLabel.alignment = TextAnchor.MiddleCenter;
			ui.Label(new Rect(x + 30f, y + 10f, 50f, 20f), (index + 1).ToString(), ClanSystemWindow.I.Styles.styleGrayLabel);
			ClanSystemWindow.I.Styles.styleGrayLabel.alignment = TextAnchor.MiddleLeft;
			ui.Label(new Rect(x + 30f, y + 21f, 50f, 20f), info.Role, ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
			if (CWGUI.Button(new Rect(x + 618f, y + 14f, 23f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleInfoBtn))
			{
				CarrierGUI.I.LoadInfo(info.memberUserID);
			}
			ui.DrawTexture(new Rect(x + 85f, y + 5f, 29f, 38f), MainGUI.Instance.rank_icon[info.Level]);
			ui.DrawTexture(new Rect(x + 245f, y + 10f, 25f, 12f), ClanSystemWindow.I.Textures.exp);
			ui.Label(new Rect(x + 275f, y + 6f, 100f, 20f), Helpers.SeparateNumericString(info.earnExp.ToString("F0")), ClanSystemWindow.I.Styles.styleWhiteLabel16);
			if (info.memberUserID == Main.UserInfo.userID)
			{
				ui.Label(new Rect(x + 275f, y + 23f, 50f, 20f), (Main.UserInfo.CurrentProc * 100f).ToString("F0") + "%", ClanSystemWindow.I.Styles.styleGrayLabel14Left);
			}
			else
			{
				ui.Label(new Rect(x + 275f, y + 23f, 50f, 20f), info.earnProc * 100f + "%", ClanSystemWindow.I.Styles.styleGrayLabel14Left);
			}
			ui.DrawTexture(new Rect(x + 345f, y + 25f, 20f, 12f), ClanSystemWindow.I.Textures.kd);
			ui.DrawTexture(new Rect(x + 430f, y + 5f, 33f, 28f), ClanSystemWindow.I.Textures.statsWtask);
			ui.DrawTexture(new Rect(x + 460f, y + 5f, 37f, 28f), ClanSystemWindow.I.Textures.statsAchievement);
			ui.DrawTexture(new Rect(x + 490f, y + 5f, 37f, 28f), ClanSystemWindow.I.Textures.statsProKill);
			ui.Label(new Rect(x + 118f, y + 23f, 200f, 20f), MainGUI.Instance.FormatedUserName(info.memberFName, info.memberLName), ClanSystemWindow.I.Styles.styleGrayLabel14Left);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleCenter;
			ui.Label(new Rect(x + 340f, y + 5f, 50f, 20f), info.killCount.ToString(), ClanSystemWindow.I.Styles.styleWhiteLabel16);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
			ui.Label(new Rect(x + 355f, y + 25f, 50f, 12f), ((info.deathCount != 0) ? ((float)info.killCount / (float)info.deathCount) : ((float)info.killCount)).ToString("F2"), ClanSystemWindow.I.Styles.styleGrayLabel14);
			ui.Label(new Rect(x + 430f, y + 28f, ClanSystemWindow.I.Textures.statsWtask.width, 20f), info.contracts.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
			ui.Label(new Rect(x + 460f, y + 28f, ClanSystemWindow.I.Textures.statsAchievement.width, 20f), info.achievements.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
			ui.Label(new Rect(x + 490f, y + 28f, ClanSystemWindow.I.Textures.statsProKill.width, 20f), info.proKills.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
			ui.VoteWidget(new Vector2(x + 538f, y + 12f), info.memberUserID, info.reputation);
			if (ui.Button(new Rect(x + 638f, y + 14f, 23f, 23f), string.Empty, (!Main.UserInfo.WatchlistUsersId.Contains(info.memberUserID)) ? CWGUI.p.NotFavoriteButton : CWGUI.p.FavoriteButton))
			{
				object[] args = new object[7]
				{
					info.memberUserID,
					info.Level,
					(int)info.memberClass,
					string.Empty,
					info.memberNick,
					info.memberFName,
					info.memberLName
				};
				WatchlistManager.AddRemovePlayer(args);
			}
		}
		else
		{
			if (info.memberClass != 0f)
			{
				ui.DrawTexture(new Rect(x + 110f, y, 31f, 32f), ClanSystemWindow.I.Textures.statsClass[(int)(Main.UserInfo.playerClass - 1)]);
				ui.TextField(new Rect(x + 135f, y + 6f, 200f, 20f), Main.UserInfo.nick, 16, "#FFFFFF", TextAnchor.MiddleLeft);
			}
			else
			{
				ui.TextField(new Rect(x + 118f, y + 6f, 200f, 20f), Main.UserInfo.nick, 16, "#FFFFFF", TextAnchor.MiddleLeft);
			}
			ui.DrawTexture(new Rect(x + 25f, y + 5f, 643f, 38f), ClanSystemWindow.I.Textures.yourStatsBack);
			ui.Label(new Rect(x + 250f, y + 15f, 50f, 20f), "---", ClanSystemWindow.I.Styles.styleGrayLabel);
			ui.DrawTexture(new Rect(x + 85f, y + 5f, 29f, 38f), MainGUI.Instance.rank_icon[Main.UserInfo.currentLevel]);
			ui.DrawTexture(new Rect(x + 335f, y + 25f, 20f, 12f), ClanSystemWindow.I.Textures.kd);
			ui.DrawTexture(new Rect(x + 430f, y + 5f, 33f, 28f), ClanSystemWindow.I.Textures.statsWtask);
			ui.DrawTexture(new Rect(x + 460f, y + 5f, 37f, 28f), ClanSystemWindow.I.Textures.statsAchievement);
			ui.DrawTexture(new Rect(x + 490f, y + 5f, 37f, 28f), ClanSystemWindow.I.Textures.statsProKill);
			ui.Label(new Rect(x + 50f, y + 15f, 50f, 20f), (index + 1).ToString(), ClanSystemWindow.I.Styles.styleGrayLabel);
			ui.Label(new Rect(x + 118f, y + 23f, 200f, 20f), MainGUI.Instance.FormatedUserName(Main.UserInfo.socialInfo.firstName, Main.UserInfo.socialInfo.lastName), ClanSystemWindow.I.Styles.styleGrayLabel14Left);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleCenter;
			ui.Label(new Rect(x + 330f, y + 5f, 50f, 20f), Main.UserInfo.killCount.ToString(), ClanSystemWindow.I.Styles.styleWhiteLabel16);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
			ui.Label(new Rect(x + 345f, y + 25f, 50f, 12f), ((Main.UserInfo.deathCount.Value != 0) ? ((float)Main.UserInfo.killCount.Value / (float)Main.UserInfo.deathCount.Value) : ((float)Main.UserInfo.killCount.Value)).ToString("F2"), ClanSystemWindow.I.Styles.styleGrayLabel14);
			ui.Label(new Rect(x + 430f, y + 28f, ClanSystemWindow.I.Textures.statsWtask.width, 20f), Main.UserInfo.contractsCount.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
			ui.Label(new Rect(x + 460f, y + 28f, ClanSystemWindow.I.Textures.statsAchievement.width, 20f), AchievementsEngine.OpenedCount(Main.UserInfo).ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
			ui.Label(new Rect(x + 490f, y + 28f, ClanSystemWindow.I.Textures.statsProKill.width, 20f), Main.UserInfo.userStats.proKills.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleRight;
			ui.Label(new Rect(x + 567f, y + 15f, 50f, 20f), Main.UserInfo.repa.ToString(), ClanSystemWindow.I.Styles.styleWhiteLabel16);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
		}
	}

	public void DrawAt(float x, float y, int index)
	{
		DrawBar(x, y, index);
	}
}
