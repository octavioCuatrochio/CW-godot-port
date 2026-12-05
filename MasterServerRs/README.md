# MasterServerRs/: the master server

The remaster's backend: accounts and login, player profiles, the match-server list. One native binary (a Rust port of
the former C# MasterServer, removed 2026-12-05), plus what a public server needs (**`HARDENING.md`**: the client's save can't give money, no recorder's secrets served, limits
on requests, logins and text, TLS proxy support, account export and deletion). It serves two APIs on one port:
- **`/v1/`**: its own JSON API (accounts and login, player profiles, the match-server list, profile import from the
  original servers). `API.md` describes every route, the data dir and the import. Also:
  `GET /v1/account` (everything kept about the logged-in account) and `POST /v1/account/delete` `{password}`.
- **everything else: the game's web API** in its original format, as `../LegacyBackend/src` answers it: the client's login (`?action=init`, the PHPSESSID session), `load`/`save`, the shop and
  progression rules (`LegacyBackend/RULES.md`: SP, kits, sets, weapons, repairs, rents, skills, boxes, contracts, votes,
  roulette, watch list), weapon mastering, camos and suits (`adm.php?q=customization/player/...`), clans (`clans.php`,
  `data/world.json`), the host list (`?action=gethosts`, `ms/?action=list`: the `hostInfo` of every `/v1`-listed
  server), the recorded original answers for everything else, and `data/misses.jsonl` for what nothing answers. It runs
  on this server's account store (registered accounts only, unknown email = result 2001).

**Not ported: the legacy match servers' calls.** `ms/?action=register|unregister`, `idload`/`idsave`,
`adm.php?q=customization/server/load/<id>` and `customization/player/wtask/server_unlock/...` are only made by the
Godot match server (`--cw-dedicated`) logged in with a `matchServerAccounts` account. Here they answer
`{"result":1,"error":"legacy match-server call: ..."}`: match servers use `/v1` (`MatchServerRs`'s `cw-backend`). So
the Godot match server (the oracle) needs LegacyBackend; players and Rust match servers don't. Nor LegacyBackend's own
program (its CDN mirror, offline accounts).

## Run
```sh
cd ~/Desktop/CW/MasterServerRs && cargo build --release
target/release/cw-master-server --port 8080 [--data ./data] [--root ~/Desktop/CW] [--lan] [--trusted-proxy IP]...
                                 [--log-dir DIR|off] [--log-keep-days 30]
target/release/cw-master-server --selftest     # /v1, the game API's protections, in process (also: cargo test)
python3 -I tools/scrub_archive.py in.jsonl out.jsonl   # an archive without the recorder's credentials (HARDENING.md)
```
`--trusted-proxy <ip>` (the reverse proxy whose `X-Forwarded-For` names the
client: HARDENING.md); `--csharp-compat` (tests only) drops the protections that change answers, as the C# server behaved. A public server: `HARDENING.md` and `deploy/` (Caddy, systemd, backups, a privacy note). `--data` defaults to `data/` next to the binary; `--root` is the repo, for
`CW_Godot/data/server/archive.jsonl` (the recorded game data behind `/v1/gamedata/` and the first mastering state) and
`profile_local.json` (the seed of `fresh_profile.json`). `data/config.json` has the same settings
(`matchServerAccounts` is kept but unused: it is for the legacy match servers' calls).

## Logs
Every log line goes to stderr and to `data/logs/master-YYYY-MM-DD.log` (`--log-dir DIR`, `off` for stderr only;
`--log-keep-days N`, default 30, 0 = keep all), stamped with the local date and time; one file per day, older ones are
deleted. Accounts appear by id and nick, never by email; passwords and tokens are never logged (HARDENING.md, 10).

| prefix | what |
|---|---|
| `[master]` | startup: version, accounts, official keys, community servers allowed or not, trusted proxies, warnings |
| `[v1]` | every `/v1` request: method, path, status, client address, time taken (a match server's successful heartbeat is left out) |
| `[v1] login`, `[game] login` | logins and refusals (wrong password, unknown email, too many attempts), with account and address |
| `[servers]` | a match server listed, unlisted, or dropped because its heartbeat stopped |
| game API lines | `GET /path action [account] -> local / recorded` with the client address; `MISS` for what nothing answered |
| `ERROR`, `PANIC` | a failed file write, a request that panicked (the server keeps running) |

## Files
The data dir (`API.md`, Data): `config.json`, `accounts.json` (PBKDF2-SHA256, 210,000 iterations), `profiles/<id>.json`,
`fresh_profile.json`, `world.json`, `misses.jsonl`. It is the C# server's format, byte for byte: JSON is written the
way System.Text.Json writes it (`src/json.rs`): strings escaped like its default encoder (`"` as `\u0022`, `&`, `'`,
`+`, `<`, `>`, the backtick and every non-ASCII character as `\uXXXX`), numbers kept as parsed, objects in order,
`accounts.json`/`config.json` indented with 2 spaces, dates as .NET writes them. A data dir from the C# server works
unchanged. One known difference: a number written with an exponent but no sign (`1e5`) comes back as `1e+5`
(serde_json's number parser adds the sign; the recorded game data has none).

## Code
| file | ported from | what |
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
| `src/config.rs`, `src/http.rs`, `src/json.rs`, `src/util.rs` | `Config.cs`, `Http.cs`, System.Text.Json, .NET | settings, HTTP/1.1 server (limits, deadlines, trusted proxies), JSON writer, time/hash helpers, rate limiter |
| `src/selftest.rs` | `SelfTest.cs` | `--selftest`, one check per HARDENING.md protection |
