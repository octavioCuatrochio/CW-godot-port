using LeagueSystem;
using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class PlayerGatheringFrame : AbstractFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private GatheringTable usecTable = new GatheringTable();

	private GatheringTable bearTable = new GatheringTable();

	private int _playersLoaded;

	private int _playersTotal;

	private Timer _timer;

	private Rect playerGatheringFrameRect => new Rect((float)(CW.Port.Display.width - 800) * 0.5f, (float)(CW.Port.Display.height - 600) * 0.5f + 180f, 800f, 600f);

	public override void OnStart()
	{
		ClientLeagueSystem.SetMatchDataEvent += GenerateTable;
		GenerateTable();
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (Peer.ClientGame != null)
		{
			_playersTotal = ClientLeagueSystem.ListWaitingPlayers.Count;
			if (_timer.Time > 1f)
			{
				_playersLoaded = 0;
				foreach (EntityNetPlayer allPlayer in Peer.ClientGame.AllPlayers)
				{
					if (allPlayer.playerInfo.loading >= 100 || !allPlayer.IsSpectactor)
					{
						_playersLoaded++;
					}
				}
				_timer.Start();
			}
		}
		ui.GuiBeginGroup(playerGatheringFrameRect);
		ui.DrawTexture(LeagueWindow.I.Rects.GatheringRects[0], LeagueWindow.I.Textures.LightGray);
		if (_playersTotal == _playersLoaded && _playersTotal != 0)
		{
			ui.DrawTexture(LeagueWindow.I.Rects.GatheringRects[1], LeagueWindow.I.Textures.Green);
		}
		else
		{
			ui.DrawTexture(LeagueWindow.I.Rects.GatheringRects[1], LeagueWindow.I.Textures.Gray);
		}
		ui.DrawTexture(LeagueWindow.I.Rects.GatheringRects[2], LeagueWindow.I.Textures.LightGray);
		ui.DrawTexture(LeagueWindow.I.Rects.GatheringRects[3], LeagueWindow.I.Textures.Gray);
		ui.DrawTexture(LeagueWindow.I.Rects.GatheringRects[4], LeagueWindow.I.Textures.Gray);
		ui.DrawTexture(LeagueWindow.I.Rects.TeamIconTextureRects[0], LeagueWindow.I.Textures.TeamIcon[0]);
		ui.DrawTexture(LeagueWindow.I.Rects.TeamIconTextureRects[1], LeagueWindow.I.Textures.TeamIcon[1]);
		ui.Label(LeagueWindow.I.Rects.TeamLabelRects[0], "BEAR", LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(LeagueWindow.I.Rects.TeamLabelRects[1], "USEC", LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(LeagueWindow.I.Rects.PlayerCountRect, _playersLoaded + " / " + _playersTotal, LeagueWindow.I.Styles.WhiteLabel16);
		usecTable.Draw(ui);
		LeagueWindow.I.Lists.GatheringUsecList.Draw(ui);
		ui.GuiBeginGroup(new Rect(400f, 0f, 400f, 420f));
		bearTable.Draw(ui);
		LeagueWindow.I.Lists.GatheringBearList.Draw(ui);
		ui.GuiEndGroup();
		ui.GuiEndGroup();
	}

	public void GenerateTable()
	{
		LeagueWindow.I.Lists.GatheringUsecList.Clear();
		LeagueWindow.I.Lists.GatheringBearList.Clear();
		foreach (PlayerJsonData listWaitingPlayer in ClientLeagueSystem.ListWaitingPlayers)
		{
			if (listWaitingPlayer.status == PlayerStatus.connected)
			{
				if (listWaitingPlayer.team == 1)
				{
					LeagueWindow.I.Lists.GatheringBearList.Add(new GatheringBar(listWaitingPlayer));
				}
				if (listWaitingPlayer.team == 2)
				{
					LeagueWindow.I.Lists.GatheringUsecList.Add(new GatheringBar(listWaitingPlayer));
				}
			}
		}
		_timer = new Timer();
		_timer.Start();
	}
}
