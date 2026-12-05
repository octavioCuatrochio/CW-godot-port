using System.Threading;
using System.Threading.Tasks;
using G = Godot;

namespace CW.Port
{
	/// The update popup (Updater): at start the launcher asks GitHub for a newer release; if there is one (and the player
	/// didn't skip that version) it offers Update now / Later / Skip this version. Update now downloads, checks and unpacks
	/// it with a progress bar, then the game quits, the files are replaced and it starts again.
	public partial class Launcher
	{
		Task<Updater.Release> m_UpdateCheck;
		Updater.Release m_Update;
		readonly Updater m_Updater = new();
		string m_SkipUpdate;   // launcher.json skipUpdate: the release tag the player chose to skip
		G.Control m_UpdateDialog;
		G.Label m_UpdateStatus;
		G.ProgressBar m_UpdateProgress;
		G.Button m_UpdateNow, m_UpdateLater, m_UpdateSkip, m_UpdatePage;
		bool m_UpdateInstalling, m_UpdateApplied;

		bool UpdateDialogOpen => m_UpdateDialog != null && m_UpdateDialog.Visible;

		void StartUpdateCheck()
		{
			if (Updater.Enabled) m_UpdateCheck = Task.Run(Updater.CheckAsync);
		}

		void TickUpdate()
		{
			if (m_UpdateCheck is { IsCompleted: true } t)
			{
				m_UpdateCheck = null;
				m_Update = t.Result;
				if (m_Update != null && m_Update.Tag != m_SkipUpdate && m_Stage is not (Stage.Starting or Stage.SigningIn or Stage.Loading or Stage.Leaving))
					ShowUpdateDialog();
			}
			if (!m_UpdateInstalling) return;

			long total = Interlocked.Read(ref m_Updater.BytesTotal), done = Interlocked.Read(ref m_Updater.BytesDone);
			if (total > 0) m_UpdateProgress.Value = 100.0 * done / total;
			if (m_Updater.Busy)
			{
				string step = SpanishText.L(m_Updater.Step);
				SetStatus(m_UpdateStatus, total > 0 && done > 0 ? $"{step}  {Mb(done)} / {Mb(total)}" : step, G.Colors.White);
				return;
			}
			m_UpdateInstalling = false;
			if (m_Updater.Ready && !m_UpdateApplied)
			{
				m_UpdateApplied = true;
				SetStatus(m_UpdateStatus, SpanishText.L("Installing… the game restarts by itself."), Green);
				m_UpdateLater.Disabled = true;
				if (m_Updater.Apply()) { m_Files.Cancel(); GetTree().CreateTimer(0.6).Timeout += () => GetTree().Quit(); return; }
				m_UpdateApplied = false;
			}
			// failed or cancelled: say why, offer the release page (a manual download) and a retry
			SetStatus(m_UpdateStatus, m_Updater.Error ?? "", Red);
			m_UpdateProgress.Visible = false;
			m_UpdateNow.Disabled = false;
			m_UpdateNow.Text = SpanishText.L("Try again").ToUpperInvariant();
			m_UpdateSkip.Visible = true;
			m_UpdatePage.Visible = true;
			m_UpdateLater.Text = SpanishText.L("Later").ToUpperInvariant();
		}

		void ShowUpdateDialog()
		{
			if (m_UpdateDialog == null) BuildUpdateDialog();
			m_UpdateDialog.Visible = true;
			m_UpdateNow.GrabFocus();
		}

		void BuildUpdateDialog()
		{
			var shade = FullRect(new G.ColorRect { Color = new G.Color(0, 0, 0, 0.6f), MouseFilter = G.Control.MouseFilterEnum.Stop });
			var center = FullRect(new G.CenterContainer());
			shade.AddChild(center);
			var panel = new G.PanelContainer { CustomMinimumSize = new G.Vector2(720, 0) };
			panel.AddThemeStyleboxOverride("panel", Box(new G.Color(0.05f, 0.055f, 0.065f, 0.97f), new G.Color(Gold.R, Gold.G, Gold.B, 0.5f), 22));
			center.AddChild(panel);
			var col = new G.VBoxContainer();
			col.AddThemeConstantOverride("separation", 12);
			panel.AddChild(col);

			var title = Text(SpanishText.L("Update available"), 19);
			title.AddThemeColorOverride("font_color", Gold);
			col.AddChild(title);
			col.AddChild(Text(SpanishText.F("Version {0} is out (you have {1}). Update now? The game downloads it and restarts by itself.", m_Update.Version, Updater.CurrentVersion), 15));
			m_UpdateProgress = new G.ProgressBar { MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new G.Vector2(0, 10), Visible = false };
			col.AddChild(m_UpdateProgress);
			m_UpdateStatus = Text("", 14);
			col.AddChild(m_UpdateStatus);

			var buttons = new G.HBoxContainer();
			buttons.AddThemeConstantOverride("separation", 10);
			col.AddChild(buttons);
			m_UpdateNow = Btn(buttons, "Update now", StartUpdate, primary: true);
			m_UpdatePage = Btn(buttons, "Open download page", () => G.OS.ShellOpen(m_Update.PageUrl ?? Updater.ReleasesPage));
			m_UpdatePage.Visible = false;
			m_UpdateSkip = Btn(buttons, "Skip this version", () => { m_SkipUpdate = m_Update.Tag; SaveConfig(); CloseUpdateDialog(); });
			m_UpdateLater = Btn(buttons, "Later", () => { if (m_UpdateInstalling) m_Updater.Cancel(); else CloseUpdateDialog(); });

			m_UpdateDialog = shade;
			m_Root.AddChild(shade);
		}

		void StartUpdate()
		{
			if (m_UpdateInstalling || m_UpdateApplied) return;
			m_UpdateInstalling = true;
			m_UpdateNow.Disabled = true;
			m_UpdateSkip.Visible = false;
			m_UpdatePage.Visible = false;
			m_UpdateLater.Text = SpanishText.L("Cancel").ToUpperInvariant();
			m_UpdateProgress.Value = 0;
			m_UpdateProgress.Visible = true;
			SetStatus(m_UpdateStatus, "", G.Colors.White);
			m_Updater.StartInstall(m_Update);
		}

		void CloseUpdateDialog()
		{
			if (m_UpdateInstalling || m_UpdateApplied) return;
			m_UpdateDialog.Visible = false;
		}
	}
}
