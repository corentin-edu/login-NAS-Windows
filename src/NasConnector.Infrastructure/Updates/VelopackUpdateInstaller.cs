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

    public bool IsSupported => VelopackRuntimeInfo.IsInstalled;

    public async Task<UpdateAvailable?> CheckAsync(CancellationToken ct = default)
    {
        if (!IsSupported) return null;
        _pending = await _mgr.CheckForUpdatesAsync();
        if (_pending == null) return null;
        return new UpdateAvailable(
            _pending.TargetFullRelease.Version.ToString(),
            _mgr.CurrentVersion?.ToString() ?? "?");
    }

    public async Task DownloadAsync(IProgress<int>? progress = null, CancellationToken ct = default)
    {
        if (_pending == null || !IsSupported) return;
        await _mgr.DownloadUpdatesAsync(_pending, progress);
    }

    public void ApplyAndRestart()
    {
        if (_pending == null || !IsSupported) return;
        _mgr.ApplyUpdatesAndRestart(_pending);
    }
}
