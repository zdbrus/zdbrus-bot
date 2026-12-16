using Firebot.Core;

internal static class CurrencyWaitTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    /// <summary>Issue #23: the Tavern, Merchant and Library stay closed only while a known need is still unmet.</summary>
    public static void WaitsOnlyWhileShort()
    {
        var wait = new CurrencyWait();
        Check(!wait.StillShort(0, "beer"), "nothing known yet must mean the screen is opened");

        wait.Set(1500, "beer");
        Check(wait.StillShort(1003, "beer"), "1003 beer of 1500 for a token stays closed");
        Check(!wait.StillShort(1500, "beer"), "exactly enough opens it");
        Check(!wait.StillShort(2000, "beer"), "more than enough opens it");
        Check(!wait.StillShort(double.NaN, "beer"), "an unreadable balance opens it");
        Check(!wait.StillShort(-1, "beer"), "a negative balance is unreadable and opens it");

        // Odin's library log: have 1660, cost 900, keep 1200, so 2100 are needed.
        wait.Set(900 + 1200, "1200|order|plan");
        Check(wait.StillShort(1660, "1200|order|plan"), "1660 of 2100 meteorites stays closed");
        Check(!wait.StillShort(1660, "0|order|plan"), "a changed reserve opens it again");
        Check(!wait.StillShort(1660, "1200|other|plan"), "a changed plan or priority opens it again");

        wait.Clear();
        Check(!wait.StillShort(0, "1200|order|plan"), "a cleared need opens it");
        wait.Set(double.NaN, "x");
        Check(!wait.StillShort(0, "x"), "an unreadable price never keeps it closed");
        wait.Set(0, "x");
        Check(!wait.StillShort(0, "x"), "a zero price never keeps it closed");
    }
}
