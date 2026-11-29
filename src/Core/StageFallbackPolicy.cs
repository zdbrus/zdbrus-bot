using System;

namespace Firebot.Core;

/// <summary>Why the Boss Retry task steps back from the stage it is stuck on (issue #6).</summary>
public enum StageFallbackReason
{
    None,
    LostBoss,
    TimeAtStage
}

/// <summary>
///     Decides when Boss Retry falls back a few stages instead of pressing "Boss" again. Pure, so the regression
///     tests can drive it without the game.
/// </summary>
public static class StageFallbackPolicy
{
    public const int StagesMin = 1;
    public const int StagesMax = 20;
    public const int MinutesMax = 240;

    /// <summary>
    ///     A boss is lost when the "Boss" button is back up at the same stage the last press was made at. The time
    ///     limit counts from the moment the stage was first reached, and only applies once the boss has been tried
    ///     since the last fall back; 0 turns it off.
    /// </summary>
    public static StageFallbackReason Decide(bool enabled, int stage, int lastAttemptStage, bool fightButtonUp,
        DateTime stageSince, DateTime now, int maxMinutes, bool triedBossSinceFallback = true)
    {
        if (!enabled || stage <= 1 || !fightButtonUp) return StageFallbackReason.None;
        if (lastAttemptStage == stage) return StageFallbackReason.LostBoss;
        // After a fall back the boss must be tried once at the new stage. Without this, a time limit shorter than
        // the retry interval fell back again before the boss was ever pressed (issue #10).
        if (!triedBossSinceFallback) return StageFallbackReason.None;
        if (maxMinutes > 0 && stageSince != default && stageSince <= now &&
            now - stageSince >= TimeSpan.FromMinutes(Math.Min(maxMinutes, MinutesMax)))
            return StageFallbackReason.TimeAtStage;
        return StageFallbackReason.None;
    }

    /// <summary>The stage to step back to: never below stage 1.</summary>
    public static int Target(int stage, int stages)
        => Math.Max(1, stage - Math.Clamp(stages, StagesMin, StagesMax));
}

/// <summary>What became of a press of "Boss".</summary>
public enum BossResult
{
    /// <summary>The fight is still running, or the stage cannot be read yet.</summary>
    Pending,
    Beaten,
    NotBeaten,

    /// <summary>The stage went below the one the press was made at (a prestige, or the player moved it).</summary>
    Unknown
}

/// <summary>
///     Reads the result of a boss press from the live stage and the "Boss" button, whether Stage Fallback is on or
///     off. Pure, so the regression tests can drive it without the game.
/// </summary>
public static class BossResultPolicy
{
    /// <summary>
    ///     Beaten once the stage is past the one the press was made at. Not beaten once the "Boss" button is back up
    ///     at that same stage. Anything else is still pending.
    /// </summary>
    public static BossResult Decide(int pressedStage, bool stageKnown, int stage, bool fightButtonUp)
    {
        if (pressedStage <= 0 || !stageKnown || stage <= 0) return BossResult.Pending;
        if (stage > pressedStage) return BossResult.Beaten;
        if (stage < pressedStage) return BossResult.Unknown;
        return fightButtonUp ? BossResult.NotBeaten : BossResult.Pending;
    }

    /// <summary>
    ///     How long a press may wait for its result inside one run, kept well inside Max Task Runtime so the wait can
    ///     never time the task out. A result not seen in that time is logged at the next try.
    /// </summary>
    public static float WaitSeconds(float maxTaskRuntime)
        => Math.Clamp(maxTaskRuntime / 2f - 3f, 0f, 30f);
}
