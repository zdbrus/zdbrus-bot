using Il2Cpp;

namespace Firebot.Utilities;

/// <summary>Currency balances straight from the game's own data, readable without opening any screen.</summary>
internal static class GameCurrencies
{
    /// <summary>The balance, or NaN when the game's data is not loaded or the currency is missing.</summary>
    public static double Balance(CurrencyCode code)
    {
        var currencies = GameInitialize.HandlerLoader?.currencyHandler?.currencies;
        return currencies != null && currencies.TryGetValue(code, out var currency) && currency != null
            ? currency.amount
            : double.NaN;
    }
}
