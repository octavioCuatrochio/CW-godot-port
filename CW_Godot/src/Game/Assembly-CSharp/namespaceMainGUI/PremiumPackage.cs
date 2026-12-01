using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace namespaceMainGUI;

[Serializable]
internal class PremiumPackage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private bool once;

	private bool init;

	private PackageSet set;

	private PackageElement pe;

	private List<PackageElement> peList = new List<PackageElement>();

	public Rect AdvPos = default;

	public Rect FrAdvPos = default;

	public Rect SetRect = default;

	public Rect BoxRect = default;

	public Rect BackRect = default;

	public Rect FrameRect = default;

	public Rect GlowRect = default;

	public Rect GPIconRect = default;

	public Rect SetNameRect = default;

	public Rect SetDescriptionRect = default;

	public Rect BtnRect = default;

	public UiStyle WhiteLabel = new UiStyle();

	public UiStyle GrayLabel = new UiStyle();

	public UiStyle TahomaLabel = new UiStyle();

	public UiStyle TahomaGrayLabel = new UiStyle();

	public UiStyle BuyBtnStyle = new UiStyle();

	public Texture2D Adv_fill;

	public Texture2D box;

	public Texture2D back;

	public Texture2D frame;

	public Texture2D btnglow;

	public Texture2D rentBack;

	private float offset;

	private Rect groupRect
	{
		get
		{
			if (Globals.I.AdEnabled)
			{
				return new Rect((CW.Port.Display.width - 800) / 2, AdvPos.y, 800f, AdvPos.y + AdvPos.height);
			}
			if (CVars.realm == "fr")
			{
				AdvPos = FrAdvPos;
				return new Rect((CW.Port.Display.width - 800) / 2, (CW.Port.Display.height - 800) / 2 - 14, 800f, AdvPos.y + AdvPos.height);
			}
			// widescreen: span the full menu row (left column's edge .. weapon zone's edge) and follow the menu's vertical offset
			float s = MainGUI.Instance.MenuSpread;
			return new Rect((CW.Port.Display.width - 800) / 2 - s, (CW.Port.Display.height - 800) / 2 + MainGUI.Instance.MenuDy, 800f + s * 2f, 1000f);
		}
	}

	/// extra banner width on a widescreen menu (0 for the ad / fr layouts, which keep the original 800 px banner)
	private float Wide => (Globals.I.AdEnabled || CVars.realm == "fr") ? 0f : MainGUI.Instance.MenuSpread * 2f;

	private Rect Adv => new Rect(AdvPos.x, AdvPos.y, AdvPos.width + Wide, Height);

	/// compact widescreen layout: one 78 px row (name + description | items | buy button) instead of the original two rows
	private const float CompactHeight = 78f;

	private const float CompactTextDy = 11f, CompactItemsDy = -33f, CompactButtonDy = -26f;

	private bool compact;

	private float itemsDx, backX, backW;

	/// the banner's height; MainGUI centres the menu + banner stack with it
	public float Height
	{
		get
		{
			EnsureLayout();
			return compact ? CompactHeight : AdvPos.height;
		}
	}

	private void EnsureLayout()
	{
		if (!init)
		{
			OnStart();
		}
		if (!once)
		{
			CalculateOffset();
			once = true;
		}
		compact = false;
		if (Wide <= 0f || set == null || peList.Count == 0)
		{
			return;
		}
		float textW = Math.Max(WhiteLabel.CalcSize(new UiContent(set.setname.ToUpper())).x, GrayLabel.CalcSize(new UiContent(set.setdescription)).x);
		float span = 90f * (peList.Count - 1) + peList[peList.Count - 1].texture.width;
		backX = SetDescriptionRect.x + textW + 30f;
		backW = span + 80f;
		if (backX + backW > BtnRect.x + Wide - 40f)
		{
			return;   // too narrow for one row (small window or a long description): keep the original layout
		}
		compact = true;
		itemsDx = backX + 40f - offset;
	}

	private static Rect ShiftX(Rect r, float dx) => new Rect(r.x + dx, r.y, r.width, r.height);

	private static Rect ShiftY(Rect r, float dy) => new Rect(r.x, r.y + dy, r.width, r.height);

	public void OnStart()
	{
		InitRect();
		ParseSet(Main.UserInfo.packageInfo[0].package[0]);
		for (int i = 0; i < Main.UserInfo.packageInfo[0].package.Count; i++)
		{
			pe = new PackageElement(Main.UserInfo.packageInfo[0].package[0].items[i]);
			peList.Add(pe);
		}
		init = true;
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		EnsureLayout();
		if (PopupGUI.IsAnyPopupShow)
		{
			UiState.enabled = false;
		}
		else
		{
			UiState.enabled = true;
		}
		ui.GuiBeginGroup(groupRect);
		ui.DrawTexture(Adv, Adv_fill);
		DrawSet(SetRect, set);
		ui.GuiEndGroup();
	}

	public void OnUpdate()
	{
	}

	private void ParseSet(Packages p)
	{
		set = new PackageSet(p);
	}

	private void DrawSet(Rect r, PackageSet set)
	{
		ui.GuiBeginGroup(Adv);
		float ty = compact ? CompactTextDy : 0f;
		ui.DrawTexture(ShiftY(BoxRect, ty), box);
		ui.Label(ShiftY(SetNameRect, ty), set.setname.ToUpper(), WhiteLabel);
		ui.Label(ShiftY(SetDescriptionRect, ty), set.setdescription, GrayLabel);
		ui.DrawTexture(compact ? new Rect(backX, (CompactHeight - BackRect.height) * 0.5f, backW, BackRect.height) : BackRect, back);
		for (int i = 0; i < peList.Count; i++)
		{
			DrawElement(peList[i], i);
		}
		DrawButton();
		ui.GuiEndGroup();
	}

	private void DrawButton()
	{
		// the buy button sits at the banner's right end; compact: moved up to the row's middle, glow scaled to the row height
		float by = compact ? CompactButtonDy : 0f;
		Rect btn = ShiftY(ShiftX(BtnRect, Wide), by);
		if (compact)
		{
			float gh = CompactHeight, gw = GlowRect.width * gh / GlowRect.height;
			ui.DrawTexture(new Rect(btn.x + btn.width * 0.5f - gw * 0.5f, 0f, gw, gh), btnglow);
		}
		else
		{
			ui.DrawTexture(ShiftX(GlowRect, Wide), btnglow);
		}
		if (Main.IsGameLoaded)
		{
			UiState.enabled = false;
		}
		else
		{
			UiState.enabled = true;
		}
		if (ui.Button(btn, set.price.ToString(), BuyBtnStyle))
		{
			BuyBox.boxIndexCached = set.ID;
			BuyBox.isGP = true;
			BuyBox.price = set.price;
			BuyBox.BoxName = set.setname.ToUpper();
			BuyBox.pack = set.Pack;
			BuyBox.toRefresh = set;
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.BuyBox, string.Empty, PopupState.buyBox, isError: false, Closable: true, string.Empty, string.Empty));
		}
		UiState.enabled = true;
		ui.DrawTexture(ShiftY(ShiftX(GPIconRect, Wide), by), MainGUI.Instance.gldIcon);
	}

	private void CalculateOffset()
	{
		for (int i = 0; i < peList.Count; i++)
		{
			offset += peList[i].texture.width;
		}
		offset = (BackRect.width - offset) * 0.5f - 30f;
	}

	private void DrawElement(PackageElement pe, int index)
	{
		// original layout: items centred in the 114 px banner; compact: moved into the one-row slot (itemsDx, CompactItemsDy)
		float x = offset + (float)(90 * index) + (compact ? itemsDx : 0f);
		float dy = compact ? CompactItemsDy : 0f;
		float iy = (AdvPos.height - (float)pe.texture.height) * 0.5f + 10f + dy;
		ui.DrawTexture(new Rect(x, iy, pe.texture.width, pe.texture.height), pe.texture);
		if (pe.Unlocked)
		{
			if (!pe.RecalcWidthOnce)
			{
				pe.hint.ReCalcWidth();
				pe.RecalcWidthOnce = true;
			}
			pe.hint.DrawAt(x + (float)((pe.texture.width - pe.hint.width) / 2), iy);
		}
		else
		{
			pe.skillhint.DrawAt(x, iy);
		}
		pe.onHoveHint.DrawAt(x, iy);
		if (pe.Unlocked && pe.Type == PackageItemType.skill)
		{
			ui.DrawTexture(new Rect(x, (AdvPos.height - (float)frame.height) * 0.5f + 10f + dy, frame.width, frame.height), frame);
		}
		if (pe.Type == PackageItemType.weapon)
		{
			ui.DrawTexture(new Rect(x + (float)(pe.texture.width - rentBack.width) * 0.5f, 102f + dy, rentBack.width, rentBack.height), rentBack);
			ui.Label(new Rect(x, 85f + dy, pe.texture.width, 20f), pe.description, TahomaLabel);
			ui.Label(new Rect(x, 96f + dy, pe.texture.width, 20f), pe.rentTime, TahomaGrayLabel);
		}
		else
		{
			ui.DrawTexture(new Rect(x - (float)(rentBack.width - pe.texture.width) * 0.5f, 102f + dy, rentBack.width, rentBack.height), rentBack);
			ui.Label(new Rect(x - (float)(100 - pe.texture.width) * 0.5f, 85f + dy, 100f, 20f), pe.description, TahomaLabel);
			ui.Label(new Rect(x - (float)(100 - pe.texture.width) * 0.5f, 96f + dy, 100f, 20f), pe.rentTime, TahomaGrayLabel);
		}
		if (index < peList.Count - 1)
		{
			WhiteLabel.fontSize = 20;
			ui.Label(new Rect(x + (float)pe.texture.width + 15f, 60f + dy, 20f, 20f), "+", WhiteLabel);
			WhiteLabel.fontSize = 14;
		}
	}

	private void InitRect()
	{
		BoxRect.Set(BoxRect.x, BoxRect.y, box.width, box.height);
		BackRect.Set(BackRect.x, BackRect.y, back.width, back.height);
		FrameRect.Set(FrameRect.x, FrameRect.y, frame.width, frame.height);
		GlowRect.Set(GlowRect.x, GlowRect.y, btnglow.width, btnglow.height);
		BtnRect.Set(BtnRect.x, BtnRect.y, BuyBtnStyle.normal.background.width, BuyBtnStyle.normal.background.height);
		GPIconRect.Set(GPIconRect.x, GPIconRect.y, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height);
	}
}
