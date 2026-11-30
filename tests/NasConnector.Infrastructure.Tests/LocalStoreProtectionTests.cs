using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NasConnector.Core.Models;
using NasConnector.Core.Services;
using NasConnector.Infrastructure.Storage;

namespace NasConnector.Infrastructure.Tests;

[TestClass]
public class LocalStoreProtectionTests
{
    private string _tempDirectory = string.Empty;
    private ILoggerService _logger = null!;
    private JsonProfileRepository _repo = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "NasConnector_StoreTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        _logger = new FileLoggerService(Path.Combine(_tempDirectory, "test.log"));
        _repo = new JsonProfileRepository(_logger, _tempDirectory);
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
        catch
        {
        }
    }

    [TestMethod]
    public async Task SaveThenLoad_Profiles_RoundTripsThroughProtection()
    {
        var profile = new NasProfile
        {
            Name = "Maison",
            ServerAddress = "192.168.1.10",
            Shares = { new ShareMapping { ShareName = "home", PreferredDriveLetter = "Z:" } }
        };

        await _repo.SaveProfilesAsync(new[] { profile });
        Assert.IsFalse(_repo.ProfilesLoadFailed);

        var loaded = await _repo.LoadProfilesAsync();
        Assert.AreEqual(1, loaded.Count);
        Assert.AreEqual("Maison", loaded[0].Name);
        Assert.IsFalse(_repo.ProfilesLoadFailed);

        byte[] stored = await File.ReadAllBytesAsync(Path.Combine(_tempDirectory, "profiles.json"));
        Assert.IsTrue(stored.Length > 4);
        Assert.AreEqual((byte)0x4E, stored[0]);
        Assert.IsFalse(Encoding.UTF8.GetString(stored).Contains("Maison", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task CorruptedProfiles_LoadFails_AndSaveIsBlocked_WithoutOverwrite()
    {
        string profilesPath = Path.Combine(_tempDirectory, "profiles.json");
        byte[] poison = { 0x4E, 0x43, 0x47, 0x31, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06 };
        await File.WriteAllBytesAsync(profilesPath, poison);
        byte[] before = await File.ReadAllBytesAsync(profilesPath);

        var loaded = await _repo.LoadProfilesAsync();
        Assert.AreEqual(0, loaded.Count);
        Assert.IsTrue(_repo.ProfilesLoadFailed);

        try
        {
            await _repo.SaveProfilesAsync(new[]
            {
                new NasProfile { Name = "Écrasement", ServerAddress = "1.2.3.4" }
            });
            Assert.Fail("La sauvegarde aurait dû être refusée.");
        }
        catch (LocalStoreWriteBlockedException)
        {
        }

        byte[] after = await File.ReadAllBytesAsync(profilesPath);
        CollectionAssert.AreEqual(before, after);
        Assert.IsTrue(_repo.ProfilesLoadFailed);
    }

    [TestMethod]
    public async Task CorruptedSettings_LoadFails_AndSaveIsBlocked_WithoutOverwrite()
    {
        string settingsPath = Path.Combine(_tempDirectory, "settings.json");
        byte[] poison = { 0x4E, 0x43, 0x47, 0x31, 0xAA, 0xBB, 0xCC, 0xDD };
        await File.WriteAllBytesAsync(settingsPath, poison);
        byte[] before = await File.ReadAllBytesAsync(settingsPath);

        AppSettings loaded = await _repo.LoadSettingsAsync();
        Assert.IsNotNull(loaded);
        Assert.IsTrue(_repo.SettingsLoadFailed);

        try
        {
            loaded.Theme = "Dark";
            await _repo.SaveSettingsAsync(loaded);
            Assert.Fail("La sauvegarde des paramètres aurait dû être refusée.");
        }
        catch (LocalStoreWriteBlockedException)
        {
        }

        byte[] after = await File.ReadAllBytesAsync(settingsPath);
        CollectionAssert.AreEqual(before, after);
    }

    [TestMethod]
    public async Task MissingSettings_CreatesDefaults_WithoutLoadFailed()
    {
        AppSettings settings = await _repo.LoadSettingsAsync();
        Assert.IsFalse(_repo.SettingsLoadFailed);
        Assert.IsTrue(File.Exists(Path.Combine(_tempDirectory, "settings.json")));
        Assert.AreEqual("Light", settings.Theme);
    }
}
