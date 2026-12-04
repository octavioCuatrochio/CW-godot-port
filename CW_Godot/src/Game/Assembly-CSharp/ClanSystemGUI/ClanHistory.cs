using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanHistory : AbstractClanPage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private bool requestSended;

	private float refreshTimer;

	private void GenerateList()
	{
		ClanSystemWindow.I.Lists.ClanTransactionList.Clear();
		for (int num = Main.UserInfo.clanData.clanTransactionList.Length - 1; num >= 0; num--)
		{
			ClanSystemWindow.I.Lists.ClanTransactionList.Add(new ClanTransactionBar(Main.UserInfo.clanData.clanTransactionList[num]));
		}
	}

	public override void OnStart()
	{
		requestSended = false;
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (refreshTimer < (CW.Port.GameTime.realtimeSinceStartup) && ui.Button(new Rect(653f, 83f, 28f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleJoinRefreshBtn))
		{
			refreshTimer = (CW.Port.GameTime.realtimeSinceStartup) + 3f;
			requestSended = false;
		}
		ui.DrawTexture(new Rect(658f, 85f, ClanSystemWindow.I.Textures.refreshIcon.width, ClanSystemWindow.I.Textures.refreshIcon.height), ClanSystemWindow.I.Textures.refreshIcon);
		if (!requestSended)
		{
			Main.AddDatabaseRequestCallBack<LoadClanTransaction>(GenerateList, () =>
			{
			}, new object[1] { Main.UserInfo.clanID.ToString() });
			requestSended = true;
		}
		ui.Label(new Rect(180f, 90f, 100f, 20f), Language.BankQuantity, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(255f, 90f, 100f, 20f), Language.BankValuta, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(375f, 90f, 100f, 20f), Language.ClansHistoryWho, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(540f, 90f, 100f, 20f), Language.BankDate, ClanSystemWindow.I.Styles.styleGrayLabel);
		ClanSystemWindow.I.Lists.ClanTransactionList.Draw(ui);
	}

	public override void OnUpdate()
	{
	}
}
