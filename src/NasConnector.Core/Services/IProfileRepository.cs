using NasConnector.Core.Models;

namespace NasConnector.Core.Services;

/// <summary>
/// Gestionnaire de persistance des profils et des paramètres utilisateurs.
/// </summary>
public interface IProfileRepository
{
    /// <summary>
    /// Vrai si le dernier chargement des profils a échoué : toute sauvegarde est alors refusée.
    /// </summary>
    bool ProfilesLoadFailed { get; }

    /// <summary>
    /// Vrai si le dernier chargement des paramètres a échoué : toute sauvegarde est alors refusée.
    /// </summary>
    bool SettingsLoadFailed { get; }

    Task<List<NasProfile>> LoadProfilesAsync();
    Task SaveProfilesAsync(IEnumerable<NasProfile> profiles);

    Task<AppSettings> LoadSettingsAsync();
    Task SaveSettingsAsync(AppSettings settings);

    /// <summary>
    /// Exporte un profil dans un fichier .nasprofile (sans aucun mot de passe ni secret).
    /// </summary>
    Task ExportProfileAsync(NasProfile profile, string filePath);

    /// <summary>
    /// Importe et valide un profil depuis un fichier externe.
    /// </summary>
    Task<NasProfile> ImportProfileAsync(string filePath);

    /// <summary>
    /// Crée une archive de sauvegarde horodatée de la configuration.
    /// </summary>
    Task<string> CreateBackupAsync();

    /// <summary>
    /// Liste les sauvegardes disponibles pour un éventuel retour arrière.
    /// </summary>
    IReadOnlyList<string> GetAvailableBackups();

    /// <summary>
    /// Restaure une sauvegarde spécifique.
    /// </summary>
    Task RestoreBackupAsync(string backupFilePath);
}

