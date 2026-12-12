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
