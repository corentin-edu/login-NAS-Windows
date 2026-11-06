using Microsoft.VisualStudio.TestTools.UnitTesting;
using NasConnector.Core.Utilities;

namespace NasConnector.Core.Tests;

[TestClass]
public class DriveLetterHelperTests
{
    [TestMethod]
    public void NormalizeDriveLetter_ShouldNormalizeVariantsCorrectly()
    {
        Assert.AreEqual("H:", DriveLetterHelper.NormalizeDriveLetter("h"));
        Assert.AreEqual("H:", DriveLetterHelper.NormalizeDriveLetter("h:"));
        Assert.AreEqual("H:", DriveLetterHelper.NormalizeDriveLetter("H:"));
        Assert.AreEqual("Z:", DriveLetterHelper.NormalizeDriveLetter(" z "));
        Assert.AreEqual("C:", DriveLetterHelper.NormalizeDriveLetter(@"C:\"));
        Assert.AreEqual(string.Empty, DriveLetterHelper.NormalizeDriveLetter(""));
        Assert.AreEqual(string.Empty, DriveLetterHelper.NormalizeDriveLetter(null));
    }

    [TestMethod]
    public void IsValidDriveLetter_ShouldValidateAccurately()
    {
        Assert.IsTrue(DriveLetterHelper.IsValidDriveLetter("H:"));
        Assert.IsTrue(DriveLetterHelper.IsValidDriveLetter("h:"));
        Assert.IsTrue(DriveLetterHelper.IsValidDriveLetter("Z:"));
        Assert.IsTrue(DriveLetterHelper.IsValidDriveLetter("C:"));

        Assert.IsFalse(DriveLetterHelper.IsValidDriveLetter(""));
        Assert.IsFalse(DriveLetterHelper.IsValidDriveLetter(null));
        Assert.IsFalse(DriveLetterHelper.IsValidDriveLetter("1:"));
        Assert.IsFalse(DriveLetterHelper.IsValidDriveLetter("HH:"));
        Assert.IsTrue(DriveLetterHelper.IsValidDriveLetter("H"));
    }

    [TestMethod]
    public void FindAvailableFallback_ShouldPickFirstFreeCandidate()
    {
        var used = new[] { "C:", "D:", "H:", "M:", "N:" };
        string candidates = "MNRWZXY";

        // M et N sont occupés, R doit être sélectionné
        string? selected = DriveLetterHelper.FindAvailableFallback(candidates, used);
        Assert.AreEqual("R:", selected);
    }

    [TestMethod]
    public void FindAvailableFallback_ShouldReturnNullWhenAllCandidatesAreTaken()
    {
        var used = new[] { "M:", "N:", "R:" };
        string candidates = "MNR";

        string? selected = DriveLetterHelper.FindAvailableFallback(candidates, used);
        Assert.IsNull(selected);
    }

    [TestMethod]
    public void FindAvailableFallback_ShouldReturnNullWhenNoCandidateIsConfigured()
    {
        Assert.IsNull(DriveLetterHelper.FindAvailableFallback(string.Empty, new[] { "C:" }));
        Assert.IsNull(DriveLetterHelper.FindAvailableFallback("   ", Array.Empty<string>()));
    }
}

