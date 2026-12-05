using System;
using System.Collections;
using System.Collections.Generic;
using Firebot.Core;
using Firebot.Core.Tasks;
using MelonLoader;
using Logger = Firebot.Core.Logger;

namespace Firebot.Behaviors.Extra;

public class ChaosRiftTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.ChaosRift;

    private const string R = P.Menus + "/ChaosRift";
    private const string UI = R + "/UIElements";
    private const string Hit = UI + "/godParent/hitButton";
    private const string Moon = UI + "/counters/currencyInteraction (MoonStone)/quantity";
    private const string Eclipse = UI + "/counters/currencyInteraction (EclipseStone)/quantity";
    private const string Shop = P.Menus + "/ChaosRiftShop/bg";
    private const string Items = Shop + "/submenus/supplies/items";
    private const string Runes = Shop + "/counters/currencyInteraction (DarkRune)/quantity";
    private const string MQ = P.Menus + "/MagicQuarters";
    private MelonPreferences_Entry<bool> _buyStones;
    private MelonPreferences_Entry<bool> _buyTomes;
    private MelonPreferences_Entry<bool> _holyUpgrades;
    private MelonPreferences_Entry<string> _holyGuardians;
    private MelonPreferences_Entry<string> _holyPriorityMode;
    private readonly Func<DateTime> _now;
    private DateTime _riftRetryAfter;
    private DateTime _idleQuietUntil;
    private DateTime _holyQuietUntil;
    private bool _moreHitsPending;
    private MelonPreferences_Entry<bool> _useEclipse;
    private int _hits;
    private int _purchases;
    private DateTime _clockStartedAt;
    private bool _outOfTime;

    /// <summary>Seconds kept free at the end of a visit for one more hit, its rewards and closing the rift.</summary>
    private const double HitReserveSeconds = 10;

    public ChaosRiftTask() : this(() => DateTime.Now) { }

    internal ChaosRiftTask(Func<DateTime> now)
    {
        _now = now ?? throw new ArgumentNullException(nameof(now));
    }

    protected override string NotificationPath => P.Notifications + "/ChaosRift";
    /// <summary>
    ///     The timer only brings the task back while there is known work: more stones than one visit may hit, or
    ///     a closed rift to retry. Otherwise the game's own bubbles say when there is something to hit, buy or
    ///     upgrade, with the six-hour safety check behind them. An hourly timer used to open the rift even with
    ///     nothing in it (issue #8).
    /// </summary>
    protected override bool UseScheduledTime => _moreHitsPending || _riftRetryAfter > _now();
    private static readonly string[] NotificationNames =
        { "ChaosRift", "ChaosRiftSupplies", "GuardianHolyUpgrade" };

    internal override IEnumerable<string> HandledNotificationNames => NotificationNames;
    internal override IEnumerable<KeyValuePair<string, DateTime>> RetryDeadlines
    {
        get
        {
            if (_riftRetryAfter > _now())
                yield return new KeyValuePair<string, DateTime>("RiftRetryAfter", _riftRetryAfter);
            if (_idleQuietUntil > _now())
                yield return new KeyValuePair<string, DateTime>("RiftIdleUntil", _idleQuietUntil);
        }
    }

    internal override void RestoreRetryDeadline(string name, DateTime when)
    {
        if (name == "RiftRetryAfter") _riftRetryAfter = when;
        else if (name == "RiftIdleUntil") _idleQuietUntil = when;
    }

    protected override bool IsNotificationVisibleCore()
    {
        var now = _now();
        return IsEnabled && now >= BubbleQuietUntil &&
               ((now >= _riftRetryAfter && now >= _idleQuietUntil &&
                 (Ui.Visible(P.Notifications + "/ChaosRift") ||
                  Ui.Visible(P.Notifications + "/ChaosRiftSupplies"))) ||
                (_holyUpgrades?.Value == true && now >= _holyQuietUntil && Ui.Visible(P.Notifications + "/GuardianHolyUpgrade")));
    }

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _buyStones = c.CreateEntry("buy_eclipse_stones", true, "Buy Eclipse Stones",
            "Spends dark runes on eclipse stones in the rift shop, then hits with them.");
        _useEclipse = c.CreateEntry("use_eclipse_stones", true, "Use Eclipse Stones",
            "Hit with eclipse stones when the moonstones run out. Turn off to keep and stock them: the bot then only " +
            "hits while it has moonstones. Default: on.");
        _buyTomes = c.CreateEntry("buy_tomes", true, "Buy Tomes Of Power",
            "Spends dark runes on the current god's Tome of Power.");
        _holyUpgrades = c.CreateEntry("holy_damage_upgrades", true, "Holy Damage Upgrades",
            "Spends orbs of light on the holy damage upgrade (resets monthly).");
        _holyGuardians = c.CreateEntry("holy_guardians", "Vermilion,Grace,Ankaa,Azhar", "Holy Upgrade Guardians",
            "Guardians to upgrade, in priority order. Pick none to skip them all.");
        _holyPriorityMode = c.CreateEntry("holy_priority_mode", "balanced", "Holy Upgrade Strategy",
            "Balance raises the lowest holy upgrade level first. Focus first saves orbs for the first unlocked guardian.");
    }

    public override IEnumerator Execute()
    {
        if (_now() < _riftRetryAfter)
        {
            NextRunTime = _riftRetryAfter;
            if (_holyUpgrades.Value && Ui.Visible(P.Notifications + "/GuardianHolyUpgrade"))
            {
                yield return Ui.Click(P.Notifications + "/GuardianHolyUpgrade", 2f);
                yield return HolyUpgrades();
            }
            yield break;
        }

        NextRunTime = _now().AddHours(6);
        _moreHitsPending = false;
        _outOfTime = false;
        _clockStartedAt = _now();
        _hits = 0;
        _purchases = 0;
        // Opening the rift can cover the guardian bubble, so remember its state before opening the menu.
        var holyUpgradePending = _holyUpgrades.Value && Ui.Visible(P.Notifications + "/GuardianHolyUpgrade");
        if (holyUpgradePending)
            _holyQuietUntil = _now().AddHours(3);
        // The last boss's reward arrives by mail, so it is collected before anything is bought or upgraded.
        yield return RunTask("MailTask", "claims the last boss reward first");
        yield return OpenRift();
        if (!Ui.Visible(R))
        {
            const string message = P.Popups + "/GenericMessage/bg";
            if (Ui.Visible(message))
            {
                var text = Ui.Text(message + "/messageText");
                Logger.Info("[Chaos Rift] The game would not open the Chaos Rift" +
                            (string.IsNullOrWhiteSpace(text) ? "." : $": \"{text.Trim()}\"") +
                            " Checking again in 6 hours.");
                yield return Ui.Click(message + "/closeButton", 1f);
                _riftRetryAfter = _now().AddHours(6);
                NextRunTime = _riftRetryAfter;
            }
            else
                Logger.Warning("[Chaos Rift] The Chaos Rift screen did not open; trying the holy upgrade bubble instead.");
            if (_holyUpgrades.Value && Ui.Visible(P.Notifications + "/GuardianHolyUpgrade"))
            {
                yield return Ui.Click(P.Notifications + "/GuardianHolyUpgrade", 2f);
                yield return HolyUpgrades();
            }
            yield break;
        }

        // Hits come last (issue #12): the supplies, the holy damage upgrades and the Forbidden Knowledge bought with
        // the tomes all raise the damage a hit does, and a hit made before them loses that damage for the whole boss.
        if (_buyStones.Value || _buyTomes.Value)
        {
            yield return Ui.Click(UI + "/actionButtons/shop", 2f);
            if (Ui.Visible(Shop))
            {
                yield return Ui.Click(Shop + "/submenuButtons/supplies/button", 1.2f);
                if (_buyStones.Value) yield return Buy("moonstoneBulk");
                if (_buyTomes.Value) yield return Buy("tomeOfPower");
                if (_buyStones.Value) yield return Buy("moonstoneOne");
                yield return Ui.Click(P.Menus + "/ChaosRiftShop/closeButton", 1.5f);
            }
        }

        // The guardian bubble may be covered by the rift menu; use the state captured before opening it.
        if (holyUpgradePending)
        {
            yield return Ui.Click(UI + "/actionButtons/upgrades", 2f);
            yield return HolyUpgrades();
        }

        // Forbidden Knowledge spends the tomes just bought; it is its own screen, so the rift is left for it and
        // opened again for the hits.
        if (IsTaskReady("ForbiddenKnowledgeTask"))
        {
            yield return Ui.Click(R + "/closeButton", 1.5f);
            yield return RunTask("ForbiddenKnowledgeTask", "spends the tomes before the fight");
            yield return OpenRift();
            if (!Ui.Visible(R))
            {
                Logger.Warning("[Chaos Rift] The Chaos Rift screen did not open again after Forbidden Knowledge; hitting later.");
                _moreHitsPending = true;
                NextRunTime = _now().AddMinutes(10);
                yield break;
            }
        }

        yield return HitAll();

        if (_hits >= 30 || _outOfTime)
        {
            _moreHitsPending = true;
            NextRunTime = _now().AddMinutes(2);
        }
        else if (_hits == 0 && _purchases == 0)
        {
            // A lit rift or supplies bubble with nothing the bot may hit or buy (every stone used, tokens kept for a
            // war machine): look again in three hours instead of every time the bubble backoff runs out.
            _idleQuietUntil = _now().AddHours(3);
            Logger.Info("[Chaos Rift] Nothing to hit or buy; checking the rift again in 3 hours.");
        }

        yield return Ui.Click(R + "/closeButton");
    }

    private IEnumerator OpenRift()
    {
        if (Ui.Visible(P.Notifications + "/ChaosRift"))
            yield return Ui.Click(P.Notifications + "/ChaosRift", 2f);
        else
            yield return Ui.OpenGuildBuilding("chaosRift");
    }

    /// <summary>A sibling task that is on and unlocked, found by class name so this task needs no reference to it.</summary>
    private static BotTask Sibling(string className)
    {
        foreach (var task in BotManager.AllTasks)
            if (task.GetType().Name == className && task.IsEnabled && !task.IsLocked)
                return task;
        return null;
    }

    private static bool IsTaskReady(string className) => Sibling(className) != null;

    /// <summary>
    ///     Runs another task in the middle of this visit, as the scheduler would, when the player has it turned on.
    ///     That task and the rest of the visit each get a full Max Task Runtime: counted together they went past
    ///     a short limit, and the bot stopped the visit inside Forbidden Knowledge before any hit (issue #12).
    /// </summary>
    private IEnumerator RunTask(string className, string why)
    {
        var task = Sibling(className);
        if (task == null) yield break;
        Logger.Info($"[Chaos Rift] Running {task.SectionTitle} now: it {why}.");
        BotManager.RestartTaskClock();
        yield return task.Execute();
        task.LastRunTime = _now();
        task.EnsureScheduled();
        BotManager.RestartTaskClock();
        _clockStartedAt = _now();
    }

    private IEnumerator HolyUpgrades()
    {
        // The guardian bubble stays lit while an upgrade is merely affordable somewhere else; one look every three
        // hours is enough, not one per bubble backoff.
        _holyQuietUntil = _now().AddHours(3);
        if (!Ui.Visible(MQ))
        {
            Logger.Warning("[Chaos Rift] Magic Quarters did not open; holy upgrades skipped.");
            yield break;
        }

        if (!UncappedUpgradePolicy.TryParse(_holyPriorityMode.Value, out var mode))
        {
            Logger.Warning("[Chaos Rift] Invalid holy upgrade strategy; no holy upgrades were attempted.");
            yield return Ui.Click(MQ + "/closeButton", 1.5f);
            yield break;
        }

        yield return HolyUpgradeBuyer.Run(_holyGuardians.Value, mode,
            () => _holyQuietUntil = NextRunTime = _now().AddMinutes(2));
        yield return Ui.Click(MQ + "/closeButton", 1.5f);
    }

    private IEnumerator HitAll()
    {
        // Moon stones go first; the game switches the same button to eclipse stones when they run out, so with
        // "Use Eclipse Stones" off the bot stops before that switch happens.
        var useEclipse = _useEclipse?.Value != false;
        while (_hits < 30 && (Ui.NumberAt(Moon) > 0 || (useEclipse && Ui.NumberAt(Eclipse) > 0)) && Ui.Clickable(Hit))
        {
            // Stop before Max Task Runtime ends the visit mid-hit; at least one hit is made so a very short limit
            // still makes progress.
            if (_hits > 0 && (_now() - _clockStartedAt).TotalSeconds > BotSettings.MaxTaskRuntime - HitReserveSeconds)
            {
                _outOfTime = true;
                Logger.Info($"[Chaos Rift] Stopping after {_hits} hit(s) to stay within Max Task Runtime; " +
                            "hitting again in 2 minutes.");
                break;
            }

            var moonBefore = Ui.NumberAt(Moon);
            var eclipseBefore = Ui.NumberAt(Eclipse);
            yield return Ui.Click(Hit, 3f, "Chaos Rift hit");
            var moonAfter = Ui.NumberAt(Moon);
            var eclipseAfter = Ui.NumberAt(Eclipse);
            var spentStone = (moonBefore >= 0 && moonAfter >= 0 && moonAfter < moonBefore) ||
                             (eclipseBefore >= 0 && eclipseAfter >= 0 && eclipseAfter < eclipseBefore);
            if (!spentStone)
            {
                Logger.Warning("[Chaos Rift] No Moonstone or Eclipse Stone decrease was observed; stopping hits.");
                break;
            }

            yield return Ui.CloseRewards();
            _hits++;
        }

        if (!useEclipse && Ui.NumberAt(Moon) <= 0 && Ui.NumberAt(Eclipse) > 0)
            Logger.Info($"[Chaos Rift] Out of moonstones; keeping {Ui.NumberAt(Eclipse):0} eclipse stone(s) as set.");
    }

    private IEnumerator Buy(string item)
    {
        var button = Items + $"/{item}/claimBg/purchaseButton";
        var isStone = item.StartsWith("moonstone");
        var currency = isStone ? Shop + "/counters/currencyInteraction (ExpeditionToken)/quantity" : Runes;
        var purchased = 0;
        for (var n = 0; n < 5; n++)
        {
            var cost = Ui.NumberAt(button + "/priceHolder/purchaseCost");
            var have = Ui.NumberAt(currency);
            if (cost <= 0)
            {
                Logger.Warning($"[Chaos Rift] Could not read the {item} cost; not buying.");
                break;
            }

            if (have < cost)
            {
                Logger.Info($"[Chaos Rift] {item} costs {cost}; have {have} of its required currency. Skipping.");
                break;
            }

            if (isStone && !TokenNeed.AllowsSpend(have, cost))
            {
                Logger.Info($"[Chaos Rift] Keeping expedition tokens for a war machine level ({TokenNeed.Current:0} needed); not buying {item}.");
                break;
            }

            if (!Ui.Clickable(button)) break;
            var confirmed = false;
            yield return Ui.ClickUntil(Ui.Find(button), () => Ui.NumberAt(currency) < have,
                value => confirmed = value, "Chaos Rift " + item, 1.5f, 3f);
            if (!confirmed)
            {
                Logger.Warning($"[Chaos Rift] {item} currency did not decrease; stopping purchases.");
                break;
            }

            purchased++;
            _purchases++;
            if (Ui.MissingCurrency) yield break;
            yield return Ui.CloseRewards();
        }

        Logger.Info($"[Chaos Rift] Confirmed {purchased} purchase(s) of {item}.");
    }
}
