# REMASTERED.md: the Contract Wars remaster

How the pieces of the remaster fit together: the game, its servers, and how a player's account and profile are created,
imported and stored. This is the remaster's own design; the original-game compatibility layer (`LegacyBackend/`) is kept
beside it and described where it differs.

## Parts

| Folder | What it is | Status |
|---|---|---|
| `CW_Godot/` | The game (Godot 4.7 .NET port). Also the match server when run with `--cw-dedicated`, and the launcher. | works |
| `MasterServer/` | The remaster's backend: accounts + login, player profiles, the match-server list, join tickets. Serves the game's web API too. | works; not yet behind TLS |
| `MatchServer/` | How to run a match server: config, run and build scripts. Runs `MatchServerRs/` (the Rust server); `ENGINE=godot` the game headless. | runs over MasterServer `/v1` (register, verify, gamedata, official saves) |
| `MatchServerRs/` | The Rust port of the Godot dedicated server, one native binary that needs only `converted/`. | all phases coded (2026-12-04); oracle replays and a live client match still to run |
| `LegacyBackend/` | The original game's backend rebuilt, for compatibility with the original client and servers. | works |

The game files (levels, weapons, camos) still come from the **original CDN**: the launcher downloads and converts them,
exactly as for the original client. The remaster hosts accounts/profiles/servers, not the game assets.

## The two protocols (legacy vs. new)

Everything is built so the original and the remaster run side by side:

| | Networking | Physics | Server list |
|---|---|---|---|
| Legacy (original client/servers) | RakNet 3.7 + Unity 4 NetworkView | PhysX 2.8 port | host with no `proto` |
| New (remaster) | Godot ENet | Jolt | host with `"proto": "cw-enet/1"` |

- The physics engine follows the session: a live RakNet session uses the PhysX port (so movement matches the original
  servers 1:1), everything else uses Jolt. Switch with `--cw-physics physx|jolt|auto` (auto is the default). See
  `HISTORY.md` (PHYSX).
- A match server announces its protocol in the master-server registration (`HostInfo` `proto`). The client lists legacy
  hosts only with Options > Legacy servers on, new hosts only when their `proto` matches, tags legacy rows `[Legacy]`,
  and connects each host with its own protocol.

## MasterServer

Plain .NET 10 (no ASP.NET), one port, two APIs:
- **The game's web API** (everything outside `/v1/`): login (`init`), profile `load`/`save`, shop, clans — this is
  `LegacyBackend`'s code compiled in, running on MasterServer's own account store (`MasterAccounts`). The launcher's
  "Remastered" server points here.
- **`/v1/`**: MasterServer's own JSON API (accounts, profiles, servers, tickets, import). See `MasterServer/README.md`
  for the full route list.

Data (`MasterServer/data/`, private): `accounts.json` (PBKDF2-hashed passwords, hashed session tokens, ids from
1,000,000,000 up so they never collide with original ids), `profiles/<id>.json` (each profile in the game's own `load`
format), `fresh_profile.json` (the start-fresh template), `config.json`.

### What's server-authoritative
- **Profiles**: a player can read their own profile but never write it. Only **official match servers** (holding a key
  from `config.json` `officialServerKeys`, and logging in with an account listed in `matchServerAccounts`) write match
  results. A modified client can't grant itself XP or items.
- **Community servers** may be listed (unless disabled) but can't touch profiles, so their matches are unranked.
- **Join tickets** let a match server learn who a joining player is without the player handing over their session token.

## Account creation and profile import

When a player logs in on the **Remastered** server with an email that has no account here, the game's login answers
`result 2001` (not registered) instead of silently creating one. The launcher then shows a popup:

- **Import my profile** — bring the player's progress over from the original servers. The popup states that the email and
  password entered on the login screen are used **once** to sign in to the original servers and copy the profile, and that
  only a salted hash of the password is stored (which becomes the password here). On confirm the launcher calls
  `POST /v1/auth/import` with `consent: true`; MasterServer then:
  1. signs in to the original servers with those credentials (`?action=init`, the original client's signed request),
  2. reads the profile (`?action=load`) and weapon mastery (`adm.php?q=customization/player/load`), **read-only**,
  3. creates the account with the same email + password and the imported profile (ids remapped, clan membership dropped),
  4. forgets the credentials — they are never stored or logged.
- **Start fresh** — `POST /v1/auth/register`: a new account with `fresh_profile.json`.

Either way the launcher then re-sends the game login and the player lands in the menu.

### If the email or password is wrong
If the original servers reject the credentials (wrong email/password), the popup does **not** dead-end: it says to
re-check and press Import to try again, **or** press Start fresh to create a new account with this email now — and that a
fresh account can still **import later**. Import-later is real:

- A fresh account that has never imported can import into itself with `POST /v1/account/import` (Bearer token from
  `/v1/auth/login`, `consent: true`, and the original credentials, used once). It copies the original profile into the
  existing account and marks it imported (one import per account; one import per original account overall).
- The launcher offers this automatically: an account it created fresh is remembered (`launcher.json` `importPending`), and
  the next time that email logs in here the launcher offers the import again, before the game loads the profile.

Rate limit: imports are capped per IP per hour (`config.json` `importsPerIpPerHour`), so MasterServer can't be used as a
password-guessing proxy for the original servers.

### Can a profile be copied without the password?
No. The original servers gate every profile read on a session, and a session only comes from a password login
(`?action=init`). Verified against the live server: `idload` by user id (even with the player's `hash`) is refused
(`{"result":666}`), and `load`/`overview`/`awh`/`profileLink` without a session return `Session expired!`. There is a
newer JWT API (`GET /api/account/profile_stats`, Symfony + Lexik, RS256) that returns the token owner's profile, but it is
still password-gated (the token is issued by a password login and is bound to the account's email) and returns a reshaped
subset. The password, used once with consent, is what proves a profile is the player's — which is also why a by-id copy is
not offered (anyone could claim anyone's progress).

## Match servers

One match per process: the game headless (`--cw-dedicated`), same code as the client. `MatchServer/run.sh` runs it from a
`match.env` (map, port, players, protocol, account, backend); `MatchServer/build.sh` exports a standalone binary. The
dedicated server logs in by itself. `BACKEND` points at MasterServer (with the server's account in `matchServerAccounts`)
or at LegacyBackend for offline tests. See `MatchServer/README.md`.

### Bots
A match server can keep server-side bots in the game (`BOTS=` in `match.env`): they fill empty slots and leave as humans
join, play every mode's objective, and perceive only what a player could (line of sight, hearing, being hit, team
callouts). Bots never count towards the players needed for experience, and never save. How they work: [`BOTS.md`](BOTS.md); running them: `MatchServer/README.md` (Bots).

## What you host for the remaster

1. **MasterServer** — accounts/login, profiles, the server list.
2. **Game files** — served from the original CDN (the launcher downloads and converts them).
3. **Official match servers** (optional) — the only ones that can save progress; the community can host unranked ones.
4. **LegacyBackend** — only if you also want to keep serving the original client.

## Open items before going live

- **TLS.** The game talks plain `http://`, so passwords travel unencrypted. Put a TLS reverse proxy (Caddy/nginx) in front
  of MasterServer before it faces the internet.
- **Fresh-account starting values.** The original new-player profile was never recorded, so `fresh_profile.json` keeps the
  seed account's money and unlocks. Set the remaster's starting values there.
- **Recorded-data replay.** Game-API reads that nothing handles are answered from recorded data (as in LegacyBackend). On
  a public server, recorded per-player answers could leak the recorded account's data to other players — audit before
  exposing.
- **MatchServer `/v1`.** The match server still registers through the game API; the `/v1` heartbeat, official key and join
  tickets are not wired into the game yet.

See `HISTORY.md` for the detailed, dated record of each piece.
