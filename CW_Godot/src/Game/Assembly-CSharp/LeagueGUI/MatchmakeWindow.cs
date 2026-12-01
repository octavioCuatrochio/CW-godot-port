using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class MatchmakeWindow : AbstractWindow
{
	private int _waitTime = 16;

	private CountdownSound _countdownSound = new CountdownSound();

	private readonly SearchFrame _searchFrame = new SearchFrame();

	private readonly IFrame _adFrame = new AdvertisingFrame();

	private readonly IFrame _gatheringFrame = new PlayerGatheringFrame();

	private IFrame _currentFrame;

	private void SetFrame(IFrame frame)
	{
		_currentFrame = frame;
		_currentFrame.OnStart();
	}

	public override void OnStart()
	{
		_searchFrame.OnStart();
		_adFrame.OnStart();
		_gatheringFrame.OnStart();
		Awake();
	}

	public void Awake()
	{
		SetFrame(_adFrame);
		_searchFrame.SetFrame(_searchFrame.SearchingFrame);
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		_currentFrame.Draw(ui);
		_searchFrame.Draw(ui);
		if (_searchFrame.GetFrame() == _searchFrame.ReadyFrame && !SearchFrame.Accepted)
		{
			SearchFrame.Accepted = true;
		}
	}

	public override void OnUpdate()
	{
	}

	public override void OnReadyGame()
	{
		CW.Port.Log.Info(" - >>> OnReadyGame ");
		_searchFrame.SetFrame(_searchFrame.ReadyFrame);
	}

	public override void OnMapLoading()
	{
		CW.Port.Log.Info(" - >>> MapLoading ");
		_searchFrame.SetFrame(_searchFrame.MapLoadingFrame);
	}

	public override void OnWaitingPlayers()
	{
		CW.Port.Log.Info(" - >>> _gatheringFrame ");
		SetFrame(_gatheringFrame);
		_searchFrame.SetFrame(_searchFrame.PlayersWaitingFrame);
	}

	public override void OnMatchStarting()
	{
		CW.Port.Log.Info(" - >>> _matchStartFrame ");
		_searchFrame.SetFrame(_searchFrame.MatchStartFrame);
	}

	public override void OnCancelGame()
	{
		base.OnCancelGame();
		LeagueWindow.I.Reset();
	}
}
