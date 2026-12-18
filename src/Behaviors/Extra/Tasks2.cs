using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Firebot.Core;
using Firebot.Core.Tasks;
using Logger = Firebot.Core.Logger;

namespace Firebot.Behaviors.Extra;

/// <summary>
///     Shared "upgrade tree" buyer: opens each node's preview, reads name / level / cost, then fills each
///     priority tier completely before moving to the next tier.
/// </summary>
internal static class NodeBuyer
{
    public sealed class Layout
    {
        public string Preview;   // popup root holding the texts and buttons
        public string Name;      // relative to Preview
        public string Level;     // "Level 2/5"
        public string Buy;       // buy button, relative to Preview
        public string Cost;      // cost text, relative to Preview
        public string Close;     // close button, relative to Preview
    }

    private sealed class NodeInfo
    {
        public bool Maxed;
        public double Cost;
        public string Name;
        public DateTime At;
    }

    private static readonly Dictionary<string, NodeInfo> Known = new();

    /// <summary>
    ///     True when a node's earlier preview already shows it cannot be bought now: maxed, a known cost above
    ///     the budget, or locked recently. Skips opening its preview again.
    /// </summary>
    internal static bool CanSkip(Transform node, double budget, bool retryUnaffordableAfterCooldown = true,
        string scope = "")
    {
        if (!Known.TryGetValue(UpgradeNames.KeyOf(node, scope), out var k)) return false;
        if (k.Maxed) return true;
        var age = DateTime.Now - k.At;
        if (k.Cost > 0)
            return budget < k.Cost && (!retryUnaffordableAfterCooldown || age < TimeSpan.FromHours(6));
        return age < TimeSpan.FromHours(2);
    }

    internal static void Remember(Transform node, bool maxed, double cost, string name = null, string scope = "")
    {
        var key = UpgradeNames.KeyOf(node, scope);
        if (name == null && Known.TryGetValue(key, out var previous)) name = previous.Name;
        Known[key] = new NodeInfo { Maxed = maxed, Cost = cost, Name = name, At = DateTime.Now };
        UpgradeNames.Remember(node, scope, name);
    }

    internal static void Forget(Transform node, string scope)
        => Known.Remove(UpgradeNames.KeyOf(node, scope));

    internal static bool TryGetKnown(Transform node, out bool maxed, out double cost, out string name,
        string scope = "")
    {
        if (Known.TryGetValue(UpgradeNames.KeyOf(node, scope), out var info))
        {
            maxed = info.Maxed;
            cost = info.Cost;
            name = info.Name;
            return true;
        }

        maxed = false;
        cost = 0;
        name = null;
        return false;
    }

    private static IEnumerator BuyOne(Layout layout, string name, Func<double> currency, double keep,
        Action<bool> result)
    {
        var levelPath = layout.Preview + "/" + layout.Level;
        var costPath = layout.Preview + "/" + layout.Cost;
        var buyPath = layout.Preview + "/" + layout.Buy;
        var levelBefore = Ui.Text(levelPath);
        var costBefore = Ui.NumberAt(costPath);
        var currencyBefore = currency();
        yield return Ui.ClickUntil(Ui.Find(buyPath),
            () => PurchaseObservation.LevelIncreased(levelBefore, Ui.Text(levelPath)) ||
                  PurchaseObservation.ChangedPrice(costBefore, Ui.NumberAt(costPath)) ||
                  PurchaseObservation.Decreased(currencyBefore, currency()),
            result, name, 1.2f);
    }

    internal static bool IsMaxed(string level) => PurchaseObservation.IsMaxed(level);

    public static IEnumerator Run(List<Transform> nodes, Layout l, Func<double> currency, string priority,
        double keep = 0, int maxPerNode = 10, string scope = "", Action retrySoon = null)
    {
        if (currency() - keep <= 0)
        {
            Logger.Info($"[Nodes] Skipping upgrade previews: currency {currency()}, reserve {keep}.");
            yield break;
        }

        var info = new List<(Transform node, string name, double cost, bool open)>();
        var skipped = 0;
        foreach (var node in nodes)
        {
            if (CanSkip(node, currency() - keep, scope: scope))
            {
                if (TryGetKnown(node, out var knownMaxed, out var knownCost, out var knownName, scope) &&
                    !knownMaxed && knownCost > 0 && !string.IsNullOrEmpty(knownName))
                    info.Add((node, knownName, knownCost, true));
                skipped++;
                continue;
            }

            if (TryGetKnown(node, out var cachedMaxed, out var cachedCost, out var cachedName, scope) &&
                !cachedMaxed && cachedCost > 0 && !string.IsNullOrEmpty(cachedName))
            {
                info.Add((node, cachedName, cachedCost, true));
                continue;
            }

            if (UpgradeNames.TryGet(node, scope, out var rememberedName))
            {
                info.Add((node, rememberedName, 0, true));
                continue;
            }

            if (!Ui.Clickable(node)) continue;
            if (Ui.Visible(l.Preview))
            {
                Logger.Warning("[Nodes] A previous preview is still open; lower tiers were left untouched.");
                UpgradeNames.Flush();
                yield break;
            }
            yield return Ui.Click(node, 0.9f);
            if (!Ui.Visible(l.Preview))
            {
                Logger.Warning("[Nodes] An unknown upgrade preview did not open; lower tiers were left untouched.");
                UpgradeNames.Flush();
                yield break;
            }
            var name = Ui.Text(l.Preview + "/" + l.Name).Trim();
            if (string.IsNullOrEmpty(name))
            {
                Logger.Warning("[Nodes] An upgrade name was unreadable; lower tiers were left untouched.");
                if (Ui.Visible(l.Preview)) yield return Ui.Click(l.Preview + "/" + l.Close, 0.5f);
                UpgradeNames.Flush();
                yield break;
            }
            var level = Ui.Text(l.Preview + "/" + l.Level);
            var maxed = IsMaxed(level);
            var buy = l.Preview + "/" + l.Buy;
            var cost = Ui.NumberAt(l.Preview + "/" + l.Cost);
            var open = !maxed && Ui.Visible(buy) && cost > 0;
            Remember(node, maxed, open ? cost : 0, name, scope);
            if (!maxed && Ui.Visible(buy) && cost <= 0)
            {
                Logger.Warning($"[Nodes] {name}: price unreadable; lower tiers were left untouched.");
                if (Ui.Visible(l.Preview)) yield return Ui.Click(l.Preview + "/" + l.Close, 0.5f);
                UpgradeNames.Flush();
                yield break;
            }

            info.Add((node, name, cost, open));
            Logger.Debug($"[Nodes] {name} | {level} | cost {cost} | buy {(Ui.Visible(buy) ? (Ui.Clickable(buy) ? "on" : "off") : "hidden")}");
            yield return Ui.Click(l.Preview + "/" + l.Close, 0.5f);
        }
        UpgradeNames.Flush();

        var order = (priority ?? string.Empty).Split(',').Select(s => s.Trim().ToLowerInvariant())
            .Where(s => s.Length > 0).ToList();

        Logger.Info($"[Nodes] {info.Count(u => u.open)} of {info.Count} previewed upgradable " +
                    $"({skipped} skipped from earlier reads), currency {currency()}");
        foreach (var up in info.Where(u => u.open).OrderBy(u => PriorityTier.Rank(order, u.name)).ThenBy(u => u.cost).ToList())
        {
            if (!Ui.Clickable(up.node)) continue;
            if (Ui.Visible(l.Preview))
            {
                Logger.Warning("[Nodes] A previous preview is still open; lower tiers were left untouched.");
                yield break;
            }

            yield return Ui.Click(up.node, 0.9f);
            var buy = l.Preview + "/" + l.Buy;
            if (!Ui.Visible(l.Preview))
            {
                Logger.Warning($"[Nodes] {up.name}: preview did not open; lower tiers were left untouched.");
                yield break;
            }
            var actualName = Ui.Text(l.Preview + "/" + l.Name);
            if (!UpgradeNames.Matches(up.node, scope, up.name, actualName))
            {
                Forget(up.node, scope);
                UpgradeNames.Flush();
                Logger.Warning($"[Nodes] Expected {up.name}, found '{actualName}'; reordering before buying.");
                if (Ui.Visible(l.Preview)) yield return Ui.Click(l.Preview + "/" + l.Close, 0.5f);
                retrySoon?.Invoke();
                yield break;
            }

            var purchases = 0;
            for (; purchases < maxPerNode; purchases++)
            {
                var cost = Ui.NumberAt(l.Preview + "/" + l.Cost);
                if (cost <= 0 || currency() - keep < cost || !Ui.Clickable(buy))
                {
                    Logger.Debug($"[Nodes] stop {up.name}: cost {cost}, have {currency()}, clickable {Ui.Clickable(buy)}");
                    break;
                }
                var changed = false;
                yield return BuyOne(l, up.name, currency, keep, value => changed = value);
                if (Ui.MissingCurrency) break;
                if (!changed)
                {
                    Logger.Warning($"[Nodes] Stopping after {up.name} made no verified progress.");
                    if (Ui.Visible(l.Preview)) yield return Ui.Click(l.Preview + "/" + l.Close, 0.5f);
                    yield break;
                }
            }

            if (!Ui.Visible(l.Preview))
            {
                Logger.Warning($"[Nodes] {up.name}: preview closed unexpectedly; lower tiers were left untouched.");
                yield break;
            }
            var finalLevel = Ui.Text(l.Preview + "/" + l.Level);
            var finalMaxed = IsMaxed(finalLevel);
            var finalCost = Ui.NumberAt(l.Preview + "/" + l.Cost);
            var available = Ui.Visible(buy);
            var missingCurrency = Ui.MissingCurrency;
            var action = !finalMaxed && Ui.Find(buy) == null
                ? PriorityTierAction.Wait
                : PriorityTier.AfterPass(finalMaxed, available, purchases >= maxPerNode,
                    Ui.Clickable(buy), finalCost, currency() - keep);
            Remember(up.node, finalMaxed, finalMaxed || !available ? 0 : finalCost, up.name, scope);
            if (Ui.Visible(l.Preview)) yield return Ui.Click(l.Preview + "/" + l.Close, 0.5f);
            if (missingCurrency || action != PriorityTierAction.Advance)
            {
                if (action == PriorityTierAction.RetrySoon) retrySoon?.Invoke();
                Logger.Info($"[Nodes] Holding at {up.name}; lower tiers stay untouched" +
                            (action == PriorityTierAction.RetrySoon ? " until the next pass." : "."));
                yield break;
            }
        }
    }
}

/// <summary>Stops a task whose bubble stays lit (nothing affordable) from re-running every loop.</summary>
internal static class Cooldown
{
    private static readonly Dictionary<string, DateTime> Last = new();

    public static bool Recent(object task, int minutes)
    {
        var key = task.GetType().Name;
        if (Last.TryGetValue(key, out var t) && DateTime.Now - t < TimeSpan.FromMinutes(minutes)) return true;
        Last[key] = DateTime.Now;
        return false;
    }
}

public class ForbiddenKnowledgeTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.Guilds;

    protected override string NotificationPath => P.Notifications + "/ForbiddenKnowledge";
    protected override bool UseScheduledTime => true;

    private const string F = P.Menus + "/ForbiddenKnowledge";
    private MelonPreferences_Entry<string> _priority;

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _priority = c.CreateEntry("priority", RecommendedOrders.ForbiddenKnowledge,
            "Priority", "Forbidden knowledge upgrades in buy order. Unlisted ones are bought after, cheapest first.");
        RecommendedOrders.Adopt(c, _priority);
    }

    private static double Tomes()
    {
        var counters = Ui.Find(F + "/counters");
        if (counters == null) return 0;
        for (var i = 0; i < counters.childCount; i++)
        {
            var c = counters.GetChild(i);
            if (c.gameObject.activeInHierarchy && c.name.Contains("TomeOfPower"))
                return Ui.NumberOf(c.Find("quantity"));
        }

        return 0;
    }

    public override IEnumerator Execute()
    {
        BubbleQuietUntil = DateTime.Now.AddMinutes(20);
        NextRunTime = DateTime.Now.AddHours(4);
        yield return Ui.OpenGuildBuilding("forbiddenKnowledge");
        yield return Ui.WaitFor(F);
        if (!Ui.Visible(F)) yield break;

        foreach (var god in new[] { "ledra", "yamanoth", "kramatak" })
        {
            var tab = F + "/submenuButtons/" + god;
            if (!Ui.Clickable(tab)) continue;
            yield return Ui.Click(tab, 1.2f);
            if (Tomes() <= 0) continue;

            var nodes = Ui.VisibleChildren(F + "/attributes")
                .Where(n => n.name.StartsWith("forbiddenKnoweledgeUpgrade")).ToList();
            yield return NodeBuyer.Run(nodes, new NodeBuyer.Layout
            {
                Preview = P.Popups + "/ForbiddenKnowledgePreview/bg",
                Name = "innerBg/upgradeName", Level = "innerBg/upgradeLevelText",
                Buy = "innerBg/normal/buyUpgradeButton", Cost = "innerBg/normal/buyUpgradeButton/layout/cost",
                Close = "closeButton"
            }, Tomes, _priority.Value, scope: "forbidden/" + god,
                retrySoon: () =>
                {
                    NextRunTime = DateTime.Now.AddMinutes(2);
                    BubbleQuietUntil = NextRunTime;
                });
        }

        yield return Ui.Click(F + "/closeButton");
    }
}

public class ScarabGameTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.ScarabGame;

    protected override string NotificationPath => P.Notifications + "/ScarabGame";
    protected override bool UseScheduledTime => true;

    private const string S = P.Menus + "/ScarabGame";
    private const string H = S + "/helpCanvas";
    private const string V = P.Menus + "/PharaohsVault";
    private const string Coins = V + "/counters/currencyInteraction (AncientCoin)/quantity";
    private MelonPreferences_Entry<bool> _play;
    private MelonPreferences_Entry<bool> _allowPharaoh;
    private MelonPreferences_Entry<bool> _vault;
    private MelonPreferences_Entry<bool> _releaseBeasts;
    private ScarabAutoPlay _autoPlay;
    private const string ReleaseButton = S + "/secondaryObjects/tablet/releaseBeast/releaseButton";
    private const string BeastPopup = S + "/releaseTheBeastPopup";

    internal bool OpensVault => IsEnabled && _vault.Value;

    internal override void OnStopped()
    {
        _autoPlay?.Dispose();
        _autoPlay = null;
    }

    public override int MinimumLevel => LevelRequirements.ScarabGameShop;

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _play = c.CreateEntry("play", true, "Play Scarab's Game", "Spins with Noble's tokens, or Pharaoh's tokens when explicitly enabled. Never buys tokens or spends gems.");
        _allowPharaoh = c.CreateEntry("allow_pharaoh_tokens", false, "Use Pharaoh's Tokens",
            "Also spend available Pharaoh's tokens on Scarab spins. Off by default; never buys more tokens.");
        _vault = c.CreateEntry("open_vault", true, "Open Pharaoh's Vault", "Opens the vault whenever you have enough ancient coins.");
        _releaseBeasts = c.CreateEntry("release_beasts", true, "Release Beasts",
            "When all the sigils are collected, presses Release to get the beast. It costs nothing but the sigils.");
    }

    private static bool DedicatedVaultTaskEnabled => BotManager.AllTasks
        .OfType<PharaohsVaultTask>()
        .Any(task => task.IsEnabled);

    private static double Balance(Il2Cpp.CurrencyCode code)
    {
        var currencies = Il2Cpp.GameInitialize.HandlerLoader?.currencyHandler?.currencies;
        return currencies != null && currencies.TryGetValue(code, out var currency) && currency != null
            ? currency.amount
            : double.NaN;
    }

    /// <summary>
    ///     Token and ancient coin balances are readable without the Tavern. With nothing to spin with and no coin
    ///     for the vault, the two-hourly run would only open the Scarab screen to read "balance 0" and leave
    ///     (issue #12: "scarab schedule runs every few hours for no reason even if you have no tokens"). Any
    ///     balance that cannot be read means a normal run.
    /// </summary>
    internal override bool SkipWithoutScreen()
    {
        if (Ui.Visible(S) || Ui.Visible(V)) return false;

        var vault = ScarabVaultPolicy.ShouldCheck(_vault.Value, DedicatedVaultTaskEnabled, afterScarabPlay: false);
        var noble = _play.Value ? Balance(Il2Cpp.CurrencyCode.NoblesToken) : 0;
        var pharaoh = _play.Value && _allowPharaoh.Value ? Balance(Il2Cpp.CurrencyCode.PharaohsToken) : 0;
        var coins = vault ? Balance(Il2Cpp.CurrencyCode.AncientCoin) : 0;
        if (!double.IsFinite(noble) || !double.IsFinite(pharaoh) || !double.IsFinite(coins)) return false;
        if (noble >= 1 || pharaoh >= 1 || coins >= 1) return false;

        NextRunTime = DateTime.Now.AddMinutes(30);
        BubbleQuietUntil = NextRunTime;
        var checkedBalances = new List<string>();
        if (_play.Value) checkedBalances.Add($"Noble's tokens {noble}");
        if (_play.Value && _allowPharaoh.Value) checkedBalances.Add($"Pharaoh's tokens {pharaoh}");
        if (vault) checkedBalances.Add($"ancient coins {coins}");
        var reading = checkedBalances.Count > 0 ? string.Join(", ", checkedBalances) : "spins and vault are off";
        Logger.Debug($"[Scarab] Nothing to spend ({reading}); Tavern not opened. Next check {NextRunTime:HH:mm}.");
        return true;
    }

    public override IEnumerator Execute()
    {
        BubbleQuietUntil = DateTime.Now.AddMinutes(20);
        NextRunTime = DateTime.Now.AddHours(2);
        yield return Ui.OpenTownBuilding("tavern");
        yield return Ui.Click(P.Popups + "/TavernSelection/bg/scarabGame", 2.5f);
        if (!Ui.Visible(S))
        {
            yield return Ui.LeaveTavern();
            yield break;
        }

        yield return ReleaseBeast();
        var vaultOn = ScarabVaultPolicy.ShouldCheck(_vault.Value, DedicatedVaultTaskEnabled, afterScarabPlay: true);
        // Spins pay out ancient coins. With the vault on, the coins are looked at after every spin and the vault is
        // opened as soon as it can be, then the spins go on (issue #23: "scarab still does not look at the Ancient
        // Coins after each spin if pharao's vault can be opened").
        for (var round = 0; round < 20; round++)
        {
            var vaultReady = false;
            if (_play.Value && Ui.Visible(S))
            {
                _autoPlay = new ScarabAutoPlay(() => IsEnabled && _play.Value, () => _allowPharaoh.Value,
                    vaultOn ? PharaohsVaultTask.CanOpen : null, _releaseBeasts.Value ? BeastReady : null);
                yield return _autoPlay.Execute();
                vaultReady = _autoPlay.VaultReady;
                var beastReady = _autoPlay.BeastReady;
                if (_autoPlay.ResumeSoon)
                {
                    NextRunTime = DateTime.Now.AddMinutes(1);
                    BubbleQuietUntil = NextRunTime;
                }
                OnStopped();
                if (beastReady)
                {
                    yield return ReleaseBeast();
                    if (BeastReady()) break; // the release did not go through; spins wait for a later visit
                    if (!vaultReady) continue;
                }
            }

            var opened = 0;
            if (vaultOn && Ui.Visible(S) && Ui.Clickable(H + "/actionButtons/pharaohVault"))
            {
                yield return Ui.Click(H + "/actionButtons/pharaohVault", 1.5f);
                yield return PharaohsVaultTask.OpenAvailableVaults(count => opened = count);
                if (Ui.Visible(V)) yield return Ui.Click(V + "/closeButton", 1f);
            }

            // Spin on only when the spins paused for the vault and it really opened.
            if (!vaultReady || opened == 0 || !IsEnabled || !BotManager.IsRunning) break;
        }

        yield return ReleaseBeast();
        if (Ui.Visible(S)) yield return Ui.Click(S + "/closeButton");
        yield return Ui.LeaveTavern();
    }

    internal static bool BeastReady()
    {
        var mech = Il2Cpp.GameInitialize.MenuLoader?.ScarabGameMech;
        return mech != null && Ui.Visible(S) && mech.CanCraftBeast();
    }

    /// <summary>
    ///     Issue #23: "scarab does not collect a beast if you get all sigils". With every sigil collected the game
    ///     shows Release on the tablet; pressing it turns the sigils into the beast. Nothing else is spent.
    /// </summary>
    private IEnumerator ReleaseBeast()
    {
        if (!_releaseBeasts.Value || !BeastReady() || !Ui.Clickable(ReleaseButton)) yield break;
        var released = false;
        yield return Ui.ClickUntil(Ui.Find(ReleaseButton), () => !BeastReady() || Ui.Visible(BeastPopup),
            value => released = value, "release the beast", 2f);
        if (!released)
        {
            Logger.Warning("[Scarab] Release made no visible change; the beast was left for a later visit.");
            yield break;
        }
        Logger.Info("[Scarab] All sigils collected; released the beast.");
        // The release plays an animation, then shows the beast. Wait it out and close whatever it left open.
        yield return Ui.WaitUntil(() => !Ui.Visible(BeastPopup) || Ui.Visible(P.RewardsClose), _ => { }, 8f);
        yield return Ui.CloseRewards();
        if (Ui.Visible(BeastPopup))
        {
            Il2Cpp.GameInitialize.MenuLoader?.ScarabGameMech?.BeastPopupSetState(false);
            yield return new WaitForSeconds(1f);
        }
        if (Ui.Visible(BeastPopup))
            Logger.Warning("[Scarab] The beast popup is still open; leaving it for the screen cleanup.");
    }

}

public class ScarabMilestonesTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.ScarabGame;

    protected override string NotificationPath => P.Notifications + "/ScarabGameMilestones";

    private const string S = P.Menus + "/ScarabGame";
    private const string V = P.Menus + "/PharaohsVault";

    public override int MinimumLevel => LevelRequirements.ScarabGameShop;

    public override IEnumerator Execute()
    {
        BubbleQuietUntil = DateTime.Now.AddMinutes(20);
        NextRunTime = DateTime.Now.AddHours(6);
        const string popup = ScarabMilestoneClaims.Popup;
        if (!Ui.Visible(popup) && !Ui.Visible(V) && !Ui.Visible(S) && Ui.Clickable(NotificationPath))
            yield return Ui.Click(NotificationPath, 1.5f);
        if (!Ui.Visible(popup))
        {
            if (!Ui.Visible(V))
            {
                if (!Ui.Visible(S))
                {
                    if (!Ui.Visible(P.Popups + "/TavernSelection")) yield return Ui.OpenTownBuilding("tavern");
                    yield return Ui.Click(P.Popups + "/TavernSelection/bg/scarabGame", 2.5f);
                }
                yield return Ui.Click(S + "/helpCanvas/actionButtons/pharaohVault", 1.5f);
            }
            yield return Ui.Click(V + "/rightSideUI/milestones", 1.5f);
        }

        var claimed = 0;
        yield return ScarabMilestoneClaims.Run(count => claimed = count);
        if (Ui.Visible(popup)) yield return Ui.Click(popup + "/closeButton", 0.8f);
        if (claimed > 0 && !Ui.Visible(popup) && !Ui.Visible(P.RewardsClose) && Ui.Visible(V) &&
            BotManager.AllTasks.Any(t => t is PharaohsVaultTask && t.IsEnabled || t is ScarabGameTask s && s.OpensVault))
            yield return PharaohsVaultTask.OpenAvailableVaults();
        if (Ui.Visible(V)) yield return Ui.Click(V + "/closeButton", 0.8f);
        if (Ui.Visible(S)) yield return Ui.Click(S + "/closeButton");
        yield return Ui.LeaveTavern();
    }
}

/// <summary>
///     Handles the reward bubbles that have no dedicated task yet: clicks the bubble, presses only free
///     claim/collect buttons in whatever opens (never anything with a price), then closes it. Each opened screen is
///     also saved by the screen mapper so a full task can be written for it later.
/// </summary>
public class BubbleRewardsTask : BotTask
{
    private const string PreviousDefaultBubbles =
        "SignIn,LockerRewards,PiratesPrize,HallOfHeroes,TowerOfSouls,Prophet,Mercenaries,AncientArtifact," +
        "TalentAvailable,GuardianEvolution,GuardianRarity,WarMachinesRarity,WarmachineUnlocked," +
        "ScarabGameBeastRelease,UnlockLedra,UnlockYamanoth,UnlockKramatak,BattleLive";
    private const string DefaultBubbles = PreviousDefaultBubbles + ",ChaosRiftSupplies,GuardianHolyUpgrade";

    private static readonly Regex FreeButton =
        new(@"^(claim|collect|free|getfree|claimall|claimbutton|collectbutton|claimallbutton|collectall|purchasefreebutton)", RegexOptions.IgnoreCase);

    private MelonPreferences_Entry<string> _bubbles;
    // A bubble that opened nothing free is left alone for a while instead of being reopened every 10 minutes.
    private static readonly Dictionary<string, DateTime> Quiet = new();

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _bubbles = c.CreateEntry("bubbles", DefaultBubbles,
            "Bubbles", "Notification bubbles to open for free rewards (comma-separated bubble names).");
        if (_bubbles.Value == PreviousDefaultBubbles) _bubbles.Value = DefaultBubbles;
    }

    internal override IEnumerable<string> HandledNotificationNames => BubbleNames();

    protected override bool IsNotificationVisibleCore()
    {
        if (!IsEnabled || DateTime.Now < BubbleQuietUntil) return false;

        return BubbleNames().Any(name =>
            (!Quiet.TryGetValue(name, out var until) || DateTime.Now >= until) &&
            Ui.Visible(P.Notifications + "/" + name));
    }

    private IEnumerable<string> BubbleNames()
    {
        var ownedByEnabledTasks = BotManager.AllTasks
            .Where(task => task != this && task.IsEnabled)
            .SelectMany(task => task.HandledNotificationNames)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return (_bubbles?.Value ?? string.Empty).Split(',')
            .Select(s => s.Trim())
            .Where(s => s.Length > 0 && !ownedByEnabledTasks.Contains(s));
    }

    // Every lit bubble and who answers it, so one that nobody handles shows up in the log by name.
    private void LogLitBubbles()
    {
        try
        {
            var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var task in BotManager.AllTasks)
                if (task != this)
                    foreach (var n in task.HandledNotificationNames)
                        owners[n] = task.SectionTitle + (task.IsEnabled ? "" : " (disabled)");
            var mine = (_bubbles?.Value ?? string.Empty).Split(',').Select(s => s.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var lit = Ui.VisibleChildren(P.Notifications).Select(t => t.name).ToList();
            var parts = lit.Select(n => owners.TryGetValue(n, out var o) ? $"{n}->{o}"
                : mine.Contains(n) ? $"{n}->Bubble Rewards" : $"{n}->UNHANDLED");
            Logger.Info($"[Bubbles] Lit now ({lit.Count}): {string.Join(", ", parts)}");
        }
        catch (Exception e)
        {
            Logger.Debug($"[Bubbles] Could not list lit bubbles: {e.Message}");
        }
    }

    private static HashSet<int> OpenRoots()
    {
        var set = new HashSet<int>();
        foreach (var root in new[] { P.Menus, P.Popups, P.Events })
            foreach (var t in Ui.VisibleChildren(root))
                set.Add(t.GetInstanceID());
        return set;
    }

    private static HashSet<int> ActiveFreeClaimButtons()
    {
        var set = new HashSet<int>();
        foreach (var root in new[] { P.Menus, P.Popups, P.Events })
        {
            var container = Ui.Find(root);
            if (container == null) continue;

            foreach (var button in container.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                if (button != null && button.enabled && button.interactable &&
                    button.gameObject.activeInHierarchy && IsClaimButton(button.transform) &&
                    !HasPrice(button.transform))
                    set.Add(button.GetInstanceID());
        }

        return set;
    }

    private static UnityEngine.UI.Button FindNewFreeClaimButton(HashSet<int> existing, HashSet<int> attempted)
    {
        foreach (var root in new[] { P.Menus, P.Popups, P.Events })
        {
            var container = Ui.Find(root);
            if (container == null) continue;

            foreach (var button in container.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                if (button != null && button.enabled && button.interactable &&
                    button.gameObject.activeInHierarchy && IsClaimButton(button.transform) &&
                    !existing.Contains(button.GetInstanceID()) && !attempted.Contains(button.GetInstanceID()) &&
                    !HasPrice(button.transform))
                {
                    attempted.Add(button.GetInstanceID());
                    return button;
                }
        }

        return null;
    }

    private static bool IsClaimButton(Transform b)
    {
        if (FreeButton.IsMatch(b.name)) return true;
        if (!string.Equals(b.name, "purchasePremiumButton", StringComparison.OrdinalIgnoreCase)) return false;

        var inPiratesPrize = false;
        for (var t = b.parent; t != null; t = t.parent)
            if (string.Equals(t.name, "piratesPrize", StringComparison.OrdinalIgnoreCase))
            {
                inPiratesPrize = true;
                break;
            }

        var labels = b.GetComponentsInChildren<Il2CppTMPro.TMP_Text>()
            .Select(tmp => (tmp.text ?? "").Trim())
            .Where(text => text.Length > 0)
            .ToArray();
        return PiratePrizeClaimPolicy.IsSafePaidClaim(b.name, inPiratesPrize, labels, HasPrice(b));
    }

    private static bool HasPrice(Transform b)
    {
        foreach (var tmp in b.GetComponentsInChildren<Il2CppTMPro.TMP_Text>())
        {
            var s = tmp.text ?? "";
            if (s.Contains('$') || s.Contains('€') || s.Contains('£')) return true;
        }

        return false;
    }

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddMinutes(10);
        LogLitBubbles();
        foreach (var name in BubbleNames())
        {
            var path = P.Notifications + "/" + name;
            if (!Ui.Visible(path)) continue;
            if (Quiet.TryGetValue(name, out var until) && DateTime.Now < until) continue;

            var before = OpenRoots();
            var buttonsBefore = ActiveFreeClaimButtons();
            yield return new Firebot.GameModel.Primitives.GameNotificationButton(path).Click();
            yield return new WaitForSeconds(2f);

            var opened = new List<Transform>();
            foreach (var root in new[] { P.Menus, P.Popups, P.Events })
                opened.AddRange(Ui.VisibleChildren(root).Where(t => !before.Contains(t.GetInstanceID())));

            var clicked = 0;
            var changed = 0;
            var attempted = new HashSet<int>();
            for (var pass = 0; pass < 10; pass++)
            {
                var button = FindNewFreeClaimButton(buttonsBefore, attempted);
                if (button == null) break;

                yield return Ui.Click(button.transform, 1.5f, $"{name}: {button.name}");
                clicked++;

                var deadline = Time.unscaledTime + 2f;
                while (Time.unscaledTime < deadline && button != null && button.gameObject.activeInHierarchy &&
                       button.enabled && button.interactable)
                    yield return new WaitForSeconds(0.2f);
                if (button == null || !button.gameObject.activeInHierarchy || !button.enabled || !button.interactable)
                    changed++;

                yield return Ui.CloseRewards();
            }

            Logger.Info($"[Bubbles] {name}: opened {(opened.Count == 0 ? "no new top-level screen" : string.Join(", ", opened.Select(o => o.name)))}; " +
                        $"clicked {clicked} free claim button(s); {changed} button(s) became unavailable afterward (reward not independently verified).");
            Quiet[name] = DateTime.Now.Add(clicked == 0 ? TimeSpan.FromHours(3) : TimeSpan.FromMinutes(1));

            // Close what the bubble opened, newest first.
            foreach (var screen in opened.AsEnumerable().Reverse())
            {
                if (!screen.gameObject.activeInHierarchy) continue;
                var close = screen.Find("closeButton") ?? screen.Find("bg/closeButton");
                if (close != null) yield return Ui.Click(close, 0.8f);
            }
        }
    }
}

public class PharaohsVaultTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.ScarabGame;

    protected override string NotificationPath => P.Notifications + "/PharaohsVault";

    private const string S = P.Menus + "/ScarabGame";
    private const string V = P.Menus + "/PharaohsVault";
    private const string Coins = V + "/counters/currencyInteraction (AncientCoin)/quantity";

    public override int MinimumLevel => LevelRequirements.ScarabGameShop;

    public override IEnumerator Execute()
    {
        BubbleQuietUntil = DateTime.Now.AddMinutes(20);
        NextRunTime = DateTime.Now.AddHours(6);
        yield return Ui.OpenTownBuilding("tavern");
        yield return Ui.Click(P.Popups + "/TavernSelection/bg/scarabGame", 2.5f);
        yield return Ui.Click(S + "/helpCanvas/actionButtons/pharaohVault", 1.5f);
        yield return OpenAvailableVaults();

        if (Ui.Visible(V)) yield return Ui.Click(V + "/closeButton", 0.8f);
        if (Ui.Visible(S)) yield return Ui.Click(S + "/closeButton");
        yield return Ui.LeaveTavern();
    }

    /// <summary>The last opening cost read on the vault screen; 0 until the vault was seen once.</summary>
    private static double _lastCost;

    /// <summary>
    ///     Whether the vault can be opened, read without opening any screen: the game's own check, or else the ancient
    ///     coins from the game's currency data against the last opening cost seen.
    /// </summary>
    internal static bool CanOpen()
    {
        try
        {
            var mech = Il2Cpp.GameInitialize.MenuLoader?.PharaohsVaultMech;
            if (mech != null) return mech.CanOpenAtLeast1();
        }
        catch (Exception ex)
        {
            Logger.Debug($"[Pharaoh's Vault] The game's vault check failed ({ex.Message}); using the coin count.");
        }

        var currencies = Il2Cpp.GameInitialize.HandlerLoader?.currencyHandler?.currencies;
        return _lastCost > 0 && currencies != null &&
               currencies.TryGetValue(Il2Cpp.CurrencyCode.AncientCoin, out var coins) && coins != null &&
               coins.amount >= _lastCost;
    }

    internal static IEnumerator OpenAvailableVaults(Action<int> result = null)
    {
        var opened = 0;
        for (var n = 0; n < 10 && Ui.Visible(V); n++)
        {
            var cost = Ui.NumberAt(V + "/openButton/layout/costText");
            var before = Ui.NumberAt(Coins);
            if (cost <= 0)
            {
                Logger.Warning("[Pharaoh's Vault] Could not read the opening cost; stopping.");
                break;
            }

            _lastCost = cost;

            if (before < cost)
            {
                Logger.Info($"[Pharaoh's Vault] Need {cost} ancient coins; have {before}. No opening attempted.");
                break;
            }

            var confirmed = false;
            yield return Ui.ClickUntil(Ui.Find(V + "/openButton"),
                () => Ui.NumberAt(Coins) < before,
                value => confirmed = value, "Pharaoh's Vault", 4f, 3f);
            if (!confirmed)
            {
                Logger.Warning("[Pharaoh's Vault] Ancient coin balance did not decrease; stopping to avoid retrying.");
                break;
            }

            opened++;
            yield return Ui.CloseRewards();
            if (Ui.MissingCurrency) break;
        }

        Logger.Info($"[Pharaoh's Vault] Confirmed {opened} opening(s).");
        result?.Invoke(opened);
    }
}

/// <summary>
///     Seasonal event exchange (e.g. Trick or Treat "Pumpkin exchange" in the Witch's hut): buys the items you list,
///     in order, with the event currency only, up to each item's limit.
/// </summary>
public class EventExchangeTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.EventManager;

    private MelonPreferences_Entry<string> _priority;
    private MelonPreferences_Entry<int> _keep;

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _priority = c.CreateEntry("priority", RecommendedOrders.EventExchange,
            "Items To Buy", "Event exchange items to buy, in order (comma-separated). Items not listed are never bought.");
        RecommendedOrders.Adopt(c, _priority);
        _keep = c.CreateEntry("keep_currency", 0, "Event Currency To Keep", "Event currency to leave unspent.");
    }

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(3);
        yield return Ui.OpenTownBuilding("event");
        yield return new WaitForSeconds(1.5f);

        var shop = Ui.VisibleChildren(P.Events).FirstOrDefault(e => e.name.Contains("Shop"));
        if (shop == null)
        {
            Logger.Info("[EventExchange] No event shop open (no seasonal event right now?).");
            yield break;
        }

        // Open the exchange tab (the one whose name ends in "Exchange").
        var tabs = shop.Find("bg/submenuButtons");
        if (tabs != null)
            for (var i = 0; i < tabs.childCount; i++)
                if (tabs.GetChild(i).name.EndsWith("Exchange", StringComparison.OrdinalIgnoreCase))
                {
                    yield return Ui.Click(tabs.GetChild(i), 1.2f);
                    break;
                }

        Transform counter = null;
        var counters = shop.Find("bg/counters");
        if (counters != null && counters.childCount > 0) counter = counters.GetChild(0).Find("quantity");
        double Have() => counter == null ? 0 : Ui.NumberOf(counter);

        var items = new List<Transform>();
        var subs = shop.Find("bg/submenus");
        if (subs != null)
            foreach (var sub in Ui.VisibleChildren(GetPath(subs)))
            {
                var content = sub.Find("scrollView/viewport/content");
                if (content == null) continue;
                for (var i = 0; i < content.childCount; i++)
                    if (content.GetChild(i).gameObject.activeInHierarchy) items.Add(content.GetChild(i));
            }

        var order = (_priority.Value ?? "").Split(',').Select(s => s.Trim().ToLowerInvariant()).Where(s => s.Length > 0).ToList();
        var purchased = 0;
        var stopBuying = false;
        foreach (var want in order)
        {
            var item = items.FirstOrDefault(it => Ui.Text(it.Find("itemName")).Trim().ToLowerInvariant() == want);
            if (item == null) continue;
            var buy = item.Find("purchaseButton");
            var itemPurchases = 0;
            for (; itemPurchases < 40; itemPurchases++)
            {
                var cost = Ui.NumberOf(buy?.Find("purchaseCost"));
                var m = Regex.Match(Ui.Text(item.Find("remainingQuantity")) ?? "", @"(\d+)\s*/\s*(\d+)");
                if (m.Success && int.Parse(m.Groups[1].Value) >= int.Parse(m.Groups[2].Value)) break;
                if (cost <= 0 || Have() - _keep.Value < cost || !Ui.Clickable(buy)) break;
                var before = Have();
                var confirmed = false;
                yield return Ui.ClickUntil(buy, () => PurchaseObservation.Decreased(before, Have()),
                    value => confirmed = value, "event exchange: " + want, 1.2f, 3f);
                if (!confirmed)
                {
                    Logger.Warning($"[EventExchange] {want}: event currency did not decrease; stopping purchases.");
                    stopBuying = true;
                    break;
                }

                purchased++;
                yield return Ui.CloseRewards();
                if (Ui.MissingCurrency) yield break;
            }

            if (stopBuying) break;
            var remaining = Regex.Match(Ui.Text(item.Find("remainingQuantity")) ?? "", @"(\d+)\s*/\s*(\d+)");
            var itemMaxed = remaining.Success && int.Parse(remaining.Groups[1].Value) >= int.Parse(remaining.Groups[2].Value);
            var nextCost = Ui.NumberOf(buy?.Find("purchaseCost"));
            var available = buy != null && buy.gameObject.activeInHierarchy;
            var action = PriorityTier.AfterPass(itemMaxed, available, itemPurchases >= 40,
                Ui.Clickable(buy), nextCost, Have() - _keep.Value);
            if (action != PriorityTierAction.Advance)
            {
                if (action == PriorityTierAction.RetrySoon) NextRunTime = DateTime.Now.AddMinutes(2);
                Logger.Info($"[EventExchange] Holding at {want}: cost {nextCost}, have {Have() - _keep.Value}. Lower tiers stay untouched.");
                break;
            }
        }

        var close = shop.Find("bg/closeButton");
        if (close != null) yield return Ui.Click(close, 0.8f);
        Logger.Info($"[EventExchange] Confirmed {purchased} purchase(s).");
    }

    private static string GetPath(Transform t)
    {
        var parts = new List<string>();
        for (var x = t; x != null; x = x.parent) parts.Insert(0, x.name);
        return string.Join("/", parts);
    }
}

/// <summary>Battle pass (Path of Glory): claims every free-track reward that is ready. Never touches the golden pass.</summary>
public class BattlePassTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.BattlePass;

    private const string B = P.Popups + "/BattlePass/bg";
    private const string Scroll = B + "/submenus/rewards/bg/scrollView";

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddHours(3);
        yield return Ui.Click(P.Battle + "/bottomSideUIDesktop/pathOfGloryButton", 2f);
        if (!Ui.Visible(B)) yield break;
        yield return Ui.Click(B + "/submenuButtons/rewards", 1.5f);

        var rewardNotification = B + "/submenuButtons/rewards/notification";
        var notificationFound = Ui.Find(rewardNotification) != null;
        if (!BattlePassPolicy.ShouldScanRewards(notificationFound, Ui.Visible(rewardNotification)))
        {
            Logger.Info("[BattlePass] No free rewards are ready; skipped scrolling the reward track.");
            yield return Ui.Click(B + "/closeButton");
            yield break;
        }

        var rect = Ui.Find(Scroll)?.GetComponent<UnityEngine.UI.ScrollRect>();
        var content = Ui.Find(Scroll + "/viewport/content/layout");
        var claimed = 0;
        var unconfirmed = 0;
        var stalled = false;
        for (var step = 0; step <= 20 && content != null && !stalled; step++)
        {
            if (rect != null) rect.horizontalNormalizedPosition = step / 20f;
            yield return new WaitForSeconds(0.4f);
            for (var i = 0; i < content.childCount; i++)
            {
                if (stalled) break;
                var claim = content.GetChild(i).Find("freeBg/glowOutlineFree/rewardRoot/claimButton");
                if (!Ui.Clickable(claim)) continue;
                var rewardWasVisible = Ui.Visible(P.RewardsClose);
                var confirmed = false;
                yield return Ui.ClickUntil(claim,
                    () => !Ui.Clickable(claim) || (!rewardWasVisible && Ui.Visible(P.RewardsClose)),
                    value => confirmed = value, "battle pass free reward", 1.2f);
                yield return Ui.CloseRewards();
                if (confirmed) claimed++;
                else
                {
                    unconfirmed++;
                    stalled = true;
                }
            }
        }

        Logger.Info($"[BattlePass] Free reward controls changed for {claimed} reward(s); {unconfirmed} claim(s) unconfirmed. " +
                    "Reward receipt is not independently verified.");
        yield return Ui.Click(B + "/closeButton");
    }
}

/// <summary>
///     Opens the chests in the Bag (gear, jewel and celestial chests). A chest is opened only when it costs nothing but
///     itself: the preview must show no requirement and the open button must carry the chest's own icon.
/// </summary>
public class OpenChestsTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.InventoryBag;

    private const string Bag = P.Battle + "/bottomSideUIDesktop/menuButtons/inventoryButtonUI";
    private const string Inv = P.Menus + "/Inventory";
    private const string InventoryTitle = Inv + "/titleText";
    private const string Content = Inv + "/submenus/items/ScrollView/Viewport/Content";
    private const string Preview = P.Popups + "/ChestOpenPreview/bg";
    private const string Opening = P.Menus + "/ChestOpening";
    private const string NewItems = P.Popups + "/NewItem";
    private const string MysteryBoxId = MysteryBoxOpener.ItemId;
    private MelonPreferences_Entry<bool> _openMysteryBoxes;
    // The game's own chest codes (GearChestCode, JewelChestCode, CelestialChestCode). A chest whose tile shows a
    // requirement (gear power, campaign stars, Oracle level) is kept by the requirement check below.
    private static readonly string[] ChestIds =
    {
        "Common", "Uncommon", "Rare", "Epic", "Legendary", "Mythic", "Titan", "Angel",
        "Wooden", "Iron", "Golden", "Diamond", "Opal", "Emerald", "Platinum", "Bloodstone",
        "Comet", "Lunar", "Solar", "Nebula", "Cosmic", "Galaxy", "Stellar", "Constellation",
        "oraclesGift"
    };
    // Oracle's gift has its own preview screen with the same opening options (screen map OraclesGiftOpenPreview).
    private const string OraclesGiftId = "oraclesGift";
    private const string OraclesGiftPreview = P.Popups + "/OraclesGiftOpenPreview/bg";

    private static string PreviewFor(string chestName) =>
        string.Equals(chestName, OraclesGiftId, StringComparison.OrdinalIgnoreCase) ? OraclesGiftPreview : Preview;

    private static readonly HashSet<string> SupportedChests = new(ChestIds, StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MelonPreferences_Entry<bool>> _open = new(StringComparer.OrdinalIgnoreCase);
    protected override bool EnabledByDefault => true;

    // Keyed by the chest tile's object name in the game (its ID), never by the displayed text.
    protected override void OnConfigure(MelonPreferences_Category c)
    {
        foreach (var id in ChestIds)
            _open[id] = c.CreateEntry("open_" + id.ToLowerInvariant(), true,
                id == OraclesGiftId ? "Open Oracle's Gifts" : "Open " + id + " Chests",
                "Tick to let the bot open this chest type (game id: " + id + "). Untick to keep them.");
        _openMysteryBoxes = c.CreateEntry("open_mysterybox", true, "Open Mystery Boxes",
            "Tick to let the bot open the free Mystery Boxes in your Bag. Untick to keep them.");
        _keepForDaily = c.CreateEntry("keep_one_for_daily", true, "Keep One For Daily Quest",
            "Guide tip: leaves one chest unopened so tomorrow's \"open chests\" daily quest always has one.");
    }

    private MelonPreferences_Entry<bool> _keepForDaily;

    public override IEnumerator Execute()
    {
        NextRunTime = DateTime.Now.AddMinutes(20);
        var skip = _open.Where(kv => !kv.Value.Value).Select(kv => kv.Key.ToLowerInvariant()).ToHashSet();
        yield return Ui.Click(Bag, 1.5f);
        yield return Ui.WaitFor(Inv);
        if (!Ui.Visible(Inv))
        {
            Logger.Warning("[Chests] Bag did not open; no chests were processed.");
            yield break;
        }

        if (!string.Equals(Ui.Text(InventoryTitle), "Chests", StringComparison.OrdinalIgnoreCase))
            yield return Ui.Click(Inv + "/submenuButtons/chests", 1.2f);
        yield return Ui.WaitFor(Content);
        if (!Ui.Visible(Content))
        {
            Logger.Warning("[Chests] Chest inventory did not appear; no chests were processed.");
            yield return Ui.Click(Inv + "/closeButton");
            yield break;
        }

        var opened = 0;
        var foundChest = false;
        var kept = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            var chest = Ui.VisibleChildren(Content).FirstOrDefault(t =>
                SupportedChests.Contains(t.name) && !skip.Contains(t.name.ToLowerInvariant()) &&
                Ui.NumberOf(t.Find("quantity")) > 0 && Ui.Clickable(t));
            if (chest == null)
            {
                if (!foundChest) Logger.Info("[Chests] No eligible clickable chest found; none opened.");
                break;
            }

            foundChest = true;
            var name = chest.name;
            var beforeQuantity = Ui.NumberOf(chest.Find("quantity"));
            var preview = PreviewFor(name);
            yield return Ui.Click(chest, 1.2f);
            yield return Ui.WaitFor(preview, 2f);
            if (!Ui.Visible(preview))
            {
                Logger.Info($"[Chests] Button click on {name} showed no preview; sending a pointer click.");
                Ui.PointerClick(chest);
                yield return Ui.WaitFor(preview, 4f);
            }

            if (!Ui.Visible(preview))
            {
                Logger.Warning($"[Chests] Clicking {name} did not open its preview; stopping.");
                break;
            }

            if (Ui.Visible(preview + "/chestRequirementBg"))
            {
                Logger.Info($"[Chests] {name} has a requirement; keeping it.");
                skip.Add(name.ToLowerInvariant());
                kept[name] = "requirement";
                yield return Ui.Click(preview + "/closeButton", 0.6f);
                continue;
            }

            // Keep one chest for the next daily quest: only the last eligible stack is touched, and it is opened
            // in steps that always leave at least one behind.
            var options = new[] { "openxMax", "openx10", "openx1" };
            // Oracle's gifts are not counted for the daily quest: they neither keep one back nor stop a plain chest
            // from being the one that is kept.
            if (_keepForDaily?.Value == true && PreviewFor(name) == Preview)
            {
                var others = Ui.VisibleChildren(Content).Count(t => t.name != name &&
                    !string.Equals(t.name, OraclesGiftId, StringComparison.OrdinalIgnoreCase) &&
                    SupportedChests.Contains(t.name) && !skip.Contains(t.name.ToLowerInvariant()) &&
                    Ui.NumberOf(t.Find("quantity")) > 0);
                if (others == 0)
                {
                    var plan = ChestKeep.Options(beforeQuantity);
                    if (plan.Length == 0)
                    {
                        Logger.Info($"[Chests] Keeping the last {name} chest for tomorrow's daily quest.");
                        skip.Add(name.ToLowerInvariant());
                        kept[name] = "saved for the daily quest";
                        yield return Ui.Click(preview + "/closeButton", 0.6f);
                        continue;
                    }
                    options = plan;
                }
            }

            Transform open = null;
            for (var attempt = 0; attempt < 20 && open == null; attempt++)
            {
                foreach (var option in options)
                {
                    var b = Ui.Find(preview + "/openingOptions/" + option);
                    if (Ui.Clickable(b) && b.Find("chestIcon") != null && b.Find("chestIcon").gameObject.activeInHierarchy)
                    {
                        open = b;
                        break;
                    }
                }

                if (open == null) yield return new WaitForSeconds(0.25f);
            }

            if (open == null)
            {
                Logger.Info($"[Chests] {name} has no safe free opening option; keeping it.");
                skip.Add(name.ToLowerInvariant());
                kept[name] = "no safe free opening option";
                yield return Ui.Click(preview + "/closeButton", 0.6f);
                continue;
            }

            var quantity = Ui.Text(open.Find("quantity"));
            yield return Ui.Click(open, 2f, $"request opening {name} chest {quantity}");
            if (Ui.MissingCurrency) break;
            yield return Ui.WaitFor(Opening);
            if (!Ui.Visible(Opening))
            {
                Logger.Warning($"[Chests] The {name} open request did not show a reward screen; stopping.");
                break;
            }

            Logger.Info($"[Chests] Reward screen appeared for {name} chest selection {quantity}.");

            // Skip the animation, then close the reward screen.
            for (var w = 0; w < 30 && Ui.Visible(Opening) && !Ui.Clickable(Opening + "/closeButton"); w++)
            {
                if (Ui.Clickable(Opening + "/background")) yield return Ui.Click(Opening + "/background", 0.5f);
                else yield return new WaitForSeconds(0.5f);
            }

            if (Ui.Clickable(Opening + "/closeButton")) yield return Ui.Click(Opening + "/closeButton", 1f);
            if (Ui.Visible(preview)) yield return Ui.Click(preview + "/closeButton", 0.6f);

            // Gear drops raise a "New items" popup whose Equip button is also its close button.
            for (var n = 0; n < 5 && Ui.Visible(NewItems); n++)
            {
                Logger.Info($"[Chests] Closing the New items popup after {name} chests.");
                yield return Ui.Click(NewItems + "/bg/closeButton", 1f);
            }

            var updateDeadline = Time.unscaledTime + 5f;
            while (Time.unscaledTime < updateDeadline)
            {
                var current = Ui.Find(Content + "/" + name);
                if (current == null || !current.gameObject.activeInHierarchy ||
                    Ui.NumberOf(current.Find("quantity")) < beforeQuantity) break;
                yield return new WaitForSeconds(0.25f);
            }

            var updatedChest = Ui.Find(Content + "/" + name);
            var afterQuantity = updatedChest != null && updatedChest.gameObject.activeInHierarchy
                ? Ui.NumberOf(updatedChest.Find("quantity"))
                : 0;
            if (afterQuantity >= beforeQuantity)
            {
                Logger.Warning($"[Chests] {name} quantity did not decrease after its reward screen; stopping to avoid retrying.");
                break;
            }

            opened++;
            Logger.Info($"[Chests] Confirmed {name} quantity decreased from {beforeQuantity} to {afterQuantity}.");
        }

        var remaining = Ui.VisibleChildren(Content)
            .Where(t => SupportedChests.Contains(t.name) && !skip.Contains(t.name.ToLowerInvariant()) &&
                        Ui.NumberOf(t.Find("quantity")) > 0)
            .ToList();
        var owned = Ui.VisibleChildren(Content)
            .Where(t => Ui.NumberOf(t.Find("quantity")) > 0)
            .ToList();
        if (remaining.Count > 0)
            Logger.Warning($"[Chests] Stopped with eligible supported chests remaining: {string.Join(", ", remaining.Select(t => $"{t.name} x{Ui.NumberOf(t.Find("quantity"))}"))}.");
        else
            Logger.Info("[Chests] Verified no eligible supported chests remain.");
        if (kept.Count > 0)
            Logger.Info($"[Chests] Kept chests: {string.Join(", ", kept.Select(kv => $"{kv.Key} ({kv.Value})"))}.");
        var configuredSkips = owned.Where(t =>
                (skip.Contains(t.name.ToLowerInvariant()) && !kept.ContainsKey(t.name)) ||
                (_openMysteryBoxes?.Value == false && t.name == MysteryBoxId))
            .Select(t => $"{t.name} x{Ui.NumberOf(t.Find("quantity"))}").ToList();
        if (configuredSkips.Count > 0)
            Logger.Info($"[Chests] Left unopened by configured keep list: {string.Join(", ", configuredSkips)}.");
        var unsupported = owned.Where(t => !SupportedChests.Contains(t.name) && t.name != MysteryBoxId)
            .Select(t => $"{t.name} x{Ui.NumberOf(t.Find("quantity"))}").ToList();
        if (unsupported.Count > 0)
            Logger.Info($"[Chests] Left unopened because the chest type is unsupported: {string.Join(", ", unsupported)}.");

        if (_openMysteryBoxes?.Value == true && Ui.Visible(Content)) yield return MysteryBoxOpener.Open(Content);

        if (Ui.Visible(Inv)) yield return Ui.Click(Inv + "/closeButton");
        Logger.Info($"[Chests] Confirmed {opened} chest opening(s).");
    }

}

/// <summary>
///     After a lost boss fight the game keeps farming the stage until someone presses "Boss". This presses it again
///     every few minutes, once the heroes have had time to level. Losing costs nothing.
///     <para>
///         Every boss fight is followed to its end, both the bot's own presses and the fights the game starts itself
///         after clearing a stage's waves, and the result is logged (issue #12). With Stage Fallback on (issue #6) a
///         lost boss, a wave at any stage that takes too long to clear, and (optionally) a highest stage whose waves
///         take too long to reach the boss all step back the configured distance (issue #23). The next try comes after "Minutes Between Tries".
///     </para>
/// </summary>
public class BossRetryTask : BotTask
{
    private const string Fight = P.Battle + "/rightSideUI/fightBossButton";
    private const string FightTop = P.Battle + "/topSideUI/fightBossButton";
    private const string StageProgression = P.Battle + "/topSideUI/stageProgression";
    private const string BossTimer = StageProgression + "/bossTimerProgressBarBg";
    private const string GoBackStage = StageProgression + "/goBackStage";
    private const string GoForthStage = StageProgression + "/goForthStage";
    private const string LeaveTop = StageProgression + "/leaveBossButton";
    private const string LeaveSide = P.Battle + "/leftSideUI/leaveBossButton";
    private const float LeaveSearchSeconds = 30f;
    private const float SampleIntervalSeconds = 0.25f;
    private const float FullScanIntervalSeconds = 2f;
    private const int StageLogSeconds = 10;
    private const int SteppingTimeoutSeconds = 60;
    private MelonPreferences_Entry<int> _minutes;
    private MelonPreferences_Entry<bool> _fallback;
    private MelonPreferences_Entry<int> _fallbackStages;
    private MelonPreferences_Entry<int> _fallbackSeconds;
    private MelonPreferences_Entry<int> _legacyFallbackMinutes;
    private MelonPreferences_Entry<bool> _fallbackSecondsMigrated;
    private MelonPreferences_Entry<bool> _climbBack;
    private readonly WaveTimeoutTracker _waveTimer = new();
    private readonly StageTimeoutTracker _reachTimer = new();
    private MelonPreferences_Entry<int> _reachSeconds;
    private bool _reachTimedOut;
    private readonly BossFightWatch _watch = new();
    private bool _fellBack;
    private int _lastAttemptStage;
    private int _lostBossStage;
    private int _climbedToStage;
    private bool _waveTimedOut;
    private bool _selfRequested;
    private DateTime _retryDueAt;
    private bool _stepping;
    private DateTime _steppingSince;
    private bool _sampling;
    private float _nextSampleAt;
    private float _nextFullScanAt;
    private int _loggedStage;
    private DateTime _lastStageLogAt;
    private bool _lastBossFight;
    private bool _waveReadWarned;
    private int _waitingWavesLoggedStage;
    private bool _noControlLogged;
    private bool _fightMissingLogged;
    private readonly MenuButtonWatch _covered = new();
    private bool _movedFightLogged;
    private int _leaveHookedId;
    private float _nextLeaveHookAt;
    private float _nextLeaveSearchAt;
    private bool _leaveHookFailed;
    // When the player last pressed Leave. A lost-looking result within 30 seconds of it is a fight the player left,
    // even when the press came before the bot had started watching that fight.
    private DateTime _leavePressedAt = DateTime.MinValue;
    private UnityEngine.Events.UnityAction _leaveAction;
    protected override bool EnabledByDefault => true;

    /// <summary>Pressing "Boss" works with a menu open, so the player's screen is never closed for it.</summary>
    internal override bool NeedsCleanScreen => false;

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        _minutes = c.CreateEntry("every_minutes", 1, "Minutes Between Tries", "How long to farm before trying the boss again.");
        _fallback = c.CreateEntry("stage_fallback", false, "Stage Fallback",
            "After a lost boss or an uncleared wave, step back to farm, then try again after " +
            "Minutes Between Tries. Default: off.");
        _fallbackStages = c.CreateEntry("fallback_stages", 3, "Stages To Fall Back",
            "How many stages to step back. 1 to 20. Default: 3.");
        _legacyFallbackMinutes = c.CreateEntry("fallback_minutes", 1, "Previous Max Minutes Per Wave",
            "Kept to convert the previous setting to seconds.", is_hidden: true);
        _fallbackSeconds = c.CreateEntry("fallback_seconds", 60, "Max Seconds Per Wave",
            "Fall back Stages To Fall Back if one wave is not cleared within this time, also on the stage a fallback " +
            "landed on. Each cleared wave starts the clock again. Your highest (boss) stage uses Max Seconds To " +
            "Reach Boss instead. 0 = off. " +
            "Up to 14400 seconds. Default: 60.");
        _fallbackSecondsMigrated = c.CreateEntry("fallback_seconds_migrated", false, "Fallback Seconds Migrated",
            "Kept by the bot.", is_hidden: true);
        if (!_fallbackSecondsMigrated.Value)
        {
            _fallbackSeconds.Value = WaveTimeoutTracker.LegacyMinutesToSeconds(_legacyFallbackMinutes.Value);
            _fallbackSecondsMigrated.Value = true;
            c.SaveToFile();
        }
        _reachSeconds = c.CreateEntry("reach_boss_seconds", 0, "Max Seconds To Reach Boss",
            "Fall back Stages To Fall Back if the waves of your highest stage take longer than this to get to the " +
            "boss (slow waves usually mean a lost boss). 0 = off. Up to 14400 seconds. Default: 0.");
        _climbBack = c.CreateEntry("climb_back", true, "Climb Back After Fallback",
            "After a fall back, return to your highest stage with the next-stage arrow before pressing Boss. " +
            "Only applies after the bot itself fell back. Default: on.");
    }

    /// <summary>
    ///     Four times a second while the bot runs: logs stage changes, follows boss fights to their end, and times the
    ///     wave at your highest stage. A lost boss or a timed-out wave asks the scheduler to run this task next.
    /// </summary>
    internal override void OnFrameUpdate()
    {
        if (!BotManager.IsRunning || !IsEnabled)
        {
            if (_sampling) StopSampling();
            return;
        }

        if (Time.unscaledTime < _nextSampleAt) return;
        _nextSampleAt = Time.unscaledTime + SampleIntervalSeconds;
        _sampling = true;
        var now = DateTime.Now;
        if (_stepping && now - _steppingSince > TimeSpan.FromSeconds(SteppingTimeoutSeconds)) _stepping = false;

        var stageKnown = PlayerStats.TryGetCurrentStage(out var stage);
        var bossFight = BossFightRunning(out var timer, out var flag);
        if (stageKnown) LogStageChange(stage, now);
        if (bossFight != _lastBossFight)
        {
            _lastBossFight = bossFight;
            Logger.Debug($"[Boss Retry] Boss fight {(bossFight ? "started" : "ended")} at stage " +
                         $"{(stageKnown ? stage.ToString() : "?")} (boss timer {timer}, game flag {flag}).");
        }

        WatchBossFight(stageKnown, stage, bossFight, now);
        TimeWave(stageKnown, stage, bossFight, now);
        HookLeaveButton();
    }

    /// <summary>
    ///     Listens to the game's "Leave" button. Leaving a boss fight looks just like losing it (the stage stays and
    ///     "Boss" comes back up), so a fight the player left made the bot fall back (issue #12). The bot never presses
    ///     Leave itself, so a press is always the player.
    /// </summary>
    private void HookLeaveButton()
    {
        if (_leaveHookFailed || Time.unscaledTime < _nextLeaveHookAt) return;
        _nextLeaveHookAt = Time.unscaledTime + FullScanIntervalSeconds;
        try
        {
            // Issue #23 (0.7.99 follow-up): "using Leave while bossfight again counts as lost". The battle screen
            // has a Leave button at the top and one at the side, and only the first one found was watched, which
            // could be the hidden one. Every Leave button is watched now.
            var buttons = new List<Transform>();
            foreach (var path in new[] { LeaveTop, LeaveSide })
            {
                var t = Ui.Find(path);
                if (t != null && !buttons.Contains(t)) buttons.Add(t);
            }
            foreach (var t in SearchLeaveButtons())
                if (!buttons.Contains(t)) buttons.Add(t);
            if (_leaveAction == null) _leaveAction = (Action)OnLeavePressed;
            var ids = 0;
            foreach (var leave in buttons)
            {
                if (leave == null || !leave.TryGetComponent(out Button button)) continue;
                // Removed and added again each time, so the listener comes back if the game resets its listeners.
                button.onClick.RemoveListener(_leaveAction);
                button.onClick.AddListener(_leaveAction);
                ids = unchecked(ids * 31 + button.GetInstanceID());
            }
            if (ids == 0 || ids == _leaveHookedId) return;
            _leaveHookedId = ids;
            Logger.Debug($"[Boss Retry] Watching {buttons.Count} Leave button(s) on the battle screen.");
        }
        catch (Exception e)
        {
            _leaveHookFailed = true;
            Logger.Warning($"[Boss Retry] Could not watch the game's Leave button, so leaving a boss fight yourself " +
                           $"may count as a lost boss. {e.GetType().Name}: {e.Message}");
        }
    }

    private readonly List<Transform> _foundLeaveButtons = new();

    private List<Transform> SearchLeaveButtons()
    {
        if (Time.unscaledTime < _nextLeaveSearchAt) return _foundLeaveButtons;
        _nextLeaveSearchAt = Time.unscaledTime + LeaveSearchSeconds;
        _foundLeaveButtons.Clear();
        var root = Ui.Find(P.Battle);
        if (root == null) return _foundLeaveButtons;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name.StartsWith("leaveBoss", StringComparison.OrdinalIgnoreCase)) _foundLeaveButtons.Add(t);
        return _foundLeaveButtons;
    }

    private void OnLeavePressed()
    {
        try
        {
            _leavePressedAt = DateTime.Now;
            _watch.PlayerLeft();
            _lastAttemptStage = 0;
            Logger.Debug($"[Boss Retry] Leave pressed during the boss fight at stage {_watch.Stage}.");
        }
        catch
        {
            // A game callback: never let it throw into the game's button handler.
        }
    }

    private void StopSampling()
    {
        _sampling = false;
        _nextSampleAt = 0f;
        _watch.Clear();
        _waveTimer.Reset();
        _waveTimedOut = false;
        _reachTimer.Reset();
        _reachTimedOut = false;
        _stepping = false;
        _loggedStage = 0;
        _lastBossFight = false;
    }

    /// <summary>
    ///     Odin asked for every stage change in the log (issue #12). Quick runs of stages are merged into one line
    ///     every 10 s, and the bot's own arrow presses are already logged as they are made.
    /// </summary>
    private void LogStageChange(int stage, DateTime now)
    {
        if (_loggedStage <= 0 || _stepping)
        {
            _loggedStage = stage;
            return;
        }

        if (stage == _loggedStage || now - _lastStageLogAt < TimeSpan.FromSeconds(StageLogSeconds)) return;
        var line = $"[Stage] {_loggedStage} -> {stage}";
        if (PlayerStats.TryGetMaxStage(out var max) && stage < max) line += $" (highest {max})";
        if (_fallback?.Value == true) Logger.Info(line);
        else Logger.Debug(line);
        _loggedStage = stage;
        _lastStageLogAt = now;
    }

    /// <summary>
    ///     Whether a boss fight is on. The boss timer above the stage number shows only during one; when the battle's
    ///     top bar is not on screen the game's own flag answers instead.
    /// </summary>
    private static bool BossFightRunning(out string timer, out string flag)
    {
        var flagRead = PlayerStats.TryGetBossWaveActive(out var active);
        flag = flagRead ? active ? "on" : "off" : "unread";
        var bar = Ui.Find(StageProgression);
        var bossTimer = bar != null && bar.gameObject.activeInHierarchy ? Ui.Find(BossTimer) : null;
        if (bossTimer == null)
        {
            timer = "not on screen";
            return flagRead && active;
        }

        var shown = bossTimer.gameObject.activeInHierarchy;
        timer = shown ? "shown" : "hidden";
        return shown;
    }

    private void WatchBossFight(bool stageKnown, int stage, bool bossFight, DateTime now)
    {
        if (!_watch.Active && bossFight && stageKnown) _watch.FightSeen(stage, now);
        if (!_watch.Active) return;
        var fightUp = _watch.Started && !bossFight && stageKnown && stage == _watch.Stage && FightUp(true);
        var result = _watch.Observe(stageKnown, stage, bossFight, fightUp, now, out var gaveUp);
        if (result == BossResult.NotBeaten && (now - _leavePressedAt).TotalSeconds is >= 0 and < 30)
            result = BossResult.Left;
        if (result != BossResult.Pending) OnBossResult(result, stage);
        else if (gaveUp) OnBossGaveUp(stage);
    }

    /// <summary>
    ///     Logs how a boss fight ended. A lost fight, the bot's own or the game's at your highest stage, makes the
    ///     fallback run right away instead of at the next try.
    /// </summary>
    private void OnBossResult(BossResult result, int stageNow)
    {
        var stage = _watch.Stage;
        var attempt = _watch.Attempt;
        var head = attempt > 0
            ? $"[Boss Retry] Attempt {attempt} at stage {stage}: "
            : $"[Boss Retry] The game's own boss fight at stage {stage}: ";
        var line = head + result switch
        {
            BossResult.Beaten => $"boss beaten (now at stage {stageNow}).",
            BossResult.NotBeaten => "boss not beaten.",
            BossResult.Left => "you left the fight, so it does not count as a lost boss.",
            _ => $"result unknown; the stage is now {stageNow}."
        };
        if (attempt > 0 || result is BossResult.NotBeaten or BossResult.Left || stage == _climbedToStage)
            Logger.Info(line);
        else Logger.Debug(line);
        if (stage == _climbedToStage) _climbedToStage = 0;
        if (result == BossResult.Left && attempt > 0) BossAttemptTracker.Forget(stage);
        // The game fights the boss by itself once the waves are cleared, so with Stage Fallback and Climb Back the
        // bot rarely presses Boss. Those lost fights are tries too, or Temple Prestige's boss tries stayed at 0
        // (issue #23). The bot's own presses are counted when it presses.
        if (result == BossResult.NotBeaten && attempt == 0 && BossAttemptPolicy.CountsGameFight(stage,
                PlayerStats.TryGetMaxStage(out var highest) ? highest : 0))
            BossAttemptTracker.RecordAttempt(stage);

        if (result == BossResult.NotBeaten && _fallback?.Value == true &&
            (attempt > 0 || PlayerStats.TryGetMaxStage(out var max) && stage >= max))
        {
            _lostBossStage = stage;
            RunSoon();
        }

        if (attempt > 0 || _lastAttemptStage == stage) _lastAttemptStage = 0;
        _watch.Clear();
    }

    /// <summary>
    ///     A watch with no result is dropped. A press of the bot keeps its stage, so a "Boss" button still up at the
    ///     same stage at the next try counts as a lost boss, as before.
    /// </summary>
    private void OnBossGaveUp(int stageNow)
    {
        var head = _watch.Attempt > 0
            ? $"[Boss Retry] Attempt {_watch.Attempt} at stage {_watch.Stage}: "
            : $"[Boss Retry] The game's own boss fight at stage {_watch.Stage}: ";
        var line = head + (_watch.Started
            ? $"no result after {BossFightWatch.GiveUpSeconds} s; the stage is now {stageNow}."
            : $"no boss fight was seen within {BossFightWatch.StartSeconds} s of the press.");
        if (_watch.Attempt > 0) Logger.Info(line);
        else Logger.Debug(line);
        _watch.Clear();
    }

    /// <summary>
    ///     Times the wave the battle is on, at any stage (issue #23), by the game's wave counter and its wave-cleared
    ///     event; and, with Max Seconds To Reach Boss, the climb through the waves of your highest stage. Boss fights
    ///     are not timed. Before 0.7.97 only the highest stage was timed, and not at all until the next try after a
    ///     fallback, so a climb started early from F2 was never timed.
    /// </summary>
    private void TimeWave(bool stageKnown, int stage, bool bossFight, DateTime now)
    {
        var waveOn = _fallback?.Value == true && _fallbackSeconds.Value > 0;
        var reachOn = _fallback?.Value == true && _reachSeconds.Value > 0;
        if (!waveOn) _waveTimedOut = false;
        if (!reachOn) _reachTimedOut = false;
        if (!waveOn && !reachOn)
        {
            _waveTimer.Reset();
            _reachTimer.Reset();
            return;
        }

        if (!stageKnown || !PlayerStats.TryGetCurrentWave(out var wave, out var farming))
        {
            _waveTimer.Reset();
            _reachTimer.Reset();
            if (stageKnown && !_waveReadWarned)
            {
                _waveReadWarned = true;
                Logger.Warning("[Boss Retry] The wave could not be read, so Max Seconds Per Wave and Max Seconds To " +
                               "Reach Boss are paused. Fallback after a lost boss still works.");
            }

            return;
        }

        if (_stepping)
        {
            // The bot's own arrow presses change the stage several times a second; time the stage it ends on.
            _waveTimer.Reset();
            _reachTimer.Reset();
            return;
        }

        var maxKnown = PlayerStats.TryGetMaxStage(out var max);
        var waveTimed = waveOn && StageFallbackPolicy.TimesWave(stage, farming, bossFight, WaveClears.Ready,
            maxKnown ? max : 0);
        if (_waveTimer.Observe(stage, wave, waveTimed, now, _fallbackSeconds.Value, WaveClears.Count) && !_waveTimedOut)
        {
            _waveTimedOut = true;
            RunSoon();
        }

        var reachTimed = reachOn && maxKnown &&
                         StageFallbackPolicy.TimesReachBoss(stage, max, farming, bossFight);
        if (_reachTimer.Observe(stage, reachTimed, now, _reachSeconds.Value) && !_reachTimedOut)
        {
            _reachTimedOut = true;
            RunSoon();
        }
    }

    private void RunSoon()
    {
        _selfRequested = true;
        RequestRunNow();
    }

    private void BeginStepping()
    {
        _stepping = true;
        _steppingSince = DateTime.Now;
    }

    /// <summary>Whether the "Boss" button is up. The thorough check also scans for a moved button, at most every 2 s.</summary>
    private bool FightUp(bool thorough)
    {
        if (Ui.Clickable(Fight) || Ui.Clickable(FightTop)) return true;
        if (!thorough || Time.unscaledTime < _nextFullScanAt) return false;
        _nextFullScanAt = Time.unscaledTime + FullScanIntervalSeconds;
        return Ui.Clickable(FindFightButton());
    }

    public override IEnumerator Execute()
    {
        var now = DateTime.Now;
        var interval = Math.Max(1, _minutes.Value);
        // A run asked for by a lost boss or a timed-out wave only falls back; the next press waits for its time.
        var due = !_selfRequested || now >= _retryDueAt;
        _selfRequested = false;
        if (due) _retryDueAt = now.AddMinutes(interval);
        NextRunTime = _retryDueAt;
        _stepping = false;
        var stageKnown = PlayerStats.TryGetCurrentStage(out var stage);
        var bossFight = BossFightRunning(out _, out _);

        // Read on the flag's own run, from the tracker that raised it: a wave cleared in between cancels it.
        var waveFlagged = _waveTimedOut;
        _waveTimedOut = false;
        var waveTimedOut = waveFlagged && stageKnown && _waveTimer.IsTimedOut(stage, now, _fallbackSeconds.Value);
        if (waveFlagged) _waveTimer.Reset();
        var reachFlagged = _reachTimedOut;
        _reachTimedOut = false;
        var reachTimedOut = reachFlagged && stageKnown && _reachTimer.IsTimedOut(stage, now, _reachSeconds.Value);
        if (reachFlagged) _reachTimer.Reset();

        if (_lostBossStage > 0 && stageKnown && stage != _lostBossStage) _lostBossStage = 0;
        var lostStage = _lostBossStage > 0 ? _lostBossStage : due && !_watch.Active ? _lastAttemptStage : 0;
        var fightUp = !bossFight && Ui.Clickable(FindFightButton());
        var reason = stageKnown
            ? StageFallbackPolicy.Decide(_fallback.Value, stage, lostStage, fightUp, waveTimedOut, bossFight,
                reachTimedOut)
            : StageFallbackReason.None;
        if (reason != StageFallbackReason.None)
        {
            var target = StageFallbackPolicy.Target(stage, _fallbackStages.Value, reason);
            Logger.Info(reason switch
            {
                StageFallbackReason.LostBoss => $"[Boss Retry] Lost the boss at stage {stage}; falling back to stage {target}.",
                StageFallbackReason.ReachBoss => $"[Boss Retry] The waves of stage {stage} did not reach the boss " +
                                                 $"within {_reachSeconds.Value} seconds; falling back to stage {target}.",
                _ => $"[Boss Retry] A wave at stage {stage} was not cleared within {_fallbackSeconds.Value} seconds; " +
                     $"falling back to stage {target}."
            });
            var reached = stage;
            BeginStepping();
            yield return FallBack(stage, target, value => reached = value);
            _stepping = false;
            _lastAttemptStage = 0;
            _lostBossStage = 0;
            if (reached < stage)
            {
                _waveTimer.Reset();
                _reachTimer.Reset();
                _fellBack = true;
                _retryDueAt = DateTime.Now.AddMinutes(interval);
                NextRunTime = _retryDueAt;
                Logger.Info($"[Boss Retry] Now farming stage {reached}; next try in {interval} minute(s)." +
                            (_fallbackSeconds.Value > 0
                                ? $" A wave here slower than {_fallbackSeconds.Value} seconds falls back again."
                                : ""));
                yield break;
            }
        }

        if (!due) yield break;

        var climbed = false;
        if (_fellBack && _climbBack.Value && stageKnown && PlayerStats.TryGetMaxStage(out var maxStage) &&
            stage < maxStage)
        {
            var forth = Ui.Find(GoForthStage);
            if (Ui.Clickable(forth))
            {
                Logger.Info($"[Boss Retry] Climbing back from stage {stage} to your highest stage {maxStage} before the boss.");
                BeginStepping();
                yield return StepStages(forth, stage, maxStage, true, _ => { });
                _stepping = false;
                climbed = true;
                if (PlayerStats.TryGetCurrentStage(out var after)) stage = after;
                yield return Ui.WaitUntil(() => FightUp(false), _ => { }, 3f);
                if (stage < maxStage)
                    Logger.Warning($"[Boss Retry] Could only climb back to stage {stage} of {maxStage}; trying the boss from there.");
            }
            else
                Logger.Warning($"[Boss Retry] You are at stage {stage} of {maxStage} but the next-stage arrow is not available.");
        }

        if (stageKnown && PlayerStats.TryGetMaxStage(out var maxNow) && stage >= maxNow) _fellBack = false;

        var fight = FindFightButton();
        if (!Ui.Clickable(fight) && BotScreenHidesFight(fight))
        {
            // Guild tasks keep the Guild screen open for the next Guild task, and Boss Retry, due every minute, often
            // runs before the idle cleanup closes it (issue #12 follow-up: "button hidden, open menus: TownGuild"
            // right after Arcane Crystal). It is the bot's screen, not the player's, so close it and look again.
            yield return Watchdog.ForceClearAll("before Boss Retry");
            fight = FindFightButton();
        }

        if (!Ui.Clickable(fight))
        {
            // A fight already on, the bot's or the game's own, is followed by the watch and logged when it ends.
            if (BossFightRunning(out _, out _))
            {
                _covered.Report(true, Time.unscaledTime);
                yield break;
            }

            // The game shows "Boss" only while it farms after a lost fight. While it still clears a stage's waves it
            // fights the boss itself afterwards (issue #12: right after a climb back, before that fight).
            var hidden = fight == null || !fight.gameObject.activeInHierarchy;
            var open = string.Join(", ", Ui.VisibleChildren(P.Menus).Select(c => c.name));
            var progressing = PlayerStats.TryGetCurrentWave(out _, out var farming) && !farming;
            if (stageKnown && hidden && (open.Length == 0 || progressing))
            {
                _covered.Report(true, Time.unscaledTime);
                if (_waitingWavesLoggedStage != stage)
                {
                    _waitingWavesLoggedStage = stage;
                    var line = $"[Boss Retry] Stage {stage}: the waves are still being cleared, so there is no Boss " +
                               "button; the game fights the boss itself after them and its result will be logged.";
                    if (climbed)
                    {
                        _climbedToStage = stage;
                        Logger.Info(line);
                    }
                    else Logger.Debug(line);
                }

                yield break;
            }

            // A full screen hides the side bar's Boss button. That screen is usually one a task left for the
            // watchdog to close a moment later, or one the player has open (both warned before, a false alarm), so
            // only a screen that keeps covering the button for minutes is worth a warning.
            if (hidden && open.Length > 0)
            {
                var at = Time.unscaledTime;
                var minutes = (int)(_covered.StuckSeconds(at) / 60);
                if (_covered.Report(false, at) == MenuButtonWatch.Outcome.Stuck)
                    Logger.Warning($"[Boss Retry] No boss try for {minutes} minutes: {open} stays open over the " +
                                   "Boss button. Close it and the tries carry on.");
                else
                    Logger.Debug($"[Boss Retry] The Boss button is behind {open}; trying again next time.");
                yield break;
            }

            // Silent before: with a menu open the button may be hidden or disabled, and nothing said so (issue #10).
            _covered.Report(true, Time.unscaledTime);
            if (!_fightMissingLogged)
            {
                _fightMissingLogged = true;
                Logger.Warning("[Boss Retry] The Boss button is not available, so no try was made " +
                               $"(button {(fight == null ? "missing" : fight.gameObject.activeInHierarchy ? "visible but disabled" : "hidden")}, " +
                               $"open menus: {(open.Length == 0 ? "none" : open)}). Attach your log to a GitHub issue if this repeats.");
            }

            yield break;
        }

        _fightMissingLogged = false;
        _covered.Report(true, Time.unscaledTime);
        _waitingWavesLoggedStage = 0;
        if (!_movedFightLogged && fight != Ui.Find(Fight))
        {
            _movedFightLogged = true;
            Logger.Info($"[Boss Retry] The Boss button is not in the side bar; using '{(fight.parent != null ? fight.parent.name + "/" : "")}{fight.name}'.");
        }

        if (!stageKnown)
            Logger.Warning("[Boss Retry] Stage data unavailable; this retry will not count toward prestige.");
        else
        {
            // Watched before the click, so a fight that starts and ends quickly is still seen.
            _lastAttemptStage = stage;
            _watch.Pressed(stage, BossAttemptTracker.RecordAttempt(stage), DateTime.Now);
        }

        yield return Ui.Click(fight, 1f, stageKnown ? $"fight boss at stage {stage}" : "fight boss (stage unavailable)");
    }

    /// <summary>
    ///     The Boss button is hidden behind a screen the bot left open (a task's hub, kept for the next task), with the
    ///     player not using the game and no fight on. The Upgrades panel moves the button instead of hiding it.
    /// </summary>
    private static bool BotScreenHidesFight(Transform fight)
        => (fight == null || !fight.gameObject.activeInHierarchy) &&
           Ui.VisibleChildren(P.Menus).Any() &&
           !BotManager.PlayerScreenOpen && !BotManager.PlayerBusy &&
           !BotActions.AutoUpgrade.OwnsMenu &&
           !BossFightRunning(out _, out _);

    /// <summary>
    ///     The "Boss" button. It normally sits in the right side bar, but with the Upgrades panel open the game moves
    ///     it to the top bar (issue #12: "button missing, open menus: Upgrades"). So: those two paths first, then any
    ///     button named like it on the battle screen or the menu canvas.
    /// </summary>
    private static Transform FindFightButton()
    {
        var usual = Ui.Find(Fight);
        if (Ui.Clickable(usual)) return usual;
        var top = Ui.Find(FightTop);
        if (Ui.Clickable(top)) return top;
        var hidden = usual ?? top;
        foreach (var rootPath in new[] { P.Battle, P.Canvas })
        {
            var root = Ui.Find(rootPath);
            if (root == null) continue;
            foreach (var t in root.GetComponentsInChildren<Transform>(false))
            {
                if (t == null) continue;
                var name = t.name.ToLowerInvariant();
                if (!name.Contains("fightboss") && !(name.Contains("boss") && name.Contains("fight"))) continue;
                if (Ui.Clickable(t)) return t;
                hidden ??= t;
            }
        }

        return hidden;
    }

    /// <summary>
    ///     Presses the battle screen's previous-stage control until the target is reached. Each press must lower
    ///     the live stage, read from the game itself, or the fallback stops: an unrecognised control is never
    ///     pressed twice.
    /// </summary>
    private IEnumerator FallBack(int stage, int target, Action<int> reached)
    {
        var control = FindPreviousStageControl();
        if (control == null)
        {
            if (!_noControlLogged)
            {
                _noControlLogged = true;
                Logger.Warning("[Boss Retry] Stage Fallback could not find a previous-stage control on the battle " +
                               "screen; pressing Boss instead. Press F9 on the battle screen and attach the screen map " +
                               "to a GitHub issue so it can be supported.");
            }

            reached(stage);
            yield break;
        }

        yield return StepStages(control, stage, target, false, reached);
    }

    /// <summary>
    ///     Presses a stage arrow until the live stage reaches the target, going down (previous-stage arrow) or up
    ///     (next-stage arrow). Every press must move the stage, or it stops.
    /// </summary>
    private IEnumerator StepStages(Transform control, int stage, int target, bool up, Action<int> reached)
    {
        var current = stage;
        for (var press = 0; press < Math.Abs(stage - target) * 2 && (up ? current < target : current > target); press++)
        {
            // Right after a step the game can leave the arrow switched off for a moment while the stage changes. Wait
            // for it instead of stopping after one stage (issue #10: 2 stages asked, 1 taken).
            var ready = Ui.Clickable(control);
            if (!ready)
                yield return Ui.WaitUntil(() => Ui.Clickable(control), value => ready = value, 3f);
            if (!ready)
            {
                Logger.Warning($"[Boss Retry] '{control.name}' stayed unavailable; the stage change stopped at {current}.");
                break;
            }

            var before = current;
            yield return Ui.Click(control, 1f, up ? $"next stage ({before} to {before + 1})" : $"previous stage ({before} to {before - 1})");
            var changed = false;
            yield return Ui.WaitUntil(() => PlayerStats.TryGetCurrentStage(out var now) && (up ? now > before : now < before),
                value => changed = value, 2f);

            // The arrow is a hold-to-repeat control (RepeatAction): the game may listen for the pointer going
            // down and up, not for Button.onClick. Try a real press, then a short hold, before giving up.
            if (!changed)
            {
                Ui.PointerClick(control);
                yield return Ui.WaitUntil(() => PlayerStats.TryGetCurrentStage(out var now) && (up ? now > before : now < before),
                    value => changed = value, 2f);
                if (changed) Logger.Info("[Boss Retry] The stage arrow answers a pointer press.");
            }

            if (!changed)
            {
                yield return Ui.PointerHold(control, 0.6f);
                yield return Ui.WaitUntil(() => PlayerStats.TryGetCurrentStage(out var now) && (up ? now > before : now < before),
                    value => changed = value, 3f);
                if (changed) Logger.Info("[Boss Retry] The stage arrow answers a pointer hold.");
            }

            if (!changed || !PlayerStats.TryGetCurrentStage(out current) || (up ? current <= before : current >= before))
            {
                Logger.Warning($"[Boss Retry] '{control.name}' did not change the stage; the stage change stopped at {before}.");
                current = before;
                break;
            }
        }

        reached(current);
    }

    /// <summary>
    ///     The battle screen's own "previous stage" arrow. First by name (it has to say both that it goes back and
    ///     that it is about the stage), then by position: the arrow sits next to the stage number, so the nearest
    ///     button to the left of the label that shows the current stage is the one.
    /// </summary>
    private static Transform FindPreviousStageControl()
    {
        var exact = Ui.Find(GoBackStage);
        if (Ui.Clickable(exact)) return exact;
        var root = Ui.Find(P.Battle);
        if (root == null) return null;
        Transform best = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(false))
        {
            if (t == null || !Ui.Clickable(t)) continue;
            var name = t.name.ToLowerInvariant();
            var parent = t.parent != null ? t.parent.name.ToLowerInvariant() : "";
            var back = name.Contains("previous") || name.Contains("prev") || name.Contains("back") ||
                       name.Contains("left") || name.Contains("down");
            var aboutStage = name.Contains("stage") || name.Contains("level") || name.Contains("wave") ||
                             parent.Contains("stage") || parent.Contains("level") || parent.Contains("wave");
            if (!back || !aboutStage || name.Contains("close")) continue;
            if (best == null || name.Contains("stage")) best = t;
        }

        return best ?? FindArrowBesideStageNumber(root);
    }

    private static Transform FindArrowBesideStageNumber(Transform root)
    {
        if (!PlayerStats.TryGetCurrentStage(out var stage)) return null;
        var label = FindStageLabel(root, stage);
        if (label == null) return null;
        var at = label.position;
        Transform best = null;
        var bestDistance = float.MaxValue;
        foreach (var t in root.GetComponentsInChildren<Transform>(false))
        {
            if (t == null || t == label || !Ui.Clickable(t)) continue;
            var name = t.name.ToLowerInvariant();
            if (name.Contains("fight") || name.Contains("boss") || name.Contains("close") || name.Contains("next") ||
                name.Contains("right") || name.Contains("up")) continue;
            if (!string.IsNullOrEmpty(FirstText(t))) continue; // an arrow carries no words
            var dx = at.x - t.position.x;
            var dy = Math.Abs(at.y - t.position.y);
            if (dx <= 0f || dy > dx) continue; // left of the number and roughly level with it
            var distance = dx + dy * 2f;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = t;
            }
        }

        return best;
    }

    /// <summary>The visible label that shows the current stage number (not a price, timer or other count).</summary>
    private static Transform FindStageLabel(Transform root, int stage)
    {
        Transform best = null;
        var bestLength = int.MaxValue;
        foreach (var t in root.GetComponentsInChildren<Transform>(false))
        {
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            var text = Ui.Text(t);
            if (string.IsNullOrEmpty(text) || text.Length > 16) continue;
            var matches = false;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"\d+"))
                if (int.TryParse(m.Value, out var n) && n == stage)
                    matches = true;
            if (!matches || text.Contains(":") || text.Contains("%") || text.Contains("/")) continue;
            if (text.Length < bestLength)
            {
                bestLength = text.Length;
                best = t;
            }
        }

        return best;
    }

    private static string FirstText(Transform button)
    {
        foreach (var t in button.GetComponentsInChildren<Transform>(false))
        {
            var text = Ui.Text(t);
            if (!string.IsNullOrEmpty(text)) return text;
        }

        return string.Empty;
    }
}
