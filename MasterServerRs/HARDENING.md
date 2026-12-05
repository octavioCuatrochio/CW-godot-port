# Running MasterServerRs as a public server

What a public master server needs, item by item: what the risk was, what the server does about it now, and what is
left for whoever runs it. Every protection is on by default. `--csharp-compat` turns off the ones that change answers
(how the former C# server behaved; it was used to compare the two byte for byte). Never run a server for players
with it.

`--selftest` (or `cargo test`) has one check per protection.

## Checklist

1. Build: `cargo build --release` (one binary, `target/release/cw-master-server`).
2. Scrub the archive: `python3 -I tools/scrub_archive.py archive.jsonl <root>/CW_Godot/data/server/archive.jsonl` (item 2).
3. Put `profile_local.json` (the seed of new players' profiles) next to it; review `data/fresh_profile.json` after the
   first start (starting money and unlocks).
4. In `data/config.json`: `officialServerKeys` = long random keys (`openssl rand -hex 32`, one per official match
   server); `allowCommunityServers` = `false` unless you want community servers listed (item 7).
5. Run it under systemd as its own user, loopback only, behind Caddy: `deploy/cw-master.service`, `deploy/Caddyfile`
   (items 4, 5, 11).
6. Back up `data/` daily: `deploy/backup.sh` (item 11).
7. Publish a privacy note: `deploy/PRIVACY.template.md` (item 12).
8. Players: in `launcher.json`, the server's `address` = `https://your.domain` (item 4). Official match servers:
   `--cw-net server=https://your.domain` and `CW_SERVER_KEY` (MatchServerRs).

## 1. Players could give themselves money, XP and levels

The client's own `?action=save` (SaveProfile: `UserInfo.ToJSON(WPAK: false)`) sends the whole `data` part of the
profile, `cr`, `gp`, `currentXP`, `permission` and the rest included, and the server merged it as it came. A modified
client could save `gp: 999999`. The C# server does the same.

Now (`Profile::save_client`, src/profiles.rs) only what a player picks in the menus is taken from it:
- the suits' names and loadouts (`info<n>`: `suitName` up to 32 characters, `chosenPistol` / `chosenGun` only as an
  owned weapon (`unlocked`) or none (127), `WtaskStates` as booleans), never a suit's `unlocked`,
- the selected suit (`suitNameIndex`), only an unlocked one,
- `settings` (up to 16 KB) and `class`.

Money, XP, unlocks, skills, weapons, contracts and stats change only through this server's rules (the shop, roulette,
clans: `src/rules.rs`, `src/clans.rs`) and saves from official match servers (`X-Server-Key`). The client gets
`{"result":0}` either way, as before.

## 2. The recording account's secrets went to every player

The recordings (`archive.jsonl`) and the seed profile come from one real account: whoever recorded them.
- Every profile carried that account's `hops_secret_key`. Now a profile is served without `hops_secret_key`,
  `hops_roulette_prize_key` and `xsolla_token`, and a profile not imported from the original servers shows no
  `social` identity (`profiles::scrub`). New fresh profiles are made without them.
- Every login answer carried the recorded `ss` (`AuthData.sharedSecret`). Now each login gets its own random `ss`.
- Anyone, without logging in, got any recorded answer as a fallback. Now without a session only the game's tables are
  replayed (`adm.php?q=setting/...`, `customization/client/...`) and files that are not API calls; every other
  recording only reaches logged-in players (`game::global_recording`). `/v1/gamedata/` serves only those tables too.
- `archive.jsonl` itself holds that account's email and plaintext password (the URLs of the recorded logins). The
  server never sends them anywhere, but on a public machine that is a credential at rest:
  `tools/scrub_archive.py` writes a copy without them (parameter values, cookies, the session fields of the recorded
  login answers), and the server warns at startup when its archive still has them.

What logged-in players can still get is the recorder's answer to calls nothing here implements (they show up in
`data/misses.jsonl` when nothing answers). Review that list in your archive before opening the server.

## 3. One request could stop the whole server

`Content-Length: 99999999999` made the server allocate that much memory and the process died; there were no read
timeouts, no header limits, no connection limit, and `Transfer-Encoding` was ignored (behind a proxy that forwards
chunked bodies, a body could be read as a second request). Now (`src/http.rs`):

| limit | value |
|---|---|
| request line, each header line | 8 KB (431) |
| all headers | 32 KB, 100 lines (431) |
| body (`Content-Length`) | 1 MiB (413), checked before anything is allocated; profiles are ~20 KB |
| decompressed save (zlib) | 4 MiB, so a small zlib bomb cannot expand to gigabytes |
| a whole request (line, headers, body), and the keep-alive idle time | 30 s, then the connection closes |
| connections | 1024 in all, 32 per client address (not counted for a trusted proxy's own connections) |
| `Transfer-Encoding` | refused (501); two different `Content-Length` values refused (400) |
| a malformed request line | 400 |

## 4. Passwords travelled in plain text

The game logs in with `?action=init&email=...&password=...` (the password in the URL), the launcher sends passwords to
`/v1/auth/...`, and match servers send `X-Server-Key`. Without TLS anyone on the path reads them. Now:
- **The server runs behind a TLS reverse proxy** (`deploy/Caddyfile`: Caddy gets and renews the certificate itself).
  The server binds to loopback (no `--lan`).
- **The game client takes `https://` addresses**: a `launcher.json` server `address` (or `--cw-net server=`) of
  `https://your.domain` is used as given. Godot's HTTP client does TLS. Over https the client no longer sends the
  original game host as `Host` (the proxy picks the site by it) (`CW_Godot/src/Port/WebArchive.cs`, `BaseUrl`).
  `host:port` addresses stay plain http, for local and LAN servers.
- **Match servers take `https://` masters**: `cw-backend` now builds its HTTP client with TLS
  (`MatchServerRs/crates/cw-backend/Cargo.toml`).
- **The proxy must not log passwords**: the Caddyfile's log drops the `password`, `email`, `hash` and `sig` query
  values and the `X-Server-Key` header (Caddy already hides `Authorization` and `Cookie`).

## 5. Behind a proxy every request seemed to come from the proxy

The server uses the client's address for the match servers' address in the host list (players would get
`127.0.0.1`), for checking which listed server calls verify, community profile reads and ticket redeem,
`maxServersPerIp`, and every rate limit. Now `--trusted-proxy <ip>` (repeatable; `127.0.0.1` for a proxy on the same
machine) makes the server read `X-Forwarded-For`, from those addresses only: the client is the right-most entry that
is not a trusted proxy (entries left of it are written by the client and can be anything). Connections from anywhere
else keep their own address, whatever the header says.

## 6. Unlimited password guessing

A login, a registration and an import each cost a PBKDF2 check (210,000 rounds); only imports were limited. Now
(`accounts::Guard`):

| what | limit | answer |
|---|---|---|
| password logins (`/v1/auth/login`, the game's `init`, account deletion) per client address | 30 / 10 min | 429 / `init` result 1006 |
| wrong passwords per account | 10 / 15 min, then that account refuses logins until the window passes | 429 / 1006 |
| new accounts per address | 5 / hour | 429 |
| imports from the original servers per address | `importsPerIpPerHour` (5) / hour, as before | 429 |
| password checks running at once | one per CPU core (the rest wait), passwords hashed up to 1 KB | |
| open join tickets per account | 10 | 429 |

The limits are kept in memory (a restart clears them) and the maps they use drop idle entries.

## 7. Community servers

They are allowed by default (`allowCommunityServers`), and what they sent went unchecked into every player's host
list; any of them could read any player's profile in the game format. Now:
- `hostInfo` keeps only the fields of the game's `HostInfo` (name, counts, map, mode, flags, `proto`, `platform`;
  `password` is a yes/no flag there) with strings of up to 64 characters, numbers and booleans; the other listing
  fields too. At most 500 community servers are listed at once (and `maxServersPerIp` per address, as before).
- A community server gets a player's profile in the game format (and their mastering) only for a player it verified
  (`/v1/players/verify`) or redeemed a ticket for in the last 12 hours, so only players who joined it. Others get the
  public part (nick, level, kills...) that anyone gets. The Rust match server always verifies before it loads, so
  nothing changes for it.
- Recommended for a first public run: `"allowCommunityServers": false` until you want them.

## 8. The HashID never changed

The game's `HashID` (the `hash` of the login answer) is what a player hands to every match server they join;
`/v1/players/verify` accepted it everywhere, forever, so a community server could keep it and pass as that player on
other servers. Now every game login gives a new one (`Accounts::game_login`): what a server kept stops working at the
player's next login. Nothing changes in the client or the match servers.

## 9. Things that grew without limit

| what | cap |
|---|---|
| game sessions (PHPSESSID) | end after 7 days unused or when the account is deleted; 5 per account (the least recently used go first) |
| /v1 sessions | 30 days, as before; 10 per account (the oldest go first) |
| the import and rate-limit maps | idle entries are dropped |
| watch list (`wl_add`) | player ids only (digits), 100 per player |
| clan text | tag 8, name 32, colour 16, link 256, message 512 characters |
| clan transactions | the 500 newest |
| suits (`save_suits`) | numeric weapon and slot, up to 64 short scalar fields |
| nick colour | `RRGGBB` hex only, so no markup in every other player's game |
| `misses.jsonl` | stops growing at 64 MB |
| new nicks | letters, digits, `_ - .`, 3-20 characters (as before) |

## 10. Logs

A miss used to print the full URL and the first 200 bytes of the body: an `init` that reached it would have logged
a password. Now a miss logs the path and query with the values of `password`, `email`, `pass`, `hash`,
`sessionHash`, `token`, `sig` and `secret` replaced by `*`, and only the body's length, in the log and in
`misses.jsonl`. The `/v1` log never had bodies. Logs go to stderr (journald with the systemd unit) and to
`data/logs/master-YYYY-MM-DD.log`, kept `--log-keep-days` days (30 by default; they hold client addresses, so match it
to what the privacy note promises). Accounts appear there by id, never by email.

## 11. Running it

- **Files are private**: the server sets umask 077, so `accounts.json`, profiles and logs it writes are readable only
  by its own user.
- **Profile writes are atomic** (a temporary file, then a rename), so a crash never leaves a cut profile. The C#
  server writes in place. `accounts.json`, `world.json` and `fresh_profile.json` already were atomic.
  `accounts.json` is rewritten on every login (sessions live in it); fine for thousands of accounts.
- **Under systemd as its own user**, loopback only, with the filesystem read-only except `data/`
  (`deploy/cw-master.service`):

  ```sh
  sudo useradd --system --home /var/lib/cw-master --shell /usr/sbin/nologin cwmaster
  sudo install -d -o cwmaster -g cwmaster -m 700 /var/lib/cw-master
  sudo install -D -m 755 target/release/cw-master-server /opt/cw-master/cw-master-server
  # the scrubbed archive and the seed profile:
  sudo install -D -m 644 scrubbed.jsonl /opt/cw-master/root/CW_Godot/data/server/archive.jsonl
  sudo install -D -m 644 profile_local.json /opt/cw-master/root/CW_Godot/data/server/profile_local.json
  sudo cp deploy/cw-master.service /etc/systemd/system/ && sudo systemctl enable --now cw-master
  ```
- **Startup warnings**: an `officialServerKeys` entry shorter than 32 characters; `--lan` without
  `--trusted-proxy`; an archive with credentials in it.
- **Backups**: `deploy/backup.sh` copies `data/` to a dated, compressed archive and keeps 14. Run it from cron or a
  systemd timer, and copy the backups off the machine.
- **Only one server per data dir at a time**: it keeps accounts, profiles and clans in memory.

## 12. Privacy

The server keeps emails, password hashes, profiles and, for imports, uses a player's original-server credentials once
(with their consent, never stored). Now:
- `GET /v1/account` (logged in): everything kept about the account: id, email, nick, creation date, the original
  account it was imported from, and the profile. No password hash, no session secrets.
- `POST /v1/account/delete` `{"password": "..."}` (logged in, the password again so a stolen session alone cannot do
  it): the account, its profile file, its sessions and game sessions, its clan membership and its join requests go
  for good. A leader of a clan with other members must hand it over first (409). Example:

  ```sh
  T=$(curl -s https://your.domain/v1/auth/login -d '{"email":"me@example.com","password":"..."}' | jq -r .token)
  curl -s https://your.domain/v1/account/delete -H "Authorization: Bearer $T" -d '{"password":"..."}'
  ```
  The launcher has no button for it yet.
- `deploy/PRIVACY.template.md`: a privacy note to fill in (who runs the server, what is kept, why, for how long, how
  to delete, contact) and publish where players see it.
- Backups keep deleted accounts until they rotate out (14 days with `deploy/backup.sh`): say so in the note.

## What these protections don't cover

- **The game's own rules are trusted as recorded**: prices and rewards come from the recorded tables
  (`setting/...`); the match servers' saves (official only) are taken as they come, like the original's `idsave`.
- **The unknown-email answer** (`init` result 2001, `/v1/auth/login` 404) tells whether an email has an account: the
  launcher's import / start-fresh flow needs it. Rate limits slow down checking many emails, but don't stop it.
- **No email verification**: anyone can register any address (5 per hour per address).
- **Denial of service at scale** (many addresses) is beyond one process: put the proxy behind a provider that
  absorbs it if that matters.
