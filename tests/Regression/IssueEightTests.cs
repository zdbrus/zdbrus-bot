using System.Collections;
using System.Collections.Generic;
using Firebot.Behaviors.Extra;
using Firebot.Behaviors.Guild;
using Firebot.Core;
using Firebot.GameModel.Primitives;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Regressions for GitHub issues #6 (Stage Fallback) and #8 (routines that misbehaved on 0.7.65).</summary>
internal static class IssueEightTests
{
    private const string PickaxeRoot = "menus/GuildShop/bg/submenus/supplies/items/freePickaxe";
    private const string PickaxeQuantity = PickaxeRoot + "/claimBg/itemBg/itemQuantity";
    private const string PickaxeClaim = PickaxeRoot + "/claimBg/purchaseButton";
    private const string PickaxeTimer = PickaxeRoot + "/nextFreeObj/progressBarBg/timeLeftText";

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Run(IEnumerator routine)
    {
        var steps = 0;
        while (routine.MoveNext())
        {
            if (++steps > 4000) throw new InvalidOperationException("Coroutine did not finish.");
            if (routine.Current is IEnumerator child) Run(child);
            Time.unscaledTime += 0.1f;
        }
    }

    public static void MenuButtonsStuck()
    {
        var watch = new MenuButtonWatch();
        Check(watch.Report(false, 0) == MenuButtonWatch.Outcome.None &&
              watch.Report(false, 300) == MenuButtonWatch.Outcome.None &&
              watch.Report(false, 599) == MenuButtonWatch.Outcome.None,
            "Three misses inside ten minutes must not warn (a slow load is not a locked game).");
        Check(watch.Report(false, 600) == MenuButtonWatch.Outcome.Stuck,
            "Misses spanning ten minutes must warn that the buttons are stuck.");
        Check(watch.Report(false, 1200) == MenuButtonWatch.Outcome.None,
            "The stuck warning is said once per episode, not on every miss.");
        Check(watch.Report(true, 1300) == MenuButtonWatch.Outcome.Recovered && watch.Misses == 0,
            "The first click that gets through after the warning says the buttons work again.");

        var flaky = new MenuButtonWatch();
        flaky.Report(false, 0);
        flaky.Report(false, 100);
        flaky.Report(true, 200);
        Check(flaky.Report(false, 700) == MenuButtonWatch.Outcome.None &&
              flaky.Report(true, 800) == MenuButtonWatch.Outcome.None,
            "A click that gets through starts the count again, and recovery is only said after a warning.");

        var slow = new MenuButtonWatch();
        Check(slow.Report(false, 0) == MenuButtonWatch.Outcome.None &&
              slow.Report(false, 900) == MenuButtonWatch.Outcome.None &&
              slow.Report(false, 901) == MenuButtonWatch.Outcome.Stuck,
            "Two misses far apart are not enough; the third one is.");
    }

    public static void StageFallbackDecisions()
    {
        Check(StageFallbackPolicy.Decide(false, 200, 200, true, true) == StageFallbackReason.None,
            "Stage Fallback acted while turned off.");
        Check(StageFallbackPolicy.Decide(true, 200, 200, true, false) == StageFallbackReason.LostBoss,
            "A boss lost at the same stage did not trigger the fallback.");
        Check(StageFallbackPolicy.Decide(true, 200, 0, true, false) == StageFallbackReason.None,
            "A first try at a stage fell back without a lost boss.");
        Check(StageFallbackPolicy.Decide(true, 200, 0, false, true) == StageFallbackReason.TimeAtWave,
            "A wave timeout did not trigger the fallback.");
        Check(StageFallbackPolicy.Decide(true, 200, 200, false, false) == StageFallbackReason.None,
            "A lost boss fell back before the Boss button was back up.");
        Check(StageFallbackPolicy.Decide(true, 200, 199, true, false) == StageFallbackReason.None,
            "A boss lost at another stage made this stage fall back.");
        Check(StageFallbackPolicy.Decide(true, 200, 200, true, true, true) == StageFallbackReason.None,
            "The fallback acted while a boss fight was still running.");
        Check(StageFallbackPolicy.Decide(true, 1, 1, true, true) == StageFallbackReason.None,
            "The fallback tried to go below stage 1.");
        Check(StageFallbackPolicy.Target(200, 3) == 197 && StageFallbackPolicy.Target(2, 5) == 1 &&
              StageFallbackPolicy.Target(200, 99) == 180 && StageFallbackPolicy.Target(200, 0) == 199,
            "The fallback target ignored its limits.");
        // Issue #23: a wave timeout steps back Stages To Fall Back too, not always one stage.
        Check(StageFallbackPolicy.Target(200, 3, StageFallbackReason.TimeAtWave) == 197 &&
              StageFallbackPolicy.Target(200, 3, StageFallbackReason.LostBoss) == 197,
            "A wave timeout or a lost boss ignored Stages To Fall Back.");
        // Issue #23: every wave is timed, at any stage, including the farmed wave of the stage a fallback landed on.
        Check(StageFallbackPolicy.TimesWave(200, false, false, true) && StageFallbackPolicy.TimesWave(200, false, false, false),
            "A wave being climbed was not timed.");
        Check(StageFallbackPolicy.TimesWave(197, true, false, true),
            "The farmed wave of the stage a fallback landed on was not timed.");
        Check(!StageFallbackPolicy.TimesWave(197, true, false, false),
            "A farmed wave was timed without the wave-cleared count (every quick clear would look stuck).");
        Check(!StageFallbackPolicy.TimesWave(200, false, true, true),
            "A boss fight was timed as a stuck wave.");
        Check(!StageFallbackPolicy.TimesWave(0, false, false, true),
            "A wave was timed without a readable stage.");
        // Issue #23 (0.7.98): the climb at your highest stage is the boss stage; only Max Seconds To Reach Boss times it.
        Check(!StageFallbackPolicy.TimesWave(200, false, false, true, 200) &&
              StageFallbackPolicy.TimesWave(199, false, false, true, 200) &&
              StageFallbackPolicy.TimesWave(200, true, false, true, 200),
            "Max Seconds Per Wave timed the waves of the boss stage.");
        Check(StageFallbackPolicy.TimesReachBoss(200, 200, false, false) &&
              !StageFallbackPolicy.TimesReachBoss(199, 200, false, false) &&
              !StageFallbackPolicy.TimesReachBoss(200, 200, true, false) &&
              !StageFallbackPolicy.TimesReachBoss(200, 200, false, true) &&
              !StageFallbackPolicy.TimesReachBoss(200, 0, false, false),
            "Max Seconds To Reach Boss timed something other than the climb at the highest stage.");
        Check(StageFallbackPolicy.Decide(true, 200, 0, false, false, false, true) == StageFallbackReason.ReachBoss &&
              StageFallbackPolicy.Decide(true, 200, 0, false, true, false, true) == StageFallbackReason.TimeAtWave &&
              StageFallbackPolicy.Decide(true, 200, 0, false, false, true, true) == StageFallbackReason.None &&
              StageFallbackPolicy.Decide(false, 200, 0, false, false, false, true) == StageFallbackReason.None,
            "A slow climb to the boss was not decided as its own fallback.");
        Check(StageFallbackPolicy.Target(200, 3, StageFallbackReason.ReachBoss) == 197,
            "A slow climb ignored Stages To Fall Back.");
    }

    /// <summary>Currency counters on screen are answered from the game's currency data, like the bag (issue #23).</summary>
    public static void BagAnswersCurrencyCounters()
    {
        var currencies = Il2Cpp.GameInitialize.HandlerLoader.currencyHandler.currencies;
        var had = currencies.TryGetValue(Il2Cpp.CurrencyCode.MysteryBox, out var old);
        currencies[Il2Cpp.CurrencyCode.MysteryBox] = new Il2Cpp.Currency { amount = 1234567 };
        try
        {
            Check(Bag.TryCounter("Menus/X/counters/currencyInteraction (MysteryBox)/quantity", out var amount) &&
                  amount == 1234567, "A currency counter was not answered from the game's currency data.");
            Check(!Bag.TryCounter("Menus/X/counters/currencyInteraction (NotACurrency)/quantity", out _) &&
                  !Bag.TryCounter("Menus/X/itemBg/quantity", out _) &&
                  !Bag.TryCounter("Menus/X/currencyInteraction (MysteryBox)/icon/quantity", out _),
                "Something that is not a currency counter was answered from the currency data.");
            Check(Bag.Summary().Contains("MysteryBox 1,234,567"), "The bag summary left out a currency.");
        }
        finally
        {
            if (had) currencies[Il2Cpp.CurrencyCode.MysteryBox] = old;
            else currencies.Remove(Il2Cpp.CurrencyCode.MysteryBox);
        }
    }

    /// <summary>
    ///     Odin's 0.7.96 log (issue #23): after a fallback the stage farmed its last wave, quick clears kept the same
    ///     wave number, and a wave stuck for minutes was never timed. With the wave-cleared count each clear restarts
    ///     the clock, and a stuck farmed wave times out.
    /// </summary>
    public static void FarmedWavesAreTimedByClears()
    {
        var now = new DateTime(2026, 12, 14, 3, 36, 0);
        var tracker = new WaveTimeoutTracker();
        long clears = 10;
        Check(!tracker.Observe(1365, 5, true, now, 5, clears), "A farmed wave timed out at once.");
        for (var s = 1; s <= 30; s++)
        {
            if (s % 3 == 0) clears++;
            Check(!tracker.Observe(1365, 5, true, now.AddSeconds(s), 5, clears),
                $"A farmed wave cleared every 3 seconds timed out at second {s}.");
        }
        Check(!tracker.Observe(1365, 5, true, now.AddSeconds(34), 5, clears) &&
              tracker.Observe(1365, 5, true, now.AddSeconds(35), 5, clears),
            "A farmed wave stuck for 5 seconds after its last clear did not time out.");

        // The 03:36:41 climb: stage 1366's waves took 5 minutes with a 5-second limit and nothing happened.
        tracker.Reset();
        var climb = now.AddSeconds(41);
        Check(!tracker.Observe(1366, 1, StageFallbackPolicy.TimesWave(1366, false, false, true), climb, 5, clears),
            "The first wave after the climb timed out at once.");
        Check(tracker.Observe(1366, 1, StageFallbackPolicy.TimesWave(1366, false, false, true), climb.AddSeconds(6), 5, clears),
            "A slow wave right after a climb back was not timed (0.7.96 blocked it until the next try).");

        var reach = new StageTimeoutTracker();
        Check(!reach.Observe(1366, true, climb, 60), "The climb timed out at once.");
        Check(!reach.Observe(1366, true, climb.AddSeconds(59), 60), "The climb timed out early.");
        Check(reach.Observe(1366, true, climb.AddSeconds(60), 60) && reach.IsTimedOut(1366, climb.AddSeconds(60), 60),
            "Five minutes of waves before the boss did not trip Max Seconds To Reach Boss.");
        Check(!reach.Observe(1366, false, climb.AddSeconds(61), 60) && !reach.Observe(1366, true, climb.AddSeconds(62), 60),
            "The boss fight did not stop the climb timer.");
        reach.Reset();
        Check(!reach.Observe(1366, true, climb, 60) && !reach.Observe(1367, true, climb.AddSeconds(50), 60) &&
              !reach.Observe(1367, true, climb.AddSeconds(100), 60), "A new stage kept the previous stage's climb time.");
        Check(!reach.Observe(1367, true, climb.AddDays(1), 0), "A zero limit timed out.");
    }

    public static void WaveTimeouts()
    {
        var now = new DateTime(2026, 11, 25, 12, 0, 0);
        var tracker = new WaveTimeoutTracker();
        Check(!tracker.Observe(200, 3, true, now, 1), "A new wave timed out immediately.");
        Check(!tracker.Observe(200, 3, true, now.AddSeconds(59), 60),
            "A wave timed out before its clear deadline.");
        Check(tracker.Observe(200, 3, true, now.AddSeconds(60), 60) && tracker.IsTimedOut(200, now.AddSeconds(60), 60),
            "An uncleared wave did not time out at its deadline.");
        Check(!tracker.Observe(200, 3, true, now.AddMinutes(2), 0),
            "A zero-second limit still timed out.");

        tracker.Reset();
        Check(!tracker.Observe(200, 3, true, now, 60), "The next-wave fixture timed out immediately.");
        Check(!tracker.Observe(200, 4, true, now.AddSeconds(50), 60),
            "A new wave did not restart the timer.");
        Check(!tracker.Observe(200, 4, true, now.AddSeconds(109), 60),
            "The next wave timed out before its own deadline.");
        Check(tracker.Observe(200, 4, true, now.AddSeconds(110), 60),
            "The next wave did not time out at its own deadline.");

        tracker.Reset();
        Check(!tracker.Observe(200, 3, true, now, 60), "The stage fixture timed out immediately.");
        Check(!tracker.Observe(201, 3, true, now.AddSeconds(50), 60),
            "A stage change did not start a fresh wave timer.");
        Check(!tracker.Observe(201, 3, true, now.AddSeconds(100), 60) && !tracker.IsTimedOut(200, now.AddSeconds(100), 60),
            "The new stage inherited the previous stage's timer.");

        tracker.Reset();
        Check(!tracker.Observe(200, 3, true, now, 60), "The pause fixture timed out immediately.");
        Check(!tracker.Observe(200, 3, false, now.AddSeconds(50), 60),
            "An untimed moment (boss fight, farming) was timed.");
        Check(!tracker.Observe(200, 3, true, now.AddSeconds(70), 60),
            "Time before an untimed moment still counted.");
        Check(!tracker.Observe(200, -1, true, now.AddSeconds(200), 60),
            "An unreadable wave kept the timer running.");

        Check(WaveTimeoutTracker.LegacyMinutesToSeconds(1) == 60 &&
              WaveTimeoutTracker.LegacyMinutesToSeconds(30) == 1800 &&
              WaveTimeoutTracker.LegacyMinutesToSeconds(999) == StageFallbackPolicy.SecondsMax,
            "The old minutes setting was not safely converted to seconds.");
    }

    public static void BossResults()
    {
        Check(BossResultPolicy.Decide(200, true, 201, false) == BossResult.Beaten,
            "A stage past the pressed one was not read as a beaten boss.");
        Check(BossResultPolicy.Decide(200, true, 201, true) == BossResult.Beaten,
            "The Boss button at the next stage hid a beaten boss.");
        Check(BossResultPolicy.Decide(200, true, 200, true) == BossResult.NotBeaten,
            "The Boss button back up at the same stage was not read as a lost boss.");
        Check(BossResultPolicy.Decide(200, true, 200, false) == BossResult.Pending,
            "A fight still running was given a result.");
        Check(BossResultPolicy.Decide(200, false, 0, true) == BossResult.Pending,
            "An unreadable stage was given a result.");
        Check(BossResultPolicy.Decide(200, true, 1, true) == BossResult.Unknown,
            "A stage below the pressed one (a prestige) was read as won or lost.");
        Check(BossResultPolicy.Decide(0, true, 200, true) == BossResult.Pending,
            "A result was given with no press recorded.");
    }

    public static void BossFightsAreFollowedToTheEnd()
    {
        var now = new DateTime(2026, 11, 25, 12, 0, 0);
        var watch = new BossFightWatch();
        watch.Pressed(200, 2, now);
        Check(watch.Observe(true, 200, false, true, now.AddSeconds(1), out var gaveUp) == BossResult.Pending && !gaveUp,
            "A Boss button not yet gone after the press was read as a lost boss.");
        Check(watch.Observe(true, 200, true, false, now.AddSeconds(2), out _) == BossResult.Pending && watch.Started,
            "A boss fight after the press was not seen.");
        Check(watch.Observe(true, 200, true, true, now.AddSeconds(60), out gaveUp) == BossResult.Pending && !gaveUp,
            "A boss fight still running was given a result.");
        Check(watch.Observe(true, 200, false, true, now.AddSeconds(62), out _) == BossResult.NotBeaten && watch.Attempt == 2,
            "The Boss button back up after the fight was not read as a lost boss.");

        watch.Pressed(200, 3, now);
        Check(watch.Observe(true, 201, false, false, now.AddSeconds(1), out _) == BossResult.Beaten,
            "A quick win, seen only as the next stage, was not read as beaten.");

        watch.Clear();
        Check(!watch.Active && watch.Observe(true, 200, true, true, now, out _) == BossResult.Pending,
            "An idle watch gave a result.");
        watch.FightSeen(205, now);
        Check(watch.Active && watch.Started && watch.Attempt == 0,
            "A boss fight the game started itself was not followed.");
        Check(watch.Observe(true, 205, false, true, now.AddSeconds(40), out _) == BossResult.NotBeaten,
            "A boss the game lost on its own was not read as lost.");

        watch.Pressed(200, 1, now);
        Check(watch.Observe(true, 200, false, true, now.AddSeconds(BossFightWatch.StartSeconds), out gaveUp) ==
              BossResult.Pending && gaveUp,
            "A press that started no fight was not given up on.");

        watch.FightSeen(200, now);
        Check(watch.Observe(true, 200, false, false, now.AddSeconds(BossFightWatch.GiveUpSeconds - 1), out gaveUp) ==
              BossResult.Pending && !gaveUp,
            "A fight was given up on before its time.");
        Check(watch.Observe(true, 200, true, false, now.AddSeconds(BossFightWatch.GiveUpSeconds), out gaveUp) ==
              BossResult.Pending && gaveUp,
            "A fight with no end was never given up on.");

        // Issue #12 (Odin): pressing the game's Leave button is not a lost boss, so it must not start a fall back.
        watch.Pressed(300, 1, now);
        watch.Observe(true, 300, true, false, now.AddSeconds(2), out _);
        watch.PlayerLeft();
        Check(watch.Observe(true, 300, false, true, now.AddSeconds(10), out _) == BossResult.Left,
            "A boss fight the player left with Leave was read as a lost boss.");
        watch.Pressed(300, 2, now);
        watch.Observe(true, 300, true, false, now.AddSeconds(2), out _);
        Check(watch.Observe(true, 300, false, true, now.AddSeconds(60), out _) == BossResult.NotBeaten,
            "A Leave press from an earlier fight carried over to the next one.");
        watch.Clear();
        watch.PlayerLeft();
        Check(!watch.LeftByPlayer, "A Leave press with no boss fight was remembered.");

        BossAttemptTracker.Reset();
        BossAttemptTracker.RecordAttempt(300);
        BossAttemptTracker.RecordAttempt(300);
        BossAttemptTracker.Forget(300);
        BossAttemptTracker.Forget(299);
        Check(BossAttemptTracker.CountAtStage(300) == 1,
            "A boss fight the player left still counted toward the prestige's boss attempts.");
        BossAttemptTracker.Reset();
    }
    public static void PickaxesWaitForThreshold()
    {
        var now = new DateTime(2026, 11, 25, 12, 0, 0);
        var interval = TimeSpan.Zero;
        var at = PickaxePlan.NextCheck(now, now.AddMinutes(40), 26, 30, ref interval);
        Check(interval == TimeSpan.FromMinutes(40) && at == now.AddMinutes(40 + 3 * 40),
            "The pickaxe check did not wait for enough pickaxes to reach the threshold.");
        at = PickaxePlan.NextCheck(now, now.AddMinutes(10), 26, 30, ref interval);
        Check(interval == TimeSpan.FromMinutes(40) && at == now.AddMinutes(10 + 3 * 40),
            "A shorter timer replaced the learned pickaxe interval.");
        at = PickaxePlan.NextCheck(now, now.AddMinutes(40), 0, 30, ref interval);
        Check(at == now.AddHours(12), "The pickaxe wait was not capped.");
        at = PickaxePlan.NextCheck(now, DateTime.MinValue, 3, 30, ref interval);
        Check(at == now.AddMinutes(10), "An unreadable timer was not retried shortly.");

        GameObject.Clear();
        GameText.Texts.Clear();
        GameText.Times.Clear();
        Logger.Messages.Clear();
        var task = new FreePickaxesTask();
        task.InitializeConfig("test");
        task.SetEnabledFromStatus(true);
        ((MelonPreferences_Entry<int>)MelonPreferences.Categories["free_pickaxes"]
            .Entries["pickaxe_claim_threshold"]).Value = 30;
        GameObject.CreatePath("notifications/FreePickaxes");
        var clicks = 0;
        GameObject.CreatePath(PickaxeClaim).AddComponent<Button>().onClick.Action = () => clicks++;
        GameObject.CreatePath("menus/GuildShop/closeButton").AddComponent<Button>();
        GameText.Texts[PickaxeQuantity] = "x5";
        var started = DateTime.Now;
        GameText.Times[PickaxeTimer] = started.AddMinutes(30);
        Check(task.IsNotificationVisible(), "The pickaxe bubble fixture is not visible.");
        Run(task.Execute());
        Check(clicks == 0 && task.NextRunTime >= started.AddHours(2) && task.BubbleQuietUntil >= task.NextRunTime &&
              !task.IsNotificationVisible(),
            "Below the threshold the pickaxe bubble still reopened the shop for the next pickaxe.");
    }

    public static void GameNumbersFollowTheSystemFormat()
    {
        var en = new System.Globalization.CultureInfo("en-US");
        var de = new System.Globalization.CultureInfo("de-DE");
        void Is(string text, System.Globalization.CultureInfo culture, double expected)
        {
            var got = Firebot.Core.GameNumber.Parse(text, culture);
            Check(Math.Abs(got - expected) < 1e-6, $"'{text}' ({culture.Name}) read as {got}, expected {expected}.");
        }

        Is("1.528", de, 1528);       // issue #10: beer shown with a dot for thousands
        Is("1.528", en, 1528);       // same text under another culture: still thousands, three digits follow
        Is("1,528", en, 1528);
        Is("1.528 / 1.500", de, 1528);
        Is("1.234.567", de, 1234567);
        Is("1.528,5", de, 1528.5);
        Is("1,528.5", en, 1528.5);
        Is("1,5K", de, 1500);
        Is("1.5K", en, 1500);
        Is("2.5M", en, 2.5e6);
        Is("0.125", en, 0.125);
        Is("12.5%", en, 12.5);
        Is("12.500%", en, 12.5);
        Is("50", en, 50);
        Is("x 7", en, 7);
        Is("", en, -1);
        Is("none", en, -1);
    }

    public static void ResearchPlanParsing()
    {
        var steps = Firebot.Core.ResearchPlan.Parse("1:5,2:5,3:5,4,1", out var bad);
        Check(bad.Count == 0 && string.Join(" ", steps.Select(Firebot.Core.ResearchPlan.Describe)) ==
              "1 → 5 2 → 5 3 → 5 4 → max 1 → max", $"Odin's example read as {string.Join(" ", steps)}.");
        steps = Firebot.Core.ResearchPlan.Parse(" 8:5; 9 : 5 ,15  x, 0, 3:-1, 12:10 ", out bad);
        Check(steps.Count == 4 && steps[1] == new Firebot.Core.ResearchPlan.Step(9, 5) &&
              steps[3] == new Firebot.Core.ResearchPlan.Step(12, 10) &&
              bad.SequenceEqual(new[] { "x", "0", "3:-1" }), $"Loose spacing read as {string.Join(" ", steps)} / {string.Join(" ", bad)}.");
        Check(Firebot.Core.ResearchPlan.Parse("", out bad).Count == 0 && bad.Count == 0, "Empty plan had steps.");
        Check(Firebot.Core.ResearchPlan.Goal(new(1, 5), 50) == 5 && Firebot.Core.ResearchPlan.Goal(new(1, null), 50) == 50 &&
              Firebot.Core.ResearchPlan.Goal(new(1, 80), 50) == 50, "Plan goal ignored the research's max.");
        Check(Firebot.GameModel.Features.Town.Library.FirestoneResearch.Preview.TryParseLevel("Level 30/50", out var l, out var m) &&
              l == 30 && m == 50, "Preview level text unreadable.");
        Check(!Firebot.GameModel.Features.Town.Library.FirestoneResearch.Preview.TryParseLevel("Level", out _, out _),
            "Missing preview level read as a level.");
    }

    public static void ResearchPlanCountsColumnByColumn()
    {
        // Odin's tree: three columns, the middle one taller, nodes slightly off-grid, listed in game order.
        var spots = new (float x, float y, float h)[]
        {
            (0f, 400f, 80f),   // 0: column 1, top
            (200f, 500f, 80f), // 1: column 2, top
            (401f, 400f, 80f), // 2: column 3, top
            (2f, 250f, 80f),   // 3: column 1, bottom
            (199f, 350f, 80f), // 4: column 2, middle
            (400f, 250f, 80f), // 5: column 3, bottom
            (201f, 200f, 80f), // 6: column 2, bottom
        };
        var order = Firebot.Core.ResearchPlan.ColumnOrder(spots);
        Check(order != null && string.Join(",", order) == "0,3,1,4,6,2,5",
            $"Column order was {(order == null ? "null" : string.Join(",", order))}.");
        Check(Firebot.Core.ResearchPlan.ColumnOrder(new[] { (0f, 0f, 1f), (0f, 0f, 1f) }) == null,
            "Nodes with no spread were numbered.");
    }

    public static void ResearchNodesAreNumberedByScreenPosition()
    {
        // Names scrambled against the screen: expect top row left to right, then the next row.
        var spots = new (float x, float y, float h)[]
        {
            (200f, 100f, 90f), (0f, 305f, 90f), (100f, 300f, 90f), (0f, 100f, 90f), (100f, 102f, 90f), (200f, 298f, 90f)
        };
        var order = Firebot.GameModel.Features.Town.Library.FirestoneResearch.Node.ScreenOrder(spots);
        Check(order != null && string.Join(",", order) == "1,2,5,3,4,0",
            $"Screen order was {(order == null ? "null" : string.Join(",", order))}.");
        var same = new (float x, float y, float h)[] { (0f, 0f, 1f), (0f, 0f, 1f), (0f, 0f, 1f) };
        Check(Firebot.GameModel.Features.Town.Library.FirestoneResearch.Node.ScreenOrder(same) == null,
            "Nodes with no spread were sorted.");
    }

    public static void NumbersOnDotThousandsPcsAreRead()
    {
        Check(Firebot.Behaviors.Extra.ArenaPowerPolicy.TryParsePower("40.341", out var power) && power == 40341,
            $"Arena power 40.341 read as {power}.");
        Check(Firebot.Behaviors.Extra.ArenaPowerPolicy.TryParsePower("1,5K", out power) && power == 1500,
            $"Arena power 1,5K read as {power}.");
        Check(Firebot.Behaviors.Extra.ArenaPowerPolicy.TryParsePower("1.5K", out power) && power == 1500,
            $"Arena power 1.5K read as {power}.");
        Check(Firebot.Behaviors.Extra.ArenaPowerPolicy.TryParseRank("1.234", out var rank) && rank == 1234,
            $"Arena rank 1.234 read as {rank}.");
        Check(!Firebot.Behaviors.Extra.ArenaPowerPolicy.TryParseRank("1.23", out _), "Rank 1.23 was accepted.");
        Check(Firebot.Core.PrestigePolicy.TryParseGain("+409.340%", out var gain) && gain == 409340,
            $"Prestige gain +409.340% read as {gain}.");
        Check(Firebot.Core.PrestigePolicy.TryParseGain("+1,5K%", out gain) && gain == 1500,
            $"Prestige gain +1,5K% read as {gain}.");
    }

    public static void TimersInUnitsAreRead()
    {
        void Is(string text, TimeSpan expected)
        {
            var got = Firebot.Utilities.TimeParser.ParseExpectedTime(text) == DateTime.MinValue
                ? TimeSpan.Zero
                : Firebot.Utilities.TimeParser.ParseExpectedTime(text) - DateTime.Now;
            Check(Math.Abs((got - expected).TotalSeconds) < 5, $"'{text}' read as {got}, expected {expected}.");
        }

        Is("03:40:52", new TimeSpan(3, 40, 52));
        Is("2d 03:40:52", new TimeSpan(2, 3, 40, 52));
        Is("6h 59m", new TimeSpan(6, 59, 0));
        Is("6h 59m 30s", new TimeSpan(6, 59, 30));
        Is("12m 5s", new TimeSpan(0, 12, 5));
        Is("2d 3h", new TimeSpan(2, 3, 0, 0));
        Is("Next in 45s", new TimeSpan(0, 0, 45));
        Is("", TimeSpan.Zero);
        Is("soon", TimeSpan.Zero);
    }

    public static void ChaosRiftHolyBubbleBehindRift()
    {
        GameObject.Clear();
        Ui.Texts.Clear();
        Ui.Numbers.Clear();
        Logger.Messages.Clear();
        var now = DateTime.Now;
        var task = new ChaosRiftTask(() => now);
        task.InitializeConfig("test");
        task.SetEnabledFromStatus(true);
        var settings = MelonPreferences.Categories["chaos_rift"].Entries;
        ((MelonPreferences_Entry<bool>)settings["buy_eclipse_stones"]).Value = false;
        ((MelonPreferences_Entry<bool>)settings["buy_tomes"]).Value = false;
        ((MelonPreferences_Entry<string>)settings["holy_guardians"]).Value = "";

        var rift = GameObject.CreatePath("menus/ChaosRift");
        rift.activeSelf = false;
        var guardian = GameObject.CreatePath("notifications/GuardianHolyUpgrade");
        var riftBubble = GameObject.CreatePath("notifications/ChaosRift");
        // Opening the rift covers the guardian bubble; closing it shows the bubble again, still lit.
        riftBubble.AddComponent<Button>().onClick.Action = () =>
        {
            rift.activeSelf = true;
            guardian.activeSelf = false;
            riftBubble.activeSelf = false;
        };
        GameObject.CreatePath("menus/ChaosRift/closeButton").AddComponent<Button>().onClick.Action = () =>
        {
            rift.activeSelf = false;
            guardian.activeSelf = true;
        };
        GameObject.CreatePath("menus/ChaosRift/UIElements/godParent/hitButton").AddComponent<Button>();
        Ui.Numbers["menus/ChaosRift/UIElements/counters/currencyInteraction (MoonStone)/quantity"] = 0;
        Ui.Numbers["menus/ChaosRift/UIElements/counters/currencyInteraction (EclipseStone)/quantity"] = 0;

        Check(task.IsNotificationVisible(), "The guardian bubble fixture is not visible.");
        Run(task.Execute());
        Check(guardian.activeSelf && !rift.activeSelf, "The rift fixture did not close with the guardian bubble lit.");
        Check(!task.IsNotificationVisible(),
            "A guardian bubble that was hidden by the rift screen reopened the rift right away.");
        now = now.AddHours(3).AddMinutes(1);
        Check(task.IsNotificationVisible(), "The guardian bubble stayed muted after its three hours.");
    }

    public static void ChaosRiftIdleVisits()
    {
        GameObject.Clear();
        Ui.Texts.Clear();
        Ui.Numbers.Clear();
        Logger.Messages.Clear();
        var now = DateTime.Now;
        var task = new ChaosRiftTask(() => now);
        task.InitializeConfig("test");
        task.SetEnabledFromStatus(true);
        var settings = MelonPreferences.Categories["chaos_rift"].Entries;
        ((MelonPreferences_Entry<bool>)settings["buy_eclipse_stones"]).Value = false;
        ((MelonPreferences_Entry<bool>)settings["buy_tomes"]).Value = false;
        ((MelonPreferences_Entry<string>)settings["holy_guardians"]).Value = "";

        var rift = GameObject.CreatePath("menus/ChaosRift");
        rift.activeSelf = false;
        GameObject.CreatePath("notifications/ChaosRift").AddComponent<Button>().onClick.Action =
            () => rift.activeSelf = true;
        GameObject.CreatePath("menus/ChaosRift/closeButton").AddComponent<Button>().onClick.Action =
            () => rift.activeSelf = false;
        GameObject.CreatePath("menus/ChaosRift/UIElements/godParent/hitButton").AddComponent<Button>();
        Ui.Numbers["menus/ChaosRift/UIElements/counters/currencyInteraction (MoonStone)/quantity"] = 0;
        Ui.Numbers["menus/ChaosRift/UIElements/counters/currencyInteraction (EclipseStone)/quantity"] = 0;
        var upgrades = 0;
        GameObject.CreatePath("menus/ChaosRift/UIElements/actionButtons/upgrades").AddComponent<Button>()
            .onClick.Action = () => upgrades++;

        Check(task.IsNotificationVisible(), "The Chaos Rift bubble fixture is not visible.");
        Run(task.Execute());
        Check(!rift.activeSelf && upgrades == 0,
            "An empty Chaos Rift visit opened holy upgrades without their bubble or stayed open.");
        Check(!task.IsNotificationVisible(), "A lit rift bubble with nothing to do reopened the rift right away.");
        Check(task.DueTime > now.AddHours(6), "The rift kept an hourly timer with nothing to hit or buy.");
        now = now.AddHours(3).AddMinutes(1);
        Check(task.IsNotificationVisible(), "The rift stayed muted after its idle wait.");
    }

    /// <summary>Events written by the stand-in Mail and Forbidden Knowledge tasks and the rift fixture.</summary>
    internal static readonly List<string> RiftEvents = new();

    public static void ChaosRiftHitsLast()
    {
        GameObject.Clear();
        Ui.Texts.Clear();
        Ui.Numbers.Clear();
        Logger.Messages.Clear();
        RiftEvents.Clear();
        BotManager.Tasks.Clear();
        var now = DateTime.Now;
        var task = new ChaosRiftTask(() => now);
        task.InitializeConfig("test");
        task.SetEnabledFromStatus(true);
        var settings = MelonPreferences.Categories["chaos_rift"].Entries;
        ((MelonPreferences_Entry<bool>)settings["buy_eclipse_stones"]).Value = false;
        ((MelonPreferences_Entry<bool>)settings["buy_tomes"]).Value = true;
        ((MelonPreferences_Entry<string>)settings["holy_guardians"]).Value = "";
        var mail = new MailTask();
        mail.InitializeConfig("test");
        mail.SetEnabledFromStatus(true);
        var knowledge = new ForbiddenKnowledgeTask();
        knowledge.InitializeConfig("test");
        knowledge.SetEnabledFromStatus(true);
        BotManager.Tasks.Add(mail);
        BotManager.Tasks.Add(knowledge);

        const string moon = "menus/ChaosRift/UIElements/counters/currencyInteraction (MoonStone)/quantity";
        var rift = GameObject.CreatePath("menus/ChaosRift");
        rift.activeSelf = false;
        GameObject.CreatePath("notifications/ChaosRift").AddComponent<Button>().onClick.Action =
            () => rift.activeSelf = true;
        GameObject.CreatePath("menus/ChaosRift/closeButton").AddComponent<Button>().onClick.Action =
            () => rift.activeSelf = false;
        Ui.Numbers[moon] = 2;
        Ui.Numbers["menus/ChaosRift/UIElements/counters/currencyInteraction (EclipseStone)/quantity"] = 0;
        GameObject.CreatePath("menus/ChaosRift/UIElements/godParent/hitButton").AddComponent<Button>().onClick.Action =
            () => { Ui.Numbers[moon]--; RiftEvents.Add("hit"); };

        var shop = GameObject.CreatePath("menus/ChaosRiftShop/bg");
        shop.activeSelf = false;
        GameObject.CreatePath("menus/ChaosRift/UIElements/actionButtons/shop").AddComponent<Button>().onClick.Action =
            () => { shop.activeSelf = true; RiftEvents.Add("shop"); };
        GameObject.CreatePath("menus/ChaosRiftShop/bg/submenuButtons/supplies/button").AddComponent<Button>();
        GameObject.CreatePath("menus/ChaosRiftShop/closeButton").AddComponent<Button>().onClick.Action =
            () => shop.activeSelf = false;
        const string tome = "menus/ChaosRiftShop/bg/submenus/supplies/items/tomeOfPower/claimBg/purchaseButton";
        const string runes = "menus/ChaosRiftShop/bg/counters/currencyInteraction (DarkRune)/quantity";
        Ui.Numbers[tome + "/priceHolder/purchaseCost"] = 10;
        Ui.Numbers[runes] = 25;
        GameObject.CreatePath("menus/ChaosRiftShop/bg/counters/currencyInteraction (DarkRune)/quantity");
        GameObject.CreatePath(tome + "/priceHolder/purchaseCost");
        GameObject.CreatePath(tome).AddComponent<Button>().onClick.Action =
            () => { Ui.Numbers[runes] -= 10; RiftEvents.Add("tome"); };

        BotManager.TaskClockRestarts = 0;
        Run(task.Execute());
        BotManager.Tasks.Clear();

        var order = string.Join(",", RiftEvents);
        Check(BotManager.TaskClockRestarts == 4,
            $"Mail and Forbidden Knowledge did not each get a fresh task time limit ({BotManager.TaskClockRestarts} restarts).");
        Check(RiftEvents.Count > 0 && RiftEvents[0] == "mail", "The last boss's mail was not claimed first: " + order);
        var firstHit = RiftEvents.IndexOf("hit");
        Check(firstHit > 0 && RiftEvents.Skip(firstHit).All(e => e == "hit") && RiftEvents.Count(e => e == "hit") == 2,
            "A hit was made before the supplies and Forbidden Knowledge were done: " + order);
        Check(RiftEvents.IndexOf("shop") < RiftEvents.IndexOf("tome") && RiftEvents.IndexOf("tome") >= 0,
            "The tomes were not bought from the shop before the fight: " + order);
        Check(RiftEvents.LastIndexOf("tome") < RiftEvents.IndexOf("knowledge") && RiftEvents.IndexOf("knowledge") < firstHit,
            "Forbidden Knowledge did not run after the tomes and before the first hit: " + order);
        Check(!rift.activeSelf, "The rift stayed open after the visit.");
    }

    public static void ChaosRiftHitsStopBeforeTimeLimit()
    {
        GameObject.Clear();
        Ui.Texts.Clear();
        Ui.Numbers.Clear();
        Logger.Messages.Clear();
        BotManager.Tasks.Clear();
        var now = DateTime.Now;
        var task = new ChaosRiftTask(() => now);
        task.InitializeConfig("test");
        task.SetEnabledFromStatus(true);
        var settings = MelonPreferences.Categories["chaos_rift"].Entries;
        ((MelonPreferences_Entry<bool>)settings["buy_eclipse_stones"]).Value = false;
        ((MelonPreferences_Entry<bool>)settings["buy_tomes"]).Value = false;
        ((MelonPreferences_Entry<string>)settings["holy_guardians"]).Value = "";

        const string moon = "menus/ChaosRift/UIElements/counters/currencyInteraction (MoonStone)/quantity";
        var rift = GameObject.CreatePath("menus/ChaosRift");
        rift.activeSelf = false;
        GameObject.CreatePath("notifications/ChaosRift").AddComponent<Button>().onClick.Action =
            () => rift.activeSelf = true;
        GameObject.CreatePath("menus/ChaosRift/closeButton").AddComponent<Button>().onClick.Action =
            () => rift.activeSelf = false;
        Ui.Numbers[moon] = 10;
        Ui.Numbers["menus/ChaosRift/UIElements/counters/currencyInteraction (EclipseStone)/quantity"] = 0;
        var hits = 0;
        // Each hit takes a third of the time limit, so the visit has to stop before the third would run out.
        var hitSeconds = BotSettings.MaxTaskRuntime / 3;
        GameObject.CreatePath("menus/ChaosRift/UIElements/godParent/hitButton").AddComponent<Button>().onClick.Action =
            () => { Ui.Numbers[moon]--; hits++; now = now.AddSeconds(hitSeconds); };

        Run(task.Execute());

        Check(hits == 3, $"The rift visit did not stop hitting before the task time limit ({hits} hits).");
        Check(!rift.activeSelf, "The rift stayed open after stopping for time.");
        Check(task.DueTime <= now.AddMinutes(2),
            "The stones left after stopping for time were not scheduled for another visit soon.");
        Check(Logger.Messages.Any(m => m.Contains("to stay within Max Task Runtime")),
            "Stopping the hits for time was not logged.");
    }

    private sealed class MailTask : Firebot.Core.Tasks.BotTask
    {
        public override IEnumerator Execute() { RiftEvents.Add("mail"); yield break; }
    }

    private sealed class ForbiddenKnowledgeTask : Firebot.Core.Tasks.BotTask
    {
        public override IEnumerator Execute() { RiftEvents.Add("knowledge"); yield break; }
    }

    public static void TempleChecksWithoutScreen()
    {
        GameObject.Clear();
        Logger.Messages.Clear();
        Il2Cpp.GameInitialize.HandlerLoader = new();
        var battle = Il2Cpp.GameInitialize.HandlerLoader.MainBattle;
        battle.Stage = 500;
        BossAttemptTracker.Reset();
        var task = new TemplePrestigeTask();
        task.InitializeConfig("test");
        task.SetEnabledFromStatus(true);
        var settings = MelonPreferences.Categories["temple_prestige"].Entries;
        ((MelonPreferences_Entry<int>)settings["check_minutes"]).Value = 10;
        ((MelonPreferences_Entry<int>)settings["efficiency_percent"]).Value = 75;
        ((MelonPreferences_Entry<double>)settings["last_gain"]).Value = 50;
        ((MelonPreferences_Entry<string>)settings["last_gain_at"]).Value = DateTime.Now.AddMinutes(-5).ToString("o");
        ((MelonPreferences_Entry<int>)settings["best_stage"]).Value = 0;
        ((MelonPreferences_Entry<string>)settings["best_stage_at"]).Value = "";

        var before = DateTime.Now;
        Check(task.SkipWithoutScreen(), "A check with no trigger close still wanted the temple screen.");
        Check(task.NextRunTime >= before.AddMinutes(9) && task.NextRunTime <= DateTime.Now.AddMinutes(10.1),
            "The temple check did not follow the Check Every setting.");

        ((MelonPreferences_Entry<string>)settings["last_gain_at"]).Value = DateTime.Now.AddMinutes(-58).ToString("o");
        Check(task.SkipWithoutScreen() && task.NextRunTime <= DateTime.Now.AddMinutes(2.1),
            "A longer check interval delayed the hourly growth sample.");

        ((MelonPreferences_Entry<string>)settings["last_gain_at"]).Value = DateTime.Now.AddMinutes(-61).ToString("o");
        Check(!task.SkipWithoutScreen(), "A due growth sample was skipped without opening the temple.");

        ((MelonPreferences_Entry<string>)settings["last_gain_at"]).Value = DateTime.Now.AddMinutes(-5).ToString("o");
        BossAttemptTracker.RecordAttempt(500);
        BossAttemptTracker.RecordAttempt(500);
        BossAttemptTracker.RecordAttempt(500);
        Check(!task.SkipWithoutScreen(), "Reached boss attempts were skipped without opening the temple.");
        BossAttemptTracker.Reset();
        Il2Cpp.GameInitialize.HandlerLoader = null;
    }
}
