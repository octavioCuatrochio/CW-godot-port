using System;

namespace CW.Dev
{
	/// Diagnostic environment switches, all in one place (read once at start). None changes game behaviour unless set.
	/// Game features that are configured by environment live with the game root instead (CW_LOGIN_EMAIL / CW_LOGIN_PASS: CWBoot).
	internal static class DevFlags
	{
		static string Env(string n) => Environment.GetEnvironmentVariable(n);
		/// CW_NETLOG=1: network trace lines ([net]), a 5 s heartbeat with the server's view of every player (adds the dev harness)
		internal static readonly bool NetLog = Env("CW_NETLOG") == "1";
		/// CW_SHOW_REALM=1: draw the login dialog's unused "Actual"/"Vanilla" backend switch (PopupGUI.RealmSwitcher, never called by the game) to check its label
		internal static readonly bool ShowRealm = Env("CW_SHOW_REALM") == "1";
		/// CW_UIDEBUG=1|2[:Form]|3: native UI traces (form views; 2 = node dump of one form; 3 = button input)
		internal static readonly string UiDebug = Env("CW_UIDEBUG") ?? "";
		/// CW_NOSHADOW=1: no directional realtime shadows
		internal static readonly bool NoShadow = Env("CW_NOSHADOW") != null;
		/// CW_AUDIO_REC=<file.wav>: record the Master bus (the final mix) from boot and save it at quit (audio A/B checks)
		internal static readonly string AudioRec = Env("CW_AUDIO_REC");
		/// CW_PICK=x,y[;x,y]: with --cw-dump, list the renderers whose world AABB the main camera's ray through each pixel crosses
		internal static readonly string Pick = Env("CW_PICK");
		/// CW_HIDE=<name,name>: do not draw renderers of these GameObjects
		internal static readonly string Hide = Env("CW_HIDE") ?? "";
		/// CW_STATIC_BATCH=0|1|<name,name>: static batching off, on (default) or only for these objects
		internal static readonly string StaticBatch = Env("CW_STATIC_BATCH");
		/// CW_FX_MAX=<n>: run only the first n image effects of the camera's OnRenderImage chain; CW_FX_LOG / CW_FX_DUMP: trace/dump it
		internal static readonly string FxMax = Env("CW_FX_MAX");
		internal static readonly bool FxLog = Env("CW_FX_LOG") != null;
		internal static readonly string FxDump = Env("CW_FX_DUMP");
		/// CW_PS_NEAR=1: log particle systems drawn close to the camera
		internal static readonly bool ParticlesNear = Env("CW_PS_NEAR") == "1";
		/// CW_AC: client anti-cheat (Lib/cygwin_compat/CygWin32L.cs). unset/1 = heartbeat + polls, "heartbeat" = counter
		/// only, 0 = neither (a client that looks like one without the anti-cheat; our dedicated server drops it after 5 s)
		internal static readonly string AntiCheat = Env("CW_AC") ?? "1";
		/// CW_AC_RENDER=1: also run the camera/screen probes (they need a rendered frame; off by default)
		internal static readonly bool AntiCheatRender = Env("CW_AC_RENDER") == "1";
		/// CW_AC_LOG=1: print what the anti-cheat polls and flags
		internal static readonly bool AntiCheatLog = Env("CW_AC_LOG") == "1";
		/// CW_ACSERVER: dedicated-server enforcement of the client heartbeat. unset/1 = kick clients whose counter does not
		/// advance (or is 0) within 5 s, "strict" = also kick on a violation bit, 0 = accept everyone (private/dev servers)
		internal static readonly string AntiCheatServer = Env("CW_ACSERVER") ?? "1";
	}
}
