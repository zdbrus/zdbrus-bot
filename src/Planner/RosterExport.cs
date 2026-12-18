using System.Collections.Generic;
using System;
using System.IO;
using System.Text;
using System.Text.Json;
using Il2Cpp;
using UnityEngine;

namespace Firebot.Planner;

/// <summary>
///     Snapshot of everything the War Machine Planner needs, read from the game's own data (never from the screen).
///     <para>
///         Runs on the main thread every few seconds and stores the result as a JSON string. The planner server hands
///         that string out from its own thread, so the game's objects are only ever touched here. Read-only: nothing
///         is written back to the game.
///     </para>
///     <para>
///         Besides the inputs (levels, rarities, jewels, crews) it copies the game's own finished numbers for each
///         machine (damage, health, armor, power with and without crew). The planner shows its math next to those, so
///         any formula that drifts from the game is visible at once.
///     </para>
/// </summary>
public static class RosterExport
{
    private const float Interval = 3f;
    private static float _next;
    private static string _lastError;

    /// <summary>Latest snapshot as JSON, or null before the first good read.</summary>
    public static string Json;

    /// <summary>When the snapshot was taken (UTC), for the page's "live" indicator.</summary>
    public static DateTime TakenUtc;

    public static void Tick()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Interval;
        if (!PlannerServer.HasClients) return; // nobody is looking: skip the work

        try
        {
            var json = Build();
            if (json != null) { Json = json; TakenUtc = DateTime.UtcNow; }
        }
        catch (Exception e)
        {
            var msg = $"{e.GetType().Name}: {e.Message}";
            if (msg != _lastError) Core.Logger.Warning($"[Planner] Roster read failed: {msg}");
            _lastError = msg;
        }
    }

    private static string Build()
    {
        if (!GameInitialize.HasGameLoaded()) return null;
        var loader = GameInitialize.HandlerLoader;
        if (loader == null) return null;
        var wmh = loader.warMachineHandler;
        var heroes = loader.heroServerHandler;
        if (heroes == null || !heroes.hasLoaded || heroes.heroesDict == null) return null;
        if (wmh != null && !wmh.hasLoaded) wmh = null;

        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteNumber("v", 1);
            w.WriteString("taken", DateTime.UtcNow.ToString("o"));

            // ---- account ----
            var eng = loader.engineerLevel;
            w.WriteNumber("engineerLevel", eng?.level ?? 0);
            w.WriteNumber("crewSlots", eng?.heroSpots ?? 0);
            Num(w, "engineerEffect", eng?.engineerEffect ?? 0);
            Num(w, "formationBattlePower", wmh?.myFormationBattlePower ?? 0);
            Num(w, "formationArenaPower", wmh?.myFormationArenaPower ?? 0);
            w.WriteStartObject("apply");
            w.WriteBoolean("busy", SquadApplier.Busy);
            w.WriteBoolean("ok", SquadApplier.Ok);
            w.WriteString("status", SquadApplier.Status ?? "");
            w.WriteEndObject();
            w.WriteStartObject("spend");
            w.WriteBoolean("busy", JewelSpender.Busy);
            w.WriteBoolean("ok", JewelSpender.Ok);
            w.WriteString("status", JewelSpender.Status ?? "");
            w.WriteEndObject();
            w.WriteStartObject("soulSpend");
            w.WriteBoolean("busy", SoulShardSpender.Busy);
            w.WriteBoolean("ok", SoulShardSpender.Ok);
            w.WriteString("status", SoulShardSpender.Status ?? "");
            w.WriteEndObject();
            WriteCurrencies(w, loader);
            WriteJewelTable(w);
            WriteCampaign(w, loader);
            VoidCrystalSpender.WriteSnapshot(w);

            // ---- war machines (owned) ----
            w.WriteStartArray("machines");
            var data = wmh?.warMachineData;
            if (data?.warMachineList != null)
                for (var i = 0; i < data.warMachineList.Count; i++)
                {
                    var m = data.warMachineList[i];
                    if (m == null) continue;
                    WriteMachine(w, m);
                }
            w.WriteEndArray();

            // ---- active squad ----
            w.WriteStartArray("squad");
            if (data?.formationList != null)
                for (var i = 0; i < data.formationList.Count; i++)
                {
                    var s = data.formationList[i];
                    if (s == null || string.IsNullOrEmpty(s.code)) continue;
                    w.WriteStartObject();
                    w.WriteNumber("spot", s.spotIndex);
                    w.WriteString("code", MachineName(data, s.code));
                    w.WriteString("id", s.code);
                    w.WriteStartArray("crew");
                    if (s.warMachineHeroCodes != null)
                        for (var h = 0; h < s.warMachineHeroCodes.Count; h++) w.WriteNumberValue(s.warMachineHeroCodes[h]);
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
            w.WriteEndArray();

            // ---- all 3 squads, in the game's order (squad 1, 2, 3) ----
            w.WriteStartArray("squads");
            try
            {
                var formations = loader.warMachineFormationsHandler?.formations;
                for (var f = 0; formations != null && f < formations.Count; f++)
                {
                    var form = formations[f];
                    w.WriteStartObject();
                    w.WriteNumber("slot", f + 1);
                    w.WriteBoolean("active", form != null && form.selected);
                    w.WriteStartArray("machines");
                    var list = form?.warMachinesData?.formationList;
                    for (var i = 0; list != null && i < list.Count; i++)
                    {
                        var s = list[i];
                        if (s == null || string.IsNullOrEmpty(s.code)) continue;
                        w.WriteStartObject();
                        w.WriteNumber("spot", s.spotIndex);
                        w.WriteString("code", MachineName(data, s.code));
                        w.WriteStartArray("crew");
                        for (var h = 0; s.warMachineHeroCodes != null && h < s.warMachineHeroCodes.Count; h++)
                            w.WriteNumberValue(s.warMachineHeroCodes[h]);
                        w.WriteEndArray();
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
            }
            catch (Exception) { /* squads list not loaded yet */ }
            w.WriteEndArray();

            // ---- heroes ----
            w.WriteStartArray("heroes");
            var unlocked = heroes.heroesUnlockState;
            var party = UnlockedHeroCodes();
            foreach (var kv in heroes.heroesDict)
            {
                var hero = kv.Value;
                if (hero == null) continue;
                bool owned;
                if (party != null) owned = party.Contains((int)kv.Key);
                else
                {
                    // Fallback when the hero deck is not loaded yet. heroesUnlockState alone also lists heroes
                    // the account cannot use, which is why the deck is the first choice.
                    owned = unlocked != null && unlocked.ContainsKey(kv.Key) && unlocked[kv.Key];
                    if (!owned && heroes.mercenariesHired != null && heroes.mercenariesHired.Contains(kv.Key)) owned = true;
                    if (!owned && heroes.godsHired != null && heroes.godsHired.Contains(kv.Key)) owned = true;
                }
                WriteHero(w, hero, owned);
            }
            w.WriteEndArray();

            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static void WriteMachine(Utf8JsonWriter w, WarMachine m)
    {
        w.WriteStartObject();
        w.WriteString("code", m.machineCode.ToString());
        w.WriteNumber("num", (int)m.machineCode); // the game's own machine number: what Apply sends back
        w.WriteString("id", m.code ?? "");
        w.WriteString("name", m.name ?? m.machineCode.ToString());
        w.WriteString("spec", m.specialization.ToString());
        w.WriteNumber("level", m.level);
        w.WriteNumber("rarity", m.rarity);
        w.WriteNumber("sacredCards", m.sacredCards);
        w.WriteNumber("lostInscriptions", m.lostInscriptions);
        w.WriteNumber("slot", m.slot);
        w.WriteBoolean("favourite", m.isFavourite);
        // XP drives the level-up bill: each workshop upgrade adds a fixed 100 XP.
        Num(w, "xp", m.xp);
        Num(w, "xpVisual", m.xpVisual);
        Num(w, "xpForNext", m.xpForNextLevelVisual);

        // Screws, cogs and metal belong to each machine, not to the account.
        w.WriteStartObject("components");
        if (m.componentsDict != null)
            foreach (var kv in m.componentsDict)
                if (kv.Value != null) w.WriteNumber(kv.Key.ToString().ToLowerInvariant(), kv.Value.amount);
        w.WriteEndObject();

        w.WriteStartObject("blueprints");
        if (m.blueprintUpgradesDict != null)
            foreach (var kv in m.blueprintUpgradesDict)
                if (kv.Value != null) w.WriteNumber(kv.Key.ToString().ToLowerInvariant(), kv.Value.level);
        w.WriteEndObject();

        // The game's own price and cap for the next blueprint level of each stat, so the planner never has to guess.
        w.WriteStartObject("blueprintGame");
        if (m.blueprintUpgradesDict != null)
            foreach (var kv in m.blueprintUpgradesDict)
            {
                var u = kv.Value;
                if (u == null) continue;
                w.WriteStartObject(kv.Key.ToString().ToLowerInvariant());
                Num(w, "cost", u.upgradeCostSingle);
                Num(w, "cap", u.levelSoftCap);
                Num(w, "max", u.maxUpgrades);
                Num(w, "capBreakLevel", u.machineLevelToBreakSoftCap);
                Num(w, "effect", u.effect);
                w.WriteEndObject();
            }
        w.WriteEndObject();

        // Blueprint milestone: every few blueprint levels on this machine (all stats together) raise a bonus to the main
        // game (all hero attributes, gold or firestones).
        w.WriteStartObject("milestone");
        w.WriteString("type", m.milestoneAttributeType.ToString());
        Num(w, "total", m.blueprintsTotalLevels);
        Num(w, "per", m.blueprintsLevelsPerMilestone);
        Num(w, "achieved", m.blueprintsMilestoneAchieved);
        Num(w, "next", m.nextBlueprintMilestoneLevel);
        Num(w, "base", (double)m.milestoneBaseEffect);
        Num(w, "effect", (double)m.milestoneEffect);
        w.WriteEndObject();

        w.WriteStartArray("crew");
        if (m.crewHeroIds != null)
            for (var i = 0; i < m.crewHeroIds.Count; i++) w.WriteNumberValue(m.crewHeroIds[i]);
        w.WriteEndArray();

        // The game's own numbers, used by the planner as the answer key.
        w.WriteStartObject("game");
        Num(w, "damageInitial", m.damageInitial);
        Num(w, "healthInitial", m.healthInitial);
        Num(w, "armorInitial", m.armorInitial);
        Num(w, "damageNoCrew", m.damageTotalNoCrew);
        Num(w, "healthNoCrew", m.healthTotalNoCrew);
        Num(w, "armorNoCrew", m.armorTotalNoCrew);
        Num(w, "damage", m.damageTotal);
        Num(w, "health", m.healthTotal);
        Num(w, "armor", m.armorTotal);
        Num(w, "damageArena", m.damageTotalArena);
        Num(w, "healthArena", m.healthTotalArena);
        Num(w, "armorArena", m.armorTotalArena);
        Num(w, "power", m.power);
        Num(w, "powerNoCrew", m.powerNoCrew);
        Num(w, "arenaPower", m.arenaPower);
        Num(w, "levelMultiplier", m.levelMultiplier);
        var cm = m.crewMultipliers;
        Num(w, "crewDamage", cm?.damageFinalMultiplier ?? 0);
        Num(w, "crewHealth", cm?.healthFinalMultiplier ?? 0);
        Num(w, "crewArmor", cm?.armorFinalMultiplier ?? 0);
        w.WriteEndObject();
        w.WriteEndObject();
    }

    /// <summary>
    ///     Heroes the player has actually unlocked (the same check the game uses for the crew picker), by hero code.
    ///     Null when the hero deck is not available yet.
    /// </summary>
    /// <summary>Machine name (Cloudfist, FireCracker…) for a squad entry, which the game stores by internal code.</summary>
    private static string MachineName(WarMachinesData data, string code)
    {
        var list = data?.warMachineList;
        for (var i = 0; list != null && i < list.Count; i++)
        {
            var m = list[i];
            if (m == null) continue;
            if (string.Equals(m.code, code, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(m.id, code, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(m.machineCode.ToString(), code, StringComparison.OrdinalIgnoreCase))
                return m.machineCode.ToString();
        }
        return code;
    }

    private static HashSet<int> UnlockedHeroCodes()
    {
        try
        {
            var deck = GameInitialize.HandlerLoader?.heroDeck?.heroes;
            if (deck == null || deck.Length == 0) return null;
            var set = new HashSet<int>();
            for (var i = 0; i < deck.Length; i++)
            {
                var h = deck[i];
                if (h != null && h.IsUnlocked().GetDecrypted()) set.Add(h.HeroCode);
            }
            return set.Count > 0 ? set : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void WriteHero(Utf8JsonWriter w, HeroServer h, bool owned)
    {
        w.WriteStartObject();
        w.WriteNumber("id", h.code);
        w.WriteString("code", h.heroCode.ToString());
        w.WriteString("spec", h.specialization.ToString());
        w.WriteNumber("rarity", (int)h.heroRarity);
        w.WriteBoolean("owned", owned);

        w.WriteStartArray("jewels");
        if (h.jewelDict != null)
            foreach (var kv in h.jewelDict)
            {
                var j = kv.Value;
                if (j == null || (int)j.rarity == 0) continue;
                w.WriteStartObject();
                w.WriteString("slot", kv.Key.ToString());
                w.WriteNumber("tier", (int)j.gearTier);
                w.WriteNumber("rarity", (int)j.rarity);
                w.WriteNumber("level", j.enchantLevel);
                Num(w, "effect", j.effect);
                Num(w, "cost", j.enchantCost); // shards for the next enchant, as the game prices it
                Num(w, "perRarity", j.enchantsPerRarity);
                w.WriteEndObject();
            }
        w.WriteEndArray();

        // Soulstones: only the ones the hero has (rarity set). cost is what the next enchant costs in soul shards.
        w.WriteStartArray("soulstones");
        if (h.soulstoneDict != null)
            foreach (var kv in h.soulstoneDict)
            {
                var st = kv.Value;
                if (st == null || (int)st.rarity == 0) continue;
                w.WriteStartObject();
                w.WriteString("slot", kv.Key.ToString());
                w.WriteNumber("rarity", (int)st.rarity);
                w.WriteNumber("level", st.enchantLevel);
                Num(w, "cost", st.enchantCost);
                w.WriteEndObject();
            }
        w.WriteEndArray();

        var je = h.jewelEffects;
        var cb = h.crewBonuses;
        w.WriteStartObject("game");
        Num(w, "jewelDamage", je?.damage ?? 0);
        Num(w, "jewelHealth", je?.health ?? 0);
        Num(w, "jewelArmor", je?.armor ?? 0);
        Num(w, "crewDamage", cb?.damage ?? 0);
        Num(w, "crewHealth", cb?.health ?? 0);
        Num(w, "crewArmor", cb?.armor ?? 0);
        w.WriteEndObject();
        w.WriteEndObject();
    }

    /// <summary>
    ///     The game's own jewel enchant table (effect by enchant level) and rarity table, so the planner's jewel math
    ///     uses the game's numbers instead of the wiki's (whose top levels are extrapolated).
    /// </summary>
    private static void WriteJewelTable(Utf8JsonWriter w)
    {
        // Read everything first, so a failure part way never leaves the JSON half written.
        var enchant = new List<KeyValuePair<int, double>>();
        var rarity = new List<KeyValuePair<string, List<KeyValuePair<int, double>>>>();
        var cost = new List<KeyValuePair<string, List<KeyValuePair<int, double>>>>();
        try
        {
            var e1 = JewelHandler.enchantEffects;
            if (e1 != null)
                foreach (var kv in e1) enchant.Add(new KeyValuePair<int, double>(kv.Key, kv.Value));
            var ca = JewelHandler.allJewelsEnchantCost;
            if (ca != null)
                foreach (var tier in ca)
                {
                    if (tier.Value == null) continue;
                    var list = new List<KeyValuePair<int, double>>();
                    foreach (var c in tier.Value) list.Add(new KeyValuePair<int, double>(c.Key, c.Value));
                    cost.Add(new KeyValuePair<string, List<KeyValuePair<int, double>>>(((int)tier.Key).ToString(), list));
                }
            var r1 = JewelHandler.allJewelRarityEffects;
            if (r1 != null)
                foreach (var slot in r1)
                {
                    if (slot.Value == null) continue;
                    var list = new List<KeyValuePair<int, double>>();
                    foreach (var r in slot.Value) list.Add(new KeyValuePair<int, double>((int)r.Key, r.Value));
                    rarity.Add(new KeyValuePair<string, List<KeyValuePair<int, double>>>(slot.Key.ToString().ToLowerInvariant(), list));
                }
        }
        catch (Exception e)
        {
            var msg = $"{e.GetType().Name}: {e.Message}";
            if (msg != _lastError) Core.Logger.Warning($"[Planner] Jewel table read failed: {msg}");
            _lastError = msg;
            return;
        }
        w.WriteStartObject("jewelTable");
        w.WriteStartObject("enchant");
        foreach (var kv in enchant) Num(w, kv.Key.ToString(), kv.Value);
        w.WriteEndObject();
        // Shards for the next enchant, by jewel tier (1 = ankh/rune/idol, 2 = talisman/necklace/trinket) and level.
        w.WriteStartObject("cost");
        foreach (var tier in cost)
        {
            w.WriteStartObject(tier.Key);
            foreach (var c in tier.Value) Num(w, c.Key.ToString(), c.Value);
            w.WriteEndObject();
        }
        w.WriteEndObject();
        w.WriteStartObject("rarity");
        foreach (var slot in rarity)
        {
            w.WriteStartObject(slot.Key);
            foreach (var r in slot.Value) Num(w, r.Key.ToString(), r.Value);
            w.WriteEndObject();
        }
        w.WriteEndObject();
        w.WriteEndObject();
    }

    /// <summary>Account balances the upgrade advisor's tooltips compare against (have vs. need).</summary>
    private static void WriteCurrencies(Utf8JsonWriter w, HandlerLoader loader)
    {
        w.WriteStartObject("currencies");
        try
        {
            var all = loader.currencyHandler?.currencies;
            if (all != null)
                foreach (var kv in all)
                {
                    if (kv.Value == null) continue;
                    var name = kv.Key switch
                    {
                        CurrencyCode.ExpeditionToken => "expeditionTokens",
                        CurrencyCode.Blueprint => "blueprints",
                        CurrencyCode.EtherealShard => "etherealShards",
                        CurrencyCode.SoulShard => "soulShards",
                        _ => null,
                    };
                    if (name != null) Num(w, name, kv.Value.amount);
                }
        }
        catch (Exception) { /* currencies not loaded yet: the planner shows needs without balances */ }
        w.WriteEndObject();
    }

    private static Dictionary<string, double[]> _campaignNeed;
    private static float _campaignAt = float.MinValue;
    private static bool _campaignLogged;

    /// <summary>
    ///     The power the game recommends for every war machine campaign mission, by difficulty, in mission order.
    ///     Read from the game's own method because patch 9.1.4 changed how it is worked out. The numbers only change
    ///     with game data, so they are re-read every 10 minutes rather than every snapshot.
    /// </summary>
    private static void WriteCampaign(Utf8JsonWriter w, HandlerLoader loader)
    {
        if (_campaignNeed == null || Time.unscaledTime - _campaignAt > 600f)
            try
            {
                var need = ReadCampaignNeed(loader);
                if (need != null) { _campaignNeed = need; _campaignAt = Time.unscaledTime; }
            }
            catch (Exception) { /* campaign not loaded yet: the planner falls back to its estimate */ }
        if (_campaignNeed == null) return;

        w.WriteStartObject("campaign");
        w.WriteStartObject("need");
        foreach (var kv in _campaignNeed)
        {
            w.WriteStartArray(kv.Key);
            foreach (var v in kv.Value) w.WriteNumberValue(v);
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteEndObject();
    }

    private static Dictionary<string, double[]> ReadCampaignNeed(HandlerLoader loader)
    {
        var h = loader.wFCampaignMissionHandler;
        var missions = h?.missionsDict;
        if (h == null || !h.missionsHasLoaded || missions == null || missions.Count == 0) return null;
        var order = new List<int>();
        foreach (var kv in missions)
            if (kv.Value != null) order.Add(kv.Value.missionIndex);
        order.Sort();
        for (var i = 1; i < order.Count; i++)
            if (order[i] != order[0] + i) return null; // gaps would shift mission numbers: use the planner's estimate

        var result = new Dictionary<string, double[]>();
        foreach (GameMode mode in Enum.GetValues(typeof(GameMode)))
        {
            var need = new double[order.Count];
            var ok = true;
            for (var i = 0; i < order.Count && ok; i++)
            {
                var v = WFCampaignMissionHandler.GetMissionPowerReq(order[i], mode);
                ok = v > 0 && !double.IsInfinity(v); // not ready: that difficulty keeps the planner's estimate
                need[i] = v;
            }
            if (ok) result[mode.ToString().ToLowerInvariant()] = need;
        }
        if (result.Count == 0) return null;

        if (!_campaignLogged && result.TryGetValue("normal", out var normal) && normal.Length > 0)
        {
            _campaignLogged = true;
            Core.Logger.Info($"[Planner] Campaign power needs read from the game: {normal.Length} missions, " +
                             $"Normal #1 {normal[0]:G4}, Normal #{normal.Length} {normal[normal.Length - 1]:G4}.");
        }
        return result;
    }

    // JSON has no Infinity/NaN: write those as null so the page never fails to parse.
    private static void Num(Utf8JsonWriter w, string name, double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) w.WriteNull(name);
        else w.WriteNumber(name, v);
    }

}
