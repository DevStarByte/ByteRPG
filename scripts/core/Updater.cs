using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Velopack;
using Velopack.Sources;

namespace Bytebloom;

/// Auto-update through Velopack: checks GitHub Releases, downloads a newer version in the background, and
/// installs it the next time the game starts (or right away with "Restart to update" in the settings).
/// Only copies installed with the Bytebloom installer (or its portable zip) update; the editor and `dotnet build` don't.
public static class Updater
{
    const string Repository = "https://github.com/DevStarByte/Bytebloom";

    static UpdateManager? _manager;
    static UpdateInfo? _pending;
    static bool _checking;

    /// A short, player-facing line about the update state ("" until a check ran).
    public static string Status { get; private set; } = "";

    /// The version that's downloaded and waiting, if any.
    public static string? ReadyVersion => _pending?.TargetFullRelease.Version.ToString();

    /// Raised on the main thread whenever Status changes.
    public static event Action? Changed;

    public static bool IsInstalled => Manager()?.IsInstalled == true;

    public static string CurrentVersion => Manager() is { IsInstalled: true, CurrentVersion: { } v } ? v.ToString() : "dev";

    /// Must run first: lets the installer hook install, update and uninstall events, and installs an update
    /// that was downloaded last time. Godot owns the command line, so Velopack gets it from there.
    public static void Startup()
    {
        try
        {
            VelopackApp.Build().SetArgs(OS.GetCmdlineArgs()).Run();
        }
        catch (Exception e)
        {
            GD.PrintErr($"update: startup hook failed: {e.Message}");
        }
    }

    static UpdateManager? Manager()
    {
        try
        {
            if (_manager != null) return _manager;
            // a beta install also gets the next betas; a stable install only stable releases
            _manager = new UpdateManager(Source(false));
            if (_manager.CurrentVersion?.IsPrerelease == true) _manager = new UpdateManager(Source(true));
            return _manager;
        }
        catch
        {
            return null;
        }
    }

    /// GitHub Releases, or a local folder when BYTEBLOOM_UPDATE_SOURCE is set (for testing updates).
    static IUpdateSource Source(bool prerelease) =>
        System.Environment.GetEnvironmentVariable("BYTEBLOOM_UPDATE_SOURCE") is { Length: > 0 } folder
            ? new SimpleFileSource(new DirectoryInfo(folder))
            : new GithubSource(Repository, null, prerelease);

    /// Installed from the [devstarbyte] pacman repo, which handles updates itself.
    public static bool ManagedByPackageManager => OS.GetExecutablePath().StartsWith("/usr/lib/", StringComparison.Ordinal);

    public static async Task CheckAsync()
    {
        if (_checking || _pending != null) return;
        if (ManagedByPackageManager)
        {
            Set(L.T("Update_Pacman"));
            return;
        }

        var m = Manager();
        if (m is not { IsInstalled: true })
        {
            Set(L.T("Update_NotInstalled"));
            return;
        }

        _checking = true;
        try
        {
            Set(L.T("Update_Checking"));
            var info = await m.CheckForUpdatesAsync();
            if (info == null)
            {
                Set(L.T("Update_Latest"));
                return;
            }

            Set(L.T("Update_Downloading", info.TargetFullRelease.Version));
            await m.DownloadUpdatesAsync(info);
            _pending = info;
            GD.Print($"update: {info.TargetFullRelease.Version} downloaded");
            Set(L.T("Update_Ready", info.TargetFullRelease.Version));
        }
        catch (Exception e)
        {
            GD.PrintErr($"update: check failed: {e}");
            Set(L.T("Update_Failed", e.GetType().Name));
        }
        finally
        {
            _checking = false;
        }
    }

    /// Installs the downloaded version once the game has closed, then starts it again. The caller saves and quits.
    public static bool ApplyOnExit()
    {
        if (_manager == null || _pending == null) return false;
        _manager.WaitExitThenApplyUpdates(_pending.TargetFullRelease, false, true);
        return true;
    }

    // Velopack finishes its work on a background thread; Godot UI may only change on the main thread.
    static void Set(string status) => Callable.From(() =>
    {
        Status = status;
        Changed?.Invoke();
    }).CallDeferred();
}
