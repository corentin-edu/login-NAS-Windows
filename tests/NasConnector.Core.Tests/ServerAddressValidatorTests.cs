using Microsoft.VisualStudio.TestTools.UnitTesting;
using NasConnector.Core.Utilities;

namespace NasConnector.Core.Tests;

[TestClass]
public class ServerAddressValidatorTests
{
    [TestMethod]
    public void Normalize_ShouldStripSlashesAndSpaces()
    {
        Assert.AreEqual("192.168.1.10", ServerAddressValidator.Normalize(@"\\192.168.1.10\"));
        Assert.AreEqual("nas.local", ServerAddressValidator.Normalize(@"//nas.local//"));
        Assert.AreEqual("serveur", ServerAddressValidator.Normalize("   serveur   "));
        Assert.AreEqual(string.Empty, ServerAddressValidator.Normalize("   "));
        Assert.AreEqual(string.Empty, ServerAddressValidator.Normalize(null));
    }

    [TestMethod]
    public void IsValid_ShouldAcceptValidIpsAndHostnames()
    {
        Assert.IsTrue(ServerAddressValidator.IsValid("192.168.0.1"));
        Assert.IsTrue(ServerAddressValidator.IsValid("10.0.0.254"));
        Assert.IsTrue(ServerAddressValidator.IsValid("nas-ecole"));
        Assert.IsTrue(ServerAddressValidator.IsValid("nas.mon-domaine.fr"));
        Assert.IsTrue(ServerAddressValidator.IsValid(@"\\nas.local"));
    }

    [TestMethod]
    public void IsValid_ShouldRejectInvalidAddresses()
    {
        Assert.IsFalse(ServerAddressValidator.IsValid(""));
        Assert.IsFalse(ServerAddressValidator.IsValid(null));
        Assert.IsFalse(ServerAddressValidator.IsValid("   "));
        Assert.IsFalse(ServerAddressValidator.IsValid("adresse avec espaces"));
        Assert.IsFalse(ServerAddressValidator.IsValid("http://serveur")); // préfixe HTTP invalide pour UNC/SMB
    }
}

