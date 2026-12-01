using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class LoadDetailInfo : DatabaseEvent
{
	private DetailClanInfo downloadingInfo;

	private ShortClanInfo shotrclaninfo;

	public override void Initialize(params object[] args)
	{
		shotrclaninfo = (ShortClanInfo)args[0];
		if (shotrclaninfo != null)
		{
			downloadingInfo = shotrclaninfo.DetailInfo;
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.ClanDetailLoading, Language.ClanDetailLoadingDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
			Console.print("Load Detail Clan Info", Color.grey);
			HtmlLayer.Request("clans.php?action=clan_info&clan_id=" + shotrclaninfo.clanID, OnResponse, OnFail, string.Empty, string.Empty);
		}
	}

	protected override void OnResponse(string text)
	{
		base.OnResponse(text);
		Dictionary<string, object> dictionary = null;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			if (Peer.Dedicated)
			{
				Console.print(ex.ToString());
				Console.print(text);
			}
			OnFail(new Exception("Data Server Error"));
			return;
		}
		if ((int)dictionary["result"] != 0)
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.ClanDetailLoading, Language.ClanDetailLoadingFin, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
			FailedAction();
			return;
		}
		downloadingInfo.Convert((Dictionary<string, object>)dictionary["claninfo"], isWrite: false);
		try
		{
			downloadingInfo.ParseClanMemberList((Dictionary<string, object>[])dictionary["clan_userlist"]);
		}
		catch (Exception)
		{
			downloadingInfo.MemberList = new ClanMemberInfo[0];
		}
		try
		{
			downloadingInfo.ParseRequestList((Dictionary<string, object>[])dictionary["clan_requests"]);
		}
		catch (Exception)
		{
			downloadingInfo.RequestList = new ClanRequestInfo[0];
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.ClanDetailLoading, Language.ClanDetailLoadingFin, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		SuccessAction();
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.ClanDetailLoading, Language.ClanDetailLoadingErrDesc, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
		FailedAction();
	}
}
