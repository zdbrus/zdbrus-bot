using System;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Text;
using MelonLoader.Utils;

namespace Firebot.Core;

/// <summary>
///     Release checks and updates run in separate PowerShell processes. The installer waits for the game
///     to exit before replacing the DLL; no network code runs inside the game.
/// </summary>
internal static class UpdateCheck
{
    public const string ReleasesUrl = "https://github.com/zdbrus/zdbrus-bot/releases/latest";

    public static UpdateStatus Status { get; private set; } = UpdateStatus.Disabled;
    public static string Newer { get; private set; }

    private static bool _earlyHelperStarted;
    private static Process _probe;
    private static DateTime _probeStarted;
    private static DateTime _nextCheck;
    private static DateTime _nextPoll;

    private const string ProbeScript = @"
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
" + LatestTagFunction + @"
try {
    [Console]::Out.Write((Get-LatestTag 'ZdbrusBot'))
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
";

    /// <summary>
    ///     Finds the latest release tag. The GitHub API allows 60 checks an hour per internet address, which a
    ///     shared or busy connection can use up, and some networks block api.github.com; then the check failed
    ///     every hour (issue #23). The releases page redirects to the latest tag without either limit, so it is
    ///     the fallback.
    /// </summary>
    private const string LatestTagFunction = @"
function Get-LatestTag([string]$Agent) {
    try {
        $rel = Invoke-RestMethod -Uri 'https://api.github.com/repos/zdbrus/zdbrus-bot/releases/latest' -Headers @{ 'User-Agent' = $Agent } -TimeoutSec 20
        $tag = [string]$rel.tag_name
        if ($tag) { return $tag }
        $apiError = 'no tag in the API reply'
    } catch { $apiError = $_.Exception.Message }
    try {
        $req = [Net.HttpWebRequest]::Create('https://github.com/zdbrus/zdbrus-bot/releases/latest')
        $req.AllowAutoRedirect = $false
        $req.UserAgent = $Agent
        $req.Timeout = 20000
        $res = $req.GetResponse()
        $loc = [string]$res.Headers['Location']
        $res.Close()
        if ($loc -match '/releases/tag/([^/?#]+)') { return [Uri]::UnescapeDataString($Matches[1]) }
        throw ('the releases page did not name a release')
    } catch { throw ('GitHub API: ' + $apiError + '; releases page: ' + $_.Exception.Message) }
}
";

    internal const string InstallerScript = @"
param([int]$GamePid, [string]$GameName, [string]$Dll, [string]$Current, [string]$LogFile, [int]$ForceAfter = 0, [int]$Install = 1)
$ErrorActionPreference = 'Stop'
function Log($m) { Add-Content -Path $LogFile -Value ((Get-Date -Format 's') + ' ' + $m) }
" + LatestTagFunction + @"
try {
    # Unity's crash handler is a child of the game; when the game is force-closed it can linger, and Steam keeps
    # showing Firestone as running until every process the game started has ended.
    $handlers = @()
    try {
        $handlers = @(Get-CimInstance Win32_Process -Filter ('ParentProcessId=' + $GamePid) -ErrorAction Stop |
            Where-Object { $_.Name -like 'UnityCrashHandler*' } | ForEach-Object { [int]$_.ProcessId })
    } catch { }
    if ($ForceAfter -gt 0) {
        try { Wait-Process -Id $GamePid -Timeout $ForceAfter -ErrorAction SilentlyContinue } catch { }
        if (Get-Process -Id $GamePid -ErrorAction SilentlyContinue) {
            Log ('Firestone was still running ' + $ForceAfter + ' seconds after quitting; closing it.')
            Stop-Process -Id $GamePid -Force -ErrorAction SilentlyContinue
        }
    }
    try { Wait-Process -Id $GamePid -ErrorAction Stop } catch {
        if (Get-Process -Id $GamePid -ErrorAction SilentlyContinue) { throw }
    }
    if ($handlers.Count -gt 0) {
        Start-Sleep -Seconds 5
        foreach ($h in $handlers) {
            $p = Get-Process -Id $h -ErrorAction SilentlyContinue
            if ($p -and $p.ProcessName -like 'UnityCrashHandler*') {
                Log 'Closed the leftover crash handler so Steam no longer shows Firestone as running.'
                Stop-Process -Id $h -Force -ErrorAction SilentlyContinue
            }
        }
    }
    if ($Install -eq 0) { return }
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $h = @{ 'User-Agent' = 'ZdbrusBot/' + $Current }
    $tagName = Get-LatestTag ('ZdbrusBot/' + $Current)
    $tag = $tagName.TrimStart('v')
    if ([version]$tag -le [version]$Current) { Log ('Up to date (' + $Current + ').'); return }
    # A fixed address for this release's zip, so the download needs no GitHub API call either.
    $asset = @{ browser_download_url = ('https://github.com/zdbrus/zdbrus-bot/releases/download/' + $tagName + '/ZdbrusBot.zip') }
    $tmp = Join-Path ([IO.Path]::GetTempPath()) ('zdbrusbot_update_' + $tag)
    if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
    New-Item -ItemType Directory $tmp | Out-Null
    $zip = Join-Path $tmp 'u.zip'
    Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $zip -Headers $h -TimeoutSec 120 -UseBasicParsing
    Expand-Archive $zip (Join-Path $tmp 'x') -Force
    $new = Join-Path $tmp 'x\Mods\ZdbrusBot.dll'
    if (-not (Test-Path $new) -or (Get-Item $new).Length -lt 100000) { Log 'Downloaded DLL missing or too small; skipped.'; return }
    if (Get-Process -Name $GameName -ErrorAction SilentlyContinue) {
        Log 'Firestone restarted before the update finished; skipped. Close the game to retry.'
        return
    }
    Copy-Item $Dll ($Dll + '.bak') -Force
    Copy-Item $new $Dll -Force
    Log ('Updated ' + $Current + ' -> ' + $tag + '. Takes effect on next launch.')
    Remove-Item $tmp -Recurse -Force
} catch { Log ('Update failed: ' + $_.Exception.Message) }
";

    public static void Tick()
    {
        if (!BotSettings.AutoUpdate)
        {
            StopProbe();
            Status = UpdateStatus.Disabled;
            Newer = null;
            _nextCheck = DateTime.MinValue;
            return;
        }

        var now = DateTime.UtcNow;
        if (_probe == null)
        {
            if (now >= _nextCheck) StartProbe(now);
            return;
        }
        if (now < _nextPoll) return;
        _nextPoll = now.AddSeconds(1);

        try
        {
            if (!_probe.HasExited)
            {
                if (now - _probeStarted <= TimeSpan.FromSeconds(45)) return;
                StopProbe();
                FailProbe("The release check timed out.", now);
                return;
            }

            var output = _probe.StandardOutput.ReadToEnd();
            var error = CleanError(_probe.StandardError.ReadToEnd());
            var result = UpdateStatusPolicy.Classify(Brand.Version, output, _probe.ExitCode, out var latest);
            _probe.Dispose();
            _probe = null;
            _nextCheck = now.AddHours(1);
            Status = result;
            Newer = latest;
            if (result == UpdateStatus.Failed)
                Logger.Warning($"[Update] Could not check the latest release: {(string.IsNullOrEmpty(error) ? "invalid release version" : error)}.");
            else if (result == UpdateStatus.Available)
            {
                Logger.Info($"[Update] {latest} is available; close the game and wait for the updater before reopening.");
                // Do not rely on the game announcing its own quit: a helper started now waits for the game process
                // to end, however it ends (window closed, Steam stop, crash), and then installs.
                if (BotSettings.AutoUpdate) ScheduleOnExit(true, 0, true);
            }
        }
        catch (Exception e)
        {
            StopProbe();
            FailProbe(e.Message, now);
        }
    }

    /// <summary>
    ///     PowerShell wraps redirected errors in CLIXML ("#< CLIXML" plus progress objects). Only the readable
    ///     message lines are kept, so a failed check says "remote name could not be resolved" and not an XML blob.
    /// </summary>
    internal static string CleanError(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var lines = raw.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith("#<") && !line.StartsWith("<Objs") &&
                           !line.StartsWith("</Objs"));
        return string.Join(" ", lines);
    }

    private static void StartProbe(DateTime now)
    {
        try
        {
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(ProbeScript));
            var psi = ExternalLaunch.Helper("powershell.exe",
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " + encoded);
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            _probe = Process.Start(psi) ?? throw new InvalidOperationException("The update check did not start.");
            _probeStarted = now;
            _nextPoll = now.AddSeconds(1);
            Status = UpdateStatus.Checking;
            Newer = null;
        }
        catch (Exception e)
        {
            FailProbe(e.Message, now);
        }
    }

    private static void FailProbe(string reason, DateTime now)
    {
        Status = UpdateStatus.Failed;
        Newer = null;
        _nextCheck = now.AddHours(1);
        Logger.Warning($"[Update] Could not check the latest release: {reason}");
    }

    public static void StopProbe()
    {
        if (_probe == null) return;
        try
        {
            if (!_probe.HasExited) _probe.Kill();
        }
        catch (Exception e)
        {
            Logger.Warning($"[Update] Could not stop the release check: {e.Message}");
        }
        finally
        {
            _probe.Dispose();
            _probe = null;
        }
    }

    /// <summary>Starts the helper that outlives the game: it can close a game that hangs on exit and install updates.</summary>
    public static void ScheduleOnExit(bool install, int forceAfterSeconds, bool early = false)
    {
        try
        {
            // The early helper already installs when the game ends; the helper started at quit only forces a hung
            // game to close, so two helpers never download and replace the DLL at the same time.
            if (!early && _earlyHelperStarted) install = false;
            if (early && _earlyHelperStarted) return;
            if (!install && forceAfterSeconds <= 0) return;
            var dll = Path.Combine(MelonEnvironment.MelonBaseDirectory, "Mods", "ZdbrusBot.dll");
            if (install && !File.Exists(dll))
            {
                Logger.Debug("[Update] Mods\\ZdbrusBot.dll not found; auto-update skipped.");
                return;
            }

            var userData = Path.Combine(MelonEnvironment.MelonBaseDirectory, "UserData");
            Directory.CreateDirectory(userData);
            var script = Path.Combine(userData, "ZdbrusBot_update.ps1");
            // A helper that is still running may hold the script open, so rewrite it only when it differs.
            if (!File.Exists(script) || File.ReadAllText(script) != InstallerScript)
                File.WriteAllText(script, InstallerScript);
            var log = Path.Combine(userData, "ZdbrusBot_update.log");

            var game = Process.GetCurrentProcess();
            // Without the game's Steam identity, Steam shows the game as closed once it exits instead of waiting
            // for this helper, and stopping the game from Steam does not kill the helper with it.
            var psi = ExternalLaunch.Helper("powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\" " +
                $"-GamePid {game.Id} -GameName \"{game.ProcessName}\" -Dll \"{dll}\" -Current \"{Brand.Version}\" -LogFile \"{log}\" " +
                $"-ForceAfter {Math.Max(0, forceAfterSeconds)} -Install {(install ? 1 : 0)}");
            Process.Start(psi)?.Dispose();
            if (early)
            {
                _earlyHelperStarted = true;
                Logger.Debug("[Update] The updater is waiting for the game to close.");
            }
        }
        catch (Exception e)
        {
            Logger.Warning($"[Update] Could not start the updater: {e.Message}");
        }
    }
}
