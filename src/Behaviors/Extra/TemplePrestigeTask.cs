using System;
using System.Collections;
using System.Globalization;
using Firebot.Core;
using Firebot.Core.Tasks;
using MelonLoader;
using UnityEngine;
using Logger = Firebot.Core.Logger;

namespace Firebot.Behaviors.Extra;

/// <summary>
///     Uses the free empower when growth efficiency drops, boss retries repeat at one stage, or the fallback stall timer
///     expires. Minimum run age and gold boost still guard every trigger.
/// </summary>
public class TemplePrestigeTask : BotTask
{
    public override GameFeature RequiredFeature => GameFeature.TempleOfEternals;

    protected override string NotificationPath => P.Notifications + "/TemplePrestige";
    protected override bool UseScheduledTime => true;
    internal override int SchedulerPriority => 1;

    private const string T = P.Menus + "/TempleOfEternals";
    private const string Info = T + "/submenus/bgNew/prestigeSubmenu/adventureInfo";
    private const string EmpowerPopup = P.Popups + "/EmpowerPopup";
    private const string FreeEmpower = EmpowerPopup + "/bg/empowerBg/empowerButton";
    private const string FreeGain = EmpowerPopup + "/bg/empowerBg/empowerRainingGold/value";
    private const string PrestigeComplete = P.Popups + "/TOEPrestigeComplete";
    private const string Confirmation = P.Popups + "/ActionRequired";
    private const string ConfirmationMessage = Confirmation + "/bg/messageText";
    private const string ConfirmEmpower = Confirmation + "/bg/confirmButton";
    private const string EmpowerQuestion = "Are you sure that you want to empower the temple?";
    private MelonPreferences_Entry<int> _stallMinutes;
    private MelonPreferences_Entry<int> _checkMinutes;
    private MelonPreferences_Entry<int> _bossAttempts;
    private MelonPreferences_Entry<int> _minGain;
    private MelonPreferences_Entry<int> _minHours;
    private MelonPreferences_Entry<int> _bestStage;
    private MelonPreferences_Entry<string> _bestAt;
    private MelonPreferences_Entry<int> _efficiency;
    private MelonPreferences_Entry<double> _lastGain;
    private MelonPreferences_Entry<string> _lastGainAt;
    private MelonPreferences_Entry<double> _lastRunHours;
    private MelonPreferences_Entry<string> _lastRunAt;
    private int _slowStreak;

    internal static string LastDecision { get; private set; } = "No prestige check yet.";
    internal static string LastReading { get; private set; } = "Waiting for the bot to check this run.";
    internal static DateTime? LastCheckedAt { get; private set; }

    protected override void OnConfigure(MelonPreferences_Category c)
    {
        c.CreateEntry("stall_hours", 1, "Hours Without Progress (Legacy)",
            "Replaced by the 30-minute or 1-hour fallback setting.", is_hidden: true);
        _stallMinutes = c.CreateEntry("stall_minutes", 30, "Fallback Stall Timer",
            "Fallback reset delay after no new highest stage.");
        _checkMinutes = c.CreateEntry("check_minutes", 10, "Check Every (Minutes)",
            "How often the bot reads the stage to decide on a prestige. It opens the temple only when a trigger is close. " +
            "1 to 60 minutes. Default: 10.");
        _bossAttempts = c.CreateEntry("boss_attempts", 3, "Boss Attempts Before Reset",
            "Reset after this many boss attempts at the same stage.");
        _minGain = c.CreateEntry("min_gain_percent", 100, "Minimum Gold Boost %",
            "Never empower for less than this extra gold (the +% the temple shows).");
        _minHours = c.CreateEntry("min_hours_played", 1, "Minimum Hours In Run", "Never empower a run younger than this.");
        _efficiency = c.CreateEntry("efficiency_percent", 75, "Growth Rate Threshold %",
            "After two hourly samples below this percentage of the run's average boost growth, empower without waiting for the fallbacks. " +
            "This is an estimate, not a proven optimum. 0 disables this trigger.");
        _lastGain = c.CreateEntry("last_gain", -1.0, "Last Gold Boost Sample", "Kept by the bot.", is_hidden: true);
        _lastGainAt = c.CreateEntry("last_gain_at", "", "Last Sample Time", "Kept by the bot.", is_hidden: true);
        _lastRunHours = c.CreateEntry("last_observed_run_hours", -1.0, "Last Run Age", "Kept by the bot.", is_hidden: true);
        _lastRunAt = c.CreateEntry("last_observed_run_at", "", "Last Run Age Time", "Kept by the bot.", is_hidden: true);
        c.CreateEntry("reference_rate", 0.0, "Previous Run Gain Rate", "Kept for compatibility.", is_hidden: true);
        _bestStage = c.CreateEntry("best_stage", 0, "Best Stage", "Highest stage seen this run (kept by the bot).", is_hidden: true);
        _bestAt = c.CreateEntry("best_stage_at", "", "Best Stage Time", "When the highest stage was reached (kept by the bot).", is_hidden: true);
    }

    private static void Report(string decision, string reading = null)
    {
        LastDecision = decision;
        if (reading != null) LastReading = reading;
        LastCheckedAt = DateTime.Now;
    }

    private void ResetSamples()
    {
        _lastGain.Value = -1;
        _lastGainAt.Value = "";
        _lastRunHours.Value = -1;
        _lastRunAt.Value = "";
        _slowStreak = 0;
    }

    private void InvalidateRate()
    {
        _lastGain.Value = -1;
        _lastGainAt.Value = "";
        _slowStreak = 0;
        MelonPreferences.Save();
    }

    private void DelayBlockedPreview(TimeSpan wait)
    {
        var now = DateTime.Now;
        var next = now + wait;
        if (_efficiency.Value > 0 &&
            DateTime.TryParse(_lastGainAt.Value, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var sampledAt) &&
            sampledAt <= now && sampledAt.AddHours(1) > now && sampledAt.AddHours(1) < next)
            next = sampledAt.AddHours(1);
        NextRunTime = next;
    }

    private bool TryGetStall(out int stage, out double stalled) => TryGetStall(out stage, out stalled, out _);

    private static string StageText(int stage, int highest) => highest > stage ? $"{stage} (highest {highest})" : $"{stage}";

    /// <summary>
    ///     Reads the current stage, and the run's highest stage that the stall timer and boss tries follow. A Boss
    ///     Retry fallback lowers the current stage only; it used to count as a new run and reset both (issue #23).
    /// </summary>
    private bool TryGetStall(out int stage, out double stalled, out int highest)
    {
        stalled = 0;
        highest = 0;
        if (!PlayerStats.TryGetCurrentStage(out stage)) return false;
        var highestKnown = PlayerStats.TryGetMaxStage(out var max) && max > 0;
        highest = BossAttemptPolicy.RunStage(stage, highestKnown ? max : 0);
        var now = DateTime.Now;
        DateTime.TryParse(_bestAt.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at);
        var newRun = BossAttemptPolicy.IsNewRun(_bestStage.Value, highest, highestKnown);
        if (newRun)
        {
            ResetSamples();
            BossAttemptTracker.Reset();
        }
        if (highest > _bestStage.Value || newRun || at == default || at > now)
        {
            _bestStage.Value = highest;
            _bestAt.Value = now.ToString("o");
            MelonPreferences.Save();
            return true;
        }

        stalled = (now - at).TotalHours;
        return true;
    }

    private static IEnumerator CloseTemple(bool closeScreen)
    {
        if (!closeScreen) yield break;
        if (Ui.Visible(EmpowerPopup)) yield return Ui.Click(EmpowerPopup + "/bg/closeButton", 0.5f);
        if (Ui.Visible(T)) yield return Ui.Click(T + "/closeButton", 0.5f);
    }

    private bool StageStillQualifies(int stage, PrestigeTrigger trigger)
        => PlayerStats.TryGetCurrentStage(out var current) && current >= stage &&
           (trigger == PrestigeTrigger.Efficiency || current <= _bestStage.Value);

    private static bool PrestigeConfirmed(int stage)
        => Ui.Visible(PrestigeComplete) ||
           (PlayerStats.TryGetCurrentStage(out var current) && current < stage);

    /// <summary>The configured check interval, kept inside its supported range.</summary>
    internal TimeSpan CheckInterval => TimeSpan.FromMinutes(Math.Clamp(_checkMinutes?.Value ?? 10, 1, 60));

    /// <summary>
    ///     The stage, the stall timer, the boss tries and the hourly sample clock are all readable without the
    ///     temple. When none of them calls for the preview, the run is settled here and nothing is opened or closed.
    /// </summary>
    internal override bool SkipWithoutScreen()
    {
        if (Ui.Visible(EmpowerPopup) || Ui.Visible(T)) return false;
        if (_stallMinutes.Value is < 30 or > 60 || _bossAttempts.Value is < 2 or > 5 ||
            _minGain.Value < 0 || _minHours.Value < 0 || _efficiency.Value < 0)
            return false;
        if (!TryGetStall(out var stage, out var stalled, out var highest)) return false;

        var isStalled = stalled >= _stallMinutes.Value / 60d;
        var bossAttempts = BossAttemptTracker.CountAtStage(highest);
        var hasSampleTime = DateTime.TryParse(_lastGainAt.Value, CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var sampledAt);
        var sampleDue = _efficiency.Value > 0 && (!hasSampleTime || sampledAt > DateTime.Now ||
                        DateTime.Now - sampledAt >= TimeSpan.FromHours(1));
        if (isStalled || sampleDue || bossAttempts >= _bossAttempts.Value) return false;

        BubbleQuietUntil = DateTime.Now.AddMinutes(15);
        NextRunTime = NextQuickCheck(stalled, hasSampleTime ? sampledAt : (DateTime?)null);
        var reading = $"Stage {StageText(stage, highest)} | {stalled:0.0}h without a new best | boss tries {bossAttempts}/{_bossAttempts.Value}";
        Report("Waiting for progress or the next growth sample.", reading);
        return true;
    }

    /// <summary>
    ///     The next check: the configured interval, but never later than the moment the stall timer or the hourly
    ///     sample comes due, so a longer interval does not delay a prestige that is ready.
    /// </summary>
    private DateTime NextQuickCheck(double stalledHours, DateTime? sampledAt)
    {
        var now = DateTime.Now;
        var next = now + CheckInterval;
        var stallDue = now + TimeSpan.FromHours(Math.Max(0, _stallMinutes.Value / 60d - stalledHours));
        if (stallDue < next) next = stallDue;
        if (_efficiency.Value > 0 && sampledAt.HasValue && sampledAt.Value.AddHours(1) < next)
            next = sampledAt.Value.AddHours(1);
        return next < now.AddSeconds(30) ? now.AddSeconds(30) : next;
    }

    public override IEnumerator Execute()
    {
        BubbleQuietUntil = DateTime.Now.AddMinutes(15);
        NextRunTime = DateTime.Now + CheckInterval;
        if (Ui.Visible(Confirmation))
        {
            Report("An existing confirmation needs attention; left untouched.");
            Logger.Warning("Temple: a confirmation was already open; no prestige action attempted.");
            yield break;
        }
        if (_stallMinutes.Value is < 30 or > 60 || _bossAttempts.Value is < 2 or > 5 ||
            _minGain.Value < 0 || _minHours.Value < 0 || _efficiency.Value < 0)
        {
            InvalidateRate();
            Report("Invalid prestige settings; no reset attempted.");
            Logger.Warning("Temple: a prestige threshold is outside its supported range; check the settings.");
            yield break;
        }
        if (_efficiency.Value == 0 && (_lastGain.Value >= 0 || _slowStreak != 0))
            InvalidateRate();

        if (!TryGetStall(out var stage, out var stalled, out var highest))
        {
            InvalidateRate();
            NextRunTime = DateTime.Now.AddMinutes(5);
            Report("Stage unreadable; no reset attempted.", "The current stage could not be read.");
            Logger.Warning("Temple: current stage is unreadable; retrying in five minutes.");
            yield break;
        }

        var isStalled = stalled >= _stallMinutes.Value / 60d;
        var bossAttempts = BossAttemptTracker.CountAtStage(highest);
        var bossRetriesReached = bossAttempts >= _bossAttempts.Value;
        var hasSampleTime = DateTime.TryParse(_lastGainAt.Value, CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var sampledAt);
        var sampleDue = _efficiency.Value > 0 && (!hasSampleTime || sampledAt > DateTime.Now ||
                        DateTime.Now - sampledAt >= TimeSpan.FromHours(1));
        var stageReading = $"Stage {StageText(stage, highest)} | {stalled:0.0}h without a new best | boss tries {bossAttempts}/{_bossAttempts.Value}";
        // Issue #23 (0.7.99 follow-up): "using F2 Temple Prestige does not open it". F2 RUN opens the screen and
        // logs the reading even with nothing due; it still prestiges only on one of the usual triggers.
        if (!isStalled && !sampleDue && !bossRetriesReached && !RunningFromRunNow)
        {
            NextRunTime = NextQuickCheck(stalled, hasSampleTime ? sampledAt : (DateTime?)null);
            Report("Waiting for progress or the next growth sample.", stageReading);
            Logger.Debug($"Temple: {stageReading}; fallback timer is {_stallMinutes.Value} minutes.");
            yield break;
        }

        var previewAlreadyOpen = Ui.Visible(EmpowerPopup);
        var templeWasVisible = Ui.Visible(T);
        var closeScreen = !previewAlreadyOpen && !templeWasVisible;
        if (!previewAlreadyOpen) yield return Ui.OpenTownBuilding("templeOfEternals");
        yield return Ui.WaitFor(T);
        if (!Ui.Visible(T) || !Ui.Visible(Info))
        {
            InvalidateRate();
            NextRunTime = DateTime.Now.AddMinutes(5);
            Report("Temple screen unavailable; no reset attempted.", stageReading);
            Logger.Warning("Temple: the prestige screen did not open; retrying in five minutes.");
            yield return CloseTemple(closeScreen);
            yield break;
        }

        var playedText = Ui.Text(Info + "/adventureTimePlayed");
        if (!PrestigePolicy.TryParseRunHours(playedText, out var played))
        {
            InvalidateRate();
            Report("Run age unreadable; no reset attempted.", stageReading);
            Logger.Warning($"Temple: run age '{playedText}' is unreadable; skipped.");
            yield return CloseTemple(closeScreen);
            yield break;
        }

        DateTime.TryParse(_lastRunAt.Value, CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var previousRunAt);
        var observedAt = DateTime.Now;
        if (PrestigePolicy.RunAgeDiscontinuous(_lastRunHours.Value, played, previousRunAt, observedAt))
        {
            ResetSamples();
            _bestStage.Value = highest;
            _bestAt.Value = DateTime.Now.ToString("o");
            stalled = 0;
            isStalled = false;
            bossRetriesReached = false;
            sampleDue = _efficiency.Value > 0;
            stageReading = $"Stage {stage} | 0.0h without a new best";
            Logger.Info("Temple: new or previously untracked run; cleared old growth samples.");
            BossAttemptTracker.Reset();
        }

        _lastRunHours.Value = played;
        _lastRunAt.Value = observedAt.ToString("o");
        MelonPreferences.Save();
        var opened = previewAlreadyOpen;
        if (!opened)
            yield return Ui.ClickUntil(Ui.Find(Info + "/openEmpowerButton"), () => Ui.Visible(EmpowerPopup),
                value => opened = value, "open free prestige preview", 1f, 4f);
        if (!opened)
        {
            InvalidateRate();
            Report("Prestige preview unavailable; no reset attempted.", stageReading);
            yield return CloseTemple(closeScreen);
            yield break;
        }

        var gainText = Ui.Text(FreeGain);
        if (!PrestigePolicy.TryParseGain(gainText, out var gain))
        {
            InvalidateRate();
            Report("Free gold boost unreadable; no reset attempted.", stageReading + $" | run {played:0.0}h");
            Logger.Warning($"Temple: free preview boost '{gainText}' is unreadable or unsupported; skipped.");
            yield return CloseTemple(closeScreen);
            yield break;
        }

        var reading = $"{stageReading} | run {played:0.0}h | boost {gainText}";
        Logger.Info($"Temple: {reading}.");
        if (gain <= 0)
        {
            if (_efficiency.Value > 0 && sampleDue)
            {
                _lastGain.Value = 0;
                _lastGainAt.Value = DateTime.Now.ToString("o");
                _slowStreak = 0;
                MelonPreferences.Save();
            }
            if (isStalled || bossRetriesReached) DelayBlockedPreview(TimeSpan.FromMinutes(5));
            Report("No gold boost yet; keeping the run.", reading);
            yield return CloseTemple(closeScreen);
            yield break;
        }

        var efficiencyTriggered = false;
        var efficiencyDecision = "Growth rate unavailable; keeping the run.";
        if (sampleDue)
        {
            DateTime.TryParse(_lastGainAt.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out sampledAt);
            var rate = PrestigePolicy.EvaluateRate(gain, played, _lastGain.Value, sampledAt, DateTime.Now,
                _slowStreak, _efficiency.Value);
            _slowStreak = rate.Streak;
            if (rate.State == PrestigeRateState.Invalid) InvalidateRate();
            if (rate.SaveSample)
            {
                _lastGain.Value = gain;
                _lastGainAt.Value = DateTime.Now.ToString("o");
                MelonPreferences.Save();
            }

            efficiencyTriggered = rate.State == PrestigeRateState.Trigger;
            efficiencyDecision = rate.State switch
            {
                PrestigeRateState.Invalid => "Growth rate unavailable; keeping the run.",
                PrestigeRateState.Baseline => "First growth sample for this run.",
                PrestigeRateState.TooSoon => "Waiting for the next hourly growth sample.",
                PrestigeRateState.Slow => "Growth below threshold once; one more sample needed.",
                PrestigeRateState.Trigger => "Growth efficiency threshold reached.",
                _ => "Growth remains above the threshold."
            };
            Logger.Info($"Temple: {efficiencyDecision} Rate {rate.Rate:0.##}%/h; limit {rate.Limit:0.##}%/h.");
        }

        var trigger = PrestigePolicy.SelectTrigger(efficiencyTriggered, bossRetriesReached, isStalled);
        if (trigger == PrestigeTrigger.None)
        {
            Report(efficiencyDecision, reading);
            yield return CloseTemple(closeScreen);
            yield break;
        }

        Logger.Info($"Temple: proceeding on {trigger} trigger.");
        if (gain < _minGain.Value || played < _minHours.Value)
        {
            var wait = gain < _minGain.Value
                ? TimeSpan.FromMinutes(5)
                : TimeSpan.FromHours(Math.Min(Math.Max(_minHours.Value - played, 1 / 60d), 0.5));
            DelayBlockedPreview(wait);
            Report(gain < _minGain.Value ? "Waiting for the minimum gold boost." : "Waiting for the minimum run age.", reading);
            yield return CloseTemple(closeScreen);
            yield break;
        }

        var stageKnown = PlayerStats.TryGetCurrentStage(out var currentStage);
        var latestGainText = Ui.Text(FreeGain);
        var latestAgeText = Ui.Text(Info + "/adventureTimePlayed");
        if (!stageKnown || currentStage < stage ||
            ((trigger != PrestigeTrigger.Efficiency) && currentStage > _bestStage.Value) ||
            !PrestigePolicy.TryParseGain(latestGainText, out var latestGain) || latestGain < gain ||
            !PrestigePolicy.TryParseRunHours(latestAgeText, out var latestAge) ||
            PrestigePolicy.IsNewRun(played, latestAge) || latestAge < _minHours.Value)
        {
            InvalidateRate();
            Report("Run changed during the check; waiting for a fresh reading.", reading);
            Logger.Warning($"Temple: run state or preview changed during the decision; skipped. " +
                $"Stage {stage} -> {(stageKnown ? currentStage.ToString(CultureInfo.InvariantCulture) : "unavailable")}; " +
                $"boost '{gainText}' -> '{latestGainText}'; run age '{playedText}' -> '{latestAgeText}'.");
            yield return CloseTemple(closeScreen);
            yield break;
        }

        var freeButton = Ui.Find(FreeEmpower);
        if (!Ui.Clickable(freeButton) || Ui.HasPriceMarker(freeButton))
        {
            InvalidateRate();
            Report("Free empower control unavailable; no reset attempted.", reading);
            Logger.Warning("Temple: the verified free empower button was unavailable or showed a price; skipped.");
            yield return CloseTemple(closeScreen);
            yield break;
        }

        var freeClicked = false;
        yield return Ui.ClickIf(FreeEmpower,
            () => !Ui.Visible(Confirmation) && !Ui.HasPriceMarker(Ui.Find(FreeEmpower)) &&
                  StageStillQualifies(stage, trigger),
            value => freeClicked = value, 2f, "free temple empower");
        var actionObserved = false;
        if (freeClicked)
            yield return Ui.WaitUntil(() => Ui.Visible(Confirmation) || PrestigeConfirmed(stage),
                value => actionObserved = value, 8f);

        var confirmed = actionObserved && PrestigeConfirmed(stage);
        if (freeClicked && Ui.Visible(Confirmation))
        {
            var confirmationClicked = false;
            yield return Ui.ClickIf(ConfirmEmpower,
                () => Ui.Visible(Confirmation) &&
                      string.Equals(Ui.Text(ConfirmationMessage), EmpowerQuestion, StringComparison.Ordinal) &&
                      !Ui.HasPriceMarker(Ui.Find(ConfirmEmpower)) && StageStillQualifies(stage, trigger),
                value => confirmationClicked = value, 2f, "confirm free temple empower");
            if (!confirmationClicked)
            {
                InvalidateRate();
                Report("Free prestige confirmation could not be verified; left untouched.", reading);
                Logger.Warning($"Temple: confirmation or live stage was not verified; no confirm clicked. " +
                    $"Message: '{Ui.Text(ConfirmationMessage)}'.");
                yield break;
            }
            confirmed = false;
            yield return Ui.WaitUntil(() => PrestigeConfirmed(stage), value => confirmed = value, 8f);
        }
        if (!confirmed)
        {
            InvalidateRate();
            Report("Empower was not confirmed; inspect the game.", reading);
            Logger.Warning("Temple: no completion screen or stage reset was observed; no other popup was clicked.");
            yield break;
        }

        // The stage can reset before the completion screen finishes opening.
        if (!Ui.Visible(PrestigeComplete))
            yield return Ui.WaitUntil(() => Ui.Visible(PrestigeComplete), _ => { }, 8f);

        var startConfirmed = true;
        if (Ui.Visible(PrestigeComplete))
        {
            yield return Ui.WaitUntil(
                () => !Ui.Visible(PrestigeComplete) || Ui.Clickable(PrestigeComplete + "/bg/confirmButton"),
                _ => { }, 5f);
            if (Ui.Visible(PrestigeComplete))
            {
                startConfirmed = false;
                yield return Ui.ClickUntil(Ui.Find(PrestigeComplete + "/bg/confirmButton"),
                    () => !Ui.Visible(PrestigeComplete), value => startConfirmed = value,
                    "start after temple prestige", 1f, 5f);
                if (!startConfirmed) Logger.Warning("Temple: prestige completed, but the new-run start was not confirmed.");
            }
        }

        ResetSamples();
        BossAttemptTracker.Reset();
        _bestStage.Value = 0;
        _bestAt.Value = "";
        MelonPreferences.Save();
        Report(startConfirmed ? "Prestige confirmed; tracking the new run."
            : "Prestige completed; start screen needs attention.", reading);
        Logger.Info($"Temple: {LastDecision}");
    }
}
