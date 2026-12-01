using System;
using System.Collections.Generic;
using System.Reflection;
using SpectatorGUInamespace;
using CW.Port;
using CW.UI;
using cygwin_x32;
using cygwin_x32.ObscuredTypes;

[AddComponentMenu("Scripts/GUI/Spectactor")]
internal class SpectactorGUI : Form, CW.UI.INativeDraw
{
	public static SpectactorGUI I;

	public CamSpectator camSpectator = new CamSpectator();

	public SpawnContoller spawnController = new SpawnContoller();

	public SelectSpawnWindow spawnWindow = new SelectSpawnWindow();

	private TacticalPoint[] tacticalPoints;

	private Vector3 UpperLeft = default;

	private Vector3 LowerRight = default;

	private Texture2D level;

	public Texture2D background;

	public Texture2D usecSelected;

	public Texture2D usecUnSelected;

	public Texture2D bearSelected;

	public Texture2D bearUnSelected;

	public Texture2D weaponLevel;

	public Texture2D KeyBig;

	public Texture2D KeySmall;

	public Texture2D MBLeft;

	public Texture2D MBRight;

	public Texture2D MBMiddle;

	public Texture2D ExpIcon;

	public UiStyle SmallButton = new UiStyle();

	public UiStyle BigButton = new UiStyle();

	public UiStyle WhiteLabelStyle = new UiStyle();

	public UiStyle GrayLabelStyle = new UiStyle();

	public UiStyle BlueLabelStyle = new UiStyle();

	private Vector2 redPos = Vector3.zero;

	private Alpha killAlpha = new Alpha();

	public Alpha showTeamChooseAlpha = new Alpha();

	public bool teamChoosing;

	public bool ControlTutorShowed;

	public bool GameplayTutorShowed;

	private ControlHint controlHint = new ControlHint();

	private GameplayHint gameplayHint = new GameplayHint();

	public int changeTeamCount;

	public int fSpawnTimer = -1;

	public bool bfirstGame = true;

	public static string ButtonColor = "#62aeea";

	public static string TextColor = "#DDDDDD";

	public float timeFirstSpawn;

	private bool NewTeamBalancing => Globals.I.NewTeamBalancing > 0;

	private bool BalanceClanPlayers => Globals.I.NewTeamBalancing > 1;

	private UserInfo userInfo => Main.UserInfo;

	public ClientNetPlayer player => Peer.ClientGame.LocalPlayer;

	public float WaitForSpawn
	{
		get
		{
			try
			{
				bool flag = Main.UserInfo.skillUnlocked(Skills.car_respawn);
				ObscuredFloat obscuredFloat;
				if (Main.IsTeamElimination)
				{
					obscuredFloat = 5f;
					if (flag)
					{
						obscuredFloat = (float)obscuredFloat / 2f;
					}
				}
				else
				{
					obscuredFloat = 3f;
					if (flag)
					{
						obscuredFloat = (float)obscuredFloat / 2f;
					}
				}
				return obscuredFloat;
			}
			catch (Exception)
			{
				return 100500f;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	private void ShowSpectactorCamera(object obj)
	{
		CW.Port.Invokes.Invoke(this, "IvokeSpecPlans", (float)obj);
	}

	[Obfuscation(Exclude = true)]
	public void IvokeSpecPlans(object ojb)
	{
		camSpectator.SetState(camSpectator.spectatePlans);
	}

	[Obfuscation(Exclude = true)]
	public void ShowTeamChoose(object obj)
	{
		showTeamChooseAlpha.Show((float)obj, 0f);
	}

	[Obfuscation(Exclude = true)]
	public void HideTeamChoose(object obj)
	{
		showTeamChooseAlpha.Hide((float)obj, 0f);
	}

	[Obfuscation(Exclude = true)]
	public void HideSpectactor(object obj)
	{
		Hide();
		camSpectator.Disable();
	}

	public void TeamSelect()
	{
		if (Main.IsRoundGoingOrAlone && Main.IsDeadOrSpectactor && fSpawnTimer - HtmlLayer.serverUtc < 0)
		{
			ui.color = Colors.alpha(Color.white, 1f);
			Rect rect = new Rect(CW.Port.Display.width / 2 - gui.Width / 2, CW.Port.Display.height / 2 - gui.Height / 2, gui.Width, gui.Height);
			ui.BeginGroup(rect, isDisable: false);
			if (Main.IsDeathMatch || Main.IsTeamElimination || Main.IsTargetDesignation)
			{
			}
			ui.EndGroup();
			ui.color = Colors.alpha(Color.white, visibility);
		}
	}

	private void TeamChooseWindow()
	{
		if (!GameplayTutorShowed || ClientLeagueSystem.IsLeagueGame)
		{
			return;
		}
		if (Peer.ClientGame.IsFull)
		{
			teamChoosing = false;
			if (!showTeamChooseAlpha.Hiding)
			{
				showTeamChooseAlpha.Hide(0.5f, 0f);
			}
			return;
		}
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		bool flag = false;
		bool flag2 = false;
		bool flag3 = false;
		bool flag4 = false;
		int teamWeightOdds = Globals.I.TeamWeightOdds;
		int teamPlayersOdds = Globals.I.TeamPlayersOdds;
		for (int i = 0; i < Peer.ClientGame.AllPlayers.Count; i++)
		{
			EntityNetPlayer entityNetPlayer = Peer.ClientGame.AllPlayers[i];
			if (entityNetPlayer.IsSpectactor || EntityNetPlayer.IsClientPlayer(entityNetPlayer.ID))
			{
				continue;
			}
			if (entityNetPlayer.IsBear)
			{
				num++;
				num3 += entityNetPlayer.Weight;
				if (!string.IsNullOrEmpty(entityNetPlayer.ClanTag) && !list.Contains(entityNetPlayer.ClanTag))
				{
					list.Add(entityNetPlayer.ClanTag);
				}
			}
			else
			{
				num2++;
				num4 += entityNetPlayer.Weight;
				if (!string.IsNullOrEmpty(entityNetPlayer.ClanTag) && !list2.Contains(entityNetPlayer.ClanTag))
				{
					list2.Add(entityNetPlayer.ClanTag);
				}
			}
		}
		if (!NewTeamBalancing)
		{
			if (num2 - num <= 0 || num2 + num < teamPlayersOdds)
			{
				flag = true;
			}
			if (num - num2 <= 0 || num2 + num < teamPlayersOdds)
			{
				flag2 = true;
			}
		}
		else
		{
			if (userInfo.clanID != 0 && (num > 0 || num2 > 0))
			{
				flag3 = list.Contains(userInfo.clanTag);
				flag4 = list2.Contains(userInfo.clanTag);
				if (num - num2 > teamPlayersOdds)
				{
					flag3 = false;
				}
				if (num2 - num > teamPlayersOdds)
				{
					flag4 = false;
				}
			}
			if (BalanceClanPlayers)
			{
				flag3 = false;
				flag4 = false;
			}
			if (Godot.Mathf.Abs(num3 - num4) <= teamWeightOdds)
			{
				flag2 = true;
				flag = true;
				if (num - num2 > teamPlayersOdds)
				{
					flag2 = false;
				}
				if (num2 - num > teamPlayersOdds)
				{
					flag = false;
				}
				if (!player.IsSpectactor)
				{
					if (player.IsBear)
					{
						int num5 = Godot.Mathf.Abs(num3 - player.Weight - (num4 + player.Weight));
						if (num5 > teamWeightOdds && !flag4)
						{
							flag = false;
						}
					}
					else
					{
						int num6 = Godot.Mathf.Abs(num4 - player.Weight - (num3 + player.Weight));
						if (num6 > teamWeightOdds && !flag3)
						{
							flag2 = false;
						}
					}
				}
			}
			else if (num3 < num4)
			{
				flag2 = true;
				if (flag4)
				{
					flag = true;
				}
				if (num - num2 > teamPlayersOdds)
				{
					flag2 = false;
					flag = true;
				}
				if (!player.IsSpectactor && !player.IsBear)
				{
					int num7 = num3 + player.Weight - (num4 - player.Weight);
					if (num7 > teamWeightOdds && !flag3 && num > 0)
					{
						flag2 = false;
					}
					flag = true;
				}
			}
			else
			{
				flag = true;
				if (flag3)
				{
					flag2 = true;
				}
				if (num2 - num > teamPlayersOdds)
				{
					flag2 = true;
					flag = false;
				}
				if (!player.IsSpectactor && player.IsBear)
				{
					int num8 = num4 + player.Weight - (num3 - player.Weight);
					if (num8 > teamWeightOdds && !flag4 && num2 > 0)
					{
						flag = false;
					}
					flag2 = true;
				}
			}
		}
		Rect rect = new Rect(CW.Port.Display.width / 2 - background.width / 2, CW.Port.Display.height / 2 - background.height / 2, background.width, background.height);
		ui.BeginGroup(rect, isDisable: false);
		ui.color = Colors.alpha(ui.color, showTeamChooseAlpha.visibility);
		if ((Main.IsPlayerSpectactor || teamChoosing) && showTeamChooseAlpha.visibility > 0.01f)
		{
			ui.Picture(new Vector2(0f, 0f), background);
			if (!flag)
			{
				ui.color = Colors.alpha(ui.color, showTeamChooseAlpha.visibility * 0.5f);
			}
			if (ui.Button(new Vector2(130f, 70f), usecUnSelected, (!flag) ? usecUnSelected : usecSelected, (!flag) ? usecUnSelected : usecSelected, string.Empty).Clicked && showTeamChooseAlpha.MaxVisible && flag)
			{
				HideTeamChoose(0.5f);
				InitTacticalPoints();
				Peer.ClientGame.LocalPlayer.ChooseTeam(PlayerType.usec);
				teamChoosing = false;
				if (Peer.ClientGame.LocalPlayer.IsBear)
				{
					changeTeamCount--;
				}
				if (Main.IsTacticalConquest)
				{
					spawnWindow.SelectDefaultPoint(isBear: false);
				}
			}
			if (!flag)
			{
				ui.color = Colors.alpha(ui.color, showTeamChooseAlpha.visibility);
			}
			if (!flag2)
			{
				ui.color = Colors.alpha(ui.color, showTeamChooseAlpha.visibility * 0.5f);
			}
			if (ui.Button(new Vector2(398f, 30f), bearUnSelected, (!flag2) ? bearUnSelected : bearSelected, (!flag2) ? bearUnSelected : bearSelected, string.Empty).Clicked && showTeamChooseAlpha.MaxVisible && flag2)
			{
				HideTeamChoose(0.5f);
				InitTacticalPoints();
				teamChoosing = false;
				Peer.ClientGame.LocalPlayer.ChooseTeam(PlayerType.bear);
				if (!Peer.ClientGame.LocalPlayer.IsBear)
				{
					changeTeamCount--;
				}
				if (Main.IsTacticalConquest)
				{
					spawnWindow.SelectDefaultPoint(isBear: true);
				}
			}
			if (!flag2)
			{
				ui.color = Colors.alpha(ui.color, showTeamChooseAlpha.visibility);
			}
			if (Main.IsPlayerSpectactor && ui.Button(new Vector2(158f, 370f), gui.mainMenuButtons[0], (!flag && !flag2) ? gui.mainMenuButtons[0] : gui.mainMenuButtons[1], (!flag && !flag2) ? gui.mainMenuButtons[0] : gui.mainMenuButtons[1], Language.SpecAutobalance, 15, "#adb0af").Clicked && showTeamChooseAlpha.MaxVisible && (flag || flag2))
			{
				HideTeamChoose(0.5f);
				teamChoosing = false;
				if (NewTeamBalancing)
				{
					Peer.ClientGame.LocalPlayer.ChooseTeam((num3 > num4) ? PlayerType.usec : PlayerType.bear);
				}
				else
				{
					Peer.ClientGame.LocalPlayer.ChooseTeam((num > num2) ? PlayerType.usec : PlayerType.bear);
				}
				changeTeamCount--;
				if (Main.IsTacticalConquest)
				{
					spawnWindow.SelectDefaultPoint((!NewTeamBalancing) ? (num < num2) : (num3 < num4));
				}
			}
			if (ui.Button(new Vector2((!Main.IsPlayerSpectactor) ? ((rect.width - (float)gui.mainMenuButtons[0].width) / 2f) : 373f, 370f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SpecSpectator, 15, "#adb0af").Clicked && showTeamChooseAlpha.MaxVisible)
			{
				HideTeamChoose(0.5f);
				teamChoosing = false;
				if (Main.IsAlive)
				{
					Peer.ClientGame.LocalPlayer.ChooseTeam(PlayerType.spectactor);
				}
				Peer.ClientGame.LocalPlayer.IsTeamChoosed = false;
			}
			if (!flag2)
			{
				ui.TextLabel(new Rect(447f, 237f, 100f, 50f), Language.SpecTeamIsOverpowered, 15, Colors.RadarRedWeb, TextAnchor.UpperCenter);
			}
			if (!flag)
			{
				ui.TextLabel(new Rect(190f, 237f, 100f, 50f), Language.SpecTeamIsOverpowered, 15, Colors.RadarRedWeb, TextAnchor.UpperCenter);
			}
			ui.TextLabel(new Rect(151f, 21f, 400f, 50f), Language.SpecChooseTeam, 16, "#FFFFFF_Micra", TextAnchor.UpperCenter);
			ui.TextLabel(new Rect(444f, 300f, 100f, 50f), num + Language.SpecGamers, 20, "#c9c9c9", TextAnchor.UpperCenter);
			ui.TextLabel(new Rect(190f, 300f, 100f, 50f), num2 + Language.SpecGamers, 20, "#c9c9c9", TextAnchor.UpperCenter);
			if (Main.UserInfo.Permission >= EPermission.Admin)
			{
				ui.TextLabel(new Rect(444f, 330f, 100f, 50f), num3, 20, "#c9c9c9", TextAnchor.UpperCenter);
				ui.TextLabel(new Rect(190f, 330f, 100f, 50f), num4, 20, "#c9c9c9", TextAnchor.UpperCenter);
			}
		}
		ui.color = Colors.alpha(ui.color, visibility);
		ui.EndGroup();
	}

	public void TextFieldBacgr(Rect textRect, string str, int fontsize, string colortext, TextAnchor alignment = TextAnchor.UpperCenter)
	{
		ui.color = Colors.alpha(ui.color, 0.4f);
		ui.PictureSized(new Vector2((textRect.xMax + textRect.xMin - ui.CalcWidth(str, gui.fontDNC57, fontsize)) / 2f, textRect.yMin + 2f), gui.black, new Vector2(ui.CalcWidth(str, gui.fontDNC57, fontsize) + 2f, ui.CalcHeight(str, textRect.width, gui.fontDNC57, fontsize) - 5f));
		ui.color = Colors.alpha(ui.color, visibility);
		ui.TextLabel(textRect, str, fontsize, colortext, alignment);
	}

	public int GetFontSize()
	{
		return 16;
	}

	private float GetCentred(float x1, float x2)
	{
		return Godot.Mathf.Abs((x1 - x2) / 2f);
	}

	private Rect GetCenterdRect(float x, float y, float rectwidth, float rectheight)
	{
		return new Rect((x - rectwidth) / 2f, (y - rectheight) / 2f, (x - rectwidth) / 2f + rectwidth, (y - rectheight) / 2f + (float)Height);
	}

	public override void MainInitialize()
	{
		I = this;
		base.MainInitialize();
	}

	public override void OnInitialized()
	{
		spawnWindow.OnStart();
		base.OnInitialized();
	}

	public override void Register()
	{
		base.Register();
		EventFactory.Register("ShowSpectactorCamera", this);
		EventFactory.Register("HideSpectactor", this);
		EventFactory.Register("ShowTeamChoose", this);
		EventFactory.Register("HideTeamChoose", this);
	}

	public override void Clear()
	{
		base.Clear();
		fSpawnTimer = -1;
		redPos = Vector3.zero;
		killAlpha = new Alpha();
		showTeamChooseAlpha = new Alpha();
	}

	public override void OnLevelLoaded()
	{
		MainInitialize();
		base.OnLevelLoaded();
	}

	public override void OnConnected()
	{
		timeFirstSpawn = 0f;
		fSpawnTimer = -1;
		bfirstGame = true;
		if (WaitForSpawn != 0f)
		{
			Main.UserInfo.settings.graphics.SelfRagDollTime = WaitForSpawn;
		}
		else
		{
			Main.UserInfo.settings.graphics.SelfRagDollTime = 5f;
		}
		spawnController.OnConnected();
		spawnWindow.Clear();
		Clear();
		level = SingletoneForm<LevelSettings>.Instance.radar;
		spawnWindow.spawnMap = level;
		isGameHandler = true;
		isUpdating = true;
		isRendering = true;
		UpperLeft = ((UpperLeftPoint)CW.Port.Object.FindObjectOfType(typeof(UpperLeftPoint))).transform.position;
		LowerRight = ((LowerRightPoint)CW.Port.Object.FindObjectOfType(typeof(LowerRightPoint))).transform.position;
		spawnWindow.UpperLeft = UpperLeft;
		spawnWindow.LowerRight = LowerRight;
		camSpectator.OnConnected();
		camSpectator.SetState(camSpectator.spectatePlans);
		InitTacticalPoints();
		if ((Peer.HardcoreMode || !CVars.InGameChangeTeam) && Peer.ClientGame != null && Peer.ClientGame.LocalPlayer != null)   // ClientGame: null on the dedicated server
		{
			if (Peer.ClientGame.LocalPlayer.IsTeamChoosed || ClientLeagueSystem.IsLeagueGame)
			{
				changeTeamCount = 0;
			}
			else
			{
				changeTeamCount = 1;
			}
		}
		else if (ClientLeagueSystem.IsLeagueGame)
		{
			changeTeamCount = 0;
		}
		else
		{
			changeTeamCount = 2;
		}
	}

	private void InitTacticalPoints()
	{
		if (Main.IsTacticalConquest && tacticalPoints == null)
		{
			ClientTacticalConquestGame.InitTP();
			tacticalPoints = (Peer.ClientGame as ClientTacticalConquestGame).TacticalPoints;
			spawnWindow.SetTacticalPoints(tacticalPoints);
		}
	}

	public override void OnDisconnect()
	{
		tacticalPoints = null;
		Clear();
		CW.Port.Invokes.CancelInvoke(this);
		spawnWindow.Clear();
		camSpectator.Disable();
		isGameHandler = true;
		isUpdating = true;
		isRendering = true;
		teamChoosing = false;
		showTeamChooseAlpha.Hide(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	public void InvokeSpecOnDie()
	{
		EventFactory.Call("ClearBlood");
		camSpectator.SetState(camSpectator.spectatePlayer);
		CygWin32L.Instance.GayCheck();
	}

	public override void OnDie()
	{
		CW.Port.Invokes.Invoke(this, "InvokeSpecOnDie", Main.UserInfo.settings.graphics.SelfRagDollTime);
		ObscuredFloat obscuredFloat = 100500f;
		if ((!Main.IsRoundedGame || Main.IsTeamElimination) && Main.IsRoundGoingOrAlone)
		{
			if (Math.Abs(WaitForSpawn) > 0.01f)
			{
				fSpawnTimer = HtmlLayer.serverUtc + (int)WaitForSpawn;
			}
			else
			{
				fSpawnTimer = HtmlLayer.serverUtc + (int)(float)obscuredFloat;
			}
		}
		if (Main.IsTacticalConquest)
		{
			if (WaitForSpawn != 0f)
			{
				spawnWindow.SetTimerButton(WaitForSpawn);
			}
			else
			{
				spawnWindow.SetTimerButton(obscuredFloat);
			}
		}
	}

	public override void OnSpawn()
	{
		base.OnSpawn();
		camSpectator.Disable();
		CW.Port.Invokes.CancelInvoke(this, "InvokeSpecOnDie");
	}

	public override void OnMatchStart()
	{
		if (Peer.HardcoreMode)
		{
			changeTeamCount = ((!Peer.ClientGame.LocalPlayer.IsTeamChoosed) ? 1 : 0);
		}
		else if (ClientLeagueSystem.IsLeagueGame)
		{
			changeTeamCount = 0;
		}
		else
		{
			changeTeamCount = 2;
		}
		base.OnMatchStart();
		if (tacticalPoints == null && Main.IsTacticalConquest)
		{
			spawnWindow.SetTacticalPoints(tacticalPoints);
			spawnWindow.SelectDefaultPoint(Main.LocalPlayer.IsBear);
		}
	}

	public override void OnMatchEnd()
	{
		camSpectator.SetState(camSpectator.spectatePlans);
		bfirstGame = false;
		teamChoosing = false;
		showTeamChooseAlpha.Hide(0.5f, 0f);
	}

	public override void OnRoundEnd()
	{
		camSpectator.SetState(camSpectator.spectatePlans);
		bfirstGame = false;
	}

	public override void OnRoundStart()
	{
		if (tacticalPoints == null && Main.IsTacticalConquest)
		{
			spawnWindow.SelectDefaultPoint(Main.LocalPlayer.IsBear);
		}
		if (Peer.HardcoreMode)
		{
			changeTeamCount = ((!Peer.ClientGame.LocalPlayer.IsTeamChoosed) ? 1 : 0);
		}
		else if (ClientLeagueSystem.IsLeagueGame)
		{
			changeTeamCount = 0;
		}
		else
		{
			changeTeamCount = 2;
		}
		camSpectator.SetState(camSpectator.spectatePlans);
	}

	public override void OnUpdate()
	{
		if (Main.IsShowingMatchResult || MainGUI.Instance.Visible)
		{
			return;
		}
		if (Main.IsTacticalConquest)
		{
			spawnWindow.OnUpdate();
		}
		if (Main.IsDeadOrSpectactor)
		{
			if (CW.Port.GameInput.GetMouseButtonDown(2))
			{
				if (camSpectator.CurrentState != camSpectator.spectatePlans)
				{
					camSpectator.SetState(camSpectator.spectatePlans);
				}
				else
				{
					camSpectator.SetState(camSpectator.spectatePlayer);
				}
			}
			if (CW.Port.GameInput.GetKeyDown(KeyCode.Space))
			{
				camSpectator.next();
			}
		}
		else if (camSpectator.Enabled)
		{
			camSpectator.Disable();
		}
		if (Peer.ClientGame.MatchState != MatchState.match_result && SingletoneForm<Loader>.Instance.IsGameLoadedAndClicked)
		{
			spawnController.OnUpdate();
		}
	}

	/// the native draw target of the current Draw (helpers drawing outside it use this)
	private CW.UI.UiDraw ui;

	public void Draw(CW.UI.UiDraw ui)
	{
		this.ui = ui;
		if (MainGUI.Instance.Visible)
		{
			return;
		}
		if (!I.ControlTutorShowed)
		{
			controlHint.Draw(ui);
		}
		else if (!I.GameplayTutorShowed)
		{
			gameplayHint.Draw(ui);
		}
		if (Main.IsTacticalConquest && Main.IsRoundGoingOrAlone)
		{
			if (!Peer.ClientGame.LocalPlayer.IsAlive && !Main.IsPlayerSpectactor && !Main.UserInfo.settings.graphics.HideInterface)
			{
				ui.color = Colors.alpha(ui.color, 1f);
				spawnWindow.Draw(ui);
				ui.color = Colors.alpha(ui.color, visibility);
			}
			else if (!spawnWindow.isHidden)
			{
				spawnWindow.Hide();
			}
		}
		if (Main.IsDeadOrSpectactor && !showTeamChooseAlpha.Visible && !Main.UserInfo.settings.graphics.HideInterface)
		{
			spawnController.Draw(ui);
			camSpectator.Draw(ui);
		}
		if (teamChoosing)
		{
			TeamChooseWindow();
		}
	}
}
