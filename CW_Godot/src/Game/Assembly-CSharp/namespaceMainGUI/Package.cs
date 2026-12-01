using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace namespaceMainGUI;

[Serializable]
internal class Package
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private float tmpwidth;

	public Rect rectSet1 = default;

	public Rect rectSet2 = default;

	public Rect rectSet3 = default;

	public Rect rectSet4 = default;

	public MainGUI gui;

	public Texture2D box;

	public Texture2D boxback;

	public Texture2D SkillRamka;

	private Rect rectBox = default;

	private Rect rectBoxBack = default;

	public ButtonTextures bTxrs = new ButtonTextures();

	public Rect rect = default;

	public Texture2D black;

	public UiStyle styleRentTime = new UiStyle();

	public UiStyle styleDescription = new UiStyle();

	public UiStyle boxNameStyle = new UiStyle();

	public UiStyle stylePlus = new UiStyle();

	public List<PackageSet> packageSets = new List<PackageSet>();

	private int lasSelectedSet = -1;

	private float descrWidth = 140f;

	private float decrHeight = 20f;

	private float lastWidth;

	private float leftOffset;

	private void RefreshPosition(PackageElement element, float x, float y)
	{
		element.rectTexture.Set(x, y + (float)((boxback.height - element.texture.height) / 5) + (float)((element.Type == PackageItemType.credits) ? 10 : 0), element.texture.width, element.texture.height);
		element.rectDescr.Set(element.rectTexture.xMin + (element.rectTexture.width - descrWidth) / 2f, y + 48f, descrWidth, decrHeight);
		element.rectRentTime.Set(element.rectTexture.xMin + element.rectTexture.width / 2f - (float)(styleRentTime.normal.background.width / 2), element.rectDescr.yMax - 2f, styleRentTime.normal.background.width, styleRentTime.normal.background.height);
		element.rectRamka.Set(element.rectTexture.x, element.rectTexture.y, SkillRamka.width, SkillRamka.height);
	}

	private void DrawElement(PackageElement element)
	{
		ui.DrawTexture(element.rectTexture, element.texture);
		ui.Label(element.rectRentTime, element.rentTime, styleRentTime);
		ui.Label(element.rectDescr, element.description, styleDescription);
		if (element.Type == PackageItemType.skill && element.Unlocked)
		{
			ui.DrawTexture(element.rectRamka, SkillRamka);
		}
		if (element.Unlocked)
		{
			if (!element.RecalcWidthOnce)
			{
				element.hint.ReCalcWidth();
				element.RecalcWidthOnce = true;
			}
			element.hint.DrawAt(element.rectTexture.x + (float)((element.texture.width - element.hint.width) / 2), element.rectTexture.y);
		}
		else
		{
			element.skillhint.DrawAt(element.rectTexture.x + (float)((element.texture.width - element.hint.width) / 2), element.rectTexture.y);
		}
		element.onHoveHint.DrawAt(element.rectTexture.x + (float)((element.texture.width - element.hint.width) / 2), element.rectTexture.y);
	}

	private void DrawSet(Rect rect, PackageSet set)
	{
		gui = MainGUI.Instance;
		if (set.IsGP)
		{
			tmpwidth = ui.CalcWidth("0", gui.fontDNC57, 18);
		}
		else
		{
			tmpwidth = ui.CalcWidth("00", gui.fontDNC57, 16);
		}
		rectBox.Set(rect.x, rect.y, box.width, box.height);
		rectBoxBack.Set(rect.x, rect.y + (float)box.height + 2f, boxback.width, boxback.height);
		set.rectSetName.Set(rect.x + rectBox.width + 5f, rect.y, 300f, box.height);
		ui.DrawTexture(rectBox, box);
		ui.DrawTexture(rectBoxBack, boxback);
		ui.Label(set.rectSetName, set.setname.ToUpper(), boxNameStyle);
		UiState.enabled = !Main.IsGameLoaded;
		string textColor = "#ffffff";
		float num = 1.5f;
		if (set.IsGP)
		{
			textColor = "#f5c026";
			num = 2.5f;
		}
		if (ui.Button(new Vector2(rect.xMax - (float)bTxrs.idle.width, rect.yMax - (float)bTxrs.idle.height), bTxrs.idle, bTxrs.over, bTxrs.clicked, set.price + "   .", 16, textColor).Clicked)
		{
			BuyBox.boxIndexCached = set.ID;
			BuyBox.isGP = set.IsGP;
			BuyBox.price = set.price;
			BuyBox.BoxName = set.setname.ToUpper();
			BuyBox.pack = set.Pack;
			BuyBox.toRefresh = set;
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.BuyBox, string.Empty, PopupState.buyBox, isError: false, Closable: true, string.Empty, string.Empty));
		}
		ui.Picture(new Vector2(rect.xMax - tmpwidth * num, rect.yMax - (float)bTxrs.idle.height / 1.1f), (!set.IsGP) ? gui.crIcon : gui.gldIcon);
		UiState.enabled = true;
		lastWidth = 0f;
		for (int i = 0; i < set.items.Count; i++)
		{
			leftOffset = ((float)boxback.width - set.maxWidth) / (float)(set.items.Count * 2) + 5f;
			if (lastWidth < rect.width)
			{
				if (i != 0)
				{
					set.rectPlus.Set(rect.xMin + lastWidth, rect.y + (float)box.height, leftOffset, boxback.height);
					ui.Label(set.rectPlus, "+", stylePlus);
				}
				else if (set.items[i].texture.width < 100)
				{
					lastWidth += 50f;
				}
				RefreshPosition(set.items[i], rect.xMin + lastWidth + leftOffset, rect.y + (float)box.height);
				DrawElement(set.items[i]);
			}
			lastWidth += set.items[i].Width + leftOffset;
		}
	}

	public void OnStart()
	{
		SetRectSize(ref rectSet1);
		SetRectSize(ref rectSet2);
		SetRectSize(ref rectSet3);
		SetRectSize(ref rectSet4);
	}

	private void SetRectSize(ref Rect onerect)
	{
		onerect.Set(rect.x, onerect.y, rect.width, onerect.height);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (black != null)
		{
			ui.DrawTexture(rect, black, ScaleMode.StretchToFill);
		}
		if (packageSets.Count > 0)
		{
			DrawSet(rectSet1, packageSets[0]);
		}
		if (packageSets.Count > 1)
		{
			DrawSet(rectSet2, packageSets[1]);
		}
		if (packageSets.Count > 2)
		{
			DrawSet(rectSet3, packageSets[2]);
		}
		if (packageSets.Count > 3)
		{
			DrawSet(rectSet4, packageSets[3]);
		}
	}

	public void OnUpdate()
	{
		RecalcSets();
	}

	private void RecalcSets()
	{
		if (lasSelectedSet != MainGUI.Instance.SelectedSet && MainGUI.Instance.SelectedSet < Main.UserInfo.packageInfo.Length)
		{
			lasSelectedSet = MainGUI.Instance.SelectedSet;
			ParsePackageInfo(Main.UserInfo.packageInfo[MainGUI.Instance.SelectedSet].package);
		}
	}

	private void ParsePackageInfo(List<Packages> p)
	{
		packageSets.Clear();
		for (int i = 0; i < p.Count && i < 4; i++)
		{
			packageSets.Add(new PackageSet(p[i]));
		}
	}
}
