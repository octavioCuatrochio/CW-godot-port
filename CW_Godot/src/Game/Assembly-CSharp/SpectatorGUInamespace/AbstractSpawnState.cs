namespace SpectatorGUInamespace;

public abstract class AbstractSpawnState : SpawnState
{
	public virtual void Draw(CW.UI.UiDraw ui)
	{
	}

	public virtual void OnUpdate()
	{
	}

	public virtual void OnConnected()
	{
	}

	public virtual void Spawn()
	{
		if (!((TabGUI)Forms.Get(typeof(TabGUI))).Visible)
		{
			Peer.ClientGame.LocalPlayer.ChooseAmmunition();
			Peer.ClientGame.LocalPlayer.Spawn();
		}
	}
}
