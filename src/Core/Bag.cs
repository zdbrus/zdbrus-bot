using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;

namespace Firebot.Core;

/// <summary>
///     Every currency amount the bot uses, read straight from the game's own currency data: the numbers the bag's
///     Currencies tab shows, without opening the bag or any other screen. They are always current (collecting a
///     reward updates them at once) and read the same in any language. Screen counters such as
///     "currencyInteraction (Gem)/quantity" are answered from here too (issue #23: "checking the currencies tab can
///     and will save lots of strife").
/// </summary>
internal static class Bag
{
    private const string CounterPrefix = "currencyInteraction (";

    /// <summary>The amount of one currency; false when the game's currency data is not loaded yet.</summary>
    public static bool TryGet(CurrencyCode code, out double amount)
    {
        amount = double.NaN;
        try
        {
            var currencies = GameInitialize.HandlerLoader?.currencyHandler?.currencies;
            if (currencies == null || !currencies.TryGetValue(code, out var currency) || currency == null)
                return false;
            amount = currency.amount;
            return double.IsFinite(amount);
        }
        catch (Exception)
        {
            amount = double.NaN;
            return false;
        }
    }

    /// <summary>The amount of one currency, or NaN when it cannot be read.</summary>
    public static double Amount(CurrencyCode code) => TryGet(code, out var amount) ? amount : double.NaN;

    /// <summary>
    ///     A screen counter path such as ".../currencyInteraction (AncientCoin)/quantity" answered from the game's
    ///     data instead of the text on screen. False for any other path, or a currency the data does not have.
    /// </summary>
    public static bool TryCounter(string path, out double amount)
    {
        amount = double.NaN;
        if (path == null || !path.EndsWith("/quantity", StringComparison.Ordinal)) return false;
        var start = path.LastIndexOf(CounterPrefix, StringComparison.Ordinal);
        if (start < 0) return false;
        start += CounterPrefix.Length;
        var end = path.IndexOf(')', start);
        if (end <= start || end != path.Length - "/quantity".Length - 1) return false;
        return Enum.TryParse(path.Substring(start, end - start), out CurrencyCode code) && TryGet(code, out amount);
    }

    /// <summary>Every currency you have, for the log: "Gem 1,234, Ancient coins 40, ...".</summary>
    public static string Summary()
    {
        try
        {
            var currencies = GameInitialize.HandlerLoader?.currencyHandler?.currencies;
            if (currencies == null) return "not loaded yet";
            var parts = new List<string>();
            foreach (CurrencyCode code in Enum.GetValues(typeof(CurrencyCode)))
                if (TryGet(code, out var amount) && amount > 0)
                    parts.Add($"{code} {amount:#,0.##}");
            return parts.Count > 0 ? string.Join(", ", parts) : "empty";
        }
        catch (Exception ex)
        {
            return $"unreadable ({ex.Message})";
        }
    }
}
