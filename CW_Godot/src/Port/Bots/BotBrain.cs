using System;
using System.Collections.Generic;
using CW.Port;

namespace CW.Bots
{
	/// One bot's mind. Perceives only what a player could (sight with line of sight and a field of view, gunfire,
	/// footsteps, being hit, teammates' callouts), remembers it, decides what to do, and turns that into the same
	/// PlayerCmd (buttons + view angles) a client sends.
	///
	/// Split in three files: this one (life cycle, loadout, perception, memory), BotBrain.Decide.cs (what to do) and
	/// BotBrain.Motor.cs (aim, movement, firing, the command).
	internal sealed partial class BotBrain
	{
		public readonly ServerNetPlayer Player;
		public readonly BotSkill Skill;
		readonly System.Random rng;
		readonly float phase;   // staggers the bots' think ticks

		public BotBrain(ServerNetPlayer player, BotSkill skill, int seed)
		{
			Player = player; Skill = skill; rng = new System.Random(seed);
			phase = (float)rng.NextDouble();
			role = PickRole();
		}

		float R() => (float)rng.NextDouble();
		float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
		float Gauss() { double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble(); return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2)); }

		static float Now => BotManager.Now;

		// ------------------------------------------------------------------ life cycle
		bool teamChosen;
		float spawnAt = -1f;
		bool wasAlive;
		float aliveSince;

		internal void Tick(BaseServerGame game)
		{
			var p = Player;
			if (p == null || !p.IsBot || p.playerInfo == null) return;
			if (!teamChosen) ChooseTeam(game);
			if (p.IsSpectactor) return;
			if (!p.IsAlive)
			{
				if (wasAlive) OnDied();
				TrySpawn(game);
				return;
			}
			if (!wasAlive) OnSpawned();
			if (p.Controller == null || p.Ammo == null) return;

			float now = Now;
			long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
			if (now >= nextPerceive) { nextPerceive = now + 0.1f; Perceive(game, now); }
			long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
			if (now >= nextDecide) { nextDecide = now + 0.2f; Decide(game, now); }
			long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
			Motor(game, now);
			long t3 = System.Diagnostics.Stopwatch.GetTimestamp();
			BotManager.PhaseTime(t1 - t0, t2 - t1, t3 - t2);
		}

		void ChooseTeam(BaseServerGame game)
		{
			int type = 0;
			if (game.IsTeamGame)
			{
				int bears = 0, usecs = 0;
				foreach (var o in game.ServerNetPlayers)
				{
					if (o == Player || o.IsSpectactor) continue;
					if (o.IsBear) bears++; else usecs++;
				}
				type = bears < usecs ? 0 : usecs < bears ? 1 : rng.Next(2);
			}
			Player.ChooseTeamFromClientBase(type);
			teamChosen = true;
			spawnAt = Now + R(0.8f, 2.0f);
			BotManager.Debug($"{Nick} team {(PlayerType)type}");
		}

		void TrySpawn(BaseServerGame game)
		{
			float now = Now;
			if (spawnAt < 0f) spawnAt = now + R(0.8f, 2.2f);   // a human needs a moment on the death screen
			if (now < spawnAt || !Player.CanSpawn) return;
			if (game.IsRounedGame) return;   // round modes spawn everyone at round start (SpawnAll)
			ChooseLoadout();
			spawnAt = now + 0.5f;   // retried until the server accepts (respawn timer)
			if (Main.IsTacticalConquest && game is ServerTacticalConquestGame tc && tc.TacticalPoints != null)
			{
				// spawn at the friendly point nearest the fight (homebase if nothing better)
				TacticalPoint best = null; float bestScore = float.MaxValue;
				foreach (var tp in tc.TacticalPoints)
				{
					if (tp == null || tp.isEnemy(Player) != 1) continue;
					float score = NearestContestedDistance(tc, tp.Pos) + R(0f, 15f);
					if (score < bestScore) { bestScore = score; best = tp; }
				}
				if (best != null) { Player.BaseServerSpawn(best.NumberOfPoint); return; }
			}
			Player.BaseServerSpawn();
		}

		float NearestContestedDistance(ServerTacticalConquestGame tc, Vector3 from)
		{
			float d = 500f;
			foreach (var tp in tc.TacticalPoints)
				if (tp != null && tp.isEnemy(Player) != 1) d = Math.Min(d, (tp.Pos - from).magnitude);
			return d;
		}

		void OnSpawned()
		{
			wasAlive = true;
			aliveSince = Now;
			spawnAt = -1f;
			ResetLife();
			BotManager.Debug($"{Nick} spawned at {Player.Position} with {WeaponName(Player.Ammo?.cPrimary)}/{WeaponName(Player.Ammo?.cSecondary)}");
		}

		void OnDied()
		{
			wasAlive = false;
			spawnAt = Now + R(1.0f, 2.5f);
			path.Clear();
			target = null;
			// what killed me stays a little in memory for the next life (where the fight was)
		}

		internal string Nick => Player?.playerInfo?.Nick ?? "bot";

		internal string Status()
		{
			var p = Player;
			if (p == null) return Nick + " gone";
			string st = p.IsAlive ? $"{mode} hp {p.Health:F0} at ({p.Position.x:F0},{p.Position.y:F0},{p.Position.z:F0})" : "dead";
			var w = p.Ammo?.CurrentWeapon;
			return $"{Nick} [{BotSettings.DifficultyName(Skill.Level)} {(p.IsSpectactor ? "spec" : p.IsBear ? "bear" : "usec")}] {st} k/d {p.Stats?.kills}/{p.Stats?.deaths} hits {p.Stats?.totalHits}/{p.Stats?.totalAmmo} ammo {(w != null ? w.state.clips + "/" + w.state.bagSize : "-")} path {path.Count} nav {(BotNav.Ready ? "y" : "n")}";
		}
		static string WeaponName(BaseWeapon w) => w == null ? "-" : w.type.ToString();

		// ------------------------------------------------------------------ loadout
		enum Role { Rifler, Smg, Sniper, Shotgun, Gunner }
		Role role;

		Role PickRole()
		{
			float r = R();
			float sniper = Skill.Level >= 2 ? 0.14f : 0.06f;
			if (r < sniper) return Role.Sniper;
			r -= sniper;
			if (r < 0.2f) return Role.Smg;
			if (r < 0.3f) return Role.Shotgun;
			if (r < 0.38f) return Role.Gunner;
			return Role.Rifler;
		}

		struct WeaponDef { public int Index; public WeaponNature Nature; public bool Primary, Secondary; }
		static List<WeaponDef> s_Weapons;

		static List<WeaponDef> Catalog()
		{
			if (s_Weapons != null) return s_Weapons;
			var list = new List<WeaponDef>();
			var all = Globals.I.weapons;
			for (int i = 0; i < all.Length; i++)
			{
				var d = all[i];
				if (d == null) continue;
				if (d.TryGetValue("isVisible", out var vis) && !Truthy(vis)) continue;
				if (d.TryGetValue("isSocial", out var soc) && Truthy(soc)) continue;
				var use = ParseEnum<WeaponUseType>(d, "weaponUseType");
				var nat = ParseEnum<WeaponNature>(d, "weaponNature");
				if (nat == WeaponNature.knife || nat == WeaponNature.grenade || nat == WeaponNature.mortar || nat == WeaponNature.none || nat == WeaponNature.any) continue;
				list.Add(new WeaponDef { Index = i, Nature = nat, Primary = use == WeaponUseType.Primary, Secondary = use == WeaponUseType.Secondary });
			}
			Log.Info($"[bots] weapon catalogue: {list.Count} usable weapons");
			return s_Weapons = list;
		}

		static bool Truthy(object o) => o switch { bool b => b, int i => i != 0, long l => l != 0, string s => s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase), double f => f != 0, _ => true };

		static T ParseEnum<T>(Dictionary<string, object> d, string key) where T : struct, Enum
		{
			if (!d.TryGetValue(key, out var v) || v == null) return default;
			if (v is string s)
			{
				if (Enum.TryParse<T>(s, true, out var e)) return e;
				if (int.TryParse(s, out int si)) return (T)Enum.ToObject(typeof(T), si);
				return default;
			}
			try { return (T)Enum.ToObject(typeof(T), Convert.ToInt32(v)); } catch { return default; }
		}

		void ChooseLoadout()
		{
			var cat = Catalog();
			if (cat.Count == 0) return;
			WeaponNature want = role switch
			{
				Role.Smg => WeaponNature.automatic,
				Role.Sniper => WeaponNature.sniper_rifle,
				Role.Shotgun => WeaponNature.shotgun,
				Role.Gunner => WeaponNature.machinegun,
				_ => WeaponNature.assault_rifle,
			};
			int primary = PickWeapon(cat, w => w.Primary && w.Nature == want) ?? PickWeapon(cat, w => w.Primary && w.Nature == WeaponNature.assault_rifle) ?? PickWeapon(cat, w => w.Primary) ?? 127;
			int secondary = PickWeapon(cat, w => w.Secondary && (w.Nature == WeaponNature.pistol || w.Nature == WeaponNature.automatic_pistol)) ?? PickWeapon(cat, w => w.Secondary) ?? 0;
			Player.SetBotLoadout(primary, secondary, rng.Next(0, 5));
		}

		int? PickWeapon(List<WeaponDef> cat, Func<WeaponDef, bool> ok)
		{
			int n = 0; int pick = -1;
			foreach (var w in cat) if (ok(w) && rng.Next(++n) == 0) pick = w.Index;   // reservoir sample
			return pick < 0 ? null : pick;
		}

		// ------------------------------------------------------------------ memory of enemies
		internal sealed class Contact
		{
			public ServerNetPlayer P;
			public Vector3 LastPos;            // last known feet-centre position (seen, heard or told)
			public float LastSeen = -99f;      // last time in clear sight
			public float LastInfo = -99f;      // last time anything was learnt about him
			public float Spot;                 // 0..1 noticing progress while in sight
			public bool Visible;               // in clear sight this perception tick
			public bool Acquired;              // noticed (Spot reached 1) and still tracked
			public float AcquiredAt = -99f;
			public float VisibleFraction;      // head/chest/legs rays clear
			public bool HeadVisible, ChestVisible;
			public float Searched = -99f;      // when I checked LastPos and found nothing
			public float ThreatenedMeAt = -99f;// hit me / shot near me
		}
		readonly Dictionary<ServerNetPlayer, Contact> contacts = new();
		Contact target;
		float nextPerceive, nextDecide;

		Contact ContactOf(ServerNetPlayer p)
		{
			if (!contacts.TryGetValue(p, out var c)) contacts[p] = c = new Contact { P = p, LastPos = p.Position };
			return c;
		}

		bool IsEnemy(ServerNetPlayer o)
		{
			if (o == null || o == Player || o.IsSpectactor) return false;
			return !Player.IsTeam(o);   // IsTeam is false for everyone in free-for-all modes
		}

		Vector3 Eye => Player.Controller.rootCamera.position;
		static Vector3 EyeOf(ServerNetPlayer p) => p.Controller != null && p.Controller.rootCamera != null ? p.Controller.rootCamera.position : p.Position + Vector3.up * 0.7f;

		static readonly int s_Level = PhysicsUtility.level_layers;

		static bool Clear(Vector3 a, Vector3 b)
		{
			bool hit = Physics.Linecast(a, b, out var h, s_Level);
			if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") Log.Info($"[clear] {a.x:R} {a.y:R} {a.z:R} -> {b.x:R} {b.y:R} {b.z:R} hit {hit} {(hit ? h.distance : -1f):R} {(hit && h.collider != null ? h.collider.name : "-")}");   // TEMP-CMDLOG
			return !hit;
		}

		// ---- sight rays cast in parallel before the bots tick (BotManager.PrecomputeSight, 4 cores). Perceive takes a
		// precomputed answer only for a bit-identical (from, to) pair, so the result is the serial one; anything else
		// (a bot that spawned earlier in this tick, a moved view) is cast on the main thread as before.
		internal sealed class SightRay { internal BotBrain bot; internal Vector3 a, b; internal bool clear; }
		readonly List<SightRay> sightPre = new();
		// HOTSPOTS S11: this bot's rays are reused every perception tick (they were new objects per ray); the previous tick's
		// list (sightPre, BotManager's s_Sight) is cleared before they are refilled
		readonly List<SightRay> rayPool = new(); int raysUsed;
		SightRay NextRay() { if (raysUsed == rayPool.Count) rayPool.Add(new SightRay()); var r = rayPool[raysUsed++]; r.bot = this; r.clear = false; return r; }
		internal void ClearSight() { sightPre.Clear(); raysUsed = 0; }
		internal void AddSight(SightRay r) => sightPre.Add(r);
		static bool Same(Vector3 u, Vector3 v) => BitConverter.SingleToInt32Bits(u.x) == BitConverter.SingleToInt32Bits(v.x) && BitConverter.SingleToInt32Bits(u.y) == BitConverter.SingleToInt32Bits(v.y) && BitConverter.SingleToInt32Bits(u.z) == BitConverter.SingleToInt32Bits(v.z);
		internal static long SightHits, SightMisses;   // stats
		bool SeeClear(Vector3 a, Vector3 b)
		{
			foreach (var r in sightPre) if (Same(r.a, a) && Same(r.b, b)) { SightHits++; return r.clear; }
			SightMisses++;
			return Clear(a, b);
		}
		/// the rays Perceive would cast this tick (same filters, no state touched)
		internal void CollectSight(BaseServerGame game, float now, List<SightRay> list)
		{
			var p = Player;
			if (p == null || !p.IsBot || p.playerInfo == null || p.IsSpectactor || !p.IsAlive || p.Controller == null || p.Ammo == null) return;
			if (now < nextPerceive || p.Controller.rootCamera == null) return;
			Vector3 eye = Eye;
			Vector3 view = ViewDir(yaw, pitch);
			float maxSight = game.is_night ? 70f : 220f;
			foreach (var o in game.ServerNetPlayers)
			{
				if (!IsEnemy(o) || !o.IsAlive || o.Controller == null) continue;
				Vector3 oe = EyeOf(o);
				Vector3 to = oe - eye;
				float dist = to.magnitude;
				if (dist >= maxSight) continue;
				float cos = Vector3.Dot(view, to / Math.Max(dist, 0.01f));
				float fovCos = dist < 4f ? -0.2f : 0.62f;
				if (cos <= fovCos) continue;
				Vector3 chest = oe - Vector3.up * 0.45f, legs = o.Position - Vector3.up * 0.5f;
				var r1 = NextRay(); r1.a = eye; r1.b = oe; list.Add(r1);
				var r2 = NextRay(); r2.a = eye; r2.b = chest; list.Add(r2);
				var r3 = NextRay(); r3.a = eye; r3.b = legs; list.Add(r3);
			}
		}

		void Perceive(BaseServerGame game, float now)
		{
			Vector3 eye = Eye;
			Vector3 view = ViewDir(yaw, pitch);
			bool night = game.is_night;
			float maxSight = night ? 70f : 220f;
			foreach (var o in game.ServerNetPlayers)
			{
				if (!IsEnemy(o)) continue;
				var c = ContactOf(o);
				if (!o.IsAlive || o.Controller == null) { c.Visible = false; c.Acquired = false; c.Spot = 0f; continue; }
				Vector3 oe = EyeOf(o);
				Vector3 to = oe - eye;
				float dist = to.magnitude;
				bool wasVisible = c.Visible;
				c.Visible = false;
				if (dist < maxSight)
				{
					float cos = Vector3.Dot(view, to / Math.Max(dist, 0.01f));
					// ~100 deg horizontal view (a 90 fov screen plus a little peripheral), wider up close (you feel someone next to you)
					float fovCos = dist < 4f ? -0.2f : 0.62f;
					if (cos > fovCos)
					{
						Vector3 chest = oe - Vector3.up * 0.45f, legs = o.Position - Vector3.up * 0.5f;
						bool h = SeeClear(eye, oe), ch = SeeClear(eye, chest), lg = !h && !ch && SeeClear(eye, legs);
						c.HeadVisible = h; c.ChestVisible = ch;
						c.VisibleFraction = (h ? 0.4f : 0f) + (ch ? 0.45f : 0f) + (lg ? 0.15f : 0f);
						if (c.VisibleFraction > 0f)
						{
							c.Visible = true;
							// noticing: faster when close, central, moving, shooting; slower in the dark, at the edge of view, when he's still
							float speed = BotManager.Velocity(o).magnitude;
							float rate = 1f / Math.Max(Skill.SpotTime, 0.05f);
							rate *= Math.Clamp(30f / Math.Max(dist, 1f), 0.2f, 3f);
							rate *= 0.35f + 0.65f * Math.Clamp((cos - fovCos) / (1f - fovCos), 0f, 1f) * 1.4f;
							rate *= speed > 2.5f ? 1.6f : speed > 0.5f ? 1.2f : (o.Controller.isSeat ? 0.6f : 0.85f);
							if (now - c.ThreatenedMeAt < 1.5f || now - lastShotHeardFrom.GetValueOrDefault(o) < 1f) rate *= 3f;   // muzzle flash
							if (now - c.LastSeen < ReacquireWindow) rate *= 6f;   // re-acquiring someone I just saw
							if (night) rate *= 0.6f;
							rate *= 0.5f + c.VisibleFraction;
							c.Spot = Math.Min(1f, c.Spot + rate * 0.1f);
							if (c.Spot >= 1f && !c.Acquired)
							{
								c.Acquired = true;
								// re-acquiring a target I lost a moment ago needs no new reaction (a human remembers the angle he
								// ducked behind: was 1.2 s, so a peek every ~2 s paid the full spot + reaction again each time)
								c.AcquiredAt = now - c.LastSeen < ReacquireWindow ? now - Skill.ReactionTime : now;
								OnAcquired(c, dist);
							}
							if (c.Acquired) { c.LastSeen = now; c.LastInfo = now; c.LastPos = o.Position; }
						}
					}
				}
				if (!c.Visible)
				{
					// noticing fades slower for someone I had acquired (was 0.15 per tick for all: gone after 0.7 s behind a pole)
					c.Spot = Math.Max(0f, c.Spot - (now - c.LastSeen < ReacquireWindow ? 0.04f : 0.15f));
					if (c.Acquired && now - c.LastSeen > 0.6f) c.Acquired = false;
				}
				// footsteps: a running enemy is heard nearby, through walls
				if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1" && o.playerInfo.playerID == 5 && Player.playerInfo.playerID == 1) { Log.Info($"[gate] {BotNav.BotTick} {c.Visible} {o.Controller.isMoving} {o.Controller.isWalk} {o.Controller.isSeat} {dist:R}"); }   // TEMP-CMDLOG
				if (!c.Visible && o.Controller.isMoving && !o.Controller.isWalk && !o.Controller.isSeat && dist < 16f * Skill.HearingRange)
				{
					if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") { var vv = BotManager.Velocity(o); Log.Info($"[hear] {BotNav.BotTick} {Player.playerInfo.playerID} {o.playerInfo.playerID} {vv.x:R} {vv.y:R} {vv.z:R} {c.LastInfo:R} {now:R}"); }   // TEMP-CMDLOG
					if (BotManager.Velocity(o).magnitude > 2.6f && now - c.LastInfo > 0.4f)
						Heard(c, o.Position, dist * 0.12f, now);
				}
				_ = wasVisible;
			}
			// teammates' callouts (delayed: someone has to say it)
			foreach (var co in BotManager.Callouts)
			{
				if (co.From == Player || co.From == null || co.Enemy == null || !IsEnemy(co.Enemy)) continue;
				if (co.From.IsBear != Player.IsBear || !Main.IsTeamGame) continue;
				if (now - co.Time < 0.8f) continue;
				var c = ContactOf(co.Enemy);
				if (co.Time > c.LastInfo && !c.Visible) { c.LastPos = co.Pos; c.LastInfo = co.Time; }
			}
			DetectGrenades(game, now);
		}

		readonly Dictionary<ServerNetPlayer, float> lastShotHeardFrom = new();
		Vector3 noisePos; float noiseTime = -99f; float noiseStrength;

		void Heard(Contact c, Vector3 pos, float error, float now)
		{
			Vector3 off = new Vector3(Gauss(), 0f, Gauss()) * error;
			c.LastPos = pos + off;
			c.LastInfo = now;
			if (now - noiseTime > 2f || (pos - Player.Position).sqrMagnitude < (noisePos - Player.Position).sqrMagnitude)
			{ noisePos = c.LastPos; noiseTime = now; noiseStrength = 1f; }
		}

		internal void HearShot(ServerNetPlayer shooter, Vector3 pos, float radius)
		{
			if (shooter == Player || Player == null || !Player.IsAlive || Player.Controller == null) return;
			float dist = (pos - Player.Position).magnitude;
			float r = radius * Skill.HearingRange;
			if (dist > r) return;
			float now = Now;
			if (IsEnemy(shooter))
			{
				lastShotHeardFrom[shooter] = now;
				var c = ContactOf(shooter);
				if (!c.Visible) Heard(c, pos, Math.Max(1f, dist * 0.1f), now);
				// shots whizzing past me count as being shot at
				if (shooter.Controller != null && dist < 60f)
				{
					Vector3 sv = ViewDirOfEuler(shooter.Euler);
					Vector3 toMe = (Eye - EyeOf(shooter)).normalized;
					if (Vector3.Dot(sv, toMe) > 0.985f) c.ThreatenedMeAt = now;
				}
			}
			else if (Main.IsTeamGame && dist < 40f && now - noiseTime > 3f)
			{
				// a teammate is fighting nearby: worth moving towards (trading)
				noisePos = pos; noiseTime = now; noiseStrength = 0.6f;
			}
		}

		const float ReacquireWindow = 4f;   // s after losing sight of an acquired enemy in which re-seeing him is instant
		float underFireUntil = -1f;
		float lastDamageTaken = -99f;
		Vector3 lastDamageFrom;

		internal void TookDamage(ServerNetPlayer attacker, float damage)
		{
			float now = Now;
			lastDamageTaken = now;
			underFireUntil = now + 1.5f;
			if (!IsEnemy(attacker)) return;
			var c = ContactOf(attacker);
			c.ThreatenedMeAt = now;
			lastDamageFrom = attacker.Position;
			if (!c.Visible)
			{
				// a damage indicator tells the direction, not the exact spot
				Heard(c, attacker.Position, Math.Max(1.5f, (attacker.Position - Player.Position).magnitude * 0.08f), now);
				turnToward = c.LastPos; turnUntil = now + 0.8f;
			}
		}

		internal void DealtDamage(ServerNetPlayer victim) { lastHitConfirmed = Now; }
		float lastHitConfirmed = -99f;

		internal void SawDeath(ServerNetPlayer victim, ServerNetPlayer killer)
		{
			if (victim == Player)
			{
				if (killer != null && IsEnemy(killer)) { var c = ContactOf(killer); c.LastInfo = Now; c.LastPos = killer.Position; }
				return;
			}
			if (contacts.TryGetValue(victim, out var vc)) { vc.Acquired = false; vc.Visible = false; vc.Spot = 0f; vc.LastInfo = -99f; if (target == vc) target = null; }
			if (killer == Player && IsEnemy(victim))
			{
				kills++;
				if (R() < 0.35f * Skill.Teamwork) BotManager.Radio(Player, R() < 0.5f ? RadioEnum.bear_killconfirmed1 : RadioEnum.bear_killconfirmed2, 6f);
			}
			else if (Main.IsTeamGame && !IsEnemy(victim) && killer != null && IsEnemy(killer) && Player.IsAlive)
			{
				// a teammate went down: the killer is near there; go trade if close
				float d = (victim.Position - Player.Position).magnitude;
				if (d < 45f)
				{
					var c = ContactOf(killer);
					if (!c.Visible && Now - c.LastInfo > 1f) { c.LastPos = victim.Position + (killer.Position - victim.Position).normalized * 6f; c.LastInfo = Now; }
					noisePos = victim.Position; noiseTime = Now; noiseStrength = 1f;
				}
			}
		}
		int kills;

		void OnAcquired(Contact c, float dist)
		{
			BotManager.Debug($"{Nick} spotted {c.P.playerInfo?.Nick} at {dist:F0} m");
			if (Main.IsTeamGame)
			{
				BotManager.Report(Player, c.P, c.P.Position);
				if (R() < 0.4f * Skill.Teamwork) BotManager.Radio(Player, RadioEnum.bear_contact, 5f);
			}
		}

		// ------------------------------------------------------------------ grenades on the ground
		Vector3 grenadeDanger; float grenadeDangerUntil = -1f;

		void DetectGrenades(BaseServerGame game, float now)
		{
			var ents = game.ServerEntities;
			if (ents == null) return;
			Vector3 me = Player.Position;
			foreach (var e in ents)
			{
				if (e == null || e.state == null || e.state.type != EntityType.grenade) continue;
				Vector3 gp = e.transform.position;
				float d = (gp - me).magnitude;
				if (d > 9f) continue;
				// only grenades I can see or that landed right next to me (you hear them bounce)
				if (d < 4f || Clear(Eye, gp + Vector3.up * 0.2f))
				{
					grenadeDanger = gp; grenadeDangerUntil = now + 2.2f;
					if (R() < 0.3f * Skill.Teamwork) BotManager.Radio(Player, RadioEnum.bear_grenade, 3f);
				}
			}
		}
	}
}
