using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NasConnector.Core.Models;

namespace NasConnector.Core.Tests;

[TestClass]
public class ProfileSerializationTests
{
    [TestMethod]
    public void ProfileClone_ShouldBeDeepCopy()
    {
        var original = new NasProfile
        {
            Name = "Profil Test",
            ServerAddress = "192.168.1.50",
            RememberedUsername = "testuser",
            Shares = new List<ShareMapping>
            {
                new() { ShareName = "partage1", PreferredDriveLetter = "H:" }
            }
        };

        var clone = original.Clone();
        clone.Name = "Nouveau Nom";
        clone.Shares[0].ShareName = "modifie";

        Assert.AreNotEqual(original.Name, clone.Name);
        Assert.AreNotEqual(original.Shares[0].ShareName, clone.Shares[0].ShareName);
        Assert.AreEqual("testuser", clone.RememberedUsername);
    }

    [TestMethod]
    public void ProfileSerialization_ShouldPreserveProperties()
    {
        var profile = new NasProfile
        {
            Name = "Profil Sérialisé",
            ServerAddress = "nas.local",
            IsDefault = true,
            AutoFallbackLetter = true,
            FallbackLetterCandidates = "XYZ",
            Shares = new List<ShareMapping>
            {
                new() { ShareName = "data", PreferredDriveLetter = "S:", Description = "Partage Projets" }
            }
        };

        string json = JsonSerializer.Serialize(profile);
        var deserialized = JsonSerializer.Deserialize<NasProfile>(json);

        Assert.IsNotNull(deserialized);
        Assert.AreEqual(profile.Name, deserialized.Name);
        Assert.AreEqual(profile.ServerAddress, deserialized.ServerAddress);
        Assert.AreEqual(profile.IsDefault, deserialized.IsDefault);
        Assert.AreEqual(1, deserialized.Shares.Count);
        Assert.AreEqual("S:", deserialized.Shares[0].PreferredDriveLetter);
    }
}

