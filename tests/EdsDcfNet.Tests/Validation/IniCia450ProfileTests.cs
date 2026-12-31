namespace EdsDcfNet.Tests;

using System.Globalization;
using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniCia408ProfileTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia450ProfileTests
{
    private const string Generic = "0x000101C2";
    private const string Rotodynamic = "0x030101C2";

    [Theory]
    [InlineData("450", CanOpenIniFormat.Eds)] // version field not used
    [InlineData(Generic, CanOpenIniFormat.Eds)]
    [InlineData(Generic, CanOpenIniFormat.Dcf)]
    [InlineData(Rotodynamic, CanOpenIniFormat.Eds)]
    [InlineData("0x800101C2", CanOpenIniFormat.Eds)] // manufacturer-specific pump type
    [InlineData("0xFF0001C2", CanOpenIniFormat.Eds)]
    public void ValidateString_MinimalPump_HasNoFindings(string type, CanOpenIniFormat format)
        => Check(Text(Pump(type)), format).Should().BeEmpty();

    [Theory]
    [InlineData("0x000201C2")]
    [InlineData("0x001001C2")]
    [InlineData("0x010101C2")]
    [InlineData("0x020101C2")]
    [InlineData("0x040101C2")]
    [InlineData("0x7F0101C2")]
    public void ValidateString_ReservedDeviceType_PointsToDeclaration(string value)
    {
        var issue = Check(Text(Pump(value))).Should().ContainSingle().Which;
        (issue.Cause, issue.Section, issue.Key, issue.Value).Should().Be(("PRF003.cia450-device-type", "1000", "DefaultValue", value));
    }

    [Theory]
    [InlineData(Generic)]
    [InlineData(Rotodynamic)]
    public void ValidateString_MandatoryObjectMissing_ReportsItForEveryPumpType(string type)
    {
        foreach (var index in new[] { "1014", "1016", "1017", "6000", "6001", "6002", "6003", "6005", "6007", "6026", "6027" })
        {
            var entries = Pump(type);
            Drop(entries, index);
            var issue = Check(Text(entries)).Should().ContainSingle().Which;
            issue.Cause.Should().Be("PRF001.object-missing");
            issue.Message.Should().Contain(index + "h");
        }
    }

    [Theory]
    [InlineData("6000sub1", true)]
    [InlineData("6000sub9", false)]
    [InlineData("6000subC", false)]
    [InlineData("6002sub12", true)]
    [InlineData("6003sub1", true)]
    [InlineData("6005sub1", true)]
    [InlineData("6005sub2", false)]
    [InlineData("6007sub3", true)]
    [InlineData("6007sub5", false)]
    [InlineData("6026sub2", true)]
    [InlineData("6026sub1", false)]
    [InlineData("6027sub1", true)]
    [InlineData("1016sub1", true)]
    public void ValidateString_MemberMissing_FollowsItsCategory(string member, bool mandatory)
    {
        var entries = Pump(Generic);
        entries.Remove(member);
        var issues = Check(Text(entries));
        issues.Select(i => (i.Cause, i.Section)).Should()
            .Equal(mandatory ? new[] { ((string?)"PRF001.sub-index-missing", (string?)member[..4]) } : []);
    }

    [Fact]
    public void ValidateString_EveryObjectOfTheProfile_MatchesItsOwnDescription()
    {
        var entries = Pump(Rotodynamic);
        foreach (var index in Cia450Profile.Indices)
            Complete(entries, index);

        Cia450Profile.Indices.Should().HaveCount(136);
        Check(Text(entries)).Should().BeEmpty();
        // An unsuitable type is found in each of them.
        foreach (var index in Cia450Profile.Indices)
        {
            var name = index.ToString("X4", CultureInfo.InvariantCulture);
            var section = entries.ContainsKey(name + "sub1") ? name + "sub1" : name;
            var original = entries[section];
            Set(entries, section, "DataType", "1");
            Check(Text(entries)).Should().Contain(i => i.Cause == "PRF002.data-type" && i.Section == section);
            entries[section] = original;
        }
    }

    [Theory]
    [InlineData("6005sub1", "PDOMapping", "0", "PRF002.pdo-mapping")]
    [InlineData("6005sub1", "AccessType", "ro", "PRF002.access-type")]
    [InlineData("6005sub1", "DefaultValue", "1", "PRF002.default-value")]
    [InlineData("6007sub1", "DataType", "7", "PRF002.data-type")]
    [InlineData("6007", "ObjectType", "9", "PRF002.object-type")]
    [InlineData("6003sub1", "DefaultValue", "0x004E0001", "PRF002.default-value")]
    [InlineData("6000sub0", "DefaultValue", "17", "PRF003.highest-sub-index")]
    [InlineData("6005sub0", "DefaultValue", "3", "PRF003.highest-sub-index")]
    [InlineData("1001", "DefaultValue", "0x20", "PRF003.cia450-error-register")]
    [InlineData("1017", "DataType", "7", "PRF002.data-type")]
    public void ValidateString_WrongAttribute_PointsToEntry(string section, string key, string value, string cause)
    {
        var entries = Pump(Generic);
        Set(entries, section, key, value);
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        (issue.Cause, issue.Section, issue.Key, issue.Value).Should().Be((cause, section, key, value));
    }

    [Theory]
    [InlineData("6005", 1, "0x07", "0x08")]
    [InlineData("6005", 2, "2", "3")]
    [InlineData("6005", 2, "0x80", "0x7F")]
    [InlineData("600A", 13, "0x0A", "0x0B")]
    [InlineData("600D", 2, "1", "2")]
    [InlineData("6023", 2, "0x00FFFFFF", "0x01000000")]
    [InlineData("6023", 3, "1", "2")]
    [InlineData("6024", 2, "0x00026003", "0x01026003")]
    [InlineData("6026", 1, "7", "8")]
    [InlineData("6303", 1, "0x0A", "0x0B")]
    [InlineData("6303", 2, "0xFF", "0x7F")]
    [InlineData("6303", 3, "3", "4")]
    [InlineData("6305", 1, "2", "3")]
    [InlineData("6305", 3, "3", "4")]
    [InlineData("6305", 5, "1", "2")]
    [InlineData("6305", 6, "2", "3")]
    [InlineData("6305", 9, "3", "4")]
    [InlineData("6310", 1, "7", "8")]
    [InlineData("6310", 2, "2", "3")]
    [InlineData("639C", 8, "0x0002639C", "0xFF02639C")]
    public void ValidateString_ConfiguredValue_AtMaxValueAndAbove(string index, int sub, string valid, string reserved)
    {
        var entries = Pump(Rotodynamic);
        Complete(entries, int.Parse(index, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        var key = sub.ToString(CultureInfo.InvariantCulture) + "=";
        Check(Text(entries) + "\n[" + index + "Value]\n" + key + valid, CanOpenIniFormat.Dcf).Should().BeEmpty();
        var issue = Check(Text(entries) + "\n[" + index + "Value]\n" + key + reserved, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        (issue.Cause, issue.Section, issue.Value).Should().Be(("PRF003.cia450-reserved-value", index + "Value", reserved));
    }

    [Fact]
    public void ValidateString_ControlModeOfApplication_IsOnlyDefinedForRotodynamicPumps()
    {
        var entries = Pump(Generic);
        Complete(entries, 0x600A);
        Set(entries, "600AsubD", "DefaultValue", "0x20");
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1000", "DefaultValue", Rotodynamic);
        Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be("600AsubD");
    }

    [Theory]
    [InlineData("6321", 0)] // pressure is always mandatory
    [InlineData("6341", 2)]
    [InlineData("6369", 3)]
    [InlineData("6361", 4)]
    [InlineData("635D", 5)]
    [InlineData("632D", 6)]
    [InlineData("6339", 8)]
    [InlineData("633A", 9)] // its table prints the pressure unit
    [InlineData("633D", 10)] // likewise
    [InlineData("6337", 12)]
    [InlineData("632F", 13)]
    [InlineData("6331", 14)]
    [InlineData("6333", 15)]
    [InlineData("6335", 0)] // flow velocity has no unit in 6003h
    [InlineData("6375", 0)]
    public void ValidateString_Measurement_RequiresItsPhysicalUnit(string index, int unit)
    {
        var entries = Pump(Rotodynamic);
        Complete(entries, int.Parse(index, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        if (unit == 0)
        {
            Check(Text(entries)).Should().BeEmpty();
            return;
        }

        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        (issue.Cause, issue.Section).Should().Be(("PRF001.sub-index-missing", "6003"));
        issue.Message.Should().Contain("sub-index " + unit.ToString("X", CultureInfo.InvariantCulture) + " ");
        Complete(entries, 0x6003);
        Check(Text(entries)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("6020", 0x0C)] // the printed range ends at 0Bh
    [InlineData("639C", 8)] // the printed range ends at 07h
    [InlineData("600B", 0x1D)] // only 0Dh members are described
    [InlineData("6301", 0x1B)]
    public void ValidateString_InconsistentCountRange_AcceptsTheLargerLimit(string index, int maximum)
    {
        var entries = Pump(Rotodynamic);
        Complete(entries, int.Parse(index, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        Set(entries, index + "sub0", "DefaultValue", maximum.ToString(CultureInfo.InvariantCulture));
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, index + "sub0", "DefaultValue", (maximum + 1).ToString(CultureInfo.InvariantCulture));
        Check(Text(entries)).Should().ContainSingle().Which.Cause.Should().Be("PRF003.highest-sub-index");
        Add(entries, index + "sub" + (maximum + 1).ToString("X", CultureInfo.InvariantCulture), 7, "rw", null, 0);
        Check(Text(entries)).Should().Contain(i => i.Cause == "PRF003.sub-index-excess");
    }

    [Theory]
    [InlineData(Generic, "1600", "0x60050108")]
    [InlineData(Rotodynamic, "1600", "0x60050108", "0x600D0110", "0x63030208", "0x63030108")]
    [InlineData(Rotodynamic, "1A00", "0x600E0310", "0x60300008", "0x63040108", "0x63B00008")]
    public void ValidateString_FactoryMapping_FollowsThePumpType(string type, string record, params string[] words)
    {
        var entries = Pump(type);
        Map(entries, record, words);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, record + "sub1", "ParameterValue", "0x60300008");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty();
        for (var sub = 1; sub <= words.Length; sub++)
        {
            var name = record + "sub" + sub.ToString(CultureInfo.InvariantCulture);
            Set(entries, name, "DefaultValue", "0x60050208");
            var issue = Check(Text(entries)).Should().ContainSingle().Which;
            (issue.Cause, issue.Section).Should().Be(("PRF002.mapping-word", name));
            Set(entries, name, "DefaultValue", words[sub - 1]);
        }

        Set(entries, record + "sub0", "DefaultValue", "5");
        Check(Text(entries)).Should().ContainSingle().Which.Cause.Should().Be("PRF002.mapping-count-fixed");
        Set(entries, "1000", "DefaultValue", "0x800101C2");
        Check(Text(entries)).Should().BeEmpty(); // manufacturer-specific pump types leave the PDOs open
    }

    [Theory]
    [InlineData("4", "1A00sub2", true)]
    [InlineData("4", "1A00sub4", true)]
    [InlineData(null, "1A00sub1", true)]
    [InlineData(null, "1A00sub2", false)] // without a count, no entry is known to be active
    public void ValidateString_ActiveMappingEntryMissing_ReportsItsSubIndex(string? count, string member, bool reported)
    {
        var entries = Pump(Rotodynamic);
        Map(entries, "1A00", "0x600E0310", "0x60300008", "0x63040108", "0x63B00008");
        Set(entries, "1A00sub0", "DefaultValue", count);
        Check(Text(entries)).Should().BeEmpty();
        entries.Remove(member);
        var issues = Check(Text(entries));
        issues.Select(i => (i.Cause, i.Section)).Should()
            .Equal(reported ? new[] { ((string?)"PRF001.sub-index-missing", (string?)"1A00") } : []);
        if (reported)
            issues[0].Message.Should().Contain("sub-index " + member[^1..]);
    }

    [Fact]
    public void ValidateString_CompactUnits_SatisfyMeasurementsUpToTheirCount()
    {
        var entries = Pump(Rotodynamic);
        Drop(entries, "6003");
        entries["6003"] = "[6003]\nObjectType=8\nCompactSubObj=6\nDataType=7\nAccessType=rw\nPDOMapping=0\n";
        Complete(entries, 0x632D);
        Check(Text(entries)).Should().BeEmpty();
        Complete(entries, 0x6339);
        Check(Text(entries)).Should().ContainSingle().Which.Message.Should().Contain("sub-index 8 ");
    }

    [Fact]
    public void ValidateString_DeclaredPdoCounts_RequireTheDefaultPdosOfTheType()
    {
        const string counts = "\n[DeviceInfo]\nNrOfRXPDO=0\nNrOfTXPDO=0\n";
        Missing(Generic, counts).Should().BeEquivalentTo("1400h");
        Missing(Rotodynamic, counts).Should().BeEquivalentTo("1400h", "1800h");
        Missing(Rotodynamic, "\n[DeviceInfo]\nNrOfTXPDO=1\n").Should().BeEquivalentTo("1800h");
        Missing(Rotodynamic, counts + "CompactPDO=0x3F\n").Should().BeEmpty();
        Missing("0x800101C2", counts).Should().BeEmpty();

        static IEnumerable<string> Missing(string type, string info)
            => Check(Text(Pump(type)) + info).Select(i => i.Message.Split(' ')[3]);
    }

    [Fact]
    public void ValidateString_PdoCommunication_ChecksBothDirections()
    {
        var entries = Pump(Rotodynamic);
        Communication(entries, "1400", "$NODEID+0x200");
        Communication(entries, "1800", "$NODEID+0x40000180");
        Check(Text(entries)).Should().BeEmpty();

        Set(entries, "1400sub0", "DefaultValue", "6");
        Set(entries, "1400sub1", "DefaultValue", "$NODEID+0x180");
        Set(entries, "1800sub2", "DefaultValue", "254");
        Add(entries, "1800sub4", 5, "rw", "0", 0);
        Communication(entries, "1401", "$NODEID+0x300");
        Communication(entries, "1801", "$NODEID+0x280");
        Communication(entries, "1802", "$NODEID+0x380");
        Check(Text(entries)).Select(i => (i.Cause, i.Section)).Should().BeEquivalentTo(new[]
        {
            ("PRF003.cia450-pdo-highest", "1400sub0"), ("PRF002.cia450-cob-id", "1400sub1"),
            ("PRF002.default-value", "1800sub2"), ("PRF002.cia450-pdo-reserved", "1800sub4"),
            ("PRF002.reserved-index", "1401"), ("PRF002.reserved-index", "1801"),
        });

        // A mapping record alone also describes the reserved PDO.
        entries = Pump(Rotodynamic);
        Map(entries, "1601", "0x60050108");
        Map(entries, "1A01", "0x60300008");
        Check(Text(entries)).Select(i => (i.Cause, i.Section)).Should().BeEquivalentTo(new[]
        {
            ("PRF002.reserved-index", "1601"), ("PRF002.reserved-index", "1A01"),
        });
    }

    [Theory]
    [InlineData("BaudRate_125=1", true)]
    [InlineData("BaudRate_250=1", true)]
    [InlineData("BaudRate_125=0", false)]
    [InlineData("BaudRate_125=0x0", false)]
    public void ValidateString_BaudRate125_MustNotBeRuledOut(string line, bool valid)
        => Check(Text(Pump(Generic)) + "\n[DeviceInfo]\n" + line + "\n").Select(i => (i.Cause, i.Key)).Should()
            .Equal(valid ? [] : new[] { ((string?)"PRF003.cia450-baud-rate", (string?)"BaudRate_125") });

    [Fact]
    public void ValidateString_ErrorBehaviour_AllowsManufacturerValues()
    {
        var entries = Pump(Generic);
        entries["1029"] = Array("1029", 5, "rw", "0", 2).Replace("PDOMapping=1", "PDOMapping=0");
        foreach (var (value, valid) in new[] { ("2", true), ("3", false), ("0x7F", false), ("0x80", true) })
            Check(Text(entries) + "\n[1029Value]\n2=" + value, CanOpenIniFormat.Dcf).Select(i => i.Cause).Should()
                .Equal(valid ? [] : new[] { "PRF003.cia450-error-behaviour" });
    }

    [Fact]
    public void ValidateString_CompactArray_ChecksTheTemplate()
    {
        var entries = Pump(Generic);
        Drop(entries, "6000");
        entries["6000"] = "[6000]\nObjectType=8\nCompactSubObj=18\nDataType=7\nAccessType=ro\nPDOMapping=0\n";
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "6000", "CompactSubObj", "17");
        Check(Text(entries)).Select(i => i.Cause).Should().BeEquivalentTo("PRF003.highest-sub-index", "PRF001.sub-index-missing");
        Set(entries, "6000", "CompactSubObj", "19");
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        (issue.Cause, issue.Section, issue.Key, issue.Value).Should().Be(("PRF003.highest-sub-index", "6000", "CompactSubObj", "19"));
        // An explicit count replaces the generated one.
        Add(entries, "6000sub0", 5, "const", "18", 0);
        Check(Text(entries)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("1=7", true)]
    [InlineData("1=8", false)]
    [InlineData("2=2", true)]
    [InlineData("2=3", false)]
    public void ValidateString_CompactArrayInDcf_ChecksConfiguredValuesPerMember(string line, bool valid)
    {
        var entries = Pump(Generic);
        Drop(entries, "6005");
        entries["6005"] = "[6005]\nObjectType=8\nCompactSubObj=2\nDataType=5\nAccessType=rw\nPDOMapping=1\nDefaultValue=0\n";
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().BeEmpty();
        Check(Text(entries) + "\n[6005Value]\n" + line, CanOpenIniFormat.Dcf).Select(i => (i.Cause, i.Section, i.Key)).Should()
            .Equal(valid ? [] : new[] { ((string?)"PRF003.cia450-reserved-value", (string?)"6005Value", (string?)line[..1]) });
    }

    [Fact]
    public void ValidateString_CompactArrayWithUndeclaredMember_IgnoresItsValue()
    {
        var entries = Pump(Generic);
        Drop(entries, "6005");
        entries["6005"] = "[6005]\nObjectType=8\nCompactSubObj=1\nDataType=5\nAccessType=rw\nPDOMapping=1\nDefaultValue=0\n";
        Check(Text(entries) + "\n[6005Value]\n2=3", CanOpenIniFormat.Dcf).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_SecondLogicalPump_OffsetsObjectsUnitsAndMappings()
    {
        var entries = Pump("0xFFFF01C2");
        Add(entries, "67FF", 7, "ro", Generic, 0);
        Add(entries, "6FFF", 7, "ro", Rotodynamic, 0);
        foreach (var index in Cia450Profile.Required)
            Complete(entries, index, 0x800);
        entries.Remove("6803sub6");
        Complete(entries, 0x632D, 0x800);
        Map(entries, "1A40", "0x680E0310", "0x68300008", "0x6B040108", "0x63B00008");

        Check(Text(entries)).Select(i => (i.Cause, i.Section)).Should().BeEquivalentTo(new[]
        {
            ("PRF001.sub-index-missing", "6803"), ("PRF002.mapping-word", "1A40sub4"),
        });
    }

    [Fact]
    public void DescribeString_GenericPump_LeavesOutRotodynamicObjects()
    {
        var generic = CanOpenDeviceProfiles.DescribeString(Text(Pump(Generic)), CanOpenIniFormat.Eds).Objects;
        generic.Should().Contain(o => o.Index == 0x6030).And.NotContain(o => o.Index >= 0x6300 && o.Index < 0x6400);
        CanOpenDeviceProfiles.DescribeString(Text(Pump(Rotodynamic)), CanOpenIniFormat.Eds).Objects
            .Should().Contain(o => o.Index == 0x63B0 && o.Requirement == CanOpenProfileRequirement.Optional);
        var entries = Pump(Generic);
        Complete(entries, 0x63B0);
        CanOpenDeviceProfiles.DescribeString(Text(entries), CanOpenIniFormat.Eds).Objects.Should().Contain(o => o.Index == 0x63B0);
    }

    private static Dictionary<string, string> Pump(string type)
    {
        var entries = new Dictionary<string, string>();
        Add(entries, "1000", 7, "ro", type, 0);
        Add(entries, "1001", 5, "ro", "0", 0);
        Add(entries, "1014", 7, "rw", "$NODEID+0x80", 0);
        entries["1016"] = "[1016]\nObjectType=8\nSubNumber=2\n";
        Add(entries, "1016sub0", 5, "ro", "1", 0);
        Add(entries, "1016sub1", 7, "rw", "0", 0);
        Add(entries, "1017", 6, "rw", "0", 0);
        foreach (var index in Cia450Profile.Required)
            Complete(entries, index);
        // Start with the pressure unit only.
        for (var sub = 2; sub <= 15; sub++)
            entries.Remove("6003sub" + sub.ToString("X", CultureInfo.InvariantCulture));
        return entries;
    }

    /// <summary>Writes an object with every described member.</summary>
    private static void Complete(Dictionary<string, string> entries, int index, int offset = 0)
    {
        var name = (index + offset).ToString("X4", CultureInfo.InvariantCulture);
        var expected = Cia450Profile.Find(index)!;
        if (expected.ObjectType == 7)
        {
            Member(name, expected.Members[0]);
            return;
        }

        entries[name] = "[" + name + "]\nObjectType=" + expected.ObjectType.ToString(CultureInfo.InvariantCulture)
            + "\nSubNumber=" + (expected.Members.Count + 1).ToString(CultureInfo.InvariantCulture) + "\n";
        Add(entries, name + "sub0", 5, "const", expected.Members.Count.ToString(CultureInfo.InvariantCulture), 0);
        for (var sub = 1; sub <= expected.Members.Count; sub++)
            Member(name + "sub" + sub.ToString("X", CultureInfo.InvariantCulture), expected.Members[sub - 1]);

        void Member(string section, Cia450Member member)
            => Add(entries, section, member.Entry.Type, member.Entry.Access.Split('|')[0], member.Entry.Default, member.Entry.Mapping == false ? 0 : 1);
    }

    private static void Communication(Dictionary<string, string> entries, string index, string cobId)
    {
        entries[index] = "[" + index + "]\nObjectType=9\nSubNumber=3\n";
        Add(entries, index + "sub0", 5, "const", "2", 0);
        Add(entries, index + "sub1", 7, "rw", cobId, 0);
        Add(entries, index + "sub2", 5, "rw", "255", 0);
    }

    private static void Map(Dictionary<string, string> entries, string index, params string[] words)
    {
        entries[index] = "[" + index + "]\nObjectType=9\nSubNumber=" + (words.Length + 1).ToString(CultureInfo.InvariantCulture) + "\n";
        Add(entries, index + "sub0", 5, "rw", words.Length.ToString(CultureInfo.InvariantCulture), 0);
        for (var sub = 1; sub <= words.Length; sub++)
            Add(entries, index + "sub" + sub.ToString("X", CultureInfo.InvariantCulture), 7, "rw", words[sub - 1], 0);
    }
}
