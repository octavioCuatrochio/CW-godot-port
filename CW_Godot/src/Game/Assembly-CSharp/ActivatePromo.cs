using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/ActivatePromo")]
internal class ActivatePromo : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = (string)args[0];
		HtmlLayer.Request("?action=promo&code=" + text, OnResponse, null, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		base.OnResponse(text);
		MonoBehaviour.print(text);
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
			OnFail(new Exception("DataServer LoginError "));
			return;
		}
		if ((int)dictionary["result"] != 0)
		{
			string empty = string.Empty;
			empty = (int)dictionary["result"] switch
			{
				990 => Language.PromoCodeAlreadyActivated, 
				991 => Language.PromoObsolete, 
				992 => Language.PromoCodeAlreadyActivatedThisMember, 
				994 => Language.PromoUnknownCode, 
				_ => Language.PromoUnknownError, 
			};
			Console.HideMe();
			EventFactory.Call("ShowPopup", new Popup(WindowsID.PopupGUI, Language.PromoErrorActivation, empty, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
			return;
		}
		Globals.I.bonuses.Clear();
		if ((int)dictionary["cr_prize"] > 0)
		{
			Globals.I.bonuses.Add(new PromoBonus(PromoBonusType.cr, (int)dictionary["cr_prize"]));
			Main.UserInfo.CR += (int)dictionary["cr_prize"];
		}
		if ((int)dictionary["gp_prize"] > 0)
		{
			Globals.I.bonuses.Add(new PromoBonus(PromoBonusType.gp, (int)dictionary["gp_prize"]));
			Main.UserInfo.GP += (int)dictionary["gp_prize"];
		}
		if ((int)dictionary["sp_prize"] > 0)
		{
			Globals.I.bonuses.Add(new PromoBonus(PromoBonusType.sp, (int)dictionary["sp_prize"]));
			Main.UserInfo.SP += (int)dictionary["sp_prize"];
		}
		if ((int)dictionary["bg_prize"] > 0)
		{
			Globals.I.bonuses.Add(new PromoBonus(PromoBonusType.bg, (int)dictionary["bg_prize"]));
			Main.UserInfo.BG += (int)dictionary["bg_prize"];
		}
		if ((int)dictionary["permanent_weapon_id"] != -1)
		{
			Globals.I.bonuses.Add(new PromoBonus(PromoBonusType.weapon_buy, 0, (int)dictionary["permanent_weapon_id"]));
			Main.UserInfo.weaponsStates[(int)dictionary["permanent_weapon_id"]].Unlocked = true;
		}
		if ((int)dictionary["rent_weapon_id"] != -1 && (int)dictionary["rent_weapon_days"] > 0)
		{
			Globals.I.bonuses.Add(new PromoBonus(PromoBonusType.weapon_rent, 0, (int)dictionary["rent_weapon_id"], -1, (int)dictionary["rent_weapon_days"]));
			Main.UserInfo.weaponsStates[(int)dictionary["rent_weapon_id"]].Unlocked = true;
			Main.UserInfo.weaponsStates[(int)dictionary["rent_weapon_id"]].rentEnd = HtmlLayer.serverUtc + (int)dictionary["rent_weapon_days"] * 60 * 60 * 24;
		}
		if ((int)dictionary["rent_skill"] > 0 && (int)dictionary["rent_skill_days"] > 0)
		{
			Globals.I.bonuses.Add(new PromoBonus(PromoBonusType.skill_rent, 0, -1, (int)dictionary["rent_skill"], (int)dictionary["rent_skill_days"]));
			Main.UserInfo.skillsInfos[(int)dictionary["rent_skill"]].Unlocked = true;
			Main.UserInfo.skillsInfos[(int)dictionary["rent_skill"]].rentEnd = HtmlLayer.serverUtc + (int)dictionary["rent_skill_days"] * 60 * 60 * 24;
		}
		Console.print("Total promo options:" + Globals.I.bonuses.Count);
		BannerGUI bannerGUI = Forms.Get(typeof(BannerGUI)) as BannerGUI;
		Audio.Play(bannerGUI.achiv_clip);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.ActivateBonus, Language.PromoActivated, string.Empty, PopupState.ActivatePromo, isError: false, Closable: true, string.Empty, string.Empty));
		Console.HideMe();
	}
}
