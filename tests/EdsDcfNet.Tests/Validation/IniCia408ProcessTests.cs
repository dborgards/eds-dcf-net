namespace EdsDcfNet.Tests;

using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniCia408ProfileTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia408ProcessTests
{
    // Independent vectors from CiA 408 v2.2.0 Table 53 and the cited chapter-9 conditions.
    [Theory]
    [InlineData("0x20800198", "1", "6300")]
    [InlineData("0x20800198", "2", "6300,6301")]
    [InlineData("0x21000198", "3", "6380")]
    [InlineData("0x21000198", "4", "6380,6381")]
    [InlineData("0x22000198", "5", "640D,640E")]
    [InlineData("0x40010198", "6", "6480")]
    [InlineData("0x40020198", "7", "6500")]
    [InlineData("0x40040198", "8", "6580")]
    [InlineData("0x40080198", "9", "6600")]
    [InlineData("0x40100198", "10", "")]
    [InlineData("0x40200198", "11", "")]
    [InlineData("0x40400198", "12", "")]
    [InlineData("0x24000198", "13", "6700,6701")]
    [InlineData("0x28000198", "14", "6700,6701")]
    [InlineData("0x30000198", "15", "6700,6701,6780,6781")]
    [InlineData("0x40800198", "1", "6308")]
    [InlineData("0x40800198", "2", "6308,6309")]
    [InlineData("0x41000198", "3", "6388,6389")]
    [InlineData("0x41000198", "4", "6388,6389")]
    [InlineData("0x44000198", "13", "6708,6709")]
    [InlineData("0x48000198", "14", "6708,6709")]
    [InlineData("0x50000198", "15", "6708,6709,6780,6781")]
    [InlineData("0x60010198", "6", "6480")]
    public void ValidateString_ModeAndResolution_RequireOnlyProvenProcessObjects(string type, string mode, string required)
    {
        var entries = Core();
        Drop(entries, "6300");
        Set(entries, "1000", "DefaultValue", type);
        Set(entries, "6043", "DefaultValue", mode);
        Add(entries, "6044", 7, "rw", "0", 1);
        Add(entries, "6045", 7, "ro", null, 1);
        var indices = required.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var index in indices) AddProcess(entries, index);
        Check(Text(entries)).Should().BeEmpty();
        foreach (var index in indices)
        {
            var broken = new Dictionary<string, string>(entries);
            Drop(broken, index);
            Check(Text(broken)).Should().ContainSingle(i => i.Code == "PRF001" && i.Message.Contains(index, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void ValidateString_MultipleCapabilities_RequireBothFamiliesWithoutAssumingClosedLoop()
    {
        var entries = Core();
        Set(entries, "1000", "DefaultValue", "0x21800198");
        Set(entries, "6043", "AccessType", "rw");
        Check(Text(entries)).Should().ContainSingle().Which.Message.Should().Contain("6380");
        AddProcess(entries, "6380");
        Check(Text(entries)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("3", "PRF003")]
    [InlineData("6", "PRF003")]
    [InlineData("16", "PRF003")]
    [InlineData("127", "PRF003")]
    [InlineData("0", "PRF004")]
    [InlineData("-128", "PRF004")]
    [InlineData("bad", "PRF004")]
    public void ValidateString_UnusableControlMode_ReportsConflictOrCoverageGap(string mode, string code)
    {
        var entries = Core();
        Set(entries, "6043", "DefaultValue", mode);
        Check(Text(entries)).Should().Contain(i => i.Code == code && i.Section == "6043");
    }

    [Fact]
    public void ValidateString_OptionalModeMissing_ReportsUnresolvedClosedLoopCondition()
    {
        var entries = Core();
        entries.Remove("6043");
        Check(Text(entries)).Should().ContainSingle().Which.Code.Should().Be("PRF004");
    }

    [Fact]
    public void ValidateString_DcfConfiguredMode_ControlsConditionalPresenceNotFactoryDefault()
    {
        var entries = Core();
        Set(entries, "6043", "ParameterValue", "2");
        Check(Text(entries), CanOpenIniFormat.Eds).Should().BeEmpty();
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Message.Should().Contain("6301");
        AddProcess(entries, "6301");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_PqAt32Bits_ReportsNormAmbiguityInsteadOfInventingSetpoints()
    {
        var entries = Core();
        Drop(entries, "6300");
        Set(entries, "1000", "DefaultValue", "0x42000198");
        Set(entries, "6043", "DefaultValue", "5");
        Add(entries, "6044", 7, "rw", "0", 1);
        Add(entries, "6045", 7, "ro", null, 1);
        Check(Text(entries)).Should().ContainSingle().Which.Code.Should().Be("PRF004");
    }

    [Theory]
    [InlineData("6300", "ObjectType", "8")]
    [InlineData("6300sub1", "DataType", "4")]
    [InlineData("6300sub1", "AccessType", "ro")]
    [InlineData("6300sub1", "DefaultValue", "1")]
    [InlineData("6300sub0", "DataType", "7")]
    [InlineData("6300sub0", "AccessType", "rw")]
    [InlineData("6300sub0", "PDOMapping", "1")]
    [InlineData("6300sub1", "SRDOMapping", "1")]
    public void ValidateString_RecordAttribute_IsCheckedPerSubIndex(string section, string key, string value)
    {
        var entries = Core();
        Set(entries, section, key, value);
        Check(Text(entries)).Should().Contain(i => i.Code == "PRF002" && i.Section == section && i.Key == key);
    }

    [Theory]
    [InlineData("6300sub0")]
    [InlineData("6300sub1")]
    public void ValidateString_RequiredRecordMember_IsReported(string section)
    {
        var entries = Core();
        entries.Remove(section);
        Check(Text(entries)).Should().Contain(i => i.Code == "PRF001" && i.Message.Contains("6300", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("4")]
    [InlineData("255")]
    public void ValidateString_RecordHighestSubIndexOutsideRange_IsReported(string value)
    {
        var entries = Core();
        Set(entries, "6300sub0", "DefaultValue", value);
        Check(Text(entries)).Should().Contain(i => i.Code == "PRF003" && i.Section == "6300sub0");
    }

    [Fact]
    public void ValidateString_OptionalUnitAndPrefix_UseTheirOwnTypesAndDefaults()
    {
        var entries = Core();
        Set(entries, "1000", "DefaultValue", "0x24000198");
        Set(entries, "6043", "DefaultValue", "13");
        Drop(entries, "6300");
        AddProcess(entries, "6700");
        AddProcess(entries, "6701");
        Set(entries, "6700", "SubNumber", "4");
        Set(entries, "6700sub0", "DefaultValue", "3");
        Add(entries, "6700sub2", 5, "rw", "0xA9", 0);
        Add(entries, "6700sub3", 2, "ro", "-3", 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "6700sub3", "DefaultValue", "0xFD");
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "6700sub2", "DefaultValue", "0");
        Set(entries, "6700sub3", "PDOMapping", "1");
        Check(Text(entries)).Count(i => i.Code == "PRF002").Should().Be(2);
    }

    internal static void AddProcess(Dictionary<string, string> entries, string index)
    {
        if (index == "640D") { Add(entries, index, 7, "rw", "0x00010001", 0); return; }
        var type = index is "6300" or "6301" or "6380" or "6381" or "640E" or "6700" or "6701" ? 3 : 4;
        var readOnly = index is "6301" or "6309" or "6381" or "6389" or "640E" or "6701" or "6709" or "6781";
        Record(entries, index, type, readOnly ? "ro" : "rw", !readOnly || index is "6389" or "640E" ? "0" : null);
    }
}
