using NasConnector.Core.Services;
using Velopack;
using Velopack.Sources;

namespace NasConnector.Infrastructure.Updates;

public sealed class VelopackUpdateInstaller : IUpdateInstaller
{
    private readonly UpdateManager _mgr;
    private readonly ILoggerService? _logger;
    private UpdateInfo? _pending;

    public VelopackUpdateInstaller(string repositoryUrl, ILoggerService? logger = null)
    {
        _mgr = new UpdateManager(new GithubSource(repositoryUrl, null, false));
        _logger = logger;
    }

    // shortcut: returns true always; CheckAsync returns null if not in Velopack context
    public bool IsSupported => true;

    public async Task<UpdateAvailable?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            _pending = await _mgr.CheckForUpdatesAsync();
            if (_pending == null)
            {
                _logger?.Info("MAJ Velopack : aucune mise a jour geree par Velopack (install non geree par Velopack, ou deja a jour).");
                return null;
            }

            return new UpdateAvailable(
                _pending.TargetFullRelease.Version.ToString(),
                _mgr.CurrentVersion?.ToString() ?? "?");
        }
        catch (Exception ex)
        {
            _logger?.Error("MAJ Velopack : echec de la verification (probablement une installation MSI, non geree par Velopack)", ex);
            return null;
        }
    }

    public async Task DownloadAsync(IProgress<int>? progress = null, CancellationToken ct = default)
    {
        if (_pending == null) return;
        try
        {
            Action<int>? onProgress = progress != null ? p => progress.Report(p) : null;
            await _mgr.DownloadUpdatesAsync(_pending, onProgress);
        }
        catch (Exception ex)
        {
            _logger?.Error("MAJ Velopack : echec du telechargement", ex);
        }
    }

    public void ApplyAndRestart()
    {
        if (_pending == null) return;
        try
        {
            _mgr.ApplyUpdatesAndRestart(_pending);
        }
        catch (Exception ex)
        {
            _logger?.Error("MAJ Velopack : echec de l'application de la mise a jour", ex);
        }
    }
}
