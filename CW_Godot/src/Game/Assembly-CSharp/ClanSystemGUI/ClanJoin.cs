using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanJoin : AbstractClanPage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Rect JoinLabelWhite = new Rect(35f, 55f, 200f, 25f);

	private Rect JoinLabelBlue = new Rect(155f, 55f, 100f, 25f);

	private float refreshTimer;

	private Texture2D _idleResetRequestsButton;

	private Texture2D _overResetRequestsButton;

	private Texture2D _selectedResetRequestsButton;

	private bool _texturesInited;

	public override void OnStart()
	{
	}

	private void InitTextures()
	{
		MainHelpGUI component = MainGUI.Instance.GetComponent<MainHelpGUI>();
		_idleResetRequestsButton = component.tab_buttons[0];
		_overResetRequestsButton = component.tab_buttons[1];
		_selectedResetRequestsButton = component.tab_buttons[2];
		_texturesInited = true;
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (!_texturesInited)
		{
			InitTextures();
		}
		ui.DrawTexture(new Rect(543f, 70f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		ui.Label(JoinLabelWhite, Language.ClansRequestLeft, ClanSystemWindow.I.Styles.styleWhiteLabel14);
		ui.Label(JoinLabelBlue, Main.UserInfo.ClanRequestsLeft + "/" + Main.UserInfo.TotalClanRequests, ClanSystemWindow.I.Styles.styleJoinBlue);
		ui.DrawTexture(new Rect(25f, 81f, 660f, 25f), ClanSystemWindow.I.Textures.narrowStripe);
		if (refreshTimer < (CW.Port.GameTime.realtimeSinceStartup) && ui.Button(new Rect(653f, 83f, 28f, 23f), string.Empty, ClanSystemWindow.I.Styles.styleJoinRefreshBtn))
		{
			refreshTimer = (CW.Port.GameTime.realtimeSinceStartup) + 5f;
			ClanTabJoin._dataRequest = false;
		}
		ui.DrawTexture(new Rect(658f, 85f, ClanSystemWindow.I.Textures.refreshIcon.width, ClanSystemWindow.I.Textures.refreshIcon.height), ClanSystemWindow.I.Textures.refreshIcon);
		if (ui.Button(scale: new Vector2(1f, 1.22f), pos: new Vector2(564f, 77f), idle: _idleResetRequestsButton, over: _overResetRequestsButton, selected: _selectedResetRequestsButton, text: string.Empty).Clicked)
		{
			Main.AddDatabaseRequestCallBack<WithdrawAllClanRequests>(() =>
			{
				(ClanSystemWindow.I.Lists.ClanList as ClanList).WithdrawAllRequests();
			}, () =>
			{
			}, new object[0]);
		}
		ui.Label(new Rect(563f, 76f, _idleResetRequestsButton.width, _idleResetRequestsButton.height), Language.ClansWithdraw, ClanSystemWindow.I.Styles.styleBlackLabel);
		ui.Label(new Rect(563f, 86f, _idleResetRequestsButton.width, _idleResetRequestsButton.height), Language.ClansManagmentDiscard2, ClanSystemWindow.I.Styles.styleBlackLabel);
		ui.Label(new Rect(35f, 81f, 100f, 25f), Language.CarrPlace, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(100f, 81f, 100f, 25f), Language.CarrTAG, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(135f, 81f, 100f, 25f), Language.CarrName, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(348f, 81f, 100f, 25f), Language.ClansLead, ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(445f, 81f, 100f, 25f), (SpanishText.Active ? "Miembros" : Language.CarrPlayers), ClanSystemWindow.I.Styles.styleGrayLabel);
		ui.Label(new Rect(510f, 81f, 150f, 25f), (SpanishText.Active ? "Puntos" : Language.CarrEXP), ClanSystemWindow.I.Styles.styleGrayLabel);
		ClanSystemWindow.I.Lists.ClanList.Draw(ui);
	}

	public override void OnUpdate()
	{
	}
}
