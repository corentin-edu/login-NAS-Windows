using NasConnector.Core.Models;

namespace NasConnector.Core.Services;

public class MigrationInspectionResult
{
    public bool LegacyConfigDetected { get; set; }
    public string LegacyConfigPath { get; set; } = string.Empty;
    public LegacyConfiguration? Configuration { get; set; }
    public List<NasProfile> ConvertedProfiles { get; set; } = new();
    public bool HasWeakPinWarning { get; set; }
    public string WarningMessage { get; set; } = string.Empty;
}

/// <summary>
/// Service de détection et de migration non-destructive de l'ancienne configuration historique.
/// </summary>
public interface IMigrationService
{
    /// <summary>
    /// Inspecte le disque pour détecter la présence de l'ancien fichier config.json sans rien modifier.
    /// </summary>
    Task<MigrationInspectionResult> InspectLegacyConfigurationAsync();

    /// <summary>
    /// Applique la migration : crée d'abord un fichier de sauvegarde .bak de l'ancien fichier,
    /// puis importe les profils (sans importer de secrets faibles).
    /// </summary>
    Task<bool> ApplyMigrationAsync(MigrationInspectionResult inspection, bool createBackup = true);
}

