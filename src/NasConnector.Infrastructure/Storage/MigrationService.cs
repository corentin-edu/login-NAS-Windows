using System.Text.Json;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Core.Utilities;

namespace NasConnector.Infrastructure.Storage;

public class MigrationService : IMigrationService
{
    private readonly IProfileRepository _profileRepository;
    private readonly ILoggerService _logger;
    private readonly string _legacyPath;

    public MigrationService(IProfileRepository profileRepository, ILoggerService logger, string? customLegacyPath = null)
    {
        _profileRepository = profileRepository;
        _logger = logger;

        if (!string.IsNullOrWhiteSpace(customLegacyPath))
        {
            _legacyPath = customLegacyPath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _legacyPath = Path.Combine(appData, "NAS-Connecteur", "config.json");
        }
    }

    public async Task<MigrationInspectionResult> InspectLegacyConfigurationAsync()
    {
        var result = new MigrationInspectionResult
        {
            LegacyConfigPath = _legacyPath,
            LegacyConfigDetected = File.Exists(_legacyPath)
        };

        if (!result.LegacyConfigDetected)
        {
            return result;
        }

        try
        {
            string json = await File.ReadAllTextAsync(_legacyPath);
            var legacy = JsonSerializer.Deserialize<LegacyConfiguration>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (legacy == null) return result;

            result.Configuration = legacy;

            // Analyse de sécurité : détection du sel statique faible
            if (legacy.Security != null && legacy.Security.RequirePin)
            {
                result.HasWeakPinWarning = true;
                result.WarningMessage = "L'ancienne configuration utilise un code PIN avec un sel statique historique non sécurisé. " +
                                        "Ce secret ne sera PAS importé comme secret valide afin de garantir la sécurité de votre poste.";
            }

            // Conversion des profils
            if (legacy.Profiles != null)
            {
                foreach (var lp in legacy.Profiles)
                {
                    if (string.IsNullOrWhiteSpace(lp.Name) || string.IsNullOrWhiteSpace(lp.Server))
                        continue;

                    var p = new NasProfile
                    {
                        Id = Guid.NewGuid(),
                        Name = lp.Name.Trim(),
                        ServerAddress = lp.Server.Trim(),
                        IsDefault = string.Equals(lp.Name, legacy.ActiveProfile, StringComparison.OrdinalIgnoreCase)
                    };

                    if (!string.IsNullOrWhiteSpace(lp.HomeShare))
                    {
                        p.Shares.Add(new ShareMapping
                        {
                            ShareName = lp.HomeShare.Trim(),
                            PreferredDriveLetter = NormalizeLegacyDrive(lp.HomeDrive),
                            Description = "Espace Personnel (issu de l'ancienne configuration)",
                            OpenInExplorerOnConnect = true
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(lp.PublicShare))
                    {
                        p.Shares.Add(new ShareMapping
                        {
                            ShareName = lp.PublicShare.Trim(),
                            PreferredDriveLetter = NormalizeLegacyDrive(lp.PublicDrive),
                            Description = "Espace Public (issu de l'ancienne configuration)",
                            OpenInExplorerOnConnect = false
                        });
                    }

                    result.ConvertedProfiles.Add(p);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Erreur lors de l'inspection de l'ancienne configuration.", ex);
        }

        return result;
    }

    public async Task<bool> ApplyMigrationAsync(MigrationInspectionResult inspection, bool createBackup = true)
    {
        if (inspection.ConvertedProfiles.Count == 0) return false;

        string? backup = null;
        try
        {
            if (createBackup && File.Exists(_legacyPath))
            {
                string dir = Path.GetDirectoryName(_legacyPath)!;
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                backup = Path.Combine(dir, $"config_legacy_backup_{timestamp}.json");
                await Task.Run(() => File.Copy(_legacyPath, backup, overwrite: true));
                _logger.Info($"Sauvegarde préalable créée pour l'ancienne configuration : {backup}");
            }

            var currentProfiles = await _profileRepository.LoadProfilesAsync();
            var merged = new List<NasProfile>(currentProfiles);

            foreach (var p in inspection.ConvertedProfiles)
            {
                // Éviter les doublons exacts par nom
                if (!merged.Any(m => string.Equals(m.Name, p.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    merged.Add(p);
                }
            }

            // S'il n'y avait aucun profil par défaut, on en désigne un
            if (!merged.Any(m => m.IsDefault) && merged.Count > 0)
            {
                merged[0].IsDefault = true;
            }

            await _profileRepository.SaveProfilesAsync(merged);
            _logger.Info($"Migration réussie : {inspection.ConvertedProfiles.Count} profil(s) importé(s).");

            // L'ancienne configuration (et sa sauvegarde) peuvent contenir un PIN avec un sel
            // faible connu : une fois les profils repris avec succes, ils ne servent plus a
            // rien et ne doivent pas trainer indefiniment sur le disque.
            TryDeleteLegacyFile(_legacyPath);
            TryDeleteLegacyFile(backup);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error("Échec lors de l'application de la migration.", ex);
            return false;
        }
    }

    private void TryDeleteLegacyFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex)
        {
            _logger.Warning($"Impossible de supprimer l'ancienne configuration {path} : {ex.Message}");
        }
    }

    private static string NormalizeLegacyDrive(string? drive)
    {
        if (string.IsNullOrWhiteSpace(drive))
        {
            return string.Empty;
        }

        string normalized = DriveLetterHelper.NormalizeDriveLetter(drive);
        return DriveLetterHelper.IsValidDriveLetter(normalized) ? normalized : string.Empty;
    }
}

