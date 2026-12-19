ZDBRUS BOT 0.7.101 - auto-play mod for Firestone: Idle Clicker Online RPG
Website: https://zdbrus.github.io/zdbrus-bot/
Downloads and release notes: https://github.com/zdbrus/zdbrus-bot/releases
Discord (help, bugs, suggestions): https://discord.gg/U4APWwTa7F
Based on Firebot by danilogmoura (MIT).

INSTALL
1. Install MelonLoader 0.7.4 or newer. Game 9.1.5a (Unity 6000.3) closes at startup on 0.7.3.
2. Launch Firestone once through Steam or Epic, then close it.
3. Extract this whole zip into the folder containing Firestone.exe and replace files.
   This zip no longer carries MelonLoader files; keep the ones the MelonLoader installer put there.
4. Start Firestone through Steam or Epic. If you used Firebot before, remove Mods\firebot.dll.

FEATURES
See the release notes for the full list. Highlights include notification-bubble tasks, daily rewards,
research and town automation, map missions, arena, talents, boss retries, and the F4 War Machine Planner.
For bubbles without a dedicated task, the bot looks for free claim/collect buttons on activated screens.
Its log distinguishes button clicks and later button state changes from independently verified rewards. Upgrades, missions, rituals, training, vault and research actions also stop when no visible change follows a click.
Upgrade tasks skip preview scans when the relevant currency is at or below its reserve, verify level,
cost, currency or inventory changes after purchases, and stop when progress cannot be confirmed.
Reward logs report observed state changes without claiming a reward was granted unless the game
exposes a reliable receipt. Liberation Missions run once a day after the reset and can run Easy (1 star), Normal (2 stars), both, the current difficulty, or every unlocked one. If the reset timer cannot be read, the bot checks again in 12 hours.
Pirate's Prize paid rewards are claimed only when the pass is owned and the control says "Claim"; the bot never buys the pass.
Battle Pass skips scrolling when its rewards marker is present but hidden.
Mystery Box claims are retried when the offer or claim cannot be confirmed. Boxes are opened only
when their amount is readable and the opening control shows no price; otherwise they are kept.
Free Pickaxes waits at least ten minutes before retrying an unreadable quantity or an unconfirmed claim
even if its notification remains lit or the game restarts. Below the claim threshold it comes back when
enough pickaxes should have built up, not for every new one. Chaos Rift opens only when its bubbles
light; a visit with nothing to hit or buy mutes it for 3 hours. With a short Max Task Runtime the rift
hits stop in time and continue two minutes later. Notification cooldowns and separate
Chaos Rift and Mystery Box retries also continue after a restart. Like other task schedules, these
waits are shared across accounts on the same installation, so switching accounts can carry one over.
F1 > Prestige shows the last decision and controls. Growth efficiency is the primary free-prestige
trigger: two hourly samples below the configured share of average growth can trigger without waiting
for a timer (75% by default; 0 disables growth). If it does not trigger, repeated boss attempts at one
stage can trigger next (3 by default; choose 2–5); the no-progress fallback is selectable at 30 minutes
or 1 hour. "Check Every (Minutes)" (default 10, 1 to 60) sets how often the stage is read; the Temple
opens only when a trigger is close, and a ready trigger is never delayed. All triggers require the minimum boost and run age. The growth rule is an estimate; unreadable
stage/boost values or a run age the bot cannot read (including the game's minutes:seconds clock) stop
the reset. A +0% boost is a valid zero sample and is checked hourly instead of reopening the Temple on
every task check. Stage checks use game data, so opening the Temple and
hiding the battle HUD does not cancel a valid reset. The paid 2x is never used. The fallback timer starts
fresh for untracked runs. Similar-age account switches cannot always be detected; turn prestige off when
switching accounts until you have checked its settings.
Only the free-empower confirmation opened by the bot is confirmed; existing or unrecognized prompts
are left untouched. After a confirmed reset, the bot waits briefly for the completion screen and
presses Start now when available.
Scarab uses Noble's tokens by default. Turn on "Use Pharaoh's Tokens" to allow those tokens too.
It presses one x1 spin at a time, checks each native spin's token permission and cost, confirms token use
before continuing, and never buys tokens or spends gems. With no tokens to use (and no ancient coins
when it opens the vault) it does not open the Tavern at all. With every sigil collected it presses
Release to get the beast ("Release Beasts", on by default), then spins on.
The Tavern, the Exotic Merchant and Meteorite Research also stay closed while your beer, exotic coins,
emblems or meteorites are still short of what their last visit needed (price plus any reserve).
Scarab Milestones also collects the repeat reward after milestone 20. It checks the vault before
leaving if the separate vault task is on or the Scarab task is on with "Open Pharaoh's Vault" enabled.
With both off, it keeps the coins.
F1 > Guild > Awaken Heroes > Awaken Amount offers x1, x2, x5, x10 and x20 (default x1).
Awakening uses Auto for every affordable selected batch. An amount not unlocked yet falls back to the
next smaller one, and "Use All Crystals" goes on with smaller batches until none is affordable. It never
buys crystals. Both Auto activities turn off when finished or when the bot stops. Large balances
may be split across visits to respect Max Task Runtime.
Compatible town and guild tasks reuse their hub. Popup cleanup remains, and the bot returns to
battle for battle tasks and idle upgrade windows. AutoUpgrade is a separate worker, not the last task.
With Balance selected, it goes round the selected slots again and again (up to 20 rounds a burst) until
none can be bought, so each slot is maxed as far as gold allows. It uses gaps between tasks, finishes its
first round before handing over, and stops further rounds when a task is ready. Focus still pauses as
soon as a task is approaching.
Wait For Player (F1 > General, default 20 seconds): after you click, type, scroll or move the mouse in
Firestone (not in another window) the bot opens or closes nothing for that long, on any screen; a screen you opened stays yours 3x as long (the hub a task leaves open does not count, and is closed after a 10 second pause).
AutoUpgrade and the idle cleanup wait too. Temple Prestige checks no longer close screens; Boss Retry never waits
and only closes a screen the bot itself left open over the Boss button.
Boss Retry follows every boss fight to its end and logs the result: "Attempt N at stage S: boss beaten" or
"boss not beaten", with Stage Fallback on or off. A boss the game fights by itself after clearing the waves
is followed too ("The game's own boss fight at stage S: boss not beaten"). With Stage Fallback on, stage
changes are logged as "[Stage] 250 -> 251".
Stage Fallback (F1 > Boss Retry, off by default): after a lost boss, step back Stages To Fall Back
(default 3); if one wave is not cleared within Max Seconds Per Wave (default 60 seconds), also step back
Stages To Fall Back. This works below your highest stage, also on the stage a fallback landed on; every
cleared wave starts the clock again and boss fights are not timed. Your highest (boss) stage is timed only
by the optional Max Seconds To Reach Boss (0 = off): step back when its waves take longer than that to get
to the boss. If the wave cannot be
read, the timers pause and the log says so; lost-boss fallback still works.
Research Plan (F1 > Firestone Research and F1 > Meteorite Research, optional): open the tree in game and
each spot shows its number in a small yellow box. "8:5, 9:5, 16" researches spot 8 to level 5, then spot 9
to level 5, then maxes spot 16. Firestone: free slots go to the plan first, then to your ticked Research
Priority items. Meteorite: only the plan's spots are bought. Write a new plan for each new tree.
The next try comes after Minutes Between Tries. Each step must lower the live stage or fallback stops.
Numbered priority chips keep your chosen order: tap to remove an item, then tap it to add it last.
Clear empties a list; Recommended puts back the guide order (Aurora's Steam Complete Guide).
F2 > RUN runs any enabled task right away, and starts the bot if it was stopped.
War machine levels get expedition tokens before the Personal Tree, and one chest is kept for the daily quest.
Upgrade buyers hold for an unaffordable higher tier rather than spending on lower tiers; level-locked
Exotic upgrades are skipped until unlocked. Previously unknown preview-based names may be read once,
then remembered between launches. Prices and completion state are not persisted.
Talents and Meteorite Research read the live tree directly and open only eligible priority previews. Talents: on Recommended the bot follows a proven talent guide; tap talents to make your own list and only those are bought, in order, each to max. Point Limits (optional): Leadership:10, Battle cry:5; 0 = never buy.
Meteorite Research's "Meteorites To Keep" is the minimum left after each purchase, not a target to
reach before spending. It buys at x1 using the game's actual balance and cost, rechecks the latest
reserve before each purchase, and waits for both the level and exact debit before buying again.
Changed or unreadable values stop spending. Raising the reserve cannot undo an already-sent purchase.
For gold upgrades, Balance tries all selected targets in order. For guardian holy damage, Balance
raises the lowest selected unlocked guardian one level at a time. Ties use your order. If none at
the lowest level can afford an upgrade, it saves the orbs. Focus first saves for the first available target.
When War Machine Blueprints is set to All, separate priority chips order damage, health and armor.
Auto-build squad picks machines and crews together, so a machine can make the squad because of the heroes
that boost it. It includes a tank and a healer whenever you own them, in both Campaign and Arena.
The planner can auto-apply a stronger squad on a schedule when enabled; it is off by default.
The planner's read-only upgrade advisor shows the best machine to level and the best blueprint to buy, and
checks each machine's own screws, cogs and metal. Blueprints go to each machine's job by default (damage
machines and healers: damage; tanks: health and armor). It also lists blueprint milestones: every 5
blueprint levels on a machine multiply its bonus to the main game by 1.3, and any stat counts.
Hover over planner numbers (or tap ?) for explanations.
The planner's tier list ranks every war machine S to C for long-term investment and marks a goal squad.
F4's Void Crystal advisor defaults to Balanced gear - rings first. It spreads upgrades by next-enchant
cost, favoring rings until they cost 4 times as much as other gear, then lets cheaper gear catch up.
This balances costs, not equal levels or predicted stat gains. Choosing one hero limits this strategy
to their gear. Damage, health, armor, gold and gear power remain separate goals. It uses current gear, next
boost and price, and estimates party gains using the heroes currently fighting. Gear on benched heroes
counts when it helps everyone; gear power also considers their personal gear. Gear power helps unlock
tiers and missions, but is not hero damage. These are next-upgrade estimates, not a combat simulation
or a promise of the best entire budget plan. Enter a budget and confirm Spend for me to buy the best
affordable next upgrade, re-checking before each enchant. Stop spending cancels further buys; a pending
enchant may still finish. Each request stops after 40 enchants or an uncertain result. It never buys
crystals, unlocks tiers or spends other currencies. Void Crystals improve heroes, not war machines.
Crystal and shard spending now use the correct unlocked hero's button, fixing the black screen and
locked-hero selections. They wait for the hero to load and stop if the selection cannot be confirmed.
Christmas look for this release: the F1 and F2 windows and the F4 planner are green, red and gold, with
falling snow and twinkling lights. Nothing about how the bot plays changes.

WAR MACHINE TIPS
Full guide: https://github.com/zdbrus/zdbrus-bot/blob/v0.7.60/WAR-MACHINES.md
- Only jewel chests (Wooden, Iron, Golden, Diamond and up) give war machine parts and the conduits that
  unlock new machines. Gear chests (Common to Mythic) don't.
- You can't pick which machine unlocks next. Machines 1-2 are single-target attackers, 3 is a tank,
  4 hits several enemies, 5 is a healer, and the rest are random.
- Campaign: level one main machine and never stop. Blueprints: damage first, then health.
- Spend blueprints on S and A tier machines; go easy on B and C, since blueprints are lost if you replace them.
- Levels and rarity on any machine help them all, so they're never wasted.
- Never buy Opal chests with expedition tokens; buy Diamond chests and transmute them.
- Chest timing trick (3-5 machines): save Iron and Golden chests and open 50 just before the next machine
  unlocks, so the parts go to machines you already have. Untick Open Wooden, Iron and Golden Chests in
  F1 > Daily > Open Chests while you do this, or the bot opens them every 20 minutes.

ARENA
Arena picks the lowest readable opponent power within your F1 power limit and rechecks the opponent's
name, rank and power plus your squad power in the preview. Power is not a win prediction. Unreadable or
changed values and unconfirmed fights stop the attempt. If One Fight Per Day is enabled, after 20:00
local time it may attempt the weakest opponent once above the limit when all three opponents are
readable and refresh is unavailable; an unconfirmed attempt still counts for that day.
The configured Arena squad must be verified. If it is confirmed empty, the bot warns once and fights
with your current squad instead. If the squad cannot be read, the bot skips the fight rather than
guessing. Setting a squad active can make the game swap which slot each team sits in, so the bot
follows each team by its machines rather than by slot number. If the Arena squad has the same machines
as your active squad, no switch is made. The bot allows time to restore the previous squad and logs a failure, but stopping the bot,
changing accounts or closing the game mid-task can interrupt restoration. Check the active squad
afterward. If the runtime is too short to switch, raise F1 > General > Max Task Runtime.

MATCHUP RECORDING
F1 > Battle > Arena > Record Arena Matchups is off by default, even with Enable All On Launch.
When enabled, confirmed bot-started wins and losses are appended locally to
UserData\ZdbrusBotArenaMatchups.jsonl without player names or account IDs. Manual fights and
unconfirmed results are not recorded. Missing values remain null; preview stats are not yet a
validated win prediction. Recording does not change fights. The file grows until you delete it.

KEYS
F1 settings   F2 status (click a task's ON/OFF switch)   F4 planner   F6 auto-upgrade   F7 bot on/off   F8 auto-skill   F9 screen map

STARTUP AND ACCOUNT SWITCHES
F1 > General > Enable All On Launch is off by default. Opt in to turn on Bot Auto Start,
AutoUpgrade, AutoSkill and every task's Enable switch at each fresh game launch. Priorities,
reserves, combos and optional spending settings are not changed. Check prestige and spending
settings before opting in. Manual off choices survive account switches for the current process;
the next game launch turns the switches back on.
AutoUpgrade and AutoSkill rebuild their workers when the gameplay scene reloads. F6/F8 and
their F1 Enable switches control the same state. A worker error disables its switch and logs
the reason; enable it once or press its hotkey to retry. An empty skill combo cannot start.

TROUBLESHOOTING
If the game closes during startup ("Internal CLR error"), run the MelonLoader installer again and
pick 0.7.4 or newer. Attach MelonLoader\Latest.log to a bug report if the bot fails.
With F1 > General > Auto Update enabled, the F1 notice checks for newer releases. Close Firestone,
wait for UserData\ZdbrusBot_update.log to report the result, then reopen. The separate updater skips
installation if the game restarts too early. The old DLL is kept as a .bak. If Auto Update is off
or the check fails, use the Releases button to download the update and install it while the game is closed.
If Steam still shows Firestone as running after you close it, the updater helper closes Unity's
leftover crash handler a few seconds after the game ends; this needs Auto Update or Close Stuck Game on.
Before 0.7.87, a browser opened from the game (F4 planner or the Releases button), and anything opened
from that browser, could keep Steam showing Firestone as running or "Stopping". Close that browser and
restart Steam once; links and helpers from 0.7.87 on are not counted as part of the game.

SAFETY
The bot skips purchases unless the game shows an available button and enough of the exact currency.
It never spends gems or real money. Using bots may break the game's terms of service; use at your own risk.
