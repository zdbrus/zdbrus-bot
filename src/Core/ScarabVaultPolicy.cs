namespace Firebot.Core;

internal static class ScarabVaultPolicy
{
    internal static bool ShouldCheck(bool enabled, bool dedicatedTaskEnabled, bool afterScarabPlay)
        => enabled && (afterScarabPlay || !dedicatedTaskEnabled);
}
