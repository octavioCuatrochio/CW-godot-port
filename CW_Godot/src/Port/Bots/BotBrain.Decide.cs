using System;
using System.Collections.Generic;
using CW.Port;

namespace CW.Bots
{
	internal sealed partial class BotBrain
	{
		internal enum Mode { Roam, Engage, Seek, Investigate, Hold, Cover, Objective, Dodge }
		Mode mode = Mode.Roam;
		internal string ModeName => mode.ToString();
		/// the oracle's state.jsonl `bot` object (Oracle.State; MatchServerRs/crates/cw-game/src/oracle.rs writes the same)
		internal (string mode, int target, bool hasGoal, Vector3 goal, int path, int pathIdx, Vector3 lastPos) OracleView() =>
			(mode.ToString(), target?.P != null ? (int)target.P.playerInfo.playerID : -1, hasGoal, goal, path.Count, pathIdx, target != null ? target.LastPos : Vector3.zero);
		/// the oracle dump: every contact, in the dictionary's order
		internal IEnumerable<(int pid, Vector3 lastPos, float lastInfo, float lastSeen, float searched)> OracleContacts()
		{
			foreach (var c in contacts.Values) yield return (c.P?.playerInfo != null ? (int)c.P.playerInfo.playerID : -1, c.LastPos, c.LastInfo, c.LastSeen, c.Searched);
		}
		float modeSince;
		Vector3 goal;            // where the legs are going
		bool hasGoal;
		bool walkQuietly;        // shift-walk (no footsteps)
		bool wantCrouch;
		Vector3? lookAt;         // where the eyes go when there's no target
		Vector3 coverFrom;       // the threat a cover spot hides from
		float holdUntil;
		float nextGrenadeTry;
		float roamPickedAt = -99f;

		void SetMode(Mode m, float now)
		{
			if (m == mode) return;
			BotManager.Debug($"{Nick}: {mode} -> {m}");
			mode = m; modeSince = now;
		}

		void ResetLife()
		{
			mode = Mode.Roam; modeSince = Now; hasGoal = false; target = null; lookAt = null;
			path.Clear(); stuckTime = 0f; wantCrouch = false; walkQuietly = false;
			foreach (var c in contacts.Values) { c.Acquired = false; c.Visible = false; c.Spot = 0f; }
			yaw = Player.Euler.y; pitch = 0f; yawVel = pitchVel = 0f;
			aimOffYaw = aimOffPitch = 0f; recoilPitch = 0f;
			burstLeft = 0; nextShotAt = 0f;
			roamPickedAt = -99f;
			tcPoint = null; tcRoleSet = false; tcSpot = default; guardSpotUntil = 0f;
		}

		float HealthFrac => Math.Clamp(Player.Health / Math.Max(CVars.g_baseHealthAmount, 1f), 0f, 1f);

		BaseWeapon Weapon => Player.Ammo?.CurrentWeapon;
		/// a reload is under way: one of the reload's timed steps is pending. (AmmoState.ServerReloadStart is not used: the
		/// server sets it even when no reload was scheduled, e.g. an empty reserve, and it then stays set.)
		bool Reloading
		{
			get
			{
				var a = Player.Ammo;
				if (a == null) return false;
				bool pending = a.G.IsInvoking("AfterReload") || a.G.IsInvoking("AfterReloadStart") || a.G.IsInvoking("InsertClip");
				if (!pending && a.state.ServerReloadStart && Globals.I.ReloadScheme != ReloadScheme.OldSynchronous) a.state.ServerReloadStart = false;
				return pending;
			}
		}

		void Decide(BaseServerGame game, float now)
		{
			Vector3 me = Player.Position;

			// 0. a grenade at my feet beats everything
			if (now < grenadeDangerUntil)
			{
				SetMode(Mode.Dodge, now);
				Vector3 away = me - grenadeDanger; away.y = 0f;
				if (away.sqrMagnitude < 0.01f) away = new Vector3(R(-1f, 1f), 0f, R(-1f, 1f));
				SetGoal(BotNav.Closest(me + away.normalized * 8f), now);
				walkQuietly = false; wantCrouch = false;
				return;
			}

			// 1. the best visible threat
			Contact best = null; float bestScore = float.MinValue;
			int visibleEnemies = 0;
			foreach (var c in contacts.Values)
			{
				if (!c.Acquired || !c.Visible || c.P == null || !c.P.IsAlive) continue;
				visibleEnemies++;
				float d = (c.P.Position - me).magnitude;
				float score = 100f / Math.Max(d, 1f);
				// someone aiming at me is the bigger danger
				Vector3 hisView = ViewDirOfEuler(c.P.Euler);
				if (Vector3.Dot(hisView, (Eye - EyeOf(c.P)).normalized) > 0.95f) score += 8f;
				if (now - c.ThreatenedMeAt < 2f) score += 10f;
				score += (1f - Math.Clamp(c.P.Health / 100f, 0f, 1f)) * 5f;   // finish the wounded
				if (c == target) score += 6f;                                   // don't flip-flop
				if (score > bestScore) { bestScore = score; best = c; }
			}
			if (best != null && target != best)
			{
				// switching targets costs a short re-reaction
				if (target != null && target.Visible) best.AcquiredAt = Math.Max(best.AcquiredAt, now - Skill.ReactionTime * 0.5f);
				target = best;
				trackStart = now;
				burstLeft = 0;
			}
			else if (best == null && target != null && (!target.Acquired || !target.P.IsAlive)) target = null;

			var w = Weapon;
			int clips = w != null ? w.state.clips : 0;
			int mag = w != null ? Math.Max(w.magSize, 1) : 1;

			if (target != null)
			{
				SetMode(Mode.Engage, now);
				float dist = (target.P.Position - me).magnitude;
				// outnumbered and hurt, or reloading in the open with him looking: fall back to cover
				bool outgunned = (visibleEnemies >= 2 && HealthFrac < 0.6f) || (HealthFrac < 0.3f && dist > 8f);
				if ((outgunned && R() < 0.6f) || (Reloading && dist > 6f))
				{
					if (FindCover(target.P, now)) { SetMode(Mode.Cover, now); return; }
				}
				PlanEngageMovement(dist, now);
				return;
			}

			// 2. reload in a quiet moment
			if (w != null && clips < mag * 0.45f && !w.Empty && !Reloading && now - lastEnemySeenAny() > 1.5f)
				wantReload = true;
			// pistol out after a fight: back to the primary
			if (Player.Ammo.state.equiped == WeaponEquipedState.Secondary && Player.Ammo.cPrimary != null && !Player.Ammo.cPrimary.Empty && now - lastEnemySeenAny() > 2f)
				wantPrimary = true;

			// 3. finished taking cover / holding: re-evaluate
			if (mode == Mode.Cover && (Reloading || (hasGoal && now - modeSince < 4f)))
			{
				// in (or on the way to) cover: watch the way he'd come while the reload finishes
				lookAt = coverFrom + Vector3.up * 1.5f;
				return;
			}
			if (mode == Mode.Hold && now < holdUntil) { HoldAngle(now); return; }

			// 4. somebody I know about: chase him, or hold the angle he'll come from
			Contact recent = null; float recentScore = float.MinValue;
			foreach (var c in contacts.Values)
			{
				if (c.P == null || !c.P.IsAlive || !IsEnemy(c.P)) continue;
				float age = now - c.LastInfo;
				if (age > 12f || c.Searched > c.LastInfo) continue;
				float s = -age * 2f - (c.LastPos - me).magnitude * 0.05f;
				if (s > recentScore) { recentScore = s; recent = c; }
			}
			bool objectiveMode = Main.IsTacticalConquest || (Main.IsTargetDesignation && game.Placement != null);
			if (recent != null && objectiveMode && (recent.LastPos - me).magnitude > 18f + 25f * Skill.Aggression) recent = null;
			if (recent != null)
			{
				float d = (recent.LastPos - me).magnitude;
				// grenade an enemy that hides behind cover nearby
				if (TryGrenade(recent, now)) return;
				// low aggression (or hurt): hold the angle for a while, high aggression: push
				bool hold = (R() > Skill.Aggression * (HealthFrac < 0.5f ? 0.5f : 1f)) && now - recent.LastSeen < 4f && mode != Mode.Seek && d > 6f;
				if (hold && mode != Mode.Hold)
				{
					SetMode(Mode.Hold, now);
					holdUntil = now + R(1.5f, 4.5f) * (1.3f - Skill.Aggression);
					holdTarget = recent;
					holdCrouch = Skill.Level >= 1 && R() < 0.5f;   // decided once per hold
					HoldAngle(now);
					return;
				}
				if (d < 2.5f || RecentlyArrivedAt(recent.LastPos, now))
				{
					// checked the spot (or got as close as the mesh allows): he isn't here
					recent.Searched = now;
					BotManager.Debug($"{Nick} searched {recent.P.playerInfo?.Nick}'s last spot");
					SetMode(Mode.Roam, now); hasGoal = false;
					Roam(game, now);
					return;
				}
				SetMode(Mode.Seek, now);
				SetGoal(recent.LastPos, now);
				walkQuietly = d < 18f && Skill.Level >= 1 && R() < 0.4f + 0.5f * Skill.CheckCorners;
				wantCrouch = false;
				lookAt = recent.LastPos + Vector3.up * 0.7f;   // pre-aim where he was, at head height
				return;
			}

			// 5. a fresh noise (a shot, a teammate dying)
			if (now - noiseTime < 8f && (noisePos - me).magnitude > 3f && !RecentlyArrivedAt(noisePos, now) && (!objectiveMode || (noisePos - me).magnitude < 20f))
			{
				SetMode(Mode.Investigate, now);
				SetGoal(noisePos, now);
				walkQuietly = (noisePos - me).magnitude < 20f && R() < Skill.CheckCorners;
				wantCrouch = false;
				lookAt = noisePos + Vector3.up * 0.7f;
				return;
			}

			// 6. the objective, or hunt
			if (mode != Mode.Objective) { lookAt = null; wantCrouch = false; }
			if (ObjectiveGoal(game, now, out Vector3 obj, out bool interact))
			{
				SetMode(Mode.Objective, now);
				SetGoal(obj, now);
				objectiveInteract = interact;
				walkQuietly = false;
				return;
			}
			objectiveInteract = false;
			Roam(game, now);
		}

		float lastEnemySeenAny()
		{
			float t = -99f;
			foreach (var c in contacts.Values) if (c.LastSeen > t) t = c.LastSeen;
			return t;
		}

		Contact holdTarget;
		bool holdCrouch;
		void HoldAngle(float now)
		{
			hasGoal = false; path.Clear();
			wantCrouch = holdCrouch;
			walkQuietly = true;
			if (holdTarget != null) lookAt = holdTarget.LastPos + Vector3.up * 0.7f;
		}

		// ------------------------------------------------------------------ roaming: where would enemies be?
		void Roam(BaseServerGame game, float now)
		{
			if (mode != Mode.Roam) { SetMode(Mode.Roam, now); hasGoal = false; }
			walkQuietly = false; wantCrouch = false; lookAt = null;
			Vector3 me = Player.Position;
			bool arrived = hasGoal && (Flat(goal - me).magnitude < 2.5f);
			if (hasGoal && !arrived && now - roamPickedAt < 25f) return;
			// candidates: the match's hot zones (where fights happen), walkable spots spread over the map, the spawn areas
			Vector3 pick = me; float bestScore = float.MinValue;
			void consider(Vector3 p, float weight)
			{
				float d = (p - me).magnitude;
				if (d < 6f) return;
				float s = weight + R(0f, 1.2f) - d / 120f;
				// teammates already heading somewhere: take another lane
				foreach (var b in BotManager.Bots)
					if (b != this && b.Player != null && b.hasGoal && Main.IsTeamGame && b.Player.IsBear == Player.IsBear && (b.goal - p).sqrMagnitude < 400f) s -= 0.8f * Skill.Teamwork;
				if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") Log.Info($"[roam] {Nick} p {p.x:R} {p.y:R} {p.z:R} w {weight:R} s {s:R}");   // TEMP-CMDLOG
				if (s > bestScore) { bestScore = s; pick = p; }
			}
			foreach (var h in BotManager.Hotspots) consider(h.Pos, Math.Min(h.Weight * BotManager.Decay(now - h.Time), 3f) * (0.4f + Skill.Aggression));
			var spots = BotNav.Spots;
			if (spots.Count > 0) for (int k = 0; k < 10; k++) consider(spots[rng.Next(spots.Count)], 0.3f);
			foreach (var sp in SpawnPoints()) if (!Main.IsTeamGame || sp.isBear != Player.IsBear) consider(sp.transform.position, 0.5f);
			if (bestScore == float.MinValue)
			{
				// no nav yet: wander
				pick = me + new Vector3(R(-20f, 20f), 0f, R(-20f, 20f));
			}
			SetGoal(pick, now);
			roamPickedAt = now;
		}

		static SpawnPoint[] s_SpawnPoints;
		static float s_SpawnPointsAt = -99f;
		static SpawnPoint[] SpawnPoints()
		{
			// a scan of every object in the level: once per map (it cost 20-30 ms per call), not every 30 s per bot
			if (s_SpawnPoints == null || (s_SpawnPoints.Length > 0 && s_SpawnPoints[0] == null) || (s_SpawnPoints.Length == 0 && Now - s_SpawnPointsAt > 60f))
			{
				s_SpawnPointsAt = Now;
				try { s_SpawnPoints = Array.ConvertAll(CW.Port.Object.FindObjectsOfType(typeof(SpawnPoint)), o => (SpawnPoint)o); }
				catch { s_SpawnPoints = Array.Empty<SpawnPoint>(); }
			}
			return s_SpawnPoints;
		}

		// ------------------------------------------------------------------ objectives
		bool objectiveInteract;

		bool ObjectiveGoal(BaseServerGame game, float now, out Vector3 pos, out bool interact)
		{
			pos = default; interact = false;
			Vector3 me = Player.Position;
			if (Main.IsTacticalConquest && game is ServerTacticalConquestGame tc && tc.TacticalPoints != null)
				return ConquestGoal(tc, me, now, out pos);
			if (Main.IsTargetDesignation && game.Placement != null && game.MatchState == MatchState.round_going)
			{
				var pl = game.Placement;
				bool attacker = Player.IsTeam(Main.GameModeInfo.isBearPlacement);
				Vector3 site = pl.transform.position;
				float d = (site - me).magnitude;
				bool myJob = (attacker && (pl.state == PlacementState.ready || pl.state == PlacementState.placing))
					|| (!attacker && (pl.state == PlacementState.waiting_bomber || pl.state == PlacementState.deplacing));
				if (myJob)
				{
					// the zone is a trigger around the site: walk in, then hold "interaction" while inside it
					if (Player.InPlacementZone) { pos = me; interact = true; lookAt = site + (Flat(me - site).normalized * 10f) + Vector3.up * 1.5f; return true; }
					pos = d < 3f ? site + new Vector3(Gauss(), 0f, Gauss()) * 1.5f : site;
					return true;
				}
				// the other side's job is going on: guard the site from cover nearby, watching it
				if (pl.state != PlacementState.none && pl.state != PlacementState.bombed)
				{
					if (guardSpotFor != site || now > guardSpotUntil)
					{
						guardSpotFor = site; guardSpotUntil = now + R(10f, 20f);
						float ang = R(0f, 6.283f), r = R(6f, 14f);
						guardSpot = BotNav.Closest(site + new Vector3((float)Math.Cos(ang) * r, 0f, (float)Math.Sin(ang) * r));
					}
					if ((guardSpot - me).magnitude < 2f) { pos = me; lookAt = site + Vector3.up * 1f; wantCrouch = R() < 0.4f; return true; }
					pos = guardSpot;
					return true;
				}
			}
			return false;
		}
		Vector3 guardSpot, guardSpotFor; float guardSpotUntil;

		// ------------------------------------------------------------------ tactical conquest
		TacticalPoint tcPoint; float tcPointUntil; Vector3 tcSpot; bool tcDefender; bool tcRoleSet;

		static bool IsHomebaseState(TacticalPoint tp) => tp.pointState == TacticalPointState.bear_homeBase || tp.pointState == TacticalPointState.usec_homeBase;

		bool ConquestGoal(ServerTacticalConquestGame tc, Vector3 me, float now, out Vector3 pos)
		{
			pos = default;
			if (!tcRoleSet) { tcRoleSet = true; tcDefender = R() > 0.45f + Skill.Aggression * 0.4f; }
			bool mine = tcPoint != null && tcPoint.isEnemy(Player) == 1;
			// re-choose: none yet, time's up, or my attack target is now ours (move on to the next one)
			if (tcPoint == null || now > tcPointUntil || (mine && !tcDefender) || (!mine && tcDefender && tcPoint.isEnemy(Player) != 1 && now - modeSince > 3f))
				ChooseConquestPoint(tc, me, now);
			if (tcPoint == null) return false;
			bool inZone = InZone(tcPoint, me);
			if (!inZone)
			{
				if (tcSpot == default) tcSpot = ZoneSpot(tcPoint);
				pos = tcSpot; return true;
			}
			// inside the zone: a spot of my own in it, then hold it facing where enemies come from
			if (tcSpot == default || (tcSpot - tcPoint.Pos).sqrMagnitude > 64f) tcSpot = ZoneSpot(tcPoint);
			if (Flat(tcSpot - me).magnitude > 1f) { pos = tcSpot; return true; }
			pos = me;
			TacticalPoint threat = null; float td = float.MaxValue;
			foreach (var tp in tc.TacticalPoints)
				if (tp != null && tp != tcPoint && tp.isEnemy(Player) != 1) { float x = (tp.Pos - me).magnitude; if (x < td) { td = x; threat = tp; } }
			if (threat != null && (now >= glanceUntil)) lookAt = threat.Pos + Vector3.up * 1.5f;
			wantCrouch = Skill.Level >= 1 && R() < 0.04f ? !wantCrouch : wantCrouch;
			return true;
		}

		/// the point's capture zone (its trigger collider's box), slightly shrunk
		static Bounds ZoneBounds(TacticalPoint tp)
		{
			try
			{
				foreach (var c in tp.GetComponentsInChildren<Collider>())
					if (c != null && c.isTrigger) return c.bounds;
			}
			catch { }
			return new Bounds(tp.Pos, new Vector3(6f, 4f, 6f));
		}

		static bool InZone(TacticalPoint tp, Vector3 p)
		{
			var b = ZoneBounds(tp);
			return p.x > b.min.x + 0.3f && p.x < b.max.x - 0.3f && p.z > b.min.z + 0.3f && p.z < b.max.z - 0.3f && p.y > b.min.y - 2f && p.y < b.max.y + 1f;
		}

		/// a walkable spot inside the zone (best of a few samples; the mesh point nearest the zone centre if none)
		Vector3 ZoneSpot(TacticalPoint tp)
		{
			var b = ZoneBounds(tp);
			for (int k = 0; k < 12; k++)
			{
				Vector3 q = new Vector3(R(b.min.x, b.max.x), b.center.y, R(b.min.z, b.max.z));
				Vector3 m = BotNav.Closest(q);
				if (InZone(tp, m + Vector3.up * 0.9f)) return m;
			}
			return tp.Pos;
		}

		void ChooseConquestPoint(ServerTacticalConquestGame tc, Vector3 me, float now)
		{
			TacticalPoint best = null; float bestScore = float.MaxValue;
			foreach (var tp in tc.TacticalPoints)
			{
				if (tp == null || IsHomebaseState(tp)) continue;
				int rel = tp.isEnemy(Player);
				if (tcDefender ? rel != 1 : rel == 1) continue;
				float score = (tp.Pos - me).magnitude;
				// spread over the points: how many teammates already go there (beyond what's needed to capture)
				int going = 0;
				foreach (var b in BotManager.Bots) if (b != this && b.Player != null && b.Player.IsAlive && b.Player.IsBear == Player.IsBear && b.tcPoint == tp) going++;
				score += Math.Max(0, going - Math.Max(tp.playersNeeded, 1)) * 40f * Skill.Teamwork;
				if (!tcDefender && rel == 0) score -= 15f;             // neutral is quicker to take
				if (!tcDefender && tp.InAction) score -= 20f;           // help a capture in progress
				if (tcDefender) score -= tp.InAction ? 60f : 0f;        // ours being taken: defend it
				score += R(0f, 20f);
				if (score < bestScore) { bestScore = score; best = tp; }
			}
			if (best == null && tcDefender) { tcDefender = false; ChooseConquestPoint(tc, me, now); return; }
			if (best != tcPoint)
			{
				tcSpot = default;
				if (BotSettings.Debug && best != null)
				{
					var dbg = new List<Vector3>();
					BotNav.Path(Feet, BotNav.Closest(best.Pos), dbg);
					Vector3 end = dbg.Count > 0 ? dbg[dbg.Count - 1] : me;
					BotManager.Debug($"{Nick} {(tcDefender ? "defends" : "attacks")} point {best.NumberOfPoint} ({best.pointState}) at {best.Pos}, zone {ZoneBounds(best).min}..{ZoneBounds(best).max}, mesh {BotNav.Closest(best.Pos)}, path end {end} ({dbg.Count} pts) from {me}");
				}
			}
			tcPoint = best;
			tcPointUntil = now + R(15f, 30f);
		}

		// ------------------------------------------------------------------ cover
		/// a reachable walkable spot within ~10 m that the threat can't see (a ray from his eye to my chest there is
		/// blocked by level geometry), preferring close ones that don't run towards him
		bool FindCover(ServerNetPlayer threat, float now)
		{
			Vector3 me = Player.Position;
			Vector3 te = EyeOf(threat);
			Vector3 best = default; float bestScore = float.MaxValue; bool found = false;
			for (int k = 0; k < 16; k++)
			{
				float ang = k * (float)Math.PI * 2f / 16f + R(-0.2f, 0.2f);
				float r = R(2.5f, 10f);
				Vector3 c = BotNav.Closest(me + new Vector3((float)Math.Cos(ang) * r, 0f, (float)Math.Sin(ang) * r));
				if (BotNav.Ready && (c - me).magnitude > 14f) continue;
				Vector3 chest = c + Vector3.up * 1.2f;   // nav points are on the floor; ~chest height
				if (Clear(te, chest)) continue;          // he would see me there
				if (Clear(te, c + Vector3.up * 1.6f)) continue;
				float toward = Vector3.Dot(Flat(c - me).normalized, Flat(threat.Position - me).normalized);
				float score = (c - me).magnitude + Math.Max(0f, toward) * 6f;
				if (score < bestScore) { bestScore = score; best = c; found = true; }
			}
			if (!found) return false;
			coverFrom = threat.Position;
			SetGoal(best, now);
			walkQuietly = false;
			wantCrouch = false;
			if (R() < 0.4f * Skill.Teamwork) BotManager.Radio(Player, Reloading ? RadioEnum.bear_coverme1 : RadioEnum.bear_needhelp, 6f);
			if (Weapon != null && Weapon.state.clips < Weapon.magSize * 0.5f) wantReload = true;
			return true;
		}

		// ------------------------------------------------------------------ grenades
		bool TryGrenade(Contact c, float now)
		{
			if (now < nextGrenadeTry || Player.Ammo.state.grenadeCount <= 0) return false;
			nextGrenadeTry = now + 3f;
			if (Skill.Level == 0 && R() < 0.6f) return false;
			float age = now - c.LastSeen;
			if (age < 1.2f || age > 6f) return false;            // he just hid, and it's fresh
			Vector3 to = c.LastPos - Player.Position;
			float d = Flat(to).magnitude;
			if (d < 8f || d > 32f) return false;
			// only when he's behind cover from here (else just shoot) and no teammate is near the spot
			if (Clear(Eye, c.LastPos + Vector3.up * 0.8f)) return false;
			if (Main.IsTeamGame)
				foreach (var o in Peer.ServerGame.ServerNetPlayers)
					if (o != Player && o.IsAlive && !IsEnemy(o) && (o.Position - c.LastPos).magnitude < 7f) return false;
			if (!GrenadeAngles(c.LastPos, out float gy, out float gp)) return false;
			grenadeYaw = gy; grenadePitch = gp; grenadeStage = 1; grenadeStageAt = now;
			BotManager.Debug($"{Nick} grenades {c.P.playerInfo?.Nick} at {d:F0} m");
			if (R() < 0.5f * Skill.Teamwork) BotManager.Radio(Player, RadioEnum.bear_grenade2, 3f);
			return true;
		}

		/// the throw: ServerAmmunitions launches from the camera at 20 m/s * throwPowerMult along the view; gravity 9.81.
		/// Lob it (high arc) so it drops behind cover; check the first metres of the arc aren't blocked.
		bool GrenadeAngles(Vector3 at, out float gyaw, out float gpitch)
		{
			gyaw = 0f; gpitch = 0f;
			Vector3 from = Eye;
			Vector3 to = at + Vector3.up * 0.3f - from;
			float x = Flat(to).magnitude, y = to.y;
			float v = 20f * Math.Max(Player.Ammo.throwPowerMult, 0.1f), g = 9.81f;
			float disc = v * v * v * v - g * (g * x * x + 2f * y * v * v);
			if (disc < 0f) return false;
			float sq = (float)Math.Sqrt(disc);
			float lowA = (float)Math.Atan2(v * v - sq, g * x);
			float highA = (float)Math.Atan2(v * v + sq, g * x);
			Vector3 flatDir = Flat(to).normalized;
			DirToAngles(flatDir, out gyaw, out _);
			foreach (float a in new[] { lowA, highA })
			{
				// time of flight must be under the 3 s fuse with ~0.5 s to spare (so it doesn't explode in the air or roll far)
				float t = x / (v * (float)Math.Cos(a));
				if (t > 2.6f) continue;
				Vector3 dir = flatDir * (float)Math.Cos(a) + Vector3.up * (float)Math.Sin(a);
				// sample the arc for obstacles until it starts coming down
				bool ok = true; Vector3 prev = from;
				for (int i = 1; i <= 8; i++)
				{
					float ti = t * i / 8f;
					Vector3 pnt = from + dir * v * ti + Vector3.up * (-0.5f * g * ti * ti);
					if (i <= 5 && !Clear(prev, pnt)) { ok = false; break; }
					prev = pnt;
				}
				if (!ok) continue;
				DirToAngles(dir, out gyaw, out gpitch);
				return true;
			}
			return false;
		}

		// ------------------------------------------------------------------ combat movement
		float strafeSign = 1f, strafeUntil;
		float engageMoveDecidedAt = -99f;
		bool engageStand, engageStrafe;

		void PlanEngageMovement(float dist, float now)
		{
			var w = Weapon;
			var nature = w != null ? w.weaponNature : WeaponNature.assault_rifle;
			hasGoal = false; path.Clear();
			lookAt = null;
			walkQuietly = false;
			// range preference by weapon
			float ideal = nature switch
			{
				WeaponNature.shotgun => 6f,
				WeaponNature.automatic or WeaponNature.automatic_pistol or WeaponNature.pistol => 12f,
				WeaponNature.sniper_rifle => 40f,
				WeaponNature.machinegun => 22f,
				_ => 18f,
			};
			// too far for my gun: close in (aggressive) or keep shooting
			if (dist > ideal * 2.2f && R() < Skill.Aggression && nature != WeaponNature.sniper_rifle)
			{
				SetGoal(target.P.Position, now);
				closingIn = true;
			}
			else closingIn = false;
			if (now >= nextCrouchDecision || target != crouchDecidedFor)
			{
				// crouch for long sprays at range (decided now and then, not every think)
				nextCrouchDecision = now + R(1.5f, 3f);
				crouchDecidedFor = target;
				wantCrouch = dist > 22f && R() < Skill.CounterStrafe * 0.6f && target.ThreatenedMeAt < now - 1f;
			}
			if (now - engageMoveDecidedAt > R(0.35f, 0.8f))
			{
				engageMoveDecidedAt = now;
				engageStand = R() < Skill.CounterStrafe;
				engageStrafe = dist < 8f || R() < Skill.StrafeInFight;
				if (R() < 0.6f) strafeSign = -strafeSign;
				strafeUntil = now + R(0.2f, 0.55f);
			}
		}
		bool closingIn;
		float nextCrouchDecision; Contact crouchDecidedFor;

		// ------------------------------------------------------------------ helpers
		static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

		void SetGoal(Vector3 g, float now)
		{
			if (hasGoal && (g - goal).sqrMagnitude < 4f && path.Count > 0) return;
			goal = g; hasGoal = true; repathAt = now;   // repath on the next motor tick
		}
	}
}
