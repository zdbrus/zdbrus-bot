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

    public static void StageFallbackDecisions()
    {
        Check(StageFallbackPolicy.Decide(false, 200, 200, true, true) == StageFallbackReason.None,
            "Stage Fallback acted while turned off.");
        Check(StageFallbackPolicy.Decide(true, 200, 200, true, false) == StageFallbackReason.LostBoss,
            "A boss lost at the same stage did not trigger the fallback.");
        Check(StageFallbackPolicy.Decide(true, 200, 0, true, false) == StageFallbackReason.None,
            "A first try at a stage fell back without a lost boss.");
        Check(StageFallbackPolicy.Decide(true, 200, 0, true, true) == StageFallbackReason.TimeAtWave,
            "A wave timeout did not trigger the fallback.");
        Check(StageFallbackPolicy.Decide(true, 200, 0, true, true, false) == StageFallbackReason.None,
            "Stage Fallback fell back again before the boss was tried at the new stage.");
        Check(StageFallbackPolicy.Decide(true, 200, 200, false, true) == StageFallbackReason.None,
            "The fallback acted while a boss fight was still running.");
        Check(StageFallbackPolicy.Decide(true, 1, 1, true, true) == StageFallbackReason.None,
            "The fallback tried to go below stage 1.");
        Check(StageFallbackPolicy.Target(200, 3) == 197 && StageFallbackPolicy.Target(2, 5) == 1 &&
              StageFallbackPolicy.Target(200, 99) == 180 && StageFallbackPolicy.Target(200, 0) == 199,
            "The fallback target ignored its limits.");
        Check(StageFallbackPolicy.Target(200, 3, StageFallbackReason.TimeAtWave) == 199 &&
              StageFallbackPolicy.Target(200, 3, StageFallbackReason.LostBoss) == 197,
            "A wave timeout did not step back one stage or a lost boss changed its configured distance.");
    }

    public static void WaveTimeouts()
    {
        var now = new DateTime(2026, 11, 25, 12, 0, 0);
        var tracker = new WaveTimeoutTracker();
        var wave = new Dictionary<int, float> { [1] = 1f, [2] = 0.8f };
        Check(!tracker.Observe(200, wave, now, 1), "A new wave timed out immediately.");

        wave[1] = 0.6f;
        wave[2] = 0.3f;
        Check(!tracker.Observe(200, wave, now.AddSeconds(59), 1),
            "A wave timed out before its clear deadline.");
        Check(tracker.Observe(200, wave, now.AddMinutes(1), 1),
            "An uncleared wave did not time out at its deadline.");
        Check(!tracker.Observe(200, wave, now.AddMinutes(2), 0),
            "A zero-minute limit still timed out.");

        tracker.Reset();
        wave = new Dictionary<int, float> { [1] = 0.6f, [2] = 1f };
        Check(!tracker.Observe(200, wave, now, 1), "The reset-wave fixture timed out immediately.");
        wave.Remove(1);
        wave[2] = 0.7f;
        Check(!tracker.Observe(200, wave, now.AddSeconds(30), 1),
            "One enemy clearing reset the timer while another in the same wave remained.");
        wave[2] = 1f;
        Check(!tracker.Observe(200, wave, now.AddSeconds(40), 1),
            "An HP bar reset did not restart the wave timer.");
        wave[1] = 0.5f;
        Check(!tracker.Observe(200, wave, now.AddSeconds(99), 1),
            "The reset wave timed out before its new deadline.");
        Check(tracker.Observe(200, wave, now.AddSeconds(100), 1),
            "The reset wave did not time out at its new deadline.");

        tracker.Reset();
        Check(!tracker.Observe(200, new Dictionary<int, float> { [1] = 1f }, now, 1),
            "A new wave timed out immediately.");
        Check(!tracker.Observe(200, new Dictionary<int, float>(), now.AddSeconds(30), 1),
            "An empty health-bar sample was treated as a timeout.");
        Check(!tracker.Observe(200, new Dictionary<int, float> { [2] = 1f }, now.AddSeconds(40), 1),
            "A wave after cleared bars inherited the previous wave timer.");
        Check(!tracker.Observe(201, new Dictionary<int, float> { [2] = 0.8f }, now.AddSeconds(70), 1),
            "A stage change did not start a fresh wave timer.");
        Check(!tracker.Observe(201, new Dictionary<int, float> { [2] = float.NaN }, now.AddMinutes(3), 1),
            "An invalid health reading kept the timed fallback active.");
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
        Check(BossResultPolicy.WaitSeconds(120f) == 30f && BossResultPolicy.WaitSeconds(10f) == 2f &&
              BossResultPolicy.WaitSeconds(3600f) == 30f && BossResultPolicy.WaitSeconds(4f) == 0f,
            "The result wait does not stay inside Max Task Runtime.");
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

        Run(task.Execute());
        BotManager.Tasks.Clear();

        var order = string.Join(",", RiftEvents);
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
