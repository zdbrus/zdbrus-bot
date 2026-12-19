<div align="center">

<img src="assets/logo.png" alt="Zdbrus Bot logo" width="180">

# Zdbrus Bot

### Free auto-play bot for **Firestone: Idle Clicker Online RPG** (Steam / Epic)

Runs inside the game as a MelonLoader mod. No pixel clicking, so screen size and resolution never matter.

[![Download](https://img.shields.io/badge/DOWNLOAD-latest%20release-orange?style=for-the-badge&logo=windows)](https://github.com/zdbrus/zdbrus-bot/releases/latest/download/ZdbrusBot.zip)

[![Downloads](https://img.shields.io/github/downloads/zdbrus/zdbrus-bot/total?label=downloads&color=success)](https://github.com/zdbrus/zdbrus-bot/releases)
[![Latest release](https://img.shields.io/github/v/release/zdbrus/zdbrus-bot?label=version)](https://github.com/zdbrus/zdbrus-bot/releases/latest)
[![Stars](https://img.shields.io/github/stars/zdbrus/zdbrus-bot?style=flat&color=yellow)](https://github.com/zdbrus/zdbrus-bot/stargazers)
[![Game version](https://img.shields.io/badge/Firestone-9.1.3a-red)](#requirements)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

**[Website](https://zdbrus.github.io/zdbrus-bot/)** · **[Discord](https://discord.gg/U4APWwTa7F)** · **[Install guide](#install-in-4-steps)** · **[Features](#what-it-does)** · **[FAQ](#faq)** · **[Report a bug](https://github.com/zdbrus/zdbrus-bot/issues/new/choose)**

</div>

---

> **Already have the bot?** Version 0.7.36 and later can update automatically when **F1 > General >
> Auto Update** is on. Close the game, wait for the updater to finish, then reopen. If automatic updates
> are off or fail, replace `Mods\ZdbrusBot.dll` with the one from the
> [latest release](https://github.com/zdbrus/zdbrus-bot/releases/latest) while the game is closed.

## Install in 4 steps

1. **Install MelonLoader 0.7.4 or newer** on Firestone using the official installer: [MelonLoader releases](https://github.com/LavaGang/MelonLoader/releases/latest). Point it at `Firestone.exe`. Game version 9.1.5a moved Firestone to Unity 6000.3, which MelonLoader 0.7.3 cannot start (the game closes with "Internal CLR error"). Already on 0.7.3? Run the installer again and pick 0.7.4.
   (Steam: right-click Firestone > Manage > Browse local files to find the folder.)
2. **Start the game once and close it.** MelonLoader finishes setting itself up on the first run.
3. **Download [ZdbrusBot.zip](https://github.com/zdbrus/zdbrus-bot/releases/latest/download/ZdbrusBot.zip)** and extract all of it into the Firestone folder (the one with `Firestone.exe`), replacing files when asked. It contains `Mods\ZdbrusBot.dll`.
4. **Start the game.** The bot starts by itself (Auto Start). Press **F1** to pick which features to turn on, and **F7** to stop or start it.

**Want all task switches on at every launch?** Turn on **F1 > General > Enable All On Launch**
(off by default). At the next fresh game launch it enables Bot Auto Start, AutoUpgrade, AutoSkill and
every task's Enable switch. It leaves priorities, reserves, combos and optional spending settings alone.
Anything you manually turn off stays off for that game process, including account switches; restarting
the game turns those switches back on. Check your prestige and spending settings before opting in.

AutoUpgrade and AutoSkill resume with fresh workers when the gameplay scene reloads. F6/F8 and their
F1 Enable switches now control the same state. A worker error disables its switch and logs the reason;
enable it once in F1 or press its hotkey to retry. An empty skill combo cannot start.

> Coming from Firebot? Delete `Mods\firebot.dll` so only one bot runs. Your old settings are moved over automatically.
>
> ZdbrusBot.zip up to 0.7.101 (before its 2026-12-19 re-upload) also carried three `MelonLoader\net6\Il2CppInterop.*.dll` files for MelonLoader 0.7.3. MelonLoader 0.7.4 ships newer ones, so do not copy those old files over it; if you did, run the MelonLoader installer again. Auto Update uses separate PowerShell helpers to check GitHub while the game is open and install a newer DLL after it closes. F1 shows the check status and a Releases button. Wait for `UserData\ZdbrusBot_update.log` to report the result before reopening; if the game restarts too early, the update is skipped until the next close. The previous DLL is kept as `.bak`; MelonLoader's own files are not changed. Turn Auto Update off in F1 > General. The same helper closes Firestone if it is still running 30 seconds after you quit (F1 > General > Close Stuck Game, 0 turns it off), so a game that hangs on exit cannot block the update. After the game ends, the helper also closes Unity's crash handler if it was left behind, so Steam stops showing Firestone as running. The bot starts its helpers, and opens the planner and Releases links, without the game's Steam tag, so Steam does not count them (or anything the browser opens later) as Firestone still running. Before 0.7.87 it did: if Steam is stuck on "Stopping", close any browser opened from the game and restart Steam once.

## Keys

<img src="assets/panel.jpg" alt="Zdbrus Bot settings panel in game, Battle tab" width="380" align="right">


| Key | Action |
|-----|--------|
| **F1** | Settings panel (turn features on or off, set priorities) |
| **F2** | Task status (what runs next and when); click a task's ON/OFF switch to change its F1 setting, or **RUN** to run it right now (starts the bot if it is stopped) |
| **F4** | War Machine Planner (opens in your browser) |
| **F6** | Hero auto-upgrade on / off (on by default: every minute it opens upgrades, buys to the next milestone or Max, and closes the menu again) |
| **F7** | Start / stop the bot |
| **F8** | Auto skills on / off |
| **F9** | Save a screen map (attach it to bug reports) |

For the holidays, the F1, F2 and F4 screens wear a Christmas theme: green, red and gold, with falling snow and twinkling lights. It changes only the look.

## What it does

Every feature can be switched on or off in the F1 panel.

Talents: leave **Talents To Buy** on Recommended and the bot follows a proven talent guide. Tap talents to make your own list instead: then only the talents you ticked are bought, in number order, each to max. **Point Limits** (optional) stops a talent early, e.g. `Leadership:10, Battle cry:5`; `0` means never buy it. Priority lists (talents, Oracle, Personal Tree, Forbidden Knowledge, research, Exotic Merchant, event exchange) ship in the order the community guides recommend: Aurora's Steam Complete Guide, the Steam War Machine guide, the Firestone Fandom wiki and firestone-idle-rpg.de. Orders were re-checked against Aurora's guide (October 2026) and use the game's own upgrade names. War machine levels get expedition tokens before the Personal Tree, map missions run shortest first, and one chest is kept back for the daily quest. Locked upgrades are skipped until you unlock them. Each ordered list in F1 has **Clear** and **Recommended** buttons, so you can start from scratch or go back to the guide order.

| Area | Automated |
|------|-----------|
| **Daily** | Daily rewards, check-in, free shop items, free Mystery Box, mail rewards, daily and weekly quests, battle pass free rewards (skips empty-track scans), opens eligible chests and free Mystery Boxes (keeps the ones you choose) |
| **Town** | Firestone and meteorite research (your priority order, or an exact Research Plan of spots and levels), alchemist, Oracle rituals and blessings (only the blessings you tick, by priority or kept level with each other), engineer tools, guardian training and enlightenment, exotic merchant (sell, upgrades, gear, jewel and celestial emblem chests, or only the best chest), tavern (beer to tokens, cards), Scarab's game, Pharaoh's vault and milestones |
| **Guild** | Expeditions, free pickaxes, guild crystal, Chaos Rift (collects the last boss reward from mail, buys supplies, does the holy upgrades and Forbidden Knowledge, then hits last; eclipse stones, tomes and the guardians you choose are settings), personal tree, hero awakening, forbidden knowledge |
| **Map** | Map missions (claims, free speedups, skips when every squad is busy; shortest first, longest first, or keep a few long missions running and fill the rest shortest first), Warfront loot, Liberation missions once a day after reset (Easy 1 star, Normal 2 stars, both, current, or every unlocked difficulty), Dungeon missions once a day after reset |
| **Battle** | Arena (chooses the lowest readable opponent power within your limit and verifies the preview), war machine levels and blueprints for any machines you pick or your active squad, switches to your arena squad for arena fights and back, clicks coal miners and double-beer dragons the moment they appear |
| **Events** | Event rewards on every tab (mini event challenges, Decorated Heroes, New Player event), seasonal exchange shops (e.g. pumpkins for pickaxes and chests) |
| **Character** | Spends talent points the moment you earn them (and saves them) |
| **Progress** | Retries the stage boss after a lost fight (leaving a boss fight yourself is not counted as a loss); optional Stage Fallback steps back the configured distance after a lost boss, when a wave takes too long to clear at any stage, or (optional) when reaching the boss takes too long; repeated attempts at one stage can trigger a free prestige |
| **Prestige** | Free Temple prestige when growth efficiency drops, after repeated boss attempts at one stage, or when the fallback stall timer expires; status and controls have their own F1 tab |

Mystery Box claims are retried if the offer or claim cannot be confirmed. Opening boxes requires a
readable amount and a free opening control with no visible price marker; otherwise the boxes are kept.
Free Pickaxes waits at least ten minutes before retrying an unreadable quantity or an unconfirmed claim
even if its notification remains lit or the game restarts. Below your **Pickaxe Claim Threshold** it
comes back when enough pickaxes should have built up, not for every new pickaxe. Chaos Rift opens only
when its bubbles light (or more stones are left than one visit hits); a visit with nothing to hit or
buy mutes the rift for 3 hours. When **Max Task Runtime** is short, the rift hits stop in time and
continue two minutes later; the Mail and Forbidden Knowledge runs it does first each get their own
runtime. Notification cooldowns and separate
Chaos Rift and Mystery Box retries also continue after a restart. Like other task schedules, these
waits are shared across accounts on the same installation, so switching accounts can carry one over.

### Arena safety

Arena compares displayed power; it does **not** predict or guarantee a win. Before fighting, it checks that
the opponent's name, rank and power still match the selected card and that the preview squad power meets
**F1 > Battle > Arena > Max Opponent Power %**. Unreadable or changed values, an existing preview, and
unconfirmed fights stop the attempt. A refresh must produce a stable changed opponent list.

If **One Fight Per Day** is enabled, after 20:00 local time the bot may try the weakest opponent once
even above your limit when all three opponents are readable and refresh is unavailable. An attempted
exception is recorded even if the outcome cannot be confirmed. A configured Arena squad must be verified;
if it is confirmed empty, the bot warns once and fights with your current squad instead. If the squad
cannot be read, it skips the fight rather than guessing. Setting a squad active can make the game swap
which slot each team sits in, so the bot follows each team by its machines rather than by slot number;
an Arena squad with the same machines as the active squad needs no switch. The bot allows time to switch back and logs if
restoration fails. Stopping the bot, changing accounts or closing the game mid-task can interrupt the
switch back, so check the active squad afterward. If the
log says there is not enough time to switch, raise **F1 > General > Max Task Runtime**.

**Matchup recording:** Turn on **F1 > Battle > Arena > Record Arena Matchups**
(off by default) to append confirmed bot-started wins and losses to
`UserData\ZdbrusBotArenaMatchups.jsonl`. It records the preview's squad data and result without
player names or account IDs; manual fights and unconfirmed results are not recorded. Missing values
are marked as such, and game-reported stats are not yet validated as a win predictor. The file stays
on your PC and keeps growing until you delete it. Recording does not change Arena fight decisions,
and Enable All On Launch does not enable it. See [ADVANCED.md](ADVANCED.md#arena-matchup-recording)
for the file format.

### Prestige and upgrade priorities

Open **F1 > Prestige** to enable the task and see its last decision, run reading, and check time. The
growth efficiency is the primary trigger: two hourly samples below the configured share of the run's
average boost growth (75% by default) can prestige without waiting for a timer. If growth does not
trigger, repeated boss attempts at the same stage can trigger next (3 by default; choose 2–5). The
no-progress timer is the final fallback, selectable as 30 minutes or 1 hour. **Check Every (Minutes)**
(10 by default, 1 to 60) sets how often the bot reads the stage; it opens the Temple only when a trigger
is close, and a ready stall timer or growth sample is never delayed by a longer interval. All triggers still respect
your minimum gold boost and run age. The growth rule is an estimate, not a guaranteed optimum. If the
live stage, run age (including the game's `minutes:seconds` clock), boost format, or verified free
control cannot be read, the bot does not prestige. A `+0%` boost is treated as a valid zero sample,
not an unreadable value, and is sampled hourly rather than reopening the Temple on every task check.
The bot never chooses the paid 2x option. Stage checks use game data, so opening the Temple and hiding the
battle HUD does not cancel a valid reset. The fallback timer starts fresh when a run has not yet been
tracked or its age changes unexpectedly. Similar-age account switches cannot always be identified, so turn prestige
off when switching accounts until you have checked its settings.
The bot confirms only the free-empower prompt it just opened; an existing or unrecognized confirmation
is left untouched. After a confirmed reset, it waits briefly for the completion screen and presses
**Start now** when available.

Scarab uses Noble's tokens by default. Enable **Use Pharaoh's Tokens** in its task settings to allow
those tokens too. It presses one x1 spin at a time, checks each native spin against those permissions,
verifies token use before continuing, and never buys tokens or spends gems. With no tokens to use (and
no ancient coins when it opens the vault) it does not open the Tavern at all. With every sigil collected
it presses **Release** to get the beast (**Release Beasts**, on by default), then spins on.
The Tavern, the Exotic Merchant and Meteorite Research also stay closed while your beer, exotic coins,
emblems or meteorites are still short of what their last visit needed (price plus any reserve).
**Scarab Milestones** also claims the repeat reward after milestone 20. It checks the vault before
leaving if either the separate **Pharaoh's Vault** task or the Scarab task and its **Open Pharaoh's Vault**
setting are on. With both off, it keeps the coins.

Under **F1 > Guild > Awaken Heroes**, choose **Awaken Amount**: x1, x2, x5, x10 or x20 (default x1).
Awakening uses **Auto** until another selected batch is unaffordable. An amount you have not unlocked
yet falls back to the next smaller one. Turn on **Use All Crystals** to go on with smaller batches until
none is affordable. It never buys Arcane Crystals. Both Auto activities stop when finished or when the bot stops.
Large balances may be split across visits to respect **Max Task Runtime**.

Compatible tasks in the same town or guild reuse that hub, while still closing finished activities
and blocking popups. The bot returns to battle for battle tasks and idle upgrade windows;
AutoUpgrade runs separately, not as the last task of a fixed cycle.
With **Balance** selected, AutoUpgrade goes round the selected slots one press each, again and again,
until none can be bought (up to 20 rounds a burst), so every slot is maxed as far as gold allows. It uses
gaps between tasks even when the next check is less than 30 seconds away, finishes its first round
before handing over to a waiting task, and stops further rounds when a task is ready. **Focus** still
pauses as soon as a task is approaching.

### The bot waits for you

After you click, type, scroll or move the mouse in Firestone, the bot waits **Wait For Player** seconds (F1 > General,
20 by default, 5 to 120) before it opens or closes anything, on any screen. A screen you opened yourself
is left alone three times as long (the guild or town screen a task leaves open does not count: it is closed after a short pause).
Input while another window is in front (another game, a browser) does not count.
AutoUpgrade and the idle cleanup wait too, and checks that can be done
without a menu (Temple Prestige) no longer close your screen. Boss Retry only presses Boss, so it never waits; it
closes only the guild or town screen a task left open over the Boss button, never yours.
F2 RUN still goes right away.

### Boss results in the log

After every press of Boss, Boss Retry follows the fight to its end and logs the result with the attempt
number, for example `Attempt 3 at stage 250: boss beaten (now at stage 251).` or
`Attempt 4 at stage 251: boss not beaten.`. This works with Stage Fallback on or off. Boss fights the game
starts by itself after clearing a stage's waves are followed too: a lost one is logged as
`The game's own boss fight at stage 251: boss not beaten.`. With Stage Fallback on, every stage change is
logged as well (`[Stage] 250 -> 251`, merged into one line at most every 10 seconds).

### Stage Fallback

Under **F1 > Boss Retry**, turn on **Stage Fallback** (off by default). After a lost boss, the bot steps back
**Stages To Fall Back** stages (3 by default, 1 to 20); this includes a boss the game lost by itself at your
highest stage. If one wave is not cleared within **Max Seconds Per Wave** (60 seconds by default; 0 turns it
off), it also steps back **Stages To Fall Back** stages. This works below your highest stage, including
the stage a fallback landed on, where the game repeats one wave (it falls back again if that wave is too slow).
Every cleared wave starts the clock again; boss fights are not timed. Your highest stage is the boss stage:
only the optional **Max Seconds To Reach Boss** (0 = off) times it, stepping back when its waves take longer
than that to get to the boss, since slow waves usually mean a lost boss. If the wave cannot be read, the timers pause and
the log says so once; lost-boss fallback still works. The next try comes after **Minutes Between Tries**. Every step must lower the live stage read
from the game, or fallback stops and the bot presses Boss as before. If the battle screen's previous-stage
control is not recognised, the log says so once; press F9 on the battle screen and attach the screen map to a
GitHub issue.

### Priorities and Research Plan

Want exact levels instead of a priority list? Fill the optional **Research Plan** box in **F1 > Firestone
Research** or **F1 > Meteorite Research**. Open the tree in game: each spot shows its number in a small
yellow box (counted column by column from the left, top to bottom in each column). `8:5` means spot 8 up to
level 5; a number on its own means max it. Example: `1:5, 2:5, 3:5, 4, 1` puts 5 levels into spots 1, 2
and 3, then maxes 4, then maxes 1. Steps run in the order written; a step that is locked, running or
already at its level is skipped. Firestone research: a free slot goes to the plan first, then to the items
you ticked in Research Priority; nothing else is started. Meteorite research buys only the plan's spots.
Empty the box to go back to the priority list. The numbers count the tree that is showing, so write a new
plan when you move to the next tree.

Priority chips show their order as numbers. Tap an item to remove it and tap it again to add it at the
end. Firestone Research, Personal Tree, Meteorite Research, Forbidden Knowledge, Talents, Oracle
Blessings, Exotic Merchant and selected War Machines use their priority order; Event Exchange buys
only selected items. A higher available tier that cannot yet be afforded holds its currency instead
of falling through to a lower tier. Level-locked Exotic upgrades are skipped until unlocked.
The bot remembers discovered upgrade names between launches, not prices or completion state; some
previously unknown preview-based upgrades must still be inspected once. Talents and Meteorite Research read names,
levels and unlock state directly from the live tree, then verify only the selected preview before spending.

In **F1 > Meteorite Research**, **Meteorites To Keep** is the minimum left after a purchase, not a
starting-balance target. Research buys one level at a time using the game's actual balance and cost,
checks the latest reserve immediately before each purchase, and waits for both the level and exact
debit before buying again. It stops rather than guessing from rounded or unreadable numbers.
Raising the reserve applies to the next purchase; one already sent to the game may still finish.

Hero/guardian gold upgrades and guardian holy-damage upgrades can keep growing without a known
cap. **Balance** (the default) cycles through gold upgrades in your selected order. For holy damage,
it raises the selected unlocked guardian with the lowest holy upgrade level, one level at a time.
Ties use your order; if none at the lowest level can afford an upgrade, it saves the orbs.
**Focus first** spends only on the first available target and saves for it when necessary.
When War Machine **Blueprints** is set to **All**, its separate priority chips choose the order of
damage, health, and armor blueprints.

### War Machine Planner (F4)

Press **F4** in game and your browser opens the planner at `http://localhost:5577`. It reads your real war machines, crews, heroes and jewels from the game every few seconds.

- **Auto-build squad** picks up to 5 machines and crews for campaign or arena power together, so a machine can make the squad because of the heroes it benefits from. It includes a tank and a healer whenever you own them, and each hero is used once. Checked against every possible seating, it finds the best crew (238 of 240 random test rosters exactly, the rest within 0.1%).
- **Drag heroes** between machines; the bench shows how much power each hero would add to the selected machine.
- **Game check** compares every number with the game's own, so you can trust the math.
- **Campaign target** shows the power a mission needs and the furthest mission your squad covers.
- **Apply to game** sets your planned squad in one click: the bot goes through Engineer, Squads, Edit and Select crew like a player would, saves, and confirms what stuck.
- **Scheduled auto-apply** can rebuild and apply the selected mode's squad every 2, 4, 6 or 12 hours when its estimated power gain meets your threshold (3% by default). It is off by default and only runs while the game and planner page stay open; undo planner edits before enabling it.
- **Squad 1, 2 or 3**: pick which of your squads Apply writes to. Campaign and arena remember their own (campaign squad 1, arena squad 2). Set **F1 > Battle > Arena > Arena Squad** to 2 and the bot switches to your arena squad for arena fights and back afterwards.
- Only heroes you have unlocked are used. It only saves when the squad on screen matches the plan, so a half-done change never replaces a working squad.
- **Hero faces** come from your own game (open Engineer > Select crew once).
- **Plan upgrades** by editing levels, rarities, blueprints or jewels.
- **Upgrade advisor** shows the best machine to level and the best blueprint to buy for the selected mode, then ranks every machine level and blueprint by power gained per expedition token or blueprint. Levels count the real workshop upgrades from the machine's current XP and check that machine's own screws, cogs and metal. **Spend blueprints on** picks **Each machine's job** (default: damage machines and healers get damage, tanks get health and armor) or **Highest power number**. Blueprint caps come from the game.
- **Blueprint milestones**: every 5 blueprint levels on a machine, any stat, multiply that machine's bonus to your main game by 1.3 (all hero and guardian attributes, gold, or firestones). The advisor lists each machine's bonus now and the cheapest blueprints to its next milestone. It is read-only.
- **Tooltips**: hover over a number or label, or tap its **?**, to see what it means, what it costs and where to get more.
- **Ethereal shard advisor** ranks the next jewel enchant for every hero in your squad by war machine power per shard, using the game's own enchant prices and effects. **Spend for me** does those enchants for you within a shard budget.
- **Void Crystal advisor** defaults to **Balanced gear - rings first**: spread upgrades across your roster by next-enchant cost, favoring rings until they cost 4 times as much as other gear, including relics and bracers (Wrist), then let the cheaper gear catch up. This is a cost-balancing rule, not equal levels or a predicted stat gain. Selecting one hero limits balanced upgrades to their gear. Damage, health, armor, gold and gear power remain separate goals; stat goals estimate each next enchant's boost using live gear and party stats. Gear power is for gear-tier and mission unlocks. **Spend for me** follows the selected goal, requires a budget and confirmation, re-ranks the best affordable upgrade before each click and verifies the exact crystal debit and level change. **Stop spending** cancels further purchases; each request is limited to 40 enchants. It never buys crystals, unlocks gear tiers or spends another currency. These are hero upgrades, not war-machine upgrades.
- **War machine tier list** ranks every machine S to C for long-term investment (from community guides), marks a goal squad to work toward, and puts a tier badge on each machine across the planner. Hover a badge for why it's ranked there and what to spend on it. Auto-build still picks by today's numbers.

Crystal and shard spending select only unlocked heroes through their own hero buttons. They wait for
the requested hero to finish loading and stop if the selection cannot be confirmed, rather than
cycling into locked heroes. This fixes the Hall of Heroes black screen caused by reordered hero lists.

New to war machines? The [War Machine Guide](WAR-MACHINES.md) explains jewel chests, unlocks, the tier list and where to spend, in plain language.

<img src="assets/planner.jpg" alt="War Machine Planner in the browser" width="100%">

### Works from the game's own signals

Most tasks with a bubble or bell run when the icon shows, with a delayed safety check if it does not.
Tasks that need an exact timer, such as prestige, map missions and research, also run at their
scheduled time. If a task's screen is already open, it carries on from there instead of walking back
from town. F2 shows the next timer-driven check; a notification can make a task run sooner.

For notification bubbles without a dedicated task, the bot looks for free claim/collect buttons on the screens the bubble activates. It also claims Pirate's Prize paid rewards when the pass is owned and the button says only "Claim"; it never buys the pass. The log reports button clicks and follow-up button state changes separately; those are not proof that the game granted the reward. Upgrades, missions, rituals, training, vault and research actions also check for a visible change (currency, timer, button) after each click and stop instead of looping when none appears.

Upgrade tasks skip preview scans when the relevant currency is at or below its reserve, check for a level, cost, currency, or inventory change after each purchase, and stop when progress cannot be confirmed. Reward tasks likewise report observed counter or claim-control changes without overstating them as confirmed rewards when the game exposes no reliable receipt.

## Safety

- **Never spends gems or real money.** Every purchase is skipped unless the game shows the button as available **and** you have enough of the exact currency it costs.
- If the game ever shows "not enough currency", the bot closes it and stops buying.
- It only presses buttons a player could press. It does not change game files or talk to the game servers.
- Open source: every line is in [`src/`](src).

> Using bots may be against the game's terms of service. Use at your own risk.

## Requirements

- Windows, Firestone from Steam or Epic, game version **9.1.5a** (the bot is updated when the game updates).
- MelonLoader **0.7.4** or newer (0.7.3 cannot start the game since 9.1.5a).
- In the game settings, under **Gameplay**, set **Adventure buttons style** to **PC (Legacy)**.

## FAQ

**The game closes right after loading** ("Fatal error. Internal CLR error (0x80131506)"). Your MelonLoader is too old for the game. Check the version on the first lines of `MelonLoader\Latest.log`; it must be 0.7.4 or newer. Run the MelonLoader installer again and pick the latest release. If you extracted an older ZdbrusBot.zip after that, its `MelonLoader\net6\Il2CppInterop.*.dll` files replaced MelonLoader's newer ones: run the installer once more. To play without the bot meanwhile, rename `version.dll` (or `winhttp.dll`) in the game folder.

**The bot doesn't start.** Check `MelonLoader\Latest.log` in the game folder for a line saying `Zdbrus Bot ready`. If it isn't there, MelonLoader isn't installed correctly or the DLL isn't in `Mods`.

**Do I need every war machine or guardian for it to work?** No. It works with whatever you own and skips what you don't have.

**Something is clicked wrong or a feature is missing.** Press **F9** on that screen and [open an issue](https://github.com/zdbrus/zdbrus-bot/issues/new/choose) with the file from `UserData\screenmaps` and your `MelonLoader\Latest.log`.

**Where are my settings?** `UserData\ZdbrusBotPreferences.cfg`. The F1 panel writes to it for you. See [ADVANCED.md](ADVANCED.md) for every option.

**The game updated and the bot broke.** Check [Releases](https://github.com/zdbrus/zdbrus-bot/releases) for a newer version. Watch or star this repo to get notified when one comes out.

**Nothing happens / no tasks run.** The bot is stopped. Press F7, or turn on F1 > Bot > Auto Start. The log says so when it is off.

## Credits

Zdbrus Bot stands on the work of two earlier Firestone bots. Thank you to both authors for making their code public.

- **[Firebot](https://github.com/danilogmoura/fire-bot)** by danilogmoura (MIT license). Zdbrus Bot is built on Firebot's code: the MelonLoader mod framework, task system, settings panel and many original tasks come from it.
- **[Deaeth85 Firestone Bot](https://github.com/Mendenj85/Deaeth85-Firestone-Bot)** by Mendenj85. An AutoHotkey bot whose feature list and game routines helped shape what Zdbrus Bot automates. No code was copied from it; Zdbrus Bot works inside the game instead of clicking the screen.

Thanks also to the [MelonLoader](https://github.com/LavaGang/MelonLoader) team.

<sub>Keywords: Firestone bot, Firestone Idle RPG bot, Firestone auto clicker, Firestone mod, Firestone automation, Firestone script, MelonLoader mod, idle game bot.</sub>
