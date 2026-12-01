using System;
using ClanSystemGUI;
using LeagueSystem;
using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class GatheringBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private PlayerJsonData _data;

	private EntityNetPlayer _player;

	private Texture2D _red;

	private Texture2D _green;

	private Texture2D _classIcon;

	private Texture2D _levelIcon;

	private Timer _timer;

	public float Width => 386f;

	public float Height => 47f;

	public GatheringBar(PlayerJsonData data, EntityNetPlayer player = null)
	{
		_timer = new Timer();
		_timer.Start();
		_data = data;
		_player = player;
		_red = LeagueWindow.I.Textures.OnlineSpot[1];
		_green = LeagueWindow.I.Textures.OnlineSpot[0];
		int.TryParse(_data.player_class, out var result);
		if (result > 0)
		{
			_classIcon = ClanSystemWindow.I.Textures.statsClass[result - 1];
		}
		_levelIcon = MainGUI.Instance.rank_icon[_data.level];
	}

	public int CompareTo(object obj)
	{
		return 0;
	}

	private void FindPlayer()
	{
		if (!Peer.ClientGame)
		{
			return;
		}
		_timer.Start();
		foreach (EntityNetPlayer allPlayer in Peer.ClientGame.AllPlayers)
		{
			if (allPlayer.playerInfo.userID.ToString() == _data.uid)
			{
				_player = allPlayer;
			}
		}
	}

	public void DrawAt(float x, float y, int index)
	{
		if (_timer.Time > 0.5f && _player == null)
		{
			FindPlayer();
		}
		DrawBar(x - 20f, y);
	}

	private void DrawBar(float x, float y)
	{
		ui.DrawTexture(new Rect(x, y, Width, Height), LeagueWindow.I.Textures.DarkGray);
		LeagueWindow.I.Styles.WhiteLabel16.alignment = TextAnchor.MiddleCenter;
		if (_player == null)
		{
			ui.DrawTexture(new Rect(x + 30f, 5f + y, _red.width, _red.height), _red);
		}
		else if ((int)_player.playerInfo.userID != (int)Main.UserInfo.userID && _player.IsSpectactor && _player.playerInfo.loading < 100)
		{
			ui.Label(new Rect(x + 30f, y + 5f, _green.width, 14f), Helpers.ColoredText(_player.playerInfo.loading + "%", "#e10000"), LeagueWindow.I.Styles.WhiteLabel14);
		}
		else
		{
			ui.DrawTexture(new Rect(x + 30f, 5f + y, _green.width, _green.height), _green);
		}
		ui.Label(new Rect(x + 232f, 24f + y, 0f, 0f), _data.lp.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 275f, 24f + y, 0f, 0f), _data.wins.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 305f, 24f + y, 0f, 0f), _data.loss.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x + 335f, 24f + y, 0f, 0f), _data.leav.ToString(), LeagueWindow.I.Styles.WhiteLabel16);
		LeagueWindow.I.Styles.WhiteLabel16.alignment = TextAnchor.MiddleLeft;
		LeagueHelpers.DrawRank(x + 31f, y + 26f, _data.lp, 1f);
		DrawPlayerInfo(x, y);
	}

	public void DrawPlayerInfo(float x, float y)
	{
		float num = 0f;
		ui.DrawTexture(new Rect(x + 55f, y + 5f, _levelIcon.width, _levelIcon.height), _levelIcon);
		if ((bool)_classIcon)
		{
			ui.DrawTexture(new Rect(x + 80f, y - 1f, _classIcon.width, _classIcon.height), _classIcon);
			num += (float)(50 + _levelIcon.width + _classIcon.width);
		}
		else
		{
			num += (float)(50 + _levelIcon.width + 10);
		}
		LeagueWindow.I.Styles.WhiteLabel16.clipping = TextClipping.Clip;
		ui.Label(new Rect(x + num, y + 8f, 100f, 16f), Helpers.ColoredTag(_data.tag) + " " + _data.user_name, LeagueWindow.I.Styles.WhiteLabel16);
		LeagueWindow.I.Styles.WhiteLabel16.clipping = TextClipping.Overflow;
		num = 50 + ((!_classIcon) ? 31 : _classIcon.width) + 8;
		LeagueWindow.I.Styles.GrayLabel.clipping = TextClipping.Clip;
		ui.Label(new Rect(x + num, y + 26f, 120f, 14f), _data.first_name + " " + _data.last_name, LeagueWindow.I.Styles.GrayLabel);
		LeagueWindow.I.Styles.GrayLabel.clipping = TextClipping.Overflow;
	}
}
