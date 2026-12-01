# Write rules (server/src/Rules.cs)

Each rule mirrors the client code that sends the request and reads the reply. Prices come from the recorded live
tables (`setting/getGlobals`, `getWeaponsEn`, `getSkillsEn`, `getBoxesEn`, `getRoulette`, `getTaskEn`), the same ones
the client shows. Failure replies use `result: 1`: every handler only checks `result != 0`, and the live error codes are unknown.

## Implemented (derived from client code)
| action | rule | source |
|---|---|---|
| buysp | 1 SP for `buySPPrice` GP, `sp_available` - 1 | BuySP, BankGUI |
| buyNickChanges | `buyNicknameChangePrice` GP, renameCount + 1 | BuyNick, PopupGUI |
| buykit / buyset | `weaponSetPrices[i]` / `unlockSetPrices[i]` GP; info<i>.unlocked / unlockedSets[i] = 1 | BuyKit, BuySet, PopupGUI |
| buy_wtask | weapon `wtaskPrice` GP, wtaskCurrent = -77 | BuyWtask, PopupGUI |
| make_undestructible | `IndestructiblePrice` or (int)(price*`undestructibleModCoef`+0.5) GP, repair_info = -77 | HelpersGUI |
| repair | round(unit*amount*`repairCoef`*rep-skill mult) CR, wear - amount | HelpersGUI |
| weaponUnlock | price CR (x0.8 with car_weap) | UnlockWeapon |
| premiumWeaponUnlock | rentPrice[opt] for rentTime[opt] days, opt 4 = permanentPrice; personal discount | HelpersGUI, BaseWeapon |
| skillUnlock / skillRent | SP/GP/CR/BG from skill table / rentPrice[opt] GP for rentTime[opt] days | UnlockSkill, PopupGUI |
| reset_skills / _skillscr | totalSPspent x `skillResetPrice` GP / `skillResetPriceCR` CR; SP and GP/2 refund back | UserInfo, PopupGUI |
| buybox | box price; items as PackageItem.Unlock, credits add CR | Packages, PackageItem |
| skipContract / performContracts | 2/5/25 GP x max(n,1) / `ContractsUpdateCost` (50) + ContractsRoutine | PopupGUI |
| buyRoulette / getAttempts | `attemptCost` x n GP, attempts + n (start: `dailyCount`) | BuyAttempt, PopupGUI |
| vote | votes - 1 (votes = votes left), new_repa = target's recorded repa + 1 | Vote, MainGUI |
| wl_add / wl_remove / wl_list | account watch list | EditWatchlist, LoadWatchlist |
| clearNewLevel | newLevel = -1 | ClearBonusInfo |
| nicknamecolor | `buyNickColorChangePrice` GP, nickname_color = #hex | BuyNickColor |
| mp/buy, customization/player/load | n MP for n x `gpForMp` GP; mastering state store | BuyMp, PopupGUI |
| awh, honeypot, ban | acknowledged, no effect (anti-cheat; replies unread) | MipmapCheck, HoneyPot, Ban/SBan |
| init | recorded login answer with the current `time` | InitUser, HtmlLayer.serverUtc |

## Mastering (customization/player/*)
| q | rule | source |
|---|---|---|
| mod/buy/<w>/<meta>/<slot> | weapon table meta[meta].mods[slot].mp MP; reply `{"<w>": state}` (no `result`: BuyMasteringMod throws on one) | BuyMasteringMod |
| meta/buy/<w>/<id> | GP = id <= 0 ? wtaskPrice : meta.gp; meta 0 opens mods 1-4 (UnlockWtaskMeta), other levels open empty | BuyMasteringMetaLevel, PopupGUI |
| wtask/unlock, set_wtask_info, wtask/server_unlock/<uid>/<w> | meta 0 = mods 1-4 | BuyMasteringWtask, MasteringSetWtaskInfo, UnlockMasteringWtask |
| set_weapon_info/<w> | the weapon's state (new: no exp, level -1 mods open, like the recorded states) | MasteringSetWeaponInfo |
| camo/buy/<id> | price_for_character in currency_for_character (0 CR/1 GP/2 MP), free = 0; wear_states.camos | PurchaseCamouflage, PopupGUI |
| camo/set/<camo>/<suit>, camo/unset/<suit> | wear_states.wearing.camos["set_<suit>"] | SetCamouflage, CamouflageGUI |
| save_suits/<w>/<suit>, load_suits | the suit's mod layout per weapon (+ changed) | MasteringSaveSuits, MasteringGUI |
| server/load/<uid> | that account's mastering state (the live server answered NULL to unofficial servers) | ServerNetPlayer |
Open: what buying a meta level with GP unlocks beyond the level itself (here: nothing, mods cost MP), and how weapon/meta exp grows in matches (server-side).

## Clans (server/src/Clans.cs)
Recorded clans are served from the recordings; clans made on this server (members, requests, transactions, message,
skills) are shared by all accounts in `data/world.json` and merged into list_clans, clan_info, get_transactions and check.
| action | rule | source |
|---|---|---|
| create_clan | type 1/2/3 = clanBasePrice/Extended/Premium GP (0 = clanCRPrice CR if sent); tag/name must be free | PopupGUI.CreateClan, ClanCreate |
| transfer | player CR/GP to the clan balance; log "CLAN DONATION (CREDITS)/(GP)" (recorded strings) | FillUpClanBalance |
| upgrade_clan | clanExtendPrice from clan GP, +5 slots | PopupGUI.ExtendClan (ClansPopupExtendHint) |
| set_color / set_link | clanChangeTagColorCost / clanChangeUrlCost from clan GP, leader only | PopupGUI.EditClanInfo, ClanManagment |
| buySkill / rentSkill | leader or lt; CR/GP from clan balance; rent: rentPrice[opt] (premium: GP, else CR) for rentTime[opt] days | ClanSkills, UnlockClanSkill |
| clan skills | owned by the clan (`skills`), copied into every member's `clan_skills`; out of a clan = all locked | UserInfo.ClanSkillsInfos |
| post_message / save_ratio | clan message / clan_earn_proc | EditClanMessage, CurrentClanInfo |
| roles, kick, requests | roles 2/4/8 (enum Role) in comm_staff; requests to recorded clans (error_code 102 = full) | SetClanRole, SendRequest |
| exit_from_clan | leaves; an empty clan is removed | ExitFromClan |
Unknown, so not filled in: the base slots per clan type (max_users is left out, the client's default is 0, and each
expansion adds 5), the id the live server would give a new clan (here: highest recorded + 1), and what happened when a
leader left a clan that still had members (refused here). Requests from other accounts on this server work; recorded players never send any.

| spinRoulette | prize weighted by the recorded getRoulette `bonus` chances; amounts from getGlobals roulette (CR x max(level,1)); weapon/skill rent = RouletteInfo hours; index formats as RouletteGetPrize parses them | RouletteGetPrize, RouletteInfo |
| load (contracts) | timer_end passed -> next contractsTimer (24 h) period, counters reset (ContractsState.DeltaTime reloads the profile for this) | ContractsState |

Choices: rent lengths are days x 86400 s on the server clock (PackageItem uses that unit). Roulette attempts refill to `dailyCount`
once per UTC day (when the live server reset them is unknown). Inside a roulette prize, the weapon/skill/camo is picked
uniformly among the eligible ones (not recorded). New contract indexes after a period: unchanged (not recorded).

## Open (the client code doesn't define the rule)
- **GetDailyBonus:** the server fills `podgon` (the daily bonus) on its own schedule; neither the amounts nor the schedule are recorded.
- **ladder/* (league):** turned off on the live server (`LeagueLevel` -1 in getGlobals hides the league from non-admins), so no matchmaker is built.
- **promo:** the codes live on the server.
- **buy, buyGP, payments_pending:** real-money payments.
- **hashGen, own, profileLink, init_fr, init_yg, clearProfile:** account transfer, web links, other platforms, admin.
- **initContracts, repair_all:** the client never calls them.
