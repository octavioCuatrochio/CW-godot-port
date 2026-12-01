namespace SpectatorGUInamespace;

internal class SpawnContoller
{
	private SpawnState currentState;

	public SpawnState dmSpawn = new DMSpawn();

	public SpawnState teSpawn = new TESpawn();

	public SpawnState tcSpawn = new TCSpawn();

	public SpawnState tdsSpawn = new TDSSpawn();

	public SpawnState noSpawn = new NoSpawn();

	public void Draw(CW.UI.UiDraw ui)
	{
		if (currentState != null && !MainGUI.Instance.Visible)
		{
			currentState.Draw(ui);
		}
	}

	public void OnUpdate()
	{
		if (currentState != null && !MainGUI.Instance.Visible)
		{
			currentState.OnUpdate();
		}
	}

	public void OnConnected()
	{
		if (Main.IsDeathMatch)
		{
			SetState(dmSpawn);
		}
		if (Main.IsTeamElimination)
		{
			SetState(teSpawn);
		}
		if (Main.IsTacticalConquest)
		{
			SetState(tcSpawn);
		}
		if (Main.IsTargetDesignation)
		{
			SetState(tdsSpawn);
		}
		if (currentState != null)
		{
			currentState.OnConnected();
		}
	}

	public void Spawn()
	{
		if (currentState != null)
		{
			currentState.Spawn();
		}
	}

	public void SetState(SpawnState state)
	{
		currentState = state;
	}
}
