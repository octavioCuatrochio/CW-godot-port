using System;
using System.Collections.Generic;
using System.Reflection;
using GUIComponent.Radar;
using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

[AddComponentMenu("Scripts/GUI/Radar")]
internal class RadarGUI : Form, CW.UI.INativeDraw
{
	/// the native draw target (CW.UI.UiDraw.Current) for helpers drawing outside Draw
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private List<EntityNetPlayer> allplayers;

	private List<ClientEntity> entites;

	private static RadarGUI I;

	private TacticalPoint[] tacticalPoints;

	public UiStyle EntityInfoLabel;

	public Texture2D background;

	public Texture2D topliner;

	public Texture2D player;

	public Texture2D team;

	public Texture2D enemy;

	public Texture2D radarMark;

	public Texture2D radarCircle;

	public Texture2D radarTick;

	public Texture2D mortarStrike;

	public Texture2D sonar;

	public Texture2D placement;

	public Texture2D grenade;

	public Texture2D smallHPIcon;

	public Texture2D[] friendlyClassIcons;

	public Texture2D[] hostileClassIcons;

	public AnimationCurve tickScale;

	public AnimationCurve tickAlpha;

	public AudioClip beep;

	public Texture2D armorIcon;

	public Texture2D hostileIcon;

	public Texture2D hit_circle;

	public Texture2D hotspot;

	public AnimationCurve hotspotScale;

	public AnimationCurve hotspotAlpha;

	public Texture2D[] vipIcons;

	public Texture2D[] radioIcon;

	public Texture2D[] tcPointIcons;

	public Texture2D[] tcSlotIcons;

	public Texture2D[] tcPointIconsScreen;

	public Texture2D hc_topBar;

	public AnimationCurve VipIconCurve = new AnimationCurve();

	protected eTimer blinkTimer = new eTimer();

	protected bool isBlink;

	private bool canShowSupport;

	private bool enableNewRadar;

	private Keyframe[] tickScaleKeys;

	private Keyframe[] tickAlphaKeys;

	private TabGUI tabGUI;

	private KillsGUI killsGUI;

	private Color lastColorPlayerDistance;

	private float lastPlayerDisctance;

	private bool changedAlphaPlayerDistance;

	private Float alphaPlayerDistance = new Float(0f);

	private float tmpval;

	private List<EnemyRadarPosition> enemies = new List<EnemyRadarPosition>();

	private List<EnemyRadarPosition> hits = new List<EnemyRadarPosition>();

	private List<HotspotRadarState> hotspots = new List<HotspotRadarState>();

	private Texture2D level;

	private float scale = 1f;

	private Vector3 UpperLeft = Vector3.zero;

	private Vector3 LowerRight = Vector3.zero;

	private int entitiesIndex;

	private bool showPlayerClassIcon;

	private Vector2 mapPos = new Vector2(20f, 13f);

	private Matrix4x4 lastMatrix = default;

	public Vector3 _mapSize = default;

	private Vector3 RadarSize = new Vector2(100f, 100f);

	private StandartRadar radar = new StandartRadar();

	[Obfuscation(Exclude = true)]
	public void AddEnemy(object obj)
	{
	}

	[Obfuscation(Exclude = true)]
	public void AddHit(object obj)
	{
		if (Main.IsAlive)
		{
			int num = (int)obj;
			if (num != (int)Peer.ClientGame.LocalPlayer.ID)
			{
				hits.Add(new EnemyRadarPosition(num));
			}
		}
	}

	[Obfuscation(Exclude = true)]
	public void Beep(object obj)
	{
		Audio.Play(beep);
	}

	[Obfuscation(Exclude = true)]
	public void AddHotspot(object obj)
	{
		if (!Main.IsAlive)
		{
			return;
		}
		object[] args = (object[])obj;
		ObscuredInt obscuredInt = (ObscuredInt)Crypt.ResolveVariable(args, 0, 0);
		float distance = (float)Crypt.ResolveVariable(args, 0f, 1);
		for (int i = 0; i < hotspots.Count; i++)
		{
			if ((int)hotspots[i].Enemy.ID == (int)obscuredInt)
			{
				return;
			}
		}
		hotspots.Add(new HotspotRadarState(obscuredInt, distance));
	}

	/// REWRITE 4.1b-2: Unity's map test (x grows from UpperLeft to LowerRight, z the other way) in Unity space; the
	/// world and the corner points are in Godot space (x mirrored)
	private bool OnMap(Vector3 pos)
	{
		Vector3 p = CW.Port.UnitySpace.Point(pos), ul = CW.Port.UnitySpace.Point(UpperLeft), lr = CW.Port.UnitySpace.Point(LowerRight);
		return !(p.x > lr.x) && !(p.z < lr.z) && !(p.x < ul.x) && !(p.z > ul.z);
	}

	private void RadarPoint(RadarEntityType type, Vector3 pos, float rot, PlayerClass playerClass = PlayerClass.none, bool hostile = false)
	{
		Vector3 vector = UpperLeft - LowerRight;
		vector.x = Godot.Mathf.Abs(vector.x);
		vector.y = Godot.Mathf.Abs(vector.y);
		vector.z = Godot.Mathf.Abs(vector.z);
		ui.BeginGroup(new Rect(18f, 12f, level.width, level.height));
		Vector2 vector2 = new Vector2(Godot.Mathf.Abs(UpperLeft.x - pos.x) / vector.x * (float)level.width, Godot.Mathf.Abs(UpperLeft.z - pos.z) / vector.z * (float)level.height);
		ui.color = new Color(1f, 1f, 1f, Mathf.Min(Main.UserInfo.settings.radarAlpha, 1f));
		switch (type)
		{
		case RadarEntityType.Player:
			ui.RotateGUI(rot, vector2);
			ui.PictureScreenSpace(vector2, player, Vector2.one * scale);
			ui.RotateGUI(0f, Vector2.zero);
			break;
		case RadarEntityType.Team:
			ui.RotateGUI(rot, vector2);
			ui.PictureScreenSpace(vector2, team, Vector2.one * scale);
			ui.RotateGUI(0f, Vector2.zero);
			break;
		case RadarEntityType.vip:
			ui.PictureScreenSpace(vector2, vipIcons[hostile ? 1 : 0], Vector2.one * scale);
			break;
		case RadarEntityType.radio:
			ui.color = new Color(1f, 1f, 1f, Mathf.Min(tickAlpha.Evaluate(Utility.Period(tickScaleKeys[tickScaleKeys.Length - 1].value, 2f)) * Main.UserInfo.settings.radarAlpha, 1f));
			ui.PictureScreenSpace(vector2, radioIcon[0], Vector2.one * scale);
			break;
		}
		ui.EndGroup();
	}

	private void MortarStrike(Vector3 pos)
	{
		if (OnMap(pos))
		{
			Vector3 vector = UpperLeft - LowerRight;
			vector.x = Godot.Mathf.Abs(vector.x);
			vector.y = Godot.Mathf.Abs(vector.y);
			vector.z = Godot.Mathf.Abs(vector.z);
			Vector2 vector2 = new Vector2(Godot.Mathf.Abs(UpperLeft.x - pos.x) / vector.x * (float)level.width + 20f, Godot.Mathf.Abs(UpperLeft.z - pos.z) / vector.z * (float)level.height + 19f);
			ui.GuiScaleAroundPivot(Vector2.one * scale, vector2);
			ui.color = new Color(1f, 0.2f, 0.2f, Mathf.Min(Main.UserInfo.settings.radarAlpha, 1f));
			ui.PictureScreenSpace(vector2, mortarStrike, Vector2.one);
			ui.RotateGUI(0f, Vector2.zero);
			ui.BeginGroup(new Rect(18f, 12f, level.width, level.height));
			ui.color = new Color(1f, 0.2f, 0.2f, Mathf.Min(tickAlpha.Evaluate(Utility.Period(tickAlphaKeys[tickAlphaKeys.Length - 1].value, 1f)) * Main.UserInfo.settings.radarAlpha, 1f));
			ui.PictureCentered(vector2 - new Vector2(18f, 12f), radarTick, Vector2.one * scale * tickScale.Evaluate(Utility.Period(tickScaleKeys[tickScaleKeys.Length - 1].value, 1f)));
			ui.EndGroup();
		}
	}

	private void Sonar(Vector3 pos, float time)
	{
		if (OnMap(pos))
		{
			Vector3 vector = UpperLeft - LowerRight;
			vector.x = Godot.Mathf.Abs(vector.x);
			vector.y = Godot.Mathf.Abs(vector.y);
			vector.z = Godot.Mathf.Abs(vector.z);
			Vector2 vector2 = new Vector2(Godot.Mathf.Abs(UpperLeft.x - pos.x) / vector.x * (float)level.width + 20f, Godot.Mathf.Abs(UpperLeft.z - pos.z) / vector.z * (float)level.height + 19f);
			ui.GuiScaleAroundPivot(Vector2.one * scale, vector2);
			ui.color = new Color(0.2f, 1f, 0.2f, Mathf.Min(Main.UserInfo.settings.radarAlpha, 1f));
			ui.PictureScreenSpace(vector2, sonar, Vector2.one);
			ui.color = new Color(1f, 1f, 1f, Mathf.Min(Main.UserInfo.settings.radarAlpha, 1f));
			ui.TextLabel(new Rect(vector2.x - 100f - 2f, vector2.y - 25f + 13f, 200f, 50f), time.ToString("F0"), 16, "#FFFFFF", TextAnchor.MiddleCenter);
			ui.RotateGUI(0f, Vector2.zero);
			ui.BeginGroup(new Rect(18f, 12f, level.width, level.height));
			ui.color = new Color(0.2f, 1f, 0.2f, Mathf.Min(tickAlpha.Evaluate(Utility.Period(tickScaleKeys[tickScaleKeys.Length - 1].value, 1f)) * Main.UserInfo.settings.radarAlpha, 1f));
			ui.PictureCentered(vector2 - new Vector2(18f, 12f), radarTick, Vector2.one * scale * tickScale.Evaluate(Utility.Period(tickScaleKeys[tickScaleKeys.Length - 1].value, 1f)) * 3f);
			ui.EndGroup();
		}
	}

	private void Placement(Vector3 pos)
	{
		if (!OnMap(pos))
		{
			return;
		}
		Vector3 vector = UpperLeft - LowerRight;
		vector.x = Godot.Mathf.Abs(vector.x);
		vector.y = Godot.Mathf.Abs(vector.y);
		vector.z = Godot.Mathf.Abs(vector.z);
		Vector2 vector2 = new Vector2(Godot.Mathf.Abs(UpperLeft.x - pos.x) / vector.x * (float)level.width, Godot.Mathf.Abs(UpperLeft.z - pos.z) / vector.z * (float)level.height);
		ui.color = new Color(1f, 1f, 1f, Mathf.Min(Main.UserInfo.settings.radarAlpha, 1f));
		ui.PictureScreenSpace(vector2 + new Vector2(18f, 12f), placement, Vector2.one * scale);
		vector2 += new Vector2(18f, 12f);
		ui.GuiScaleAroundPivot(Vector2.one * scale, vector2);
		if (Peer.ClientGame.Placement != null)
		{
			string content = EnumNames.PlacementTypeName(Peer.ClientGame.Placement.PointType);
			ui.TextLabel(new Rect(vector2.x - 102f, vector2.y - 38f, 200f, 50f), content, 15, "#FFFFFF_Micra", TextAnchor.MiddleCenter);
			if (Peer.ClientGame.Placement.IsWaitingOrDeplacing && Peer.ClientGame.Placement.ElapsedTime != 0)
			{
				ui.TextLabel(new Rect(vector2.x - 102f, vector2.y - 12f, 200f, 50f), Peer.ClientGame.Placement.ElapsedTime, 16, "#FFFFFF", TextAnchor.MiddleCenter);
			}
		}
		ui.RotateGUI(0f, Vector2.zero);
		ui.BeginGroup(new Rect(18f, 12f, level.width, level.height));
		ui.color = new Color(0.8f, 0.8f, 0.2f, Mathf.Min(tickAlpha.Evaluate(Utility.Period(tickAlphaKeys[tickAlphaKeys.Length - 1].value, 1f)) * Main.UserInfo.settings.radarAlpha, 0.5f));
		ui.PictureCentered(vector2 - new Vector2(18f, 12f), radarTick, Vector2.one * scale * tickScale.Evaluate(Utility.Period(tickScaleKeys[tickScaleKeys.Length - 1].value, 0.5f)));
		ui.EndGroup();
	}

	private void showPlacmentInScreenSpace(Vector3 pos)
	{
		Vector2 vector = gui.WorldToScreen(pos);
		ui.PictureScreenSpace(vector + new Vector2(18f, 12f), placement, Vector2.one * scale);
		vector += new Vector2(18f, 12f);
		ui.GuiScaleAroundPivot(Vector2.one * scale, vector);
		ui.TextLabel(new Rect(vector.x - 100f - 2f, vector.y - 25f - 13f, 200f, 50f), EnumNames.PlacementTypeName(Peer.ClientGame.Placement.PointType), 15, "#FFFFFF_Micra", TextAnchor.MiddleCenter);
		if (Peer.ClientGame.Placement.IsWaitingOrDeplacing && Peer.ClientGame.Placement.ElapsedTime != 0)
		{
			ui.TextFieldint(new Rect(vector.x - 100f - 2f, vector.y - 25f + 13f, 200f, 50f), Peer.ClientGame.Placement.ElapsedTime, 16, "#FFFFFF", TextAnchor.MiddleCenter);
		}
		ui.RotateGUI(0f, Vector2.zero);
		ui.BeginGroup(new Rect(18f, 12f, level.width, level.height));
		ui.color = new Color(0.8f, 0.8f, 0.2f, Mathf.Min(tickAlpha.Evaluate(Utility.Period(tickAlphaKeys[tickAlphaKeys.Length - 1].value, 1f)) * Main.UserInfo.settings.radarAlpha, 0.5f));
		ui.PictureCentered(vector - new Vector2(18f, 12f), radarTick, Vector2.one * scale * tickScale.Evaluate(Utility.Period(tickScaleKeys[tickScaleKeys.Length - 1].value, 0.5f)));
		ui.EndGroup();
	}

	private void GrenadeMark(Vector3 pos)
	{
		if ((pos - Peer.ClientGame.LocalPlayer.Position).magnitude > 5f)
		{
			ui.color = Colors.alpha(Color.white, 1f - Godot.Mathf.Abs(Mathf.Min((pos - Peer.ClientGame.LocalPlayer.Position).magnitude - 5f, 10f) / 10f));
		}
		else
		{
			ui.color = Color.white;
		}
		ui.PictureScreenSpace(gui.WorldToScreen(pos), grenade, Vector2.one);
	}

	private void TacticalPoint(Vector3 pos, Texture2D t, string str)
	{
		if (OnMap(pos))
		{
			Vector3 vector = UpperLeft - LowerRight;
			vector.x = Godot.Mathf.Abs(vector.x);
			vector.y = Godot.Mathf.Abs(vector.y);
			vector.z = Godot.Mathf.Abs(vector.z);
			Vector2 vector2 = new Vector2(Godot.Mathf.Abs(UpperLeft.x - pos.x) / vector.x * (float)level.width, Godot.Mathf.Abs(UpperLeft.z - pos.z) / vector.z * (float)level.height);
			ui.PictureScreenSpace(vector2 + new Vector2(18f, 12f), t, Vector2.one * scale);
			ui.TextLabel(new Rect(vector2.x + 6f, vector2.y - 8f, 20f, 20f), str, 12, "#ffffff", TextAnchor.MiddleCenter);
		}
	}

	public void DrawEntities()
	{
		try
		{
			canShowSupport = false;
			for (int i = 0; i < Peer.ClientGame.AllEntities.Count; i++)
			{
				if (EntityNetPlayer.IsClientPlayer(Peer.ClientGame.AllEntities[i].ID))
				{
					continue;
				}
				if (Peer.ClientGame.AllEntities[i].state.type == EntityType.grenade && Peer.ClientGame.LocalPlayer.SkillUnlocked(Skills.frag_id))
				{
					GrenadeMark(Peer.ClientGame.AllEntities[i].transform.position);
				}
				if (Main.IsTeamGame)
				{
					if ((bool)Peer.ClientGame.Placement && (Peer.ClientGame.Placement.state == PlacementState.waiting_bomber || Peer.ClientGame.Placement.state == PlacementState.deplacing))
					{
						ui.color = new Color(1f, 1f, 1f, Mathf.Min(Main.UserInfo.settings.radarAlpha, 1f));
						if (Peer.HardcoreMode)
						{
							ui.TextLabel(new Rect(3f, 1f, 300f, 50f), Language.RadarBeaconSet, 14, "#000000");
							ui.TextLabel(new Rect(2f, 0f, 300f, 50f), Language.RadarBeaconSet, 14);
						}
						else
						{
							ui.TextLabel(new Rect(3f, 165f, 300f, 50f), Language.RadarBeaconSet, 14, "#000000", TextAnchor.MiddleCenter);
							ui.TextLabel(new Rect(2f, 164f, 300f, 50f), Language.RadarBeaconSet, 14, "#FFFFFF", TextAnchor.MiddleCenter);
						}
						if (!Peer.HardcoreMode && Peer.ClientGame.LocalPlayer.SkillUnlocked(Skills.des3))
						{
							showPlacmentInScreenSpace(Peer.ClientGame.AllEntities[i].transform.position);
						}
					}
					bool flag = (Peer.ClientGame.AllEntities[i].state.type == EntityType.mortar || Peer.ClientGame.AllEntities[i].state.type == EntityType.sonar) && Peer.ClientGame.LocalPlayer.SkillUnlocked(Skills.scan);
					if ((Peer.ClientGame.AllEntities[i].state.isBear ^ Peer.ClientGame.LocalPlayer.IsBear) && !flag)
					{
						continue;
					}
					if (!Peer.HardcoreMode && Peer.ClientGame.AllEntities[i].state.marker && Peer.ClientGame.AllEntities[i].state.type == EntityType.placement && (Peer.ClientGame.AllEntities[i].state.isBear ^ !Main.GameModeInfo.isBearPlacement))
					{
						Placement(Peer.ClientGame.AllEntities[i].transform.position);
					}
				}
				else if (Peer.ClientGame.AllEntities[i].state.playerID != (int)Peer.ClientGame.LocalPlayer.ID && !Peer.ClientGame.LocalPlayer.SkillUnlocked(Skills.scan))
				{
					continue;
				}
				if (Peer.HardcoreMode && (Peer.ClientGame.AllEntities[i].state.type == EntityType.sonar || Peer.ClientGame.AllEntities[i].state.type == EntityType.mortar))
				{
					canShowSupport = true;
				}
				if (Peer.ClientGame.AllEntities[i].state.marker && Peer.ClientGame.AllEntities[i].state.type == EntityType.mortar)
				{
					MortarStrike(Peer.ClientGame.AllEntities[i].transform.position);
				}
				if (Peer.ClientGame.AllEntities[i].state.marker && Peer.ClientGame.AllEntities[i].state.type == EntityType.sonar)
				{
					Sonar(Peer.ClientGame.AllEntities[i].transform.position, Peer.ClientGame.AllEntities[i].state.sonarTime);
				}
			}
		}
		catch (Exception)
		{
			CW.Port.Log.Info("DrawEntities jitted");
		}
	}

	private void DrawRadioScreenSpaceInfo(Vector3 screen, bool friendly)
	{
		if (!SkipIfOptic())
		{
			ui.color = new Color(1f, 1f, 1f, Mathf.Min(tickAlpha.Evaluate(Utility.Period(tickScaleKeys[tickScaleKeys.Length - 1].value, 2f)) * Main.UserInfo.settings.radarAlpha, 1f));
			if (friendly && !Peer.HardcoreMode)
			{
				ui.Picture(new Vector2(screen.x - 50f, (float)CW.Port.Display.height - screen.y - 20f), radioIcon[1]);
			}
			if (friendly && Peer.HardcoreMode)
			{
				ui.Picture(new Vector2(screen.x, (float)CW.Port.Display.height - screen.y - 20f), radioIcon[1]);
			}
		}
	}

	public void DrawVIPScreenspaceInfo(Vector3 screen, bool friendly)
	{
		try
		{
			if (!(screen == Vector3.zero) && !SkipIfOptic())
			{
				Vector2 vector = new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height / 2);
				Vector2 vector2 = new Vector2(screen.x, screen.y);
				float num = (vector - vector2).magnitude / 300f;
				if ((double)num > 0.75)
				{
					num = 0.75f;
				}
				ui.color = Colors.alpha(ui.color, ui.color.a * num);
				if (friendly)
				{
					ui.Picture(new Vector2(screen.x - 12f, (float)CW.Port.Display.height - screen.y + 5f), vipIcons[0]);
				}
				else if (Peer.Info.TestVip)
				{
					Color color = ui.color;
					ui.color = new Color(1f, 1f, 1f, VipIconCurve.Evaluate(CW.Port.GameTime.time) * Main.UserInfo.settings.radarAlpha);
					ui.Picture(new Vector2(screen.x - 15f, (float)CW.Port.Display.height - screen.y - 5f), vipIcons[1]);
					ui.color = color;
				}
				else
				{
					ui.Picture(new Vector2(screen.x - 15f, (float)CW.Port.Display.height - screen.y - 5f), vipIcons[1]);
				}
				ui.color = Colors.alpha(ui.color, Main.UserInfo.settings.radarAlpha);
			}
		}
		catch (Exception)
		{
			CW.Port.Log.Info("DrawVIPScreenspaceInfo jitted");
		}
	}

	public void DrawFriendEntityScreenspaceInfo(EntityNetPlayer player, Vector3 screen, bool friendly, float alpha = 1f)
	{
		if (player == null)
		{
			return;
		}
		if (!friendly)
		{
			CW.Port.Log.Error("he is not a friend!");
		}
		else
		{
			if (SkipIfOptic() || Peer.HardcoreMode)
			{
				return;
			}
			alpha *= Main.UserInfo.settings.radarAlpha;
			if (!Main.IsTeamGame)
			{
				return;
			}
			if (alpha > 0.45f && alpha <= 1f)
			{
				ui.GuiColor = new Color(1f, 1f, 1f, alpha * 0.5f);
				EntityInfoLabel.alignment = TextAnchor.MiddleRight;
				if (player.ClanTag.Length > 1 && player.WidthTag < 0.1f)
				{
					EntityInfoLabel.CalcMinMaxWidth(new UiContent(Helpers.GetTag(player.ClanTag)), out player.WidthTag, out tmpval);
				}
				if (player.WidthTag > 0.1f)
				{
					ui.Label(new Rect(screen.x - player.WidthTag, (float)CW.Port.Display.height - screen.y, player.WidthTag, 14f), Helpers.ColoredTag(player.ClanTag), EntityInfoLabel);
				}
				EntityInfoLabel.alignment = TextAnchor.MiddleLeft;
				if (player.Nick.Length > 1 && player.WidthNick < 0.1f)
				{
					EntityInfoLabel.CalcMinMaxWidth(new UiContent(player.Nick), out player.WidthNick, out tmpval);
				}
				ui.Label(new Rect(screen.x, (float)CW.Port.Display.height - screen.y, player.WidthNick, 14f), player.Nick + " [" + player.Level + "]", EntityInfoLabel);
				ui.DrawTexture(new Rect(screen.x - player.WidthTag - (float)friendlyClassIcons[(int)player.PlayerClass].width, (float)CW.Port.Display.height - screen.y - 10f, 31f, 32f), friendlyClassIcons[(int)player.PlayerClass]);
				if (Main.UserInfo.skillUnlocked(Skills.analyze1))
				{
					ui.Label(new Rect(screen.x + 15f, (float)CW.Port.Display.height - screen.y - 15f, 200f, 14f), player.Health.ToString("F0"), EntityInfoLabel);
					ui.DrawTexture(new Rect(screen.x, (float)CW.Port.Display.height - screen.y - 16f, 14f, 13f), smallHPIcon);
				}
			}
			if (alpha < 0.5f)
			{
				ui.GuiColor = new Color(1f, 1f, 1f, (1f - alpha) * 0.5f);
				ui.DrawTexture(new Rect(screen.x - (float)team.width * 0.5f, (float)CW.Port.Display.height - screen.y - 21f, team.width, team.height), team);
			}
			ui.GuiColor = new Color(1f, 1f, 1f, 1f * Main.UserInfo.settings.radarAlpha);
		}
	}

	public void DrawEnemyEntityScreenspaceInfo(EntityNetPlayer player, Vector3 screen, bool friendly, float alpha = 1f)
	{
		try
		{
			if (friendly || SkipIfOptic() || Peer.HardcoreMode)
			{
				return;
			}
			alpha *= Main.UserInfo.settings.radarAlpha;
			if (!Peer.ClientGame.LocalPlayer.IsTeam(player))
			{
				if (player.showHealth.Visible)
				{
					ui.GuiColor = new Color(1f, 0f, 0f, player.showHealth.visibility);
					ui.Label(new Rect(screen.x + 10f, (float)CW.Port.Display.height - screen.y - 20f, 50f, 14f), player.Health.ToString("F0"), EntityInfoLabel);
					ui.DrawTexture(new Rect(screen.x - (float)smallHPIcon.height * 0.5f, (float)CW.Port.Display.height - screen.y - 20f, smallHPIcon.width, smallHPIcon.height), smallHPIcon);
				}
				if (player.showArmor.Visible)
				{
					ui.GuiColor = new Color(1f, 0f, 0f, alpha * 0.5f * player.showArmor.visibility);
					ui.DrawTexture(new Rect(screen.x - 10f, (float)CW.Port.Display.height - screen.y - 23f, armorIcon.width, armorIcon.height), armorIcon);
				}
				ui.GuiColor = new Color(1f, 1f, 1f, alpha * 0.5f);
				if (IsPlayerMarked(player))
				{
					DrawHostileIcons(player, screen);
				}
				ui.GuiColor = new Color(1f, 1f, 1f, 1f * Main.UserInfo.settings.radarAlpha);
			}
		}
		catch (Exception)
		{
			CW.Port.Log.Info("DrawEnemyEntityScreenspaceInfo jitted");
		}
	}

	public void DrawHostileIcons(EntityNetPlayer playerEntity, Vector3 screen)
	{
		try
		{
			ui.GuiColor = new Color(1f, 1f, 1f, 1f * Main.UserInfo.settings.radarAlpha);
			if (Peer.ClientGame.LocalPlayer.SkillUnlocked(Skills.analyze3) && playerEntity.PlayerClass != PlayerClass.none)
			{
				ui.DrawTexture(new Rect(screen.x - (float)hostileClassIcons[(int)playerEntity.PlayerClass].width * 0.5f, (float)CW.Port.Display.height - screen.y - 15f, hostileClassIcons[0].width, hostileClassIcons[0].height), hostileClassIcons[(int)playerEntity.PlayerClass]);
			}
			else
			{
				ui.DrawTexture(new Rect(screen.x - (float)hostileIcon.width * 0.5f, (float)CW.Port.Display.height - screen.y - 10f, hostileIcon.width, hostileIcon.height), hostileIcon);
			}
		}
		catch (Exception)
		{
		}
	}

	public bool IsPlayerMarked(EntityNetPlayer player)
	{
		try
		{
			float num = Vector3.Distance(player.PlayerTransform.position, Main.LocalPlayer.Entity.PlayerTransform.position);
			bool flag = Peer.HardcoreMode && Main.LocalPlayer.IsVip;
			bool flag2 = Peer.ClientGame.LocalPlayer.SkillUnlocked(Skills.att5) && (Peer.ClientGame.LocalPlayer.SkillUnlocked(Skills.hear3) || !player.Ammo.CurrentWeapon.SS);
			bool flag3 = flag || flag2;
			bool visible = player.showHealth.Visible;
			bool visible2 = player.showArmor.Visible;
			bool flag4 = BIT.AND((int)player.playerInfo.buffs, 4096);
			bool flag5 = ((player.lastFireTime > CW.Port.GameTime.time && player.Ammo.CurrentWeapon.HearRadius > num) || player.lastSonarTime > CW.Port.GameTime.time) && flag3;
			return visible || visible2 || flag4 || flag5;
		}
		catch (Exception)
		{
			return false;
		}
	}

	private void DrawHitCircle(Vector3 pos, int weapon, bool mod)
	{
		Vector3 rel = CW.Port.UnitySpace.Point(pos - Peer.ClientGame.LocalPlayer.Position);   // REWRITE 4.1b-2: the hit direction in Unity space
		Vector2 vector = new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height / 2) + new Vector2(rel.x, rel.z) * 100f;
		Vector2 normalized = (vector - new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height / 2)).normalized;
		Vector3 vector2 = Quaternion.EulerGui(0f, Peer.ClientGame.LocalPlayer.Euler.y, 0f) * new Vector3(normalized.x, 0f, 0f - normalized.y);   // 2D, Unity convention
		normalized.x = vector2.x;
		normalized.y = vector2.z;
		float angle = CVars.test + 45f - Vector2.Angle(normalized, new Vector2(1f, 0f));
		if (normalized.y > 0f)
		{
			angle = CVars.test + 45f + Vector2.Angle(normalized, new Vector2(1f, 0f));
		}
		ui.RotateGUI(angle, new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height / 2));
		ui.Picture(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height / 2 - hit_circle.height), hit_circle, Vector2.one);
		ui.RotateGUI(0f, Vector2.zero);
		if (weapon != 127)
		{
			if (mod)
			{
				ui.PictureScreenSpace(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height / 2) + normalized * 120f, killsGUI.killMethods[weapon], Vector2.one);
			}
			else
			{
				ui.PictureScreenSpace(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height / 2) + normalized * 120f, killsGUI.killMethods[weapon], Vector2.one);
			}
		}
	}

	private bool CanShowSupportInHardcore()
	{
		if (Peer.HardcoreMode)
		{
			return canShowSupport;
		}
		if (!Peer.HardcoreMode)
		{
			return true;
		}
		return false;
	}

	private bool SkipIfOptic()
	{
		if (Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon == null)
		{
			return false;
		}
		return Peer.ClientGame.LocalPlayer.Ammo.IsAim && Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon.Optic;
	}

	private void Blink(TacticalPointState s, ref TacticalPointState lastState, ref float time)
	{
		if (s != lastState && (s == TacticalPointState.bear_captured || s == TacticalPointState.usec_captured))
		{
			time = CW.Port.GameTime.time + 4f;
		}
		if (time > CW.Port.GameTime.time)
		{
			float num = Godot.Mathf.Abs(Godot.Mathf.Sin(CW.Port.GameTime.time * 4f));
			ui.color = Colors.alpha(ui.color, ui.color.a * num);
		}
		lastState = s;
	}

	private void PointToScreenSpace(Vector3 pos, Texture2D t, TacticalPointState s, bool rotate = false)
	{
		if (!(pos.z <= 0f))
		{
			float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
			Vector2 vector = new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height / 2);
			Vector2 vector2 = new Vector2(pos.x, pos.y);
			float num = (vector - vector2).magnitude / 300f;
			if (pos.y > (float)CW.Port.Display.height)
			{
				pos.y = CW.Port.Display.height;
			}
			if (pos.y < 0f)
			{
				pos.y = 0f;
			}
			if (pos.x > (float)CW.Port.Display.width)
			{
				pos.x = CW.Port.Display.width;
			}
			if (pos.x < 0f)
			{
				pos.x = 0f;
			}
			if (num > 1f)
			{
				num = 1f;
			}
			ui.color = Colors.alpha(ui.color, ui.color.a * num);
			if (rotate)
			{
				ui.RotateGUI(angle, new Vector3(pos.x, (float)CW.Port.Display.height - pos.y, pos.z));
			}
			ui.Picture(new Vector2(pos.x - (float)(t.width / 2), (float)CW.Port.Display.height - pos.y - (float)(t.height / 2)), t);
			if (rotate)
			{
				ui.RotateGUI(0f, Vector2.zero);
			}
		}
	}

	private void TextToScreenSpace(Vector3 pos, string str, float a = 1f)
	{
		if (!(pos.z <= 0f))
		{
			int num = 50;
			if (pos.y > (float)CW.Port.Display.height)
			{
				pos.y = CW.Port.Display.height;
			}
			if (pos.y < 0f)
			{
				pos.y = 0f;
			}
			if (pos.x > (float)CW.Port.Display.width)
			{
				pos.x = CW.Port.Display.width;
			}
			if (pos.x < 0f)
			{
				pos.x = 0f;
			}
			if (a < 1f)
			{
				ui.color = Colors.alpha(ui.color, a);
			}
			ui.TextLabel(new Rect(pos.x - (float)(num / 2) - 2f, (float)CW.Port.Display.height - pos.y - (float)(num / 2), num, num), str, 16, "#ffffff", TextAnchor.MiddleCenter);
			if (a < 1f)
			{
				ui.color = Colors.alpha(ui.color, visibility);
			}
		}
	}

	public override void MainInitialize()
	{
		base.MainInitialize();
		tabGUI = gui.GetComponent<TabGUI>();
		killsGUI = gui.GetComponent<KillsGUI>();
		I = this;
	}

	public override void OnConnected()
	{
		Clear();
		if (Main.IsTacticalConquest)
		{
			tacticalPoints = (TacticalPoint[])CW.Port.Object.FindSceneObjectsOfType(typeof(TacticalPoint));
		}
		level = SingletoneForm<LevelSettings>.Instance.radar;
		scale = SingletoneForm<LevelSettings>.Instance.scale;
		UpperLeft = ((UpperLeftPoint)CW.Port.Object.FindObjectOfType(typeof(UpperLeftPoint))).transform.position;
		LowerRight = ((LowerRightPoint)CW.Port.Object.FindObjectOfType(typeof(LowerRightPoint))).transform.position;
		isGameHandler = true;
		isUpdating = true;
		isRendering = true;
		showPlayerClassIcon = Main.UserInfo.skillsInfos[3].Unlocked;
		if (Peer.ClientGame != null)   // null on the dedicated server
		{
			allplayers = Peer.ClientGame.AllPlayers;
			entites = Peer.ClientGame.AllEntities;
		}
		_mapSize = UpperLeft - LowerRight;
	}

	public override void OnDisconnect()
	{
		Clear();
		showPlayerClassIcon = false;
		isGameHandler = false;
		isUpdating = false;
		isRendering = false;
	}

	public override void OnEnable()
	{
		tickScaleKeys = tickScale.keys;
		tickAlphaKeys = tickAlpha.keys;
		base.OnEnable();
	}

	public override void Clear()
	{
		base.Clear();
		enemies.Clear();
		hits.Clear();
		hotspots.Clear();
		level = null;
		scale = 1f;
		UpperLeft = Vector3.zero;
		LowerRight = Vector3.zero;
	}

	public override void Register()
	{
		EventFactory.Register("AddEnemy", this);
		EventFactory.Register("AddHit", this);
		EventFactory.Register("AddHotspot", this);
		EventFactory.Register("Beep", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (false || !Main.IsAlive || Main.UserInfo.settings.graphics.HideInterface)
		{
			return;
		}
		ui.color = new Color(1f, 1f, 1f, Mathf.Min(Main.UserInfo.settings.radarAlpha, 1f));
		if (CanShowSupportInHardcore())
		{
			ui.DrawTexture(new Rect(0f, 0f, background.width, background.height), background);
			ui.DrawTexture(new Rect(mapPos.x, mapPos.y, level.width, level.height), level);
			if (!Peer.HardcoreMode)
			{
				if (!Main.IsTeamGame)
				{
					ui.TextLabel(new Rect(35f, 200f, 100f, 100f), "#", 13, "#b10909_Micra");
					ui.TextLabel(new Rect(-14f, 213f, 100f, 100f), tabGUI.cachedMatchPlace, 12, "#FFFFFF_Micra", TextAnchor.UpperCenter);
					ui.TextLabel(new Rect(71f, 200f, 100f, 100f), "EXP", 10, "#62aeea_Micra");
					ui.TextLabel(new Rect(37f, 213f, 100f, 100f), tabGUI.myExp, 12, "#FFFFFF_Micra", TextAnchor.UpperCenter);
					ui.TextLabel(new Rect(90f, 200f, 100f, 100f), gui.SecondsToStringMS((int)Peer.ClientGame.ElapsedNextEventTime), 10, "#c9c9c9_Micra", TextAnchor.UpperRight);
					string content = ((!ClientLeagueSystem.IsLeagueGame) ? Main.GameModeInfo.matchNeededPoints.ToString() : Main.GameModeInfo.LeagueMatchNeededPoints.ToString());
					ui.TextLabel(new Rect(90f, 215f, 100f, 100f), content, 9, "#FFFFFF_Micra", TextAnchor.UpperRight);
				}
				else
				{
					if (Peer.ClientGame.LocalPlayer.IsBear)
					{
						ui.TextLabel(new Rect(21f, 203f, 100f, 100f), "BEAR", 10, Colors.RadarBlueWeb + "_Micra");
						ui.TextLabel(new Rect(-5f, 214f, 100f, 100f), Peer.ClientGame.BearWinCount, 12, "#FFFFFF_Micra", TextAnchor.UpperCenter);
						ui.TextLabel(new Rect(83f, 203f, 100f, 100f), "USEC", 10, "#ad0505_Micra");
						ui.TextLabel(new Rect(57f, 214f, 100f, 100f), Peer.ClientGame.UsecWinCount, 12, "#FFFFFF_Micra", TextAnchor.UpperCenter);
					}
					else
					{
						ui.TextLabel(new Rect(21f, 203f, 100f, 100f), "USEC", 10, Colors.RadarBlueWeb + "_Micra");
						ui.TextLabel(new Rect(-5f, 214f, 100f, 100f), Peer.ClientGame.UsecWinCount, 12, "#FFFFFF_Micra", TextAnchor.UpperCenter);
						ui.TextLabel(new Rect(83f, 203f, 100f, 100f), "BEAR", 10, "#ad0505_Micra");
						ui.TextLabel(new Rect(57f, 214f, 100f, 100f), Peer.ClientGame.BearWinCount, 12, "#FFFFFF_Micra", TextAnchor.UpperCenter);
					}
					ui.TextLabel(new Rect(98f, 203f, 100f, 100f), gui.SecondsToStringMS((int)Peer.ClientGame.ElapsedNextEventTime), 10, "#c9c9c9_Micra", TextAnchor.UpperRight);
					if (Main.IsTargetDesignation)
					{
						ui.TextLabel(new Rect(85f, 214f, 100f, 100f), Main.GameModeInfo.matchNeededKills, 12, "#FFFFFF_Micra", TextAnchor.UpperRight);
					}
					if (Main.IsTeamElimination)
					{
						string content2 = ((!ClientLeagueSystem.IsLeagueGame) ? Main.GameModeInfo.matchNeededTeamKills.ToString() : Main.GameModeInfo.LeagueMatchNeededTeamKills.ToString());
						ui.TextLabel(new Rect(85f, 214f, 100f, 100f), content2, 12, "#FFFFFF_Micra", TextAnchor.UpperRight);
					}
					if (Main.IsTacticalConquest)
					{
						string content3 = ((!ClientLeagueSystem.IsLeagueGame) ? Main.GameModeInfo.matchNeededPoints.ToString() : Main.GameModeInfo.LeagueMatchNeededPoints.ToString());
						ui.TextLabel(new Rect(93f, 214f, 100f, 100f), content3, 12, "#FFFFFF_Micra", TextAnchor.UpperRight);
					}
				}
			}
		}
		if (Main.IsTacticalConquest && tacticalPoints != null)
		{
			int num = 2;
			for (int i = 0; i < tacticalPoints.Length; i++)
			{
				num = 2;
				Vector3 vector = Peer.ClientGame.LocalPlayer.MainCamera.WorldToScreenPoint(tacticalPoints[i].Pos + new Vector3(0f, 1.35f, 0f));
				TacticalPointState pointState = tacticalPoints[i].pointState;
				if (pointState == TacticalPointState.neutral)
				{
					num = 0;
				}
				if (pointState == TacticalPointState.bear_captured && Peer.ClientGame.LocalPlayer.IsBear)
				{
					num = 1;
				}
				if (pointState == TacticalPointState.usec_captured && !Peer.ClientGame.LocalPlayer.IsBear)
				{
					num = 1;
				}
				if (pointState == TacticalPointState.usec_homeBase)
				{
					if (Peer.ClientGame.LocalPlayer.IsBear)
					{
						continue;
					}
					num = 3;
				}
				if (pointState == TacticalPointState.bear_homeBase)
				{
					if (!Peer.ClientGame.LocalPlayer.IsBear)
					{
						continue;
					}
					num = 3;
				}
				if (!tacticalPoints[i].IsHomebase(Peer.ClientGame.LocalPlayer))
				{
					Blink(pointState, ref tacticalPoints[i].lastState, ref tacticalPoints[i].blinkTimer);
					PointToScreenSpace(vector, tcPointIconsScreen[num], pointState, tacticalPoints[i].InAction);
					TextToScreenSpace(vector, tacticalPoints[i].NumberOfPoint.ToString(), 1f);
					ui.color = Colors.alpha(ui.color, visibility);
				}
				ui.color = new Color(1f, 1f, 1f, Mathf.Min(Main.UserInfo.settings.radarAlpha, 1f));
				if (!Peer.HardcoreMode && !tacticalPoints[i].IsBasePoint)
				{
					TacticalPoint(tacticalPoints[i].Pos, tcPointIcons[num], tacticalPoints[i].NumberOfPoint.ToString());
				}
				if (tacticalPoints[i].isEnemy(Peer.ClientGame.LocalPlayer) == 1)
				{
					continue;
				}
				for (int j = 0; j < tacticalPoints[i].playersNeeded; j++)
				{
					int num2 = 0;
					if (Peer.ClientGame.LocalPlayer.IsBear)
					{
						num2 = tacticalPoints[i].bearIn;
					}
					if (!Peer.ClientGame.LocalPlayer.IsBear)
					{
						num2 = tacticalPoints[i].usecIn;
					}
					PointToScreenSpace(vector + new Vector3(-(tacticalPoints[i].playersNeeded - 1) * tcSlotIcons[0].width / 2 + tcSlotIcons[0].width * j, tcPointIconsScreen[num].height / 3, 0f), (j >= num2) ? tcSlotIcons[0] : tcSlotIcons[1], pointState);
				}
			}
		}
		PlayerType playerType = Peer.ClientGame.LocalPlayer.playerInfo.playerType;
		EntityNetPlayer entity = Peer.ClientGame.LocalPlayer.Entity;
		float time = CW.Port.GameTime.time;
		ClientEntity clientEntity = null;
		if (playerType != PlayerType.spectactor)
		{
			if (entites.Count > entitiesIndex)
			{
				clientEntity = entites[entitiesIndex];
			}
			for (int k = 0; k < allplayers.Count; k++)
			{
				EntityNetPlayer entityNetPlayer = allplayers[k];
				if (EntityNetPlayer.IsClientPlayer(entityNetPlayer.ID) || entityNetPlayer.playerInfo.playerType == PlayerType.spectactor || !entityNetPlayer.IsAlive || !(entityNetPlayer != entity) || !(entityNetPlayer.PlayerTransform != null) || (!CanShowSupportInHardcore() && !entityNetPlayer.IsVip))
				{
					continue;
				}
				if (Main.IsTeamGame)
				{
					Vector3 screen = Peer.ClientGame.LocalPlayer.MainCamera.WorldToScreenPoint(entityNetPlayer.NeckPosition + new Vector3(0f, 0.35f, 0f));
					lastPlayerDisctance = Godot.Mathf.Abs(Vector3.Distance(entity.Position, entityNetPlayer.PlayerTransform.position));
					if (screen.z > 0f)
					{
						if (entityNetPlayer.IsVip)
						{
							DrawVIPScreenspaceInfo(screen, entityNetPlayer.playerInfo.playerType == playerType);
						}
						if (lastPlayerDisctance > 20f)
						{
							changedAlphaPlayerDistance = true;
							lastColorPlayerDistance = ui.color;
							if (lastPlayerDisctance < 50f)
							{
								alphaPlayerDistance = 1f / (lastPlayerDisctance - 20f) * 3f;
							}
							else
							{
								alphaPlayerDistance = 0f;
							}
							if (alphaPlayerDistance < 0f)
							{
								alphaPlayerDistance = 0f;
							}
							if (alphaPlayerDistance > 1f)
							{
								alphaPlayerDistance = 1f;
							}
						}
						else
						{
							alphaPlayerDistance = 1f;
						}
						if (entityNetPlayer.playerInfo.playerType == playerType)
						{
							DrawFriendEntityScreenspaceInfo(entityNetPlayer, screen, entityNetPlayer.playerInfo.playerType == playerType, alphaPlayerDistance.Value);
						}
						else
						{
							DrawEnemyEntityScreenspaceInfo(entityNetPlayer, screen, entityNetPlayer.playerInfo.playerType == playerType, alphaPlayerDistance.Value);
						}
					}
					if (entityNetPlayer.playerInfo.playerType == playerType)
					{
						ui.GuiColor = new Color(ui.GuiColor.r, ui.GuiColor.g, ui.GuiColor.b, Main.UserInfo.settings.radarAlpha);
						if (CanShowSupportInHardcore())
						{
							if (entityNetPlayer.IsVip)
							{
								DrawPoint(entityNetPlayer.PlayerTransform.position, vipIcons[0]);
							}
							else
							{
								DrawRotatePoint(entityNetPlayer.PlayerTransform.position, entityNetPlayer.Euler.y, team);
							}
						}
					}
					else
					{
						ui.GuiColor = new Color(ui.GuiColor.r, ui.GuiColor.g, ui.GuiColor.b, Main.UserInfo.settings.radarAlpha);
						if (entityNetPlayer.Ammo != null && ((entityNetPlayer.lastFireTime > time && Vector3.Distance(entityNetPlayer.Position, entity.Position) <= entityNetPlayer.Ammo.CurrentWeapon.HearRadius) || entityNetPlayer.lastSonarTime > time || BIT.AND((int)entityNetPlayer.playerInfo.buffs, 4096)))
						{
							if (Peer.ClientGame.LocalPlayer.SkillUnlocked(Skills.hear3) || !entityNetPlayer.Ammo.CurrentWeapon.SS)
							{
								if (showPlayerClassIcon && entityNetPlayer.playerInfo.playerClass != PlayerClass.none)
								{
									DrawPoint(entityNetPlayer.PlayerTransform.position, hostileClassIcons[(int)entityNetPlayer.playerInfo.playerClass]);
								}
								else
								{
									DrawPoint(entityNetPlayer.PlayerTransform.position, enemy);
								}
							}
						}
						else
						{
							ui.GuiColor = new Color(ui.GuiColor.r, ui.GuiColor.b, ui.GuiColor.g, Main.UserInfo.settings.radarAlpha);
							if (entityNetPlayer.IsVip && CanShowSupportInHardcore())
							{
								if (Peer.Info.TestVip)
								{
									Color color = ui.color;
									ui.color = new Color(1f, 1f, 1f, VipIconCurve.Evaluate(CW.Port.GameTime.time) * Main.UserInfo.settings.radarAlpha);
									DrawPoint(entityNetPlayer.PlayerTransform.position, vipIcons[1]);
									ui.color = color;
								}
								else
								{
									DrawPoint(entityNetPlayer.PlayerTransform.position, vipIcons[1]);
								}
							}
						}
						if (clientEntity != null && clientEntity.EntityType == EntityType.sonar && Vector3.Distance(clientEntity.state.pos, entityNetPlayer.Position) < 20f && entityNetPlayer.lastSonarTime + 1f < CW.Port.GameTime.time && ((clientEntity.state.isBear && playerType == PlayerType.bear && entityNetPlayer.playerInfo.playerType == PlayerType.usec) || (!clientEntity.state.isBear && playerType == PlayerType.usec && entityNetPlayer.playerInfo.playerType == PlayerType.bear)))
						{
							entityNetPlayer.lastSonarTime = CW.Port.GameTime.time + 1f;
						}
						if (entityNetPlayer.IsVip)
						{
							Vector3 screen2 = Peer.ClientGame.LocalPlayer.MainCamera.WorldToScreenPoint(entityNetPlayer.NeckPosition + new Vector3(0f, 0.35f, 0f));
							if (screen2.z > 0f)
							{
								DrawVIPScreenspaceInfo(screen2, friendly: false);
							}
						}
					}
					if (entityNetPlayer.IsTalking && CanShowSupportInHardcore() && entityNetPlayer.NeckPosition != Vector3.zero)
					{
						Vector3 screen3 = Peer.ClientGame.LocalPlayer.MainCamera.WorldToScreenPoint(entityNetPlayer.NeckPosition + new Vector3(0f, 0.35f, 0f));
						RadarPoint(RadarEntityType.radio, entityNetPlayer.Position, entityNetPlayer.Euler.y);
						if (screen3.z > 0f)
						{
							DrawRadioScreenSpaceInfo(screen3, Peer.ClientGame.LocalPlayer.IsTeam(entityNetPlayer));
						}
					}
					continue;
				}
				if (!CanShowSupportInHardcore())
				{
					break;
				}
				Vector3 screen4 = Peer.ClientGame.LocalPlayer.MainCamera.WorldToScreenPoint(entityNetPlayer.NeckPosition + new Vector3(0f, 0.35f, 0f));
				lastPlayerDisctance = Godot.Mathf.Abs(Vector3.Distance(entity.Position, entityNetPlayer.PlayerTransform.position));
				if (screen4.z > 0f)
				{
					if (lastPlayerDisctance > 20f)
					{
						changedAlphaPlayerDistance = true;
						lastColorPlayerDistance = ui.color;
						if (lastPlayerDisctance < 50f)
						{
							alphaPlayerDistance = 1f / (lastPlayerDisctance - 20f) * 3f;
						}
						else
						{
							alphaPlayerDistance = 0f;
						}
						if (alphaPlayerDistance < 0f)
						{
							alphaPlayerDistance = 0f;
						}
						if (alphaPlayerDistance > 1f)
						{
							alphaPlayerDistance = 1f;
						}
					}
					else
					{
						alphaPlayerDistance = 1f;
					}
					DrawEnemyEntityScreenspaceInfo(entityNetPlayer, screen4, friendly: false, alphaPlayerDistance.Value);
				}
				if (((entityNetPlayer.lastFireTime > time && Vector3.Distance(entityNetPlayer.Position, entity.Position) < entityNetPlayer.Ammo.CurrentWeapon.HearRadius) || entityNetPlayer.lastSonarTime > time) && (Peer.ClientGame.LocalPlayer.SkillUnlocked(Skills.hear3) || !entityNetPlayer.Ammo.CurrentWeapon.SS))
				{
					if (showPlayerClassIcon && entityNetPlayer.playerInfo.playerClass != PlayerClass.none)
					{
						DrawPoint(entityNetPlayer.PlayerTransform.position, hostileClassIcons[(int)entityNetPlayer.playerInfo.playerClass]);
					}
					else
					{
						DrawPoint(entityNetPlayer.PlayerTransform.position, enemy);
					}
				}
				if (clientEntity != null && clientEntity.EntityType == EntityType.sonar && clientEntity.state.playerID == (int)entity.playerInfo.playerID && Vector3.Distance(clientEntity.state.pos, entityNetPlayer.Position) < 20f && entityNetPlayer.lastSonarTime + 1f < CW.Port.GameTime.time)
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
		if (CanShowSupportInHardcore())
		{
			DrawRotatePoint(Peer.ClientGame.LocalPlayer.Position, Peer.ClientGame.LocalPlayer.Euler.y, player);
		}
		lastMatrix = ui.matrix;
		DrawEntities();
		ui.matrix = lastMatrix;
		for (int l = 0; l < hits.Count; l++)
		{
			ui.color = new Color(1f, 1f, 1f, Mathf.Min(Main.UserInfo.settings.radarAlpha * hits[l].visibility, 1f));
			DrawHitCircle(hits[l].Position, hits[l].Weapon, hits[l].Mod);
		}
		for (int m = 0; m < hotspots.Count; m++)
		{
			ui.color = new Color(1f, 1f, 1f, Mathf.Min(hotspotAlpha.Evaluate(hotspots[m].Elapsed), 1f));
			float num3 = 1f;
			if (hotspots[m].Distance > 50f && hotspots[m].Distance < 100f)
			{
				num3 = 1f - (hotspots[m].Distance / 50f - 1f) * 0.9f;
			}
			if (hotspots[m].Distance >= 100f)
			{
				num3 = 0.1f;
			}
			Vector3 vector2 = CameraListener.Camera.WorldToScreenPoint(hotspots[m].Position);
			if (!(vector2.z <= 0f))
			{
				ui.PictureScreenSpace(new Vector2(vector2.x, (float)CW.Port.Display.height - vector2.y), hotspot, Vector2.one * num3 * hotspotScale.Evaluate(hotspots[m].Elapsed));
				ui.color = new Color(1f, 1f, 1f, Main.UserInfo.settings.radarAlpha);
			}
		}
		if (!Peer.HardcoreMode || !Main.IsAlive)
		{
			return;
		}
		ui.color = new Color(1f, 1f, 1f, 1f);
		ui.BeginGroup(new Rect(CW.Port.Display.width / 2 - 150, 0f, CW.Port.Display.width / 2 + 150, 20f));
		ui.Picture(new Vector2(0f, 0f), hc_topBar);
		if (!Main.IsTeamGame)
		{
			ui.TextLabel(new Rect(20f, 2f, 25f, 15f), "#", 12, "#b10909_Micra");
			ui.TextLabel(new Rect(28f, 2f, 37f, 15f), tabGUI.cachedMatchPlace.ToString(), 9, "#FFFFFF_Micra");
			ui.TextLabel(new Rect(67f, 2f, 84f, 15f), "EXP", 9, "#62aeea_Micra");
			ui.TextLabel(new Rect(103f, 2f, 129f, 15f), tabGUI.myExp.ToString(), 9, "#FFFFFF_Micra");
			ui.TextLabel(new Rect(159f, 2f, 200f, 15f), gui.SecondsToStringMS((int)Peer.ClientGame.ElapsedNextEventTime), 9, "#c9c9c9_Micra");
			string content4 = ((!ClientLeagueSystem.IsLeagueGame) ? Main.GameModeInfo.matchNeededPoints.ToString() : Main.GameModeInfo.LeagueMatchNeededPoints.ToString());
			ui.TextLabel(new Rect(230f, 2f, 270f, 15f), content4, 9, "#FFFFFF_Micra");
		}
		else
		{
			if (Peer.ClientGame.LocalPlayer.IsBear)
			{
				ui.TextLabel(new Rect(15f, 2f, 50f, 15f), "BEAR", 9, Colors.RadarBlueWeb + "_Micra");
				ui.TextLabel(new Rect(65f, 2f, 70f, 15f), Peer.ClientGame.BearWinCount.ToString(), 9, "#FFFFFF_Micra");
				ui.TextLabel(new Rect(105f, 2f, 125f, 15f), "USEC", 9, "#ad0505_Micra");
				ui.TextLabel(new Rect(153f, 2f, 170f, 15f), Peer.ClientGame.UsecWinCount.ToString(), 9, "#FFFFFF_Micra");
			}
			else
			{
				ui.TextLabel(new Rect(15f, 2f, 50f, 15f), "USEC", 9, Colors.RadarBlueWeb + "_Micra");
				ui.TextLabel(new Rect(64f, 2f, 70f, 15f), Peer.ClientGame.UsecWinCount.ToString(), 9, "#FFFFFF_Micra");
				ui.TextLabel(new Rect(110f, 2f, 125f, 15f), "BEAR", 9, "#ad0505_Micra");
				ui.TextLabel(new Rect(160f, 2f, 170f, 15f), Peer.ClientGame.BearWinCount.ToString(), 9, "#FFFFFF_Micra");
			}
			ui.TextLabel(new Rect(195f, 2f, 200f, 15f), gui.SecondsToStringMS((int)Peer.ClientGame.ElapsedNextEventTime), 9, "#c9c9c9_Micra");
			if (Main.IsTargetDesignation)
			{
				ui.TextLabel(new Rect(251f, 2f, 270f, 15f), Main.GameModeInfo.matchNeededKills.ToString(), 9, "#FFFFFF_Micra");
			}
			if (Main.IsTeamElimination)
			{
				string content5 = ((!ClientLeagueSystem.IsLeagueGame) ? Main.GameModeInfo.matchNeededTeamKills.ToString() : Main.GameModeInfo.LeagueMatchNeededTeamKills.ToString());
				ui.TextLabel(new Rect(251f, 2f, 270f, 15f), content5, 9, "#FFFFFF_Micra");
			}
			if (Main.IsTacticalConquest)
			{
				string content6 = ((!ClientLeagueSystem.IsLeagueGame) ? Main.GameModeInfo.matchNeededPoints.ToString() : Main.GameModeInfo.LeagueMatchNeededPoints.ToString());
				ui.TextLabel(new Rect(251f, 2f, 270f, 15f), content6, 9, "#FFFFFF_Micra");
			}
		}
		ui.EndGroup();
	}

	private static readonly Predicate<EnemyRadarPosition> s_NotVisibleHit = h => !h.Visible;
	private static readonly Predicate<HotspotRadarState> s_NotVisibleSpot = h => !h.Visible;

	public override void OnUpdate()
	{
		// perf (HOTSPOTS H18): one pass each; the original restarted its scan after every removal (O(n^2)). Same survivors
		// in the same order: Visible reads a time curve, constant within the frame.
		hits.RemoveAll(s_NotVisibleHit);
		hotspots.RemoveAll(s_NotVisibleSpot);
	}

	private void DrawRotatePoint(Vector3 position, float rotation, Texture2D icon)
	{
		if (icon != null)
		{
			Vector2 vector = WorldPosToRadar(position);
			lastMatrix = ui.matrix;
			ui.matrix = Matrix4x4.TRS(vector, Quaternion.EulerGui(0f, 0f, rotation), Vector3.one) * Matrix4x4.TRS(-vector, Quaternion.identity, Vector3.one);
			ui.DrawTexture(new Rect(vector.x - (float)icon.width / 2f, vector.y - (float)icon.height / 2f, icon.width, icon.height), icon, ScaleMode.StretchToFill, alphaBlend: true);
			ui.matrix = lastMatrix;
		}
	}

	public void DrawPoint(Vector3 position, Texture2D icon)
	{
		try
		{
			Vector2 vector = WorldPosToRadar(position);
			ui.DrawTexture(new Rect(vector.x - (float)icon.width / 2f, vector.y - (float)icon.height / 2f, icon.width, icon.height), icon, ScaleMode.StretchToFill, alphaBlend: true);
		}
		catch (Exception)
		{
		}
	}

	protected Vector2 WorldPosToRadar(Vector3 pos)
	{
		if (pos == Vector3.zero)
		{
			return Vector2.zero;
		}
		return new Vector2(Godot.Mathf.Abs((UpperLeft.x - pos.x) / _mapSize.x) * (float)level.width + mapPos.x, Godot.Mathf.Abs((pos.z - UpperLeft.z) / _mapSize.z) * (float)level.height + mapPos.y);
	}
}
