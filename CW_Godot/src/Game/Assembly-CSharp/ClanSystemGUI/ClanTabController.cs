using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanTabController
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private IClanTab _currentTab;

	public IClanTab TabInfo;

	public IClanTab TabCreate;

	public IClanTab TabJoin;

	public IClanTab TabWars;

	public IClanTab TabManagment;

	public IClanTab TabLeveling;

	public IClanTab TabWars_Race;

	public IClanTab TabWars_Wars;

	public IClanTab SelectedTab => _currentTab;

	public ClanTabController()
	{
		TabInfo = new ClanTabInfo();
		TabCreate = new ClanTabCreate();
		TabJoin = new ClanTabJoin();
		TabWars = new ClanTabWars();
		TabManagment = new ClanTabManagment();
		TabLeveling = new ClanTabLeveling();
		_currentTab = TabInfo;
	}

	public void OnStart()
	{
	}

	public void SetState(IClanTab state)
	{
		_currentTab = state;
	}

	public IClanTab GetState()
	{
		return _currentTab;
	}

	public void OnUpdate()
	{
		if (_currentTab != null)
		{
			_currentTab.OnUpdate();
		}
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.DrawTexture(new Rect(25f, 55f, 660f, 25f), ClanSystemWindow.I.Textures.narrowStripe);
		if (_currentTab != null)
		{
			_currentTab.Draw(ui);
		}
		TabInfo.OnDrawButton();
		if (Main.UserInfo.clanID == 0)
		{
			TabJoin.OnDrawButton();
			TabCreate.OnDrawButton();
		}
		else
		{
			TabManagment.OnDrawButton();
			TabLeveling.OnDrawButton();
		}
		TabWars.OnDrawButton();
	}
}
