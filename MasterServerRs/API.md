# MasterServerRs: data and API

What the remaster hosts centrally: **accounts and login, player profiles, the match-server list**. Match servers
(`../MatchServerRs/`) and players talk to it over HTTP + JSON. Independent of `../LegacyBackend/` (the original game's
API, kept for compatibility) and free to change: it is versioned under `/v1/`. How to run it: `README.md`; what it
protects against on a public server: `HARDENING.md`.

It serves the game directly: one port, two APIs.
- **The game's own web API** (everything outside `/v1/`): login (`init`), profile `load`/`save`, shop, clans... the
  same answers as LegacyBackend's code, on this server's account store instead of LegacyBackend's. The launcher's
  "Remastered" server points here.
- **`/v1/`**: this server's own JSON API (below).

Differences from LegacyBackend's account handling: an unknown email does **not** create an account (the game's login
answers `result 2001`, and the launcher asks the player to import or start fresh); requests without a session get no
account (LegacyBackend falls back to the first account); passwords are PBKDF2 hashes, not SHA-256.

## Data (`data/`, private, not in git)
| file | what |
|---|---|
| `config.json` | created on first run: `protocols`, `serverTtlSeconds`, `officialServerKeys`, `matchServerAccounts`, `allowCommunityServers`, `maxServersPerIp`, `originalApi`, `originalVersion`, `importsPerIpPerHour`, `welcomeLoginPopup` (a message for logged-in players, shown as a banner on top of the main menu for 30 s; empty = none; read on each `/welcome`, so it can change without a restart) |
| `accounts.json` | id (from 1,000,000,000, above every original id), email, nick, PBKDF2-SHA256 password hash + salt, SHA-256 of the /v1 tokens and of the game's sessionHash, original user id if imported |
| `profiles/<id>.json` | each player's profile in the game's own `load` format (+ `server_mastering`, `imported_from`) |
| `fresh_profile.json` | what "start fresh" gives: made on first run from the seed profile with all progress reset. **Edit its money and unlocks** (`data.cr`, `gp`, `sp`, `weapons`...): the original servers' new-player values were never recorded, so they are the seed's |
| `world.json`, `misses.jsonl` | clans; game-API requests nothing answered (as in LegacyBackend) |
The server list and join tickets are in memory only (servers re-register every few seconds anyway).

## API (`/v1`)
| call | who | what |
|---|---|---|
| `GET /health` | anyone | `{ok, protocols}` |
| `GET /welcome` | anyone | `{message}`: config.json's `welcomeLoginPopup` (`""` = none); the client shows it as a banner on the main menu |
| `POST /auth/register` `{email, password, nick?}` | anyone | start fresh: new account with `fresh_profile.json` (nick defaults to the email's name) |
| `POST /auth/import` `{email, password, consent: true}` | anyone | import from the original servers (below); the account gets the same email + password |
| `POST /auth/login` `{email, password}` | anyone | `{token, id, nick}`; token valid 30 days; unknown email: 404 `code 2001` |
| `POST /auth/logout` | player | ends that session |
| `GET /profile` | player | own full profile (game format) |
| `GET /profiles/<id>` | anyone / official server | public part (nick, level, stats) / everything |
| `PATCH /profiles/<id>` `{data: ..., stats: ...}` | official server | replaces those top-level parts (`user_id`, `imported_from` can't be set) |
| `GET /servers[?proto=cw-enet/1]` | anyone | listed match servers (official first) with `ip`, `port`, `official` |
| `POST /servers` `{proto, port, name, map, mode, players, maxPlayers, ...}` | match server | register / heartbeat (ip = as the master sees it) |
| `DELETE /servers/<port>` | match server | unlist (same ip) |
| `POST /tickets` `{server: "ip:port"}` | player | one-use join ticket for that server, 60 s |
| `POST /tickets/redeem` `{ticket, port}` | match server | `{id, nick}` of who joined, if the ticket was for this server |

### Match server routes (`/v1`, used by `MatchServerRs`'s `cw-backend`)
A server is a "listed caller" when its ip (as the master sees it) + the `port` it sends (query `?port=` or body `port`) is in the
server list. Official = `X-Server-Key` from `officialServerKeys`.

| call | who | what |
|---|---|---|
| `POST /servers` `{proto, port, ..., hostInfo: {...}}` | match server | as above, and `hostInfo` = the exact HostInfo JSON the Godot server registers (`Peer.Info.ToJSON()`, proto `cw-enet/1`). The game API's `ms/?action=list` and `?action=gethosts` (zlib `{updated, hosts}`) then include every such server's `hostInfo` with `ip` and `port` as the master saw them, so the client lists it like the Godot server |
| heartbeat | match server | repeat `POST /servers` at least twice per `serverTtlSeconds` (answer carries `ttl`); a server that stops drops off both lists |
| `DELETE /servers/<port>` | match server | unlist on shutdown |
| `POST /players/verify` `{id, hash, port}` | listed server, official or not | `{id, nick, permission}` when `hash` equals the account's `AuthHash` (the game's `HashID`; constant-time compare); 404 otherwise; 403 if the caller is not listed. Replaces `idload&hash=` |
| `GET /profiles/<id>` | official key / listed server / anyone | official: the exact text `idload` returns (`Profile.Load`). Listed community server (`?port=`): the same format minus `imported_from`, `server_clans`, `server_mastering` and `data.{email,mail,social_id,hash,sessionHash,password}` (so `UserInfo.Read` parses it unchanged; the game's mastering comes from the next route). Anyone else: the public part |
| `GET /profiles/<id>/mastering` | official key / listed server | the text of `adm.php?q=customization/server/load/<id>`; 404 where that answers NULL; 403 otherwise |
| `POST /profiles/<id>/save` | official only (403 otherwise) | body = what `idsave` takes (zlib / plain / `json=`), merged by the same `Profile.Save`; answers `{"result":0}` or `{"result":1}` |
| `POST /profiles/<id>/mastering` | official only (403 otherwise) | body of `adm.php?q=customization/player/save`; answers `{"result":0}` and, as the game API does for that call, keeps nothing (no merge code exists for it) |
| `GET /gamedata/<name>` | anyone | the recorded `adm.php?q=<name>` answer, bytes as recorded (e.g. `setting/getGlobals`); 404 if not recorded |

Tests for these routes: `target/release/cw-master-server --selftest` (in process, no sockets, throw-away data dir; exit code 0 = all pass).

Auth: players send `Authorization: Bearer <token>`; official match servers send `X-Server-Key: <key>` (a key from
`config.json`). A request with an unknown key is refused; with no key a server is listed as a community server.

## Importing a profile from the original servers
The launcher's login on "Remastered" answers 2001 for an email nobody registered. The launcher then shows a popup:
**Import my profile** (explains that the email + password are used once to copy the profile, and stored here only as a
salted hash) / **Start fresh** / Cancel. Import calls `/v1/auth/import` with `consent: true`; this server then:
1. signs in to the original servers with them (`?action=init`, the original client's signed request),
2. reads the profile (`?action=load`) and weapon mastery (`adm.php?q=customization/player/load`), read-only,
3. creates the account with the same email + password and the profile (ids remapped, clan membership dropped),
4. forgets the credentials (never stored or logged; the game-API error log prints paths only).
One import per original account (its user id is remembered), `importsPerIpPerHour` attempts per IP (so this server is
not a password-guessing proxy for the original one). Then the launcher sends the game's login again.

## Why it is shaped this way
- **Profiles are server-authoritative.** A player can read their profile but never write it; only official match
  servers (holding a key you issue) write match results. A modified client can't grant itself XP or items.
- **Anyone can host, only you rank.** Community servers are listed (unless `allowCommunityServers` is false) but can't
  touch profiles, so their matches are unranked.
- **Join tickets** prove to a match server who a player is, without the player handing their session token to a server
  someone else may run.
- **`proto`** is the same value the game writes for its own servers (`LegacyServers.Protocol`, `cw-enet/1`); bump it on
  an incompatible protocol change and list both while old clients are still around.
