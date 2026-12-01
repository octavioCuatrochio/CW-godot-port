using System;
using System.Text.RegularExpressions;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanRaceBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public static int position;

	public ShortClanInfo shortClanInfo = new ShortClanInfo();

	public float barHeight => ClanSystemWindow.I.Textures.statsBack.height;

	public float barWidth => ClanSystemWindow.I.Textures.statsBack.width;

	public float Width => barWidth;

	public float Height => barHeight;

	public ClanRaceBar()
	{
	}

	public ClanRaceBar(ShortClanInfo info)
	{
		shortClanInfo = info;
	}

	public int CompareTo(object obj)
	{
		if (shortClanInfo.raceExp.Value > ((ClanRaceBar)obj).shortClanInfo.raceExp.Value)
		{
			return -1;
		}
		if (shortClanInfo.raceExp.Value < ((ClanRaceBar)obj).shortClanInfo.raceExp.Value)
		{
			return 1;
		}
		return 0;
	}

	public void DrawBar(float x = 0f, float y = 0f, int index = 0, bool yourStats = false)
	{
		if (shortClanInfo.SocialNet > 0)
		{
			int num = ((shortClanInfo.SocialNet != 2) ? 16 : 8);
			int num2 = shortClanInfo.SocialNet - 1;
			if (num2 > MainGUI.Instance.SocialNetIcons.Length - 1)
			{
				num2 = 2;
			}
			Texture2D texture2D = MainGUI.Instance.SocialNetIcons[num2];
			ui.DrawTexture(new Rect(x + 32f, y + (float)num, texture2D.width / 2, texture2D.height / 2), texture2D);
		}
		x += 30f;
		ui.DrawTexture(new Rect(x + 25f, y + 5f, 643f, 38f), ClanSystemWindow.I.Textures.statsBack);
		if (CWGUI.Button(new Rect(x + 608f, y + 14f, 23f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleInfoBtn))
		{
			ClanSystemWindow.I.SelectedClan = shortClanInfo;
			shortClanInfo.ReloadAdditionInfo(() =>
			{
				ClanSystemWindow.I.Lists.MemberList.Clear();
				ClanSystemWindow.I.controller.SetState(ClanSystemWindow.I.controller.TabInfo);
				ClanTabInfo.showInfo = true;
			}, () =>
			{
			});
		}
		string text = (index + 1).ToString();
		int num3 = ((text.Length <= 1) ? 25 : 32);
		ui.Label(new Rect(x + (float)num3, y + 10f, 50f, 25f), shortClanInfo.clanLevel.ToString(), ClanSystemWindow.I.Styles.styleLevelLabel);
		ui.Label(new Rect(x + 27f, y + 22f, 50f, 10f), Language.Level.ToLower(), ClanSystemWindow.I.Styles.styleLevel);
		x -= 30f;
		ui.DrawTexture(new Rect(x + 315f, y + 5f, 29f, 38f), MainGUI.Instance.rank_icon[shortClanInfo.clanLeaderLevel]);
		ui.Label(new Rect(x + 62f, y + 10f, 50f, 20f), text, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.TextField(new Rect(x + 110f, y + 15f, 50f, 20f), shortClanInfo.tag, 16, "#" + shortClanInfo.tagColor, TextAnchor.MiddleCenter);
		ui.Label(new Rect(x + 165f, y + 15f, 200f, 20f), shortClanInfo.name, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		UiStyle gUIStyle = new UiStyle(ClanSystemWindow.I.Styles.styleWhiteLabel16);
		int num4 = 0;
		int num5 = 0;
		int num6 = 0;
		if (Regex.IsMatch(shortClanInfo.leaderNickColor.Substring(1, 6), "^[0-9,A-F,a-f]+$"))
		{
			num4 = Convert.ToInt32(shortClanInfo.leaderNickColor.Substring(1, 2), 16);
			num5 = Convert.ToInt32(shortClanInfo.leaderNickColor.Substring(3, 2), 16);
			num6 = Convert.ToInt32(shortClanInfo.leaderNickColor.Substring(5, 2), 16);
		}
		gUIStyle.normal.textColor = new Color((float)num4 / 256f, (float)num5 / 256f, (float)num6 / 256f);
		ui.Label(new Rect(x + 348f, y + 6f, 200f, 20f), shortClanInfo.leaderNick, gUIStyle);
		ui.Label(new Rect(x + 348f, y + 23f, 200f, 20f), MainGUI.Instance.FormatedUserName(shortClanInfo.leaderFname, shortClanInfo.leaderLname), ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleCenter;
		ui.Label(new Rect(x + 440f, y + 12f, 50f, 27f), shortClanInfo.membersCount.ToString(), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.Label(new Rect(x + 520f, y + 12f, 86f, 27f), Helpers.SeparateNumericString(shortClanInfo.raceExp.Value.ToString("F0")), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
	}

	public void DrawAt(float x, float y, int index)
	{
		DrawBar(x, y, index);
	}
}
