using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/RepairWeapon")]
internal class RepairWeapon : DatabaseEvent
{
	protected int repairCached;

	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 0, 0);
		int num2 = (int)Crypt.ResolveVariable(args, 0, 1);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.Repair, Language.RepairProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("RepairWeapon", Color.grey);
		repairCached = num;
		HtmlLayer.Request("?action=repair&weapon_index=" + num + "&amount=" + num2, OnResponse, null, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		CW.Port.Log.Info(text);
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
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.Repair, Language.EquipmentRepaired, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Repair Finished", Color.green);
		Main.UserInfo.weaponsStates[repairCached].repair_info = Convert.ToSingle(dictionary["new_weapon_info"]);
		Main.UserInfo.CR = (int)dictionary["new_cr"];
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.Repair, Language.RepairFailure, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		Console.print("Repair failed", Color.red);
		Console.exception(e);
	}
}
