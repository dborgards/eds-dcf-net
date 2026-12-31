namespace EdsDcfNet.Tests;

using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniProfileSelectionTests
{
    [Fact]
    public void ValidateString_OverrideWithoutDeviceType_ChecksPresentObjectsWithoutInventingFunctionBits()
    {
        var text = Device("invalid", Array("6000", 6, "ro"));
        var options = new CanOpenIniValidationOptions { ProfileNumberOverride = 401 };
        var issues = CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Eds, "profile.eds", options);
        issues.Should().Contain(i => i.Code == "PRF004");
        issues.Should().Contain(i => i.Code == "PRF002" && i.Key == "DataType");
        issues.Should().NotContain(i => i.Code == "PRF001" || i.Code == "PRF003");
    }

    [Theory]
    [InlineData(401, true)]
    [InlineData(402, false)]
    [InlineData(null, false)]
    public void UnreadableDeviceType_OnlyForced401ChecksIoNodeValues(int? profile, bool checksNode)
    {
        var options = new CanOpenIniValidationOptions
        {
            IncludeProfileValidation = true,
            ProfileNumberOverride = (ushort?)profile
        };
        var text = Device("invalid", Scalar("1001", 5, "ro", "32", 0),
            Scalar("1019", 5, "rw", "241", 0));
        var findings = CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Eds, null, options);
        var nodeFindings = findings.Where(i => i.Code == "PRF003" && i.Key == "DefaultValue").Select(i => i.Section);
        nodeFindings.Should().Equal(checksNode ? new[] { "1001", "1019" } : System.Array.Empty<string>());
    }

    [Fact]
    public void MultipleIoModules_WithExplicit401Override_ValidateNodeOnce()
    {
        var text = Device("0xFFFF0191",
            Scalar("67FF", 7, "ro", "0x00010191", 0), Array("6000", 5, "ro"),
            Scalar("6FFF", 7, "ro", "0x00010191", 0), Array("6800", 5, "ro"),
            Scalar("1001", 5, "ro", "32", 0));
        var options = new CanOpenIniValidationOptions { ProfileNumberOverride = 401 };
        CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Eds, null, options)
            .Where(i => i.Code.StartsWith("PRF", StringComparison.Ordinal))
            .Should().ContainSingle().Which.Section.Should().Be("1001");
    }

    [Theory]
    [InlineData(404, "6130", false)]
    [InlineData(404, "6130", true)]
    [InlineData(406, "6004", false)]
    [InlineData(406, "6004", true)]
    [InlineData(410, "6010", false)]
    [InlineData(410, "6010", true)]
    [InlineData(450, "6030", false)]
    [InlineData(450, "6030", true)]
    public void ValidateString_ForcedProfileWithoutUsableType_ChecksKnownAttributes(int profile, string index, bool malformed)
    {
        var entry = profile == 404 ? Array(index, 6, "ro") : Scalar(index, 6, "ro", "0", 1);
        var text = Device("invalid", entry);
        if (!malformed) text = text[text.IndexOf("[OptionalObjects]", StringComparison.Ordinal)..];
        var options = new CanOpenIniValidationOptions { ProfileNumberOverride = (ushort)profile };
        var issues = CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Eds, null, options);
        issues.Should().ContainSingle(i => i.Code == "PRF004")
            .And.ContainSingle(i => i.Code == "PRF002" && i.Key == "DataType")
            .And.NotContain(i => i.Code == "PRF003");
    }

    [Fact]
    public void ValidateString_MixedLogicalDevices_DoNotReenableNodeChecksForThirdDevice()
    {
        var text = Device("0xFFFF0194", Scalar("67FF", 7, "ro", "0x00020194", 0),
            Scalar("6FFF", 7, "ro", "0x00010191", 0), Array("6800", 5, "ro"),
            Scalar("77FF", 7, "ro", "0x00020194", 0), Scalar("1001", 5, "ro", "32", 0));
        Check(text).Should().BeEmpty();
    }

    [Theory]
    [InlineData("0x00010191", "PRF004.profile-unsupported", "1000sub1")]
    [InlineData("0x00020192", "PRF004.profile-unsupported", "1000sub1")]
    [InlineData("0", "PRF004.device-type-unreadable", "1000")]
    [InlineData("invalid", "PRF004.device-type-unreadable", "1000")]
    public void ValidateString_FdListWithoutRuleSet_NamesTheUncheckedProfile(string type, string cause, string section)
    {
        var text = "[1000]\nObjectType=8\nSubNumber=2\n" + Scalar("1000sub0", 5, "ro", "1", 0)
            + Scalar("1000sub1", 7, "ro", type, 0) + Array("6000", 6, "ro");

        var issue = Check(text).Should().ContainSingle().Which;

        (issue.Cause, issue.Section).Should().Be((cause, section));
        CanOpenDeviceProfiles.DescribeString(text, CanOpenIniFormat.Eds).IsComplete.Should().BeFalse();
    }

    [Fact]
    public void ValidateString_FdListConfiguredInDcf_ReportsTheConfiguredProfile()
    {
        var text = "[1000]\nObjectType=8\nSubNumber=2\n" + Scalar("1000sub0", 5, "ro", "1", 0)
            + Scalar("1000sub1", 7, "ro", "0x00010191", 0) + "[1000Value]\n1=0x00010192\n";

        var issue = Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;

        (issue.Section, issue.Key).Should().Be(("1000Value", "1"));
        issue.Message.Should().Contain("Profile 402");
    }

    [Fact]
    public void ValidateString_MatchingOverride_IsNotAConflict()
    {
        var options = new CanOpenIniValidationOptions { ProfileNumberOverride = 401 };
        CanOpenIniValidator.ValidateString(Device("0x00010191", Array("6000", 5, "ro")), CanOpenIniFormat.Eds, null, options)
            .Should().NotContain(i => i.Code.StartsWith("PRF", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateString_ProfileWithoutAnyFunction_IsIncoherent()
        => Check(Device("401")).Should().ContainSingle().Which.Code.Should().Be("PRF003");

    [Fact]
    public void ValidateString_EmptyDcf_HasUnresolvedProfileWithoutInventedLocation()
    {
        var issue = Check("", CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        issue.Code.Should().Be("PRF004");
        issue.Line.Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ValidateString_UnknownRelatedCount_IsNotAnUnequalCount(bool omitPrimaryCount)
    {
        var primary = Array("6000", 5, "ro");
        var related = Array("6002", 5, "rw", "0");
        if (omitPrimaryCount)
            primary = primary.Replace("DefaultValue=1\n", "");
        else
            related = related.Replace("DefaultValue=1\n", "");

        Check(Device("0x00010191", primary, related)).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_CompactRelatedCounts_CompareGeneratedCounts()
    {
        const string primary = "[6000]\nObjectType=8\nCompactSubObj=2\nDataType=5\nAccessType=ro\nPDOMapping=1\n";
        const string related = "[6002]\nObjectType=8\nCompactSubObj=2\nDataType=5\nAccessType=rw\nPDOMapping=0\nDefaultValue=0\n";
        Check(Device("0x00010191", primary, related)).Should().BeEmpty();
        Check(Device("0x00010191", primary, related.Replace("CompactSubObj=2", "CompactSubObj=255")))
            .Should().Contain(i => i.Code == "PRF003" && i.Key == "CompactSubObj")
            .And.Contain(i => i.Code == "PRF003" && i.Message.Contains("related object", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateString_OptionalAttributeDefaults_AreRespected()
    {
        var text = Device("0x00010191", Array("6000", 5, "ro"))
            .Replace("ObjectType=7\n", "").Replace("PDOMapping=0\n", "");
        Check(text).Should().BeEmpty();
    }
}
