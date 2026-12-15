namespace EdsDcfNet.Tests;

using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniProfilePdoTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia402CoverageTests
{
    [Theory]
    [InlineData("[1602]\nObjectType=9\nCompactSubObj=1\nDataType=7\nAccessType=rw\nDefaultValue=0x60400010\n", "1602", "CompactSubObj")]
    [InlineData("[1602]\nObjectType=9\n[1602sub0]\nDefaultValue=0\n", "1602sub0", "DefaultValue")]
    public void GenericFactoryCount_ReportsTheDeclarationThatSuppliesTheWrongCount(string mapping, string section, string key)
    {
        var issue = Check(Drive(mapping)).Should().ContainSingle(x => x.Code == "PRF002").Which;
        issue.Section.Should().Be(section);
        issue.Key.Should().Be(key);
        issue.Message.Should().Contain("default mapping count of 2");
    }

    [Fact]
    public void GenericFactoryMapping_WithoutAFactoryCount_DoesNotInventOne()
    {
        var mapping = Mapping("1602", "0x60400010").Replace("DefaultValue=1\n", "");
        Check(Drive(mapping)).Should().BeEmpty();
    }

    [Fact]
    public void GenericFirstPdo_AcceptsExplicitMappingsAndOneSidedCounts()
    {
        var mapping = Mapping("1600", "0x60400010") + "[1400]\nObjectType=9\n";
        Check(Drive(mapping) + "[DeviceInfo]\nNrOfRXPDO=1\n").Should().BeEmpty();
    }

    [Fact]
    public void ConfiguredOnlyModeMask_SelectsRequirementsInDcfButNotEds()
    {
        var text = Drive().Replace("DefaultValue=0\n", "ParameterValue=0x1\n");
        Check(text).Should().BeEmpty();
        Check(text, CanOpenIniFormat.Dcf).Should().Contain(x => x.Code == "PRF001" && x.Message.Contains("607Ah"));
    }

    [Theory]
    [InlineData("ro", "2", false)]
    [InlineData("const", null, false)]
    [InlineData("const", "3", true)]
    public void DrivePair_ExplicitCountMayBeReadOnlyButItsDeclaredValueMustBeTwo(string access, string? count, bool invalid)
    {
        var parent = "[6046]\nObjectType=8\n";
        var text = Drive(parent + Scalar("6046sub0", 5, access, count, 0)
            + Scalar("6046sub1", 7, "rww", null, 0)
            + Scalar("6046sub2", 7, "rw", null, 0));
        if (invalid)
            Check(text).Should().ContainSingle().Which.Key.Should().Be("DefaultValue");
        else
            Check(text).Should().BeEmpty();
    }

    [Fact]
    public void MissingDriveTypeAndMask_DoNotSuppressRequiredObjectFindings()
    {
        const string text = "[6040]\nObjectType=7\nDataType=6\n";
        var issues = new List<IniValidationIssue>();
        using var reader = new StringReader(text);
        var document = RawIniDocument.Parse(reader, "drive.dcf", issues, CancellationToken.None);
        var context = new ProfileCheckContext("drive.dcf", document, true, issues, CancellationToken.None);
        new Cia402ProfileChecker(context).Check(null, 0, null);

        issues.Should().Contain(x => x.Code == "PRF001" && x.Message.Contains("6502h"));
        issues.Should().NotContain(x => x.Code == "PRF003" && x.Message.Contains("drive type"));
    }

    [Theory]
    [InlineData("0x00010192")]
    [InlineData("0x00040192")]
    [InlineData("0x00410192")]
    [InlineData("0x00440192")]
    public void ValidDriveTypes_AreAccepted(string type)
        => Check(Drive().Replace("0x00020192", type)).Should().BeEmpty();

    [Fact]
    public void CompactVelocityRamp_UsesTemplateForBothMembersWithoutExpectingAnExplicitCount()
    {
        const string compact = "[6048]\nObjectType=9\nCompactSubObj=2\nDataType=7\nAccessType=rw\n";
        var issues = Check(Drive(compact));
        issues.Should().ContainSingle(x => x.Code == "PRF002" && x.Key == "DataType" && x.Section == "6048");
        issues.Should().NotContain(x => x.Code == "PRF001");
    }

    [Fact]
    public void CompactVelocityRamp_DoesNotMaterializeItsMissingSecondMember()
    {
        const string compact = "[6048]\nObjectType=9\nCompactSubObj=1\nDataType=7\nAccessType=rw\n";
        var issue = Check(Drive(compact)).Should().ContainSingle(x => x.Code == "PRF001").Which;
        issue.Message.Should().Contain("sub-index 2");
    }

    [Fact]
    public void ExplicitVelocityRamp_ReportsItsMissingSecondMember()
    {
        const string header = "[6048]\nObjectType=9\n";
        var record = header + Scalar("6048sub0", 5, "const", "2", 0)
            + Scalar("6048sub1", 7, "rw", null, 0);
        var issue = Check(Drive(record)).Should().ContainSingle(x => x.Code == "PRF001").Which;
        issue.Message.Should().Contain("sub-index 2");
    }

    [Fact]
    public void FixedFactoryCount_DoesNotReportAnUnknownCount()
    {
        using var reader = new StringReader("[1602]\nObjectType=9\n[1602sub0]\n");
        var issues = new List<IniValidationIssue>();
        var document = RawIniDocument.Parse(reader, "drive.eds", issues, CancellationToken.None);
        var context = new ProfileCheckContext("drive.eds", document, false, issues, CancellationToken.None);
        var mapping = FactoryPdoMapping.Find(context, 0x1602)!;
        mapping.Count.Should().BeNull();
        mapping.CheckFixedCount(2, "CiA 402");
        issues.Should().BeEmpty();
    }

    private static string Drive(params string[] extras)
        => Device("0x00020192", new[]
        {
            Scalar("6040", 6, "rw", null, 1),
            Scalar("6041", 6, "ro", null, 1),
            Scalar("6502", 7, "ro", "0", 0),
        }.Concat(extras).ToArray());
}
