using System;
using Assets.Scripts.Game.Foundation;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class CurrentInfoBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public static int position;

	private ScrollList controller;

	private ClanMemberInfo _info = new ClanMemberInfo();

	public float barHeight => ClanSystemWindow.I.Textures.statsBack.height;

	public float barWidth => ClanSystemWindow.I.Textures.statsBack.width;

	public float Width => barWidth;

	public float Height => barHeight;

	public CurrentInfoBar(ScrollList controller)
	{
		this.controller = controller;
	}

	public CurrentInfoBar(ScrollList controller, ClanMemberInfo info)
	{
		this.controller = controller;
		_info = info;
	}

	public CurrentInfoBar(ScrollList controller, ClanRequestInfo info)
	{
		this.controller = controller;
		_info = new ClanMemberInfo(info);
	}

	public int CompareTo(object obj)
	{
		if (_info.earnExp > ((CurrentInfoBar)obj)._info.earnExp)
		{
			return -1;
		}
		if (_info.earnExp < ((CurrentInfoBar)obj)._info.earnExp)
		{
			return 1;
		}
		return 0;
	}

	public void DrawBar(float x = 0f, float y = 0f, int index = 0, bool yourStats = false)
	{
		if ((int)_info.memberClass != 0 && (int)_info.memberClass < ClanSystemWindow.I.Textures.statsClass.Length)
		{
			ui.DrawTexture(new Rect(x + 110f, y, 31f, 32f), ClanSystemWindow.I.Textures.statsClass[(int)_info.memberClass - 1]);
			ui.Label(new Rect(x + 135f, y + 6f, 200f, 20f), _info.memberNick, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		}
		else
		{
			ui.Label(new Rect(x + 118f, y + 6f, 200f, 20f), _info.memberNick, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		}
		ui.DrawTexture(new Rect(x + 25f, y + 5f, 643f, 38f), ClanSystemWindow.I.Textures.statsBack);
		if (CWGUI.Button(new Rect(x + 513f, y + 14f, 23f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleInfoBtn))
		{
			CarrierGUI.I.LoadInfo(_info.memberUserID);
		}
		if (!yourStats && ui.Button(new Rect(x + 535f, y + 14f, 23f, 23f), string.Empty, (!Main.UserInfo.WatchlistUsersId.Contains(_info.memberUserID)) ? CWGUI.p.NotFavoriteButton : CWGUI.p.FavoriteButton))
		{
			object[] args = new object[7]
			{
				_info.memberUserID,
				_info.Level,
				(int)_info.memberClass,
				string.Empty,
				_info.memberNick,
				_info.memberFName,
				_info.memberLName
			};
			WatchlistManager.AddRemovePlayer(args);
		}
		ui.DrawTexture(new Rect(x + 85f, y + 5f, 29f, 38f), MainGUI.Instance.rank_icon[_info.Level]);
		ui.DrawTexture(new Rect(x + 210f, y + 10f, 25f, 12f), ClanSystemWindow.I.Textures.exp);
		ui.Label(new Rect(x + 240f, y + 6f, 100f, 20f), _info.earnExp.ToString("F0"), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		if (_info.memberUserID == Main.UserInfo.userID)
		{
			ui.Label(new Rect(x + 240f, y + 23f, 50f, 20f), (Main.UserInfo.CurrentProc * 100f).ToString("F0") + "%", ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		}
		else
		{
			ui.Label(new Rect(x + 240f, y + 23f, 50f, 20f), _info.earnProc * 100f + "%", ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		}
		ui.DrawTexture(new Rect(x + 305f, y + 25f, 20f, 12f), ClanSystemWindow.I.Textures.kd);
		ui.DrawTexture(new Rect(x + 355f, y + 5f, 33f, 28f), ClanSystemWindow.I.Textures.statsWtask);
		ui.DrawTexture(new Rect(x + 385f, y + 5f, 37f, 28f), ClanSystemWindow.I.Textures.statsAchievement);
		ui.DrawTexture(new Rect(x + 415f, y + 5f, 37f, 28f), ClanSystemWindow.I.Textures.statsProKill);
		ClanSystemWindow.I.Styles.styleGrayLabel.alignment = TextAnchor.MiddleCenter;
		ui.Label(new Rect(x + 30f, y + 10f, 50f, 20f), (index + 1).ToString(), ClanSystemWindow.I.Styles.styleGrayLabel);
		ClanSystemWindow.I.Styles.styleGrayLabel.alignment = TextAnchor.MiddleLeft;
		ui.Label(new Rect(x + 30f, y + 21f, 50f, 20f), _info.Role, ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
		ui.Label(new Rect(x + 118f, y + 23f, 200f, 20f), MainGUI.Instance.FormatedUserName(_info.memberFName, _info.memberLName), ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleCenter;
		ui.Label(new Rect(x + 300f, y + 5f, 50f, 20f), _info.killCount.ToString(), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
		ui.Label(new Rect(x + 315f, y + 26f, 50f, 12f), ((_info.deathCount != 0) ? ((float)_info.killCount / (float)_info.deathCount) : ((float)_info.killCount)).ToString("F2"), ClanSystemWindow.I.Styles.styleGrayLabel14);
		ui.Label(new Rect(x + 355f, y + 28f, ClanSystemWindow.I.Textures.statsWtask.width, 20f), _info.contracts.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
		ui.Label(new Rect(x + 385f, y + 28f, ClanSystemWindow.I.Textures.statsAchievement.width, 20f), _info.achievements.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
		ui.Label(new Rect(x + 415f, y + 28f, ClanSystemWindow.I.Textures.statsProKill.width, 20f), _info.proKills.ToString(), ClanSystemWindow.I.Styles.DistinctionsLabelStyle);
		if (_info.memberUserID != Main.UserInfo.userID && Main.UserInfo.ClanRole > Role.officer)
		{
			string hint = Language.ClansSetLeaderPopupHeader + ". " + Language.ClansSetLeaderPopupHint;
			if (Main.UserInfo.ClanRole == Role.leader)
			{
				Helpers.Hint(new Rect(x + 558f, y + 14f, 26f, 23f), hint, ClanSystemWindow.I.Styles.styleWhiteLabel14MC, Helpers.HintAlignment.Rigth, 0f, 0f);
				if (ui.Button(new Rect(x + 558f, y + 14f, 28f, 23f), Language.ClansLeaderShort, ClanSystemWindow.I.Styles.styleJoinRefreshBtn))
				{
					CallSetClanRolePopup(Language.ClansSetLeaderPopupHeader, "leader", 8);
				}
				hint = Language.ClansSetLtPopupHeader + ". " + Language.ClansSetLtPopupHint;
				Helpers.Hint(new Rect(x + 585f, y + 14f, 26f, 23f), hint, ClanSystemWindow.I.Styles.styleWhiteLabel14MC, Helpers.HintAlignment.Rigth, 0f, 0f);
				if (ui.Button(new Rect(x + 583f, y + 14f, 28f, 23f), Language.ClansLieutenantShort, ClanSystemWindow.I.Styles.styleJoinRefreshBtn))
				{
					CallSetClanRolePopup((_info.role != 4) ? Language.ClansSetLtPopupHeader : Language.ClansDismissLtPopupHeader, "lt", 4);
				}
			}
			if (_info.role != 8)
			{
				hint = Language.ClansSetOfficerPopupHeader + ". " + Language.ClansSetOfficerPopupHint;
				Helpers.Hint(new Rect(x + 610f, y + 14f, 26f, 23f), hint, ClanSystemWindow.I.Styles.styleWhiteLabel14MC, Helpers.HintAlignment.Rigth, 0f, 0f);
				if (ui.Button(new Rect(x + 608f, y + 14f, 28f, 23f), Language.ClansOfficerShort, ClanSystemWindow.I.Styles.styleJoinRefreshBtn))
				{
					CallSetClanRolePopup((_info.role != 2) ? Language.ClansSetOfficerPopupHeader : Language.ClansDismissOfficerPopupHeader, "officer", 2);
				}
				if (CWGUI.Button(new Rect(x + 635f, y + 14f, 30f, 22f), string.Empty, ClanSystemWindow.I.Styles.styleCancelBtn))
				{
					EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.ClansPopupDismiss, string.Empty, () =>
					{
						Main.AddDatabaseRequestCallBack<KickFromClan>(() =>
						{
							controller.Remove(this);
						}, () =>
						{
						}, new object[2]
						{
							Main.UserInfo.clanID.ToString(),
							_info.memberUserID.ToString()
						});
					}, PopupState.dismissWarrior, isError: false, Closable: true, AssembleInfo(_info)));
				}
			}
		}
		ui.VoteWidget(new Vector2(x + 430f, y + 12f), _info.memberUserID, _info.reputation);
	}

	private object[] AssembleInfo(ClanMemberInfo info)
	{
		return new object[6]
		{
			info.Level,
			(int)info.memberClass,
			info.memberNick,
			info.memberFName,
			info.memberLName,
			info.role
		};
	}

	private void CallSetClanRolePopup(string title, string description, int role)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.SetClanRole, title, description, () =>
		{
			Main.AddDatabaseRequestCallBack<SetClanRole>(() =>
			{
				_info.role = ((_info.role == role) ? 1 : role);
				if (role == 8)
				{
					Main.UserInfo.ClanRole = Role.contractor;
				}
				ClanManagment.UpdateByChangeRole = true;
			}, () =>
			{
			}, new object[4]
			{
				Main.UserInfo.clanID,
				_info.memberUserID,
				role,
				_info.role == role
			});
		}, PopupState.setClanRole, isError: false, Closable: true, AssembleInfo(_info)));
	}

	public void DrawAt(float x, float y, int index)
	{
		DrawBar(x, y, index, _info.memberUserID == Main.UserInfo.userID);
	}
}
