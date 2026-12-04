using System;
using System.Collections.Generic;
using CW.Port;

namespace CW.Bots
{
	/// Server-side bots: keeps the bot quota, feeds the bots what they can perceive (gunfire, damage, kills, team
	/// callouts), and runs each bot's brain once per server tick, before the players' own tick consumes the commands.
	///
	/// A bot is an ordinary ServerNetPlayer (same movement, weapons, hit boxes, damage, scoring, network replication) that
	/// has no client: its PlayerCmds come from BotBrain instead of the network. Everything a bot does goes through the
	/// same input path as a human, so the server's rules (spread, recoil, speed, reload times) apply to it unchanged.
	internal static class BotManager
	{
		internal static readonly List<BotBrain> Bots = new();
		static System.Random s_Rng = new();
		internal static void Reseed(int seed) => s_Rng = new System.Random(seed);
		static float s_NextQuotaCheck, s_NextStatus, s_NextCostLog;
		static double s_CostSum, s_CostMax; static int s_CostN;
		static BaseServerGame s_Game;
		static int s_NameCursor = -1;

		// ------------------------------------------------------------------ shared knowledge
		/// where fights happened recently (shots, hits, deaths): the map's hot zones, learnt during the match
		internal struct Hotspot { public Vector3 Pos; public float Time; public float Weight; }
		internal static readonly List<Hotspot> Hotspots = new();

		/// what a team knows: callouts from teammates (bots) about enemies they saw
		internal struct Callout { public ServerNetPlayer Enemy; public Vector3 Pos; public float Time; public ServerNetPlayer From; }
		internal static readonly List<Callout> Callouts = new();

		/// a ring of recent positions per player: lets a bot's aim lag behind a moving target like a human's does
		internal sealed class Track { public readonly Vector3[] Pos = new Vector3[48]; public readonly float[] T = new float[48]; public int Head = -1; }
		static readonly Dictionary<ServerNetPlayer, Track> s_Tracks = new();

		static readonly float[] s_LastRadio = new float[3];

		internal static float Now => GameTime.time;

		// ------------------------------------------------------------------ tick
		// ---- REWRITE.md (4 cores): the bots' sight rays for this tick, cast on the job threads before the bots tick
		static readonly bool s_ParallelSight = Environment.GetEnvironmentVariable("CW_BOT_PARALLEL") != "0";
		static readonly List<BotBrain.SightRay> s_Sight = new();
		static Godot.PhysicsDirectSpaceState3D s_SightSpace;
		static readonly Action<int> s_CastSight = i => { var r = s_Sight[i]; r.clear = !PhysicsBridge.LinecastForJobs(s_SightSpace, r.a, r.b, PhysicsUtility.level_layers); };
		internal static long SightRays;   // stats
		static void PrecomputeSight(BaseServerGame game, float now)
		{
			foreach (var b in Bots) b.ClearSight();
			s_Sight.Clear();
			if (!s_ParallelSight || Jobs.Workers <= 1) return;
			s_SightSpace = PhysicsBridge.SpaceForJobs;
			if (s_SightSpace == null) return;
			foreach (var b in Bots) b.CollectSight(game, now, s_Sight);
			if (s_Sight.Count == 0) return;
			Jobs.Run(s_Sight.Count, s_CastSight, minParallel: 4);
			foreach (var r in s_Sight) r.bot.AddSight(r);
			SightRays += s_Sight.Count;
		}
		static readonly long[] s_PhaseMax = new long[3];
		internal static void PhaseTime(long perceive, long decide, long motor)
		{
			if (perceive > s_PhaseMax[0]) s_PhaseMax[0] = perceive;
			if (decide > s_PhaseMax[1]) s_PhaseMax[1] = decide;
			if (motor > s_PhaseMax[2]) s_PhaseMax[2] = motor;
		}
		internal static void Tick(BaseServerGame game)
		{
			if (game == null) return;
			BotSettings.ParseCommandLine();
			if (s_Game != game) { OnNewGame(game); }
			BotNav.BotTick++;
			float now = Now;
			if (now >= s_NextQuotaCheck)
			{
				s_NextQuotaCheck = now + 1f;
				if (Bots.Count > 0 || BotSettings.Quota > 0) BotNav.Ensure(Main.HostInfo?.MapName ?? "?");
				MaintainQuota(game);
				Prune(now);
				if (BotSettings.Debug)
					foreach (var b in Bots)
						if (b.Player != null && b.Player.IsAlive) { var q = b.Player.Position; BotNav.Trail.Add((b.Nick, now, q.x, q.y, q.z, b.ModeName)); }
				if (BotSettings.Debug && now >= s_NextStatus && Bots.Count > 0)
				{
					s_NextStatus = now + 10f;
					foreach (var b in Bots) Log.Info("[bots] status " + b.Status());
					BotNav.Dump();
					if (game is ServerTacticalConquestGame tc && tc.TacticalPoints != null)
						Log.Info($"[bots] {game.MatchState} points " + string.Join(" ", Array.ConvertAll(tc.TacticalPoints, tp => tp == null ? "-" : $"{tp.NumberOfPoint}:{tp.pointState}:{tp.captureProgress:F2}")));
				}
			}
			if (Bots.Count == 0) return;
			long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
			RecordTracks(game, now);
			PrecomputeSight(game, now);
			for (int i = 0; i < Bots.Count; i++)
			{
				var b = Bots[i];
				try { b.Tick(game); }
				catch (Exception e) { Log.Warning("[bots] " + b.Player?.playerInfo?.Nick + ": " + e); }
			}
			// cost of the bots per server tick (logged every 10 s with --cw-bot-debug, or when it gets expensive)
			double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
			s_CostSum += ms; s_CostN++; if (ms > s_CostMax) s_CostMax = ms;
			if (now >= s_NextCostLog)
			{
				double avg = s_CostSum / Math.Max(s_CostN, 1);
				if (BotSettings.Debug || avg > 2.0 || s_CostMax > 15.0)
				{
					double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
					Log.Info($"[bots] {Bots.Count} bots cost {avg:F2} ms/tick avg, {s_CostMax:F1} ms max over {s_CostN} ticks; per bot-phase max: perceive {s_PhaseMax[0] * f:F1} decide {s_PhaseMax[1] * f:F1} motor {s_PhaseMax[2] * f:F1} ms; paths {BotNav.PathCount} on the bot-nav thread ({BotNav.PathTicks * f:F1} ms, max {BotNav.PathMax * f:F1}, longest wait {BotNav.PathWaitMax * f:F1} ms); closest {BotNav.ClosestCount} ({BotNav.ClosestTicks * f:F1} ms, max {BotNav.ClosestMax * f:F2}); sight rays in parallel {SightRays}, used {BotBrain.SightHits}, cast on main {BotBrain.SightMisses}");
				}
				if (BotSettings.Debug)
				{
					var nf = BotBrain.NoFireTicks; long tot = 0; foreach (var v in nf) tot += v;
					var sb = new System.Text.StringBuilder($"[bots] fire: {tot} ticks with a visible enemy:");
					for (int k = 0; k < nf.Length; k++) if (nf[k] > 0) sb.Append($" {(BotBrain.NoFire)k} {nf[k] * 100.0 / Math.Max(tot, 1):F0}%");
					sb.Append(" | not-engage by mode:");
					for (int k = 0; k < BotBrain.NoFireModeTicks.Length; k++) if (BotBrain.NoFireModeTicks[k] > 0) sb.Append($" {(BotBrain.Mode)k} {BotBrain.NoFireModeTicks[k]}");
					sb.Append($" | stalls >1 s: {BotBrain.LongStalls}");
					for (int k = 0; k < BotBrain.StallReason.Length; k++) if (BotBrain.StallReason[k] > 0) sb.Append($" {(BotBrain.NoFire)k} {BotBrain.StallReason[k]}");
					Log.Info(sb.ToString());
					Array.Clear(nf); Array.Clear(BotBrain.NoFireModeTicks); Array.Clear(BotBrain.StallReason); BotBrain.LongStalls = 0;
				}
				s_PhaseMax[0] = s_PhaseMax[1] = s_PhaseMax[2] = 0; BotNav.PathTicks = BotNav.PathMax = BotNav.PathCount = BotNav.PathWaitMax = BotNav.ClosestTicks = BotNav.ClosestMax = BotNav.ClosestCount = 0; SightRays = BotBrain.SightHits = BotBrain.SightMisses = 0;
				s_NextCostLog = now + 10f; s_CostSum = 0; s_CostN = 0; s_CostMax = 0;
			}
		}

		static void OnNewGame(BaseServerGame game)
		{
			s_Game = game;
			Bots.Clear(); Hotspots.Clear(); Callouts.Clear(); s_Tracks.Clear();
			s_NextQuotaCheck = Now + 3f;
			if (BotSettings.Debug && !s_MapsListed)
			{
				s_MapsListed = true;
				try
				{
					foreach (var m in Globals.I.maps)
						if (m != null && m.GameModes != null) Log.Info($"[bots] map {m.Name}: {string.Join(",", m.GameModes.Keys)}");
				}
				catch (Exception e) { Log.Info("[bots] map list: " + e.Message); }
			}
		}
		static bool s_MapsListed;

		static int HumanCount(BaseServerGame game)
		{
			int n = 0;
			foreach (var p in game.ServerNetPlayers) if (p != null && !p.IsBot) n++;
			foreach (var p in game.LoadingNetPlayers) if (p != null && !p.IsBot) n++;
			return n;
		}

		static void MaintainQuota(BaseServerGame game)
		{
			if (Peer.IsClosing) return;
			int humans = HumanCount(game);
			int max = Main.HostInfo != null ? Main.HostInfo.MaxPlayers : 12;
			int want = BotSettings.FillMode ? BotSettings.Quota - humans : BotSettings.Quota;
			if (BotSettings.JoinAfterPlayer && humans == 0) want = 0;
			want = Math.Clamp(want, 0, Math.Max(0, max - humans));
			// one at a time, like players trickling in and out
			if (Bots.Count < want) AddBot(game);
			else if (Bots.Count > want) KickOne(preferDead: true);
		}

		/// a human is joining a full server: a bot gives up its place (called from Peer's connection check)
		internal static bool MakeRoomForHuman()
		{
			if (Bots.Count == 0) return false;
			KickOne(preferDead: true);
			return true;
		}

		static void KickOne(bool preferDead)
		{
			if (Bots.Count == 0) return;
			BotBrain pick = null;
			if (preferDead) foreach (var b in Bots) if (b.Player != null && !b.Player.IsAlive) { pick = b; break; }
			pick ??= Bots[Bots.Count - 1];
			pick.Player?.BotRemove("kicked");
			Bots.Remove(pick);
		}

		internal static void KickAll()
		{
			while (Bots.Count > 0) KickOne(false);
		}

		internal static BotBrain AddBot(BaseServerGame game, int difficulty = int.MinValue)
		{
			var sp = game.SpawnBotPlayer();
			if (sp == null) return null;
			var skill = BotSkill.Make(difficulty == int.MinValue ? BotSettings.Difficulty : difficulty);
			string nick = NextName();
			int level = skill.Level switch { 0 => s_Rng.Next(3, 15), 1 => s_Rng.Next(12, 30), 2 => s_Rng.Next(25, 45), _ => s_Rng.Next(40, 60) };
			int kit = s_Rng.Next(0, 5);
			try { sp.InitBot(nick, level, kit); }
			catch (Exception e) { Log.Warning("[bots] init failed: " + e); sp.BotRemove("init"); return null; }
			var brain = new BotBrain(sp, skill, s_Rng.Next());
			sp.Bot = brain;
			Bots.Add(brain);
			Log.Info($"[bots] {nick} joined ({BotSettings.DifficultyName(skill.Level)})");
			return brain;
		}

		internal static void OnBotRemoved(ServerNetPlayer p)
		{
			for (int i = Bots.Count - 1; i >= 0; i--) if (Bots[i].Player == p) Bots.RemoveAt(i);
			s_Tracks.Remove(p);
		}

		// names: generic call signs, prefixed BOT so players always know who is a bot
		static readonly string[] s_Names =
		{
			"Anvil", "Badger", "Basalt", "Bishop", "Bolt", "Brick", "Cinder", "Cobalt", "Corvid", "Dagger", "Drift", "Echo",
			"Falcon", "Flint", "Frost", "Gale", "Granite", "Grizzly", "Halyard", "Harrier", "Hatchet", "Husky", "Iron",
			"Jackal", "Kestrel", "Kodiak", "Lancer", "Lynx", "Mako", "Marlin", "Mason", "Mortar", "Nomad", "Onyx", "Osprey",
			"Pike", "Quarry", "Raven", "Ridge", "Rook", "Saber", "Shale", "Sparrow", "Steel", "Talon", "Thorn", "Tundra",
			"Viper", "Walrus", "Wolfhound", "Yeti", "Zephyr",
		};
		static string NextName()
		{
			if (s_NameCursor < 0) s_NameCursor = s_Rng.Next(s_Names.Length);
			for (int k = 0; k < s_Names.Length; k++)
			{
				string n = "BOT " + s_Names[(s_NameCursor + k) % s_Names.Length];
				bool used = false;
				foreach (var b in Bots) if (b.Player?.playerInfo?.Nick == n) { used = true; break; }
				if (!used) { s_NameCursor = (s_NameCursor + k + 1) % s_Names.Length; return n; }
			}
			return "BOT " + s_Rng.Next(100, 999);
		}

		// ------------------------------------------------------------------ position history
		static void RecordTracks(BaseServerGame game, float now)
		{
			foreach (var p in game.ServerNetPlayers)
			{
				if (p == null || !p.IsAlive || p.Controller == null) continue;
				if (!s_Tracks.TryGetValue(p, out var t)) s_Tracks[p] = t = new Track();
				t.Head = (t.Head + 1) % t.Pos.Length;
				t.Pos[t.Head] = p.Position; t.T[t.Head] = now;
			}
		}

		/// where `p` was `lag` seconds ago (the aim of a human lags a moving target by his eye-hand latency)
		internal static Vector3 PastPosition(ServerNetPlayer p, float lag)
		{
			if (!s_Tracks.TryGetValue(p, out var t) || t.Head < 0) return p.Position;
			float want = Now - lag;
			int i = t.Head;
			for (int k = 0; k < t.Pos.Length; k++)
			{
				int j = (t.Head - k + t.Pos.Length) % t.Pos.Length;
				if (t.T[j] == 0f) break;
				i = j;
				if (t.T[j] <= want) break;
			}
			return t.Pos[i];
		}

		/// smoothed ground velocity of `p` over the last ~0.2 s
		internal static Vector3 Velocity(ServerNetPlayer p)
		{
			if (!s_Tracks.TryGetValue(p, out var t) || t.Head < 0) return Vector3.zero;
			int j = (t.Head - 10 + t.Pos.Length) % t.Pos.Length;
			float dt = t.T[t.Head] - t.T[j];
			if (dt <= 0.01f || t.T[j] == 0f) return Vector3.zero;
			Vector3 v = (t.Pos[t.Head] - t.Pos[j]) / dt;
			return v.magnitude > 15f ? Vector3.zero : v;   // a respawn / teleport
		}

		// ------------------------------------------------------------------ events (called by the game code)
		/// a weapon fired (ServerAmmunitions.SingleAttack): heard by bots in range, louder without a silencer
		internal static void OnShot(ServerNetPlayer shooter, WeaponNature nature, BaseWeapon weapon)
		{
			if (shooter == null || Bots.Count == 0) return;
			if (nature == WeaponNature.knife) return;
			Vector3 pos = shooter.Position;
			float radius = 70f;
			if (weapon != null)
			{
				if (weapon.HearRadius > 0f) radius = Math.Max(weapon.HearRadius, 25f);
				try { if (weapon.SS) radius *= 0.35f; } catch { }
			}
			AddHotspot(pos, 0.3f);
			foreach (var b in Bots) b.HearShot(shooter, pos, radius);
		}

		internal static void OnDamaged(ServerNetPlayer victim, ServerNetPlayer attacker, float damage)
		{
			if (victim == null || attacker == null || victim == attacker) return;
			AddHotspot(victim.Position, 0.6f);
			if (victim.IsBot && victim.Bot != null) victim.Bot.TookDamage(attacker, damage);
			foreach (var b in Bots) if (b.Player == attacker) b.DealtDamage(victim);
		}

		internal static void OnKilled(ServerNetPlayer victim, ServerNetPlayer killer, bool headShot)
		{
			if (victim == null) return;
			AddHotspot(victim.Position, 1f);
			foreach (var b in Bots) b.SawDeath(victim, killer);
			// a dead player is no longer worth calling out
			Callouts.RemoveAll(c => c.Enemy == victim);
		}

		internal static void AddHotspot(Vector3 pos, float w)
		{
			float now = Now;
			for (int i = 0; i < Hotspots.Count; i++)
			{
				var h = Hotspots[i];
				if ((h.Pos - pos).sqrMagnitude < 36f) { h.Weight = Math.Min(h.Weight * Decay(now - h.Time) + w, 6f); h.Time = now; h.Pos = Vector3.Lerp(h.Pos, pos, 0.2f); Hotspots[i] = h; return; }
			}
			Hotspots.Add(new Hotspot { Pos = pos, Time = now, Weight = w });
			if (Hotspots.Count > 128) Hotspots.RemoveAt(0);
		}
		internal static float Decay(float age) => (float)Math.Exp(-age / 90f);

		internal static void Report(ServerNetPlayer from, ServerNetPlayer enemy, Vector3 pos)
		{
			for (int i = 0; i < Callouts.Count; i++)
				if (Callouts[i].Enemy == enemy && Callouts[i].From.IsBear == from.IsBear) { Callouts[i] = new Callout { Enemy = enemy, Pos = pos, Time = Now, From = from }; return; }
			Callouts.Add(new Callout { Enemy = enemy, Pos = pos, Time = Now, From = from });
		}

		static void Prune(float now)
		{
			Callouts.RemoveAll(c => now - c.Time > 20f || c.Enemy == null || !c.Enemy.IsAlive);
			Hotspots.RemoveAll(h => h.Weight * Decay(now - h.Time) < 0.05f);
		}

		/// team radio, throttled per team so a squad of bots doesn't spam it
		internal static void Radio(ServerNetPlayer from, RadioEnum radio, float minGap = 4f)
		{
			if (!BotSettings.Chatter || from == null || !Main.IsTeamGame) return;
			int team = from.IsBear ? 0 : 1;
			if (Now - s_LastRadio[team] < minGap) return;
			s_LastRadio[team] = Now;
			try { Peer.ServerGame.Radio(radio, from.IsBear); } catch (Exception e) { Log.Info("[bots] radio: " + e.Message); }
		}

		/// admin console: bot_add [difficulty], bot_remove [all], bot_quota N, bot_difficulty D, bot_mode fill|normal,
		/// bot_join_after_player 0|1, bot_status
		internal static string AdminCommand(string line)
		{
			var a = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
			string arg = a.Length > 1 ? a[1] : null;
			var game = Peer.ServerGame;
			if (game == null) return "no game";
			switch (a[0].ToLowerInvariant())
			{
				case "bot_add":
				{
					// an explicit add raises the quota so the quota keeper doesn't remove it again
					var b = AddBot(game, arg != null ? BotSettings.ParseDifficulty(arg) : int.MinValue);
					if (b == null) return "server full";
					BotSettings.Quota = Math.Max(BotSettings.Quota, Bots.Count + (BotSettings.FillMode ? HumanCount(game) : 0));
					return b.Nick + " added; bot_quota " + BotSettings.Quota;
				}
				case "bot_remove":
					if (arg == "all") { BotSettings.Quota = 0; KickAll(); return "all bots removed; bot_quota 0"; }
					KickOne(preferDead: true);
					BotSettings.Quota = Math.Max(0, BotSettings.Quota - 1);
					return "bot removed; bot_quota " + BotSettings.Quota;
				case "bot_quota":
					if (arg != null && int.TryParse(arg, out int q)) BotSettings.Quota = Math.Max(0, q);
					return "bot_quota " + BotSettings.Quota;
				case "bot_difficulty":
					if (arg != null) BotSettings.Difficulty = BotSettings.ParseDifficulty(arg);
					return "bot_difficulty " + BotSettings.DifficultyName(BotSettings.Difficulty) + " (new bots)";
				case "bot_mode":
					if (arg != null) BotSettings.FillMode = !arg.Equals("normal", StringComparison.OrdinalIgnoreCase);
					return "bot_mode " + (BotSettings.FillMode ? "fill" : "normal");
				case "bot_join_after_player":
					if (arg != null) BotSettings.JoinAfterPlayer = arg != "0";
					return "bot_join_after_player " + (BotSettings.JoinAfterPlayer ? 1 : 0);
				case "bot_status":
				{
					var sb = new System.Text.StringBuilder();
					sb.Append($"bots {Bots.Count}, quota {BotSettings.Quota} ({(BotSettings.FillMode ? "fill" : "normal")}), navmesh {(BotNav.Ready ? "ready" : "not ready")}\n");
					foreach (var b in Bots) sb.Append(b.Status()).Append('\n');
					return sb.ToString();
				}
			}
			return "bot commands: bot_add [easy|normal|hard|expert], bot_remove [all], bot_quota N, bot_difficulty D, bot_mode fill|normal, bot_join_after_player 0|1, bot_status";
		}

		internal static void Debug(string msg)
		{
			if (BotSettings.Debug) Log.Info("[bots] " + msg);
		}
	}
}
