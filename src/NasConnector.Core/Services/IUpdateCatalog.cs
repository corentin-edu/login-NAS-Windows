namespace NasConnector.Core.Services;

public sealed class UpdateCheckResult
{
    public bool ContactedServer { get; init; }
    public bool UpdateAvailable { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? RemoteVersion { get; init; }
}

/// <summary>
/// Consultation éventuelle d'un catalogue de versions. Ne télécharge ni n'installe rien.
/// </summary>
public interface IUpdateCatalog
{
    Task<UpdateCheckResult> CheckAsync(string? repository, string currentVersion, CancellationToken cancellationToken = default);
}
