using System;

namespace Firebot.Core;

/// <summary>Why the Boss Retry task steps back from the stage it is stuck on (issue #6).</summary>
public enum StageFallbackReason
{
    None,
    LostBoss,
    TimeAtWave
}

/// <summary>
///     Times the wave the battle is on, by the game's own wave counter: a new wave or a new stage restarts the
///     clock. Untimed moments (a boss fight, farming, a stage below your highest) reset it, so only time spent on
///     one wave at your highest stage counts (issue #12). Pure, so regression tests can drive it without the game.
/// </summary>
public sealed class WaveTimeoutTracker
{
    private int _stage;
    private int _wave = -1;
    private DateTime _waveStartedAt;

    public void Reset()
    {
        _stage = 0;
        _wave = -1;
        _waveStartedAt = default;
    }

    public bool Observe(int stage, int wave, bool timed, DateTime now, int maxSeconds)
    {
        if (!timed || stage <= 0 || wave < 0)
        {
            Reset();
            return false;
        }

        if (_waveStartedAt == default || stage != _stage || wave != _wave) _waveStartedAt = now;
        _stage = stage;
        _wave = wave;
        return IsTimedOut(stage, now, maxSeconds);
    }

    public bool IsTimedOut(int stage, DateTime now, int maxSeconds)
        => stage == _stage && maxSeconds > 0 && _waveStartedAt != default && _waveStartedAt <= now &&
           now - _waveStartedAt >= TimeSpan.FromSeconds(Math.Min(maxSeconds, StageFallbackPolicy.SecondsMax));

    public static int LegacyMinutesToSeconds(int minutes)
        => Math.Clamp(minutes, 0, StageFallbackPolicy.SecondsMax / 60) * 60;
}

/// <summary>Decides when Boss Retry falls back instead of pressing "Boss" again.</summary>
public static class StageFallbackPolicy
{
    public const int StagesMin = 1;
    public const int StagesMax = 20;
    public const int SecondsMax = 14_400;

    /// <summary>
    ///     A boss is lost when its fight ended with the "Boss" button back up at the same stage. A wave timeout falls
    ///     back on its own. Nothing happens while a boss fight is still running.
    /// </summary>
    public static StageFallbackReason Decide(bool enabled, int stage, int lostBossStage, bool fightButtonUp,
        bool waveTimedOut, bool bossFightRunning = false)
    {
        if (!enabled || stage <= 1 || bossFightRunning) return StageFallbackReason.None;
        if (lostBossStage == stage && fightButtonUp) return StageFallbackReason.LostBoss;
        return waveTimedOut ? StageFallbackReason.TimeAtWave : StageFallbackReason.None;
    }

    /// <summary>
    ///     Only the waves at your highest stage are timed. A boss fight has its own timer in the game, farming after a
    ///     lost boss repeats waves on purpose, and with the "Boss" button up the bot is the one that decides.
    /// </summary>
    public static bool TimesWave(int stage, int maxStage, bool farming, bool bossFight, bool fightButtonUp)
        => stage > 0 && maxStage > 0 && stage >= maxStage && !farming && !bossFight && !fightButtonUp;

    /// <summary>The stage to step back to: never below stage 1.</summary>
    public static int Target(int stage, int stages)
        => Math.Max(1, stage - Math.Clamp(stages, StagesMin, StagesMax));

    /// <summary>
    ///     A lost boss and a wave timeout both step back Stages To Fall Back. A timeout used to step back exactly one
    ///     stage, which players read as the setting being ignored (issue #23).
    /// </summary>
    public static int Target(int stage, int configuredStages, StageFallbackReason reason)
        => Target(stage, configuredStages);
}

/// <summary>What became of a press of "Boss".</summary>
public enum BossResult
{
    /// <summary>The fight is still running, or the stage cannot be read yet.</summary>
    Pending,
    Beaten,
    NotBeaten,

    /// <summary>The stage went below the one the press was made at (a prestige, or the player moved it).</summary>
    Unknown,

    /// <summary>The player pressed the game's "Leave" button during the fight; not a lost boss (issue #12).</summary>
    Left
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
}

/// <summary>
///     Follows one boss fight from start to end, whether the bot pressed "Boss" or the game started the fight itself
///     after clearing the waves (issue #12: the first fight after a climb back was never logged). Pure, so the
///     regression tests can drive it without the game.
/// </summary>
public sealed class BossFightWatch
{
    /// <summary>A press that starts no fight within this time did nothing.</summary>
    public const int StartSeconds = 5;

    /// <summary>The game's boss timer is about a minute; a fight not over in this time is given up on.</summary>
    public const int GiveUpSeconds = 180;

    private DateTime _since;

    public int Stage { get; private set; }

    /// <summary>The bot's attempt number, or 0 for a fight the game started itself.</summary>
    public int Attempt { get; private set; }

    public bool Started { get; private set; }
    public bool Active => Stage > 0;

    /// <summary>The player pressed the game's "Leave" button during this fight.</summary>
    public bool LeftByPlayer { get; private set; }

    public void Pressed(int stage, int attempt, DateTime now)
    {
        Stage = stage;
        Attempt = attempt;
        Started = false;
        LeftByPlayer = false;
        _since = now;
    }

    public void FightSeen(int stage, DateTime now)
    {
        Stage = stage;
        Attempt = 0;
        Started = true;
        LeftByPlayer = false;
        _since = now;
    }

    /// <summary>The game's "Leave" button was pressed. The bot never presses it, so this is the player.</summary>
    public void PlayerLeft()
    {
        if (Active) LeftByPlayer = true;
    }

    public void Clear()
    {
        Stage = 0;
        Attempt = 0;
        Started = false;
        LeftByPlayer = false;
        _since = default;
    }

    /// <summary>
    ///     A press counts as started once a boss fight shows or the stage moves; before that, the "Boss" button
    ///     still being up is not a lost boss. Once the fight is over the result follows
    ///     <see cref="BossResultPolicy.Decide" />, except that a fight the player left with "Leave" is
    ///     <see cref="BossResult.Left" /> rather than not beaten. <paramref name="gaveUp" /> says the watch should be
    ///     dropped.
    /// </summary>
    public BossResult Observe(bool stageKnown, int stage, bool bossFight, bool fightButtonUp, DateTime now,
        out bool gaveUp)
    {
        gaveUp = false;
        if (!Active) return BossResult.Pending;
        if (!Started)
        {
            if (bossFight || stageKnown && stage > 0 && stage != Stage)
            {
                Started = true;
                _since = now;
            }
            else
            {
                gaveUp = now - _since >= TimeSpan.FromSeconds(StartSeconds);
                return BossResult.Pending;
            }
        }

        var result = bossFight ? BossResult.Pending : BossResultPolicy.Decide(Stage, stageKnown, stage, fightButtonUp);
        if (result == BossResult.NotBeaten && LeftByPlayer) return BossResult.Left;
        if (result == BossResult.Pending) gaveUp = now - _since >= TimeSpan.FromSeconds(GiveUpSeconds);
        return result;
    }
}
