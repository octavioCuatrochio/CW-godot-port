# The home server

How the CW servers run on the home server, what was changed to make it safe to open to the internet, and what is
left. Last updated 2026-12-05. For what the master server itself protects against, see `MasterServerRs/HARDENING.md`.
No passwords are in this file.

| | |
|---|---|
| Machine | HP notebook, Linux Mint 22.3 (Ubuntu 24.04 "noble" base), Wi-Fi (`wlo1`) |
| LAN address | `192.168.1.46` |
| Login | `ssh homeserver@192.168.1.46` (key login works; the user has sudo) |
| Router | Huawei ONT at `192.168.1.1`, admin user `admin` (the login page hides the user field) |
| Public address | `https://cwremastered.duckdns.org` (DuckDNS, points at the home's public IP) |

## Status

| | |
|---|---|
| Master server | Rust (`cw-master`), systemd service, `127.0.0.1:8080` only, behind Caddy (`--trusted-proxy 127.0.0.1`) |
| HTTPS (Caddy) | on, `https://cwremastered.duckdns.org`, Let's Encrypt certificate (renewed by Caddy); http redirects to https |
| Match servers | two, official (server key), systemd `cw-match@terminal` (UDP 27015, map terminal) and `cw-match@bay7` (UDP 27016, map bay7), from `~/cw/MatchServerRs` |
| Firewall | ufw on: 80, 443, UDP 27015 and 27016 from anywhere; SSH from the LAN only |
| Router | UPnP off; forwards TCP 80, 443 and UDP 27015, 27016 to `.46`; no DMZ |
| Automatic security updates | on, Ubuntu security archive and Caddy included |
| Backups | daily, 04:15 |
| DuckDNS updater | systemd timer, every 5 minutes |

**Open to the internet** since 2026-12-05. Players everywhere, the LAN included, use `https://cwremastered.duckdns.org`
(the router loops LAN connections to its own public address back in; tested). `192.168.1.46:8080` no longer answers.

## Router (192.168.1.1)

Changed on 2026-12-05:
- **UPnP turned off** (Forward Rules → UPnP). It was on: any program or device on the network could open ports to
  the internet by itself. Side effect: some games or voice chat may report a "strict NAT"; add a manual forward
  for that device if needed.
- **Four port forwards deleted**, all TCP/UDP to port 80 of: 8080 → `192.168.1.230`, 8081 → `.231`,
  8082 → `.232`, 8083 → `.233` (unknown devices, likely cameras or a recorder).
- DMZ: was already off.

Added the same day, all to `192.168.1.46`, on the PPPoE connection: `CW-web` (TCP 80 and 443, Caddy) and
`CW-match` (UDP 27015, match server terminal), later `CW-match-bay7` (UDP 27016). Never forward 8080 or 22.

**Forward on the right WAN.** The router has three WAN connections: `WANConnectionDevice.1.WANPPPConnection.1` (PPPoE,
the internet: almost all the traffic), `WANConnectionDevice.2.WANIPConnection.1` and `.3` (little traffic; provider
services such as phone, IPTV or management). A forward on `.2` does nothing: the four deleted forwards were on it, and
so was the first try at these two (no connection from outside reached the server, Let's Encrypt timed out). In the web
page, pick the internet / PPPoE connection in the interface list.

The admin pages are **HTTPS on port 80** (`https://192.168.1.1:80`, self-signed certificate): plain `http://192.168.1.1`
only answers with a page that redirects the browser there. Scripted login, for reference: `POST /asp/GetRandCount.asp` gives a token (strip the UTF-8 BOM), then
`POST /login.cgi` with `UserName=admin`, `PassWord=<base64 of the password>`, `Language=english`,
`x.X_HW_Token=<token>`; the session is the `CookieHttps` cookie. Three wrong passwords lock the login for a while.
Pages: `/html/bbsp/upnp/upnp.asp`, `/html/bbsp/portmapping/portmappingnew.asp`, `/html/bbsp/dmz/dmz.asp`.
A forward is added with `POST /addcfgajax.cgi?GROUP_a_x=<WAN>.PortMapping&GROUP_a_ya=GROUP_a_x.X_HW_Portlist&...`
(`GROUP_a_x.InternalClient`, `.PortMappingDescription`, `.PortMappingEnabled=1`; per port `GROUP_a_ya.Protocol`,
`.InternalPort`, `.ExternalPort=<p>:<p>`) and deleted with `POST /del.cgi` and `<WAN>.PortMapping.<n>=`, each with
`x.X_HW_Token` from the page's `hwonttoken`. Which WAN is the internet: `/html/bbsp/common/get_wan_list_pppwanstat.asp`
and `..._ipwanstat.asp` (traffic counters).

## Firewall (ufw)

ufw's service was running but the firewall itself was **inactive**. Now:

| port | from | for |
|---|---|---|
| 22/tcp | `192.168.1.0/24`, rate limited | SSH |
| 27015/udp | anywhere | match server (terminal) |
| 27016/udp | anywhere | match server (bay7) |
| 80/tcp, 443/tcp | anywhere | Caddy (certificates, HTTPS) |

Everything else incoming is dropped; outgoing is allowed. Check with `sudo ufw status verbose`.

## Automatic updates

`unattended-upgrades` installs security updates daily (`/etc/apt/apt.conf.d/20auto-upgrades`).

Linux Mint catch: the updater names its allowed origins after the distribution, which on Mint is `Linuxmint`, so
by default it only takes Mint's own repositories and **never Ubuntu's security fixes**. Added:
- `/etc/apt/apt.conf.d/51unattended-upgrades-ubuntu`: `noble-security` and Ubuntu ESM.
- `/etc/apt/apt.conf.d/52unattended-upgrades-caddy`: Caddy's repository (`site=dl.cloudsmith.io`).

Check: `sudo unattended-upgrade --dry-run --debug | grep "Allowed origins"`. Log: `/var/log/unattended-upgrades/`.

## Master server (Rust)

The machine was running the **C# master server** by hand (`~/cw/master/start.sh`, `--lan`, as the desktop user),
with none of the protections in `HARDENING.md`. It is stopped and replaced:

| what | where |
|---|---|
| source, built on the server (its own glibc) | `~/cw/MasterServerRs`, copied from this repo with `rsync` |
| binary | `/opt/cw-master/cw-master-server` |
| archive, scrubbed (no recorded email or password) | `/opt/cw-master/root/CW_Godot/data/server/archive.jsonl` |
| data: accounts, profiles, config (copied from the C# server's `~/cw/master/data`) | `/var/lib/cw-master`, owner `cwmaster`, mode 700/600 |
| service | `/etc/systemd/system/cw-master.service` (from `MasterServerRs/deploy/`) |
| backups | `/var/backups/cw-master`, 14 kept, by `/etc/cron.d/cw-master-backup` → `/opt/cw-master/backup.sh` |

It runs as the system user `cwmaster` with the unit's sandbox (read-only system, only `/var/lib/cw-master` writable).
Self test at deploy time: 78 passed, 0 failed.

```sh
sudo systemctl status cw-master
sudo journalctl -u cw-master -f          # log
sudo systemctl restart cw-master
```

Update to a new version (from this machine, in the repo):

```sh
rsync -a --delete --exclude target --exclude data MasterServerRs/ homeserver@192.168.1.46:cw/MasterServerRs/
ssh homeserver@192.168.1.46
cd ~/cw/MasterServerRs && cargo build --release && ./target/release/cw-master-server --selftest --root ~/cw/root
sudo install -m 755 target/release/cw-master-server /opt/cw-master/cw-master-server && sudo systemctl restart cw-master
```

Don't run `~/cw/master/start.sh` again: it starts the old C# server on the old copy of the data.

## Caddy (HTTPS)

Caddy 2.11.9 from Caddy's own repository (Ubuntu's package is 2.6 from 2022), updated automatically, enabled at boot.
- `/etc/caddy/Caddyfile` (copy of `/etc/caddy/Caddyfile.cw-master`): `MasterServerRs/deploy/Caddyfile` with
  `cwremastered.duckdns.org`: HTTPS to `127.0.0.1:8080`, 1 MB bodies, an access log without passwords, emails or
  server keys (`/var/log/caddy/cw-master.log`, 7 kept). Ubuntu's default config is kept as `Caddyfile.default`.
- Certificate from Let's Encrypt, in `/var/lib/caddy/.local/share/caddy/`; Caddy renews it. It needs TCP 80 or 443
  reachable from the internet.

```sh
sudo systemctl status caddy
sudo journalctl -u caddy -f
sudo systemctl reload caddy              # after editing /etc/caddy/Caddyfile
```

Gotcha: `sudo caddy validate` creates the log file as root, and Caddy (user `caddy`) then fails to start with
`open /var/log/caddy/cw-master.log: permission denied`. Fix: `sudo chown caddy:caddy /var/log/caddy/cw-master.log`.

What was switched over:
- master server: `--lan` → `--trusted-proxy 127.0.0.1` (listens on `127.0.0.1` only, takes the player's address
  from Caddy's `X-Forwarded-For`); the ufw rule for 8080 is gone.
- match server: `~/cw/MatchServer/match.env` `BACKEND=https://cwremastered.duckdns.org` (was `192.168.1.46:8080`).
  It was rebuilt on the server from this repo's `MatchServerRs` (`build.sh rust`), for the https support in
  `cw-backend` (`ureq` with `tls`). Tested: it registers, and the master sees it at the public IP.
- players: `launcher.json` server `address` = `https://cwremastered.duckdns.org`.

## Match servers (Rust)

Since 2026-12-05 (replacing the one started by hand from `~/cw/MatchServer`, which is no longer used):

| what | where |
|---|---|
| source and build (`./build.sh` on the server) | `~/cw/MatchServerRs`, copied from this repo with `rsync` |
| settings, one file per server (private, 600: they hold the server key) | `~/cw/MatchServerRs/terminal.env`, `bay7.env` |
| service (template, runs `run.sh <name>.env` as `homeserver`, restarts on exit) | `/etc/systemd/system/cw-match@.service` |
| logs | `~/cw/MatchServerRs/logs/match-<port>-<date>.log`, and `journalctl -u cw-match@terminal` |

Both are official servers: the key in their env files is the one in the master's `officialServerKeys`, so they load
full profiles and save match results. `allowCommunityServers` is `false`: nobody else can list a server here.

```sh
systemctl status cw-match@terminal cw-match@bay7
sudo systemctl restart cw-match@bay7
journalctl -u cw-match@bay7 -f
```

Another server: copy an env file with a new `PORT`, `MAP` and `NAME`, open the UDP port in ufw and on the router,
then `sudo systemctl enable --now cw-match@<name>`. Update the code: `rsync -a --exclude target --exclude fixtures
--exclude logs --exclude build --exclude '*.env' MatchServerRs/ homeserver@192.168.1.46:cw/MatchServerRs/`, then
`./build.sh` there and restart both.

Checked from the LAN with `python3 -I MatchServerRs/tools/enet_probe.py <host> <port>...` (an ENet connect; a VERIFY_CONNECT answer = reachable): terminal on `192.168.1.46` and on the public
address, bay7 the same, on both (2026-12-05).

**Welcome banner**: `welcomeLoginPopup` in `/var/lib/cw-master/config.json` (read on each request, no restart),
shown to players on the main menu after login. Edit as root; keep the file's owner `cwmaster` and mode 600.

## DuckDNS

The name follows the home's public IP when the provider changes it: `duckdns.timer` runs `duckdns.service`
(`/usr/local/bin/duckdns-update`) 1 minute after boot and every 5 minutes. It asks
`https://www.duckdns.org/update?domains=cwremastered&token=...&ip=` (an empty `ip` = the address the request comes
from) and fails unless the answer is `OK`. The token is in `/etc/duckdns/curl.conf` (root, 600), read by `curl -K`,
so it never shows on a command line. The account is at duckdns.org; a new token there means updating that file.

```sh
systemctl list-timers duckdns.timer
sudo systemctl start duckdns.service && journalctl -u duckdns.service -n 5
```

## Left to do

1. **SSH**: set `PasswordAuthentication no` in `/etc/ssh/sshd_config.d/` (key login already works).
2. **The original archive** at `~/cw/root/CW_Godot/data/server/archive.jsonl` still has the recording account's
   email and password in plain text; nothing uses it now. Delete it (the scrubbed copy is in `/opt/cw-master/root`).
3. **Passwords**: change the server's sudo password (`passwd`) and the router's admin password.
4. Match servers run as `homeserver` (systemd, `cw-match@`); a user of their own and the master's sandbox options
   would limit what a bug in them could reach.
5. Copy the backups off the machine.
6. A wired connection is more reliable than Wi-Fi for a server.

## Notes

- `echo <password> | sudo -S tee <file>` writes an **empty** file: the password pipe replaces tee's input. Write
  to a temporary file and `sudo install` it instead.
- The match server's own hardening is not reviewed yet; `HARDENING.md` covers the master server only.
