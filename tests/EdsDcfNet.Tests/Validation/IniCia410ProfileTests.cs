namespace EdsDcfNet.Tests;

using System.Globalization;
using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniCia408ProfileTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia410ProfileTests
{
    [Theory]
    [InlineData(1, CanOpenIniFormat.Eds)]
    [InlineData(2, CanOpenIniFormat.Eds)]
    [InlineData(3, CanOpenIniFormat.Eds)]
    [InlineData(4, CanOpenIniFormat.Eds)]
    [InlineData(4, CanOpenIniFormat.Dcf)]
    public void ValidateString_MinimalInclinometer_HasNoFindings(int type, CanOpenIniFormat format)
    {
        Check(Text(Inclinometer(type)), format).Should().BeEmpty();
        Check(Text(Fd(type)), format).Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, "1005", "1010", "1018", "6000", "6010", "6011")]
    [InlineData(2, "6000", "6010", "6011", "6020", "6021")]
    [InlineData(3, "6000", "6110", "6111")]
    [InlineData(4, "6000", "6110", "6111", "6120", "6121")]
    public void ValidateString_RequiredObjectMissing_ReportsItForItsClass(int type, params string[] required)
    {
        foreach (var index in required)
        {
            var entries = Inclinometer(type);
            Drop(entries, index);
            var issue = Check(Text(entries)).Should().ContainSingle().Which;
            issue.Cause.Should().Be("PRF001.object-missing");
            issue.Message.Should().Contain(index + "h");
            issue.Line.Should().BePositive();
        }
    }

    [Theory]
    [InlineData("1010sub1")]
    [InlineData("1018sub4")]
    public void ValidateString_RequiredCommunicationMemberMissing_ReportsSubIndex(string member)
    {
        var entries = Inclinometer(1);
        entries.Remove(member);
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        issue.Cause.Should().Be("PRF001.sub-index-missing");
        issue.Section.Should().Be(member[..4]);
    }

    [Theory]
    [InlineData(1, "6012", "6013", 3)]
    [InlineData(1, "6022", "6023", 3)]
    [InlineData(3, "6112", "6113", 4)]
    [InlineData(3, "6122", "6123", 4)]
    public void ValidateString_PresetValue_RequiresItsOffset(int type, string preset, string offset, int dataType)
    {
        var entries = Inclinometer(type);
        Add(entries, preset, dataType, "rw", "5", 0);
        Check(Text(entries)).Should().ContainSingle(i => i.Code == "PRF001").Which.Message.Should().Contain(offset);
        Add(entries, offset, dataType, "rw", "0", 0);
        Check(Text(entries)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, "6112", 4)]
    [InlineData(3, "6012", 3)]
    public void ValidateString_PresetOfTheOtherResolution_LeavesItsOffsetOptional(int type, string preset, int dataType)
    {
        var entries = Inclinometer(type);
        Add(entries, preset, dataType, "rw", "5", 0);
        Check(Text(entries)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("410")] // class 0
    [InlineData("0x0005019A")]
    [InlineData("0x0301019A")] // reserved PDO selection
    [InlineData("0x0601019A")]
    [InlineData("0x0801019A")] // reserved SRDO selection
    [InlineData("0x2801019A")]
    [InlineData("0x4001019A")]
    [InlineData("0x8001019A")]
    public void ValidateString_ReservedDeviceType_PointsToDeclaration(string value)
    {
        var entries = Inclinometer(1);
        Set(entries, "1000", "DefaultValue", value);
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        (issue.Cause, issue.Section, issue.Key, issue.Value).Should()
            .Be(("PRF003.cia410-device-type", "1000", "DefaultValue", value));
    }

    [Theory]
    [InlineData("6000", "DataType", "5", "PRF002.data-type")]
    [InlineData("6010", "DataType", "4", "PRF002.data-type")]
    [InlineData("6010", "PDOMapping", "0", "PRF002.pdo-mapping")]
    [InlineData("6010", "AccessType", "rw", "PRF002.access-type")]
    [InlineData("6010", "SRDOMapping", "1", "PRF002.srdo-mapping")]
    [InlineData("6010", "ObjectType", "8", "PRF002.object-type")]
    [InlineData("6011", "DefaultValue", "1", "PRF002.default-value")]
    [InlineData("6011", "PDOMapping", "1", "PRF002.pdo-mapping")]
    [InlineData("6511", "DataType", "2", "PRF002.data-type")]
    public void ValidateString_WrongAttribute_PointsToEntry(string section, string key, string value, string cause)
    {
        var entries = Inclinometer(2);
        Add(entries, "6511", 3, "ro", null, 1);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, section, key, value);
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        (issue.Cause, issue.Section, issue.Key, issue.Value).Should().Be((cause, section, key, value));
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("10", true)]
    [InlineData("0x64", true)]
    [InlineData("1000", true)]
    [InlineData("0", false)]
    [InlineData("2", false)]
    [InlineData("1001", false)]
    [InlineData("0xFFFF", false)]
    public void ValidateString_Resolution_AllowsTheDefinedSteps(string value, bool valid)
    {
        foreach (var access in new[] { "rw", "rwr", "rww", "ro", "const" })
        {
            var entries = Inclinometer(1);
            Set(entries, "6000", "AccessType", access);
            Set(entries, "6000", "DefaultValue", value);
            Check(Text(entries)).Select(i => i.Cause).Should()
                .Equal(valid ? [] : new[] { "PRF003.cia410-resolution" });
        }
    }

    [Theory]
    [InlineData("0x03", true)]
    [InlineData("0xE3", true)]
    [InlineData("0x04", false)]
    [InlineData("0x08", false)]
    [InlineData("0x10", false)]
    [InlineData("0xFF", false)]
    public void ValidateString_ConfiguredOperatingParameter_RejectsReservedBits(string value, bool valid)
    {
        var entries = Inclinometer(1);
        Set(entries, "6011", "ParameterValue", value);
        var issues = Check(Text(entries), CanOpenIniFormat.Dcf);
        issues.Select(i => (i.Cause, i.Key)).Should()
            .Equal(valid ? [] : new[] { ((string?)"PRF003.cia410-operating-bits", (string?)"ParameterValue") });
    }

    [Fact]
    public void ValidateString_PdoMappingOpenInVersion13_IsOnlyFixedForFd()
    {
        foreach (var mapping in new[] { 0, 1 })
        {
            var entries = Inclinometer(4);
            Add(entries, "6121", 5, "rw", "0", mapping);
            Add(entries, "6123", 4, "rw", "0", mapping);
            Add(entries, "6124", 4, "rw", "0", mapping);
            Add(entries, "6120", 4, "ro", null, mapping);
            Check(Text(entries)).Should().BeEmpty();
        }

        var fd = Fd(4);
        Set(fd, "6120", "PDOMapping", "0");
        Set(fd, "6121", "PDOMapping", "1");
        Check(Text(fd)).Select(i => (i.Cause, i.Section)).Should()
            .BeEquivalentTo(new[] { ("PRF002.pdo-mapping", "6120"), ("PRF002.pdo-mapping", "6121") });
    }

    [Theory]
    [InlineData(1, 0, "1A00", "0x60100010")]
    [InlineData(2, 0, "1A00", "0x60100010", "0x60200010")]
    [InlineData(3, 0, "1A01", "0x61100020")]
    [InlineData(4, 0, "1A01", "0x61100020", "0x61200020")]
    [InlineData(1, 1, "1A00", "0x65110010", "0x60100010")]
    [InlineData(2, 1, "1A00", "0x65110010", "0x60100010", "0x60200010")]
    [InlineData(3, 2, "1A00", "0x61100020")]
    [InlineData(4, 2, "1A00", "0x61100020", "0x61200020")]
    public void ValidateString_FactoryMapping_FollowsClassAndSelection(int type, int selection, string record, params string[] words)
    {
        foreach (var entries in new[] { Inclinometer(type, selection), Fd(type, selection) })
        {
            Map(entries, record, words);
            Check(Text(entries)).Should().BeEmpty();

            // The configured mapping is not the factory default.
            Set(entries, record + "sub1", "ParameterValue", "0x60000010");
            Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty();

            for (var sub = 1; sub <= words.Length; sub++)
            {
                var name = record + "sub" + sub.ToString(CultureInfo.InvariantCulture);
                Set(entries, name, "DefaultValue", "0x60000010");
                var issue = Check(Text(entries)).Should().ContainSingle().Which;
                (issue.Cause, issue.Section).Should().Be(("PRF002.mapping-word", name));
                Set(entries, name, "DefaultValue", words[sub - 1]);
            }

            Set(entries, record + "sub0", "DefaultValue", "0");
            Check(Text(entries)).Should().ContainSingle().Which.Cause.Should().Be("PRF002.mapping-count-fixed");
        }
    }

    [Theory]
    [InlineData(1, 0, "1A00", false, "0x60100010", "0x60200010")]
    [InlineData(1, 1, "1A00", true, "0x65110010", "0x60100010", "0x60200010")]
    [InlineData(3, 2, "1A00", true, "0x61100020", "0x61200020")]
    public void ValidateString_ExtraLateralEntry_IsOnlyOpenForSpecialMappings(int type, int selection, string record, bool valid, params string[] words)
    {
        var entries = Inclinometer(type, selection);
        Map(entries, record, words);
        Check(Text(entries)).Select(i => i.Cause).Should().Equal(valid ? [] : new[] { "PRF002.mapping-count-fixed" });
    }

    [Theory]
    [InlineData(1, 1, "0x65110010", "0x60100010", "0x61200020")]
    [InlineData(3, 2, "0x61100020", "0x60200010")]
    public void ValidateString_ExtraEntryOfSpecialMapping_MustBeTheLateralSlope(int type, int selection, params string[] words)
    {
        var entries = Inclinometer(type, selection);
        Map(entries, "1A00", words);
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        (issue.Cause, issue.Section).Should().Be(("PRF002.mapping-word", "1A00sub" + words.Length.ToString(CultureInfo.InvariantCulture)));
    }

    [Theory]
    [InlineData(1, 7)] // manufacturer-specific
    [InlineData(3, 1)] // special mapping 1 only describes C1 and C2
    [InlineData(1, 2)] // special mapping 2 only describes C3 and C4
    public void ValidateString_MappingLeftOpen_DoesNotAssumeTargets(int type, int selection)
    {
        var entries = Inclinometer(type, selection);
        Map(entries, "1A00", "0x20000010");
        Map(entries, "1A01", "0x20000010");
        Check(Text(entries) + "\n[DeviceInfo]\nNrOfTXPDO=0\n").Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, "1800")]
    [InlineData(2, "1800")]
    [InlineData(3, "1801")]
    [InlineData(4, "1801")]
    public void ValidateString_DeclaredTpdoCount_RequiresTheDefaultTpdoOfTheClass(int type, string record)
    {
        var entries = Inclinometer(type);
        Check(Text(entries) + "\n[DeviceInfo]\nNrOfTXPDO=\n").Should().BeEmpty();
        Check(Text(entries) + "\n[DeviceInfo]\nNrOfTXPDO=1\nCompactPDO=0x3F\n").Should().BeEmpty();
        Check(Text(entries) + "\n[DeviceInfo]\nNrOfTXPDO=0\n").Should().ContainSingle()
            .Which.Message.Should().Contain(record + "h");
        Tpdo(entries, record, "1");
        Check(Text(entries) + "\n[DeviceInfo]\nNrOfTXPDO=1\n").Should().ContainSingle()
            .Which.Message.Should().Contain("1A0" + record[3..] + "h");
    }

    [Theory]
    [InlineData("1800", "1A00")]
    [InlineData("1801", "1A01")]
    public void ValidateString_FdWideDefault_AcceptsEitherDocumentedTpdo(string communication, string mapping)
    {
        const string count = "\n[DeviceInfo]\nNrOfTXPDO=1\n";
        var entries = Fd(3);
        var missing = Check(Text(entries) + count).Should().ContainSingle().Which;
        missing.Cause.Should().Be("PRF001.cia410-tpdo-missing");
        missing.Message.Should().Contain("1801h").And.Contain("1800h");
        CanOpenDeviceProfiles.DescribeString(Text(entries) + count, CanOpenIniFormat.Eds).Objects
            .Single(o => o.Index == 0x1801).Alternatives.Should().Equal((ushort)0x1800);

        Tpdo(entries, communication, "1");
        Check(Text(entries) + count).Should().ContainSingle().Which.Message.Should().Contain(mapping + "h");
        Map(entries, mapping, "0x61100020");
        Check(Text(entries) + count).Should().BeEmpty();
        Set(entries, mapping + "sub1", "DefaultValue", "0x60100010");
        Check(Text(entries) + count).Should().ContainSingle().Which.Section.Should().Be(mapping + "sub1");
    }

    [Fact]
    public void ValidateString_FdWideDefaultInTpdo1_ToleratesAnUnrelatedTpdo2()
    {
        const string count = "\n[DeviceInfo]\nNrOfTXPDO=2\n";
        var entries = Fd(4);
        Tpdo(entries, "1800", "1");
        Map(entries, "1A00", "0x61100020", "0x61200020");
        Tpdo(entries, "1801", "1");
        Check(Text(entries) + count).Should().BeEmpty();
        Map(entries, "1A01", "0x65110010");
        Check(Text(entries) + count).Should().BeEmpty();

        // Without the slopes in either TPDO, the second one is expected to carry them.
        Map(entries, "1A00", "0x65110010");
        Check(Text(entries)).Should().OnlyContain(i => i.Section!.StartsWith("1A01", StringComparison.Ordinal)).And.NotBeEmpty();
    }

    [Theory]
    [InlineData("rw", "0", true)]
    [InlineData("rw", "7", false)]
    [InlineData("const", "0", false)]
    public void ValidateString_FdSyncStartValue_FollowsPartF(string access, string value, bool valid)
    {
        foreach (var (entries, expected) in new[] { (Inclinometer(1), true), (Fd(1), valid) })
        {
            Tpdo(entries, "1800", "1");
            Add(entries, "1800sub6", 5, access, value, 0);
            Check(Text(entries)).Select(i => i.Section).Should().Equal(expected ? [] : new[] { "1800sub6" });
        }
    }

    [Theory]
    [InlineData("1800", "1")]
    [InlineData("1800", "254")]
    [InlineData("1800", "255", "sub2")]
    [InlineData("1801", "1")]
    [InlineData("1801", "254", "sub2")]
    public void ValidateString_TransmissionType_AcceptsBothTpdo1Defaults(string record, string value, params string[] invalid)
    {
        var entries = Inclinometer(2);
        Tpdo(entries, record, value);
        Check(Text(entries)).Select(i => i.Section).Should().Equal(invalid.Select(sub => record + sub));
    }

    [Fact]
    public void ValidateString_TpdoCommunication_ChecksCobIdCountAndReservedMember()
    {
        var entries = Inclinometer(1);
        Tpdo(entries, "1800", "1");
        Set(entries, "1800sub1", "DefaultValue", "$NODEID+0x40000180");
        Add(entries, "1800sub6", 5, "const", "7", 0); // manufacturer-specific in v1.3.0
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1800sub0", "DefaultValue", "7");
        Set(entries, "1800sub1", "DefaultValue", "$NODEID+0x280");
        Add(entries, "1800sub4", 5, "rw", "0", 0);
        Check(Text(entries)).Select(i => i.Cause).Should().BeEquivalentTo(
            "PRF003.cia410-tpdo-highest", "PRF002.cia410-cob-id", "PRF002.cia410-tpdo-reserved");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidateString_FurtherPdos_ReservesTpdo3And4AndDisablesTheRest(bool fd)
    {
        var entries = fd ? Fd(1) : Inclinometer(1);
        foreach (var index in new[] { "1400", "1403", "1404", "1802", "1803", "1804", "19FF" })
        {
            entries[index] = "[" + index + "]\nObjectType=9\nSubNumber=2\n";
            Add(entries, index + "sub1", 7, "rw", "$NODEID+0x200", 0);
        }

        Check(Text(entries)).Select(i => (i.Cause, i.Section)).Should().BeEquivalentTo(new[]
        {
            ("PRF002.reserved-index", "1802"), ("PRF002.reserved-index", "1803"),
            ("PRF002.pdo-enabled", "1404sub1"), ("PRF002.pdo-enabled", "1804sub1"), ("PRF002.pdo-enabled", "19FFsub1"),
        });

        // A mapping record alone also describes the reserved PDO.
        entries = fd ? Fd(1) : Inclinometer(1);
        Map(entries, "1A03", "0x60100010");
        Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be("1A03");
    }

    [Theory]
    [InlineData(1, "6210", "6211")]
    [InlineData(2, "6210", "6211", "6220", "6221")]
    [InlineData(3, "6310", "6311")]
    [InlineData(4, "6310", "6311", "6320", "6321")]
    public void ValidateString_DeclaredSafety_RequiresSequencesConfigurationAndSrdo(int type, params string[] sequences)
    {
        var expected = sequences.Concat(new[] { "6200", "63FE", "63FF", "1301", "1381", "13FE", "13FF" }).ToArray();
        foreach (var srdo in new[] { 6, 7 })
        {
            var entries = Inclinometer(type, srdo: srdo);
            Check(Text(entries)).Select(i => i.Message.Split(' ')[3].TrimEnd('h')).Should().BeEquivalentTo(expected);
        }

        Check(Text(Safe(type))).Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, "4", "0x62100108", "0x62110108", "0x62100208", "0x62110208")]
    [InlineData(2, "8", "0x62100108", "0x62110108", "0x62100208", "0x62110208", "0x62200108", "0x62210108", "0x62200208", "0x62210208")]
    [InlineData(3, "8", "0x63100108", "0x63110108", "0x63100208", "0x63110208", "0x63100308", "0x63110308", "0x63100408", "0x63110408")]
    [InlineData(4, "16", "0x63100108", "0x63110108", "0x63100208", "0x63110208", "0x63100308", "0x63110308", "0x63100408", "0x63110408",
        "0x63200108", "0x63210108", "0x63200208", "0x63210208", "0x63200308", "0x63210308", "0x63200408", "0x63210408")]
    public void ValidateString_SrdoMapping_AlternatesPlainAndInvertedBytes(int type, string count, params string[] words)
    {
        var entries = Safe(type);
        Map(entries, "1381", words);
        entries["1381sub0"].Should().Contain("DefaultValue=" + count + "\n");
        Check(Text(entries)).Should().BeEmpty();
        for (var sub = 1; sub <= words.Length; sub++)
        {
            var name = "1381sub" + sub.ToString("X", CultureInfo.InvariantCulture);
            Set(entries, name, "DefaultValue", "0x62000108");
            Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be(name);
            Set(entries, name, "DefaultValue", words[sub - 1]);
        }

        Set(entries, "1381sub1", "DefaultValue", "0x62000108");
        Set(entries, "1000", "DefaultValue", Type(type, srdo: 7));
        Check(Text(entries)).Should().BeEmpty(); // manufacturer-specific SRDO mapping
    }

    [Theory]
    [InlineData("1301sub1", "DefaultValue", "0")]
    [InlineData("1301sub2", "DefaultValue", "50")]
    [InlineData("1301sub4", "DefaultValue", "1")]
    [InlineData("1301sub5", "DataType", "6")]
    [InlineData("6200sub1", "DataType", "4")]
    [InlineData("6200sub5", "DataType", "6")]
    [InlineData("6210sub1", "DataType", "5")]
    [InlineData("6210sub1", "SRDOMapping", "0")]
    [InlineData("63FE", "DataType", "6")]
    [InlineData("63FFsub1", "DefaultValue", "1")]
    [InlineData("6200sub0", "DefaultValue", "9")]
    [InlineData("6210sub0", "DefaultValue", "3")]
    public void ValidateString_SafetyDeclaration_ChecksTypesDefaultsAndCounts(string section, string key, string value)
    {
        var entries = Safe(1);
        Set(entries, section, key, value);
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        (issue.Section, issue.Key, issue.Value).Should().Be((section, key, value));
    }

    [Theory]
    [InlineData(1, "6200sub5")]
    [InlineData(2, "6200sub2")]
    [InlineData(3, "6200sub7")]
    [InlineData(4, "6200sub8")]
    public void ValidateString_SafetyConfiguration_RequiresTheMembersTheClassSigns(int type, string member)
    {
        var entries = Safe(type);
        entries.Remove(member);
        Check(Text(entries)).Should().ContainSingle().Which.Cause.Should().Be("PRF001.sub-index-missing");
    }

    [Fact]
    public void ValidateString_FdInclinometer_RejectsSafetyAndRequiresEmergency()
    {
        var entries = Fd(1);
        entries["6210"] = Sequence("6210", 2);
        Drop(entries, "1014");
        Check(Text(entries)).Select(i => i.Cause).Should()
            .BeEquivalentTo("PRF002.cia410-fd-safety-object", "PRF001.object-missing");
        CanOpenDeviceProfiles.DescribeString(Text(Fd(1)), CanOpenIniFormat.Eds).Objects
            .Should().Contain(o => o.Index == 0x6012).And.NotContain(o => o.Index >= 0x6200 && o.Index <= 0x63FF);

        entries = Fd(1);
        Set(entries, "1000sub1", "DefaultValue", Type(1, srdo: 6));
        Check(Text(entries)).Should().ContainSingle().Which.Cause.Should().Be("PRF003.cia410-device-type");
        Set(entries, "1000sub1", "DefaultValue", "0x0001119A");
        Check(Text(entries)).Should().ContainSingle().Which.Cause.Should().Be("PRF003.fd-inclinometer-declaration");
    }

    [Fact]
    public void ValidateString_FdMixedSensors_ChecksEachLogicalDeviceWithItsProfile()
    {
        var entries = Fd(1);
        entries["1000"] = "[1000]\nObjectType=8\nSubNumber=4\n";
        Set(entries, "1000sub0", "DefaultValue", "3");
        Add(entries, "1000sub2", 7, "ro", "0x00010196", 0);
        Add(entries, "1000sub3", 7, "ro", "0x00010191", 0);
        // Node-wide error behaviour belongs to neither profile in a mixed device.
        entries["1029"] = Array("1029", 5, "rw", "3");

        var issues = Check(Text(entries));

        issues.Where(i => i.Cause == "PRF001.object-missing").Select(i => i.Message.Split(' ')[3])
            .Should().BeEquivalentTo("6800h", "6804h", "6D00h", "6D01h", "6D02h");
        issues.Where(i => i.Code == "PRF004").Should().ContainSingle().Which.Section.Should().Be("1000sub3");
        issues.Should().HaveCount(6);
    }

    [Fact]
    public void ValidateString_ClassicLogicalDevices_OffsetObjectsAndMappings()
    {
        var entries = Inclinometer(1);
        Set(entries, "1000", "DefaultValue", "0xFFFF019A");
        Add(entries, "67FF", 7, "ro", Type(1), 0);
        Add(entries, "6FFF", 7, "ro", Type(3), 0);
        Add(entries, "6800", 6, "rw", "1", 0);
        Add(entries, "6910", 4, "ro", null, 1);
        Add(entries, "6911", 5, "rw", "0", 0);
        Map(entries, "1A41", "0x69100020");
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1A41sub1", "DefaultValue", "0x61100020");
        entries.Remove("6911");
        Check(Text(entries)).Select(i => i.Cause).Should().BeEquivalentTo("PRF002.mapping-word", "PRF001.object-missing");
    }

    [Fact]
    public void ValidateString_ErrorBehaviour_ChecksDefaultsAndConfiguredValues()
    {
        var entries = Inclinometer(1);
        entries["1029"] = "[1029]\nObjectType=8\nSubNumber=4\n";
        Add(entries, "1029sub0", 5, "ro", "3", 0);
        Add(entries, "1029sub1", 5, "rw", "1", 0);
        Add(entries, "1029sub2", 5, "rw", "0", 0);
        Add(entries, "1029sub3", 5, "rw", "0", 0);
        Check(Text(entries)).Should().BeEmpty();
        Check(Text(entries) + "\n[1029Value]\n3=3", CanOpenIniFormat.Dcf)
            .Should().ContainSingle().Which.Cause.Should().Be("PRF003.cia410-error-behaviour");
        Set(entries, "1029sub1", "DefaultValue", "0");
        Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be("1029sub1");
    }

    [Fact]
    public void ValidateString_UndefinedObjectInProfileRange_IsLeftAlone()
    {
        var entries = Inclinometer(1);
        Add(entries, "6400", 7, "rw", "1", 1);
        Check(Text(entries).Replace("=0x6400", "=")).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_FdOffset_CannotBeMapped()
    {
        var entries = Fd(4);
        Add(entries, "6123", 4, "rw", "0", 1);
        Check(Text(entries)).Should().ContainSingle().Which.Cause.Should().Be("PRF002.pdo-mapping");
    }

    [Fact]
    public void ValidateString_SafetyRecordWithoutCountOrClass_ChecksWhatIsThere()
    {
        var entries = Inclinometer(1);
        entries["6200"] = "[6200]\nObjectType=9\nSubNumber=1\n";
        Add(entries, "6200sub5", 6, "rw", "0", 0);
        Check(Text(entries)).Select(i => (i.Cause, i.Section)).Should().BeEquivalentTo(new[]
        {
            ("PRF001.sub-index-missing", "6200"), ("PRF001.sub-index-missing", "6200"), ("PRF002.data-type", "6200sub5"),
        });

        // A reserved class names no member, but the declared one still has a type.
        Set(entries, "1000", "DefaultValue", Type(5));
        Check(Text(entries)).Select(i => (i.Cause, i.Section)).Should().BeEquivalentTo(new[]
        {
            ("PRF003.cia410-device-type", "1000"), ("PRF001.sub-index-missing", "6200"), ("PRF002.data-type", "6200sub5"),
        });
    }

    [Theory]
    [InlineData(false, 2, 0, "1A00", 2, "0x60100010", "0x60200010")]
    [InlineData(true, 4, 0, "1A01", 2, "0x61100020", "0x61200020")]
    [InlineData(false, 2, 1, "1A00", 3, "0x65110010", "0x60100010", "0x60200010")]
    [InlineData(false, 1, 1, "1A00", 3, "0x65110010", "0x60100010", "0x60200010")] // additional lateral entry
    public void ValidateString_ActiveMappingEntryMissing_ReportsItsSubIndex(
        bool fd, int type, int selection, string record, int sub, params string[] words)
    {
        var entries = fd ? Fd(type, selection) : Inclinometer(type, selection);
        Map(entries, record, words);
        Check(Text(entries)).Should().BeEmpty();
        entries.Remove(record + "sub" + sub.ToString(CultureInfo.InvariantCulture));
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        (issue.Cause, issue.Section).Should().Be(("PRF001.sub-index-missing", record));
        issue.Message.Should().Contain("sub-index " + sub.ToString(CultureInfo.InvariantCulture));

        // An entry beyond the count is not active.
        Set(entries, record + "sub0", "DefaultValue", (sub - 1).ToString(CultureInfo.InvariantCulture));
        Check(Text(entries)).Should().NotContain(i => i.Code == "PRF001");
    }

    [Fact]
    public void ValidateString_ActiveSrdoEntryMissing_ReportsItsSubIndex()
    {
        var entries = Safe(1);
        Map(entries, "1381", "0x62100108", "0x62110108", "0x62100208", "0x62110208");
        Check(Text(entries)).Should().BeEmpty();
        entries.Remove("1381sub4");
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        (issue.Cause, issue.Section).Should().Be(("PRF001.sub-index-missing", "1381"));
        Set(entries, "1000", "DefaultValue", Type(1, srdo: 7));
        Check(Text(entries)).Should().BeEmpty(); // manufacturer-specific SRDO mapping
    }

    [Fact]
    public void ValidateString_CompactMapping_SuppliesItsEntries()
    {
        var entries = Inclinometer(1);
        entries["1A00"] = "[1A00]\nObjectType=9\nCompactSubObj=1\nDataType=7\nAccessType=rw\nPDOMapping=0\nDefaultValue=0x60100010\n";
        Check(Text(entries)).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_MappingWithoutCount_DoesNotCompareWords()
    {
        var entries = Inclinometer(1, selection: 1);
        Map(entries, "1A00", "0x60000010");
        Set(entries, "1A00sub0", "DefaultValue", null);
        Check(Text(entries)).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_FdOverride_ChecksEveryReadableDeviceAsInclinometer()
    {
        var entries = Fd(1);
        entries["1000"] = "[1000]\nObjectType=8\nSubNumber=4\n";
        Set(entries, "1000sub0", "DefaultValue", "3");
        Set(entries, "1000sub1", "DefaultValue", "0x00010191");
        Add(entries, "1000sub2", 7, "ro", "invalid", 0);
        Add(entries, "1000sub3", 7, "ro", Type(1), 0);

        var issues = CanOpenIniValidator.ValidateString(Text(entries), CanOpenIniFormat.Eds, null,
                new CanOpenIniValidationOptions { ProfileNumberOverride = 410 })
            .Where(i => i.Code.StartsWith("PRF", StringComparison.Ordinal)).ToArray();

        issues.Where(i => i.Code != "PRF001").Select(i => (i.Cause, i.Section)).Should().BeEquivalentTo(new[]
        {
            ("PRF003.fd-inclinometer-declaration", "1000sub1"), ("PRF004.fd-encoder-unresolved", "1000sub2"),
        });
        issues.Where(i => i.Code == "PRF001").Select(i => i.Message.Split(' ')[3]).Should().BeEquivalentTo("7000h", "7010h", "7011h");
    }

    [Fact]
    public void ValidateString_UnlistedProfileObject_ReportsTheList()
    {
        var text = Text(Inclinometer(1));
        var line = text.Split('\n').Single(l => l.EndsWith("=0x6010", StringComparison.Ordinal));
        Check(text.Replace(line, "")).Should().ContainSingle().Which.Cause.Should().Be("PRF002.optional-list-required");
    }

    private static string Type(int type, int selection = 0, int srdo = 0)
        => "0x" + ((srdo << 27) | (selection << 24) | (type << 16) | 410).ToString("X8", CultureInfo.InvariantCulture);

    private static Dictionary<string, string> Inclinometer(int type, int selection = 0, int srdo = 0)
    {
        var entries = new Dictionary<string, string>();
        Add(entries, "1000", 7, "ro", Type(type, selection, srdo), 0);
        Add(entries, "1005", 7, "rw", "0x80", 0);
        entries["1010"] = "[1010]\nObjectType=8\nSubNumber=2\n";
        Add(entries, "1010sub0", 5, "ro", "1", 0);
        Add(entries, "1010sub1", 7, "rw", "1", 0);
        entries["1018"] = "[1018]\nObjectType=9\nSubNumber=5\n";
        Add(entries, "1018sub0", 5, "ro", "4", 0);
        foreach (var sub in new[] { "1", "2", "3", "4" }) Add(entries, "1018sub" + sub, 7, "ro", "1", 0);
        Add(entries, "6000", 6, "rw", "10", 0);
        var (axis, slope) = type >= 3 ? ("61", 4) : ("60", 3);
        foreach (var direction in type is 2 or 4 ? new[] { "1", "2" } : new[] { "1" })
        {
            Add(entries, axis + direction + "0", slope, "ro", null, 1);
            Add(entries, axis + direction + "1", 5, "rw", "0", 0);
        }

        return entries;
    }

    private static Dictionary<string, string> Fd(int type, int selection = 0)
    {
        var entries = Inclinometer(type);
        entries["1000"] = "[1000]\nObjectType=8\nSubNumber=2\n";
        Add(entries, "1000sub0", 5, "ro", "1", 0);
        Add(entries, "1000sub1", 7, "ro", Type(type, selection), 0);
        Add(entries, "1014", 7, "rw", "$NODEID+0x80", 0);
        return entries;
    }

    private static Dictionary<string, string> Safe(int type)
    {
        var entries = Inclinometer(type, srdo: 6);
        var wide = type >= 3;
        foreach (var direction in type is 2 or 4 ? new[] { "1", "2" } : new[] { "1" })
            foreach (var sequence in new[] { "0", "1" })
            {
                var index = (wide ? "63" : "62") + direction + sequence;
                entries[index] = Sequence(index, wide ? 4 : 2);
                for (var sub = 0; sub <= (wide ? 4 : 2); sub++)
                {
                    var name = index + "sub" + sub.ToString(CultureInfo.InvariantCulture);
                    Add(entries, name, sub == 0 ? 5 : 2, sub == 0 ? "const" : "ro", sub == 0 ? (wide ? "4" : "2") : null, 0);
                    Set(entries, name, "SRDOMapping", sub == 0 ? "0" : "1");
                }
            }
        entries["6200"] = "[6200]\nObjectType=9\nSubNumber=9\n";
        Add(entries, "6200sub0", 5, "const", "8", 0);
        for (var sub = 1; sub <= 8; sub++)
            if (wide == sub is 3 or 4 or 7 or 8 && (sub % 2 == 1 || type is 2 or 4))
                Add(entries, "6200sub" + sub.ToString(CultureInfo.InvariantCulture), sub <= 2 ? 3 : sub <= 4 ? 4 : 5, "rw", "0", 0);
        Add(entries, "63FE", 5, "rw", "0", 0);
        entries["63FF"] = "[63FF]\nObjectType=8\nSubNumber=2\n";
        Add(entries, "63FFsub0", 5, "const", "1", 0);
        Add(entries, "63FFsub1", 6, "rw", "0", 0);
        entries["1301"] = "[1301]\nObjectType=9\nSubNumber=6\n";
        Add(entries, "1301sub0", 5, "ro", "6", 0);
        Add(entries, "1301sub1", 5, "rw", "1", 0);
        Add(entries, "1301sub2", 6, "rw", "25", 0);
        Add(entries, "1301sub4", 5, "ro", "254", 0);
        Add(entries, "1301sub5", 7, "rw", "0x101", 0);
        Add(entries, "1301sub6", 7, "rw", "0x102", 0);
        entries["1381"] = "[1381]\nObjectType=8\n";
        Add(entries, "13FE", 5, "rw", "0", 0);
        entries["13FF"] = Array("13FF", 6, "rw", "0").Replace("PDOMapping=1", "PDOMapping=0");
        return entries;
    }

    private static string Sequence(string index, int count)
        => "[" + index + "]\nObjectType=8\nSubNumber=" + (count + 1).ToString(CultureInfo.InvariantCulture) + "\n";

    private static void Tpdo(Dictionary<string, string> entries, string index, string transmission)
    {
        entries[index] = "[" + index + "]\nObjectType=9\nSubNumber=3\n";
        Add(entries, index + "sub0", 5, "ro", "2", 0);
        Add(entries, index + "sub1", 7, "rw", "$NODEID+0x" + (index == "1800" ? "180" : "280"), 0);
        Add(entries, index + "sub2", 5, "rw", transmission, 0);
    }

    private static void Map(Dictionary<string, string> entries, string index, params string[] words)
    {
        entries[index] = "[" + index + "]\nObjectType=9\nSubNumber=" + (words.Length + 1).ToString(CultureInfo.InvariantCulture) + "\n";
        Add(entries, index + "sub0", 5, "rw", words.Length.ToString(CultureInfo.InvariantCulture), 0);
        for (var sub = 1; sub <= words.Length; sub++)
            Add(entries, index + "sub" + sub.ToString("X", CultureInfo.InvariantCulture), 7, "rw", words[sub - 1], 0);
    }
}
