using System;
using System.Collections;
using Firebot.Core;

namespace Firebot.Behaviors.Extra;

internal static class ScarabMilestoneClaims
{
    internal const string Popup = P.Popups + "/ScarabGameMilestones/bg";
    private const string List = Popup + "/rewardsList/Scroll View/Viewport/Content/milestones";
    private const string Vault = P.Menus + "/PharaohsVault";
    private const string Pending = Vault + "/rightSideUI/milestones/notification/amountTMP";
    private const string Coins = Vault + "/counters/currencyInteraction (AncientCoin)/quantity";

    internal static IEnumerator Run(Action<int> completed)
    {
        yield return Ui.WaitFor(List);
        if (!Ui.Visible(List))
        {
            Logger.Warning("[Scarab] The milestone reward list did not open; no claims attempted.");
            completed(0);
            yield break;
        }

        var confirmed = 0;
        var stop = false;
        foreach (var row in Ui.VisibleChildren(List))
        {
            var claim = row.Find("rewardRoot/claimButton");
            var ending = row.name == "Ending";
            for (var n = 0; n < (ending ? 10 : 1) && Ui.Clickable(claim); n++)
            {
                if (Ui.Visible(P.RewardsClose))
                {
                    Logger.Warning("[Scarab] A reward popup is still open; stopping milestone claims.");
                    stop = true;
                    break;
                }
                var beforeCount = Ui.NumberAt(Pending);
                var beforeCoins = Ui.NumberAt(Coins);
                bool Advanced() => PurchaseObservation.Decreased(beforeCount, Ui.NumberAt(Pending)) ||
                                   PurchaseObservation.Increased(beforeCoins, Ui.NumberAt(Coins));
                var changed = false;
                yield return Ui.ClickUntil(claim,
                    () => Ui.Visible(P.RewardsClose) || (Ui.Visible(List) && (!Ui.Clickable(claim) || Advanced())),
                    value => changed = value, "Scarab milestone", 1.5f);
                if (!changed)
                {
                    Logger.Warning("[Scarab] Milestone claim had no observable change; stopping claims.");
                    stop = true;
                    break;
                }
                confirmed++;
                yield return Ui.CloseRewards();
                // After milestone 20 the same button may serve several rewards. A popup alone
                // doesn't establish that clicking that button again would claim a different reward.
                if (ending && Ui.Clickable(claim) && !Advanced())
                {
                    Logger.Warning("[Scarab] The repeat reward is still shown without a new count or coin balance; not clicking again.");
                    break;
                }
            }
            if (stop || !Ui.Visible(List)) break;
        }
        Logger.Info($"[Scarab] Observed a claim response for {confirmed} milestone reward(s).");
        completed(confirmed);
    }
}
