using System;

namespace Firebot.Core;

internal static class LiberationDifficultyPolicy
{
    /// <summary>The campaign difficulty selector shows at most this many stars.</summary>
    public const int MaxStars = 6;

    /// <summary>
    ///     The star levels to run for a setting. "current" is whatever difficulty the campaign is on, and "all" is every
    ///     level from one star up (the task stops at the first level the game does not let it switch to).
    /// </summary>
    public static bool TryResolveTargets(string value, int currentStars, out int[] targets)
    {
        switch ((value ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "current":
                targets = currentStars is >= 1 and <= MaxStars ? new[] { currentStars } : Array.Empty<int>();
                return targets.Length > 0;
            case "all":
                targets = new[] { 1, 2, 3, 4, 5, 6 };
                return true;
            default:
                return TryGetTargets(value, out targets);
        }
    }

    public static bool TryGetTargets(string value, out int[] targets)
    {
        switch ((value ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "easy":
                targets = new[] { 1 };
                return true;
            case "normal":
                targets = new[] { 2 };
                return true;
            case "both":
                targets = new[] { 1, 2 };
                return true;
            default:
                targets = Array.Empty<int>();
                return false;
        }
    }

    /// <summary>
    ///     Under "All" the next-difficulty arrow stays clickable on a level the player has not unlocked; the game shows a
    ///     message and the stars stay put. That is the end of the unlocked levels, not a failed switch.
    /// </summary>
    public static bool ReachedLockedLevel(bool runAll, int direction, int starsBefore, int starsAfter, bool messageShown) =>
        runAll && direction > 0 && messageShown && starsBefore is >= 1 and <= MaxStars && starsAfter == starsBefore;

    public static bool TryGetStep(int currentStars, int targetStars, out int direction)
    {
        direction = 0;
        if (currentStars is < 1 or > MaxStars || targetStars is < 1 or > MaxStars) return false;
        direction = Math.Sign(targetStars - currentStars);
        return true;
    }
}
