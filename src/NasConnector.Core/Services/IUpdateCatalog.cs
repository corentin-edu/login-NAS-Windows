namespace NasConnector.Core.Services;

public sealed class UpdateCheckResult
{
    public bool ContactedServer { get; init; }
    public bool UpdateAvailable { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? RemoteVersion { get; init; }

    /// <summary>Lien direct vers le NASConnector-Setup.msi de la derniere release, si trouve.</summary>
    public string? MsiDownloadUrl { get; init; }

    /// <summary>Empreinte SHA-256 attendue du .msi, fournie par l'API GitHub Releases.</summary>
    public string? MsiSha256 { get; init; }
}

/// <summary>
/// Consultation du catalogue de versions, et installation silencieuse du .msi
/// quand une mise a jour automatique via Velopack n'est pas possible (installation MSI).
/// </summary>
public interface IUpdateCatalog
{
    Task<UpdateCheckResult> CheckAsync(string? repository, string currentVersion, CancellationToken cancellationToken = default);

    /// <summary>
    /// Telecharge le .msi vers un dossier temporaire, verifie son integrite (empreinte SHA-256
    /// attendue, puis signature Authenticode si le fichier en porte une), et lance une
    /// installation silencieuse (msiexec /qn) dans un processus detache. Renvoie false si le
    /// telechargement, la verification d'integrite ou le lancement echoue ; le fichier
    /// temporaire est alors supprime. L'appelant doit fermer l'application ensuite pour
    /// liberer les fichiers.
    /// </summary>
    Task<bool> DownloadAndLaunchMsiUpdateAsync(string downloadUrl, string? expectedSha256, CancellationToken cancellationToken = default);
}