# MatchServerRs progress log

Commands: `cargo build --release`, `cargo test --release`; stub gate: `tools/live/stub_gate.sh [outdir] [seconds]`
(real client under xvfb opengl3 vs the Rust ENet stub, LegacyBackend on loopback; needs the private archive.jsonl).
Binary: target/release/cw-match-server (`--cw-dedicated --cw-enet-stub --cw-game-args "--port=27015 ..."`).

## Phase 0 oracle (PARTIAL)
Done (CW_Godot, default off, `dotnet build` 0 errors): src/Port/Dev/Oracle.cs; `--cw-oracle-clock` (virtual 50 ms frames:
GameNet.Clock, GameTime.TicksUsec, FrameBegin delta, no PaceFrame wait); `--cw-oracle-dump <dir>` writes wire.jsonl
(GameNet Send in/out). Hooks in Net/GameNet.cs, Runtime/GameTime.cs, Runtime/CWBoot.cs.
Left: calls.jsonl, world.json, state.jsonl, http.jsonl, --cw-oracle-replay, oracle-diff tool, recording fixtures. Hooks not yet run.
NB: the working tree already had uncommitted GameNet/CWBoot/GameTime changes before this work; my edits are small additions.

## Phase 1 skeleton/clock/maths/dotnet (DONE except oracle clock gate)
cw-math (mathf, godot, vectors, random), cw-dotnet (Random, introsort, G formatting), cw-server config/clock.
Gate: golden-vector tests vs the port's real C# code (tools/dotnet-gen; fixtures/math local) pass, mutation-checked.
Not run: clock tick-count vs oracle frame times (no oracle recordings).

## Phase 2 cw-enet (PARTIAL)
crates/cw-enet (rusty_enet 0.4.1 = ENet 1.3.18; Godot server framing from real sources), cw-server/src/stub.rs.
Gate run: real client connected to the stub, GetHostDataFromClient RPC received, stayed connected 60 s, clean close.
10-minute run started (/scratchpad stub10) - result not confirmed at time of writing. No `[net-stat]` comparison vs the
Godot server and no Rust-client loopback unit test yet -> not marked done.
Client did not log "OnConnectedToServer" lines I could grep (log shows `[net] connect ... new (ENet + Jolt)` and rpc out).

## Phase 3 cw-wire + cw-net (CODE DONE, gate not run)
cw-wire: buffer, messages, network_stream.rs (ENetworkStream: update flags, half_ping, remaining_ints, UpdateType-gated
overloads, serialize_pos, strings = Encoding.Unicode bytes each sent as a char + Uri.UnescapeDataString on read, BoolToInt
with its Pop XOR quirk, ObscuredInt as plain int), serializables.rs (MoveState, PlayerInfo, PlayerCmd, EntityState,
EntityPacket, AmmoState, WeaponState, InvokerState ring, TacticalPointSync, BoolArray, cmd collector wire part,
SerializeList). cw-net: GameNet<T: Transport> (peers, views, Norm, RPC/state routing, scope, groups, CloseConnection,
disconnect-after-packets, SendStates schedule, PaceFrame, 4096 poll budget, throttle 5000/32/0); events drained one by one.
34 tests. Left: ListStream/DeserializeList (needs game objects); client-sent MsgWelcome ignored (C# flips to client
mode); decode error stops the poll (unverified); uri_unescape / (short)float wrap vs .NET; wire.jsonl tap format.

## Phase 4 MasterServer /v1 + cw-backend (CODE DONE, live gate not run)
MasterServer: hostInfo in POST /v1/servers, merged into ms/?action=list + gethosts (LegacyBackend MasterServer.Extra
hook); POST /v1/players/verify {id,hash,port} (listed caller only, FixedTimeEquals vs AuthHash); GET /v1/profiles/<id>
(official = idload text; listed community = same minus imported_from/server_clans/server_mastering/data private fields,
a deny-list); GET+POST .../mastering, POST .../save (official only, Profile.Save); GET /v1/gamedata/<adm q> from the
archive; DELETE /v1/servers/<port>. Self-test: `dotnet bin/Debug/net10.0/CWMasterServer.dll --selftest` 29/29.
cw-backend: ureq worker thread, drain()/wait() in submit order, CW_SERVER_KEY (empty = never saves). 5 tests.
Open: mastering load calls Rules "customization/player/load" (PLAN says server/load; check vs oracle http.jsonl);
mastering save is a no-op like the game API's; community deny-list should become an allow-list once OnJsonLoaded's
fields are listed; text equality vs oracle http.jsonl not checked.

## Phase 5 cw-data (CODE DONE, world.json diff vs oracle not run)
Root resolution, guid_index, converted:// paths, server scene set [build, map, server_add, map_add], hierarchy with
x-mirror at load, Box/Sphere/Capsule/Mesh/Terrain/CharacterController colliders (BuildShape sizes, PhysicsBridge faces,
SyncTransform pose), ProjectSettings (layers, tags, matrix, time, gravity), SpawnPoint/TacticalPoint/Placement/markers,
world.json writer (format in worlddump.rs). `cargo run --release -p cw-data --example maps [-- --world DIR]`.
Open: glb winding assumption (GODOT_GLTF_SWAPS_WINDING), builtin Plane mesh -> 0 triangles (the oracle's
res://assets/builtin/Plane.glb is not on disk either; confirm with oracle world.json); splash/DontDestroyOnLoad not
modelled; player rig, HitBody capsules, weapon prefabs, clips not loaded yet.

## Phase 6 cw-physics (CODE DONE, oracle gate not run)
Jolt + Godot jolt module parts (cpp/), bridge.rs = PhysicsBridge.cs CCT/raycasts/casts. tests/world.rs 12 pass (2026-12-03: the 4
failures were wrong test expectations, not port bugs: capsule cast does hit the step; low-step walk overshot the step; the
down-pass slide nets ~0.289 m/tick on a 20 deg ramp as the C# DoSweep does; a ray can't hit back faces of a
BackfaceCollision=false mesh in Godot's JoltCustomDoubleSidedShape). Left: MoveState bit-identity vs oracle state.jsonl.

## Phase 7 join flow (CODE DONE for join/load/team/chat/quit; live client gate not run)
cw-game: peer.rs (Peer), game.rs (BaseServerGame join part: slots, Add/RemovePlayer, PlayerDisconnected, Overheaded, EventMessage,
Radio, Chat, OnLateUpdate kick loop + tasks/exp buffs from GameModeInfo), lifecycle.rs (server_user pool of 16 from server_add
scene, views/scope/groups, actions queue, keepalive/anti-cheat timer, verify->profile->mastering, OnJsonLoaded /
OnCustomizationLoaded, PlayerDisconnected/Disconnect/DisconnectPlayer/SaveAndDisconnect, BaseServerSpawn, ChooseTeam, RPC
dispatch), world.rs/routines.rs (frame, coroutines). tests/join.rs: full join+load+team+chat+quit, wrong hash refused, version
mismatch refused + closed after 0.5 s. cw-server: game_server.rs = ServerInit (HostInfo from switches, MapAndModeValid), globals +
maps from /v1/gamedata, level via cw-data, ENet (+100 fallback), frame loop + PaceFrame, unlist on exit. Smoke-tested against a local
MasterServer (needs --root with CW_Godot/data/server/archive.jsonl): boots bay7, registers, 20 fps, unlists.
Decisions: every ActionLoad verifies (an empty hash / OpenConnection join is refused like a wrong hash); verify 404 = idload's
bad-result path (OpenConnectionFailed "Connection refused"), but the profile is not read on; transport errors = OnFailedRequest.
Ranked = official key (no account permission any more).
TODO(phase 9): ChooseAmmunition validation (weaponsStates), repair_info, Kill on team switch. (Aim/ServerReload and the object
spawn are done, see Phase 9.)
TODO(phase 10): spawn points (spawn_hook), match state (spawning is a no-op until RoundGoing/Alone), isInFirstTenSeconds, VIP.
TODO(phase 11): ProfileToJson + save (ActionSave always takes the not-due branch now), SaveMasteringStats, playerClass
(GetPlayerClass needs Globals.skills), skills array sized by Globals.skills, clan buffs, Admin/Suspect, spectator time stats.
TODO(phase 12): BotRemove, MakeRoomForHuman, AddBot's SpawnBotPlayer path.
Not done: the real-client gate (join, spawn, scoreboard, clean quit) and join_idle replay.

## Phase 8 movement and state (CODE DONE for movement; weapons are Phase 9)
- `cw-game/src/level_physics.rs`: PhysicsBridge.Refresh/BuildShape/SyncTransform over every enabled, active, non-CharacterController
  collider of the loaded level (triggers -> areas, names and forward kept for "wind"/"fire"/...). Rigidbody-owned map colliders are
  added as static bodies (nothing pushes them on the server). bay7 995 colliders, bridge 313.
- C# quirk kept: `Physics.Raycast` uses HitBackFaces=false, so mesh tops whose Unity winding faces down (bridge's `bridge_segment`)
  are missed by rays but not by the CharacterController (BackfaceCollision on). Same in the C# (same data, same query).
- `cw-game/src/movement.rs`: Balancer, Base/ServerCmdCollector (ClassArray semantics, per-stream-ID cursor), CWInput,
  Base/ServerMoveController (Move, RayCastGroundCheck on the controller AABB, wind, OnGrounded; the `hitInfo` never-assigned sit
  check and `hiPos == NaN` quirks kept).
- `cw-game/src/objects.rs`: SpawnPlayerObject (pool instance of the `server_player` prefab + controller), CallFixedUpdate (cmd pop,
  idle/ping kicks, UpdatePlacementInput, controller tick, zone/fall damage), Recieve (loading, cmds, playerState, anti-cheat
  trailer), Send -> BaseServerGame.Serialize -> BaseNetPlayer.Serialize, controller/AnimationsThird late updates, hitBody.Add.
  `send_states` builds the payloads first in `GameNet.due_state_views()` order (same mutation order as the C#).
- Tests: `tests/level_physics.rs` (spawn points on ground, 2 maps), `tests/movement.rs` (walk 1.89 m of 1.91 free run in 0.5 s,
  jump 0.70 m and land on bay7).
- Phase 9 filled this path in (SpeedReducer, ammo tick/input, BreakReload/AutoChangeAimMode, skills, PlayerHit/Kill). Still
  open: regen/bleeding/is_night buffs, server entities in Serialize.

## Phase 9 weapons and damage (CODE DONE for guns/knife/kills; entities, Exp and weaponsStates open)
- `enums.rs` (generated from the C# enums: Skills, Cl_Skills, PlayerClass, Weapons, WeaponNature, WeaponUseType, WeaponSpecific;
  `Weapons.self` is `self_`), `pool.rs` (Pool.cs Next/Expand/Despawn: items keep the fields OnPoolDespawn does not reset),
  `gfx.rs` (GraphicValue / Alpha: `rightClick`), `weapon.rs` (BaseWeapon/ServerWeapon: LoadTable from `Globals.I.weapons`,
  skills, Wtask mod effects, accuracy/recoil, Fire, reloads, Invoker).
- `ammo.rs`: the `server_player` pool item (`PlayerSlot`: BaseAmmunitions/ServerAmmunitions + the bones' DamageX), the `server_weapon`
  pool (16), PrepareWeapon/TakeWeapon/AfterInit/CheckBinoculars, the Invoker dispatch by method name, aim (ChangeAimMode,
  AutoChangeAimMode), Toggle/ToggleTo, Binoculars, mortar/sonar marker flow, Grenade, Knife, Reload/ServerReload/insert-clip
  reloads, BaseNetPlayer.UpdateInput/ChangeAim/UpdateFireInput (AN-94 burst)/UpdateReload/SendAdditionalReload, Fire,
  AddAttacker, SingleAttack (seeded spread, lag-compensated hit bodies + level RaycastAll, .NET introsort of the hits, armor,
  DamageX, helmet, car_bear/car_usec, hardcore broken limbs, pierce by tag), PlayerHit (assist data, PlayHit to all), Kill
  (KillFromServer, KillInfoFromServer), ParseSkill/ParseClanSkill/EnableHardCoreSkills, Stats kill counting (streak flags and
  timers, team kills, bear/usec kills + BearWins, rage/storm/pro/legendary, sonar/mortar arm streaks), Suicide (zone/fall damage).
- C# quirks kept: no mods on the dedicated server (IsModableWeapon false, StringToMods skips ids); the server's
  AfterToggleIdleOut does not restore `_cachedEquipedState`; Grenade does not reset GrenadeTimer; the level ray uses the knife's
  last direction; hits after a kill read the reset DamageX; ammo/weapon timers advance once per received command.
- Test `tests/weapons.rs` (bay7 + `_tools/lang_es/WeaponsEn.json`): two DM players, PM equipped from the pool, A aims through its
  commands and fires: 6 hits in 7 shots, reloads, B dies (KillFromServer / KillInfoFromServer), kills/deaths/weaponKills counted.
- Entities (2026-12-04): `entities.rs` was written in an earlier session but never declared in lib.rs; now wired in. Pools
  `server_grenade` / `server_marker` / `server_placement` / `server_beacon` (`EntityPool`), `serverEntities` in `ServerGame`,
  `SerializeList(serverEntities)` in `BaseServerGame.Serialize`, `CallLateUpdate` first in `OnLateUpdate`, `ClearEntities` in
  RoundStart/RoundEnd/MatchEnd, `Routine.Stop("MortarExplosionEnum")` in RoundEnd, GrenadeLaunch / OnMortarStrike /
  OnSupportFire (`ThrowPower`), Godot's 60 Hz physics ticks before the frame, `SyncAll` (diffuse areas, then
  `SyncRigidbodies`) after SendStates. Test `tests/grenades.rs`: thrown, simulated, rests on bay7's ground, explodes at 3 s.
- cw-physics FIX (2026-12-04): rigid bodies were put in broad-phase BODY_STATIC (`body_broad_phase_layer` had no RIGID case)
  and so never touched the level; Godot puts KINEMATIC/RIGID in BODY_DYNAMIC. Test `a_rigid_box_lands_on_the_floor`.
  Axis locks added (`RigidInput.locked_axes` -> Jolt `mAllowedDOFs`, as `JoltBody3D::_calculate_allowed_dofs`).
- HOOKs left: Exp/AddExpToWeapon/assist transfer/radio
  (Phase 11), Wtasks/Achievements/Contracts, BestWeaponStatistic, `UserInfo.weaponsStates[].repair_info`, VIP, Placement.StopBeacon
  (Phase 10), BotManager callbacks (Phase 12). Pool.Expand's "growing" warning is not logged.

## Phase 10 modes and match flow (logic DONE: the four modes + VIP; league matches and oracle replays open)
- `cw-game/src/modes.rs`: MainInitialize (mode spawn list, matchesTimer, `InvokeRepeating("UpdateNight", 1, 60)` with libc
  local time), OnFixedUpdate (UpdateMatch then each player's CallFixedUpdate), StopOnQuit / OnMatchesEnded / StopOnAllExit,
  MatchStart / RoundStart / RoundEnd / MatchEnd / AloneStart / RoundPreEnd and the player side (MatchStartFromServer,
  RoundStartFromServer, RoundEndFromServer, team swap at match end), Radio.
- ServerDeathMatchGame: UpdateMatch, timers, getSpawnPoint (farthest from the closest live player, `List.Sort` via cw-dotnet's
  introsort, `RandomSpawn` false), the Serialize tail (state, time left).
- routines: repeating invokes (rescheduled from the previous target, UnityRuntime.cs:384), `Owner::Game`.
- C# quirks kept: MatchStart's BalanceTeam check reads the just-cleared lists (never balances); DeathMatch's round loop calls
  RoundEnd/MatchEnd again for every later player over the points.
- Test `tests/deathmatch.rs` (bay7): join, AloneStart RPCs, SpawnFromClient -> a DM spawn point, state packets with "up"
  commands walk the player 2.5 m, the server sends state packets. Shared rig in `tests/common/mod.rs`.
- ServerTeamEliminationGame: UpdateMatch (no break after the time-out MatchEnd, as in the C#), win counts, IsWinner at
  MatchEnd, BearWins counting, getSpawnPoint (drop the half nearest enemies, then nearest teammate), Serialize tail (+ win
  counts), OnLateUpdate (defender buff cleared while there is no VIP; TEAutoBalance is false). iBearCount / iUsecCount are
  counted in OnLateUpdate (the C# re-reads `serverNetPlayers[j]` after CallLateUpdate; so does the port).
- TargetDesignation (2026-12-04, `target_designation.rs`): UpdateMatch, MainInitialize (team spawns), getSpawnPoint, AloneStart,
  MatchStart, RoundStart (winCountFix, AutoTeamBalance with .NET introsort, placement + `server_placement` entity +
  EnablePlacement + spawns), RoundPreEnd (autobalance warning, placement.Clear), RoundEnd, MatchEnd, BearWins, Serialize tail;
  `Placement` (Enable/Clear/Disable, Start/Stop/Advance, PlaceBeacon with `server_beacon` + its `diffuse` trigger, DiffuseBeacon,
  Launch countdown + TacticalExplosion), `PlacementStartEnum`, the placement `CallLateUpdate`; player side: `Placement(difuse)`
  in CallFixedUpdate, `diffuse` / `placement_N` trigger buffs, StopBeacon in Kill, isInFirstTenSeconds in ChooseTeam.
  Level data: `Level::from_world` (placement pools: findable root, item pos, PointType, trigger box). Test
  `tests/target_designation.rs` (bridge): ready after 20 s, plant, defuse, USEC wins, next round. GameModeInfo there = test values.
- Also fixed: spawn lists use active SpawnPoints only (FindObjectsOfType); base MatchEnd's ClearEntities.
- Note for tests: a player's position is the controller's capsule centre (~0.95 m above the feet); teleporting to a floor
  height puts the capsule through the floor. bridge's deck (`bridge_segment`, y 1.32) holds controllers and rigid bodies.
- TacticalConquest (2026-12-04, `tactical_conquest.rs`): UpdateMatch, MatchStart (ClearData), RoundStart/End, MatchEnd
  (AddExpForMatchEnd: IsWinner + matchExpBonus; Exp is Phase 11), BearWins (counts only), OnLateUpdate (canUpdate,
  a point per captured point every 3 s of game time), getSpawnPoint(isBear, ID) (SpawnAtBase, `Random.Range(0, n-1)`),
  getSpawnPoint(isBear) null -> the NRE logged in BaseServerSpawn(), Serialize tail (bear count first, then the points).
  `TacticalPoint` + its five states (InitTacticalPoint: active, SortTP; Start's Clear; Update after Peer.OnUpdate).
  The port never delivers OnTriggerEnter/Exit, so in the C# nobody is ever in a point; the handlers exist
  (`tactical_point_trigger_enter/exit`) for tests. Level data: `TacticalPoint.spawns`, `captureStep`.
  Test `tests/tactical_conquest.rs` (construction, 6 players): sort, home-base spawns, capture in 100 updates (one per
  2-3 frames: the strict `progressTime < time`), message, spawn at the captured point, match end at matchNeededPoints.
- VIP (2026-12-04): CanSpawnAsVIP / DespawnVIP / VIPSpawned, the RevivePlayer part (1000 health, youreVIP, viponsite,
  `--testVip` armor + the C#'s NRE: the head DamageX is read before the object exists), KillPlayer's DespawnVIP, the
  TE defender buff (15 m, every teammate with testVip). Exp of DespawnVIP / VIPMakeKill: Phase 11.
  Test `tests/vip.rs` (carpound; bay7 has no TE spawn points: `mode_objects` now prints the spawn counts per mode).
- ServerNetPlayer.CallLateUpdate buff upkeep (was a Phase 9 gap): is_night (car_night skills), regen1/2, the clan
  health buffs (0x2000000 once per life, 0x4000000 regen to 75 by ClanRole), the `g_DamageWeaponReducer` static (now
  `World.g_damage_weapon_reducer`; weapon.rs still reads the constant 1: only the Phase 11 clan buff 0x10000000 changes it),
  hardcore bleeding (Health < 10, -1 every 2 s, the kill by lastHitted / suicide), the VIP buff. `UserInfo.clan_role` read.
- TODO: league matches (ServerLeagueSystem / MatchEndLeague), the `--mode` / `--map` choice check, the oracle replays
  (`te_round`, `tc_capture`, `td_plant`, `match_end`); MatchResultData + player MatchEnd (Phase 11), BotManager.Tick (Phase 12).

## Phase 11 progression, saves, moderation (CODE DONE 2026-12-04; oracle gates not run)
- `jsonfx.rs`: JsonFx reader/writer semantics (typed arrays, int/long/decimal/double, `\uXXXX` escapes, "r" floats).
  `convert.rs`: `JSON.ReadWrite` overloads + `ArrayUtility.AdjustArray*` over it. `userinfo.rs`: the whole UserInfo /
  OverviewInfo Convert (WPAK read + `ToDict` write: stats, data, class); a missing stats/social/data/awards aborts the read
  as in the C#. Server-side `Main.UserInfo.socialID` = "" (`podgon` written `{}`). Test `tests/profile.rs` round-trips a
  recorded profile (fixtures/profile, local only). The test rig's fake profile now has the real `{stats, social, data}` shape,
  loads the weapons table and one contract per difficulty (C# indexes `easy[CurrentEasyIndex]` on every kill).
- `progress.rs`: Wtask / AchievementInfo / ContractInfo definitions + match checks; `Globals.achievement_defs`,
  `contract_defs`, `weapon_meta[].wtask/armory_block/force_enable_wtask`. Boot loads Skills/ClanSkills/Achievements/Task per
  language. `engines.rs`: WtasksEngine, AchievementsEngine, ContractsEngine, RaiseWtask/Achievement/Contract (+ the
  "got achievement" event), Top1/TopNMinus1. `ServerVars.canFarmTasksCached` / `canFarmExpCached` are World fields.
- `exp.rs`: Exp (hardcore coef, TE VIP/defender, clan leader buff, `car_health` only on a kill stack: callers pass
  `in_kill` for `Environment.StackTrace` containing "kill"), AddExpClean, level up + `car_sp`, AddExpToWeapon (mastering
  exp, MpFromServer, MasteringWeaponStats), GetKillBonus, IsAssist / AssistInvestment / TransferAssistKill, VIPMakeKill.
- `Stats.Kill` rewritten in C# order with every Exp/AddExpToWeapon (assist, VIP, long/head/kill, streak timers, rage,
  storm, pro, legendary; clan team-kill penalties); Kill(target) hardcore -2.5; Suicide -10. Grenade (mast_dest, the
  quad-kill dedup `continue`, CalcGranadeAchievements, contracts), mortar (team penalty, achievements), sonar (Exp 5,
  SonarDetect), beacon (BeaconExp place/defuse x1.5/x3, explode 20, DisarmExplode), TC capture/neutralize/match-end Exp,
  DespawnVIP enemies +20.
- `clans.rs`: AddClanBuffs / ClearClanBuffs (ChooseTeam), ClanBuffLogic with the rotating `indexBuffGiver`
  (`bearClanBuff`/`usecClanBuff` stay 0: `AddClanBuff` has no caller). Hardcore teamKills >= 5: TemporaryBan 7200 + kick.
- `matchresult.rs`: MatchResultPlayerData / MatchResultData (Convert write order), matchInfo (its getter counts wins twice:
  kept), StreaksIndexes/Array, player MatchEnd (car_expbonus2 tax, time online, contracts/achievements), MatchEndFromServer
  JSON (kd_string via `cw_dotnet::fmt::f32_custom_fixed`, .NET 7-digit custom-format rounding), OnMatchEndAppyToPlayer
  (car_night2), SaveMasteringStats (`/v1/.../mastering`, once, first human's id; fire and forget).
- ActionSave: official servers build ProfileToJson (AddDelta, XP/CR with incomeCoef, car_night) and POST `/v1/.../save`;
  OnProfileSaved (`buffs -= 512` unconditionally, as in the C#) / OnFailedRequest; community servers take the not-due
  branch (no save, totals untouched). SaveAndDisconnect spectator time + ClearPointsAtEarnExpMatch.
- Not ported (dead in the C#): WeaponStatistic (`BestWeapon` never read), hightlitedPlayers.
- `report.rs`: ReportSystem server half (SuspectFromClient with Start/SuspectCooldown, one report per reporter and type,
  SuspectStats incl. the AimbotButtonRatio bits, ClearReportList on pool despawn). SaveSuspects builds its body at MatchEnd
  but sends nothing: `suspecter/report` has no `/v1` route (the Godot server's WebArchive answers it locally, unread).
- `admin.rs`: AdminCommandFromClient: the repa >= 500 kick, moderator `ss` (CaptureScreenFromServer) / `ban` (KickByUid),
  admin kick / admin_pain (`a_grenade`, hooked into SingleAttack) / nw_info / start / stop / restart / bearwin / usecwin /
  match|round start|end / kill / server_targetframerate (`World.target_frame_rate`, the driver paces with it) /
  round pre end / match time (mutates the map's mode info) / mortar / sonar / health / armor / grenade / boots / frog /
  close; .NET Convert.ToInt32/16/Single errors as exceptions. `nw_h` (scene hierarchy) and the NetView object names in
  `nw_info` exist only in Godot (TODO(oracle)); `bot_*` is Phase 12.
- ServerWeapon.OnFire writes `weaponsStates[type].repair_info`; BrokenGunFire uses the live `g_DamageWeaponReducer`.
- ChooseAmmunitionFromClient validation (skillReq / Unlocked / durability / wtask, the unchecked `weaponsStates[secondary]`
  index); ChooseTeam alive switch: Kill(self, 123, "legs") + Stats.Kill; TC gunsmith cl_weap2/3 capture lists.
- Anti-cheat trailer / keepalive / chat flood / idle and ping kicks were already in (Phases 7-8). Test `tests/moderation.rs`.
- TODO(oracle): replays `match_end`, `kicks`, `admin`; the idsave / mastering body diff vs the Godot server; MasterServer's
  stored profile after a real match.

## Phase 12 bots + navmesh (CODE DONE 2026-12-04; navmesh gate PASSES on all 22 maps; seeded replays identical; human match open)
- cw-nav: bake + query code (2026-12-03: the obstacle test was wrong: Godot/Recast bake a walkable island inside a hollow
  collider box taller than the agent; real maps get the same).
- cw-bots: `BotSettings` (`--cw-bot-*` from `CmdLine.UserArgs`, parsed on the first BotManager tick as in the C#; the
  startup "[bots] quota" line of the skeleton is gone), `BotSkill.Make` tables, `BotNav` (Ensure: 2 s settle, bake on a
  "CW Bot Nav Bake" thread, the deferred callback = `poll` on the main thread: map/region, BotNavGrid cell 4, roam spots,
  jump links with HopClear linecasts, DisableLinksNear, Path/PathAsync/Closest (+ the 100-query grid-vs-map check)/OnMesh).
  The map syncs in each physics step of the frame (Godot: NavigationServer3D::physics_process). PathAsync answers on the next bot tick (the C#
  worker answers "a later tick" by thread timing).
- LevelPhysics.nav_colliders: the StaticBody3D inputs (non-trigger colliders not under a Rigidbody, one body each,
  `collision_layer = 1 << layer`); a convex mesh is passed as its triangles (cw-nav has no ConvexHullComputer). bay7: 30315
  verts, 1591 polygons, 279 roam spots, 358 islands, 1198 jump links.
- cw-game/src/bots: BotManager (quota fill/normal, join after player, one bot in/out per second, KickOne/KickAll,
  MakeRoomForHuman in Peer's slot check, names, tracks/PastPosition/Velocity, hotspots, callouts, radio throttle,
  OnShot/OnDamaged/OnKilled hooks, cost + `--cw-bot-debug` fire statistics lines, `bot_*` admin commands), SpawnBotPlayer,
  InitBot, SetBotLoadout, BotRemove (every disconnect path of a bot), BotBrain (perception, memory, decide incl. cover,
  grenades, TD/TC objectives, motor: aim spring, recoil, path following, stuck handling, stance with the server's default
  binds holdWalk=true/holdSit=false, fire discipline, the PlayerCmd stream at g_tickrate).
- RNG: BotBrain `System.Random(seed)` via cw-dotnet's legacy Random. BotManager/BotSkill use unseeded `new Random()` in
  the C#; Rust seeds them from the clock, or from `--cw-bot-seed N`. 2026-12-04: the Godot server has the same switch
  (BotSettings.ParseCommandLine: BotManager.Reseed(N), BotSkill.Reseed(N + 1); `dotnet build` passes; not run yet). Motor `dt` uses the wall clock as the C# does (GetTicksUsec),
  so even a seeded run is not bit-reproducible unless the clock is the oracle clock.
- Not ported: the parallel sight precompute (CW_BOT_PARALLEL: same answers as the serial casts) and BotNav.Dump
  (CW_BOT_NAVDUMP plot file). Debug lines print weapon / point-state enum names and `Vector3.ToString` F1 as the C#.
- Test `tests/bots.rs`: quota/admin/kick (no data needed) and bay7 spawn + bake + walk.
- **Navmesh gate (2026-12-04): EQUAL on all 22 maps** (`tools/oracle/navmesh_gate.sh`; carpound, interchange
  TeamElimination, bridge, terminal TargetDesignation, evac/evac2/old_sawmill/old_sawmill2 TeamElimination, the rest
  Deathmatch). The last two differences (carpound one polygon, interchange vertex ulps) came from the collider meshes:
  Godot's runtime glTF import keeps `ARRAY_FLAG_COMPRESS_ATTRIBUTES` (POSITION + NORMAL, no skin/morphs, not flat in z,
  tangents perpendicular), so `SurfaceGetArrays` gives positions quantized to 16 bits over the used vertices' AABB.
  `cw-data/src/mesh.rs` `godot_import_positions` now does the same encode/decode. Checked with world.json: every mesh
  collider's local and world triangle hash equals the oracle's on site, carpound and interchange.
- **Seeded replay gate (`tools/oracle/bots_replay.sh`, virtual clock, `--cw-bot-seed`)**: identical state.jsonl lines,
  oracle vs Rust: bay7 Deathmatch 10 bots 3111 lines; site TeamElimination 10 bots 4010 lines; interchange
  TeamElimination 10 bots 4031 lines. Fixes on the way (all to match the Godot server, not Unity):
  - `CVars.Convert` of the `setting/getGlobals` dict (cvars.rs: every `[CVar]` field; movement, damage, hardcore, radio...).
  - pooled `server_player` objects: reused, their `Animation` keeps ticking while parked (`switchActive: 0`),
    `AnimationsThird` hierarchy reset and `HitBody` history cleared on despawn, the root back at the pool's origin.
  - the CharacterController keeps `collisionFlags`, `velocity` and `_timeSinceLastJump` across a respawn
    (`MoveController::pool_keep/pool_restore`).
  - the controller's body follows `Position = v` only at the next `Move` (PhysicsBridge.SyncAll skips controllers;
    `Init` writes the body where the pooled transform is), so the first `RayCastGroundCheck` after a spawn reads the old
    bounds, as in the oracle.
  - `controller.velocity` divides by `GameTime.deltaTime`, which in the port is the frame delta even inside
    FixedUpdate (0.05 s at 20 fps), not the fixed step (`MoveInput.delta_time`). Feeds `isMoving` (footstep hearing).
  - `ShadowZone.Awake` moves its objects to layer `shadow_zones` (scene.rs `awake_layers`): the bots' `Clear` probes hit
    them on `outdoor` before.
  - the nav map syncs in the frame's physics steps (`NavigationServer3D::physics_process`), not at the bot tick.
  - `HtmlLayer.serverUtc` under the oracle clock is virtual (`--cw-oracle-utc`, both servers): respawn timing used the
    wall clock.
  - the oracle's own nondeterminism: Godot builds map and region iterations on worker threads
    (`navigation/world/*_use_async_iterations`), so which iteration a path query saw depended on wall time. Under
    `--cw-oracle-clock` BotNav.cs now turns both off (MapSetUseAsyncIterations / RegionSetUseAsyncIterations).
  - state.jsonl has a `bot` object per bot (mode, target, goal, path length/index, contacts) on both sides.
  Note: a fresh oracle run starts its match on a different frame, so each run is a different game; `REUSE_ORACLE=1`
  reruns Rust against a saved one.
- TODO(oracle): a human's 10-minute bot match (needs a client).

## Phase 13 performance and soak (tooling DONE 2026-12-04; bot-nav spikes FIXED; 5 min soaks pass; 6 h soak not run)
- `--cw-perf [secs]` (cw-server/src/perf.rs): one `[perf]` line per window: frames and fps, work avg/max (the
  `World::frame` call without the pacing sleep), the slowest frame's thread CPU time (`/proc/thread-self/schedstat`:
  tells a real spike from the thread being descheduled) and its sections (`World::frame_profile`: physics, fixed (+
  steps), poll, update, late, send, end), frames over 50 ms (window + total), VmRSS, humans + bots. With it, a fixed
  step over 100 ms logs `[perf] slow fixed step ... game ... (bots ...), slowest player ...` (`World::perf_on`).
- `tools/soak/soak.sh <backend> [secs=21600] [map=interchange] [mode=TeamElimination] [bots=12]`: runs the server with
  bots (join after player off), then PASS/FAIL on the gate: no frame over 50 ms after WARMUP (120 s), RSS growth under
  RSS_GROWTH_KIB (20 MiB), no exception/panic lines, exit 0/124/130. Live clients joining and leaving come from outside.
- Measured (this desktop, interchange, TeamElimination, 12 bots, no humans, local MasterServer on 18090, 4 runs of
  2.5-6 min): steady 20 fps, work avg 4-7 ms per frame, typical max 15-35 ms, bots' own tick ~1-1.5 ms avg; RSS
  ~360-362 MiB, flat (+8 KiB over 6 min); no exceptions. The navmesh bake (21332 polygons) takes ~3.1 s on its thread.
  For reference, `run.sh`'s note on the Godot server: ~20 ms main thread, ~2 GB heap (not re-measured side by side).
- **Spikes (fixed 2026-12-04):** 1-3 frames per minute or two took 520-740 ms of CPU. Cause: every
  `link_set_enabled` (a stuck bot's `disable_links_near`) set `NavMap::dirty`, and `sync` then rebuilt the whole
  iteration; its `build_navlink_connections` scans every region polygon's triangles for both ends of every link
  (553 links x 21332 polygons on interchange, ~50M closest-point tests). Fix in `cw-nav/src/map.rs`:
  (1) `link_set_enabled` only sets `links_dirty`; `sync` then refreshes the iteration's `link_state` snapshot and bumps
  the iteration id (connections never depended on `enabled`: queries read it from the snapshot); (2) the full link build
  takes its candidate polygons from an XZ grid (cell 2 m, each polygon listed in index order in every cell its box grown
  by the connection radius + 1 cm touches), so the picks, including ties (lowest index wins), equal the full scan's.
  Tests `map::link_sync_tests`: grid build == full scan; fast path == full rebuild (iteration, link snapshot, 64 paths).
  First sync after the interchange bake: 558 -> 109 ms (fast path only) -> under 50 ms (grid).
- Measured after the fix (interchange TE, 12 bots, WARMUP 30, 3 runs of 4-5 min, 5-6 link disables each): PASS, 0
  frames over 50 ms, worst steady frame 30-39 ms, work avg ~5.7-6.1 ms, RSS flat. The one frame over 50 ms left is at
  boot (65 ms, inside the warm-up): the bake callback building the jump links (37 ms) plus the first bot joins.
- Not done: the `perf` profile (the one taken had no symbols: the binary was rebuilt during the run), rayon for hitbox
  poses / sight rays (no need seen: work avg is ~10 % of the frame), the 6 h soak with live clients, a side-by-side
  per-frame CPU number for the Godot server with the same setup.

## Phase 13b fixes over the C# server + optimisations (2026-12-04)
Behaviour fixes, made in both servers so the replay gate keeps comparing them (C# in CW_Godot, Rust here):
- Bots follow their navmesh path (`PathDirection`: the final bare `else` replaced the path's waypoint with the goal;
  now only when there is no path). Bots play differently from before.
- `Time.deltaTime` inside FixedUpdate is the fixed step (Unity), not the frame delta (clock.rs `delta_time()`,
  GameTime.cs). `controller.velocity` / `isMoving` were 2.5x too small.
- The dedicated Godot server imports level meshes without vertex compression (`IMPORT_FLAG_FORCE_DISABLE_MESH_COMPRESSION`);
  cw-data reads the glb positions as they are.
- `BaseMoveController.Position = v` syncs the controller body at once (Unity moves a CharacterController with its
  transform): the first ground check after a spawn read the old bounds.
Rust bugs found by the replays after those fixes:
- Bots' roam candidates took every `SpawnPoint` of the level; `FindObjectsOfType` returns active ones only
  (construction has 103, 35 active): decide.rs `bot_spawn_points`.
- `collider.bounds` of a controller: after the spawn sync the body carries the transform's rotation; the ground check
  now computes `m_Shape.GlobalTransform * LocalAabb` as GodotSharp does (bridge.rs `controller_bounds`) and Unity's
  `Bounds.SetMinMax` center (`min + extents`, not `(min + max) / 2`): a 1-ulp origin difference grew into mm.
- `clock.rs` unit test still read the old `delta_time` field.
Replay gate after all of it (10 bots, seed 21, 3000 lines): site identical; bay7 identical in two of three runs (one
split at line 624, sub-cm); interchange split at 1108 (1-ulp goal height); parkside / evac / construction split as
before the fixes (parkside: damage 1e-3; evac: 3e-5 m moves; construction: a downward sweep hitting a terrain edge at the
same distance gets a sloped normal in Godot and a flat one in Rust, a contact tie in the rest-info query). Not chased
further: each oracle run is a different game, and these are sub-mm ties, not systematic.
Optimisations (Rust only, no gameplay change):
- Navmesh disk cache (cw-nav `cache.rs`, `--cw-nav-cache <dir|off>`, `CW_NAV_CACHE`, default
  `~/.cache/cw-match-server/navmesh`; never with `--cw-oracle-clock`): key = FNV-1a 128 of the settings and the source
  geometry, format-versioned, atomically written. interchange: 6.4 s bake -> 0.09-0.13 s.
- The bake thread also builds the closest-point grid and the jump-link candidates (islands, border samples, hop-range
  pairs: 20225 on interchange, ~40 ms); the main thread only runs the clearance linecasts, 4 ms per bot tick (all at
  once under the oracle clock), and creates the links together at the end (one full map sync). interchange: 25 ms
  over 6 ticks instead of ~40 ms in one frame. Same links in the same order (the patch check runs in candidate order).
- `--cw-match "<game args>"` (repeatable): several matches in one process, a thread each, log lines prefixed
  `[m<port>]`; refused with the oracle switches. interchange + bay7 (4 bots each): 20 fps each, ~587 MiB together.
- `CW_ORACLE_CMDLOG` / `CW_ORACLE_SWEEPPID` are read once (cw-dotnet `dbg.rs`), not per tick and per path query.
- run.sh `NAV_CACHE`, android_run.sh `--cw-nav-cache /data/local/tmp/cwmatch/navcache`, MatchServer/README.md.
Soak after all of it (interchange TE, 12 bots, 5 min, WARMUP 30): PASS, 0 frames over 50 ms, worst 47.7 ms, work avg
7.5 ms (was ~6 ms: bots now walk their paths, so more of them move and see each other), RSS flat at 360 MiB.
All workspace tests pass.
Open: TEMP-CMDLOG trace lines are still in both servers (gated; `[roam]` added this round); the 6 h soak.

## Phase 14 switch-over (scripts + docs DONE 2026-12-04; Android not built, nothing live-tested with clients)
- `MatchServer/run.sh`: runs the Rust binary (`build/cw-match-server`, else `MatchServerRs/target/release/`),
  `CW_SERVER_KEY` from `SERVER_KEY`, `PERF`, the bot settings; `ENGINE=godot` keeps the Godot server (ACCOUNT_*,
  TRANSPORT, threads/GC env). `build.sh`: `rust` (default), `android` (cargo-ndk, arm64-v8a, platform 30 ->
  `build/android/`), `godot` (the old export). `match.env.example`: SERVER_KEY/PERF/GAME_DIR, the Godot-only block
  commented. `local_bots.sh`: starts a local MasterServer (18090, data in local/master; symlinks the build's
  archive.jsonl into local/root when the source tree has none), builds if needed, no account.
- Android: `android_run.sh` is now the Rust one (pushes the binary to /data/local/tmp/cwmatch, args via
  `--cw-args-file` and the key in a mode-700 start script, both written through stdin; needs `converted/` on the
  device); the Godot app script is `android_run_godot.sh`. Not built here: no rustup / `aarch64-linux-android` std, no
  cargo-ndk (NDKs 21-30 are in ~/Android/Sdk/ndk), no device on adb. A55 frame time not measured.
- Docs: MatchServer/README.md (Rust build/run, register with SERVER_KEY, PERF + soak, Android Rust section; the
  systemd example is unchanged since it calls run.sh), root README layout table (+ MatchServerRs), REMASTERED.md parts
  table, HOTSPOTS.md (the Rust server note + numbers), BOTS.md (code in both; `--cw-bot-seed`). HISTORY.md: no entry yet.
- Backend URL: a bare `host:port` gets `http://` (as WebArchive does).

## TODO(oracle) / open
- Phase 13 gate: the 6 h soak with live clients; the Godot per-frame number. (bot-nav spikes fixed; the 65 ms boot
  frame could go if `build_jump_links` moved to the bake thread.)
- Phase 12: a human's 10-minute bot match (navmesh gate and seeded replays pass, see Phase 12).
- Phase 14: build and run on the Android box (rustup target + cargo-ndk), A55 frame time with bots.
IPv6 dual-stack bind; MainTimerSync delta shaping vs raw wall delta; maximumDeltaTime from project data (phase 5);
Mathf.PerlinNoise, Matrix4x4/Transform not ported; variant-encoded RPC args unsupported; GameNet.Clock epoch in stub.
Backend note: LegacyBackend needs --root pointing at a tree with CW_Godot/data/server/archive.jsonl (script handles it).

## Direction change (remastered design only)
Dropped: RakNet/Unity NetworkView, WireSpace, PhysX 2.8 port. crates/cw-raknet deleted and removed from the workspace.
Backend is MasterServer /v1 only (X-Server-Key auth; no game web API, no login account). Phase 4 now includes the
MasterServer C# routes (hostInfo bridge, players/verify, profiles get/mastering/save, gamedata). NOT started: PLAN.md
sections (intro, 1, 2.3, 3, 4.1, 4.3, Phases 4/6/7/11/14, 7) were not re-read in this session before the handback.
LegacyBackend stays usable only for recording oracle fixtures; tools/live/stub_gate.sh uses it today and should target
MasterServer once Phase 4 exists.
