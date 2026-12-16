using System;
using System.Collections;
using Firebot.Core;
using Firebot.Core.Tasks;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using Logger = Firebot.Core.Logger;

namespace Firebot.Behaviors.Extra;

public class AwakenHeroesTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.Awakening;

    protected override string NotificationPath => P.Notifications + "/Awakening";
    protected override bool UseScheduledTime => true;
    private const string A = P.Menus + "/Awakening";
    private const string Button = A + "/awakeningOptions/awakenBg/awakenButton";
    private const string Crystals = A + "/counters/currencyInteraction (ArcaneCrystal)/quantity";
    private const string Auto = A + "/autoAwakenToggle";
    private MelonPreferences_Entry<int> _quantity;
    private MelonPreferences_Entry<bool> _spendAll;
    private NativeAutoPlay _autoRun;
    private static readonly int[] Amounts = { 20, 10, 5, 2, 1 };

    protected override void OnConfigure(MelonPreferences_Category category)
    {
        _quantity = category.CreateEntry("quantity", 1, "Awaken Amount",
            "Auto awakens in x1, x2, x5, x10 or x20 batches until another batch is unaffordable. Uses Arcane Crystals, " +
            "never gems. If the amount is not unlocked yet, the next smaller one is used.");
        _spendAll = category.CreateEntry("spend_all_crystals", false, "Use All Crystals",
            "Off: stops when the next batch of Awaken Amount is unaffordable. On: then goes on with smaller batches " +
            "(x10, x5, x2, x1) until no batch is affordable. Default: off.");
    }

    /// <summary>
    ///     The amounts to try, largest first: the chosen amount, then the smaller ones (issue #23: x20 set but not
    ///     unlocked did nothing). Locked amounts are passed over; with Use All Crystals off only the first usable one
    ///     is spent.
    /// </summary>
    internal static int[] AmountsFrom(int chosen) => Array.FindAll(Amounts, a => a <= chosen);

    internal static bool ValidQuantity(int quantity) => quantity is 1 or 2 or 5 or 10 or 20;

    /// <summary>
    ///     The batch price. The text has moved inside the button between game versions; when the usual spot is
    ///     empty, the first active number named like a cost inside the button is used (issue #8: the screen opened
    ///     and closed with nothing pressed because the price read as missing).
    /// </summary>
    private static double Cost()
    {
        var cost = Ui.NumberAt(Button + "/costText");
        if (cost > 0) return cost;
        var button = Ui.Find(Button);
        if (button == null) return -1;
        foreach (var t in button.GetComponentsInChildren<Transform>(false))
        {
            if (t == null || !t.name.ToLowerInvariant().Contains("cost")) continue;
            var value = Ui.NumberOf(t);
            if (value > 0) return value;
        }

        return -1;
    }

    /// <summary>The Arcane Crystal balance, from the counter wherever the screen keeps it.</summary>
    private static double CrystalBalance()
    {
        var have = Ui.NumberAt(Crystals);
        if (have >= 0) return have;
        var counter = Ui.FindVisibleDescendant(A, "currencyInteraction (ArcaneCrystal)");
        return counter == null ? -1 : Ui.NumberAt(counter + "/quantity");
    }

    /// <summary>The button is priced in Arcane Crystals (never gems), under either icon name.</summary>
    private static bool PricedInCrystals()
    {
        if (Ui.Visible(Button + "/arcaneCrystalIcon")) return true;
        var button = Ui.Find(Button);
        if (button == null) return false;
        var crystal = false;
        foreach (var t in button.GetComponentsInChildren<Transform>(false))
        {
            if (t == null) continue;
            var name = t.name.ToLowerInvariant();
            if (name.Contains("gem")) return false;
            if (name.Contains("arcane") || name.Contains("crystal")) crystal = true;
        }

        return crystal;
    }

    internal override void OnStopped()
    {
        _autoRun?.Dispose();
        _autoRun = null;
    }

    private static void StopAuto()
    {
        var mech = GameInitialize.MenuLoader?.AwakeningMech;
        if (mech == null) return;
        if (mech.autoAwakenOn) mech.AutoAwakenToggle();
        if (mech.autoAwakenOn) throw new InvalidOperationException("Awakening Auto is still enabled.");
    }

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(3);
        BubbleQuietUntil = DateTime.Now.AddHours(1);
        var quantity = _quantity.Value;
        if (!ValidQuantity(quantity) || !NativeAutoPlay.Ready)
        {
            Logger.Warning("[Awakening] Invalid amount or unavailable Auto safety guards; nothing spent.");
            yield break;
        }
        StopAuto();
        yield return Ui.OpenGuildBuilding("awakening");
        var mech = GameInitialize.MenuLoader?.AwakeningMech;
        if (!Ui.Visible(A) || mech == null)
        {
            Logger.Warning("[Awakening] The screen or its live state is unavailable; nothing spent.");
            yield break;
        }

        foreach (var amount in AmountsFrom(quantity))
        {
            var selector = A + "/awakeningOptions/" +
                           (amount == 20 ? "awakeningQuantityGrid1" : "awakeningQuantityGrid") +
                           "/changeQuantityButton" + amount;
            if ((int)mech.awakeningQuantity != amount)
                yield return Ui.Click(selector, 0.3f);
            if ((int)mech.awakeningQuantity != amount)
            {
                Logger.Info($"[Awakening] x{amount} is locked or could not be selected; trying a smaller amount.");
                continue;
            }

            var stop = false;
            var confirmedHere = 0;
            yield return RunAuto(mech, amount, quantity, value => confirmedHere = value, value => stop = value);
            if (stop || !Ui.Visible(A)) break;
            // Use All Crystals off: one usable amount only, as before.
            if (!_spendAll.Value) break;
        }

        if (Ui.Visible(A)) yield return Ui.Click(A + "/closeButton", 0.5f);
    }

    /// <summary>One Auto run at one amount. stop is set when the run ended for a reason other than affordability.</summary>
    private IEnumerator RunAuto(AwakeningMech mech, int quantity, int chosen, Action<int> report, Action<bool> stop)
    {
        var receipt = new AutoPlayReceipt();
        bool Affordable() => Ui.Visible(A) && PricedInCrystals() &&
                             (int)mech.awakeningQuantity == quantity &&
                             AutoPlayReceipt.Affordable(CrystalBalance(), Cost());
        if (!Affordable())
        {
            Logger.Info($"[Awakening] No affordable x{quantity} batch; crystals {CrystalBalance()}, cost {Cost()}, " +
                        $"crystal price {(PricedInCrystals() ? "shown" : "not shown")}.");
            yield break;
        }

        bool Permit(PlayTokenSelection _)
        {
            if (!IsEnabled || !BotManager.IsRunning || _quantity.Value != chosen || !receipt.Observe() || !Affordable())
            {
                Logger.Info("[Awakening] Auto stopped: no next affordable selected batch, changed settings, or unconfirmed spending.");
                return false;
            }
            receipt.Expect(CrystalBalance, CrystalBalance(), Cost(), quantity);
            return true;
        }

        try
        {
            _autoRun = new NativeAutoPlay(AutoPlayKind.Awakening, Permit, StopAuto);
            var toggled = false;
            yield return Ui.ClickIf(Auto, () => !mech.autoAwakenOn && Affordable(),
                value => toggled = value, 0.3f, $"Auto awakening x{quantity}");
            if (!toggled || (!mech.autoAwakenOn && !_autoRun.Stopped))
            {
                Logger.Warning("[Awakening] Auto mode could not be confirmed; nothing else attempted.");
                stop(true);
                yield break;
            }
            // Some game versions start on the toggle; others need one initial Awaken press.
            if (_autoRun.Requests == 0 && !_autoRun.Stopped)
                yield return Ui.ClickIf(Button, () => mech.autoAwakenOn && Affordable() && !_autoRun.Stopped,
                    _ => { }, 0.3f, "start Auto awakening");

            var started = Time.unscaledTime;
            var lastProgress = started;
            var confirmed = 0;
            while (!_autoRun.Stopped)
            {
                receipt.Observe();
                if (receipt.Confirmed != confirmed)
                {
                    confirmed = receipt.Confirmed;
                    lastProgress = Time.unscaledTime;
                }
                if (receipt.Invalid || !IsEnabled || !Ui.Visible(A) || !mech.autoAwakenOn ||
                    (!receipt.Pending && !Affordable())) break;
                if (receipt.Invalid || !IsEnabled) stop(true);
                if (Time.unscaledTime - lastProgress > 15f)
                {
                    Logger.Warning("[Awakening] Auto made no confirmed progress for 15 seconds; stopping.");
                    stop(true);
                    break;
                }
                if (Time.unscaledTime - started > Math.Max(1, BotSettings.MaxTaskRuntime - 10))
                {
                    Logger.Info("[Awakening] Reached the task time limit; remaining batches will resume later.");
                    NextRunTime = DateTime.Now.AddMinutes(1);
                    BubbleQuietUntil = NextRunTime;
                    stop(true);
                    break;
                }
                yield return new WaitForSeconds(0.1f);
            }
            _autoRun.Stop();
            if (receipt.Pending && !receipt.Invalid)
                yield return Ui.WaitUntil(receipt.Observe, _ => { }, 8f);
            if (receipt.Pending) Logger.Warning("[Awakening] The final batch's crystal use remains unconfirmed.");
            if (receipt.Invalid || receipt.Pending) stop(true);
            Logger.Info($"[Awakening] Auto confirmed {receipt.Confirmed} awakening(s) at x{quantity}; crystals now {CrystalBalance()}.");
            report(receipt.Confirmed);
        }
        finally { OnStopped(); }
    }
}
