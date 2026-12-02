using System;

namespace Firebot.Core;

internal enum LiberationScheduleOutcome
{
    DailyCompleted,
    RetrySoon,
    BattleUnresolved
}

internal static class LiberationSchedulePolicy
{
    public static DateTime GetNextRun(DateTime now, LiberationScheduleOutcome outcome, DateTime reset = default)
    {
        return outcome switch
        {
            LiberationScheduleOutcome.DailyCompleted =>
                reset > now && reset < now.AddHours(25) ? reset.AddMinutes(2) : now.AddHours(12),
            LiberationScheduleOutcome.RetrySoon => now.AddMinutes(1),
            LiberationScheduleOutcome.BattleUnresolved => now.AddMinutes(2),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };
    }
}
