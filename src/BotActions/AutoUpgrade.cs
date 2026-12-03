using System;
using System.Collections;
using System.Collections.Generic;
using Firebot.Core;
using Firebot.GameModel.Base;
using Firebot.GameModel.Features.MainScene;
using Firebot.GameModel.Primitives;
using Firebot.Infrastructure;
using Firebot.Utilities;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
using Logger = Firebot.Core.Logger;

namespace Firebot.BotActions;

public static class AutoUpgrade
{
    // A press only has to register: the game buys on the press itself. 0.5 s held plus 0.5 s gap made one upgrade
    // a second, so a prestige's hundreds of upgrades took minutes (issue #10).
    private const float HoldPerButtonSeconds = 0.1f;
    private const float GapBetweenButtonsSeconds = 0.05f;
    private const float IdlePollSeconds = 0.5f;
    private const int FocusBurstLimit = 20;

    /// <summary>
    ///     Balance goes round the selected slots one press each, again and again, until none can be bought or this
    ///     many rounds have passed. One press per slot per burst was issue #8: a slot gained one step a minute.
    /// </summary>
    private const int BalancedRoundLimit = 20;

    private static readonly WaitForSeconds GapBetweenButtonsWait = new(GapBetweenButtonsSeconds);
    private static readonly WaitForSeconds IdlePollWait = new(IdlePollSeconds);
    private static readonly List<CachedGameButton> ButtonsBuffer = new();
    private static CachedGameButton _activeHold;
    private static bool _isRunning;
    private static object _autoUpgradeRoutineHandle;
    private static object _closeMenuHandle;
    private static bool _sceneReady;
    private static bool _isInitialized;
    private static bool _balancedSweepActive;
    private static MelonPreferences_Entry<KeyCode> _shortcutKey;
    private static MelonPreferences_Entry<bool> _isEnabled;
    private static MelonPreferences_Entry<string> _upgradeTargetSlots;
    private static MelonPreferences_Entry<string> _upgradeMode;
    private static MelonPreferences_Entry<string> _priorityMode;
    private static MelonPreferences_Entry<int> _everySeconds;
    private static MelonPreferences_Entry<bool> _keepOpen;
    private static bool _menuOpenedByBot;

    private static bool IsEnabled => _isEnabled?.Value ?? false;

    /// <summary>
    ///     Armed and actually running. The pause during a task's execution (UpgradeLoop) is ignored on
    ///     purpose: it is frequent and would make the indicator flicker.
    /// </summary>
    public static bool IsActive => IsEnabled && _isRunning && _autoUpgradeRoutineHandle != null;
    public static bool IsBalancedCycleActive => _balancedSweepActive;

    /// <summary>
    ///     The upgrades menu is open because this burst opened it. It is not a screen the player opened, so it must not
    ///     hold the next burst or its own closing back (issue #10: the menu stayed open and nothing more was bought).
    /// </summary>
    public static bool OwnsMenu
    {
        get
        {
            if (!_menuOpenedByBot) return false;
            if (Upgrades.IsVisible) return true;

            // Closed since: a menu the player opens next is theirs.
            _menuOpenedByBot = false;
            return false;
        }
    }

    public static bool ShouldWaitForTask(bool taskReady, bool taskApproaching) =>
        taskReady || (taskApproaching &&
                      (!UncappedUpgradePolicy.TryParse(_priorityMode?.Value, out var mode) ||
                       mode != UncappedUpgradeMode.Balanced));

    public static IEnumerator WaitForBalancedCycle()
    {
        while (_balancedSweepActive) yield return null;
    }

    private static bool IsShortcutDisabled => _shortcutKey?.Value == KeyCode.None;

    private static KeyCode ShortcutKey =>
        Enum.IsDefined(typeof(KeyCode), _shortcutKey?.Value ?? KeyCode.F6)
            ? _shortcutKey?.Value ?? KeyCode.F6
            : KeyCode.F6;

    public static void Initialize()
    {
        if (_isInitialized) return;

        var clazzName = StringUtils.Humanize(nameof(AutoUpgrade));
        var sectionId = clazzName.Replace(" ", "_").ToLowerInvariant();

        // The display name is the panel's, and it is the plain class name the settings themselves use.
        // The identifier keeps coming from clazzName ('auto_upgrade') because that is the .cfg key.
        var section = MelonPreferences.CreateCategory(sectionId, nameof(AutoUpgrade));
        section.SetFilePath(BotSettings.ConfigPath);

        _shortcutKey = section.CreateEntry(
            "shortcut_key",
            KeyCode.F6,
            "Shortcut Key",
            "The physical key used to manually toggle the AutoUpgrade execution state during gameplay. Default: F6."
        );

        _isEnabled = section.CreateEntry(
            "enabled",
            true,
            "Enable AutoUpgrade",
            "Levels up your heroes, guardian and specials with gold. Starts by itself when the game loads (F6 still toggles it). Default: on."
        );

        _upgradeMode = section.CreateEntry(
            "upgrade_mode",
            "milestone",
            "Upgrade Mode",
            "How many levels each press buys: milestone (up to the next milestone, the best value), max (as many as you can afford), x100, x25, x10 or x1."
        );

        _priorityMode = section.CreateEntry(
            "priority_mode",
            "balanced",
            "Priority Strategy",
            "Balance buys one upgrade per selected slot in turn. Focus first buys the first visible selected " +
            "slot as many times as it can, then moves on to the next slots, and repeats until nothing is affordable."
        );

        _everySeconds = section.CreateEntry(
            "every_seconds",
            60,
            "Upgrade Every (seconds)",
            "Seconds between upgrade bursts. Each burst opens upgrades, buys, and closes the menu so other tasks keep working."
        );

        _keepOpen = section.CreateEntry(
            "keep_menu_open",
            false,
            "Keep Upgrades Open",
            "Leaves the upgrades menu open between bursts and lets Upgrade Every go down to 1 second, so an upgrade " +
            "is bought as soon as you can afford it. Tasks still close it when they need the screen. Default: off."
        );

        _upgradeTargetSlots = section.CreateEntry(
            "upgrade_target_slots",
            "",
            "Upgrade Slots",
            "AUTOUPGRADE TARGET SLOT CONFIGURATION. " +
            "\nThis setting controls which upgrade slots (heroes/skills) will be upgraded. " +
            "\nSLOT IDs ARE ZERO-BASED and range from 0 to 6. " +
            "\nORIENTATION: Slot numbering follows the list from top to bottom. " +
            "\nSLOT MAP: 0 = Specials, 1 = Guardian, 2 to 6 = Heroes 1 to 5. " +
            "\nTASK PRIORITY: Main bot tasks have priority over AutoUpgrade. " +
            "\nAUTO PAUSE/RESUME: Balanced uses gaps between tasks and finishes its short pass before a waiting task starts. Focus pauses as soon as a task is approaching. " +
            "\nHOW TO USE: In the panel, toggle the buttons to pick the targets. 'Specials' = slot 0, " +
            "'Guardian' = slot 1 and '1' to '5' = slots 2 to 6. " +
            "\nThe same choice is stored as comma-separated slot IDs, and their order is the priority. " +
            "In the panel, remove and re-add a slot to place it last. " +
            "\nEXAMPLES: '0,6' = only Specials and Hero 5. '3,1,5' = only slots 3, 1 and 5. " +
            "\nTo upgrade every slot, mark all of them ('0,1,2,3,4,5,6'). " +
            "\nIf empty, AutoUpgrade will upgrade all visible slots. " +
            "\nInvalid values are ignored."
        );

        if (BotSettings.EnableAllOnLaunch) _isEnabled.Value = true;
        section.SaveToFile();
        _isInitialized = true;
        Logger.Debug("AutoUpgrade configuration initialized.");
    }

    private static List<CachedGameButton> Buttons()
    {
        var ge = new GameElement(Paths.MenusLoc.CanvasLoc.MainSceneLoc.UpgradesLoc.UpgradesList);
        ButtonsBuffer.Clear();

        var selectedTargetSlots = GetSelectedTargetSlots();

        if (selectedTargetSlots.Length == 0)
        {
            foreach (var child in ge.GetChildren())
            {
                if (child == null) continue;

                var button = "customUpgrade".Equals(child.Name)
                    ? new CachedGameButton(Paths.MenusLoc.CanvasLoc.MainSceneLoc.UpgradesLoc.BuyBtn, child)
                    : new CachedGameButton(Paths.MenusLoc.CanvasLoc.MainSceneLoc.UpgradesLoc.LvlUpBtn, child);

                ButtonsBuffer.Add(button);
            }

            return ButtonsBuffer;
        }

        foreach (var position in selectedTargetSlots)
        {
            var child = ge.GetChild(position);
            if (child == null) continue;

            var button = "customUpgrade".Equals(child.Name)
                ? new CachedGameButton(Paths.MenusLoc.CanvasLoc.MainSceneLoc.UpgradesLoc.BuyBtn, child)
                : new CachedGameButton(Paths.MenusLoc.CanvasLoc.MainSceneLoc.UpgradesLoc.LvlUpBtn, child);

            ButtonsBuffer.Add(button);
        }

        return ButtonsBuffer;
    }

    private static int[] GetSelectedTargetSlots()
    {
        if (_upgradeTargetSlots == null) return Array.Empty<int>();

        var value = _upgradeTargetSlots.Value;
        if (string.IsNullOrWhiteSpace(value)) return Array.Empty<int>();

        var parts = value.Split(',');
        var result = new List<int>(parts.Length);
        var seen = new bool[7];

        foreach (var part in parts)
        {
            var candidate = part.Trim();
            if (!int.TryParse(candidate, out var slot)) continue;
            if (slot < 0 || slot > 6) continue;
            if (seen[slot]) continue;

            seen[slot] = true;
            result.Add(slot);
        }

        return result.Count > 0 ? result.ToArray() : Array.Empty<int>();
    }

    public static void Update()
    {
        if (!_sceneReady || _shortcutKey == null) return;
        if (!IsShortcutDisabled && !HotkeyGate.IsCapturing && Input.GetKeyDown(ShortcutKey))
        {
            _isEnabled.Value = !IsEnabled;
            MelonPreferences.Save();
        }

        if (IsEnabled) Start();
        else if (_isRunning) Stop();
    }

    public static void OnSceneChanged(bool ready)
    {
        _sceneReady = false;
        Stop(false);
        _sceneReady = ready;
        ButtonsBuffer.Clear();
        if (ready) Start();
    }

    private static void Start()
    {
        if (!_sceneReady || !IsEnabled || _isRunning) return;
        StopCleanup();
        _pausedSince = null;
        _isRunning = true;
        try
        {
            var handle = MelonCoroutines.Start(CoroutineGuard.Run(UpgradeLoop(), "[AutoUpgrade]", AbortAfterFailure));
            if (handle == null) throw new InvalidOperationException("The scheduler returned no worker handle.");
            if (_isRunning) _autoUpgradeRoutineHandle = handle;
            else MelonCoroutines.Stop(handle);
        }
        catch (Exception e)
        {
            Logger.Error($"[AutoUpgrade] Could not start: {e.GetType().Name} - {e.Message}");
            AbortAfterFailure();
        }
        if (_isRunning) Logger.Info("AutoUpgrade started.");
    }

    private static void Stop(bool closeMenu = true)
    {
        StopCleanup();
        var wasRunning = _isRunning;
        _isRunning = false;
        _balancedSweepActive = false;
        _pausedSince = null;
        _activeHold?.CancelHold();
        _activeHold = null;
        if (_autoUpgradeRoutineHandle != null) MelonCoroutines.Stop(_autoUpgradeRoutineHandle);
        _autoUpgradeRoutineHandle = null;
        if (wasRunning && closeMenu && _sceneReady) CloseMenu();
        if (wasRunning) Logger.Info("AutoUpgrade stopped.");
    }

    private static void StopCleanup()
    {
        if (_closeMenuHandle != null) MelonCoroutines.Stop(_closeMenuHandle);
        _closeMenuHandle = null;
    }

    private static void CloseMenu() =>
        _closeMenuHandle = MelonCoroutines.Start(CoroutineGuard.Run(CloseUpgradesMenu(), "[AutoUpgrade] cleanup"));

    private static IEnumerator UpgradeLoop()
    {
        // Burst mode: open, buy, close, wait. The menu is never left open between bursts, so tasks, bubbles and the
        // collector always see the battle screen.
        while (_isRunning)
        {
            var hold = HoldReason();
            ReportHold(hold);

            if (hold != null) _pausedSince = null;
            else if (BotManager.PlayerBusy && BotManager.PlayerScreenOpen && !OwnsMenu)
            {
                // The player has a screen of their own open and is using it: no menu is opened or closed under
                // them. Playing on the battle screen does not hold the upgrades back, or nothing is bought after
                // a prestige. The next burst comes after the usual wait.
                _pausedSince = null;
            }
            else if (!BotManager.ShouldPauseAutoUpgrade())
            {
                _pausedSince = null;
                yield return UpgradeCycle();
                if (!_isRunning) yield break;
            }
            else ReportLongPause();

            // Not during a hold: the tutorial's own upgrade step is done in this menu, and closing it under the
            // player breaks the step.
            var keepOpen = _keepOpen?.Value == true;
            if (hold == null && !(BotManager.PlayerBusy && BotManager.PlayerScreenOpen && !OwnsMenu) && Upgrades.IsVisible &&
                (!keepOpen || BotManager.ShouldPauseAutoUpgrade()))
                yield return Upgrades.Close;

            var wait = Math.Max(keepOpen ? 1 : 10, _everySeconds?.Value ?? 60);
            var until = Time.unscaledTime + wait;
            while (_isRunning && Time.unscaledTime < until)
            {
                // A task that starts while we wait may have opened the menu itself; leave it alone then.
                yield return IdlePollWait;
            }
        }
    }

    /// <summary>One bounded upgrade burst. Main tasks wait for a balanced burst to finish.</summary>
    private static IEnumerator UpgradeCycle()
    {
        if (!UncappedUpgradePolicy.TryParse(_priorityMode?.Value, out var priorityMode))
        {
            WarnRarely("the priority strategy is invalid; select Balance or Focus first in F1");
            yield break;
        }

        _balancedSweepActive = priorityMode == UncappedUpgradeMode.Balanced;
        try { yield return RunUpgradeCycle(priorityMode); }
        finally
        {
            _activeHold = null;
            _balancedSweepActive = false;
        }
    }

    private static IEnumerator RunUpgradeCycle(UncappedUpgradeMode priorityMode)
    {
        if (!Upgrades.IsVisible)
        {
            // The button is not there yet while the game loads (this warned after every start), and on Dec 2 the
            // game ignored its clicks for two hours (a warning every 11 minutes). Neither is worth a warning unless
            // it lasts; then one says so (see MenuButtonWatch).
            var upgradesButton = new GameButton(Paths.BattleLoc.BottomSideUIDesktopLoc.MenuButtonsLoc.UpgradesBtn);
            string miss = null;
            if (!upgradesButton.IsClickable())
                miss = upgradesButton.IsVisible() ? "greyed out" : "not shown";
            else
            {
                yield return upgradesButton.Click();
                var opened = false;
                yield return Firebot.Behaviors.Extra.Ui.WaitUntil(() => Upgrades.IsVisible, v => opened = v, 3f);
                if (!opened) miss = "clicked, but the menu did not open";
            }

            var now = Time.unscaledTime;
            var minutes = (int)(UpgradesButtonWatch.StuckSeconds(now) / 60);
            switch (UpgradesButtonWatch.Report(miss == null, now))
            {
                case MenuButtonWatch.Outcome.Stuck:
                    Logger.Warning($"[AutoUpgrade] Nothing bought: the game's Upgrades button has not worked for " +
                                   $"{minutes} minutes (last: {miss}). Restarting the game fixed stuck buttons before.");
                    break;
                case MenuButtonWatch.Outcome.Recovered:
                    Logger.Info("[AutoUpgrade] The game's Upgrades button works again.");
                    break;
            }

            if (miss != null)
            {
                Logger.Debug($"[AutoUpgrade] Upgrades button {miss}; trying again later.");
                yield break;
            }

            _menuOpenedByBot = true;
            yield return Upgrades.SetUpgradeLevel(_upgradeMode?.Value ?? "milestone");
            yield return IdlePollWait;
        }

        var buttons = Buttons();
        if (buttons.Count == 0)
        {
            WarnRarely("the upgrades menu has no upgrade buttons for the selected slots");
            yield return null;
            yield break;
        }

        if (EventSystem.current == null)
        {
            WarnRarely("the game's input event system is unavailable");
            yield break;
        }


        var visibleButtons = 0;
        // Focus drains the first slot, carries on down the list and comes back round, so every point gets spent.
        var rounds = BalancedRoundLimit;
        for (var round = 0; round < rounds && !ShouldStopSweep(priorityMode); round++)
        {
            // The first round always finishes, as before; further rounds give way to a waiting task.
            if (round > 0 && BotManager.ShouldPauseAutoUpgrade()) break;
            var pressed = 0;
            foreach (var buyUpgradeBtn in buttons)
            {
                if (ShouldStopSweep(priorityMode)) break;
                if (!buyUpgradeBtn.IsVisible()) continue;
                if (round == 0) visibleButtons++;
                var limit = priorityMode == UncappedUpgradeMode.Focus ? FocusBurstLimit : 1;
                for (var attempt = 0; attempt < limit && !ShouldStopSweep(priorityMode) &&
                     buyUpgradeBtn.IsVisible() && buyUpgradeBtn.IsClickable(); attempt++)
                {
                    _activeHold = buyUpgradeBtn;
                    yield return buyUpgradeBtn.HoldButton(HoldPerButtonSeconds);
                    _activeHold = null;
                    pressed++;
                    yield return GapBetweenButtonsWait;
                }
            }

            // A round where nothing could be bought means every selected slot is out of reach for now.
            if (pressed == 0) break;
        }

        if (visibleButtons == 0 && !BotManager.ShouldPauseAutoUpgrade())
            WarnRarely("no selected upgrade buttons are visible");
        else if (visibleButtons > 0 && _balancedSweepActive &&
                 BotManager.ShouldPauseAutoUpgrade() && !BotManager.IsTaskExecuting)
            Logger.Info($"[AutoUpgrade] Balanced pass finished across {visibleButtons} visible slot(s) before the next task.");
    }

    private static bool ShouldStopSweep(UncappedUpgradeMode priorityMode) =>
        BotManager.IsTaskExecuting ||
        (priorityMode == UncappedUpgradeMode.Focus && BotManager.ShouldPauseAutoUpgrade());

    /// <summary>
    ///     What the guard does when a step throws: the coroutine is already ending, so the state that drives the
    ///     badge and the hotkey is corrected here instead of through <see cref="Stop" />, which would be stopping
    ///     this coroutine from the inside.
    /// </summary>
    private static void AbortAfterFailure()
    {
        _isRunning = false;
        _balancedSweepActive = false;
        _autoUpgradeRoutineHandle = null;
        _activeHold?.CancelHold();
        _activeHold = null;
        _isEnabled.Value = false;
        MelonPreferences.Save();

        // Stop() promises the upgrades menu is not left open, and the loop that would have closed it is gone.
        // Starting a coroutine here is safe, unlike stopping this one from the inside.
        if (_sceneReady) CloseMenu();
        Logger.Warning("[AutoUpgrade] Disabled after the error above. Re-enable in F1 or press F6 to retry.");
    }

    private static IEnumerator CloseUpgradesMenu()
    {
        if (!Upgrades.IsVisible) yield break;
        yield return Upgrades.Close;
    }

    private static DateTime? _pausedSince;
    private static DateTime _lastPauseWarning = DateTime.MinValue;
    private static DateTime _lastCycleWarning = DateTime.MinValue;
    private static readonly MenuButtonWatch UpgradesButtonWatch = new();
    private static string _holdReason;

    /// <summary>
    ///     Why the game itself says not to buy right now, or null. Separate from the task pause: that one is the
    ///     bot making room for its own tasks, this one is a new account that is not ready for it.
    /// </summary>
    private static string HoldReason()
    {
        if (Planner.VoidCrystalSpender.Busy) return "the planner is spending Void Crystals";
        if (GameTutorial.ShouldHold) return "the game's tutorial is running";
        if (GameUnlocks.Check(GameFeature.Upgrades) == false) return "the game has not unlocked upgrades yet";
        return null;
    }

    /// <summary>Once per change, so a long tutorial step is one line in the log rather than one per minute.</summary>
    private static void ReportHold(string reason)
    {
        if (reason == _holdReason) return;

        var was = _holdReason;
        _holdReason = reason;
        if (reason != null) Logger.Info($"[AutoUpgrade] Waiting: {reason}.");
        else if (was != null) Logger.Info("[AutoUpgrade] Back to buying upgrades.");
    }

    /// <summary>A pause that never ends looks exactly like "auto upgrade does nothing"; say which task holds it.</summary>
    private static void ReportLongPause()
    {
        _pausedSince ??= DateTime.Now;
        if (DateTime.Now - _pausedSince.Value < TimeSpan.FromMinutes(10)) return;
        if (DateTime.Now - _lastPauseWarning < TimeSpan.FromMinutes(10)) return;
        _lastPauseWarning = DateTime.Now;
        Logger.Warning($"[AutoUpgrade] Paused for {(DateTime.Now - _pausedSince.Value).TotalMinutes:0} min: " +
                       $"{BotManager.AutoUpgradePauseReason}.");
    }

    private static void WarnRarely(string what)
    {
        if (DateTime.Now - _lastCycleWarning < TimeSpan.FromMinutes(10)) return;
        _lastCycleWarning = DateTime.Now;
        Logger.Warning($"[AutoUpgrade] Nothing bought: {what}.");
    }
}