namespace NasConnector.Core.Services;

public sealed record UpdateAvailable(string RemoteVersion, string CurrentVersion);

public interface IUpdateInstaller
{
    bool IsSupported { get; }
    Task<UpdateAvailable?> CheckAsync(CancellationToken ct = default);
    Task DownloadAsync(IProgress<int>? progress = null, CancellationToken ct = default);
    void ApplyAndRestart();
}
