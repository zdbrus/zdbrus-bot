using System;
using System.Collections.Generic;
using System.Linq;

namespace Firebot.Core;

/// <summary>
///     Identifies war machine squads by the machines in them instead of by slot number. Setting a squad active can
///     move teams between slots (the activated team takes the active slot and the old team takes its place), so a
///     slot number alone does not say which team is in it.
/// </summary>
internal static class SquadTeamPolicy
{
    /// <summary>A team key that ignores order, or null for an empty or unreadable squad.</summary>
    public static string Signature(IEnumerable<string> machineCodes)
    {
        var codes = machineCodes?.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim())
            .OrderBy(c => c, StringComparer.Ordinal).ToList();
        return codes == null || codes.Count == 0 ? null : string.Join(",", codes);
    }

    /// <summary>
    ///     The slot (1-based) holding <paramref name="team" />, preferring the active slot when several match, or 0
    ///     when no slot holds it.
    /// </summary>
    public static int Locate(IReadOnlyList<string> teams, string team, int activeSlot)
    {
        if (teams == null || team == null) return 0;
        if (activeSlot >= 1 && activeSlot <= teams.Count && teams[activeSlot - 1] == team) return activeSlot;
        for (var i = 0; i < teams.Count; i++)
            if (teams[i] == team) return i + 1;
        return 0;
    }
}
