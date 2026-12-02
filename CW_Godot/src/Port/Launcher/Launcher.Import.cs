using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using G = Godot;

namespace CW.Port
{
	/// Bringing a profile over from the original Contract Wars servers, on the Remastered server (MasterServer).
	///  - Not registered here (the game's login answered 2001): offer Import my profile (/v1/auth/import, the typed email +
	///    password used once) or Start fresh (/v1/auth/register). Either way the account gets those credentials, then the
	///    login is sent again.
	///  - Wrong original email/password: say so, keep Import available to retry, and offer Start fresh — a fresh account can
	///    still import later.
	///  - Import later: a fresh account (one this launcher started fresh, tracked in launcher.json importPending) is offered
	///    the import again the next time it logs in here (/v1/account/import, before the game loads the profile).
	public partial class Launcher
	{
		G.Control m_ImportDialog;
		G.Label m_ImportTitle, m_ImportStatus, m_ImportTypeHint;
		G.Button m_ImportBtn, m_FreshBtn, m_ImportCancel;
		(string mail, string pass, bool remember) m_LastLogin;
		readonly HashSet<string> m_ImportPending = new();   // emails this launcher created fresh: offer import on next login
		Task<(bool ok, string message, int code, string token)> m_ImportTask;
		enum ImportKind { None, NewImport, NewFresh, Later }
		ImportKind m_ImportKind;
		bool m_ImportLaterMode;   // the dialog is the "import later" offer for an existing fresh account

		void BuildImportDialog()
		{
			var shade = FullRect(new G.ColorRect { Color = new G.Color(0, 0, 0, 0.6f), MouseFilter = G.Control.MouseFilterEnum.Stop, Visible = false });
			var center = FullRect(new G.CenterContainer());
			shade.AddChild(center);
			var panel = new G.PanelContainer { CustomMinimumSize = new G.Vector2(620, 0) };
			panel.AddThemeStyleboxOverride("panel", Box(new G.Color(0.05f, 0.055f, 0.065f, 0.97f), new G.Color(0.95f, 0.66f, 0.22f, 0.5f), 22));
			center.AddChild(panel);
			var col = new G.VBoxContainer();
			col.AddThemeConstantOverride("separation", 12);
			panel.AddChild(col);

			m_ImportTitle = Text("", 19);
			m_ImportTitle.AddThemeColorOverride("font_color", Gold);
			col.AddChild(m_ImportTitle);
			col.AddChild(Text("Do you want to bring your progress from the original Contract Wars servers?", 15));
			// what to type: the popup uses whatever email + password are in the login fields behind it
			m_ImportTypeHint = Text("Enter your original Contract Wars email and password in the fields on the login screen, then press Import.", 13);
			m_ImportTypeHint.AddThemeColorOverride("font_color", Gold);
			col.AddChild(m_ImportTypeHint);
			var consent = Text("IMPORT MY PROFILE: this server uses the email and password you entered once, to sign in to the original servers " +
				"and copy your profile (level, stats, money, weapons and mastery). They are not kept for anything else: this server stores " +
				"only a salted hash of your password, which becomes your password here too. Clan membership does not carry over.", 13);
			consent.AddThemeColorOverride("font_color", Grey);
			col.AddChild(consent);
			var fresh = Text("START FRESH: a new profile on this server with this email and password.", 13);
			fresh.AddThemeColorOverride("font_color", Grey);
			col.AddChild(fresh);
			m_ImportStatus = Text("", 14);
			col.AddChild(m_ImportStatus);

			var buttons = new G.HBoxContainer();
			buttons.AddThemeConstantOverride("separation", 10);
			col.AddChild(buttons);
			m_ImportBtn = Btn(buttons, "Import my profile", OnImportPrimary, primary: true);
			m_FreshBtn = Btn(buttons, "Start fresh", OnImportSecondary);
			m_ImportCancel = Btn(buttons, "Cancel", CloseImportDialog);

			m_ImportDialog = shade;
			m_Root.AddChild(shade);
		}

		/// the game's login failed with 2001 (no account here): offer import / start fresh
		void ShowImportDialog()
		{
			if (m_ImportDialog == null) BuildImportDialog();
			m_ImportLaterMode = false;
			m_ImportTitle.Text = SpanishText.F("No account for {0} on {1}", m_LastLogin.mail, Current.Name);
			m_ImportTypeHint.Text = "Enter your original Contract Wars email and password in the fields on the login screen, then press Import.";
			m_FreshBtn.Text = "START FRESH";
			if (string.IsNullOrEmpty(m_LastLogin.pass))
				SetStatus(m_ImportStatus, "Type your password on the login page first (a saved password can't be used here).", Red);
			else SetStatus(m_ImportStatus, "", G.Colors.White);
			SetImportButtons(!string.IsNullOrEmpty(m_LastLogin.pass));
			m_ImportDialog.Visible = true;
			SetStatus(m_LoginStatus, "", G.Colors.White);
		}

		/// a fresh account that never imported, logging in again: offer to import now (before the game loads the profile).
		/// Returns true if the offer was shown (login should wait).
		bool MaybeOfferImportLater()
		{
			if (IsOfficial || string.IsNullOrEmpty(m_LastLogin.pass) || !m_ImportPending.Contains(m_LastLogin.mail)) return false;
			if (m_ImportDialog == null) BuildImportDialog();
			m_ImportLaterMode = true;
			m_ImportTitle.Text = "Import your original progress?";
			m_ImportTypeHint.Text = "Put your ORIGINAL Contract Wars password in the password field on the login screen (it may differ from your " +
				"password here), then press Import. Keep fresh continues with your current profile.";
			m_FreshBtn.Text = "KEEP FRESH";
			SetStatus(m_ImportStatus, "", G.Colors.White);
			SetImportButtons(true);
			m_ImportDialog.Visible = true;
			SetStatus(m_LoginStatus, "", G.Colors.White);
			return true;
		}

		void OnImportPrimary()   // "Import my profile"
		{
			if (m_ImportLaterMode) StartImportLater();
			else StartAccountCreate(import: true);
		}

		void OnImportSecondary()   // "Start fresh" / "Keep fresh"
		{
			if (m_ImportLaterMode)
			{
				// keep the current fresh profile: stop offering import for this account and continue the login
				m_ImportPending.Remove(m_LastLogin.mail); SaveConfig();
				m_ImportDialog.Visible = false;
				ContinueLoginAfterImport();
			}
			else StartAccountCreate(import: false);
		}

		void SetImportButtons(bool on)
		{
			m_ImportBtn.Disabled = !on;
			m_FreshBtn.Disabled = !on;
			m_ImportCancel.Disabled = m_ImportTask != null;
		}

		void CloseImportDialog()
		{
			if (m_ImportTask != null) return;
			m_ImportDialog.Visible = false;
			SetStatus(m_LoginStatus, "", G.Colors.White);
			m_Password.GrabFocus();
		}

		/// not-registered flow: create the account (import from the original servers, or fresh) with the typed credentials
		void StartAccountCreate(bool import)
		{
			if (m_ImportTask != null || string.IsNullOrEmpty(m_LastLogin.pass)) return;
			m_ImportKind = import ? ImportKind.NewImport : ImportKind.NewFresh;
			var body = new JsonObject { ["email"] = m_LastLogin.mail, ["password"] = m_LastLogin.pass };
			if (import) body["consent"] = true;
			string url = WebArchive.ServerBase + (import ? "/v1/auth/import" : "/v1/auth/register");
			SetStatus(m_ImportStatus, import ? "Signing in to the original servers and copying your profile…" : "Creating your account…", G.Colors.White);
			m_ImportTask = Task.Run(() => PostJson(url, body.ToJsonString()));
			SetImportButtons(false);
		}

		/// import-later: log in to /v1 for a token, then import an original profile into this existing fresh account
		void StartImportLater()
		{
			if (m_ImportTask != null || string.IsNullOrEmpty(m_LastLogin.pass)) return;
			m_ImportKind = ImportKind.Later;
			string baseUrl = WebArchive.ServerBase, mail = m_LastLogin.mail, origPass = m_LastLogin.pass;
			SetStatus(m_ImportStatus, "Signing in to the original servers and copying your profile…", G.Colors.White);
			m_ImportTask = Task.Run(() => ImportLaterCall(baseUrl, mail, origPass));
			SetImportButtons(false);
		}

		/// /v1/auth/login (remaster account) -> token, then /v1/account/import (original creds used once). The player's
		/// remaster password is what they just logged in with; the original password is taken from the same field, so they
		/// type their original password there before pressing Import.
		static async Task<(bool ok, string message, int code, string token)> ImportLaterCall(string baseUrl, string mail, string origPass)
		{
			var login = await PostJson(baseUrl + "/v1/auth/login", new JsonObject { ["email"] = mail, ["password"] = origPass }.ToJsonString());
			string token = login.token;
			if (string.IsNullOrEmpty(token)) return (false, SpanishText.L("couldn't sign in to your account here"), login.code, null);
			return await PostJson(baseUrl + "/v1/account/import",
				new JsonObject { ["consent"] = true, ["origEmail"] = mail, ["origPassword"] = origPass }.ToJsonString(), token);
		}

		static async Task<(bool ok, string message, int code, string token)> PostJson(string url, string json, string bearer = null)
		{
			try
			{
				using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(60) };
				using var content = new System.Net.Http.StringContent(json, System.Text.Encoding.UTF8, "application/json");
				using var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, url) { Content = content };
				if (bearer != null) req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
				using var res = await http.SendAsync(req);
				string text = await res.Content.ReadAsStringAsync();
				JsonNode j = null;
				try { j = JsonNode.Parse(text); } catch (System.Text.Json.JsonException) { }
				if (res.IsSuccessStatusCode) return (true, j?["nick"]?.ToString() ?? "", 0, j?["token"]?.ToString());
				return (false, j?["error"]?.ToString() ?? SpanishText.F("the server answered {0}", (int)res.StatusCode), (int?)j?["code"] ?? 0, null);
			}
			catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException)
			{
				return (false, SpanishText.L("no answer from the server"), 0, null);
			}
		}

		/// every frame (TickLogin): the account request finished -> continue, or say what went wrong
		void TickImport()
		{
			if (m_ImportTask == null || !m_ImportTask.IsCompleted) return;
			var (ok, message, code, _) = m_ImportTask.Result;
			var kind = m_ImportKind;
			m_ImportTask = null;
			if (!ok)
			{
				// wrong original email/password: offer to start fresh instead, and say the profile can still be imported later
				if ((kind == ImportKind.NewImport || kind == ImportKind.Later) && code == 1001)
				{
					SetStatus(m_ImportStatus, m_ImportLaterMode
						? "The original servers didn't accept that password. Put your original Contract Wars password in the password field and press Import, or Keep fresh."
						: "The original servers didn't accept that email and password. Check them and press Import to try again, or press Start fresh to " +
						  "create a new account with this email now — a fresh account can still import later, the next time you log in here.", Gold);
					SetImportButtons(true);
					return;
				}
				SetStatus(m_ImportStatus, SpanishText.L(kind == ImportKind.NewFresh ? "Couldn't create the account: " : "Import failed: ") + message + ".", Red);
				SetImportButtons(true);
				return;
			}
			// success
			if (kind == ImportKind.NewFresh) { m_ImportPending.Add(m_LastLogin.mail); SaveConfig(); }   // a fresh account may import later
			else m_ImportPending.Remove(m_LastLogin.mail);                                               // imported: no longer pending
			m_ImportDialog.Visible = false;
			if (kind == ImportKind.Later)
			{
				SetStatus(m_LoginStatus, "Profile imported. Loading…", Green);
				ContinueLoginAfterImport();
				return;
			}
			SetStatus(m_LoginStatus, SpanishText.L(kind == ImportKind.NewImport ? "Profile imported" : "Account created") + (message.Length > 0 ? $" ({message})" : "") + SpanishText.L(". Signing in…"), Green);
			m_Email.Text = m_LastLogin.mail;
			m_Password.Text = m_LastLogin.pass;
			m_Remember.ButtonPressed = m_LastLogin.remember;
			SetStage(Stage.Login);
			ProceedLogin();   // not OnLogin(): a just-created fresh account would otherwise be re-offered the import
		}
	}
}
