using System;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/ServerGUI")]
internal class ServerGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Texture2D servername_field;

	public Texture2D playercount_fieldl;

	private Vector2 typeScrollPos = Vector2.zero;

	private Vector2 mapScrollPos = Vector2.zero;

	private int tempIndex;

	private bool mapDropDown;

	private bool typeDropDown;

	private int localMapIndex => (Main.HostInfo.MapIndex != -1) ? Main.HostInfo.MapIndex : 0;

	// port: offline play (the launcher's Offline choice, CW.Port.OfflineCache.Active): this window is "Play locally": the map,
	// the mode, how many bots and how good they are; START hosts the match in the game (the original's own hosting below)
	// with the server-side bots (CW.Bots). The last choices are kept (Prefs LocalMap / LocalMode / LocalBots / LocalBotDifficulty).
	private static bool Local => CW.Port.OfflineCache.Active;

	private string _botsText = "7";

	private int _botDifficulty = 1;

	private static readonly int[] BotDifficulties = { 0, 1, 2, 3, -1 };

	private static string DifficultyText(int d) => SpanishText.L(d switch { 0 => "Easy", 1 => "Normal", 2 => "Hard", 3 => "Expert", _ => "Mixed" });

	public override Rect Rect => new Rect(CW.Port.Display.width / 2 - gui.settings_window[8].width / 2, CW.Port.Display.height / 2 - gui.settings_window[8].height / 2, gui.settings_window[8].width, gui.settings_window[8].height + 100);

	[Obfuscation(Exclude = true)]
	private void ShowCreateServer(object obj)
	{
		// port: handler body was stripped in the release build; show this window with a fresh HostInfo (its own defaults)
		// on a map whose content is installed
		Peer.Info = new HostInfo();
		Main.HostInfo.MapIndex = CW.Port.LocalContent.FirstInstalledMap();
		Main.HostInfo.MapName = Globals.I.maps[Main.HostInfo.MapIndex].Name;
		Peer.Info.GameMode = Globals.I.maps[Main.HostInfo.MapIndex].Modes[0];
		Show();
		if (Local)
		{
			if (Array.FindIndex(Globals.I.maps, m => m.Name == CW.Port.Prefs.GetString("LocalMap")) is int last and >= 0)
			{
				Main.HostInfo.MapIndex = last;
				tempIndex = Math.Clamp(CW.Port.Prefs.GetInt("LocalMode"), 0, Globals.I.maps[last].Modes.Count - 1);
			}
			_botsText = (CW.Port.Prefs.HasKey("LocalBots") ? CW.Port.Prefs.GetInt("LocalBots") : 7).ToString();
			_botDifficulty = CW.Port.Prefs.HasKey("LocalBotDifficulty") ? CW.Port.Prefs.GetInt("LocalBotDifficulty") : 1;
		}
	}

	/// "Play locally": the bots for the match about to be hosted, and the choices kept for next time
	private void StartLocal()
	{
		int bots = int.TryParse(_botsText, out int b) ? Math.Clamp(b, 0, 29) : 0;
		Main.HostInfo.Name = SpanishText.L("Local game");
		Main.HostInfo.MaxPlayers = Math.Max(2, bots + 1);
		CW.Bots.BotSettings.SetLocal(bots, _botDifficulty);
		CW.Port.Prefs.SetString("LocalMap", Main.HostInfo.MapName);
		CW.Port.Prefs.SetInt("LocalMode", Math.Max(0, tempIndex));
		CW.Port.Prefs.SetInt("LocalBots", bots);
		CW.Port.Prefs.SetInt("LocalBotDifficulty", _botDifficulty);
		CW.Port.Prefs.Save();
	}

	[Obfuscation(Exclude = true)]
	private void HideCreateServer(object obj)
	{
		Hide();
	}

	public override void MainInitialize()
	{
		isRendering = true;
		base.MainInitialize();
	}

	public override void Clear()
	{
		base.Clear();
		mapScrollPos = Vector2.zero;
		typeScrollPos = Vector2.zero;
		tempIndex = 0;
	}

	public override void Register()
	{
		EventFactory.Register("ShowCreateServer", this);
		EventFactory.Register("HideCreateServer", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (Peer.Info == null)
		{
			return;
		}
		ui.color = new Color(1f, 1f, 1f, visibility);
		Rect rect = new Rect(CW.Port.Display.width / 2 - gui.settings_window[8].width / 2, CW.Port.Display.height / 2 - gui.settings_window[8].height / 2, gui.settings_window[8].width, gui.settings_window[8].height * 2);
		ui.BeginGroup(rect, windowID != gui.FocusedWindow || typeDropDown || mapDropDown);
		ui.Picture(new Vector2(0f, 0f), gui.settings_window[8]);
		if (ui.Button(new Vector2(335f, 22f), gui.server_window[3], gui.server_window[4], null, string.Empty).Clicked)
		{
			Hide();
			Peer.Info = null;
			return;
		}
		string title = Local ? SpanishText.L("Play locally") : Language.ServerGUICreatingServer;
		ui.TextField(new Rect(35f, 13f, gui.weapon_info.width, 50f), title, 18, "#000000", TextAnchor.MiddleLeft);
		ui.TextField(new Rect(35f, 12f, gui.weapon_info.width, 50f), title, 18, "#FFFFFF", TextAnchor.MiddleLeft);
		if (ui.Button(new Vector2(140f, 153f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Local ? SpanishText.L("Start") : Language.ServerGUICreate, 15, "#adb0af").Clicked)
		{
			if (Local)
			{
				StartLocal();
			}
			EventFactory.Call("HideSearchGames");
			Hide();
			Peer.IsHost = true;
			Peer.CreateServer();
		}
		if (Local)
		{
			// the name and player-count row: how many bots, and how good they are (a click picks the next level)
			ui.TextField(new Rect(30f, 60f, 150f, 30f), SpanishText.L("Bots") + ": ");
			ui.Picture(new Vector2(90f, 60f), playercount_fieldl);
			gui.textMaxSize = 2;
			string typed = ui.TextField(new Rect(95f, 60f, 60f, 30f), _botsText, 16, "#FFFFFF", TextAnchor.UpperLeft, editable: true, selectable: true);
			gui.textMaxSize = 16;
			_botsText = new string(Array.FindAll((typed ?? string.Empty).ToCharArray(), char.IsDigit));
			if (ui.Button(new Vector2(190f, 57f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], SpanishText.L("Difficulty") + ": " + DifficultyText(_botDifficulty), 15, "#FFFFFF").Clicked)
			{
				_botDifficulty = BotDifficulties[(Array.IndexOf(BotDifficulties, _botDifficulty) + 1) % BotDifficulties.Length];
			}
		}
		else
		{
			ui.TextField(new Rect(30f, 60f, 150f, 30f), Language.ServerGUIName + ": ");
			ui.Picture(new Vector2(90f, 60f), servername_field);
			gui.textMaxSize = 24;
			Main.HostInfo.Name = ui.TextField(new Rect(110f, 60f, 160f, 25f), Main.HostInfo.Name, 16, "#FFFFFF", TextAnchor.UpperLeft, editable: true, selectable: true);
			gui.textMaxSize = 16;
			if (Main.HostInfo.Name == "New Game")
			{
				Main.HostInfo.Name = Main.UserInfo.nick + "'i game";
			}
			ui.BeginGroup(new Rect(280f, 60f, 400f, 250f), windowID != gui.FocusedWindow || typeDropDown || mapDropDown);
			ui.TextField(new Rect(10f, 0f, 150f, 30f), Language.ServerGUIPlayersCount + ": ");
			ui.Picture(new Vector2(100f, 0f), playercount_fieldl);
			try
			{
				Main.HostInfo.MaxPlayers = Convert.ToInt32(ui.TextField(new Rect(105f, 0f, 100f, 30f), Main.HostInfo.MaxPlayers, 16, "#FFFFFF", TextAnchor.UpperLeft, editable: true, selectable: true));
				Main.HostInfo.MaxPlayers = Godot.Mathf.Clamp(Main.HostInfo.MaxPlayers, 0, 30);
			}
			catch (Exception e)
			{
				Console.exception(e);
			}
			ui.EndGroup();
		}
		ui.BeginGroup(new Rect(80f, 120f, 800f, 600f), windowID != gui.FocusedWindow || mapDropDown);
		ui.TextField(new Rect(0f, 0f, 150f, 30f), Language.ServerGUIGameMode + ": ");
		DropDown(new Vector2(60f, 0f), ref typeScrollPos, ref typeDropDown, Globals.I.maps[localMapIndex].Modes.ToArray(), ref tempIndex);
		if (tempIndex != -1)
		{
			Peer.Info.GameMode = Globals.I.maps[localMapIndex].Modes[tempIndex];
		}
		ui.EndGroup();
		ui.BeginGroup(new Rect(80f, 90f, 800f, 600f), windowID != gui.FocusedWindow || typeDropDown);
		ui.TextField(new Rect(0f, 0f, 150f, 30f), Language.Map + ": ");
		int index = Main.HostInfo.MapIndex;
		DropDown(new Vector2(60f, 0f), ref mapScrollPos, ref mapDropDown, Globals.I.mapNames, ref index);
		Main.HostInfo.MapIndex = index;
		ui.EndGroup();
		ui.EndGroup();
	}

	public void DropDown<T>(Vector2 pos, ref Vector2 resScrollPos, ref bool dropDown, T[] array, ref int index)
	{
		if (index >= array.Length)
		{
			index = 0;
		}
		if (ui.Button(pos, gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], array[index].ToString(), 17, "#FFFFFF").Clicked)
		{
			dropDown = !dropDown;
		}
		if (!dropDown)
		{
			ui.Picture(new Vector2(pos.x + 165f, pos.y + 8f), gui.settings_window[2]);
		}
		if (!dropDown)
		{
			return;
		}
		ui.Picture(new Vector2(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height), gui.settings_window[4]);
		if (resScrollPos.y > (float)(array.Length * (gui.mainMenuButtons[0].height + 5) - 112))
		{
			resScrollPos.y = array.Length * (gui.mainMenuButtons[0].height + 5) - 112;
		}
		ui.BeginGroup(new Rect(0f, 0f, 4096f, 4096f), !dropDown);
		if (array.Length > 4)
		{
			ui.Picture(new Vector2(pos.x + 200f, pos.y + (float)gui.mainMenuButtons[0].height + 3f), gui.settings_window[7]);
			resScrollPos = ui.BeginScrollView(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8), resScrollPos, new Rect(0f, 0f, gui.settings_window[4].width - 25, array.Length * (gui.mainMenuButtons[0].height + 5) + 40));
		}
		else
		{
			ui.BeginGroup(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8));
		}
		for (int i = 0; i < array.Length; i++)
		{
			if (ui.Button(new Vector2(4f, 0 + (gui.mainMenuButtons[0].height + 5) * i + 3), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], array[i].ToString(), 17).Clicked)
			{
				dropDown = false;
				index = i;
			}
		}
		if (array.Length > 4)
		{
			ui.EndScrollView();
		}
		else
		{
			ui.EndGroup();
		}
		ui.EndGroup();
		if (!gui.inRect(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8), ui.upper, gui.cursorPosition) && dropDown && CW.Port.GameInput.GetMouseButtonDown(0))
		{
			dropDown = false;
		}
	}
}
