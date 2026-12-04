using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class DMSpawn : AbstractSpawnState
{
	private SpecHint hint = new DMHint();

	private SpecHint waitSpawn = new WaitRessurect();

	private SpecHint waitRound = new WaitRound();

	public override void Spawn()
	{
		if (!Peer.ClientGame.LocalPlayer.IsDeadOrSpectactor)
		{
			return;
		}
		if (Peer.ClientGame.IsFull)
		{
			if (Peer.ClientGame.LocalPlayer.IsTeamChoosed)
			{
				base.Spawn();
			}
			return;
		}
		if (!Peer.ClientGame.LocalPlayer.IsTeamChoosed)
		{
			if (Random.value > 0.5f)
			{
				Peer.ClientGame.LocalPlayer.ChooseTeam(PlayerType.bear);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.ChooseTeam(PlayerType.usec);
			}
		}
		base.Spawn();
	}

	public override void OnUpdate()
	{
		if (SpectactorGUI.I.GameplayTutorShowed)
		{
			bool flag = SpectactorGUI.I.fSpawnTimer - HtmlLayer.serverUtc < 0;
			float timeFirstSpawn = SpectactorGUI.I.timeFirstSpawn;
			if ((CW.Port.GameInput.GetKeyDown(KeyCode.Mouse0) || (!Peer.ClientGame.LocalPlayer.IsSpectactor && Main.UserInfo.settings.graphics.Autorespawn)) && Main.IsDeadOrSpectactor && flag && SingletoneForm<Loader>.Instance.IsGameLoadedAndClicked && timeFirstSpawn > 0f && timeFirstSpawn < (CW.Port.GameTime.realtimeSinceStartup))
			{
				Spawn();
			}
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (Peer.ClientGame.MatchState == MatchState.match_result || Peer.ClientGame.MatchState == MatchState.round_ended || Peer.ClientGame.MatchState == MatchState.round_pre_ended)
		{
			waitRound.Draw(ui);
		}
		else if (SpectactorGUI.I.fSpawnTimer - HtmlLayer.serverUtc > 0)
		{
			if (Peer.ClientGame.LocalPlayer.IsTeamChoosed)
			{
				waitSpawn.Draw(ui);
			}
		}
		else if (SpectactorGUI.I.GameplayTutorShowed)
		{
			hint.Draw(ui);
		}
	}

	public override void OnConnected()
	{
		SpectactorGUI.I.teamChoosing = false;
	}
}
