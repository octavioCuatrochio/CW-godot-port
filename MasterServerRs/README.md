# MasterServerRs/: the master server in Rust

A port of `../MasterServer/` to Rust: one native binary, no .NET, same port layout, same data dir, same answers. Like the
C# server it serves two APIs on one port:
- **`/v1/`**: its own JSON API (accounts and login, player profiles, the match-server list, profile import from the
  original servers). `MasterServer/README.md` describes every route; they answer the same here.
- **everything else: the game's web API** in its original format, the part the C# server compiles in from
  `../LegacyBackend/src`: the client's login (`?action=init`, the PHPSESSID session), `load`/`save`, the shop and
  progression rules (`LegacyBackend/RULES.md`: SP, kits, sets, weapons, repairs, rents, skills, boxes, contracts, votes,
  roulette, watch list), weapon mastering, camos and suits (`adm.php?q=customization/player/...`), clans (`clans.php`,
  `data/world.json`), the host list (`?action=gethosts`, `ms/?action=list`: the `hostInfo` of every `/v1`-listed
  server), the recorded original answers for everything else, and `data/misses.jsonl` for what nothing answers. It runs
  on MasterServer's account store, as the C# server does (registered accounts only, unknown email = result 2001).

**Not ported: the legacy match servers' calls.** `ms/?action=register|unregister`, `idload`/`idsave`,
`adm.php?q=customization/server/load/<id>` and `customization/player/wtask/server_unlock/...` are only made by the
Godot match server (`--cw-dedicated`) logged in with a `matchServerAccounts` account. Here they answer
`{"result":1,"error":"legacy match-server call: ..."}`: match servers use `/v1` (`MatchServerRs`'s `cw-backend`). So
the Godot match server (the oracle) still needs the C# MasterServer or LegacyBackend; players and Rust match servers
don't. Nor LegacyBackend's own program (its CDN mirror, offline accounts): the C# MasterServer doesn't serve those
either.

Both servers use the **same data dir format**, so they can take turns on one `data/` (not at the same time: each
keeps profiles, sessions and clans in memory).

## Run
```sh
cd ~/Desktop/CW/MasterServerRs && cargo build --release
target/release/cw-master-server --port 8080 [--data ./data] [--root ~/Desktop/CW] [--lan]   # loopback unless --lan
target/release/cw-master-server --selftest     # the /v1 routes in process (also: cargo test)
tools/diff_csharp.sh [outdir]                   # against the C# server (below)
```
Same switches as the C# server. `--data` defaults to `data/` next to the binary; `--root` is the repo, for
`CW_Godot/data/server/archive.jsonl` (the recorded game data behind `/v1/gamedata/` and the first mastering state) and
`profile_local.json` (the seed of `fresh_profile.json`). `data/config.json` has the same settings
(`matchServerAccounts` is kept but unused: it is for the legacy match servers' calls).

## Same files, same bytes
The data dir is the C# server's (`MasterServer/README.md`, Data): `config.json`, `accounts.json` (PBKDF2-SHA256,
210,000 iterations, same salts and hashes), `profiles/<id>.json`, `fresh_profile.json`. JSON is written the way
System.Text.Json writes it (`src/json.rs`): strings escaped like its default encoder (`"` as `\u0022`, `&`, `'`, `+`, `<`, `>`, the backtick
and every non-ASCII character as `\uXXXX`), numbers kept as parsed, objects in order, `accounts.json`/`config.json`
indented with 2 spaces, dates as .NET writes them. So answers and files are byte-identical to the C# server's;
`tools/diff_csharp.sh` checks it: two copies of one data dir (accounts made by both servers, a few synthetic test
recordings added to the archive for mastering, suits, camos, recorded clans and ratings), then
- the same ~60 `/v1` requests to each (server list, verify, the three profile views, saves in zlib and `json=` with
  non-ASCII text, PATCH, game data, auth errors, unlisting),
- the same ~110 game API requests to each, interleaved (logins right and wrong, load/save, every shop rule with
  success and failure, the float repair math, discounts, rents, skill resets, boxes, contracts, votes, mastering, camos,
  suits, three players through clan create / transfer / requests / roles, host lists, recorded answers, a miss),

and compares every answer (per-login secrets masked), every profile file, `fresh_profile.json`, `config.json`,
`world.json` and `misses.jsonl` (dates masked) byte for byte, and `accounts.json` without the random session secrets;
every account then logs in on both servers. The roulette spin is random, so it is checked in `--selftest` instead.

One known difference: a number written with an exponent but no sign (`1e5`) comes back as `1e+5` (serde_json's
number parser adds the sign; the recorded game data has none).

## Code
| file | C# | what |
|---|---|---|
| `src/main.rs` | `Program.cs` | switches, startup, `/v1` vs game API |
| `src/game.rs` | LegacyBackend `Api.cs` | the game API: login, load/save, host list, recorded answers, misses |
| `src/rules.rs` | LegacyBackend `Rules.cs` | shop, progression, roulette, mastering, camos, suits |
| `src/clans.rs` | LegacyBackend `Clans.cs` | clans.php, world.json |
| `src/v1.rs` | `Api.cs` | every `/v1` route, tickets, import rate limit |
| `src/accounts.rs` | `Accounts.cs` | accounts.json, passwords, /v1 sessions, the game login |
| `src/profiles.rs` | `MasterAccounts.cs`, LegacyBackend `Profile.cs` | profile files, load (contracts period), idsave merge, mastering state, fresh profile |
| `src/servers.rs` | `ServerList.cs` | the match-server list, heartbeat TTL |
| `src/original.rs` | `OriginalServers.cs` | reading a profile from the original servers (HTTPS, signed requests) |
| `src/archive.rs` | LegacyBackend `Archive.cs`, `GameData.cs` | the recorded answers, their matching, the game tables |
| `src/config.rs`, `src/http.rs`, `src/json.rs`, `src/util.rs` | `Config.cs`, `Http.cs`, System.Text.Json, .NET | settings, HTTP/1.1 server, JSON writer, time/hash helpers |
| `src/selftest.rs` | `SelfTest.cs` | `--selftest` |
