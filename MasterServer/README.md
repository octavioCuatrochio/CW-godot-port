# MasterServer/: the remaster's own backend

What the remaster hosts centrally: **accounts and login, player profiles, the match-server list**. Match servers
(`../MatchServer/`) and players talk to it over HTTP + JSON. Independent of `../LegacyBackend/` (the original game's
API, kept for compatibility) and free to change: it is versioned under `/v1/`.

Status: works on its own and is smoke-tested route by route. **The game does not call it yet**: the port still logs in and
lists servers via the legacy web API (`--cw-net server=` -> LegacyBackend). Wiring the game and the match server to this
API is the next step.

## Run
```sh
cd ~/Desktop/CW/MasterServer && dotnet build 2>&1 | grep -E ' error |Error\(s\)'
dotnet bin/Debug/net10.0/CWMasterServer.dll --port 8080 [--data ./data] [--lan]   # loopback unless --lan
```
Plain .NET (no ASP.NET runtime needed). For the internet, put TLS in front (Caddy/nginx reverse proxy): passwords and
tokens travel in the request bodies/headers.

## Data (`data/`, private, not in git)
| file | what |
|---|---|
| `config.json` | created on first run: `protocols` listed, `serverTtlSeconds`, `officialServerKeys`, `allowCommunityServers`, `maxServersPerIp` |
| `accounts.json` | id, email, nick, PBKDF2-SHA256 password hash + salt, SHA-256 of session tokens (never the tokens) |
| `profiles/<id>.json` | each player's profile (free-form JSON for now; `version` bumps on every write) |
The server list and join tickets are in memory only (servers re-register every few seconds anyway).

## API (`/v1`)
| call | who | what |
|---|---|---|
| `GET /health` | anyone | `{ok, protocols}` |
| `POST /auth/register` `{email, password, nick}` | anyone | new account (password >= 8, nick 3-20 `[A-Za-z0-9_.-]`) |
| `POST /auth/login` `{email, password}` | anyone | `{token, id, nick}`; token valid 30 days |
| `POST /auth/logout` | player | ends that session |
| `GET /profile` | player | own full profile |
| `GET /profiles/<id>` | anyone / official server | public part (nick, level, stats) / everything |
| `PATCH /profiles/<id>` `{field: value...}` | official server | merges match results (`id`, `nick`, `version` can't be set) |
| `GET /servers[?proto=cw-enet/1]` | anyone | listed match servers (official first) with `ip`, `port`, `official` |
| `POST /servers` `{proto, port, name, map, mode, players, maxPlayers, ...}` | match server | register / heartbeat (ip = as the master sees it) |
| `DELETE /servers/<port>` | match server | unlist (same ip) |
| `POST /tickets` `{server: "ip:port"}` | player | one-use join ticket for that server, 60 s |
| `POST /tickets/redeem` `{ticket, port}` | match server | `{id, nick}` of who joined, if the ticket was for this server |

Auth: players send `Authorization: Bearer <token>`; official match servers send `X-Server-Key: <key>` (a key from
`config.json`). A request with an unknown key is refused; with no key a server is listed as a community server.

## Why it is shaped this way
- **Profiles are server-authoritative.** A player can read their profile but never write it; only official match
  servers (holding a key you issue) write match results. A modified client can't grant itself XP or items.
- **Anyone can host, only you rank.** Community servers are listed (unless `allowCommunityServers` is false) but can't
  touch profiles, so their matches are unranked.
- **Join tickets** prove to a match server who a player is, without the player handing their session token to a server
  someone else may run.
- **`proto`** is the same value the game writes for its own servers (`LegacyServers.Protocol`, `cw-enet/1`); bump it on
  an incompatible protocol change and list both while old clients are still around.
