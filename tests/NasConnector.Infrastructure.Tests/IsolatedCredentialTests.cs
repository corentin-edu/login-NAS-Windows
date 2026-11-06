using System.Security;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NasConnector.Infrastructure.Storage;

namespace NasConnector.Infrastructure.Tests;

[TestClass]
public class IsolatedCredentialTests
{
    private Guid _testProfileId;
    private CredentialVault _vault = null!;

    [TestInitialize]
    public void Setup()
    {
        _testProfileId = Guid.NewGuid();
        _vault = new CredentialVault();
    }

    [TestCleanup]
    public void Cleanup()
    {
        try
        {
            _vault.DeleteCredential(_testProfileId);
        }
        catch { }
    }

    [TestMethod]
    public void SaveAndRetrieveCredential_ShouldWorkInIsolatedEnvironment()
    {
        string username = "test_isolated_user";
        var pass = new SecureString();
        foreach (char c in "P@ssw0rdUnitTest!")
        {
            pass.AppendChar(c);
        }
        pass.MakeReadOnly();

        // 1. Sauvegarde
        bool saved = _vault.SaveCredential(_testProfileId, username, pass);
        Assert.IsTrue(saved, "CredWrite doit réussir avec des identifiants temporaires de test.");

        // 2. Lecture
        bool retrieved = _vault.TryGetCredential(_testProfileId, out string readUser, out SecureString? readPass);
        Assert.IsTrue(retrieved, "CredRead doit retrouver les identifiants écrits.");
        Assert.AreEqual(username, readUser);
        Assert.IsNotNull(readPass);
        Assert.AreEqual(pass.Length, readPass.Length);

        // 3. Suppression
        bool deleted = _vault.DeleteCredential(_testProfileId);
        Assert.IsTrue(deleted, "CredDelete doit supprimer la clé temporaire.");

        // 4. Vérification que la suppression est effective
        bool retrievedAfterDelete = _vault.TryGetCredential(_testProfileId, out _, out _);
        Assert.IsFalse(retrievedAfterDelete, "La clé temporaire ne doit plus exister après suppression.");
    }
}

