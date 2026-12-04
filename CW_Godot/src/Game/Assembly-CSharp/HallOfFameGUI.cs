using System.Collections.Generic;
using System.Reflection;
using HallOfFameNamespace;
using CW.Port;
using CW.UI;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
internal class HallOfFameGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private bool leftArrow = true;

	private bool rightArrow;

	private HallOfFameStore storage = new HallOfFameStore();

	private List<HallOfFameUnit> units = new List<HallOfFameUnit>();

	private int month;

	private int year;

	public Texture2D halloffame_back;

	public Texture2D[] TabArrows;

	public Texture2D[] voteBtn;

	public Texture2D[] infoBtn;

	public Texture2D[] sameIcon;

	public Texture2D avatarSample;

	public override int Width => gui.Width;

	public override int Height => gui.Height;

	public void Parse(Dictionary<string, object>[] data, int y, int m, bool lA, bool rA)
	{
		year = y;
		month = m;
		leftArrow = lA;
		rightArrow = rA;
		if (storage.InStorage(y, m))
		{
			units = storage.GetStore(y, m);
			return;
		}
		ParseDict(units, data);
		storage.Add(units, y, m);
	}

	private void ParseDict(List<HallOfFameUnit> HOFunits, Dictionary<string, object>[] data)
	{
		HallOfFameUnit hallOfFameUnit = null;
		HOFunits.Clear();
		int i = 0;
		int num = 0;
		int num2 = 0;
		for (; i < data.Length; i++)
		{
			hallOfFameUnit = new HallOfFameUnit();
			hallOfFameUnit.Parse(data[i]);
			if (hallOfFameUnit.HeaderInfo == null && i < Language.HallOfFameHeader.Length)
			{
				hallOfFameUnit.HeaderInfo = Language.HallOfFameHeader[i];
			}
			hallOfFameUnit.SetPos(20 + num * 265, 110 + 125 * num2);
			num2++;
			if ((i + 1) % 4 == 0)
			{
				num2 = 0;
				num++;
			}
			SetDefault(hallOfFameUnit, i);
			HOFunits.Add(hallOfFameUnit);
		}
	}

	private void SetDefault(HallOfFameUnit unit, int i)
	{
		if (i < Language.HallOfFameHeader.Length)
		{
			unit.HeaderInfo = Language.HallOfFameHeader[i];
		}
		if (i < sameIcon.Length)
		{
			unit.sameImg = sameIcon[i];
		}
	}

	[Obfuscation(Exclude = true)]
	public void ShowHallOfFameGUI(object obj)
	{
		Main.AddDatabaseRequest<HallOfFameRequest>(new object[1] { this });
		Show(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	public void HideHallOfFameGUI(object obj)
	{
		Hide();
	}

	private void HideTab()
	{
	}

	private void ExitWindowButton()
	{
		if (ui.Button(new Vector2(Width - gui.server_window[3].width, 0f), gui.server_window[3], gui.server_window[4], null, string.Empty).Clicked)
		{
			HideHallOfFameGUI(null);
		}
	}

	private void DrawMainPicture(Texture2D picture, float pictureAlpha)
	{
		ui.color = Colors.alpha(ui.color, pictureAlpha * visibility);
		ui.PictureCentered(new Vector2(Width / 2, Height / 2), picture, new Vector2(1f, 1f));
		ui.color = Colors.alpha(ui.color, visibility);
	}

	private bool KrutilkaOnLoading()
	{
		float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
		Rect rect = new Rect(CW.Port.Display.width / 2 - gui.Width / 2, CW.Port.Display.height / 2 - gui.Height / 2, gui.Width, gui.Height);
		ui.RotateGUI(angle, new Vector2(rect.center.x, rect.center.y));
		ui.Picture(new Vector2(rect.center.x - (float)(gui.settings_window[9].width / 2), rect.center.y - (float)(gui.settings_window[9].height / 2)), gui.settings_window[9]);
		ui.RotateGUI(0f, Vector2.zero);
		return false;
	}

	public override void MainInitialize()
	{
		isRendering = true;
		base.MainInitialize();
		HallOfFameUnit.TabArrows = TabArrows;
		HallOfFameUnit.infoBtn = infoBtn;
		HallOfFameUnit.voteBtn = voteBtn;
		HallOfFameUnit.gui = gui;
		HallOfFameUnit.halloffame_back = halloffame_back;
		HallOfFameUnit.avatarSample = avatarSample;
	}

	private void DrawingTab()
	{
		ui.TextField(new Rect(210f, 5f, 450f, 25f), (SpanishText.Active ? "MEJORES JUGADORES " : "ЛУЧШИЕ ИГРОКИ ") + HOFDataToStr.GetData(month, year).ToUpper(), 14, "#ffffff_Micra");
		if (leftArrow)
		{
			if (ui.Button(new Vector2(115f, 0f), TabArrows[0], TabArrows[1], TabArrows[0], string.Empty).Clicked)
			{
				Main.AddDatabaseRequest<HallOfFameRequest>(new object[2] { this, 1 });
			}
			ui.TextField(new Rect(100f, 33f, 100f, 25f), HOFDataToStr.GetData(month - 1, year), 9, "#a1a1a1_Tahoma", TextAnchor.UpperCenter);
		}
		if (rightArrow)
		{
			if (ui.Button(new Vector2(630f, 0f), TabArrows[2], TabArrows[3], TabArrows[2], string.Empty).Clicked)
			{
				Main.AddDatabaseRequest<HallOfFameRequest>(new object[2] { this, 2 });
			}
			ui.TextField(new Rect(610f, 33f, 100f, 25f), HOFDataToStr.GetData(month + 1, year), 9, "#a1a1a1_Tahoma", TextAnchor.UpperCenter);
		}
		ui.TextField(new Rect(260f, 33f, 270f, 25f), "Зачисление в зал славы происходит  в конце каждого месяца", 9, "#a1a1a1_Tahoma", TextAnchor.UpperCenter);
	}

	private void DrawUnits()
	{
		for (int i = 0; i < units.Count; i++)
		{
			units[i].Show();
		}
	}

	public override void OnInitialized()
	{
	}

	public override void OnDestroy()
	{
	}

	public override void Clear()
	{
		base.Clear();
	}

	public override void Register()
	{
		EventFactory.Register("ShowHallOfFameGUI", this);
		EventFactory.Register("HideHallOfFameGUI", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.color = Colors.alpha(Color.white, 0.9f * visibility);
		ui.PictureSized(new Vector2(0f, 0f), gui.black, new Vector2(CW.Port.Display.width, CW.Port.Display.height));
		ui.color = Colors.alpha(ui.color, visibility);
		Rect rect = new Rect((CW.Port.Display.width - gui.Width) / 2, (CW.Port.Display.height - gui.Height) / 2, Width, Height);
		ui.BeginGroup(rect, windowID != gui.FocusedWindow);
		ExitWindowButton();
		ui.TextField(new Rect(0f, 0f, 100f, 20f), "ЗАЛ СЛАВЫ", 16, "#ffffff", TextAnchor.UpperCenter);
		DrawingTab();
		DrawUnits();
		ui.EndGroup();
	}
}
