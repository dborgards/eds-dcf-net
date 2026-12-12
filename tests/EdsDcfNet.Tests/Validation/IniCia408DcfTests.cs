namespace EdsDcfNet.Tests;

using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniCia408ProfileTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia408DcfTests
{
    [Theory]
    [InlineData("6042", "3", "1")]
    [InlineData("6043", "16", "1")]
    [InlineData("6043", "4", "1")]
    [InlineData("604F", "2", "0")]
    [InlineData("6300sub0", "0", "1")]
    [InlineData("6300sub0", "4", "1")]
    public void ValidateString_DcfValidConfiguration_DoesNotMaskInvalidFactoryValue(string section, string factory, string configured)
    {
        var entries = Core();
        if (section == "604F") Add(entries, section, 2, "ro", "0", 0);
        Set(entries, section, "DefaultValue", factory);
        Set(entries, section, "ParameterValue", configured);
        var issue = Check(Text(entries), CanOpenIniFormat.Dcf)
            .Should().ContainSingle(i => i.Code == "PRF003" && i.Section == section).Which;
        issue.Key.Should().Be("DefaultValue");
        issue.Value.Should().Be(factory);
        issue.Line.Should().BeGreaterThan(0);

        Set(entries, section, "DefaultValue", configured);
        Set(entries, section, "ParameterValue", factory);
        Check(Text(entries), CanOpenIniFormat.Dcf)
            .Should().ContainSingle(i => i.Code == "PRF003" && i.Section == section).Which.Key.Should().Be("ParameterValue");
        Check(Text(entries)).Should().BeEmpty(); // EDS ignores configuration-only values.
    }

    [Fact]
    public void ValidateString_DcfFactoryClosedLoop_StillRequiresTheActualValue()
    {
        var entries = Core();
        Set(entries, "6043", "DefaultValue", "2");
        Set(entries, "6043", "ParameterValue", "1");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Message.Should().Contain("6301");
        Record(entries, "6301", 3, "ro", null);
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_DcfWithoutFactoryMode_UsesOnlyTheDeclaredConfiguration()
    {
        var entries = Core();
        Set(entries, "6043", "DefaultValue", null);
        Set(entries, "6043", "ParameterValue", "1");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty();
        Set(entries, "6043", "ParameterValue", null);
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Code.Should().Be("PRF004");
    }
}
