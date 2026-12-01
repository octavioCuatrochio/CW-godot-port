using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class TESpawn : AbstractSpawnState
{
	private SpecHint hint = new TEHint();

	private SpecHint waitSpawn = new WaitRessurect();

	private SpecHint waitRound = new WaitRound();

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
		else
		{
			hint.Draw(ui);
		}
	}

	public override void OnConnected()
	{
		base.OnConnected();
		SpectactorGUI.I.teamChoosing = true;
	}

	public override void OnUpdate()
	{
		bool flag = CW.Port.GameInput.GetKeyDown(KeyCode.Mouse0) || Main.UserInfo.settings.graphics.Autorespawn;
		bool flag2 = SpectactorGUI.I.fSpawnTimer - HtmlLayer.serverUtc < 0;
		ClientNetPlayer localPlayer = Peer.ClientGame.LocalPlayer;
		if (localPlayer.IsDeadOrSpectactor && !SpectactorGUI.I.teamChoosing && flag && flag2)
		{
			if (localPlayer.IsTeamChoosed)
			{
				Spawn();
			}
			else if (ClientLeagueSystem.IsLeagueGame)
			{
				Spawn();
				SpectactorGUI.I.teamChoosing = false;
				SpectactorGUI.I.HideTeamChoose(0.5f);
			}
		}
		if (Peer.ClientGame.MatchState != MatchState.match_result && Peer.ClientGame.MatchState != MatchState.round_pre_ended)
		{
			if (!Peer.ClientGame.IsFull && !MainGUI.Instance.Visible && !Forms.chatLock && SpectactorGUI.I.changeTeamCount > 0 && CW.Port.GameInput.GetKeyDown(Main.UserInfo.settings.binds.teamChoose))
			{
				SpectactorGUI.I.teamChoosing = !SpectactorGUI.I.teamChoosing;
				if (SpectactorGUI.I.teamChoosing)
				{
					SpectactorGUI.I.ShowTeamChoose(0.5f);
				}
				else
				{
					SpectactorGUI.I.HideTeamChoose(0.5f);
				}
			}
		}
		else
		{
			SpectactorGUI.I.teamChoosing = false;
		}
	}
}
