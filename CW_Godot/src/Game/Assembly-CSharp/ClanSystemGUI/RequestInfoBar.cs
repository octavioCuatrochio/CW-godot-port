using System;
using Assets.Scripts.Game.Foundation;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class RequestInfoBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private ClanRequestInfo info = new ClanRequestInfo();

	public static int position;

	private LeadMemberList controller;

	public ClanRequestInfo RequestInfo => info;

	public float barHeight => ClanSystemWindow.I.Textures.statsBack.height;

	public float barWidth => ClanSystemWindow.I.Textures.statsBack.width;

	public float Width => barWidth;

	public float Height => barHeight;

	public RequestInfoBar(LeadMemberList controller)
	{
		this.controller = controller;
	}

	public RequestInfoBar(LeadMemberList controller, ClanRequestInfo info)
	{
		this.controller = controller;
		this.info = info;
	}

	public int CompareTo(object obj)
	{
		return 0;
	}

	public void DrawBar(float x, float y, int index)
	{
		if (info.currentClass != 0)
		{
			ui.DrawTexture(new Rect(x + 110f, y, 31f, 32f), ClanSystemWindow.I.Textures.statsClass[info.currentClass - 1]);
			ui.TextField(new Rect(x + 135f, y + 6f, 200f, 20f), info.userNick, 16, "#FFFFFF", TextAnchor.MiddleLeft);
		}
		else
		{
			ui.TextField(new Rect(x + 118f, y + 6f, 200f, 20f), info.userNick, 16, "#FFFFFF", TextAnchor.MiddleLeft);
		}
		ui.DrawTexture(new Rect(x + 25f, y + 5f, 643f, 38f), ClanSystemWindow.I.Textures.statsBack);
		if (CWGUI.Button(new Rect(x + 513f, y + 14f, 23f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleInfoBtn))
		{
			CarrierGUI.I.LoadInfo(info.userID);
		}
		ui.DrawTexture(new Rect(x + 85f, y + 5f, 29f, 38f), MainGUI.Instance.rank_icon[info.level]);
		ui.Label(new Rect(x + 240f, y + 15f, 50f, 20f), "---", ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.DrawTexture(new Rect(x + 305f, y + 25f, 20f, 12f), ClanSystemWindow.I.Textures.kd);
		ui.DrawTexture(new Rect(x + 355f, y + 5f, 33f, 28f), ClanSystemWindow.I.Textures.statsWtask);
		ui.DrawTexture(new Rect(x + 385f, y + 5f, 37f, 28f), ClanSystemWindow.I.Textures.statsAchievement);
		ui.DrawTexture(new Rect(x + 415f, y + 5f, 37f, 28f), ClanSystemWindow.I.Textures.statsProKill);
		ui.Label(new Rect(x + 50f, y + 15f, 50f, 20f), "-", ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(x + 118f, y + 23f, 200f, 20f), MainGUI.Instance.FormatedUserName(info.userFName, info.userLName), ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleCenter;
		ui.Label(new Rect(x + 300f, y + 5f, 50f, 20f), info.killCount.ToString(), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
		ui.Label(new Rect(x + 315f, y + 26f, 50f, 12f), ((info.deathCount != 0) ? ((float)info.killCount / (float)info.deathCount) : ((float)info.killCount)).ToString("F2"), ClanSystemWindow.I.Styles.styleGrayLabel14);
		ui.Label(new Rect(x + 355f, y + 28f, ClanSystemWindow.I.Textures.statsWtask.width, 20f), info.contracts.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
		ui.Label(new Rect(x + 385f, y + 28f, ClanSystemWindow.I.Textures.statsAchievement.width, 20f), info.achievements.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
		ui.Label(new Rect(x + 415f, y + 28f, ClanSystemWindow.I.Textures.statsProKill.width, 20f), info.prokills.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
		ui.VoteWidget(new Vector2(x + 430f, y + 12f), info.userID, info.reputation);
		if (ui.Button(new Rect(x + 535f, y + 14f, 23f, 23f), string.Empty, (!Main.UserInfo.WatchlistUsersId.Contains(info.userID)) ? CWGUI.p.NotFavoriteButton : CWGUI.p.FavoriteButton))
		{
			object[] args = new object[7]
			{
				info.userID,
				info.level,
				info.currentClass,
				string.Empty,
				info.userNick,
				info.userFName,
				info.userLName
			};
			WatchlistManager.AddRemovePlayer(args);
		}
		if (CWGUI.Button(new Rect(x + 602f, y + 14f, 30f, 22f), string.Empty, ClanSystemWindow.I.Styles.styleAcceptBtn))
		{
			string[] args2 = new string[2]
			{
				Main.UserInfo.clanID.ToString(),
				info.userID.ToString()
			};
			Main.AddDatabaseRequestCallBack<AcceptRequest>(() =>
			{
				controller.MoveToApproved(this);
			}, () =>
			{
			}, args2);
		}
		if (CWGUI.Button(new Rect(x + 630f, y + 14f, 30f, 22f), string.Empty, ClanSystemWindow.I.Styles.styleCancelBtn))
		{
			string[] args3 = new string[2]
			{
				Main.UserInfo.clanID.ToString(),
				info.userID.ToString()
			};
			Main.AddDatabaseRequestCallBack<DeleteRequest>(() =>
			{
				controller.RemoveRquest(this);
			}, () =>
			{
			}, args3);
		}
	}

	public void DrawAt(float x, float y, int index)
	{
		DrawBar(x, y, index);
	}
}
