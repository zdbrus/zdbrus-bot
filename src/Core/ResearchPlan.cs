using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Firebot.Core;

/// <summary>
///     The Research Plan box for Firestone and Meteorite research (issue #23): "8:5, 9:5, 15, 8" means research
///     tree spot 8 to level 5, then spot 9 to level 5, then max spot 15, then max spot 8.
///     <para>
///         Spots are numbered the way a player counts the tree on screen: columns from left to right, and from top
///         to bottom inside a column. That is how the player who asked for this numbered a tree by hand, and it does
///         not depend on the game's internal list order, which differs from the screen. The numbers apply to the
///         tree that is showing, so a plan is set up once per tree tier.
///     </para>
/// </summary>
internal static class ResearchPlan
{
    public readonly record struct Step(int Spot, int? Level);

    /// <summary>
    ///     Reads the box. Entries are separated by commas, semicolons or spaces; "N" means max, "N:L" means up to
    ///     level L. Entries that are not numbers are returned in bad and ignored, so one typo does not drop the plan.
    /// </summary>
    public static List<Step> Parse(string text, out List<string> bad)
    {
        var steps = new List<Step>();
        bad = new List<string>();
        foreach (var raw in System.Text.RegularExpressions.Regex.Replace(text ?? "", @"\s*:\s*", ":").Split(new[] { ',', ';', ' ', '\n', '\r', '\t' },
                     StringSplitOptions.RemoveEmptyEntries))
        {
            var entry = raw.Trim();
            var parts = entry.Split(':');
            if (parts.Length is < 1 or > 2 || !TryNumber(parts[0], out var spot) ||
                (parts.Length == 2 && !TryNumber(parts[1], out _)))
            {
                bad.Add(entry);
                continue;
            }
            int? level = parts.Length == 2 ? int.Parse(parts[1].Trim(), CultureInfo.InvariantCulture) : null;
            steps.Add(new Step(spot, level));
        }
        return steps;
    }

    private static bool TryNumber(string text, out int value) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 1;

    /// <summary>The level a step asks for: its own level, or the research's max; never above the max.</summary>
    public static int Goal(Step step, int max) =>
        step.Level.HasValue ? (max > 0 ? Math.Min(step.Level.Value, max) : step.Level.Value) : max;

    /// <summary>
    ///     Indexes of the given spots in the order a player counts them: columns left to right, top to bottom inside
    ///     a column. Two spots share a column when their x is closer than a third of a node's height (nodes in one
    ///     column sit exactly above each other; columns are a node's width apart). Null when the spots cannot be
    ///     told apart.
    /// </summary>
    public static int[] ColumnOrder((float x, float y, float h)[] spots)
    {
        if (spots == null || spots.Length == 0) return null;
        if (spots.Length == 1) return new[] { 0 };
        var minY = spots.Min(s => s.y);
        var maxY = spots.Max(s => s.y);
        var minX = spots.Min(s => s.x);
        var maxX = spots.Max(s => s.x);
        if (maxY - minY < 1e-4f && maxX - minX < 1e-4f) return null;

        var height = spots.Where(s => s.h > 0).Select(s => s.h).DefaultIfEmpty(0f).Average();
        var tolerance = height > 0 ? height / 3f : (maxX - minX) / (spots.Length * 3f);
        var byLeft = Enumerable.Range(0, spots.Length).OrderBy(i => spots[i].x).ToArray();
        var columns = new List<List<int>>();
        var columnX = float.NaN;
        foreach (var i in byLeft)
        {
            if (columns.Count == 0 || Math.Abs(columnX - spots[i].x) > tolerance)
            {
                columns.Add(new List<int>());
                columnX = spots[i].x;
            }
            columns[^1].Add(i);
        }

        // Unity's y grows upwards, so the top of a column has the largest y.
        return columns.SelectMany(column => column.OrderByDescending(i => spots[i].y)).ToArray();
    }

    /// <summary>"8 → 5" or "8 → max", for the log.</summary>
    public static string Describe(Step step) => step.Level.HasValue ? $"{step.Spot} → {step.Level}" : $"{step.Spot} → max";
}
