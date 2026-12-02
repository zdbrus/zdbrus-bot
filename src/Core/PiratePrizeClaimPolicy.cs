using System;

namespace Firebot.Core;

internal static class PiratePrizeClaimPolicy
{
    public static bool IsSafePaidClaim(string buttonName, bool insidePiratesPrize, string[] labels, bool hasPrice)
    {
        if (!insidePiratesPrize || hasPrice ||
            !string.Equals(buttonName, "purchasePremiumButton", StringComparison.OrdinalIgnoreCase) ||
            labels == null || labels.Length == 0)
            return false;

        foreach (var label in labels)
            if (!string.Equals(label?.Trim(), "Claim", StringComparison.OrdinalIgnoreCase))
                return false;

        return true;
    }
}
