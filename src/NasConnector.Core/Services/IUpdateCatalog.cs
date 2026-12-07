namespace NasConnector.Core.Services;

public sealed class UpdateCheckResult
{
    public bool ContactedServer { get; init; }
    public bool UpdateAvailable { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? RemoteVersion { get; init; }

    /// <summary>Lien direct vers le NASConnector-Setup.msi de la derniere release, si trouve.</summary>
    public string? MsiDownloadUrl { get; init; }
}

/// <summary>
/// Consultation du catalogue de versions, et installation silencieuse du .msi
/// quand une mise a jour automatique via Velopack n'est pas possible (installation MSI).
/// </summary>
public interface IUpdateCatalog
{
    Task<UpdateCheckResult> CheckAsync(string? repository, string currentVersion, CancellationToken cancellationToken = default);

    /// <summary>
    /// Telecharge le .msi vers un emplacement de cache stable (reutilisable d'un demarrage a
    /// l'autre) et renvoie son chemin local, ou null en cas d'echec.
    /// </summary>
    Task<string?> DownloadMsiUpdateAsync(string downloadUrl, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lance une installation silencieuse (msiexec /qn) du .msi deja telecharge a ce chemin,
    /// puis relance l'application, dans un processus detache. Renvoie false si le lancement
    /// echoue. L'appelant doit fermer l'application ensuite pour liberer les fichiers.
    /// </summary>
    Task<bool> LaunchMsiInstallerAsync(string msiPath, CancellationToken cancellationToken = default);
}