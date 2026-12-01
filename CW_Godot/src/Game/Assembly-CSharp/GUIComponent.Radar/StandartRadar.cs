using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace GUIComponent.Radar;

internal class StandartRadar : IRadar
{
	/// the native draw target (CW.UI.UiDraw.Current) for helpers drawing outside Draw
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Radar _radar = new Radar();

	private Texture2D _mapTexture;

	public Texture2D Background;

	public Texture2D[] hostileClassIcons;

	public Texture2D[] friendlyClassIcons;

	public List<EntityNetPlayer> players;

	public List<ClientEntity> entites;

	private int entitiesIndex;

	private bool showPlayerClassIcon;

	public Texture2D MapTexture
	{
		get
		{
			return _mapTexture;
		}
		set
		{
			if (value != null)
			{
				_mapTexture = value;
				_radar.RadarSize.x = _mapTexture.width;
				_radar.RadarSize.y = _mapTexture.height;
			}
		}
	}

	public Vector2 RadarPos
	{
		get
		{
			return _radar.RadarPos;
		}
		set
		{
			_radar.RadarPos = value;
		}
	}

	public Vector2 RadarSize
	{
		get
		{
			return _radar.RadarSize;
		}
		set
		{
			_radar.RadarSize = value;
		}
	}

	public Vector3 MapSize
	{
		get
		{
			return _radar.MapSize;
		}
		set
		{
			_radar.MapSize = value;
		}
	}

	public Vector3 LowerRight
	{
		get
		{
			return _radar.LowerRight;
		}
		set
		{
			_radar.UpperLeft = value;
		}
	}

	public Vector3 UpperLeft
	{
		get
		{
			return _radar.UpperLeft;
		}
		set
		{
			_radar.UpperLeft = value;
		}
	}

	public void OnConnected()
	{
		showPlayerClassIcon = Main.UserInfo.skillUnlocked(Skills.analyze3);
	}

	public void DrawMapTexture()
	{
		if (_mapTexture != null)
		{
			if (Background != null)
			{
				float num = (float)Godot.Mathf.Abs(_mapTexture.width - Background.width) / 2f;
				ui.DrawTexture(new Rect(RadarPos.x - num, RadarPos.y - num / 2f, Background.width, Background.height), Background, ScaleMode.ScaleToFit, alphaBlend: true);
			}
			ui.DrawTexture(new Rect(RadarPos.x, RadarPos.y, _mapTexture.width, _mapTexture.height), _mapTexture, ScaleMode.ScaleToFit, alphaBlend: true);
		}
	}

	public void DrawPoint(Vector3 pos, Texture2D icon)
	{
		_radar.DrawPoint(pos, icon);
	}

	public void DrawRotatePoint(Vector3 pos, float rotation, Texture2D icon)
	{
		_radar.DrawRotatePoint(pos, rotation, icon);
	}

	public virtual void DrawAllPlayers(Texture2D icon)
	{
		if (players == null)
		{
			return;
		}
		foreach (EntityNetPlayer player in players)
		{
			if (!player.isPlayer && player.IsAlive)
			{
				_radar.DrawRotatePoint(player.Position, player.Euler.y, icon);
			}
		}
	}

	public virtual void DrawLocalPlayer(Texture2D icon)
	{
		_radar.DrawRotatePoint(Peer.ClientGame.LocalPlayer.Position, Peer.ClientGame.LocalPlayer.Euler.y, icon);
	}

	public virtual void DrawAllTeammate(Texture2D icon)
	{
		if (players == null)
		{
			return;
		}
		foreach (EntityNetPlayer player in players)
		{
			if (!player.isPlayer && player.IsBear == Peer.ClientGame.LocalPlayer.IsBear && player.IsAlive)
			{
				_radar.DrawRotatePoint(player.Position, player.Euler.y, icon);
			}
		}
	}

	public virtual void DrawPlayerList(Dictionary<EntityNetPlayer, float> hotspot, Texture2D icon)
	{
		foreach (KeyValuePair<EntityNetPlayer, float> item in hotspot)
		{
			if (item.Key != null && item.Key.IsAlive && item.Value > CW.Port.GameTime.time)
			{
				_radar.DrawRotatePoint(item.Key.Position, item.Key.Euler.y, icon);
			}
		}
	}

	public void DrawAt(Texture2D enemyIcon, Texture2D allyicon)
	{
		PlayerType playerType = Peer.ClientGame.LocalPlayer.playerInfo.playerType;
		EntityNetPlayer entity = Peer.ClientGame.LocalPlayer.Entity;
		float time = CW.Port.GameTime.time;
		ClientEntity clientEntity = null;
		if (playerType == PlayerType.spectactor)
		{
			return;
		}
		EntityNetPlayer entityNetPlayer = null;
		if (entites.Count > entitiesIndex)
		{
			clientEntity = entites[entitiesIndex];
		}
		for (int i = 0; i < players.Count; i++)
		{
			entityNetPlayer = players[i];
			if (entityNetPlayer.playerInfo.playerType == PlayerType.spectactor || !entityNetPlayer.IsAlive || !(entityNetPlayer != entity))
			{
				continue;
			}
			if (Main.IsTeamGame && entityNetPlayer.PlayerTransform != null)
			{
				if (entityNetPlayer.playerInfo.playerType == playerType)
				{
					_radar.DrawRotatePoint(entityNetPlayer.PlayerTransform.position, entityNetPlayer.Euler.y, allyicon);
					continue;
				}
				if ((entityNetPlayer.lastFireTime > time && Vector3.Distance(entityNetPlayer.Position, entity.Position) < 15f) || entityNetPlayer.lastSonarTime > time)
				{
					if (showPlayerClassIcon && entityNetPlayer.playerInfo.playerClass != PlayerClass.none)
					{
						DrawPoint(entityNetPlayer.PlayerTransform.position, hostileClassIcons[(int)entityNetPlayer.playerInfo.playerClass]);
					}
					else
					{
						DrawPoint(entityNetPlayer.PlayerTransform.position, enemyIcon);
					}
				}
				if (clientEntity != null && clientEntity.EntityType == EntityType.sonar && Vector3.Distance(clientEntity.state.pos, entityNetPlayer.Position) < 20f && entityNetPlayer.lastSonarTime + 1f < CW.Port.GameTime.time)
				{
					entityNetPlayer.lastSonarTime = CW.Port.GameTime.time + 1f;
				}
				continue;
			}
			if ((entityNetPlayer.lastFireTime > time && Vector3.Distance(entityNetPlayer.Position, entity.Position) < 15f) || entityNetPlayer.lastSonarTime > time)
			{
				if (showPlayerClassIcon && entityNetPlayer.playerInfo.playerClass != PlayerClass.none)
				{
					DrawPoint(entityNetPlayer.PlayerTransform.position, hostileClassIcons[(int)entityNetPlayer.playerInfo.playerClass]);
				}
				else
				{
					DrawPoint(entityNetPlayer.PlayerTransform.position, enemyIcon);
				}
			}
			if (clientEntity != null && clientEntity.EntityType == EntityType.sonar && Vector3.Distance(clientEntity.state.pos, entityNetPlayer.Position) < 20f && entityNetPlayer.lastSonarTime + 1f < CW.Port.GameTime.time)
			{
				entityNetPlayer.lastSonarTime = CW.Port.GameTime.time + 1f;
			}
		}
		ui.matrix = Matrix4x4.TRS(Vector2.zero, Quaternion.identity, Vector3.one);
		entitiesIndex++;
		if (entitiesIndex > entites.Count)
		{
			entitiesIndex = 0;
		}
	}
}
