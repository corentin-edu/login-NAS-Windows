using Microsoft.VisualStudio.TestTools.UnitTesting;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Infrastructure.Storage;

namespace NasConnector.Infrastructure.Tests;

[TestClass]
public class MigrationServiceTests
{
    private string _tempDirectory = string.Empty;
    private string _fakeLegacyConfigPath = string.Empty;
    private ILoggerService _logger = null!;
    private IProfileRepository _profileRepo = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "NasConnector_MigrationTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        _fakeLegacyConfigPath = Path.Combine(_tempDirectory, "config.json");

        _logger = new FileLoggerService(Path.Combine(_tempDirectory, "test.log"));
        _profileRepo = new JsonProfileRepository(_logger, _tempDirectory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        try
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, recursive: true);
            }
        }
        catch { }
    }

    [TestMethod]
    public async Task InspectLegacyConfiguration_ShouldDetectProfilesAndWarnOnWeakPin()
    {
        string legacyJson = @"{
  ""SchemaVersion"": 1,
  ""ActiveProfile"": ""NAS École"",
  ""Profiles"": [
    {
      ""Name"": ""NAS École"",
      ""Server"": ""192.168.0.247"",
      ""HomeShare"": ""home"",
      ""HomeDrive"": ""H:"",
      ""PublicShare"": ""Public"",
      ""PublicDrive"": ""P:""
    }
  ],
  ""Security"": {
    ""RequirePin"": true,
    ""PinHash"": ""FAKEDUMMYHASH"",
    ""PinSalt"": ""NAS-PRO-SALT-2026""
  },
  ""Theme"": ""Auto""
}";
        await File.WriteAllTextAsync(_fakeLegacyConfigPath, legacyJson);

        var service = new MigrationService(_profileRepo, _logger, _fakeLegacyConfigPath);
        var inspection = await service.InspectLegacyConfigurationAsync();

        Assert.IsTrue(inspection.LegacyConfigDetected);
        Assert.AreEqual(1, inspection.ConvertedProfiles.Count);
        Assert.AreEqual("NAS École", inspection.ConvertedProfiles[0].Name);
        Assert.AreEqual("192.168.0.247", inspection.ConvertedProfiles[0].ServerAddress);
        Assert.AreEqual(2, inspection.ConvertedProfiles[0].Shares.Count);
        Assert.IsTrue(inspection.HasWeakPinWarning, "Le sel statique NAS-PRO-SALT-2026 doit déclencher un avertissement.");
    }

    [TestMethod]
    public async Task ApplyMigration_ShouldImportProfilesAndRemoveLegacyFiles()
    {
        string legacyJson = @"{
  ""SchemaVersion"": 1,
  ""ActiveProfile"": ""NAS Test"",
  ""Profiles"": [
    {
      ""Name"": ""NAS Test"",
      ""Server"": ""10.0.0.1"",
      ""HomeShare"": ""home"",
      ""HomeDrive"": ""H:"",
      ""PublicShare"": ""pub"",
      ""PublicDrive"": ""P:""
    }
  ]
}";
        await File.WriteAllTextAsync(_fakeLegacyConfigPath, legacyJson);

        var service = new MigrationService(_profileRepo, _logger, _fakeLegacyConfigPath);
        var inspection = await service.InspectLegacyConfigurationAsync();

        bool applied = await service.ApplyMigrationAsync(inspection, createBackup: true);
        Assert.IsTrue(applied);

        // L'ancienne configuration (et sa sauvegarde transitoire) peuvent contenir un PIN avec
        // un sel faible connu : une fois les profils repris avec succès, elles ne doivent plus
        // trainer sur le disque.
        Assert.IsFalse(File.Exists(_fakeLegacyConfigPath), "L'ancienne configuration doit être supprimée après une migration réussie.");
        var backups = Directory.GetFiles(_tempDirectory, "config_legacy_backup_*.json");
        Assert.AreEqual(0, backups.Length, "La sauvegarde transitoire de l'ancienne configuration ne doit pas persister.");

        // Vérifier que le profil est bien présent dans le nouveau repository
        var loaded = await _profileRepo.LoadProfilesAsync();
        Assert.AreEqual(1, loaded.Count);
        Assert.AreEqual("NAS Test", loaded[0].Name);
        string storedProfiles = System.Text.Encoding.UTF8.GetString(await File.ReadAllBytesAsync(Path.Combine(_tempDirectory, "profiles.json")));
        Assert.IsFalse(storedProfiles.Contains("Pin", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(storedProfiles.TrimStart().StartsWith('[') || storedProfiles.TrimStart().StartsWith('{'));
    }

    [TestMethod]
    public async Task ExportProfile_WritesNoPassword()
    {
        var profile = new NasProfile
        {
            Name = "Profil fictif",
            ServerAddress = "nas.exemple.invalid",
            RememberedUsername = "utilisateur",
            Shares = new List<ShareMapping>
            {
                new() { ShareName = "documents", PreferredDriveLetter = "Z:" }
            }
        };
        await _profileRepo.SaveProfilesAsync(new[] { profile });

        string exportPath = Path.Combine(_tempDirectory, "profil.nasprofile");
        await _profileRepo.ExportProfileAsync(profile, exportPath);
        string exported = await File.ReadAllTextAsync(exportPath);

        StringAssert.Contains(exported, "nas.exemple.invalid");
        Assert.IsFalse(exported.Contains("Password", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(exported.Contains("utilisateur", StringComparison.OrdinalIgnoreCase));

        string stored = System.Text.Encoding.UTF8.GetString(await File.ReadAllBytesAsync(Path.Combine(_tempDirectory, "profiles.json")));
        Assert.IsFalse(stored.Contains("Password", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(stored.Contains("nas.exemple.invalid", StringComparison.OrdinalIgnoreCase));
    }
}

