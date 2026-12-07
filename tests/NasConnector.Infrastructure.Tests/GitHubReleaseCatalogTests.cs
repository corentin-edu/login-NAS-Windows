using Microsoft.VisualStudio.TestTools.UnitTesting;
using NasConnector.Infrastructure.Updates;

namespace NasConnector.Infrastructure.Tests;

[TestClass]
public class GitHubReleaseCatalogTests
{
    [TestMethod]
    public void EmptyRepository_IsNotSplit()
    {
        Assert.IsFalse(GitHubReleaseCatalog.TrySplitRepository("  ", out _, out _));
        Assert.IsFalse(GitHubReleaseCatalog.TrySplitRepository("seul", out _, out _));
    }

    [TestMethod]
    public void TagName_IsReadWithoutCallingTheNetwork()
    {
        bool read = GitHubReleaseCatalog.TryReadTag("{\"tag_name\":\"v1.0.0-beta.2\"}", out string tag);

        Assert.IsTrue(read);
        Assert.AreEqual("v1.0.0-beta.2", tag);
    }

    [TestMethod]
    public void FullGitHubUrl_IsSplitIntoOwnerAndRepo()
    {
        bool split = GitHubReleaseCatalog.TrySplitRepository(
            "https://github.com/corentin-edu/login-NAS-Windows", out string owner, out string repo);

        Assert.IsTrue(split);
        Assert.AreEqual("corentin-edu", owner);
        Assert.AreEqual("login-NAS-Windows", repo);
    }

    [TestMethod]
    public void BareOwnerSlashRepo_IsStillSplit()
    {
        bool split = GitHubReleaseCatalog.TrySplitRepository("corentin-edu/login-NAS-Windows", out string owner, out string repo);

        Assert.IsTrue(split);
        Assert.AreEqual("corentin-edu", owner);
        Assert.AreEqual("login-NAS-Windows", repo);
    }

    [TestMethod]
    public void AssetUrl_IsFoundByExactName()
    {
        string json = "{\"assets\":[{\"name\":\"NASConnector-Setup.msi\",\"browser_download_url\":\"https://example.com/msi\"}]}";

        bool found = GitHubReleaseCatalog.TryReadAssetUrl(json, "NASConnector-Setup.msi", out string url);

        Assert.IsTrue(found);
        Assert.AreEqual("https://example.com/msi", url);
    }

    [TestMethod]
    public void AssetUrl_NotFoundWhenNameDiffers()
    {
        string json = "{\"assets\":[{\"name\":\"autre-fichier.zip\",\"browser_download_url\":\"https://example.com/other\"}]}";

        bool found = GitHubReleaseCatalog.TryReadAssetUrl(json, "NASConnector-Setup.msi", out _);

        Assert.IsFalse(found);
    }

    [TestMethod]
    public void AssetDigest_IsFoundAndStrippedOfSha256Prefix()
    {
        string hash = new string('a', 64);
        string json = "{\"assets\":[{\"name\":\"NASConnector-Setup.msi\",\"digest\":\"sha256:" + hash + "\"}]}";

        bool found = GitHubReleaseCatalog.TryReadAssetDigest(json, "NASConnector-Setup.msi", out string sha256);

        Assert.IsTrue(found);
        Assert.AreEqual(hash, sha256);
    }

    [TestMethod]
    public void AssetDigest_RejectsWrongAlgorithmOrMalformedHash()
    {
        string json = "{\"assets\":[{\"name\":\"NASConnector-Setup.msi\",\"digest\":\"md5:" + new string('a', 32) + "\"}]}";

        Assert.IsFalse(GitHubReleaseCatalog.TryReadAssetDigest(json, "NASConnector-Setup.msi", out _));
    }

    [TestMethod]
    public void AssetDigest_NotFoundWhenMissing()
    {
        string json = "{\"assets\":[{\"name\":\"NASConnector-Setup.msi\",\"browser_download_url\":\"https://example.com/msi\"}]}";

        Assert.IsFalse(GitHubReleaseCatalog.TryReadAssetDigest(json, "NASConnector-Setup.msi", out _));
    }
}
