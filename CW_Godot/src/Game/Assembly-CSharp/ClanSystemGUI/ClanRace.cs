using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanRace : AbstractClanPage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private bool _dataRequest;

	private float refreshTimer;

	private int _topType;

	public override void OnStart()
	{
	}

	private void GenerateList()
	{
		ClanSystemWindow.I.Lists.RaceList.Clear();
		for (int i = 0; i < Main.UserInfo.clanData.clanShortInfoList.Length; i++)
		{
			ClanSystemWindow.I.Lists.RaceList.Add(new ClanRaceBar(Main.UserInfo.clanData.clanShortInfoList[i]));
		}
		ClanSystemWindow.I.Lists.RaceList.Sort();
	}

	public void DrawAt(int topType)
	{
		string text = Search();
		if (_topType != topType)
		{
			_dataRequest = false;
			_topType = topType;
		}
		if (!_dataRequest || !string.IsNullOrEmpty(text))
		{
			_dataRequest = true;
			Main.AddDatabaseRequestCallBack<ListRace>(GenerateList, () =>
			{
			}, new object[2] { text, topType });
		}
		int num = 87;
		if (Globals.I.ongoingRace != 0)
		{
			ui.Label(new Rect(27f, num, 100f, 25f), Language.ClansRaceAttention, ClanSystemWindow.I.Styles.styleRedLabel);
			ui.Label(new Rect(90f, num, 200f, 25f), Language.ClansRaceHint, ClanSystemWindow.I.Styles.styleWhiteLabel14);
			ui.Label(new Rect(520f, num, 100f, 25f), Language.ClansRaceEnding, ClanSystemWindow.I.Styles.styleRedLabel);
			ui.Label(new Rect(580f, num, 200f, 25f), " " + Globals.I.raceEnds, ClanSystemWindow.I.Styles.styleWhiteLabel14);
		}
		else
		{
			ui.Label(new Rect(27f, num, 200f, 25f), Language.ClansRaceHint1, ClanSystemWindow.I.Styles.styleWhiteLabel14);
		}
		ui.DrawTexture(new Rect(25f, 110f, 660f, 25f), ClanSystemWindow.I.Textures.narrowStripe);
		ui.Label(new Rect(65f, 110f, 100f, 25f), Language.CarrPlace, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(130f, 110f, 100f, 25f), Language.CarrTAG, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(165f, 110f, 100f, 25f), Language.CarrName, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(348f, 110f, 100f, 25f), Language.ClansLead, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(445f, 110f, 100f, 25f), (SpanishText.Active ? "Miembros" : Language.CarrPlayers), ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(text: CVars.race_points switch
		{
			0 => Language.ClansRaceExp, 
			1 => Language.ClansRaceKills, 
			_ => Language.ClansRaceExp, 
		}, position: new Rect(510f, 110f, 150f, 25f), style: ClanSystemWindow.I.Styles.styleGrayLabel);
		if (refreshTimer < (CW.Port.GameTime.realtimeSinceStartup) && ui.Button(new Rect(653f, 112f, 28f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleJoinRefreshBtn))
		{
			refreshTimer = (CW.Port.GameTime.realtimeSinceStartup) + 5f;
			_dataRequest = false;
		}
		ui.DrawTexture(new Rect(658f, 114f, ClanSystemWindow.I.Textures.refreshIcon.width, ClanSystemWindow.I.Textures.refreshIcon.height), ClanSystemWindow.I.Textures.refreshIcon);
		ClanSystemWindow.I.Lists.RaceList.Draw(ui);
	}

	public override void OnUpdate()
	{
	}
}
