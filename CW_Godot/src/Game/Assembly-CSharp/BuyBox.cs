using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;
using namespaceMainGUI;

[AddComponentMenu("Scripts/Game/Events/BuyBox")]
internal class BuyBox : DatabaseEvent
{
	public static int boxIndexCached;

	public static int price;

	public static bool isGP;

	public static string BoxName = string.Empty;

	public static Packages pack;

	public static PackageSet toRefresh;

	public override void Initialize(params object[] args)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.BuyBox, Language.BuyBoxProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("BuyBox", Color.grey);
		HtmlLayer.Request("?action=buybox&box_id=" + boxIndexCached, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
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
			OnFail(new Exception("Data Server Error"));
			return;
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.BuyBox, Language.BoxDelivered, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("BuyBox Finished", Color.green);
		Main.UserInfo.GP = (int)dictionary["new_gp"];
		Main.UserInfo.CR = (int)dictionary["new_cr"];
		pack.Unlock();
		if (toRefresh != null)
		{
			toRefresh.Refresh();
		}
	}
}
