using Microsoft.VisualStudio.TestTools.UnitTesting;
using NasConnector.Core.Models;
using NasConnector.Core.Utilities;

namespace NasConnector.Core.Tests;

[TestClass]
public class ShareConnectionGuardTests
{
    [TestMethod]
    public void Plan_DisconnectsOnlyTheExactShare()
    {
        var profile = Profile();
        var session = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["documents"] = "Z:"
        };

        var plan = ShareConnectionGuard.Plan(
            profile,
            session,
            letter => letter.Equals("Z:", StringComparison.OrdinalIgnoreCase) ? @"\\nas.local\documents" : @"\\nas.local\autres",
            _ => false);

        Assert.AreEqual(1, plan.ToDisconnect.Count);
        Assert.AreEqual("Z:", plan.ToDisconnect[0].DriveLetter);
        Assert.AreEqual(@"\\nas.local\documents", plan.ToDisconnect[0].ExpectedUnc);
        Assert.AreEqual(0, plan.Skipped.Count);
    }

    [TestMethod]
    public void Plan_SkipsAnotherShareOnTheSameServer()
    {
        var profile = Profile();
        var plan = ShareConnectionGuard.Plan(
            profile,
            new Dictionary<string, string>(),
            letter => letter.Equals("Z:", StringComparison.OrdinalIgnoreCase) ? @"\\nas.local\compta" : null,
            _ => false);

        Assert.AreEqual(0, plan.ToDisconnect.Count);
        Assert.AreEqual(1, plan.Skipped.Count);
        StringAssert.Contains(plan.Skipped[0].Reason, @"\\nas.local\compta");
    }

    [TestMethod]
    public void Plan_SkipsLocalDiskEvenWhenTheLetterMatches()
    {
        var profile = Profile();
        var plan = ShareConnectionGuard.Plan(
            profile,
            new Dictionary<string, string> { ["documents"] = "Z:" },
            _ => @"\\nas.local\documents",
            _ => true);

        Assert.AreEqual(0, plan.ToDisconnect.Count);
        Assert.AreEqual(1, plan.Skipped.Count);
        StringAssert.Contains(plan.Skipped[0].Reason, "local");
    }

    [TestMethod]
    public void IsExactShareMatch_IgnoresTrailingSeparatorOnly()
    {
        Assert.IsTrue(ShareConnectionGuard.IsExactShareMatch(@"\\nas.local\documents\", @"\\nas.local\documents"));
        Assert.IsFalse(ShareConnectionGuard.IsExactShareMatch(@"\\nas.local\documents\suite", @"\\nas.local\documents"));
        Assert.IsFalse(ShareConnectionGuard.IsExactShareMatch(@"\\nas.local\autres", @"\\nas.local\documents"));
    }

    private static NasProfile Profile()
    {
        return new NasProfile
        {
            ServerAddress = "nas.local",
            Shares =
            {
                new ShareMapping { ShareName = "documents", PreferredDriveLetter = "Z:" }
            }
        };
    }
}

[TestClass]
public class NetworkTimeoutPolicyTests
{
    [TestMethod]
    public void Clamp_UsesTheDefaultWhenTheValueIsMissing()
    {
        Assert.AreEqual(NetworkTimeoutPolicy.DefaultMs, NetworkTimeoutPolicy.Clamp(0));
        Assert.AreEqual(NetworkTimeoutPolicy.DefaultMs, NetworkTimeoutPolicy.Clamp(-10));
    }

    [TestMethod]
    public void BuildUncPath_AppendsAFolderInsideTheShare()
    {
        var share = new ShareMapping { ShareName = "documents", MountMode = "Folder", FolderPath = @"Travail\2026" };
        Assert.AreEqual(@"\\nas.local\documents\Travail\2026", ShareConnectionGuard.BuildUncPath("nas.local", share));

        share.FolderPath = @"..\secret";
        Assert.AreEqual(@"\\nas.local\documents", ShareConnectionGuard.BuildUncPath("nas.local", share));

        share.MountMode = "Share";
        share.FolderPath = "Travail";
        Assert.AreEqual(@"\\nas.local\documents", ShareConnectionGuard.BuildUncPath("nas.local", share));
    }

    [TestMethod]
    public void Clamp_KeepsAUserValueInsideTheSupportedRange()
    {
        Assert.AreEqual(200, NetworkTimeoutPolicy.Clamp(50));
        Assert.AreEqual(4000, NetworkTimeoutPolicy.Clamp(4000));
        Assert.AreEqual(60000, NetworkTimeoutPolicy.Clamp(120000));
    }
}

[TestClass]
public class ActiveSessionStateTests
{
    [TestMethod]
    public void IsConnected_RequiresAProfileAndAtLeastOneMountedLetter()
    {
        var session = new ActiveSessionState { ProfileId = Guid.NewGuid() };
        Assert.IsFalse(session.IsConnected);

        session.EffectiveDriveLetters["documents"] = "Z:";
        Assert.IsTrue(session.IsConnected);

        session.Reset();
        Assert.IsFalse(session.IsConnected);
        Assert.AreEqual(0, session.EffectiveDriveLetters.Count);
    }
}
