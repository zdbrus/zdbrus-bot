using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Firebot.Core;

/// <summary>
///     Starts browsers and helpers without the game's Steam identity. Steam launches the game with variables such as
///     SteamAppId/SteamGameId, and its overlay registers every process that inherits them as the game. A browser opened
///     from the game, and anything that browser later opened, kept Steam showing Firestone as running or "Stopping"
///     after the game had closed.
/// </summary>
internal static class ExternalLaunch
{
    private static readonly string[] SteamMarkers = { "STEAM", "VALVE", "FOSSILIZE" };

    private static readonly string[] SteamNames =
        { "EnableConfiguratorSupport", "SDL_GAMECONTROLLER_IGNORE_DEVICES" };

    internal static bool IsSteamVariable(string name) =>
        !string.IsNullOrEmpty(name) &&
        (SteamMarkers.Any(marker => name.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0) ||
         SteamNames.Any(steamName => string.Equals(name, steamName, StringComparison.OrdinalIgnoreCase)));

    public static void StripSteamEnvironment(ProcessStartInfo psi)
    {
        foreach (var name in psi.Environment.Keys.Where(IsSteamVariable).ToList())
            psi.Environment.Remove(name);
    }

    /// <summary>A hidden helper process that Steam does not count as part of the game.</summary>
    public static ProcessStartInfo Helper(string fileName, string arguments)
    {
        var psi = new ProcessStartInfo(fileName, arguments) { UseShellExecute = false, CreateNoWindow = true };
        StripSteamEnvironment(psi);
        return psi;
    }

    /// <summary>
    ///     Opens a link in the default browser through a fresh Explorer process, so the browser is not a child of the
    ///     game and does not inherit its Steam identity. Falls back to Unity's own opener if that fails.
    /// </summary>
    public static void OpenUrl(string url)
    {
        try
        {
            var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            var psi = new ProcessStartInfo(explorer, "\"" + url + "\"") { UseShellExecute = false };
            StripSteamEnvironment(psi);
            Process.Start(psi)?.Dispose();
        }
        catch (Exception e)
        {
            Logger.Debug($"[Links] Could not open {url} outside the game ({e.Message}); using the game's opener.");
            Application.OpenURL(url);
        }
    }
}
