# Changelog

## MelonLoader 0.7.4 required (2026-12-19)
- **Game 9.1.5a needs MelonLoader 0.7.4 (issue #23).** The update moved Firestone from Unity 6000.0 to 6000.3. MelonLoader 0.7.3 loads the bot, then the game dies with "Internal CLR error (0x80131506)", even with no mods. MelonLoader 0.7.4 fixes it; 0.7.101 was tested on it in the live game. Run the MelonLoader installer again and pick 0.7.4.
- **The download no longer bundles MelonLoader files.** ZdbrusBot.zip carried three Il2CppInterop 1.5.3 DLLs for 0.7.3. Extracted over 0.7.4 they would put back the old ones, so the 0.7.101 zip was re-uploaded with `Mods\ZdbrusBot.dll` and `README.txt` only. The bot DLL is unchanged.
- **The zip uses standard folder paths (issue #23).** It was packed with Windows PowerShell, which stores the bot as `Mods\ZdbrusBot.dll` with a backslash. Windows' own extractor makes the `Mods` folder, but some extractors drop a file literally named `Mods\ZdbrusBot.dll` in the game folder, so the bot never loads. The 0.7.101 zip is repacked as `Mods/ZdbrusBot.dll`; the files inside are unchanged.

## 0.7.101 (2026-12-17)
- **F4 planner finds the best crew (F4 min-max pass).** Checked against a live account, the planner's crew bonus, battle stats, power and arena power match the game to the digit. The crew optimizer could only swap heroes two at a time, so it never moved a hero onto a machine with a free seat and stopped short of the best setup (on the test account: 103,492 campaign power instead of 103,075, and 20,781 arena power instead of 20,710). It now also moves heroes between machines and to and from the bench, then shakes the result a few times and climbs again. Checked against every possible seating on 240 random rosters, it found the best one in 238 and came within 0.1% on the other two.
- **F4 campaign power needed matches patch 9.1.4.** When the game's own list is not loaded yet, the planner worked out the power each mission needs with the old rule (80% of the enemy squad, x2 every 10 missions), so it asked for too little. It now uses the full enemy power with the x3 step, which matches the game's list on every difficulty and mission.
- **F4 blueprints go where each machine does its job.** New setting in the upgrade advisor, **Spend blueprints on**: **Each machine's job (saves blueprints)**, the default, puts damage machines and healers on damage only (healers heal from their damage) and tanks on health and armor. Enemies hit the front machine first, so health on a damage machine mostly sits unused while the tank lives. **Highest power number** is the old ranking, for players with plenty of blueprints.
- **F4 blueprint milestones.** Every 5 blueprint levels on a machine, any stat, multiply its bonus to the main game by 1.3: all hero and guardian attributes, gold, or firestones (the game's "Prestigious"). The advisor has a new **Blueprint milestones** table with each machine's bonus now and the cheapest blueprints to its next milestone, and each blueprint row says how far its machine is from the next one. Checked against the game: Fortress at 30 levels is 1.3^6 = x4.83.
- **F4 jewel math uses the game's own tables.** The bot now sends the game's jewel enchant effects and prices. Enchant level 9 is worth 24, not the 22 the planner had, so crews with level 9 jewels were valued slightly low. Shard prices were one rule for every jewel; talismans, necklaces and trinkets cost twice as much as ankhs, runes and idols, and from level 8 up prices rise by x1.5, not x2. The shard advisor now ranks by the real price.
- **F4 blueprint caps come from the game,** and a blueprint's price is labelled as estimated until the game has filled it in.
- **Currency counters and arena tokens come from the game's data (PR #24, issue #23).** Brought over from main: any on-screen currency counter the bot reads is answered from the game's own currency data, the same numbers as the bag's Currencies tab, and the Arena's battle tokens come from the game instead of the Arena screen. When the bot starts, the log lists every currency in your bag.
- **F4 Auto is faster on big rosters.** Each machine and crew combination is now worked out once instead of thousands of times: a 30-hero roster went from about 8 seconds to about 1.3.

## 0.7.100 (2026-12-16)
- **Map missions really are read without opening them (issue #23).** 0.7.99 read a running mission's time from its pin, but the pin hides that text while a mission runs, so every mission was still opened. The time left now comes from the game's own mission data. A running mission is opened only once it is finished or inside the free speed-up window, and the log says how many were left closed.
- **Finished Oracle blessings stay closed (issue #23).** 0.7.99's max-level check did not catch them. A blessing whose preview shows it finished is now remembered and passed without opening, rechecked every 6 hours.
- **Awakening falls back to a smaller amount (issue #23).** With x20 chosen but not unlocked, the bot did nothing. It now uses the largest unlocked amount at or below yours. New option **Use All Crystals** (off by default): once a batch of your amount is unaffordable, it goes on with x10, x5, x2 and x1 until none is affordable.
- **Leave no longer counts as a lost boss (issue #23).** The battle screen has two Leave buttons and only one was watched. Both are now, and a fight that ends within 30 seconds of pressing Leave is a fight you left, so it does not fall back.
- **F2 opens Temple Prestige (issue #23).** F2 RUN did nothing when no prestige trigger was due. It now opens the Temple and logs the reading. It still prestiges only on one of the usual triggers.
- The Max Seconds Per Wave description fits its box again.

## 0.7.99 (2026-12-15)
- **Tavern, Exotic Merchant and Library are no longer opened just to read "not enough" (issue #23).** Beer, game tokens, exotic coins, all three emblems and meteorites are read from the game's own data. Each task remembers what its last visit needed: the beer price of a token, the price of the upgrade it is holding at, the cheapest chest still wanted, and the research price plus your reserve. Until you have that much, the screen stays closed and the task checks again in 30 minutes. The merchant also waits 6 hours after a visit that found nothing to sell, and is never left closed for more than 8 hours. Changing a priority, plan or reserve opens it again straight away, and so does F2 RUN.
- **Jewel and celestial chests (issue #23).** Buy Emblem Chests only bought gear chests. It now also buys jewel chests with Emblems of Valor and celestial chests with Emblems of Brotherhood (once unlocked), best chest first. Best Chest Only applies to each kind.
- **Scarab releases the beast (issue #23).** With every sigil collected, the tablet shows Release. The bot now presses it, waits for the beast, then goes on spinning. It costs nothing but the sigils. New option Release Beasts, on by default.
- **Map missions are not opened one by one (issue #23).** A running mission's pin on the map shows its time left, so the bot reads it there. A running mission is opened only once it is finished or inside the free speed-up window.
- **Finished Oracle blessings are skipped (issue #23).** A blessing at its max level is passed without opening its preview.

## 0.7.98 (2026-12-14)
- **The boss stage uses Max Seconds To Reach Boss only (issue #23).** 0.7.97 also timed each wave of your highest stage with Max Seconds Per Wave, so a 17-second limit stepped back before the boss could even appear. Your highest stage is now timed only by Max Seconds To Reach Boss (0 = not timed). Max Seconds Per Wave still covers every other stage, including the one a fallback landed on.
- **Scarab checks the vault after every spin (issue #23).** Spins pay out ancient coins. The bot now looks at your coins after each spin, opens Pharaoh's Vault as soon as it can, then goes back to spinning. Before, it only looked once all spins were done.
- **New Best Chest Only for the Exotic Merchant (issue #23).** Optional, off by default. On, the bot buys only the best gear chest and saves emblems for it instead of spending what is left on cheaper chests.
- **Fewer amounts read off the screen (issue #23).** Arena battle tokens and the Alchemist's Dragon blood, Strange dust and Exotic coins now come from the game's own data (what the bag's Currencies tab shows), so the Arena is no longer opened just to count tokens and the numbers read the same in any language.

## 0.7.97 (2026-12-14)
- **Max Seconds Per Wave now works everywhere (issue #23).** 0.7.96 stopped timing for the whole "Minutes Between Tries" wait after a fallback, so a climb started early (from F2 or by the game) was never timed: Odin's stage 1366 took 5 minutes with a 5-second limit. It also never timed the stage a fallback landed on, where the game repeats one wave. Now every wave is timed at any stage, and the bot counts the game's own "wave cleared" event, so a repeated wave that is cleared quickly never trips it but a stuck one falls back again. Boss fights are still not timed.
- **New Max Seconds To Reach Boss (issue #23).** Optional, off by default (0). If the waves of your highest stage take longer than this to get to the boss, the bot steps back Stages To Fall Back instead of waiting for a boss it will most likely lose.
- **Research Plan fills every slot (issue #23).** With the plan's only step already running, the second Firestone research slot stayed empty. Free slots now go to the plan first, then to the items you ticked in Research Priority. Nothing else is started.
- **Plan numbers shown in game (issue #23).** Open a Firestone or Meteorite research tree and every spot shows its Research Plan number in a small yellow box, so you no longer have to count, even on oddly shaped trees like Meteorite Tree III. The numbers come from the same code the plan uses.

## 0.7.96 (2026-12-13)
- **Research Plan: exact spots and levels (issue #23).** New optional box in F1 > Firestone Research and F1 > Meteorite Research. Number the tree on screen column by column (first column from the left, top to bottom, then the next column). `1:5, 2:5, 3:5, 4, 1` researches spots 1, 2 and 3 to level 5, then maxes 4, then maxes 1. When filled, only those spots are researched, in that order; empty it to use the priority list as before.
- **"Free gold boost unreadable" fixed (issue #23).** On German and other comma-decimal Windows settings the game shows the Temple boost as `+174,7%`, which the bot could not read, so free prestige never ran. It now reads it.
- **Boss tries now count (issue #23).** The Prestige tab showed 0 tries because only Boss presses by the bot were counted. Lost boss fights the game starts by itself at your highest stage now count too, and a Stage Fallback no longer resets the count as if a new run had started.
- **A slow wave now falls back Stages To Fall Back (issue #23).** Max Seconds Per Wave used to step back only one stage, whatever you set. Both a lost boss and a slow wave now step back the number you chose. The time is per wave: each cleared wave starts the clock again.

## 0.7.95 (2026-12-11)
- **Playing another game no longer pauses the bot (issue #23).** Wait For Player counted mouse and keyboard use in any window, so with another game open the bot never did anything. Now only input while Firestone is the window in front counts.
- **Talents: only what you tick is bought (issue #23).** Leave **Talents To Buy** on Recommended and the bot follows the talent guide, as before. Change the list and the bot now buys only the talents you ticked, top to bottom, each to max. Before, a hidden guide plan ran first (that is how Ancient Knowledge got points without being ticked, and why Leadership and Team bonus waited), and unticked talents got any leftover points.
- **New Point Limits for talents (issue #23).** Optional box under the list: `Leadership:10, Battle cry:5` stops those talents at that many points; `0` means never buy it. The Guide plan text box is gone from F1.
- **"Update check failed" fixed (issue #23).** When GitHub's API was blocked or busy, the check failed every hour. The bot now falls back to the releases page, and the updater downloads from the release's fixed address.

## 0.7.94 (2026-12-09)
- **Christmas theme.** The F1 settings and F2 status windows are pine green with red and gold trim, with snow falling behind the rows and twinkling lights under the title bar. The F4 planner page has the same colours, light snowfall and a string of lights (snow and twinkling stop if your system asks for reduced motion). To go back to the usual look, set `UiTheme.Christmas` to false and delete the Christmas block at the end of the planner's styles.

## 0.7.93 (2026-12-05)
- **Chaos Rift balances holy damage levels (issue #12).** Balance now gives one upgrade at a time to the selected unlocked guardian with the lowest holy upgrade level. Your list breaks ties; the next visit starts from the actual levels, not the top of the list. Focus first is unchanged.
- **Scarab claims rewards after milestone 20 (issue #12).** The bot now finds the milestone reward screen and collects from the repeatable Claim button. When vault opening is enabled, it checks the vault before leaving so newly earned ancient coins can be used right away.

## 0.7.92 (2026-12-04)
- **Scarab opens Pharaoh's Vault after earning coins (issue #12).** A separate scheduled vault task no longer postpones the Scarab task's end-of-run vault check; newly earned coins are used immediately. When Scarab has nothing to spend, the separate vault schedule still prevents an unnecessary Tavern visit.

## 0.7.91 (2026-12-03)
- **Dungeon missions are automated (issue #17).** Map > Campaign > Daily missions > Dungeon: the bot fights every dungeon that is open once a day after the reset (F1 > Battle > Dungeon Missions, off by default). A lost dungeon is tried again 4 hours later or after the reset. While dungeons are still locked (70 campaign stars) it says so once a day and waits.
- **New Map mission priority: "Long, then short" (issue #12).** It keeps a set number of long missions running (F1 > Battle > Map Missions > Long Missions Running, default 2, at least Long Mission Minutes, default 90) and fills the other squads shortest first. An unknown priority value now falls back to Shorter first.
- **Leaving a boss fight is no longer counted as a lost boss (issue #12).** Pressing the return/Leave button during a boss fight used to start Stage Fallback as if the boss had won. The bot now sees the Leave, does not step back, and does not count it as a try.
- **Oracle blessings: only the ones you tick are bought (issue #12).** New **Only Listed Blessings** (on by default) means blessings you unchecked in the priority list are never bought; before, when the checked ones were capped or too expensive, the bot moved on to unchecked ones. New **Blessing Strategy**: Focus first (as before: the top blessing first, and lower ones wait while it saves up) or Balance (levels the checked blessings evenly, always raising the lowest one).
- **Liberation "All" no longer warns at a locked difficulty (issue #17).** It stops at the highest difficulty you have unlocked instead of logging "Difficulty switch was not confirmed (4 stars, wanted 5)".
- **Meteorite research works on accounts without the x1/x10 buttons (issue #17).** It refused to buy ("Could not confirm one-level purchasing") when the quantity option was not unlocked yet; with no quantity option every click buys one level, so it now buys.
## 0.7.90 (2026-12-03)
- **The Oracle's gift is claimed again (issue #12).** The game moved the free daily gift in the Oracle market to the "Daily deals" tab, so the bot reported "button is not available" and never claimed it. It now finds the gift card on whichever daily or value-bundle tab shows it (skipping the small gift icons inside the bundles) and reads the next gift time from that card.
- **Town closes promptly after a task that left it open (issue #12).** If you moved the mouse or clicked in the first second after a task like Research, the bot waited a whole scan interval (20 seconds or more on longer settings) before closing Town. It now looks again every second until you pause for 3 seconds, then closes it.
- **Chaos Rift no longer times out partway through (issue #12).** The Mail and Forbidden Knowledge runs it does before the fight counted against Chaos Rift's own Max Task Runtime, so with a short runtime the visit was stopped inside Forbidden Knowledge before any hit. Each of those runs, and the rest of the visit, now get the full runtime. When the runtime is too short for all the hits, the bot stops hitting in time and comes back two minutes later for the rest.
- **No more startup warning about the Stage Fallback seconds description** ("177 chars need about 4 lines"). The help text was shortened to fit its box.

## 0.7.89 (2026-12-03)
- **Scarab no longer opens the Tavern every two hours when you have nothing to spend (issue #12).** It now checks your Noble's tokens (and Pharaoh's tokens if allowed, and ancient coins if it opens the vault) without opening anything, and only goes to the Scarab screen when there is something to use. With nothing to spend it checks again every 30 minutes, silently.

## 0.7.88 (2026-12-03)
- **Scarab spins one token at a time.** It no longer relies on the game's Auto toggle; every x1 spin passes the native token guard and must show the exact token decrease before the next spin.
- **Chaos Rift remembers the guardian-upgrade bubble before opening the rift.** The rift screen can hide it, which made the task skip holy damage upgrades; it now uses the saved state before Forbidden Knowledge and the boss hit.
- **Exotic Merchant closes Town** after its work, including when the merchant screen fails to open.
- **Map Missions keeps your selected order across restarts.** The one-time guide-order migration now saves its marker in the settings file that owns it.
- **Liberation closes reward popups after wins and cleans up its screens after an unresolved battle**, instead of leaving the map open.
- **Stage Fallback now uses Max Seconds Per Wave** (60-second default). Existing minute settings are converted to seconds once, preserving the configured duration.
- **Max Seconds Per Wave works again (issue #12).** It read the enemy health bars, which could not be read in the game ("Enemy health bars could not be read"), so the timer never ran. It now follows the game's own wave counter: every cleared wave starts a fresh timer, and only a wave at your highest stage is timed. Boss fights, farming after a lost boss and lower stages are not.
- **Every boss fight is logged when it ends (issue #12).** The bot follows each fight to its end instead of giving up after a few seconds ("the fight is still running after 16 s"), so the result is logged right away. Boss fights the game starts by itself after clearing a stage's waves are followed too, including the first fight after a climb back, which before went unlogged. A boss the game lost on its own at your highest stage now makes Stage Fallback step back like a lost try of the bot.
- **Stage changes are logged** while Stage Fallback is on ("[Stage] 250 -> 251", at most one line every 10 seconds; in the debug log otherwise).
- **Tavern, Scarab and Pharaoh's Vault close Town when done (issue #12)**, so Town no longer stays open after them.
- **The bot warns when the game's own menu buttons get stuck.** On Dec 2 the game's Town, Map and Guild buttons stopped working for two hours while the game kept running, so almost every task quietly did nothing until the game was restarted. If these buttons stay unusable for 10 minutes, the log now says so once, with the reason (hidden, greyed out or not opening), and again when they work again. Restarting the game fixed it before.
- **No more "Nothing bought: the upgrades menu did not open" right after starting the game.** The Upgrades button is not there yet while the game loads; AutoUpgrade now tries again quietly. If the button stays unusable (or ignores its clicks, as on Dec 2) for 10 minutes, one warning says so instead of a repeat every 11 minutes.
- **Boss Retry no longer skips a try behind a screen the bot left open.** Guild tasks keep the Guild screen open for the next Guild task, so Boss Retry (every minute) sometimes found its button covered and warned "button hidden, open menus: TownGuild" right after Arcane Crystal. It now closes the bot's own leftover screen first and presses Boss. Your own screens are never closed: behind a menu you are using (for example the Library) it waits quietly, and warns only if the button stays covered for 10 minutes.

## 0.7.87 (2026-12-02)
- **Steam no longer stays on "Stopping" after you close the game.** Steam tags the game with its ID, and everything the game starts inherited that tag: the browser opened by F4 (planner) or the Releases button, anything that browser opened later, and the bot's update helpers. Steam counted all of them as Firestone, so it kept showing the game as running or "Stopping" after it had closed, and pressing Stop could also end the update helper. The bot now opens those links and starts its helpers without the tag. If Steam is stuck right now, close any browser that was opened from the game and restart Steam once.

## 0.7.86 (2026-12-01)
- **Stage Fallback now responds to slow waves instead of time spent at a stage (issue #12).** It watches enemy health bars and steps back one stage only when a wave takes longer than the configured limit; cleared/reset bars start a fresh timer. Lost-boss fallback keeps its configured distance, and timed fallback pauses safely if health bars cannot be read.
- **Steam no longer shows Firestone as running after the game was force-closed.** Unity's crash handler, a helper the game starts, could stay open after Close Stuck Game ended the game, and Steam kept the game "running" for hours. The updater helper now closes that leftover crash handler once the game is gone.
- **Arena squad switching follows teams, not slot numbers.** Setting a squad active can make the game swap two teams between slots, so the bot reported "could not set squad 2 active" after a switch that worked, and switched back to the wrong team. It now recognises each team by its machines, fights with the arena team wherever it ended up, and restores your normal team afterwards. A squad with the same machines as the active one is not switched to at all.

## 0.7.85 (2026-12-01)
- **Pirate's Prize claims the paid rewards too (issue #12).** Bubble Rewards now clicks paid-track controls only inside Pirate's Prize when their label is exactly "Claim" and no price is visible; it never buys access to the pass.
- **Daily Liberation Missions wait for the daily reset (issue #12).** After clearing every selected difficulty, the bot schedules its next check two minutes after the reset. If the timer cannot be read, it checks again in 12 hours; interrupted runs keep their short retry.
- **Nested task steps no longer stop the whole bot.** The task timeout and stall watchdog now see steps inside nested coroutines, so a short task limit cannot mistake active child work for a frozen bot.

## 0.7.84 (2026-11-29)
- **Boss Retry logs every boss result.** Right after each press of Boss the bot waits for the fight and logs whether the boss was beaten, with the attempt number (for example "Attempt 3 at stage 250: boss beaten (now at stage 251)." or "Attempt 4 at stage 251: boss not beaten."), even with Stage Fallback off. The wait is at most 30 seconds and never more than half of Max Task Runtime; a fight still running after it is logged at the next try.

## 0.7.83 (2026-11-29)
- **Daily and weekly quests claim every reward, not just the first (issue #12).** The game re-sorts the quest list after each claim, and the bot walked it by position, so it claimed one daily reward and moved on to weekly. It now looks for the first claim button still lit, from the top, until none is left on each tab.
- **Chaos Rift does the boss fight last (issue #12).** A visit now collects the last boss's reward from mail first (when Mail is on), buys the supplies, does the holy damage upgrades, spends the tomes on Forbidden Knowledge (when Forbidden Knowledge is on), and only then hits. Before, it hit first and bought afterwards, so the hits were made without the extra damage. Forbidden Knowledge needs the rift screen closed, so the rift is reopened for the hits.

## 0.7.82 (2026-11-29)
- **Boss Retry finds the Boss button with the Upgrades panel open.** The game moves the button to the middle of the screen under another parent while Upgrades is open, so the bot logged "button missing, open menus: Upgrades" and made no try (issue #12). It now looks for the button wherever the game put it, and logs once where it found it.

## 0.7.81 (2026-11-29)
- **Boss Retry climbs back to your highest stage after a fall back.** After Stage Fallback, the next retry pressed nothing when the Boss button was not available at the lower stage (nothing in the log). It now presses the next-stage arrow until it is back on your highest stage, then presses Boss. Only after the bot itself fell back, so a stage you chose to farm is left alone. New setting "Climb Back After Fallback" (on by default).
- **Chaos Rift: new setting "Use Eclipse Stones" (on by default).** Turn it off to keep and stock eclipse stones: the bot then only hits while it has moonstones.

## 0.7.80 (2026-11-28)
- **Firestone Research numbers follow the game's own list order within a tree** (the way another bot's list that a player confirmed working does), instead of screen position from 0.7.74 and object-name order before that. The log now shows the research that was opened by its object name, and logs the hierarchy, name and screen orders whenever they differ, so a wrong pick can be traced from one log.

## 0.7.79 (2026-11-28)
- **Daily Liberation Missions work on any campaign difficulty.** The task only understood 1 and 2 stars, so a campaign on 3 stars stopped at once, every 4 hours, with "Could not identify the current star difficulty (3)". It now steps from whatever difficulty the campaign is on, and puts the campaign back on that difficulty afterwards. New choices: Current difficulty and Every unlocked difficulty (Easy, Normal and Both still work).
- **Stage Fallback no longer falls back forever.** With a fallback time shorter than Minutes Between Tries, the bot fell back again at every retry and never pressed Boss. After a fall back it now tries the boss once at the new stage before the time limit can apply again.
- **Boss Retry says why it did nothing.** When the Boss button is hidden or disabled (reported with Auto Upgrade on) it now logs one warning with the button state and the open menus, so the cause can be found from the next log.

## 0.7.78 (2026-11-28)
- **Updates install no matter how the game is closed.** The updater only started when the game announced its own quit, so closing it any other way (Steam stop, a crash, a window that was killed) left the old version in place, and one player waited 5 minutes for an update that never came. The helper now starts as soon as a newer release is found and installs when the game ends. The quit step is also guarded so an error while closing can no longer skip the update.

## 0.7.77 (2026-11-27)
- **The Arena fights even when the game ignores the squad switch.** In the logs of two players the game never switched to the Arena Squad, so every Arena run ended with "no fight was attempted" and the Arena was never fought. The bot now fights with the squad that is active and says so in the log. New setting "Fight If Squad Switch Fails" (on by default); turn it off to skip the Arena instead, or set Arena Squad to 0 to stop the switch attempts.
- **The squad switch logs what happens after the click** (is the squads screen still open, which popups are up, is the game waiting for its server), so the cause can be found from the next log.
- **Open Chests opens Oracle's Gifts.** They were left in the bag as an unsupported chest. New setting "Open Oracle's Gifts" (on by default). Their reward screen has not been seen in the game yet, so check the log after the first run.
- **Meteorite Research no longer warns "Could not confirm one-level purchasing" when it is only keeping its meteorite reserve.** It now says "Keeping reserve" and holds.
- **A failed update check logs the readable reason** (for example "remote name could not be resolved") instead of PowerShell's "#< CLIXML" text.

## 0.7.76 (2026-11-27)
- **Focus first no longer stops at the first slot.** It used to buy only the first selected slot and then save gold for it, so nothing else was upgraded. It now buys the first slot as many times as it can, moves on to the next slots, and repeats until nothing is affordable. Balance is unchanged.

## 0.7.75 (2026-11-27)
- **Auto Upgrade buys again in Focus mode.** With many tasks enabled, some task is always due within 30 seconds, and Focus mode waited for it every time, so almost nothing was bought (in one 12 hour log it was allowed to run for about 1% of the time). It now only waits for a task that is ready, running or due in the next 3 seconds. Each press is held 0.1 s with a 0.05 s gap (still five times faster than 0.7.73). Balanced mode is unchanged.

## 0.7.74 (2026-11-27)
From issue #10.
- **The bot no longer turns itself off after a long idle.** Returning to the upgrades after an idle stretch did not reset the stall timer, so the next step looked 500 seconds old and the bot stopped.
- **Auto Upgrade is much faster.** Each button is held 0.05 s with 0.02 s between buttons (was 0.5 s each), so a pass over 7 slots takes about half a second instead of 7.
- **Auto Upgrade no longer blocks itself.** Its own open menu was counted as a screen you opened, so it did not close and did not run again.
- **New: Keep Upgrades Open.** Leaves the upgrades menu open between bursts so Upgrade Every can go down to 1 second. Tasks close it when they need the screen. Off by default.
- **Stage Fallback takes every stage you asked for.** It now waits for the arrow to come back after each step instead of stopping after one.
- **Tasks leave the town and arena screens sooner.** The wait for your input before cleaning up is 3 seconds at most.
- **Expedition reads the real timer and runs when it ends.** It waits for the timer text to fill in, understands timers written as "6h 59m", and is scheduled for the real end time instead of the end time plus the six-hour bubble margin that showed as 7 hours. If it cannot read a timer it checks again in 10 minutes.
- **Tasks no longer sit on "Ready" behind an upgrade pass.** The first Auto Upgrade round has to finish before a waiting task starts, and at one press per second a round of 7 slots held every task for 7 seconds or more. The faster presses cut that to about a second.
- **A stopped or frozen game no longer turns the bot off.** If the game stops updating (minimised, a hitch while it talks to the server, the PC asleep) the stall timer starts over instead of reporting a task that "has not advanced" for minutes.
- **After a task, the hub closes within about a second** instead of two scan ticks later when nothing else is due.
- **Numbers on PCs that group thousands with dots are read everywhere.** Chaos Rift shop prices and balances ("costs 5; have 1.187" was 5000 and 1,187), Arena power and rank, and the prestige gain preview now follow the same reading as the Tavern.
- **Firestone Research numbers follow the screen.** Node 1 is the top left, counting left to right and then down, as the setting text says. Tree 2 moves its nodes around, so counting by the game's object names picked the wrong ones. If positions cannot be read the old order is used.
- **Two F1 descriptions fit their box again** (Player Quiet Seconds and Temple Prestige check interval).
- **Auto Upgrade no longer treats a menu you open yourself as its own** once the bot's own menu has closed.

## 0.7.73 (2026-11-27)
From issue #10.
- **Numbers with a dot for thousands are read correctly.** The game prints numbers with the PC's own format, so a German, Dutch or Spanish system shows 1,528 beer as "1.528". The bot read that as one and a half, so the Tavern said "Not enough beer: 1.528 of 1500" and never traded. Counts and costs now read dot and comma thousands the same way (this also fixes counts such as mystery boxes and pickaxes on those systems).
- **Pressing the bot's own hotkeys no longer holds the schedule.** F1 to F15 and your three configured keys used to count as "the player is using the game", so pressing F7 or F2 delayed every task by the Wait For Player time.

## 0.7.72 (2026-11-27)
- **Chaos Rift no longer reopens every three minutes.** From an overnight log: the Guardian holy upgrade bubble stayed lit, and because the rift screen covers that bubble during the visit, the visit never started the three hour wait for it. The bubble lit the rift again as soon as the visit ended, 26 times in a row. A visit started with that bubble lit now starts its wait straight away.

## 0.7.71 (2026-11-26)
- **Close Stuck Game (Seconds) has its own slider range.** In 0.7.70 the F1 slider for it was capped at 60 instead of 300 and had no description text sized for the box. Behaviour is otherwise the same.

## 0.7.70 (2026-11-26)
- **A game that will not close no longer blocks the update.** The updater waits for Firestone to exit before installing, so a game that hangs on shutdown meant no update and a "Stop" button on Steam for as long as it lingered. The same helper now closes Firestone if it is still running 30 seconds after you quit, then installs the update. New setting F1 > General > Close Stuck Game (Seconds): 10 to 300, 0 turns it off. It works even with Auto Update off.

## 0.7.69 (2026-11-26)
- **Scarab Auto says why it stopped.** The log line "Auto stopped at the token permission, balance, mode, or receipt boundary" now lists every value it checked (tokens, cost, currency, quantity, which icon is showing), so a Scarab Game that opens and plays nothing can be pinned down from `Latest.log`. No behaviour change.

## 0.7.68 (2026-11-26)
Fixes from issue #9.
- **Tasks leave the guild and town screens again.** The screen a task leaves open on purpose was counted as "a screen you opened", so the cleanup after it waited three times as long as Wait For Player, and any mouse movement held it back. That hub is now the bot's own: it is closed after a 10 second pause in your input (or Wait For Player if that is shorter), and it no longer delays the next task.
- **Tasks no longer sit on "Ready".** Same cause: the open hub made every due task wait 60 seconds instead of 20.
- **Auto Upgrade works while you play.** 0.7.66 skipped every burst while you were using the mouse, so after a prestige almost nothing was bought. It now holds back only while you are busy on a screen of your own; playing on the battle screen no longer stops it.
- **Chaos Rift stops reopening every few minutes.** The Magic Quarters bubble can stay lit while no holy upgrade is possible; after a look at it the bubble now waits three hours.

## 0.7.67 (2026-11-26)
Follow-up to issue #6 from Odin099's screen map and report.
- **Stage Fallback finds the real arrow.** The battle screen's arrow next to the stage number is `goBackStage`, a hold-to-repeat control. The bot now looks for it by that exact path, and if a normal click does not lower the stage it tries a pointer press and then a short hold. Every step must still lower the live stage or the fallback stops.
- **Boss Retry no longer waits for you.** Since 0.7.66 it sat on "ready" while you were using the game, and only RUN started it. Pressing Boss never closes your screen, so it now ignores Wait For Player.

## 0.7.66 (2026-11-25)
Fixes and requests from GitHub issues #6 and #8 (thanks, Odin099).
- **The bot waits for you on every screen.** Before, it only held off when a menu was open and you had clicked in the last 12 seconds, and the idle cleanup and AutoUpgrade did not wait at all. Now any click, key, scroll or mouse move holds tasks, the idle cleanup and AutoUpgrade for **Wait For Player** seconds (F1 > General, 20 by default), and a screen you opened yourself stays yours three times as long. F2 RUN still goes right away.
- **Temple Prestige no longer closes your menus every minute.** It checked every minute, and each check closed every open screen first. The stage, stall timer, boss tries and growth sample clock are now read without opening anything, and the Temple opens only when a trigger is close. New **Check Every (Minutes)** setting (10 by default, 1 to 60); a ready stall timer or hourly sample is never delayed by it.
- **Boss Retry no longer closes your screen.** Pressing Boss works over any menu, so the cleanup before and after it is skipped.
- **Stage Fallback (Boss Retry, off by default).** After a lost boss, or after **Max Minutes At One Stage** (30 by default), the bot steps back **Stages To Fall Back** (3 by default) and tries again after **Minutes Between Tries**. Each step must lower the live stage or it stops. The arrow is found by name, or as the button just left of the stage number. If the battle screen's previous-stage control is not recognised, the log says so once and the bot presses Boss as before.
- **Chaos Rift is not opened when there is nothing to do.** It no longer has an hourly timer; its bubbles bring it back. A visit with nothing to hit or buy mutes the rift for 3 hours, and Magic Quarters opens only when the holy upgrade bubble is lit.
- **Auto Upgrade on Balance maxes every slot.** It pressed each slot once per burst. It now goes round the selected slots again and again until none can be bought (up to 20 rounds), finishing its first round before a waiting task and giving way after that.
- **Free Pickaxes respects the threshold.** Below the threshold it reopened the guild shop for every new pickaxe. It now comes back when enough should have built up, and the bubble stays quiet until then.
- **Firestone Research fills both slots.** When both researches had finished, it claimed one, started one and left. It now claims every finished slot and fills every empty one in the same visit.
- **Daily Rewards finds the Mystery Box on the Extreme Value Bundle screen.** Game 9.1 moved it again; the box is now found by name on whichever store tab or bundle screen shows it.
- **Events claim rewards on every tab.** Decorated Heroes, the New Player event and other events with their own screens were skipped because only the mini event challenges tab was checked. Every tab of the opened event is now checked for free claim buttons.
- **Tavern plays the full card game.** It left as soon as the play button hid during the deal; it now waits for the deal and the token change. Beer trades that cannot read the price or balance now say so in the log instead of stopping silently.
- **Awakening reads the price and crystals even when the game moves them.** When the usual price text was empty, the bot opened the screen and closed it without pressing anything; it now finds the price inside the awaken button and logs what it read.

## 0.7.65 (2026-11-21)
- **Talents follow a staged plan by default.** Talents now work through a step-by-step plan ("Guide plan" in F1 > Talents) before the priority list: all main attributes, Leadership and Trainer skills first, then Meteorite hunter, Raining gold, Expeditioner and the later tiers, each raised to its stage level before the next step starts. Steps that are already done are skipped. Steps are written Name#copy:level, where #2 is the second copy of a repeated talent counting from the top tier. Clear the field to use only the priority list as before.
- **Arena squad switch checks the game's own selected squad.** The log showed the Set active click closing the squads screen while the squad flags still said the old squad, so the arena never fought. The bot now also reads the game's selected squad, asks the game to select the squad if the click did not, logs both states, and restores your squad only when both agree it is back.
- **Daily Rewards waits for a claim button to become clickable.** A lit Scarab free token bubble with a button that was still opening made the task reopen the shop every few minutes; it now waits a moment and goes quiet for 3 hours when the claim cannot be confirmed.
- **Meteorite Research logs why it could not confirm one-level purchasing** (quantity, button state, level text, cost, balance) so a stuck research can be diagnosed from the log.
- **Strange Dust To Keep (Alchemist and Magic Quarters).** The Alchemist's dust experiments and guardian Enlightenment both spend Strange Dust, which kept some accounts near zero and unable to reach the 1,000 dust Tier 2 soulstones need. Each now has a reserve setting that is never spent into. It defaults to 0, so nothing changes until you set it.
- **Chaos Rift leaves war machine tokens alone.** Moonstone purchases use expedition tokens, which the guide ranks below war machine levels. The rift now skips a purchase that would take tokens a war machine level is waiting for.
- **Firestone Research default order follows the guide again.** Raining Gold first, then Trainer Skills, Expeditioner and Attribute damage. Firestone Finder moves down (the guide calls it weak in this tree) and health and armor go last. Lists you never edited move once; edited lists are left alone, and Recommended restores it.
- **Open Chests now covers every chest the game has.** Mythic, Titan and Angel gear chests, Diamond through Bloodstone jewel chests and Solar through Constellation celestial chests were skipped before. Chests that show a requirement are still kept, and each type has its own on/off switch.
- **Soul Shard advisor in the Planner (F4).** Lists soulstone enchants for your heroes in the guide's order (Wisdom, Faith, Charisma, then Focus, Stamina, Courage), crew heroes first, then cheapest level, with the real cost from the game. "Spend for me" enchants them through the Hall of Heroes up to your budget and stops at the first enchant the game refuses. It only runs when you press it.
- **Engineer Tools works again.** Clicking the Engineer building opens a small Engineer/Garage chooser first, and the task never picked Engineer, so it logged "Could not open the tools screen" every run. It now picks Engineer, then opens the tools screen.
- **Daily Rewards finds the Mystery Box and the Scarab free token again.** The game moved both to new screens in the Store and the Scarab shop, so the bot logged "could not be found" and retried every few minutes for days. It now looks in the new places.
- **Arena squad switching clicks the squad card's real "Set active" button.** The button it used before closed the squads screen without switching, so the bot gave up after one try. It now reopens the screen and retries, and logs what it tried.
- **Meteorite Research can buy the last level.** With one level left the game hides the quantity button, and the bot treated that as "could not confirm one-level purchasing" and never bought it.
- **The bot leaves your screens alone.** If you clicked or typed in the last 12 seconds and a screen is open (Tree of Life, a hero, the shop), a due task waits instead of closing it. A task you start with RUN still goes right away.
- **Six F1 descriptions no longer get cut off** (Talents, Oracle, Firestone Research, Enable All On Launch, Record Arena Matchups).

## 0.7.64 (2026-11-18)
- **F2 RUN now really runs the task next.** Before, any task with a lit notification bubble (Arena, Quests, Chaos Rift and so on) went first, so a task you pressed RUN on could keep getting pushed back. RUN now puts the task at the front of the line.

## 0.7.63 (2026-11-15)
- **Run any task now from F2.** Every task in F2 has a **RUN** button next to its ON/OFF switch. It skips the task's timer and bubble cooldown so the bot runs it next. If the bot was stopped, RUN starts it.
- **Priority orders re-checked against Aurora's Steam Complete Guide** (October 2026 update) and the game's own upgrade names:
  - **Talents** now start with the two one-point auto-ability talents, then Librarian, Alchemy, Twin dragons, Battle cry, Fate, Expeditioner, Trainer Skills, Coworkers, Meteorite hunter and Raining gold. Crit, Weaklings, Powerless, Dodge, Expose Weakness and Guardian power come last. The old list named talents the game doesn't have ("Party - Auto Abilities", "Attribute damage/health/armor"), so those entries never did anything; the party one is **Auto attacks** in game.
  - **Firestone Research:** research-time cuts first (Trainer skills, Expeditioner), then Firestone Finder and Raining gold. Critical loot moves last.
  - **Meteorite Research:** research time, Raining gold and Firestone effect first.
  - **Exotic Merchant:** Firestone Finder first, then Raining gold.
  - **Personal Tree:** Battle cry and Miner first, then Firestone Finder and Raining gold. The list now uses the game's names (adds Miner and the hero-type upgrades; drops "Prestigious" and "Guardian", which don't exist there).
  - **Oracle:** Fate, then Firestone Finder and Raining gold. Removed blessing names the game doesn't have.
- Lists you never edited move to the new order once on this update. **Lists you changed are left alone**; tap **Recommended** in F1 to switch.
- **War machines get expedition tokens first** (guide order). When a war machine has its parts but not enough tokens, the Personal Tree leaves that many tokens alone. Turn off **F1 > Personal Tree > War Machines First** to go back to the old behaviour.
- **One chest kept for the daily quest.** Open Chests leaves the last chest unopened so tomorrow's "open chests" daily quest always has one. Turn off **Keep One For Daily Quest** to open everything.
- **Map missions run shorter missions first** (guide advice). Players still on the old default switch once; pick "desc" in F1 for longest first.
- Not changed: the bot already never spends gems, which matches the guide's "never spend gems on chests or scrolls".

## 0.7.62 (2026-11-13)
- F4's Void Crystal advisor now defaults to **Balanced gear - rings first** for both recommendations and Spend for me. It balances next-upgrade costs across the roster, weighting rings four times higher; at the 4x boundary, cheaper gear catches up.
- Selecting a hero limits this strategy to their gear. Existing damage, health, armor, gold and gear-power goals remain available. Balanced priority is a cost rule, not a predicted stat gain or combat simulation.
- Spending still re-reads and re-ranks before each enchant, enforces the confirmed budget, verifies the exact price and level change, and stops on uncertainty or after 40 enchants.

## 0.7.61 (2026-11-12)
- **Healer-aware squads:** Campaign and Arena auto-builds now include a healer whenever you own one, while keeping a tank whenever available. This applies to both the Auto-build button and scheduled auto-apply.
- The planner still compares machines and crews together using the selected mode's power. Machine replacements cannot drop the last required healer or tank; remaining places stay power-based.
- Added focused planner regression coverage for role guarantees, missing roles, small rosters, mode-specific power and crew assignments. Live combat results are not a win guarantee.

## 0.7.60 (2026-11-07)
- **Void Crystal black-screen fix:** spending now chooses an unlocked hero through that hero's own button. It no longer mistakes the hero's position in the list for their ID, which could select a locked hero such as Muriel or Blaze and break the Hall of Heroes.
- The same fix applies to ethereal shard spending. Both wait for hero selection to finish and stop if the requested unlocked hero cannot be confirmed, instead of cycling through unverified heroes.
- Crystal rankings, spending budgets and exact purchase checks are unchanged.

## 0.7.59 (2026-11-04)
- **Gear detection fixed:** the game can expose empty placeholder entries in one gear list even when you own gear. The Crystal advisor now reads the populated gear list, including on new accounts.
- **Void Crystal optimization:** F4 now automatically compares current gear across your roster without requiring a hero choice. Damage, health and armor use the current party's stats to estimate the benefit of personal gear, alongside global gear from the whole roster. Gold and gear power are separate goals; gear power helps unlock tiers and missions, not war-machine power.
- The advisor compares each next enchant's actual level multiplier and cost, shows its current and next effect and gear-power gain, and sorts by estimated benefit per crystal rather than price alone. These are next-upgrade estimates, not a combat simulation or a guarantee of the best complete budget plan.
- **Spend for me** re-reads and re-ranks the best affordable upgrade immediately before each click, checks for changed gear, and retains the budget, confirmation, exact-receipt and 40-enchant safeguards. It can also use the gear screen on new accounts that do not yet show the gear-category button.

## 0.7.58 (2026-11-04)
- **Void Crystal advisor fixed.** It could list no gear at all even when you had crystals, because of an unverified enchant-cap check and how the game numbers your hero's gear tier. Tier 1 gear is always included now, and each rarity's cap is read the way the guides describe it (+2 enchants per rarity step). When nothing qualifies, F4 and the log (`[Crystals] Gear scan`) say why: how many pieces are capped, in a locked tier or empty.
- **Guide-backed priority orders for everyone.** Talents, Oracle, Personal Tree, Forbidden Knowledge, Meteorite Research, Firestone Research, Exotic Merchant and Event Exchange now ship in the order the community guides recommend (Aurora's Steam Complete Guide, the Steam War Machine guide, the Firestone Fandom wiki and firestone-idle-rpg.de). Talents lead with **Battle cry** and **Fate**; the Oracle leads with Fate, then Guardian Power. Locked upgrades are skipped until you unlock them, so nothing stalls.
- On this update each of those lists is switched to the guide order **once**. After that your own edits are kept.
- Every ordered list in F1 has two new buttons: **Clear** empties the list and **Recommended** puts the guide order back.

## 0.7.57 (2026-11-03)
- Meteorite Research now protects **Meteorites To Keep** using the game's actual balance and cost, not rounded screen numbers. It buys at x1 and checks the latest reserve again at the purchase click, so changes to the setting take effect before the next purchase.
- Research waits for both the level increase and the exact meteorite debit before buying again. Changed selections, prices or unreadable values stop spending; an unaffordable higher priority still blocks cheaper lower priorities.
- Meteorite Research reads names and unlocks directly from the live tree instead of relying on remembered previews. Your existing reserve and priority settings are kept. A purchase already sent to the game can still finish if you raise the reserve afterward.

## 0.7.56 (2026-11-03)
- New **Void Crystal advisor** in F4: choose hero damage, health, armor or gold, then see the cheapest matching gear enchants across your whole roster. Global gear counts even on benched heroes. Pick one hero to include their personal weapon, chest and boots. These upgrades help heroes, not war machines.
- Prices, current effects and next effects are read from the game. Locked tiers, missing gear and maxed enchants are excluded. Equal-price ties favor relics because they help all three hero stats.
- **Spend for me** starts only after you enter a crystal budget and confirm. It re-reads prices and re-ranks after every enchant, verifies both the level and exact crystal debit, and stops on changed data or an unconfirmed result. There is a Stop spending button and a 40-enchant limit per request. No crystal purchases, tier unlocks or other currencies are used.
- Crystal spending waits for the bot's current job, pauses AutoUpgrade, blocks overlapping planner actions and cancels on game scene changes. New accounts can load the hero advisor before their war machines are available.

## 0.7.55 (2026-11-03)
- New accounts: the bot now waits while the game's guided tutorial has a step on screen, instead of clicking over the highlighted button. AutoUpgrade and AutoSkill pause too, and the upgrades menu stays open for the tutorial's own upgrade step. Tasks show **Tutorial** on F2 while this happens.
- Tasks for features the game hasn't given you yet (Tavern, Guild, Oracle, Arena, World Map and the rest) are held back until the game unlocks them. F2 shows what each one is waiting on, like **Locked (Guild)**, and the log says when the game unlocks it. Accounts at level 200 and up work exactly as before.
- Story pop-ups are clicked through between tasks: story dialogue, Aurelia's tips and "New hero!" screens. Finished storyline chapter rewards are claimed. Nothing is clicked while the tutorial is forcing you to press something.
- AutoUpgrade no longer clicks the upgrade-mode button over and over on accounts that don't have it yet.

## 0.7.54 (2026-11-03)
- War Machine Planner: **Mission needs** now comes straight from the game. Firestone patch 9.1.4 raised the recommended power on war machine campaign missions, and the planner's old estimate ran low, so it could say you were ready when you weren't. The ring, the verdict, "Power covers up to" and the power curve all use the game's numbers once the planner is linked. Until then it shows the old estimate with a note saying so.
- The mission box and the curve follow however many campaign missions the game has, instead of assuming 90.
- Checked the bot against patch 9.1.4: it builds against the updated game and loads cleanly. Campaign fighting doesn't use recommended power, so it's unaffected.

## 0.7.53 (2026-11-03)
- War Machine Planner: dragging a hero from the bench into a machine works again with live game data. Hero IDs from the game are numbers, and the drop compared them as text, so heroes could be moved to the bench but not back. Saved crews with mixed IDs are repaired on load, and the live refresh waits while you're dragging.
- New **War machine tier list** panel ranks every machine S to C for long-term investment, grouped by damage, tank and healer, with a goal squad (Cloudfist, Talos, Thunderclap, Goliath, Hunter) to work toward. Each role says the best machine you have and what to hope for. Tiers come from a Japanese player wiki (Sept 2025), with 2024 arena simulations from a Steam guide as a second opinion in each tooltip.
- Tier badges now appear on every machine in the bays, the garage, the advisor picks and the level and blueprint tables. Hover one for why it's ranked there and what to spend on it. The advisor adds a caution when its pick is tier C. Auto-build still picks by today's numbers.
- Planner text now says **jewel chests** (Wooden, Iron, Golden and up) give war machine parts and conduits, not gear chests.
- New [War Machine Guide](WAR-MACHINES.md): jewel vs gear chests, how unlocks work, the tier list, where to spend, expedition token tips and the chest timing trick, including which bot chest settings to untick for it.

## 0.7.52 (2026-11-03)
- War Machine Planner: the upgrade advisor was rebuilt. It used to charge a whole machine level as a single workshop upgrade, so levels looked up to about 20 times cheaper than they are, and it listed each level four times and compared machines by parts they cannot share.
- The advisor now opens with two picks, the best machine to level and the best blueprint to buy, followed by a level table and a blueprint table. Levels count the real number of workshop upgrades from the machine's current XP (each upgrade costs 500 expedition tokens, 20 screws, 12 cogs and 1 metal and gives 100 XP). Blueprints show the stat, the cost and the level cap.
- The advisor checks each machine's own screws, cogs and metal and your expedition tokens and blueprints. When the best-value machine is short on parts, it suggests the best machine you can level now.
- Hover tooltips (or tap the **?**) explain the planner's numbers: parts needed for a machine and where to get more, level and blueprint costs, overdrive, Game check, power, crew gains, shards and the advisor's columns.
- The planner now reads each machine's XP and parts and your expedition tokens, blueprints and ethereal shards from the game.

## 0.7.51 (2026-11-02)
- War Machine Planner: Auto-build now picks machines and crews together. A machine that is weak on its own but gains a lot from the heroes available to it can now make the squad. Arena mode places crews by arena power.

## 0.7.50 (2026-11-02)
- Notification quiet periods and the separate Chaos Rift and Mystery Box retries now survive game restarts. Scheduled task checks are not blocked by a quiet notification.
- Saved task schedules and retry delays are shared across accounts on the same installation, so switching accounts can carry over a wait.

## 0.7.49 (2026-11-02)
- Free Pickaxes now waits at least ten minutes before retrying an unreadable quantity or an unconfirmed claim while the game stays open, even if its notification remains lit.
- After a confirmed prestige, the bot waits briefly for the completion screen and its Start now button instead of missing a screen that appears after the stage resets.

## 0.7.48 (2026-11-02)
- Arena falls back to the current squad only when the chosen squad is confirmed empty. Unreadable squad data stops the fight instead of being mistaken for an empty squad.
- Free Pickaxes confirms claims only from a readable quantity decrease or a newly visible claimed marker; uncertain claims are retried.
- Mystery Box claims require a claimed marker or rewards screen, and an unconfirmed claim is retried without postponing other daily rewards. Opening boxes requires a readable amount and a free control with no visible price marker.
- Chaos Rift's six-hour retry no longer mutes Guardian Holy Upgrade notifications.
- Temple's delayed previews preserve the next hourly growth sample, including when a boss or stall trigger checks a zero boost.
- These changes passed simulated regression checks, but the Arena empty-squad representation and the Mystery Box store tab have not yet been verified in the live game.

## 0.7.47 (2026-11-02)
- Balanced AutoUpgrade uses idle gaps even when a scheduled task is less than 30 seconds away. Frequent Temple and boss checks no longer keep it paused between tasks; ready and running tasks still take priority, and Focus keeps its early pause.
- Free Pickaxes no longer reports a successful claim as failed. The game counts down unclaimed pickaxes after a claim, and the bot now checks for that.
- Arena: if the chosen Arena squad has no war machines, the bot warns once and fights with your current squad, instead of skipping Arena forever.
- Chaos Rift: when the game shows a message instead of opening the Rift, the bot logs the message text, closes it, and waits 6 hours before trying again.
- Open Chests also opens Mystery Boxes from the Bag (F1 setting **Open Mystery Boxes**, on by default).
- The free Mystery Box claim switches to the store's value-bundle tab when the store opens on another tab. An already-claimed box is logged as information, not as a warning.
- Temple: when a trigger fires but the minimum boost or run age is not reached yet, the bot waits a few minutes before the next check instead of reopening the preview every minute. All reset safeguards are unchanged.

## 0.7.46 (2026-10-31)
- Temple Prestige now recognizes a displayed `+0%` as a real zero boost instead of an unreadable value, while still refusing to empower until the preview shows a positive boost.
- A zero-boost growth sample is remembered, so ordinary one-minute checks no longer reopen the Temple for that same first sample. Hourly growth reads and qualifying boss/stall checks remain active.

## 0.7.45 (2026-10-30)
- Temple Prestige now reads the game's minutes-and-seconds run clock (for example, 35:47) as a fraction of an hour, instead of treating minutes as hours. Invalid seconds still fail closed.
- The F2 task list now has an ON/OFF switch beside each task, connected to the same saved enabled setting used in F1.

## 0.7.44 (2026-10-30)
- AutoUpgrade now finishes its short balanced pass across selected slots before handing the game back to the main bot tasks. A task no longer interrupts the pass after only the first few upgrades.

## 0.7.43 (2026-10-30)
- Fixed Temple prestige cancelling itself when opening the Temple hides the battle HUD. Stage checks and boss retry tracking now read live game data, including the final safety check and reset confirmation; missing or changed data still prevents a reset.
- Prestige cancellation logs now include the before/after stage, boost and run-age readings.
- Free prestige handles the extra confirmation only after opening it from the verified free control. Existing, unrelated, priced, or changed confirmations are left untouched.
- Remembered upgrade names no longer change when menus move in the UI hierarchy. Existing Oracle name mappings are reused instead of opening every preview again.
- Scarab uses the game's Auto mode, with currency checks guarding each native spin. Pharaoh's tokens still require the separate opt-in, off by default; gems and token purchases remain excluded.
- Awakening uses Auto with an x1, x2, x5, x10 or x20 amount selector. It spends every affordable selected batch instead of stopping after ten clicks, without falling back to another amount or buying crystals.
- Both Auto activities confirm currency use and turn Auto off when finished, stopped, or interrupted. A task time limit can split a large balance across visits.
- Talents read names, levels and unlock state from the live tree and open only eligible priority previews, rather than discovering every name through a popup.
- Compatible town and guild tasks reuse their hub instead of returning to battle between each task. Popup cleanup remains; battle tasks and idle upgrade windows still return to the battle screen.

## 0.7.42 (2026-10-30)
- Temple prestige prioritizes the growth-efficiency trigger, then repeated boss attempts at the same stage, with a selectable 30-minute or 1-hour no-progress fallback. The free preview is used only when a trigger and the minimum run age and boost are verified.
- Liberation Missions can target Easy (1 star), Normal (2 stars) or both, and verifies difficulty changes before starting fights.
- Battle Pass skips scrolling the reward track when its rewards marker is present but hidden; it retains the conservative scan if the marker is missing.

## 0.7.41 (2026-10-30)
- Added opt-in local Arena matchup recording for confirmed bot-started wins and losses. It saves preview formations, available game-reported stats, displayed powers and outcomes as append-only JSON lines without player names, account IDs or changes to fight decisions. Missing values remain null.
- Recording is off by default, including with Enable All On Launch. Write failures are logged. The per-machine preview stats have not been validated against combat and are not a win predictor. No live Arena fights were performed for this release.

## 0.7.40 (2026-10-30)
- Arena rejects missing, malformed, nonpositive or unsupported power readings instead of treating them as easy opponents or disabling the power limit. It selects the lowest readable opponent within the configured percentage; displayed power is not a win prediction.
- Before starting a fight, Arena rechecks the selected opponent's name, rank and power, the preview squad power, the configured squad and the fight control. Existing or mismatched previews, changed values and unconfirmed starts or results stop the batch. Arena reads the actual win/loss indicator instead of guessing from the result popup's generic name.
- The optional once-daily exception still permits the weakest opponent above the limit after 20:00 when all three opponents are readable and refresh is unavailable. It records an attempted exception before the click so an uncertain result cannot trigger another that day. Refreshes must produce a stable changed list.
- Squad switches are verified, and Arena reserves task runtime for restoration and logs when it cannot verify the original squad. Stopping the bot, changing accounts or closing the game mid-task can still interrupt restoration; check the active squad afterward. Regression tests cover selection, preview and result failures, daily attempts, refreshes and squad switching. Live Arena fights were not performed for this release.

## 0.7.39 (2026-10-30)
- Added opt-in General > Enable All On Launch (off by default). At each fresh game launch it enables Bot Auto Start, AutoUpgrade, AutoSkill and every task's Enable switch without changing priorities, reserves, combos or optional spending settings. Manual off choices remain off for the current process, including account switches.
- AutoUpgrade and AutoSkill stop on gameplay-scene unload and rebuild workers and cached targets when gameplay returns. Bot manual stop also survives scene/account transitions. Unrelated additive scenes do not interrupt automation.
- F6/F8 and F1 Enable switches now share the same desired state. Enabled AutoSkill starts automatically when gameplay is ready. Empty combos and worker failures turn the setting off with a warning instead of displaying a false on state or restarting every frame.
- Coroutine guarding now catches nested iterator and Current-getter exceptions, disposes nested iterators, and reports failure once. Scene changes cancel active upgrade holds and pending menu cleanup.
- Regression coverage exercises launch overrides, real Main scene callbacks, manual-off preservation, F1/hotkey reconciliation, nested failures, cancellation and pointer release. These fixes cover concrete failure paths; an account switch that does not reload the gameplay scene has not been live-verified.

## 0.7.38 (2026-10-30)
- F1 has a scrolling update notice and Releases button. When Auto Update is on, a separate helper checks for newer releases; the notice explains when to close the game, wait for the updater, and reopen. The installer waits for the game to exit and skips the swap if the game was restarted too early.
- Prestige has its own F1 tab with the last decision and run reading, exact boost and growth-threshold inputs, and clear disabled/stopped states. Its scheduled check has priority over ordinary tasks.
- Prestige checks only the observed free empower control, rechecks the run before resetting, supports the game's day/hour/minute/second run timer, rejects unreadable boost or run-age values, and starts fresh for an untracked or discontinuous run. Similar-age account switches cannot always be detected. The growth-rate rule remains an adjustable estimate, not a guaranteed optimum; the paid 2x option is never used.
- Priority chips now preserve and display the order you choose. Meteorite Research, Personal Tree, Forbidden Knowledge, Talents, Oracle Blessings, Exotic Merchant and War Machines fill available higher tiers before lower tiers; Event Exchange follows its selected order. A purchase cap or an unaffordable higher tier no longer causes those buyers to spend on a lower tier.
- AutoUpgrade and guardian holy-damage upgrades now offer separate **Balance** and **Focus first** strategies for their uncapped choices. Balance remains the default; Focus first saves for the highest available selected slot or guardian. Both use the chosen order.
- War-machine blueprint types can be ordered when upgrading all types. The bot opens the relevant workshop or blueprint tab before reading its corresponding currency, and keeps independent retry decisions for the two currencies.
- The Exotic Merchant reads upgrade names and levels from the game's upgrade components and skips level-locked entries. Other preview-based trees remember discovered names across launches, and verify an already-open preview still matches before spending; prices and completion state are not persisted.
- Firestone Research selects its documented one-based priority IDs and verifies preview and research-slot changes, including multiple open slots.
- Task status and persisted schedules now use the actual due time for bubble-based fallback checks. Map Missions, research, Alchemist, Engineer and Warfront use direct navigation where a bubble does not open the required screen; unreadable counters and timers are retried instead of being treated as success.
- Map Missions waits up to four seconds for the free-squad counter. AutoUpgrade reports common reasons for idle cycles and sends a balanced pointer-down, pointer-up and click sequence, including releasing a held button when stopped. These changes address observed code paths, not a confirmed diagnosis of issue #3's current report.

## 0.7.37 (2026-10-29)
- Community Discord server is live: https://discord.gg/U4APWwTa7F (announcements, install help, bug reports, suggestions). Linked from the website, README and release readme. No code changes.

## 0.7.36 (2026-10-29)
- Auto Update (F1 > General, on by default): when the game closes, a hidden helper downloads the newest GitHub release and swaps Mods\ZdbrusBot.dll; the new version loads on the next launch. No web code runs inside the game. The old DLL is kept as ZdbrusBot.dll.bak and the result is logged to UserData\ZdbrusBot_update.log. Everyone must install 0.7.36 by hand once; after that updates are automatic.

## 0.7.35 (2026-10-29)
- Mail: with 'Delete After Claim' on, mails that have nothing to claim (event announcements, already-claimed ones) are now deleted too. Before, the first such mail stopped the run and the mailbox was opened again every 30 minutes for nothing. A mail whose claim failed is kept. If a run claims and deletes nothing, the next one waits 3 hours.

## 0.7.34 (2026-10-29)
- Every task: a lit bubble that a run could not clear now backs off 3, 6, 12, 24, then 60 minutes instead of re-running every 3 minutes all day. The count resets when the bubble clears.

## 0.7.33 (2026-10-29)
- Arena only switches squads when there are battle tokens to spend, and runs all its fights under one switch instead of switching to the arena squad and back for every fight.

## 0.7.32 (2026-10-29)
- The 35-line task table is now printed at most once every 10 minutes instead of after every task (Boss Retry alone printed it every minute).

## 0.7.31 (2026-10-29)
- Every bot click now closes the 'locked guardian' and 'locked war machine' info popups the moment they appear, so no task (Chaos Rift holy upgrades, War Machine, any tile loop) can be blocked by one. Before, only Chaos Rift closed one, and only after the task ended.

## 0.7.30 (2026-10-29)
- Chaos Rift: confirmed live that Tomes of Power and holy upgrades work. Fixed the locked-guardian popup (Reach level 50 at the personal tree of life) staying open: the holy-upgrade loop clicked every guardian tile and never closed that popup for locked guardians. It now closes it and moves on.

## 0.7.29 (2026-10-29)
- Oracle Blessings no longer opens every blessing when you cannot afford it: unaffordable (or maxed) blessings are skipped for 6 hours, and the Oracle is not opened at all when all of them are skipped.
- Removed the once-a-second 'lvlUpButton/buyButton' debug log line.

## 0.7.28 (2026-10-29)
- Open Chests now closes the 'New items' (Equip) popup that gear drops leave open. Confirmed live in 0.7.27: all 10 chest types opened, but that popup stayed on screen.

## 0.7.27 (2026-10-29)
- Forbidden Knowledge and Talents priority chips now list every upgrade/talent name from the Firestone wiki (all three dark gods; all 46 talent tiers), not just the old defaults.

## 0.7.26 (2026-10-29)
- Settings: the typed lists (Event Exchange items, Personal Tree, Forbidden Knowledge, Talents and Meteorite Research priorities, and which Bubbles to open) are now tick-box chips in the panel instead of text. Ticked items are saved in the list's fixed order (the default priority order). Firestone Research priority stays typed because its order is yours to choose.

## 0.7.25 (2026-10-29)
- Open Chests: the 'Chests To Keep' text box is replaced by one checkbox per chest type (Common, Uncommon, Rare, Epic, Legendary, Wooden, Iron, Golden, Comet, Lunar), all ticked by default. Each is tied to the chest tile's game id, not its displayed name. Mystery boxes and Oracle gifts are never opened. Your old 'skip' setting is no longer used.

## 0.7.24 (2026-10-29)
- Open Chests: the chest tiles never opened their preview from the Button callback (logged 'Clicking Common did not open its preview' on every run). If the button click shows nothing, it now sends a real pointer down/up/click to the tile. Retries every 20 minutes instead of 2 hours. Not yet live-verified.

## 0.7.23 (2026-10-29)
- Chaos Rift: live log showed it finishing in 5s doing nothing while the Holy Upgrade bubble stayed lit. It now warns when the Chaos Rift screen does not open and then opens Holy Upgrade from its own bubble, and logs how many holy upgrades were confirmed and the orbs of light left.

## 0.7.22 (2026-10-29)
- Awaken Heroes waits up to 5s for the Awaken button to become clickable again after an awakening (live log showed it stopping after 1 of several affordable awakenings).

## 0.7.21 (2026-10-29)
- Awaken Heroes now always logs what it did: screen failed to open, button not clickable (with cost and crystals), or a confirmed count with the crystal balance. Before, several exits were silent.

## 0.7.20 (2026-10-29)
- War Machine Upgrade: fixed a bug where it read the currency counters on the garage list, where they are hidden, saw 0 and skipped every machine. It now opens each picked machine and decides on that machine's own screen, then also opens any other machine still showing its bell. If nothing could be bought it backs off for an hour.

## 0.7.19 (2026-10-29)
- War Machine Upgrade and Awaken Heroes no longer re-run every 3 minutes for a bubble they cannot clear: the log showed both looping with nothing to spend. They now leave that bubble alone for 1 hour and say why. The bubble itself can stay lit if it is for a machine or upgrade type that is not selected.

## 0.7.18 (2026-10-29)
- Bubble Rewards logs every lit bubble and which task answers it (or UNHANDLED) each run, so a bubble that stays lit can be traced by name.

## 0.7.17 (2026-10-29)
- Map missions, Oracle rituals, guardian training, Chaos Rift, Awakening, Holy Upgrade, Scarab milestones, Pharaoh's Vault, Event Exchange, Expeditions, Alchemist and Library research now verify a visible state change (currency, claim button, timer or slot) after each click and stop instead of looping when none is seen.
- Chaos Rift now owns its bubbles; Bubble Rewards and Scarab Game no longer overlap tasks that handle the same bubble.
- Miner, beer-dragon and pumpkin clicks are retried (up to 3 times) if the target is still on screen 3s later; Enlightenment is capped at 50 clicks per visit.
- Tree and research upgrade tasks (Personal Tree, Meteorite and other node trees) remember maxed, locked and unaffordable nodes and stop opening every node's preview each run.
- Temple Prestige adds a rate-based trigger: it samples the temple's gold boost hourly and empowers once growth per hour stays below a set share (default 75%) of this run's own average for two checks in a row, which needs no earlier prestige. The stall rule remains, and both respect the minimum gain and run age.
- Temple Prestige waits for a stage reset before resetting its stall tracker.
- Logs state when a result is only a click/control change and not independently confirmed reward receipt. Not yet live-tested in game.

## 0.7.16 (2026-10-29)
- Upgrade tasks now skip empty-currency preview scans, verify level/cost/currency changes after each purchase, and stop instead of repeating clicks when progress is not observed.
- Daily rewards, Oracle blessings, Engineer tools, free pickaxes and Warfront loot now check visible game-state changes; logs distinguish those changes from independently confirmed reward receipt.
- Fixed the Scarab free-token task reading the shop-sale countdown instead of the free-token reset timer.

## 0.7.15 (2026-10-29)
- Free reward bubbles now detect newly available claim buttons anywhere in menus, popups and events, including content opened inside an already-active screen.
- Bubble logs distinguish clicks and follow-up button state changes from independently verified reward collection.

## 0.7.14 (2026-10-29)
- Open Chests now recognizes only supported gear, jewel and celestial chests, respects the configured keep list, and waits for each reward screen and inventory update.
- The task verifies chest quantities decrease and continues until no eligible supported chests remain, with explicit reasons when it must stop or leave chests unopened.

## 0.7.13 (2026-10-29)
- Daily rewards, Warfront loot and Free Pickaxes now run as soon as their notification bubbles appear instead of waiting for their timers.
- The free-reward bubble scanner now includes Chaos Rift Supplies and Guardian Holy Upgrade; existing custom bubble lists are preserved.

## 0.7.12 (2026-10-29)
- The F1 settings and F2 status windows now have a brighter sci-fi HUD treatment with cyan/orange corner accents and clearer interactive section headers.
- Slightly smaller setting labels and wider section-title insets help keep long names readable.

## 0.7.11 (2026-10-29)
- The F4 planner now ranks the next war machine level and blueprint upgrades by power gained per resource, using separate rankings for tokens, components, blueprints and ethereal shards.
- Upgrade costs sampled in-game are shown directly; prices at unsampled levels are marked as estimates. The new advisor is read-only and does not spend resources.

## 0.7.10 (2026-10-29)
- Notification rewards now run as soon as a configured bubble appears, instead of waiting for the 10-minute sweep. Bubbles with no free reward still get a 3-hour cooldown.
- Meteorite Research now buys the first affordable upgrade instead of opening every upgrade preview before spending.
- The scheduler no longer checks the same hidden notification twice during one scan.

## 0.7.9 (2026-10-28)
- The planner can rebuild and apply the selected mode's squad every 2, 4, 6 or 12 hours when the estimated power gain meets a configurable threshold (3% by default). Off by default; the game and planner page must stay open.
- Build and release notes are consolidated in `RELEASING.md`. In particular, keep the three bundled Il2CppInterop files, stable MelonLoader 0.7.3, and the main-thread-only Unity access pattern.

## 0.7.8 (2026-10-28)
- **Fixed: auto-upgrade stopped buying (#2).** Since 0.7.6, a task waiting on its bubble looked like it was "about to run", so auto-upgrade stayed paused for good. It buys again.

## 0.7.7 (2026-10-28)
- Fixed the log filling up with "[FAILED] Path broken ... menus/Upgrades is missing" lines (issue #2). Those checks are normal when a menu is closed; each one is now logged once per session instead of every few seconds. One player's log had grown to 17 MB.

## 0.7.6 (2026-10-28)
- The bot now starts by itself when the game loads (Auto Start is on by default for new installs). If it is off, the log says clearly that nothing will run until you press F7. A stopped bot is why bubbles, boss retries and tasks never got done.
- Tasks with a bubble or bell icon (Oracle, quests, mail and the rest) now only run when that icon shows, instead of opening their screens on a timer to look. A 6-hour safety check still runs them in case a bubble is missed. Fewer wasted screens, more time farming.
- Open Chests is now on by default for new installs (every 2 hours it opens every chest except the ones you keep).

## 0.7.5 (2026-10-27)
- Auto upgrade: new "Max" option buys as many levels as you can afford with each press.

## 0.7.4 (2026-10-27)
- Fixed: Apply to game could leave the tank out of the front spot. The tank now always goes in front.

## 0.7.3 (2026-10-27)
- When a task starts and the game is already on that task's screen, the bot carries on from there instead of closing everything and walking back from town. The same goes for the planner's Apply to game and Spend for me.

## 0.7.2 (2026-10-27)
- New in the planner: **Ethereal shard advisor**. Lists the next jewel enchant for every hero in your squad, ranked by war machine power gained per shard, so you know exactly where your shards do the most.
- **Spend for me**: set a shard budget and the bot does the enchants for you through the Hall of Heroes (hero, Enchanting, Jewels), best value first. It stops at the first enchant the game won't allow, so it never spends past your budget or your shards.

## 0.7.1 (2026-10-27)
- Apply to game now works in game (tested with the campaign squad): it swaps only the machines that differ, sets crews through the crew picker, waits for the game's server to confirm the save, then checks the result.
- Safety: Apply only saves when the squad screen matches the plan exactly. Otherwise it leaves without saving and says what did not go in, so a working squad is never replaced by a half-done one.
- The planner only uses heroes you have unlocked (read the same way the game's crew picker does). It used to pick heroes you don't have yet, and the game refused them.
- Apply to squad 1, 2 or 3: pick the squad next to Apply to game. Campaign and arena each remember their own squad (campaign starts on 1, arena on 2), so applying an arena squad never overwrites your campaign squad.
- New Arena setting "Arena Squad" (1, 2 or 3): the bot sets that squad active before arena fights and switches back to your normal squad afterwards. Put your arena build in squad 2 with the planner, set Arena Squad to 2, and campaign keeps its own squad.
- War machine upgrades: pick any number of machines, or "Active squad" to always upgrade the machines you fight with (it follows your squad). It used to upgrade one machine only.
- Settings with many options wrap onto extra lines instead of being cut off (the war machine list showed only 4 of 13 machines).
- No more 10 second pause on the Squads screen when applying.
- New look for the F1 settings panel: tabs (Bot, Daily, Town, Guild, Battle, Events, Progress) instead of one long list, in the same dark teal and cyan style as the planner.

## 0.7.0 (2026-10-27)
- New: War Machine Planner. Press **F4** and your browser opens a planner at `localhost:5577` that reads your real war machines, crews, heroes and jewels straight from the game.
  - Auto-build picks the best 5 machines and crews (each hero used once, always keeps a tank), for the campaign or the arena.
  - Drag heroes between machines and see the power change; the bench shows how much each hero would add.
  - Shows the full stat math for every machine, and a Game check that compares the planner with the game's own numbers.
  - Campaign target: shows the power a mission needs and the furthest mission your squad covers.
  - **Apply to game**: one click and the bot sets your planned machines and crews through the Engineer screens (Squads, Edit, Select crew, Save), then reads the squad back and tells you if anything did not stick.
  - Hero faces taken from your own game (open Engineer > Select crew once).
  - Command-screen look: power gauge against the mission you target, the campaign power curve, ring gauges per machine.
  - Edit levels, rarities, blueprints or jewels to plan upgrades. Edits stay in the planner until you press Apply.
  - Only reachable from your own PC.
  - The planner server and roster reads stay on Unity's main thread; a background web thread previously crashed the game.
## 0.6.8 (2026-10-27)
- New: retries the stage boss. After a lost boss fight the game keeps farming the same stage until "Boss" is pressed; the bot now presses it every 4 minutes (adjustable), so the run keeps climbing. On by default.
## 0.6.7 (2026-10-27)
- Talent points now really stick: the game only keeps talent changes after "Save changes", which the bot now presses.
- The talents task checks your free points first and skips the whole tree when there are none (it used to walk every talent and time out).
## 0.6.6 (2026-10-26)
- New: spends talent points as soon as the "talent available" bubble shows up (Character > Talents), filling the talents you list first. Only talent points are spent.
- Pirate's prize free rewards are now claimed (the game names that button differently).
- Tasks that finish without a next time (for example expeditions with nothing running) now look again in 15 minutes instead of logging a failure.
## 0.6.5 (2026-10-26)
- Fixed new accounts getting stuck reopening Firestone research, the alchemist or map missions. The bot used to come back 3 minutes early for a free speed-up that new accounts don't have yet, then kept reopening the menu until the timer ran out. Now it checks whether the speed-up is really free and otherwise waits for the timer.
- Fixed a crash in Firestone research when a slot is empty or locked (it now looks again in 15 minutes).

## 0.6.4 (2026-10-26)
- Hero auto-upgrade no longer keeps the upgrades menu open. It opens the menu, buys up to the next milestone, closes it again and waits a minute (adjustable). Every other task, the notification bubbles and the miner/dragon collector keep working, with no more toggling F6 on and off.
- It also steps aside the moment a task is about to run.

## 0.6.3 (2026-10-26)
- Hero auto-upgrade now starts by itself when the game loads (it used to wait for F6), so heroes level up again right after a prestige.
- New Upgrade Mode setting, default "Next milestone" (also x100, x25, x10, x1).
- Notification bubbles that offer nothing free are left alone for 3 hours instead of being reopened every 10 minutes.

## 0.6.2 (2026-10-25)
- The download now includes the three fixed MelonLoader files (Il2CppInterop) the current game needs. Without them the game closes right after loading.
- The automatic update check is disabled because its background web request was suspected of crashing the game; keep it off until safely verified.

## 0.6.1 (2026-10-25)
- Temple prestige now waits until the run stalls: no new highest stage for 3 hours (adjustable), at least +100% gold boost and 1 hour into the run. Never uses the paid 2x empower.
- The bot checks GitHub once per start and tells you (log and F1 panel title) when a newer version is out. It never downloads anything by itself.

## 0.6.0 (2026-10-25)
- New: Meteorite research (priority list), Forbidden knowledge, Scarab's game (Noble's tokens only), Pharaoh's vault, Scarab milestones.
- New: Seasonal event exchange (buys the items you list with event currency).
- New: Battle pass free rewards; free rewards from other notification bubbles.
- New: Optional Temple prestige at a gold boost you choose (off by default).
- Purchases are now written to the log.

## 0.5.0 (2026-10-25)
- First Zdbrus Bot release, built on Firebot.
- Mail, tavern, exotic merchant, guild crystal, Chaos Rift, hero awakening, war machines, event challenges, Liberation missions, Arena, Oracle blessings, personal tree, quests.
- Coal miner and double-beer dragon collector, notification bubble watcher, F9 screen map, schedule memory across restarts.
- Faster map missions that skip when every squad is busy.
