using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanTabJoin : AbstractClanTab
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public static bool _dataRequest;

	private IClanPage page = new ClanJoin();

	private void GenerateList()
	{
		ClanSystemWindow.I.Lists.ClanList.Clear();
		for (int i = 0; i < Main.UserInfo.clanData.clanShortInfoList.Length; i++)
		{
			ClanSystemWindow.I.Lists.ClanList.Add(new ClanInfoBar(Main.UserInfo.clanData.clanShortInfoList[i]));
		}
		ClanSystemWindow.I.Lists.ClanList.Sort();
	}

	public override void OnDrawButton()
	{
		if (ui.GuiToggle(ClanSystemWindow.I.Tabs.clansTabJoin, ClanSystemWindow.I.controller.SelectedTab == this, Language.ClansJoin, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			ClanSystemWindow.I.controller.SetState(this);
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (!_dataRequest)
		{
			_dataRequest = true;
			Main.AddDatabaseRequestCallBack<ListClan>(GenerateList, () =>
			{
			}, new object[0]);
		}
		page.Draw(ui);
	}
}
