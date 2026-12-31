namespace EdsDcfNet.Tests;

using System.Globalization;
using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniCia406ProfileTests;
using static EdsDcfNet.Tests.IniCia408ProfileTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia406CommunicationTests
{
    [Theory]
    [InlineData(false, CanOpenIniFormat.Eds)]
    [InlineData(false, CanOpenIniFormat.Dcf)]
    [InlineData(true, CanOpenIniFormat.Eds)]
    [InlineData(true, CanOpenIniFormat.Dcf)]
    public void ValidateString_DeclaredZeroDoesNotWaiveRequiredEncoderTpdos(bool fd, CanOpenIniFormat format)
    {
        var source = Text(fd ? FdDevice("1") : Rotary()) + "\n[DeviceInfo]\n";
        Check(source, format).Should().BeEmpty();
        Check(source + "NrOfTXPDO=\n", format).Should().BeEmpty();

        var issues = Check(source + "NrOfTXPDO=0\nCompactPDO=0\n", format);
        issues.Should().HaveCount(2).And.OnlyContain(i => i.Cause == "PRF001.object-missing");
        issues.Should().ContainSingle(i => i.Message.Contains("1800h", StringComparison.Ordinal))
            .And.ContainSingle(i => i.Message.Contains("1801h", StringComparison.Ordinal));

        Check(source + "NrOfTXPDO=2\nCompactPDO=0x7F\n", format).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, CanOpenIniFormat.Eds)]
    [InlineData(false, CanOpenIniFormat.Dcf)]
    [InlineData(true, CanOpenIniFormat.Eds)]
    [InlineData(true, CanOpenIniFormat.Dcf)]
    public void ValidateString_ManufacturerSpecificDisablement_StartsAtFiveInBothDirections(bool fd, CanOpenIniFormat format)
    {
        var entries = fd ? FdDevice("1") : Rotary();
        foreach (var index in new[] { "1400", "1403", "1404", "15FF", "1803", "1804", "19FF" })
        {
            entries[index] = "[" + index + "]\nObjectType=9\nSubNumber=2\n";
            Add(entries, index + "sub1", 7, "rw", "$NODEID+0x200", 0);
            Set(entries, index + "sub1", "ParameterValue", "0x80000201");
        }

        var issues = Check(Text(entries), format);
        issues.Should().OnlyContain(i => i.Cause == "PRF002.pdo-enabled" && i.Key == "DefaultValue");
        issues.Select(i => i.Section).Should().BeEquivalentTo(
            new[] { "1404sub1", "15FFsub1", "1804sub1", "19FFsub1" });

        foreach (var issue in issues)
        {
            Set(entries, issue.Section!, "DefaultValue", "0x80000201");
            Set(entries, issue.Section!, "ParameterValue", "0x201");
        }
        Check(Text(entries), format).Should().BeEmpty();
    }

    [Theory]
    [InlineData("406")]
    [InlineData("0x000C0196")]
    public void ValidateString_ReservedEncoderType_DoesNotAssumeTpdoTarget(string type)
    {
        var entries = Rotary(type);
        Mapping(entries, "1A00", "0x60200120");
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        issue.Code.Should().Be("PRF003");
        issue.Section.Should().Be("1000");
    }

    [Fact]
    public void ValidateString_EmptyTpdoMapping_ReportsCountWithoutCheckingInactiveWord()
    {
        var entries = Rotary();
        Mapping(entries, "1A00", "0");
        Set(entries, "1A00sub0", "DefaultValue", "0");
        Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be("1A00sub0");
    }

    [Theory]
    [InlineData("0x30010196", null, "8", "0x61200108")]
    [InlineData("0x30010196", "41", "16", "0x61220108")]
    [InlineData("0x300B0196", null, "16", "0x61220108")]
    public void ValidateString_SrdoPosition_UsesFactoryResolution(string type, string? capability, string count, string word)
    {
        var entries = Rotary(type);
        if (capability is not null) Add(entries, "650E", 6, "ro", capability, 0);
        if (type == "0x300B0196") Add(entries, "6008", 27, "ro", null, 1);
        Mapping(entries, "1381", word);
        Set(entries, "1381sub0", "DefaultValue", count);
        var first = Convert.ToUInt32(word, 16);
        for (var sub = 2; sub <= int.Parse(count, CultureInfo.InvariantCulture); sub++)
            Add(entries, "1381sub" + sub.ToString("X", CultureInfo.InvariantCulture), 7, "rw",
                "0x" + (first + (sub % 2 == 0 ? 0x10000u : 0u) + ((uint)(sub - 1) / 2 << 8)).ToString("X8", CultureInfo.InvariantCulture), 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1381sub1", "DefaultValue", "0x61240108");
        Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be("1381sub1");
    }

    [Theory]
    [InlineData("1", "0x280", "1801sub0", "1801sub1")]
    [InlineData("7", "0x300", "1801sub0", "1801sub1")]
    [InlineData("2", "0x281")]
    [InlineData("6", "0x2FF")]
    [InlineData("2", "$NODEID+0x180", "1801sub1")]
    [InlineData("2", null)]
    [InlineData("2", "invalid")]
    public void ValidateString_SecondTpdo_ChecksNodeIdAndRecordBounds(string count, string? cobId, params string[] invalid)
    {
        var entries = Rotary();
        entries["1801"] = "[1801]\nObjectType=9\nSubNumber=3\n";
        Add(entries, "1801sub0", 5, "ro", count, 0);
        Add(entries, "1801sub1", 7, "rw", cobId, 0);
        Add(entries, "1801sub2", 5, "rw", "1", 0);
        Check(Text(entries)).Select(i => i.Section).Should().BeEquivalentTo(invalid);
    }

    [Theory]
    [InlineData("0x00010196")]
    [InlineData("0x000C0196")] // a reserved type has no target, but the entry is still required
    public void ValidateString_ActiveTpdoEntryMissing_IsReportedOnce(string type)
    {
        var entries = Rotary(type);
        Mapping(entries, "1A00", "0x60040020");
        entries.Remove("1A00sub1");
        Check(Text(entries)).Where(i => i.Code != "PRF003").Should().ContainSingle()
            .Which.Cause.Should().Be("PRF001.sub-index-missing");
    }

    [Fact]
    public void ValidateString_CompactMapping_SynthesizesCountAndWord()
    {
        var entries = Rotary();
        entries["1A00"] = "[1A00]\nObjectType=9\nCompactSubObj=1\nDataType=7\nAccessType=rw\nDefaultValue=0x60040020\n";
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1A00", "DefaultValue", "0");
        Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be("1A00");
    }

    [Theory]
    [InlineData("9")]
    [InlineData("invalid")]
    public void ValidateString_FdDeviceCount_InvalidCountStillChecksPresentEntries(string count)
    {
        var entries = FdDevice(count);
        Add(entries, "1000sub2", 7, "ro", "invalid", 0);
        var issues = Check(Text(entries));
        issues.Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "1000sub0")
            .And.ContainSingle(i => i.Code == "PRF004" && i.Section == "1000sub2");
        issues.Count(i => i.Code == "PRF001").Should().Be(count == "9" ? 6 : 0);
    }

    [Theory]
    [InlineData("0", "1", "DefaultValue")]
    [InlineData("9", "1", "DefaultValue")]
    [InlineData("invalid", "1", "DefaultValue")]
    [InlineData("", "1", "DefaultValue")]
    [InlineData("8", "1")]
    [InlineData(null, "1")]
    [InlineData("1", "invalid", "ParameterValue")]
    [InlineData("9", "invalid", "DefaultValue", "ParameterValue")]
    public void ValidateString_FdDeviceCount_ChecksFactoryAndConfiguredValuesIndependently(
        string? factory, string configured, params string[] invalidKeys)
    {
        var entries = FdDevice(factory);
        Set(entries, "1000sub0", "ParameterValue", configured);

        var issues = Check(Text(entries), CanOpenIniFormat.Dcf);

        issues.Select(i => (i.Code, i.Section, i.Key)).Should()
            .BeEquivalentTo(invalidKeys.Select(key => ("PRF003", "1000sub0", key)));
    }

    [Fact]
    public void ValidateString_FdDeviceWithoutFirstMember_RequiresExplicitSelection()
    {
        var entries = FdDevice("1");
        Set(entries, "1000sub1", "DefaultValue", "invalid");
        Check(Text(entries)).Should().ContainSingle().Which.Code.Should().Be("PRF004");
        entries.Remove("1000sub1");
        var issue = ForcedEncoder(entries).Should().ContainSingle().Which;
        issue.Code.Should().Be("PRF001");
        issue.Message.Should().Contain("sub-index 1");
    }

    [Fact]
    public void ValidateString_FdOverride_ReportsConflictingProfileAndChecksEncoder()
    {
        var entries = FdDevice("1");
        Set(entries, "1000sub1", "DefaultValue", "0x00010191");
        entries.Remove("6004");
        ForcedEncoder(entries).Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "1000sub1")
            .And.ContainSingle(i => i.Code == "PRF001" && i.Message.Contains("6004", StringComparison.Ordinal));
    }

    [Fact]
    public void FdClassTwo_RetainsTransmitMappingWithoutRequiringTheLegacyTimer()
    {
        var entries = FdDevice("1");
        Add(entries, "650E", 6, "ro", "2", 0);
        Add(entries, "6503", 6, "ro", "0", 0);
        Add(entries, "6505", 6, "ro", "0", 0);
        var issues = Check(Text(entries));
        issues.Should().NotContain(i => i.Message.Contains("6200", StringComparison.Ordinal));
        CanOpenDeviceProfiles.DescribeString(Text(entries), CanOpenIniFormat.Eds).Objects
            .Should().NotContain(o => o.Index == 0x6200);
        issues.Where(i => i.Cause == "PRF002.pdo-mapping").Select(i => i.Section)
            .Should().BeEquivalentTo(new[] { "6503", "6505" });
    }

    [Fact]
    public void ValidateString_FdClassThree_RejectsSafetyObjectsWithoutRequiringPartners()
    {
        var entries = FdDevice("1");
        Add(entries, "650E", 6, "ro", "3", 0);
        var unsupported = new[] { "6102", "6120", "612D", "61FE", "61FF" };
        foreach (var index in unsupported) entries[index] = "[" + index + "]\nObjectType=8\n";
        var issues = Check(Text(entries));
        issues.Where(i => i.Code == "PRF002").Select(i => i.Section).Should().BeEquivalentTo(unsupported);
        issues.Should().NotContain(i => i.Code == "PRF001" && i.Message.Contains("6121", StringComparison.Ordinal));
    }

    private static Dictionary<string, string> FdDevice(string? count)
    {
        var entries = Rotary();
        entries["1000"] = "[1000]\nObjectType=8\nSubNumber=2\n";
        Add(entries, "1000sub0", 5, "ro", count, 0);
        Add(entries, "1000sub1", 7, "ro", "0x00010196", 0);
        return entries;
    }

    private static IniValidationIssue[] ForcedEncoder(Dictionary<string, string> entries)
        => CanOpenIniValidator.ValidateString(Text(entries), CanOpenIniFormat.Eds, null,
                new CanOpenIniValidationOptions { ProfileNumberOverride = 406 })
            .Where(i => i.Code.StartsWith("PRF", StringComparison.Ordinal)).ToArray();
}
