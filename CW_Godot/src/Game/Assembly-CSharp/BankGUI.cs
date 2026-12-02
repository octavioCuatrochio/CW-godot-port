using System;
using System.Collections.Generic;
using System.Reflection;
using CWSARequests;
using JsonFx.Json;
using CW.Port;
using CW.UI;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
[AddComponentMenu("Scripts/GUI/BankGUI")]
internal class BankGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private const float UpdateBalanceCoolDown = 5f;

	[HideInInspector]
	public int lastBuy;

	[HideInInspector]
	public bool lastBuyGold;

	public Texture2D[] Bank;

	private Vector2 _scrollPos = Vector2.zero;

	private PremiumState _bankState;

	private CarrierGUI _carrierGui;

	private Dictionary<int, float> _gpDict;

	private Dictionary<int, float> _crDict;

	private Dictionary<int, float> _gpDict2ndLang;

	private Dictionary<int, float> _crDict2ndLang;

	private bool _initPrices;

	private readonly Timer _updateBalanceTimer = new Timer();

	public override Rect Rect => new Rect((float)(CW.Port.Display.width - gui.Width) * 0.5f, (float)(CW.Port.Display.height - gui.Height) * 0.5f, gui.Width, gui.Height);

	[Obfuscation(Exclude = true)]
	private void LoadTransactionsFinished(string text, string url)
	{
		Dictionary<string, object> dictionary;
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
			Console.exception(new Exception("Data Server Error"));
			return;
		}
		Dictionary<string, object>[] array = (Dictionary<string, object>[])dictionary["transactions"];
		if ((int)dictionary["result"] == 0)
		{
			Main.Transactions = new Transaction[array.Length];
			for (int i = 0; i < array.Length; i++)
			{
				Main.Transactions[i] = new Transaction();
				Main.Transactions[i].Read(array[i]);
			}
			_bankState = PremiumState.HISTORY;
			EventFactory.Call("HidePopup", new Popup(WindowsID.Invite, Language.BankTransactions, Language.BankTransactionsLoaded, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
		}
		Console.print("TransactionLoad Finished", Color.magenta);
	}

	private void BuyButton(int x, int y, float price, int buy, string priceStr, string discount = "", bool gold = true, int packageNumber = 0)
	{
		ui.Picture(new Vector2(x, y), Bank[5]);
		ui.Picture(new Vector2(x + 5, y + 9), (!gold) ? Bank[8] : Bank[3]);
		ui.Picture(new Vector2(x + 143, y + 8), (!gold) ? Bank[1] : Bank[2]);
		ui.TextLabel(new Rect(x + 25, y + 43, Bank[3].width, Bank[3].height), priceStr, 17, "#FFFFFF", TextAnchor.MiddleLeft);
		if (gold)
		{
			ui.TextLabel(new Rect(x + -69, y + 9, Bank[3].width, Bank[3].height), "+" + buy, 24, "#000000_Micra", TextAnchor.MiddleRight);
			ui.TextLabel(new Rect(x + -70, y + 9, Bank[3].width, Bank[3].height), "+" + buy, 24, "#FFFFFF_Micra", TextAnchor.MiddleRight);
			ui.TextLabel(new Rect(x + 95, y + 49, 200f, 22f), discount, 16, "#62b0ff", TextAnchor.MiddleRight);
			if (Main.UserInfo.PersonaBankDiscount != null && Main.UserInfo.PersonaBankDiscount.DiscountExists)
			{
				int discountValue = Main.UserInfo.PersonaBankDiscount.DiscountValue;
				int seconds = Main.UserInfo.PersonaBankDiscount.DiscountEnds - HtmlLayer.serverUtc;
				int num = Godot.Mathf.CeilToInt((float)buy * ((float)discountValue / 100f));
				ui.Picture(new Vector2(x + 28, y - 10), gui.discountbar);
				ui.TextLabel(new Rect(x + 28, y - 10, gui.discountbar.width, gui.discountbar.height), Language.Bonus + " +" + num + " GP", 14, "#c3751a_D", TextAnchor.MiddleCenter);
				ui.Picture(new Vector2(x + 22 + gui.discountbar.width, y), gui.masteringTextures[1]);
				ui.TextLabel(new Rect(x + 22 + gui.discountbar.width, y - 1, gui.gui.masteringTextures[1].width, gui.gui.masteringTextures[1].height), MainGUI.Instance.SecondsToStringHHHMMSS(seconds), 9, "#FFFFFF_T", TextAnchor.MiddleCenter);
			}
		}
		else
		{
			ui.TextLabel(new Rect(x - 69, y + 9, Bank[3].width, Bank[3].height), "+" + buy, 16, "#000000_Micra", TextAnchor.MiddleRight);
			ui.TextLabel(new Rect(x - 70, y + 9, Bank[3].width, Bank[3].height), "+" + buy, 16, "#FFFFFF_Micra", TextAnchor.MiddleRight);
		}
		if (ui.Button(new Vector2(x + 188, y + 8), Bank[6], Bank[7], null, (!gold) ? (Language.BankGet + " CR") : (Language.BankGet + " GP"), 15, "#000000").Clicked)
		{
			lastBuy = buy;
			lastBuyGold = gold;
			if (CVars.IsStandaloneRealm)
			{
				Main.AddDatabaseRequest<CWSABuyRequest>(new object[2] { gold, packageNumber });
			}
			else if (CVars.realm == "vk" || CVars.realm == "omega" || CVars.realm == "local" || CVars.realm == "release" || CVars.realm == "kg" || CVars.realm == "fr")
			{
			}
			else if (CVars.realm == "fb")
			{
			}
			else if (CVars.realm == "ag" || CVars.realm == "mc")
			{
			}
			else if (CVars.realm == "ok")
			{
			}
			else
			{
			}
			Console.print("Buy " + buy + ((!gold) ? "CR" : "GP") + " for " + price + "votes");
		}
	}

	private static byte ToByte(float f)
	{
		f = Mathf.Clamp01(f);
		return (byte)(f * 255f);
	}

	private void UpdateStandaloneBalanceButton(int x, int y)
	{
		ui.Picture(new Vector2(x + 50, y + 3), Bank[3]);
		float num = ((!_updateBalanceTimer.IsStarted) ? 1f : (_updateBalanceTimer.Time / 5f));
		Color color = new Color(1f, num, num);
		string textColor = $"#{ToByte(color.r):X2}{ToByte(color.g):X2}{ToByte(color.b):X2}";
		if (ui.Button(new Vector2(x + 94, y), Bank[6], Bank[7], null, Language.CWSAUpdateBalance, 15, textColor).Clicked && (!_updateBalanceTimer.IsStarted || _updateBalanceTimer.Time > 5f))
		{
			_updateBalanceTimer.Start();
			Main.AddDatabaseRequest<CWSAUpdateBalanceRequest>(new object[0]);
		}
	}

	private void BuySpButton(int x, int y)
	{
		int buySPPrice = Globals.I.buySPPrice;
		Int sp_available = Main.UserInfo.sp_available;
		ui.Picture(new Vector2(x, y), Bank[5]);
		ui.Picture(new Vector2(x + 143, y + 24), Bank[2]);
		ui.Picture(new Vector2(x + 50, y + 24), Bank[9]);
		ui.TextLabel(new Rect(372f, 60f, 294f, 41f), Language.BankSPTitle, 15, "#ffffff", TextAnchor.UpperCenter);
		ui.TextLabel(new Rect(x + 30, y - 2, 60f, Bank[3].height), Language.BankAvaliable + ":", 14, "#FFFFFF", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(x + 100, y - 2, 90f, Bank[3].height), Language.BankCostCAPS + " 1 SP", 14, "#FFFFFF", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(x + 70, y + 25, 71f, Bank[3].height), buySPPrice.ToString(), 30, (!(Main.UserInfo.GP >= buySPPrice)) ? "#FF0000" : "#FFFFFF", TextAnchor.MiddleRight);
		ui.TextLabel(new Rect(x, y + 25, 50f, Bank[3].height), sp_available.ToString(), 30, (!(sp_available > 0)) ? "#FF0000" : "#FFFFFF", TextAnchor.MiddleRight);
		if (Main.UserInfo.GP >= buySPPrice && sp_available > 0 && ui.Button(new Vector2(x + 188, y + 24), Bank[6], Bank[7], null, Language.BankGet + " SP", 15, "#000000").Clicked)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.BankBuySP, string.Empty, PopupState.buySP, isError: false, Closable: true, string.Empty, string.Empty));
		}
	}

	private void BuyMpButton(int x, int y)
	{
		Texture2D texture2D = Bank[5];
		Texture2D picture = MainGUI.Instance.masteringTextures[0];
		Texture2D picture2 = Bank[2];
		ui.TextLabel(new Rect(x, y - ((!CVars.IsVanilla) ? 28 : 46), texture2D.width, 30f), Language.BankMPTitle, 15, "#ffffff", TextAnchor.LowerCenter);
		ui.Picture(new Vector2(x, y), texture2D);
		ui.Picture(new Vector2(x + 20, y + 5), picture);
		ui.Picture(new Vector2(x + 143, y + 24), picture2);
		ui.TextLabel(new Rect(x + 100, y - 2, 90f, Bank[3].height), Language.BankCostCAPS + " 1 MP", 14, "#FFFFFF", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(x + 70, y + 25, 71f, Bank[3].height), Globals.I.MpCost.ToString(), 30, (!(Main.UserInfo.GP >= Globals.I.MpCost)) ? "#FF0000" : "#FFFFFF", TextAnchor.MiddleRight);
		UiState.enabled = Main.UserInfo.GP >= Globals.I.MpCost;
		if (ui.Button(new Vector2(x + 188, y + 24), Bank[6], Bank[7], null, Language.BankGet + " MP", 15, "#000000").Clicked)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.BankMPTitle, string.Empty, PopupState.buyMp, isError: false, Closable: true, string.Empty, string.Empty));
		}
		UiState.enabled = true;
	}

	private void DrawHints()
	{
		ui.color = new Color(1f, 1f, 1f, (!(visibility < 0.3f)) ? 0.3f : visibility);
		ui.DrawTexture(new Rect(35f, 70f, 311f, 40f), MainGUI.Instance.black);
		if (CVars.IsVanilla)
		{
			ui.DrawTexture(new Rect(365f, 70f, 311f, 40f), MainGUI.Instance.black);
		}
		else
		{
			ui.DrawTexture(new Rect(365f, 60f, 311f, 20f), MainGUI.Instance.black);
			ui.DrawTexture(new Rect(365f, 161f, 311f, 20f), MainGUI.Instance.black);
			ui.DrawTexture(new Rect(365f, 259f, 311f, 20f), MainGUI.Instance.black);
		}
		ui.color = new Color(1f, 1f, 1f, visibility);
		if (CVars.IsVanilla)
		{
			BuyMpButton(365, 120);
			return;
		}
		BuySpButton(365, 85);
		BuyMpButton(365, 183);
	}

	private void FbBuy()
	{
		int multiplierCr = Main.UserInfo.CurrencyInfo.MultiplierCr;
		int multiplierGp = Main.UserInfo.CurrencyInfo.MultiplierGp;
		CurrencyInfo currencyInfo = Main.UserInfo.CurrencyInfo;
		ui.TextLabel(new Rect(35f, 70f, 310f, 41f), Language.BankFBTitle0, 15, "#ffffff", TextAnchor.UpperCenter);
		ui.TextLabel(new Rect(372f, 258f, 300f, 41f), Language.BankCRTitle, 15, "#ffffff", TextAnchor.UpperCenter);
		BuyButton(35, 440, (int)currencyInfo.PricesGp[0], (int)(currencyInfo.AmounGp[0] * (float)multiplierGp), Language.BankFor + FBPrice(currencyInfo.PricesGp[0]), string.Empty);
		BuyButton(35, 360, (int)currencyInfo.PricesGp[1], (int)(currencyInfo.AmounGp[1] * (float)multiplierGp), Language.BankFor + FBPrice(currencyInfo.PricesGp[1]), string.Empty);
		BuyButton(35, 280, (int)currencyInfo.PricesGp[2], (int)(currencyInfo.AmounGp[2] * (float)multiplierGp), Language.BankFor + FBPrice(currencyInfo.PricesGp[2]), string.Empty);
		BuyButton(35, 200, (int)currencyInfo.PricesGp[3], (int)(currencyInfo.AmounGp[3] * (float)multiplierGp), Language.BankFor + FBPrice(currencyInfo.PricesGp[3]), string.Empty);
		BuyButton(35, 120, (int)currencyInfo.PricesGp[4], (int)(currencyInfo.AmounGp[4] * (float)multiplierGp), Language.BankFor + FBPrice(currencyInfo.PricesGp[4]), string.Empty);
		BuyButton(365, 440, (int)currencyInfo.PricesCr[0], (int)(currencyInfo.AmounCr[0] * (float)multiplierCr), Language.BankFor + FBPrice(currencyInfo.PricesCr[0]), string.Empty, gold: false);
		BuyButton(365, 360, (int)currencyInfo.PricesCr[2], (int)(currencyInfo.AmounCr[2] * (float)multiplierCr), Language.BankFor + FBPrice(currencyInfo.PricesCr[2]), string.Empty, gold: false);
		BuyButton(365, 280, (int)currencyInfo.PricesCr[3], (int)(currencyInfo.AmounCr[3] * (float)multiplierCr), Language.BankFor + FBPrice(currencyInfo.PricesCr[3]), string.Empty, gold: false);
	}

	private void Buy(string realm)
	{
		string text = Language.BankFor + " ";
		string bankCurrency = Language.BankCurrency;
		string text2;
		string content;
		string content2;
		switch (realm)
		{
		case "ok":
			text2 = Language.BankCurOK;
			content = Language.BankOKTitle0;
			content2 = Language.BankCRTitle;
			break;
		case "mailru":
			text2 = Language.BankCurMailru;
			content = Language.BankMailruTitle0;
			content2 = Language.BankCRTitle;
			break;
		case "kg":
			text2 = "KREDS";
			content = Language.BankVKTitle0;
			content2 = Language.BankCRTitle;
			break;
		case "fr":
			text2 = "FRIENDSTER COINS";
			content = Language.BankFRTitle0;
			content2 = Language.BankCRTitle;
			break;
		case "ag":
			text2 = "$";
			content = Language.BankFBTitle0;
			content2 = Language.BankCRTitle;
			break;
		case "mc":
			text2 = "$";
			content = Language.BankFBTitle0;
			content2 = Language.BankCRTitle;
			break;
		case "yg":
			text2 = "$";
			content = Language.BankFBTitle0;
			content2 = Language.BankCRTitle;
			break;
		case "standalone":
			text2 = Language.CurrentLanguage switch
			{
				ELanguage.EN => "$", 
				ELanguage.RU => "РУБ.", 
				_ => "$", 
			};
			content = (content2 = string.Empty);
			break;
		default:
			text2 = Language.BankVote_golosov;
			content = Language.BankVKTitle0;
			content2 = Language.BankCRTitle;
			break;
		}
		if (realm == "standalone")
		{
			UpdateStandaloneBalanceButton(34, 70);
		}
		else
		{
			ui.TextLabel(new Rect(34f, 70f, 310f, 41f), content, 15, "#ffffff", TextAnchor.UpperCenter);
			ui.TextLabel(new Rect(372f, 258f, 294f, 41f), content2, 15, "#ffffff", TextAnchor.UpperCenter);
		}
		if (CVars.IsStandaloneRealm)
		{
			CVars.RealCurrencyMultiple = 0f;
		}
		int num = 440;
		Dictionary<int, float> dictionary = ((!CVars.IsStandaloneRealm) ? _gpDict : (Language.CurrentLanguage switch
		{
			ELanguage.EN => _gpDict2ndLang, 
			ELanguage.RU => _gpDict, 
			_ => _gpDict2ndLang, 
		}));
		int num2 = 0;
		foreach (KeyValuePair<int, float> item in dictionary)
		{
			if (realm == "release")
			{
				text2 = ((!(item.Value < 5f)) ? Language.BankVote_golosov : Language.BankVote_golosa);
			}
			string priceStr = ((!(CVars.RealCurrencyMultiple > 0f)) ? (text + item.Value + " " + text2) : (text + item.Value + " " + text2 + " (~" + (item.Value * CVars.RealCurrencyMultiple).ToString("F0") + " " + bankCurrency + ")"));
			int packageNumber = num2 + 1;
			BuyButton(35, num, item.Value, item.Key, priceStr, string.Empty, gold: true, packageNumber);
			num2++;
			num -= 80;
		}
		num = 440;
		num2 = 0;
		Dictionary<int, float> dictionary2 = ((!CVars.IsStandaloneRealm) ? _crDict : (Language.CurrentLanguage switch
		{
			ELanguage.EN => _crDict2ndLang, 
			ELanguage.RU => _crDict, 
			_ => _crDict2ndLang, 
		}));
		foreach (KeyValuePair<int, float> item2 in dictionary2)
		{
			if (realm == "release")
			{
				text2 = ((!(item2.Value < 5f)) ? Language.BankVote_golosov : Language.BankVote_golosa);
			}
			string priceStr = ((!(CVars.RealCurrencyMultiple > 0f)) ? (text + item2.Value + " " + text2) : (text + item2.Value + " " + text2 + " (~" + (item2.Value * CVars.RealCurrencyMultiple).ToString("F0") + " " + bankCurrency + ")"));
			if (num2 != 2 || CVars.IsStandaloneRealm)
			{
				BuyButton(365, num, item2.Value, item2.Key, priceStr, string.Empty, gold: false, num2 + 1);
				num -= 80;
			}
			num2++;
		}
	}

	private string FBPrice(float price)
	{
		string text = Main.UserInfo.CurrencyInfo.CurrencySymbol;
		bool flag = Main.UserInfo.CurrencyInfo.PrefixSymbol;
		if (text == string.Empty)
		{
			text = Main.UserInfo.CurrencyInfo.CurrencyName;
			flag = false;
		}
		return " " + ((!flag) ? string.Empty : text) + price.ToString("F0") + " " + (flag ? string.Empty : (" " + text));
	}

	[Obfuscation(Exclude = true)]
	private void ShowBankGUI(object obj)
	{
		Show(0.5f, 0f);
		_bankState = PremiumState.BUY;
	}

	[Obfuscation(Exclude = true)]
	private void HideBankGUI(object obj)
	{
		Hide();
	}

	public override void MainInitialize()
	{
		isRendering = true;
		base.MainInitialize();
		_carrierGui = gui.GetComponent<CarrierGUI>();
	}

	public override void Register()
	{
		EventFactory.Register("ShowBankGUI", this);
		EventFactory.Register("HideBankGUI", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (!_initPrices)
		{
			InitPrices(Globals.I.Bank);
			if (CVars.IsStandaloneRealm)
			{
				InitPrices(Globals.I.Bank2ndLang, secondLang: true);
			}
		}
		ui.color = new Color(1f, 1f, 1f, visibility);
		ui.BeginGroup(Rect, windowID != gui.FocusedWindow);
		ui.Picture(new Vector2(50f, 40f), gui.games_bg);
		ui.BeginGroup(new Rect(50f, 40f, gui.games_bg.width, gui.games_bg.height));
		if (ui.Button(new Vector2(608f, 23f), gui.server_window[3], gui.server_window[4], null, string.Empty).Clicked)
		{
			Hide();
		}
		ui.Picture(new Vector2(293f, 27f), Bank[4]);
		Texture2D idle = gui.server_window[14];
		Texture2D over = gui.server_window[15];
		Texture2D selected = gui.server_window[16];
		if (_bankState == PremiumState.BUY)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(24f, 23f), idle, over, selected, Language.BankTransaction, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(24f, 23f), idle, over, selected, Language.BankTransaction, 15, "#FFFFFF").Clicked)
		{
			_bankState = PremiumState.BUY;
		}
		if (_bankState == PremiumState.HISTORY)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(113f, 23f), idle, over, selected, Language.BankHistory, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(113f, 23f), idle, over, selected, Language.BankHistory, 15, "#FFFFFF").Clicked)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.BankTransactions, Language.BankTransactionsLoading, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
			HtmlLayer.Request("?action=get_transactions&user_id=" + Main.UserInfo.userID, LoadTransactionsFinished, null, string.Empty, string.Empty);
			Console.print("TransactionLoad", Color.magenta);
		}
		if (_bankState == PremiumState.SERVICES)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(201f, 23f), idle, over, selected, Language.BankServices, 15, "#FFFFFF");
		}
		else if (!ui.Button(new Vector2(201f, 23f), gui.server_window[20], gui.server_window[20], gui.server_window[20], Language.BankServices, 15, "#FFFFFF").Clicked)
		{
		}
		if (_bankState == PremiumState.BUY)
		{
			DrawHints();
			switch (CVars.realm)
			{
			case "fb":
				FbBuy();
				break;
			default:
				Buy(CVars.realm);
				break;
			}
		}
		if (_bankState == PremiumState.HISTORY)
		{
			ui.Picture(new Vector2(22f, 56f), _carrierGui.top_bg);
			ui.TextLabel(new Rect(243f, 57f, 200f, 28f), Language.BankOperationHistory, 16, "#FFFFFF", TextAnchor.UpperCenter);
			ui.Picture(new Vector2(663f, 101f), gui.server_window[10]);
			ui.TextButton(new Rect(17f, 80f, 70f, 25f), "№", 18, "#9d9d9d", "#FFFFFF");
			ui.TextButton(new Rect(140f, 80f, 90f, 25f), Language.BankQuantity, 18, "#9d9d9d", "#FFFFFF");
			ui.TextButton(new Rect(204f, 80f, 90f, 25f), Language.BankValuta, 18, "#9d9d9d", "#FFFFFF");
			ui.TextButton(new Rect(429f, 80f, 100f, 25f), Language.BankComment, 18, "#9d9d9d", "#FFFFFF", TextAnchor.MiddleRight);
			ui.TextButton(new Rect(518f, 80f, 70f, 25f), Language.BankDate, 18, "#9d9d9d", "#FFFFFF");
			int num = Main.Transactions.Length * 40;
			if (_scrollPos.y > (float)num)
			{
				_scrollPos.y = num;
			}
			_scrollPos = ui.BeginScrollView(new Rect(23f, 105f, 657f, 405f), _scrollPos, new Rect(0f, 0f, 200f, num));
			for (int i = 0; i < Main.Transactions.Length; i++)
			{
				ui.HoverPicture(new Vector2(0f, 40 * i), _carrierGui.ratingRecord[0], _carrierGui.ratingRecord[1]);
				ui.TextLabel(new Rect(-13f, 40 * i + 6, 80f, 28f), i + 1, 20, "#FFFFFF", TextAnchor.MiddleCenter);
				Texture2D picture = gui.crIcon;
				if (Main.Transactions[i].currency == 2 || Main.Transactions[i].currency == 0)
				{
					picture = gui.gldIcon;
				}
				if (Main.Transactions[i].currency == 3)
				{
					picture = gui.masteringTextures[6];
				}
				ui.Picture(new Vector2(213f, 40 * i + ((Main.Transactions[i].currency != 3) ? 7 : 13)), picture);
				ui.Picture(new Vector2(60f, 40 * i + 2), (Main.Transactions[i].currency != 2) ? Bank[8] : Bank[3]);
				ui.TextLabel(new Rect(8f, 40 * i + 6, 200f, 28f), Main.Transactions[i].amount, 17, "#000000_Micra", TextAnchor.UpperRight);
				ui.TextLabel(new Rect(7f, 40 * i + 6, 200f, 28f), Main.Transactions[i].amount, 17, "#FFFFFF_Micra", TextAnchor.UpperRight);
				ui.TextLabel(new Rect(246f, 40 * i + 5, 256f, 28f), SpanishText.BankComment(Main.Transactions[i].comment), 19, "#FFFFFF", TextAnchor.UpperRight);
				ui.TextLabel(new Rect(433f, 40 * i + 5, 200f, 28f), Main.Transactions[i].date, 19, "#FFFFFF", TextAnchor.UpperRight);
			}
			ui.EndScrollView();
		}
		if (_bankState == PremiumState.SERVICES)
		{
			ui.Picture(new Vector2(22f, 56f), _carrierGui.top_bg);
			ui.TextLabel(new Rect(243f, 57f, 200f, 28f), "УСЛУГИ", 16, "#FFFFFF", TextAnchor.UpperCenter);
			ui.Picture(new Vector2(663f, 101f), gui.server_window[10]);
			ui.TextButton(new Rect(17f, 80f, 70f, 25f), "Кол-во", 18, "#9d9d9d", "#FFFFFF");
			ui.TextButton(new Rect(140f, 80f, 90f, 25f), "Услуга", 18, "#9d9d9d", "#FFFFFF");
			int num2 = Main.Transactions.Length * 40;
			if (_scrollPos.y > (float)num2)
			{
				_scrollPos.y = num2;
			}
			_scrollPos = ui.BeginScrollView(new Rect(23f, 105f, 657f, 405f), _scrollPos, new Rect(0f, 0f, 200f, num2));
			ui.HoverPicture(new Vector2(0f, 0f), _carrierGui.ratingRecord[0], _carrierGui.ratingRecord[1]);
			ui.TextLabel(new Rect(-13f, 6f, 80f, 28f), "∞", 20, "#FFFFFF", TextAnchor.MiddleCenter);
			ui.TextLabel(new Rect(302f, 5f, 200f, 28f), "Сброс аккаунта", 19);
			ui.EndScrollView();
		}
		ui.EndGroup();
		ui.EndGroup();
	}

	private void InitPrices(Dictionary<string, object> bank, bool secondLang = false)
	{
		if (bank.TryGetValue("1", out var value))
		{
			Dictionary<int, float> dictionary = ((!secondLang) ? (_crDict = new Dictionary<int, float>()) : (_crDict2ndLang = new Dictionary<int, float>()));
			foreach (KeyValuePair<string, object> item in (Dictionary<string, object>)value)
			{
				dictionary.Add(int.Parse(item.Key), float.Parse(item.Value.ToString()));
			}
		}
		if (!bank.TryGetValue("2", out var value2))
		{
			return;
		}
		Dictionary<int, float> dictionary2 = ((!secondLang) ? (_gpDict = new Dictionary<int, float>()) : (_gpDict2ndLang = new Dictionary<int, float>()));
		foreach (KeyValuePair<string, object> item2 in (Dictionary<string, object>)value2)
		{
			dictionary2.Add(int.Parse(item2.Key), float.Parse(item2.Value.ToString()));
		}
	}
}
