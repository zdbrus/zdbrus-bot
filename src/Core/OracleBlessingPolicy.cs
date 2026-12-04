using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Firebot.Core;

internal enum OracleBlessingMode
{
    Focus,
    Balanced
}

/// <summary>
///     Which Oracle blessings the bot may buy, and in Balance mode which one goes next (#12).
///     Focus fills the checked blessings in priority order; Balance raises the lowest-level checked one, ties going
///     to the higher priority, so glyphs are spread evenly instead of poured into one blessing.
/// </summary>
internal static class OracleBlessingPolicy
{
    public const string Focus = "focus";
    public const string Balanced = "balanced";

    private static readonly Regex FirstNumber = new(@"\d+", RegexOptions.CultureInvariant);

    public static OracleBlessingMode Mode(string value, out bool valid)
    {
        var text = value?.Trim();
        valid = true;
        if (string.Equals(text, Balanced, StringComparison.OrdinalIgnoreCase)) return OracleBlessingMode.Balanced;
        if (string.Equals(text, Focus, StringComparison.OrdinalIgnoreCase)) return OracleBlessingMode.Focus;
        valid = false;
        return OracleBlessingMode.Focus;
    }

    /// <summary>
    ///     Indexes of the blessings the bot may buy, highest priority first. With <paramref name="onlyListed" />
    ///     the blessings missing from the priority list are left alone; otherwise they follow in tile order.
    /// </summary>
    public static List<int> Allowed(IReadOnlyList<string> order, IReadOnlyList<string> names, bool onlyListed)
        => Enumerable.Range(0, names.Count)
            .Select(i => (index: i, rank: PriorityTier.Rank(order, names[i])))
            .Where(item => !onlyListed || item.rank < order.Count)
            .OrderBy(item => item.rank)
            .Select(item => item.index)
            .ToList();

    /// <summary>The level shown on a tile ("5") or a preview ("Level 5/10"); null when unreadable.</summary>
    public static int? Level(string text)
    {
        var match = FirstNumber.Match(text ?? string.Empty);
        return match.Success &&
               int.TryParse(match.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var level)
            ? level
            : null;
    }

    /// <summary>
    ///     Balance: the allowed blessing with the lowest level that is not finished for this visit. Ties keep the
    ///     priority order of <paramref name="allowed" />; unreadable levels go last. -1 when none is left.
    /// </summary>
    public static int NextBalanced(IReadOnlyList<int?> levels, IReadOnlyList<int> allowed, ISet<int> finished)
    {
        var best = -1;
        var bestLevel = int.MaxValue;
        foreach (var index in allowed)
        {
            if (finished.Contains(index)) continue;
            var level = levels[index] ?? int.MaxValue;
            if (best >= 0 && level >= bestLevel) continue;
            best = index;
            bestLevel = level;
        }
        return best;
    }
}