namespace EdsDcfNet.Tests;

using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniProfileValidationTests;
using static EdsDcfNet.Tests.IniCia408ProfileTests;

public sealed class IniCia406ProfileTests
{
    [Theory]
    [InlineData(CanOpenIniFormat.Eds)]
    [InlineData(CanOpenIniFormat.Dcf)]
    public void ValidateString_RotaryClassOne_CapabilityIsOptional(CanOpenIniFormat format)
        => Check(Text(Rotary()), format).Should().BeEmpty();

    [Theory]
    [InlineData("1010")]
    [InlineData("1010sub1")]
    [InlineData("6000")]
    [InlineData("6004")]
    [InlineData("6500")]
    [InlineData("6501")]
    [InlineData("6502")]
    public void ValidateString_RequiredEncoderObjectMissing_ReportsSource(string section)
    {
        var entries = Rotary();
        entries.Remove(section);
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        issue.Code.Should().Be("PRF001");
        issue.Message.Should().Contain(section[..4]);
        issue.Line.Should().BePositive();
    }

    [Theory]
    [InlineData("406")]
    [InlineData("0x000C0196")]
    [InlineData("0x01010196")]
    [InlineData("0x08010196")]
    [InlineData("0x40010196")]
    public void ValidateString_ReservedDeviceType_ReportsFlags(string type)
        => Check(Text(Rotary(type))).Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "1000");

    [Theory]
    [InlineData("6004", "DataType", "4", "PRF002")]
    [InlineData("6004", "PDOMapping", "false", "PRF002")]
    [InlineData("6004", "SRDOMapping", "yes", "PRF002")]
    [InlineData("6500", "AccessType", "rw", "PRF002")]
    [InlineData("6501", "ObjectType", "9", "PRF002")]
    [InlineData("6000", "DefaultValue", "0x20", "PRF003")]
    [InlineData("6500", "DefaultValue", "0x800", "PRF003")]
    [InlineData("650E", "DefaultValue", "4", "PRF003")]
    [InlineData("650E", "DefaultValue", "0", "PRF003")]
    [InlineData("650E", "DefaultValue", "0x11", "PRF003")]
    public void ValidateString_InvalidAttributeOrBits_PointsToDeclaration(string section, string key, string value, string code)
    {
        var entries = Rotary();
        Add(entries, "650E", 6, "ro", "0xF0C1", 0); // Safety type is ignored without bit 5.
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, section, key, value);
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        issue.Code.Should().Be(code);
        issue.Section.Should().Be(section);
        issue.Key.Should().Be(key);
        issue.Value.Should().Be(value);
    }

    [Fact]
    public void ValidateString_LinearAndMultiSensor_RequireTheirOwnArrays()
    {
        var entries = Rotary("0x00080196");
        Set(entries, "6004", "DataType", "4");
        Check(Text(entries)).Should().ContainSingle().Which.Message.Should().Contain("6005");
        entries["6005"] = "[6005]\nObjectType=8\nCompactSubObj=4\nDataType=7\nAccessType=rw\n";
        Add(entries, "6008", 21, "ro", null, 1);
        Add(entries, "600B", 21, "ro", null, 1);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1000", "DefaultValue", "0x000A0196");
        Check(Text(entries)).Should().ContainSingle().Which.Message.Should().Contain("6020");
        entries["6020"] = Array("6020", 4, "ro", null, 2);
        Check(Text(entries)).Should().BeEmpty();
        var positionsOnly = new Dictionary<string, string>(entries);
        positionsOnly.Remove("6005");
        var missing = Check(Text(positionsOnly)).Should().ContainSingle().Which;
        missing.Code.Should().Be("PRF001");
        missing.Message.Should().Contain("6005");
        Set(entries, "6005", "CompactSubObj", "5");
        Check(Text(entries)).Should().ContainSingle(i => i.Code == "PRF003" && i.Key == "CompactSubObj");
    }

    [Fact]
    public void ClassicDiagnostics_AllowEitherMappingAndRequireTheSupportedIndicators()
    {
        var entries = ClassTwo();
        Set(entries, "6504", "DefaultValue", "1");
        Set(entries, "6506", "DefaultValue", "0x100");
        var issues = Check(Text(entries));
        issues.Should().HaveCount(2).And.OnlyContain(i => i.Cause == "PRF001.object-missing");
        issues.Should().ContainSingle(i => i.Message.Contains("6503", StringComparison.Ordinal))
            .And.ContainSingle(i => i.Message.Contains("6505", StringComparison.Ordinal));
        foreach (var mapping in new[] { 0, 1 })
        {
            Add(entries, "6503", 6, "ro", "0", mapping);
            Add(entries, "6505", 6, "ro", "0", mapping);
            Check(Text(entries)).Should().BeEmpty();
        }
        Set(entries, "6503", "SRDOMapping", "1");
        Check(Text(entries)).Should().ContainSingle().Which.Cause.Should().Be("PRF002.srdo-mapping");
    }

    [Theory]
    [InlineData("0x00020196", "1", false)]
    [InlineData("0x00020196", "2", true)]
    [InlineData("0x00020196", "3", true)]
    [InlineData("0x00060196", "2", true)]
    [InlineData("0x000A0196", "3", true)]
    [InlineData("0x000B0196", "2", true)]
    [InlineData("0x000C0196", "2", false)]
    public void ClassicCyclicTimer_FollowsClassAndEncoderType(string type, string capability, bool required)
    {
        var entries = Rotary(type);
        Add(entries, "650E", 6, "ro", capability, 0);
        var issues = Check(Text(entries));
        issues.Any(i => i.Cause == "PRF001.object-missing" && i.Message.Contains("6200", StringComparison.Ordinal))
            .Should().Be(required);
        CanOpenDeviceProfiles.DescribeString(Text(entries), CanOpenIniFormat.Eds).Objects
            .Single(o => o.Index == 0x6200).Requirement.Should()
            .Be(required ? CanOpenProfileRequirement.Required : CanOpenProfileRequirement.Optional);
    }

    [Theory]
    [InlineData("6504", "0", "PRF003.cia406-no-alarms")]
    [InlineData("6506", "0x0000", "PRF003.cia406-no-warnings")]
    public void EmptyFactoryMask_WarnsOnlyForAnExplicitZero(string index, string zero, string cause)
    {
        var entries = Rotary();
        Add(entries, index, 6, "const", zero, 0);
        Set(entries, index, "ParameterValue", "1");
        foreach (var format in new[] { CanOpenIniFormat.Eds, CanOpenIniFormat.Dcf })
        {
            var issue = Check(Text(entries), format).Should().ContainSingle().Which;
            (issue.Cause, issue.Section, issue.Key, issue.Value, issue.Severity).Should()
                .Be((cause, index, "DefaultValue", zero, IniValidationSeverity.Warning));
            issue.Line.Should().BePositive();
        }
        Set(entries, index, "DefaultValue", null);
        Set(entries, index, "ParameterValue", "0");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_ClassTwo_RequiresScalingAndOnlySupportedDiagnostics()
    {
        var entries = ClassTwo();
        Check(Text(entries)).Should().BeEmpty();
        entries.Remove("6001");
        Set(entries, "6504", "ParameterValue", "1");
        Set(entries, "6506", "ParameterValue", "0x100");
        var issues = Check(Text(entries), CanOpenIniFormat.Dcf);
        foreach (var index in new[] { "6001", "6503", "6505" })
            issues.Should().ContainSingle(i => i.Code == "PRF001" && i.Message.Contains(index, StringComparison.Ordinal));
        issues.Should().HaveCount(3);
        Add(entries, "6503", 6, "ro", "0", 1);
        Set(entries, "6503", "ParameterValue", "2");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle(i => i.Code == "PRF003" && i.Key == "ParameterValue");
    }

    [Fact]
    public void ValidateString_ClassThree_RequiresIdentityHeartbeatAndHighResolutionData()
    {
        var entries = ClassTwo();
        Set(entries, "1000", "DefaultValue", "0x000B0196");
        Set(entries, "650E", "DefaultValue", "11");
        var issues = Check(Text(entries));
        foreach (var index in new[] { "1017", "1018", "6008", "6009", "600A", "600B", "600C", "6410", "6411",
            "6412", "6503", "6505", "650D", "650F", "6510" })
            issues.Should().ContainSingle(i => i.Code == "PRF001" && i.Message.Contains(index, StringComparison.Ordinal));

        entries["1018"] = "[1018]\nObjectType=9\nSubNumber=5\n";
        foreach (var sub in new[] { "1", "2", "3", "4" }) Add(entries, "1018sub" + sub, 7, "ro", "1", 0);
        Add(entries, "1017", 6, "rw", "1", 0);
        Add(entries, "6008", 27, "ro", null, 1);
        Add(entries, "6009", 27, "rw", null, 0);
        Add(entries, "600A", 27, "rw", null, 0);
        Add(entries, "600B", 27, "ro", null, 1);
        Add(entries, "600C", 7, "ro", null, 1);
        entries["6410"] = Array("6410", 5, "ro");
        foreach (var index in new[] { "6411", "6412", "650F" })
            entries[index] = Array(index, 21, "ro").Replace("PDOMapping=1", "PDOMapping=0");
        Add(entries, "6503", 6, "ro", "0", 1);
        Add(entries, "6505", 6, "ro", "0", 1);
        Add(entries, "650D", 5, "ro", "24", 0);
        Add(entries, "6510", 24, "ro", "0xFFFFFFFFFF", 0);
        Set(entries, "6502", "DefaultValue", "0");
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1018sub4", "ParameterValue", "2");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle(i => i.Section == "650B");
    }

    [Theory]
    [InlineData("6030", "6031")]
    [InlineData("6040", "6041")]
    [InlineData("6050", "6051")]
    public void ValidateString_MotionData_RequiresParametersAndValidSource(string channel, string record)
    {
        var entries = ClassTwo();
        entries[channel] = Array(channel, 3, "ro");
        Check(Text(entries)).Should().ContainSingle().Which.Message.Should().Contain(record);
        entries[record] = "[" + record + "]\nObjectType=9\nSubNumber=3\n";
        Add(entries, record + "sub0", 5, "const", "2", 0);
        Add(entries, record + "sub1", 5, "rw", "1", 0);
        Add(entries, record + "sub2", 6, "rw", "100", 1);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, record + "sub1", "ParameterValue", "6");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle(i => i.Code == "PRF003" && i.Key == "ParameterValue");
    }

    [Fact]
    public void ValidateString_ClassicLogicalDevices_OffsetTargetsAndShareNodeChecks()
    {
        var entries = Rotary("0xFFFF0196");
        Add(entries, "67FF", 7, "ro", "0x00010196", 0);
        Add(entries, "6FFF", 7, "ro", "0x00010196", 0);
        Add(entries, "6800", 6, "rw", "0", 0);
        Add(entries, "6804", 7, "ro", null, 1);
        Add(entries, "6D00", 6, "ro", null, 0);
        Add(entries, "6D01", 7, "ro", null, 0);
        Add(entries, "6D02", 7, "ro", "1", 0);
        Mapping(entries, "1A40", "0x68040020");
        entries["1840"] = "[1840]\nObjectType=9\nSubNumber=3\n";
        Add(entries, "1840sub0", 5, "ro", "2", 0);
        Add(entries, "1840sub1", 7, "rw", "0x381", 0); // The first encoder's COB-ID range does not apply.
        Add(entries, "1840sub2", 5, "rw", "254", 0);
        Check(Text(entries)).Should().BeEmpty();
        entries.Remove("1010");
        Check(Text(entries)).Should().ContainSingle().Which.Message.Should().Contain("1010");
    }

    [Fact]
    public void ValidateString_FdTypeArray_DetectsEncoderAndRejectsSafety()
    {
        var entries = Rotary();
        entries["1000"] = "[1000]\nObjectType=8\nSubNumber=2\n";
        Add(entries, "1000sub0", 5, "ro", "1", 0);
        Add(entries, "1000sub1", 7, "ro", "0x00010196", 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1000sub1", "ParameterValue", "0x30010196");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle(i => i.Section == "1000sub1" && i.Code == "PRF003");
        Set(entries, "1000sub0", "DefaultValue", "2");
        Check(Text(entries)).Should().ContainSingle(i => i.Code == "PRF001" && i.Section == "1000");
    }

    [Theory]
    [InlineData("0x00010196", "1A00", "0x60040020")]
    [InlineData("0x00010196", "1A01", "0x60040020")]
    [InlineData("0x000A0196", "1A01", "0x60200120")]
    [InlineData("0x000B0196", "1A02", "0x60080040")]
    [InlineData("0x000B0196", "1A02", "0x60080140")]
    public void ValidateString_FactoryTpdo_UsesTypeAndIgnoresConfiguredMapping(string type, string record, string word)
    {
        var entries = Rotary(type);
        Mapping(entries, record, word);
        Set(entries, record + "sub1", "ParameterValue", "0x60000010");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().NotContain(i => i.Code == "PRF002");
        Set(entries, record + "sub1", "DefaultValue", "0x60000010");
        Check(Text(entries)).Should().ContainSingle(i => i.Code == "PRF002" && i.Section == record + "sub1");
        Set(entries, "1000", "DefaultValue", type.Replace("0x00", "0x07"));
        Check(Text(entries)).Should().NotContain(i => i.Code == "PRF002");
    }

    [Fact]
    public void ValidateString_SrdoMapping_ChecksAlternatingBytesWhenGeneric()
    {
        var entries = Rotary("0x30010196");
        Add(entries, "650E", 6, "ro", "33", 0);
        entries["1381"] = "[1381]\nObjectType=8\nSubNumber=9\n";
        Add(entries, "1381sub0", 5, "ro", "8", 0);
        Add(entries, "1381sub1", 7, "rw", "0x61200108", 0);
        Add(entries, "1381sub2", 7, "rw", "0x61210108", 0);
        Check(Text(entries)).Should().HaveCount(6).And.OnlyContain(i => i.Cause == "PRF001.sub-index-missing" && i.Section == "1381");
        for (var sub = 3; sub <= 8; sub++)
            Add(entries, "1381sub" + sub, 7, "rw", "0x612" + (sub + 1) % 2 + "0" + (sub + 1) / 2 + "08", 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1381sub2", "DefaultValue", "0x61200208");
        Check(Text(entries)).Should().ContainSingle(i => i.Section == "1381sub2" && i.Code == "PRF002");
        Set(entries, "1000", "DefaultValue", "0x38010196");
        Check(Text(entries)).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_CyclicTimerAndPdoDefaults_CheckCommunicationDeclarations()
    {
        var entries = Rotary();
        Add(entries, "6200", 6, "rw", "0", 0);
        entries["1800"] = "[1800]\nObjectType=9\nSubNumber=3\n";
        Add(entries, "1800sub0", 5, "ro", "2", 0);
        Add(entries, "1800sub1", 7, "rw", "$NODEID+0x40000180", 0);
        Add(entries, "1800sub2", 5, "rw", "254", 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1800sub1", "DefaultValue", "0x280");
        Set(entries, "1800sub2", "DefaultValue", "255");
        Check(Text(entries)).Count(i => i.Code == "PRF002").Should().Be(2);
        Check(Text(entries) + "\n[DeviceInfo]\nNrOfTXPDO=1\n").Count(i => i.Code == "PRF001").Should().Be(2);
    }

    [Theory]
    [InlineData("6004", 7, "0x7FFFFFFF", "0x80000000")]
    [InlineData("6008", 27, "0x7FFFFFFFFFFFFFFF", "0x8000000000000000")]
    public void ValidateString_RotaryPosition_AtMaxValue(string index, int type, string maximum, string above)
    {
        var entries = Rotary();
        Add(entries, index, type, "ro", maximum, 1);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, index, "ParameterValue", above);
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle(i => i.Key == "ParameterValue" && i.Code == "PRF003");
        Set(entries, index, "ParameterValue", "invalid");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty(); // Generic value rules own syntax.
    }

    [Fact]
    public void ValidateString_FdAndMotionValueLists_UseLastConfiguredMember()
    {
        var entries = Rotary();
        entries["1000"] = "[1000]\nObjectType=8\nSubNumber=2\n";
        Add(entries, "1000sub0", 5, "ro", "1", 0);
        Add(entries, "1000sub1", 7, "ro", "0x00010196", 0);
        entries["6031"] = "[6031]\nObjectType=9\nSubNumber=3\n";
        Add(entries, "6031sub0", 5, "ro", "2", 0);
        Add(entries, "6031sub1", 5, "rw", "1", 0);
        Set(entries, "6031sub1", "ParameterValue", "0");
        var text = Text(entries) + "\n[6031Value]\n1=5\n[1000Value]\n1=0x30010196";
        Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Section.Should().Be("1000Value");
        Check(text.Replace("30010196", "00010196").Replace("1=5", "1=6"), CanOpenIniFormat.Dcf)
            .Should().ContainSingle().Which.Section.Should().Be("6031Value");
    }

    [Fact]
    public void ValidateString_FdInvalidCountAndUnknownSlot_ReportBoth()
    {
        var entries = Rotary();
        entries["1000"] = "[1000]\nObjectType=8\nSubNumber=3\n";
        Add(entries, "1000sub0", 5, "ro", "0", 0);
        Add(entries, "1000sub1", 7, "ro", "0x00011196", 0);
        Add(entries, "1000sub2", 7, "ro", "0x00010191", 0);
        entries["6100"] = "[6100]\nObjectType=9\n";
        Add(entries, "650E", 6, "ro", "33", 0);
        var issues = Check(Text(entries));
        issues.Should().Contain(i => i.Code == "PRF003" && i.Section == "1000sub0")
            .And.Contain(i => i.Code == "PRF003" && i.Key == "DefaultValue" && i.Section == "1000sub1")
            .And.Contain(i => i.Code == "PRF004" && i.Section == "1000sub2")
            .And.Contain(i => i.Code == "PRF003" && i.Section == "650E")
            .And.Contain(i => i.Code == "PRF002" && i.Section == "6100");
    }

    [Fact]
    public void ValidateString_SafetyParameterRecords_CheckLimitsAndRequiredPairs()
    {
        var entries = Rotary("0x30010196");
        Add(entries, "650E", 6, "ro", "35", 0);
        foreach (var record in new[] { "6100", "6101" })
        {
            entries[record] = "[" + record + "]\nObjectType=9\n";
            Add(entries, record + "sub0", 5, "ro", "1", 0);
            Add(entries, record + "sub1", 6, "rw", "9", 0);
        }
        Add(entries, "6101sub4", 5, "rw", "1", 0);
        entries["6120"] = SafetyArray("6120", "5", "4");
        entries["6122"] = SafetyArray("6122", "5", "8");
        entries["6124"] = SafetyArray("6124", "2", "2");
        Add(entries, "61FE", 5, "rw", "0", 0);
        entries["61FF"] = "[61FF]\nObjectType=8\nCompactSubObj=2\nDataType=6\nAccessType=rw\nDefaultValue=0\n";
        var issues = Check(Text(entries));
        issues.Should().OnlyContain(i => i.Code == "PRF001");
        foreach (var index in new[] { "6121", "6123", "6125" })
            issues.Should().ContainSingle(i => i.Message.Contains(index, StringComparison.Ordinal));
        Set(entries, "6100sub1", "DefaultValue", "2");
        Set(entries, "6120", "CompactSubObj", "3");
        Set(entries, "6124", "SRDOMapping", "false");
        Check(Text(entries)).Should().Contain(i => i.Code == "PRF003" && i.Section == "6100sub1")
            .And.Contain(i => i.Code == "PRF003" && i.Section == "6120")
            .And.Contain(i => i.Code == "PRF002" && i.Section == "6124");
    }

    [Fact]
    public void ValidateString_MultiSensorSafety_ChecksArrayRepresentations()
    {
        var entries = Rotary("0x300A0196");
        Add(entries, "650E", 6, "ro", "35", 0);
        entries["6010"] = Array("6010", 4, "rw").Replace("PDOMapping=1", "PDOMapping=0");
        entries["6102"] = Array("6102", 4, "rw").Replace("PDOMapping=1", "PDOMapping=0");
        entries["6126"] = SafetyArray("6126", "3", "1");
        entries["6128"] = SafetyArray("6128", "4", "1");
        entries["612A"] = SafetyArray("612A", "2", "2");
        entries["612C"] = SafetyArray("612C", "2", "4");
        var issues = Check(Text(entries));
        issues.Should().OnlyContain(i => i.Code == "PRF001");
        foreach (var index in new[] { "6127", "6129", "612B", "612D", "650C", "6051" })
            issues.Should().ContainSingle(i => i.Message.Contains(index, StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateString_CamsAndNodeErrors_ValidateOptionalArraysAndDcf()
    {
        var entries = Rotary();
        entries["6301"] = Array("6301", 5, "rw");
        entries["6317"] = Array("6317", 4, "rw").Replace("PDOMapping=1", "PDOMapping=0");
        entries["6320"] = Array("6320", 4, "rw").Replace("PDOMapping=1", "PDOMapping=0");
        entries["6330"] = Array("6330", 6, "rw").Replace("PDOMapping=1", "PDOMapping=0");
        entries["6357"] = Array("6357", 21, "rw").Replace("PDOMapping=1", "PDOMapping=0");
        entries["6340"] = Array("6340", 21, "rw").Replace("PDOMapping=1", "PDOMapping=0");
        entries["6367"] = Array("6367", 6, "rw").Replace("PDOMapping=1", "PDOMapping=0");
        entries["6402"] = Array("6402", 4, "ro").Replace("PDOMapping=1", "PDOMapping=0");
        entries["1029"] = Array("1029", 5, "rw", "1").Replace("PDOMapping=1", "PDOMapping=0");
        Check(Text(entries)).Should().BeEmpty();
        Check(Text(entries) + "\n[1029Value]\n1=3", CanOpenIniFormat.Dcf)
            .Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "1029Value");
    }

    [Theory]
    [InlineData("0x000B0196", "1")]
    [InlineData("0x30010196", "1")]
    [InlineData("0x00010196", "33")]
    public void ValidateString_ConflictingCapabilities_ReportsCapabilityWord(string type, string flags)
    {
        var entries = Rotary(type);
        Add(entries, "650E", 6, "ro", flags, 0);
        Check(Text(entries)).Should().ContainSingle(i => i.Code == "PRF003" && i.Section == "650E");
    }

    [Fact]
    public void ValidateString_EmptyArrayAndReservedTpdoMember_ReportEachDefect()
    {
        var entries = Rotary("0x00080196");
        entries["6005"] = "[6005]\nObjectType=8\n";
        entries["1800"] = "[1800]\nObjectType=9\n";
        Add(entries, "1800sub4", 5, "rw", "0", 0);
        var issues = Check(Text(entries));
        issues.Count(i => i.Code == "PRF001" && i.Section == "6005").Should().Be(2);
        issues.Should().ContainSingle(i => i.Code == "PRF002" && i.Section == "1800sub4");
    }

    [Fact]
    public void ValidateString_CompactStore_UsesTemplateAndIgnoresUnassignedObjects()
    {
        var entries = Rotary();
        Drop(entries, "1010");
        entries["1010"] = "[1010]\nObjectType=8\nCompactSubObj=1\nDataType=7\nAccessType=rw\n";
        Add(entries, "67FE", 7, "ro", "0", 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1010", "DataType", "6");
        Check(Text(entries)).Should().ContainSingle(i => i.Section == "1010" && i.Key == "DataType");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidateString_UnknownFdList_DoesNotAssumeEncoder(bool includeOtherProfile)
    {
        var text = "[1000]\nObjectType=8\n" + Scalar("1000sub0", 5, "ro", "1", 0);
        if (includeOtherProfile)
            text += Scalar("1000sub1", 7, "ro", "0x00010191", 0);
        Check(text).Should().ContainSingle().Which.Code.Should().Be("PRF004");
    }

    [Theory]
    [InlineData("6503", 6, "4", 1)]
    [InlineData("6504", 6, "0x800", 0)]
    [InlineData("6505", 6, "0x200", 1)]
    [InlineData("6506", 6, "0x800", 0)]
    [InlineData("6510", 24, "0", 0)]
    public void ValidateString_InvalidDiagnosticOrRevolutionCount_ReportsSource(string index, int type, string value, int mapping)
    {
        var entries = Rotary();
        Add(entries, index, type, "ro", value, mapping);
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        issue.Code.Should().Be("PRF003");
        issue.Section.Should().Be(index);
    }

    [Fact]
    public void ValidateString_ReservedSrdoSelector_DoesNotInferSafetySupport()
    {
        var entries = Rotary("0x08010196");
        Add(entries, "650E", 6, "ro", "1", 0);
        Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be("1000");
    }

    [Theory]
    [InlineData("35", "6120", "6121", "6122")]
    [InlineData("43", "6122", "6123", "6120")]
    public void ValidateString_SafetyParameters_RequireMatchingPositionResolution(string flags, string normal, string inverse, string other)
    {
        var entries = Rotary("0x30010196");
        Add(entries, "650E", 6, "ro", flags, 0);
        entries["6100"] = "[6100]\nObjectType=9\n";
        var issues = Check(Text(entries));
        issues.Count(i => i.Code == "PRF001" && i.Section == "6100").Should().Be(2);
        issues.Should().ContainSingle(i => i.Message.Contains(normal, StringComparison.Ordinal))
            .And.ContainSingle(i => i.Message.Contains(inverse, StringComparison.Ordinal))
            .And.NotContain(i => i.Message.Contains(other, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("6121", "5", "4", "6120", "6100")]
    [InlineData("6123", "5", "8", "6122", "6100")]
    [InlineData("6124", "2", "2", "6125", "6101")]
    [InlineData("6125", "2", "2", "6124", "6101")]
    public void ValidateString_SingleSafetyArray_RequiresItsPartnerAndParameters(
        string index, string type, string count, string peer, string parameters)
    {
        var entries = Rotary("0x30010196");
        Add(entries, "650E", 6, "ro", "35", 0);
        entries[index] = SafetyArray(index, type, count);
        var issues = Check(Text(entries));
        issues.Should().OnlyContain(i => i.Code == "PRF001")
            .And.ContainSingle(i => i.Message.Contains(peer, StringComparison.Ordinal))
            .And.ContainSingle(i => i.Message.Contains(parameters, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("6031", "1")]
    [InlineData("6031", "5")]
    [InlineData("6101", "0")]
    [InlineData("6101", "8")]
    public void ValidateString_ParameterCountAndMissingSelector_AreReportedIndependently(string index, string count)
    {
        var entries = Rotary();
        entries[index] = "[" + index + "]\nObjectType=9\n";
        Add(entries, index + "sub0", 5, "ro", null, 0);
        Set(entries, index + "sub0", "ParameterValue", count);
        if (index == "6101") Add(entries, "6101sub1", 6, "rw", "0", 0);
        Check(Text(entries), CanOpenIniFormat.Dcf)
            .Should().ContainSingle(i => i.Code == "PRF003" && i.Section == index + "sub0" && i.Key == "ParameterValue")
            .And.ContainSingle(i => i.Code == "PRF001" && i.Section == index);
    }

    [Fact]
    public void ValidateString_OrphanIdentityMember_OnlyComparesKnownSerialNumbers()
    {
        var entries = Rotary();
        Add(entries, "650B", 7, "ro", null, 0);
        Add(entries, "1018sub4", 7, "ro", null, 0);
        Set(entries, "650B", "ParameterValue", "123");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty();
        Set(entries, "1018sub4", "ParameterValue", "456");
        var issue = Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        issue.Section.Should().Be("650B");
        issue.Key.Should().Be("ParameterValue");
    }

    private static string SafetyArray(string index, string type, string count)
        => "[" + index + "]\nObjectType=8\nCompactSubObj=" + count + "\nDataType=" + type + "\nAccessType=ro\nSRDOMapping=1\n";

    internal static void Mapping(Dictionary<string, string> entries, string index, string word)
    {
        entries[index] = "[" + index + "]\nObjectType=9\nSubNumber=2\n";
        Add(entries, index + "sub0", 5, "rw", "1", 0);
        Add(entries, index + "sub1", 7, "rw", word, 0);
    }

    internal static Dictionary<string, string> Rotary(string type = "0x00010196")
    {
        var entries = new Dictionary<string, string>();
        Add(entries, "1000", 7, "ro", type, 0);
        entries["1010"] = "[1010]\nObjectType=8\nSubNumber=2\n";
        Add(entries, "1010sub0", 5, "ro", "1", 0);
        Add(entries, "1010sub1", 7, "rw", "1", 0);
        Add(entries, "6000", 6, "rw", "0", 0);
        Add(entries, "6004", 7, "ro", null, 1);
        Add(entries, "6500", 6, "ro", "0", 0);
        Add(entries, "6501", 7, "const", "4096", 0);
        Add(entries, "6502", 7, "const", "1", 0);
        return entries;
    }

    private static Dictionary<string, string> ClassTwo()
    {
        var entries = Rotary();
        Add(entries, "650E", 6, "ro", "2", 0);
        foreach (var index in new[] { "6001", "6002", "6003" }) Add(entries, index, 7, "rw", null, 0);
        Add(entries, "6200", 6, "rw", "0", 0);
        foreach (var index in new[] { "6504", "6506" }) Add(entries, index, 6, "ro", null, 0);
        foreach (var index in new[] { "6507", "6508", "650B" }) Add(entries, index, 7, "ro", "1", 0);
        Add(entries, "6509", 4, "ro", "0", 0);
        entries["650A"] = Array("650A", 4, "ro").Replace("PDOMapping=1", "PDOMapping=0");
        return entries;
    }
}
