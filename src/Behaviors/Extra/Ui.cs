using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Il2CppTMPro;
using UnityEngine;
using Logger = Firebot.Core.Logger;
using UnityEngine.UI;
using Firebot.Core;

namespace Firebot.Behaviors.Extra;

/// <summary>Paths found with the screen map (F9 / UserData/screenmaps).</summary>
internal static class P
{
    public const string Canvas = "menusRoot/menuCanvasParent/SafeArea/menuCanvas";
    public const string Menus = Canvas + "/menus";
    public const string Popups = Canvas + "/popups";
    public const string Events = Canvas + "/events";
    public const string Battle = "battleRoot/battleMain/battleCanvas/SafeArea";

    public const string TownButton = Battle + "/rightSideUI/menuButtons/townButton";
    public const string MapButton = Battle + "/rightSideUI/menuButtons/mapButton";
    public const string GuildButton = Battle + "/rightSideUI/menuButtons/guildButton";
    public const string MailButton = Battle + "/bottomLeftSideUI/mail";
    public const string EventsButton = Battle + "/bottomSideUIDesktop/eventsButton";
    public const string Notifications = Battle + "/leftSideUI/notifications/Viewport/grid";

    public const string Town = Menus + "/TownIrongard";
    public const string TownBuilding = Town + "/townBg/parent/";
    public const string Guild = Menus + "/TownGuild";
    public const string GuildBuilding = Guild + "/";
    public const string RewardsClose = Popups + "/Rewards/bg/closeButton";
}

/// <summary>Small helpers that work on live game objects by path. Every click checks the button is interactable.</summary>
internal static class Ui
{
    private static readonly Regex Tags = new("<[^>]+>");

    public static Transform Find(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        var slash = path.IndexOf('/');
        var root = GameObject.Find(slash < 0 ? path : path[..slash]);
        if (root == null) return null;
        return slash < 0 ? root.transform : root.transform.Find(path[(slash + 1)..]);
    }

    public static bool Visible(string path)
    {
        var t = Find(path);
        return t != null && t.gameObject.activeInHierarchy;
    }

    public static bool Clickable(string path) => Clickable(Find(path));

    public static bool Clickable(Transform t)
    {
        if (t == null || !t.gameObject.activeInHierarchy) return false;
        return t.TryGetComponent(out Button b) && b.enabled && b.interactable;
    }

    /// <summary>Why <see cref="Clickable(Transform)" /> says no, for the log; null when it is clickable.</summary>
    public static string WhyNotClickable(Transform t)
    {
        try
        {
            if (t == null) return "not found";
            if (!t.gameObject.activeInHierarchy)
            {
                for (var c = t; c != null; c = c.parent)
                    if (!c.gameObject.activeSelf) return $"hidden ({c.name} is switched off)";
                return "hidden";
            }

            if (!t.TryGetComponent(out Button b)) return "not a button";
            if (!b.enabled) return "button switched off";
            return b.interactable ? null : "greyed out";
        }
        catch (Exception e)
        {
            return $"unreadable ({e.GetType().Name})";
        }
    }

    /// <summary>The full scene path of a transform, usable with <see cref="Find" />.</summary>
    public static string PathOf(Transform t)
    {
        if (t == null) return null;
        var parts = new List<string>();
        for (var c = t; c != null; c = c.parent) parts.Add(c.name);
        parts.Reverse();
        return string.Join("/", parts);
    }

    /// <summary>
    ///     The first active object called <paramref name="name" /> anywhere under <paramref name="rootPath" />, as a
    ///     path. For a control the game moves between tabs or lists from one update to the next.
    /// </summary>
    public static string FindVisibleDescendant(string rootPath, string name)
    {
        var root = Find(rootPath);
        if (root == null || !root.gameObject.activeInHierarchy) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(false))
            if (t != null && t != root && string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase))
                return PathOf(t);
        return null;
    }

    public static bool HasPriceMarker(Transform button, bool allowFreePriceHolder = false)
    {
        if (button == null) return true;
        foreach (var child in button.GetComponentsInChildren<Transform>(true))
        {
            if (child == null || !child.gameObject.activeInHierarchy || child == button) continue;
            var name = child.name.ToLowerInvariant();
            if (name.Contains("cost") || name.Contains("currency") || name.Contains("gem")) return true;
            if (!name.Contains("price")) continue;
            var freeText = child.Find("freeText");
            if (!allowFreePriceHolder || name != "priceholder" || freeText == null ||
                !freeText.gameObject.activeInHierarchy) return true;
        }
        return false;
    }

    /// <summary>Clicks if the button is visible and interactable. Returns through <paramref name="done" /> whether it clicked.</summary>
    public static IEnumerator Click(string path, float wait = -1) => Click(Find(path), wait, path);

    public static IEnumerator Click(string path, float wait, string label) => Click(Find(path), wait, label);

    /// <summary>Sends a real pointer down/up/click to the object, for tiles whose logic listens to pointer events instead of Button.onClick.</summary>
    public static void PointerClick(Transform t)
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (t == null || es == null) return;
        try
        {
            var data = new UnityEngine.EventSystems.PointerEventData(es)
                { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, clickCount = 1 };
            var go = t.gameObject;
            UnityEngine.EventSystems.ExecuteEvents.Execute(go, data, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
            UnityEngine.EventSystems.ExecuteEvents.Execute(go, data, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
            UnityEngine.EventSystems.ExecuteEvents.Execute(go, data, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        }
        catch (Exception e)
        {
            Logger.Debug("[Extra] Pointer click failed on " + t.name + ": " + e.Message);
        }
    }

    /// <summary>Holds the pointer down on a hold-to-repeat control for a moment, then releases it.</summary>
    public static IEnumerator PointerHold(Transform t, float seconds)
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (t == null || es == null) yield break;
        var data = new UnityEngine.EventSystems.PointerEventData(es)
            { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, clickCount = 1 };
        try
        {
            UnityEngine.EventSystems.ExecuteEvents.Execute(t.gameObject, data,
                UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
        }
        catch (Exception e)
        {
            Logger.Debug("[Extra] Pointer hold failed on " + t.name + ": " + e.Message);
            yield break;
        }

        yield return new WaitForSeconds(seconds);
        try
        {
            UnityEngine.EventSystems.ExecuteEvents.Execute(t.gameObject, data,
                UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
        }
        catch (Exception e)
        {
            Logger.Debug("[Extra] Pointer release failed on " + t.name + ": " + e.Message);
        }
    }

    public static IEnumerator ClickIf(string path, Func<bool> condition, Action<bool> clicked, float wait = -1,
        string label = null)
    {
        var target = Find(path);
        return ClickIf(target, () => Find(path) == target && condition(), clicked, wait, label);
    }

    public static IEnumerator ClickIf(Transform target, Func<bool> condition, Action<bool> clicked, float wait = -1,
        string label = null) => Click(target, wait, label, condition, clicked);

    public static IEnumerator Click(Transform t, float wait = -1, string label = null,
        Func<bool> condition = null, Action<bool> clicked = null)
    {
        var invoked = false;
        if (Clickable(t) && (condition == null || condition()))
        {
            try
            {
                t.GetComponent<Button>().onClick.Invoke();
                invoked = true;
                if (label != null && !label.Contains('/')) Logger.Info($"[Extra] {label}");
            }
            catch (Exception e)
            {
                Logger.Debug($"[Extra] Click failed on {label ?? t.name}: {e.Message}");
            }
        }
        else
        {
            var why = Clickable(t) ? "condition not met" : WhyNotClickable(t);
            Logger.Debug($"[Extra] Not clickable or validation failed: {label ?? t?.name ?? "(missing)"} ({why})");
        }

        clicked?.Invoke(invoked);
        yield return new WaitForSeconds(wait >= 0 ? wait : BotSettings.InteractionDelay);

        // Safety net: if the game says a currency is missing, close that popup straight away (it only
        // offers "Get more", which leads to the store) and remember it so the caller stops buying.
        MissingCurrency = Visible(CurrencyMissing);
        if (MissingCurrency)
        {
            Logger.Warning($"[Extra] Not enough currency for {label ?? t?.name}; skipped.");
            var close = Find(CurrencyMissing + "/bg/closeButton");
            if (Clickable(close)) close.GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSeconds(0.5f);
        }

        // Locked guardians and machines open an info popup that offers nothing; close it at once so it cannot
        // block the clicks that follow.
        foreach (var locked in LockedPopups)
        {
            if (!Visible(locked)) continue;
            Logger.Debug($"[Extra] Closing {locked.Substring(locked.LastIndexOf('/') + 1)} popup after {label ?? t?.name}.");
            var lockedClose = Find(locked + "/bg/closeButton");
            if (Clickable(lockedClose)) lockedClose.GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSeconds(0.5f);
        }
    }

    private static readonly string[] LockedPopups =
        { P.Popups + "/LockedGuardian", P.Popups + "/LockedMech" };

    public const string CurrencyMissing = P.Popups + "/CurrencyMissing";

    /// <summary>True when the last click was refused for lack of currency.</summary>
    public static bool MissingCurrency { get; private set; }

    /// <summary>Waits for a battle to end and closes its result popup. Returns through the callback whether it was won.</summary>
    public static IEnumerator FinishBattle(Action<bool?> result, float timeout = 90f)
    {
        var end = Time.unscaledTime + timeout;
        while (Time.unscaledTime < end)
        {
            foreach (var popup in VisibleChildren(P.Popups).ToList())
            {
                var n = popup.name;
                if (n.IndexOf("Won", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Lost", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Defeat", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Victory", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("BattleResult", StringComparison.OrdinalIgnoreCase) < 0) continue;

                var won = n.IndexOf("Won", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          n.IndexOf("Victory", StringComparison.OrdinalIgnoreCase) >= 0;
                yield return new WaitForSeconds(0.5f);
                yield return Click(popup.Find("bg/closeButton"), 1.5f, n);
                result(won);
                yield break;
            }

            yield return new WaitForSeconds(0.5f);
        }

        result(null);
    }

    public static string Text(string path) => Text(Find(path));

    public static string Text(Transform t)
    {
        if (t == null || !t.gameObject.activeInHierarchy) return string.Empty;
        if (!t.TryGetComponent(out TMP_Text tmp)) return string.Empty;
        try
        {
            return Tags.Replace(tmp.text ?? string.Empty, string.Empty).Trim();
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    ///     Reads a plain count such as "2,665", "x5", "0/5" (the part before the slash) or "Level 8/40" (8).
    ///     Returns -1 when the text has no number. Abbreviated values ("1.9K") are expanded.
    /// </summary>
    /// <remarks>
    ///     Currency counters ("currencyInteraction (X)/quantity") are answered from the game's currency data, the
    ///     bag's Currencies tab, when it has that currency, so they are never misread from the screen (issue #23).
    ///     A hidden counter still reads -1, as before.
    /// </remarks>
    public static double NumberAt(string path)
    {
        var text = Text(path);
        return text.Length > 0 && Bag.TryCounter(path, out var amount) ? amount : Parse(text);
    }

    public static double NumberOf(Transform t) => Parse(Text(t));

    public static double Parse(string text) => GameNumber.Parse(text);

    /// <summary>Where a node sits on screen and how tall it is, for numbering a tree the way the player counts it.</summary>
    public static bool TryGetSpot(Transform node, out float x, out float y, out float height)
    {
        x = y = height = 0f;
        try
        {
            if (node == null) return false;
            var position = node.position;
            x = position.x;
            y = position.y;
            var rect = node.TryCast<RectTransform>();
            if (rect != null) height = Mathf.Abs(rect.rect.height * rect.lossyScale.y);
            return float.IsFinite(x) && float.IsFinite(y);
        }
        catch (System.Exception)
        {
            return false;
        }
    }

    public static IEnumerable<Transform> VisibleChildren(string path)
    {
        var t = Find(path);
        if (t == null) yield break;
        var list = new List<Transform>();
        for (var i = 0; i < t.childCount; i++)
        {
            var c = t.GetChild(i);
            if (c.gameObject.activeInHierarchy) list.Add(c);
        }

        foreach (var c in list) yield return c;
    }

    public static IEnumerator WaitFor(string path, float timeout = 5f)
    {
        var end = Time.unscaledTime + timeout;
        while (!Visible(path) && Time.unscaledTime < end) yield return new WaitForSeconds(0.25f);
    }

    public static IEnumerator WaitUntil(Func<bool> condition, Action<bool> completed, float timeout = 2f)
    {
        var end = Time.unscaledTime + timeout;
        while (!condition() && Time.unscaledTime < end) yield return new WaitForSeconds(0.2f);
        completed(condition());
    }

    public static IEnumerator ClickUntil(Transform button, Func<bool> stateChanged, Action<bool> result,
        string label, float clickWait = 1f, float timeout = 2f)
    {
        if (!Clickable(button))
        {
            Logger.Warning($"[Action] {label}: button is not available; no click was attempted.");
            result(false);
            yield break;
        }

        yield return Click(button, clickWait, label);
        var changed = false;
        yield return WaitUntil(stateChanged, value => changed = value, timeout);
        if (!changed) Logger.Warning($"[Action] {label}: clicked, but no confirming game-state change was observed.");
        result(changed);
    }

    /// <summary>Closes the reward popup the game shows after a claim, if it is there.</summary>
    public static IEnumerator CloseRewards()
    {
        if (Visible(P.RewardsClose)) yield return Click(P.RewardsClose);
    }

    /// <summary>
    ///     True when a menu named like the task (for example "Alchemist" for the Alchemist task) is on screen with
    ///     no popup over it, so the task can start right there.
    /// </summary>
    public static bool MenuOpenFor(string taskTitle)
    {
        var key = Norm(taskTitle);
        if (key.Length < 4) return false;
        try
        {
            if (VisibleChildren(P.Popups).Any()) return false;
            return VisibleChildren(P.Menus).Any(m => { var n = Norm(m.name); return n.Length >= 4 && (n == key || n.Contains(key) || key.Contains(n)); });
        }
        catch { return false; }
    }

    private static string Norm(string s) => new string((s ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    public static IEnumerator OpenTownBuilding(string building)
    {
        // Already inside this building's screen: nothing to open.
        var target = Norm(building);
        if (VisibleChildren(P.Menus).Any(m => Norm(m.name) == target)) yield break;

        if (!Visible(P.Town))
        {
            yield return OpenFromSideBar(P.TownButton, P.Town, 1.5f);
        }

        yield return Click(P.TownBuilding + building, 1.5f);
    }

    private static readonly MenuButtonWatch SideBar = new();
    private static string _sideBarMiss;

    /// <summary>
    ///     Clicks the side-bar Town, Map or Guild button and waits for its screen, keeping track of whether these
    ///     buttons still answer at all (see <see cref="MenuButtonWatch" />).
    /// </summary>
    public static IEnumerator OpenFromSideBar(string button, string screen, float wait)
    {
        var target = Find(button);
        var why = WhyNotClickable(target);
        var clicked = false;
        yield return Click(target, wait, button, null, c => clicked = c);
        if (clicked) yield return WaitFor(screen);

        var opened = clicked && Visible(screen);
        if (!opened)
            _sideBarMiss = $"{button.Substring(button.LastIndexOf('/') + 1)} " +
                           (clicked ? "clicked, but its screen did not open" : why ?? "refused the click");

        var now = Time.unscaledTime;
        var minutes = (int)(SideBar.StuckSeconds(now) / 60);
        switch (SideBar.Report(opened, now))
        {
            case MenuButtonWatch.Outcome.Stuck:
                Logger.Warning($"[Extra] The game's Town, Map and Guild buttons have not worked for {minutes} minutes " +
                               $"({SideBar.Misses} tries, last: {_sideBarMiss}), so the bot cannot open any screens " +
                               "and most tasks do nothing. This is the game locking its own buttons; restarting " +
                               "the game fixed it before.");
                break;
            case MenuButtonWatch.Outcome.Recovered:
                Logger.Info("[Extra] The game's Town, Map and Guild buttons work again.");
                break;
        }
    }

    /// <summary>
    ///     Closes the Tavern/Scarab building choice and Town, so neither is left on screen after a Tavern task
    ///     (issue #12: "after tavern sometimes town stay open").
    /// </summary>
    public static IEnumerator LeaveTavern()
    {
        if (Visible(P.Popups + "/TavernSelection")) yield return Click(P.Popups + "/TavernSelection/bg/closeButton");
        if (Visible(P.Town)) yield return Click(P.Town + "/closeButton");
    }

    public static IEnumerator OpenTownSubmenu(string building, string submenu, string button)
    {
        if (Visible(submenu)) yield break;
        yield return OpenTownBuilding(building);
        if (Visible(submenu)) yield break;
        yield return Click(button, 1.5f);
        yield return WaitFor(submenu);
    }

    public static IEnumerator OpenMapSubmenu(string section)
    {
        var map = P.Menus + "/WorldMap";
        var submenu = map + "/submenus/" + section + "Submenu";
        if (!Visible(map))
        {
            yield return OpenFromSideBar(P.MapButton, map, 1.5f);
        }

        if (!Visible(map) || Visible(submenu)) yield break;
        yield return Click(map + "/submenuButtons/" + section + "Button", 1.5f);
        yield return WaitFor(submenu);
    }

    public static IEnumerator OpenGuildBuilding(string building)
    {
        if (!Visible(P.Guild))
        {
            yield return OpenFromSideBar(P.GuildButton, P.Guild, 1.5f);
        }

        yield return Click(P.GuildBuilding + building, 1.5f);
    }
}
