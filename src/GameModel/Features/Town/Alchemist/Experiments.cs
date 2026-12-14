using System;
using System.Collections;
using Firebot.Core;
using Firebot.GameModel.Base;
using Firebot.GameModel.Primitives;
using Firebot.Infrastructure;
using Firebot.Utilities;

namespace Firebot.GameModel.Features.Town.Alchemist;

public class Experiments : GameElement
{
    private const string Type = "alchExperimentType";
    private const string Slot = "alchExperimentSlot";
    public static readonly string[] ValidResourceIds = { "0", "1", "2" };

    public Experiments() : base(Paths.MenusLoc.CanvasLoc.TownLoc.AlchemistLoc.ExperimentsLoc.Root) { }

    private string ResourceQuantityPath(string resource) =>
        resource switch
        {
            "0" => Paths.MenusLoc.CanvasLoc.TownLoc.AlchemistLoc.CountersLoc.DragonBloodQuantity,
            "1" => Paths.MenusLoc.CanvasLoc.TownLoc.AlchemistLoc.CountersLoc.StrangeDustQuantity,
            "2" => Paths.MenusLoc.CanvasLoc.TownLoc.AlchemistLoc.CountersLoc.ExoticCoinQuantity,
            _ => null
        };

    /// <summary>
    ///     The resource amount from the game's own currency data (the bag's Currencies tab), which needs no screen
    ///     text and reads the same in any language (issue #23); the number on the Alchemist screen only if it is
    ///     missing.
    /// </summary>
    public double ResourceQuantity(string resource)
    {
        Il2Cpp.CurrencyCode? code = resource switch
        {
            "0" => Il2Cpp.CurrencyCode.DragonBlood,
            "1" => Il2Cpp.CurrencyCode.StrangeDust,
            "2" => Il2Cpp.CurrencyCode.ExoticCoin,
            _ => null
        };
        var currencies = Il2Cpp.GameInitialize.HandlerLoader?.currencyHandler?.currencies;
        if (code != null && currencies != null && currencies.TryGetValue(code.Value, out var currency) &&
            currency != null && double.IsFinite(currency.amount))
            return currency.amount;
        return new GameText(ResourceQuantityPath(resource)).GetParsedDouble();
    }

    public IEnumerator Claim()
    {
        foreach (var resource in ValidResourceIds)
        {
            var speedupFinishDesc =
                $"/{Slot}{resource}/{Paths.MenusLoc.CanvasLoc.TownLoc.AlchemistLoc.ExperimentsLoc.SpeedupFinishDesc}";
            var speedupFinish = new GameElement(speedupFinishDesc, this);
            if (!speedupFinish.IsVisible())
            {
                var speedBtnPath =
                    $"/{Slot}{resource}/{Paths.MenusLoc.CanvasLoc.TownLoc.AlchemistLoc.ExperimentsLoc.SpeedupBtn}";
                var button = new GameButton(speedBtnPath, this);
                if (button.IsClickable())
                {
                    var claimButton = new GameButton(
                        $"/{Slot}{resource}/{Paths.MenusLoc.CanvasLoc.TownLoc.AlchemistLoc.ExperimentsLoc.ClaimBtn}", this);
                    var claimWasClickable = claimButton.IsClickable();
                    var finishWasVisible = speedupFinish.IsVisible();
                    var changed = false;
                    yield return button.ClickUntil(
                        () => !button.IsClickable() || speedupFinish.IsVisible() != finishWasVisible ||
                              (!claimWasClickable && claimButton.IsClickable()),
                        value => changed = value, $"Alchemist free finish ({resource})");
                    if (changed) Logger.Info($"[Alchemist] Experiment {resource} free-finish state changed.");
                }
            }

            var claimBtnPath =
                $"/{Slot}{resource}/{Paths.MenusLoc.CanvasLoc.TownLoc.AlchemistLoc.ExperimentsLoc.ClaimBtn}";
            var gameButton = new GameButton(claimBtnPath, this);
            if (!gameButton.IsClickable()) continue;

            var beforeQuantity = ResourceQuantity(resource);
            var claimed = false;
            yield return gameButton.ClickUntil(
                () => !gameButton.IsClickable() || ResourceQuantity(resource) > beforeQuantity,
                value => claimed = value, $"Alchemist claim ({resource})");
            if (claimed)
                Logger.Info($"[Alchemist] Claim control or resource state changed for experiment {resource}; " +
                            "reward receipt is not independently verified.");
        }
    }

    public IEnumerator Start(string[] experimentResources, double keepStrangeDust = 0)
    {
        foreach (var resource in experimentResources)
        {
            var gePath = $"/{Slot}{resource}";
            var experimentSlot = new GameElement(gePath, this);
            if (experimentSlot.IsVisible())
                continue; // Skip if experiment slot is already visible (i.e. experiment is active)

            var path = $"/{Type}{resource}/{Paths.MenusLoc.CanvasLoc.TownLoc.AlchemistLoc.ExperimentsLoc.StartBtn}";
            var cost = new GameText(path + "/cost", this).GetParsedDouble();
            var quantity = ResourceQuantity(resource);
            if (cost <= 0)
            {
                Logger.Warning($"[Alchemist] Could not read the cost for experiment {resource}; not starting it.");
                continue;
            }

            if (quantity < cost)
            {
                Logger.Info($"[Alchemist] Experiment {resource} needs {cost}; have {quantity}. Skipping start.");
                continue;
            }

            if (resource == "1" && !StrangeDustPolicy.CanSpend(quantity, cost, keepStrangeDust))
            {
                Logger.Info($"[Alchemist] Experiment {resource} would use dust you keep ({keepStrangeDust:0} to keep, have {quantity}); skipping start.");
                continue;
            }

            var gameButton = new GameButton(path, this);
            if (!gameButton.IsClickable())
            {
                Logger.Info($"[Alchemist] Experiment {resource} start button is unavailable; skipping.");
                continue;
            }

            var started = false;
            yield return gameButton.ClickUntil(() => experimentSlot.IsVisible(),
                value => started = value, $"Alchemist start ({resource})");
            if (started) Logger.Info($"[Alchemist] Experiment {resource} started.");
        }
    }

    public DateTime NextRunTime(string[] experimentResources)
    {
        var minTime = DateTime.MaxValue;
        foreach (var resource in experimentResources)
        {
            var path =
                $"/{Slot}{resource}/{Paths.MenusLoc.CanvasLoc.TownLoc.AlchemistLoc.ExperimentsLoc.NextRunTimeTxt}";
            var timerText = new GameText(path, this).GetParsedText();
            var time = TimeParser.ParseExpectedTime(timerText);
            if (time == DateTime.MinValue) continue;

            // 3 minutes early for the free speed-up; once inside that window (no free speed-up on this account,
            // or it wasn't taken) wait for the real end instead of reopening the alchemist on every scan.
            var early = time.AddSeconds(-BotSettings.FreeSpeedupSeconds);
            time = early > DateTime.Now ? early : time.AddSeconds(5);
            if (time < minTime) minTime = time;
        }

        return minTime == DateTime.MaxValue ? DateTime.Now.AddHours(1) : minTime;
    }
}