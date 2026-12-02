using System;
using System.Collections.Generic;

namespace Firebot.Core;

/// <summary>Why the Boss Retry task steps back from the stage it is stuck on (issue #6).</summary>
public enum StageFallbackReason
{
    None,
    LostBoss,
    TimeAtWave
}

/// <summary>
///     Tracks enemy health bars so a successful wave can reset the fallback timer even when the stage number
///     stays the same. Pure, so regression tests can drive it without the game.
/// </summary>
public sealed class WaveTimeoutTracker
{
    private const float HealthIncreaseForNewWave = 0.2f;
    private const float FullHealthForNewWave = 0.999f;
    private readonly Dictionary<int, float> _previousHealth = new();
    private int _stage;
    private DateTime _waveStartedAt;

    public void Reset()
    {
        _stage = 0;
        _waveStartedAt = default;
        _previousHealth.Clear();
    }

    public bool Observe(int stage, IReadOnlyDictionary<int, float> healthBars, DateTime now, int maxMinutes)
    {
        if (stage <= 0 || healthBars == null || healthBars.Count == 0)
        {
            Reset();
            return false;
        }

        foreach (var health in healthBars.Values)
        {
            if (float.IsNaN(health) || float.IsInfinity(health) || health < 0f || health > 1f)
            {
                Reset();
                return false;
            }
        }

        var newWave = _waveStartedAt == default || stage != _stage || IsNewWave(healthBars);
        if (newWave) _waveStartedAt = now;
        _stage = stage;

        _previousHealth.Clear();
        foreach (var health in healthBars)
            _previousHealth[health.Key] = health.Value;

        return IsTimedOut(stage, now, maxMinutes);
    }

    public bool IsTimedOut(int stage, DateTime now, int maxMinutes)
        => stage == _stage && maxMinutes > 0 && _waveStartedAt != default && _waveStartedAt <= now &&
           now - _waveStartedAt >= TimeSpan.FromMinutes(Math.Min(maxMinutes, StageFallbackPolicy.MinutesMax));

    private bool IsNewWave(IReadOnlyDictionary<int, float> healthBars)
    {
        var overlap = false;
        foreach (var health in healthBars)
        {
            if (!_previousHealth.TryGetValue(health.Key, out var previous)) continue;
            overlap = true;
            if (health.Value >= previous + HealthIncreaseForNewWave ||
                health.Value >= FullHealthForNewWave && previous < FullHealthForNewWave)
                return true;
        }

        return !overlap;
    }
}

/// <summary>Decides when Boss Retry falls back instead of pressing "Boss" again.</summary>
public static class StageFallbackPolicy
{
    public const int StagesMin = 1;
    public const int StagesMax = 20;
    public const int MinutesMax = 240;

    /// <summary>
    ///     A boss is lost when the "Boss" button is back up at the same stage the last press was made at. Timed
    ///     fallback applies only after the boss has been tried since the previous fallback.
    /// </summary>
    public static StageFallbackReason Decide(bool enabled, int stage, int lastAttemptStage, bool fightButtonUp,
        bool waveTimedOut, bool triedBossSinceFallback = true)
    {
        if (!enabled || stage <= 1 || !fightButtonUp) return StageFallbackReason.None;
        if (lastAttemptStage == stage) return StageFallbackReason.LostBoss;
        // After a fall back the boss must be tried once at the new stage. Without this, a short wave limit could
        // fall back again before the boss was ever pressed.
        if (!triedBossSinceFallback) return StageFallbackReason.None;
        return waveTimedOut ? StageFallbackReason.TimeAtWave : StageFallbackReason.None;
    }

    /// <summary>The stage to step back to: never below stage 1.</summary>
    public static int Target(int stage, int stages)
        => Math.Max(1, stage - Math.Clamp(stages, StagesMin, StagesMax));

    /// <summary>A wave timeout always steps back one stage; a lost boss keeps the configured distance.</summary>
    public static int Target(int stage, int configuredStages, StageFallbackReason reason)
        => Target(stage, reason == StageFallbackReason.TimeAtWave ? 1 : configuredStages);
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
