using System.Text.RegularExpressions;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanCreate : AbstractClanPage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private UiStyleState tagStyle = new UiStyleState();

	private UiStyleState colorStyle = new UiStyleState();

	private UiStyleState nameStyle = new UiStyleState();

	private UiStyleState tmpStyle = new UiStyleState();

	private string clanTag = string.Empty;

	private string clanTagColor = string.Empty;

	private string clanName = string.Empty;

	private string clanHomePageURL = string.Empty;

	private string previousTag = string.Empty;

	private string previousColor = string.Empty;

	private string previousName = string.Empty;

	private string[] clanTotalInfo = new string[4];

	private string tagState = string.Empty;

	private string colorState = string.Empty;

	private string nameState = string.Empty;

	private string urlState = string.Empty;

	private eTimer tagTimer = new eTimer();

	private eTimer colorTimer = new eTimer();

	private eTimer nameTimer = new eTimer();

	private eTimer urlTimer = new eTimer();

	private bool nameRequestSended;

	private bool colorRequestSended;

	private bool tagRequestSended;

	private Rect CreateLabel = new Rect(35f, 55f, 100f, 25f);

	public override void OnStart()
	{
		string text = clanTag;
		string text2 = clanTagColor;
		string text3 = clanName;
	}

	public string FixString(string str)
	{
		string pattern;
		if (str == clanTag)
		{
			pattern = "[^a-zA-Z0-9]";
		}
		else if (str == clanTagColor)
		{
			pattern = "[^a-fA-F0-9]";
		}
		else if (!(str == clanName) || str.Length <= 0)
		{
			pattern = string.Empty;
		}
		else
		{
			pattern = ((str[0] != ' ') ? "[^a-zA-Z0-9\\s]" : "[^a-zA-Z0-9]");
		}
		string empty = string.Empty;
		Regex regex = new Regex(pattern);
		return regex.Replace(str, empty);
	}

	private string CheckName(float x, float y)
	{
		if (previousName != clanName)
		{
			nameStyle.textColor = tmpStyle.textColor;
			nameTimer.Start();
			nameState = Language.ClansCheck;
		}
		if (nameTimer.Elapsed > 1f && !nameRequestSended)
		{
			nameRequestSended = true;
			Main.AddDatabaseRequestCallBack<CheckClanName>(() =>
			{
				nameTimer.Stop();
				nameState = Language.ClansAvailable;
				nameRequestSended = false;
				nameStyle.textColor = Colors.RadarGreen;
			}, () =>
			{
				nameTimer.Stop();
				nameState = Language.ClansUnavailable;
				nameRequestSended = false;
				nameStyle.textColor = Colors.RadarRed;
			}, new object[1] { clanName });
		}
		if (nameTimer.Enabled)
		{
			Krutilka(x, y);
		}
		previousName = clanName;
		ClanSystemWindow.I.Styles.styleGrayLabel.normal = nameStyle;
		return nameState;
	}

	private string CheckColor(float x, float y)
	{
		if (previousColor != clanTagColor)
		{
			colorStyle.textColor = tmpStyle.textColor;
			colorTimer.Start();
			colorState = Language.ClansCheck;
		}
		if (colorTimer.Elapsed > 1f && !colorRequestSended && Utility.ValidColor(clanTagColor))
		{
			colorRequestSended = true;
			Main.AddDatabaseRequestCallBack<CheckClanTagColor>(() =>
			{
				colorTimer.Stop();
				colorState = Language.ClansAvailable;
				colorRequestSended = false;
				colorStyle.textColor = Colors.RadarGreen;
			}, () =>
			{
				colorTimer.Stop();
				colorState = Language.ClansUnavailable;
				colorRequestSended = false;
				colorStyle.textColor = Colors.RadarRed;
			}, new object[1] { clanTagColor });
		}
		if (colorTimer.Enabled)
		{
			Krutilka(x, y);
		}
		if (colorTimer.Elapsed > 1f && !Utility.ValidColor(clanTagColor))
		{
			colorTimer.Stop();
			colorState = Language.ClansUnavailable;
			colorStyle.textColor = Colors.RadarRed;
		}
		previousColor = clanTagColor;
		ClanSystemWindow.I.Styles.styleGrayLabel.normal = colorStyle;
		return colorState;
	}

	private string CheckTag(float x, float y)
	{
		if (previousTag != clanTag)
		{
			tagStyle.textColor = tmpStyle.textColor;
			tagTimer.Start();
			tagState = Language.ClansCheck;
		}
		if (tagTimer.Elapsed > 1f && !tagRequestSended)
		{
			tagRequestSended = true;
			Main.AddDatabaseRequestCallBack<CheckClanTag>(() =>
			{
				tagTimer.Stop();
				tagState = Language.ClansAvailable;
				tagRequestSended = false;
				tagStyle.textColor = Colors.RadarGreen;
			}, () =>
			{
				tagTimer.Stop();
				tagState = Language.ClansUnavailable;
				tagRequestSended = false;
				tagStyle.textColor = Colors.RadarRed;
			}, new object[1] { clanTag });
		}
		if (tagTimer.Enabled)
		{
			Krutilka(x, y);
		}
		previousTag = clanTag;
		ClanSystemWindow.I.Styles.styleGrayLabel.normal = tagStyle;
		return tagState;
	}

	private void AssembleClanInfo()
	{
		clanTotalInfo[0] = clanTag;
		clanTotalInfo[1] = clanTagColor;
		clanTotalInfo[2] = clanName;
		clanTotalInfo[3] = clanHomePageURL;
	}

	private void Krutilka(float x, float y)
	{
		float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
		Vector2 vector = new Vector2(x, y);
		ui.RotateGUI(angle, new Vector2(vector.x + (float)(ClanSystemWindow.I.Textures.progressRotate.width / 2), vector.y + (float)(ClanSystemWindow.I.Textures.progressRotate.height / 2) + 30f));
		ui.Picture(new Vector2(vector.x, vector.y + 30f), ClanSystemWindow.I.Textures.progressRotate);
		ui.RotateGUI(0f, Vector2.zero);
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.DrawTexture(new Rect(473f, 70f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		ui.Label(CreateLabel, Language.ClansCreateLabel, ClanSystemWindow.I.Styles.styleWhiteLabel14);
		ui.DrawTexture(new Rect(75f, 150f, 556f, 70f), ClanSystemWindow.I.Textures.createBack);
		ui.DrawTexture(new Rect(110f, 185f, 80f, 28f), ClanSystemWindow.I.Textures.clanTagBack);
		ui.DrawTexture(new Rect(200f, 185f, 80f, 28f), ClanSystemWindow.I.Textures.clanTagBack);
		ui.DrawTexture(new Rect(290f, 185f, 303f, 28f), MainGUI.Instance.settings_window[0]);
		MainGUI.Instance.textMaxSize = 5;
		clanTag = ui.TextField(new Rect(110f, 185f, 80f, 28f), FixString(clanTag), 20, (!Utility.ValidColor(clanTagColor)) ? "#FFFFFF" : ("#" + clanTagColor), TextAnchor.MiddleCenter, editable: true, selectable: true);
		MainGUI.Instance.textMaxSize = 6;
		clanTagColor = ui.TextField(new Rect(200f, 185f, 80f, 28f), FixString(clanTagColor), 20, "#FFFFFF", TextAnchor.MiddleCenter, editable: true, selectable: true);
		MainGUI.Instance.textMaxSize = 25;
		clanName = ui.TextField(new Rect(290f, 185f, 303f, 28f), FixString(clanName), 20, "#FFFFFF", TextAnchor.MiddleCenter, editable: true, selectable: true);
		ui.Label(new Rect(130f, 155f, 100f, 25f), Language.ClansClantag, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(200f, 155f, 100f, 25f), Language.ClansClantagColor, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(400f, 155f, 100f, 25f), Language.ClansClanName, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(95f, 210f, 100f, 50f), Language.ClansCreateHint1, ClanSystemWindow.I.Styles.styleGrayLabel14);
		ui.Label(new Rect(195f, 210f, 80f, 50f), Language.ClansCreateHint2, ClanSystemWindow.I.Styles.styleGrayLabel14);
		ui.Label(new Rect(400f, 210f, 100f, 50f), Language.ClansCreateHint3, ClanSystemWindow.I.Styles.styleGrayLabel14);
		ClanSystemWindow.I.Styles.styleGrayLabel.fontSize = 14;
		tmpStyle.textColor = ClanSystemWindow.I.Styles.styleGrayLabel.normal.textColor;
		if (clanTag != string.Empty)
		{
			ui.Label(new Rect(130f, 105f, 100f, 20f), CheckTag(140f, 95f), ClanSystemWindow.I.Styles.styleGrayLabel);
		}
		if (clanTagColor != string.Empty)
		{
			ui.Label(new Rect(200f, 105f, 100f, 20f), CheckColor(210f, 95f), ClanSystemWindow.I.Styles.styleGrayLabel);
		}
		if (clanName != string.Empty)
		{
			ui.Label(new Rect(400f, 105f, 100f, 20f), CheckName(410f, 95f), ClanSystemWindow.I.Styles.styleGrayLabel);
		}
		ClanSystemWindow.I.Styles.styleGrayLabel.normal.textColor = tmpStyle.textColor;
		ClanSystemWindow.I.Styles.styleGrayLabel.fontSize = 18;
		ui.DrawTexture(new Rect(75f, 260f, 556f, 70f), ClanSystemWindow.I.Textures.createBack);
		ui.DrawTexture(new Rect(200f, 295f, 303f, 28f), MainGUI.Instance.settings_window[0]);
		ui.Label(new Rect(270f, 265f, 200f, 25f), Language.ClansHomePage, ClanSystemWindow.I.Styles.styleGrayLabel);
		MainGUI.Instance.textMaxSize = 100;
		clanHomePageURL = ui.TextField(new Rect(200f, 295f, 303f, 28f), clanHomePageURL, 20, "#FFFFFF", TextAnchor.MiddleCenter, editable: true, selectable: true);
		ui.Label(new Rect(260f, 320f, 200f, 50f), Language.ClansHomePageHint, ClanSystemWindow.I.Styles.styleGrayLabel14);
		ui.DrawTexture(new Rect(75f, 370f, 556f, 70f), ClanSystemWindow.I.Textures.createBack);
		if (nameState != Language.ClansAvailable || colorState != Language.ClansAvailable || tagState != Language.ClansAvailable || clanTag == string.Empty || clanTagColor == string.Empty || clanName == string.Empty)
		{
			UiState.enabled = false;
		}
		if (Globals.I.clanCRPrice > 0)
		{
			if (CWGUI.Button(ClanSystemWindow.I.Tabs.createBtn1, Helpers.SeparateNumericString(Globals.I.clanCRPrice.ToString()), ClanSystemWindow.I.Styles.styleCreateBtnWhite))
			{
				AssembleClanInfo();
				EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.ClansPopupCreate, "base", () =>
				{
				}, PopupState.createClan, isError: false, Closable: true, clanTotalInfo));
			}
			ui.DrawTexture(new Rect(225f, 407f, 21f, 22f), MainGUI.Instance.crIcon);
		}
		else
		{
			if (CWGUI.Button(ClanSystemWindow.I.Tabs.createBtn1, Globals.I.clanBasePrice.ToString(), ClanSystemWindow.I.Styles.styleCreateBtn))
			{
				AssembleClanInfo();
				EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.ClansPopupCreate, "base", () =>
				{
				}, PopupState.createClan, isError: false, Closable: true, clanTotalInfo));
			}
			ui.DrawTexture(new Rect(215f, 407f, 21f, 22f), MainGUI.Instance.gldIcon);
		}
		if (CWGUI.Button(ClanSystemWindow.I.Tabs.createBtn2, Globals.I.clanExtendedPrice.ToString(), ClanSystemWindow.I.Styles.styleCreateBtn))
		{
			AssembleClanInfo();
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.ClansPopupCreate, "extended", () =>
			{
			}, PopupState.createClan, isError: false, Closable: true, clanTotalInfo));
		}
		if (CWGUI.Button(ClanSystemWindow.I.Tabs.createBtn3, Globals.I.clanPremiumPrice.ToString(), ClanSystemWindow.I.Styles.styleCreateBtn))
		{
			AssembleClanInfo();
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.ClansPopupCreate, "premium", () =>
			{
			}, PopupState.createClan, isError: false, Closable: true, clanTotalInfo));
		}
		UiState.enabled = true;
		ui.DrawTexture(new Rect(365f, 407f, 21f, 22f), MainGUI.Instance.gldIcon);
		ui.DrawTexture(new Rect(505f, 407f, 21f, 22f), MainGUI.Instance.gldIcon);
		ui.Label(new Rect(165f, 375f, 100f, 25f), Language.ClansBase, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(310f, 375f, 100f, 25f), Language.ClansExtended, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(450f, 375f, 100f, 25f), Language.ClansPremium, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(155f, 435f, 100f, 25f), Language.ClansCreateHint4, ClanSystemWindow.I.Styles.styleGrayLabel14);
		ui.Label(new Rect(300f, 435f, 100f, 25f), Language.ClansCreateHint5, ClanSystemWindow.I.Styles.styleGrayLabel14);
		ui.Label(new Rect(440f, 435f, 100f, 25f), Language.ClansCreateHint6, ClanSystemWindow.I.Styles.styleGrayLabel14);
	}

	public override void OnUpdate()
	{
	}

	public override void Clear()
	{
		clanTag = string.Empty;
		clanTagColor = string.Empty;
		clanName = string.Empty;
		clanHomePageURL = string.Empty;
		previousTag = string.Empty;
		previousColor = string.Empty;
		previousName = string.Empty;
		tagState = string.Empty;
		colorState = string.Empty;
		nameState = string.Empty;
		tagTimer.Stop();
		colorTimer.Stop();
		nameTimer.Stop();
	}
}
