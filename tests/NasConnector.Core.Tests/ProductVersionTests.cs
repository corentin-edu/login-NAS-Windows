using Microsoft.VisualStudio.TestTools.UnitTesting;
using NasConnector.Core.Utilities;

namespace NasConnector.Core.Tests;

[TestClass]
public class ProductVersionTests
{
    [TestMethod]
    public void LaterBeta_IsNewerThanEarlierBeta()
    {
        var older = ProductVersion.Parse("1.0.0-beta.1");
        var newer = ProductVersion.Parse("1.0.0-beta.2");

        Assert.IsTrue(older.CompareTo(newer) < 0);
    }

    [TestMethod]
    public void Release_IsNewerThanBetaOfSameNumbers()
    {
        var beta = ProductVersion.Parse("1.0.0-beta.1");
        var release = ProductVersion.Parse("1.0.0");

        Assert.IsTrue(beta.CompareTo(release) < 0);
        Assert.AreEqual(0, release.CompareTo(ProductVersion.Parse("1.0.0")));
    }

    [TestMethod]
    public void TryParse_RejectsEmptyAndUnknownText()
    {
        Assert.IsFalse(ProductVersion.TryParse(null, out _));
        Assert.IsFalse(ProductVersion.TryParse("beta", out _));
        Assert.IsFalse(ProductVersion.TryParse("1.0.0-beta.0", out _));
    }

    [TestMethod]
    public void TryParse_AcceptsBareBetaSuffixWithoutNumber()
    {
        bool parsed = ProductVersion.TryParse("0.4-beta", out ProductVersion version);

        Assert.IsTrue(parsed);
        Assert.AreEqual(0, version.Major);
        Assert.AreEqual(4, version.Minor);
        Assert.IsTrue(version.IsBeta);
    }

    [TestMethod]
    public void NewerPatchVersion_IsDetectedAsUpdate()
    {
        var local = ProductVersion.Parse("0.5.1");
        bool parsed = ProductVersion.TryParse("0.5.2-beta", out ProductVersion remote);

        Assert.IsTrue(parsed);
        Assert.IsTrue(remote.CompareTo(local) > 0);
    }
}
