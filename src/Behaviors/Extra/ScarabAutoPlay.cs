using System;
using System.Collections;
using Firebot.Core;
using Il2Cpp;
using UnityEngine;
using Logger = Firebot.Core.Logger;

namespace Firebot.Behaviors.Extra;

internal sealed class ScarabAutoPlay : IDisposable
{
    private const string S = P.Menus + "/ScarabGame";
    private const string H = S + "/helpCanvas";
    private const string Play = H + "/playButton";
    private readonly Func<bool> _enabled;
    private readonly Func<bool> _allowPharaoh;
    private readonly Func<bool> _vaultReady;
    private readonly Func<bool> _beastReady;
    private NativeAutoPlay _run;
    public bool ResumeSoon { get; private set; }

    /// <summary>A spin brought enough ancient coins to open Pharaoh's Vault, so the spins paused for it.</summary>
    public bool VaultReady { get; private set; }

    /// <summary>A spin completed the sigils, so the spins paused for the beast to be released.</summary>
    public bool BeastReady { get; private set; }

    public ScarabAutoPlay(Func<bool> enabled, Func<bool> allowPharaoh, Func<bool> vaultReady = null,
        Func<bool> beastReady = null)
    {
        _beastReady = beastReady;
        _enabled = enabled;
        _allowPharaoh = allowPharaoh;
        _vaultReady = vaultReady;
    }

    public void Dispose()
    {
        _run?.Dispose();
        _run = null;
    }

    private static void StopAuto()
    {
        var mech = GameInitialize.MenuLoader?.ScarabGameMech;
        if (mech == null) return;
        mech.SetAutoPlayState(false);
        if (mech.autoPlayOn) throw new InvalidOperationException("Scarab Auto is still enabled.");
    }

    private ScarabSpinCurrency Currency() => ScarabSpinPolicy.SelectCurrency(
        Ui.Visible(Play + "/layout/nobleTokenIcon"), Ui.Visible(Play + "/layout/pharaohTokenIcon"), _allowPharaoh());

    private static string BalancePath(ScarabSpinCurrency currency) =>
        H + "/counters/currencyInteraction (" +
        (currency == ScarabSpinCurrency.Noble ? "NoblesToken" : "PharaohsToken") + ")/quantity";

    private static string CostPath(ScarabSpinCurrency currency) =>
        Play + (currency == ScarabSpinCurrency.Noble ? "/layout/costText1" : "/layout/costText2");

    public IEnumerator Execute()
    {
        var mech = GameInitialize.MenuLoader?.ScarabGameMech;
        if (!NativeAutoPlay.Ready || mech == null || !Ui.Visible(S))
        {
            Logger.Warning("[Scarab] Spin safety guards or live screen state are unavailable; no spin attempted.");
            yield break;
        }
        StopAuto();
        for (var step = 0; step < 8 && mech.currentPlayQuantity != 1; step++)
            yield return Ui.Click(H + "/bottomRightUI/changePlayQuantity", 0.2f);
        if (mech.currentPlayQuantity != 1)
        {
            Logger.Warning("[Scarab] x1 could not be selected; no spin attempted.");
            yield break;
        }
        var receipt = new AutoPlayReceipt();
        bool Affordable()
        {
            var currency = Currency();
            return currency != ScarabSpinCurrency.None && Ui.Visible(S) && mech.currentPlayQuantity == 1 &&
                   ScarabSpinPolicy.CanSpin(currency, Ui.NumberAt(BalancePath(currency)), Ui.NumberAt(CostPath(currency)));
        }
        if (!Affordable())
        {
            var currency = Currency();
            Logger.Info("[Scarab] No affordable permitted tokens. " +
                        $"currency={currency}, balance={Ui.NumberAt(BalancePath(currency))}, " +
                        $"cost={Ui.NumberAt(CostPath(currency))}; Pharaoh's tokens still require the separate opt-in.");
            yield break;
        }

        bool Permit(PlayTokenSelection selection)
        {
            var currency = Currency();
            var expected = currency == ScarabSpinCurrency.Noble ? CurrencyCode.NoblesToken : CurrencyCode.PharaohsToken;
            var enabled = _enabled();
            var running = BotManager.IsRunning;
            var observed = receipt.Observe();
            var affordable = Affordable();
            var needed = selection.TokensNeeded;
            var cost = Ui.NumberAt(CostPath(currency));
            if (!enabled || !running || !observed || !affordable ||
                selection.SelectedCurrency != expected || !selection.HasEnoughTokens || needed != cost)
            {
                Logger.Info("[Scarab] Guarded spin stopped at the token permission, balance, mode, or receipt boundary: " +
                            $"enabled={enabled}, botRunning={running}, receiptOk={observed}, affordable={affordable}, " +
                            $"currency={currency}, native={selection.SelectedCurrency} (expected {expected}), " +
                            $"enoughTokens={selection.HasEnoughTokens}, tokensNeeded={needed}, costShown={cost}, " +
                            $"quantity={mech.currentPlayQuantity}, screenVisible={Ui.Visible(S)}, " +
                            $"nobleIcon={Ui.Visible(Play + "/layout/nobleTokenIcon")}, " +
                            $"pharaohIcon={Ui.Visible(Play + "/layout/pharaohTokenIcon")}.");
                return false;
            }
            var path = BalancePath(currency);
            receipt.Expect(() => Ui.NumberAt(path), Ui.NumberAt(path), selection.TokensNeeded, 1);
            return true;
        }

        try
        {
            _run = new NativeAutoPlay(AutoPlayKind.Scarab, Permit, StopAuto);
            var started = Time.unscaledTime;
            while (_enabled() && BotManager.IsRunning && Ui.Visible(S) && !_run.Stopped)
            {
                receipt.Observe();
                if (receipt.Invalid || receipt.Pending || !Affordable()) break;
                if (Time.unscaledTime - started > Math.Max(1, BotSettings.MaxTaskRuntime - 15))
                {
                    Logger.Info("[Scarab] Reached the task time limit; leaving remaining tokens for a later visit.");
                    ResumeSoon = true;
                    break;
                }

                var previousRequests = _run.Requests;
                var clicked = false;
                yield return Ui.ClickIf(Play,
                    () => _enabled() && BotManager.IsRunning && Ui.Visible(S) && !mech.autoPlayOn &&
                          !mech.isRolling && !mech.askedServerForRoll && Affordable() && !_run.Stopped,
                    value => clicked = value, 0.3f, "Scarab x1 spin");
                if (!clicked || _run.Requests == previousRequests || !receipt.Pending)
                {
                    Logger.Warning("[Scarab] The guarded x1 spin did not start; stopping this visit.");
                    break;
                }

                yield return Ui.WaitUntil(() =>
                {
                    receipt.Observe();
                    return !receipt.Pending || receipt.Invalid;
                }, _ => { }, 8f);
                if (receipt.Pending)
                {
                    Logger.Warning("[Scarab] The x1 spin's token use remains unconfirmed; stopping further spins.");
                    break;
                }
                if (receipt.Invalid) break;

                var settled = false;
                yield return Ui.WaitUntil(() => !mech.isRolling && !mech.askedServerForRoll,
                    value => settled = value, 8f);
                if (!settled)
                {
                    Logger.Warning("[Scarab] The x1 spin did not finish in time; stopping further spins.");
                    break;
                }

                // Issue #23: a spin that completes the sigils pauses for the beast to be released.
                if (_beastReady != null && _beastReady())
                {
                    Logger.Info("[Scarab] All sigils collected; releasing the beast before the next spin.");
                    BeastReady = true;
                    break;
                }

                // Issue #23: look at the ancient coins after every spin, and open the vault as soon as it can be.
                if (_vaultReady != null && _vaultReady())
                {
                    Logger.Info("[Scarab] Enough ancient coins for Pharaoh's Vault; opening it before the next spin.");
                    VaultReady = true;
                    break;
                }
            }
            _run.Stop();
            Logger.Info($"[Scarab] Confirmed {receipt.Confirmed} guarded x1 spin(s).");
        }
        finally { Dispose(); }
    }
}
