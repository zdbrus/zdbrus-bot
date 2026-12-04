using System;
using System.Collections.Generic;
#if !MONO
using Il2Cpp;
#endif

namespace Firebot.Core;

/// <summary>
///     Character level and battle stage, read from the game's data instead of the screen.
///     <para>
///         For character levels, 0 means "not read", never "level zero": the game is asked on every call, and while it cannot
///         answer — scene still loading, character not created — the last value read is returned, or 0 when
///         there has never been one. Callers that gate a feature have to tell those two cases apart, which
///         is what <see cref="TryGetCharacterLevel" /> is for: reading 0 as "too low" would lock every
///         feature on the first scan of the bot.
///     </para>
/// </summary>
public static class PlayerStats
{
    private static readonly HashSet<string> LoggedFailures = new();
    private static int _lastKnownLevel;

    /// <summary>Latest level read, or the last one seen while the game cannot answer. 0 when never read.</summary>
    public static int CharacterLevel
    {
        get
        {
            var level = ReadLevel();
            if (level > 0) _lastKnownLevel = level;

            return _lastKnownLevel;
        }
    }

    /// <summary>False while no level has ever been read. Not the same statement as "the level is 0".</summary>
    public static bool HasKnownLevel => _lastKnownLevel > 0;

    /// <summary>
    ///     Reads the level and says whether it is known. A caller must not fall back to 0 when this returns
    ///     false: no level is not a low level, it is a level that does not exist yet.
    /// </summary>
    public static bool TryGetCharacterLevel(out int level)
    {
        level = CharacterLevel;
        return HasKnownLevel;
    }

    /// <summary>Reads the live stage even with the battle HUD hidden. Never reuses a cached stage.</summary>
    public static bool TryGetCurrentStage(out int stage)
    {
        stage = 0;
        try
        {
            if (!GameInitialize.HasGameLoaded()) return false;
            var battle = GameInitialize.HandlerLoader?.MainBattle;
            if (battle == null) return false;

            int currentStage = battle.CurrentStageNumber;
            if (currentStage <= 0) return false;
            stage = currentStage;
            return true;
        }
        catch (Exception e)
        {
            FailOnce($"stage|{e.GetType().Name}|{e.Message}",
                $"Stage read failed: {e.GetType().Name} - {e.Message}");
            return false;
        }
    }

    /// <summary>The highest stage the player has reached, read from the game. False when it cannot be read.</summary>
    public static bool TryGetMaxStage(out int stage)
    {
        stage = 0;
        try
        {
            if (!GameInitialize.HasGameLoaded()) return false;
            var battle = GameInitialize.HandlerLoader?.MainBattle;
            if (battle == null) return false;
            int max = battle.MaxStageNumber;
            if (max <= 0) return false;
            stage = max;
            return true;
        }
        catch (Exception e)
        {
            FailOnce($"maxstage|{e.GetType().Name}|{e.Message}", $"Max stage read failed: {e.GetType().Name} - {e.Message}");
            return false;
        }
    }

    /// <summary>
    ///     The wave the battle is on within the current stage, and whether the game is farming waves (after a lost
    ///     boss, the stage repeats its waves instead of moving on). False when it cannot be read.
    /// </summary>
    public static bool TryGetCurrentWave(out int wave, out bool farming)
    {
        wave = 0;
        farming = false;
        try
        {
            if (!GameInitialize.HasGameLoaded()) return false;
            var battle = GameInitialize.HandlerLoader?.MainBattle;
            if (battle == null) return false;
            int current = battle.CurrentStageWave;
            bool farm = battle.FarmingWave;
            if (current < 0) return false;
            wave = current;
            farming = farm;
            return true;
        }
        catch (Exception e)
        {
            FailOnce($"wave|{e.GetType().Name}|{e.Message}", $"Wave read failed: {e.GetType().Name} - {e.Message}");
            return false;
        }
    }

    /// <summary>
    ///     Whether a boss fight is running in the main battle, from the game's own flag rather than the screen, so
    ///     it is read with a menu covering the battle too. False when it cannot be read.
    /// </summary>
    public static bool TryGetBossWaveActive(out bool active)
    {
        active = false;
        try
        {
            if (!GameInitialize.HasGameLoaded()) return false;
            var events = GameInitialize.HandlerLoader?.BattleModeManager?.battleMainComponents?.battleEventsManager;
            if (events == null) return false;
            active = events.bossWaveActivated;
            return true;
        }
        catch (Exception e)
        {
            FailOnce($"bosswave|{e.GetType().Name}|{e.Message}", $"Boss fight read failed: {e.GetType().Name} - {e.Message}");
            return false;
        }
    }

    /// <summary>0 when the game is not in a state where the level can be read.</summary>
    private static int ReadLevel()
    {
        try
        {
            if (!GameInitialize.HasGameLoaded()) return 0;

            var loader = GameInitialize.HandlerLoader;
            if (loader == null) return 0;

            var characterLevel = loader.CharacterLevel;
            if (characterLevel == null || !characterLevel.hasLoaded) return 0;

            return characterLevel.Level;
        }
        catch (Exception e)
        {
            // Swallowing this silently would leave every level-gated task waiting forever with nothing in
            // the log to explain it — the exact failure the try/catch was meant to survive. Once per
            // distinct failure: this runs on every scan, and the failure does not change while it lasts.
            FailOnce($"{e.GetType().Name}|{e.Message}", $"Level read failed: {e.GetType().Name} - {e.Message}");
            return 0;
        }
    }

    private static void FailOnce(string key, string message)
    {
        if (LoggedFailures.Add(key)) Logger.Warning($"[PlayerStats] {message}");
    }
}