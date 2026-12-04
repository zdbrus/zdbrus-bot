using System;
using System.Collections.Generic;

namespace Firebot.Core;

internal enum DungeonVisitOutcome
{
    AllDone,
    Locked,
    Lost,
    OutOfTime,
    Unresolved
}

/// <summary>
///     Dungeon missions (#17): which mission to fight next and when to come back. Each dungeon is fought at most once
///     per visit, and a lost one waits for its retry time, so neither a loss nor a Fight button that stays lit can loop.
/// </summary>
internal static class DungeonMissionPolicy
{
    public static readonly TimeSpan LostRetry = TimeSpan.FromHours(4);

    /// <summary>First mission whose Fight button can be pressed and that is not in <paramref name="skip" />; -1 when none.</summary>
    public static int PickNext(IReadOnlyList<string> keys, IReadOnlyList<bool> fightable, ICollection<string> skip)
    {
        for (var i = 0; i < keys.Count && i < fightable.Count; i++)
            if (fightable[i] && !skip.Contains(keys[i]))
                return i;
        return -1;
    }

    /// <summary>When a dungeon lost now may be fought again: 4 hours later, or right after the daily reset if sooner.</summary>
    public static DateTime LostRetryAt(DateTime now, DateTime reset = default)
    {
        var afterReset = LiberationSchedulePolicy.GetNextRun(now, LiberationScheduleOutcome.DailyCompleted, reset);
        return afterReset < now + LostRetry ? afterReset : now + LostRetry;
    }

    /// <param name="lostRetry">Earliest retry time of the dungeons still waiting after a loss, if known.</param>
    public static DateTime NextRun(DateTime now, DungeonVisitOutcome outcome, DateTime reset = default,
        DateTime lostRetry = default)
    {
        var afterReset = LiberationSchedulePolicy.GetNextRun(now, LiberationScheduleOutcome.DailyCompleted, reset);
        return outcome switch
        {
            DungeonVisitOutcome.AllDone or DungeonVisitOutcome.Locked => afterReset,
            DungeonVisitOutcome.Lost => lostRetry > now
                ? lostRetry < afterReset ? lostRetry : afterReset
                : LostRetryAt(now, reset),
            DungeonVisitOutcome.OutOfTime => LiberationSchedulePolicy.GetNextRun(now, LiberationScheduleOutcome.RetrySoon),
            DungeonVisitOutcome.Unresolved =>
                LiberationSchedulePolicy.GetNextRun(now, LiberationScheduleOutcome.BattleUnresolved),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };
    }
}