using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using ConsoleGUI;
using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

[AddComponentMenu("Scripts/Engine/Console")]
public class Console : SingletoneForm<Console>
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Material mat;

	private List<string> _commandLog = new List<string>();

	private int _commandLogLenght = 10;

	private List<LogEntry> entries = new List<LogEntry>();

	private string cmd = string.Empty;

	private int index = -1;

	[SerializeField]
	public ConsoleScrollList consoleList = new ConsoleScrollList();

	[SerializeField]
	public UiStyle HeadersStyle = new UiStyle();

	[SerializeField]
	public UiStyle TextStyle = new UiStyle();

	[SerializeField]
	public UiStyle FpsStyle = new UiStyle();

	public static FpsCounter fps = new FpsCounter();

	private FpsCounter fixes = new FpsCounter();

	private bool setFocus;

	private int _screenWidth;

	private Dictionary<string, Action<string[]>> _commands = new Dictionary<string, Action<string[]>>();

	private int pos;

	private Vector2 scrollPos = Vector2.zero;

	private Vector2 slide1RandVelocity = Vector2.zero;

	private Vector2 slide2RandVelocity = Vector2.zero;

	private Vector2 slide1Velocity = Vector2.one;

	private Vector2 slide2Velocity = Vector2.one;

	private Vector2 slide1Position = Vector2.zero;

	private Vector2 slide2Position = Vector2.zero;

	protected static bool hideme = false;

	public static List<LogEntry> Entries => SingletoneForm<Console>.instance.entries;

	public override Rect Rect => new Rect(0f, 0f, CW.Port.Display.width, CW.Port.Display.height);

	[Obfuscation(Exclude = true)]
	private void ChangeWind1()
	{
		slide1RandVelocity = new Vector2(CW.Port.Random.Range(-1f, 1f) * 0.05f, CW.Port.Random.Range(-1f, 1f) * 0.001f);
	}

	[Obfuscation(Exclude = true)]
	private void ChangeWind2()
	{
		slide2RandVelocity = new Vector2(CW.Port.Random.Range(-1f, 1f) * 0.01f, CW.Port.Random.Range(-1f, 1f) * 0.005f);
	}

	public static string GetLOG()
	{
		StringBuilder stringBuilder = new StringBuilder();
		try
		{
			for (int i = 0; i < SingletoneForm<Console>.Instance.entries.Count; i++)
			{
				stringBuilder.AppendLine(SingletoneForm<Console>.Instance.entries[i].text);
			}
		}
		catch (Exception)
		{
			return "LOG ERROR";
		}
		return stringBuilder.ToString();
	}

	public static void exception(Exception e)
	{
		if (!Main.UseLogCallback)
		{
			if (CVars.d_showerror)
			{
				CW.Port.Log.Error(e.ToString());
			}
			return;
		}
		SingletoneForm<Console>.Instance.LogCallback(string.Empty, e.ToString(), LogType.Exception);
		if (Main.UserInfo.Permission >= EPermission.Moder)
		{
			SingletoneForm<Console>.Instance.Show(0.5f, 0f);
		}
	}

	public static void webalert(object str, Color? color = null)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString(), color);
	}

	public static void WriteLine(string str, Color? color = null)
	{
		SingletoneForm<Console>.Instance.printI(str, color);
	}

	public static void print(Exception e)
	{
		exception(e);
	}

	public static void print(string str)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString());
	}

	public static void print(int str)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString());
	}

	public static void print(float str)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString());
	}

	public static void print(double str)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString());
	}

	public static void print(char str)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString());
	}

	public static void print(byte str)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString());
	}

	public static void print(string str, Color color)
	{
		if (!Peer.Dedicated)
		{
			SingletoneForm<Console>.Instance.printI(str.ToString(), color);
		}
	}

	public static void print(int str, Color color)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString(), color);
	}

	public static void print(float str, Color color)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString(), color);
	}

	public static void print(double str, Color color)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString(), color);
	}

	public static void print(char str, Color color)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString(), color);
	}

	public static void print(byte str, Color color)
	{
		SingletoneForm<Console>.Instance.printI(str.ToString(), color);
	}

	private void printI(string str, Color? color = null)
	{
		printI_base(str, color);
	}

	private void printI_base(string str, Color? color = null, LogType type = LogType.Log)
	{
		if (!color.HasValue)
		{
			color = Color.white;
		}
		LogEntry logEntry = new LogEntry();
		logEntry.header = str.Split('\n')[0];
		logEntry.text = str;
		logEntry.color = color.Value;
		logEntry.opened = false;
		if (type == LogType.Error || type == LogType.Exception)
		{
			logEntry.IsErrorEntry = true;
			logEntry.LastTime = "[" + DateTime.Now.ToString("HH:mm:ss") + "]";
		}
		else
		{
			logEntry.LastTime = string.Empty;
		}
		for (int i = 0; i < entries.Count; i++)
		{
			if (entries[i].header == logEntry.header && entries[i].text == logEntry.text)
			{
				if (logEntry.IsErrorEntry)
				{
					entries[i].LastTime = "[" + DateTime.Now.ToString("HH:mm:ss") + "]";
				}
				entries[i].count++;
				return;
			}
		}
		logEntry.OnScreeenResolutionChanged();
		entries.Add(logEntry);
		if (entries.Count > 128)
		{
			entries.RemoveAt(0);
		}
	}

	private void LogCallback(string text, string stackTrace, LogType type)
	{
		if (this == null)   // destroyed at application quit while the callback stays registered (LogEntry then threw)
		{
			return;
		}
		switch (type)
		{
		case LogType.Error:
			printI_base("[" + type.ToString() + "]: " + text + "\n\n" + stackTrace, Color.red, type);
			break;
		case LogType.Exception:
			printI_base("[" + type.ToString() + "]: " + text + "\n\n" + stackTrace, new Color(1f, 0.4f, 0.4f), type);
			break;
		case LogType.Assert:
			printI_base("[" + type.ToString() + "]: " + text + "\n\n" + stackTrace, Color.gray, type);
			break;
		}
		if (type == LogType.Warning && CVars.n_httpDebug)
		{
			printI_base("[" + type.ToString() + "]: " + text, Color.yellow, type);
		}
		if (type == LogType.Log && CVars.n_httpDebug)
		{
			printI_base(text, Color.white, type);
		}
	}

	private void ParseLine(string line)
	{
		string[] array = line.Split(' ', '=');
		string text = array[0];
		string text2 = string.Empty;
		string[] array2 = new string[array.Length - 1];
		for (int i = 1; i < array.Length; i++)
		{
			array2[i - 1] = array[i];
		}
		if (array.Length > 1)
		{
			text2 = array[1];
		}
		switch (text)
		{
		case "match":
		case "round":
		case "start":
		case "stop":
		case "restart":
		case "server_targetframerate":
		case "boots":
		case "frog":
		case "mortar":
		case "sonar":
		case "grenade":
		case "health":
		case "armor":
		case "bearwin":
		case "usecwin":
		case "kick":
		case "close":
		case "nw_info":
		case "admin_pain":
		case "nw_h":
			if ((bool)Peer.ClientGame && Main.UserInfo.Permission >= EPermission.Admin)
			{
				print(line, Colors.consoleServerCmds);
				Peer.ClientGame.LocalPlayer.AdminCommand(line);
			}
			return;
		case "ss":
			if ((bool)Peer.ClientGame && Main.UserInfo.Permission >= EPermission.Moder)
			{
				print(line, Colors.consoleServerCmds);
				Peer.ClientGame.LocalPlayer.AdminCommand(line);
			}
			return;
		case "ban":
			if (Main.UserInfo.Permission >= EPermission.Moder)
			{
				if (Main.UserInfo.Permission >= EPermission.Admin)
				{
					print(line, Colors.consoleServerCmds);
				}
				int num = Convert.ToInt32(array[1]);
				int num2 = Convert.ToInt32(array[2]);
				string text3 = cmd.Replace(array[0], string.Empty).Replace(array[1], string.Empty).Replace(array[2], string.Empty)
					.Remove(0, 2);
				Main.AddDatabaseRequest<Ban>(new object[3] { num, num2, text3 });
				Peer.ClientGame.LocalPlayer.AdminCommand(line);
			}
			return;
		case "sban":
			if (Main.UserInfo.Permission >= EPermission.Admin)
			{
				print(line, Colors.consoleServerCmds);
				Main.AddDatabaseRequest<SBan>(new object[3]
				{
					Convert.ToInt32(array[1]),
					Convert.ToInt32(array[2]),
					cmd.Replace(array[0], string.Empty).Replace(array[1], string.Empty).Replace(array[2], string.Empty)
						.Remove(0, 2)
				});
			}
			return;
		case "clear":
			entries.Clear();
			return;
		}
		FieldInfo[] fields = typeof(CVars).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		for (int j = 0; j < fields.Length; j++)
		{
			if (text.CompareTo(fields[j].Name) != 0)
			{
				continue;
			}
			object[] customAttributes = fields[j].GetCustomAttributes(typeof(CVar), inherit: true);
			if (customAttributes.Length == 0 || !(customAttributes[0] is CVar) || (customAttributes[0] as CVar).Permission > Main.UserInfo.Permission)
			{
				continue;
			}
			if (text2 == string.Empty)
			{
				print(line + " " + fields[j].GetValue(null), Colors.consoleServerCmds);
				return;
			}
			print(line, Colors.consoleServerCmds);
			if (fields[j].GetValue(null) is int || fields[j].GetValue(null) is ObscuredInt)
			{
				fields[j].SetValue(null, Convert.ToInt32(text2));
			}
			if (fields[j].GetValue(null) is float)
			{
				fields[j].SetValue(null, Convert.ToSingle(text2));
			}
			if (fields[j].GetValue(null) is bool)
			{
				fields[j].SetValue(null, Convert.ToBoolean(text2));
			}
			if (fields[j].GetValue(null) is string)
			{
				fields[j].SetValue(null, text2);
			}
			if (fields[j].GetValue(null).GetType() == typeof(Enum))
			{
				fields[j].SetValue(null, Convert.ToInt32(text2));
			}
			return;
		}
		MethodInfo[] methods = typeof(CVars).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		for (int k = 0; k < methods.Length; k++)
		{
			if (text.CompareTo(methods[k].Name) == 0)
			{
				object[] customAttributes2 = methods[k].GetCustomAttributes(typeof(CVarFunction), inherit: true);
				if (customAttributes2.Length != 0 && customAttributes2[0] is CVarFunction && (customAttributes2[0] as CVarFunction).Permission <= Main.UserInfo.Permission)
				{
					print(line, Colors.consoleServerCmds);
					CVars.line = line;
					CVars.val = text2;
					methods[k].Invoke(null, new object[1] { array2 });
					return;
				}
			}
		}
		if (Main.UserInfo.Permission >= EPermission.Admin && _commands.TryGetValue(text, out var value))
		{
			value(array2);
		}
		else
		{
			print("[Warning] unknown command: " + line);
		}
	}

	public static void AddCommand(string commandName, Action<string[]> action)
	{
		Console console = SingletoneForm<Console>.Instance;
		commandName = commandName.ToLower();
		if (console._commands.ContainsKey(commandName))
		{
			console._commands[commandName] = action;
		}
		else
		{
			console._commands.Add(commandName, action);
		}
	}

	protected override void Awake()
	{
		if (Main.UseLogCallback)
		{
			CW.Port.Log.RegisterCallback(LogCallback);
		}
	}

	public override void Clear()
	{
		entries.Clear();
		cmd = string.Empty;
		index = -1;
		setFocus = false;
	}

	public override void MainInitialize()
	{
		isUpdating = true;
		isRendering = true;
		base.MainInitialize();
		CW.Port.Invokes.InvokeRepeating(this, "ChangeWind1", 0f, 5f);
		CW.Port.Invokes.InvokeRepeating(this, "ChangeWind2", 0f, 10f);
		if (!mat && (bool)gui)
		{
			mat = new Material(gui.mat);
		}
	}

	public override void OnDestroy()
	{
		if ((bool)mat)
		{
			CW.Port.Object.DestroyImmediate(mat);
			mat = null;
		}
	}

	public override void PreGUI()
	{
		if (Forms.chatLock)
		{
			return;
		}
		if (gui.GetKeyDown(KeyCode.BackQuote) || gui.GetKeyDown(KeyCode.F8))
		{
			if (!Visible)
			{
				setFocus = true;
				Show(0.5f, 0f);
			}
			else
			{
				Hide();
			}
		}
		if (hideme)
		{
			Hide();
			hideme = false;
		}
		if (CW.Port.GameInput.GetMouseButtonDown(0) && !new Rect(0f, CW.Port.Display.height / 2, CW.Port.Display.width, 30f).Contains(CW.Port.GameInput.mousePosition))
		{
			setFocus = false;
		}
		if (CW.Port.GameInput.GetMouseButtonDown(0) && new Rect(0f, CW.Port.Display.height / 2, CW.Port.Display.width, 30f).Contains(CW.Port.GameInput.mousePosition))
		{
			setFocus = true;
		}
		if (gui.GetKeyDown(KeyCode.Return))
		{
			if (_commandLog.Count > _commandLogLenght)
			{
				_commandLog.RemoveAt(0);
			}
			index = _commandLog.Count + 1;
			_commandLog.Add(cmd);
			try
			{
				ParseLine(cmd);
			}
			catch (Exception e)
			{
				exception(e);
			}
			cmd = string.Empty;
			scrollPos.y = pos;
		}
		if (gui.GetKeyDown(KeyCode.UpArrow))
		{
			index--;
			if (index < 0)
			{
				index = 0;
			}
			if (_commandLog.Count > index && index >= 0)
			{
				cmd = _commandLog[index];
			}
			else
			{
				cmd = string.Empty;
			}
		}
		if (gui.GetKeyDown(KeyCode.DownArrow) && index != -1)
		{
			index++;
			if (index < 0)
			{
				index = 0;
			}
			if (_commandLog.Count > index && index >= 0)
			{
				cmd = _commandLog[index];
			}
			if (index > _commandLog.Count)
			{
				index = _commandLog.Count;
			}
		}
		if (gui.GetKeyDown(KeyCode.Escape))
		{
			index = _commandLog.Count;
			cmd = string.Empty;
			ui.FocusControl("Console Edit");
			ui.SetNextControlName("Console Edit");
		}
	}

	public void DrawLate(CW.UI.UiDraw ui)
	{
		if (Main.UserInfo.banned != 0)
		{
			return;
		}
		Color color = mat.color;
		mat.color = Colors.alpha(Color.black, visibility);
		slide1Velocity = (slide1Velocity + slide1RandVelocity).normalized * Mathf.Min(slide1RandVelocity.magnitude, slide1Velocity.magnitude);
		slide1Position += slide1Velocity * CW.Port.GameTime.deltaTime * 4f;
		mat.mainTextureOffset = slide1Position;
		mat.mainTextureScale = new Vector2(2f * (float)CW.Port.Display.width / 800f * 0.75f * 2f, (float)CW.Port.Display.height / 600f * 0.75f * 2f);
		ui.GraphicsDrawTexture(new Rect(0f, 0f, CW.Port.Display.width, CW.Port.Display.height / 2), gui.slide1, new Rect(0f, 0f, 1f, 1f), 0, 0, 0, 0, Colors.alpha(Color.black, visibility), mat);
		slide2Velocity = (slide2Velocity + slide2RandVelocity).normalized * Mathf.Min(slide2RandVelocity.magnitude, slide2Velocity.magnitude);
		slide2Position += slide2Velocity * CW.Port.GameTime.deltaTime * 10f;
		mat.mainTextureOffset = slide2Position;
		mat.mainTextureScale = new Vector2(2f * (float)CW.Port.Display.width / 800f * 0.75f * 2f, (float)CW.Port.Display.height / 600f * 0.75f * 2f);
		ui.GraphicsDrawTexture(new Rect(0f, 0f, CW.Port.Display.width, CW.Port.Display.height / 2), gui.slide2, new Rect(0f, 0f, 1f, 1f), 0, 0, 0, 0, Colors.alpha(Color.black, visibility), mat);
		mat.mainTextureOffset = Vector2.zero;
		mat.mainTextureScale = Vector2.one;
		mat.color = color;
		ui.color = Colors.alpha(Color.white, visibility);
		ui.GuiColor = Colors.alpha(Color.white, 1f);
		ui.color = Colors.alpha(Color.white, visibility * 0.15f);
		ui.DrawTexture(new Rect(0f, CW.Port.Display.height / 2 - 30, CW.Port.Display.width, 30f), gui.blue);
		ui.color = Colors.alpha(Color.white, visibility);
		gui.textMaxSize = 1024;
		ui.SetNextControlName("Console Edit");
		cmd = ui.GuiTextField(new Rect(10f, CW.Port.Display.height / 2 - 30, CW.Port.Display.width - 20, 30f), cmd, 200, TextStyle).Replace("`", string.Empty).Replace("\n", string.Empty);
		if (setFocus)
		{
			ui.FocusControl("Console Edit");
			ui.SetNextControlName("Console Edit");
		}
		gui.textMaxSize = 16;
		ui.BeginGroup(new Rect(0f, 0f, CW.Port.Display.width, (float)CW.Port.Display.height / 2f), isDisable: false);
		scrollPos = ui.BeginScrollView(new Rect(0f, 0f, CW.Port.Display.width, (float)CW.Port.Display.height / 2f - 30f), scrollPos, new Rect(0f, 0f, (float)CW.Port.Display.width - 50f, pos + 80));
		gui.textMaxSize = int.MaxValue;
		pos = 0;
		bool flag = false;
		if (_screenWidth != CW.Port.Display.width)
		{
			_screenWidth = CW.Port.Display.width;
			flag = true;
		}
		for (int i = 0; i < entries.Count; i++)
		{
			if (flag)
			{
				entries[i].OnScreeenResolutionChanged();
			}
			ui.color = Colors.alpha(entries[i].color, visibility);
			float openedHeight = entries[i].OpenedHeight;
			ui.TextField(new Rect(5f, 5 + pos, (float)CW.Port.Display.width - 25f, openedHeight), entries[i].LogText, 9, "#FFFFFF_Tahoma", TextAnchor.UpperLeft, editable: true, selectable: true);
			ui.color = Colors.alpha(Color.white, visibility * 0.25f);
			pos += (int)openedHeight;
		}
		gui.textMaxSize = 16;
		ui.EndScrollView();
		string text = string.Concat("UserID: ", Main.UserInfo.userID, "\t FPS: ", fps.Count.ToString());
		if (CVars.d_rate)
		{
			text = fps.Count + "(updates)/" + CW.Port.App.targetFrameRate + "(TFR)   " + fixes.Count + "(fixed updates)/" + CVars.g_tickrate + "(TR)";
			ui.Label(new Rect(CW.Port.Display.width - 355, CW.Port.Display.height / 2 - 28, 350f, 20f), text);
		}
		else
		{
			ui.Label(new Rect(CW.Port.Display.width - 190, CW.Port.Display.height / 2 - 28, 180f, 20f), text, FpsStyle);
		}
		ui.EndGroup();
	}

	public static void HideMe()
	{
		hideme = true;
	}

	public override void OnUpdate()
	{
		fps.Advance();
	}

	public override void OnFixedUpdate()
	{
	}
}
