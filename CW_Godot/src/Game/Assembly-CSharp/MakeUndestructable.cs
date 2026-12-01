using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/MakeUndestructable")]
internal class MakeUndestructable : DatabaseEvent
{
	protected int repairCached;

	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 0, 0);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.Modification, Language.ModificationProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("RepairWeapon", Color.grey);
		repairCached = num;
		HtmlLayer.Request("?action=make_undestructible&weapon_index=" + num, OnResponse, OnFail, string.Empty, string.Empty);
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
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.Repair, Language.EquipmentRepaired, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Repair Finished", Color.green);
		Main.UserInfo.weaponsStates[repairCached].repair_info = -77f;
		Main.UserInfo.GP = (int)dictionary["new_gp"];
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.Repair, Language.RepairFailure, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		Console.print("Repair failed", Color.red);
		Console.exception(e);
	}
}
