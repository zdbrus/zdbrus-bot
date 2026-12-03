namespace Firebot.Core;

/// <summary>
///     Notices when the game's own Town, Map and Guild buttons stop answering. On Dec 2 they stayed unusable for
///     two hours while the game kept running: every task that needed a screen did nothing, and only a game
///     restart brought them back. One plain warning per episode says so, instead of a stream of quiet misses.
/// </summary>
public sealed class MenuButtonWatch
{
    /// <summary>Misses in a row, with no click getting through in between, before the warning.</summary>
    public const int MinMisses = 3;

    /// <summary>How long the buttons must have been unusable before the warning, so a slow load never trips it.</summary>
    public const double MinSeconds = 600;

    public enum Outcome
    {
        None,
        Stuck,
        Recovered
    }

    private double? _since;
    private bool _warned;

    public int Misses { get; private set; }

    /// <summary>Seconds since the first miss of the current run, or 0 when the last click got through.</summary>
    public double StuckSeconds(double now) => _since == null ? 0 : now - _since.Value;

    /// <summary>
    ///     Records one attempt. <see cref="Outcome.Stuck" /> once per episode when the buttons have refused
    ///     <see cref="MinMisses" /> times over at least <see cref="MinSeconds" />; <see cref="Outcome.Recovered" />
    ///     on the first click that gets through after that warning.
    /// </summary>
    public Outcome Report(bool clicked, double now)
    {
        if (clicked)
        {
            var recovered = _warned;
            _since = null;
            _warned = false;
            Misses = 0;
            return recovered ? Outcome.Recovered : Outcome.None;
        }

        _since ??= now;
        Misses++;
        if (_warned || Misses < MinMisses || now - _since.Value < MinSeconds) return Outcome.None;
        _warned = true;
        return Outcome.Stuck;
    }
}
