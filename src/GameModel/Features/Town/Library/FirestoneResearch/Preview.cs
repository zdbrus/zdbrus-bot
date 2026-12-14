using System;
using System.Collections;
using Firebot.GameModel.Base;
using Firebot.GameModel.Primitives;
using Firebot.Infrastructure;

namespace Firebot.GameModel.Features.Town.Library.FirestoneResearch;

public static class Preview
{
    public static bool IsVisible => new GameElement(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.PreviewLoc.Root).IsVisible();

    public static IEnumerator Close(Action<bool> closed) =>
        new GameButton(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.PreviewLoc.Root + "/bg/closeButton")
            .ClickUntil(() => !IsVisible, closed, "close Firestone research preview");

    public static bool IsUnlocked =>
        new GameText(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.PreviewLoc.UnlockedTxt).IsVisible();

    public static bool IsMaxed =>
        new GameText(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.PreviewLoc.MaxedTxt).IsVisible();

    /// <summary>The research's name as the preview shows it.</summary>
    public static string Name =>
        new GameText(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.PreviewLoc.Root + "/bg/researchName").GetParsedText()?.Trim();

    /// <summary>Reads the preview's "Level 30/50". False when it is not readable.</summary>
    public static bool TryReadLevel(out int level, out int max)
    {
        var text = new GameText(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.PreviewLoc.Root + "/bg/researchLevelText")
            .GetParsedText();
        return TryParseLevel(text, out level, out max);
    }

    internal static bool TryParseLevel(string text, out int level, out int max)
    {
        level = max = 0;
        var match = System.Text.RegularExpressions.Regex.Match(text ?? "", @"(\d+)\s*/\s*(\d+)");
        return match.Success && int.TryParse(match.Groups[1].Value, out level) &&
               int.TryParse(match.Groups[2].Value, out max) && max > 0 && level >= 0 && level <= max;
    }

    public static IEnumerator Start(Action<bool> started)
    {
        if (!ResearchPanel.HasEmptySlot)
        {
            started(false);
            yield break;
        }

        var activeBefore = ResearchPanel.ActiveSlotCount;
        var button = new GameButton(Paths.MenusLoc.CanvasLoc.TownLoc.LibraryLoc.PreviewLoc.ActivateBtn);
        yield return button.ClickUntil(() => !ResearchPanel.HasEmptySlot || ResearchPanel.ActiveSlotCount > activeBefore,
            value =>
            {
                if (value) Firebot.Core.Logger.Info("[Research] A research slot was consumed.");
                started(value);
            }, "Firestone research start");
    }
}