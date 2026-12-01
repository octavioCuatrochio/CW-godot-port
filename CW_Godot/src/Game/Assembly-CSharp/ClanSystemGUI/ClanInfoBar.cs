using System;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanInfoBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public static int position;

	private CurrentClanInfo currentClanInfo = new CurrentClanInfo();

	private ShortClanInfo shortClanInfo = new ShortClanInfo();

	public float barHeight => ClanSystemWindow.I.Textures.statsBack.height;

	public float barWidth => ClanSystemWindow.I.Textures.statsBack.width;

	public float Width => barWidth;

	public float Height => barHeight;

	public ClanInfoBar()
	{
	}

	public ClanInfoBar(ShortClanInfo info)
	{
		shortClanInfo = info;
	}

	public int CompareTo(object obj)
	{
		if (shortClanInfo.clanExp.Value > ((ClanInfoBar)obj).shortClanInfo.clanExp.Value)
		{
			return -1;
		}
		if (shortClanInfo.clanExp.Value < ((ClanInfoBar)obj).shortClanInfo.clanExp.Value)
		{
			return 1;
		}
		return 0;
	}

	public void DrawBar(float x, float y, int index, bool yourStats = false)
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
		string text = (index + 1).ToString();
		int num3 = ((text.Length <= 1) ? 25 : 32);
		ui.Label(new Rect(x + (float)num3, y + 10f, 50f, 25f), shortClanInfo.clanLevel.ToString(), ClanSystemWindow.I.Styles.styleLevelLabel);
		ui.Label(new Rect(x + 27f, y + 22f, 50f, 10f), Language.Level.ToLower(), ClanSystemWindow.I.Styles.styleLevel);
		ui.TextField(new Rect(x + 80f, y + 15f, 50f, 20f), shortClanInfo.tag, 16, "#" + shortClanInfo.tagColor, TextAnchor.MiddleCenter);
		ui.Label(new Rect(x + 135f, y + 15f, 300f, 20f), shortClanInfo.name, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		x -= 30f;
		if (!shortClanInfo.banned)
		{
			ui.DrawTexture(new Rect(x + 315f, y + 5f, 29f, 38f), MainGUI.Instance.rank_icon[shortClanInfo.clanLeaderLevel]);
			ui.Label(new Rect(x + 62f, y + 10f, 50f, 20f), text, ClanSystemWindow.I.Styles.styleWhiteLabel16);
			ui.Label(new Rect(x + 348f, y + 6f, 200f, 20f), shortClanInfo.leaderNick, ClanSystemWindow.I.Styles.styleWhiteLabel16);
			ui.Label(new Rect(x + 348f, y + 23f, 200f, 20f), MainGUI.Instance.FormatedUserName(shortClanInfo.leaderFname, shortClanInfo.leaderLname), ClanSystemWindow.I.Styles.styleGrayLabel14Left);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleCenter;
			ui.Label(new Rect(x + 440f, y + 12f, 50f, 27f), shortClanInfo.membersCount.ToString(), ClanSystemWindow.I.Styles.styleWhiteLabel16);
			ui.Label(new Rect(x + 480f, y + 12f, 86f, 27f), Helpers.SeparateNumericString(shortClanInfo.clanExp.Value.ToString("F0")), ClanSystemWindow.I.Styles.styleWhiteLabel16);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
			if (ui.Button(new Rect(x + 638f, y + 14f, 23f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleInfoBtn))
			{
				ClanSystemWindow.I.SelectedClan = shortClanInfo;
				shortClanInfo.ReloadAdditionInfo(() =>
				{
					ClanSystemWindow.I.controller.SetState(ClanSystemWindow.I.controller.TabInfo);
					ClanTabInfo.showInfo = true;
				}, () =>
				{
				});
			}
			if (Main.UserInfo.clanID == 0 && !shortClanInfo.didRequest)
			{
				if (ui.Button(new Rect(x + 560f, y + 7f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
				{
					if (Main.UserInfo.ClanRequestsLeft != 0)
					{
						Main.AddDatabaseRequestCallBack<SendRequest>(() =>
						{
							shortClanInfo.didRequest = true;
							Main.UserInfo.ClanRequestsLeft--;
						}, () =>
						{
						}, new object[1] { shortClanInfo.clanID });
					}
					else
					{
						EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.ClansPopupError, "byOrderFailed", PopupState.clanError, isError: false, Closable: true, string.Empty, string.Empty));
					}
				}
				currentClanInfo.DrawLabelOverButton(x + 560f, y + 9f, y + 21f, 80f, 20f, Language.ClansRequest1, Language.ClansRequest2);
			}
			else
			{
				if (Main.UserInfo.clanID != 0)
				{
					return;
				}
				if (ui.Button(new Rect(x + 560f, y + 7f, 80f, 38f), string.Empty, ClanSystemWindow.I.Styles.styleRequestBtn))
				{
					Main.AddDatabaseRequestCallBack<RevokeRequest>(() =>
					{
						shortClanInfo.didRequest = false;
						Main.UserInfo.ClanRequestsLeft++;
					}, () =>
					{
					}, new object[1] { shortClanInfo.clanID });
				}
				currentClanInfo.DrawLabelOverButton(x + 560f, y + 9f, y + 21f, 80f, 20f, Language.ClansWithdraw, Language.ClansRequest2);
			}
		}
		else
		{
			ui.DrawTexture(new Rect(x + 30f, y - 2f, 51f, 53f), ClanSystemWindow.I.Textures.disbanded);
			ClanSystemWindow.I.Styles.styleRedLabel.fontSize = 16;
			ui.Label(new Rect(x + 420f, y + 12f, 100f, 27f), Language.ClansDisbanded, ClanSystemWindow.I.Styles.styleRedLabel);
			ClanSystemWindow.I.Styles.styleRedLabel.fontSize = 14;
		}
	}

	public void WithdrawRequest()
	{
		if (shortClanInfo.didRequest)
		{
			shortClanInfo.didRequest = false;
			Main.UserInfo.ClanRequestsLeft++;
		}
	}

	public void DrawAt(float x, float y, int index)
	{
		DrawBar(x, y, index);
	}
}
