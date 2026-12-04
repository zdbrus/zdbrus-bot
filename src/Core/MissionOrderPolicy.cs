using System;
using System.Collections.Generic;

namespace Firebot.Core;

/// <summary>
///     Picks which idle map mission to start next. Pure, so the regression tests can drive it without the game.
///     <para>
///         "long" mode (issue #12, Odin): keep a set number of long missions running, longest first, and fill the
///         other squads with the shortest missions.
///     </para>
/// </summary>
public static class MissionOrderPolicy
{
    public const string Ascending = "asc";
    public const string Descending = "desc";
    public const string LongFirst = "long";
    public const int LongCountDefault = 2;
    public const int LongCountMax = 10;
    public const int LongMinutesDefault = 90;
    public const int LongMinutesMax = 1440;

    /// <summary>'asc', 'desc' or 'long'. Anything else is 'asc', the guide's advice; <paramref name="valid" /> says which.</summary>
    public static string Normalize(string value, out bool valid)
    {
        var mode = value?.Trim().ToLowerInvariant();
        valid = mode is Ascending or Descending or LongFirst;
        return valid ? mode : Ascending;
    }

    /// <summary>
    ///     At least <paramref name="minutes" /> long. Durations read from the game's "1h 30m" text land a few seconds
    ///     short, so half a minute of slack.
    /// </summary>
    public static bool IsLong(TimeSpan duration, int minutes) => duration.TotalMinutes >= minutes - 0.5;

    /// <summary>
    ///     The index in <paramref name="pending" /> of the mission to start next, or -1 when none is left. In 'long' mode
    ///     the longest long mission comes first while fewer than <paramref name="longCount" /> are running; after that
    ///     the shortest.
    /// </summary>
    public static int Next(IReadOnlyList<TimeSpan> pending, string mode, int longRunning, int longCount,
        int longMinutes)
    {
        if (pending == null || pending.Count == 0) return -1;
        if (mode == LongFirst && longRunning < longCount)
        {
            var longest = -1;
            for (var i = 0; i < pending.Count; i++)
                if (IsLong(pending[i], longMinutes) && (longest < 0 || pending[i] > pending[longest]))
                    longest = i;
            if (longest >= 0) return longest;
        }

        var pick = 0;
        for (var i = 1; i < pending.Count; i++)
            if (mode == Descending ? pending[i] > pending[pick] : pending[i] < pending[pick])
                pick = i;
        return pick;
    }
}