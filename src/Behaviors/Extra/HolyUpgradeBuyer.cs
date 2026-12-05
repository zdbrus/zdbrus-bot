using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Firebot.Core;
using Il2Cpp;
using UnityEngine;
using Logger = Firebot.Core.Logger;

namespace Firebot.Behaviors.Extra;

internal static class HolyUpgradeBuyer
{
    private const string MQ = P.Menus + "/MagicQuarters";
    private const string Rift = MQ + "/submenus/bg/chaosRiftSubmenu";
    private const string Holy = Rift + "/holyDamageUpgrade/bg/upgradeButton";
    private const string HolyLevel = Rift + "/holyDamageUpgrade/bg/upgradeNumBg/upgradeNum";
    private const string Quantity = Rift + "/changeQuantityButton";
    private const string Orbs = MQ + "/counters/currencyInteraction (OrbOfLight)/quantity";
    private const string LockedGuardian = P.Popups + "/LockedGuardian";

    public static IEnumerator Run(string priorities, UncappedUpgradeMode mode, Action retrySoon)
    {
        var wanted = (priorities ?? string.Empty).Split(',')
            .Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (wanted.Count == 0) yield break;

        var guardians = new Dictionary<string, (Transform tile, Guardian guardian)>(StringComparer.OrdinalIgnoreCase);
        foreach (var tile in Ui.VisibleChildren(MQ + "/guardianList"))
        {
            var interaction = tile.GetComponent<GuardianInteractionSquare>();
            if (interaction != null && interaction.isEmpty) continue;
            var guardian = interaction?.guardian;
            if (guardian == null || string.IsNullOrWhiteSpace(guardian.guardianName))
            {
                Logger.Warning("[Chaos Rift] A guardian's identity is unreadable; holy upgrades were left untouched.");
                yield break;
            }
            guardians[guardian.guardianName] = (tile, guardian);
        }

        var balanced = mode == UncappedUpgradeMode.Balanced;
        var targets = new List<(Transform tile, Guardian guardian)>();
        foreach (var name in wanted)
        {
            if (!guardians.TryGetValue(name, out var target))
            {
                Logger.Warning($"[Chaos Rift] Guardian {name} was not found; lower priorities were left untouched.");
                if (balanced) yield break;
                break;
            }
            if (target.guardian.IsUnlocked.GetDecrypted()) targets.Add(target);
        }

        var done = 0;
        var unaffordable = new HashSet<string>();
        while (targets.Count > 0)
        {
            // The monthly holy upgrade count (not gold or training level) changes after every purchase.
            var lowest = balanced ? targets.Min(t => t.guardian.holyDamageUpgrades) : 0;
            var (tile, guardian) = balanced
                ? targets.FirstOrDefault(t => t.guardian.holyDamageUpgrades == lowest &&
                                              !unaffordable.Contains(t.guardian.guardianName))
                : targets[0];
            if (tile == null) break;
            var name = guardian.guardianName;
            bool Selected() => tile.Find("highlighted")?.gameObject.activeInHierarchy == true &&
                string.Equals(Ui.Text(MQ + "/guardianPreview/info/guardianName"), name, StringComparison.OrdinalIgnoreCase);
            if (!Selected())
            {
                var selected = false;
                yield return Ui.ClickUntil(tile, () => Ui.Visible(LockedGuardian) || Selected(),
                    value => selected = value, $"select guardian {name}", 1.2f);
                if (Ui.Visible(LockedGuardian))
                {
                    yield return Ui.Click(LockedGuardian + "/bg/closeButton", 0.8f);
                    targets.Remove((tile, guardian));
                    continue;
                }
                if (!selected) break;
            }
            if (!Ui.Visible(Rift))
                yield return Ui.Click(MQ + "/submenus/submenuButtons/chaosRift", 1.2f);
            if (!Selected() || !Ui.Visible(Rift))
            {
                Logger.Warning($"[Chaos Rift] Holy upgrades for {name} did not open; no further orbs spent.");
                break;
            }
            if (balanced)
            {
                for (var n = 0; n < 6 && !SingleQuantity() && Ui.Clickable(Quantity); n++)
                {
                    var before = Ui.Text(Quantity + "/text");
                    if (string.IsNullOrWhiteSpace(before)) break;
                    yield return Ui.Click(Quantity, 0.4f);
                    if (Ui.Text(Quantity + "/text") == before) break;
                }
                if (!SingleQuantity())
                {
                    Logger.Warning("[Chaos Rift] Could not confirm a single holy upgrade; no further orbs spent.");
                    break;
                }
            }
            var cost = Ui.NumberAt(Holy + "/layout/costText");
            var orbsBefore = Ui.NumberAt(Orbs);
            if (!double.IsFinite(cost) || cost <= 0 || !double.IsFinite(orbsBefore) || orbsBefore < 0)
            {
                Logger.Warning($"[Chaos Rift] {name}: holy upgrade cost or orb count is unreadable.");
                break;
            }
            if (orbsBefore < cost || !Ui.Clickable(Holy))
            {
                if (!balanced) break;
                unaffordable.Add(name);
                continue;
            }
            if (done == 10)
            {
                retrySoon();
                break;
            }
            var levelBefore = guardian.holyDamageUpgrades;
            var displayBefore = Ui.Text(HolyLevel);
            var upgraded = false;
            yield return Ui.ClickUntil(Ui.Find(Holy),
                () => guardian.holyDamageUpgrades > levelBefore || (!balanced &&
                      (PurchaseObservation.Decreased(orbsBefore, Ui.NumberAt(Orbs)) ||
                       PurchaseObservation.LevelIncreased(displayBefore, Ui.Text(HolyLevel)) ||
                       PurchaseObservation.ChangedPrice(cost, Ui.NumberAt(Holy + "/layout/costText")))),
                value => upgraded = value, "holy damage upgrade", 1.2f, 2f);
            if (!upgraded)
            {
                Logger.Warning($"[Chaos Rift] {name}: the holy upgrade was not confirmed.");
                break;
            }
            done++;
        }

        Logger.Info($"[Chaos Rift] Holy upgrades confirmed: {done}; orbs of light now {Ui.NumberAt(Orbs):0}.");
    }

    private static bool SingleQuantity() =>
        string.Equals(Ui.Text(Quantity + "/text"), "x1", StringComparison.OrdinalIgnoreCase) ||
        (!Ui.Visible(Quantity) && Ui.NumberAt(Holy + "/desc") == 1);
}
