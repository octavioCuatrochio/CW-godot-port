namespace SpectatorGUInamespace;

internal class CamSpectator
{
	private Spectate state;

	public Spectate spectatePlans;

	public Spectate spectatePlayer;

	private bool _enabled;

	public bool Enabled => _enabled && state != null;

	public Spectate CurrentState => state;

	public CamSpectator()
	{
		spectatePlans = new SpectatePlans(this);
		spectatePlayer = new SpectatePlayer(this);
	}

	public void SetState(Spectate state)
	{
		if (this.state != null)
		{
			this.state.Disable();
		}
		this.state = state;
		this.state.Enable();
	}

	public void Enable()
	{
		if (state != null)
		{
			state.Enable();
		}
		_enabled = true;
	}

	public void Disable()
	{
		if (state != null)
		{
			state.Disable();
		}
		_enabled = false;
	}

	public void next()
	{
		if (state != null)
		{
			state.next();
		}
	}

	public void OnConnected()
	{
		spectatePlans.OnConnected();
		spectatePlayer.OnConnected();
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (state != null && !MainGUI.Instance.Visible && Peer.ClientGame.MatchState != MatchState.match_result && SpectactorGUI.I.fSpawnTimer - HtmlLayer.serverUtc <= 0)
		{
			state.Draw(ui);
		}
	}
}
