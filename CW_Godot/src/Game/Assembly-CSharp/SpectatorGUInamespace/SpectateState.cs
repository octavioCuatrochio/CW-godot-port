namespace SpectatorGUInamespace;

public abstract class SpectateState : Spectate
{
	public virtual void next()
	{
	}

	public virtual void OnConnected()
	{
	}

	public virtual void Enable()
	{
	}

	public virtual void Disable()
	{
	}

	public virtual void Draw(CW.UI.UiDraw ui)
	{
	}
}
