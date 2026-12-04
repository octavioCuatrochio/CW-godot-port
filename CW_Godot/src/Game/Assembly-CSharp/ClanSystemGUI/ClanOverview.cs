using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanOverview : AbstractClanPage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private bool refresh;

	private float reupdateTimer;

	private void GenerateList()
	{
		ClanSystemWindow.I.Lists.ClanList.Clear();
		for (int i = 0; i < Main.UserInfo.clanData.clanShortInfoList.Length; i++)
		{
			ClanSystemWindow.I.Lists.ClanList.Add(new ClanInfoBar(Main.UserInfo.clanData.clanShortInfoList[i]));
		}
		ClanSystemWindow.I.Lists.ClanList.Sort();
	}

	public override void OnStart()
	{
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		string text = Search();
		if (!refresh || !string.IsNullOrEmpty(text))
		{
			refresh = true;
			Main.AddDatabaseRequestCallBack<ListClan>(GenerateList, () =>
			{
			}, new object[1] { text });
		}
		ui.DrawTexture(new Rect(25f, 81f, 660f, 25f), ClanSystemWindow.I.Textures.narrowStripe);
		if (reupdateTimer < (CW.Port.GameTime.realtimeSinceStartup) && ui.Button(new Rect(653f, 83f, 28f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleJoinRefreshBtn))
		{
			reupdateTimer = (CW.Port.GameTime.realtimeSinceStartup) + 5f;
			refresh = false;
		}
		ui.DrawTexture(new Rect(658f, 85f, ClanSystemWindow.I.Textures.refreshIcon.width, ClanSystemWindow.I.Textures.refreshIcon.height), ClanSystemWindow.I.Textures.refreshIcon);
		ui.Label(new Rect(65f, 81f, 100f, 25f), Language.CarrPlace, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(130f, 81f, 100f, 25f), Language.CarrTAG, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(165f, 81f, 100f, 25f), Language.CarrName, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(348f, 81f, 100f, 25f), Language.ClansLead, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(445f, 81f, 100f, 25f), (SpanishText.Active ? "Miembros" : Language.CarrPlayers), ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(510f, 81f, 150f, 25f), (SpanishText.Active ? "Puntos" : Language.CarrEXP), ClanSystemWindow.I.Styles.styleGrayLabel);
		ClanSystemWindow.I.Lists.ClanList.Draw(ui);
	}

	public override void OnUpdate()
	{
	}
}
