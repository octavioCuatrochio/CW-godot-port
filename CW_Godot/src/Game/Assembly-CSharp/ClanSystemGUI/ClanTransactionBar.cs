using System;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanTransactionBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private ClanTransactionData transactionData = new ClanTransactionData();

	public float barHeight => ClanSystemWindow.I.Textures.statsBack.height;

	public float barWidth => ClanSystemWindow.I.Textures.statsBack.width;

	public float Width => barWidth;

	public float Height => barHeight;

	public ClanTransactionBar()
	{
	}

	public ClanTransactionBar(ClanTransactionData data)
	{
		transactionData = data;
	}

	public int CompareTo(object obj)
	{
		return 0;
	}

	private void PayerInfo(float x, float y)
	{
		ui.Label(new Rect(x, y, 200f, 20f), transactionData.Nickname, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.Label(new Rect(x, y + 18f, 200f, 20f), transactionData.Firstname + " " + transactionData.Lastname, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
	}

	public void DrawBar(float x = 0f, float y = 0f, int index = 0, bool isGP = true)
	{
		ui.DrawTexture(new Rect(x, y, ClanSystemWindow.I.Textures.statsBack.width, ClanSystemWindow.I.Textures.statsBack.height), ClanSystemWindow.I.Textures.statsBack);
		ui.Label(new Rect(x + 20f, y + 10f, 30f, 20f), (index + 1).ToString(), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		if (transactionData.Currency == 2)
		{
			ui.DrawTexture(new Rect(x + 70f, y + 3f, ClanSystemWindow.I.Textures.historyGlow[0].width, ClanSystemWindow.I.Textures.historyGlow[0].height), ClanSystemWindow.I.Textures.historyGlow[0]);
			ui.DrawTexture(new Rect(x + 230f, y + 9f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		}
		else
		{
			ui.DrawTexture(new Rect(x + 70f, y + 3f, ClanSystemWindow.I.Textures.historyGlow[1].width, ClanSystemWindow.I.Textures.historyGlow[1].height), ClanSystemWindow.I.Textures.historyGlow[1]);
			ui.DrawTexture(new Rect(x + 230f, y + 8f, MainGUI.Instance.crIcon.width, MainGUI.Instance.crIcon.height), MainGUI.Instance.crIcon);
		}
		ui.Label(new Rect(x + 25f, y + 10f, 200f, 20f), Helpers.SeparateNumericString(transactionData.Amount.ToString()), ClanSystemWindow.I.Styles.styleWhiteKoratakiLable);
		PayerInfo(x + 350f, y);
		ui.Label(new Rect(x + 515f, y + 10f, 200f, 20f), transactionData.Date, ClanSystemWindow.I.Styles.styleWhiteLabel16);
	}

	public void DrawAt(float x, float y, int index)
	{
		DrawBar(x, y, index);
	}
}
