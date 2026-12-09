using System;
using System.Linq;
using G = Godot;
using CW.Port;
using CW.UI;

namespace CW.Dev
{
	/// REWRITE dev harness: the unattended-test tooling (every `--cw-*` test switch, triggers, scripted clicks/keys/mouse,
	/// shots, dumps, selftest, load profile, aim/bring/hit-test aids, host/bots/match-end shortcuts). A child of CWBoot, added
	/// only when such a switch (or CW_NETLOG=1) is given; the game root (CWBoot) carries no test code. Its per-frame steps run
	/// where CWBoot's driver ran them, in the same order (TickA, game console mirror, TickB, game login/dedicated, TickC).
	public partial class DevHarness : G.Node
	{
		public override void _Notification(int what) { }   // perf: see BehaviourNode._Notification
		/// Peer.ServerGame, or null before the Peer singleton exists (Peer.ServerGame dereferences it)
		/// (reads the protected singleton field: the Instance getter logs "Peer instance not found." on every miss)
		static readonly System.Reflection.FieldInfo s_PeerField = typeof(SingletoneForm<Peer>).GetField("instance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
		static BaseServerGame ServerGameOrNull => s_PeerField.GetValue(null) is Peer p && p ? Peer.ServerGame : null;
		static BaseClientGame ClientGameOrNull => s_PeerField.GetValue(null) is Peer p && p ? Peer.ClientGame : null;

		internal static DevHarness Instance;
		/// the switches that are run modes of the game itself, not test tooling (handled by CWBoot)
		static readonly string[] s_GameSwitches = { "--cw-debug", "--cw-scene", "--cw-dedicated", "--cw-game-args", "--cw-net", "--cw-transport", "--cw-physics" };
		internal static bool Wanted(string[] args) => args.Any(a => a.StartsWith("--cw-") && !s_GameSwitches.Contains(a)) || DevFlags.NetLog;
		/// switches read before the first level loads
		internal void ParseEarly(string[] args)
		{
			if (System.Array.IndexOf(args, "--cw-httpdebug") >= 0) CVars.n_httpDebug = true;
			if (System.Array.IndexOf(args, "--cw-loadprofile") >= 0) { CW.Port.LoadTiming.On = true; G.GD.Print("[cw-loadprofile] on"); }   // NATIVE_PLAN 1.1
			// test switches for the server flow: shorten the run to a few matches / force a round end by time
			{ int mi = System.Array.IndexOf(args, "--cw-maxmatches"); if (mi >= 0 && mi + 1 < args.Length && int.TryParse(args[mi + 1], out var mm)) CVars.n_maxMatches = mm; }
			{ int mt = System.Array.IndexOf(args, "--cw-matchtime"); if (mt >= 0 && mt + 1 < args.Length && float.TryParse(args[mt + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var mv)) CVars.g_matchMaxTime = mv; }
			{ int di = System.Array.IndexOf(args, "--cw-shaderdebug"); if (di >= 0 && di + 1 < args.Length) CW.Port.RenderCache.Global("cw_shader_debug", int.Parse(args[di + 1])); }   // the game's own switch: log every web response
		}
		internal void Parse(string[] args)
		{
			// dev switches for unattended test runs (repeatable). <when> = a frame number, or seconds of real time ("12.5s"),
			// which works the same with or without rendering:
			//   --cw-shot <when>:<file.png>  --cw-click <when>:<x>,<y>  --cw-key <when>:<godot key name>[+hold seconds]
			//   --cw-dump <when>  --cw-host <when>:<map>  --cw-quit <when>  --cw-cam <i>  --cw-nofog
			for (int k = 0; k + 1 < args.Length; k++)
			{
				string a1 = args[k + 1];
				if (args[k] == "--cw-nofog") s_NoFog = true;
				if (args[k] == "--cw-cam" && int.TryParse(a1, out int ci)) { s_Cam = ci; continue; }
				if (args[k] == "--cw-dump" && Trigger.Parse(a1) is { } td) { s_Dumps.Add(td); continue; }
				if (args[k] == "--cw-selftest" && Trigger.Parse(a1) is { } tst) { s_SelfTest.Add(tst); continue; }
				if (args[k] == "--cw-aim" && Trigger.Parse(a1) is { } ta) { s_Aim.Add(ta); continue; }
				if (args[k] == "--cw-hittest" && Trigger.Parse(a1) is { } th) { s_HitTest.Add(th); continue; }
				if (args[k] == "--cw-bring" && Trigger.Parse(a1) is { } tb) { s_Bring.Add(tb); continue; }
				if (args[k] == "--cw-bring-to") { s_BringTo = a1; continue; }
				if (args[k] == "--cw-quit" && Trigger.Parse(a1) is { } tq) { s_Quit = tq; continue; }
				if (args[k] == "--cw-aimfire" && Trigger.Parse(a1) is { } taf) { s_AimFire = taf; continue; }
				if (args[k] == "--cw-match-points" && int.TryParse(a1, out int mp)) { s_MatchPoints = mp; continue; }
				if (args[k] == "--cw-matchend" && Trigger.Parse(a1) is { } tm) { s_MatchEnd.Add(tm); continue; }
				// --cw-cvar <name>=<value>: set a game CVar at boot (UI tests: g_chatEnabled=1, g_chatRepaRequired=0, ...)
				if (args[k] == "--cw-cvar") { s_CVars.Add(a1); continue; }
				if (args[k] == "--cw-render-from" && Trigger.Parse(a1) is { } tr) { s_RenderFrom.Add(tr); G.RenderingServer.RenderLoopEnabled = false; continue; }
				if (args[k] == "--cw-render-until" && Trigger.Parse(a1) is { } tu) { s_RenderUntil.Add(tu); continue; }
				var p = a1.Split(':', 2);
				if (p.Length != 2 || Trigger.Parse(p[0]) is not { } t) { if (args[k] == "--cw-host") s_HostMap = a1; continue; }
				if (args[k] == "--cw-host") { s_HostAt = t; s_HostMap = p[1]; }
				else if (args[k] == "--cw-shot") s_Shots.Add((t, p[1]));
				else if (args[k] == "--cw-burst") s_Bursts.Add((t, p[1]));   // --cw-burst <when>:<frames>:<dir>: that many consecutive frames, kept in memory, written after
				else if (args[k] == "--cw-ray") s_Rays.Add((t, p[1]));
				else if (args[k] == "--cw-key") s_Keys.Add((t, p[1]));
				else if (args[k] == "--cw-join-listed") s_JoinListed.Add((t, p[1]));   // --cw-join-listed <when>:<ip>:<port>:<map>: join as from the server list, with that (possibly stale) listed map
				else if (args[k] == "--cw-chat") s_Chat.Add((t, p[1]));   // --cw-chat <when>:<text>: a gameflow chat message (EventFactory "ChatMessage")
				else if (args[k] == "--cw-event") s_Events.Add((t, p[1]));
				else if (args[k] == "--cw-match-results") s_Events.Add((t, "@results"));
				else if (args[k] == "--cw-league") s_Events.Add((t, "@league"));
				else if (args[k] == "--cw-league-step") s_Events.Add((t, "@league-" + p[1]));   // --cw-league-step <when>:<search|ready|waiting|end>: the league window's next view, as the ladder service would drive it (test only)   // --cw-league <when>:x: the league window with sample season data (what ladder/info gives; test only)   // --cw-match-results <when>:x: the match result window with sample data (what MatchEndFromServer shows)
				else if (args[k] == "--cw-vision") s_Vision.Add((t, p[1]));
				else if (args[k] == "--cw-addcomp") s_AddComp.Add((t, p[1]));   // --cw-addcomp <when>:ShowCross|CrossHair|DebugAnimations: what the admin console commands showcross / crosshair / DEBUGA add (no permission check)   // --cw-vision <when>:thermal|binocular: what ClientNetPlayer does for a storm (cl_storm2) / scout (cl_scout2) clan skill, then switches it on   // --cw-event <when>:<name>: EventFactory.Call(name), e.g. ShowHallOfFameGUI
				else if (args[k] == "--cw-bots") s_Bots.Add((t, int.Parse(p[1])));
				else if (args[k] == "--cw-roundtime") s_RoundTime.Add((t, float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)));
				else if (args[k] == "--cw-mouse") { var d = p[1].Split(','); s_Mouse.Add((t, new G.Vector2(float.Parse(d[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(d[1], System.Globalization.CultureInfo.InvariantCulture)))); }
				else if (args[k] == "--cw-list-content") s_ListContent = (t, p[1]);
				else if (args[k] == "--cw-http") s_Http.Add((t, p[1]));
				// --cw-rhold <when>:<seconds>: hold the right mouse button (aim) for that long
				else if (args[k] == "--cw-shadowdump") s_ShadowDump.Add((t, p[1]));   // --cw-shadowdump <when>:<prefix>: save the cascade shadow maps
				else if (args[k] == "--cw-rhold") s_RHold.Add((t, float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)));
				else if (args[k] == "--cw-click") { var xy = p[1].Split(','); s_Clicks.Add((t, new G.Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture)))); }
			}
		}
		/// a dev-switch moment: frame number or real-time seconds; Due() is true on exactly one frame
		/// a moment other shim code reports (e.g. "rpc SpawnFromServer"), usable as an "@<text>+<s>" trigger
		void AimFire()
		{
			var cg = ClientGameOrNull; var me = cg?.LocalPlayer; var cam = CW.Port.Camera.main;
			if (me == null || !me.IsAlive || me.Controller == null || cam == null) return;
			// real other players only: BaseClientGame.AddPlayers adds decoy entities; only EntityNetPlayer.Init (decoys) sets
			// _fakeUserId != 0 (_prototype is no marker: every entity gets it at spawn, EntityNetPlayer.cs:560)
			var fake = typeof(EntityNetPlayer).GetField("_fakeUserId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
			bool IsDecoy(EntityNetPlayer e) => fake != null && (int)(cygwin_x32.ObscuredTypes.ObscuredInt)fake.GetValue(e) != 0;
			// server-side bots (Port/Bots) count too: their userID is IDUtil.BotID (offline play, bot tests)
			var enemies = cg.AlivePlayers.Where(e => !IsDecoy(e) && e.playerInfo != null && ((int)e.playerInfo.userID > 0 || (int)e.playerInfo.userID == IDUtil.BotID)
				&& (int)e.playerInfo.userID != (int)me.playerInfo.userID && !e.IsTeam(me)).ToList();
			if (enemies.Count == 0)
			{
				if (m_Frame % 300 == 0) G.GD.Print($"[cw-aim] no enemy; me uid {(int)me.playerInfo.userID}; alive: " + string.Join(", ", cg.AlivePlayers.Select(e =>
					$"{e.playerInfo?.Nick} uid {(e.playerInfo == null ? -1 : (int)e.playerInfo.userID)} decoy {IsDecoy(e)}")) + $" (count {cg.AlivePlayers.Count()})");
				return;
			}
			var from = cam.transform.position;
			var target = enemies.OrderBy(e => (e.Position - from).sqrMagnitude).First();
			var dir = (target.NeckPosition - from).normalized; var fwd = cam.transform.forward;
			// feedback on the camera's actual forward: yaw (about world up) and pitch errors in degrees
			float yawErr = CW.Port.Vector3.Angle(new CW.Port.Vector3(fwd.x, 0, fwd.z), new CW.Port.Vector3(dir.x, 0, dir.z))
				* System.Math.Sign(CW.Port.Vector3.Cross(new CW.Port.Vector3(fwd.x, 0, fwd.z), new CW.Port.Vector3(dir.x, 0, dir.z)).y);
			float pitchErr = CW.Port.Mathf.Asin(dir.y) * CW.Port.Mathf.Rad2Deg - CW.Port.Mathf.Asin(CW.Port.Mathf.Clamp(fwd.y, -1, 1)) * CW.Port.Mathf.Rad2Deg;
			var st = me.Controller.state;
			st.euler.y += yawErr; st.euler.x -= pitchErr;   // ClientMoveController: mouse up lowers euler.x
			bool onTarget = System.Math.Abs(yawErr) < 3f && System.Math.Abs(pitchErr) < 3f;
			// bursts: press 3 frames, release 3 frames (semi-auto weapons fire once per press)
			bool press = onTarget && m_Frame % 6 < 3;
			if (press != s_FireHeld)
			{
				s_FireHeld = press;
				var pos = CW.CWBoot.Instance?.GetViewport()?.GetVisibleRect().Size / 2 ?? new G.Vector2(683, 384);
				G.Input.ParseInputEvent(new G.InputEventMouseButton { ButtonIndex = G.MouseButton.Left, Pressed = press, Position = pos, GlobalPosition = pos });
			}
			if (m_Frame % 30 == 0) G.GD.Print($"[cw-aim] target {target.playerInfo.Nick} uid {(int)target.playerInfo.userID} dist {(target.Position - from).magnitude:F1} yawErr {yawErr:F1} pitchErr {pitchErr:F1}");
		}
		static bool s_FireHeld;
		sealed class Trigger
		{
			int m_FrameAt = -1; float m_Sec = -1f; bool m_Fired; string m_After; float m_Delay;
			/// game console lines seen so far (text -> real time first seen), for "@<text>+<seconds>" triggers
			static System.Collections.Generic.Dictionary<string, float> Seen => CWBoot.ConsoleSeen;   // the game root mirrors the console
			internal static Trigger Parse(string s)
			{
				var inv = System.Globalization.CultureInfo.InvariantCulture;
				if (s.StartsWith("@"))
				{
					int plus = s.LastIndexOf('+'); float d = 0f;
					string text = plus > 0 && float.TryParse(s[(plus + 1)..], System.Globalization.NumberStyles.Float, inv, out d) ? s[1..plus] : s[1..];
					CWBoot.AnyConsole = true; return new Trigger { m_After = text, m_Delay = plus > 0 ? d : 0f };
				}
				if (s.EndsWith("s") && float.TryParse(s[..^1], System.Globalization.NumberStyles.Float, inv, out float sec)) return new Trigger { m_Sec = sec };
				return int.TryParse(s, out int f) ? new Trigger { m_FrameAt = f } : null;
			}
			internal int FiredFrame = -1;
			internal bool Due(int frame)
			{
				if (m_Fired) return false;
				bool due = m_After != null ? Seen.TryGetValue(m_After, out float at) && CW.Port.GameTime.realtimeSinceStartup >= at + m_Delay
					: m_Sec >= 0f ? CW.Port.GameTime.realtimeSinceStartup >= m_Sec : frame >= m_FrameAt;
				if (due) { m_Fired = true; FiredFrame = frame; }
				return due;
			}
		}
		static readonly System.Collections.Generic.List<(Trigger t, string file)> s_Shots = new();
		static readonly System.Collections.Generic.List<(Trigger t, string spec)> s_Bursts = new();
		static int s_BurstLeft; static string s_BurstDir; static readonly System.Collections.Generic.List<(int frame, float t, G.Image img)> s_BurstImgs = new();
		static readonly System.Collections.Generic.List<(Trigger t, G.Vector2 pos)> s_Clicks = new();
		/// --cw-http <when>:<relative url>: sends the game's own HtmlLayer.Request (same signing, same WebArchive gate:
		/// in record mode writes are still blocked). {userID} / {socialID} are replaced with Main.UserInfo's values.
		static readonly System.Collections.Generic.List<(Trigger t, string url)> s_Http = new();
		static readonly System.Collections.Generic.List<(Trigger t, string xyz)> s_Rays = new();
		static readonly System.Collections.Generic.List<(Trigger t, float sec)> s_RHold = new();
		static readonly System.Collections.Generic.List<(Trigger t, string prefix)> s_ShadowDump = new();
		static float s_RReleaseAt = -1f;
		/// --cw-dedicated: Peer._dedicated (a serialized flag of the original dedicated-server build, never set by code):
		/// the game's own dedicated path (LoadProfile.ServerInit, no local player). --cw-game-args "<args>": the game's own
		/// command-line switches (--map, --port, --maxPlayers, --mode, --gameName, --pass, --connect --ip --port ...), which
		/// the standalone realm otherwise replaces with "--standalone" (GetRealmSettings)
		static readonly System.Collections.Generic.List<(Trigger t, string key)> s_Keys = new();
		static readonly System.Collections.Generic.List<(Trigger t, string text)> s_Chat = new();
		static readonly System.Collections.Generic.List<(Trigger t, string spec)> s_JoinListed = new();
		static readonly System.Collections.Generic.List<(Trigger t, string name)> s_Events = new();
		static readonly System.Collections.Generic.List<(Trigger t, string name)> s_Vision = new();
		static (string name, float at)? s_VisionOn;
		static readonly System.Collections.Generic.List<(Trigger t, string name)> s_AddComp = new();
		static readonly System.Collections.Generic.List<string> s_CVars = new();
		static bool s_CVarsSet;
		static readonly System.Collections.Generic.List<(G.Key key, int releaseFrame, float releaseAt)> s_Held = new();
		static readonly System.Collections.Generic.List<(G.MouseButton mb, int releaseFrame, float releaseAt)> s_HeldMouse = new();
		static readonly System.Collections.Generic.List<(Trigger t, int n)> s_Bots = new();
		static readonly System.Collections.Generic.List<(Trigger t, G.Vector2 d)> s_Mouse = new();   // --cw-mouse <when>:<dx>,<dy> relative motion   // --cw-bots <when>:<n>
		static (Trigger t, string file)? s_ListContent;   // --cw-list-content <when>:<file>: CDN URLs of all weapon/mod bundles
		// --cw-matchend <when>: body of the game's Admin server command "match end"; --cw-roundtime <when>:<s>: body of "match time <s>"
		static readonly System.Collections.Generic.List<Trigger> s_MatchEnd = new();
		static readonly System.Collections.Generic.List<(Trigger t, float sec)> s_RoundTime = new();
		static readonly bool s_NetLog = DevFlags.NetLog;
		static float s_NextBeat;
		/// test harness: --cw-aimfire <when> turns the local player toward the nearest live enemy and fires in bursts;
		/// --cw-match-points <n> lowers GameModeInfo.matchNeededPoints on the match server (a short match; test only)
		/// the league window with sample data, as LoadLeagueInfo + League.Start would show it after adm.php?q=ladder/info (no recording of
		/// that reply exists, so the offline backend cannot serve it): the game's own parsers fill LeagueInfo; the menu button is shown too
		static void OpenSampleLeague()
		{
			CVars.LeagueLevel = 0;
			int now = (int)System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
			var D = (System.Func<object[], System.Collections.Generic.Dictionary<string, object>>)(kv => { var d = new System.Collections.Generic.Dictionary<string, object>(); for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; });
			var prizes = new System.Collections.Generic.Dictionary<string, object>();
			for (int i = 1; i <= 5; i++) prizes[i.ToString()] = D(new object[] { "cur", i <= 3 ? 2 : 1, "sum", i <= 3 ? 1000 / i : 5000 / i, "award", "" });
			LeagueGUI.LeagueWindow.I.LeagueInfo = new LeagueInfo();
			var li = LeagueGUI.LeagueWindow.I.LeagueInfo;
			li.ParseSeason(D(new object[] { "type", 1, "name", "Season 1", "description", "", "date_open", now - 86400 * 3, "date_close", now + 86400 * 11,
				"users_count", 154, "matches_count", 820, "status", 1, "prizes", prizes }));
			li.ParseUser(D(new object[] { "uid", int.TryParse(Main.UserInfo?.userID.ToString(), out int uid) ? uid : 1, "lp", 1520, "rank", "8", "last_reset", 0, "place", 37, "wins", 6, "loss", 4, "leav", 1 }));
			li.ParseRules(D(new object[] { "rules", "" }));
			// one season ad (the real season has several; its banner picture comes from the ad's link)
			li.ParseAds(new[] { D(new object[] { "title", "CW League", "description", "", "picture", "", "status", true }) });
			li.Ads[0].AdBanner = LeagueGUI.LeagueWindow.I.Textures.Logo;
			li.WinPoint = 25; li.LosePoint = 20;
			for (int i = 0; i < 3; i++) li.SeasonPrizes[i].AwardIcon = MainGUI.Instance.gldIcon;   // the medal pictures come from the season's award links
			LeagueGUI.LeagueWindow.I.Start();
		}

		/// the league window's matchmaking and result views, driven through the game's own ClientLeagueSystem entry points with
		/// sample match data (what ladder/join + heartbeat + the match server's MatchEndLeague would give)
		static void SampleLeagueStep(string step)
		{
			string me = int.TryParse(Main.UserInfo?.userID.ToString(), out int uid) ? uid.ToString() : "1";
			string P(string id, string nick, int lvl, int team, int lp, int d, bool acc) =>
				$"{{\"uid\":\"{id}\",\"user_name\":\"{nick}\",\"level\":{lvl},\"team\":{team},\"lp\":{lp},\"lp_delta\":{d},\"wins\":{lvl % 7},\"loss\":{lvl % 5},\"leav\":0,\"accept\":{(acc ? "true" : "false")},\"clan_id\":4,\"tag\":\"\",\"first_name\":\"\",\"last_name\":\"\",\"social_id\":\"\",\"player_class\":\"\",\"curr_xp\":\"\"}}";
			string json = "{\"result\":0,\"match_id\":\"1\",\"ip\":\"127.0.0.1\",\"port\":27115,\"bear_points\":5,\"usec_points\":3,\"players\":[" + string.Join(",", new[] {
				P(me, Main.UserInfo?.nick ?? "alice", 2, 1, 1545, 25, true), P("2", "Mason", 30, 1, 2310, 25, true), P("3", "Mortar", 18, 1, 1990, 25, true),
				P("4", "Nomad", 7, 2, 1410, -20, true), P("5", "Raven", 22, 2, 2050, -20, false), P("6", "Kestrel", 12, 2, 1720, -20, true) }) + "]}";
			ClientLeagueSystem.Map = "BAY7";
			ClientLeagueSystem.Mode = SpanishText.Active ? "ELIM. POR EQUIPOS" : Language.TEHeader;   // as ClientLeagueSystem sets it for mode 1
			switch (step)
			{
				case "search": ClientLeagueSystem.OnSendRequest(); break;
				case "ready": ClientLeagueSystem.SetMatchData(json); ClientLeagueSystem.OnReadyGame(); break;
				case "waiting": ClientLeagueSystem.SetMatchData(json); ClientLeagueSystem.OnWaitingPlayers(); break;
				case "end": ClientLeagueSystem.MatchEnd(json); break;
			}
		}

		/// sample MatchResultData JSON (as the server's ServerNetPlayer.matchResultData sends it): 4 players, the local one second
		static string SampleMatchResult()
		{
			MatchResultPlayerData P(string nick, bool bear, int lvl, int k, int d, int exp) => new MatchResultPlayerData { nick = nick, isBear = bear, level = lvl, killCount = k, deathCount = d, expa = exp, kd_string = (d == 0 ? k : (float)k / d).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), socialID = "", clanTag = "", socialInfo = new Social(), reputation = new Float { Value = 12f } };
			var me = P(Main.UserInfo?.nick ?? "alice", true, 2, 9, 4, 1350);
			var r = new MatchResultData
			{
				oldXP = 1088, newXP = 1450, gainedCR = 820, AchievementCR = 100, XP_player_mult = 1f, XP_map_mult = 1.2f, CR_map_mult = 1f,
				playerInfo = me, teamWin = true, record = 0, recordValues = new int[0],
				players = new[] { P("BOT Mason", false, 30, 12, 5, 1620), me, P("BOT Mortar", true, 18, 6, 9, 880), P("BOT Nomad", false, 7, 2, 11, 310) },
				gameTotalTime = 600, gameTotalDeaths = 29, gameTotalKills = 29, tax = 0, sp_gained = 1, matchEndBonus = 150, MpGained = 0,
			};
			r.bestPlayer = new MatchResultData { playerInfo = r.players[0], players = new MatchResultPlayerData[0], recordValues = new int[0] };
			r.worstPlayer = new MatchResultData { playerInfo = r.players[3], players = new MatchResultPlayerData[0], recordValues = new int[0] };
			return r.ToJSON();
		}
		static Trigger s_AimFire; static bool s_Aiming; static int s_MatchPoints = -1;   // CW_NETLOG=1: a frame-count line every 5 s (stall checks)
		static Trigger s_Quit, s_HostAt;
		// --cw-render-from <when>: no rendering until then (fast test runs); --cw-render-until <when>: none after; both repeatable
		static readonly System.Collections.Generic.List<Trigger> s_RenderFrom = new(), s_RenderUntil = new();
		int m_Frame;
		static readonly System.Collections.Generic.List<Trigger> s_Dumps = new();
		static readonly System.Collections.Generic.List<Trigger> s_SelfTest = new();
		static readonly System.Collections.Generic.List<Trigger> s_Aim = new();
		static readonly System.Collections.Generic.List<Trigger> s_HitTest = new();
		static string s_BringTo;   // --cw-bring-to <nick>: test aid on the server, keep the other live players 5 m in front of <nick>
		static readonly System.Collections.Generic.List<Trigger> s_Bring = new();   // --cw-bring <when>: test aid, put a bot 5 m in front of the player   // --cw-hittest <when>: server hit test at each bot   // --cw-aim <when>: look at the nearest live other player
		static int s_Cam = -1; static bool s_NoFog;   // --cw-nofog: diagnostics only   // --cw-cam <i>: enable the i-th camera of the scene (map viewing without a match)
		void Dump()
		{
			G.GD.Print($"[cw-dump] frame {m_Frame} t={CW.Port.GameTime.realtimeSinceStartup:F1}s level={CW.Port.App.loadedLevelName} screen={CW.Port.Display.width}x{CW.Port.Display.height}");
			foreach (var mr in CW.Port.Object.FindObjectsOfType<CW.Port.MeshRenderer>()) if (mr.gameObject.name is "USEC_LOD0" or "Bear_LOD0") foreach (var mm in mr.m_Materials) G.GD.Print($"[cw-dump] char {mr.gameObject.name} active={mr.gameObject.activeInHierarchy} mat={mm?.name} sh={mm?.shader?.m_Name} detail={(mm?.GetTexture("_DetailTex") as CW.Port.Texture)?.name ?? "null"} godot={(mm?.GetTexture("_DetailTex") as CW.Port.Texture)?.GodotTexture != null}");
			foreach (var rr in CW.Port.Object.FindObjectsOfType<CW.Port.Renderer>()) { string pp = ""; for (var t = rr.transform; t != null; t = t.parent) pp = t.name + (pp == "" ? "" : "/" + pp); if (!pp.Contains("client_weapon") && !pp.Contains("weapon_wv") && !pp.Contains("WeaponView") && !pp.Contains("pm_")) continue; G.GD.Print($"[cw-dump] wpn {pp} en={rr.enabled} act={rr.gameObject.activeInHierarchy} vis={(rr.m_Godot as G.Node3D)?.IsVisibleInTree()} layer={rr.gameObject.layer} mats={string.Join(",", rr.m_Materials.Select(m => m?.name + "/" + m?.shader?.m_Name))}"); }
			foreach (var l in CW.Port.Object.FindObjectsOfType<CW.Port.Light>()) G.GD.Print($"[cw-dump] light {l.gameObject.name} enabled={l.isActiveAndEnabled} type={l.type} pos={l.transform.position} fwd={l.transform.forward} col={l.color} int={l.intensity} range={l.range} mask={l.cullingMask:X}");
			foreach (var c in CW.Port.Object.FindObjectsOfType<CW.Port.Camera>())
				G.GD.Print($"[cw-dump] camera {c.gameObject.name} active={c.gameObject.activeInHierarchy} enabled={c.enabled} depth={c.depth} clear={c.clearFlags} mask={c.cullingMask:X} pos={c.transform.position} euler={c.transform.eulerAngles} rt={(c.targetTexture != null)} godotMask=0x{(c.m_Godot != null && G.GodotObject.IsInstanceValid(c.m_Godot) ? c.m_Godot.CullMask : 0):X}");
			foreach (var smr in CW.Port.Object.FindObjectsOfType<CW.Port.SkinnedMeshRenderer>())
			{
				if (smr.m_Godot is not G.MeshInstance3D smi || !G.GodotObject.IsInstanceValid(smi)) { G.GD.Print($"[cw-dump] skinned {smr.transform.root.name}/../{smr.gameObject.name}: no instance"); continue; }
				var sk = smi.GetParent() as G.Skeleton3D; var b0 = smr.bones.FirstOrDefault(b => b != null);
				G.GD.Print($"[cw-dump] skinned {smr.transform.root.name}/../{smr.gameObject.name} vis={smi.IsVisibleInTree()} layer={smr.gameObject.layer} layers=0x{smi.Layers:X} mats={string.Join(",", smr.m_Materials.Select(m => m?.name + "/" + m?.shader?.m_Name))} surf={smi.Mesh?.GetSurfaceCount()} fmt={(smi.Mesh is G.ArrayMesh fam && fam.GetSurfaceCount() > 0 ? ((fam.SurfaceGetFormat(0) & G.Mesh.ArrayFormat.FormatBones) != 0 ? "bones" : "NO-bones") + "/" + ((fam.SurfaceGetFormat(0) & G.Mesh.ArrayFormat.FormatWeights) != 0 ? "weights" : "NO-weights") + "/aabb=" + fam.GetAabb() : "-")} skin={smi.Skin?.GetBindCount()} skelPath={smi.Skeleton} over={string.Join(",", Enumerable.Range(0, smi.Mesh?.GetSurfaceCount() ?? 0).Select(i => smi.GetSurfaceOverrideMaterial(i)?.GetType().Name ?? "null"))} skel={sk?.GetParent()?.Name}/{sk?.Name} skelPos={sk?.GlobalPosition} bone0={b0?.name} bone0Node={b0?.GodotPosition} bone0Skel={(sk != null && b0 != null && b0.m_Bone >= 0 && b0.m_Skeleton == sk ? (sk.GlobalTransform * sk.GetBoneGlobalPose(b0.m_Bone)).Origin.ToString() : "-")}");
			}
			{
				// every skinned renderer: has an instance with a skeleton path; every bound bone's skeleton pose == its Transform's world pose
				int n = 0, noInst = 0, noPath = 0, bonesChecked = 0; float worst = 0f; string worstName = "-";
				foreach (var smr in CW.Port.Object.FindObjectsOfType<CW.Port.SkinnedMeshRenderer>())
				{
					n++;
					if (smr.m_Godot is not G.MeshInstance3D smi || !G.GodotObject.IsInstanceValid(smi)) { noInst++; G.GD.Print($"[cw-skincheck] no instance: {smr.transform.root.name}/../{smr.gameObject.name}"); continue; }
					if (smi.Skeleton.IsEmpty || smi.GetNodeOrNull<G.Skeleton3D>(smi.Skeleton) is not G.Skeleton3D sk) { noPath++; G.GD.Print($"[cw-skincheck] no skeleton: {smr.transform.root.name}/../{smr.gameObject.name}"); continue; }
					foreach (var b in smr.bones)
					{
						if (b == null || b.m_Skeleton != sk || b.m_Bone < 0) continue;
						bonesChecked++;
						float dd = (sk.GlobalTransform * sk.GetBoneGlobalPose(b.m_Bone)).Origin.DistanceTo(b.GodotPosition);
						if (dd > worst) { worst = dd; worstName = smr.gameObject.name + ":" + b.name; }
					}
				}
				G.GD.Print($"[cw-skincheck] skinned {n}, no instance {noInst}, no skeleton {noPath}, bones checked {bonesChecked}, max bone offset {worst:F5} m ({worstName})");
			}
			{
				// reflections: every material of a live renderer whose shader takes a cubemap (_Cube) -> is a Godot cube bound
				int mats = 0, bound = 0; var missing = new System.Collections.Generic.SortedDictionary<string, int>();
				var seen = new System.Collections.Generic.HashSet<CW.Port.Material>();
				foreach (var rr in CW.Port.Object.FindObjectsOfType<CW.Port.Renderer>())
					foreach (var mm in rr.m_Materials)
					{
						if (mm == null || !mm.m_Props.ContainsKey("_Cube") || !seen.Add(mm)) continue;
						mats++;
						if (mm.m_Props["_Cube"] is CW.Port.Cubemap cm && cm.m_GodotCube != null) bound++;
						else { string k = mm.name + " (" + (mm.m_Props["_Cube"] is CW.Port.Texture tx ? tx.name + ":" + tx.GetType().Name : "none") + ")"; missing.TryGetValue(k, out int c); missing[k] = c + 1; }
					}
				G.GD.Print($"[cw-refl] materials with _Cube {mats}, cubemap bound {bound}, missing {mats - bound}");
				foreach (var (k, c) in missing) G.GD.Print($"[cw-refl]   missing: {k} x{c}");
			}
			foreach (var an in CW.Port.Object.FindObjectsOfType<CW.Port.Animation>())
			{
				if (!an.gameObject.activeInHierarchy) continue;
				string ap = ""; for (var t = an.transform; t != null; t = t.parent) ap = t.name + (ap == "" ? "" : "/" + ap);
				var playing = an.m_States.Where(s => s.m_Enabled && s.m_Weight > 0f).Select(s => $"{s.m_Name}@{s.m_Time:F2}/{s.m_Clip?.length:F2}w{s.m_Weight:F2}");
				G.GD.Print($"[cw-anim] {ap} clips={an.m_States.Count} playing=[{string.Join(",", playing)}]");
			}
			// CW_PICK=x,y[;x,y]: every visible renderer whose world AABB the main camera's ray through that pixel crosses
			if (CW.Dev.DevFlags.Pick is { Length: > 0 } pick && CW.Port.CameraBridge.MainCamera is { } pc && G.GodotObject.IsInstanceValid(pc))
				foreach (var xy in pick.Split(';'))
				{
					var p = xy.Split(','); if (p.Length != 2 || !float.TryParse(p[0], out float px) || !float.TryParse(p[1], out float py)) continue;
					var o = pc.ProjectRayOrigin(new G.Vector2(px, py)); var dir = pc.ProjectRayNormal(new G.Vector2(px, py));
					var hits = new System.Collections.Generic.List<(float d, string s)>();
					foreach (var rr in CW.Port.Object.FindObjectsOfType<CW.Port.Renderer>())
					{
						if (rr.m_Godot is not G.GeometryInstance3D gi || !G.GodotObject.IsInstanceValid(gi) || !gi.IsVisibleInTree()) continue;
						var box = gi.GlobalTransform * gi.GetAabb();
						if (!box.IntersectsSegment(o, o + dir * 5000f)) continue;
						string path = ""; for (var t = rr.transform; t != null; t = t.parent) path = t.name + (path == "" ? "" : "/" + path);
						hits.Add((o.DistanceTo(box.GetCenter()),$"{path} [{rr.GetType().Name}] layer={rr.gameObject.layer} vl=0x{gi.Layers:X} size={box.Size} mats={string.Join(",", rr.m_Materials.Select(m => m?.name + "/" + m?.shader?.m_Name))}"));
					}
					G.GD.Print($"[cw-pick] ({px},{py}) cam={pc.GlobalPosition} dir={dir} far={pc.Far}: {hits.Count} renderers");
					foreach (var (d, s) in hits.OrderBy(h => h.d)) G.GD.Print($"[cw-pick]   {d,8:F1} {s}");
				}
			try
			{
				var lp = ClientGameOrNull?.LocalPlayer; var w = lp?.Ammo?.CurrentWeapon;
				if (lp?.Ammo is { } am)
				{
					const System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
					object R(string n) => (object)am.GetType().GetProperty(n, bf)?.GetValue(am) ?? am.GetType().GetField(n, bf)?.GetValue(am);
					G.GD.Print($"[cw-dump] ammo: equiped={am.state.equiped} primary={(am.cPrimary != null ? am.cPrimary.name : "null")} secondary={(am.cSecondary != null ? am.cSecondary.name : "null")} supportReady={am.state.supportReady} breakable={R("BreakableGroup")} binocular={R("useBinocular")} aim={am.state.isAim} current={w?.name}");
					G.GD.Print($"[cw-dump] ammo invokes: {string.Join(",", Enumerable.Range(0, am.G.state.keys.Length).Select(i => am.G.state.keys[i]).Select(k => k.name + "@" + k.elapsed.ToString("F2")))}");
					foreach (var (tag, bw) in new[] { ("primary", am.cPrimary), ("secondary", am.cSecondary) })
						if (bw is ClientWeapon cw)
							G.GD.Print($"[cw-dump] {tag} {cw.GetInstanceID()} visible={cw.Visible} renderers={cw.RenderersCurrent.Count}: {string.Join(", ", cw.RenderersCurrent.Where(r => r != null).Take(6).Select(r => r.gameObject.name + "/" + r.GetType().Name + " en=" + r.enabled + " godot=" + (r.m_Godot == null ? "null" : ((r.m_Godot as G.Node3D)?.IsVisibleInTree().ToString() ?? "?"))))}");
				}
				if (ClientGameOrNull != null) G.GD.Print($"[cw-dump] players: {string.Join(", ", ClientGameOrNull.AllPlayers.Select(pl => pl.playerInfo.Nick + (pl.IsDeadOrSpectactor ? "(dead/spec)" : " @" + pl.Position + " hp=" + pl.playerInfo.Health + " ar=" + pl.playerInfo.armor)))}");
				int nmc = 0;
				foreach (var mcx in CW.Port.Object.FindObjectsOfType<CW.Port.MeshCollider>())
				{
					if ((mcx.gameObject.name != "zabor" && mcx.gameObject.name != "Fura") || nmc++ >= 4) continue;
					var bshape = mcx.m_Shape?.Shape as G.ConcavePolygonShape3D; var mr = mcx.gameObject.GetComponent<CW.Port.MeshRenderer>();
					G.Aabb ca = default; bool first = true;
					if (bshape != null) foreach (var pnt in bshape.Data) { var wp = mcx.m_Shape.GlobalTransform * pnt; if (first) { ca = new G.Aabb(wp, G.Vector3.Zero); first = false; } else ca = ca.Expand(wp); }
					var vis = mr?.m_Godot is G.MeshInstance3D mi ? mi.GlobalTransform * mi.GetAabb() : default;
					G.GD.Print($"[cw-dump] collider {mcx.gameObject.name}: shape {ca.Position}+{ca.Size} | visual {vis.Position}+{vis.Size}");
				}
				foreach (var ccx in CW.Port.Object.FindObjectsOfType<CW.Port.CharacterController>().Where(c => c.gameObject.activeInHierarchy))
					G.GD.Print($"[cw-dump] cct '{ccx.gameObject.name}' root='{ccx.transform.root.name}' layer={ccx.gameObject.layer} grounded={ccx.isGrounded} flags={ccx.collisionFlags} vel={ccx.velocity} pos={ccx.transform.position} r={ccx.radius} h={ccx.height} center={ccx.center} lossy={ccx.transform.lossyScale} gshape={(ccx.m_Shape?.Shape is G.CapsuleShape3D cs ? "capsule r=" + cs.Radius + " h=" + cs.Height : ccx.m_Shape?.Shape?.GetClass())} body={(ccx.m_Body == null ? "null" : ccx.m_Body.Name + " " + ccx.m_Body.GetClass() + " shapeDisabled=" + ccx.m_Shape?.Disabled + " at " + ((G.Node3D)ccx.m_Body).GlobalPosition)}");
				try { G.GD.Print($"[cw-dump] cmd buttons=0x{eCache.PlayerCmd.buttons:X} cheat=0x{eCache.PlayerCmd.CheatButtons:X}"); } catch { }
				G.GD.Print($"[cw-dump] input: H={CW.Port.GameInput.GetAxis("Horizontal"):F2} V={CW.Port.GameInput.GetAxis("Vertical"):F2} jump={CW.Port.GameInput.GetButton("Jump")} mouse=({CW.Port.GameInput.GetAxis("Mouse X"):F2},{CW.Port.GameInput.GetAxis("Mouse Y"):F2}) anyKey={CW.Port.GameInput.anyKey}");
				if (lp != null && ServerGameOrNull != null)
					foreach (var sp in ServerGameOrNull.ServerNetPlayers)
						G.GD.Print($"[cw-dump] server player {sp.playerInfo.Nick}: pos={sp.Position} | client pos={lp.Position} target={lp.Prediction.Target} instantly={lp.Prediction.Instantly}");
				if (lp != null) G.GD.Print($"[cw-dump] local player: dead/spec={lp.IsDeadOrSpectactor} weapon={(w == null ? "none" : w.name + " clip=" + w.state.clips + " bag=" + w.state.bagSize)}");
			}
			catch (System.Exception e) { G.GD.Print("[cw-dump] local player: " + e.GetType().Name); }
			{
				int players = 0, playing = 0; var names = new System.Collections.Generic.SortedSet<string>();
				void A(G.Node n)
				{
					if (n is G.AudioStreamPlayer3D a3) { players++; if (a3.Playing) { playing++; names.Add(System.IO.Path.GetFileName(a3.Stream?.ResourcePath ?? "?")); } }
					else if (n is G.AudioStreamPlayer a2) { players++; if (a2.Playing) { playing++; names.Add(System.IO.Path.GetFileName(a2.Stream?.ResourcePath ?? "?")); } }
					foreach (var ch in n.GetChildren()) A(ch);
				}
				A(GetTree().Root);
				G.GD.Print($"[cw-dump] audio players {players}, playing {playing}: {string.Join(", ", names.Take(12))}; Play calls {CW.Port.AudioBridge.Plays}, null clips {CW.Port.AudioBridge.NullClips}: {string.Join(", ", CW.Port.AudioBridge.NullNames.Take(10))}");
			}
			foreach (var an in CW.Port.Object.FindObjectsOfType<CW.Port.Animation>())
			{
				if (!an.gameObject.activeInHierarchy || an.transform.root.name != "client_dm_game" && !an.transform.root.name.StartsWith("client_")) continue;
				var on = an.m_States.Where(st => st.m_Enabled).Select(st => $"{st.m_Name}@{st.time:F2}w{st.weight:F2}").ToList();
				G.GD.Print($"[cw-dump] anim '{an.gameObject.name}' under '{an.transform.root.name}': clips {an.m_States.Count}, playing [{string.Join(" ", on)}]");
			}
			{
				var gcam = CameraBridge.MainCamera;
				if (gcam != null)
				{
					var near = new System.Collections.Generic.List<(float d, string p)>();
					void N(G.Node n)
					{
						if (n is G.MeshInstance3D mi && mi.IsVisibleInTree() && mi.Mesh != null)
						{
							var bb = mi.GlobalTransform * mi.GetAabb();
							var c = gcam.GlobalPosition; var cl = new G.Vector3(Mathf.Clamp(c.X, bb.Position.X, bb.End.X), Mathf.Clamp(c.Y, bb.Position.Y, bb.End.Y), Mathf.Clamp(c.Z, bb.Position.Z, bb.End.Z));
							near.Add((cl.DistanceTo(c), mi.GetPath().ToString()));
						}
						foreach (var ch in n.GetChildren()) N(ch);
					}
					N(GetTree().Root);
					foreach (var (d, pth) in near.OrderBy(x => x.d).Take(8))
					{
						var mi = GetNode<G.MeshInstance3D>(pth);
						string mats = string.Join(",", Enumerable.Range(0, mi.GetSurfaceOverrideMaterialCount()).Select(i => mi.GetActiveMaterial(i) is G.ShaderMaterial sm2 ? System.IO.Path.GetFileNameWithoutExtension(sm2.Shader?.ResourcePath) + "/lm=" + sm2.GetShaderParameter(SN.Of("use_lightmap")) + "/tex=" + ((sm2.GetShaderParameter(SN.Of("main_tex")).AsGodotObject() as G.Texture2D)?.ResourcePath ?? "?") : mi.GetActiveMaterial(i)?.GetType().Name));
						G.GD.Print($"[cw-dump] near camera {d:F2} m: {pth.Substring(Math.Max(0, pth.Length - 70))} [{mats}]");
					}
					var alphaList = new System.Collections.Generic.List<string>();
					void A(G.Node n)
					{
						if (n is G.MeshInstance3D mi2 && mi2.IsVisibleInTree() && mi2.Mesh != null)
							for (int i = 0; i < mi2.GetSurfaceOverrideMaterialCount(); i++)
								if (mi2.GetActiveMaterial(i) is G.ShaderMaterial a2 && a2.Shader?.ResourcePath?.Contains("alpha") == true)
								{ var bb = mi2.GlobalTransform * mi2.GetAabb(); alphaList.Add($"{mi2.GetPath().ToString().Split('/').Last()} size={bb.Size} col={a2.GetShaderParameter(SN.Of("color"))} tex={(a2.GetShaderParameter(SN.Of("main_tex")).AsGodotObject() as G.Texture2D)?.ResourcePath}"); }
						foreach (var ch in n.GetChildren()) A(ch);
					}
					A(GetTree().Root);
					foreach (var a3 in alphaList.Take(30)) G.GD.Print($"[cw-dump] alpha {a3}");
					{
						var hist = new System.Collections.Generic.Dictionary<string, int>();
						foreach (var mr in CW.Port.Object.FindObjectsOfType<CW.Port.MeshRenderer>())
						{
							if (mr.m_Godot is not G.MeshInstance3D gmi || !gmi.IsVisibleInTree()) continue;
							var m0 = gmi.GetSurfaceOverrideMaterialCount() > 0 ? gmi.GetActiveMaterial(0) : null;
							string k = $"lmIdx={(mr.lightmapIndex is >= 0 and < 254 ? "in" : mr.lightmapIndex.ToString())} lmCount={CW.Port.SceneVisuals.Lightmaps.Count} mat={(m0 is G.ShaderMaterial q ? System.IO.Path.GetFileNameWithoutExtension(q.Shader.ResourcePath) + ":lm=" + q.GetShaderParameter(SN.Of("use_lightmap")) : m0?.GetType().Name ?? "none")}";
							hist[k] = (hist.TryGetValue(k, out var hv) ? hv : 0) + 1;
							if (m0 is G.ShaderMaterial q2 && q2.Shader?.ResourcePath?.Contains("/gen/") != true && hist[k] <= 3) G.GD.Print($"[cw-dump] legacy {mr.gameObject.name} {string.Join(",", mr.m_Materials.Select(x => x?.name + "/" + x?.shader?.m_Name))}");
							if (m0 is G.StandardMaterial3D && hist[k] <= 6) { string pp = ""; for (var t = mr.transform; t != null; t = t.parent) pp = t.name + (pp == "" ? "" : "/" + pp); G.GD.Print($"[cw-dump] stdmat {pp} mats={mr.m_Materials.Length}:{string.Join(",", mr.m_Materials.Select(x => x == null ? "null" : x.name + "/" + x.shader?.m_Name))} lmIdx={mr.lightmapIndex}"); }
						}
						foreach (var kv in hist.OrderByDescending(x => x.Value)) G.GD.Print($"[cw-dump] lmhist {kv.Value} {kv.Key}");
					}
					G.GD.Print($"[cw-dump] env: ambient={CW.Port.RenderSettings.ambientLight} lightmaps={CW.Port.LightmapSettings.lightmaps?.Length}");
				}
			}
			foreach (var mr in CW.Port.Object.FindObjectsOfType<CW.Port.MeshRenderer>())
			{
				if (!mr.gameObject.activeInHierarchy || mr.m_Godot == null || !mr.m_Godot.IsVisibleInTree()) continue;
				string pth = ""; bool underWeapon = false;
				for (var t = mr.transform; t != null; t = t.parent) { pth = t.name + (pth == "" ? "" : "/" + pth); if (t.name == "Arms_Weapons_Bone") underWeapon = true; }
				if (!underWeapon) continue;
				var gp = Transform.FromGodot(mr.m_Godot.GlobalPosition);
				G.GD.Print($"[cw-dump] weapon part {pth.Substring(Math.Max(0, pth.Length - 90))}: unity {mr.transform.position} godot {gp} d={(gp - mr.transform.position).magnitude:F2} localAabb={((G.MeshInstance3D)mr.m_Godot).GetAabb()} scale={((G.Node3D)mr.m_Godot).GlobalBasis.Scale} mesh={(mr.GetComponent<CW.Port.MeshFilter>()?.sharedMesh?.name)}");
			}
			var gc = CameraBridge.MainCamera;
			G.GD.Print($"[cw-dump] godot camera: {(gc == null ? "none" : gc.GetPath() + " " + gc.GlobalPosition)}");
			int meshes = 0, visible = 0;
			void Walk(G.Node n) { if (n is G.MeshInstance3D mi) { meshes++; if (mi.IsVisibleInTree()) visible++; } foreach (var ch in n.GetChildren()) Walk(ch); }
			Walk(GetTree().Root);
			G.GD.Print($"[cw-dump] MeshInstance3D: {meshes} ({visible} visible)");
			// material census of visible meshes
			int lm = 0, lmNoTex = 0, lmNoLm = 0, std = 0, stdNoTex = 0, none = 0, noUv2 = 0;
			void Mat(G.Node n)
			{
				if (n is G.MeshInstance3D mi && mi.IsVisibleInTree() && mi.Mesh != null)
					for (int si = 0; si < mi.Mesh.GetSurfaceCount(); si++)
					{
						var m = mi.GetSurfaceOverrideMaterial(si);
						if (m is G.ShaderMaterial sm)
						{
							lm++; if (sm.GetShaderParameter(SN.Of("main_tex")).VariantType == G.Variant.Type.Nil) lmNoTex++;
							if (sm.GetShaderParameter(SN.Of("lightmap")).VariantType == G.Variant.Type.Nil) lmNoLm++;
							if (mi.Mesh is G.ArrayMesh am2 && (am2.SurfaceGetFormat(si) & G.Mesh.ArrayFormat.FormatTexUV2) == 0) noUv2++;
						}
						else if (m is G.StandardMaterial3D st) { std++; if (st.AlbedoTexture == null) stdNoTex++; }
						else { none++; if (none <= 30) G.GD.Print($"[cw-dump] nooverride {mi.GetPath()} surf={si} mat={mi.Mesh.SurfaceGetMaterial(si)?.ResourceName}"); }
					}
				foreach (var ch in n.GetChildren()) Mat(ch);
			}
			Mat(GetTree().Root);
			G.GD.Print($"[cw-dump] surfaces: lightmapped {lm} (no tex {lmNoTex}, no lightmap {lmNoLm}, no UV2 {noUv2}); standard {std} (no tex {stdNoTex}); no override {none}; lightmaps loaded {SceneVisuals.Lightmaps.Count} [{string.Join(",", SceneVisuals.Lightmaps.Select(l => l == null ? "null" : l.width + "x" + l.height))}]");
			{
				var rs = CW.Port.Object.FindObjectsOfType<CW.Port.Renderer>();
				var unbound = rs.Where(r => r.m_Godot == null).ToList();
				G.GD.Print($"[cw-dump] renderers {rs.Length}, unbound {unbound.Count}");
				// shadow-distance study: view-space depth range of the visible renderers' world AABBs (Unity space)
				var mc = CW.Port.Camera.allCameras.Where(c => c.isActiveAndEnabled && c.targetTexture == null && c.clearFlags != CW.Port.CameraClearFlags.Depth).OrderBy(c => c.depth).ThenBy(c => c.m_EnableSeq).LastOrDefault();
				if (mc != null)
				{
					var w2c = mc.transform.worldToLocalMatrix; float tanY = Mathf.Tan(mc.fieldOfView * 0.5f * Mathf.Deg2Rad), tanX = tanY * mc.aspect;
					var rows = new System.Collections.Generic.List<(float max, float min, string n, bool rc, bool cs)>();
					foreach (var r in rs.Where(r => r.m_Godot != null && r.enabled && r.gameObject.activeInHierarchy))
					{
						var b = r.bounds; float zmin = float.MaxValue, zmax = float.MinValue; bool any = false;
						for (int i = 0; i < 8; i++)
						{
							var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
							var v = w2c.MultiplyPoint3x4(c); zmin = Mathf.Min(zmin, v.z); zmax = Mathf.Max(zmax, v.z);
						}
						// AABB vs frustum: view-space corners all outside one plane -> culled (conservative, like a plane test)
						var cs8 = new Vector3[8];
						for (int i = 0; i < 8; i++) cs8[i] = w2c.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
						any = !(cs8.All(v => v.z < mc.nearClipPlane) || cs8.All(v => v.x > v.z * tanX) || cs8.All(v => v.x < -v.z * tanX) || cs8.All(v => v.y > v.z * tanY) || cs8.All(v => v.y < -v.z * tanY));
						if (any) rows.Add((zmax, zmin, r.gameObject.name, r.receiveShadows, r.castShadows));
					}
					G.GD.Print($"[cw-dump] shadowstudy cam '{mc.name}' fov {mc.fieldOfView} near {mc.nearClipPlane} shadowDistance {QualitySettings.shadowDistance} cascades {QualitySettings.shadowCascades}; {rows.Count} renderers with a corner in view");
					foreach (var x in rows.Where(x => x.min < QualitySettings.shadowDistance).OrderByDescending(x => x.max).Take(25)) G.GD.Print($"[cw-dump]   zmax {x.max:F2} zmin {x.min:F2} recv {x.rc} cast {x.cs} {x.n}");
				}
				foreach (var r in unbound.Take(8))
				{
					var n = r.transform.m_Node;
					G.GD.Print($"[cw-dump]   unbound {r.GetType().Name} '{r.gameObject.name}' node={(n == null ? "null" : n.GetType().Name + " children=[" + string.Join(",", n.GetChildren().Select(c => c.GetType().Name + ":" + c.Name)) + "]")}");
				}
			}
			foreach (var r in CW.Port.Object.FindObjectsOfType<CW.Port.SkinnedMeshRenderer>().Where(r => r.gameObject.activeInHierarchy && r.m_Godot != null && r.m_Godot.IsVisibleInTree()).Take(12))
			{
				var acl = r.transform.parent?.GetComponent<AutoCustomLod>();
				string pathx = ""; for (var t = r.transform; t != null; t = t.parent) pathx = t.name + (pathx == "" ? "" : "/" + pathx);
				G.GD.Print($"[cw-dump] VISIBLE skinned {pathx} unityEnabled={r.enabled} acl={(acl == null ? "none" : "locked=" + acl.locked)} ent={(r.transform.root.GetComponentInChildren<EntityNetPlayer>()?.playerInfo.Nick ?? "-")} mats=[{string.Join(",", r.sharedMaterials.Select(m => m == null ? "null" : $"{m.name}/{m.shader?.name}/fk={(m.m_Props.TryGetValue("_IsFakePlayer", out var fv) ? fv + ":" + fv?.GetType().Name : "none")}"))}] godotMat=[{string.Join(",", Enumerable.Range(0, ((G.MeshInstance3D)r.m_Godot).GetSurfaceOverrideMaterialCount()).Select(i => ((G.MeshInstance3D)r.m_Godot).GetActiveMaterial(i) is G.ShaderMaterial sm ? sm.Shader?.ResourcePath + ":clip=" + sm.GetShaderParameter(SN.Of("fake_player_clip")) : ((G.MeshInstance3D)r.m_Godot).GetActiveMaterial(i)?.GetType().Name))}]");
			}
			foreach (var r in CW.Port.Object.FindObjectsOfType<CW.Port.SkinnedMeshRenderer>().Where(r => r.gameObject.activeInHierarchy).Take(0))
			{
				var gi = r.m_Godot;
				if (gi == null)
				{
					var bones = r.bones ?? new CW.Port.Transform[0];
					var n = r.transform.m_Node;
					G.GD.Print($"[cw-dump]     bones {bones.Length}, null {bones.Count(b => b == null)}, on skeleton {bones.Count(b => b != null && b.m_Skeleton != null)}, with node {bones.Count(b => b != null && b.m_Node != null)}; first bone '{bones.FirstOrDefault(b => b != null)?.name}' node={(bones.FirstOrDefault(b => b != null)?.m_Node?.GetType().Name ?? "-")}; smr node={(n == null ? "null" : n.GetType().Name + " " + n.Name + " parent " + n.GetParent()?.Name)}");
				}
				if (gi != null && !gi.IsVisibleInTree() && r.gameObject.name == "Arms")
				{
					var chain = new System.Collections.Generic.List<string>();
					var byNode = new System.Collections.Generic.Dictionary<G.Node, CW.Port.Transform>();
					foreach (var tr in CW.Port.Object.FindObjectsOfTypeAll(typeof(CW.Port.Transform)).OfType<CW.Port.Transform>()) if (tr.m_Node != null) byNode[tr.m_Node] = tr;
					for (G.Node a = gi; a != null; a = a.GetParent()) if (a is G.Node3D n3)
						chain.Add(n3.Name + (n3.Visible ? "" : "(HIDDEN)") + (byNode.TryGetValue(n3, out var ut) ? $"[{ut.gameObject.name} self={ut.gameObject.activeSelf}]" : "[unbound]"));
					G.GD.Print("[cw-dump]     godot chain: " + string.Join(" < ", chain));
				}
				G.GD.Print($"[cw-dump] skinned '{r.gameObject.name}' under '{r.transform.root.name}' layer={r.gameObject.layer} enabled={r.enabled} godot={(gi == null ? "unbound" : (gi.IsVisibleInTree() ? "visible" : "hidden") + " layers=" + gi.Layers + " at " + gi.GlobalPosition)} unity pos={r.transform.position}");
			}
			foreach (var we in GetTree().Root.FindChildren("*", "WorldEnvironment", true, false).OfType<G.WorldEnvironment>())
				G.GD.Print($"[cw-dump] env: sky={(we.Environment.Sky != null)} skybox={CW.Port.RenderSettings.skybox?.name}/{CW.Port.RenderSettings.skybox?.shader?.m_Name} bg={we.Environment.BackgroundMode} fog={we.Environment.FogEnabled} density={we.Environment.FogDensity} fogcol={we.Environment.FogLightColor} ambient={we.Environment.AmbientLightColor} tonemap={we.Environment.TonemapMode}");
		}
		/// test aid: turn the local player's view (MoveState.euler, what mouse look accumulates into) to the nearest live
		/// other player's chest; the camera follows next frame like after a mouse move
		static void AimAtNearest()
		{
			var lp = ClientGameOrNull?.LocalPlayer; var cam = CW.Port.Camera.main;
			if (lp?.Controller == null || cam == null) { G.GD.Print($"[cw-aim] not ready: local player {(lp == null ? "none" : lp.IsDeadOrSpectactor ? "dead/spectator" : "ok")}, controller {(lp?.Controller != null)}, main camera {cam?.gameObject.name}"); return; }
			// targets = the server's real players (the client list also holds non-player fakes)
			ServerNetPlayer best = null; float bd = float.MaxValue;
			if (ServerGameOrNull != null)
				foreach (var pl in ServerGameOrNull.ServerNetPlayers)
					if (pl != null && pl.playerInfo.playerID != lp.playerInfo.playerID && !pl.IsDeadOrSpectactor && (pl.Position - cam.transform.position).sqrMagnitude < bd
						&& !CW.Port.Physics.Linecast(cam.transform.position, pl.Position + new CW.Port.Vector3(0, 0.3f, 0), PhysicsUtility.level_layers))   // in clear sight
					{ bd = (pl.Position - cam.transform.position).sqrMagnitude; best = pl; }
			if (best == null)
			{
				foreach (var pl in ServerGameOrNull?.ServerNetPlayers ?? new System.Collections.Generic.List<ServerNetPlayer>())
					if (pl.playerInfo.playerID != lp.playerInfo.playerID && CW.Port.Physics.Linecast(cam.transform.position, pl.Position + new CW.Port.Vector3(0, 0.3f, 0), out var bh, PhysicsUtility.level_layers))
						G.GD.Print($"[cw-aim] {pl.playerInfo.Nick} at {pl.Position} blocked by '{bh.collider?.gameObject.name}' (layer {bh.collider?.gameObject.layer}) at {bh.point}, cam {cam.transform.position} alive={pl.IsAlive}");
				G.GD.Print("[cw-aim] no target in clear sight"); return;
			}
			var want = CW.Port.Quaternion.LookRotation(best.Position + new CW.Port.Vector3(0, 0.3f, 0) - cam.transform.position).eulerAngles;
			var have = cam.transform.eulerAngles;
			float D(float a) { a %= 360f; return a > 180f ? a - 360f : a < -180f ? a + 360f : a; }
			lp.Controller.state.euler.y += D(want.y - have.y);
			lp.Controller.state.euler.x += D(want.x - have.x);
			G.GD.Print($"[cw-aim] target {best.playerInfo.Nick} at {best.Position} dist {CW.Port.Mathf.Sqrt(bd):F1}; delta yaw {D(want.y - have.y):F1} pitch {D(want.x - have.x):F1}");
		}
		static string s_HostMap; bool m_Hosted; int m_ProfileFrame = -1;
		bool m_LoadProfiled;   // --cw-loadprofile: the level-load summary has been printed
		internal void TickA()
		{
			m_Frame++;
			foreach (var d in s_Dumps) if (d.Due(m_Frame)) Dump();
			foreach (var st in s_SelfTest) if (st.Due(m_Frame)) CW.Port.SelfTest.Start(m_Frame);
			CW.Port.SelfTest.Tick(m_Frame);
			foreach (var ta in s_Aim) if (ta.Due(m_Frame)) AimAtNearest();
			foreach (var tb in s_Bring)
				if (tb.Due(m_Frame) && ServerGameOrNull != null && ClientGameOrNull?.LocalPlayer is { } me && CW.Port.Camera.main is { } mc)
				{
					var bot = ServerGameOrNull.ServerNetPlayers.FirstOrDefault(sp => sp.IsAlive && sp.playerInfo.playerID != me.playerInfo.playerID);
					if (bot?.Controller != null)
					{
						var fwd = mc.transform.forward; fwd.y = 0; fwd = fwd.normalized;
						bot.Controller.Position = me.Position + fwd * 5f;
						G.GD.Print($"[cw-bring] {bot.playerInfo.Nick} -> {bot.Controller.Position}");
					}
				}
			if (s_BringTo != null && m_Frame % 60 == 0 && ServerGameOrNull != null)
			{
				var shooter = ServerGameOrNull.ServerNetPlayers.FirstOrDefault(sp => sp.IsAlive && sp.playerInfo?.Nick == s_BringTo);
				if (shooter?.Controller != null)
				{
					// first of 8 directions (from the shooter's view yaw) with >= 4 m of open level geometry at eye height
					var eye = shooter.Controller.rootCamera != null ? shooter.Controller.rootCamera.position : shooter.Position + CW.Port.Vector3.up * 1.5f;
					CW.Port.Vector3? spot = null;
					for (int d = 0; d < 8 && spot == null; d++)
					{
						var dir = CW.Port.Quaternion.Euler(0, shooter.Euler.y + 45f * d, 0) * CW.Port.Vector3.forward;
						float clear = CW.Port.Physics.Raycast(eye, dir, out var hit, 6f, PhysicsUtility.level_layers) ? hit.distance : 6f;
						if (clear >= 4f) spot = shooter.Position + dir * (clear - 1f);
					}
					foreach (var sp in ServerGameOrNull.ServerNetPlayers)
						if (spot != null && sp != shooter && sp.IsAlive && sp.Controller != null && (sp.Position - shooter.Position).magnitude > 8f)
						{
							sp.Controller.Position = spot.Value;
							G.GD.Print($"[cw-bring-to] {sp.playerInfo?.Nick} -> {sp.Controller.Position} (clear line from {s_BringTo} at {shooter.Position})");
						}
				}
			}
			foreach (var th in s_HitTest)
				if (th.Due(m_Frame) && ServerGameOrNull != null)
					foreach (var sp in ServerGameOrNull.ServerNetPlayers)
					{
						if (!sp.IsAlive) continue;
						var target = sp.Position + new CW.Port.Vector3(0, 0.3f, 0);
						var ray = new CW.Port.Ray(target + new CW.Port.Vector3(3f, 0, 0), CW.Port.Vector3.left);
						var hits = new System.Collections.Generic.List<eRaycastHit>();
						ServerGameOrNull.RaycastAll(ray, 0f, hits);
						G.GD.Print($"[cw-hittest] {sp.playerInfo.Nick} at {sp.Position}: {hits.Count} hits");
					}
			foreach (var t in s_RenderFrom) if (t.Due(m_Frame)) { G.RenderingServer.RenderLoopEnabled = true; G.GD.Print("[cw-render] on"); }
			foreach (var t in s_RenderUntil) if (t.Due(m_Frame)) { G.RenderingServer.RenderLoopEnabled = false; G.GD.Print("[cw-render] off"); }
			if (s_Quit != null && s_Quit.Due(m_Frame)) { G.GD.Print("[cw-quit]"); UnityRuntime.QuitRequested = true; }
			// Main.GameModeInfo needs Peer and its HostInfo (after login)
			if (s_MatchPoints >= 0 && m_Frame % 30 == 0 && CW.Port.Object.FindObjectOfType<Peer>() != null)
			{
				// Main.GameModeInfo = Globals.I.maps[HostInfo.MapIndex].GameModes[GameMode], each link checked (no NRE before login)
				var gl = CW.Port.Object.FindObjectOfType<Globals>(); var hi = Peer.Info;
				if (gl != null && gl.maps != null && hi != null && hi.MapIndex >= 0 && hi.MapIndex < gl.maps.Length && gl.maps[hi.MapIndex].GameModes != null
					&& gl.maps[hi.MapIndex].GameModes.TryGetValue(hi.GameMode, out var gm) && gm != null && gm.matchNeededPoints != s_MatchPoints)
				{ gm.matchNeededPoints = s_MatchPoints; G.GD.Print($"[cw-match-points] {s_MatchPoints}"); }
			}
			if (s_AimFire != null && (s_Aiming || s_AimFire.Due(m_Frame))) { s_Aiming = true; AimFire(); }
			if (s_NetLog && CW.Port.GameTime.realtimeSinceStartup >= s_NextBeat)
			{
				s_NextBeat = CW.Port.GameTime.realtimeSinceStartup + 5f; G.GD.Print($"[beat] {CW.Port.GameTime.realtimeSinceStartup:F0}s frame {m_Frame}");
				// server view of each player + the hit test a centred shot along its view would get (ServerAmmunitions.SingleAttack ray, no spread)
				if (ServerGameOrNull != null)
					foreach (var sp in ServerGameOrNull.ServerNetPlayers)
					{
						string shot = "";
						if (sp.IsAlive && sp.Controller?.rootCamera != null)
						{
							var e = sp.Euler;
							var ray = new CW.Port.Ray(sp.Controller.rootCamera.position, CW.Port.Quaternion.Euler(e.x + 90f, e.y, e.z) * new CW.Port.Vector3(0, 0, 1));
							var hits = new System.Collections.Generic.List<eRaycastHit>();
							ServerGameOrNull.RaycastAll(ray, sp.playerInfo.packetLatency, hits);
							foreach (var h in CW.Port.Physics.RaycastAll(ray, 200f, PhysicsUtility.level_layers)) hits.Add(new eRaycastHit(h));
							hits.Sort(new eRaycastSorter());
							shot = $" ray {ray.origin}->{ray.direction} hits {hits.Count}: " + string.Join(", ", hits.Take(3).Select(h => $"{h.transform?.name}@{h.distance:F1}"));
						}
						G.GD.Print($"[cw-srv] {sp.playerInfo?.Nick} id {(int)sp.ID} alive {sp.IsAlive} hp {sp.Health:F0} pos {sp.Position} euler {sp.Euler} lat {sp.playerInfo?.packetLatency:F3}{shot}");
					}
			}
			if (s_NoFog && CW.Port.RenderSettings.Env != null) CW.Port.RenderSettings.Env.FogEnabled = false;
			if (s_Cam >= 0 && m_Frame == 2)
			{
				var cams = CW.Port.Object.FindObjectsOfType<CW.Port.Camera>();
				if (s_Cam < cams.Length) { cams[s_Cam].enabled = true; G.GD.Print("[cw-cam] " + cams[s_Cam].gameObject.name + " " + cams[s_Cam].transform.position); }
			}
		}
		internal void TickB()
		{
			// --cw-loadprofile: Loader.cs prints these once a level's content has been built (NATIVE_PLAN 1.1)
			if (CW.Port.LoadTiming.On && !m_LoadProfiled && SingletoneForm<Console>.Instance != null)
				try
				{
					if (Console.Entries.Any(e => e.text.StartsWith("LoadLevel loaded all content"))) { m_LoadProfiled = true; CW.Port.LoadTiming.Print("level load"); }
				}
				catch (System.NullReferenceException) { }
			// --cw-host <map>: once the profile is loaded, host a match with the game's own "Create hidden server" (CVars.hidden)
			if (s_HostMap != null && LoadProfile.profileLoaded && !m_Hosted)
			{
				if (m_ProfileFrame < 0) m_ProfileFrame = m_Frame;
				if (m_Frame >= m_ProfileFrame + 300 && (s_HostAt == null || s_HostAt.Due(m_Frame)))
				{
					m_Hosted = true;
					int idx = System.Array.FindIndex(Globals.I.maps, m => string.Equals(m.Name, s_HostMap, System.StringComparison.OrdinalIgnoreCase));
					G.GD.Print($"[cw-host] {s_HostMap} -> Globals.I.maps[{idx}]");
					if (idx >= 0)
					{
						// what the game's own "Create a game" window (ServerGUI) does: its defaults, then its CREATE button body.
						// (CVars.hidden names the server "Developer ...", where ServerLoad drops non-moderator players.)
						Peer.Info = new HostInfo();
						Main.HostInfo.MapIndex = idx;
						Main.HostInfo.MapName = Globals.I.maps[idx].Name;
						Peer.Info.GameMode = Globals.I.maps[idx].Modes[0];
						Main.HostInfo.Name = Main.UserInfo.nick + "'i game";
						EventFactory.Call("HideSearchGames");
						Peer.IsHost = true;
						Peer.CreateServer();
					}
				}
			}
			// the body of the game's own "addbot" console command (CVars.addbot, Admin only): AddBot RPC to the server
			foreach (var t in s_MatchEnd)
				if (t.Due(m_Frame) && ServerGameOrNull != null) { G.GD.Print("[cw-matchend]"); ServerGameOrNull.RoundEnd(); ServerGameOrNull.MatchEnd(); }
			foreach (var (t, sec) in s_RoundTime)
				if (t.Due(m_Frame)) { G.GD.Print($"[cw-roundtime] {Main.GameModeInfo.matchRoundTime} -> {sec}"); Main.GameModeInfo.matchRoundTime = sec; }
			foreach (var (t, n) in s_Bots)
				if (t.Due(m_Frame))
					for (int b = 0; b < n; b++)
						eNetwork.RPC("AddBot", new eNetworkPlayer(), Globals.I.version, eNetwork.password, IDUtil.BotID, CW.Net.GameNet.AllocateViewId(), default(CW.Net.NetMessageInfo));
			if (s_ListContent is { } lc && lc.t.Due(m_Frame))
			{
				// the game's own URL builders (Loader.Download prefixes the content server): every weapon x {weapon, hands, lod},
				// every mastering mod x {mod, lod}
				var urls = new System.Collections.Generic.SortedSet<string>();
				string cdn = "http://cdn-01.contractwarsgame.com/standalone/";
				foreach (int wi in System.Enum.GetValues(typeof(Weapons)))
				{
					string n; try { n = EnumNames.Weapons((Weapons)wi); } catch { continue; }
					if (string.IsNullOrEmpty(n)) continue;
					foreach (WeaponPrefabType pt in System.Enum.GetValues(typeof(WeaponPrefabType)))
						try { urls.Add(cdn + Utility.GetWeaponPrefabPath(n, pt) + Utility.GetWeaponPrefabName(n, pt) + ".unity3d"); } catch { }
				}
				foreach (var mod in ModsStorage.Instance().Mods.Values)
				{
					try { urls.Add(cdn + WWWUtil.ModsUrl(mod)); } catch { }
					try { urls.Add(cdn + WWWUtil.ModsLodUrl(mod)); } catch { }
				}
				// icons/textures of every mod (ModIconsDownloader: <Type>_<EngShortName>_small/_big, camo -> camo/icons .jpg +
				// camo/textures _texture.unity3d)
				foreach (var mod in ModsStorage.Instance().Mods.Values)
				{
					string bn = string.Concat(mod.Type, "_", mod.EngShortName);
					if (mod.Type == ModType.camo)
					{
						urls.Add(cdn + "files/customization/camo/icons/" + bn + "_small.jpg");
						urls.Add(cdn + "files/customization/camo/icons/" + bn + "_big.jpg");
						urls.Add(cdn + "files/customization/camo/textures/" + bn + "_texture.unity3d");
					}
					else
					{
						urls.Add(cdn + "files/customization/mod/icons/" + bn + "_small.png");
						urls.Add(cdn + "files/customization/mod/icons/" + bn + "_big.png");
					}
				}
				// levels (Loader/SplashController/NetworkSettingsController: fixed scenes, every map + _add, each with .meta)
				var scenes = new System.Collections.Generic.List<string> { "build", "preweapon", "_cache_add", "_newWWW_add", "add", "server_add" };
				try { foreach (var m in Globals.I.maps) if (m != null && !string.IsNullOrEmpty(m.Name)) { scenes.Add(m.Name); scenes.Add(m.Name + "_add"); } } catch { }
				foreach (string mn in System.Enum.GetNames(typeof(Maps))) { scenes.Add(mn); scenes.Add(mn + "_add"); }
				foreach (string sc in scenes) { urls.Add(cdn + "Levels/" + sc + ".unity3d"); urls.Add(cdn + "Levels/" + sc + ".meta"); }
				// LoadingGUI splash per map (+ hardcore), MainHelpGUI help images, SplashGUI splash, AdditivePrefabDownloader "Snow"
				foreach (string mn in System.Enum.GetNames(typeof(Maps))) urls.Add(cdn + "img/levelsplash/" + mn + ".jpg");
				urls.Add(cdn + "img/levelsplash/hardcore.jpg");
				foreach (string h in new[] { "help_mainmenu.png", "help_weapons.png", "help_skills.png", "help_battle.png" }) urls.Add(cdn + "img/help/" + h);
				urls.Add(cdn + "splash_client.jpg"); urls.Add(cdn + "splash.jpg");
				urls.Add(cdn + "Events/Winter/Snow.unity3d");
				System.IO.File.WriteAllLines(lc.file, urls);
				G.GD.Print($"[cw-list-content] {urls.Count} urls -> {lc.file}");
			}
			foreach (var (t, d) in s_Mouse)
				if (t.Due(m_Frame)) G.Input.ParseInputEvent(new G.InputEventMouseMotion { Relative = d, ScreenRelative = d, Position = new G.Vector2(683, 384) });
			foreach (var (t, spec) in s_JoinListed)
				if (t.Due(m_Frame))
				{
					var jp = spec.Split(':');
					var h = new HostInfo();
					h.FromJSON("{\"ip\":\"" + jp[0] + "\",\"port\":" + jp[1] + ",\"name\":\"listed\",\"maxPlayers\":12,\"gameMode\":0,\"proto\":\"" + LegacyServers.Protocol + "\"}");
					h.MapName = jp[2];
					G.GD.Print($"[cw-join-listed] {jp[0]}:{jp[1]} listed map {h.MapName} / {h.GameMode}");
					Peer.JoinGame(h);
				}
			foreach (var (t, spec) in s_Bursts)
				if (t.Due(m_Frame)) { var bp = spec.Split(':', 2); s_BurstLeft = int.Parse(bp[0]); s_BurstDir = bp[1]; System.IO.Directory.CreateDirectory(s_BurstDir); G.GD.Print($"[cw-burst] {s_BurstLeft} frames -> {s_BurstDir}"); }
			if (s_BurstLeft > 0)
			{
				s_BurstImgs.Add((m_Frame, CW.Port.GameTime.realtimeSinceStartup, GetViewport().GetTexture().GetImage()));
				if (--s_BurstLeft == 0)
				{
					float t0 = s_BurstImgs[0].t;
					for (int bi = 0; bi < s_BurstImgs.Count; bi++) s_BurstImgs[bi].img.SavePng(System.IO.Path.Combine(s_BurstDir, $"f{bi:D3}_{(s_BurstImgs[bi].t - t0) * 1000f:F0}ms.png"));
					G.GD.Print($"[cw-burst] wrote {s_BurstImgs.Count} frames"); s_BurstImgs.Clear();
				}
			}
			foreach (var (t, file) in s_Shots)
				if (t.Due(m_Frame)) { GetViewport().GetTexture().GetImage().SavePng(file); G.GD.Print($"[cw-shot] {file} frame {m_Frame} draw {G.Engine.GetFramesDrawn()} t {CW.Port.GameTime.realtimeSinceStartup:F3}"); }
		}
		internal void TickC()
		{
			foreach (var (t, spec) in s_Http)
				if (t.Due(m_Frame))
				{
					string url = spec.Replace("{userID}", Main.UserInfo?.userID.ToString() ?? "").Replace("{socialID}", Main.UserInfo?.socialID ?? "");
					G.GD.Print("[cw-http] " + url);
					HtmlLayer.Request(url, (text, u) => G.GD.Print($"[cw-http] OK {url} ({text?.Length ?? 0} chars): " + (text ?? "").Replace('\n', ' ')[..System.Math.Min(160, (text ?? "").Length)]),
						(e, u) => G.GD.Print($"[cw-http] FAIL {url}: {e?.Message}"), string.Empty, string.Empty);
				}
			foreach (var (t, pre) in s_ShadowDump) if (t.Due(m_Frame)) ShadowBridge.DumpPrefix = pre;
			foreach (var (t, xyz) in s_Rays)
				if (t.Due(m_Frame))
				{
					var f = xyz.Split(',');
					var o = new CW.Port.Vector3(float.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture));
					bool hit = CW.Port.Physics.Raycast(o, CW.Port.Vector3.down, out var rh, 400f, ~0);
					G.GD.Print(hit ? $"[cw-ray] from {o} down: hit {(rh.collider != null ? rh.collider.gameObject.name + "/L" + rh.collider.gameObject.layer : "?")} at y={rh.point.y:F2} (dist {rh.distance:F2})" : $"[cw-ray] from {o} down: NOTHING within 400");
				}
			foreach (var (t, sec) in s_RHold)
				if (t.Due(m_Frame))
				{
					var c = new G.Vector2(683, 384);
					G.Input.ParseInputEvent(new G.InputEventMouseButton { ButtonIndex = G.MouseButton.Right, Pressed = true, Position = c, GlobalPosition = c });
					s_RReleaseAt = CW.Port.GameTime.realtimeSinceStartup + sec; G.GD.Print($"[cw-rhold] {sec}s");
				}
			if (s_RReleaseAt >= 0f && CW.Port.GameTime.realtimeSinceStartup >= s_RReleaseAt)
			{
				var c = new G.Vector2(683, 384); s_RReleaseAt = -1f;
				G.Input.ParseInputEvent(new G.InputEventMouseButton { ButtonIndex = G.MouseButton.Right, Pressed = false, Position = c, GlobalPosition = c });
			}
			foreach (var (t, pos) in s_Clicks)
			{
				// hover first (IMGUI buttons test the cursor), then press and release on later frames, like a user
				if (t.Due(m_Frame)) G.Input.ParseInputEvent(new G.InputEventMouseMotion { Position = pos, GlobalPosition = pos });
				int f = t.FiredFrame;
				if (f >= 0 && (f + 3 == m_Frame || f + 6 == m_Frame))
				{
					G.Input.ParseInputEvent(new G.InputEventMouseButton { ButtonIndex = G.MouseButton.Left, Pressed = f + 3 == m_Frame, Position = pos, GlobalPosition = pos });
					G.GD.Print($"[cw-click] {(f + 3 == m_Frame ? "press" : "release")} {pos} at {CW.Port.GameTime.realtimeSinceStartup:F1}s");
				}
			}
			if (s_CVars.Count > 0 && CW.Port.GameTime.frameCount > 1)   // every frame: getGlobals would overwrite them
			{
				bool first = !s_CVarsSet; s_CVarsSet = true;
				foreach (var cv in s_CVars)
				{
					var kv = cv.Split('=', 2);
					var fi = typeof(CVars).GetField(kv[0], System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
					if (fi == null || kv.Length != 2) { if (first) G.GD.PushError($"[cw-cvar] unknown {cv}"); continue; }
					object v = fi.FieldType == typeof(bool) ? kv[1] == "1" || kv[1].ToLowerInvariant() == "true" : System.Convert.ChangeType(kv[1], fi.FieldType, System.Globalization.CultureInfo.InvariantCulture);
					fi.SetValue(null, v);
					if (first) G.GD.Print($"[cw-cvar] {kv[0]} = {v}");
				}
			}
			foreach (var (t, name) in s_Vision)
				if (t.Due(m_Frame) && CW.Port.Camera.main is { } cam)
				{
					// as ClientNetPlayer at spawn; switched on a second later (the clan-ability key), once the component started
					G.GD.Print($"[cw-vision] {name} added to {cam.name}");
					if (name == "thermal") { Thermal.AddTo(cam.gameObject); Thermal.ForceSwitchOff(); }
					else Binocular.AddTo(cam.gameObject);
					s_VisionOn = (name, CW.Port.GameTime.realtimeSinceStartup + 1f);
				}
			if (s_VisionOn is { } vo && CW.Port.GameTime.realtimeSinceStartup >= vo.at)
			{
				s_VisionOn = null;
				if (vo.name == "thermal") Thermal.StartSwitch(true); else Binocular.StartSwitch(true);
				G.GD.Print($"[cw-vision] {vo.name} switched on");
				CWBoot.ConsoleSeen.TryAdd("cw-vision on", CW.Port.GameTime.realtimeSinceStartup);   // for "@cw-vision on+<s>" triggers
			}
			foreach (var (t, name) in s_AddComp)
				if (t.Due(m_Frame) && ClientGameOrNull?.LocalPlayer != null)
				{
					G.GD.Print($"[cw-addcomp] {name}");
					if (name == "ShowCross") ClientGameOrNull.gameObject.AddComponent<ShowCross>();
					else if (name == "CrossHair") ClientGameOrNull.gameObject.AddComponent<CrossHair>();
					else if (name == "DebugAnimations") ClientGameOrNull.LocalPlayer.Controller.gameObject.AddComponent<DebugAnimations>();
				}
			foreach (var (t, name) in s_Events)
				if (t.Due(m_Frame))
				{
					G.GD.Print($"[cw-event] {name}");
					if (name == "@results") { EventFactory.Call("ShowMatchEndResult", new object[1] { SampleMatchResult() }); continue; }
					if (name == "@league") { OpenSampleLeague(); continue; }
					if (name.StartsWith("@league-")) { SampleLeagueStep(name.Substring(8)); continue; }
					// NewPlayerTutorial: what LoadProfile does for a level-0 profile (hint list + MainGUIShowTutor)
					if (name.StartsWith("Quality=")) { var g = Main.UserInfo.settings.graphics; g.Level = (QualityLevelUser)int.Parse(name.Substring(8)); g.OnProfileChanged(true); G.GD.Print($"[cw-quality] level {g.Level} post {g.PostEffects} shadowDist {g.ShadowDistance} qs {QualitySettings.GetQualityLevel()}"); }   // --cw-event <when>:Quality=0..6 (0 = VeryLow ... 5 = Max)
					else if (name == "NewPlayerTutorial") { MainGUI.Instance.tutor.InitHintList(); EventFactory.Call("MainGUIShowTutor"); }
					else EventFactory.Call(name);
				}
			foreach (var (t, text) in s_Chat)
				if (t.Due(m_Frame)) { EventFactory.Call("ChatMessage", new object[] { (int)ChatInfo.gameflow_message, "cw-test", text }); G.GD.Print($"[cw-chat] {text}"); }
			foreach (var (t, spec) in s_Keys)
				if (t.Due(m_Frame))
				{
					var parts = spec.Split('+'); var key = G.OS.FindKeycodeFromString(parts[0]);
					float hold = parts.Length > 1 ? float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : 0f;
					// MouseLeft / MouseRight: a mouse button held the same way (fire / aim)
					if (parts[0] is "MouseLeft" or "MouseRight")
					{
						var mb = parts[0] == "MouseLeft" ? G.MouseButton.Left : G.MouseButton.Right; var mpos = new G.Vector2(683, 384);
						G.Input.ParseInputEvent(new G.InputEventMouseButton { ButtonIndex = mb, Pressed = true, Position = mpos, GlobalPosition = mpos });
						s_HeldMouse.Add((mb, m_Frame + 3, CW.Port.GameTime.realtimeSinceStartup + hold));
						G.GD.Print($"[cw-key] {parts[0]} hold {hold}s");
						continue;
					}
					G.Input.ParseInputEvent(new G.InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
					s_Held.Add((key, m_Frame + 3, CW.Port.GameTime.realtimeSinceStartup + hold));
					G.GD.Print($"[cw-key] {parts[0]} hold {hold}s");
				}
			for (int h = s_HeldMouse.Count - 1; h >= 0; h--)
				if (m_Frame >= s_HeldMouse[h].releaseFrame && CW.Port.GameTime.realtimeSinceStartup >= s_HeldMouse[h].releaseAt)
				{ var mpos = new G.Vector2(683, 384); G.Input.ParseInputEvent(new G.InputEventMouseButton { ButtonIndex = s_HeldMouse[h].mb, Pressed = false, Position = mpos, GlobalPosition = mpos }); s_HeldMouse.RemoveAt(h); }
			for (int h = s_Held.Count - 1; h >= 0; h--)
				if (m_Frame >= s_Held[h].releaseFrame && CW.Port.GameTime.realtimeSinceStartup >= s_Held[h].releaseAt)
				{ G.Input.ParseInputEvent(new G.InputEventKey { Keycode = s_Held[h].key, PhysicalKeycode = s_Held[h].key, Pressed = false }); s_Held.RemoveAt(h); }
		}
	}
}
