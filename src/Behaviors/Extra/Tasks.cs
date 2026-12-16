using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Firebot.Core;
using Firebot.Core.Tasks;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using Logger = Firebot.Core.Logger;

namespace Firebot.Behaviors.Extra;

// Features added in Zdbrus Bot. Every buy/spend button is clicked only when the game has it enabled AND the
// matching counter shows enough of the currency. Nothing here ever spends gems.

public class MailTask : BotTask
{
    private const string Mail = P.Popups + "/SystemMail";
    private const string List = Mail + "/bg/mailListBg/Scroll View/Viewport/mailList";
    private const string Claim = Mail + "/bg/mailFullView/mailMessage/rewardsObj/claimButton";
    private const string Delete = Mail + "/bg/mailFullView/deleteButton";
    private MelonPreferences_Entry<bool> _deleteClaimed;

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _deleteClaimed = c.CreateEntry("delete_after_claim", false, "Delete After Claim",
            "Deletes a mail once its rewards are claimed.");
    }

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddMinutes(30);
        yield return Ui.Click(P.MailButton, 1.5f);
        yield return Ui.WaitFor(Mail);
        if (!Ui.Visible(Mail)) yield break;

        var count = Ui.VisibleChildren(List).Count();
        var claimsWithStateChange = 0;
        var claimsUnconfirmed = 0;
        var deleted = 0;
        var kept = 0;
        for (var i = 0; i < 40 && i < count + kept; i++)
        {
            // With delete on, handled mails leave the list, so the first one that is still there is next.
            var item = Ui.VisibleChildren(List).Skip(kept).FirstOrDefault();
            if (item == null) break;
            yield return Ui.Click(item, 1f);

            var claimed = true;
            if (Ui.Clickable(Claim))
            {
                var rewardWasVisible = Ui.Visible(P.RewardsClose);
                var confirmed = false;
                yield return Ui.ClickUntil(Ui.Find(Claim),
                    () => !Ui.Clickable(Claim) || (!rewardWasVisible && Ui.Visible(P.RewardsClose)),
                    value => confirmed = value, "mail reward claim", 1.5f);
                yield return Ui.CloseRewards();
                if (confirmed) claimsWithStateChange++;
                else { claimsUnconfirmed++; claimed = false; }
            }

            // A mail with nothing to claim (an announcement, or one already claimed) is deleted as well; one whose
            // claim failed is kept so its rewards are not thrown away.
            if (_deleteClaimed.Value && claimed && Ui.Clickable(Delete))
            {
                var before = Ui.VisibleChildren(List).Count();
                yield return Ui.Click(Delete, 1f, "delete mail");
                if (Ui.VisibleChildren(List).Count() < before) { deleted++; continue; }
            }

            kept++;
        }

        Logger.Info($"[Mail] Claimed {claimsWithStateChange}, unconfirmed {claimsUnconfirmed}, deleted {deleted}, " +
                    "kept " + kept + ". Reward receipt is not independently verified.");
        // With nothing to claim or delete the mailbox is not worth reopening every half hour.
        if (claimsWithStateChange + deleted == 0) NextRunTime = DateTime.Now.AddHours(3);
        yield return Ui.Click(Mail + "/bg/closeButton");
    }
}

public class TavernTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.Tavern;

    protected override string NotificationPath => P.Notifications + "/BeerExchange";

    private const string Tavern = P.Menus + "/Tavern/helpCanvas";
    private const string Market = P.Popups + "/TavernMarket/bg";
    private const string Tokens = Tavern + "/counters/currencyInteraction (GameToken)/quantity";
    private const string Play = Tavern + "/bottomUI/playButton";
    private const string AutoPick = Tavern + "/bottomRightUI/autoPickToggle";
    private MelonPreferences_Entry<bool> _buyTokens;
    private MelonPreferences_Entry<bool> _playCards;
    // The beer price of one game token, read in the market. Until it is read once, the Tavern is opened as before.
    private readonly CurrencyWait _beerForToken = new();

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _buyTokens = c.CreateEntry("buy_tokens_with_beer", true, "Buy Tokens With Beer",
            "Trades beer for game tokens in the tavern market (never gems).");
        _playCards = c.CreateEntry("play_cards", true, "Play Cards",
            "Plays the tavern cards with your tokens, using the game's auto pick.");
    }

    /// <summary>
    ///     Issue #23: "it still opens tavern with not enough beer". Beer and game tokens are in the game's own data, so
    ///     with no token to play and less beer than one token costs, the visit is settled here without opening it.
    ///     The price is the one last read in the market; until then, and whenever anything is unreadable, it opens.
    /// </summary>
    internal override bool SkipWithoutScreen()
    {
        if (Ui.Visible(Tavern) || Ui.Visible(Market)) return false;
        if (!_buyTokens.Value && !_playCards.Value) return false;

        var beer = Firebot.Utilities.GameCurrencies.Balance(CurrencyCode.Beer);
        var tokens = Firebot.Utilities.GameCurrencies.Balance(CurrencyCode.GameToken);
        if (!double.IsFinite(beer) || !double.IsFinite(tokens)) return false;
        if (_playCards.Value && tokens >= 1) return false;
        if (_buyTokens.Value && !_beerForToken.StillShort(beer, "beer")) return false;

        NextRunTime = DateTime.Now.AddMinutes(30);
        BubbleQuietUntil = NextRunTime;
        Logger.Debug($"[Tavern] Not opened: {tokens} game tokens, beer {beer} of {_beerForToken.Need} for a token. " +
                     $"Next check {NextRunTime:HH:mm}.");
        return true;
    }

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddMinutes(60);
        yield return Ui.OpenTownBuilding("tavern");
        yield return Ui.Click(P.Popups + "/TavernSelection/bg/tavern", 2f);
        if (!Ui.Visible(Tavern))
        {
            yield return Ui.LeaveTavern();
            yield break;
        }

        if (_buyTokens.Value)
        {
            yield return Ui.Click(Tavern + "/actionButtons/shop", 1.5f);
            if (!Ui.Visible(Market)) yield return Ui.WaitFor(Market, 3f);
            if (!Ui.Visible(Market))
                Logger.Warning("[Tavern] The tavern market did not open; no beer was traded.");
            var boughtAny = 0;
            for (var i = 0; i < 20 && Ui.Visible(Market); i++)
            {
                var beer = Ui.NumberAt(Market + "/lower/counters/currencyInteraction (Beer)/quantity");
                var tokensBefore = Ui.NumberAt(Tokens);
                var cost = Ui.NumberAt(Market + "/items/gameTokenWithBeer/purchaseButtonOffer/currencyHolder/purchaseCost");
                if (cost <= 0 || beer < 0)
                {
                    // Silent before (issue #8): an unreadable price or balance now says so in the log.
                    Logger.Warning($"[Tavern] Beer trade skipped: beer {beer}, price {cost} could not both be read.");
                    break;
                }
                _beerForToken.Set(cost, "beer");
                if (beer < cost)
                {
                    if (boughtAny == 0) Logger.Info($"[Tavern] Not enough beer for a token: {beer} of {cost}.");
                    break;
                }
                var beerBefore = beer;
                var bought = false;
                var offer = Market + "/items/gameTokenWithBeer/purchaseButtonOffer";
                yield return Ui.ClickUntil(Ui.Find(offer),
                    () => Ui.NumberAt(Market + "/lower/counters/currencyInteraction (Beer)/quantity") < beerBefore ||
                          Ui.NumberAt(Tokens) > tokensBefore,
                    value => bought = value, "tavern token purchase", 1.5f);
                if (!bought)
                {
                    Logger.Warning("[Tavern] Token purchase made no observable currency change; stopping purchases.");
                    break;
                }
                boughtAny++;
                yield return Ui.CloseRewards();
            }

            if (boughtAny > 0) Logger.Info($"[Tavern] Traded beer for tokens {boughtAny} time(s).");

            yield return Ui.Click(Market + "/closeButton");
        }

        if (_playCards.Value)
        {
            if (Ui.Text(AutoPick + "/text").Equals("Manual", StringComparison.OrdinalIgnoreCase))
                yield return Ui.Click(AutoPick);

            var plays = 0;
            var rng = new System.Random();
            while (plays < 20 && Ui.NumberAt(Tokens) > 0)
            {
                // The deal and card flips take a few seconds; the play button comes back after them. Leaving as soon
                // as it was hidden is what ended the game after the first deal (issue #8).
                if (!Ui.Clickable(Play)) yield return Ui.WaitUntil(() => Ui.Clickable(Play), _ => { }, 10f);
                if (!Ui.Clickable(Play)) break;
                var tokensBefore = Ui.NumberAt(Tokens);
                yield return Ui.Click(Play, 2f);
                // In manual mode the game waits for a card to be picked.
                var cards = Ui.VisibleChildren(Tavern + "/cardHolder").Where(Ui.Clickable).ToList();
                if (cards.Count > 0) yield return Ui.Click(cards[rng.Next(cards.Count)], 3f, "tavern card");
                var spent = false;
                yield return Ui.WaitUntil(() =>
                {
                    var now = Ui.NumberAt(Tokens);
                    return now >= 0 && now < tokensBefore;
                }, value => spent = value, 8f);
                yield return Ui.CloseRewards();
                if (!spent)
                {
                    Logger.Warning($"[Tavern] A play did not reduce the token counter ({tokensBefore} -> " +
                                   $"{Ui.NumberAt(Tokens)}); stopping.");
                    break;
                }
                plays++;
            }

            if (plays > 0) Logger.Info($"[Tavern] Played {plays} card game(s).");
            else if (Ui.NumberAt(Tokens) <= 0) Logger.Info("[Tavern] No game tokens to play with.");

            if (plays == 20) NextRunTime = DateTime.Now.AddMinutes(2);
        }

        if (Ui.Visible(P.Menus + "/Tavern")) yield return Ui.Click(P.Menus + "/Tavern/closeButton");
        yield return Ui.LeaveTavern();
    }
}

public class ExoticMerchantTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.ExoticMerchant;

    private const string M = P.Menus + "/ExoticMerchant/submenus";
    private const string ExoticCoins = P.Menus + "/ExoticMerchant/counters/currencyInteraction (ExoticCoin)/quantity";
    private const string SellGrid = M + "/bg/sellItemsSubmenu/Scroll View/Viewport/Content/productGrid";
    private const string Upgrades = M + "/bg/upgradesSubmenu";
    private const string NextTree = M + "/bg/upgradesSubmenu/navigation/goForthTree";
    private const string GearGrid = M + "/bg/emblemMarketSubmenu/categories/gearCategory/scrollView/Viewport/Content/productGrid";
    private MelonPreferences_Entry<int> _sellMode;
    private MelonPreferences_Entry<bool> _buyUpgrades;
    private MelonPreferences_Entry<bool> _buyChests;
    private MelonPreferences_Entry<bool> _bestChestOnly;
    private MelonPreferences_Entry<string> _priority;

    // Issue #23: "still goes into merchant with nothing to sell and not enough exotic coins to buy anything". What
    // each part found it needs is kept, so the next visit waits until one of them can actually do something.
    private readonly CurrencyWait _coinsForUpgrade = new();
    private readonly Dictionary<CurrencyCode, CurrencyWait> _emblemsForChest = new()
    {
        [CurrencyCode.EmblemOfCourage] = new CurrencyWait(),
        [CurrencyCode.EmblemOfValor] = new CurrencyWait(),
        [CurrencyCode.EmblemOfBrotherhood] = new CurrencyWait()
    };
    private readonly HashSet<CurrencyCode> _lockedChests = new();
    private DateTime _soldNothingAt = DateTime.MinValue;
    private DateTime _lastVisit = DateTime.MinValue;
    private static readonly TimeSpan SellRecheck = TimeSpan.FromHours(6);
    private static readonly TimeSpan LongestWait = TimeSpan.FromHours(8);
    private string ChestSignature => _bestChestOnly.Value ? "best" : "all";

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _sellMode = c.CreateEntry("sell_mode", 2, "Sell Items",
            "0 = sell nothing, 1 = scrolls only, 2 = everything except gold items, 3 = everything.");
        _buyUpgrades = c.CreateEntry("buy_upgrades", true, "Buy Exotic Upgrades",
            "Spends exotic coins in priority order, filling an available tier before the next.");
        _priority = c.CreateEntry("priority", RecommendedOrders.ExoticMerchant,
            "Priority", "Exotic upgrades to fill in order. Level-locked upgrades are skipped until unlocked.");
        RecommendedOrders.Adopt(c, _priority);
        _buyChests = c.CreateEntry("buy_emblem_chests", true, "Buy Emblem Chests",
            "Spends emblems on chests, best chest first: gear chests with Emblems of Courage, jewel chests with " +
            "Emblems of Valor and celestial chests with Emblems of Brotherhood.");
        _bestChestOnly = c.CreateEntry("best_chest_only", false, "Best Chest Only",
            "Buy only the best chest of each kind and save emblems for it, instead of spending what is left on cheaper chests.");
    }

    /// <summary>
    ///     Exotic coins and all three emblems are in the game's own data. The merchant is opened only when one part has
    ///     something to do: selling (rechecked every 6 hours after a visit that found nothing to sell), an upgrade the
    ///     coins now cover, or a chest the emblems now cover. Anything unknown or unreadable opens it, and it is never
    ///     left closed for more than 8 hours.
    /// </summary>
    internal override bool SkipWithoutScreen()
    {
        if (Ui.Visible(M) || DateTime.Now - _lastVisit > LongestWait) return false;
        if (!_buyUpgrades.Value && !_buyChests.Value && _sellMode.Value <= 0) return false;

        var waiting = new List<string>();
        if (_sellMode.Value > 0)
        {
            if (DateTime.Now - _soldNothingAt > SellRecheck) return false;
            waiting.Add("nothing to sell last visit");
        }
        if (_buyUpgrades.Value)
        {
            var coins = Firebot.Utilities.GameCurrencies.Balance(CurrencyCode.ExoticCoin);
            if (!_coinsForUpgrade.StillShort(coins, _priority.Value)) return false;
            waiting.Add($"exotic coins {coins} of {_coinsForUpgrade.Need}");
        }
        if (_buyChests.Value)
        {
            foreach (var (emblem, wait) in _emblemsForChest)
            {
                if (_lockedChests.Contains(emblem)) continue;
                var have = Firebot.Utilities.GameCurrencies.Balance(emblem);
                if (!wait.StillShort(have, ChestSignature)) return false;
                waiting.Add($"{emblem} {have} of {wait.Need}");
            }
        }

        NextRunTime = DateTime.Now.AddMinutes(30);
        BubbleQuietUntil = NextRunTime;
        Logger.Debug($"[Exotic Merchant] Not opened: {string.Join(", ", waiting)}. Next check {NextRunTime:HH:mm}.");
        return true;
    }

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(2);
        _lastVisit = DateTime.Now;
        yield return Ui.OpenTownBuilding("exoticMerchant");
        if (!Ui.Visible(M))
        {
            if (Ui.Visible(P.Town)) yield return Ui.Click(P.Town + "/closeButton");
            yield break;
        }

        var clicks = 0;
        if (_sellMode.Value > 0)
        {
            yield return Ui.Click(M + "/submenuButtons/sellItems", 1.5f);
            foreach (var item in Ui.VisibleChildren(SellGrid).ToList())
            {
                var name = Ui.Text(item.Find("itemName"));
                if (!ShouldSell(name)) continue;
                var button = item.Find("sellButton");
                while (clicks < 60 && Ui.Clickable(button) && Ui.NumberOf(item.Find("itemBg/quantity")) > 0)
                {
                    var quantityBefore = Ui.NumberOf(item.Find("itemBg/quantity"));
                    var coinsBefore = Ui.NumberAt(ExoticCoins);
                    var sold = false;
                    yield return Ui.ClickUntil(button,
                        () => PurchaseObservation.Decreased(quantityBefore, Ui.NumberOf(item.Find("itemBg/quantity"))) ||
                              PurchaseObservation.Increased(coinsBefore, Ui.NumberAt(ExoticCoins)),
                        value => sold = value, $"sell {name}", 0.6f);
                    if (!sold)
                    {
                        Logger.Warning($"[Exotic Merchant] Stopping sales for {name}: quantity or coin change was not confirmed.");
                        break;
                    }
                    clicks++;
                }
            }
            _soldNothingAt = clicks == 0 ? DateTime.Now : DateTime.MinValue;
        }

        if (_buyUpgrades.Value)
        {
            var retry = false;
            yield return BuyRankedUpgrades(() => retry = true);
            if (retry) NextRunTime = DateTime.Now.AddMinutes(2);
        }

        if (_buyChests.Value) yield return BuyAllChests();

        if (clicks >= 60) NextRunTime = DateTime.Now.AddMinutes(3);
        if (Ui.Visible(P.Menus + "/ExoticMerchant"))
            yield return Ui.Click(P.Menus + "/ExoticMerchant/closeButton");
        if (Ui.Visible(P.Town))
            yield return Ui.Click(P.Town + "/closeButton");
    }

    private sealed class ChestCategory
    {
        public string Label;
        public CurrencyCode Emblem;
        public Transform Button;
        public bool Locked;
        public Func<List<(Transform buy, Transform cost)>> Chests;
    }

    private static List<(Transform buy, Transform cost)> Shown<T>(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<T> items,
        Func<T, Transform> buy, Func<T, Transform> cost) where T : Component
    {
        var result = new List<(Transform, Transform)>();
        if (items == null) return result;
        foreach (var item in items)
            if (item != null && item.gameObject.activeInHierarchy) result.Add((buy(item), cost(item)));
        return result;
    }

    /// <summary>
    ///     Gear chests with Emblems of Courage, jewel chests with Emblems of Valor and celestial chests with Emblems of
    ///     Brotherhood (issue #23: "it only buys the Gear chests"). Best chest first in each; with Best Chest Only, the
    ///     best chest alone. The cheapest chest still wanted in each category is remembered for the quick check.
    /// </summary>
    private IEnumerator BuyAllChests()
    {
        yield return Ui.Click(M + "/submenuButtons/emblemMarket", 1.5f);
        var market = Ui.Find(P.Menus + "/ExoticMerchant")?.GetComponent<ExoticMerchantViewController>()
            ?.exoticEmblemMarketSubmenuViewController;
        var categories = new List<ChestCategory>();
        if (market == null)
        {
            Logger.Warning("[Exotic Merchant] The emblem market's data is unavailable; only gear chests are checked.");
            categories.Add(new ChestCategory
            {
                Label = "gear", Emblem = CurrencyCode.EmblemOfCourage,
                Button = Ui.Find(M + "/bg/emblemMarketSubmenu/categoryButtons/gear"),
                Chests = () => Enumerable.Range(0, 4)
                    .Select(i => GearGrid + $"/exoticMerchantEmblemGearChest ({i})")
                    .Where(Ui.Visible)
                    .Select(path => (Ui.Find(path + "/purchaseButton"), (Transform)null)).ToList()
            });
        }
        else
        {
            categories.Add(new ChestCategory
            {
                Label = "gear", Emblem = CurrencyCode.EmblemOfCourage, Button = market.categoryGearButton?.transform,
                Chests = () => Shown(market.gearChestInteractions, c => c.purchaseButton?.transform,
                    c => c.purchaseCostText?.transform)
            });
            categories.Add(new ChestCategory
            {
                Label = "jewel", Emblem = CurrencyCode.EmblemOfValor, Button = market.categoryJewelsButton?.transform,
                Chests = () => Shown(market.jewelChestInteractions, c => c.purchaseButton?.transform,
                    c => c.purchaseCostText?.transform)
            });
            categories.Add(new ChestCategory
            {
                Label = "celestial", Emblem = CurrencyCode.EmblemOfBrotherhood,
                Button = market.categoryCelestialsButton?.transform,
                Locked = market.categoryCelestialsButtonLock != null && market.categoryCelestialsButtonLock.activeInHierarchy,
                Chests = () => Shown(market.celestialChestInteractions, c => c.purchaseButton?.transform,
                    c => c.purchaseCostText?.transform)
            });
        }

        _lockedChests.Clear();
        foreach (var category in categories)
        {
            // A selected tab may not count as clickable, so only a lock or a hidden button means locked.
            if (category.Locked || category.Button == null || !category.Button.gameObject.activeInHierarchy)
            {
                _lockedChests.Add(category.Emblem);
                continue;
            }
            yield return Ui.Click(category.Button, 1.2f, $"{category.Label} chests");

            var chests = category.Chests();
            if (chests.Count == 0)
            {
                _lockedChests.Add(category.Emblem);
                continue;
            }
            // The best chest is the last one shown (issue #23: "buy only best chests").
            var lowest = _bestChestOnly.Value ? chests.Count - 1 : 0;
            var stalled = false;
            for (var i = chests.Count - 1; i >= lowest && !stalled; i--)
            {
                var buy = chests[i].buy;
                for (var n = 0; n < 5 && Ui.Clickable(buy); n++)
                {
                    var rewardWasVisible = Ui.Visible(P.RewardsClose);
                    var emblemsBefore = Firebot.Utilities.GameCurrencies.Balance(category.Emblem);
                    var purchased = false;
                    yield return Ui.ClickUntil(buy,
                        () => !Ui.Clickable(buy) || (!rewardWasVisible && Ui.Visible(P.RewardsClose)) ||
                              PurchaseObservation.Decreased(emblemsBefore,
                                  Firebot.Utilities.GameCurrencies.Balance(category.Emblem)),
                        value => purchased = value, $"emblem {category.Label} chest", 1.5f);
                    if (!purchased)
                    {
                        Logger.Warning($"[Exotic Merchant] {category.Label} chest purchase made no visible state change; " +
                                       "stopping chest purchases.");
                        stalled = true;
                        break;
                    }
                    yield return Ui.CloseRewards();
                }
            }
            if (stalled) yield break;

            // The cheapest chest still wanted: what the emblems must reach before this category is worth a visit.
            var costs = chests.Skip(lowest).Select(c => Ui.NumberOf(c.cost)).ToList();
            var wait = _emblemsForChest[category.Emblem];
            if (costs.Count > 0 && costs.All(c => double.IsFinite(c) && c > 0)) wait.Set(costs.Min(), ChestSignature);
            else wait.Clear();
        }
    }

    private static List<ExoticUpgradesInteraction> VisibleUpgrades()
    {
        var result = new List<ExoticUpgradesInteraction>();
        var panel = Ui.Find(Upgrades);
        if (panel == null || !panel.gameObject.activeInHierarchy) return result;
        foreach (var item in panel.GetComponentsInChildren<ExoticUpgradesInteraction>(true))
            if (item != null && item.gameObject.activeInHierarchy) result.Add(item);
        return result;
    }

    private static bool IsMaxed(ExoticUpgradesInteraction item)
        => item != null && item.upgrade != null &&
           ((ExoticUpgrade.levelCap > 0 && item.upgrade.level >= ExoticUpgrade.levelCap) ||
            (item.maxLevelObj != null && item.maxLevelObj.activeInHierarchy));

    private IEnumerator BuyRankedUpgrades(Action retrySoon)
    {
        var coins = Ui.NumberAt(ExoticCoins);
        if (coins < 0)
        {
            Logger.Warning("[Exotic Merchant] Exotic coin count is unreadable; upgrades were left untouched.");
            yield break;
        }
        if (coins == 0)
        {
            Logger.Info("[Exotic Merchant] Skipping upgrades: no exotic coins available.");
            yield break;
        }

        yield return Ui.Click(M + "/submenuButtons/upgrades", 1.5f);
        yield return Ui.WaitFor(Upgrades);
        _coinsForUpgrade.Clear();
        var order = (_priority.Value ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        var purchases = 0;
        for (var tree = 0; tree < 8; tree++)
        {
            var items = VisibleUpgrades();
            if (items.Count == 0 || items.Any(item => item.upgrade == null))
            {
                Logger.Warning("[Exotic Merchant] Upgrade data is unavailable; lower tiers were left untouched.");
                yield break;
            }

            var treeId = items[0].upgrade.exoticTree;
            if (items.Any(item => item.upgrade.exoticTree != treeId))
            {
                Logger.Warning("[Exotic Merchant] Upgrade tree changed while reading it; no purchase attempted.");
                yield break;
            }

            var ranked = new List<(ExoticUpgradesInteraction item, string name, int code)>();
            foreach (var item in items)
            {
                var name = Ui.Text(item.nameText != null ? item.nameText.transform : null);
                if (string.IsNullOrWhiteSpace(name)) name = item.upgrade.name;
                if (string.IsNullOrWhiteSpace(name))
                {
                    Logger.Warning("[Exotic Merchant] An upgrade name is unreadable; lower tiers were left untouched.");
                    yield break;
                }
                ranked.Add((item, name, item.upgrade.upgradeCode));
            }

            foreach (var entry in ranked.OrderBy(item => ExoticUpgradePolicy.Rank(order, item.name)))
            {
                while (true)
                {
                    var item = entry.item;
                    var upgrade = item.upgrade;
                    if (upgrade == null || upgrade.exoticTree != treeId || upgrade.upgradeCode != entry.code)
                    {
                        Logger.Warning($"[Exotic Merchant] {entry.name}: the upgrade changed; lower tiers were left untouched.");
                        retrySoon();
                        yield break;
                    }

                    var maxed = IsMaxed(item);
                    if (!maxed && (ExoticUpgrade.levelCap <= 0 || upgrade.level < 0))
                    {
                        Logger.Warning($"[Exotic Merchant] {entry.name}: upgrade level is invalid; lower tiers were left untouched.");
                        yield break;
                    }
                    var locked = item.reachLevelTextObj != null && item.reachLevelTextObj.activeInHierarchy;
                    var button = item.upgradeButton != null ? item.upgradeButton.transform : null;
                    var hasButton = button != null && button.gameObject.activeInHierarchy;
                    var cost = Ui.NumberOf(item.levelUpCostText != null ? item.levelUpCostText.transform : null);
                    var balance = Ui.NumberAt(ExoticCoins);
                    var action = ExoticUpgradePolicy.Decide(maxed, locked, hasButton, Ui.Clickable(button),
                        purchases >= 90, cost, balance);
                    if (action == ExoticUpgradeAction.Advance) break;
                    if (action != ExoticUpgradeAction.Buy)
                    {
                        if (action == ExoticUpgradeAction.RetrySoon) retrySoon();
                        else if (double.IsFinite(cost) && cost > 0 && double.IsFinite(balance) && balance < cost)
                            _coinsForUpgrade.Set(cost, _priority.Value);
                        Logger.Info($"[Exotic Merchant] Holding at {entry.name}: cost {cost}, coins {balance}; lower tiers stay untouched.");
                        yield break;
                    }

                    var levelBefore = upgrade.level;
                    var confirmed = false;
                    yield return Ui.ClickUntil(button,
                        () => (item.upgrade != null && item.upgrade.exoticTree == treeId &&
                               item.upgrade.upgradeCode == entry.code && item.upgrade.level > levelBefore) ||
                              PurchaseObservation.Decreased(balance, Ui.NumberAt(ExoticCoins)) ||
                              PurchaseObservation.ChangedPrice(cost,
                                  Ui.NumberOf(item.levelUpCostText != null ? item.levelUpCostText.transform : null)),
                        value => confirmed = value, entry.name, 0.8f);
                    if (!confirmed || Ui.MissingCurrency)
                    {
                        Logger.Warning($"[Exotic Merchant] Stopping at {entry.name}: purchase was not confirmed.");
                        yield break;
                    }
                    purchases++;
                }
            }

            if (items.Any(item => item.upgrade == null || item.upgrade.exoticTree != treeId || !IsMaxed(item)))
                yield break;
            if (!Ui.Clickable(NextTree)) yield break;

            var advanced = false;
            yield return Ui.ClickUntil(Ui.Find(NextTree),
                () =>
                {
                    var next = VisibleUpgrades();
                    return next.Count > 0 && next[0].upgrade != null && next[0].upgrade.exoticTree != treeId;
                },
                value => advanced = value, "next exotic tree", 1.2f);
            if (!advanced)
            {
                if (Ui.Visible(P.Popups + "/GenericMessage/bg"))
                    yield return Ui.Click(P.Popups + "/GenericMessage/bg/closeButton");
                yield break;
            }
            if (tree == 7) retrySoon();
        }
    }

    private bool ShouldSell(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        var isScroll = name.IndexOf("scroll", StringComparison.OrdinalIgnoreCase) >= 0;
        var isGold = name.IndexOf("gold", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("midas", StringComparison.OrdinalIgnoreCase) >= 0;
        return _sellMode.Value switch
        {
            1 => isScroll,
            2 => !isGold,
            3 => true,
            _ => false
        };
    }
}

public class ArcaneCrystalTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.Guilds;

    protected override string NotificationPath => P.Notifications + "/ArcaneCrystal";

    private const string C = P.Menus + "/ArcaneCrystal";
    private MelonPreferences_Entry<int> _keep;

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _keep = c.CreateEntry("keep_pickaxes", 0, "Pickaxes To Keep",
            "Hits the guild crystal with pickaxes, leaving this many unspent.");
    }

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(1);
        yield return Ui.OpenGuildBuilding("arcaneCrystal");
        var hits = 0;
        while (hits < 80 && Ui.NumberAt(C + "/counters/currencyInteraction (Pickaxe)/quantity") > _keep.Value &&
               Ui.Clickable(C + "/crystalParent/hitButton"))
        {
            var pickaxesBefore = Ui.NumberAt(C + "/counters/currencyInteraction (Pickaxe)/quantity");
            var hit = false;
            yield return Ui.ClickUntil(Ui.Find(C + "/crystalParent/hitButton"),
                () => Ui.NumberAt(C + "/counters/currencyInteraction (Pickaxe)/quantity") < pickaxesBefore,
                value => hit = value, "arcane crystal hit", 1f);
            if (!hit)
            {
                Logger.Warning("[Arcane Crystal] Hit did not consume a pickaxe; stopping.");
                break;
            }
            yield return Ui.CloseRewards();
            hits++;
        }

        if (hits >= 80) NextRunTime = DateTime.Now.AddMinutes(2);
        yield return Ui.Click(C + "/closeButton");
    }
}

public class WarMachineUpgradeTask : BotTask
{
    protected override string NotificationPath => P.Notifications + "/Warmachines";
    protected override bool UseScheduledTime => true;

    private const string W = P.Menus + "/WarMachines";
    private const string Grid = W + "/warMachinesScrollView/Viewport/grid";
    private const string Name = W + "/bg/warMachinePreview/standardLevelProgress/bg/name";
    private const string Level = W + "/bg/warMachinePreview/standardLevelProgress/levelBg/level";
    private const string Tokens = W + "/counters/currencyInteraction (ExpeditionToken)/quantity";
    private const string Workshop = W + "/submenus/bg/workshopSubmenu";
    private const string Blueprints = W + "/submenus/bg/blueprintUpgradesSubmenu/upgrades";
    private MelonPreferences_Entry<string> _machine;
    private MelonPreferences_Entry<bool> _levels;
    private MelonPreferences_Entry<string> _blueprints;
    private MelonPreferences_Entry<string> _blueprintPriority;

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _machine = c.CreateEntry("war_machine", "squad", "War Machines",
            "Which war machines to upgrade. \"Active squad\" means whatever machines are in the squad you use right " +
            "now, so it follows your squad when it changes. Squad machines go first, then the others.");
        // Older versions stored one machine by name ("Cloudfist"); the panel now stores the game's machine numbers.
        var old = _machine.Value ?? "";
        if (old.Length > 0 && old.Split(',').Any(x => x.Trim().Length > 0 && x.Trim() != "squad" && !x.Trim().All(char.IsDigit)))
        {
            string[] names = { "goliath", "fortress", "thunderclap", "firecracker", "aegis", "judgement", "curator", "sentinel",
                "harvester", "talos", "earthshatter", "cloudfist", "hunter" };
            var converted = old.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).Select(x =>
            {
                var n = Norm(x) == "earthshatterer" ? "earthshatter" : Norm(x);
                var i = Array.IndexOf(names, n);
                return i >= 0 ? i.ToString() : x;
            });
            _machine.Value = string.Join(",", converted);
        }
        _levels = c.CreateEntry("upgrade_levels", true, "Upgrade Levels",
            "Levels them up in the workshop with expedition tokens and components.");
        _blueprints = c.CreateEntry("blueprints", "damage", "Blueprints",
            "Blueprint upgrades: none, damage, health, armor, or all.");
        _blueprintPriority = c.CreateEntry("blueprint_priority", "damage,health,armor", "Blueprint Priority",
            "When Blueprints is set to all, fill the selected blueprint types in this order.");
    }

    /// <summary>The machines to work on, as the game's machine numbers, in the order chosen.</summary>
    private List<int> Targets()
    {
        var owned = new Dictionary<int, WarMachine>();
        var list = Il2Cpp.GameInitialize.HandlerLoader?.warMachineHandler?.warMachineData?.warMachineList;
        for (var i = 0; list != null && i < list.Count; i++)
            if (list[i] != null) owned[(int)list[i].machineCode] = list[i];

        var result = new List<int>();
        foreach (var raw in (_machine.Value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var pick = raw.Trim();
            if (pick.Equals("squad", StringComparison.OrdinalIgnoreCase))
            {
                var squad = Il2Cpp.GameInitialize.HandlerLoader?.warMachineHandler?.warMachineData?.formationList;
                for (var i = 0; squad != null && i < squad.Count; i++)
                    foreach (var kv in owned)
                        if (squad[i] != null && (kv.Value.code == squad[i].code || kv.Value.machineCode.ToString() == squad[i].code) &&
                            !result.Contains(kv.Key))
                            result.Add(kv.Key);
                continue;
            }
            // Older settings stored names; numbers and names both work.
            foreach (var kv in owned)
                if ((pick == kv.Key.ToString() || Norm(pick) == Norm(kv.Value.machineCode.ToString()) ||
                     (Norm(pick) == "earthshatterer" && kv.Value.machineCode.ToString() == "Earthshatter")) && !result.Contains(kv.Key))
                    result.Add(kv.Key);
        }
        return result;
    }

    private static string Norm(string s) => new string((s ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(1);
        TokenNeed.Clear();
        var targets = Targets();
        if (targets.Count == 0)
        {
            Logger.Info("[War Machine] No war machine picked (or none of the picked ones is unlocked yet).");
            yield break;
        }

        yield return Ui.OpenTownBuilding("engineer");
        yield return Ui.Click(P.Popups + "/GarageSelection/bg/garage", 2f);
        if (!Ui.Visible(W)) yield break;

        // The currency counters only exist on a machine's own screen, not on the garage list, so nothing is
        // read here: each machine is opened and judged on its own screen.
        _spent = 0;
        foreach (var number in targets)
        {
            var square = FindSquare(number);
            if (square == null)
            {
                Logger.Warning($"[War Machine] Machine {number} is not in the garage list; lower tiers were left untouched.");
                NextRunTime = DateTime.Now.AddMinutes(2);
                BubbleQuietUntil = NextRunTime;
                break;
            }
            var selected = false;
            yield return Ui.ClickUntil(square,
                () => square.Find("highlighted") != null &&
                      square.Find("highlighted").gameObject.activeInHierarchy &&
                      !string.IsNullOrWhiteSpace(Ui.Text(Name)),
                value => selected = value, $"select machine {number}", 1f);
            if (!selected)
            {
                Logger.Warning($"[War Machine] Selection of machine {number} was not confirmed; lower tiers were left untouched.");
                NextRunTime = DateTime.Now.AddMinutes(2);
                BubbleQuietUntil = NextRunTime;
                break;
            }
            var action = PriorityTierAction.Advance;
            yield return UpgradeSelected(value => action = value);
            if (action == PriorityTierAction.Advance) continue;
            NextRunTime = DateTime.Now.AddMinutes(action == PriorityTierAction.RetrySoon ? 2 : 60);
            BubbleQuietUntil = NextRunTime;
            Logger.Info($"[War Machine] Holding at machine {number}; lower tiers stay untouched.");
            break;
        }

        if (_spent == 0)
        {
            Logger.Info("[War Machine] Opened the machine screens but nothing was affordable; bubble left alone for 1 hour.");
            BubbleQuietUntil = DateTime.Now.AddHours(1);
        }

        yield return Ui.Click(W + "/closeButton");
    }

    private int _spent;

    /// <summary>The garage tile of a machine, found by the machine it holds rather than its label.</summary>
    private static Transform FindSquare(int number)
    {
        foreach (var t in Ui.VisibleChildren(Grid).Where(s => s.name.StartsWith("warMachineSquare")).ToList())
        {
            var sq = t.GetComponent<WarMachineInteractionSquare>();
            if (sq?.warMachine != null && (int)sq.warMachine.machineCode == number) return t;
        }
        return null;
    }

    private IEnumerator UpgradeSelected(Action<PriorityTierAction> result)
    {
        var name = Ui.Text(Name);
        var levelOutcome = PriorityTierAction.Advance;
        if (_levels.Value)
        {
            yield return Ui.Click(W + "/submenus/submenuButtons/workshop", 1.2f);
            var ups = 0;
            if (!Ui.Visible(Workshop))
            {
                Logger.Warning($"[War Machine] {name}: workshop did not open.");
                levelOutcome = PriorityTierAction.Wait;
            }
            else
                for (var i = 0; i < 20; i++)
                {
                    var button = Workshop + "/upgradeButton";
                    if (!Ui.Visible(button)) break;
                    var tokens = Ui.NumberAt(Tokens);
                    var cost = Ui.NumberAt(button + "/costText");
                    var componentsOk = Enumerable.Range(0, 3).All(n =>
                    {
                        var v = Ui.Text(Workshop + $"/wmComponentProgress ({n})/value");
                        if (string.IsNullOrEmpty(v)) return true;
                        var parts = v.Split('/');
                        if (parts.Length != 2) return false;
                        var have = Ui.Parse(parts[0]);
                        var required = Ui.Parse(parts[1]);
                        return have >= 0 && required >= 0 && have >= required;
                    });
                    if (cost <= 0 || tokens < 0 || tokens < cost || !componentsOk || !Ui.Clickable(button))
                    {
                        // Parts are in but tokens are short: ask the personal tree to leave this many alone.
                        if (componentsOk && cost > 0 && tokens >= 0 && tokens < cost) TokenNeed.Request(cost);
                        levelOutcome = PriorityTierAction.Wait;
                        break;
                    }
                    var levelBefore = Ui.Text(Level);
                    var tokensBefore = tokens;
                    var changed = false;
                    yield return Ui.ClickUntil(Ui.Find(button),
                        () => PurchaseObservation.LevelIncreased(levelBefore, Ui.Text(Level)) ||
                              PurchaseObservation.Decreased(tokensBefore, Ui.NumberAt(Tokens)),
                        value => changed = value, $"{name} level upgrade", 1.5f);
                    if (!changed)
                    {
                        Logger.Warning($"[War Machine] {name}: stopping level upgrades after no verified level or token change.");
                        levelOutcome = PriorityTierAction.Wait;
                        break;
                    }

                    ups++;
                }
            _spent += ups;
            if (ups > 0) Logger.Info($"[War Machine] {name}: +{ups} level(s).");
            if (ups == 20 && Ui.Visible(Workshop + "/upgradeButton"))
            {
                var cost = Ui.NumberAt(Workshop + "/upgradeButton/costText");
                var tokens = Ui.NumberAt(Tokens);
                levelOutcome = cost > 0 && tokens >= cost && Ui.Clickable(Workshop + "/upgradeButton")
                    ? PriorityTierAction.RetrySoon : PriorityTierAction.Wait;
            }
        }

        if (!WarMachineBlueprintPolicy.TryGetSlots(_blueprints.Value, _blueprintPriority.Value, out var slots))
        {
            Logger.Warning($"[War Machine] {name}: blueprint selection or priority is invalid.");
            result(WarMachineBlueprintPolicy.Combine(levelOutcome, PriorityTierAction.Wait));
            yield break;
        }
        if (slots.Length == 0) { result(levelOutcome); yield break; }

        yield return Ui.Click(W + "/submenus/submenuButtons/blueprintUpgrades", 1.2f);
        if (!Ui.Visible(W + "/submenus/bg/blueprintUpgradesSubmenu"))
        {
            Logger.Warning($"[War Machine] {name}: blueprint upgrades did not open.");
            result(WarMachineBlueprintPolicy.Combine(levelOutcome, PriorityTierAction.Wait));
            yield break;
        }
        var blueprintCurrency = Ui.VisibleChildren(W + "/counters")
            .FirstOrDefault(t => t.name.IndexOf("Blueprint", StringComparison.OrdinalIgnoreCase) >= 0);
        if (blueprintCurrency == null || Ui.NumberOf(blueprintCurrency.Find("quantity")) < 0)
        {
            Logger.Warning($"[War Machine] {name}: blueprint count is unreadable.");
            result(WarMachineBlueprintPolicy.Combine(levelOutcome, PriorityTierAction.Wait));
            yield break;
        }

        var blueprintOutcome = PriorityTierAction.Advance;
        var bought = 0;
        foreach (var s in slots)
        {
            var button = Blueprints + $"/wmBlueprintUpgrade ({s})/upgradeButton";
            var level = Blueprints + $"/wmBlueprintUpgrade ({s})/level";
            var purchases = 0;
            for (; purchases < 20; purchases++)
            {
                if (!Ui.Visible(button)) break;
                var have = Ui.NumberOf(blueprintCurrency.Find("quantity"));
                var cost = Ui.NumberAt(button + "/costText");
                if (cost <= 0 || have < 0 || have < cost || !Ui.Clickable(button))
                {
                    blueprintOutcome = PriorityTierAction.Wait;
                    break;
                }
                var before = have;
                var levelBefore = Ui.Text(level);
                var changed = false;
                yield return Ui.ClickUntil(Ui.Find(button),
                    () => PurchaseObservation.Decreased(before, Ui.NumberOf(blueprintCurrency.Find("quantity"))) ||
                          PurchaseObservation.LevelIncreased(levelBefore, Ui.Text(level)),
                    value => changed = value, $"{name} blueprint {s}", 1.2f);
                if (!changed)
                {
                    Logger.Warning($"[War Machine] {name}: stopping blueprint upgrades after no verified currency change.");
                    blueprintOutcome = PriorityTierAction.Wait;
                    break;
                }

                bought++;
            }
            if (purchases == 20 && Ui.Visible(button))
            {
                var have = Ui.NumberOf(blueprintCurrency.Find("quantity"));
                var cost = Ui.NumberAt(button + "/costText");
                blueprintOutcome = cost > 0 && have >= cost && Ui.Clickable(button)
                    ? PriorityTierAction.RetrySoon : PriorityTierAction.Wait;
            }
            if (blueprintOutcome != PriorityTierAction.Advance) break;
        }
        _spent += bought;
        if (bought > 0) Logger.Info($"[War Machine] {name}: {bought} blueprint upgrade(s).");
        result(WarMachineBlueprintPolicy.Combine(levelOutcome, blueprintOutcome));
    }
}

public class EventChallengesTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.EventManager;

    private const string List = P.Events + "/EventManager/bg/verticalLayout/Scroll View/Viewport/Content/activeEvents";
    private const string Mini = P.Events + "/MiniEvents/bg";
    private static readonly string[] ClaimNames = { "claimbutton", "claimallbutton", "claimbtn", "collectbutton" };

    /// <summary>The event screen that appeared after an event was clicked, as a path, or null.</summary>
    private static string OpenedEventScreen(HashSet<string> before)
    {
        var opened = Ui.VisibleChildren(P.Events)
            .FirstOrDefault(t => !before.Contains(t.name) && t.name != "EventManager");
        if (opened != null) return P.Events + "/" + opened.name;
        var menu = Ui.VisibleChildren(P.Menus).FirstOrDefault(t => t.name.ToLowerInvariant().Contains("event"));
        return menu != null ? P.Menus + "/" + menu.name : null;
    }

    /// <summary>A free claim control on the screen: named as a claim, clickable, and showing no price.</summary>
    private static Transform FindClaim(string screen, HashSet<Transform> tried)
    {
        var root = Ui.Find(screen);
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(false))
        {
            if (t == null || tried.Contains(t)) continue;
            if (Array.IndexOf(ClaimNames, t.name.ToLowerInvariant()) < 0) continue;
            if (Ui.Clickable(t) && !Ui.HasPriceMarker(t, true)) return t;
        }

        return null;
    }

    /// <summary>Claims every free reward on the screen's current tab, then on each of its other tabs.</summary>
    private static IEnumerator ClaimEverywhere(string screen, Action<int, int> counted)
    {
        var ok = 0;
        var bad = 0;
        var tabs = new List<string> { null };
        var tabRoot = Ui.FindVisibleDescendant(screen, "submenuButtons");
        if (tabRoot != null) tabs.AddRange(Ui.VisibleChildren(tabRoot).Select(t => tabRoot + "/" + t.name));

        foreach (var tab in tabs)
        {
            if (!Ui.Visible(screen)) break;
            if (tab != null)
            {
                var button = Ui.Clickable(tab) ? tab : Ui.FindVisibleDescendant(tab, "button");
                if (button == null || !Ui.Clickable(button)) continue;
                yield return Ui.Click(button, 1.2f);
            }

            var tried = new HashSet<Transform>();
            for (var guard = 0; guard < 30; guard++)
            {
                var claim = FindClaim(screen, tried);
                if (claim == null) break;
                tried.Add(claim);
                var rewardWasVisible = Ui.Visible(P.RewardsClose);
                var changed = false;
                yield return Ui.ClickUntil(claim,
                    () => !Ui.Clickable(claim) || (!rewardWasVisible && Ui.Visible(P.RewardsClose)),
                    value => changed = value, "event reward", 1.5f);
                if (changed) ok++;
                else bad++;
                yield return Ui.CloseRewards();
            }
        }

        counted(ok, bad);
    }

    private static IEnumerator CloseEventScreen(string screen)
    {
        foreach (var close in new[] { screen + "/closeButton", screen + "/bg/closeButton" })
            if (Ui.Clickable(close))
            {
                yield return Ui.Click(close, 1.5f);
                yield break;
            }
    }

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(2);
        yield return Ui.Click(P.EventsButton, 2f);
        var count = Ui.VisibleChildren(List).Count(t => t.name.StartsWith("eventInteraction"));
        var confirmed = 0;
        var unconfirmed = 0;
        for (var i = 0; i < count; i++)
        {
            if (!Ui.Visible(List))
            {
                yield return Ui.Click(P.EventsButton, 2f);
            }

            var entry = Ui.VisibleChildren(List).Where(t => t.name.StartsWith("eventInteraction")).Skip(i).FirstOrDefault();
            if (entry == null) break;
            var before = Ui.VisibleChildren(P.Events).Select(t => t.name).ToHashSet();
            yield return Ui.Click(entry, 2f);

            // Mini events keep their rewards on the challenges tab. Other events (Decorated Heroes, the New Player
            // event: issue #8) open their own screen with their own tabs, so every tab of whatever opened is
            // checked for free claim buttons.
            var screen = Ui.Visible(Mini) ? Mini : OpenedEventScreen(before);
            if (screen == null)
            {
                Logger.Info($"[Events] '{entry.name}' opened no screen the bot recognises; skipped.");
                continue;
            }

            if (screen == Mini) yield return Ui.Click(Mini + "/submenuButtons/challenges", 1.5f);
            yield return ClaimEverywhere(screen, (ok, bad) => { confirmed += ok; unconfirmed += bad; });
            yield return CloseEventScreen(screen);
        }

        if (Ui.Visible(P.Events + "/EventManager/bg/closeButton"))
            yield return Ui.Click(P.Events + "/EventManager/bg/closeButton");
        Logger.Info($"[Events] Claim controls changed for {confirmed} reward(s); " +
                    $"{unconfirmed} claim(s) unconfirmed. Reward receipt is not independently verified.");
    }
}

public class LiberationMissionsTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.Liberation;

    private const string Map = P.Menus + "/WorldMap";
    private const string Campaign = Map + "/submenus/warfrontCampaignSubmenu";
    private const string Difficulty = Campaign + "/difficultySelector";
    private const string List = P.Popups + "/WFLiberationMissions";
    private const string Grid = List + "/bg/missionsScrollView/Viewport/missionGrid";
    private const string DailyMissions = P.Popups + "/WFDailyMissions";
    private const string ResetTimer = DailyMissions + "/bg/timeLeftMain/timeLeftText";
    private const string LockedMessage = P.Popups + "/GenericMessage";
    private MelonPreferences_Entry<string> _difficulty;

    public override int MinimumLevel => LevelRequirements.WarfrontCampaign;

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _difficulty = c.CreateEntry("difficulty", "both", "Difficulty",
            "Run Easy (1 star), Normal (2 stars), or both, in that order.");
    }

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(4);
        yield return Ui.OpenFromSideBar(P.MapButton, Map, 2f);
        yield return Ui.Click(Map + "/submenuButtons/warfrontCampaignButton", 2f);
        if (!Ui.Visible(Difficulty))
        {
            Logger.Warning("[Liberation] Campaign difficulty selector did not open.");
            yield break;
        }

        // The campaign may be on any difficulty (a player on 3 stars was never served before: the task stopped at once).
        var originalStars = VisibleDifficultyStars();
        if (!LiberationDifficultyPolicy.TryResolveTargets(_difficulty?.Value, originalStars, out var targets))
        {
            Logger.Warning(originalStars is >= 1 and <= LiberationDifficultyPolicy.MaxStars
                ? "[Liberation] Unknown difficulty setting; choose Easy, Normal, Both, Current or All."
                : $"[Liberation] Could not read the current star difficulty ({originalStars}); stopped safely.");
            if (Ui.Visible(Map)) yield return Ui.Click(Map + "/closeButton");
            yield break;
        }

        var runAll = string.Equals(_difficulty?.Value?.Trim(), "all", StringComparison.OrdinalIgnoreCase);
        var started = Time.unscaledTime;
        var lost = false;
        var battleUnresolved = false;
        var allCleared = true;
        var reset = DateTime.MinValue;
        foreach (var targetStars in targets)
        {
            if (Time.unscaledTime - started >= 110f)
            {
                NextRunTime = LiberationSchedulePolicy.GetNextRun(DateTime.Now, LiberationScheduleOutcome.RetrySoon);
                allCleared = false;
                break;
            }

            var currentStars = VisibleDifficultyStars();
            if (!LiberationDifficultyPolicy.TryGetStep(currentStars, targetStars, out var direction))
            {
                Logger.Warning($"[Liberation] Could not identify the current star difficulty ({currentStars}); stopped safely.");
                allCleared = false;
                break;
            }

            var switchFailed = false;
            while (direction != 0 && currentStars != targetStars)
            {
                var arrow = Difficulty + (direction > 0 ? "/nextDifficulty" : "/previousDifficulty");
                if (!Ui.Clickable(arrow))
                {
                    // "All" simply runs out of unlocked difficulties; any other setting should have been reachable.
                    if (!runAll)
                    {
                        Logger.Warning($"[Liberation] Cannot switch to {targetStars}-star missions; stopped safely.");
                        allCleared = false;
                    }
                    switchFailed = true;
                    break;
                }

                var before = currentStars;
                yield return Ui.Click(arrow, 1f);
                currentStars = VisibleDifficultyStars();
                if (LiberationDifficultyPolicy.ReachedLockedLevel(runAll, direction, before, currentStars,
                        Ui.Visible(LockedMessage)))
                {
                    yield return Ui.Click(LockedMessage + "/bg/closeButton", 0.5f);
                    Logger.Info($"[Liberation] {before + 1}-star missions are not unlocked yet; stopping at {before} stars.");
                    switchFailed = true;
                    break;
                }
                if (currentStars != before + direction)
                {
                    Logger.Warning($"[Liberation] Difficulty switch was not confirmed ({currentStars} stars, wanted {targetStars}).");
                    allCleared = false;
                    switchFailed = true;
                    break;
                }
            }

            if (switchFailed) break;

            Logger.Info($"[Liberation] Checking {(targetStars == 1 ? "Easy" : targetStars == 2 ? "Normal" : targetStars + "-star")} missions.");
            yield return Ui.Click(Campaign + "/dailyMissionsButton", 2f);
            if (!Ui.Visible(DailyMissions))
            {
                Logger.Warning("[Liberation] Daily missions did not open.");
                allCleared = false;
                break;
            }

            if (reset == DateTime.MinValue) reset = new Firebot.GameModel.Primitives.GameText(ResetTimer).Time;

            yield return Ui.Click(DailyMissions + "/bg/liberationMissions/openButton", 2f);
            if (!Ui.Visible(Grid))
            {
                Logger.Warning("[Liberation] Liberation missions did not open.");
                allCleared = false;
            }

            while (Time.unscaledTime - started < 110f)
            {
                if (!Ui.Visible(Grid)) break;
                var fight = Ui.VisibleChildren(Grid).Select(m => m.Find("fightButton")).FirstOrDefault(Ui.Clickable);
                if (fight == null) break;

                yield return Ui.Click(fight, 1.5f, "liberation fight");
                bool? won = null;
                yield return Ui.FinishBattle(r => won = r);

                if (won == false)
                {
                    Logger.Info("[Liberation] Lost a fight; trying again on a later cycle.");
                    lost = true;
                    break;
                }

                if (won == null)
                {
                    NextRunTime = LiberationSchedulePolicy.GetNextRun(DateTime.Now, LiberationScheduleOutcome.BattleUnresolved);
                    Logger.Warning("[Liberation] Battle result was not resolved; closing mission screens and retrying shortly.");
                    battleUnresolved = true;
                    allCleared = false;
                    break;
                }

                yield return Ui.CloseRewards();
                yield return new WaitForSeconds(1.5f);
            }

            if (!lost && Time.unscaledTime - started >= 110f)
            {
                NextRunTime = LiberationSchedulePolicy.GetNextRun(DateTime.Now, LiberationScheduleOutcome.RetrySoon);
                allCleared = false;
            }

            if (Ui.Visible(List)) yield return Ui.Click(List + "/bg/closeButton");
            if (Ui.Visible(DailyMissions)) yield return Ui.Click(DailyMissions + "/bg/closeButton");
            if (lost || battleUnresolved)
            {
                allCleared = false;
                break;
            }
        }

        if (allCleared)
        {
            var now = DateTime.Now;
            var readable = reset > now && reset < now.AddHours(25);
            NextRunTime = LiberationSchedulePolicy.GetNextRun(now, LiberationScheduleOutcome.DailyCompleted, reset);
            Logger.Info(readable
                ? $"[Liberation] All missions done for today; next check after the daily reset at {NextRunTime:HH:mm}."
                : "[Liberation] All missions done for today; could not read the reset timer, next check in 12 hours.");
        }

        // Leave the campaign on the difficulty the player had chosen.
        for (var i = 0; i < LiberationDifficultyPolicy.MaxStars && Ui.Visible(Difficulty); i++)
        {
            var now = VisibleDifficultyStars();
            if (now == originalStars || !LiberationDifficultyPolicy.TryGetStep(now, originalStars, out var back) ||
                back == 0) break;
            var arrow = Difficulty + (back > 0 ? "/nextDifficulty" : "/previousDifficulty");
            if (!Ui.Clickable(arrow)) break;
            yield return Ui.Click(arrow, 1f);
        }

        if (Ui.Visible(Map)) yield return Ui.Click(Map + "/closeButton");
    }

    private static int VisibleDifficultyStars()
    {
        var stars = 0;
        for (var i = 0; i < 6; i++)
            if (Ui.Visible(Difficulty + $"/star ({i})")) stars++;
        return stars;
    }
}

/// <summary>
///     Dungeon missions (#17): Map > Campaign > Daily missions > Dungeon, the same war-machine fights as Liberation.
///     Unlocks at 70 campaign stars; each dungeon can be won once per daily reset.
/// </summary>
public class DungeonMissionsTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.Liberation;

    private const string Map = P.Menus + "/WorldMap";
    private const string Campaign = Map + "/submenus/warfrontCampaignSubmenu";
    private const string DailyMissions = P.Popups + "/WFDailyMissions";
    private const string ResetTimer = DailyMissions + "/bg/timeLeftMain/timeLeftText";
    private const string Section = DailyMissions + "/bg/dungeonMissions";
    private const string List = P.Popups + "/WFDungeonMissions";
    private const string Grid = List + "/bg/missionsScrollView/Viewport/missionGrid";
    private const float VisitSeconds = 110f;

    /// <summary>Dungeons lost this session and when each may be fought again (4 hours, or the daily reset if sooner).</summary>
    private static readonly Dictionary<string, DateTime> LostUntil = new();

    public override int MinimumLevel => LevelRequirements.WarfrontCampaign;

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(4);
        yield return Ui.OpenFromSideBar(P.MapButton, Map, 2f);
        yield return Ui.Click(Map + "/submenuButtons/warfrontCampaignButton", 2f);
        if (!Ui.Clickable(Campaign + "/dailyMissionsButton"))
        {
            Logger.Warning("[Dungeon] Campaign did not open.");
            if (Ui.Visible(Map)) yield return Ui.Click(Map + "/closeButton");
            yield break;
        }

        yield return Ui.Click(Campaign + "/dailyMissionsButton", 2f);
        if (!Ui.Visible(DailyMissions))
        {
            Logger.Warning("[Dungeon] Daily missions did not open.");
            if (Ui.Visible(Map)) yield return Ui.Click(Map + "/closeButton");
            yield break;
        }

        var reset = new Firebot.GameModel.Primitives.GameText(ResetTimer).Time;
        var outcome = DungeonVisitOutcome.AllDone;
        if (Ui.Visible(Section + "/locked") || !Ui.Clickable(Section + "/openButton"))
        {
            var stars = Ui.Text(Section + "/locked/reqText").TrimStart('x', 'X').Trim();
            Logger.Info(stars.Length > 0
                ? $"[Dungeon] Dungeon missions unlock at {stars} campaign stars; checking again after the daily reset."
                : "[Dungeon] Dungeon missions are not unlocked yet; checking again after the daily reset.");
            outcome = DungeonVisitOutcome.Locked;
        }
        else
        {
            yield return Ui.Click(Section + "/openButton", 2f);
            if (!Ui.Visible(Grid))
            {
                Logger.Warning("[Dungeon] Dungeon missions did not open; trying again later.");
                outcome = DungeonVisitOutcome.Unresolved;
            }

            var started = Time.unscaledTime;
            var now = DateTime.Now;
            foreach (var expired in LostUntil.Where(p => p.Value <= now).Select(p => p.Key).ToList())
                LostUntil.Remove(expired);
            // Dungeons lost on an earlier visit wait for their retry time; the rest are fought once each.
            var tried = new HashSet<string>(LostUntil.Keys);
            var won = 0;
            while (outcome == DungeonVisitOutcome.AllDone)
            {
                if (!Ui.Visible(Grid)) break;
                var missions = Ui.VisibleChildren(Grid).Where(m => m.name.StartsWith("dungeonMission")).ToList();
                var keys = missions.Select(m =>
                {
                    var title = Ui.Text(m.Find("title"));
                    return title.Length > 0 ? title : m.name;
                }).ToList();
                var index = DungeonMissionPolicy.PickNext(keys,
                    missions.Select(m => Ui.Clickable(m.Find("fightButton"))).ToList(), tried);
                if (index < 0) break;
                if (Time.unscaledTime - started >= VisitSeconds)
                {
                    // Even after a loss: the dungeons not tried yet come next, a minute from now.
                    outcome = DungeonVisitOutcome.OutOfTime;
                    break;
                }

                var name = keys[index];
                tried.Add(name);
                yield return Ui.Click(missions[index].Find("fightButton"), 1.5f, $"dungeon fight: {name}");
                bool? result = null;
                yield return Ui.FinishBattle(r => result = r);
                if (result == null)
                {
                    Logger.Warning($"[Dungeon] {name}: battle result was not resolved; closing and retrying shortly.");
                    outcome = DungeonVisitOutcome.Unresolved;
                    break;
                }

                if (result == false)
                {
                    LostUntil[name] = DungeonMissionPolicy.LostRetryAt(DateTime.Now, reset);
                    Logger.Info($"[Dungeon] Lost {name}; trying it again at {LostUntil[name]:HH:mm}.");
                    continue;
                }

                won++;
                Logger.Info($"[Dungeon] Won {name}.");
                yield return Ui.CloseRewards();
                yield return new WaitForSeconds(1.5f);
            }

            if (outcome == DungeonVisitOutcome.AllDone && LostUntil.Count > 0) outcome = DungeonVisitOutcome.Lost;
            if (outcome == DungeonVisitOutcome.AllDone)
                Logger.Info(won > 0
                    ? $"[Dungeon] Dungeon missions done for today ({won} won)."
                    : "[Dungeon] No dungeon missions left to fight today.");
        }

        NextRunTime = DungeonMissionPolicy.NextRun(DateTime.Now, outcome, reset,
            LostUntil.Count > 0 ? LostUntil.Values.Min() : default);
        if (outcome is DungeonVisitOutcome.AllDone or DungeonVisitOutcome.Locked or DungeonVisitOutcome.Lost)
            Logger.Debug($"[Dungeon] Next check at {NextRunTime:HH:mm}.");

        if (Ui.Visible(List)) yield return Ui.Click(List + "/bg/closeButton");
        if (Ui.Visible(DailyMissions)) yield return Ui.Click(DailyMissions + "/bg/closeButton");
        if (Ui.Visible(Map)) yield return Ui.Click(Map + "/closeButton");
    }
}

public class OracleBlessingsTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.Oracle;

    protected override string NotificationPath => P.Notifications + "/OracleBlessings";
    protected override bool UseScheduledTime => true;

    private const string O = P.Menus + "/Oracle";
    private const string List = O + "/submenus/bg/blessingsSubmenu/blessings";
    private const string Preview = P.Popups + "/OracleBlessingPreview/bg";
    private const string Bless = Preview + "/darkBlueFrame/buttonRect/buyUpgradeButton";
    private const string LevelText = Preview + "/darkBlueFrame/upgradeLevelText";
    private const int FocusBatch = 10;
    private const int BalanceVisitLimit = 30;
    private MelonPreferences_Entry<string> _priority;
    private MelonPreferences_Entry<bool> _onlyListed;
    private MelonPreferences_Entry<string> _mode;
    private bool _modeWarned;

    public override int MinimumLevel => LevelRequirements.Oracle;

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _priority = c.CreateEntry("priority", RecommendedOrders.Oracle,
            "Priority", "Blessings to fill in order. Change the list to suit your party.");
        RecommendedOrders.Adopt(c, _priority);
        _onlyListed = c.CreateEntry("only_listed", true, "Only Listed Blessings",
            "On: blessings missing from Priority are never bought. Off: they follow the listed ones.");
        _mode = c.CreateEntry("priority_mode", OracleBlessingPolicy.Focus, "Blessing Strategy",
            "Focus first fills each listed blessing in order. Balance raises the lowest-level listed one first.");
    }

    private enum Outcome
    {
        Advance,
        MoreToBuy,
        Hold,
        Abort
    }

    private OracleBlessingMode Mode()
    {
        var mode = OracleBlessingPolicy.Mode(_mode?.Value, out var valid);
        if (!valid && !_modeWarned)
        {
            _modeWarned = true;
            Logger.Warning($"[Oracle] Unknown Blessing Strategy '{_mode?.Value}'; using Focus first.");
        }
        return mode;
    }

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(3);
        yield return Ui.OpenTownBuilding("oracle");
        yield return Ui.Click(O + "/submenuButtons/blessings", 1.5f);
        if (!Ui.Visible(List)) yield break;

        var tiles = Ui.VisibleChildren(List).Where(b => b.name.StartsWith("blessing")).ToList();
        var known = new List<(Transform tile, string name)>();
        const string scope = "oracle-blessings";
        foreach (var blessing in tiles)
        {
            if (UpgradeNames.TryGet(blessing, scope, out var remembered))
            {
                known.Add((blessing, remembered));
                continue;
            }
            if (!Ui.Clickable(blessing)) continue;
            if (Ui.Visible(Preview))
            {
                Logger.Warning("[Oracle] A previous preview is still open; lower tiers were left untouched.");
                UpgradeNames.Flush();
                yield break;
            }
            yield return Ui.Click(blessing, 1.2f);
            var name = Ui.Text(Preview + "/darkBlueFrame/upgradeName").Trim();
            if (!Ui.Visible(Preview) || string.IsNullOrWhiteSpace(name))
            {
                Logger.Warning("[Oracle] A blessing preview or name was unreadable; lower tiers were left untouched.");
                UpgradeNames.Flush();
                if (Ui.Visible(Preview)) yield return Ui.Click(Preview + "/closeButton", 0.8f);
                yield return Ui.Click(O + "/closeButton");
                yield break;
            }
            UpgradeNames.Remember(blessing, scope, name);
            known.Add((blessing, name));
            yield return Ui.Click(Preview + "/closeButton", 0.8f);
        }
        UpgradeNames.Flush();

        var order = (_priority.Value ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        var allowed = OracleBlessingPolicy.Allowed(order, known.Select(item => item.name).ToList(),
            _onlyListed?.Value != false);
        if (allowed.Count == 0)
            Logger.Info("[Oracle] No blessings are listed in Priority; none were bought.");
        else if (Mode() == OracleBlessingMode.Balanced)
            yield return BuyBalanced(known, allowed, scope);
        else
            yield return BuyFocused(known, allowed, scope);

        yield return Ui.Click(O + "/closeButton");
    }

    private IEnumerator BuyFocused(List<(Transform tile, string name)> known, List<int> allowed, string scope)
    {
        foreach (var index in allowed)
        {
            var blessing = known[index];
            var outcome = Outcome.Abort;
            yield return BuyOne(blessing, scope, FocusBatch, (result, _, _) => outcome = result);
            if (outcome == Outcome.Advance) continue;
            if (outcome is Outcome.Hold or Outcome.MoreToBuy)
            {
                NextRunTime = DateTime.Now.AddMinutes(outcome == Outcome.MoreToBuy ? 2 : 60);
                BubbleQuietUntil = NextRunTime;
                Logger.Info($"[Oracle] Holding at {blessing.name}; lower tiers stay untouched.");
            }
            break;
        }
    }

    /// <summary>
    ///     One level at a time on the lowest-level listed blessing (ties: higher priority). When that one cannot be
    ///     afforded the bot waits for glyphs instead of raising a higher one, so the levels stay even.
    /// </summary>
    private IEnumerator BuyBalanced(List<(Transform tile, string name)> known, List<int> allowed, string scope)
    {
        var levels = known.Select(item =>
            OracleBlessingPolicy.Level(Ui.Text(item.tile.Find("blessingLevelBg/blessingLevel")))).ToList();
        var finished = new HashSet<int>();
        var bought = 0;
        while (true)
        {
            var index = OracleBlessingPolicy.NextBalanced(levels, allowed, finished);
            if (index < 0) break;
            if (bought >= BalanceVisitLimit)
            {
                NextRunTime = DateTime.Now.AddMinutes(2);
                BubbleQuietUntil = NextRunTime;
                Logger.Info($"[Oracle] Balance: {bought} levels bought this visit; continuing in 2 minutes.");
                break;
            }

            var blessing = known[index];
            var outcome = Outcome.Abort;
            var count = 0;
            int? level = null;
            yield return BuyOne(blessing, scope, 1, (result, n, after) =>
            {
                outcome = result;
                count = n;
                level = after;
            });
            bought += count;
            if (level.HasValue) levels[index] = level;
            else if (count > 0 && levels[index].HasValue) levels[index] += count;

            if (outcome == Outcome.Advance)
            {
                finished.Add(index);
                continue;
            }
            if (outcome == Outcome.MoreToBuy) continue;
            if (outcome == Outcome.Hold)
            {
                NextRunTime = DateTime.Now.AddMinutes(60);
                BubbleQuietUntil = NextRunTime;
                Logger.Info($"[Oracle] Balance: waiting for glyphs for {blessing.name} " +
                            $"(level {levels[index]?.ToString() ?? "?"}); the others wait so levels stay even.");
            }
            break;
        }
    }

    /// <summary>
    ///     Opens one blessing and buys up to <paramref name="limit" /> levels. Advance: maxed, capped by a
    ///     requirement or not clickable. MoreToBuy: the limit was reached and the next level is affordable.
    ///     Hold: the next level is not affordable or a purchase failed. Abort: the screen is not as expected.
    /// </summary>
    /// <summary>
    ///     Issue #23: "is it necessary to open every blessing even it is finished already?" The game's own data says
    ///     whether a blessing is at its max level, so a finished one is passed without opening its preview. Unreadable
    ///     data means it is opened as before.
    /// </summary>
    // Issue #23 (0.7.99 follow-up): "Oracle still opens all maxed blessings". A blessing whose preview showed it
    // finished is remembered and passed without opening, rechecked after 6 hours in case it was not truly finished.
    private readonly Dictionary<string, DateTime> _finished = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan FinishedRecheck = TimeSpan.FromHours(6);

    private static bool BlessingMaxed(Transform tile)
    {
        var interaction = tile == null ? null
            : tile.GetComponent<OracleBlessingInteraction>() ?? tile.GetComponentInChildren<OracleBlessingInteraction>(true);
        var all = GameInitialize.HandlerLoader?.oracleHandler?.blessings;
        if (interaction == null || all == null) return false;
        return all.TryGetValue(interaction.blessingCode, out var blessing) && blessing != null && blessing.IsMaxLevel();
    }

    private IEnumerator BuyOne((Transform tile, string name) blessing, string scope, int limit,
        Action<Outcome, int, int?> done)
    {
        if (!Ui.Clickable(blessing.tile) || BlessingMaxed(blessing.tile) ||
            (_finished.TryGetValue(blessing.name, out var finishedAt) && DateTime.Now - finishedAt < FinishedRecheck))
        {
            done(Outcome.Advance, 0, null);
            yield break;
        }
        if (Ui.Visible(Preview))
        {
            Logger.Warning("[Oracle] A previous preview is still open; lower tiers were left untouched.");
            done(Outcome.Abort, 0, null);
            yield break;
        }
        yield return Ui.Click(blessing.tile, 1.2f);
        if (!Ui.Visible(Preview))
        {
            Logger.Warning($"[Oracle] {blessing.name}: preview did not open; lower tiers were left untouched.");
            done(Outcome.Abort, 0, null);
            yield break;
        }
        var actualName = Ui.Text(Preview + "/darkBlueFrame/upgradeName");
        if (!UpgradeNames.Matches(blessing.tile, scope, blessing.name, actualName))
        {
            UpgradeNames.Flush();
            Logger.Warning($"[Oracle] Expected {blessing.name}, found '{actualName}'; reordering before buying.");
            if (Ui.Visible(Preview)) yield return Ui.Click(Preview + "/closeButton", 0.8f);
            NextRunTime = DateTime.Now.AddMinutes(2);
            BubbleQuietUntil = NextRunTime;
            done(Outcome.Abort, 0, null);
            yield break;
        }
        var count = 0;
        var failed = false;
        while (count < limit && Ui.Clickable(Bless))
        {
            var levelBefore = Ui.Text(LevelText);
            if (string.IsNullOrWhiteSpace(levelBefore))
            {
                Logger.Warning($"[Oracle] {blessing.name}: level unreadable; no purchase attempted.");
                failed = true;
                break;
            }
            var changed = false;
            yield return Ui.ClickUntil(Ui.Find(Bless),
                () => PurchaseObservation.LevelIncreased(levelBefore, Ui.Text(LevelText)),
                value => changed = value, $"Oracle blessing: {blessing.name}", 1.5f);
            if (!changed)
            {
                Logger.Warning($"[Oracle] Stopping {blessing.name}: blessing level did not increase.");
                failed = true;
                break;
            }
            count++;
        }

        if (!Ui.Visible(Preview))
        {
            Logger.Warning($"[Oracle] {blessing.name}: preview closed unexpectedly; lower tiers were left untouched.");
            done(Outcome.Abort, count, null);
            yield break;
        }
        var finalLevel = Ui.Text(LevelText);
        var maxed = NodeBuyer.IsMaxed(finalLevel);
        var available = Ui.Visible(Bless);
        var missingControl = Ui.Find(Bless) == null;
        var stillClickable = Ui.Clickable(Bless);
        yield return Ui.Click(Preview + "/closeButton", 0.8f);
        var level = OracleBlessingPolicy.Level(finalLevel);
        if (failed || string.IsNullOrWhiteSpace(finalLevel) || (!maxed && (available || missingControl)))
            done(!failed && count >= limit && stillClickable ? Outcome.MoreToBuy : Outcome.Hold, count, level);
        else
        {
            _finished[blessing.name] = DateTime.Now;
            done(Outcome.Advance, count, level);
        }
    }
}

public class PersonalTreeTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.Guilds;

    private const string T = P.Menus + "/TreeOfLife";
    private const string Nodes = T + "/submenus/personalTree/talentTree";
    private const string Tokens = T + "/submenus/personalTree/counters/currencyInteraction (ExpeditionToken)/quantity";
    private const string Preview = P.Popups + "/TOLPersonalUpgradePreview/bg";
    private const string Buy = Preview + "/normal/buyUpgradeButton";
    private MelonPreferences_Entry<string> _priority;
    private MelonPreferences_Entry<int> _keepTokens;

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _priority = c.CreateEntry("priority", RecommendedOrders.PersonalTree, "Priority",
            "Upgrade names in the order to buy, comma-separated. Upgrades not listed are bought last.");
        RecommendedOrders.Adopt(c, _priority);
        _keepTokens = c.CreateEntry("keep_tokens", 0, "Tokens To Keep",
            "Expedition tokens to leave unspent (war machine levels use them too).");
        _warMachinesFirst = c.CreateEntry("war_machines_first", true, "War Machines First",
            "Guide order: war machine levels get expedition tokens first. When a machine has its parts but not " +
            "enough tokens, the tree leaves that many tokens alone.");
    }

    private MelonPreferences_Entry<bool> _warMachinesFirst;

    /// <summary>Tokens the tree must leave: the player's reserve plus what a war machine is waiting for.</summary>
    private double Reserve =>
        _keepTokens.Value + (_warMachinesFirst?.Value == true ? TokenNeed.Current : 0);

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(3);
        yield return Ui.OpenGuildBuilding("treeOfLife");
        yield return Ui.Click(T + "/submenuButtons/personalTree", 1.5f);
        if (!Ui.Visible(Nodes)) yield break;
        if (Ui.NumberAt(Tokens) <= Reserve)
        {
            Logger.Info($"[Personal Tree] Skipping upgrade previews: tokens {Ui.NumberAt(Tokens)}, reserve {Reserve}.");
            yield return Ui.Click(T + "/closeButton");
            yield break;
        }

        var info = new System.Collections.Generic.List<(Transform node, string name, double cost, bool maxed)>();
        var skipped = 0;
        const string scope = "personal-tree";
        foreach (var node in Ui.VisibleChildren(Nodes).Where(n => n.name.StartsWith("treeOfLifePersonalUpgrade")).ToList())
        {
            if (NodeBuyer.CanSkip(node, Ui.NumberAt(Tokens) - Reserve,
                    retryUnaffordableAfterCooldown: false, scope: scope))
            {
                if (NodeBuyer.TryGetKnown(node, out var knownMaxed, out var knownCost, out var knownName, scope) &&
                    !knownMaxed && knownCost > 0 && !string.IsNullOrEmpty(knownName))
                    info.Add((node, knownName, knownCost, false));
                skipped++;
                continue;
            }

            if (NodeBuyer.TryGetKnown(node, out var cachedMaxed, out var cachedCost, out var cachedName, scope) &&
                !cachedMaxed && cachedCost > 0 && !string.IsNullOrEmpty(cachedName))
            {
                info.Add((node, cachedName, cachedCost, false));
                continue;
            }

            if (UpgradeNames.TryGet(node, scope, out var rememberedName))
            {
                info.Add((node, rememberedName, 0, false));
                continue;
            }

            if (!Ui.Clickable(node)) continue;
            if (Ui.Visible(Preview))
            {
                Logger.Warning("[Personal Tree] A previous preview is still open; lower tiers were left untouched.");
                UpgradeNames.Flush();
                yield break;
            }
            yield return Ui.Click(node, 1f);
            if (!Ui.Visible(Preview))
            {
                Logger.Warning("[Personal Tree] An unknown upgrade preview did not open; lower tiers were left untouched.");
                UpgradeNames.Flush();
                if (Ui.Visible(T)) yield return Ui.Click(T + "/closeButton");
                yield break;
            }
            var name = Ui.Text(Preview + "/upgradeName").Trim();
            if (string.IsNullOrEmpty(name))
            {
                Logger.Warning("[Personal Tree] An upgrade name was unreadable; lower tiers were left untouched.");
                yield return Ui.Click(Preview + "/closeButton", 0.6f);
                UpgradeNames.Flush();
                yield return Ui.Click(T + "/closeButton");
                yield break;
            }
            var level = Ui.Text(Preview + "/upgradeLevelText");
            var maxed = NodeBuyer.IsMaxed(level);
            var cost = Ui.NumberAt(Buy + "/cost");
            var done = maxed || !Ui.Visible(Buy);
            NodeBuyer.Remember(node, maxed, done ? 0 : cost, name, scope);
            if (!done && cost <= 0)
            {
                Logger.Warning($"[Personal Tree] {name}: price unreadable; lower tiers were left untouched.");
                yield return Ui.Click(Preview + "/closeButton", 0.6f);
                UpgradeNames.Flush();
                yield return Ui.Click(T + "/closeButton");
                yield break;
            }
            info.Add((node, name, cost, done));
            yield return Ui.Click(Preview + "/closeButton", 0.6f);
        }
        UpgradeNames.Flush();

        Logger.Info($"[Personal Tree] Previewed {info.Count} upgrade(s), skipped {skipped} already known as unaffordable, maxed or locked.");

        var order = (_priority.Value ?? string.Empty).Split(',').Select(s => s.Trim().ToLowerInvariant()).ToList();
        foreach (var up in info.Where(u => !u.maxed && u.cost >= 0)
                     .OrderBy(u => PriorityTier.Rank(order, u.name)).ThenBy(u => u.cost).ToList())
        {
            if (!Ui.Clickable(up.node)) continue;
            if (Ui.Visible(Preview))
            {
                Logger.Warning("[Personal Tree] A previous preview is still open; lower tiers were left untouched.");
                break;
            }
            yield return Ui.Click(up.node, 1f);
            if (!Ui.Visible(Preview))
            {
                Logger.Warning($"[Personal Tree] {up.name}: preview did not open; lower tiers were left untouched.");
                break;
            }
            var actualName = Ui.Text(Preview + "/upgradeName");
            if (!UpgradeNames.Matches(up.node, scope, up.name, actualName))
            {
                NodeBuyer.Forget(up.node, scope);
                UpgradeNames.Flush();
                Logger.Warning($"[Personal Tree] Expected {up.name}, found '{actualName}'; reordering before buying.");
                if (Ui.Visible(Preview)) yield return Ui.Click(Preview + "/closeButton", 0.6f);
                NextRunTime = DateTime.Now.AddMinutes(2);
                break;
            }
            var purchases = 0;
            for (; purchases < 5; purchases++)
            {
                var cost = Ui.NumberAt(Buy + "/cost");
                if (cost <= 0 || Ui.NumberAt(Tokens) - Reserve < cost || !Ui.Clickable(Buy)) break;
                var levelBefore = Ui.Text(Preview + "/upgradeLevelText");
                var tokensBefore = Ui.NumberAt(Tokens);
                var changed = false;
                yield return Ui.ClickUntil(Ui.Find(Buy),
                    () => PurchaseObservation.LevelIncreased(levelBefore, Ui.Text(Preview + "/upgradeLevelText")) ||
                          PurchaseObservation.ChangedPrice(cost, Ui.NumberAt(Buy + "/cost")) ||
                          PurchaseObservation.Decreased(tokensBefore, Ui.NumberAt(Tokens)),
                    value => changed = value, up.name, 1.5f);
                if (!changed)
                {
                    Logger.Warning($"[Personal Tree] Stopping after {up.name} made no verified progress.");
                    if (Ui.Visible(Preview)) yield return Ui.Click(Preview + "/closeButton", 0.6f);
                    yield return Ui.Click(T + "/closeButton");
                    yield break;
                }
            }

            if (!Ui.Visible(Preview))
            {
                Logger.Warning($"[Personal Tree] {up.name}: preview closed unexpectedly; lower tiers were left untouched.");
                break;
            }
            var finalLevel = Ui.Text(Preview + "/upgradeLevelText");
            var finalMaxed = NodeBuyer.IsMaxed(finalLevel);
            var finalCost = Ui.NumberAt(Buy + "/cost");
            var available = Ui.Visible(Buy);
            var missingCurrency = Ui.MissingCurrency;
            var action = !finalMaxed && Ui.Find(Buy) == null
                ? PriorityTierAction.Wait
                : PriorityTier.AfterPass(finalMaxed, available, purchases >= 5,
                    Ui.Clickable(Buy), finalCost, Ui.NumberAt(Tokens) - Reserve);
            NodeBuyer.Remember(up.node, finalMaxed, finalMaxed || !available ? 0 : finalCost, up.name, scope);
            yield return Ui.Click(Preview + "/closeButton", 0.6f);
            if (missingCurrency || action != PriorityTierAction.Advance)
            {
                if (action == PriorityTierAction.RetrySoon) NextRunTime = DateTime.Now.AddMinutes(2);
                Logger.Info($"[Personal Tree] Holding at {up.name}; lower tiers stay untouched.");
                break;
            }
        }

        yield return Ui.Click(T + "/closeButton");
    }
}

public class QuestsTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.Quests;

    private const string C = P.Popups + "/Character/bg";
    private const string Q = C + "/submenus/quests/bg";

    protected override string NotificationPath => P.Notifications + "/Quests";

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(1);
        if (Ui.Visible(P.Notifications + "/Quests"))
            yield return Ui.Click(P.Notifications + "/Quests", 2f);
        else
            yield return Ui.Click(P.Battle + "/topLeftSideUI/playerAvatar", 2f);
        if (!Ui.Visible(C)) yield break;

        yield return Ui.Click(C + "/submenuButtons/quests", 1.5f);
        var confirmed = 0;
        var unconfirmed = 0;
        var stalled = false;
        foreach (var tab in new[] { "dailyButton", "weeklyButton" })
        {
            if (stalled) break;
            yield return Ui.Click(Q + "/submenuButtons/" + tab, 1.5f);
            // The game re-sorts the list after every claim, so walking it by position skipped rewards (issue #12: only
            // the first daily reward was claimed before the bot moved on to weekly). Each pass looks for the first
            // claim button that is still lit, from the top, until none is left.
            Transform previous = null;
            for (var pass = 0; pass < MaxClaimsPerTab; pass++)
            {
                var claim = FirstClaimable();
                if (claim == null) break;
                if (claim == previous)
                {
                    // The same button is still lit after it was clicked and the reward closed: the game did not take it.
                    unconfirmed++;
                    stalled = true;
                    break;
                }

                previous = claim;
                var rewardWasVisible = Ui.Visible(P.RewardsClose);
                var changed = false;
                yield return Ui.ClickUntil(claim,
                    () => !Ui.Clickable(claim) || (!rewardWasVisible && Ui.Visible(P.RewardsClose)),
                    value => changed = value, "quest reward", 1.5f);
                yield return Ui.CloseRewards();
                if (changed) confirmed++;
                else
                {
                    unconfirmed++;
                    stalled = true;
                    break;
                }
            }
        }

        Logger.Info($"[Quests] Claim controls changed for {confirmed} reward(s); {unconfirmed} claim(s) unconfirmed. " +
                    "Reward receipt is not independently verified.");
        yield return Ui.Click(C + "/closeButton");
    }

    /// <summary>More claims than any one quest tab holds; only a stop for a list that never empties.</summary>
    private const int MaxClaimsPerTab = 40;

    /// <summary>The first claim button on the open quest tab that the game lets the player press, from the top.</summary>
    private static Transform FirstClaimable()
    {
        foreach (var scroll in Ui.VisibleChildren(Q + "/submenus").ToList())
        {
            var grid = scroll.Find("Viewport/grid");
            if (grid == null) continue;
            for (var i = 0; i < grid.childCount; i++)
            {
                var claim = grid.GetChild(i).Find("claimButton");
                if (Ui.Clickable(claim)) return claim;
            }
        }

        return null;
    }
}
