namespace NasConnector.Core.Services;

public sealed class UpdateCheckResult
{
    public bool ContactedServer { get; init; }
    public bool UpdateAvailable { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? RemoteVersion { get; init; }

    /// <summary>Lien direct vers le NASConnector-Setup.msi de la derniere release, si trouve.</summary>
    public string? MsiDownloadUrl { get; init; }

    /// <summary>Notes de version (changelog) publiees avec la release, si trouvees.</summary>
    public string? ReleaseNotes { get; init; }

    /// <summary>Empreinte SHA-256 du .msi publiee par GitHub (champ "digest" de l'asset), si trouvee.</summary>
    public string? MsiSha256 { get; init; }
}

/// <summary>Une entree de l'historique des mises a jour (ecran "changelog").</summary>
public sealed class ReleaseHistoryEntry
{
    public string Version { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public DateTimeOffset? PublishedAt { get; init; }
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
    /// l'autre) et renvoie son chemin local, ou null en cas d'echec. <paramref name="progress"/>
    /// recoit un pourcentage (0-100) a chaque tranche telechargee, si la taille totale est connue.
    /// </summary>
    /// <summary>
    /// <paramref name="expectedSha256"/>, si fourni, est compare a l'empreinte SHA-256 reelle
    /// du fichier telecharge : en cas de non-correspondance, le fichier est supprime et null
    /// est renvoye (fichier altere en route, ou source compromise).
    /// </summary>
    Task<string?> DownloadMsiUpdateAsync(string downloadUrl, IProgress<int>? progress = null, string? expectedSha256 = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lance une installation silencieuse (msiexec /qn) du .msi deja telecharge a ce chemin,
    /// puis relance l'application, dans un processus detache. Renvoie false si le lancement
    /// echoue. L'appelant doit fermer l'application ensuite pour liberer les fichiers.
    /// </summary>
    Task<bool> LaunchMsiInstallerAsync(string msiPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Liste les dernieres releases publiees (pas seulement la plus recente), pour l'ecran
    /// "historique des mises a jour". Renvoie une liste vide en cas d'echec reseau.
    /// </summary>
    Task<List<ReleaseHistoryEntry>> ListRecentReleasesAsync(string? repository, int maxCount = 10, CancellationToken cancellationToken = default);
}