using System;
using System.Threading;
using HarmonyLib;
using Il2Cpp;
using Logger = Firebot.Core.Logger;

namespace Firebot.Behaviors.Extra;

/// <summary>
///     Counts the waves the main battle clears, from the game's own BattleMainEventsManager.OnWaveClearance. While
///     the game farms (after a lost boss or a step back) it repeats one wave and its number never changes, so the
///     counter is the only way to tell a quick clear from a wave that is stuck (issue #23). The patch only reads:
///     it never changes what the game does.
/// </summary>
internal static class WaveClears
{
    private static long _count;

    /// <summary>False when the game's method could not be found or patched; farmed waves are then not timed.</summary>
    public static bool Ready { get; private set; }

    public static long Count => Interlocked.Read(ref _count);

    public static void Initialize(HarmonyLib.Harmony harmony)
    {
        try
        {
            var method = AccessTools.Method(typeof(BattleMainEventsManager), nameof(BattleMainEventsManager.OnWaveClearance));
            if (method == null) throw new MissingMethodException(nameof(BattleMainEventsManager), "OnWaveClearance");
            harmony.Patch(method, postfix: new HarmonyMethod(typeof(WaveClears), nameof(Postfix)));
            Ready = true;
        }
        catch (Exception e)
        {
            Ready = false;
            Logger.Warning("[Boss Retry] Cleared waves cannot be counted, so Max Seconds Per Wave times only " +
                           $"waves that are not being farmed. {e.GetType().Name}: {e.Message}");
        }
    }

    private static void Postfix()
    {
        try
        {
            Interlocked.Increment(ref _count);
        }
        catch
        {
            // A game callback: never let it throw into the game.
        }
    }
}
