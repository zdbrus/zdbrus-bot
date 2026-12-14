namespace Firebot.Core;

/// <summary>Which boss fights count as tries, and which stage Temple Prestige measures a run by.</summary>
internal static class BossAttemptPolicy
{
    /// <summary>A boss the game fought by itself counts only at your highest stage, where Temple Prestige looks.</summary>
    public static bool CountsGameFight(int stage, int highest) => stage > 0 && highest > 0 && stage >= highest;

    /// <summary>
    ///     The stage a run is measured by: the game's own highest stage of this run, so a Boss Retry fallback to a
    ///     lower stage does not look like a new run (issue #23). The current stage is used when the highest is
    ///     unreadable.
    /// </summary>
    public static int RunStage(int current, int highest) => highest >= current ? highest : current;

    /// <summary>
    ///     A new run (a prestige) is the highest stage going down. With only the current stage to go on, a drop no
    ///     bigger than the most Boss Retry can step back is a fallback, not a new run.
    /// </summary>
    public static bool IsNewRun(int previousBest, int runStage, bool highestKnown)
        => previousBest > 0 && runStage < previousBest &&
           (highestKnown || runStage < previousBest - StageFallbackPolicy.StagesMax);
}

internal static class BossAttemptTracker
{
    private static int _stage;
    private static int _attempts;

    public static int RecordAttempt(int stage)
    {
        if (stage <= 0) return 0;
        if (stage != _stage)
        {
            _stage = stage;
            _attempts = 0;
        }

        return ++_attempts;
    }

    /// <summary>Takes back an attempt that did not really happen (the player left the fight).</summary>
    public static void Forget(int stage)
    {
        if (stage > 0 && stage == _stage && _attempts > 0) _attempts--;
    }

    public static int CountAtStage(int stage)
        => stage > 0 && stage == _stage ? _attempts : 0;

    public static void Reset()
    {
        _stage = 0;
        _attempts = 0;
    }
}
