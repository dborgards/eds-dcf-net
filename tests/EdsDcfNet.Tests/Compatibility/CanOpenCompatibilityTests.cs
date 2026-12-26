namespace EdsDcfNet.Tests.Compatibility;

using EdsDcfNet.Compatibility;
using EdsDcfNet.Models;

public class CanOpenCompatibilityTests
{
    private static ElectronicDataSheet Device(params CanOpenObject[] objects)
    {
        var eds = new ElectronicDataSheet();
        foreach (var entry in objects)
        {
            eds.ObjectDictionary.Objects[entry.Index] = entry;
        }

        return eds;
    }

    private static CanOpenObject Var(ushort index, ushort? type = CanOpenDataType.Unsigned16, Action<CanOpenObject>? change = null)
    {
        var entry = new CanOpenObject { Index = index, ParameterName = "Var", DataType = type, AccessType = AccessType.ReadWrite };
        change?.Invoke(entry);
        return entry;
    }

    // The constants are ushort, a literal is int, and InlineData converts neither to ushort?.
    private static ushort? TypeOf(object? type) => type is null ? null : Convert.ToUInt16(type, System.Globalization.CultureInfo.InvariantCulture);

    private static CanOpenObject Record(ushort index, params string?[] defaults)
    {
        var entry = new CanOpenObject { Index = index, ParameterName = "Record", ObjectType = CanOpenObjectType.Record };
        for (byte i = 0; i < defaults.Length; i++)
        {
            entry.SubObjects[i] = new CanOpenSubObject
            {
                SubIndex = i,
                ParameterName = "Sub",
                DataType = i == 0 ? CanOpenDataType.Unsigned8 : CanOpenDataType.Unsigned32,
                AccessType = AccessType.ReadWrite,
                DefaultValue = defaults[i],
            };
        }

        return entry;
    }

    private static IReadOnlyList<CompatibilityFinding> Compare(CanOpenObject before, CanOpenObject after)
        => CanOpenCompatibility.Compare(Device(before), Device(after));

    private static string Single(CanOpenObject before, CanOpenObject after)
    {
        var finding = Compare(before, after).Should().ContainSingle().Subject;
        return finding.Rule.Id + " " + finding.Address + " " + finding.Attribute;
    }

    private static string[] Codes(CanOpenObject before, CanOpenObject after) => Compare(before, after).Select(f => f.Rule.Id).ToArray();

    [Fact]
    public void Compare_NullModel_Throws()
    {
        FluentThrow(() => CanOpenCompatibility.Compare(null!, new ElectronicDataSheet()), "baseline");
        FluentThrow(() => CanOpenCompatibility.Compare(new ElectronicDataSheet(), null!), "candidate");
        FluentThrow(() => CanOpenCompatibility.Compare(null!, new DeviceConfigurationFile()), "baseline");
        FluentThrow(() => CanOpenCompatibility.Compare(new DeviceConfigurationFile(), null!), "candidate");

        static void FluentThrow(Action compare, string name) => compare.Should().Throw<ArgumentNullException>().WithParameterName(name);
    }

    [Fact]
    public void Compare_Cancelled_Throws()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        Action compare = () => CanOpenCompatibility.Compare(Device(Var(0x2000)), Device(), source.Token);

        compare.Should().Throw<OperationCanceledException>();
    }

    [Theory]
    [InlineData("Fixtures/sample_device.eds")]
    [InlineData("Fixtures/max_subnumber.eds")]
    public void Compare_SameFile_HasNoFindings(string file)
        => CanOpenCompatibility.Compare(CanOpenFile.Eds.ReadFile(file), CanOpenFile.Eds.ReadFile(file)).Should().BeEmpty();

    [Fact]
    public void Compare_EdsAgainstItsXdd_HasNothingToReview()
    {
        var eds = CanOpenFile.Eds.ReadFile("Fixtures/sample_device.eds");
        var xdd = CanOpenFile.Xdd.ReadString(CanOpenFile.Xdd.WriteToString(eds));

        // XDD has no rwr and rww: those are the only differences.
        CanOpenCompatibility.Compare(eds, xdd).Where(f => f.Impact >= CompatibilityImpact.Review)
            .Should().OnlyContain(f => f.Attribute == "AccessType" && (f.Baseline == "rwr" || f.Baseline == "rww"));
    }

    [Fact]
    public void Compare_ObjectOnOneSide_IsRemovedOrAdded()
    {
        var findings = CanOpenCompatibility.Compare(Device(Var(0x2000)), Device(Var(0x2001)));

        findings.Select(f => f.ToDisplayString()).Should().Equal(
            "breaking CMP001 0x2000 Var: Object or sub-object removed. Every access to it now ends with an SDO abort.",
            "extension CMP022 0x2001 Var: Object, sub-object or entry added. Existing accesses are not affected.");
    }

    [Fact]
    public void Compare_SubObjectOnOneSide_IsRemovedOrAddedWithTheHighestSubIndex()
    {
        var one = Record(0x2000, "1", "0");
        var two = Record(0x2000, "2", "0", "0");

        Compare(one, two).Select(f => f.Rule.Id + " " + f.Address + " " + f.Attribute).Should().Equal("CMP022 0x2000:00 DefaultValue", "CMP022 0x2000:02 ");
        Codes(two, one).Should().Equal("CMP001", "CMP001");
    }

    [Theory]
    [InlineData(CanOpenObjectType.Var, CanOpenObjectType.Domain, "CMP002", "VAR", "DOMAIN")]
    [InlineData(CanOpenObjectType.Array, CanOpenObjectType.Record, "CMP003", "ARRAY", "RECORD")]
    [InlineData(CanOpenObjectType.Array, CanOpenObjectType.Var, "CMP002", "ARRAY", "VAR")]
    [InlineData(CanOpenObjectType.Null, CanOpenObjectType.DefType, "CMP002", "NULL", "DEFTYPE")]
    [InlineData(CanOpenObjectType.DefStruct, 0x1F, "CMP002", "DEFSTRUCT", "0x1F")]
    public void Compare_ObjectType_IsNamed(byte before, byte after, string code, string left, string right)
    {
        var finding = Compare(Var(0x2000, change: o => o.ObjectType = before), Var(0x2000, change: o => o.ObjectType = after)).Should().ContainSingle().Subject;

        (finding.Rule.Id, finding.Baseline, finding.Candidate).Should().Be((code, left, right));
    }

    [Theory]
    [InlineData(CanOpenDataType.Unsigned16, CanOpenDataType.Unsigned32, "DataType UNSIGNED16 -> UNSIGNED32")]
    [InlineData(CanOpenDataType.Unsigned16, 0x0041, "DataType UNSIGNED16 -> 0x0041")]
    [InlineData(null, CanOpenDataType.Unsigned32, "DataType (none) -> UNSIGNED32")]
    public void Compare_DataType_IsBreaking(object? before, int after, string change)
    {
        var finding = Compare(Var(0x2000, TypeOf(before)), Var(0x2000, (ushort)after)).Should().ContainSingle().Subject;

        finding.Rule.Id.Should().Be("CMP004");
        finding.Impact.Should().Be(CompatibilityImpact.Breaking);
        finding.Change.Should().Be(change);
    }

    [Theory]
    [InlineData(AccessType.ReadWrite, AccessType.ReadOnly, "CMP006")]
    [InlineData(AccessType.ReadWrite, AccessType.WriteOnly, "CMP005")]
    [InlineData(AccessType.ReadOnly, AccessType.WriteOnly, "CMP005")]
    [InlineData(AccessType.WriteOnly, AccessType.ReadOnly, "CMP006")]
    [InlineData(AccessType.ReadOnly, AccessType.ReadWrite, "CMP023")]
    [InlineData(AccessType.WriteOnly, AccessType.ReadWrite, "CMP023")]
    [InlineData(AccessType.ReadOnly, AccessType.Constant, "CMP007")]
    [InlineData(AccessType.ReadWrite, AccessType.ReadWriteOutput, "CMP007")]
    public void Compare_Access_SaysWhatIsLost(AccessType before, AccessType after, string codes)
        => string.Join(" ", Codes(Var(0x2000, change: o => o.AccessType = before), Var(0x2000, change: o => o.AccessType = after))).Should().StartWith(codes);

    [Fact]
    public void Compare_SameWriteOnlyAccess_IsNoFinding()
        => Codes(Var(0x2000, change: o => o.AccessType = AccessType.WriteOnly), Var(0x2000, change: o => o.AccessType = AccessType.WriteOnly)).Should().BeEmpty();

    [Theory]
    [InlineData(PdoMappingMode.Optional, PdoMappingMode.No, "CMP008", "1", "0")]
    [InlineData(PdoMappingMode.No, PdoMappingMode.Tpdo, "CMP024", "0", "1")]
    [InlineData(PdoMappingMode.Optional, PdoMappingMode.Rpdo, "CMP008", "optional", "rpdo")]
    [InlineData(PdoMappingMode.Tpdo, PdoMappingMode.Default, "CMP024", "tpdo", "default")]
    [InlineData(PdoMappingMode.Default, PdoMappingMode.Optional, "CMP029", "default", "optional")]
    public void Compare_PdoMapping_DependsOnTheDirections(PdoMappingMode before, PdoMappingMode after, string code, string left, string right)
    {
        var finding = Compare(Var(0x2000, change: o => o.PdoMappingMode = before), Var(0x2000, change: o => o.PdoMappingMode = after)).Should().ContainSingle().Subject;

        (finding.Rule.Id, finding.Attribute, finding.Baseline, finding.Candidate).Should().Be((code, "PDOMapping", left, right));
    }

    [Theory]
    [InlineData(AccessType.ReadWrite, AccessType.ReadWriteInput, "CMP007 CMP008")] // no longer in an RPDO
    [InlineData(AccessType.ReadWrite, AccessType.ReadWriteOutput, "CMP007 CMP008")] // no longer in a TPDO
    [InlineData(AccessType.ReadWriteInput, AccessType.ReadWrite, "CMP007")]
    [InlineData(AccessType.ReadWriteOutput, AccessType.ReadWrite, "CMP007")]
    [InlineData(AccessType.ReadWrite, AccessType.WriteOnly, "CMP005")]
    [InlineData(AccessType.ReadWrite, AccessType.ReadOnly, "CMP006")] // the lost access says enough
    public void Compare_AccessOfMappableObject_CanTakeADirection(AccessType before, AccessType after, string codes)
        => string.Join(" ", Codes(
            Var(0x2000, change: o => (o.AccessType, o.PdoMapping) = (before, true)),
            Var(0x2000, change: o => (o.AccessType, o.PdoMapping) = (after, true)))).Should().Be(codes);

    [Theory]
    [InlineData(CanOpenDataType.Unsigned16, "1000", "500", "CMP009")]
    [InlineData(CanOpenDataType.Unsigned16, "500", "1000", "CMP025")]
    [InlineData(CanOpenDataType.Unsigned16, null, "1000", "CMP009")]
    [InlineData(CanOpenDataType.Unsigned16, "1000", null, "CMP025")]
    [InlineData(CanOpenDataType.Unsigned16, null, "0xFFFF", "CMP029")]
    [InlineData(CanOpenDataType.Unsigned64, null, "18446744073709551615", "CMP029")]
    [InlineData(CanOpenDataType.Integer8, "127", null, "CMP029")]
    [InlineData(CanOpenDataType.Integer64, "9223372036854775807", null, "CMP029")]
    [InlineData(CanOpenDataType.Real32, null, "1.5", "CMP009")]
    [InlineData(CanOpenDataType.Real32, "1.5", null, "CMP025")]
    [InlineData(CanOpenDataType.Real64, "1.5", "1.25", "CMP009")]
    [InlineData(CanOpenDataType.Unsigned16, "1000", "many", "CMP009")]
    [InlineData(CanOpenDataType.Unsigned16, "$NODEID+10", "$NODEID+11", "CMP025")]
    [InlineData(CanOpenDataType.Unsigned16, "many", null, "CMP025")]
    [InlineData(null, "1000", null, "CMP025")]
    public void Compare_HighLimit_NarrowsOrWidens(object? type, string? before, string? after, string code)
        => Single(Var(0x2000, TypeOf(type), o => o.HighLimit = before), Var(0x2000, TypeOf(type), o => o.HighLimit = after)).Should().Be(code + " 0x2000 HighLimit");

    [Theory]
    [InlineData(CanOpenDataType.Integer16, "0", "10", "CMP009")]
    [InlineData(CanOpenDataType.Integer16, "0", "-10", "CMP025")]
    [InlineData(CanOpenDataType.Integer16, "-32768", null, "CMP029")]
    [InlineData(CanOpenDataType.Integer64, "-9223372036854775808", null, "CMP029")]
    [InlineData(CanOpenDataType.Unsigned32, null, "0", "CMP029")]
    [InlineData(CanOpenDataType.Unsigned32, null, "1", "CMP009")]
    public void Compare_LowLimit_NarrowsOrWidens(ushort type, string? before, string? after, string code)
        => Single(Var(0x2000, type, o => o.LowLimit = before), Var(0x2000, type, o => o.LowLimit = after)).Should().Be(code + " 0x2000 LowLimit");

    [Theory]
    [InlineData("", "", "CMP009 0x2000:01 HighLimit", "50")] // the elements have the limits of the array
    [InlineData("[2000sub1]\nParameterName=E1\nDataType=7\nAccessType=rw\n", "[2000sub1]\nParameterName=E1\nDataType=7\nAccessType=rw\nHighLimit=50\n", "CMP009 0x2000:01 HighLimit", "100")]
    [InlineData("[2000sub1]\nParameterName=E1\nDataType=7\nAccessType=rw\n", "[2000sub1]\nParameterName=E1\nDataType=7\nAccessType=rw\n", null, "50")] // no limit of its own
    public void Compare_LimitsOfCompactArray_AreThoseOfEachElement(string elementBefore, string elementAfter, string? expected, string limitAfter)
    {
        var findings = CanOpenCompatibility.Compare(Read("100", elementBefore), Read(limitAfter, elementAfter))
            .Where(f => f.SubIndex is not null)
            .Select(f => f.Rule.Id + " " + f.Address + " " + f.Attribute);

        findings.Should().Equal(expected is null ? [] : new[] { expected });

        static ElectronicDataSheet Read(string limit, string element) => CanOpenFile.Eds.ReadString(
            "[DeviceInfo]\nVendorName=V\n[ManufacturerObjects]\nSupportedObjects=1\n1=0x2000\n"
            + "[2000]\nParameterName=List\nObjectType=8\nDataType=7\nAccessType=rw\nCompactSubObj=1\nHighLimit=" + limit + "\n" + element);
    }

    [Theory]
    [InlineData(CanOpenDataType.Unsigned16, "100", "0x64", null)]
    [InlineData(CanOpenDataType.Unsigned16, "100", "150", "CMP010")]
    [InlineData(CanOpenDataType.Unsigned16, "$NODEID+0x10", "$NODEID+16", null)]
    [InlineData(CanOpenDataType.Unsigned16, "$NODEID+0x10", "0x11", "CMP010")]
    [InlineData(CanOpenDataType.VisibleString, "a", "b", "CMP010")]
    [InlineData(CanOpenDataType.VisibleString, "ready", "ready ", "CMP010")]
    [InlineData(CanOpenDataType.UnicodeString, null, " ", "CMP010")]
    [InlineData(CanOpenDataType.Boolean, "1", "0x1", null)]
    [InlineData(CanOpenDataType.Boolean, "0X0", "false", null)]
    [InlineData(CanOpenDataType.Boolean, "0x0", "0x1", "CMP010")]
    [InlineData(CanOpenDataType.Domain, "a", "b", "CMP010")]
    [InlineData(0x0041, "1", "0x1", "CMP010")]
    [InlineData(null, "100", "0x64", null)]
    [InlineData(CanOpenDataType.Unsigned16, null, " ", null)]
    [InlineData(CanOpenDataType.Unsigned16, null, "5", "CMP010")]
    [InlineData(CanOpenDataType.Unsigned8, "$NODEID+200", "$NODEID+201", "CMP010")] // no UNSIGNED8 for node 127
    public void Compare_DefaultValue_IsComparedAsANumber(object? type, string? before, string? after, string? code)
        => Codes(Var(0x2000, TypeOf(type), o => o.DefaultValue = before), Var(0x2000, TypeOf(type), o => o.DefaultValue = after))
            .Should().Equal(code is null ? [] : new[] { code });

    [Fact]
    public void Compare_DefaultValueInUnsigned32AtMaxValue_IsExact()
        => Codes(Var(0x2000, CanOpenDataType.Unsigned64, o => o.DefaultValue = "18446744073709551615"), Var(0x2000, CanOpenDataType.Unsigned64, o => o.DefaultValue = "18446744073709551614"))
            .Should().Equal("CMP010");

    [Theory]
    [InlineData(0x1000, "CMP011")]
    [InlineData(0x1005, "CMP015")]
    [InlineData(0x1012, "CMP016")] // neither consumer nor producer
    [InlineData(0x1014, "CMP015")]
    [InlineData(0x1006, "CMP016")]
    [InlineData(0x1017, "CMP016")]
    [InlineData(0x1800, "CMP016")]
    [InlineData(0x2000, "CMP010")]
    public void Compare_DefaultOfWellKnownObject_HasItsOwnRule(ushort index, string code)
        => Codes(Var(index, CanOpenDataType.Unsigned32, o => o.DefaultValue = "1"), Var(index, CanOpenDataType.Unsigned32, o => o.DefaultValue = "2")).Should().Equal(code);

    [Theory]
    [InlineData(0x1018, 1, "CMP011")]
    [InlineData(0x1018, 2, "CMP011")]
    [InlineData(0x1018, 3, "CMP012")]
    [InlineData(0x1018, 4, "CMP010")]
    [InlineData(0x1016, 1, "CMP016")]
    [InlineData(0x1200, 1, "CMP015")]
    [InlineData(0x1280, 2, "CMP015")]
    [InlineData(0x1280, 3, "CMP010")]
    [InlineData(0x1301, 5, "CMP015")]
    [InlineData(0x1340, 6, "CMP015")]
    [InlineData(0x1301, 1, "CMP016")]
    [InlineData(0x1400, 1, "CMP015")]
    [InlineData(0x15FF, 2, "CMP016")]
    [InlineData(0x1800, 1, "CMP015")]
    [InlineData(0x19FF, 5, "CMP016")]
    [InlineData(0x1003, 1, "CMP010")]
    public void Compare_DefaultOfWellKnownSubObject_HasItsOwnRule(ushort index, byte subIndex, string code)
    {
        var after = Record(index, "6", "1", "1", "1", "1", "1", "1");
        after.SubObjects[subIndex].DefaultValue = "2";

        Codes(Record(index, "6", "1", "1", "1", "1", "1", "1"), after).Should().Equal(code);
    }

    [Fact]
    public void Compare_NumberOfErrors_IsNoHighestSubIndex()
        => Codes(Record(0x1003, "0", "0"), Record(0x1003, "1", "0")).Should().Equal("CMP010");

    [Fact]
    public void Compare_UnreadableHighestSubIndex_IsADefault()
    {
        Codes(Record(0x2000, "x", "0"), Record(0x2000, "1", "0")).Should().Equal("CMP010");
        Codes(Record(0x2000, "1", "0"), Record(0x2000, "x", "0")).Should().Equal("CMP010");
    }

    [Theory]
    [InlineData("$NODEID+0x180", "$NODEID+0x280", "CMP015")]
    [InlineData("0x80000180", "0x180", "CMP016")] // was switched off
    [InlineData("0x180", "0x80000180", "CMP015")]
    [InlineData("x", "0x180", "CMP016")]
    [InlineData("0x180", null, "CMP010")]
    [InlineData(null, "0x180", "CMP010")]
    public void Compare_CobId_CountsWhenTheMessageWasInUse(string? before, string? after, string code)
        => Codes(Record(0x1800, "1", before), Record(0x1800, "1", after)).Should().Equal(code);

    [Theory]
    [InlineData(0x1012, "0x80000100", "0x80000200", "CMP015")] // TIME, consumer
    [InlineData(0x1012, "0x40000100", "0x40000200", "CMP015")] // TIME, producer
    [InlineData(0x1012, "0x100", "0x200", "CMP016")] // TIME, neither
    [InlineData(0x1012, "0x80000100", "0x100", "CMP015")]
    [InlineData(0x1012, "0xC0000100", "0x80000100", "CMP015")]
    [InlineData(0x1012, "0x80000100", "0xC0000100", "CMP016")]
    [InlineData(0x1012, "0x100", "0x80000100", "CMP016")]
    [InlineData(0x1005, "0x80000080", "0x80000081", "CMP015")] // SYNC, bit 31 has no meaning
    [InlineData(0x1005, "0x80000080", "0x80", "CMP016")]
    [InlineData(0x1005, "0x40000080", "0x80", "CMP015")]
    [InlineData(0x1005, "0x80", "0x40000080", "CMP016")]
    [InlineData(0x1014, "0x80000081", "0x80000082", "CMP016")] // EMCY, not valid
    [InlineData(0x1014, "0x81", "0x80000081", "CMP015")]
    [InlineData(0x1014, "0x81", "x", "CMP015")]
    [InlineData(0x1014, "$NODEID+0x80", "0x81", "CMP015")] // the same for node 1 only
    public void Compare_CobId_IsReadAsItsObjectDefinesIt(ushort index, string before, string after, string code)
        => Codes(Var(index, CanOpenDataType.Unsigned32, o => o.DefaultValue = before), Var(index, CanOpenDataType.Unsigned32, o => o.DefaultValue = after)).Should().Equal(code);

    [Theory]
    [InlineData(0x1A00, "254", "0", "CMP013")] // SAM-MPDO switched off
    [InlineData(0x1A00, "254", "255", "CMP013")]
    [InlineData(0x1A00, "255", "254", "CMP013")]
    [InlineData(0x1600, "255", "0", "CMP013")]
    [InlineData(0x1A00, "0", "254", "CMP026")]
    [InlineData(0x1381, "254", "0", "CMP026")] // an SRDO has no such mode
    public void Compare_MultiplexedPdo_IsInUseWithoutEntries(ushort index, string before, string after, string code)
    {
        Codes(Record(index, before), Record(index, after)).Should().Equal(code);
        Codes(Record(index, before, "0"), Record(index, after, "0")).Should().Equal(code);
    }

    [Theory]
    [InlineData(0x1A00, "1", "0x20000008", "0x20010008", "1", "CMP013 0x1A00:01")]
    [InlineData(0x1A00, "1", "0x20000008", "0x20010008", "2", "CMP014 0x1A00:00,CMP013 0x1A00:01")]
    [InlineData(0x1A00, "0", "0x20000008", "0x20010008", "0", "CMP026 0x1A00:01")]
    [InlineData(0x1A00, "0", "0x20000008", "0x20000008", "1", "CMP026 0x1A00:00")]
    [InlineData(0x1A00, "2", "0", "0x20000008", "2", "CMP013 0x1A00:01")] // moves what follows
    [InlineData(0x1A00, "1", "0", "0x20000008", "1", "CMP026 0x1A00:01")] // the frame was empty
    [InlineData(0x1381, "2", "0x20000008", "0x20010008", "2", "CMP013 0x1381:01")]
    [InlineData(0x13C0, "1", "0x20000008", "0x20000008", "2", "CMP013 0x13C0:00")]
    [InlineData(0x1A00, "x", "0x20000008", "0x20010008", "x", "CMP013 0x1A00:01")]
    [InlineData(0x1A00, "2", "0x20000008", "0x20000008", "1", "CMP013 0x1A00:00")]
    [InlineData(0x1BFF, "1", "0x20000008", "0x20000008", "2", "CMP014 0x1BFF:00")]
    [InlineData(0x1A00, "1", "0x20000008", "0x20000008", "64", "CMP014 0x1A00:00")]
    [InlineData(0x1A00, "1", "0x20000008", "0x20000008", "254", "CMP013 0x1A00:00")] // multiplexed
    [InlineData(0x1600, "1", "0x20000008", "0x20000008", "2", "CMP013 0x1600:00")] // a shorter RPDO is refused
    [InlineData(0x17FF, "1", "0x20000008", "0x20010008", "1", "CMP013 0x17FF:01")]
    [InlineData(0x1A00, null, "0x20000008", "0x20010008", null, "CMP013 0x1A00:01")]
    public void Compare_PdoMapping_ComparesTheEntriesInUse(ushort index, string? countBefore, string before, string after, string? countAfter, string expected)
        => string.Join(",", Compare(Record(index, countBefore, before, "0x20020008"), Record(index, countAfter, after, "0x20020008")).Select(f => f.Rule.Id + " " + f.Address))
            .Should().Be(expected);

    [Fact]
    public void Compare_SeveralFirmwareVersions_AreAllShown()
    {
        var after = Device();
        after.DeviceInfo.Versions.Add(new DeviceVersion { Type = DeviceVersionType.Firmware, Value = "1" });
        after.DeviceInfo.Versions.Add(new DeviceVersion { Type = DeviceVersionType.Firmware, Value = "2" });

        CanOpenCompatibility.Compare(Device(), after).Should().ContainSingle().Which.Change.Should().Be("RevisionNumber 0 -> 1, 2");
    }

    [Theory]
    [InlineData(0x1A00, "CMP014")]
    [InlineData(0x1600, "CMP013")]
    public void Compare_CountedEmptyEntryAtTheEnd_MakesTheFrameLonger(ushort index, string code)
        => Codes(Record(index, "2", "0x20000008", "0"), Record(index, "2", "0x20000008", "0x20010008")).Should().Equal(code);

    [Fact]
    public void Compare_MappingEntryAbove64_CountsWithoutSubIndex0()
    {
        CanOpenObject Multiplexed(string last)
        {
            var entry = Record(0x1A00, "0");
            entry.SubObjects.Remove(0);
            entry.SubObjects[100] = new CanOpenSubObject { SubIndex = 100, DataType = CanOpenDataType.Unsigned32, DefaultValue = last };
            return entry;
        }

        Codes(Multiplexed("0x20000008"), Multiplexed("0x20010008")).Should().Equal("CMP013");
    }

    [Fact]
    public void Compare_DummyUsage_IsMappability()
    {
        var before = Device();
        var after = Device();
        before.ObjectDictionary.DummyUsage[5] = true;
        before.ObjectDictionary.DummyUsage[6] = true;
        before.ObjectDictionary.DummyUsage[7] = false;
        after.ObjectDictionary.DummyUsage[5] = true;
        after.ObjectDictionary.DummyUsage[2] = true;

        CanOpenCompatibility.Compare(before, after).Select(f => f.ToDisplayString()).Should().Equal(
            "extension CMP024 [DummyUsage]: Dummy0002 0 -> 1. The object can be carried in a PDO or SRDO it could not be carried in before.",
            "breaking CMP008 [DummyUsage]: Dummy0006 1 -> 0. A PDO or SRDO that carries the object can no longer be configured.");
    }

    [Theory]
    [InlineData("1.1", "1.2", "1.1 -> 1.2")]
    [InlineData("1", "1.2", "1 -> 1.2")]
    [InlineData("1", "01", null)]
    [InlineData("1.2", null, "1.2 -> 1")]
    [InlineData(null, "1", null)]
    public void Compare_FirmwareVersionOfXdd_IsTheRevision(string? before, string? after, string? change)
    {
        static ElectronicDataSheet With(string? version)
        {
            var device = Device();
            device.DeviceInfo.RevisionNumber = 1;
            device.DeviceInfo.Versions.Add(new DeviceVersion { Type = DeviceVersionType.Hardware, Value = version ?? "7" });
            if (version is not null)
            {
                device.DeviceInfo.Versions.Add(new DeviceVersion { Type = DeviceVersionType.Firmware, Value = version });
            }

            return device;
        }

        CanOpenCompatibility.Compare(With(before), With(after)).Select(f => f.Rule.Id + " " + f.Change)
            .Should().Equal(change is null ? [] : new[] { "CMP012 RevisionNumber " + change });
    }

    [Fact]
    public void Compare_EditedFirmwareVersionOfXdd_IsFoundInTheListAndInTheNumber()
    {
        var source = new ElectronicDataSheet();
        source.DeviceInfo.VendorName = "V";
        source.DeviceInfo.ProductName = "P";
        source.DeviceInfo.RevisionNumber = 1;
        var xml = CanOpenFile.Xdd.WriteToString(source);
        var before = CanOpenFile.Xdd.ReadString(xml);
        var list = CanOpenFile.Xdd.ReadString(xml);
        var number = CanOpenFile.Xdd.ReadString(xml);

        list.DeviceInfo.Versions.Single(v => v.Type == DeviceVersionType.Firmware).Value = "2";
        number.DeviceInfo.RevisionNumber = 2;

        CanOpenCompatibility.Compare(before, list).Select(f => f.Change).Should().Equal("RevisionNumber 1 -> 2");
        CanOpenCompatibility.Compare(before, number).Select(f => f.Change).Should().Equal("RevisionNumber 1 -> 2");
    }

    [Fact]
    public void Compare_PdoMappingWithoutSubIndex0_CountsEveryEntry()
    {
        var before = Record(0x1A00, "0", "0x20000008");
        var after = Record(0x1A00, "0", "0x20010008");
        before.SubObjects.Remove(0);
        after.SubObjects.Remove(0);

        Codes(before, after).Should().Equal("CMP013");
    }

    [Fact]
    public void Compare_OtherAttributes_HaveTheirRules()
    {
        var after = Var(0x2000, change: o =>
        {
            o.ParameterName = "New";
            o.Denotation = "D";
            o.ParamRefd = "P";
            o.ObjFlags = 1;
            o.SrdoMapping = true;
            o.InvertedSrad = "0x610101";
            o.ObjectLinks.Add(0x2001);
        });

        Compare(Var(0x2000), after).Select(f => f.Rule.Id + " " + f.Change).Should().Equal(
            "CMP029 ObjectLinks (none) -> 0x2001",
            "CMP028 ParameterName Var -> New",
            "CMP028 Denotation (none) -> D",
            "CMP028 ParamRefd (none) -> P",
            "CMP018 ObjFlags (none) -> 0x1",
            "CMP024 SRDOMapping 0 -> 1",
            "CMP019 InvertedSRAD (none) -> 0x610101");
        Codes(after, Var(0x2000)).Should().Contain("CMP008");
    }

    [Fact]
    public void Compare_ObjectList_HasNoEffect()
    {
        var lists = new Func<ObjectDictionary, List<ushort>>[] { d => d.MandatoryObjects, d => d.OptionalObjects, d => d.ManufacturerObjects };
        var devices = lists.Select(list =>
        {
            var device = Device(Var(0x2000));
            list(device.ObjectDictionary).Add(0x2000);
            return device;
        }).ToArray();

        CanOpenCompatibility.Compare(devices[0], devices[1]).Should().ContainSingle().Which.Change.Should().Be("ObjectList MandatoryObjects -> OptionalObjects");
        CanOpenCompatibility.Compare(devices[2], Device(Var(0x2000))).Should().ContainSingle().Which.Change.Should().Be("ObjectList ManufacturerObjects -> (none)");
    }

    [Fact]
    public void Compare_DeviceInfo_RatesEveryEntry()
    {
        var before = new ElectronicDataSheet();
        var after = new ElectronicDataSheet();
        var info = after.DeviceInfo;
        info.VendorName = "V";
        info.ProductName = null!;
        info.VendorNumber = 1;
        info.ProductNumber = 2;
        info.RevisionNumber = 3;
        info.OrderCode = "O";
        info.NrOfRxPdo = 4;
        info.NrOfTxPdo = 4;
        info.DynamicChannelsSupported = 1;
        info.CompactPdo = 1;
        foreach (var feature in typeof(BaudRates).GetProperties().Where(p => p.PropertyType == typeof(bool)))
        {
            feature.SetValue(info.SupportedBaudRates, true);
        }

        var features = typeof(DeviceInfo).GetProperties().Where(p => p.PropertyType == typeof(bool)).ToArray();
        foreach (var feature in features)
        {
            feature.SetValue(info, true);
        }

        var there = CanOpenCompatibility.Compare(before, after);
        var back = CanOpenCompatibility.Compare(after, before);

        there.Count(f => f.Rule.Id == "CMP027").Should().Be(features.Length + 10 + 2);
        back.Count(f => f.Rule.Id == "CMP020").Should().Be(features.Length + 10 + 2);
        there.Where(f => f.Rule.Id != "CMP027").Select(f => f.Rule.Id + " " + f.Attribute).Should().Equal(
            "CMP028 VendorName", "CMP028 OrderCode", "CMP011 VendorNumber", "CMP011 ProductNumber", "CMP012 RevisionNumber",
            "CMP021 DynamicChannelsSupported", "CMP021 CompactPDO");
        there[0].ToDisplayString().Should().Be("editorial CMP028 [DeviceInfo]: VendorName (none) -> V. Only text for people differs.");
        there[0].Address.Should().BeEmpty();
    }

    [Theory]
    [InlineData(8, 1, "CMP027")]
    [InlineData(1, 8, "CMP020")]
    [InlineData(0, 8, "CMP027")]
    [InlineData(8, 0, "CMP020")]
    [InlineData(255, 0, "CMP020")]
    public void Compare_Granularity_FinerIsMore(byte before, byte after, string code)
    {
        var first = new ElectronicDataSheet();
        var second = new ElectronicDataSheet();
        first.DeviceInfo.Granularity = before;
        second.DeviceInfo.Granularity = after;

        CanOpenCompatibility.Compare(first, second).Should().ContainSingle().Which.Rule.Id.Should().Be(code);
    }

    [Theory]
    [InlineData("5", null, "5", "6", "CMP017")]
    [InlineData("5", null, "5", "5", "CMP029")] // says the default
    [InlineData("5", "7", "6", "7", "CMP010")]
    [InlineData("5", "7", "5", "0x7", null)]
    public void Compare_Configurations_CompareWhatIsConfigured(string defaultBefore, string? before, string defaultAfter, string? after, string? code)
    {
        var first = new DeviceConfigurationFile();
        var second = new DeviceConfigurationFile();
        first.ObjectDictionary.Objects[0x2000] = Var(0x2000, change: o => (o.DefaultValue, o.ParameterValue) = (defaultBefore, before));
        second.ObjectDictionary.Objects[0x2000] = Var(0x2000, change: o => (o.DefaultValue, o.ParameterValue) = (defaultAfter, after));

        CanOpenCompatibility.Compare(first, second).Select(f => f.Rule.Id).Should().Equal(code is null ? [] : new[] { code });
    }

    [Theory]
    [InlineData(5, 5, "$NODEID+0x80", "0x85", "CMP029")]
    [InlineData(5, 5, "$NODEID+0x80", "0x86", "CMP015")]
    [InlineData(5, 6, "$NODEID+0x80", "0x85", "CMP029")]
    [InlineData(5, 6, "$NODEID+0x80", "0x86", "CMP015")]
    [InlineData(5, 6, "$NODEID+0x80", "$NODEID+128", null)] // the node-ID itself is not compared
    [InlineData(5, 0, "$NODEID+0x80", "0x85", "CMP015")] // no usable node-ID: the whole range
    [InlineData(0, 5, "$NODEID+0x80", "0x85", "CMP015")]
    public void Compare_ConfiguredFormula_CountsForTheConfiguredNode(byte nodeBefore, byte nodeAfter, string before, string after, string? code)
    {
        Codes(o => o.ParameterValue = before, o => o.ParameterValue = after).Should().Equal(code is null ? [] : new[] { code });
        Codes(o => o.DefaultValue = before, o => o.DefaultValue = after).Should().Equal(code is null ? [] : new[] { code });

        string[] Codes(Action<CanOpenObject> changeBefore, Action<CanOpenObject> changeAfter)
        {
            var first = new DeviceConfigurationFile();
            var second = new DeviceConfigurationFile();
            (first.DeviceCommissioning.NodeId, second.DeviceCommissioning.NodeId) = (nodeBefore, nodeAfter);
            first.ObjectDictionary.Objects[0x1014] = Var(0x1014, change: changeBefore);
            second.ObjectDictionary.Objects[0x1014] = Var(0x1014, change: changeAfter);
            return CanOpenCompatibility.Compare(first, second).Select(f => f.Rule.Id).ToArray();
        }
    }

    [Theory]
    [InlineData("NodeID=5", "CMP029")]
    [InlineData("NodeID=0x5", "CMP029")]
    [InlineData("NodeName=N", "CMP015")] // the reader takes 1, the file does not say it
    [InlineData("NodeID=", "CMP015")]
    [InlineData("NodeID=x", "CMP015")]
    [InlineData("NodeID=200", "CMP015")]
    public void Compare_DcfWithoutUsableNodeId_IsComparedForTheWholeRange(string entry, string code)
    {
        var value = entry.EndsWith("5", StringComparison.Ordinal) ? "0x85" : "0x81";

        CanOpenCompatibility.Compare(Read("$NODEID+0x80"), Read(value)).Select(f => f.Rule.Id).Should().Equal(code);

        DeviceConfigurationFile Read(string cobId) => CanOpenFile.Dcf.ReadString(
            "[DeviceInfo]\nVendorName=V\n[DeviceComissioning]\n" + entry + "\n[OptionalObjects]\nSupportedObjects=1\n1=0x1014\n"
            + "[1014]\nParameterName=EMCY\nObjectType=7\nDataType=7\nAccessType=rw\nParameterValue=" + cobId + "\n");
    }

    [Theory]
    [InlineData("$NODEID+10", "15", "CMP029")]
    [InlineData("$NODEID+10", "14", "CMP009")]
    [InlineData("$NODEID+10", "16", "CMP025")]
    public void Compare_LimitWithFormula_CountsForTheConfiguredNode(string before, string after, string code)
    {
        var first = new DeviceConfigurationFile();
        var second = new DeviceConfigurationFile();
        first.DeviceCommissioning.NodeId = second.DeviceCommissioning.NodeId = 5;
        first.ObjectDictionary.Objects[0x2000] = Var(0x2000, change: o => o.HighLimit = before);
        second.ObjectDictionary.Objects[0x2000] = Var(0x2000, change: o => o.HighLimit = after);

        CanOpenCompatibility.Compare(first, second).Select(f => f.Rule.Id).Should().Equal(code);
    }

    [Theory]
    [InlineData("0x40000181", "0x181", "CMP016")] // remote frames are allowed now
    [InlineData("0x181", "0x40000181", "CMP016")]
    [InlineData("0x40000181", "0x182", "CMP015")]
    [InlineData("0x40000181", "0xC0000181", "CMP015")]
    [InlineData("0x181", "0x20000181", "CMP015")] // an extended frame
    public void Compare_RemoteFrameBitOfTpdo_IsNotPartOfTheCanId(string before, string after, string code)
        => Codes(Record(0x1800, "2", before), Record(0x1800, "2", after)).Should().Equal(code);

    [Theory]
    [InlineData(0x1A00, "254", 1, "CMP026")] // the scanner list names the objects
    [InlineData(0x1A00, "255", 1, "CMP013")] // the object that is sent
    [InlineData(0x1A00, "255", 2, "CMP026")]
    [InlineData(0x1600, "255", 1, "CMP026")] // the frame names the object
    public void Compare_EntryOfMultiplexedPdo_CountsWhenItIsTheObjectToSend(ushort index, string mode, byte subIndex, string code)
    {
        var after = Record(index, mode, "0x20000008", "0x20010008");
        after.SubObjects[subIndex].DefaultValue = "0x20020008";

        Codes(Record(index, mode, "0x20000008", "0x20010008"), after).Should().Equal(code);
    }

    [Theory]
    [InlineData(5, "CMP001")] // 5 entries become 4
    [InlineData(1, "CMP022")] // 1 entry becomes 4
    [InlineData(0, "CMP022")]
    public void Compare_CountWithFormula_CountsForTheConfiguredNode(byte nodeId, string code)
        => ConfiguredCodes(nodeId, Record(0x2000, "$NODEID", "0"), Record(0x2000, "4", "0")).Should().Equal(code);

    [Theory]
    [InlineData(2, "CMP013")]
    [InlineData(1, "CMP026")] // the second entry is not counted
    public void Compare_MappingWithFormulaAsCount_CountsForTheConfiguredNode(byte nodeId, string code)
        => ConfiguredCodes(nodeId, Record(0x1A00, "$NODEID", "0x20000008", "0x20010008"), Record(0x1A00, "$NODEID", "0x20000008", "0x20020008")).Should().Equal(code);

    [Fact]
    public void Compare_MappingWithFormulaAsCount_UnstatedNodeIncludesOtherNodes()
        => Codes(Record(0x1A00, "$NODEID", "0x20000008", "0x20010008"),
            Record(0x1A00, "$NODEID", "0x20000008", "0x20020008")).Should().Equal("CMP013");

    [Fact]
    public void Compare_MappingCountChange_UsesMostSeverePossibleLayout()
        => Codes(Record(0x1A00, "$NODEID", "0x20000008", "0x20010008"),
            Record(0x1A00, "2", "0x20000008", "0x20010008")).Should().Equal("CMP013");

    [Fact]
    public void Compare_OnlyCandidateMappingCountHasFormula_RecognisesGrowth()
        => Codes(Record(0x1A00, "1", "0x20000008"), Record(0x1A00, "0*$NODEID+2", "0x20000008")).Should().Equal("CMP014");

    [Fact]
    public void Compare_FormulaMappingEntryThatIsZeroOnlyAtFirstNode_IsPotentiallyUsed()
        => Codes(Record(0x1A00, "1", "$NODEID-1"), Record(0x1A00, "1", "0x20000008")).Should().Equal("CMP013");

    [Fact]
    public void Compare_MappingWithDifferentCommissionedNodeIds_UsesBothContexts()
    {
        var before = new DeviceConfigurationFile();
        var after = new DeviceConfigurationFile();
        before.DeviceCommissioning.NodeId = 1;
        after.DeviceCommissioning.NodeId = 2;
        before.ObjectDictionary.Objects[0x1A00] = Record(0x1A00, "$NODEID", "0x20000008", "0x20010008");
        after.ObjectDictionary.Objects[0x1A00] = Record(0x1A00, "2", "0x20000008", "0x20010008");
        CanOpenCompatibility.Compare(before, after).Should().ContainSingle().Which.Rule.Id.Should().Be("CMP014");
    }

    private static string[] ConfiguredCodes(byte nodeId, CanOpenObject before, CanOpenObject after)
    {
        var first = new DeviceConfigurationFile();
        var second = new DeviceConfigurationFile();
        first.DeviceCommissioning.NodeId = second.DeviceCommissioning.NodeId = nodeId;
        first.ObjectDictionary.Objects[before.Index] = before;
        second.ObjectDictionary.Objects[after.Index] = after;
        return CanOpenCompatibility.Compare(first, second).Select(f => f.Rule.Id).ToArray();
    }

    [Fact]
    public void Compare_FilesOfDomain_AreConfiguredValues()
    {
        var before = Var(0x2000, CanOpenDataType.Domain, o => (o.DownloadFile, o.UploadFile) = ("a.bin", "log1.bin"));
        var after = Var(0x2000, CanOpenDataType.Domain, o => (o.DownloadFile, o.UploadFile) = ("b.bin", "log2.bin"));
        var first = new DeviceConfigurationFile();
        var second = new DeviceConfigurationFile();
        first.ObjectDictionary.Objects[0x2000] = before;
        second.ObjectDictionary.Objects[0x2000] = after;

        CanOpenCompatibility.Compare(first, second).Select(f => f.Rule.Id + " " + f.Change).Should().Equal(
            "CMP017 DownloadFile a.bin -> b.bin", "CMP017 UploadFile log1.bin -> log2.bin");
        Compare(before, after).Should().BeEmpty();
    }

    [Fact]
    public void Compare_ConfiguredPdo_IsTheOneThatCounts()
    {
        var before = Record(0x1A00, "0", "0");
        var after = Record(0x1A00, "0", "0");
        (before.SubObjects[0].ParameterValue, before.SubObjects[1].ParameterValue) = ("1", "0x20000008");
        (after.SubObjects[0].ParameterValue, after.SubObjects[1].ParameterValue) = ("1", "0x20010008");
        var first = new DeviceConfigurationFile();
        var second = new DeviceConfigurationFile();
        first.ObjectDictionary.Objects[0x1A00] = before;
        second.ObjectDictionary.Objects[0x1A00] = after;

        var finding = CanOpenCompatibility.Compare(first, second).Should().ContainSingle().Subject;

        (finding.Rule.Id, finding.Address, finding.Attribute).Should().Be(("CMP013", "0x1A00:01", "ParameterValue"));

        // Without a configured number of entries, the default one counts.
        before.SubObjects[0].ParameterValue = after.SubObjects[0].ParameterValue = null;
        CanOpenCompatibility.Compare(first, second).Should().ContainSingle().Which.Rule.Id.Should().Be("CMP026");

        // A device description states what the device starts with; a ParameterValue in it is not looked at.
        Compare(before, after).Should().BeEmpty();
    }

    [Fact]
    public void All_RulesAreSortedUniqueAndComplete()
    {
        var rules = CompatibilityRules.All;

        rules.Select(r => r.Id).Should().Equal(Enumerable.Range(1, rules.Count).Select(i => "CMP" + i.ToString("000", System.Globalization.CultureInfo.InvariantCulture)));
        rules.Should().OnlyContain(r => (r.Affected != CompatibilityAudience.None || r.Impact == CompatibilityImpact.Editorial) && r.Title.Length > 0 && r.Reason.EndsWith(".", StringComparison.Ordinal));
    }
}
