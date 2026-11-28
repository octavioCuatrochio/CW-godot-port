using System.Collections.Generic;
using G = Godot;

namespace CW.UI
{
	/// Loading screen (LoadingGUI), ui/LoadingGUI.tscn. Port of LoadingGUI.GameGUI, shown where the game called it:
	/// Forms.GameGUI (in-match HUD pass) and LateGUI while Main.IsGameLoading.
	public partial class LoadingView : UiView
	{
		[G.Export] public G.Texture2D CancelIdle, CancelOver;

		G.TextureRect m_Black, m_Splash, m_Mouse, m_Spinner;
		G.Control m_Group, m_Debug;
		G.Label m_ReadyBg, m_Ready, m_Percent, m_Kb, m_Hint;
		UiButton m_Cancel;
		readonly List<G.Label> m_DebugLabels = new();
		LoadingGUI m_Form;
		int m_ToDownload, m_DownloadProgress;

		public override void _Ready()
		{
			m_Black = GetNode<G.TextureRect>("Black"); m_Splash = GetNode<G.TextureRect>("LevelSplash");
			m_Group = GetNode<G.Control>("Group");
			m_Mouse = m_Group.GetNode<G.TextureRect>("Mouse"); m_Spinner = m_Group.GetNode<G.TextureRect>("Spinner");
			m_ReadyBg = m_Group.GetNode<G.Label>("ReadyBg"); m_Ready = m_Group.GetNode<G.Label>("Ready");
			m_Percent = m_Group.GetNode<G.Label>("Percent"); m_Kb = m_Group.GetNode<G.Label>("Kb"); m_Hint = m_Group.GetNode<G.Label>("Hint");
			m_Debug = m_Group.GetNode<G.Control>("Debug");
			m_Cancel = new UiButton { Idle = CancelIdle, Over = CancelOver, Text = "", Position = new G.Vector2(692f, 23f) };
			m_Cancel.Clicked += () => m_Form?.CancelLoading();
			m_Group.AddChild(m_Cancel);
		}

		protected override void GuiFrame()
		{
			m_Form ??= UiRoot.Find<LoadingGUI>();
			var f = m_Form;
			var main = MainGUI.Instance;
			bool called = f != null && main != null && main.isRendering
				&& ((Main.IsGameLoading) || (UiRoot.HudVisible && f.isRendering));
			bool show = called && (f.Visible || f.BackgroundAlpha.Visible) && Main.HostInfo != null;
			Visible = show;
			if (!show) return;

			int W = (int)Size.X, H = (int)Size.Y;
			var tint = new G.Color(1f, 1f, 1f, f.BackgroundAlpha.visibility);
			m_Black.Position = new G.Vector2(-10f, -10f); m_Black.Size = new G.Vector2(W + 20, H + 20); m_Black.Modulate = tint;
			m_Splash.Visible = f.isLoaded && f.loadedBG != null;
			if (m_Splash.Visible)
			{
				var tex = f.loadedBG.GodotTexture;
				m_Splash.Texture = tex;
				int bw = f.loadedBG.width, bh = f.loadedBG.height;
				m_Splash.Position = new G.Vector2(W / 2 - bw / 2, H / 2 - bh / 2);
				m_Splash.Size = new G.Vector2(bw, bh);
				m_Splash.Modulate = tint;
			}
			m_Group.Position = new G.Vector2(W / 2 - main.Width / 2, H / 2 - main.Height / 2);
			m_Group.Modulate = tint;

			bool connected = f.Connected;
			m_Mouse.Visible = m_ReadyBg.Visible = m_Ready.Visible = connected;
			m_Spinner.Visible = m_Percent.Visible = m_Kb.Visible = !connected;
			m_Debug.Visible = false;
			m_Cancel.Visible = false;
			if (connected)
			{
				var ms = m_Mouse.Texture.GetSize();
				string ready = Language.Ready.ToUpper() + "!";
				UiText.PlaceStyled(m_ReadyBg, ready, 649f, 507f, ms.X, ms.Y);
				UiText.PlaceStyled(m_Ready, ready, 649f, 506f, ms.X, ms.Y);
				f.ReadyInput();
			}
			else
			{
				// angle = 180 * realtimeSinceStartup * 1.5; RotateGUI(angle, spinner centre)
				m_Spinner.RotationDegrees = 180f * UnityEngine.Time.realtimeSinceStartup * 1.5f;
				int num = m_ToDownload != 0 ? (int)((float)m_DownloadProgress / m_ToDownload * 100f) : 100;
				UiText.Field(m_Percent, num + "%", 11, "#b1b0b1_Micra", G.Colors.White);
				UiText.Place(m_Percent, 562f, 522f, 100f, 50f, UnityEngine.TextAnchor.UpperRight, true);
				var dls = SingletoneForm<Loader>.Instance.DownloadersForLoadingGui;
				m_ToDownload = 0; m_DownloadProgress = 0;
				bool debug = CVars.n_httpDebug && (Main.UserInfo.userID == -13 || CW.Net.GameNet.Address(CW.Net.GameNet.Player) == "192.168.1.5" || Main.UserInfo.Permission >= EPermission.Admin);
				m_Debug.Visible = debug;
				int used = 0;
				for (int i = 0; i < dls.Count; i++)
				{
					var d = dls[i];
					if (debug)
					{
						float y = 370f - i * 31f;
						Debug(ref used, d.FileNameWithoutExtension, y + 1f, "#000000", UnityEngine.TextAnchor.MiddleLeft);
						Debug(ref used, d.FileNameWithoutExtension, y, "#11FF11", UnityEngine.TextAnchor.MiddleLeft);
					}
					m_ToDownload += (int)(d.FileSize / 1024f);
					m_DownloadProgress += (int)(d.DownloadedSize / 1024f);
					if (debug && !d.Finished)
					{
						float y = 370f - i * 31f;
						string t = (int)(d.DownloadedSize / 1024f) + "/" + (int)(d.FileSize / 1024f) + " kb at " + (int)(d.RatePerSecond / 1024f) + " kbps";
						Debug(ref used, t, y + 1f, "#000000", UnityEngine.TextAnchor.MiddleRight);
						Debug(ref used, t, y, "#11FF11", UnityEngine.TextAnchor.MiddleRight);
					}
				}
				for (int i = used; i < m_DebugLabels.Count; i++) m_DebugLabels[i].Visible = false;
				UiText.Field(m_Kb, m_DownloadProgress + " / " + m_ToDownload + " KB", 10, "#b1b0b1_Tahoma", G.Colors.White);
				UiText.Place(m_Kb, 562f, 520f, 100f, 50f, UnityEngine.TextAnchor.MiddleRight, true);
				m_Cancel.Visible = SingletoneForm<Loader>.Instance.CanBeCanceled;
			}
			string hint = Globals.I.hints[f.HintIndex];
			UiText.Field(m_Hint, hint, 18, "#ffffff", G.Colors.White);
			UiText.Place(m_Hint, 43f, 506f, 540f, 49f, UnityEngine.TextAnchor.UpperLeft, true);
		}

		/// one debug TextField (470, y, 300, 30) size 16
		void Debug(ref int used, string text, float y, string color, UnityEngine.TextAnchor a)
		{
			if (used == m_DebugLabels.Count)
			{
				var l = new G.Label { MouseFilter = MouseFilterEnum.Ignore };
				m_Debug.AddChild(l); m_DebugLabels.Add(l);
			}
			var lab = m_DebugLabels[used++];
			lab.Visible = true;
			UiText.Field(lab, text, 16, color, G.Colors.White);
			UiText.Place(lab, 470f, y, 300f, 30f, a, true);
		}
	}
}
