# BOTS.md: server-side bots

How the remaster's bots work, where the code is, how to run and debug them, and what is still open. Code:
`CW_Godot/src/Port/Bots/` (~2,350 lines, namespace `CW.Bots`), ported line for line to the Rust match server in
`MatchServerRs/crates/cw-game/src/bots/` + `crates/cw-bots` (the server `MatchServerRs/run.sh` runs; any change goes into both).
`--cw-bot-seed N` seeds BotManager's and BotSkill's generators (N, N + 1) in both, for comparing runs.
Server setup for operators: `MatchServerRs/README.md` (Bots).
Dated record of the work: `HISTORY.md`, entry "2026-12-01 Server-side bots".

Goal (user's words): realistic, intelligent bots on the remastered server side; behave like CS:GO bots, but smarter.

## 1. Design in one paragraph

A bot is an ordinary `ServerNetPlayer` with no client behind it. Each server tick, its brain produces the same
`PlayerCmd` a game client sends (buttons + view angles) and pushes it into the player's command queue (`UC`). The server
then runs that player exactly as it runs a human: movement, collision, weapon spread and recoil, reload times, damage,
hit boxes, scoring and network replication are all the game's own code. Clients can't tell a bot from a human except by
its name (`BOT <callsign>`). The brain only knows what a player could know: no wallhacks, no reading other players'
positions except through sight, sound, being hit, or a teammate's callout.

## 2. Files

| File | What |
|---|---|
| `BotSettings.cs` | Command-line settings (`--cw-bot-*`) and `BotSkill`: the per-difficulty numbers plus a per-bot personality roll |
| `BotManager.cs` | Static. Ticks all bots, keeps the quota, adds/removes bots, receives game events (shots, damage, kills), shared knowledge (hot spots, callouts, position history), team radio, admin commands, cost/status logging |
| `BotNav.cs` | Navmesh baked at run time from the level's collision, jump links between mesh islands, path/closest-point queries, debug dump |
| `BotBrain.cs` | One bot: life cycle (team, loadout, spawn), perception, memory of enemies, hearing, damage, deaths seen, grenades on the ground |
| `BotBrain.Decide.cs` | What to do: modes, target choice, chase/hold, investigate, roam, objectives (Tactical Conquest, Target Designation), cover, grenade throws, fight movement plan |
| `BotBrain.Motor.cs` | How to do it: view-angle maths, aim model, path following, stuck recovery, movement keys, stance, trigger discipline, reload/weapon switching, building and pushing the `PlayerCmd` |

Related tools and scripts: `MatchServerRs/local_bots.sh` (play locally), `_tools/plot_botnav.py` (navmesh/trail picture).

## 3. Life cycle

1. **Join.** `BotManager.MaintainQuota` (once a second) calls `AddBot` → `BaseServerGame.SpawnBotPlayer()` (like
   `AddPlayer` but no profile load; virtual network player, `IsBot = true`) → `ServerNetPlayer.InitBot(nick, level, kit)`:
   fills `UserInfo`/`playerInfo` without a profile (user id `IDUtil.BotID` = -999, nick `BOT <name>`, random level by
   difficulty, empty camouflage set, fresh `userStats`), marks loading 100, moves the player into the match.
   `UserInfo.ProfileLoaded` stays false, so a bot never saves.
2. **Team.** On its first tick the bot picks the smaller team (random on a tie; team 0 in free-for-all) through the
   game's `ChooseTeamFromClientBase`.
3. **Loadout.** A role is rolled once per bot: rifler (most), SMG, sniper (more likely at hard/expert), shotgun,
   machine gunner. The weapon catalogue is read from `Globals.I.weapons` (visible, non-social weapons, by
   `weaponUseType`/`weaponNature`); a random primary of the role and a pistol are set with `SetBotLoadout` (no unlock
   checks: bots own nothing).
4. **Spawn.** 0.8–2.5 s after death (a human's death-screen pause) the bot calls the game's own `BaseServerSpawn`. In
   Tactical Conquest it spawns at the friendly point nearest the fight. Round modes spawn everyone at round start.
5. **Leave.** Every kick/disconnect path of `ServerNetPlayer` routes a bot to `BotRemove`. This matters: the human paths
   call `eNetwork.CloseConnection` on the player's network identity, and for a *virtual* player (the bot's, and also the
   listen host's own) that call shuts the whole server down.

## 4. Quota

- `fill` mode (default): humans + bots = quota. `normal` mode: always `quota` bots.
- `join after player` (default on): no bots while no human is in (humans counted in both the loading and the playing
  lists).
- Bots never exceed `MaxPlayers - humans`; one bot joins or leaves per second, preferring to remove a dead one.
- A human joining a full server: `Peer.CheckConnectionAndSendReason` asks `BotManager.MakeRoomForHuman()` first, so a bot
  gives up its slot instead of the human being refused.

## 5. Perception (every 0.1 s, `BotBrain.Perceive`)

**Sight.** For each enemy:
- in range (220 m, 70 m at night) and in the field of view (cosine > 0.62, about 100° wide; anything within 4 m counts
  as seen);
- line of sight on the level layers (`PhysicsUtility.level_layers`, the layers bullets stop on) to his head, chest and
  legs (three rays). Bushes and other non-colliding foliage don't hide anyone (a known limit);
- **noticing takes time.** A `Spot` value fills toward 1 at `1 / SpotTime`, scaled by:

  | factor | effect |
  |---|---|
  | distance | ×(30 m / distance), clamped 0.2–3 |
  | position in view | centre fastest, edge slower |
  | his movement | running ×1.6, walking ×1.2, still ×0.85, crouched and still ×0.6 |
  | muzzle flash | he shot or threatened me recently: ×3 |
  | re-acquire | seen in the last 2.5 s: ×6 |
  | night | ×0.6 |
  | how much of him shows | ×(0.5 + visible fraction) |

  When `Spot` reaches 1 the enemy is *acquired* (logged as "spotted"), and `AcquiredAt` starts the reaction-time clock.

**Hearing.**
- Gunshots: `ServerAmmunitions.SingleAttack` → `BotManager.OnShot`. Radius is the weapon's `HearRadius` (at least 25 m,
  else 70 m), ×0.35 with a silencer, × the bot's `HearingRange`. The heard position gets an error of about 10 % of the
  distance. A shot aimed within ~10° of the bot counts as being shot at.
- Footsteps: an enemy running (not walking or crouching) within 16 m × `HearingRange` is heard through walls, with ~12 %
  position error.
- A teammate's gunfire within 40 m makes a "noise" worth investigating (trading).

**Damage.** `ServerNetPlayer.PlayerHit` → `BotManager.OnDamaged`. The victim bot learns the attacker's direction
(position with error, like a damage indicator) and turns toward it.

**Deaths.** `ServerNetPlayer.Kill` → `BotManager.OnKilled`.
- A teammate's death within 45 m: the killer is assumed near there; the bot goes to trade.
- Its own kill: occasional "kill confirmed" radio.

**Team callouts.** When a bot acquires an enemy it reports him (`BotManager.Report`). Teammate bots receive the
position 0.8 s later (someone has to say it) if it is newer than what they know. Humans' radio isn't parsed.

**Grenades.** A live grenade entity within 9 m that the bot can see, or within 4 m (heard bouncing), triggers a dodge.

**Memory.** Per enemy, a `Contact` record: last known position, when last seen, when anything was last learnt, whether
the spot was already searched, when he threatened the bot. Contacts older than 12 s are ignored. Shared knowledge in
`BotManager`:
- **hot spots**: where shots, hits and deaths happened, decaying over ~90 s. This is the map's flow, learnt during the
  match;
- **callouts**;
- **position history**: a 48-sample ring per player, used for the aim lag and for velocity.

## 6. Decisions (every 0.2 s, `BotBrain.Decide`)

Priority order:

0. **Dodge**: a grenade nearby → run 8 m away from it.
1. **Engage**: the best visible, acquired enemy. Scoring: closer, aiming at me, recently shot at me, wounded, current
   target (stickiness). Switching targets costs half a reaction time.
   - Outnumbered and hurt, badly hurt at range, or reloading at range → **Cover**: a reachable walkable spot within
     ~10 m that the threat's eye can't see at chest/head height, preferring close spots that don't move toward him.
     Radio "cover me / need help", reload there, watch his direction.
   - Otherwise plan fight movement (see §7).
2. **Quiet-moment housekeeping**: reload below 45 % of the magazine when no enemy was seen for 1.5 s; switch back from
   the pistol.
3. **Cover / Hold continue** while their condition lasts.
4. **A known enemy** (seen or heard in the last 12 s, not yet searched):
   - grenade him if he just hid behind cover 8–32 m away (see below);
   - by personality, **Hold** the angle he will come from (crouch chosen once, look at his last spot, 1.5–4.5 s) or
     **Seek** him (path to his last spot, pre-aim it at head height, shift-walk the last 18 m at higher skill);
   - reaching his last spot, or the end of a path that stops short of it → mark it searched and move on.

   In objective modes, enemies far away (more than 18–43 m by aggression) don't pull the bot off the objective.
5. **Investigate** a recent noise (a shot, a teammate's death).
6. **Objective**, else **Roam**:
   - **Tactical Conquest**: one role per life, attacker or defender (by aggression). Attackers go to the nearest
     capturable point (neutral preferred, helping a capture in progress), spreading over points beyond what each needs
     (`playersNeeded`). Defenders hold a friendly point, rushing one under attack. In the zone (the point's trigger
     collider box) each bot takes its own walkable spot and watches the nearest non-friendly point. The choice sticks
     for 15–30 s or until the point changes hands.
   - **Target Designation**: the planting team goes to the placement and holds "interaction" inside the zone; the other
     team does the same to defuse once it's placed. Otherwise both guard the site from a spot 6–14 m away, watching it.
   - **Roam**: to the best of the hot spots (weighted by aggression), random walkable spots from the navmesh, and enemy
     spawn points. It prefers a lane no teammate bot is already heading to, re-picks after 25 s or on arrival.

**Grenade throws** (`TryGrenade`, `GrenadeAngles`).
- When: the enemy hid 1.2–6 s ago, 8–32 m away, isn't visible from here, and no teammate is within 7 m of the spot.
- The throw is solved as a ballistic lob: the game launches grenades at 20 m/s × `throwPowerMult` along the view, with
  gravity 9.81 and a 3 s fuse. A flight under 2.6 s is required and the first part of the arc must be clear.
- The bot aims, holds the grenade key 0.3 s, releases, and keeps the aim while the arm throws.

## 7. Aim, trigger and movement (every server tick, `BotBrain.Motor`)

**View angles.** The game's view is `euler = (pitch - 90, yaw, 0)`, and a shot leaves along
`Quaternion.Euler(euler.x + 90, euler.y, 0) * forward` (`ServerAmmunitions.SingleAttack`). `DirToAngles` inverts it; its
sign convention is solved once at start-up against the game's own quaternion maths (logged "view convention N, residual
0"). Movement keys are chosen the same way: `MoveKeys` evaluates the game's own formula from
`BaseMoveController.Move` for all 8 key combinations and picks the closest to the wanted direction. Bots can therefore
strafe while looking elsewhere.

**Aim model.**
- *Target point*: the enemy's head (`HeadshotBias`, if the head is visible) or chest, taken from where he was
  `PerceptionLag` ago (eye–hand latency, so strafing targets are tracked late).
- *Error*: a drifting offset, re-rolled every 0.25–0.55 s and blended in smoothly. It starts at `AimError` and decays
  toward `AimErrorFloor` over ~0.7 s of tracking. It grows with the target's speed across the view and ×1.35 while the
  bot moves.
- *Hands*: a critically damped spring toward the target (ω = `AimStiffness`/4), with angular speed capped at
  `TurnSpeed`. Flicks overshoot nothing and settle like a mouse hand. Idle looking is lazier.
- *Before reacting*: the hands don't move toward a newly noticed enemy until 55 % of `ReactionTime` has passed; the
  trigger waits the full `ReactionTime`.
- *Recoil*: the server models recoil as spread, not view kick. Each shot (detected by the magazine going down) adds a
  simulated upward kick (0.35 + 1.3 × weapon recoil, less when aiming down sights or crouched), pulled back down at a
  rate set by `RecoilControl`. Easy bots' sprays climb; expert bots' don't.

**Looking around** (no target).
- Default is crosshair placement: head height along the path, a few metres ahead.
- Glances at known threats or hot spots, more often with higher `CheckCorners`.
- Pre-aims the last known position when seeking or holding.

**Trigger discipline** (`WantFire`). The bot shoots only when all of these hold:
- the reaction time has passed, the barrel is within a tolerance of the aim point (tighter with `FireDiscipline`), and
  there is ammo;
- the weapon's current spread (`BaseWeapon.CurrentAccuracy`, the server's own value) is small enough relative to the
  target's angular size, or the bot has waited long enough. This makes taps and bursts at range and sprays up close;
- the bot isn't still sliding when it decided to stand and shoot (counter-strafe);
- no teammate is in the line of fire.

Semi-automatic weapons are clicked at a human rate (0.11–0.2 s, or the bolt time). Automatic weapons are switched to
full-auto, and bursts come from the trigger itself.

**Fight movement.** Decided every 0.35–0.8 s (sticky, never per tick):
- stand still to shoot (probability `CounterStrafe`) beyond 7 m, otherwise strafe side to side (`StrafeInFight`, always
  under 8 m), flipping direction when the side isn't walkable or is blocked;
- close in when far beyond the weapon's ideal range (shotgun 6 m, SMG/pistol 12, rifle 18, MG 22, sniper 40) if
  aggressive;
- crouch for long sprays beyond 22 m, decided every 1.5–3 s;
- aim down sights with snipers always, with rifles and MGs beyond 16 m when standing, with anything beyond 30 m.

**Ammo and weapons.**
- Empty in a fight: pistol if the enemy is within 18 m, else reload (radio "empty").
- Knife when both guns are dry and the enemy is within 2.2 m.
- Reload goes through the same path as the client's `ServerReload` RPC under the game's async reload scheme (the
  reload key under the old synchronous one).

**Stance.** Walk and crouch follow the server's hold/toggle bindings (`UserBinds.holdWalk/holdSit`): held keys, or one
press per change.

**Commands.** The brain runs once per server fixed update and pushes `dt × tickrate` commands, at most 4. That matches
what `ServerCmdCollector`'s real-time `Balancer` pops, so the bot runs at exactly the server tick rate. One-shot keys
(jump, fire-mode) are released after the first copy so a held button isn't read as a double press.

## 8. Navigation (`BotNav`)

**Bake** (once per level, ~2 s after it loads).
- `NavigationServer3D.ParseSourceGeometryData` over `UnityRuntime.WorldRoot`, static colliders only, collision mask
  `PhysicsUtility.physics_layers` (what a player capsule collides with). This runs on the main thread.
- `BakeFromSourceGeometryDataAsync` then bakes on a worker thread.
- Agent: radius 0.4, height 1.74, climb 0.45, slope 46°. The cell size is 0.2–0.5 m, so the grid stays ≤ ~2,500 cells a
  side.
- Measured: bay7 1,591 polygons in 0.15 s; interchange 21,332 polygons in 3.8 s.
- Game positions are Godot-space vectors (PhysicsBridge passes them through unchanged), so no conversion is needed.

**Roam spots.** Polygon centres of polygons ≥ 2 m², thinned to one per 8 × 4 × 8 m cell (bay7 279, interchange 1,284).

**Jump links.**
- Recast can't model jumping, so curbs, low walls and fences a player hops (step 0.35 m + jump 0.8 m) split the mesh
  into islands (interchange: 277).
- After the bake, border edges of different islands within 1.4 m horizontally, ≤ 1.05 m up and ≤ 3.2 m down, with clear
  chest/head rays and standing room, are joined by navigation links: one per island pair per 3 m patch (interchange 553
  links in 0.5 s). Links over 1.05 m down are one-way.
- Bots jump when the next waypoint is 0.3 m above their feet and within 1.6 m.
- A bot that gets stuck at a link switches off every link within 2.5 m for all bots (`DisableLinksNear`): the map
  learns which hops don't really work.

**Path following.** The path is recomputed every 1 s while seeking/fighting and every 3 s otherwise. Waypoints are
reached within 0.8 m.

**Short paths.** If a path ends more than 2.5 m short of the goal (the goal is off the mesh), the bot walks the last
≤ 25 m straight at it for up to 5 s, hopping low obstacles. After that it counts as arrived.

**Stuck recovery** (checked every 0.25 s):
- after 0.5 s without progress, jump;
- after 1.25 s, sidestep and repath;
- after 3 s, give up the goal: a search counts as done, objectives pick another spot, then another point.

**Fallback.** Without a navmesh (still baking, or a level with no static collision), bots steer straight at the goal
and slide along walls with probe rays.

**Avoidance.** Bots step around any player within 1.6 m ahead.

## 9. Difficulty (`BotSkill`)

| | easy | normal | hard | expert |
|---|---|---|---|---|
| Reaction time (s) | 0.55 | 0.38 | 0.27 | 0.20 |
| Spot time at 30 m (s) | 0.9 | 0.6 | 0.4 | 0.28 |
| Perception lag (s) | 0.20 | 0.15 | 0.11 | 0.08 |
| Turn speed (°/s) | 220 | 330 | 480 | 650 |
| Aim stiffness | 30 | 45 | 65 | 85 |
| Aim error → floor (°) | 7 → 1.6 | 4.5 → 0.9 | 2.8 → 0.5 | 1.8 → 0.3 |
| Headshot bias | 0.05 | 0.2 | 0.45 | 0.65 |
| Fire discipline | 0.1 | 0.4 | 0.7 | 0.9 |
| Recoil control | 0.2 | 0.5 | 0.75 | 0.9 |
| Counter-strafe | 0.2 | 0.55 | 0.85 | 0.95 |
| Strafe in fight | 0.1 | 0.35 | 0.65 | 0.8 |
| Aggression | 0.35 | 0.5 | 0.6 | 0.65 |
| Teamwork | 0.3 | 0.6 | 0.85 | 1.0 |
| Hearing range | 0.8 | 1.0 | 1.1 | 1.2 |
| Check corners | 0.1 | 0.4 | 0.75 | 0.95 |

Per bot, reaction, spot time, lag, turn speed and aim error vary ±15 %, and aggression varies most (personality).
`mixed` rolls easy 20 %, normal 35 %, hard 30 %, expert 15 %. Bot levels shown to players: easy 3–14, normal 12–29, hard
25–44, expert 40–59.

## 10. Settings and commands

**Command line.** These are the game's switches; `MatchServerRs/run.sh` builds them from `match.env`.

| switch | match.env | default |
|---|---|---|
| `--cw-bot-quota N` | `BOTS` | 0 (no bots) |
| `--cw-bot-quota-mode fill\|normal` | `BOT_QUOTA_MODE` | fill |
| `--cw-bot-difficulty easy\|normal\|hard\|expert\|mixed` (or 0–3, -1) | `BOT_DIFFICULTY` | normal |
| `--cw-bot-join-after-player 0\|1` | `BOT_JOIN_AFTER_PLAYER` | 1 |
| `--cw-bot-chatter 0\|1` | `BOT_CHATTER` | 1 |
| `--cw-bot-debug 1` | `BOT_DEBUG` | off |
| (`--ip`, the address listed to players) | `PUBLIC_IP` | first non-loopback IPv4 |

**Admin console** (Admin permission, typed in a client's console): `bot_add [difficulty]`, `bot_remove [all]`,
`bot_quota N`, `bot_difficulty D`, `bot_mode fill|normal`, `bot_join_after_player 0|1`, `bot_status`.
- The client forwards the line through `AdminCommandFromClient`, and the reply comes back as `InfoFromServer`.
- `bot_add`/`bot_remove` also raise/lower the quota so the quota keeper doesn't undo them.
- No command name contains "kick": the game's admin handler treats any command containing "kick" as a player kick.

**Radio.** Team modes only, throttled per team (one line per 3–6 s). Lines used: contact, empty, kill confirmed, cover
me / need help, grenade.

## 11. Game-code changes (all for bots)

The game code is the original's and is changed only where documented; these are the bot changes.

| File | Change |
|---|---|
| `ServerNetPlayer.cs` | `IsBot`, `Bot`; `InitBot`, `SetBotLoadout`, `BotRemove`; every kick/disconnect path routes bots to `BotRemove`; anti-cheat keepalive skipped for bots; `PlayerHit` → `OnDamaged`, `Kill` → `OnKilled` hooks |
| `BaseServerGame.cs` | `SpawnBotPlayer`; `HumanPlayerCount` (experience and tasks need enough **human** players, so bots can't be farmed); bots skipped by the idle/ping/flood/team-kill kick checks and the mastery save; `ServerEntities` getter; `BotManager.Tick` before the players' tick |
| `eNetworkView.cs` | no loopback send/receive loops for a bot's views (nothing reads them; packets would pile up) |
| `ServerAmmunitions.cs` | shot hook (`OnShot`) |
| `ServerTacticalConquestGame.cs` | `TacticalPoints` getter |
| `Peer.cs` | a bot makes room when a human joins a full server |
| `BaseRpcNetPlayer.cs` | `bot_*` admin commands |
| `CVars.cs` | `bot_*` console forwarders (client side) |

Bugs found while building it:
- **Kill crash.** A bot's `UserInfo.userStats.weaponKills` is empty without a profile, and the kill path indexes it
  (IndexOutOfRange on every bot kill). `InitBot` now fills it.
- **Stuck reload flag.** `AmmoState.ServerReloadStart` is set by `ServerReload` even when no reload gets scheduled
  (empty reserve) and then stays set. The bots' "reloading" test uses the pending reload steps instead, and clears the
  stale flag.

## 12. Playing locally, testing, debugging

**Play.** `MatchServerRs/local_bots.sh [map] [mode] [bots] [difficulty]`, for example
`./local_bots.sh interchange TeamElimination 8 hard`.
- It starts MasterServerRs on 127.0.0.1:18090 (create the account in the launcher with "start fresh"; data in
  `MatchServerRs/local/`) and a
  match server on UDP 27015 with `PUBLIC_IP=127.0.0.1`.
- It adds a "Local (bots)" server to the launcher (`user://launcher.json`; the other entries are left alone).
- In the game: pick "Local (bots)", log in (or start fresh), join `CW_Server`.
- `DEBUG=1 ./local_bots.sh ...` turns on the frame timing (`[cw-fps]`) and the bot logs.
- Modes: `Deathmatch` (free-for-all), `TeamElimination` (team deathmatch: teams, respawns, no rounds),
  `TargetDesignation`, `TacticalConquest`.
- Maps per mode: the bot debug log prints the list (e.g. interchange has all three team modes; bay7 has Deathmatch
  only). A match server started with a map the data doesn't have, or a mode the map lacks, refuses to start (exit code
  1) and prints the valid choices (`src/Port/Runtime/ServerArgsCheck.cs`). TeamElimination maps: interchange,
  old_sawmill, develop, evac, lighthouse, old_sawmill2, evac2, site, terminal2, carpound, base.
- Joining always takes the map and mode from the server itself (`Peer.GetHostDataFromServer`), not from the server
  list, so a stale list entry (a server restarted on the same address with another map) can't load the wrong map; the
  mismatch is logged as `[join] the server list said ...`.

**Debug output** (`--cw-bot-debug 1`):
- decisions (`X: Roam -> Seek`, `spotted`, `searched`, `stuck`, objective choices);
- a status line per bot every 10 s (`[bots] status BOT X [normal bear] Engage hp 100 at (...) k/d 3/1 hits 12/40 ammo
  20/120 path 14 nav y`);
- Tactical Conquest point states;
- cost per tick (`[bots] 6 bots cost 1.2 ms/tick avg, ... max`). This line is also printed without debug when the bots
  get expensive (> 2 ms average or > 15 ms max).

**Navmesh picture.** Set `CW_BOT_NAVDUMP=<file.json>` on the server (with debug on): the mesh, the jump links and the
bots' trails are written every 10 s. Then run `python3 _tools/plot_botnav.py <file.json> out.png [--zoom x0,z0,x1,z1]`
(needs Pillow).

**Test harness.** The scripts used during development live in the session scratchpad, not in the repo; they follow
`_tools/mp_fight.sh`:
- LegacyBackend + a dedicated server under Xvfb with `--cw-bot-join-after-player 0` (bots-only matches);
- a scripted client (`--cw-game-args "--connect ..."`, clicks, `--cw-aim`, `--cw-shot`);
- render only the last seconds: software GL under Xvfb is about 1 fps and slows the scripted clicks;
- isolate test clients with their own `XDG_DATA_HOME` (they overwrite the real `playerprefs.cfg` otherwise).

**Stopping servers from a shell.** `pkill -f <pattern>` also matches the calling shell's own command line and kills it.
Use `kill $(pgrep -f "[p]attern")`.

## 13. What was verified

All runs against LegacyBackend, dedicated server, no exceptions from bot code unless noted.
- **bay7, Deathmatch, 6 bots**: join, loadouts, spawning, spotting, fights, kills (after the `weaponKills` fix).
- **interchange, Team Elimination, 8 bots**: 4v4 balance, fights, team behaviour.
- **interchange, Tactical Conquest**: bots reach and hold the capture zone, attack/defend roles. Capture never
  progresses (§14).
- **Real client**: a scripted client joined; bots filled to quota − 1; the client saw them and their kill feed
  (screenshots).
- **The user played**: first join failed because the server listed the Docker address (fixed with `PUBLIC_IP`); then
  rubberbanding (§14).

## 14. Open items

1. **Rubberbanding / "high packet loss" while playing locally.** Transport causes fixed 2026-12-01 (HISTORY.md
   "Local ping / high packet loss"): local rtt ~43 → ~12 ms, 10 updates/s, ENet throttle off. To confirm in a real
   session (`--cw-debug` client: `[net-stat]` lines). Earlier notes:
   - Measured on bay7 with the user and 6 bots: server frame 7 ms idle → ~35 ms average with ~100 ms spikes.
   - Bots are ~1.2 ms/tick of that, plus 20–30 ms spikes that were traced to `SpawnPoints()` rescanning every object
     every 30 s per bot. It now scans once per map; built, **not yet re-tested**.
   - The rest is the game's own per-player server work: the dedicated server animates every player for hit boxes and
     serializes full state. If it persists, profile that.
   - The user's browser was using ~4 cores at the time.
   - The client shows the icon on gaps in the server's update sequence numbers or on a prediction drop
     (`ClientNetPlayer`).
2. **Target Designation with bots: untested.** Its zones use `Physics.OverlapSphere`, so they should work.
3. **Bots fighting a human: not yet confirmed in a log.** The scripted client spawned in a corner and was never found in
   its 16 s.
4. **Tactical Conquest capture works for nobody.** The port never dispatches Unity's `OnTriggerEnter/Exit`, and
   `TacticalPoint` counts players only through them. This is engine work in `src/Port/Physics` (the top item in
   HISTORY.md's port-gap list), not bot work.
5. **More server cores**: done (2026-12-01), see "Server on 4 cores" below.
6. **Foliage**: bushes don't block sight (they have no collision).
7. **Not committed.** The user's launcher default was switched to "Local (bots)"; the original is saved as
   `launcher.json.before-bots`.

## Server on 4 cores (2026-12-01)

Measured with a bots-only match (interchange, Team Elimination, 10–12 bots, `--cw-bot-join-after-player 0`), per-thread
CPU from `/proc`.

| | before | after |
|---|---|---|
| server frame | uncapped, 24–38 ms (main thread 100 % busy) | 20 fps like the original (50 ms), main thread ~20 ms busy |
| bots on the main thread | 4–5 ms/tick, spikes 60–390 ms | 0.8–2 ms/tick, spikes ~15–45 ms |
| where the work runs | main thread + 3 job threads (animation) | main 47 %, job threads 12–14 % each, `CW Bot Nav` 9–10 % (of one core) |

What changed:
- **Paths on their own thread** (`BotNav.PathAsync`, thread `CW Bot Nav`): Godot's `MapGetPath` took 4–15 ms per query,
  ~25 a second. A bot keeps its current path until the new one arrives (waits 6–40 ms); an answer for a goal that changed
  meanwhile is dropped and asked again.
- **Closest point on the navmesh in C#** (`BotNavGrid`): Godot's `MapGetClosestPoint` tests every polygon (1–2 ms each,
  ~500 per 10 s, up to 60 ms in one cover search). A grid of the mesh's triangles answers the same in ~0.01 ms, from any
  thread. Checked against Godot on the first 100 queries of every map (logged): same distance to 5 µm; Godot also
  returned no point (0,0,0) for ~5 % of queries, which the bots used to walk towards.
- **Sight rays on the job threads** (`BotManager.PrecomputeSight`): before the bots tick, every ray their perception
  would cast this tick is cast in parallel (`PhysicsBridge.LinecastForJobs`: Jolt queries while the main thread waits,
  physics never steps then). Perception takes a precomputed answer only for bit-identical endpoints, else casts on the
  main thread as before (a few per 10 s). `CW_BOT_PARALLEL=0` turns it off.
- **Whole server** (not bot code): the Godot dedicated server runs the optimised GodotSharp (REWRITE.md stage 7), the 20 fps
  cap of the original dedicated build is applied (the port set the dedicated flag after the game's init had taken the
  client branch: uncapped), render-only work is skipped headless (camera sync, LOD, lights, terrain grass), and the GC is
  workstation/concurrent with `SustainedLowLatency` (server GC paused the whole server 0.8–2 s per young collection on the
  ~2 GB heap; workstation ~15 ms, inside the 50 ms frame).
- The cost line now breaks the bots down: `per bot-phase max: perceive / decide / motor`, paths on the nav thread
  (time, longest wait), closest-point queries, sight rays (parallel / used / cast on main).

Still on the main thread: the cover search's rays in Decide (spikes up to ~20 ms), movement probes in Motor, and the
game's own per-player work (movement and collision in FixedUpdate, ~0.5 s to instantiate a joining player).

## 15. Ideas not done

- Callouts from human players' radio as bot knowledge.
- Bots buying/choosing loadouts per map or per mode (snipers on open maps).
- Smoke/flash use; the game has frags only.
- Learning dangerous angles over many matches (hot spots persist only for the match).
- Per-bot navmesh link failure memory instead of global.
