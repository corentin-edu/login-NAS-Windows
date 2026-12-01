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
}
