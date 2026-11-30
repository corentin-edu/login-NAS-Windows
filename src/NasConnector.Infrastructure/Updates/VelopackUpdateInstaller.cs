using NasConnector.Core.Services;
using Velopack;
using Velopack.Sources;

namespace NasConnector.Infrastructure.Updates;

public sealed class VelopackUpdateInstaller : IUpdateInstaller
{
    private readonly UpdateManager _mgr;
    private UpdateInfo? _pending;

    public VelopackUpdateInstaller(string repositoryUrl)
    {
        _mgr = new UpdateManager(new GithubSource(repositoryUrl, null, false));
    }

    // shortcut: returns true always; CheckAsync returns null if not in Velopack context
    public bool IsSupported => true;

    public async Task<UpdateAvailable?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            _pending = await _mgr.CheckForUpdatesAsync();
            if (_pending == null) return null;
            return new UpdateAvailable(
                _pending.TargetFullRelease.Version.ToString(),
                _mgr.CurrentVersion?.ToString() ?? "?");
        }
        catch { return null; }
    }

    public async Task DownloadAsync(IProgress<int>? progress = null, CancellationToken ct = default)
    {
        if (_pending == null) return;
        try
        {
            Action<int>? onProgress = progress != null ? p => progress.Report(p) : null;
            await _mgr.DownloadUpdatesAsync(_pending, onProgress);
        }
        catch { }
    }

    public void ApplyAndRestart()
    {
        if (_pending == null) return;
        try { _mgr.ApplyUpdatesAndRestart(_pending); }
        catch { }
    }
}
