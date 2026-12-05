# Privacy note: <server name>

A template (HARDENING.md, item 12): fill in the <...> parts, remove what does not apply, and publish it where players
see it before they register. This is not legal advice; the rules where you and your players live may ask for more.

**Who runs this server:** <your name or group>, contact: <email>.

**What we keep, and why**
- Your email address and a salted hash of your password (PBKDF2), to log you in. We never store the password itself.
- Your nickname and your game profile (progress, money, unlocks, loadouts, settings, stats), to run the game.
- Your clan membership, clan messages and transactions, so clans work.
- Login sessions (random tokens, stored only as hashes), so you stay logged in: 30 days at most.
- Server logs with your IP address and the requests made (passwords and emails removed), to keep the server running
  and stop abuse: <how long; the server deletes its log files after `--log-keep-days`, 30 days by default>.

**Importing from the original servers.** If you choose to import your original profile, your original email and
password are sent once to the original servers to fetch your profile, with your consent, and are not kept.

**Who sees what.** Other players see your nickname, level, stats and clan. Match servers you join get your profile
for that match. We don't sell or give your data to anyone else <unless the law requires it>.

**Your data, your choice.**
- See everything we keep: `GET /v1/account` (logged in).
- Delete your account and profile for good: `POST /v1/account/delete` with your password, or ask us at <email>.
  Backups keep it until they rotate out: <14> days.

**Where:** the server runs in <country / provider>.

Last updated: <date>
