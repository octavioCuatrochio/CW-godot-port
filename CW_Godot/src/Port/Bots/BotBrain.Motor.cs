using System;
using System.Collections.Generic;
using CW.Port;

namespace CW.Bots
{
	internal sealed partial class BotBrain
	{
		// ------------------------------------------------------------------ view angles
		// The game's view: euler (x = pitch - 90, y = yaw); a shot leaves along Quaternion.Euler(euler.x + 90, euler.y, 0) *
		// forward (ServerAmmunitions.SingleAttack). Here pitch is in degrees, + = down, 0 = level.
		float yaw, pitch, yawVel, pitchVel;

		internal static Vector3 ViewDir(float yaw, float pitch) => Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
		internal static Vector3 ViewDirOfEuler(Vector3 e) => Quaternion.Euler(e.x + 90f, e.y, e.z) * Vector3.forward;

		// the inverse of ViewDir, with its sign convention checked once against the game's own quaternion math
		static int s_Conv = -1;
		internal static void DirToAngles(Vector3 d, out float yaw, out float pitch)
		{
			if (s_Conv < 0) s_Conv = SolveConvention();
			d = d.normalized;
			float a = (float)Math.Atan2(d.x, d.z) * Mathf.Rad2Deg;
			float p = (float)Math.Asin(Math.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
			yaw = (s_Conv & 1) != 0 ? -a : a;
			pitch = (s_Conv & 2) != 0 ? -p : p;
		}
		static int SolveConvention()
		{
			var probes = new[] { new Vector3(1f, 0.3f, 0.2f), new Vector3(-0.4f, -0.5f, 1f), new Vector3(0.2f, 0.1f, -1f) };
			int best = 0; float bestErr = float.MaxValue;
			for (int conv = 0; conv < 4; conv++)
			{
				float err = 0f;
				foreach (var pr in probes)
				{
					var d = pr.normalized;
					float a = (float)Math.Atan2(d.x, d.z) * Mathf.Rad2Deg, p = (float)Math.Asin(d.y) * Mathf.Rad2Deg;
					var back = ViewDir((conv & 1) != 0 ? -a : a, (conv & 2) != 0 ? -p : p);
					err += (back - d).magnitude;
				}
				if (err < bestErr) { bestErr = err; best = conv; }
			}
			Log.Info($"[bots] view convention {best} (residual {bestErr:F4})");
			return best;
		}

		// ------------------------------------------------------------------ aim model
		float trackStart;
		float aimOffYaw, aimOffPitch, aimOffYawT, aimOffPitchT, nextAimJitter;
		float recoilPitch, recoilYaw;
		bool aimHead;
		Vector3 turnToward; float turnUntil = -1f;
		float glanceUntil = -1f, nextGlance; Vector3 glanceAt;

		/// the point on the target the bot aims at: where his head/chest was PerceptionLag ago (eye-hand latency)
		Vector3 AimPoint(Contact c, out float partRadius)
		{
			var o = c.P;
			Vector3 head = BotManager.PastPosition(o, Skill.PerceptionLag) + (EyeOf(o) - o.Position);
			bool head_ = aimHead && c.HeadVisible;
			if (!c.HeadVisible && !c.ChestVisible) { partRadius = 0.18f; return o.Position - Vector3.up * 0.35f; }   // only legs show
			if (!head_ && !c.ChestVisible) head_ = true;
			partRadius = head_ ? 0.11f : 0.22f;
			return head_ ? head + Vector3.up * 0.05f : head - Vector3.up * 0.45f;
		}

		void UpdateAim(float now, float dt, out float yawT, out float pitchT, out bool tracking)
		{
			tracking = false;
			Vector3 eye = Eye;
			yawT = yaw; pitchT = pitch;
			if (grenadeStage > 0) { yawT = grenadeYaw; pitchT = grenadePitch; return; }
			if (target != null && target.Visible && target.P.IsAlive)
			{
				// the first moment after noticing someone the hands haven't moved yet
				if (now - target.AcquiredAt >= Skill.ReactionTime * 0.55f)
				{
					Vector3 ap = AimPoint(target, out _);
					DirToAngles(ap - eye, out yawT, out pitchT);
					tracking = true;
				}
			}
			else if (now < turnUntil) DirToAngles(turnToward + Vector3.up * 0.6f - eye, out yawT, out pitchT);
			else if (now < glanceUntil) DirToAngles(glanceAt - eye, out yawT, out pitchT);
			else if (lookAt.HasValue) DirToAngles(lookAt.Value - eye, out yawT, out pitchT);
			else
			{
				// crosshair at head height along the way ahead
				Vector3 ahead = LookAheadPoint();
				Vector3 d = ahead - eye; d.y = 0f;
				if (d.sqrMagnitude > 0.25f) { DirToAngles(d, out yawT, out _); pitchT = 0f; }
				else pitchT = 0f;
				MaybeGlance(now);
			}
			if (!tracking && now >= nextAimJitter) { aimOffYawT = 0f; aimOffPitchT = 0f; }
		}

		void MaybeGlance(float now)
		{
			if (now < nextGlance) return;
			nextGlance = now + R(1.2f, 3.5f) / (0.3f + Skill.CheckCorners);
			// check a likely threat direction: a known enemy, a hot zone, or the direction of a recent noise
			Vector3 me = Player.Position; Vector3? best = null; float bs = float.MinValue;
			foreach (var c in contacts.Values)
				if (c.P != null && c.P.IsAlive && now - c.LastInfo < 20f) { float s = 3f - (now - c.LastInfo) * 0.1f; if (s > bs) { bs = s; best = c.LastPos; } }
			foreach (var h in BotManager.Hotspots)
			{
				float d = (h.Pos - me).magnitude; if (d < 5f || d > 60f) continue;
				float s = h.Weight * BotManager.Decay(now - h.Time) - d * 0.02f + R(0f, 0.5f);
				if (s > bs) { bs = s; best = h.Pos; }
			}
			if (best.HasValue && R() < Skill.CheckCorners + 0.15f)
			{
				glanceAt = best.Value + Vector3.up * 0.7f;
				glanceUntil = now + R(0.4f, 0.9f);
			}
		}

		Vector3 LookAheadPoint()
		{
			if (path.Count > 0)
			{
				int i = Math.Min(pathIdx + 1, path.Count - 1);
				Vector3 me = Player.Position;
				// the next point far enough to give a stable heading
				for (int k = pathIdx; k < path.Count; k++) { if (Flat(path[k] - me).magnitude > 3f) { i = k; break; } i = k; }
				return path[i] + Vector3.up * 1.5f;
			}
			if (hasGoal) return goal + Vector3.up * 1.5f;
			return Eye + ViewDir(yaw, 0f) * 10f;
		}

		void Spring(float yawT, float pitchT, float dt, bool tracking, float now)
		{
			// human-like error: a drifting offset that shrinks the longer the target is tracked
			if (tracking)
			{
				float t = now - trackStart;
				float err = Skill.AimErrorFloor + (Skill.AimError - Skill.AimErrorFloor) * (float)Math.Exp(-t / 0.7f);
				Vector3 tv = BotManager.Velocity(target.P);
				float dist = Math.Max((target.P.Position - Player.Position).magnitude, 1f);
				float angSpeed = Flat(tv).magnitude / dist * Mathf.Rad2Deg;   // deg/s across my view
				err *= 1f + angSpeed * 0.03f;
				if (Player.Controller.isMoving) err *= 1.35f;
				if (now >= nextAimJitter)
				{
					nextAimJitter = now + R(0.25f, 0.55f);
					aimOffYawT = Gauss() * err * 0.7f;
					aimOffPitchT = Gauss() * err * 0.5f;
				}
			}
			float k = Math.Min(1f, dt * 5f);
			aimOffYaw += (aimOffYawT - aimOffYaw) * k;
			aimOffPitch += (aimOffPitchT - aimOffPitch) * k;

			float omega = Skill.AimStiffness / 4f;
			if (!tracking) omega *= 0.6f;   // looking around is lazier than aiming
			float ey = Mathf.DeltaAngle(yaw, yawT + aimOffYaw);
			float ep = (pitchT + aimOffPitch) - pitch;
			float ay = omega * omega * ey - 2f * omega * yawVel;
			float ap = omega * omega * ep - 2f * omega * pitchVel;
			yawVel += ay * dt; pitchVel += ap * dt;
			float max = Skill.TurnSpeed;
			float sp = (float)Math.Sqrt(yawVel * yawVel + pitchVel * pitchVel);
			if (sp > max) { yawVel *= max / sp; pitchVel *= max / sp; }
			yaw = Mathf.Repeat(yaw + yawVel * dt, 360f);
			pitch = Math.Clamp(pitch + pitchVel * dt, -85f, 85f);
			// the weapon's kick, pulled back down as well as the bot's hands manage
			float decay = (float)Math.Exp(-dt * (1.5f + 9f * Skill.RecoilControl));
			recoilPitch *= decay; recoilYaw *= decay;
		}

		// ------------------------------------------------------------------ navigation
		readonly List<Vector3> path = new();
		BotNav.PathRequest pathReq; Vector3 pathReqGoal;
		int pathIdx;
		float repathAt;
		float stuckTime, lastProgressCheck; Vector3 lastProgressPos;
		float jumpPulseUntil, sidestepUntil; float sidestepSign = 1f;
		int blockedCount;

		Vector3 Feet => Player.Position - Vector3.up * (CVars.px_capsuleheight * 0.5f);

		Vector3 PathDirection(float now)
		{
			if (!hasGoal) return Vector3.zero;
			Vector3 me = Player.Position;
			// the path is computed on the bot-nav thread (BotNav.PathAsync): until it arrives the bot keeps its current one;
			// an answer for a goal that has changed meanwhile is dropped and asked again
			if (now >= repathAt && pathReq == null)
			{
				repathAt = now + (mode == Mode.Seek || mode == Mode.Engage ? 1.0f : 3f);
				pathReq = BotNav.PathAsync(Feet, BotNav.Closest(goal)); pathReqGoal = goal;
			}
			if (pathReq != null && pathReq.Done)
			{
				var r = pathReq; pathReq = null;
				if ((pathReqGoal - goal).sqrMagnitude > 1e-6f) repathAt = now;
				else if (r.Found) { path.Clear(); path.AddRange(r.result); pathIdx = 0; }
				else path.Clear();
			}
			Vector3 wp = goal;
			if (path.Count > 0)
			{
				while (pathIdx < path.Count - 1 && Flat(path[pathIdx] - me).magnitude < 0.8f) pathIdx++;
				wp = path[pathIdx];
				// the path climbs (a jump link, a curb): hop when close to the edge
				if (wp.y - Feet.y > 0.3f && Flat(wp - me).magnitude < 1.6f) jumpPulseUntil = now + 0.1f;
				if (pathIdx == path.Count - 1 && Flat(wp - me).magnitude < 0.9f)
				{
					// the mesh ends short of the goal (a curb or step over the climb limit, a gap): the last metres straight
					// at it, jumping when blocked, as a player would
					float left = Flat(goal - me).magnitude;
					if (left > 2.5f && left < 25f && now >= directUntil + 6f) { directUntil = now + 5f; path.Clear(); BotManager.Debug($"{Nick} last {left:F0} m off the mesh"); }
					else { Arrived(now); return Vector3.zero; }
				}
			}
			if (now < directUntil && path.Count == 0)
			{
				repathAt = Math.Max(repathAt, directUntil);
				Vector3 dir = Flat(goal - me);
				if (dir.magnitude < 1.2f) { directUntil = 0f; Arrived(now); return Vector3.zero; }
				dir = dir.normalized;
				// a low obstacle ahead: jump it
				if (!Clear(Feet + Vector3.up * 0.3f, Feet + Vector3.up * 0.3f + dir * 0.8f) && Clear(Feet + Vector3.up * 1.3f, Feet + Vector3.up * 1.3f + dir * 0.8f)) jumpPulseUntil = now + 0.1f;
				return dir;
			}
			if (now >= directUntil && directUntil > 0f && path.Count == 0 && Flat(goal - me).magnitude > 2.5f && BotNav.Ready) { directUntil = 0f; Arrived(now); return Vector3.zero; }
			// no path (no mesh yet, or none found): straight at the goal. (This was a bare `else`, which also replaced the
			// path's waypoint with the goal: bots walked straight at the goal and only felt their way along walls.)
			else if (path.Count == 0)
			{
				wp = goal;
				if (Flat(wp - me).magnitude < 1.2f) { Arrived(now); return Vector3.zero; }
				// no mesh: feel the way with a probe, slide along walls
				Vector3 dir = Flat(wp - me).normalized;
				if (!Clear(me, me + dir * 1.2f))
				{
					Vector3 side = new Vector3(dir.z, 0f, -dir.x) * sidestepSign;
					if (!Clear(me, me + side * 1.2f)) sidestepSign = -sidestepSign;
					return (side * 0.8f + dir * 0.2f).normalized;
				}
			}
			return Flat(wp - me).normalized;
		}

		/// the end of the path (which may stop short of a goal that is off the mesh: a roof, a ledge)
		float arrivedAt = -99f; Vector3 arrivedGoal;
		float directUntil;
		void Arrived(float now)
		{
			arrivedAt = now; arrivedGoal = goal;
			hasGoal = false; path.Clear();
		}
		bool RecentlyArrivedAt(Vector3 g, float now) => now - arrivedAt < 4f && (arrivedGoal - g).sqrMagnitude < 16f;

		void CheckStuck(float now, bool wantsToMove)
		{
			if (now - lastProgressCheck < 0.25f) return;
			Vector3 me = Player.Position;
			float moved = Flat(me - lastProgressPos).magnitude;
			lastProgressCheck = now; lastProgressPos = me;
			if (!wantsToMove || moved > 0.35f) { stuckTime = 0f; return; }
			stuckTime += 0.25f;
			if (stuckTime >= 0.5f && stuckTime < 0.8f) jumpPulseUntil = now + 0.1f;
			if (stuckTime >= 1.25f) { sidestepUntil = now + 0.6f; sidestepSign = R() < 0.5f ? -1f : 1f; repathAt = now; }
			if (stuckTime >= 3f)
			{
				hasGoal = false; path.Clear(); stuckTime = 0f; roamPickedAt = -99f;
				Arrived(now);                                  // a chase/search goal counts as checked
				int off = BotNav.DisableLinksNear(Feet);
				if (off > 0) BotManager.Debug($"{Nick}: {off} jump link(s) near {Feet} turned off");
				blockedCount++;
				tcSpot = default; guardSpotUntil = 0f;         // objectives: another spot in the zone
				if (blockedCount >= 2) { tcPointUntil = 0f; blockedCount = 0; }   // ...or another point
				BotManager.Debug($"{Nick} stuck at {Player.Position}, new goal");
			}
		}

		// ------------------------------------------------------------------ the command
		readonly PlayerCmd cmd = new PlayerCmd();
		int cmdNumber;
		float cmdAcc;
		ulong lastMotorUsec;
		int prevButtons;
		bool wantReload, wantPrimary, wantSecondary;
		float nextReloadTry, nextModeSwitch, nextAimCall;
		bool aimState;
		int burstLeft;
		float nextShotAt;
		int lastClips = -1; BaseWeapon lastWeapon;
		bool singlePressedLast;
		int grenadeStage; float grenadeStageAt, grenadeYaw, grenadePitch;
		float firingUntil;   // recently fired: counter-strafe holds still

		void Motor(BaseServerGame game, float now)
		{
			ulong t = CW.Dev.Oracle.Clock ? CW.Port.GameTime.TicksUsec() : Godot.Time.GetTicksUsec();   // --cw-oracle-clock: virtual
			float dt = lastMotorUsec == 0 ? 1f / CVars.g_tickrate : Math.Min((t - lastMotorUsec) / 1e6f, 0.1f);
			lastMotorUsec = t;
			var ammo = Player.Ammo;
			var w = Weapon;

			// --- eyes
			UpdateAim(now, dt, out float yawT, out float pitchT, out bool tracking);
			Spring(yawT, pitchT, dt, tracking, now);

			// --- recoil bookkeeping (a shot happened when the magazine went down)
			if (w != null && w == lastWeapon && lastClips >= 0 && w.state.clips < lastClips)
			{
				float kick = (0.35f + w.recoil * 1.3f) * (ammo.IsAim ? 0.6f : 1f) * (Player.Controller.isSeat ? 0.75f : 1f);
				recoilPitch -= kick * (1f - 0.5f * Skill.RecoilControl);
				recoilYaw += Gauss() * kick * 0.25f * (1f - Skill.RecoilControl);
				firingUntil = now + 0.25f;
			}
			lastClips = w != null ? w.state.clips : -1; lastWeapon = w;

			// --- legs
			int buttons = 0;
			Vector3 moveDir = Vector3.zero;
			bool fire = false;
			float dist = target != null ? (target.P.Position - Player.Position).magnitude : 0f;
			if (mode == Mode.Engage && target != null)
			{
				if (closingIn && hasGoal) moveDir = PathDirection(now);
				else
				{
					// counter-strafe: stand still to shoot accurately at range; otherwise strafe (A-D) between shots
					bool standStill = engageStand && (now < firingUntil || ReadyToShoot(now)) && dist > 7f;
					if (!standStill && engageStrafe && now < strafeUntil)
					{
						Vector3 to = Flat(target.P.Position - Player.Position).normalized;
						Vector3 side = new Vector3(to.z, 0f, -to.x) * strafeSign;
						if (!BotNav.OnMesh(Feet + side * 1.5f, 1f) || !Clear(Player.Position, Player.Position + side * 1.2f)) { strafeSign = -strafeSign; side = -side; }
						moveDir = side;
					}
				}
			}
			else moveDir = PathDirection(now);
			if (now < sidestepUntil && moveDir.sqrMagnitude > 0.01f) moveDir = (moveDir + new Vector3(moveDir.z, 0f, -moveDir.x) * sidestepSign * 1.5f).normalized;
			moveDir = AvoidTeammates(moveDir);
			CheckStuck(now, moveDir.sqrMagnitude > 0.01f);
			if (moveDir.sqrMagnitude > 0.01f) buttons |= MoveKeys(moveDir);
			if (now < jumpPulseUntil) buttons |= (int)UKeyCode.jump;

			// walk / crouch (the server applies the same hold-or-toggle binding the human client would)
			bool walkNow = walkQuietly && mode != Mode.Engage && mode != Mode.Dodge && mode != Mode.Cover;
			bool crouchNow = wantCrouch && (mode == Mode.Engage || mode == Mode.Hold || mode == Mode.Objective) && moveDir.sqrMagnitude < 0.01f;
			buttons |= StanceKeys(walkNow, crouchNow);

			// --- weapon handling
			if (grenadeStage > 0) buttons |= GrenadeKeys(now);
			else if (ammo.weaponEquiped && w != null)
			{
				int clips = w.state.clips;
				// falling back to cover (or away from a grenade) with him in sight and rounds in the gun: return fire on the move
				// (was: Engage only, so a retreating bot ran with the enemy in plain view and never shot)
				bool returnFire = (mode == Mode.Cover || mode == Mode.Dodge) && target != null && target.Visible && clips > 0 && !Reloading;
				if (mode != Mode.Engage && !returnFire && target != null && target.Visible && ReadyToShoot(now)) { CountFire(now, NoFire.NotEngage); NoFireModeTicks[(int)mode]++; }
				if (returnFire) fire = WantFire(now, dist);
				if (mode == Mode.Engage && target != null)
				{
					// empty in a fight: pistol if he's close and I have one, else reload
					if (clips == 0 && !Reloading)
					{
						bool havePistol = ammo.cSecondary != null && !ammo.cSecondary.Empty && ammo.state.equiped == WeaponEquipedState.Primary;
						if (havePistol && dist < 18f) wantSecondary = true;
						else { wantReload = true; if (Main.IsTeamGame && R() < 0.3f * Skill.Teamwork) BotManager.Radio(Player, RadioEnum.bear_empty1, 6f); }
					}
					fire = WantFire(now, dist);
					// both guns dry: the knife, if he's in reach
					if (w.Empty && (ammo.cSecondary == null || ammo.cSecondary.Empty) && dist < 2.2f && now - aliveSince > 1f)
						buttons |= KeyPulse(UKeyCode.knife);
				}
				// auto weapons in full-auto: taps and bursts are done with the trigger
				if (w.auto && w.state.singleShot && now >= nextModeSwitch && w.weaponNature != WeaponNature.sniper_rifle)
				{ buttons |= (int)UKeyCode.auto; nextModeSwitch = now + 1f; }
			}
			if (fire)
			{
				bool semi = w.state.singleShot || !w.auto || w.IsAbakan;
				if (semi)
				{
					// a click per shot, at a human clicking rate (and the bolt of a sniper rifle)
					if (!singlePressedLast && now >= nextShotAt)
					{
						buttons |= (int)UKeyCode.fire; singlePressedLast = true;
						float rpmGap = 60f / Math.Max(w.firerate, 30f);
						nextShotAt = now + Math.Max(rpmGap, R(0.11f, 0.2f) + (1f - Skill.FireDiscipline) * 0.05f);
					}
					else singlePressedLast = false;
				}
				else buttons |= (int)UKeyCode.fire;
			}
			else singlePressedLast = false;

			// ADS
			bool wantAim = false;
			if (w != null && mode == Mode.Engage && target != null && !Reloading && grenadeStage == 0)
			{
				var n = w.weaponNature;
				wantAim = n == WeaponNature.sniper_rifle || ((n == WeaponNature.assault_rifle || n == WeaponNature.machinegun) && dist > 16f && moveDir.sqrMagnitude < 0.01f) || (dist > 30f && n != WeaponNature.shotgun);
			}
			if (wantReload) wantAim = false;
			if ((wantAim != aimState || now >= nextAimCall) && ammo.weaponEquiped)
			{
				nextAimCall = now + 0.5f;
				aimState = wantAim;
				try { ammo.AutoChangeAimMode(wantAim); } catch { }
			}

			// reload / switch
			if (wantSecondary && ammo.state.equiped != WeaponEquipedState.Secondary) { buttons |= KeyPulse(UKeyCode.SecondaryWeapon); }
			else if (wantPrimary && ammo.state.equiped != WeaponEquipedState.Primary && ammo.cPrimary != null) { buttons |= KeyPulse(UKeyCode.PrimaryWeapon); }
			if (wantSecondary && ammo.state.equiped == WeaponEquipedState.Secondary) wantSecondary = false;
			if (wantPrimary && (ammo.state.equiped == WeaponEquipedState.Primary || ammo.cPrimary == null)) wantPrimary = false;
			if (wantReload && w != null && now >= nextReloadTry && grenadeStage == 0)
			{
				nextReloadTry = now + 0.6f;
				if (w.state.clips >= w.magSize || w.state.bagSize <= 0 || Reloading) wantReload = false;
				else if (!ammo.IsAim)
				{
					if (Globals.I.ReloadScheme != ReloadScheme.OldSynchronous) { try { ammo.ServerReload(); } catch (Exception e) { Log.Info("[bots] reload: " + e.Message); } }
					else buttons |= (int)UKeyCode.reload;
					wantReload = false;
				}
			}
			// objectives: hold "interaction" in the zone
			if (objectiveInteract && mode == Mode.Objective && Player.InPlacementZone) buttons = (int)UKeyCode.interaction;

			// --- out
			float outPitch = Math.Clamp(pitch + recoilPitch, -85f, 85f);
			float outYaw = yaw + recoilYaw;
			cmd.buttons = buttons;
			cmd.CheatButtons = 0;
			cmd.halfPing = 0f;
			cmd.euler = new Vector3(Mathf.Repeat(outPitch - 90f, 360f), Mathf.Repeat(outYaw, 360f), 0f);
			cmdAcc += dt * CVars.g_tickrate;
			int count = Math.Min((int)cmdAcc, 4);
			cmdAcc -= (int)cmdAcc;
			for (int i = 0; i < count; i++)
			{
				cmd.number = ++cmdNumber;
				if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") Log.Info($"[cmd] {CW.Port.GameTime.frameCount} {Nick} {cmd.number} {cmd.buttons} {cmd.euler.x:R} {cmd.euler.y:R} dt {dt:R}");   // TEMP-CMDLOG
				Player.UC.Push(cmd);
				// a key press lasts one command: the next copy releases one-shot keys so a held trigger isn't a double click
				if (i == 0) cmd.buttons &= ~(int)(UKeyCode.jump | UKeyCode.auto);
			}
			prevButtons = buttons;
		}

		int pulseKey; float pulseAt;
		int KeyPulse(UKeyCode k)
		{
			// down on one command, up on the next (GetKeyDown needs the edge)
			float now = Now;
			if (pulseKey == (int)k && now - pulseAt < 0.15f) return 0;
			if (pulseKey == (int)k && now - pulseAt < 0.4f) return 0;
			pulseKey = (int)k; pulseAt = now;
			return (int)k;
		}

		// the movement keys whose direction (by the game's own formula, BaseMoveController.Move) best matches `dir`
		int MoveKeys(Vector3 dir)
		{
			int best = 0; float bestDot = 0.5f;
			Quaternion q = Quaternion.Euler(270f, Mathf.Repeat(yaw + recoilYaw, 360f), 0f);
			for (int f = -1; f <= 1; f++)
				for (int s = -1; s <= 1; s++)
				{
					if (f == 0 && s == 0) continue;
					Vector2 v = new Vector2(s, f); v.Normalize();
					Vector3 world = q * new Vector3(-v.x, -v.y, 0f);
					world.y = 0f;
					float d = Vector3.Dot(world.normalized, dir);
					if (d > bestDot)
					{
						bestDot = d;
						best = (f > 0 ? (int)UKeyCode.up : f < 0 ? (int)UKeyCode.down : 0) | (s > 0 ? (int)UKeyCode.right : s < 0 ? (int)UKeyCode.left : 0);
					}
				}
			if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") Log.Info($"[keys] dir {dir.x:R} {dir.y:R} {dir.z:R} yaw {yaw:R} {recoilYaw:R} -> {best} {bestDot:R}");   // TEMP-CMDLOG
			return best;
		}

		int StanceKeys(bool walk, bool crouch)
		{
			int b = 0;
			var st = Player.Controller.state;
			bool holdWalk = true, holdSit = false;
			try { holdWalk = Main.UserInfo.settings.binds.holdWalk; holdSit = Main.UserInfo.settings.binds.holdSit; } catch { }
			if (holdWalk) { if (walk) b |= (int)UKeyCode.walk; }
			else if (walk != st.isWalk && (prevButtons & (int)UKeyCode.walk) == 0) b |= (int)UKeyCode.walk;
			if (holdSit) { if (crouch) b |= (int)UKeyCode.sit; }
			else if (crouch != st.isSeat && (prevButtons & (int)UKeyCode.sit) == 0 && st.sitTime <= 0f) b |= (int)UKeyCode.sit;
			return b;
		}

		int GrenadeKeys(float now)
		{
			float err = Math.Abs(Mathf.DeltaAngle(yaw, grenadeYaw)) + Math.Abs(pitch - grenadePitch);
			switch (grenadeStage)
			{
				case 1:   // aiming the lob
					if (err < 2.5f) { grenadeStage = 2; grenadeStageAt = now; }
					else if (now - grenadeStageAt > 2f) grenadeStage = 0;
					return 0;
				case 2:   // pin out (hold)
					if (now - grenadeStageAt > 0.3f) { grenadeStage = 3; grenadeStageAt = now; return 0; }
					return (int)UKeyCode.grenade;
				case 3:   // released: keep the aim while the arm throws (launch after ~0.85 s)
					if (now - grenadeStageAt > 1.1f) grenadeStage = 0;
					return 0;
			}
			return 0;
		}

		// ------------------------------------------------------------------ trigger discipline
		bool ReadyToShoot(float now) => target != null && target.Visible && now - target.AcquiredAt >= Skill.ReactionTime;

		// --cw-bot-debug: why ticks with a visible enemy ended without a shot (BotManager logs the totals every 10 s)
		internal enum NoFire { Fired, NotEngage, Reaction, Reloading, Empty, AimOff, Spread, Sliding, Teammate, Count }
		internal static readonly long[] NoFireTicks = new long[(int)NoFire.Count];
		internal static readonly long[] NoFireModeTicks = new long[8];   // NotEngage, by mode
		internal static long LongStalls; float stallSince = -1f; NoFire lastNoFire;
		internal static readonly long[] StallReason = new long[(int)NoFire.Count];
		void CountFire(float now, NoFire why)
		{
			NoFireTicks[(int)why]++;
			if (why == NoFire.Fired) { stallSince = -1f; return; }
			lastNoFire = why;
			if (stallSince < 0f) stallSince = now;
			else if (now - stallSince > 1f) { LongStalls++; StallReason[(int)why]++; stallSince = now; }   // one per second of stall
		}

		bool WantFire(float now, float dist)
		{
			bool r = WantFireWhy(now, dist, out var why);
			if (target != null && target.Visible) CountFire(now, why);
			return r;
		}
		bool WantFireWhy(float now, float dist, out NoFire why)
		{
			why = NoFire.Reaction;
			if (!ReadyToShoot(now)) return false;
			why = NoFire.Reloading; if (Reloading) return false;
			var w = Weapon;
			why = NoFire.Empty;
			if (w == null || w.state.clips <= 0) return false;
			Vector3 eye = Eye;
			Vector3 ap = AimPoint(target, out float radius);
			Vector3 to = ap - eye;
			float d = Math.Max(to.magnitude, 0.5f);
			// where the barrel points vs where he is
			Vector3 view = ViewDir(yaw + recoilYaw, pitch + recoilPitch);
			float off = (float)Math.Acos(Math.Clamp(Vector3.Dot(view, to / d), -1f, 1f)) * Mathf.Rad2Deg;
			float partDeg = (float)Math.Atan(radius / d) * Mathf.Rad2Deg;
			float tolerance = partDeg * (1.6f + (1f - Skill.FireDiscipline) * 4f) + 0.4f;
			why = NoFire.AimOff; if (off > tolerance) return false;
			// spread: wait for it to settle (the crosshair "reset") unless he's close or I've waited long enough
			float spread = 0f;
			try { spread = w.CurrentAccuracy; } catch { }
			float allowed = partDeg * (5.5f - 4f * Skill.FireDiscipline) + (dist < 8f ? 6f : 0f);
			why = NoFire.Spread; if (spread > allowed && now - lastShotAt < 0.25f + 0.35f * Skill.FireDiscipline) return false;
			// counter-strafe: at range, don't shoot while still sliding
			why = NoFire.Sliding; if (mode == Mode.Engage && dist > 10f && Player.Controller.isMoving && engageStand && !closingIn && now - lastShotAt > 0.1f) return false;
			// don't shoot through a teammate
			why = NoFire.Teammate; if (Main.IsTeamGame && TeammateInLine(eye, to / d, d)) return false;
			why = NoFire.Fired;
			lastShotAt = now;
			return true;
		}
		float lastShotAt = -99f;

		bool TeammateInLine(Vector3 eye, Vector3 dir, float range)
		{
			foreach (var o in Peer.ServerGame.ServerNetPlayers)
			{
				if (o == Player || !o.IsAlive || o.IsSpectactor || IsEnemy(o)) continue;
				Vector3 rel = o.Position - eye;
				float along = Vector3.Dot(rel, dir);
				if (along < 0f || along > range) continue;
				Vector3 perp = rel - dir * along;
				perp.y = Math.Max(0f, Math.Abs(perp.y) - 0.8f);   // the body is a vertical capsule
				if (perp.magnitude < 0.6f) return true;
			}
			return false;
		}

		Vector3 AvoidTeammates(Vector3 dir)
		{
			if (dir.sqrMagnitude < 0.01f) return dir;
			Vector3 me = Player.Position;
			foreach (var o in Peer.ServerGame.ServerNetPlayers)
			{
				if (o == Player || !o.IsAlive || o.IsSpectactor) continue;
				Vector3 rel = Flat(o.Position - me);
				float d = rel.magnitude;
				if (d > 1.6f || d < 0.01f) continue;
				if (Vector3.Dot(rel / d, dir) > 0.5f)
					return (dir + new Vector3(-rel.z, 0f, rel.x).normalized * 0.8f).normalized;
			}
			return dir;
		}
	}
}
