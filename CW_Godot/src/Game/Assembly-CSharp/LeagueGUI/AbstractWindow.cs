using CW.Port;
using CW.UI;

namespace LeagueGUI;

public abstract class AbstractWindow : IWindow
{
	protected Rect rect;

	public virtual void SetRect(Rect rect)
	{
		this.rect = rect;
	}

	public virtual void OnDrawWindow()
	{
	}

	public virtual void OnStart()
	{
	}

	public virtual void Draw(CW.UI.UiDraw ui)
	{
	}

	public virtual void OnUpdate()
	{
	}

	public virtual void OnReadyGame()
	{
	}

	public virtual void OnJoinGame()
	{
	}

	public virtual void OnCancelGame()
	{
	}

	public virtual void OnWaitingPlayers()
	{
	}

	public virtual void OnMapLoading()
	{
	}

	public virtual void OnMatchStarting()
	{
	}
}
