using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CW.Net;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/LoadingGUI")]
internal class LoadingGUI : Form
{
	public static LoadingGUI I;

	public Texture2D loadedBG;

	public bool isLoaded;

	private Alpha textureAlpha1 = new Alpha();

	private float angle;

	private bool connected;

	private int randomHintIndex;

	private int ToDownload;

	private int DownloadProgress;

	private Alpha backgroundAlpha = new Alpha();

	[Obfuscation(Exclude = true)]
	private void ShowLoading(object obj)
	{
		if (Main.UserInfo.settings.graphics.EnableFullScreenInBattle && !CW.Port.Display.fullScreen)
		{
			Utility.SetResolution(Main.UserInfo.settings.resolution.width, Main.UserInfo.settings.resolution.height, fullScreen: true);
		}
		CW.Port.Invokes.InvokeRepeating(this, "LoadNewHint", 10f, 10f);
		Show(0.5f, 0f);
		CW.Port.Routine.Start(this, downloadBG());
		backgroundAlpha.Show(0f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void HideLoading(object obj)
	{
		backgroundAlpha.Show(1f, 0f);
		CW.Port.Invokes.CancelInvoke(this, "LoadNewHint");
		Hide();
	}

	private async CW.Port.Routine downloadBG()
	{
		string url = WWWUtil.levelsplashWWW(((Maps)Main.HostInfo.MapIndex).ToString());
		string hcurl = WWWUtil.levelsplashWWW("hardcore").ToString();
		CW.Port.WebRequest www = new CW.Port.WebRequest(url);
		CW.Port.WebRequest hcwww = new CW.Port.WebRequest(hcurl);
		await www;
		await hcwww;
		if (Peer.HardcoreMode && hcwww != null && hcwww.error == null)
		{
			await CW.Port.Wait.Seconds(1f);
			loadedBG = hcwww.texture;
			isLoaded = true;
			textureAlpha1.Show(1f, 0f);
			await CW.Port.Wait.Seconds(5f);
			textureAlpha1.Hide(1f, 0f);
			hcwww.Dispose();
			hcwww = null;
		}
		if (www != null && www.error == null)
		{
			await CW.Port.Wait.Seconds(1f);
			loadedBG = www.texture;
			isLoaded = true;
			textureAlpha1.Show(1f, 0f);
			await CW.Port.Wait.Seconds(2f);
			www.Dispose();
			www = null;
		}
	}

	[Obfuscation(Exclude = true)]
	private void LoadNewHint()
	{
		randomHintIndex = (int)((float)Random.Range(0, Globals.I.hints.Length) + 0.5f);
	}

	public override void MainInitialize()
	{
		I = this;
		isRendering = true;
		base.MainInitialize();
	}

	public override void Register()
	{
		EventFactory.Register("ShowLoading", this);
		EventFactory.Register("HideLoading", this);
	}

	// drawn by the native view (ui/LoadingGUI.tscn, CW.UI.LoadingView); GameGUI ran from Forms.GameGUI and, while the
	// level loads, from LateGUI
	internal Alpha BackgroundAlpha => backgroundAlpha;

	internal bool Connected => connected;

	internal int HintIndex => randomHintIndex;

	/// GameGUI's click-to-continue (connected): once per frame
	internal void ReadyInput()
	{
		if (CW.Port.GameInput.GetMouseButtonDown(0) && MaxVisible && SingletoneForm<Loader>.Instance.IsGameLoaded)
		{
			Hide();
			backgroundAlpha.Hide(0.5f, 0f);
			CW.Port.Invokes.CancelInvoke(this, "LoadNewHint");
			SingletoneForm<Loader>.Instance.IsGameLoadedAndClicked = true;
			if (Peer.ClientGame.IsTeamGame)
			{
				EventFactory.Call("ShowTeamChoose", 1f);
				SpectactorGUI.I.teamChoosing = true;
			}
			SpectactorGUI.I.timeFirstSpawn = (CW.Port.GameTime.realtimeSinceStartup) + 0.3f;
		}
	}

	/// GameGUI's cancel button (server_window close)
	internal void CancelLoading()
	{
		Peer.Disconnect(unloadAll: true);
		isLoaded = false;
		EventFactory.Call("ShowInterface");
	}

	public override void OnConnected()
	{
		connected = true;
	}

	public override void OnDisconnect()
	{
		connected = false;
		isLoaded = false;
		Hide();
	}
}
