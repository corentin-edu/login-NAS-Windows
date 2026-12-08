using Microsoft.VisualStudio.TestTools.UnitTesting;
using NasConnector.Core.Utilities;

namespace NasConnector.Core.Tests;

[TestClass]
public class LogSanitizerTests
{
    [TestMethod]
    public void Sanitize_ShouldMaskSensitiveData()
    {
        string raw = "Tentative de connexion : password=MonSuperMotDePasse123! utilisateur=admin";
        string sanitized = LogSanitizer.Sanitize(raw);

        Assert.IsFalse(sanitized.Contains("MonSuperMotDePasse123!"));
        Assert.IsTrue(sanitized.Contains("[MASQUÉ]"));
        Assert.IsTrue(sanitized.Contains("utilisateur=admin"));
    }

    [TestMethod]
    public void Sanitize_ShouldMaskFrenchSpacedPasswordPhrase()
    {
        string raw = "Mot de passe : MonSuperMotDePasse123!";
        string sanitized = LogSanitizer.Sanitize(raw);

        Assert.IsFalse(sanitized.Contains("MonSuperMotDePasse123!"));
        Assert.IsTrue(sanitized.Contains("[MASQUÉ]"));
    }

    [TestMethod]
    public void Sanitize_ShouldMaskCmdKeyDeleteTargets()
    {
        string raw = "Exécution de cmdkey /delete:192.168.0.247 pour purge";
        string sanitized = LogSanitizer.Sanitize(raw);

        Assert.IsFalse(sanitized.Contains("192.168.0.247"));
        Assert.IsTrue(sanitized.Contains("/delete:[CIBLE_MASQUÉE]"));
    }

    [TestMethod]
    public void Sanitize_ShouldHandleNullAndEmpty()
    {
        Assert.AreEqual(string.Empty, LogSanitizer.Sanitize(null));
        Assert.AreEqual(string.Empty, LogSanitizer.Sanitize(string.Empty));
    }
}

