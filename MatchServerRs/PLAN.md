# MatchServerRs: the match server in Rust

The goal is a match server that **doesn't depend on Godot**: a native Rust program, built on the **remastered
design** (`REMASTERED.md`), not on the legacy one. It replaces `MatchServer/` (today the Godot game run headless with
`--cw-dedicated`).

**Remastered design, and nothing legacy:**

| | In | Out (not ported) |
|---|---|---|
| Network | ENet with the remaster's framing, `"proto": "cw-enet/1"` | RakNet 3.7 / Unity NetworkView (`--cw-transport raknet`, `Port/Net/RakNet/`, `WireSpace`) |
| Physics | Jolt (what the remaster's client predicts with) | the PhysX 2.8 port (`Port/Physics/PhysX/`) |
| Backend | **MasterServer `/v1`** only: server key, register/heartbeat, player verification, profiles, game data, saves (§5 phase 4) | the game's web API from the server side (`?action=init` login, `ms/?action=register`, `idload` / `idsave`, `adm.php` customization), the match-server login account, LegacyBackend |
| Hosting | `X-Server-Key` = official (ranked, saves); no key = community (listed, unranked, never saves) | `matchServerAccounts` email/password logins |

**Requirements:**

- **No Godot at runtime.** One Rust binary plus the converted game data. No Godot, no .NET, no `.pck`. The Godot
  server is used only during development, as the reference (the "oracle", §3).
- **The current client is unchanged.** The Godot port (`CW_Godot/`) finds the server in its list, joins, plays and gets
  its progress saved, with no client patch and no protocol bump. The client's side of the protocol is fixed: ENet with
  Godot's framing, the game's RPCs, and `OpenConnectionSecure(userID, HashID)` to say who it is. MasterServer bridges
  the rest (§5 phase 4).
- **Gameplay is 1:1 with the current server.** For the same client packets and clock, the Rust server sends the client
  the same messages with the same bytes (allowed differences in §2.3). Movement, hit registration, damage, scoring,
  experience, round flow, bots and kicks must all match. A finished match must leave **the same stored profile** in
  MasterServer as the Godot server's save does.
- **The game data is the original data.** The server reads the launcher's converted install (`GAME_DIR/converted`) and
  MasterServer's answers. No number is retyped or invented (memory rule: no invented data). Every constant comes from
  the decompiled game code or the data files, with its source cited in a comment.
- **It runs like a match server does today.** It reads `match.env` (same keys, except that the account email and
  password are replaced by `SERVER_KEY`, §4.3) and is started by `MatchServer/run.sh`.

The Godot server stays in the repo as the **oracle** for gameplay: every phase below ends with a differential test
against it.

---

## 1. What is being replaced

How the Godot server works today, as found in the code. The Rust server reproduces every row except the two legacy rows
(RakNet, PhysX) and the backend row, which the remastered design replaces with MasterServer `/v1` (§5 phase 4).

| Layer | Godot server today | Source of truth |
|---|---|---|
| Process / boot | Godot `--headless`, `CWBoot` autoload. Dedicated mode: logs in with `CW_LOGIN_EMAIL/PASS`, sets `Peer.Dedicated`, runs `LoadModInfo` + `LoadWeaponModsInfo`, `App.targetFrameRate = CVars.s_tfr` (20), `App.NetPaced` | `CW_Godot/src/Port/Runtime/CWBoot.cs`, `MatchServer/run.sh` |
| Frame loop | 20 fps frames. Unity-style fixed step at `CVars.g_tickrate` = 55 Hz. Poll network before Update, send states after LateUpdate. `PaceFrame` serves ENet every 1 ms while waiting | `Port/Runtime/GameTime.cs`, `UnityRuntime.cs`, `CWBoot.cs` (FrameEnd), `GameNet.PaceFrame` |
| Transport (default) | Godot `ENetMultiplayerPeer` + `SceneMultiplayer`. Every message is a Godot RPC on node `/root/CWBoot/Net`: `NetReliable(byte[])` reliable on channel 0, `NetUnreliable(byte[])` unreliable-ordered on channel 1. `ServerRelay = false`. Per-peer `ThrottleConfigure(5000, 32, 0)` | `Port/Net/NetNode.cs`, `Port/Net/GameNet.cs` |
| Message layer | `MsgWelcome=1` (server clock as a double), `MsgRpc=2`, `MsgState=3`, `MsgKick=4`. Little-endian `WireBuffer`. RPC args are type-tagged (0..15). View ids are `(id, owner, scene)` | `GameNet.cs` (Handle, WriteArgs/ReadArgs, WriteViewId), `WireBuffer.cs` |
| Unity networking semantics | Server-authoritative relay. RPCs are routed by view id + method name. Clients allocate their own view ids. State is sent every `1/SendRate` s on schedule. Per-view scope, send/receive groups, `CloseConnection`, kick | `GameNet.cs` (`NetView`, groups, `SendStates`) |
| Transport (legacy): **not ported** | `--cw-transport raknet`: RakNet 3.7 + Unity 4 NetworkView, wire-compatible with `CWClient.exe`, in the original's x-mirrored world (`WireSpace`), with PhysX movement | `Port/Net/RakNet/*.cs`, `Port/Net/WireSpace.cs` |
| Game logic | The original decompiled code: `Peer`, `BaseServerGame` + modes (`ServerDeathMatchGame`, `ServerTeamEliminationGame`, `ServerTacticalConquestGame`, `ServerTargetDesignationGame`), `ServerNetPlayer` / `BaseRpcNetPlayer` / `BaseNetPlayer`, `ServerMoveController` / `BaseMoveController`, `ServerAmmunitions` / `BaseAmmunitions` / `BaseWeapon`, `ServerEntity`, `HitBody`, `PlayerInfo`, `MoveState`, `PlayerCmd`, cmd collectors, `CVars`, `Globals`, league / match results | `CW_Godot/src/Game/Assembly-CSharp/` |
| Network API of the game | ~90 RPCs (`[RPC]` in `BaseRpcNetPlayer.cs` 57, `BotNetPlayer.cs` 27, `Peer.cs` 7). Player state goes through `OnSerializeNetworkView` → `eNetworkStream` | same folder, `eNetworkStream.cs` |
| Physics (ENet sessions) | Godot Jolt. Level colliders come from the scene (mesh, box, sphere, capsule, terrain). Character movement is a PhysX 2.8 CCT algorithm (up / side / down passes, slide loop) built on Jolt `IntersectShape` / `CastMotion`. Also raycasts, overlap spheres, capsule casts | `Port/Physics/PhysicsBridge.cs` (`MoveController*`, `Raycast*`, `OverlapSphere`, `CapsuleCast*`) |
| Physics (RakNet sessions): **not ported** | Pure C# PhysX 2.8 port (`PxEngine`) | `Port/Physics/PhysX/*.cs` |
| Hit registration | `HitBody`: a history of 11 hit capsules + proxy per tick, taken from the animated third-person skeleton. Lag-compensated interpolation, then ray-vs-capsule (`PhysicsUtility.CapsuleCastAll`) | `HitBody.cs`, `PhysicsUtility.cs`, `AnimationsThird.cs`, `Port/Animation/` |
| Level / prefab data | Converted Unity scenes and prefabs as JSON (`data/unity/maps/<map>/Scenes/buildplayer-<map>.unity.json`, `guid_index.json`). Meshes as `.glb`, clips as JSON. Unity space is mirrored on x (`UnitySpace`) | `Port/Loading/*.cs`, `Port/Space/UnitySpace.cs`, `Port/Convert/*` |
| Backend: **replaced by `/v1`** | The game's web API through `HtmlLayer`: login (`?action=init`), server list (`ms/?action=register`), `?action=idload` / `idsave`, `adm.php?q=customization/server/load/<id>`, `adm.php?q=customization/player/save`, DB tables | `HtmlLayer.cs`, `ServerNetPlayer.cs`, `ServerLoad.cs`, `HttpMasterServer.cs`, `BaseServerGame.cs` |
| Bots | Remaster bots: quota, difficulty, perception, decisions, motor, team radio. Navmesh baked with Godot's NavigationServer (Recast) from the map's static colliders; paths from Godot's nav map query | `Port/Bots/*.cs`, `BOTS.md` |
| Anti-cheat | The trailer after the state reader (violation + counter), keepalive timer, `DevFlags.AntiCheatServer` | `ServerNetPlayer.Recieve`, `HISTORY.md` (ANTICHEAT) |
| Admin console | `bot_*` commands and the game's own console commands from privileged clients | `Port/Bots/BotManager.cs`, `Console.cs`, `CVars.cs` |

---

## 2. Ground rules

### 2.1 Port the logic; don't redesign it
The Rust code is a **translation** of the C# the Godot server runs, one function at a time, in the same order and with
the same arithmetic. It is not a re-imagining.

- Keep the original names (`ServerNetPlayer::player_hit`, `BaseServerGame::serialize`, ...), so every Rust function
  can be traced to its C# source. Put the C# path and method in a doc comment on each ported function.
- Keep the decompiled control flow, including its quirks: early returns, `IsDeadOrSpectactor` breaks, timers checked
  in a given order, and per-callback exception swallowing (see §2.4).
- Don't add server-side features. Anything the Godot server does that the original didn't (bots, anti-cheat trailer,
  20 fps cap, throttle settings) is ported as-is, because it is part of the "current" server.

### 2.2 Bit-exact maths
- **Don't use `glam` or `nalgebra` maths in game paths.** Port `CW_Godot/src/Port/Engine/Vectors.cs`, `Mathf.cs`,
  `Matrix.cs`, `Transform.cs` (Vector3, Quaternion, Euler, Lerp, Slerp, LookRotation, `Quaternion * Vector3`,
  `eulerAngles`) into a `cw-math` crate with the same float operations in the same order. Use `f32` wherever C# uses
  `float`, and `f64` where it uses `double` (`GameNet.Time`, timestamps).
- Use the same libm. On Linux .NET `MathF.Sin/Cos/Atan2/Pow` go to glibc, and so do Rust's `f32::sin` etc. Keep them;
  don't swap in a pure-Rust libm.
- No FMA contraction: don't call `mul_add`, and don't build with `-C target-cpu=native` (it is allowed to fuse). .NET's
  JIT doesn't fuse either.
- Float → int: .NET 9+ conversions saturate, like Rust's `as`. Check the server's runtime version (`net10.0`) and
  write a test for NaN and out-of-range values.
- `System.Random`: where the game or the bots seed a `Random(seed)`, port .NET's seeded algorithm
  (`Net5CompatSeedImpl`, Knuth subtractive) so the sequences match. Unseeded `new Random()` (`BotManager.s_Rng`) only
  needs the same distribution, but use the same port anyway so tests can seed it.
- Collections: C# `Dictionary<,>` iterates in insertion order while nothing is removed. Use `indexmap::IndexMap` where
  the game iterates a dictionary, and check removal sites one by one. `List.Sort` / `Array.Sort` are .NET's
  introsort, which is unstable: where the game sorts with possible ties, port .NET's `ArraySortHelper` (introsort +
  insertion sort, same thresholds). Use stable sort only where the port uses `StableSort.cs`.
- Strings sent to the backend (profile JSON, match results, customization saves) must format numbers as .NET does
  (`float.ToString()`: shortest round-trip, `E` notation rules, invariant culture). Write a `dotnet_fmt` module and
  test it against values captured from the oracle.

### 2.3 What may differ from the oracle
Only these:
1. Absolute clock values (`MsgWelcome` clock, RPC and state timestamps). Their *differences* must match.
2. ENet ids the client generates (they're random).
3. The order in which independent peers' packets arrive within one poll. The harness serialises them (§3).
4. Log text.
5. Backend traffic. The Rust server talks to MasterServer `/v1`, not the game's web API, so its HTTP differs by
   design. What must match is the **content**: the same profile and mastering data reach the game code on load, and
   the same stored profile results from a save (§5 phases 4 and 11).

Anything else is a bug.

### 2.4 Exceptions in the C# are behaviour
The C# game catches exceptions per callback (`Console.exception`, `NetView.Serialize`, `DeliverTo`). A null reference
halfway through a loop stops the rest of that loop for that tick (CWBoot's comments record several such cases). The
oracle's logs show which exceptions fire in a normal match. For each one, decide from the code whether players can
observe its effect. If they can, reproduce the early exit explicitly with a comment (`// C#: NRE in X aborts the rest
of the loop`). Don't add `panic`/`unwrap` paths that the C# doesn't have.

### 2.5 Privacy and the public repo
`MatchServerRs/` will contain a translation of the decompiled game code (`src/Game`), which may not go into the public
repo (memory: cw-public-repo). Before the first sync, add `MatchServerRs/crates/cw-game`, `MatchServerRs/crates/cw-bots`
(they follow game code closely) and `MatchServerRs/fixtures/` to the public clone's `.gitignore` and README table.
Fixtures hold recorded sessions and backend answers. They stay local, like `archive.jsonl`.

---

## 3. The oracle and the differential harness (build this first)

Nothing in the Rust server counts as done until it matches the Godot server on recorded input. Build the tools first:
small, dev-only additions to the Godot project, behind switches, plus a Rust harness.

### 3.1 Oracle hooks in the Godot server (`CW_Godot`, dev switches)
- `--cw-oracle-clock`: a virtual clock. Every frame is exactly 50 ms and `GameNet.Time` / `GameTime` advance by that
  step. `PaceFrame` doesn't sleep: it waits on the harness for "next frame". Network input is handed in per frame by
  the harness instead of read from sockets (or read from sockets and gated per frame). This makes the server
  deterministic.
- `--cw-oracle-dump <dir>` writes:
  - `wire.jsonl`: every outgoing GameNet message (peer, channel, reliable flag, bytes as hex) and every incoming one,
    per frame.
  - `calls.jsonl`: the game's callback order for the first N frames after a join, a spawn and a round start (class,
    object id, phase: FixedUpdate / Update / LateUpdate / coroutine / RPC). This becomes the Rust schedule.
  - `world.json` once after the level loads: every collider (layer, kind, transform, size, triangle count, and a hash of
    its triangles in world space), the layer names and collision matrix from `ProjectSettingsData`, spawn points,
    triggers, placement zones.
  - `state.jsonl` per fixed tick: per player `MoveState`, `PlayerInfo`, ammo state, hit capsule transforms (`HitBody`
    unit positions/eulers), and match state.
  - `http.jsonl`: every backend request (URL, body) and response. The Rust server doesn't replay these calls (it uses
    `/v1`). They are the reference for *what data* the game code receives (profile JSON, mastering, game tables) and
    *what it saves* (the `idsave` body, the customization save).
- `--cw-oracle-replay <file>`: answer backend requests from a recording instead of the network.

### 3.2 Recording real sessions
Use `_tools/mp_test.sh` and `_tools/mp_fight.sh` (dedicated server + client(s) over loopback under Xvfb) with
`CW_NETLOG=1` and the oracle dump. Record a set of sessions into `MatchServerRs/fixtures/<name>/`: the client→server
packets with their frame numbers, the backend answers, and the oracle's outputs. Minimum set:

| Fixture | Content |
|---|---|
| `join_idle` | one client joins bay7, loads, spawns, stands still, quits |
| `walk` | walking, sprinting, crouching, jumping, stairs, slopes, steps, ladders if any, falling damage |
| `fight_dm` | two clients in deathmatch: hits on every body part, headshots, kills, assists, respawns, reloads, weapon switch, grenade |
| `te_round` | team elimination: full rounds, round end, team switch |
| `tc_capture` | tactical conquest: capturing, holding, losing points |
| `td_plant` | target designation: plant, defuse, explosion, round end |
| `match_end` | a match to the end: results, exp, saves (`idsave`, customization save) |
| `bots_N` | `BOTS=4`, each difficulty, with one human |
| `admin` | the admin console: `bot_*` and the game's console commands |
| `kicks` | idle kick, ping kick, a wrong password, version mismatch, full server, anti-cheat timer |

Record on several maps (bay7, interchange, lighthouse, one `_dm` map) because collision is per map.

### 3.3 The Rust harness (`MatchServerRs/tools/oracle-diff`)
- `replay`: feeds a fixture to a server built with the deterministic clock (`--oracle-clock` in the Rust server too),
  collects its `wire.jsonl` / `state.jsonl`, and diffs them against the oracle's. Backend answers come from a fake
  `/v1` (in the harness) loaded with the same data the oracle's `http.jsonl` returned; the harness checks the Rust
  server's `/v1` saves against the oracle's `idsave` bodies (§5 phase 11). Report the first
  differing frame, message and field: decode messages with the GameNet and eNetworkStream decoders, don't compare raw
  hex only.
- `live`: runs the real client (`CW_Godot`, `mp_test.sh`-style) against the Rust server. This is the end-to-end
  check that the client is happy (no "high packet loss" icon, no position corrections, no errors in the client log).
- Run `cargo test` + every fixture in `replay` as the gate before each commit that touches behaviour.

---

## 4. Architecture

### 4.1 Workspace layout
```
MatchServerRs/
  PLAN.md
  Cargo.toml                 workspace; edition 2024; release: lto = "fat", codegen-units = 1, panic = "abort"
  crates/
    cw-math/                 Unity/port maths, bit-exact (§2.2)
    cw-dotnet/               .NET Random, introsort, number formatting, string helpers
    cw-wire/                 WireBuffer, GameNet messages, RPC arg tags, NetViewId, eNetworkStream, BoolToInt,
                             every cwNetworkSerializable (MoveState, PlayerInfo, PlayerCmd, EntityState, ...)
    cw-enet/                 ENet host + Godot ENetMultiplayerPeer + SceneMultiplayer RPC framing
    cw-net/                  GameNet semantics on top of cw-enet: peers, views, RPC routing, relay,
                             scope, groups, state schedule, kick, ping
    cw-data/                 converted data: guid_index, scene/prefab JSON, glb meshes, clips, terrain, project
                             settings (layers, collision matrix), UnitySpace mirroring
    cw-physics/              Jolt FFI (C++ shim) + Godot-Jolt query semantics + PhysX-style CCT on Jolt
    cw-anim/                 skeleton hierarchy + clip sampling for the third-person rig (hit capsules)
    cw-backend/              MasterServer /v1 client: server key, register/heartbeat/unlist, player verify,
                             profile + mastering load, game data tables, saves
    cw-game/                 the game: Peer, BaseServerGame + modes, players, movement, weapons, entities, exp,
                             league, console
    cw-bots/                 BotManager, BotBrain (Decide, Motor), BotNav, BotNavGrid, BotSettings
    cw-nav/                  navmesh bake (Recast FFI) + Godot nav-map path query port
    cw-server/               the binary: config, CLI, main loop, threads, logging
  tools/
    oracle-diff/             §3.3
  fixtures/                  recorded sessions (local only, §2.5)
```

### 4.2 Runtime model
- **No engine emulation.** There is no generic GameObject/Component/MonoBehaviour layer. The server's objects are
  plain Rust structs owned by a `World`: players in a slab keyed by player id, entities in a slab, one game-mode object,
  and the level's static data. References that are C# object references become ids (`PlayerId`, `EntityId`,
  `ViewId`).
- **Explicit schedule.** One function per frame calls the systems in the order `calls.jsonl` recorded (§3.1). Unity's
  order is part of the behaviour: FixedUpdate steps (accumulator, Unity's `maximumDeltaTime` rule from
  `GameTime.cs`), then coroutines and invokes that are due, then Update, then LateUpdate, then the state send. Inside
  each phase, the objects run in the oracle's host order (`HostScheduler`: priority, then tree order, which for players
  is spawn order).
- **Coroutines and Invokes** (`Routine.Start`, `WaitForRealTimeSeconds`, `Invoke`, `InvokeRepeating`, `async
  Routine`): port each one as an explicit timer or state machine on the object that owned it, resumed at the same phase
  as `Port/Runtime/Routine.cs` / `Invokes.cs` resume it.
- **RPC dispatch** is a `match` on the method name string, generated from one table (`rpc_table.rs`: name,
  parameter types, handler). The table lists each RPC the server receives and sends. The parameter tags must match
  what the client's `WriteArgs` produces for that method (int vs short vs float). Parameters of type
  `NetMessageInfo` are filled in as `DeliverTo` does. Unknown RPCs are logged and dropped as the C# does ("no
  NetworkView").
- **Threads.** The main thread runs the game, like the oracle. The network runs on its own thread (it serves ENet
  continuously, which is what `PaceFrame` approximates). It only queues events, and the main thread drains them at
  the frame's poll point in arrival order (§1, `GameNet.Poll`). The jobs that the oracle runs on worker threads run
  on a fixed rayon pool, results written back in order: hitbox pose evaluation, bot sight rays, the bot path planner
  thread. Thread count comes from `SERVER_THREADS` / `--cw-threads` as today.
- **Pacing.** 20 fps frames (`CVars.s_tfr`) on a monotonic clock, with the same catch-up rule as `PaceFrame` (a late
  frame resets the schedule, no burst). States go out on `SendStates`' schedule (`s_NextSend += period`, reset when
  more than a period late), followed by a flush.

### 4.3 Configuration and CLI (drop-in)
- Accept the switches `run.sh` passes today: `--cw-net server=<host:port>` (now the MasterServer address),
  `--cw-dedicated` (accepted, implied), `--cw-game-args "<--map= --port= --maxPlayers= --gameName= --mode= --pass=
  --ip=>"`, `--cw-debug`, `--cw-bot-*`, `--cw-threads`, and the env vars `CW_CONVERTED_ROOT`, `CW_CDN_DIR`, `CW_NETLOG`,
  plus the anti-cheat `DevFlags` switches. Parse `--cw-game-args` with the game's own argument parser (port it), so
  `--mode` takes a name or a number as now.
- New: `SERVER_KEY` in `match.env` → env `CW_SERVER_KEY`, sent as `X-Server-Key` (empty = community server).
  `ACCOUNT_EMAIL` / `ACCOUNT_PASS` / `CW_LOGIN_*` are no longer used. `TRANSPORT=raknet` / `--cw-transport raknet`
  is refused with a clear error ("legacy transport: use the Godot server").
- `run.sh` gains one branch: if `MatchServerRs/target/release/cw-match-server` exists (or `IMPL=rs` in `match.env`),
  `exec` it with the same `args` array. `MatchServer/README.md` documents it.
- Log lines keep the oracle's prefixes (`[net]`, `[cw]`, `[ac]`, `[bot]`), so existing grep-based scripts
  (`mp_test.sh` waits for `server listening`) work unchanged.

---

## 5. Phases

Each phase ends with a check against the oracle. Phases 1–13 build the server, and phase 14 is the switch-over.
Phase 4 also changes MasterServer (`/v1` additions and the bridge into the game's server list). That is the only
change outside `MatchServerRs/` apart from the oracle's dev switches, and the client is not touched.

### Phase 0: oracle and fixtures
§3.1 hooks in `CW_Godot`, §3.2 recordings, §3.3 harness skeleton (decoders for GameNet messages first).
**Done when:** the same fixture replayed twice into the oracle in clock mode gives identical dumps (proof that the
oracle is deterministic; fix every source of nondeterminism in the hooks until it is).

### Phase 1: skeleton, config, maths
`cw-server` binary with config/CLI (§4.3), logging, the frame/fixed-step clock (`GameTime` port: `deltaTime`,
`fixedDeltaTime = 1/55`, `time`, `realtimeSinceStartup`, max delta rule). `cw-math` and `cw-dotnet` with unit tests:
for maths, generate vectors of inputs in a tiny C# console project that references the port's `Vectors.cs`/`Mathf.cs`,
and compare outputs bit for bit (`fixtures/math/*.bin`).
**Done when:** the maths tests are bit-exact on 10⁶ random inputs per function, and the fixed-step tick count per frame
matches the oracle over 10 minutes of recorded frame times.

### Phase 2: ENet + Godot's multiplayer framing (`cw-enet`)
This is the layer the client cannot be changed to fit, so it has to be byte-compatible with **Godot 4.7.2**.
- Spec: Godot's `v4.7.2-stable` sources, `modules/enet/enet_multiplayer_peer.cpp/.h`,
  `modules/enet/enet_connection.cpp`, `modules/enet/enet_packet_peer.cpp`, `modules/multiplayer/scene_multiplayer.cpp`,
  `scene_rpc_interface.cpp`, `scene_cache_interface.cpp`, `core/io/marshalls.cpp` (`encode_variant` /
  `decode_variant`), `core/variant/variant.h` (type ids), and `thirdparty/enet/` (Godot's ENet version and its
  patches). Read those; don't work from memory.
- ENet: use the `rusty_enet` crate (a pure Rust port of ENet 1.3.x). Check that its version and wire format match
  `thirdparty/enet` (protocol header, checksum off, no compression unless Godot enables it, channel count, MTU,
  timeouts, ping interval). If Godot patches ENet in ways that change the wire, patch the crate (vendored under
  `crates/cw-enet/vendor/`).
- `ENetMultiplayerPeer` server semantics: the client generates its peer id and sends it as the connect `data`; the
  server accepts or refuses it under Godot's rules. The channel layout (system channels + `TransferChannel`
  mapping), the transfer modes (reliable / unreliable-ordered), max clients, refusing when full, and
  `ThrottleConfigure(5000, 32, 0)` on each peer (`GameNet.ConfigurePeer`).
- `SceneMultiplayer` semantics: peer admission without an auth callback, `ServerRelay = false`, the node path cache
  handshake (simplify path / confirm path, in both directions: the client sends to `/root/CWBoot/Net` too), the RPC
  command byte and its compression flags, the node id and method id encoding, the method index of `NetReliable` /
  `NetUnreliable` as Godot computes it from `NetNode`'s RPC config (and the config checksum the cache handshake
  carries), and the argument encoding of one `PackedByteArray`.
- Golden tests: capture the oracle's raw UDP datagrams for `join_idle` (tcpdump on loopback, in `fixtures/`). Decoded
  and re-encoded by `cw-enet`, they must reproduce the Godot server's datagrams (ENet headers + Godot framing),
  allowing only for the §2.3 differences.
**Done when:** the real client connects to a Rust stub that implements only this layer and `MsgWelcome`, logs
`OnConnectedToServer`, and stays connected for 10 minutes without timeouts. Throttle and RTT statistics match the
oracle's (`[net-stat]` on the client).

### Phase 3: GameNet semantics (`cw-wire`, `cw-net`)
Port `GameNet.cs` / `WireBuffer.cs` exactly: message types 1–4, `WriteArgs` / `ReadArgs` tags 0–15 (including 9
`byte[]`, 14 `NetMessageInfo` placeholder, 15 `int[]`), `WriteViewId` (`id`, `Owner`, `scene` byte), `Norm` (0 →
server id 1), the server rules (drop RPCs whose `sender` isn't the connection; relay RPCs whose target isn't the
server; accept state only from the view's owner; forward state to every other connection in scope with the
sender's reliability), `SetScope`, `SetSendingEnabled` / `SetReceivingEnabled` per (player, group), `CloseConnection`
(MsgKick, then disconnect, then `OnPlayerDisconnected`), the disconnect-after-packets ordering (`NetNode` defers the
disconnect after the same poll's packets), `GetAveragePing` = ENet mean RTT, `Address`, and the state schedule.
Port `eNetworkStream` and every serializable (`MoveState`, `PlayerInfo`, `PlayerCmd`, `EntityState`,
`EntityPacket`, ammo state, `UpdateType`, `ObscuredInt` handling, `SerializePos`, `RemainingInts`).
**Done when:** `oracle-diff` decodes every message of every fixture and re-encodes it to the same bytes, and a
replay of `join_idle` to the RPC level (no game logic yet, scripted answers) matches.

### Phase 4: MasterServer `/v1` (`cw-backend` + changes in `MasterServer/`)
The match server talks only to MasterServer's `/v1` JSON API. It authenticates with `X-Server-Key` and has no
account login. The client is unchanged, so it still lists servers through the game API (`ms/?action=list` /
`?action=gethosts`) and identifies itself with `OpenConnectionSecure(userID, HashID)`, where `HashID` is the stable
`AuthHash` from the game's `init`. MasterServer bridges both.

**Changes in `MasterServer/`** (C#, plain .NET as now; document each route in `MasterServer/README.md`):
1. **Server list bridge.** `POST /v1/servers` also accepts `hostInfo`: the exact HostInfo JSON the Godot server
   registers today (`Peer.Info.ToJSON()`, `proto` `cw-enet/1`; the field list from `HostInfo.cs`). `ServerList`
   keeps it (add to `Fields`). The game API's `ms/?action=list` and `?action=gethosts` answers also include every
   `/v1`-registered server's `hostInfo`, with `ip` and `port` as the master saw them, in the format and compression
   those answers use now (`LegacyBackend/src/Api.cs` `list`, `HttpMasterServer.RequestHostListFinished`). The client
   then shows the Rust server exactly as it shows the Godot one.
2. **Player verification.** `POST /v1/players/verify {id, hash}` → `{id, nick, permission}` when `hash` equals that
   account's `AuthHash` (constant-time compare), 404 otherwise. Allowed for any caller that is a listed server (its
   ip:port is in `ServerList`), official or not. This replaces what `idload&hash=` checked. Join tickets
   (`/v1/tickets`) stay as they are, for a future client.
3. **Profile and mastering load.** `GET /v1/profiles/<id>` with an official key already returns the full profile.
   It must be the **same JSON text** the game API's `idload` returns for that player, because the game's parser
   (`ServerLoad.OnLoad`, `ServerNetPlayer.OnJsonLoaded`) consumes it unchanged. If `idload` wraps or adds anything,
   reuse the same code path. Add `GET /v1/profiles/<id>/mastering`, returning the same text as
   `adm.php?q=customization/server/load/<id>`. Community servers get the public part (as now) plus what the game
   needs to spawn the player: loadout, skills, mastering. Decide the field list from what `OnJsonLoaded` /
   `OnCustomizationLoaded` read, and document it.
4. **Saves (official only).** `POST /v1/profiles/<id>/save` with the **exact body `idsave` sends today**
   (`ServerNetPlayer.ProfileToJson`, `ActionSave`, `ServerSaveProfile`), applied by the same merge code the game API's
   `idsave` runs. `POST /v1/profiles/<id>/mastering` with the body of `adm.php?q=customization/player/save`, the same
   way. Answers are in the format the game code's callbacks expect (`OnProfileSaved`), so `cw-game` keeps the
   original success/failure handling. Community servers get 403 and the server doesn't send saves (§2.1: unranked).
5. **Game data.** `GET /v1/gamedata/<name>` for every table the dedicated server loads at boot (`LoadModInfo`,
   `LoadWeaponModsInfo`, and the rest: take the list from the oracle's `http.jsonl`). It returns the same text the
   game API returns for that request, from the same source (recorded data / `archive.jsonl`).
6. Heartbeat TTL: keep `serverTtlSeconds` and re-register at least twice per TTL. Unlist with `DELETE
   /v1/servers/<port>` on shutdown.

**In `cw-backend`:** a small blocking HTTP/1.1 client (`ureq`, plain HTTP like the rest of the remaster; TLS when
MasterServer gets it) on a worker thread. Results go back to the main thread through a queue and are handled at the
same frame phase where the oracle's `WebRequest` callbacks run, so the game code sees them at the same point in the
frame. Boot order: load game data → load the level → listen → register (`POST /v1/servers` with `hostInfo`) →
heartbeat with the current player count. Per player: verify, then profile, then mastering (the same order and
failure handling as `ServerLoad`). Saves are sent where `ActionSave` / `SaveAndDisconnect` / the customization save run.
**Done when:** MasterServer's tests (add them) cover routes 1–6. The real client sees the Rust server in its list with
the same row as the Godot server's, joins it, and a wrong `HashID` is refused like a failed `idload` was. The profile,
mastering and game-data text the Rust game code receives is byte-equal to the oracle's `http.jsonl` answers for the
same accounts.

### Phase 5: data and the level (`cw-data`)
- `guid_index.json` + converted scene JSON + prefab JSON + `.glb` (`gltf` crate) + clip JSON + terrain data, with the
  same lookup rules as `UnityLoader` (converted root, `converted://` paths, `maps/` vs `web/` scenes, the `_add`
  additive scenes a map loads, `build` / `splash`).
- Load only what the server uses: colliders (Box, Sphere, Capsule, Mesh with `m_Convex`, Terrain) with their layers,
  enabled flags, `isTrigger` and physic materials. Transforms in Godot space through the `UnitySpace` rules (point
  x-mirror, quaternion `(x,-y,-z,w)`, Euler `(x,-y,-z)`, scale unchanged). Spawn points, placement zones, capture
  points, triggers, and any game objects the server scripts find by name or tag (list them from `calls.jsonl` and from
  `Find*` calls in the ported code).
- Mesh colliders: triangles exactly as `PhysicsBridge.Refresh` builds them (`m_Vertices`, `m_SubMeshes`, winding,
  scale, the mirror, which flips winding). Terrain: as `PhysicsBridge` builds the heightfield (position only, no
  rotation/scale).
- Project settings: layer names, the collision matrix and `IgnoreLayerCollision` calls (`ProjectSettingsData`, from the
  converted `mainData`).
- The player prefab: the third-person rig hierarchy (bone names, local transforms, parent order), the `HitBody`
  capsules (`center`, `radius`, `height`, `direction` per bone), the `CharacterController` (radius, height, slope
  limit, step offset, skin width), and the weapon prefabs' server-relevant fields.
**Done when:** the Rust `world.json` equals the oracle's for every map in `converted/data/unity/maps` (collider list,
transforms to the bit, triangle hashes, matrix).

### Phase 6: physics (`cw-physics`)
The client predicts its own movement with Jolt through Godot. To avoid corrections, the server's movement has to give
**the same floats**. So the server links the same Jolt with the same settings.
- Build a C++ static library in `crates/cw-physics/cpp/` with `cc`:
  1. Jolt Physics at the **exact commit Godot 4.7.2 vendors** (`thirdparty/jolt_physics/`), compiled with Godot's
     defines and flags (from Godot's `SConstruct` / `modules/jolt_physics/SCsub`: `JPH_*` defines, float precision,
     no cross-platform-determinism unless Godot sets it, `-ffp-contract=off`, the same `-O` level and SSE/AVX level as
     the official Linux build).
  2. The parts of Godot's `modules/jolt_physics` the server uses, copied with their licence headers (MIT): space and
     body setup, shape construction (`JoltCapsuleShape3D`, `JoltBoxShape3D`, `JoltSphereShape3D`,
     `JoltConcavePolygonShape3D` with back-face settings, `JoltHeightMapShape3D`, `JoltConvexPolygonShape3D`), the
     project settings' Jolt values as the client runs them (margins, enhanced internal edge removal, back-face
     collision, query settings), and `JoltPhysicsDirectSpaceState3D::intersect_ray`, `intersect_shape`,
     `cast_motion`, `collide_shape`, `rest_info` with their collectors. Replace Godot core types with small stand-ins
     (`Vector3`, `Transform3D`, `Basis` as Godot's float code, `RID` as integers).
  3. A plain C API (`extern "C"`) over that: create world, add static shape, add/move character capsule, ray, shape
     overlap, cast motion, with layer/mask filtering as Godot's collision layers/masks map from Unity layers
     (`PhysicsBridge` sets them; port that mapping).
- Port `PhysicsBridge.MoveController` and everything under it (`MoveControllerInner`, `MoveCharacter`, the up/side/down
  passes, `DoSweepTest` slide loop, the overlap-at-start exclusion of other controllers, the two query margins 0 and
  0.01, constrained climbing re-run, `CollisionFlags`, `OnControllerColliderHit` hits) line by line on top of that API.
  Also port `Raycast` / `RaycastJolt` (`hitBackFaces`), `RaycastAll`, `OverlapSphere`, `CapsuleCast*`, `Linecast`,
  `LinecastForJobs`, `IsIgnored` / `IgnoreCollision`, and `SyncTransform` (character bodies follow the game's
  position before each query).
- Rigidbodies: list what the server simulates (grenades, mortar shells, dropped items: check `ServerEntity` and
  `calls.jsonl`). If the server moves them with Jolt bodies, port `ApplyRigidbody` / forces / `SyncRigidbodies`
  with Godot's Jolt body semantics and the physics step Godot runs (its physics FPS and substeps from
  `project.godot`). If the game moves them itself, use no bodies.
- The PhysX 2.8 port (`Port/Physics/PhysX/`) is not ported: the remaster runs on Jolt only. (The CCT above is PhysX-*style* code on Jolt queries; that stays.)
**Done when:** for `walk` and `fight_dm`, every player's `MoveState` per fixed tick in `state.jsonl` is bit-identical
to the oracle's.

### Phase 7: join flow and the player lifecycle (`cw-game`)
Port `Peer` (`OpenConnection`, `OpenConnectionSecure` with privilege / version / password / userID / hash / target
view, `OpenConnectionFailed` reasons, `OpenConnectionFinished` with player id, group, server time, `isSnow`;
`GetHostDataFromClient` → `GetHostDataFromServer(Info.ToJSON())`; `AddBot`), `Main` / `Globals` / `CVars` (all
server-relevant values: tick rate 55, `n_updaterate` 10, `n_cmdrate` 20, `s_tfr` 20, `BadPing`, timeouts, …, from
`CVars.cs` and the backend), the player pool (`PoolManager` spawn/despawn reset rules: `OnPoolSpawn` /
`OnPoolDespawn` field resets are behaviour), the loading states (`StartLoadingFromClient`,
`FinishedLoadingFromClient`, `FullUpdateRequestFinishedFromClient`, `SyncFromClient`), team choice
(`ChooseTeamFromServer`), spawn (`SpawnFromClient`, `SpawnFromClientAt`, `SpawnFromServer` with loadout, mods, repair
info, weapon kit), identity (`OpenConnectionSecure`'s `userID` + `hash` checked with `/v1/players/verify`; a failure
takes the same path a failed `idload` took), profile load (`ServerLoad`, `OnJsonLoaded`, `OnCustomizationLoaded` fed
from `/v1`, skills, clan skills, buffs: `ParseSkill` etc.), chat, radio, quit (`QuitFromClient`, `PlayerDisconnected`, `Disconnect` routine with its 0.1 s
wait), `InformPlayer` / `DisconnectPlayer`, the network groups `eNetwork` switches at level load.
**Done when:** `join_idle` replays bit-identically, and the real client joins the Rust server, spawns, sees itself and
the scoreboard, and quits cleanly.

### Phase 8: movement and state (`cw-game`)
Port `BaseCmdCollector` / `ServerCmdCollector` (command buffer, `packetLatency`, `s_cmdTune`), `UC.Deserialize`,
`ServerNetPlayer.Recieve` (the `v` flags, `playerState` bits: equipped weapon, crouch, aim, the anti-cheat trailer),
`ServerNetPlayer.CallFixedUpdate` (commands per tick, `UInput.Load`, idle and ping timers, `KickByIdle`,
`KickByPing`), `BaseNetPlayer` movement (`ServerMoveController` / `BaseMoveController`: walk, sprint, crouch
(`sitTime`), jump states, `jumpReducer` / `speedReducer`, falling, wind, trigger overlap `OverlapSphere` on layer
`triggers`, ground raycast, `hiPos`), `ServerNetPlayer.Send` (`playerInfo` points/kills/deaths, `stream.ID`,
`BaseServerGame.Serialize` of every player with the full/no-update flags, `PacketNum`), `BaseNetPlayer.Serialize`
(`playerInfo`, then controller, ammo and `UC` when alive), and view send rates (`n_updaterate` for the server's view,
`n_cmdrate` for clients').
**Done when:** `walk` replays bit-identically, and the real client walks the Rust server's maps for 10 minutes with
zero prediction drops (`[net-stat]` `prediction drops 0` with `--cw-debug`).

### Phase 9: weapons, hits, damage (`cw-game`, `cw-anim`)
- `ServerAmmunitions` / `BaseAmmunitions` / `BaseWeapon` (the server's half): fire rate, spread and recoil state
  (with mods: `LoadModInfo` tables, `Utility.StringToMods`), reload and `BreakReload`, aim mode, ammo and bags
  (`AddMagOnce`, `fullBag`), weapon switch, knife, grenades, support items, the level raycast (`Physics.RaycastAll`
  on `level_layers`, penetration by material if the code does it), then the player hits.
- Hit registration: `HitBody.Add` every LateUpdate while alive (the 11 capsules + proxy, in Godot space,
  `rotation.eulerAngles` as stored), the `ClassArray` history of `g_tickrate` entries, `ArrayUtility.Interpolate` at
  the lag-compensated time, `Utility.DistancePointLine` 1 m pre-check, `Quaternion.Lerp(Euler, Euler)`,
  `PhysicsUtility.CapsuleCastAll` (ray vs capsule maths: port it exactly), nearest-hit choice, `MaterialName = "blood"`.
- The third-person pose that places the capsules: port what the server evaluates from `AnimationsThird` (which clips,
  layers, weights, crossfades, speeds and times it drives from the player's state) and the port's animation runtime
  for those clips (`Port/Animation/`: `ClipBake` sampling (Unity Hermite between baked rows), blending as
  `AnimationRig`, write-back to bone transforms in deferral order, then world transforms up the hierarchy). The bones
  only feed hit capsules, but the floats must match: compare `state.jsonl` capsule units bit for bit.
- Damage: `PlayerHit` (damage, armour damage, body-part multipliers, headshot, immortality time, friendly fire
  rules per mode), `Kill` / `KillInfo` / `KillFromServer` (bone and force for the ragdoll), assists
  (`AssistInvestment`, `TransferAssistKill`, `AddAttacker`), kill streaks and arm streaks (`ArmStreakFromServer`),
  regen, buffs, `Explosion`, `TacticalExplosion`, `MortarExplosion` (JSON payload), grenade damage multipliers,
  explosion line of sight (`Physics.Linecast` in `BaseServerGame`).
- Entities: `ServerEntity` / `EntityState` / `EntityPacket` (grenades, mortars, flares: whatever `cwEntityType` the
  server spawns), their physics (phase 6) and replication.
**Done when:** `fight_dm` replays bit-identically (every hit, every damage value, every kill message), and two real
clients fight on the Rust server with hits landing where the oracle lands them.

### Phase 10: game modes and match flow (`cw-game`)
`BaseServerGame` (1.7k lines: match state machine `MatchState`, timers, `ServerTime`, team balance, respawn rules
`SetRespawnTime`, `BaseServerSpawn`, spawn point choice, round start/end, `MatchStartFromServer`,
`RoundEndFromServer`, `MatchEndFromServer(byte[])` with `MatchResultData`, idle/spectator handling, `RemovePlayer`,
the server-wide `Serialize`), then `ServerDeathMatchGame`, `ServerTeamEliminationGame`, `ServerTacticalConquestGame`
(points, capture rates, `EnablePlacement` / `DisablePlacement`), `ServerTargetDesignationGame` (plant/defuse with
`plantMult` / `difuseMult`, bomb, `BearWins`), `ServerLeagueSystem` / `MatchJsonData` / `RemoteMatchenddData` for
league matches (`MatchEndLeague`), and the mode/map choice from `--mode` / `--map`.
**Done when:** `te_round`, `tc_capture`, `td_plant`, `match_end` replay bit-identically.

### Phase 11: progression, saves, moderation
`Exp` / `AddExpClean` / `ExpFromServer` / `MasteringExpFromServer` (multipliers: `expMult`, `weaponExpMult`, clan
buffs, `playersRequiredForExp/Tasks` counting humans only), weapon mastery (`AddExpToWeaponForAssist`, weapon
statistics `CW.Server.Statistic`), `RaiseWtask`, `RaiseAchievement`, `RaiseContract` with farm detection,
`ProfileToJson` + `ActionSave` / `SaveAndDisconnect` / `OnProfileSaved` / `DBFail` and the customization save, sent
to `/v1/profiles/<id>/save` and `/mastering` (official servers only; community servers skip them), the
anti-cheat (trailer fields, keepalive timer, `CaptureScreenFromServer`), kicks (idle 90 s / 300 s spectator, ping over
`BadPing` for 5 s, version/password/full), privileges, chat rules (`fTalkTime`, `iChatMessageCounter`), the admin
console (`Console.cs` / `CVars.cs` commands available to privileged clients).
**Done when:** `match_end`, `kicks`, `admin` replay bit-identically. The save bodies the Rust server sends equal the
oracle's `idsave` / customization bodies, and after a real match MasterServer's stored `profiles/<id>.json` equals the
one the Godot server's save produced from the same starting profile.

### Phase 12: bots (`cw-bots`, `cw-nav`)
- Port `BotManager` (quota, fill/normal, join-after-player, difficulty, chatter, debug status line, admin commands,
  `InitBot`, `SetBotLoadout`, `BotRemove`), `BotSettings`, `BotBrain` + `Decide` + `Motor` (perception: FOV, line of
  sight rays, noticing over time, hearing shots/footsteps, memory, callouts; decisions; aim and spread control; cover;
  grenades; objectives), `BotNavGrid`, and the parts of `BotNetPlayer` / `ServerNetPlayer` that bots use. Bots feed
  `PlayerCmd`s into the same path as humans, as now.
- Navmesh: link **Recast** at the commit Godot 4.7.2 vendors (`thirdparty/recastnavigation`) via `cc`, and port
  Godot's source-geometry parsing for `StaticColliders` / `RootNodeChildren` and its bake (`NavMeshGenerator3D`: how
  it feeds Recast, the `NavigationMesh` settings `BotNav.Bake` sets, and how it turns the poly mesh into navigation
  polygons). Then port Godot's 4.7.2 navigation map query used by `BotNav` (`NavMap` / `nav_mesh_queries_3d.cpp`:
  closest point, polygon A*, the corridor funnel / path postprocessing, `MapGetPath` options BotNav passes) and the
  port's own closest-point C# (`BotNav` "navmesh closest point in C#"). The bake runs on a worker thread as now.
- RNG: same algorithm and seeding as the C# (§2.2), so a seeded `bots_N` replay is reproducible.
**Done when:** the navmesh polygon dump equals the oracle's for every map. `bots_N` replays bit-identically with
seeded RNG, and a human plays a 10-minute bot match on the Rust server without errors.

### Phase 13: performance and soak
- Profile with `perf` on the test machine (REWRITE.md's laptop) with 12 bots on interchange. Use the same rule as
  REWRITE.md: change only what keeps bit-exactness, and verify with the fixtures after each change.
- Work that the oracle had to spread over threads (hitbox pose evaluation, bot sight rays) runs on the rayon pool,
  with results applied in order (§4.2).
- Soak test: 6 hours, 12 players (bots + replay clients) with `live` clients joining and leaving. No growth in RSS,
  no frame over 50 ms in steady state, no disconnects.
**Done when:** the soak passes and per-frame CPU is under the oracle's (recorded with the same setup).

### Phase 14: switch-over
- `MatchServer/run.sh` runs the Rust binary (§4.3), with `SERVER_KEY` instead of the account. `MatchServer/build.sh`
  builds it (`cargo build --release -p cw-server`). `match.env.example` drops `ACCOUNT_*` and `TRANSPORT`, and gains
  `SERVER_KEY`. Update the systemd example. The Godot dedicated path is kept only for development (the oracle) and,
  for whoever still needs it, the legacy RakNet server.
- Android box (`MatchServer/README.md`, Android): cross-compile for `aarch64-linux-android` (`cargo-ndk`) and run it
  as a plain binary under the app's folder or `adb shell`. The Rust server needs only `converted/` and the map's
  data, not the 5.2 GB pck, the .NET runtime or Godot, which removes the Android open items about the pck and
  `server.args`. Measure frame time on the A55 cores with bots.
- Docs: `MatchServer/README.md` (Rust build and run), `REMASTERED.md` (parts table), `HOTSPOTS.md` (server rows),
  `PROGRESS.md` / `HISTORY.md` (log), the root `README.md` layout table.
- Keep the Godot dedicated path working as the oracle for future changes: any later game change goes into both, and
  the fixtures prove they agree.

---

## 6. Order of work and what to check at each step

| # | Deliverable | Gate |
|---|---|---|
| 0 | oracle hooks + fixtures + diff decoder | oracle deterministic on replay |
| 1 | binary, config, clock, `cw-math`, `cw-dotnet` | bit-exact maths, tick counts |
| 2 | `cw-enet` | real client connects to a stub, 10 min stable |
| 3 | `cw-wire`, `cw-net` | every fixture message round-trips |
| 4 | `cw-backend` + MasterServer `/v1` additions + list bridge | listed in the unchanged client; verify works; loaded text equals the oracle's |
| 5 | `cw-data` | `world.json` equal on every map |
| 6 | `cw-physics` (Jolt) | `MoveState` bit-identical on `walk`, `fight_dm` |
| 7 | join flow | `join_idle` identical; real client joins |
| 8 | movement + state | `walk` identical; 0 prediction drops live |
| 9 | weapons, hits, entities | `fight_dm` identical; live fight |
| 10 | modes, match flow | `te_round`, `tc_capture`, `td_plant`, `match_end` identical |
| 11 | progression, saves, moderation | `match_end`, `kicks`, `admin` identical; same stored profile |
| 12 | bots + navmesh | navmesh dump equal; seeded `bots_N` identical |
| 13 | performance, soak | 6 h soak; CPU under the oracle's |
| 14 | switch-over | `run.sh` / `build.sh` / docs / Android |

## 7. Known traps (from the code as it is)

- **The x-mirror.** The client and all of the server's state are in Godot space (x negated from the Unity data).
  Apply the mirror once, at data load (`UnitySpace`), and nowhere else. `WireSpace` is RakNet-only and not ported.
- **Godot's process order.** Host order is priority then tree order (`HostScheduler`). For players, that is the
  order their objects entered the tree, and it decides who moves and shoots first in a tick. Take it from
  `calls.jsonl`, don't assume it.
- **Disconnect ordering.** `NetNode` queues a disconnect *after* the packets of the same poll. Do the same, or the last
  RPC of a quitting player (`QuitFromClient`) is lost.
- **State schedule.** `s_NextSend += period` (not `now + period`), reset when more than a period behind. Otherwise 20
  fps frames turn 10 updates/s into ~6.7.
- **ENet throttle.** Deceleration 0 (`ThrottleConfigure(5000, 32, 0)`), or ENet drops state packets during server
  spikes and the client shows "high packet loss".
- **Dedicated-only tables.** The server must load `LoadModInfo` and `LoadWeaponModsInfo` itself (now from
  `/v1/gamedata`; the client gets them from `main_load`). Without them no weapon counts as modable and spread/recoil
  differ from the client.
- **The list row.** The client decides from HostInfo `proto` whether a host is the remaster's (ENet + Jolt) or a
  legacy one. If the bridge drops `proto`, the client tries RakNet. Send the full HostInfo the Godot server sent.
- **The anti-cheat trailer.** It is read only when `RemainingInts >= 2` and the anti-cheat switch is on. A non-zero
  counter re-arms the keepalive timer. A client that keeps sending 0 is dropped by that timer.
- **`OnPoolDespawn` resets.** `BaseNetPlayer.OnPoolDespawn` sets specific defaults (`SecondaryIndex = 127`,
  `ImmortalityTime = 2`, multipliers to 1, ...). A pooled player reused for the next join starts from those values,
  not from a fresh struct.
- **Bots don't count.** Experience and task thresholds count humans only, and bots never save a profile.
- **GC is gone, and so are its pauses.** Some timers in the C# may have been tuned around ~15 ms GC pauses. Don't
  retune anything; if a fixture differs only because the oracle's frame ran late, fix the oracle's clock mode, not the
  Rust code.
