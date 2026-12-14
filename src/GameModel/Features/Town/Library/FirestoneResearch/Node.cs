using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Firebot.Core;
using Firebot.GameModel.Base;
using Firebot.GameModel.Primitives;
using Firebot.Infrastructure;

namespace Firebot.GameModel.Features.Town.Library.FirestoneResearch;

public enum ResearchSelectionResult
{
    Unavailable,
    Selected,
    Failed
}

public class Node : GameElement
{
    public Node() : base(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.NodeLoc.Root) { }

    private GameElement GetTree() => GetChildren().FirstOrDefault(tree => tree.IsVisible());

    private static GameElement GetGrow(GameElement gameElement) =>
        new(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.NodeLoc.Glow, gameElement);

    private static GameText GetCompletedTxt(GameElement gameElement) =>
        new(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.NodeLoc.CompletedTxt, gameElement);

    private static GameElement GetProgressBar(GameElement gameElement) =>
        new(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.NodeLoc.ProgressBar, gameElement);

    private static bool IsActiveNode(GameElement child)
    {
        if (!child.IsVisible()) return false;

        var grow = GetGrow(child);
        if (grow.IsVisible()) return false;

        var completedTxt = GetCompletedTxt(child);
        if (completedTxt.IsVisible()) return false;

        var progressBar = GetProgressBar(child);
        return progressBar.IsVisible();
    }

    /// <summary>
    ///     Nodes sorted as the player sees them (top to bottom, left to right). Kept for the log that compares orders;
    ///     the priority numbers themselves follow the game's list order.
    /// </summary>
    internal static GameElement[] OrderOnScreen(GameElement[] byName)
    {
        if (byName == null || byName.Length < 2) return byName;
        var spots = new (float x, float y, float h)[byName.Length];
        for (var i = 0; i < byName.Length; i++)
            if (!byName[i].TryGetScreenPosition(out spots[i].x, out spots[i].y, out spots[i].h))
                return byName;

        var order = ScreenOrder(spots);
        if (order == null) return byName;

        var sorted = order.Select(i => byName[i]).ToArray();
        return sorted;
    }

    /// <summary>
    ///     Indexes of the given spots, rows top to bottom and left to right inside a row. Null when the spots do not
    ///     spread out (nothing to sort by).
    /// </summary>
    internal static int[] ScreenOrder((float x, float y, float h)[] spots)
    {
        if (spots == null || spots.Length < 2) return null;
        var minY = spots.Min(s => s.y);
        var maxY = spots.Max(s => s.y);
        var minX = spots.Min(s => s.x);
        var maxX = spots.Max(s => s.x);
        if (maxY - minY < 1e-4f && maxX - minX < 1e-4f) return null;

        // Two nodes are on the same row when they are closer than a third of a node's height.
        var height = spots.Where(s => s.h > 0).Select(s => s.h).DefaultIfEmpty(0f).Average();
        var tolerance = height > 0 ? height / 3f : (maxY - minY) / (spots.Length * 3f);
        var byTop = Enumerable.Range(0, spots.Length).OrderByDescending(i => spots[i].y).ToArray();
        var rows = new List<List<int>>();
        var rowY = float.NaN;
        foreach (var i in byTop)
        {
            if (rows.Count == 0 || Math.Abs(rowY - spots[i].y) > tolerance)
            {
                rows.Add(new List<int>());
                rowY = spots[i].y;
            }

            rows[^1].Add(i);
        }

        return rows.SelectMany(row => row.OrderBy(i => spots[i].x)).ToArray();
    }

    private static string _lastOrdersLogged;

    private static void LogOrders(GameElement[] hierarchy, string prefix)
    {
        if (hierarchy == null || hierarchy.Length < 2) return;
        try
        {
            var byName = hierarchy.OrderBy(node => int.Parse(node.Name.Substring(prefix.Length))).ToArray();
            var onScreen = OrderOnScreen(byName);
            string Join(GameElement[] list) => string.Join(",", list.Select(node => node.Name.Substring(prefix.Length)));
            var line = $"hierarchy {Join(hierarchy)} | name {Join(byName)} | screen {Join(onScreen)}";
            if (line == _lastOrdersLogged) return;
            _lastOrdersLogged = line;
            var differ = Join(hierarchy) != Join(byName) || Join(hierarchy) != Join(onScreen);
            if (differ)
                Logger.Info("[Firestone Research] Node numbers follow the game's list order. Orders seen: " + line);
            else Logger.Debug("[Firestone Research] Node orders agree: " + line);
        }
        catch (Exception e)
        {
            Logger.Debug("[Firestone Research] Could not compare node orders: " + e.Message);
        }
    }

    public IEnumerator Select(int id, Action<ResearchSelectionResult> selected)
    {
        var tree = GetTree();
        const string prefix = "firestoneResearch";
        // Numbered in the order the game lists them under the tree, which is what a player who tried another bot
        // with the same list got right (issue #10). The name order and the screen order are only logged, so a log
        // shows whether the three ever differ.
        var nodes = tree?.GetChildren()
            .Where(node => node.Name.StartsWith(prefix, StringComparison.Ordinal) &&
                           int.TryParse(node.Name.Substring(prefix.Length), out _))
            .ToArray();
        LogOrders(nodes, prefix);
        var child = nodes != null && id > 0 && id <= nodes.Length ? nodes[id - 1] : null;
        if (child == null || !IsActiveNode(child))
        {
            selected(ResearchSelectionResult.Unavailable);
            yield break;
        }

        yield return new GameButton(parent: child).ClickUntil(() => Preview.IsVisible,
            opened => selected(opened ? ResearchSelectionResult.Selected : ResearchSelectionResult.Failed),
            $"Firestone research {id} preview ({child.Name})");
    }

    /// <summary>
    ///     The visible tree's nodes numbered as the player counts them on screen (columns left to right, top to
    ///     bottom), for the Research Plan box. Null when the tree or a node's position cannot be read: the plan
    ///     never guesses which node a number means.
    /// </summary>
    internal GameElement[] NodesOnScreenByColumn()
    {
        const string prefix = "firestoneResearch";
        var nodes = GetTree()?.GetChildren()
            .Where(node => node.Name.StartsWith(prefix, StringComparison.Ordinal) &&
                           int.TryParse(node.Name.Substring(prefix.Length), out _))
            .ToArray();
        if (nodes == null || nodes.Length == 0) return null;
        var spots = new (float x, float y, float h)[nodes.Length];
        for (var i = 0; i < nodes.Length; i++)
            if (!nodes[i].TryGetScreenPosition(out spots[i].x, out spots[i].y, out spots[i].h))
                return null;
        var order = ResearchPlan.ColumnOrder(spots);
        return order?.Select(i => nodes[i]).ToArray();
    }

    /// <summary>Opens the preview of tree spot <paramref name="spot" /> (1-based, on-screen numbering).</summary>
    public IEnumerator SelectSpot(GameElement[] bySpot, int spot, Action<ResearchSelectionResult> selected)
    {
        var child = bySpot != null && spot > 0 && spot <= bySpot.Length ? bySpot[spot - 1] : null;
        if (child == null || !IsActiveNode(child))
        {
            selected(ResearchSelectionResult.Unavailable);
            yield break;
        }

        yield return new GameButton(parent: child).ClickUntil(() => Preview.IsVisible,
            opened => selected(opened ? ResearchSelectionResult.Selected : ResearchSelectionResult.Failed),
            $"Firestone research spot {spot} preview ({child.Name})");
    }

    public IEnumerator SelectAny(Action<ResearchSelectionResult> selected)
    {
        var tree = GetTree();
        var child = tree?.GetChildren().FirstOrDefault(node =>
            node.Name.StartsWith("firestoneResearch", StringComparison.Ordinal) && IsActiveNode(node));

        if (child == null)
        {
            selected(ResearchSelectionResult.Unavailable);
            yield break;
        }

        yield return new GameButton(parent: child).ClickUntil(() => Preview.IsVisible,
            opened => selected(opened ? ResearchSelectionResult.Selected : ResearchSelectionResult.Failed),
            "Firestone research preview");
    }
}