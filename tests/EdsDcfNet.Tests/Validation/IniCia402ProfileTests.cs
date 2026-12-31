namespace EdsDcfNet.Tests;

using System.Globalization;
using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniProfileValidationTests;
using static EdsDcfNet.Tests.IniProfilePdoTests;

public sealed class IniCia402ProfileTests
{
    [Fact]
    public void ValidateString_CorpusDrive_AcceptsDirectionalWritesAndConstantMask()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Corpus", "python-canopen", "e35.eds");
        var text = File.ReadAllText(path);
        // This legacy file uses custom PDOs despite a generic device type.
        Check(text).Should().NotBeEmpty().And.OnlyContain(i => i.Code == "PRF002" && i.Key == "DefaultValue"
            && i.Section != null && (i.Section.StartsWith("16", StringComparison.Ordinal) || i.Section.StartsWith("1A", StringComparison.Ordinal)));
        Check(text.Replace("DefaultValue=0x303EF", "DefaultValue=0x303EE"))
            .Should().ContainSingle(i => i.Code == "PRF003").Which.Section.Should().Be("6060");
    }

    [Fact]
    public void ValidateString_DeclaredDriveWithoutObjects_ReportsMissingWordsAndMask()
    {
        var issues = Check(Device("0x00020192"));
        issues.Should().HaveCount(3).And.OnlyContain(i => i.Code == "PRF001" && i.Section == "1000");
        issues[0].Message.Should().Contain("6040");
        issues[1].Message.Should().Contain("6041");
        issues[2].Message.Should().Contain("6502");
    }

    [Theory]
    [InlineData("6040", "DataType=6", "DataType=3")]
    [InlineData("6040", "AccessType=rw", "AccessType=ro")]
    [InlineData("6041", "AccessType=ro", "AccessType=rww")]
    [InlineData("6041", "AccessType=ro", "AccessType=const")]
    [InlineData("6041", "ObjectType=7", "ObjectType=8")]
    [InlineData("6060", "DataType=2", "DataType=5")]
    [InlineData("6502", "AccessType=ro", "AccessType=rw")]
    public void ValidateString_WrongDriveAttribute_PointsToOriginalLine(string index, string original, string replacement)
    {
        var text = Drive();
        var start = text.IndexOf(original, text.IndexOf("[" + index + "]", StringComparison.Ordinal), StringComparison.Ordinal);
        var issue = Check(text.Remove(start, original.Length).Insert(start, replacement)).Should().ContainSingle().Which;
        issue.Code.Should().Be("PRF002");
        issue.Section.Should().Be(index);
        issue.Line.Should().Be(text[..start].Count(c => c == '\n') + 1);
        issue.Key.Should().Be(original.Split('=')[0]);
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("-1", "0")]
    [InlineData("0xFF", "0")]
    [InlineData("1", "1")]
    [InlineData("12", "0x0800")]
    [InlineData("13", "0x1000")]
    [InlineData("14", "0x10")]
    [InlineData("15", "0x2000")]
    [InlineData("16", "0x4000")]
    [InlineData("3", null)]
    [InlineData(null, "0")]
    public void ValidateString_SupportedOrIndeterminateModes_AreNotRejected(string? mode, string? mask)
        => Check(Drive(mode, mask)).Should().BeEmpty();

    [Fact]
    public void ValidateString_ConfiguredModeAndMask_DoNotHideFactoryMismatch()
    {
        var text = Drive("3\nParameterValue=8", "1\nParameterValue=0x80");
        var issue = Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        issue.Key.Should().Be("DefaultValue");
        issue.Value.Should().Be("3");
        var changed = Drive("1\nParameterValue=8");
        Check(changed).Should().BeEmpty();
        Check(changed, CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Key.Should().Be("ParameterValue");
    }

    [Fact]
    public void ValidateString_MixedDeviceAtLastSlot_UsesLocalDriveMaskAtMaxValue()
    {
        var entries = new List<string>();
        for (var slot = 0; slot < 7; slot++)
        {
            entries.Add(Scalar(ProfileCheckContext.Hex(0x67FF + slot * 0x800), 7, "ro", "0x00010191", 0));
            entries.Add(Array(ProfileCheckContext.Hex(0x6000 + slot * 0x800), 5, "ro"));
        }
        entries.AddRange(new[] { Scalar("9FFF", 7, "ro", "0x00020192", 0), Scalar("9840", 6, "rww", "0", 1),
            Scalar("9841", 6, "ro", null, 1), Scalar("9860", 2, "rw", "15", 1), Scalar("9D02", 7, "const", "0x10", 0) });
        var issue = Check(Device("0xFFFF0191", entries.ToArray())).Should().ContainSingle().Which;
        issue.Section.Should().Be("9860");
        issue.Message.Should().Contain("9D02");
    }

    [Fact]
    public void ValidateString_OptionalWidePositionsAndLegacyVelocity_KeepTheirWidthsSeparate()
    {
        var text = Device("0x00040192", Scalar("6040", 6, "RWW", null, 1), Scalar("6041", 6, "ro", null, 1),
            Scalar("6502", 7, "ro", "0", 0), Scalar("6112", 21, "ro", null, 1),
            Scalar("6064", 4, "ro", null, 1), Scalar("607A", 4, "rw", "0", 1), Scalar("6042", 3, "rw", "0", 1));
        Check(text).Should().BeEmpty();
        Check(text.Replace("DataType=4", "DataType=21")).Select(i => i.Section).Should().Equal("6064", "607A");
        Check(text.Replace("DataType=3", "DataType=4")).Should().ContainSingle().Which.Section.Should().Be("6042");
    }

    [Fact]
    public void ValidateString_DriveFixture_ValidatedRoundTrip()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Profiles", "cia402-drive.eds");
        var eds = CanOpenFile.Eds.ReadFile(path);
        Check(CanOpenFile.Eds.WriteToString(eds, CanOpenWriteOptions.Validated)).Should().BeEmpty();
        var dcf = CanOpenFile.Eds.ConvertToDcf(eds, 42, new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc));
        dcf.ObjectDictionary.Objects[0x6060].ParameterValue = "3";
        var text = CanOpenFile.Dcf.WriteToString(dcf, CanOpenWriteOptions.Validated);
        var issue = Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        issue.Section.Should().Be("6060");
        issue.Key.Should().Be("ParameterValue");
        issue.Code.Should().Be("PRF003");
    }

    [Theory]
    [InlineData("5", "0x10")]
    [InlineData("17", "0")]
    [InlineData("127", "0x10000")]
    [InlineData("14", "0x2000")]
    [InlineData("15", "0x4000")]
    [InlineData("16", "0x10")]
    public void ReservedOrUnsupportedModes_PointToModeEvenForAdditionalFeedback(string mode, string mask)
        => Check(Drive(mode, mask)).Should().ContainSingle().Which.Section.Should().Be("6060");

    [Fact]
    public void ModeMask_IgnoresReservedBitForObjectRequirementsAndChecksDcfMask()
    {
        var issues = Check(Drive("1", "0x8001\nParameterValue=0x8000"), CanOpenIniFormat.Dcf);
        issues.Select(i => i.Key).Should().Equal("DefaultValue", "ParameterValue");
        issues.Should().OnlyContain(i => i.Section == "6502");
        Check(Drive("1", "0x10001")).Should().ContainSingle().Which.Message.Should().Contain("6061");
        Check(Drive().Replace("0x00020192", "0xAB420192")).Should().BeEmpty();
        Check(Drive().Replace("0x00020192", "0x00030192")).Should().ContainSingle().Which.Section.Should().Be("1000");
    }

    [Theory]
    [InlineData("1", "6064 607A 6081 6083")]
    [InlineData("2", "6042 6043 6044 6046 6048")]
    [InlineData("4", "606C 6083 60FF")]
    [InlineData("8", "6071 6087")]
    [InlineData("32", "6098 6099")]
    [InlineData("64", "6064 60C2")]
    [InlineData("128", "6064 607A 60C2")]
    [InlineData("256", "606C 60FF 60C2")]
    [InlineData("512", "6071 6077 60C2")]
    [InlineData("1024", "60EA")]
    [InlineData("0x2010", "6060 6061")]
    public void ModeRequirements_UseCapabilitiesRegardlessOfSelection(string mask, string expected)
    {
        var text = Device("0x00010192", Scalar("6040", 6, "rw", "0", 1), Scalar("6041", 6, "ro", null, 1),
            Scalar("6502", 7, "const", mask, 0));
        var issues = Check(text);
        var indices = expected.Split(' ');
        issues.Should().HaveCount(indices.Length).And.OnlyContain(i => i.Code == "PRF001" && i.Section == "6502");
        foreach (var index in indices)
            issues.Should().ContainSingle(i => i.Message.Contains(index + "h", StringComparison.Ordinal));
    }

    [Fact]
    public void HomingSpeeds_ValidateCompactTemplateOverridesAndDisplay()
    {
        const string speeds = "[6099]\nObjectType=8\nCompactSubObj=2\nDataType=7\nAccessType=rw\n";
        var text = Device("0x00020192", Scalar("6040", 6, "rw", "0", 1), Scalar("6041", 6, "ro", null, 1),
            Scalar("6502", 7, "const", "0x30", 0), Scalar("6060", 2, "rw", "14", 1),
            Scalar("6061", 2, "ro", "6", 1), Scalar("6098", 2, "rw", "1", 0), speeds);
        Check(text).Should().BeEmpty();
        Check(text + Scalar("6099sub2", 6, "rw", null, 0)).Should().ContainSingle().Which.Section.Should().Be("6099sub2");
        Check(text.Replace("CompactSubObj=2", "CompactSubObj=1")).Select(i => i.Code).Should().BeEquivalentTo("PRF002", "PRF001");
        Check(text.Replace("DefaultValue=6\n", "DefaultValue=5\n")).Should().ContainSingle().Which.Section.Should().Be("6061");
    }

    [Fact]
    public void VersionObject_RejectsReservedByteWithoutAssumingEdition()
    {
        var text = Device("0x00020192", Scalar("6040", 6, "rw", "0", 1), Scalar("6041", 6, "ro", null, 1),
            Scalar("6502", 7, "const", "0", 0), Scalar("67FE", 7, "const", "0x00050000", 0));
        Check(text).Should().BeEmpty();
        Check(text.Replace("0x00050000", "0x01050000")).Should().ContainSingle().Which.Section.Should().Be("67FE");
    }

    [Theory]
    [InlineData("0x0FFF0192")]
    [InlineData("0xFFFF0192")]
    public void LegacyAndCurrentMultiaxisDeclarations_UseLocalMappingOffsets(string type)
    {
        var text = Device(type, Scalar("67FF", 7, "ro", "0x00420192", 0), Scalar("6040", 6, "rw", null, 1),
            Scalar("6041", 6, "ro", null, 1), Scalar("6502", 7, "const", "0", 0), Mapping("1600", "0x60410010"),
            Scalar("6FFF", 7, "ro", "0x00020192", 0), Scalar("6840", 6, "rw", null, 1),
            Scalar("6841", 6, "ro", null, 1), Scalar("6D02", 7, "const", "0", 0),
            Mapping("1641", "0x68400010", "0x68600008"), Mapping("1A47", "0x69120040"));
        Check(text).Should().BeEmpty();
        Check(text.Replace("0x68600008", "0x60600008")).Should().ContainSingle().Which.Section.Should().Be("1641sub2");
        Check(text.Replace("0x69120040", "0x61120040")).Should().ContainSingle().Which.Section.Should().Be("1A47sub1");
    }

    [Theory]
    [InlineData("1602", "0x60400010", "0x607A0020")]
    [InlineData("1603", "0x60400010", "0x60FF0020")]
    [InlineData("1604", "0x60400010", "0x60710010")]
    [InlineData("1605", "0x60400010", "0x60420010")]
    [InlineData("1606", "0x60400010", "0x60FE0120")]
    [InlineData("1607", "0x60400010", "0x60600008")]
    [InlineData("1A01", "0x60410010", "0x60610008")]
    [InlineData("1A02", "0x60410010", "0x60640020")]
    [InlineData("1A03", "0x60410010", "0x606C0020")]
    [InlineData("1A04", "0x60410010", "0x60770010")]
    [InlineData("1A05", "0x60410010", "0x60440010")]
    [InlineData("1A06", "0x60410010", "0x60FD0020")]
    public void GenericMappings_OnlyCheckFactoryDefaults(string index, string first, string second)
    {
        var text = Drive() + Mapping(index, first, second) + "ParameterValue=0x20000110\n";
        Check(text, CanOpenIniFormat.Dcf).Should().BeEmpty();
        Check(text.Replace(second, "0x20000110")).Should().ContainSingle().Which.Section.Should().Be(index + "sub2");
        Check(Drive() + Mapping(index, first)).Should().ContainSingle().Which.Section.Should().Be(index + "sub0");
        Check(text.Replace("0x00020192", "0x00420192").Replace(second, "0x20000110")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("1602", 1, "0x60400010", "0x607A0020")]
    [InlineData("1602", 2, "0x60400010", "0x607A0020")]
    [InlineData("1A00", 1, "0x60410010")]
    public void GenericMappings_ReportMissingActiveEntries(string index, int missing, params string[] words)
    {
        var name = index + "sub" + missing.ToString(CultureInfo.InvariantCulture);
        var text = Drive() + Mapping(index, words);
        Check(text).Should().BeEmpty();
        var issue = Check(text.Replace("[" + name + "]", "[Removed" + name + "]")).Should().ContainSingle().Which;
        (issue.Cause, issue.Section).Should().Be(("PRF001.sub-index-missing", index));
        issue.Message.Should().Contain("sub-index " + missing.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void GenericMappings_CompactRecord_SuppliesItsEntry()
        => Check(Drive() + "[1A00]\nObjectType=9\nCompactSubObj=1\nDataType=7\nAccessType=rw\nDefaultValue=0x60410010\n")
            .Should().BeEmpty();

    [Fact]
    public void GenericFirstPdos_AcknowledgeImplicitDeclarationsAndMissingMappings()
    {
        var text = Drive() + "[DeviceInfo]\nNrOfRXPDO=1\nNrOfTXPDO=1\n";
        Check(text).Should().HaveCount(2).And.OnlyContain(i => i.Code == "PRF001");
        Check(text + "CompactPDO=3\n").Should().BeEmpty();
        Check(text + "[1400]\nObjectType=9\n[1800]\nObjectType=9\n").Select(i => i.Section).Should().Equal("1400", "1800");
    }

    private static string Drive(string? mode = "1", string? mask = "1")
        => Device("0x00020192", Scalar("6040", 6, "rw", "0", 1), Scalar("6041", 6, "ro", null, 1),
            Scalar("6060", 2, "rw", mode, 1), Scalar("6502", 7, "ro", mask, 0), Scalar("6064", 4, "ro", null, 1),
            Scalar("607A", 4, "rw", "0", 1), Scalar("6081", 7, "rw", null, 1), Scalar("6083", 7, "rw", null, 1));
}
