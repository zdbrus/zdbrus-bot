using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Firebot.Behaviors.Extra;
using Firebot.Core;
using Firebot.Core.Tasks;
using Firebot.GameModel.Base;
using Firebot.GameModel.Features.Map;
using Firebot.GameModel.Features.Map.Missions;
using Firebot.GameModel.Shared;
using Firebot.Infrastructure;
using MelonLoader;

namespace Firebot.Behaviors.Map;

public class MapMissionsTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.WorldMap;

    private MelonPreferences_Entry<string> _timeOrder;
    private MelonPreferences_Entry<int> _longCount;
    private MelonPreferences_Entry<int> _longMinutes;
    private bool _invalidOrderLogged;

    protected override string NotificationPath => Paths.BattleLoc.NotificationsLoc.MapMissionsBtn;
    protected override bool UseScheduledTime => true;

    protected override void OnConfigure(MelonPreferences_Category category)
    {
        if (_timeOrder != null) return;

        _timeOrder = category.CreateEntry(
            "mission_time_order",
            "asc",
            "Priority",
            "Sort missions by time required. Use 'asc' (shorter first, the guide's advice), 'desc' (longer first) " +
            "or 'long' (keep Long Missions Running of the longest missions going, then shorter first)."
        );
        _longCount = category.CreateEntry("long_mission_count", MissionOrderPolicy.LongCountDefault,
            "Long Missions Running",
            "With priority 'long': how many long missions to keep running. The rest of your squads take the " +
            $"shortest missions. 0 to {MissionOrderPolicy.LongCountMax}. Default: {MissionOrderPolicy.LongCountDefault}.");
        _longMinutes = category.CreateEntry("long_mission_minutes", MissionOrderPolicy.LongMinutesDefault,
            "Long Mission Minutes",
            "With priority 'long': the shortest time, in minutes, that counts as a long mission. " +
            $"0 to {MissionOrderPolicy.LongMinutesMax}. Default: {MissionOrderPolicy.LongMinutesDefault}.");
        // 0.7.63: the guide runs short missions first. Move players still on the old default once.
        if (BotSettings.TryMarkGuideOrderAdopted("map_missions/mission_time_order@aurora-2026-11"))
        {
            var changed = string.Equals(_timeOrder.Value, "desc", StringComparison.OrdinalIgnoreCase);
            if (changed) _timeOrder.Value = "asc";
            category.SaveToFile();
            if (changed)
                Logger.Info("[Settings] Map missions now run shorter missions first (guide order). Change it in F1.");
        }
    }

    private const string Map = P.Menus + "/WorldMap";
    private const string Missions = Map + "/submenus/mapMissionsSubmenu";
    private const string SquadsText = Map + "/counters/squads/quantity";

    /// <summary>Free squads, read from the "free/total" counter at the top of the map. -1 when unreadable.</summary>
    private static double FreeSquads => Ui.NumberAt(SquadsText);

    public override IEnumerator Execute()
    {
        if (!Ui.Visible(Missions))
        {
            if (Ui.Visible(NotificationPath))
            {
                yield return Notifications.MapMissions;
                yield return Ui.WaitFor(Missions, 2f);
            }

            if (!Ui.Visible(Missions)) yield return Ui.OpenMapSubmenu("mapMissions");
        }

        if (!Ui.Visible(Missions))
        {
            Logger.Warning("[Map Missions] Could not open the map missions screen; retrying in 15 minutes.");
            NextRunTime = DateTime.Now.AddMinutes(15);
            if (Ui.Visible(Map)) yield return MapMission.Close;
            yield break;
        }

        // One pass over the running missions: claim the finished ones, finish the free ones, and note when
        // the next one ends. (This used to be two full passes that opened every running mission twice.)
        DateTime? earliest = null;
        var notOpened = 0;
        foreach (var mission in ScanMissions(m => m.IsActive).ToList())
        {
            var wasCompleted = mission.IsCompleted;
            if (!wasCompleted)
            {
                // Issue #23: "is it necessary to open all running missions every time a mission is completed?" The
                // game's mission data has the time left, so a mission not yet inside the free speed-up window is only
                // noted for the next visit. It is opened when it can be finished or claimed, or when the time left
                // cannot be read. (0.7.99 read the pin's time text, which is hidden while a mission runs.)
                var left = mission.TimeLeft;
                if (left.HasValue && left.Value.TotalSeconds > BotSettings.FreeSpeedupSeconds + 10)
                {
                    var due = DateTime.Now + left.Value - TimeSpan.FromSeconds(BotSettings.FreeSpeedupSeconds);
                    if (!earliest.HasValue || due < earliest.Value) earliest = due;
                    notOpened++;
                    continue;
                }
            }
            yield return mission.Select();

            if (!wasCompleted)
            {
                var speedupBtn = MissionPreview.SpeedupBtn;
                if (speedupBtn.IsVisible() && MissionPreview.CanSpeedup)
                    yield return speedupBtn.Click();
                else
                {
                    // Come back 3 minutes early for the free speed-up, unless this mission is already inside those
                    // 3 minutes and its speed-up still isn't free (new accounts): then wait for the real end, or the
                    // map is reopened on every scan until the timer runs out.
                    var progress = MissionPreview.NextRunTime;
                    var inWindow = (progress - DateTime.Now).TotalSeconds <= BotSettings.FreeSpeedupSeconds;
                    var when = inWindow ? progress.AddSeconds(5) : progress.AddSeconds(-BotSettings.FreeSpeedupSeconds);
                    if (progress != DateTime.MinValue && (!earliest.HasValue || when < earliest.Value)) earliest = when;
                }
            }

            yield return MissionRewardsPopup.Close;
            yield return MissionPreview.Close;
        }

        if (notOpened > 0)
            Logger.Info($"[Map Missions] {notOpened} running mission(s) not opened; the next is due {earliest:HH:mm}.");

        // Start new missions only while squads are free. With every squad busy there is nothing to start,
        // so the whole list is skipped instead of opening each mission to read "not enough squads".
        // The counter can appear after the map itself.
        yield return Ui.WaitUntil(() => FreeSquads >= 0, _ => { }, 4f);
        var free = FreeSquads;
        DateTime? retry = null;
        if (free > 0)
        {
            var mode = Mode();
            var longCount = Math.Clamp(_longCount?.Value ?? MissionOrderPolicy.LongCountDefault, 0,
                MissionOrderPolicy.LongCountMax);
            var longMinutes = Math.Clamp(_longMinutes?.Value ?? MissionOrderPolicy.LongMinutesDefault, 0,
                MissionOrderPolicy.LongMinutesMax);
            var longRunning = mode == MissionOrderPolicy.LongFirst ? CountLongRunning(longMinutes) : 0;
            if (mode == MissionOrderPolicy.LongFirst)
                Debug($"Long missions ({longMinutes}+ min) running: {longRunning} of {longCount}.");
            var scannedAt = DateTime.Now;
            var pending = ScanMissions(m => !m.IsActive && !m.IsCompleted)
                .Select(m => (Pin: m, Duration: m.TimeRequired - scannedAt)).ToList();
            while (pending.Count > 0)
            {
                var next = MissionOrderPolicy.Next(pending.Select(p => p.Duration).ToList(), mode, longRunning,
                    longCount, longMinutes);
                var (mission, duration) = pending[next];
                pending.RemoveAt(next);

                var available = FreeSquads;
                if (available < 0)
                {
                    Logger.Warning("[Map Missions] Lost the free-squad counter while starting missions.");
                    retry = DateTime.Now.AddMinutes(15);
                    break;
                }
                if (available == 0) break;

                yield return mission.Select();

                if (MissionPreview.IsNotEnoughSquads)
                {
                    yield return MissionPreview.Close;
                    continue;
                }

                var endsAt = mission.TimeRequired;
                var squadsBefore = FreeSquads;
                yield return MissionPreview.StartMission;
                var started = false;
                yield return Ui.WaitUntil(() =>
                {
                    var remainingSquads = FreeSquads;
                    return mission.IsActive ||
                           (squadsBefore >= 0 && remainingSquads >= 0 && remainingSquads < squadsBefore);
                }, value => started = value, 5f);
                if (!started)
                {
                    Logger.Warning("[Map Missions] Start control produced no active-mission or free-squad change; stopping new starts.");
                    retry = DateTime.Now.AddMinutes(15);
                    yield return MissionPreview.Close;
                    break;
                }

                var due = endsAt.AddSeconds(-BotSettings.FreeSpeedupSeconds);
                if (due < DateTime.Now) due = endsAt;
                if (endsAt > DateTime.Now && (!earliest.HasValue || due < earliest.Value)) earliest = due;
                if (mode == MissionOrderPolicy.LongFirst && MissionOrderPolicy.IsLong(duration, longMinutes))
                    longRunning++;
            }
        }
        else if (free < 0)
        {
            Logger.Warning("[Map Missions] Could not read the free-squad counter; skipping mission starts. " +
                           $"Map open: {Ui.Visible(Map)}, counter text: '{Ui.Text(SquadsText)}'.");
            retry = DateTime.Now.AddMinutes(15);
        }
        else
            Debug("All squads are busy; skipping new missions.");

        // The earliest end among running and just-started missions decides the next run. With nothing
        // running, fall back to the map's own refresh time.
        NextRunTime = earliest ?? MapMission.NextRunTime;
        if (NextRunTime == DateTime.MinValue)
        {
            Logger.Warning("[Map Missions] No mission or map timer was readable; retrying in 15 minutes.");
            NextRunTime = DateTime.Now.AddMinutes(15);
        }
        if (retry.HasValue && (NextRunTime == DateTime.MinValue || retry.Value < NextRunTime))
            NextRunTime = retry.Value;
        if (NextRunTime < DateTime.Now.AddSeconds(20)) NextRunTime = DateTime.Now.AddSeconds(20);

        yield return MapMission.Close;
    }

    private IEnumerable<MissionPin> ScanMissions(Func<MissionPin, bool> filter = null)
    {
        var missionRoot = new GameElement(Paths.MenusLoc.CanvasLoc.MapLoc.MissionsLoc.PinLoc.Root);
        return missionRoot.GetChildren().Where(root => root.IsVisible())
            .SelectMany(parent => parent.GetChildren().Where(child => child.IsVisible()))
            .Select(pin => new MissionPin(parent: pin))
            .Where(mission => filter == null || filter(mission))
            .ToList();
    }

    /// <summary>
    ///     Running missions at least <paramref name="minutes" /> long. A running mission's pin shows the time left, not
    ///     its length, so the game's own mission length is used; the time left only when that cannot be read.
    /// </summary>
    private int CountLongRunning(int minutes)
    {
        var now = DateTime.Now;
        var count = 0;
        foreach (var mission in ScanMissions(m => m.IsActive && !m.IsCompleted))
        {
            var left = mission.TimeRequired - now;
            var full = mission.FullDuration;
            var length = full.HasValue && full.Value >= left - TimeSpan.FromMinutes(1) ? full.Value : left;
            if (MissionOrderPolicy.IsLong(length, minutes)) count++;
        }

        return count;
    }

    private string Mode()
    {
        var mode = MissionOrderPolicy.Normalize(_timeOrder?.Value, out var valid);
        if (!valid && !_invalidOrderLogged && !string.IsNullOrWhiteSpace(_timeOrder?.Value))
        {
            _invalidOrderLogged = true;
            Logger.Warning($"[Map Missions] Unknown priority '{_timeOrder.Value}'; using 'asc' (shorter first).");
        }

        return mode;
    }
}