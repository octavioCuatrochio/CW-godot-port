using System.Collections;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/SplashGUI")]
internal class SplashGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public static SplashGUI I;

	public Texture2D[] button;

	public Texture2D splash;

	public Texture2D splash_black;

	public Texture2D krutilka_small;

	public static Texture2D downloadedSplash;

	public UiStyle FbBtn = new UiStyle();

	public UiStyle VkBtn = new UiStyle();

	public UiStyle MrBtn = new UiStyle();

	private Texture2D wwwTexture;

	private Alpha buttonA = new Alpha();

	private Alpha texA = new Alpha();

	private Alpha splashAlpha = new Alpha();

	public override int Width => 800;

	public override int Height => 600;

	[Obfuscation(Exclude = true)]
	public void StartSplash(object obj)
	{
		Show(0.5f, 0f);
		buttonA.Show(0.5f, 0f);
		texA.Show(0.5f, 0f);
	}

	public void DownloadSplash()
	{
		CW.Port.Routine.Start(this, downloadSplash());
	}

	public static async CW.Port.Routine downloadSplash()
	{
		string splashPicName = ((!CVars.IsStandaloneRealm) ? "splash.jpg" : "splash_client.jpg");
		CW.Port.WebRequest www = new CW.Port.WebRequest(WWWUtil.rootWWWNoExtension(splashPicName));
		await www;
		if (www != null && www.error == null)
		{
			await CW.Port.Wait.Seconds(1f);
			downloadedSplash = www.texture;
			await CW.Port.Wait.Seconds(2f);
			www.Dispose();
			www = null;
		}
	}

	protected override void Awake()
	{
		base.Awake();
		splashAlpha.Hide(0f, 0f);
		I = this;
	}

	public override void MainInitialize()
	{
		isRendering = true;
		base.MainInitialize();
	}

	public override void Register()
	{
		EventFactory.Register("StartSplash", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (!Visible)
		{
			return;
		}
		if (downloadedSplash != null && splash != downloadedSplash)
		{
			splash = downloadedSplash;
			splashAlpha.Show(0.3f, 0f);
		}
		ui.color = new Color(1f, 1f, 1f, visibility);
		ui.DrawTexture(new Rect(-10f, -10f, CW.Port.Display.width + 20, CW.Port.Display.height + 20), splash_black);
		ui.color = new Color(1f, 1f, 1f, texA.visibility * visibility);
		ui.BeginGroup(new Rect((float)(CW.Port.Display.width / 2 - splash.width / 2) + rect.x, (float)(CW.Port.Display.height / 2 - splash.height / 2) + rect.y, splash.width, splash.height));
		float a = ui.color.a;
		ui.color = new Color(1f, 1f, 1f, splashAlpha.visibility * visibility);
		ui.Picture(new Vector2(0f, 0f), splash);
		ui.color = new Color(1f, 1f, 1f, a);
		ui.EndGroup();
		ui.BeginGroup(new Rect(CW.Port.Display.width / 2 - 100, CW.Port.Display.height / 2 - gui.Height / 2, gui.Width, gui.Height), isDisable: false);
		int num = 400;
		if (LoadProfile.profileLoaded && buttonA.Visible && Main.reloads < 4)
		{
			ui.color = new Color(1f, 1f, 1f, buttonA.visibility * visibility);
			// port: after a launcher login START is pressed for the player (the launcher hides this screen)
			if ((ui.Button(new Vector2(8f, num - 6), button[0], button[1], button[1], string.Empty).Clicked && buttonA.MaxVisible) || CVars.realm == "ag" || (CW.Port.Launcher.AutoStart && buttonA.MaxVisible))
			{
				Memory.Snapshot();
				LoadProfile.splashScreenOn = false;
				Hide();
				buttonA.Hide(0.5f, 0f);
			}
			ui.TextField(new Rect(8f, num - 4, button[1].width, button[1].height), Language.StartGame, 25, "#FFFFFF", TextAnchor.MiddleCenter);
			ui.TextField(new Rect(8f, num - 5, button[1].width, button[1].height), Language.StartGame, 25, "#000000", TextAnchor.MiddleCenter);
		}
		else if (Main.reloads < 4 && (CW.Port.GameTime.realtimeSinceStartup) < 120f)
		{
			float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
			Vector2 vector = new Vector2(21f, num + 8);
			ui.RotateGUI(angle, new Vector2(vector.x + (float)(krutilka_small.width / 2), vector.y + (float)(krutilka_small.height / 2)));
			ui.Picture(new Vector2(vector.x, vector.y), krutilka_small);
			ui.RotateGUI(0f, Vector2.zero);
			ui.TextField(new Rect(19f, num - 2, button[1].width, button[1].height), Language.LoadingProfile, 18, "#FFFFFF", TextAnchor.MiddleCenter);
		}
		else
		{
			ui.TextField(new Rect(5f, num - 2, button[1].width, button[1].height), Language.LoadingProfileFailed, 18, "#FF0000", TextAnchor.MiddleCenter);
			ui.TextField(new Rect(5f, num + 40, button[1].width, button[1].height), Language.LoadingProfileCheckConnection, 16, "#FFFFFF", TextAnchor.MiddleCenter);
			ui.TextField(new Rect(5f, num + 55, button[1].width, button[1].height), Language.LoadingProfileCheckSoftware, 16, "#FFFFFF", TextAnchor.MiddleCenter);
			ui.TextField(new Rect(5f, num + 70, button[1].width, button[1].height), Language.LoadingProfileReloadApplication, 16, "#FFFFFF", TextAnchor.MiddleCenter);
		}
		ui.EndGroup();
		if (!CVars.IsStandaloneRealm && !(CVars.realm == "fb") && !(CVars.realm == "kg") && !(CVars.realm == "omega"))
		{
			return;
		}
		float width = ui.CalcWidth("Privacy policy", MainGUI.Instance.fontDNC57, 14);
		Rect position = new Rect(5f, CW.Port.Display.height - 20, width, 30f);
		ui.TextLabel(position, "Privacy policy", 14, (!position.Contains(ui.MousePosition)) ? "#999999" : "#ffffff");
		if (ui.Button(position, string.Empty, CWGUI.p.EmptyButton))
		{
			if (CVars.IsStandaloneRealm)
			{
				Godot.OS.ShellOpen("http://contractwarsgame.com/privacy.html");
				return;
			}
		}
	}

	public override void OnDestroy()
	{
		if ((bool)wwwTexture)
		{
			Object.DestroyImmediate(wwwTexture, allowDestroyingAssets: true);
			wwwTexture = null;
		}
	}
}
