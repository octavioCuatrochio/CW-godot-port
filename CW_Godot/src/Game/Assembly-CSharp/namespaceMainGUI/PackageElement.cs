using System;
using CW.Port;
using CW.UI;

namespace namespaceMainGUI;

[Serializable]
internal class PackageElement : GetText, HoverEvent
{
	public TextHint hint = new TextHint();

	public TextHint skillhint = new TextHint();

	public TextHint onHoveHint = new TextHint();

	private PackageItem p;

	public Texture2D texture;

	public string rentTime = string.Empty;

	public Rect rectTexture = default;

	public Rect rectRentTime = default;

	public Rect rectDescr = default;

	public Rect rectRamka = default;

	public string description => p.type switch
	{
		PackageItemType.skill => Main.UserInfo.skillsInfos[p.ID].name, 
		PackageItemType.weapon => Main.UserInfo.weaponsStates[p.ID].CurrentWeapon.ShortName, 
		PackageItemType.credits => "CREDITS", 
		_ => string.Empty, 
	};

	public bool Unlocked
	{
		get
		{
			if (p.type == PackageItemType.skill)
			{
				return Main.UserInfo.skillsInfos[p.ID].Unlocked;
			}
			if (p.type == PackageItemType.weapon)
			{
				return Main.UserInfo.weaponsStates[p.ID].Unlocked;
			}
			return false;
		}
	}

	public bool RecalcWidthOnce { get; set; }

	public PackageItemType Type => p.type;

	public float Width => texture.width;

	public PackageElement(PackageItem p)
	{
		this.p = p;
		hint.obj = this;
		if (p.type == PackageItemType.skill)
		{
			texture = CarrierGUI.I.Class_skills[p.ID];
			rentTime = ((p.rentTime <= 0) ? Language.Forever.ToLower() : (p.rentTime + " " + Language.DN + "."));
			if (Main.UserInfo.skillsInfos[p.ID].bonus.Length > 1 && !Main.UserInfo.skillsInfos[p.ID].Unlocked)
			{
				skillhint.Hint = Main.UserInfo.skillsInfos[p.ID].bonus;
				skillhint.rect.Set(0f, 0f, texture.width, texture.height);
				skillhint.xoffset = -texture.width / 2;
				skillhint.width = texture.width * 2;
				skillhint.OnChangedRect();
			}
		}
		if (p.type == PackageItemType.weapon)
		{
			onHoveHint.hoverEvent = this;
			texture = MainGUI.Instance.weapon_unlocked[p.ID];
			rentTime = ((p.rentTime <= 0) ? Language.Forever.ToLower() : (p.rentTime + " " + Language.DN + "."));
		}
		if (p.type == PackageItemType.credits)
		{
			texture = MainGUI.Instance.cr_BIG;
			rentTime = p.ID.ToString();
		}
		onHoveHint.rect.Set(0f, 0f, texture.width, texture.height);
		onHoveHint.ReCalcWidth();
		hint.rect.Set(0f, 0f, texture.width, texture.height);
		hint.ReCalcWidth();
	}

	public void RecalcSize()
	{
		hint.ReCalcWidth();
		if (p.type == PackageItemType.skill)
		{
			hint.ReCalcWidth();
		}
	}

	public string GetText()
	{
		if (p.rentTime > 0)
		{
			if (p.type == PackageItemType.weapon && Main.UserInfo.weaponsStates[p.ID].rentEnd - HtmlLayer.serverUtc > 0)
			{
				return MainGUI.Instance.SecondsTostringDDHHMMSS(Main.UserInfo.weaponsStates[p.ID].rentEnd - HtmlLayer.serverUtc);
			}
			if (p.type == PackageItemType.skill && Main.UserInfo.skillsInfos[p.ID].rentEnd - HtmlLayer.serverUtc > 0)
			{
				return MainGUI.Instance.SecondsTostringDDHHMMSS(Main.UserInfo.skillsInfos[p.ID].rentEnd - HtmlLayer.serverUtc);
			}
		}
		return Language.Buyed;
	}

	public void OnHover()
	{
		if (p.type == PackageItemType.weapon)
		{
			MainGUI.Instance.weapHelpAlpha.Show(0.3f, 0f);
			MainGUI.Instance.weapHelpMousePos = CW.Port.GameInput.mousePosition;
			MainGUI.Instance.wtask_mode_weapstate = false;
			MainGUI.Instance.newWeapState = Main.UserInfo.weaponsStates[p.ID];
			MainGUI.Instance.onHoverWeaponInSet = true;
		}
	}

	public void OnNormal()
	{
		MainGUI.Instance.onHoverWeaponInSet = true;
	}
}
