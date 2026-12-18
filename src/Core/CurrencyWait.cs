using System;

namespace Firebot.Core;

/// <summary>
///     The amount a task found it needs before its screen is worth opening again (issue #23: the Tavern, the Exotic
///     Merchant and the Library were opened every time just to read "not enough"). The amount is only trusted while
///     the settings that produced it are unchanged; anything unknown or unreadable means "open the screen".
/// </summary>
internal sealed class CurrencyWait
{
    public double Need { get; private set; } = double.NaN;
    public string Signature { get; private set; }

    public bool Known => double.IsFinite(Need) && Need > 0;

    public void Set(double need, string signature)
    {
        Need = need;
        Signature = signature ?? string.Empty;
    }

    public void Clear()
    {
        Need = double.NaN;
        Signature = null;
    }

    /// <summary>True only when a need is known, the settings still match, and the balance is readable and below it.</summary>
    public bool StillShort(double balance, string signature) =>
        Known && string.Equals(Signature, signature ?? string.Empty, StringComparison.Ordinal) &&
        double.IsFinite(balance) && balance >= 0 && balance < Need;
}
