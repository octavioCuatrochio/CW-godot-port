using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class TDSSpawn : AbstractSpawnState
{
	private SpecHint hint = new TDSHint();

	private SpecHint waitRound = new WaitRound();

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (Peer.ClientGame.MatchState == MatchState.match_result || Peer.ClientGame.MatchState == MatchState.round_ended || Peer.ClientGame.MatchState == MatchState.round_pre_ended)
		{
			waitRound.Draw(ui);
		}
		else if (SpectactorGUI.I.fSpawnTimer - HtmlLayer.serverUtc <= 0)
		{
			hint.Draw(ui);
		}
	}

	public override void OnConnected()
	{
		SpectactorGUI.I.teamChoosing = true;
	}

	public override void OnUpdate()
	{
		if (Peer.ClientGame.MatchState != MatchState.match_result && Peer.ClientGame.MatchState != MatchState.round_pre_ended)
		{
			if (!MainGUI.Instance.Visible && !Forms.chatLock && (SpectactorGUI.I.changeTeamCount > 0 || Peer.ClientGame.MatchState == MatchState.alone) && CW.Port.GameInput.GetKeyDown(Main.UserInfo.settings.binds.teamChoose))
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
