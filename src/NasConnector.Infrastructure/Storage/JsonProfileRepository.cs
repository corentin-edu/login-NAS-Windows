using System.Text.Encodings.Web;
using System.Text.Json;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;

namespace NasConnector.Infrastructure.Storage;

public class JsonProfileRepository : IProfileRepository
{
    private readonly string _profilesPath;
    private readonly string _settingsPath;
    private readonly string _backupsDirectory;
    private readonly ILoggerService _logger;
    private bool _profilesLoadFailed;
    private bool _settingsLoadFailed;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    public bool ProfilesLoadFailed => _profilesLoadFailed;

    public bool SettingsLoadFailed => _settingsLoadFailed;

    public JsonProfileRepository(ILoggerService logger, string? customDirectory = null)
    {
        _logger = logger;
        string baseDir = !string.IsNullOrWhiteSpace(customDirectory)
            ? customDirectory
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NASConnector");

        if (!Directory.Exists(baseDir))
        {
            Directory.CreateDirectory(baseDir);
        }

        _profilesPath = Path.Combine(baseDir, "profiles.json");
        _settingsPath = Path.Combine(baseDir, "settings.json");
        _backupsDirectory = Path.Combine(baseDir, "backups");

        if (!Directory.Exists(_backupsDirectory))
        {
            Directory.CreateDirectory(_backupsDirectory);
        }
    }

    public async Task<List<NasProfile>> LoadProfilesAsync()
    {
        try
        {
            if (!File.Exists(_profilesPath))
            {
                _profilesLoadFailed = false;
                return new List<NasProfile>();
            }

            string json = await LocalStoreProtection.ReadJsonAsync(_profilesPath);
            var profiles = JsonSerializer.Deserialize<List<NasProfile>>(json, JsonOptions);
            _profilesLoadFailed = false;
            return profiles ?? new List<NasProfile>();
        }
        catch (Exception ex)
        {
            _profilesLoadFailed = true;
            _logger.Error("Erreur lors du chargement des profils JSON. Aucune réécriture du fichier.", ex);
            return new List<NasProfile>();
        }
    }

    public async Task SaveProfilesAsync(IEnumerable<NasProfile> profiles)
    {
        if (_profilesLoadFailed)
        {
            throw new LocalStoreWriteBlockedException(
                "Enregistrement des profils refusé : le fichier local n'a pas pu être relu. Les données existantes n'ont pas été modifiées.");
        }

        try
        {
            string json = JsonSerializer.Serialize(profiles, JsonOptions);
            await LocalStoreProtection.WriteJsonAsync(_profilesPath, json);
            _profilesLoadFailed = false;
            _logger.Info("Profils enregistrés avec succès.");
        }
        catch (Exception ex) when (ex is not LocalStoreWriteBlockedException)
        {
            _logger.Error("Erreur lors de l'enregistrement des profils.", ex);
            throw;
        }
    }

    public async Task<AppSettings> LoadSettingsAsync()
    {
        if (!File.Exists(_settingsPath))
        {
            // Fichier absent : création initiale autorisée (pas d'écrasement de données).
            _settingsLoadFailed = false;
            var defaultSettings = new AppSettings();
            await SaveSettingsAsync(defaultSettings);
            return defaultSettings;
        }

        try
        {
            string json = await LocalStoreProtection.ReadJsonAsync(_settingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            _settingsLoadFailed = false;
            return settings ?? new AppSettings();
        }
        catch (Exception ex)
        {
            _settingsLoadFailed = true;
            _logger.Error("Erreur lors du chargement des paramètres. Aucune réécriture du fichier.", ex);
            return new AppSettings();
        }
    }

    public async Task SaveSettingsAsync(AppSettings settings)
    {
        if (_settingsLoadFailed)
        {
            throw new LocalStoreWriteBlockedException(
                "Enregistrement des paramètres refusé : le fichier local n'a pas pu être relu. Les données existantes n'ont pas été modifiées.");
        }

        try
        {
            settings.LastModifiedAt = DateTime.UtcNow;
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            await LocalStoreProtection.WriteJsonAsync(_settingsPath, json);
            _settingsLoadFailed = false;
            _logger.Info("Paramètres enregistrés avec succès.");
        }
        catch (Exception ex) when (ex is not LocalStoreWriteBlockedException)
        {
            _logger.Error("Erreur lors de l'enregistrement des paramètres.", ex);
            throw;
        }
    }

    public async Task ExportProfileAsync(NasProfile profile, string filePath)
    {
        // Règle de sécurité absolue : aucun mot de passe, PIN ou secret n'est exporté
        var safeCopy = profile.Clone();
        safeCopy.RememberedUsername = string.Empty; // Supprimé par mesure de confidentialité

        string json = JsonSerializer.Serialize(safeCopy, JsonOptions);
        await File.WriteAllTextAsync(filePath, json);
        _logger.Info($"Profil '{profile.Name}' exporté en toute sécurité vers {filePath}");
    }

    public async Task<NasProfile> ImportProfileAsync(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Le fichier de profil spécifié est introuvable.", filePath);
        }

        string json = await File.ReadAllTextAsync(filePath);
        var imported = JsonSerializer.Deserialize<NasProfile>(json, JsonOptions);

        if (imported == null || string.IsNullOrWhiteSpace(imported.Name) || string.IsNullOrWhiteSpace(imported.ServerAddress))
        {
            throw new InvalidDataException("Le fichier de profil importé est invalide ou corrompu.");
        }

        // On assigne un nouvel identifiant pour éviter les collisions
        imported.Id = Guid.NewGuid();
        imported.IsDefault = false;
        imported.RememberedUsername = string.Empty;
        // Meme nettoyage que la creation/modification manuelle (SaveProfileAsync) : un fichier
        // importe ne doit pas echapper a la normalisation de l'adresse.
        imported.ServerAddress = ServerAddressValidator.Normalize(imported.ServerAddress);

        return imported;
    }

    private const int MaxBackupsKept = 20;

    public async Task<string> CreateBackupAsync()
    {
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string backupFile = Path.Combine(_backupsDirectory, $"backup_profiles_{timestamp}.json");

        if (File.Exists(_profilesPath))
        {
            await Task.Run(() => File.Copy(_profilesPath, backupFile, overwrite: true));
            _logger.Info($"Sauvegarde créée : {backupFile}");
            PruneOldBackups();
            return backupFile;
        }

        return string.Empty;
    }

    // Une sauvegarde par clic sur "Créer une sauvegarde" : sans purge, ce dossier grossit sans
    // fin au fil des années. On garde les N plus récentes, le reste ne sert plus a rien.
    private void PruneOldBackups()
    {
        var oldBackups = GetAvailableBackups().Skip(MaxBackupsKept);
        foreach (string backup in oldBackups)
        {
            try { File.Delete(backup); }
            catch (Exception ex) { _logger.Warning($"Impossible de supprimer l'ancienne sauvegarde {backup} : {ex.Message}"); }
        }
    }

    public IReadOnlyList<string> GetAvailableBackups()
    {
        if (!Directory.Exists(_backupsDirectory)) return Array.Empty<string>();
        return Directory.GetFiles(_backupsDirectory, "*.json")
            .OrderByDescending(f => File.GetCreationTime(f))
            .ToList();
    }

    public async Task RestoreBackupAsync(string backupFilePath)
    {
        if (!File.Exists(backupFilePath))
        {
            throw new FileNotFoundException("L'archive de sauvegarde spécifiée est introuvable.", backupFilePath);
        }

        await Task.Run(() =>
        {
            string tempPath = _profilesPath + ".tmp";
            File.Copy(backupFilePath, tempPath, overwrite: true);
            try
            {
                if (File.Exists(_profilesPath))
                {
                    File.Replace(tempPath, _profilesPath, destinationBackupFileName: null);
                }
                else
                {
                    File.Move(tempPath, _profilesPath);
                }
            }
            catch
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                throw;
            }
        });
        // Le fichier a été remplacé : un prochain chargement décidera s'il est lisible.
        _profilesLoadFailed = false;
        _logger.Info($"Sauvegarde restaurée depuis {backupFilePath}");
    }
}
