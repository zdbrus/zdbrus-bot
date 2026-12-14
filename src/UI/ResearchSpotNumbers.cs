using System;
using System.Collections.Generic;
using System.Linq;
using Firebot.Behaviors.Extra;
using Firebot.Core;
using Firebot.Infrastructure;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Logger = Firebot.Core.Logger;

namespace Firebot.UI;

/// <summary>
///     Shows each node's Research Plan number on the Firestone and Meteorite research trees while one is open
///     (issue #23: "is not so obvious how the sequence is here"). The numbers come from the same node list and the
///     same <see cref="ResearchPlan.ColumnOrder" /> the plan uses, so what the player reads is what the bot does.
///     The labels ignore clicks and are only added as children of the game's own nodes.
/// </summary>
internal static class ResearchSpotNumbers
{
    private const string LabelName = "zdbrusSpotNumber";
    private const float CheckSeconds = 0.5f;
    private const string FirestoneTrees = Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.NodeLoc.Root;
    private const string MeteoriteTrees = P.Menus + "/Library/submenus/meteoriteResearch/submenus";
    private static float _nextCheckAt;
    private static bool _failed;

    public static void Tick()
    {
        if (_failed || Time.unscaledTime < _nextCheckAt) return;
        _nextCheckAt = Time.unscaledTime + CheckSeconds;
        try
        {
            Label(FirestoneNodes());
            Label(MeteoriteNodes());
        }
        catch (Exception e)
        {
            _failed = true;
            Logger.Warning($"[Research] Could not show the plan numbers on the research tree: {e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>The visible Firestone tree's nodes, filtered exactly like Node.NodesOnScreenByColumn.</summary>
    private static List<Transform> FirestoneNodes()
    {
        var tree = Ui.VisibleChildren(FirestoneTrees).FirstOrDefault();
        if (tree == null) return null;
        const string prefix = "firestoneResearch";
        var nodes = new List<Transform>();
        for (var i = 0; i < tree.childCount; i++)
        {
            var node = tree.GetChild(i);
            if (node.name.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(node.name.Substring(prefix.Length), out _)) nodes.Add(node);
        }
        return nodes;
    }

    /// <summary>The visible Meteorite tree's nodes, filtered exactly like MeteoriteResearchTask.NodesByColumn.</summary>
    private static List<Transform> MeteoriteNodes()
    {
        var tree = Ui.VisibleChildren(MeteoriteTrees).FirstOrDefault();
        return tree == null ? null : MeteoriteResearchTask.TreeNodes(tree);
    }

    private static void Label(List<Transform> nodes)
    {
        if (nodes == null || nodes.Count == 0) return;
        var spots = new (float x, float y, float h)[nodes.Count];
        for (var i = 0; i < nodes.Count; i++)
            if (!Ui.TryGetSpot(nodes[i], out spots[i].x, out spots[i].y, out spots[i].h))
                return;
        var order = ResearchPlan.ColumnOrder(spots);
        if (order == null) return;
        for (var spot = 0; spot < order.Length; spot++)
            SetNumber(nodes[order[spot]], (spot + 1).ToString());
    }

    private static void SetNumber(Transform node, string number)
    {
        var existing = node.Find(LabelName);
        if (existing != null)
        {
            var text = existing.GetComponentInChildren<TMP_Text>(true);
            if (text != null && text.text != number) text.text = number;
            return;
        }

        var badge = UiFactory.CreateImage(LabelName, node, new Color(0.05f, 0.05f, 0.08f, 0.85f), false);
        var rect = badge.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(58f, 44f);
        rect.anchoredPosition = new Vector2(4f, -4f);
        badge.transform.SetAsLastSibling();
        var label = UiFactory.CreateLabel(badge.transform, number, 34f, new Color(1f, 0.85f, 0.2f, 1f),
            TextAlignmentOptions.Center);
        var labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        label.fontStyle = FontStyles.Bold;
    }
}
