// cygwin_x32r.dll: CygWin32L, reimplemented from the decompiled original (HISTORY.md (ANTICHEAT),
// _reference/unity_player_decomp/cygwin/CygWin32L.recomposed.cs). Member names keep the original's mnemonic
// (`m__E00x`) where they matter for cross-checking, the readable name is what the port uses.
//
// What travels over RakNet (the "RakNet anti-cheat"): ClientNetPlayer.Serialize writes GetEmuState() as the last int of
// every state packet, after the violation bitmask. The value is a per-process packet counter that starts at 2 and rises
// by one per packet; it turns to 0 for good once any check below flags the client. A dedicated server watches it.
//
// The shipped client never calls Init(), so none of the polls ran there and only the counter and the keepalive were
// live. The port calls Init() (see NetEmulation) so the checks actually run on our own servers; CW_AC=0 turns them off
// and CW_AC=heartbeat keeps the counter without the polls. The camera probes (Alloc/HackUi, screen block) need a rendered
// framebuffer and stay off unless CW_AC_RENDER=1.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using CW.Port;

namespace cygwin_x32
{
	/// Client half of the game's anti-cheat (the original `cygwin_x32r.dll`). One instance, created on first use.
	public sealed class CygWin32L
	{
		// Credit: CW_Godot port. Original: cygwin_x32.CygWin32L.

		// m__E001: what the checks detected. Any bit makes GetEmuState() answer 0.
		internal const int FlagDllLoad = 1;         // an assembly loaded that was not in the baseline
		internal const int FlagSystemDllCount = 2;  // AppDomain assembly count changed (or was 0)
		internal const int FlagUnityDllCount = 4;   // component assemblies ∪ AppDomain assemblies changed
		internal const int FlagControlSum = 8;      // total type count over all assemblies changed
		internal const int FlagUidChange = 0x10;    // UserId changed after being set
		internal const int FlagScreenBlock = 0x20;  // a screen-blocking overlay was seen (render probe)
		internal const int FlagHackUi = 0x40;       // an injected UI overlay was seen (render probe)
		int m_Flags;

		// m__E002: the counter the server watches. 1 = never sent; every GetEmuState() returns ++value.
		int m_EmuState = 1;
		bool m_Started;
		bool m_Polls;

		static CygWin32L s_Instance;
		/// Assembly simple names that belong to this build: everything loaded at Init plus its reference closure. The
		/// shipped checks counted every assembly in the AppDomain and trusted the count not to change; .NET 10 loads BCL
		/// assemblies on first use (System.Net.Security at the first HTTPS call, System.Formats.Asn1 with the first
		/// certificate chain), which would flag every client within seconds. Counting only what is outside this set keeps
		/// the check's meaning (an injected assembly or DLL) and drops the framework's lazy loading.
		readonly HashSet<string> m_Expected = new(StringComparer.OrdinalIgnoreCase);
		readonly List<Assembly> m_Known = new();      // m__E004: assemblies of live components, then all loaded ones
		Assembly[] m_Assemblies;                      // m__E006
		int m_UnityDllCount = -1;                     // m__E005 (foreign assemblies seen)
		int m_SystemDllCount = -1;                    // m__E007
		int m_TypeCount = -1;                         // m__E008
		int m_LastUserId;                             // m__E009
		readonly List<string> m_Reported = new();     // m__E00D
		int m_ScreenPhase;                            // m__E012
		MonoBehaviour m_Host;

		const float PollSeconds = 15f;                // m__E00C

		public string EmuHost;
		public List<string> SystemInfo;
		public int UserId;

		public event Action<string> OnEmuFailure;
		public event Action OnJsonDataFalse;

		public static CygWin32L Instance => s_Instance ??= new CygWin32L();

		// ---------------------------------------------------------------- the value on the wire
		/// ClientNetPlayer.Serialize: the last int of every state packet. 0 means "this client is flagged / has no
		/// anti-cheat"; the server expects it to advance.
		public int GetEmuState()
		{
			if (m_Flags != 0 || !EmuEnabled) return 0;
			unchecked { m_EmuState++; }   // the shipped body is an obfuscated x+1
			return m_EmuState;
		}

		/// CW_AC=0 builds the counter out: ClientNetPlayer still writes the field, with 0, exactly like a client that does
		/// not carry the anti-cheat. The port's dedicated server drops such a client after 5 s (AntiCheatServer check).
		static bool EmuEnabled => CW.Dev.DevFlags.AntiCheat != "0";

		/// What the server sees when it asks us: the flags plus the counter (dev/UI use).
		public int Flags => m_Flags;
		public int EmuState => m_EmuState;

		// ---------------------------------------------------------------- keepalive
		/// Called by NetEmulation when a match is joined and left. Signed and sent through the game's own HtmlLayer:
		/// the recorded live traffic is `POST ?action=keepalive&expire=…&sig=…` -> `{"result":0,"data":1}`.
		public void EmulateUniCon(string hostInfo = null)
		{
			string actions = "?action=keepalive";
			if (hostInfo != null)
			{
				GayCheck();
				actions += "&hostData=" + hostInfo;
			}
			HtmlLayer.Request(actions, OnKeepAliveReply);
		}

		private void OnKeepAliveReply(string text, string url)
		{
			if (!JsonTruthy(ParseField(text, "data")))
			{
				CW.Port.Log.Warning("[ac] keepalive: data != true");
				OnJsonDataFalse?.Invoke();
			}
		}

		/// SpectactorGUI calls this before spectating. The shipped body is `return true` (its check was stripped).
		public bool GayCheck() => true;

		// ---------------------------------------------------------------- Init: start the polls
		/// The shipped client never calls this (nothing reaches Init/Alloc/Free), so its checks were dormant. Starting it
		/// is what turns the polls on; a dedicated server that enforces the heartbeat then sees a flagged client as 0.
		public void Init(MonoBehaviour host)
		{
			// CW_AC=0: no counter either (a client that should look like one without the anti-cheat)
			// CW_AC=heartbeat: counter only, polls off
			// default / CW_AC=1: counter and polls
			var mode = CW.Dev.DevFlags.AntiCheat;
			if (mode == "0" || m_Started) return;
			m_Started = true;
			m_Host = host;
			m_Polls = mode != "heartbeat";
			BuildExpectedSet();
			AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoaded;
			if (!m_Polls) return;
			CW.Port.Routine.Start(host, SystemDllCountLoop());
			CW.Port.Routine.Start(host, UnityDllCountLoop());
			CW.Port.Routine.Start(host, ControlSumLoop());
			CW.Port.Routine.Start(host, UidChangeLoop());
			if (CW.Dev.DevFlags.AntiCheatRender) CW.Port.Routine.Start(host, ScreenBlockLoop());
		}

		/// _E002 "SystemDllCount": the set of assemblies must not gain anything outside the build.
		private async CW.Port.Routine SystemDllCountLoop()
		{
			await CW.Port.Wait.Seconds(PollSeconds);   // first sample after one interval, so startup loading is the baseline
			while (true)
			{
				m_Assemblies = AppDomain.CurrentDomain.GetAssemblies();
				int foreign = ForeignCount(m_Assemblies);
				if (foreign != m_SystemDllCount && m_SystemDllCount != -1)
					Flag(FlagSystemDllCount, "SystemDllCount");
				m_SystemDllCount = foreign;
				Trace("SysDll: " + m_Assemblies.Length + " (foreign " + foreign + ")");
				await CW.Port.Wait.Seconds(PollSeconds);
			}
		}

		/// _E003 "UidChange": UserId must not change once set.
		private async CW.Port.Routine UidChangeLoop()
		{
			while (true)
			{
				if (UserId != m_LastUserId && m_LastUserId != 0)
					Flag(FlagUidChange, "UidChange_realUid_" + m_LastUserId);
				m_LastUserId = UserId;
				await CW.Port.Wait.Frame;
			}
		}

		/// _E005 "UnityDllCount": assemblies of the live components, unioned with the AppDomain's, must not change.
		private async CW.Port.Routine UnityDllCountLoop()
		{
			await CW.Port.Wait.Seconds(PollSeconds);
			while (true)
			{
				var all = CW.Port.Object.FindObjectsOfType(typeof(Transform));
				foreach (var o in all)
				{
					var t = o as Transform;
					if (t == null) continue;
					var mb = t.GetComponent<MonoBehaviour>();
					if (mb == null) continue;
					var asm = Assembly.GetAssembly(mb.GetType());
					if (asm != null && !m_Known.Contains(asm)) m_Known.Add(asm);
				}
				foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
					if (!m_Known.Contains(a)) m_Known.Add(a);

				int foreign = ForeignCount(m_Known);
				if (foreign != m_UnityDllCount && m_UnityDllCount != -1)
					Flag(FlagUnityDllCount, "UnityDllCount");
				m_UnityDllCount = foreign;
				Trace("UnityDll: " + m_Known.Count + " (foreign " + foreign + ")");
				await CW.Port.Wait.Seconds(PollSeconds);
			}
		}

		/// _E006 "ControlSum": the total number of types over all loaded assemblies must not change.
		private async CW.Port.Routine ControlSumLoop()
		{
			await CW.Port.Wait.Seconds(PollSeconds);
			while (true)
			{
				m_Assemblies = AppDomain.CurrentDomain.GetAssemblies();
				int count = 0, n = 0;
				foreach (var a in m_Assemblies)
				{
					if (IsExpected(a)) continue;                                              // only injected assemblies are counted
					try { count += a.GetTypes().Length; }
					catch (ReflectionTypeLoadException e) { count += e.Types?.Length ?? 0; }   // one bad dependency must not stop the scan
					if (++n % 300 == 0) await CW.Port.Wait.Frame;                             // spread over frames
				}
				if (count != m_TypeCount && m_TypeCount != -1)
					Flag(FlagControlSum, "ControlSum_" + count);
				m_TypeCount = count;
				Trace("Control Sum: " + count);
				await CW.Port.Wait.Seconds(PollSeconds);
			}
		}

		/// AssemblyLoad: an assembly outside the build that no live component brought in is a "New Dll".
		private void OnAssemblyLoaded(object sender, AssemblyLoadEventArgs e)
		{
			if (!m_Polls) return;
			if (m_Known.Contains(e.LoadedAssembly)) return;
			if (IsExpected(e.LoadedAssembly)) return;
			Flag(FlagDllLoad, "EventDllCount");
			Trace("New Dll: " + e.LoadedAssembly.FullName);
		}

		/// Init-time snapshot of the names loaded with the build, plus the framework's own signing keys: the BCL loads
		/// assemblies lazily and cannot be signed by anyone else. Anything else is foreign.
		void BuildExpectedSet()
		{
			foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
			{
				var n = a.GetName();
				m_Expected.Add(n.Name);
				if (a.GetReferencedAssemblies().Length > 0)
					foreach (var r in a.GetReferencedAssemblies())
						if (IsMicrosoftSigned(r)) m_Expected.Add(r.Name);   // names only: loading them here defeats laziness
			}
		}

		static readonly HashSet<string> s_MicrosoftTokens = new(StringComparer.OrdinalIgnoreCase)
		{
			"b77a5c561934e089",   // ECMA / mscorlib
			"b03f5f7f11d50a3a",   // .NET Framework / System.*
			"cc7b13ffcd2ddd51",   // .NET Core / System.*
			"7cec85d7bea7798e",   // .NET Core / System.Private.*
			"31bf3856ad364e35",   // Microsoft signed
			"adb9793829ddae60",   // Microsoft.Extensions / ASP.NET
		};

		static bool IsMicrosoftSigned(AssemblyName n)
		{
			var pkt = n.GetPublicKeyToken();
			if (pkt == null || pkt.Length == 0) return false;
			var hex = new StringBuilder(pkt.Length * 2);
			foreach (var b in pkt) hex.Append(b.ToString("x2"));
			return s_MicrosoftTokens.Contains(hex.ToString());
		}

		/// Part of the build: loaded at Init, or signed by Microsoft (a framework assembly the runtime brings in on demand).
		bool IsExpected(Assembly a)
		{
			var n = a.GetName();
			return m_Expected.Contains(n.Name) || IsMicrosoftSigned(n);
		}

		int ForeignCount(System.Collections.Generic.IEnumerable<Assembly> set)
		{
			int n = 0;
			foreach (var a in set) if (!IsExpected(a)) n++;
			return n;
		}

		// ---------------------------------------------------------------- screen probe (needs a rendered frame)
		/// _E00B "ScreenBlock": lay a random flat colour over the screen, copy the screen back into the texture next to
		/// it, and check that the untouched strip still has that colour.
		private async CW.Port.Routine ScreenBlockLoop()
		{
			await CW.Port.Wait.Seconds(10f);
			await CW.Port.Wait.EndOfFrame;
			var probe = new Color((float)CW.Port.Random.Range(0f, 1f), (float)CW.Port.Random.Range(0f, 1f), (float)CW.Port.Random.Range(0f, 1f));
			var tex = new Texture2D(Display.width, Display.height, TextureFormat.RGB24, true, false);
			var fill = new Color[Display.width * Display.height];
			for (int i = 0; i < fill.Length; i++) fill[i] = probe;
			tex.SetPixels(fill);
			tex.Apply();
			await CW.Port.Wait.EndOfFrame;

			while (true)
			{
				bool blocked = false;
				int edge = 50;
				int w = Display.width, h = Display.height;
				switch (m_ScreenPhase % 4)
				{
					case 0:
						tex.ReadPixels(new Rect(0f, 0f, w, h), edge, 0);
						blocked = !Similar(tex.GetPixel(edge / 2, h / 2), probe);
						break;
					case 1:
						tex.ReadPixels(new Rect(0f, 0f, w, h), 0, edge);
						blocked = !Similar(tex.GetPixel(w / 2, edge / 2), probe);
						break;
					case 2:
						tex.ReadPixels(new Rect(0f, 0f, w - edge, h), 0, 0);
						blocked = !Similar(tex.GetPixel(w - edge / 2, h / 2), probe);
						break;
					default:
						tex.ReadPixels(new Rect(0f, 0f, w, h - edge), 0, 0);
						blocked = !Similar(tex.GetPixel(w / 2, h - edge / 2), probe);
						break;
				}
				if (blocked) Flag(FlagScreenBlock, "ScreenBlock");
				m_ScreenPhase++;
				Trace("ScreenBlock: " + blocked);
				await CW.Port.Wait.Seconds((float)CW.Port.Random.Range(2f * PollSeconds, 3f * PollSeconds));
			}
		}

		/// _E00B(Color, Color): every channel within 0.1.
		internal bool Similar(Color a, Color b)
		{
			Color d = a - b;
			return !(Mathf.Abs(d.r) > 0.1f) && !(Mathf.Abs(d.g) > 0.1f) && !(Mathf.Abs(d.b) > 0.1f);
		}

		// ---------------------------------------------------------------- reporting
		/// _E00D: flag + report once per reason, then tell the game (OnEmuFailure). The report is the screenshot upload
		/// the original sends to `awh/`: `<host>awh/?reporter_id=<uid>&user_id=<uid>&type=screen&reporter_nick=<reason>`
		/// with `mf=<base64>` — here through the signed HtmlLayer POST, which record mode blocks like any other write.
		private void Flag(int bit, string reason)
		{
			if ((m_Flags & bit) != 0) return;
			m_Flags |= bit;
			Trace("[ac] " + reason);
			if (m_Reported.Contains(reason)) return;
			m_Reported.Add(reason);
			OnEmuFailure?.Invoke(reason);
			Report(reason);
		}

		private void Report(string reason)
		{
			string actions = "awh/?reporter_id=" + UserId + "&user_id=" + UserId + "&type=screen&reporter_nick=" + reason;
			HtmlLayer.Request(actions, null, null, "mf=" + CaptureBase64());
		}

		/// _E00F + _E009: the screen at 1/200, then a 4-byte LE width/height header and RGB triples, base64.
		private string CaptureBase64()
		{
			int shift = Display.width / 200;
			var full = new Texture2D(Display.width, Display.height, TextureFormat.RGB24, false, false);
			full.ReadPixels(new Rect(0f, 0f, Display.width, Display.height), 0, 0);
			var small = new Texture2D(Display.width >> shift, Display.height >> shift, TextureFormat.RGB24, false, false);
			small.SetPixels32(full.GetPixels32(shift));
			small.Apply();
			var px = small.GetPixels32();
			var b = new byte[4 + 3 * px.Length];
			var w = BitConverter.GetBytes(small.width);
			var h = BitConverter.GetBytes(small.height);
			b[0] = w[0]; b[1] = w[1]; b[2] = h[0]; b[3] = h[1];
			int n = 4;
			foreach (var c in px)
			{
				if (n + 2 >= b.Length) break;
				b[n] = c.r; b[n + 1] = c.g; b[n + 2] = c.b;
				n += 3;
			}
			return Convert.ToBase64String(b);
		}

		// ---------------------------------------------------------------- helpers
		static void Trace(string message)
		{
			if (CW.Dev.DevFlags.AntiCheatLog) CW.Port.Log.Info(message);
		}

		/// The game's own JSON reader (JsonFx); a missing/bad body must not restart the session.
		static object ParseField(string json, string name)
		{
			try
			{
				if (JsonFx.Json.JsonReader.Deserialize(json) is Dictionary<string, object> d && d.TryGetValue(name, out var v)) return v;
			}
			catch (Exception) { }
			return null;
		}

		static bool JsonTruthy(object v) => v switch
		{
			bool b => b,
			int i => i != 0,
			long l => l != 0,
			double d => d != 0,
			string s => s == "1" || string.Equals(s, "true", StringComparison.OrdinalIgnoreCase),
			_ => false,
		};

		/// The original's own `?action=keepalive` client (raw socket, TLS certificate check disabled) is replaced by
		/// HtmlLayer so the request is signed and gated exactly like the rest of the game's web traffic.
		public override string ToString() => "CygWin32L(emu=" + m_EmuState + ", flags=" + m_Flags + ")";
	}
}
